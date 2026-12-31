using System;
using System.Collections.Generic;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Minigames: start and end, a short explanation where known, the big button prompts (HUDButtonMG) and the
    /// symbols of the beer and sausages game. Everything else of a minigame is written to the log for later versions.</summary>
    public static class Minigames
    {
        private static LMinigame _cur;
        private static float _startedAt;
        private static bool _waiting;
        private static readonly Dictionary<int, bool> _mgShown = new Dictionary<int, bool>();
        private static float _nextPoll;
        private static string _lastPrompt = "";
        private static float _lastPromptAt;

        private static readonly System.Reflection.FieldInfo _isleOn = HarmonyLib.AccessTools.Field(typeof(LMinigame), "_entered");

        /// <summary>The running minigame. The island boss does not register itself with the game (LMinigame.current).</summary>
        public static LMinigame Active
        {
            get
            {
                LMinigame m = LMinigame.current;
                if (m is Minigame_BUMPERCARS)
                {
                    // the game never signs this one off: it is over when the story stands somewhere else
                    LevelLogic l = LevelLogic.Instance;
                    if (l != null && l.currentLogicItem != null && l.currentLogicItem != (LogicItem)m) m = null;
                }
                if (m != null) return m;
                Minigame_LVL_ISLEBOSS b = Minigame_LVL_ISLEBOSS.instance;
                if (b != null && b.gameObject.activeInHierarchy && (bool)_isleOn.GetValue(b)) return b;
                return null;
            }
        }

        public static void OnSceneLoaded()
        {
            _cur = null;
            _mgShown.Clear();
        }

        public static string NameOf(LMinigame m)
        {
            if (m == null) return Loc.T("mg_generic");
            string n = m.GetType().Name;
            string key = "mg_" + n;
            string s = Loc.TryT(key);
            if (s != null) return s;
            if (n.StartsWith("Minigame_SLAPSBURST")) return Loc.T("mg_slapsburst");
            return Loc.T("mg_generic") + " (" + GameInfo.Readable(n.Replace("Minigame_", "").Replace("MG_", "")) + ")";
        }

        /// <summary>F3 during a minigame: its name and explanation again.</summary>
        public static string GoalText()
        {
            string race = Racing.GoalText();
            if (race != null) return race;
            if (Stealth.Active) return Loc.T("stealth_start") + " " + AutoHint();
            LMinigame m = null;
            try { m = Minigames.Active; } catch { }
            if (m == null) return null;
            if (!Running(m) && !(m is Minigame_PUNGIBALL)) return NameOf(m) + ". " + Loc.T("mg_goto", AutoKey());
            string s = NameOf(m) + ". " + HelpOf(m);
            if (m is Minigame_WESTERNBRIDGE) s += " " + BridgeState();
            s += " " + FightState(m);
            string a = AutoHint();
            return a.Length > 0 ? s + " " + a : s;
        }

        /// <summary>"Right stick button: the computer takes over", when that is possible here.</summary>
        public static string AutoHint()
        {
            if (Autopilot.On) return Loc.T("auto_running", AutoKey());
            if (!Autopilot.Available) return "";
            return Loc.T("auto_hint", AutoKey());
        }

        public static string AutoKey()
        {
            return ModInput.PadConnected && Settings.PadKeys ? Loc.T("key_rs_press") : Loc.T("key_ctrl_f8");
        }

        public static bool BridgeReady { get { return _bridgeDone; } }

        private static readonly System.Reflection.FieldInfo _mState = HarmonyLib.AccessTools.Field(typeof(Minigame), "state");

        private static readonly System.Reflection.FieldInfo _mBud = HarmonyLib.AccessTools.Field(typeof(Minigame), "isBudReady");
        private static readonly System.Reflection.FieldInfo _mTer = HarmonyLib.AccessTools.Field(typeof(Minigame), "isTerenceReady");

        /// <summary>The game counts this hero as standing at the starting place.</summary>
        public static bool HeroReady(Minigame g, Character me)
        {
            try { return g != null && (bool)(GameInfo.IsBud(me) ? _mBud : _mTer).GetValue(g); } catch { return false; }
        }

        private static float _aloneSince = -1f;

        /// <summary>You stand at the starting place but the computer partner does not come (the game finds no way for him
        /// from some places): after a while he is put beside you.</summary>
        private static void FetchPartner()
        {
            Minigame g = _cur as Minigame;
            Character me = GameInfo.Me, f = GameInfo.Friend;
            if (g == null || me == null || f == null || !(f.commander is CharacterCommander_CPU) || GameInfo.Quiet || !HeroReady(g, me) || HeroReady(g, f)
                || g is Minigame_PUNGIBALL || GameInfo.IsKo(f)) { _aloneSince = -1f; return; }
            float now = Time.realtimeSinceStartup;
            if (_aloneSince < 0) { _aloneSince = now; return; }
            if (now - _aloneSince < 8f) return;
            _aloneSince = now;
            try
            {
                Vector3 to = me.transform.position;
                foreach (MinigameTrigger mt in UnityEngine.Object.FindObjectsOfType<MinigameTrigger>())
                {
                    if (mt.myMinigame != g || (mt.triggerType == MinigameTriggerType.Bud) == !GameInfo.IsBud(f) && mt.triggerType != MinigameTriggerType.BudAndTerence) continue;
                    UnityEngine.AI.NavMeshHit h;
                    Vector3 mp = mt.transform.position; mp.y = to.y;
                    if (UnityEngine.AI.NavMesh.SamplePosition(mp, out h, 2.5f, UnityEngine.AI.NavMesh.AllAreas) && GameInfo.Flat(h.position, me.transform.position) > 0.3f) { to = h.position; break; }
                }
                f.navMeshAgent.enabled = false;
                f.transform.position = to;
                f.navMeshAgent.enabled = true;
                Log.Write("Partner kam nicht zum Startplatz, neben dich gestellt: " + GameInfo.V(f.transform.position));
                Speech.Say(Loc.T("partner_fetched", GameInfo.HeroName(f)), false);
            }
            catch (Exception e) { Log.Error("FetchPartner", e); }
        }

        /// <summary>False while a minigame with starting places still waits until both heroes stand there.</summary>
        public static bool Running(LMinigame m)
        {
            Minigame g = m as Minigame;
            if (g == null) return true;
            try { return _mState.GetValue(g).ToString() != "WAIT_FOR_PLAYERS"; } catch { return true; }
        }

        /// <summary>The cross hair of the player is on a real target right now (duel).</summary>
        public static bool DuelOnTarget
        {
            get
            {
                Minigame_Duel d = _cur as Minigame_Duel;
                if (d == null) return false;
                try { return _dStatus.GetValue(d).ToString() == "AIM" && (bool)(GameInfo.IsBud(GameInfo.Me) ? _dOnBud : _dOnTer).GetValue(d); } catch { return false; }
            }
        }

        // ---------------- broken bridge (western): Bud pushes the barrel so Terence can climb ----------------
        private static bool _bridgeDone;
        private static float _nextBridgeBeep;
        private static bool _bridgeDragSaid, _bridgeMine;

        private static Vector3 BridgeGoal(DraggableItem d)
        {
            // the game's condition: barrel local x > 3 and local z > -1.2 (MG_TERENCE_WESTERNBRIDGE)
            Transform p = d.transform.parent;
            Vector3 local = new Vector3(3.45f, d.transform.localPosition.y, -0.9f);
            return p != null ? p.TransformPoint(local) : local;
        }

        private static bool BridgeReached(DraggableItem d)
        {
            Vector3 l = d.transform.localPosition;
            return l.x > 3f && l.z > -1.2f;
        }

        private static string BridgeDoneText(Character me)
        {
            if (me != null && !GameInfo.IsBud(me)) return Loc.T("bridge_done_terence", GameInfo.ActionButton("Grab"));
            return Loc.T("bridge_done");
        }

        private static string BridgeState()
        {
            Minigame_WESTERNBRIDGE mg = _cur as Minigame_WESTERNBRIDGE;
            Character me = GameInfo.Me;
            if (mg == null || mg.draggableItem == null || me == null) return "";
            if (_bridgeDone || !mg.draggableItem.enabled) return BridgeDoneText(me);
            Vector3 bp = mg.draggableItem.transform.position;
            string s = Loc.T("bridge_barrel", GameInfo.Direction(me.transform.position, bp)) + " " + Loc.T("bridge_goal", GameInfo.Direction(bp, BridgeGoal(mg.draggableItem)));
            if (!GameInfo.IsBud(me)) s = Loc.T("bridge_partner", GameInfo.ActionButton("Switch"));
            return s;
        }

        private static void BridgeTick()
        {
            try
            {
                Minigame_WESTERNBRIDGE mg = (Minigame_WESTERNBRIDGE)_cur;
                DraggableItem d = mg.draggableItem;
                if (d == null) return;
                float now = Time.realtimeSinceStartup;
                if (!_bridgeDone && (BridgeReached(d) || !d.enabled))
                {
                    _bridgeDone = true;
                    Navigator.NewChapter();
                    Samples.AreaClear(0);
                    Speech.Say(BridgeDoneText(GameInfo.Me), true);
                    Log.Write("Bruecke: Fass steht an der richtigen Stelle");
                    return;
                }
                if (_bridgeDone || !d.IsInteracting()) { _bridgeDragSaid = false; return; }
                Vector3 bp = d.transform.position, goal = BridgeGoal(d);
                if (!_bridgeDragSaid)
                {
                    _bridgeDragSaid = true;
                    bool mine = GameInfo.IsBud(GameInfo.Me);
                    Speech.Say(mine ? Loc.T("bridge_drag", GameInfo.Direction(bp, goal)) : Loc.T("bridge_drag_partner"), true);
                    _bridgeMine = mine;
                }
                if (now < _nextBridgeBeep || !_bridgeMine) return;
                float dist = GameInfo.Flat(bp, goal);
                _nextBridgeBeep = now + Mathf.Lerp(0.15f, 0.6f, Mathf.Clamp01(dist / 10f));
                float dz = goal.z - bp.z;
                float pitch = 600f * (Mathf.Abs(dz) > 0.3f ? (dz > 0 ? 1.4f : 0.7f) : 1f);
                Speech.Tone(Snd.Minigame, pitch, 60, GameInfo.StrongPan(goal.x - bp.x), 0.7f, 1, pitch, 0);
            }
            catch (Exception e) { Log.Error("BridgeTick", e); }
        }

        // ---------------- minigames that are a normal fight ----------------
        /// <summary>Fights in waves: the game's fighting control of the partner can play them completely.</summary>
        public static bool PlainFight(LMinigame m)
        {
            return m is Minigame_Doors || m is Minigame_FLYING_CONTAINER || m is MG_AIRPORT_SCROLL || m is LVL_SUPERMARKET_BOSS_TANGO;
        }

        /// <summary>The next enemies follow by themselves: no "area clear" in between.</summary>
        public static bool MoreEnemies
        {
            get
            {
                try { return _cur != null && _cur.isActiveAndEnabled && _cur.GetType().Name != "DialogueMinigame" && !(_cur is Minigame_WESTERNBRIDGE) && !(_cur is Minigame_PUNGIBALL) && Running(_cur); } catch { return false; }
            }
        }

        private static readonly System.Reflection.FieldInfo _doorIds = HarmonyLib.AccessTools.Field(typeof(Minigame_Doors), "enemySpawnIds");
        private static readonly System.Reflection.FieldInfo _contCount = HarmonyLib.AccessTools.Field(typeof(Minigame_FLYING_CONTAINER), "iSpawnedEnemy");
        private static readonly System.Reflection.FieldInfo _contTotal = HarmonyLib.AccessTools.Field(typeof(Minigame_FLYING_CONTAINER), "totalEnemyCount");
        private static float _fightMax;
        private static int _fightStep = -1;

        /// <summary>Enemies of the doors fight that have not come out yet (the game already has them standing there).</summary>
        public static HashSet<Character> BehindDoors()
        {
            Minigame_Doors d = _cur as Minigame_Doors;
            if (d == null || !d.isActiveAndEnabled || d.enemies == null) return null;
            List<int> ids = _doorIds.GetValue(d) as List<int>;
            HashSet<Character> set = new HashSet<Character>();
            for (int i = 0; i < d.enemies.Length; i++) if (ids == null || !ids.Contains(i)) set.Add(d.enemies[i]);
            return set;
        }

        /// <summary>How many enemies are left in this fight, -1 = unknown.</summary>
        private static int Remaining(LMinigame m)
        {
            Minigame_Doors d = m as Minigame_Doors;
            if (d != null)
            {
                int n = 0;
                foreach (Character c in d.enemies) if (c != null && c.gameObject.activeInHierarchy && !Combat.IsDead(c)) n++;
                return n;
            }
            Minigame_FLYING_CONTAINER f = m as Minigame_FLYING_CONTAINER;
            if (f != null) return Mathf.Max(0, (int)_contTotal.GetValue(f) - (int)_contCount.GetValue(f)) + f.SpawnedEnemiesList.Count;
            return -1;
        }

        private static int Percent(LMinigame m)
        {
            LVL_SUPERMARKET_BOSS_TANGO t = m as LVL_SUPERMARKET_BOSS_TANGO;
            if (t != null) { _fightMax = Mathf.Max(_fightMax, t.Budget); return Mathf.CeilToInt(100f * t.Budget / Mathf.Max(1f, _fightMax)); }
            MG_AIRPORT_SCROLL a = m as MG_AIRPORT_SCROLL;
            if (a != null && a.scrollGameObject != null && a.endPosition != null)
            {
                float left = a.endPosition.position.x - a.scrollGameObject.transform.position.x;
                _fightMax = Mathf.Max(_fightMax, left);
                return Mathf.RoundToInt(100f * (1f - Mathf.Clamp01(left / Mathf.Max(1f, _fightMax))));
            }
            return -1;
        }

        private static string FightState(LMinigame m)
        {
            try
            {
                if (m is MG_AIRPORT_BOSS) return Hazards.BikeText();
                if (m is LVL_PLANE_BOSS_ROBOTTINO_2) return Hazards.RobotText();
                if (m is Minigame_LVL_LUNAPARKBOSS) return Hazards.ParkText();
                int n = Remaining(m);
                if (n >= 0) return Loc.T("fight_left", n);
                int p = Percent(m);
                if (p >= 0) return Loc.T(m is LVL_SUPERMARKET_BOSS_TANGO ? "tango_money" : "chase_percent", p);
            }
            catch (Exception e) { Log.Error("FightState", e); }
            return "";
        }

        private static void FightTick()
        {
            if (!Settings.MinigameHelp || !PlainFight(_cur) || !Running(_cur)) return;
            int n = Remaining(_cur), p = n >= 0 ? -1 : Percent(_cur);
            if (n < 0 && p < 0) return;
            int step = n >= 0 ? (n > 20 ? 5 : n > 15 ? 4 : n > 10 ? 3 : n > 5 ? 2 : n > 1 ? 1 : 0) : p / 25;
            if (_fightStep < 0) { _fightStep = step; return; }
            if (step == _fightStep || Speech.IsSpeaking) return;
            _fightStep = step;
            if (n >= 0) { if (n > 0) Speech.Say(Loc.T("fight_left", n), false); }
            else if (_cur is LVL_SUPERMARKET_BOSS_TANGO) Speech.Say(p > 0 ? Loc.T("tango_money", p) : Loc.T("tango_broke"), false);
            else if (p < 100) Speech.Say(Loc.T("chase_percent", p), false);
        }

        private static string HelpOf(LMinigame m)
        {
            string n = m.GetType().Name;
            string a0 = GameInfo.ActionButton("Attack0"), a1 = GameInfo.ActionButton("Attack1");
            if (n.StartsWith("Minigame_SLAPSBURST") )
                return Loc.T("mgh_mash", a0, a1);
            if (m is Minigame_WESTERNBRIDGE && !GameInfo.IsBud(GameInfo.Me)) return Loc.T("mgh_bridge_terence");
            string s = Loc.TryT("mgh_" + n);
            if (s != null) return string.Format(s, a0, a1, GameInfo.ActionButton("Block"), GameInfo.ActionButton("Grab"));
            return Loc.T("mgh_unknown");
        }

        public static void Update()
        {
            LMinigame m = null;
            try { m = Minigames.Active; } catch { }
            if (m != null && m != _cur)
            {
                _cur = m;
                _bridgeDone = false;
                _duelStatus = ""; _duelOn = false; _duelBullets = -1; _duelTarget = -2;
                _startedAt = Time.realtimeSinceStartup;
                _fightMax = 0; _fightStep = -1; _slap = null; _slapStep = -1; _boss = -1; _fruitWarn = 0;
                Rolling.Begin();
                Navigator.NewChapter();
                Autopilot.Update();
                Log.Write("Minispiel beginnt: " + m.GetType().Name + " (" + m.name + ")");
                _waiting = !Running(m) && !(m is Minigame_PUNGIBALL);
                _punch = null; _nextPunch = 0;
                if (Settings.MinigameHelp && _waiting)
                {
                    Samples.Minigame(0);
                    Speech.Say(Loc.T("mg_start", NameOf(m)) + " " + Loc.T("mg_goto", AutoKey()), true);
                }
                else if (Settings.MinigameHelp)
                {
                    Samples.Minigame(0);
                    string extra = m is Minigame_WESTERNBRIDGE ? " " + BridgeState() : "";
                    Speech.Say(Loc.T("mg_start", NameOf(m)) + " " + HelpOf(m) + extra + " " + AutoHint(), true);
                }
            }
            else if (m == null && _cur != null)
            {
                Log.Write("Minispiel vorbei: " + _cur.GetType().Name);
                _cur = null;
                if (Settings.MinigameHelp) Speech.Say(Loc.T("mg_end"), false);
            }
            if (_waiting && _cur != null) FetchPartner();
            if (_waiting && _cur != null && Running(_cur))
            {
                _waiting = false;
                Autopilot.Update();
                Log.Write("Minispiel laeuft: " + _cur.GetType().Name);
                if (Settings.MinigameHelp) { Samples.Minigame(0); Speech.Say(HelpOf(_cur) + " " + AutoHint(), true); }
            }
            PollPrompts();
            if (_cur is Minigame_Duel) DuelTick();
            if (_cur is Minigame_WESTERNBRIDGE) BridgeTick();
            if (_cur == null || GameInfo.Paused || Time.timeScale < 0.01f) return;
            try
            {
                Character me = GameInfo.Me;
                if (me == null) return;
                if (_cur is Minigame_TRAINCHASE || _cur is Minigame_PLANECHASE) Rolling.Tick(me);
                else if (_cur is Minigame_LVL_TRAINBOSS) TrainBossTick((Minigame_LVL_TRAINBOSS)_cur, me);
                else if (_cur is Minigame_ThrowBattle) FruitTick((Minigame_ThrowBattle)_cur, me);
                else if (_cur.GetType().Name.StartsWith("Minigame_SLAPSBURST")) SlapTick();
                else if (_cur is Minigame_PUNGIBALL) PunchTick(me);
                else FightTick();
            }
            catch (Exception e) { Log.Error("Minigames.Tick", e); }
        }

        // ---------------- punching ball: hit when the power bar is nearly full ----------------
        private static LVL_LUNAPARK_Pungiball _punch;
        private static float _nextPunch;
        private static readonly System.Reflection.FieldInfo _power = HarmonyLib.AccessTools.Field(typeof(MinigamePowerSlider), "powerBarScale");
        private static readonly System.Reflection.FieldInfo _powerRuns = HarmonyLib.AccessTools.Field(typeof(MinigamePowerSlider), "isUpdating");

        /// <summary>Power bar of the player's hero from 0 to 1, -1 = he does not stand at the machine or the bar rests.</summary>
        public static float PunchPower(Character me)
        {
            if (!(_cur is Minigame_PUNGIBALL) || me == null) return -1f;
            try
            {
                if (_punch == null) _punch = UnityEngine.Object.FindObjectOfType<LVL_LUNAPARK_Pungiball>();
                if (_punch == null || !_punch.enabled) return -1f;
                MinigamePowerSlider s = GameInfo.IsBud(me) ? _punch.powerSliderBud : _punch.powerSliderTerence;
                if (s == null || !s.gameObject.activeInHierarchy || !(bool)_powerRuns.GetValue(s)) return -1f;
                return ((Vector3)_power.GetValue(s)).x;
            }
            catch { return -1f; }
        }

        private static void PunchTick(Character me)
        {
            if (!Settings.MinigameHelp || Autopilot.On) return;
            float p = PunchPower(me), now = Time.realtimeSinceStartup;
            if (p < 0f || now < _nextPunch) return;
            _nextPunch = now + 0.07f;
            if (p > 0.8f) Speech.Tone(Snd.Minigame, 1760, 60, 0, 0.9f, 0, 1760, 0);
            else { float f = 260f + 500f * p; Speech.Tone(Snd.Minigame, f, 45, 0, 0.6f, 0, f, 0); }
        }

        // ---------------- slap burst: how full the bar is ----------------
        private static MinigameSlapsBurstSlider _slap;
        private static int _slapStep = -1;
        private static float _nextSlap;

        private static void SlapTick()
        {
            if (!Settings.MinigameHelp) return;
            if (_slap == null) { _slap = _cur.GetComponentInChildren<MinigameSlapsBurstSlider>(); if (_slap == null) _slap = UnityEngine.Object.FindObjectOfType<MinigameSlapsBurstSlider>(); if (_slap == null) return; }
            if (!_slap.isActiveAndEnabled) return;
            float now = Time.realtimeSinceStartup;
            float pc = _slap.Percentage;
            int step = Mathf.Clamp(Mathf.FloorToInt(pc / 10f), 0, 10);
            if (step == _slapStep || now < _nextSlap) return;
            bool up = step > _slapStep;
            _nextSlap = now + 0.25f;
            _slapStep = step;
            // the pitch climbs with the bar; falling = a falling tone
            float f = 262f * Mathf.Pow(2f, step / 5f);
            Speech.Tone(Snd.Minigame, f, 60, 0, 0.6f, 0, up ? f * 1.12f : f * 0.8f, 0);
        }

        // ---------------- train boss ----------------
        private static int _boss = -1;
        private static float _nextGun;

        private static void TrainBossTick(Minigame_LVL_TRAINBOSS b, Character me)
        {
            int st = (int)b._minigameState;
            if (st != _boss)
            {
                _boss = st;
                Log.Write("Zugboss: Abschnitt " + b._minigameState + ", Boss " + b.boss.stats.health.ToString("F0"));
                if (Settings.MinigameHelp && b._minigameState != Minigame_LVL_TRAINBOSS.MINIGAME_STATE.END && !Autopilot.On)
                    Speech.Say(b._minigameState == Minigame_LVL_TRAINBOSS.MINIGAME_STATE.TNT ? Loc.T("tb_tnt", GameInfo.ActionButton("Grab"), GameInfo.ActionButton("Attack0")) : Loc.T("tb_gun", GameInfo.ActionButton("Attack0")), true);
            }
            if (b._minigameState != Minigame_LVL_TRAINBOSS.MINIGAME_STATE.GATLING || Autopilot.On || !Settings.MinigameHelp) return;
            SNB.LVL_TRAINBOSS.CrossSight c = Autopilot.MyCross(me);
            float now = Time.realtimeSinceStartup;
            if (c == null || !c.isOn || now < _nextGun) return;
            float off = Autopilot.CrossOffset(c);
            if (off < 0.4f) { _nextGun = now + 0.06f; Speech.Tone(Snd.Minigame, 1760, 40, 0, 0.8f, 0, 1760, 0); return; }
            float rel = Mathf.Clamp01((off - 0.4f) / 2.5f);
            _nextGun = now + Mathf.Lerp(0.08f, 0.4f, rel);
            float p = Mathf.Lerp(1175f, 392f, rel);
            Speech.Tone(Snd.Minigame, p, 30, 0, 0.5f, 0, p, 0);
        }

        // ---------------- fruit battle: a throw is aimed at you ----------------
        private static readonly System.Reflection.FieldInfo _fAis = HarmonyLib.AccessTools.Field(typeof(Minigame_ThrowBattle), "AIs");
        private static float _fruitWarn;

        private static void FruitTick(Minigame_ThrowBattle b, Character me)
        {
            if (!Settings.MinigameHelp || Autopilot.On) return;
            float now = Time.realtimeSinceStartup;
            if (now < _fruitWarn) return;
            List<ThrowBattle_EnemyAI> ais = _fAis.GetValue(b) as List<ThrowBattle_EnemyAI>;
            if (ais == null) return;
            Vector3 pp = me.transform.position;
            foreach (ThrowBattle_EnemyAI a in ais)
            {
                if (a == null || !a.showTarget || a.IsDeath()) continue;
                float dz = pp.z - a.currentTarget.z, dx = pp.x - a.currentTarget.x;
                if (Mathf.Abs(dx) > 2.2f || Mathf.Abs(dz) > 1.8f) continue;
                // get out of the marked place: high = up, low = down
                bool up = dz >= 0;
                _fruitWarn = now + 0.16f;
                float f = up ? 932f : 392f;
                Speech.Tone(Snd.Minigame, f, 60, 0, 0.75f, 2, up ? f * 1.2f : f * 0.83f, 0);
                return;
            }
        }

        // ---------------- duel: the cross hair wanders from target to target ----------------
        // The game moves the cross hair (DOMove, linear) from target to target in a shuffled order, in bullet time.
        // Shooting (Attack0) hits only while it is within precisionDistance of a real target that is not hit yet.
        // The mod looks at the target the cross hair is moving to: if it is a real one, ticks get faster and higher
        // while it comes closer, and a bright tone sounds while it is on the target. Fake targets (hostage) stay silent.
        private static readonly System.Reflection.FieldInfo _dTargets = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_targets");
        private static readonly System.Reflection.FieldInfo _dStatus = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "status");
        private static readonly System.Reflection.FieldInfo _dEndBud = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_endBudTarget");
        private static readonly System.Reflection.FieldInfo _dEndTer = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_endTerenceTarget");
        private static readonly System.Reflection.FieldInfo _dOnBud = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "budCrossOnTarget");
        private static readonly System.Reflection.FieldInfo _dOnTer = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "terenceCrossOnTarget");
        private static readonly System.Reflection.FieldInfo _dBulBud = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_budBullets");
        private static readonly System.Reflection.FieldInfo _dBulTer = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_terenceBullets");
        private static readonly System.Reflection.FieldInfo _dHitBud = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "numHitBud");
        private static readonly System.Reflection.FieldInfo _dHitTer = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "numHitTerence");
        private static string _duelStatus = "";
        private static bool _duelOn;
        private static float _nextDuelTick;
        private static int _duelBullets = -1, _duelHits = -1;
        private static int _duelTarget = -2;
        private static bool _duelTimeSaid;
        private static readonly System.Reflection.FieldInfo _dTime = HarmonyLib.AccessTools.Field(typeof(Minigame_Duel), "_time");

        private static void DuelTick()
        {
            try
            {
                Minigame_Duel d = (Minigame_Duel)_cur;
                Character me = GameInfo.Me;
                bool bud = GameInfo.IsBud(me);
                float now = Time.realtimeSinceStartup;
                string st = _dStatus.GetValue(d).ToString();
                List<DuelTarget> targets = _dTargets.GetValue(d) as List<DuelTarget>;
                int bullets = (int)(bud ? _dBulBud : _dBulTer).GetValue(d);
                int hits = (int)(bud ? _dHitBud : _dHitTer).GetValue(d);
                if (st != _duelStatus)
                {
                    Log.Write("Duell: " + st + ", Kugeln " + bullets + ", Treffer " + hits);
                    if (st == "AIM" && targets != null)
                    {
                        int real = 0, fake = 0;
                        foreach (DuelTarget t in targets) { if (t.isFakeTarget) fake++; else if (!t.hit) real++; }
                        Speech.Say(Loc.T("duel_aim", real, bullets) + (fake > 0 ? " " + Loc.T("duel_fake") : ""), true);
                    }
                    else if (st == "SUCCESS") Speech.Say(Loc.T("duel_won"), true);
                    else if (st == "FAIL") Speech.Say(Loc.T("duel_lost"), true);
                    _duelStatus = st;
                    _duelBullets = bullets; _duelHits = hits;
                    _duelTimeSaid = false;
                }
                if (st != "AIM") return;
                // result of a shot
                if (bullets < _duelBullets)
                {
                    bool hit = hits > _duelHits;
                    if (hit) Speech.Tone(Snd.Minigame, 784, 80, 0, 0.8f, 0, 1568, 0);
                    else Speech.Tone(Snd.Minigame, 300, 150, 0, 0.8f, 2, 150, 0);
                    Speech.Say(Loc.T(hit ? "duel_hit" : "duel_miss", bullets), true);
                    Log.Write("Duell: Schuss " + (hit ? "Treffer" : "daneben") + ", noch " + bullets);
                }
                _duelBullets = bullets; _duelHits = hits;
                try
                {
                    float left = d.timeout - (float)_dTime.GetValue(d);
                    if (!_duelTimeSaid && left < 5f && left > 0f) { _duelTimeSaid = true; Speech.Say(Loc.T("duel_time"), false); }
                }
                catch { }
                if (targets == null) return;
                bool on = (bool)(bud ? _dOnBud : _dOnTer).GetValue(d);
                int next = (int)(bud ? _dEndBud : _dEndTer).GetValue(d);
                DuelCrossSight cross = bud ? d.budCross : d.terenceCross;
                if (on)
                {
                    if (!_duelOn || now >= _nextDuelTick) { _nextDuelTick = now + 0.06f; Speech.Tone(Snd.Minigame, 1760, 40, 0, 0.8f, 0, 1760, 0); }
                    _duelOn = true;
                    return;
                }
                if (_duelOn) Log.Verbose("Duell: Fadenkreuz weg");
                _duelOn = false;
                if (next != _duelTarget) { _duelTarget = next; Log.Verbose("Duell: naechstes Ziel " + next); }
                if (next < 0 || next >= targets.Count || cross == null || cross.crossShight == null) return;
                DuelTarget nt = targets[next];
                if (nt.hit || nt.isFakeTarget || nt.target == null) return;
                float dist = Vector3.Distance(cross.crossShight.transform.position, nt.target.position);
                float pd = Mathf.Max(0.1f, d.precisionDistance);
                float rel = Mathf.Clamp01((dist - pd) / (pd * 6f));
                if (now < _nextDuelTick) return;
                _nextDuelTick = now + Mathf.Lerp(0.07f, 0.4f, rel);
                float pitch = Mathf.Lerp(1320f, 440f, rel);
                Speech.Tone(Snd.Minigame, pitch, 30, 0, 0.55f, 0, pitch, 0);
            }
            catch (Exception e) { Log.Error("DuelTick", e); }
        }

        /// <summary>The big button pictures of minigames and quick time events.</summary>
        private static void PollPrompts()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextPoll) return;
            _nextPoll = now + 0.05f;
            if (!GameInfo.InLevel) return;
            try
            {
                foreach (HUDButtonMG b in UnityEngine.Object.FindObjectsOfType<HUDButtonMG>())
                {
                    int id = b.GetInstanceID();
                    bool shown = b.isActiveAndEnabled && ((b.gamepadButton != null && b.gamepadButton.gameObject.activeInHierarchy) || (b.keyboardButton != null && b.keyboardButton.gameObject.activeInHierarchy));
                    bool was;
                    _mgShown.TryGetValue(id, out was);
                    _mgShown[id] = shown;
                    if (shown && !was) Prompt(b.action.ToString(), b.character);
                }
            }
            catch (Exception e) { Log.Error("Minigames.PollPrompts", e); }
        }

        private static void Prompt(string action, Character who)
        {
            float now = Time.realtimeSinceStartup;
            Character me = GameInfo.Me;
            if (who != null && me != null && who != me && GameInfo.IsHero(who) && PlayerManager.gameInstance != null && !PlayerManager.gameInstance.IsSinglePlayer()) return;
            string s = GameInfo.ActionButton(action);
            Log.Write("Minispiel-Taste: " + action + " = " + s + (who != null ? " fuer " + who.name : ""));
            if (!Settings.MinigameHelp || Autopilot.On) return;
            if (s == _lastPrompt && now - _lastPromptAt < 0.4f) return;
            _lastPrompt = s; _lastPromptAt = now;
            Speech.Tone(Snd.Minigame, PromptPitch(action), 60, 0, 0.6f, 1, PromptPitch(action), 0);
            Speech.Say(s, true);
        }

        private static float PromptPitch(string action)
        {
            switch (action)
            {
                case "Attack0": return 660f;
                case "Attack1": return 880f;
                case "Block": return 523f;
                case "Grab": return 440f;
                case "Left": return 392f;
                case "Right": return 988f;
                case "Up": return 1175f;
                case "Down": return 330f;
            }
            return 700f;
        }

        // ---------------- beer and sausages ----------------
        private static string SymbolName(MGBeerSausagesSymbol.Input i)
        {
            switch (i)
            {
                case MGBeerSausagesSymbol.Input.Left: return Loc.T("dir_left");
                case MGBeerSausagesSymbol.Input.Right: return Loc.T("dir_right");
                case MGBeerSausagesSymbol.Input.Up: return Loc.T("dir_up");
                case MGBeerSausagesSymbol.Input.Down: return Loc.T("dir_down");
                case MGBeerSausagesSymbol.Input.Attack0: return GameInfo.ActionButton("Attack0");
                case MGBeerSausagesSymbol.Input.Attack1: return GameInfo.ActionButton("Attack1");
                case MGBeerSausagesSymbol.Input.Block: return GameInfo.ActionButton("Block");
            }
            return i.ToString();
        }

        /// <summary>Postfix of MGBeerSausagesSymbol.SetInput: a new symbol starts moving.</summary>
        public static void OnSymbol(MGBeerSausagesSymbol sym, MGBeerSausagesSymbol.Input input, Character player)
        {
            try
            {
                Character me = GameInfo.Me;
                if (player != null && me != null && player != me) return;
                Log.Write("Bier-Symbol: " + input);
                if (!Settings.MinigameHelp || Autopilot.On) return;
                Speech.Say(SymbolName(input), true);
            }
            catch (Exception e) { Log.Error("OnSymbol", e); }
        }

        /// <summary>Prefix/postfix pair of MGBeerSausagesSymbol.Highlight: the symbol reached the hit zone.</summary>
        public static void OnHighlight(MGBeerSausagesSymbol sym)
        {
            if (!Settings.MinigameHelp || sym == null || Autopilot.On) return;
            Speech.Tone(Snd.Minigame, PromptPitch(sym.input.ToString()), 90, 0, 0.8f, 0, PromptPitch(sym.input.ToString()) * 1.5f, 0);
        }
    }
}
