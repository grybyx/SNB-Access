using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SNBAccess
{
    /// <summary>Targets in the level (where the story goes on, minigames, items, partner, enemies), the beacon, the
    /// guided navigation (tones to the next waypoint) and the automatic guiding (the mod steers the hero), all over the
    /// game's own navigation mesh. Jumps over gaps go through the game's jump places (grab button).</summary>
    public static class Navigator
    {
        public enum Kind { Story, Minigame, Arrow, Friend, Food, Item, Use, Jump, Breakable, Enemy, Cross, Lift, Puzzle }

        public class Target
        {
            public Kind Kind;
            public string Name;
            public Component Obj;
            public int Rank;
            public Vector3 Fixed;
            public bool HasFixed;
            public string Hint;      // what to do on arrival
            public float Radius = 1.2f;
            public bool PassX;       // story trigger that fires when you walk past its x
            public float PassXAt;

            public bool Alive
            {
                get
                {
                    if (HasFixed && Obj == null) return true;
                    return Obj != null && Obj.gameObject.activeInHierarchy;
                }
            }
        }

        private static List<Target> _targets = new List<Target>();
        private static int _index;
        private static Target _sel;
        private static bool _manual;   // the player chose the target himself; otherwise the most important one is selected
        private static float _nextBuild;

        private static bool _beacon;
        private static float _nextBeep;
        private static bool _arrivedSaid;

        private static bool _guide;
        private static bool _walk;
        private static Target _routeTarget;
        private static readonly List<Vector3> _path = new List<Vector3>();
        private static int _jumpIndex = -1;          // index of the waypoint where the jump starts
        private static JumpableElement _jumpEl;
        private static int _wp;
        private static float _nextPlan;
        private static bool _partial;
        private static float _nextGuideBeep;
        private static Vector3 _guideSaidPos = new Vector3(99999, 0, 0);
        private static bool _jumpSaid;

        // automatic guiding (read by the input patch)
        private static Vector3 _walkVec;
        private static bool _walkRun;
        private static bool _pressGrab;
        private static float _jumpTryUntil;
        private static bool _oneGrab;               // press grab once (after arriving at a climbing place)
        private static JumpableElement _crossEl;    // next climbing place on the way over the beams
        private static Vector3 _crossGoal;
        private static float _nextCrossGrab;
        private static float _crossAtSince = -1f;
        private static int _crossClimbs;
        private static Vector3 _stuckPos;
        private static float _stuckAt;
        private static int _stuckCount;

        public static void OnSceneLoaded()
        {
            _targets.Clear(); _sel = null; _index = 0; _manual = false;
            StopWalk(null);
            _guide = false;
            _beacon = false;
            _path.Clear();
            _edgeSaid.Clear();
            _ladder = null; _ladderGoalY = -999f; _onLadder = false; _smashed.Clear();
        }

        /// <summary>A new minigame began: the selection goes back to the most important target.</summary>
        public static void NewChapter()
        {
            if (_walk || _guide) return;
            _sel = null; _index = 0; _nextBuild = 0; _manual = false;
        }

        // ---------------- targets ----------------
        private static readonly FieldInfo _mgTriggers = AccessTools.Field(typeof(LevelManager), "_minigameTriggers");

        private static Vector3 Closest(Collider col, Vector3 q)
        {
            MeshCollider mc = col as MeshCollider;
            if (mc != null && !mc.convex) return col.bounds.ClosestPoint(q);
            try { return col.ClosestPoint(q); } catch { return col.bounds.ClosestPoint(q); }
        }

        /// <summary>The hero really stands inside the trigger (not only inside its bounding box).</summary>
        private static bool Inside(Collider c, Vector3 pp)
        {
            if (c == null) return false;
            if (OtherFloor(c, pp)) return false; // under or above it
            Vector3 q = new Vector3(pp.x, c.bounds.center.y, pp.z);
            return c.bounds.Contains(q) && GameInfo.Flat(Closest(c, q), q) < 0.05f;
        }

        /// <summary>Well inside the trigger, so that the game surely notices the hero.</summary>
        private static bool Deep(Collider c, Vector3 pp)
        {
            if (!Inside(c, pp)) return false;
            Vector3 o = pp - c.bounds.center; o.y = 0;
            return o.magnitude < 0.8f || Inside(c, pp + o.normalized * 0.8f);
        }

        private static Vector3 ColliderPoint(Component c, Vector3 from)
        {
            Collider col = c.GetComponent<Collider>();
            if (col == null) col = c.GetComponentInChildren<Collider>();
            if (col == null) return c.transform.position;
            Bounds b = col.bounds;
            // the real shape (a turned trigger is smaller than its bounding box)
            Vector3 p = Closest(col, new Vector3(from.x, b.center.y, from.z));
            // half a unit inside, towards the centre
            Vector3 toC = b.center - p; toC.y = 0;
            if (toC.magnitude > 0.6f) p += toC.normalized * 0.5f;
            p.y = from.y;
            NavMeshHit h;
            bool other = OtherFloor(col, from);
            if (!other && NavMesh.SamplePosition(p, out h, 1.5f, NavMesh.AllAreas) && GameInfo.Flat(h.position, p) < 0.7f) return p;
            // not on the floor at my height (you stand on stairs, the area lies below or above): look for its own floor
            Vector3[] spots = { p, b.center };
            foreach (Vector3 sp in spots)
                for (float y = b.min.y; y <= b.max.y; y += 1.5f)
                    if (NavMesh.SamplePosition(new Vector3(sp.x, y, sp.z), out h, 1.2f, NavMesh.AllAreas) && GameInfo.Flat(h.position, sp) < 0.7f) return h.position;
            if (other && NavMesh.SamplePosition(new Vector3(p.x, b.center.y, p.z), out h, Mathf.Max(3f, b.extents.y), NavMesh.AllAreas)) return h.position;
            return p;
        }

        /// <summary>The area lies on another floor (the balcony of the saloon, reached over stairs).</summary>
        private static bool OtherFloor(Collider c, Vector3 pp)
        {
            return c != null && (pp.y < c.bounds.min.y - 3f || pp.y > c.bounds.max.y + 3f);
        }

        public static Vector3 Pos(Target t, Vector3 from)
        {
            try
            {
                if (t.Obj == null) return t.Fixed;
                switch (t.Kind)
                {
                    case Kind.Story:
                        if (t.PassX)
                        {
                            Collider pc = t.Obj.GetComponent<Collider>();
                            Vector3 line = new Vector3(t.PassXAt + 1.5f, from.y, from.z);
                            NavMeshHit ph;
                            bool other = OtherFloor(pc, from);
                            // straight on where that is possible, else through the middle of the area (balcony round the corner)
                            if (pc != null && (other || !NavMesh.SamplePosition(line, out ph, 2f, NavMesh.AllAreas))
                                && NavMesh.SamplePosition(new Vector3(line.x, pc.bounds.center.y, pc.bounds.center.z), out ph, other ? 5f : 4f, NavMesh.AllAreas)) return ph.position;
                            return line;
                        }
                        {
                            InteractiveItem ii = t.Obj.GetComponent<InteractiveItem>();
                            if (ii != null && ii.interactionPoints != null && ii.interactionPoints.Count > 0) return ii.GetNearestInteractionPoint(from);
                        }
                        return ColliderPoint(t.Obj, from);
                    case Kind.Minigame:
                        // the middle, like the game's own partner does (the near edge can lie behind a wall)
                        return new Vector3(t.Obj.transform.position.x, from.y, t.Obj.transform.position.z);
                    case Kind.Use:
                        {
                            InteractiveItem ii = (InteractiveItem)t.Obj;
                            if (ii.interactionPoints != null && ii.interactionPoints.Count > 0) return ii.GetNearestInteractionPoint(from);
                            return ColliderPoint(t.Obj, from);
                        }
                    case Kind.Breakable:
                        return ((BreakableItem)t.Obj).GetNearestAttackPosition(from);
                    case Kind.Jump:
                        return Climb.StandPoint((JumpableElement)t.Obj, from);
                    case Kind.Lift:
                        return LiftGoal((LVL_MIAMI_AI_impalcatura)t.Obj, from);
                    case Kind.Cross:
                        if (_routeTarget == t && _crossEl != null) return _crossGoal;
                        return t.HasFixed ? t.Fixed : t.Obj.transform.position;
                    case Kind.Arrow:
                        return t.HasFixed && t.Obj == null ? t.Fixed : t.Obj.transform.position;
                    default:
                        return t.Obj.transform.position;
                }
            }
            catch { return t.Fixed; }
        }

        private static void Build()
        {
            Character me = GameInfo.Me;
            if (me == null) { _targets.Clear(); return; }
            Vector3 pp = me.transform.position;
            List<Target> list = new List<Target>();
            try
            {
                // story: logic triggers that wait for the player
                LevelLogic logic = LevelLogic.Instance;
                if (logic != null)
                {
                    LTrigger[] trs = logic.Triggers();
                    if (trs != null)
                        foreach (LTrigger tr in trs)
                        {
                            if (tr == null || !tr.IsEnabled || !tr.gameObject.activeInHierarchy) continue;
                            bool current = logic.currentLogicItem == tr;
                            if (tr.GoOnPressAction != "" && tr.GetComponent<InteractiveItem>() != null)
                            {
                                InteractiveItem ii = tr.GetComponent<InteractiveItem>();
                                list.Add(new Target { Kind = Kind.Story, Name = Loc.T("t_story_use", Names.Interactive(ii)), Obj = tr, Rank = current ? -6 : -5,
                                    Hint = Loc.T("arr_use", GameInfo.ActionButton("Grab")), Radius = 1.0f });
                            }
                            else if (tr.GoOnEnter != "")
                            {
                                bool pass = tr.GoOnPassX;
                                // already passed (triggers that stay switched on after they fired)
                                if (pass && pp.x > tr.transform.position.x + 0.5f) continue;
                                Collider tc = tr.GetComponent<Collider>();
                                if (!pass && Inside(tc, pp)) continue;
                                list.Add(new Target { Kind = Kind.Story, Name = Loc.T("t_story"), Obj = tr, Rank = current ? -6 : -5, PassX = pass, PassXAt = tr.transform.position.x,
                                    Hint = Loc.T("arr_story"), Radius = 1.0f });
                            }
                            else if (tr.GoOnLeave != "" && current)
                            {
                                // goes on when you have walked through: aim behind it
                                Collider tc = tr.GetComponent<Collider>();
                                float end = tc != null ? tc.bounds.max.x + 1f : tr.transform.position.x + 2f;
                                if (pp.x > end) continue;
                                list.Add(new Target { Kind = Kind.Story, Name = Loc.T("t_story"), Obj = tr, Rank = -6, PassX = true, PassXAt = end, Hint = Loc.T("arr_story"), Radius = 1.0f });
                            }
                        }
                }
                // minigames waiting for the heroes
                List<MinigameTrigger> mts = _mgTriggers != null && LevelManager.exists ? _mgTriggers.GetValue(LevelManager.instance) as List<MinigameTrigger> : null;
                if (mts != null)
                    foreach (MinigameTrigger mt in mts)
                    {
                        if (mt == null || !mt.isActiveAndEnabled) continue;
                        string who = "";
                        if (mt.triggerType == MinigameTriggerType.Bud) who = " " + Loc.T("only_bud");
                        else if (mt.triggerType == MinigameTriggerType.Terence) who = " " + Loc.T("only_terence");
                        list.Add(new Target { Kind = Kind.Minigame, Name = Loc.T("t_minigame", Minigames.NameOf(mt.myMinigame)) + who, Obj = mt, Rank = -4,
                            Hint = Loc.T("arr_minigame"), Radius = 1.0f });
                    }
                // over a row of beams (Terence)
                AddCross(me, pp, list);
                // broken bridge: behind the beams it goes on only when Terence has walked a little further
                Minigame_WESTERNBRIDGE wb = Minigames.Active as Minigame_WESTERNBRIDGE;
                if (wb != null && !GameInfo.IsBud(me) && !Busy(me) && me.transform.localPosition.x > 56f && pp.y < 1.5f)
                    list.Add(new Target { Kind = Kind.Story, Name = Loc.T("t_story"), Obj = wb, Rank = -7, PassX = true, PassXAt = pp.x + (64.3f - me.transform.localPosition.x),
                        Hint = Loc.T("arr_story"), Radius = 1f });
                AddLift(me, pp, list);
                Vector3 way;
                if (Puzzles.WayTo(pp, out way)) list.Add(new Target { Kind = Kind.Arrow, Name = Loc.T("t_story"), HasFixed = true, Fixed = way, Rank = -8, Hint = "", Radius = 1.5f });
                if (Puzzles.Current.Length > 0) list.Add(new Target { Kind = Kind.Puzzle, Name = Puzzles.Name(Puzzles.Current), HasFixed = true, Fixed = pp, Rank = -9, Hint = "", Radius = 0f });
                // the game's hand pointing at something
                HUDArrowDirection arrow = UiReader.Arrow;
                if (UiReader.ArrowShown && arrow.target != null)
                {
                    bool dup = false;
                    foreach (Target t in list) if (t.Obj != null && Vector3.Distance(t.Obj.transform.position, arrow.target.position) < 2f) dup = true;
                    if (!dup) list.Add(new Target { Kind = Kind.Arrow, Name = Loc.T("t_arrow"), Obj = arrow.target, Rank = -3, Hint = Loc.T("arr_arrow"), Radius = 1.2f });
                }
                // partner
                Character f = GameInfo.Friend;
                if (f != null && f.gameObject.activeInHierarchy)
                {
                    bool down = GameInfo.IsKo(f);
                    list.Add(new Target { Kind = Kind.Friend, Name = down ? Loc.T("t_friend_down", GameInfo.HeroName(f)) : Loc.T("t_friend", GameInfo.HeroName(f)),
                        Obj = f, Rank = down ? -10 : 5, Hint = down ? Loc.T("arr_friend_down", GameInfo.ActionButton("Grab")) : "", Radius = 2.2f });
                }
                // items
                bool hurt = me.stats.health < me.stats.maxHealth - 0.5f;
                foreach (PickableItem p in Combat.Pickables())
                {
                    if (!Combat.IsOnScreen(p.transform.position) && GameInfo.Flat(pp, p.transform.position) > 30f) continue;
                    bool food = p is PowerupItem;
                    list.Add(new Target { Kind = food ? Kind.Food : Kind.Item, Name = Names.Item(p), Obj = p, Rank = food && hurt ? -1 : 2,
                        Hint = Loc.T("arr_pickup", GameInfo.ActionButton("Grab")), Radius = 1.0f });
                }
                // things to use (ladders, switches)
                foreach (InteractiveItem ii in UnityEngine.Object.FindObjectsOfType<InteractiveItem>())
                {
                    if (ii == null || !ii.isActiveAndEnabled || ii.GetComponent<LTrigger>() != null) continue;
                    bool can = false;
                    try { can = ii.CanInteract(me); } catch { }
                    if (!can) continue;
                    if (Names.GoesOn(ii as DialogItem, me))
                    {
                        // a conversation that starts the next scene (the counter in the saloon)
                        list.Add(new Target { Kind = Kind.Story, Name = Loc.T("t_story_talk"), Obj = ii, Rank = -5,
                            Hint = Loc.T("arr_use", GameInfo.ActionButton("Grab")), Radius = 1.0f });
                        continue;
                    }
                    if (GameInfo.Flat(pp, ii.transform.position) > 30f && !Combat.IsOnScreen(ii.transform.position)) continue;
                    if (!Puzzles.GateClosed && Puzzles.OfGate(ii)) continue;
                    list.Add(new Target { Kind = Kind.Use, Name = Loc.T("t_use", Names.Interactive(ii)), Obj = ii, Rank = Names.IsTalk(ii) ? 5 : 3,
                        Hint = Loc.T("arr_use", GameInfo.ActionButton("Grab")), Radius = 1.0f });
                }
                // jump places
                foreach (JumpableElement je in UnityEngine.Object.FindObjectsOfType<JumpableElement>())
                {
                    if (je == null || !je.isActiveAndEnabled || je.edgeA == null || je.edgeB == null) continue;
                    if (je is ClimbableElement && !me.stats.HasTag(CharacterStats.TAGS.CAN_CLIMB)) continue;
                    if (GameInfo.Flat(pp, je.GetNearestFloorPoint(pp)) > 40f) continue;
                    Vector3 jsp = Climb.StandPoint(je, pp);
                    if (GameInfo.Flat(pp, jsp) > 5f && !Reach(pp, jsp)) continue;
                    bool beam = Climb.IsBeam(je);
                    if (beam && jsp.y + 7.5f < Climb.EdgeAt(je, jsp.z).y - 0.5f) continue; // too high from the ground below
                    list.Add(new Target { Kind = Kind.Jump, Name = beam ? Loc.T("t_beam") : je is ClimbableElement ? Loc.T("t_climb") : Loc.T("t_jump"), Obj = je, Rank = 4,
                        Hint = Loc.T("arr_jump", GameInfo.ActionButton("Grab")), Radius = 0.8f });
                }
                // things to break
                foreach (BreakableItem b in UnityEngine.Object.FindObjectsOfType<BreakableItem>())
                {
                    if (b == null || !b.isActiveAndEnabled || !b.showHint || b.hp <= b.lowestHPLimit) continue;
                    if (GameInfo.Flat(pp, b.transform.position) > 30f) continue;
                    list.Add(new Target { Kind = Kind.Breakable, Name = Names.Breakable(b), Obj = b, Rank = 6,
                        Hint = Loc.T("arr_break", GameInfo.ActionButton("Attack0")), Radius = 1.4f });
                }
                // nearest enemy
                if (Combat.NearestHostile != null)
                    list.Add(new Target { Kind = Kind.Enemy, Name = Loc.T("t_enemy", Names.Enemy(Combat.NearestHostile)), Obj = Combat.NearestHostile, Rank = 7,
                        Hint = Loc.T("arr_enemy"), Radius = 1.8f });
            }
            catch (Exception e) { Log.Error("Navigator.Build", e); }

            list.Sort((a, b) =>
            {
                int r = a.Rank.CompareTo(b.Rank);
                if (r != 0) return r;
                return GameInfo.Flat(pp, Pos(a, pp)).CompareTo(GameInfo.Flat(pp, Pos(b, pp)));
            });
            // keep the chosen target
            Target keep = null;
            if (_sel != null && (_manual || _walk || _guide || _beacon))
                foreach (Target t in list)
                    if (t.Kind == _sel.Kind && ((t.Obj == _sel.Obj && t.Obj != null) || t.Kind == Kind.Enemy)) { keep = t; break; }
            if (keep == null) _manual = false;
            bool lostSel = _sel != null && keep == null;
            _targets = list;
            if (keep != null) { _sel = keep; _index = list.IndexOf(keep); }
            else { _index = 0; _sel = list.Count > 0 ? list[0] : null; }
            // the target of the beacon, the guidance or the guiding is not a target any more (story went on, item taken)
            if ((_walk || _guide) && _routeTarget != null)
            {
                bool found = false;
                foreach (Target t in list) if (t.Kind == _routeTarget.Kind && t.Obj == _routeTarget.Obj) { found = true; break; }
                if (!found && _routeTarget.Kind == Kind.Enemy) foreach (Target t in list) if (t.Kind == Kind.Enemy) { _routeTarget = t; found = true; break; }
                if (!found && _routeTarget.Kind == Kind.Enemy && _routeTarget.Obj != null && Combat.Hostile(_routeTarget.Obj as Character)) found = true;
                if (!found) OnTargetGone();
            }
            else if (_beacon && lostSel)
            {
                Samples.Arrival(0);
                if (_sel != null) Speech.Say(Loc.T("beacon_next", _sel.Name), false);
                else { _beacon = false; Speech.Say(Loc.T("target_gone"), false); }
            }
        }

        private static void OnTargetGone()
        {
            Target old = _routeTarget;
            bool walk = _walk, guide = _guide;
            StopWalk(null);
            _guide = false;
            if (old != null && (old.Kind == Kind.Story || old.Kind == Kind.Minigame || old.Kind == Kind.Arrow))
            {
                Samples.Arrival(0);
                Speech.Say(Loc.T("story_done"), false);
            }
            else if (walk || guide) Speech.Say(Loc.T("target_gone"), false);
        }

        public static void Cycle(int dir)
        {
            Build();
            if (_targets.Count == 0) { Speech.Say(Loc.T("no_targets"), true); return; }
            _index = (_index + dir + _targets.Count) % _targets.Count;
            _sel = _targets[_index];
            _arrivedSaid = false;
            _manual = true;
            SayTarget(true);
            if (_walk || _guide) { _routeTarget = _sel; _nextPlan = 0; }
        }

        public static void SayTarget(bool withPos)
        {
            if (_sel == null) Build();
            Character me = GameInfo.Me;
            if (_sel == null || me == null) { Speech.Say(Loc.T("no_targets"), true); return; }
            if (_sel.Kind == Kind.Puzzle) { Speech.Say(_sel.Name + ". " + Loc.T("pos", _index + 1, _targets.Count), true); return; }
            Vector3 pp = me.transform.position;
            string s = _sel.Name + ", " + GameInfo.Direction(pp, Pos(_sel, pp));
            if (withPos) s += ". " + Loc.T("pos", _index + 1, _targets.Count);
            Speech.Say(s, true);
        }

        /// <summary>Where the story goes on (F3 and right stick left).</summary>
        public static void SayGoal()
        {
            string mg = Minigames.GoalText();
            if (mg != null) { Speech.Say(mg, true); return; }
            if (Puzzles.Current.Length > 0) { Speech.Say(Puzzles.Text(), true); return; }
            Build();
            Character me = GameInfo.Me;
            if (me == null) { Speech.Say(Loc.T("no_targets"), true); return; }
            foreach (Target t in _targets)
                if (t.Kind == Kind.Story || t.Kind == Kind.Minigame || t.Kind == Kind.Arrow)
                {
                    Vector3 pp = me.transform.position;
                    Speech.Say(t.Name + ", " + GameInfo.Direction(pp, Pos(t, pp)), true);
                    return;
                }
            if (Combat.VisibleCount > 0) Speech.Say(Loc.T("goal_fight", Combat.EnemyCountText()), true);
            else Speech.Say(Loc.T("goal_none"), true);
        }

        // ---------------- switches ----------------
        public static void ToggleBeacon()
        {
            _beacon = !_beacon;
            _arrivedSaid = false;
            if (_beacon) { Build(); if (_sel == null) { _beacon = false; Speech.Say(Loc.T("no_targets"), true); return; } }
            Speech.Say(Loc.T(_beacon ? "beacon_on" : "beacon_off"), true);
            if (_beacon) SayTargetQueued();
        }

        private static void SayTargetQueued()
        {
            Character me = GameInfo.Me;
            if (_sel == null || me == null) return;
            Vector3 pp = me.transform.position;
            Speech.Say(_sel.Name + ", " + GameInfo.Direction(pp, Pos(_sel, pp)), false);
        }

        public static void ToggleGuide()
        {
            if (_guide) { _guide = false; _path.Clear(); Speech.Say(Loc.T("guide_off"), true); return; }
            if (_walk) StopWalk(null);
            Build();
            if (_sel == null) { Speech.Say(Loc.T("no_targets"), true); return; }
            if (_sel.Kind == Kind.Puzzle) { Speech.Say(Puzzles.Text(), true); return; }
            _guide = true;
            _routeTarget = _sel;
            _arrivedSaid = false;
            _guideSaidPos = new Vector3(99999, 0, 0);
            _jumpSaid = false;
            _nextPlan = 0;
            Speech.Say(Loc.T("guide_on", _sel.Name), true);
        }

        public static void ToggleWalk()
        {
            if (_walk) { StopWalk(Loc.T("walk_off")); return; }
            Build();
            if (_sel == null) { Speech.Say(Loc.T("no_targets"), true); return; }
            if (Settings.AutoWalkStopForEnemies && _sel.Kind != Kind.Enemy && _sel.Kind != Kind.Friend && Combat.NearestHostileDist < 10f)
            {
                Speech.Say(Loc.T("walk_enemy_no"), true);
                return;
            }
            if (_sel.Kind == Kind.Puzzle) { Puzzles.Solve(); return; }
            _guide = false;
            _walk = true;
            _crossClimbs = 0;
            _routeTarget = _sel;
            _arrivedSaid = false;
            _nextPlan = 0;
            _stuckCount = 0;
            _stuckAt = Time.realtimeSinceStartup;
            Character me = GameInfo.Me;
            _stuckPos = me != null ? me.transform.position : Vector3.zero;
            Speech.Say(Loc.T("walk_on", _sel.Name), true);
            Log.Write("Hinfuehren zu " + _sel.Name + " (" + _sel.Kind + ")");
        }

        public static void StopWalk(string msg)
        {
            bool was = _walk;
            _walk = false;
            _walkVec = Vector3.zero;
            _walkRun = false;
            _pressGrab = false; _pressAttack = false; _smash = null;
            _jumpTryUntil = 0;
            _crossEl = null;
            if (was && msg != null) Speech.Say(msg, true);
        }

        public static bool WalkActive { get { return _walk; } }

        // ---------------- path ----------------
        private static Vector3 Sample(Vector3 p, float dist)
        {
            NavMeshHit h;
            if (NavMesh.SamplePosition(p, out h, dist, NavMesh.AllAreas)) return h.position;
            return p;
        }

        private static float Length(Vector3[] c)
        {
            float l = 0;
            for (int i = 1; i < c.Length; i++) l += Vector3.Distance(c[i - 1], c[i]);
            return l;
        }

        /// <summary>Plans a way to the target. Fills _path, _jumpIndex/_jumpEl when a jump place is needed, _partial when
        /// only part of the way is possible.</summary>
        private static void Plan(Vector3 from, Vector3 to)
        {
            _path.Clear(); _jumpIndex = -1; _jumpEl = null; _partial = false; _wp = 0;
            Vector3 a = Sample(from, 3f), b = Sample(to, 4f);
            NavMeshPath p = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(a, b, NavMesh.AllAreas, p);
            bool offMesh = GameInfo.Flat(b, to) > 1.5f;
            if (ok && p.status == NavMeshPathStatus.PathComplete && p.corners.Length > 0)
            {
                _path.AddRange(p.corners);
                StairsFoot();
                if (offMesh)
                {
                    _partial = true;
                    Log.Write("Wegfinder: Ziel " + GameInfo.V(to) + " liegt neben der begehbaren Flaeche, naechster Punkt " + GameInfo.V(b));
                }
                return;
            }
            // over a jump place: from here to its start, then from its landing to the target
            float best = float.MaxValue;
            Vector3[] b1 = null, b2 = null;
            JumpableElement bestJe = null;
            Character me = GameInfo.Me;
            try
            {
                foreach (JumpableElement je in UnityEngine.Object.FindObjectsOfType<JumpableElement>())
                {
                    if (je == null || !je.isActiveAndEnabled || je.edgeA == null || je.edgeB == null) continue;
                    if (je is ClimbableElement && (me == null || !me.stats.HasTag(CharacterStats.TAGS.CAN_CLIMB))) continue;
                    Vector3 floor = Sample(LevelManager.instance.rayCastManager.GetGroundPointFromPosition(je.GetNearestFloorPoint(a)), 3f);
                    Vector3 roof = Sample(LevelManager.instance.rayCastManager.GetGroundPointFromPosition(je.GetNearestRoofPoint(a)), 3f);
                    NavMeshPath p1 = new NavMeshPath(), p2 = new NavMeshPath();
                    if (!NavMesh.CalculatePath(a, floor, NavMesh.AllAreas, p1) || p1.status != NavMeshPathStatus.PathComplete) continue;
                    if (!NavMesh.CalculatePath(roof, b, NavMesh.AllAreas, p2) || p2.status != NavMeshPathStatus.PathComplete) continue;
                    float len = Length(p1.corners) + Length(p2.corners);
                    if (len < best) { best = len; b1 = p1.corners; b2 = p2.corners; bestJe = je; }
                }
            }
            catch (Exception e) { Log.Error("Plan.Jump", e); }
            if (b1 != null)
            {
                _path.AddRange(b1);
                _jumpIndex = _path.Count - 1;
                _jumpEl = bestJe;
                _path.AddRange(b2);
                Log.Write("Wegfinder: ueber Sprungstelle " + bestJe.name + ", Weg " + best.ToString("F1"));
                return;
            }
            // part of the way
            if (ok && p.corners.Length > 0)
            {
                _path.AddRange(p.corners);
                _partial = true;
                Log.Write("Wegfinder: nur Teilweg bis " + GameInfo.V(p.corners[p.corners.Length - 1]) + " (Ziel " + GameInfo.V(b) + ")");
            }
            else Log.Write("Wegfinder: kein Weg von " + GameInfo.V(a) + " nach " + GameInfo.V(b));
        }

        /// <summary>Stairs: the path cuts the corner at their foot, and the hero gets jammed between the lowest step and the
        /// railing. So start a little in front of them and in the middle of their width.</summary>
        private static void StairsFoot()
        {
            for (int i = 1; i < _path.Count - 1; i++)
            {
                Vector3 c = _path[i], n = _path[i + 1], d = n - c;
                float rise = d.y, flat = GameInfo.Flat(c, n);
                if (rise < 1.5f || flat < 1.5f || c.y - _path[i - 1].y > 1.5f) continue;
                d.y = 0; d.Normalize();
                if (Mathf.Abs(d.x) < 0.7f) continue;
                Vector3 q = Vector3.Lerp(c, n, Mathf.Clamp01(1.5f / flat));
                NavMeshHit h, up, down;
                if (!NavMesh.SamplePosition(q, out h, 1f, NavMesh.AllAreas)) continue;
                bool a = NavMesh.Raycast(h.position, h.position + new Vector3(0, 0, 3f), out up, NavMesh.AllAreas);
                bool b = NavMesh.Raycast(h.position, h.position + new Vector3(0, 0, -3f), out down, NavMesh.AllAreas);
                if (!a || !b) continue; // wide enough
                float mid = (up.position.z + down.position.z) * 0.5f;
                Vector3 foot = new Vector3(c.x - Mathf.Sign(d.x) * 1.3f, _path[i - 1].y, mid);
                if (!NavMesh.SamplePosition(foot, out h, 1f, NavMesh.AllAreas) || GameInfo.Flat(h.position, foot) > 0.4f) continue;
                _path[i] = h.position;
                _path.Insert(i + 1, new Vector3(q.x, q.y, mid));
                return;
            }
        }

        /// <summary>Next waypoint index that is not yet reached.</summary>
        private static void Advance(Vector3 pp)
        {
            while (_wp < _path.Count - 1)
            {
                if (_jumpIndex >= 0 && _wp >= _jumpIndex) break; // the jump must happen first
                Vector3 w = _path[_wp];
                float d = GameInfo.Flat(pp, w);
                if (d < 0.2f) { _wp++; continue; }
                // skip a near corner only when the next one can be walked to in a straight line
                NavMeshHit h;
                if (d < 0.6f && !NavMesh.Raycast(Sample(pp, 1f), _path[_wp + 1], out h, NavMesh.AllAreas)) _wp++;
                else break;
            }
        }

        // ---------------- update ----------------
        public static void Update()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= _nextBuild && GameInfo.InLevel) { _nextBuild = now + 1f; Build(); }
            if (GameInfo.Quiet) { _walkVec = Vector3.zero; _pressGrab = false; return; }
            Character me = GameInfo.Me;
            if (me == null) return;
            Vector3 pp = me.transform.position;

            LadderInfo(me);
            UpdateEdge(me, pp, now);

            if (_walk || _guide) UpdateRoute(me, pp, now);
            else if (_beacon && _sel != null && _sel.Kind != Kind.Puzzle) UpdateBeacon(pp, now);
        }

        // ---------------- crates and barrels that block the way ----------------
        private static BreakableItem _smash;
        private static float _smashSince, _smashHp, _nextSmash;
        private static bool _pressAttack;

        /// <summary>The way ends in front of something breakable that stands between here and the target.</summary>
        /// <summary>Stands in the way: an obstacle for the path finder or a solid body (the panes of glass in the lab carry it on a child).</summary>
        private static bool Blocks(BreakableItem b)
        {
            NavMeshObstacle o = b.GetComponent<NavMeshObstacle>();
            if (o != null && o.enabled) return true;
            foreach (Collider c in b.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && c.gameObject != b.gameObject && c.bounds.size.y > 1.5f) return true;
            return false;
        }

        /// <summary>Middle of its solid body (the object itself can lie metres beside it, like the wall of the plane at the airport).</summary>
        private static Vector3 Body(BreakableItem b)
        {
            foreach (Collider c in b.GetComponentsInChildren<Collider>())
                if (c.enabled && !c.isTrigger && c.gameObject != b.gameObject && c.bounds.size.y > 1.5f) return new Vector3(c.bounds.center.x, b.transform.position.y, c.bounds.center.z);
            return b.transform.position;
        }

        /// <summary>Nothing solid between here and the goal (floor without a path, for example behind a broken pane).</summary>
        private static bool Clear(Vector3 from, Vector3 goal)
        {
            Vector3 v = goal - from; v.y = 0;
            if (v.magnitude > 6f) return false;
            foreach (RaycastHit h in Physics.SphereCastAll(from + Vector3.up * 1.2f, 0.35f, v.normalized, v.magnitude, Physics.AllLayers, QueryTriggerInteraction.Ignore))
                if (h.collider.GetComponentInParent<Character>() == null) return false;
            return true;
        }

        private static BreakableItem InTheWay(Vector3 goal, Vector3 from)
        {
            BreakableItem best = null; float bd = 6f;
            Vector3 dir = goal - from; dir.y = 0;
            foreach (BreakableItem b in UnityEngine.Object.FindObjectsOfType<BreakableItem>())
            {
                if (b == null || !b.isActiveAndEnabled || b.clampHP > b.lowestHPLimit) continue;
                if (_smashed.Contains(b.GetInstanceID()) || !Blocks(b)) continue;
                Vector3 v = Body(b) - from; v.y = 0;
                if (v.magnitude > bd || Vector3.Dot(v, dir) <= 0f) continue;
                bd = v.magnitude; best = b;
            }
            return best;
        }

        private static readonly HashSet<int> _smashed = new HashSet<int>();   // tried without success

        private static bool StartSmash(Target t, Vector3 pp, float now)
        {
            BreakableItem b = InTheWay(Pos(t, pp), pp);
            if (b == null) return false;
            _smash = b; _smashHp = b.hp; _smashSince = now; _nextSmash = 0; _nextPlan = 0;
            Speech.Say(Loc.T("way_smash", Names.Breakable(b)), true);
            Log.Write("Hinfuehren: Weg versperrt durch " + b.name + " bei " + GameInfo.V(b.transform.position) + ", schlage zu");
            return true;
        }

        private static void SmashRoute(Character me, Vector3 pp, float now)
        {
            if (!_walk || _smash == null || !_smash.isActiveAndEnabled || !Blocks(_smash)) { _smash = null; _nextPlan = now + 0.3f; _walkVec = Vector3.zero; return; }
            if (_smash.hp < _smashHp) { _smashHp = _smash.hp; _smashSince = now; } // it gives way
            if (now - _smashSince > 7f)
            {
                _smashed.Add(_smash.GetInstanceID());
                Log.Write("Hinfuehren: " + _smash.name + " geht nicht kaputt, Stelle " + GameInfo.V(pp));
                _smash = null; _nextPlan = 0; return;
            }
            Vector3 bp = Body(_smash), a = _smash.GetNearestAttackPosition(pp);
            _stuckPos = pp; _stuckAt = now;
            float dx = bp.x - pp.x;
            bool line = Mathf.Abs(bp.z - pp.z) < 1.1f && Mathf.Abs(dx) < 3.2f;
            if (GameInfo.Flat(pp, a) < 0.35f || line)
            {
                _walkVec = Vector3.zero;
                if (now >= _nextSmash) { _nextSmash = now + 0.3f; _pressAttack = true; _attackDir = new Vector3(dx < 0 ? -1f : 1f, 0, 0); }
                return;
            }
            if (now >= _nextPlan) { _nextPlan = now + 0.7f; Plan(pp, a); }
            if (_path.Count > 0) { Advance(pp); SetWalk(pp, _wp >= _path.Count - 1 ? a : _path[_wp], false); }
            else SetWalk(pp, a, false);
        }

        private static Vector3 _attackDir;

        // ---------------- freight lift at the scaffolding (Miami): Bud on the lift, Terence at the switch above ----------------
        /// <summary>Terence hangs at the scaffolding on the way to the switch: pull him up.</summary>
        public static bool PullUp { get { return _walk && _routeTarget != null && _routeTarget.Kind == Kind.Lift; } }

        private static bool _liftWait;
        private static float _nextLiftGrab;

        private static void AddLift(Character me, Vector3 pp, List<Target> list)
        {
            LVL_MIAMI_AI_impalcatura l = UnityEngine.Object.FindObjectOfType<LVL_MIAMI_AI_impalcatura>();
            if (l == null || l.posBudMontacarichi == null || Mathf.Abs(l.posBudMontacarichi.position.x - pp.x) > 40f || pp.y > 12f) return;
            bool bud = GameInfo.IsBud(me);
            list.RemoveAll(o => o.Obj is InteractiveItem && o.Obj.name.StartsWith("SWITCH_Montacarichi"));
            list.Add(new Target { Kind = Kind.Lift, Name = Loc.T(bud ? "t_lift" : "t_lift_switch"), Obj = l, Rank = -7, Hint = Loc.T(bud ? "arr_lift" : "arr_lift_switch", GameInfo.ActionButton("Grab")), Radius = 0.3f });
        }

        private static Vector3 LiftGoal(LVL_MIAMI_AI_impalcatura l, Vector3 pp)
        {
            if (GameInfo.IsBud(GameInfo.Me)) return l.posBudMontacarichi.position;
            return pp.y > 4f ? l.posTerenceInterruttore.position : l.posTerenceSalto.position;
        }

        private static void LiftRoute(LVL_MIAMI_AI_impalcatura l, Character me, Vector3 pp, float now)
        {
            if (Busy(me)) { _walkVec = Vector3.zero; _stuckPos = pp; _stuckAt = now; _nextPlan = 0; return; }
            Vector3 goal = LiftGoal(l, pp);
            float d = GameInfo.Flat(pp, goal);
            if (d < 0.25f)
            {
                _walkVec = Vector3.zero; _stuckPos = pp; _stuckAt = now;
                if (now < _nextLiftGrab) return;
                if (pp.y > 4f)
                {
                    // the game starts the lift only while Bud stands on it; pressing the switch without him calls him
                    bool there = l.triggerMontacarichi == null || l.triggerMontacarichi.containsBud;
                    if (!there && !_liftWait) Speech.Say(Loc.T("lift_wait"), true);
                    _liftWait = !there;
                    _nextLiftGrab = now + (there ? 1.5f : 3f); _oneGrab = true;
                    Log.Write("Lastenaufzug: Schalter");
                    return;
                }
                JumpableElement je;
                bool can = me.interactions.HaveISomeJumpableElementAbove(out je);
                _nextLiftGrab = now + 1.5f; _oneGrab = true;
                Log.Write("Lastenaufzug: greife " + (can && je != null ? je.name : "nichts") + " bei " + GameInfo.V(pp));
                return;
            }
            if (now >= _nextPlan) { _nextPlan = now + 0.7f; Plan(pp, goal); if (_path.Count == 0) { StopWalk(Loc.T("walk_noway")); return; } }
            if (_path.Count == 0) return;
            Advance(pp);
            Vector3 wpt = _wp >= _path.Count - 1 ? goal : _path[_wp];
            SetWalk(pp, wpt, false);
            if (Settings.WalkTones && now >= _nextGuideBeep) GuideBeep(pp, wpt, now, 0.55f);
            CheckStuck(me, pp, now);
        }

        // ---------------- ladders ----------------
        private static LadderItem _ladder;
        private static float _hangSince = -1f;
        /// <summary>Hanging on a single edge while guiding: 1 = pull up, -1 = let go.</summary>
        public static float HangDir { get; private set; }
        private static bool _ladderSaid, _onLadder;
        private static float _ladderTry, _ladderGoalY = -999f;

        /// <summary>Height at which the target really lies (starting places on containers and roofs).</summary>
        private static float TrueY(Target t, Vector3 pp)
        {
            try { if ((t.Kind == Kind.Minigame || t.Kind == Kind.Story) && t.Obj != null) return t.Obj.transform.position.y; } catch { }
            return pp.y;
        }

        /// <summary>The target lies much higher or lower and a ladder leads there: that ladder and the place to use it.</summary>
        private static LadderItem LadderStep(Target t, Vector3 pp, out Vector3 stand)
        {
            stand = pp;
            float ty = TrueY(t, pp);
            if (Mathf.Abs(ty - pp.y) < 2.5f) return null;
            bool up = ty > pp.y;
            LadderItem best = null; float bestLen = float.MaxValue;
            foreach (LadderItem l in UnityEngine.Object.FindObjectsOfType<LadderItem>())
            {
                if (l == null || !l.isActiveAndEnabled || l.roof == null || l.interactionPoints == null || l.interactionPoints.Count == 0) continue;
                float bottom = l.interactionPoints[0].position.y, top = l.roof.position.y;
                if (up ? (Mathf.Abs(bottom - pp.y) > 2.5f || top > ty + 3f || top < pp.y + 2f) : (Mathf.Abs(top - pp.y) > 2.5f || bottom < ty - 3f || bottom > pp.y - 2f)) continue;
                Vector3 s = l.GetNearestInteractionPoint(pp);
                NavMeshPath p = new NavMeshPath();
                Vector3 a = Sample(pp, 3f), b = Sample(s, 3f);
                if (!NavMesh.CalculatePath(a, b, NavMesh.AllAreas, p) || p.status != NavMeshPathStatus.PathComplete) continue;
                float len = Length(p.corners);
                if (len < bestLen) { bestLen = len; best = l; stand = s; }
            }
            return best;
        }

        /// <summary>You climb yourself: say once how.</summary>
        private static void LadderInfo(Character me)
        {
            bool on = GameInfo.IsStateOf<CharacterState_LADDER>(me);
            if (on && !_onLadder && !_walk && !Autopilot.On && Settings.Hints) Speech.Say(Loc.T("ladder_on"), true);
            if (!on && _onLadder) { _ladder = null; _ladderGoalY = -999f; _nextPlan = 0; }
            _onLadder = on;
        }

        private static bool Arrived(Target t, Character me, Vector3 pp)
        {
            try
            {
                switch (t.Kind)
                {
                    case Kind.Item:
                    case Kind.Food:
                        {
                            if (!me.interactions.HaveISomePickableItemsAround()) return false;
                            IPickableItem first = me.interactions.GetFirstPickableItem();
                            return first == (IPickableItem)(PickableItem)t.Obj || GameInfo.Flat(pp, t.Obj.transform.position) < 0.8f;
                        }
                    case Kind.Use:
                        {
                            InteractiveItem ii;
                            if (me.interactions.HaveISomeInteractiveItemAround(out ii) && ii == t.Obj) return true;
                            if (GameInfo.Flat(pp, Pos(t, pp)) < 0.6f) { _faceTo = t.Obj.transform.position; return true; }
                            return false;
                        }
                    case Kind.Story:
                        if (t.PassX) return pp.x > t.PassXAt;
                        {
                            InteractiveItem ii;
                            if (t.Obj.GetComponent<InteractiveItem>() != null)
                                return me.interactions.HaveISomeInteractiveItemAround(out ii) && ii == t.Obj.GetComponent<InteractiveItem>();
                            Collider c = t.Obj.GetComponent<Collider>();
                            if (c != null) return Deep(c, pp); // near is not enough, the game reacts only inside
                        }
                        break;
                    case Kind.Minigame:
                        {
                            // the game has noticed the hero at the starting place, or he stands in its middle
                            MinigameTrigger mt = (MinigameTrigger)t.Obj;
                            if (Minigames.HeroReady(mt.myMinigame, me)) return true;
                            return GameInfo.Flat(pp, mt.transform.position) < 0.5f && Mathf.Abs(mt.transform.position.y - pp.y) < 4f;
                        }
                    case Kind.Jump:
                        {
                            JumpableElement je;
                            if (me.interactions.HaveISomeJumpableElementAbove(out je) && je == t.Obj) return true;
                            return GameInfo.Flat(pp, Pos(t, pp)) < 0.2f;
                        }
                    case Kind.Lift:
                        return GameInfo.IsBud(me) && GameInfo.Flat(pp, Pos(t, pp)) < 0.3f;
                    case Kind.Cross:
                        return pp.x >= t.PassXAt && !Busy(me) && me.transform.position.y < Climb.Mid((JumpableElement)t.Obj).y - 4f;
                    case Kind.Enemy:
                        {
                            Vector3 ep = t.Obj.transform.position;
                            return Mathf.Abs(ep.z - pp.z) <= Combat.LineDepth && Mathf.Abs(ep.x - pp.x) < 2.2f;
                        }
                }
                return GameInfo.Flat(pp, Pos(t, pp)) < t.Radius;
            }
            catch { return false; }
        }

        private static void SayArrival(Target t)
        {
            if (_arrivedSaid) return;
            _arrivedSaid = true;
            Samples.Arrival(0);
            string s = Loc.T("arrived", t.Name) + (string.IsNullOrEmpty(t.Hint) ? "" : " " + t.Hint);
            if (t.Kind == Kind.Cross) s = Loc.T("cross_done");
            if (t.Kind == Kind.Minigame)
            {
                MinigameTrigger mt = t.Obj as MinigameTrigger;
                Character me = GameInfo.Me;
                if (mt != null && me != null)
                {
                    bool bud = GameInfo.IsBud(me);
                    if ((mt.triggerType == MinigameTriggerType.Bud && !bud) || (mt.triggerType == MinigameTriggerType.Terence && bud))
                        s = Loc.T("arrived", t.Name) + " " + Loc.T("wrong_hero", GameInfo.ActionButton("Switch"));
                }
            }
            Speech.Say(s, true);
            Log.Write("Angekommen: " + t.Name);
        }

        private static void UpdateBeacon(Vector3 pp, float now)
        {
            if (!_sel.Alive) { _beacon = false; OnTargetGone(); return; }
            Character me = GameInfo.Me;
            if (Arrived(_sel, me, pp))
            {
                SayArrival(_sel);
                return;
            }
            if (_arrivedSaid && GameInfo.Flat(pp, Pos(_sel, pp)) > _sel.Radius + 2f) _arrivedSaid = false;
            if (now < _nextBeep) return;
            if (Settings.AutoWalkStopForEnemies && Combat.NearestHostileDist < 10f && _sel.Kind != Kind.Enemy && _sel.Kind != Kind.Friend) { _nextBeep = now + 0.5f; return; }
            Vector3 tp = Pos(_sel, pp);
            float d = GameInfo.Flat(pp, tp);
            float t = Mathf.Clamp01(d / 60f);
            _nextBeep = now + Mathf.Lerp(0.18f, 1.1f, t);
            Beep(tp.x - pp.x, tp.z - pp.z, _sel.Kind == Kind.Story || _sel.Kind == Kind.Minigame || _sel.Kind == Kind.Arrow ? 2 : 1, 330f);
        }

        /// <summary>Locator tone: side = stereo, higher = further up (stick up), lower = further down.</summary>
        private static void Beep(float dx, float dz, int wave, float basePitch) { Beep(dx, dz, wave, basePitch, 1f); }

        private static void Beep(float dx, float dz, int wave, float basePitch, float vol)
        {
            float pitch = basePitch;
            if (Mathf.Abs(dz) > 1.0f) pitch *= dz > 0 ? Mathf.Lerp(1.15f, 1.9f, Mathf.Clamp01((Mathf.Abs(dz) - 1f) / 8f)) : Mathf.Lerp(0.87f, 0.5f, Mathf.Clamp01((Mathf.Abs(dz) - 1f) / 8f));
            Speech.Tone(Snd.Beacon, pitch, 70, GameInfo.StrongPan(dx), (wave == 2 ? 0.45f : 0.7f) * vol, wave, pitch, 0);
        }

        private static void UpdateRoute(Character me, Vector3 pp, float now)
        {
            Target t = _routeTarget;
            if (t == null || !t.Alive) { OnTargetGone(); return; }
            if (Arrived(t, me, pp))
            {
                bool w = _walk;
                StopWalk(null);
                _guide = false;
                JumpableElement aje;
                if (w && t.Kind == Kind.Jump && Settings.AutoJump && me.interactions.HaveISomeJumpableElementAbove(out aje) && aje == t.Obj)
                {
                    _oneGrab = true;
                    Samples.Arrival(0);
                    Speech.Say(Loc.T("arrived_climb", t.Name), true);
                    Log.Write("Angekommen: " + t.Name + ", greife " + aje.name);
                    return;
                }
                SayArrival(t);
                return;
            }
            if (t.Kind == Kind.Cross) { CrossRoute(t, me, pp, now); return; }
            if (t.Kind == Kind.Lift && _walk) { LiftRoute((LVL_MIAMI_AI_impalcatura)t.Obj, me, pp, now); return; }
            if (GameInfo.IsStateOf<CharacterState_LADDER>(me))
            {
                // on the ladder: stick up or down until the game lets go
                float ty = _ladderGoalY > -900f ? _ladderGoalY : TrueY(t, pp);
                _walkVec = _walk ? new Vector3(0, 0, ty > pp.y ? 1f : -1f) : Vector3.zero;
                _walkRun = false; _stuckPos = pp; _stuckAt = now; _nextPlan = 0;
                return;
            }
            if (_walk && GameInfo.IsStateOf<CharacterState_CLIMB>(me))
            {
                // hanging on an edge: pull up when the way leads over it, else let go
                if (_hangSince < 0f) _hangSince = now;
                ClimbableElement ce = _jumpEl as ClimbableElement;
                bool over = ce != null && _jumpIndex >= 0 && Mathf.Abs(Climb.Mid(ce).x - pp.x) < 3f;
                _walkVec = now - _hangSince > 0.9f ? new Vector3(0, 0, over ? 1f : -1f) : Vector3.zero;
                HangDir = _walkVec.z;
                _walkRun = false; _stuckPos = pp; _stuckAt = now;
                return;
            }
            _hangSince = -1f; HangDir = 0f;
            // enemies first
            if (Settings.AutoWalkStopForEnemies && t.Kind != Kind.Enemy && t.Kind != Kind.Friend && Combat.NearestHostileDist < 10f)
            {
                if (_walk) { StopWalk(Loc.T("walk_enemy_stop")); return; }
                _walkVec = Vector3.zero;
                return; // guided navigation pauses
            }
            if (_smash != null) { SmashRoute(me, pp, now); return; }
            bool inAir = GameInfo.IsStateOf<CharacterState_JUMP>(me) || GameInfo.IsStateOf<CharacterState_CLIMB>(me);
            if (now >= _nextPlan && !inAir && !(_jumpIndex >= 0 && _wp >= _jumpIndex))
            {
                _nextPlan = now + 1.0f;
                JumpableElement oldJump = _jumpEl;
                Vector3 goalPos;
                LadderItem ladder = LadderStep(t, pp, out goalPos);
                if (ladder != _ladder) { _ladder = ladder; _ladderSaid = false; if (ladder != null) Log.Write("Wegfinder: ueber Leiter " + ladder.name + " bei " + GameInfo.V(goalPos)); }
                Plan(pp, ladder != null ? goalPos : Pos(t, pp));
                if (_jumpEl != oldJump) _jumpSaid = false;
                if (_path.Count == 0)
                {
                    if (_walk) StopWalk(Loc.T("walk_noway"));
                    else { _guide = false; Speech.Say(Loc.T("walk_noway"), true); }
                    return;
                }
            }
            if (_path.Count == 0) return;
            if (_ladder != null)
            {
                InteractiveItem near;
                if (me.interactions.HaveISomeInteractiveItemAround(out near) && near == _ladder)
                {
                    bool up = _ladder.roof.position.y > pp.y + 1f;
                    if (!_ladderSaid)
                    {
                        _ladderSaid = true;
                        Speech.Say(_walk ? Loc.T(up ? "ladder_up" : "ladder_down") : Loc.T(up ? "ladder_hint_up" : "ladder_hint_down", GameInfo.ActionButton("Grab")), true);
                    }
                    _stuckPos = pp; _stuckAt = now;
                    if (_walk && now > _ladderTry)
                    {
                        _ladderTry = now + 1.0f;
                        _ladderGoalY = up ? _ladder.roof.position.y + 50f : pp.y - 50f;
                        _oneGrab = true;
                        Log.Write("Hinfuehren: Leiter " + _ladder.name);
                    }
                    if (_walk) { _walkVec = Vector3.zero; return; }
                }
            }
            Advance(pp);
            Vector3 wpt = _path[Mathf.Min(_wp, _path.Count - 1)];
            bool atJump = _jumpIndex >= 0 && _wp >= _jumpIndex && _wp <= _jumpIndex;
            if (atJump && _jumpEl != null)
            {
                // walk towards the edge until the game offers the jump, then press grab
                Vector3 edge = Vector3.Lerp(_jumpEl.edgeA.position, _jumpEl.edgeB.position,
                    Mathf.Clamp01((pp.z - _jumpEl.edgeA.position.z) / Mathf.Max(0.01f, _jumpEl.edgeB.position.z - _jumpEl.edgeA.position.z)));
                JumpableElement je;
                bool canJump = me.interactions.HaveISomeJumpableElementAbove(out je) && je != null;
                if (_guide && GameInfo.Flat(pp, wpt) < 2f && !_jumpSaid)
                {
                    _jumpSaid = true;
                    Speech.Say(Loc.T("guide_jump", GameInfo.ActionButton("Grab")), true);
                }
                if (canJump)
                {
                    if (_guide && now >= _nextGuideBeep) { _nextGuideBeep = now + 0.3f; Samples.JumpSpot(0); }
                    if (_walk && Settings.AutoJump && !_pressGrab && now > _jumpTryUntil)
                    {
                        _pressGrab = true;
                        _jumpTryUntil = now + 1.2f;
                        Log.Write("Hinfuehren: Sprung an " + je.name);
                    }
                    _walkVec = Vector3.zero;
                }
                else
                {
                    Vector3 goal = GameInfo.Flat(pp, wpt) > 0.6f ? wpt : edge;
                    SetWalk(pp, goal, false);
                }
                // landed on the other side: continue after the jump
                if (_path.Count > _jumpIndex + 1 && GameInfo.Flat(pp, _path[_jumpIndex + 1]) < 2.5f && !GameInfo.IsStateOf<CharacterState_JUMP>(me))
                {
                    _wp = _jumpIndex + 1;
                    _jumpIndex = -1;
                    _nextPlan = now + 0.5f;
                }
                if ((_guide || (_walk && Settings.WalkTones)) && !canJump && now >= _nextGuideBeep) GuideBeep(pp, GameInfo.Flat(pp, wpt) > 0.6f ? wpt : edge, now, _guide ? 1f : 0.55f);
                CheckStuck(me, pp, now);
                return;
            }

            if (_guide)
            {
                if (_wp > 0 && GameInfo.Flat(wpt, _guideSaidPos) > 1.5f)
                {
                    _guideSaidPos = wpt;
                    bool last = _wp >= _path.Count - 1;
                    string dir = GameInfo.Direction(pp, wpt);
                    BreakableItem way = last && _partial ? InTheWay(Pos(t, pp), wpt) : null;
                    if (way != null) Speech.Say(Loc.T("way_blocked", Names.Breakable(way), GameInfo.Direction(pp, way.transform.position), GameInfo.ActionButton("Attack0")), true);
                    else if (last && _partial) Speech.Say(Loc.T("guide_partial", dir), true);
                    else Speech.Say(last ? Loc.T("guide_last", dir) : dir, true);
                }
                if (now >= _nextGuideBeep) GuideBeep(pp, wpt, now, 1f);
            }
            if (_walk && Settings.WalkTones && now >= _nextGuideBeep) GuideBeep(pp, wpt, now, 0.55f);
            if (_walk)
            {
                bool longWay = Mathf.Abs(wpt.x - pp.x) > 4f && Mathf.Abs(wpt.z - pp.z) < Mathf.Abs(wpt.x - pp.x) * 0.5f && GameInfo.Flat(pp, Pos(t, pp)) > 7f;
                SetWalk(pp, wpt, Settings.WalkRun && longWay && t.Kind != Kind.Item && t.Kind != Kind.Food);
                if (_partial && _wp >= _path.Count - 1 && GameInfo.Flat(pp, wpt) < 0.8f)
                {
                    if (StartSmash(t, pp, now)) return;
                    if (t.PassX && Clear(pp, Pos(t, pp)))
                    {
                        _path.Clear(); _path.Add(Pos(t, pp)); _wp = 0; _jumpIndex = -1; _partial = false; _nextPlan = now + 5f;
                        Log.Write("Hinfuehren: kein Weg im Wegenetz, aber frei: geradeaus bis " + GameInfo.V(_path[0]));
                        return;
                    }
                    if (LockedOut(t, me, pp, now)) return;
                    StopWalk(Loc.T("walk_partial", GameInfo.Direction(pp, Pos(t, pp))) + NearHint(t, pp));
                    return;
                }
                CheckStuck(me, pp, now);
            }
        }

        /// <summary>A skipped scene can leave one hero in front of a door that has closed (lift in the laboratory). When the
        /// partner beside you can reach the goal and you cannot, you are put next to him.</summary>
        private static bool LockedOut(Target t, Character me, Vector3 pp, float now)
        {
            Character f = GameInfo.Friend;
            if (t.Kind != Kind.Story || Minigames.Active != null || f == null || GameInfo.IsKo(f)) return false;
            Vector3 fp = f.transform.position;
            if (GameInfo.Flat(pp, fp) > 12f || Mathf.Abs(fp.y - pp.y) > 1f) return false;
            Vector3 goal = Sample(Pos(t, fp), 4f), a = Sample(fp, 2f);
            NavMeshPath p = new NavMeshPath();
            if (GameInfo.Flat(goal, Pos(t, fp)) > 1.5f || !NavMesh.CalculatePath(a, goal, NavMesh.AllAreas, p) || p.status != NavMeshPathStatus.PathComplete) return false;
            if (NavMesh.CalculatePath(Sample(pp, 2f), a, NavMesh.AllAreas, p) && p.status == NavMeshPathStatus.PathComplete) return false;
            NavMeshHit h;
            Vector3 to = NavMesh.SamplePosition(fp + new Vector3(0, 0, -1f), out h, 0.6f, NavMesh.AllAreas) ? h.position : a;
            me.navMeshAgent.enabled = false;
            me.transform.position = to;
            me.navMeshAgent.enabled = true;
            _nextPlan = now + 0.3f; _path.Clear(); _walkVec = Vector3.zero;
            Speech.Say(Loc.T("locked_out", GameInfo.HeroName(f)), true);
            Log.Write("Ausgesperrt bei " + GameInfo.V(pp) + ", neben den Partner gestellt: " + GameInfo.V(to));
            return true;
        }

        private static void GuideBeep(Vector3 pp, Vector3 wpt, float now, float vol)
        {
            float d = GameInfo.Flat(pp, wpt);
            _nextGuideBeep = now + (d < 6f ? 0.25f : 0.45f);
            Beep(wpt.x - pp.x, wpt.z - pp.z, 0, 520f, vol);
        }

        private static void SetWalk(Vector3 pp, Vector3 goal, bool run)
        {
            Vector3 v = goal - pp; v.y = 0;
            if (v.magnitude < 0.05f) { _walkVec = Vector3.zero; return; }
            // the game moves in depth at half speed: steer twice as much in depth to walk the straight line
            v.z *= 2f;
            _walkVec = v.normalized;
            _walkRun = run;
        }

        private static void CheckStuck(Character me, Vector3 pp, float now)
        {
            if (!_walk) return;
            if (Vector3.Distance(pp, _stuckPos) > 0.6f) { _stuckPos = pp; _stuckAt = now; return; }
            if (now - _stuckAt < 2.2f) return;
            _stuckAt = now;
            _stuckCount++;
            // held by the screen border (fight area not finished yet)
            if (AtScreenBorder(me, _walkVec))
            {
                StopWalk(Combat.FightPending ? Loc.T("border_enemies") : Loc.T("border_wait"));
                return;
            }
            Log.Write("Hinfuehren haengt bei " + GameInfo.V(pp) + " (" + _stuckCount + ". Mal), Ziel " + GameInfo.V(Pos(_routeTarget, pp)) + ", " + StuckInfo(me, pp));
            float dt = GameInfo.Flat(pp, Pos(_routeTarget, pp));
            if (dt < 4f || _stuckCount >= 2) { StopWalk(Loc.T("walk_stuck_dir", GameInfo.Direction(pp, Pos(_routeTarget, pp))) + NearHint(_routeTarget, pp)); return; }
            _nextPlan = 0;
        }

        /// <summary>Why the hero does not move: state, place on the screen, edge of the walkable area, way points.</summary>
        private static string StuckInfo(Character me, Vector3 pp)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder();
            try
            {
                sb.Append("Zustand ").Append(me.stateMachine.currentState.GetType().Name);
                sb.Append(", Richtung ").Append(GameInfo.V(_walkVec));
                Vector3 v = CameraManager.instance.gameCamera.WorldToViewportPoint(pp);
                sb.Append(", Bildschirm x ").Append(v.x.ToString("F2")).Append(" y ").Append(v.y.ToString("F2"));
                NavMeshHit h;
                if (NavMesh.Raycast(pp, pp + _walkVec * 1.5f, out h, NavMesh.AllAreas)) sb.Append(", NavMesh-Rand bei ").Append(GameInfo.V(h.position));
                else sb.Append(", NavMesh frei");
                sb.Append(", Weg ").Append(_path.Count).Append(" Punkte, bei ").Append(_wp);
                if (_path.Count > 0) sb.Append(" (").Append(GameInfo.V(_path[Mathf.Min(_wp, _path.Count - 1)])).Append(")");
            }
            catch (Exception e) { sb.Append(" Fehler ").Append(e.Message); }
            return sb.ToString();
        }

        /// <summary>What to do when you stand close to a target that the walk cannot reach exactly.</summary>
        private static string NearHint(Target t, Vector3 pp)
        {
            if (t == null || GameInfo.Flat(pp, Pos(t, pp)) > 5f || string.IsNullOrEmpty(t.Hint)) return "";
            return " " + Loc.T("near_hint", t.Hint);
        }

        /// <summary>True when the hero stands at the edge of the screen in the direction he wants to go (the camera does
        /// not follow until the fight area is cleared).</summary>
        public static bool AtScreenBorder(Character me, Vector3 dir)
        {
            try
            {
                Camera cam = CameraManager.instance.gameCamera;
                Vector3 v = cam.WorldToViewportPoint(me.transform.position);
                if (dir.x > 0.3f && v.x > 0.93f) return true;
                if (dir.x < -0.3f && v.x < 0.07f) return true;
            }
            catch { }
            return false;
        }

        // ---------------- over a row of beams (Terence climbs and swings) ----------------
        private static bool Busy(Character me)
        {
            return GameInfo.IsStateOf<CharacterState_CLIMB>(me) || GameInfo.IsStateOf<CharacterState_JUMP>(me) || GameInfo.IsStateOf<CharacterState_FALL>(me);
        }

        /// <summary>The goal can be walked to from the start over the navigation mesh, on the same height.</summary>
        private static bool Reach(Vector3 from, Vector3 goal)
        {
            try
            {
                Vector3 a = Sample(from, 2f);
                if (Mathf.Abs(goal.y - a.y) > 1.0f) return false;
                NavMeshHit h;
                if (!NavMesh.SamplePosition(goal, out h, 1.2f, NavMesh.AllAreas)) return false;
                if (Mathf.Abs(h.position.y - goal.y) > 0.8f || GameInfo.Flat(h.position, goal) > 0.7f) return false;
                NavMeshPath p = new NavMeshPath();
                return NavMesh.CalculatePath(a, h.position, NavMesh.AllAreas, p) && p.status == NavMeshPathStatus.PathComplete;
            }
            catch { return false; }
        }

        /// <summary>Diagnostics: which places left and right of the hero lie on his walkable area.</summary>
        public static string ReachLine(Vector3 pp)
        {
            System.Text.StringBuilder sb = new System.Text.StringBuilder("begehbar:");
            try
            {
                Vector3 a = Sample(pp, 2f);
                sb.Append(" start ").Append(GameInfo.V(a));
                for (int dx = -8; dx <= 14; dx += 2)
                {
                    NavMeshHit h;
                    Vector3 q = new Vector3(pp.x + dx, pp.y, pp.z);
                    if (!NavMesh.SamplePosition(q, out h, 3f, NavMesh.AllAreas)) { sb.Append(" ").Append(dx).Append(":-"); continue; }
                    NavMeshPath p = new NavMeshPath();
                    bool ok = NavMesh.CalculatePath(a, h.position, NavMesh.AllAreas, p) && p.status == NavMeshPathStatus.PathComplete;
                    sb.Append(" ").Append(dx).Append(ok ? ":ja" : ":nein").Append("(y").Append(h.position.y.ToString("F1")).Append(")");
                }
            }
            catch (Exception e) { sb.Append(" Fehler ").Append(e.Message); }
            return sb.ToString();
        }

        public static bool CrossAvailable
        {
            get { foreach (Target t in _targets) if (t.Kind == Kind.Cross) return true; return false; }
        }

        /// <summary>Next climbing place on the way over the beams: a beam you can grab from where you can walk to (the
        /// last one first), otherwise a low climbing place (barrel, post) that leads up.</summary>
        private static JumpableElement CrossStep(Vector3 pp, List<ClimbableElement> chain, out Vector3 stand)
        {
            stand = pp;
            if (chain == null || chain.Count == 0) return null;
            for (int i = chain.Count - 1; i >= 0; i--)
            {
                ClimbableElement b = chain[i];
                Vector3 sp = Climb.StandPoint(b, pp);
                if (sp.y + 7.5f < Climb.EdgeAt(b, sp.z).y - 0.5f) continue;
                foreach (Vector3 c in Climb.StandCandidates(b, pp)) if (Reach(pp, c)) { stand = c; return b; }
            }
            float x0 = Climb.Mid(chain[0]).x - 6f, x1 = Climb.Mid(chain[chain.Count - 1]).x + 1f;
            JumpableElement best = null; float bestScore = float.MaxValue;
            foreach (ClimbableElement c in UnityEngine.Object.FindObjectsOfType<ClimbableElement>())
            {
                if (c == null || !c.isActiveAndEnabled || c.edgeA == null || c.edgeB == null || chain.Contains(c)) continue;
                Vector3 m = Climb.Mid(c);
                if (m.x < x0 || m.x > x1 || Climb.IsBeam(c)) continue;
                if (c.GetNearestRoofPoint(pp).y < pp.y + 1f) continue; // must lead upwards
                Vector3 sp = Vector3.zero; bool ok = false;
                foreach (Vector3 cand in Climb.StandCandidates(c, pp)) if (Reach(pp, cand)) { sp = cand; ok = true; break; }
                if (!ok) continue;
                float score = Mathf.Abs(sp.x - pp.x) + (m.x < pp.x - 1.5f ? 20f : 0f);
                if (score < bestScore) { bestScore = score; best = c; stand = sp; }
            }
            return best;
        }

        /// <summary>Target "over the beams" while Terence can climb and a row of at least two beams lies ahead.</summary>
        private static void AddCross(Character me, Vector3 pp, List<Target> list)
        {
            if (!me.stats.HasTag(CharacterStats.TAGS.CAN_CLIMB)) return;
            List<ClimbableElement> seen = new List<ClimbableElement>();
            foreach (ClimbableElement c in UnityEngine.Object.FindObjectsOfType<ClimbableElement>())
            {
                if (c == null || !c.isActiveAndEnabled || c.edgeA == null || c.edgeB == null || seen.Contains(c)) continue;
                if (Mathf.Abs(Climb.Mid(c).x - pp.x) > 30f || !Climb.IsBeam(c)) continue;
                List<ClimbableElement> chain = Climb.Chain(c);
                seen.AddRange(chain);
                if (chain.Count < 2) continue;
                float first = Climb.Mid(chain[0]).x, last = Climb.Mid(chain[chain.Count - 1]).x;
                if (pp.x > last + 1f || pp.x < first - 25f) continue;
                bool onWay = Busy(me) || (_walk && _routeTarget != null && _routeTarget.Kind == Kind.Cross && _routeTarget.Obj == chain[0]);
                Vector3 sp;
                if (!onWay && CrossStep(pp, chain, out sp) == null) continue;
                list.Add(new Target { Kind = Kind.Cross, Name = Loc.T("t_cross"), Obj = chain[0], Rank = -7, PassX = true, PassXAt = last + 1.5f,
                    Fixed = new Vector3(last + 3f, pp.y, Climb.Mid(chain[chain.Count - 1]).z), HasFixed = true, Hint = "", Radius = 1f });
            }
        }

        private static void CrossRoute(Target t, Character me, Vector3 pp, float now)
        {
            if (Busy(me))
            {
                if (Climb.Hanging) _crossClimbs = 0;
                if (Climb.Hanging && Settings.SwingHelp != 2) { StopWalk(Loc.T("cross_swing_self", GameInfo.ActionButton("Grab"))); return; }
                _walkVec = Vector3.zero; _stuckPos = pp; _stuckAt = now; _nextPlan = 0; return;
            }
            JumpableElement je;
            if (me.interactions.HaveISomeJumpableElementAbove(out je) && je is ClimbableElement)
            {
                _walkVec = Vector3.zero;
                if (now > _jumpTryUntil)
                {
                    if (!Climb.IsBeam(je) && ++_crossClimbs > 4)
                    {
                        // up and down again without reaching a beam: do not climb for ever
                        Log.Write("Ueberqueren: abgebrochen nach " + (_crossClimbs - 1) + " Kletterversuchen bei " + GameInfo.V(pp));
                        _crossClimbs = 0;
                        StopWalk(Loc.T("cross_loop", GameInfo.ActionButton("Grab")));
                        return;
                    }
                    _pressGrab = true;
                    _jumpTryUntil = now + 1.0f;
                    Log.Write("Ueberqueren: greife " + je.name + " bei " + GameInfo.V(pp));
                }
                _stuckPos = pp; _stuckAt = now;
                return;
            }
            List<ClimbableElement> chain = Climb.Chain((ClimbableElement)t.Obj);
            if (now >= _nextPlan || _crossEl == null)
            {
                _nextPlan = now + 0.7f;
                Vector3 sp;
                JumpableElement el = CrossStep(pp, chain, out sp);
                if (el == null)
                {
                    // standing on a barrel or post below a beam that is a bit to the right: walk right and grab, like the game's helper
                    foreach (ClimbableElement b in chain)
                    {
                        Vector3 e = Climb.EdgeAt(b, pp.z);
                        if (e.x > pp.x - 0.5f && e.x - pp.x < 3f && pp.y + 7.5f >= e.y - 0.5f)
                        {
                            _walkVec = new Vector3(1f, 0f, 0f);
                            if (now > _nextCrossGrab) { _nextCrossGrab = now + 0.2f; _pressGrab = true; }
                            if (_crossEl != b) { _crossEl = b; _crossGoal = new Vector3(e.x, pp.y, e.z); Log.Write("Ueberqueren: nach rechts und greifen, Balken " + b.name); }
                            _nextPlan = now + 0.2f;
                            CheckStuck(me, pp, now);
                            return;
                        }
                    }
                    Log.Write("Ueberqueren: kein naechster Schritt bei " + GameInfo.V(pp) + ", " + ReachLine(pp));
                    StopWalk(Loc.T("cross_noway"));
                    return;
                }
                if (el != _crossEl)
                {
                    _crossEl = el;
                    _stuckCount = 0;
                    Log.Write("Ueberqueren: naechster Schritt " + el.name + " (" + (Climb.IsBeam(el) ? "Balken" : "Kletterstelle") + "), Stelle " + GameInfo.V(sp));
                    if (Climb.IsBeam(el)) Speech.Say(Loc.T("cross_to_beam"), true);
                    else if (GameInfo.Flat(pp, sp) > 1.5f) Speech.Say(Loc.T("cross_to_climb", GameInfo.Direction(pp, sp)), true);
                }
                _crossGoal = sp;
                Plan(pp, sp);
                if (_path.Count == 0) { StopWalk(Loc.T("cross_noway")); return; }
            }
            if (_path.Count == 0) return;
            Advance(pp);
            bool lastWp = _wp >= _path.Count - 1;
            Vector3 wpt = lastWp ? _crossGoal : _path[_wp];
            if (lastWp && GameInfo.Flat(pp, _crossGoal) < 0.3f && _crossEl != null)
            {
                // at the place but the game does not offer the climb yet: step onto the edge line, after a while start the
                // climb directly when standing at the game's start point
                if (_crossAtSince < 0) _crossAtSince = now;
                Vector3 e = Climb.EdgeAt(_crossEl, pp.z); e.y = pp.y;
                wpt = e;
                Vector3 f = _crossEl.GetNearestFloorPoint(pp);
                if (now - _crossAtSince > 1.5f && GameInfo.Flat(pp, f) < 1.8f && _crossEl is ClimbableElement)
                {
                    _crossAtSince = -1f;
                    _walkVec = Vector3.zero;
                    if (Climb.ForceClimb(me, (ClimbableElement)_crossEl)) return;
                }
            }
            else _crossAtSince = -1f;
            SetWalk(pp, wpt, false);
            if (Settings.WalkTones && now >= _nextGuideBeep) GuideBeep(pp, wpt, now, 0.55f);
            CheckStuck(me, pp, now);
        }

        // ---------------- input of the hero (Input_PLAYER.Update postfix) ----------------
        private static readonly FieldInfo _aiField = AccessTools.Field(typeof(Input_PLAYER), "_currentAI");
        private static Vector3 _faceTo = Vector3.zero;
        private static int _faceFrames;

        public static void ApplyInput(Input_PLAYER ip)
        {
            try
            {
                Character me = GameInfo.Me;
                if (me == null || me.commander == null || !object.ReferenceEquals(me.commander.input, ip)) return;
                if (_aiField != null && _aiField.GetValue(ip) != null) return;
                if (Climb.Apply(ip, me)) return;
                if (_oneGrab)
                {
                    _oneGrab = false;
                    if (ip._state.moveVector.magnitude < 0.35f) { ip._state.grab = InputState.ButtonState.DOWN; ip._state.moveVector = Vector3.zero; }
                    return;
                }
                if (!_walk && _faceTo == Vector3.zero) return;
                if (!_walk)
                {
                    // turn towards the object after arriving (the game offers an interaction only when you face it)
                    Vector3 dir = _faceTo - me.transform.position; dir.y = 0;
                    if (ip._state.moveVector.magnitude < 0.2f && dir.magnitude > 0.05f) ip._state.lookVector = dir.normalized;
                    if (++_faceFrames > 3) { _faceTo = Vector3.zero; _faceFrames = 0; }
                    return;
                }
                if (_aiField != null && _aiField.GetValue(ip) != null) return;
                InputState s = ip._state;
                // own stick movement ends the guiding
                if (s.moveVector.magnitude > 0.35f) { StopWalk(Loc.T("walk_user")); return; }
                if (GameInfo.Quiet) return;
                if (_pressAttack) { _pressAttack = false; s.moveVector = Vector3.zero; s.lookVector = _attackDir; s.attack0 = InputState.ButtonState.DOWN; return; }
                s.moveVector = _walkVec;
                if (_walkVec.sqrMagnitude > 0.01f) s.lookVector = _walkVec;
                if (_walkRun && _walkVec.sqrMagnitude > 0.01f) s.run = InputState.ButtonState.PRESSING;
                if (_pressGrab) { s.grab = InputState.ButtonState.DOWN; _pressGrab = false; }
            }
            catch (Exception e) { Log.Error("ApplyInput", e); }
        }

        // ---------------- walking against the edge ----------------
        private static Vector3 _edgeLastPos;
        private static float _edgeSince = -1f;
        private static float _nextEdgeTone;
        private static readonly Dictionary<int, float> _edgeSaid = new Dictionary<int, float>();

        private static void UpdateEdge(Character me, Vector3 pp, float now)
        {
            if (!Settings.DeadEnd || _walk) { _edgeSince = -1; return; }
            Vector3 mv = Vector3.zero;
            try { mv = me.commander.input.state.moveVector; } catch { }
            bool walking = GameInfo.IsStateOf<CharacterState_WALK>(me);
            if (mv.magnitude < 0.5f || !walking) { _edgeSince = -1; _edgeLastPos = pp; return; }
            if (Vector3.Distance(pp, _edgeLastPos) > 0.08f) { _edgeLastPos = pp; _edgeSince = now; return; }
            if (_edgeSince < 0) { _edgeSince = now; return; }
            if (now - _edgeSince < 0.3f || now < _nextEdgeTone) return;
            _nextEdgeTone = now + 0.8f;
            if (AtScreenBorder(me, mv))
            {
                Samples.Border(0);
                SayEdgeOnce(-1, Combat.FightPending ? Loc.T("border_enemies") : Loc.T("border_wait"), now);
                return;
            }
            float pan = Mathf.Abs(mv.x) > 0.3f ? Mathf.Sign(mv.x) * 0.8f : 0f;
            Speech.Tone(Snd.Wall, 90, 160, pan, 0.8f, 3, 90, 0);
            int cell = Mathf.RoundToInt(pp.x / 4f) * 1000 + Mathf.RoundToInt(pp.z / 4f);
            string dir = Mathf.Abs(mv.x) >= Mathf.Abs(mv.z) ? Loc.T(mv.x > 0 ? "dir_right" : "dir_left") : Loc.T(mv.z > 0 ? "dir_up" : "dir_down");
            SayEdgeOnce(cell, Loc.T("edge", dir), now);
        }

        private static void SayEdgeOnce(int key, string s, float now)
        {
            float t;
            if (_edgeSaid.TryGetValue(key, out t) && now - t < 15f) return;
            _edgeSaid[key] = now;
            Speech.Say(s, false);
        }

        /// <summary>Shift+F5: what is around (targets with directions).</summary>
        public static void Describe()
        {
            Build();
            Character me = GameInfo.Me;
            if (me == null || _targets.Count == 0) { Speech.Say(Loc.T("no_targets"), true); return; }
            Vector3 pp = me.transform.position;
            List<string> parts = new List<string>();
            foreach (Target t in _targets)
            {
                if (parts.Count >= 8) break;
                parts.Add(t.Name + " " + GameInfo.Direction(pp, Pos(t, pp)));
            }
            Speech.Say(string.Join(". ", parts.ToArray()), true);
        }

        /// <summary>Ctrl+F12: everything of interest in the level for development.</summary>
        public static void Protocol()
        {
            try
            {
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                Character me = GameInfo.Me;
                Vector3 pp = me != null ? me.transform.position : Vector3.zero;
                sb.Append("Szene ").Append(GameInfo.SceneName).Append(" ").Append(DateTime.Now.ToString("HH:mm:ss")).Append("\r\n");
                sb.Append("Spieler ").Append(me != null ? me.name : "-").Append(" ").Append(GameInfo.V(pp)).Append(" Zustand ").Append(me != null && me.stateMachine != null ? me.stateMachine.currentState.GetType().Name : "-").Append("\r\n");
                sb.Append("Logik: aktuell ").Append(LevelLogic.currentLogicItemName).Append(", Checkpoint ").Append(LevelLogic.currentCheckpoint).Append("\r\n");
                if (LevelLogic.Instance != null && LevelLogic.Instance.Triggers() != null)
                    foreach (LTrigger tr in LevelLogic.Instance.Triggers())
                        if (tr != null) sb.Append("Trigger ").Append(tr.name).Append(" an ").Append(tr.IsEnabled).Append(" aktiv ").Append(tr.gameObject.activeInHierarchy)
                            .Append(" pos ").Append(GameInfo.V(tr.transform.position)).Append(" Enter ").Append(tr.GoOnEnter).Append(" PassX ").Append(tr.GoOnPassX)
                            .Append(" Aktion ").Append(tr.GoOnPressAction).Append(" Leave ").Append(tr.GoOnLeave).Append("\r\n");
                foreach (Target t in _targets) sb.Append("Ziel ").Append(t.Kind).Append(" ").Append(t.Name).Append(" ").Append(GameInfo.V(Pos(t, pp))).Append("\r\n");
                foreach (Character e in Combat.Enemies())
                    sb.Append("Gegner ").Append(e.name).Append(" ").Append(GameInfo.V(e.transform.position)).Append(" HP ").Append(e.stats.health).Append("/").Append(e.stats.maxHealth)
                      .Append(" Zustand ").Append(e.stateMachine != null && e.stateMachine.currentState != null ? e.stateMachine.currentState.GetType().Name : "-").Append(" im Bild ").Append(e.IsInView()).Append("\r\n");
                foreach (JumpableElement je in UnityEngine.Object.FindObjectsOfType<JumpableElement>())
                    if (je.edgeA != null && je.edgeB != null)
                        sb.Append("Sprungstelle ").Append(je.GetType().Name).Append(" ").Append(je.name).Append(" A ").Append(GameInfo.V(je.edgeA.position)).Append(" B ").Append(GameInfo.V(je.edgeB.position)).Append("\r\n");
                NavMeshTriangulation tri = NavMesh.CalculateTriangulation();
                sb.Append("Navmesh: ").Append(tri.vertices.Length).Append(" Punkte, ").Append(tri.indices.Length / 3).Append(" Dreiecke\r\n");
                string f = System.IO.Path.Combine(Mod.ProtoDir, "szene_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".txt");
                System.IO.File.WriteAllText(f, sb.ToString(), new System.Text.UTF8Encoding(false));
                Speech.Say(Loc.T("protocol_saved"), true);
            }
            catch (Exception e) { Log.Error("Protocol", e); }
        }
    }
}
