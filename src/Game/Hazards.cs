using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Things that are no enemies for the game but knock you over: the motorcycles of the airport boss and the
    /// crane hook at the harbour. Warning ticks (high = dodge up, low = dodge down), an echo tone and an announcement
    /// for motorcycles that stand still (then they can be hit), and the fighting of the autopilot at the airport.</summary>
    public static class Hazards
    {
        private class Bike
        {
            public Component C;
            public bool Boss;
            public float Hp, Speed;
            public string State;
            public Vector3 P, Move;
            public bool Riding { get { return State == "SX" || State == "DX"; } }
            public bool Standing { get { return State == "WAIT"; } }
        }

        private static readonly FieldInfo _st = AccessTools.Field(typeof(LVL_AIRPORT_ENEMY_MOTORBIKE), "state");
        private static readonly FieldInfo _mv = AccessTools.Field(typeof(LVL_AIRPORT_ENEMY_MOTORBIKE), "moveVector");
        private static readonly FieldInfo _fst = AccessTools.Field(typeof(LVL_AIRPORT_ENEMYFAT_MOTORBIKE), "state");
        private static readonly FieldInfo _fmv = AccessTools.Field(typeof(LVL_AIRPORT_ENEMYFAT_MOTORBIKE), "moveVector");

        private const float HalfLength = 3.5f;   // the part of a motorcycle that knocks you over: 7 long, 2 deep
        private const float Danger = 2.0f;       // depth difference with which it still catches you
        private const float HitDepth = 1.7f;     // depth difference with which your attacks reach it

        private static readonly List<Bike> _bikes = new List<Bike>();
        private static float _nextScan, _nextTick, _nextEcho, _lastStandSpeech = -100f;
        private static float _bossMax, _side;
        private static int _bossStep = 4;
        private static readonly HashSet<int> _seen = new HashSet<int>(), _standing = new HashSet<int>();
        private static LVL_HARBOR_Gancio[] _hooks;
        private static bool _hookSaid;
        private static int _tap;
        private static float _nextTap;

        public static void OnSceneLoaded()
        {
            _bikes.Clear(); _seen.Clear(); _standing.Clear(); _nextScan = 0; _bossMax = 0; _bossStep = 4; _robotMax = 0; _robotStep = 4; _side = 0;
            _isleState = LVL_ISLE_Bridge.STATE.FIRST; _parkState = null; _parkRail = LVL_LUNAPARK_MiniRocketRail.STATE.DEFAULT; _parkRocket = false; _parkMax = 0; _parkStep = 4;
            _missing.Clear(); _hooks = null; _hookSaid = false; _lastStandSpeech = -100f;
        }

        public static bool BikesHere { get { return Minigames.Active is MG_AIRPORT_BOSS; } }

        private static readonly FieldInfo _bossState = AccessTools.Field(typeof(MG_AIRPORT_BOSS), "state");

        /// <summary>False in the closing scene: there the game itself walks the heroes to the motorcycles.</summary>
        public static bool BikesRunning
        {
            get
            {
                MG_AIRPORT_BOSS b = Minigames.Active as MG_AIRPORT_BOSS;
                try { return b != null && _bossState.GetValue(b).ToString() != "END"; } catch { return false; }
            }
        }

        private static readonly Dictionary<int, float> _missing = new Dictionary<int, float>();

        /// <summary>The fight ends when the game's list of enemies is empty, and it takes an enemy out only when his
        /// health is 0. Now and then a defeated one is already gone but still has health left - the fight would never
        /// end. Such an entry is settled after a few seconds.</summary>
        private static void SettleList(MG_AIRPORT_BOSS m)
        {
            float now = Time.realtimeSinceStartup;
            foreach (Character c in m.SpawnedEnemiesList)
            {
                if (c == null || c.stats == null || c.stats.health <= 0f) continue;
                int id = c.GetInstanceID();
                // riders wait switched off on their motorcycle until it is destroyed
                if (c.gameObject.activeInHierarchy || c.transform.parent != null) { _missing.Remove(id); continue; }
                float since;
                if (!_missing.TryGetValue(id, out since)) { _missing[id] = now; continue; }
                if (now - since < 4f) continue;
                Log.Write("Flughafen: verschwundener Gegner hatte noch " + c.stats.health.ToString("F0") + " Gesundheit (" + (c.stateMachine != null ? "" + c.stateMachine.currentState : "-") + "), als besiegt eingetragen");
                c.stats.health = 0f;
                _missing.Remove(id);
            }
        }

        private static readonly List<Component> _found = new List<Component>();

        private static void Scan()
        {
            float now = Time.realtimeSinceStartup;
            if (now >= _nextScan)
            {
                _nextScan = now + 0.4f;
                _found.Clear();
                foreach (LVL_AIRPORT_ENEMY_MOTORBIKE m in UnityEngine.Object.FindObjectsOfType<LVL_AIRPORT_ENEMY_MOTORBIKE>()) _found.Add(m);
                foreach (LVL_AIRPORT_ENEMYFAT_MOTORBIKE m in UnityEngine.Object.FindObjectsOfType<LVL_AIRPORT_ENEMYFAT_MOTORBIKE>()) _found.Add(m);
            }
            _bikes.Clear();
            foreach (Component c in _found)
            {
                if (c == null || !c.gameObject.activeInHierarchy) continue;
                Bike b = new Bike { C = c, P = c.transform.position };
                LVL_AIRPORT_ENEMY_MOTORBIKE n = c as LVL_AIRPORT_ENEMY_MOTORBIKE;
                if (n != null) { b.State = _st.GetValue(n).ToString(); b.Move = (Vector3)_mv.GetValue(n); b.Speed = n.tSpeed; b.Hp = n.hp; }
                else
                {
                    LVL_AIRPORT_ENEMYFAT_MOTORBIKE f = (LVL_AIRPORT_ENEMYFAT_MOTORBIKE)c;
                    b.Boss = true; b.State = _fst.GetValue(f).ToString(); b.Move = (Vector3)_fmv.GetValue(f); b.Speed = f.tSpeed; b.Hp = f.hp;
                    if (_bossMax < b.Hp) _bossMax = b.Hp;
                }
                if (b.State != "DESTROYED") _bikes.Add(b);
            }
        }

        /// <summary>The motorcycle that will catch you first when you stay where you are: seconds until then and its
        /// depth difference (+ = it passes above you).</summary>
        private static Bike Threat(Vector3 p, out float time, out float dz)
        {
            time = 99f; dz = 0f; Bike best = null;
            foreach (Bike b in _bikes)
            {
                if (!b.Riding) continue;
                Vector3 v = b.Move * Mathf.Max(b.Speed, 10f);
                float rx = b.P.x - p.x, t;
                float over = Mathf.Abs(rx) - HalfLength - 0.7f;
                if (over <= 0f) t = 0f;
                else if (rx * v.x < 0f && Mathf.Abs(v.x) > 1f) t = over / Mathf.Abs(v.x);
                else continue;
                if (t > 1.8f || t >= time) continue;
                float z0 = b.P.z + v.z * t - p.z;
                float z1 = b.P.z + v.z * (t + 0.3f) - p.z;
                if (Mathf.Min(Mathf.Abs(z0), Mathf.Abs(z1)) > Danger && z0 * z1 > 0) continue;
                time = t; dz = z0; best = b;
            }
            return best;
        }

        /// <summary>+1 = dodge up, -1 = dodge down: away from its line, but not against the edge of the area.</summary>
        private static float DodgeSide(Vector3 p, float dz)
        {
            float s = dz > 0f ? -1f : 1f;
            if (Mathf.Abs(dz) < 0.5f && _side != 0f) s = _side;
            if (!Free(p, s) && Free(p, -s)) s = -s;
            _side = s;
            return s;
        }

        private static bool Free(Vector3 p, float s)
        {
            UnityEngine.AI.NavMeshHit h;
            if (!UnityEngine.AI.NavMesh.SamplePosition(p, out h, 2f, UnityEngine.AI.NavMesh.AllAreas)) return true;
            Vector3 from = h.position;
            return !UnityEngine.AI.NavMesh.Raycast(from, from + new Vector3(0, 0, s * 2.2f), out h, UnityEngine.AI.NavMesh.AllAreas);
        }

        private static Bike Target(Vector3 p)
        {
            Bike best = null; float bd = 999f;
            foreach (Bike b in _bikes)
            {
                if (!b.Standing) continue;
                try { if (!OnScreen(b.P)) continue; } catch { }
                float d = GameInfo.Flat(b.P, p) - (b.Boss ? 4f : 0f);
                if (d < bd) { bd = d; best = b; }
            }
            return best;
        }

        private static bool OnScreen(Vector3 q)
        {
            Camera c = CameraManager.instance.gameCamera;
            if (c == null) return true;
            float x = c.WorldToViewportPoint(q).x;
            return x > -0.05f && x < 1.05f;
        }

        // ---------------- for the player ----------------
        public static void Update()
        {
            if (GameInfo.Paused || Time.timeScale < 0.01f || GameInfo.InCutscene) return;
            Character me = GameInfo.Me;
            if (me == null || !GameInfo.InLevel) return;
            try
            {
                if (BikesHere) { SettleList((MG_AIRPORT_BOSS)Minigames.Active); if (BikesRunning) BikeTick(me); }
                else if (Robot() != null) RobotTick(me);
                else if (Minigames.Active is Minigame_LVL_LUNAPARKBOSS) ParkTick((Minigame_LVL_LUNAPARKBOSS)Minigames.Active, me);
                else if (Minigames.Active is Minigame_LVL_ISLEBOSS) IsleTick((Minigame_LVL_ISLEBOSS)Minigames.Active, me);
                else HookTick(me);
            }
            catch (Exception e) { Log.Error("Hazards", e); }
        }

        private static void BikeTick(Character me)
        {
            Scan();
            Vector3 p = me.transform.position;
            float now = Time.realtimeSinceStartup;
            bool help = Settings.MinigameHelp;

            // destroyed ones, the bike of the boss in quarters
            bool boss = false;
            HashSet<int> there = new HashSet<int>();
            foreach (Bike b in _bikes)
            {
                int id = b.C.GetInstanceID();
                there.Add(id); _seen.Add(id);
                if (!b.Boss) continue;
                boss = true;
                int step = Mathf.CeilToInt(4f * b.Hp / Mathf.Max(1f, _bossMax));
                if (step < _bossStep && step > 0) { _bossStep = step; if (help && Settings.BossInfo) Speech.Say(Loc.T("bike_boss_hp", step * 25), false); }
            }
            List<int> gone = new List<int>();
            foreach (int id in _seen) if (!there.Contains(id)) gone.Add(id);
            foreach (int id in gone)
            {
                _seen.Remove(id); _standing.Remove(id);
                if (help) Speech.Say(Loc.T(!boss && _bossStep > 0 && _bossMax > 0 ? "bike_boss_gone" : "bike_gone"), false);
                if (!boss && _bossMax > 0) _bossStep = 0;
                Log.Write("Motorrad zerstoert, noch " + _bikes.Count);
            }
            if (!help || Autopilot.On) return;

            float t, dz;
            Bike th = Threat(p, out t, out dz);
            if (th != null)
            {
                if (now >= _nextTick)
                {
                    _nextTick = now + Mathf.Lerp(0.07f, 0.26f, Mathf.Clamp01(t / 1.6f));
                    bool up = DodgeSide(p, dz) > 0f;
                    float f = up ? 784f : 330f;
                    Speech.Tone(Snd.Minigame, f, 45, GameInfo.StrongPan(th.P.x - p.x), 0.95f, 2, up ? f * 1.25f : f * 0.8f, 0);
                }
                return;
            }

            // standing motorcycles
            foreach (Bike b in _bikes)
            {
                int id = b.C.GetInstanceID();
                if (!b.Standing) { _standing.Remove(id); continue; }
                if (_standing.Contains(id) || !OnScreen(b.P)) continue;
                _standing.Add(id);
                if (now - _lastStandSpeech > 5f && !Speech.IsSpeaking)
                {
                    _lastStandSpeech = now;
                    Speech.Say(Loc.T(b.Boss ? "bike_boss_stands" : "bike_stands", GameInfo.Direction(p, b.P)), false);
                }
            }
            Bike s = Target(p);
            if (s == null || now < _nextEcho) return;
            float dx = s.P.x - p.x, z = s.P.z - p.z;
            if (Combat.NearestHostileDist < 4f && GameInfo.Flat(s.P, p) > 5f) return; // the enemy beside you first
            _nextEcho = now + Mathf.Lerp(0.13f, 0.7f, Mathf.Clamp01(GameInfo.Flat(s.P, p) / 14f));
            Combat.EchoTone(dx, z, Mathf.Abs(z) <= HitDepth, CanReach(me, dx, z), s.Boss);
        }

        private static bool CanReach(Character me, float dx, float dz)
        {
            if (Mathf.Abs(dz) > HitDepth || Mathf.Abs(dx) > HalfLength + 1.6f) return false;
            return Mathf.Abs(dx) < 2.5f || Mathf.Sign(me.direction.x) == Mathf.Sign(dx);
        }

        /// <summary>F3: the motorcycles on the field.</summary>
        public static string BikeText()
        {
            Character me = GameInfo.Me;
            if (me == null) return "";
            Scan();
            string s = "";
            foreach (Bike b in _bikes)
            {
                if (b.Boss) s += " " + Loc.T("bike_boss_where", GameInfo.Direction(me.transform.position, b.P), Mathf.CeilToInt(100f * b.Hp / Mathf.Max(1f, _bossMax)));
                else s += " " + Loc.T("bike_where", GameInfo.Direction(me.transform.position, b.P));
            }
            return s;
        }

        // ---------------- for the autopilot ----------------
        /// <summary>Out of the way of riding motorcycles, hit standing ones; everything else does the game's fighting AI.</summary>
        public static void Fight(InputState s, Character me)
        {
            Scan();
            Vector3 p = me.transform.position;
            float t, dz;
            if (!(me.stateMachine.currentState is CharacterState_IDLE || me.stateMachine.currentState is CharacterState_WALK)) return;
            Bike th = Threat(p, out t, out dz);
            if (th != null && t < 1.4f)
            {
                s.Reset();
                s.moveVector = s.lookVector = new Vector3(0, 0, DodgeSide(p, dz));
                s.run = InputState.ButtonState.PRESSING;
                return;
            }
            if (Combat.NearestHostile != null && Combat.NearestHostileDist < 3f) return;
            Bike b = Target(p);
            if (b == null) return;
            float dx = b.P.x - p.x, z = b.P.z - p.z;
            if (CanReach(me, dx, z))
            {
                s.Reset();
                s.lookVector = new Vector3(Mathf.Sign(dx), 0, 0);
                float now = Time.realtimeSinceStartup;
                if (now >= _nextTap) { _nextTap = now + 0.12f; _tap++; s.attack0 = InputState.ButtonState.DOWN; }
                return;
            }
            // beside it (not in front of its wheels): a little above or below its middle line
            float gz = b.P.z + (p.z >= b.P.z ? 1.45f : -1.45f);
            Vector3 g = new Vector3(Mathf.Clamp(p.x, b.P.x - 3f, b.P.x + 3f), p.y, gz) - p;
            g.y = 0; g.z *= 2f;
            s.Reset();
            s.moveVector = s.lookVector = g.magnitude > 1f ? g.normalized : g;
            if (Mathf.Abs(g.x) > 5f) s.run = InputState.ButtonState.PRESSING;
        }

        // ---------------- the big robot in the plane ----------------
        private static float _robotMax;
        private static int _robotStep = 4;

        private static BOSS_Robottino Robot()
        {
            LVL_PLANE_BOSS_ROBOTTINO a = Minigames.Active as LVL_PLANE_BOSS_ROBOTTINO;
            if (a != null) return a.robottino;
            LVL_PLANE_BOSS_ROBOTTINO_2 b = Minigames.Active as LVL_PLANE_BOSS_ROBOTTINO_2;
            return b != null ? b.robottino : null;
        }

        public static string RobotText()
        {
            BOSS_Robottino r = Robot();
            Character me = GameInfo.Me;
            if (r == null || me == null || _robotMax <= 0f) return "";
            return Loc.T("robot_where", GameInfo.Direction(me.transform.position, r.transform.position), Mathf.CeilToInt(100f * Mathf.Max(0f, r.hp) / _robotMax));
        }

        private static Robottino_Bullet[] _cans = new Robottino_Bullet[0];
        private static float _nextCans;

        /// <summary>A can flies towards you on your line (they need about two seconds). dz + = it passes above you.</summary>
        private static bool CanFlying(Vector3 p, float lane, out float dz)
        {
            float now = Time.realtimeSinceStartup;
            if (now >= _nextCans) { _nextCans = now + 0.1f; _cans = UnityEngine.Object.FindObjectsOfType<Robottino_Bullet>(); }
            dz = 0f; float best = 999f;
            foreach (Robottino_Bullet b in _cans)
            {
                if (b == null || !b.isActiveAndEnabled) continue;
                Vector3 d = b.transform.position - p;
                if (d.x < -1f || d.x > 30f || Mathf.Abs(d.z) > lane || d.x >= best) continue;
                best = d.x; dz = d.z;
            }
            return best < 900f;
        }

        /// <summary>He shoots along his line to the left as soon as somebody stands on it (1.25 units up and down).</summary>
        private static void RobotTick(Character me)
        {
            BOSS_Robottino r = Robot();
            float now = Time.realtimeSinceStartup;
            if (!r.enabled || !Settings.MinigameHelp) return;
            if (Minigames.Active is LVL_PLANE_BOSS_ROBOTTINO_2)
            {
                if (r.hp > _robotMax) { _robotMax = r.hp; _robotStep = 4; }
                int step = Mathf.CeilToInt(4f * Mathf.Max(0f, r.hp) / _robotMax);
                if (step < _robotStep && step > 0) { _robotStep = step; Speech.Say(Loc.T("robot_hp", step * 25), false); }
            }
            if (Autopilot.On || now < _nextTick) return;
            Vector3 p = me.transform.position;
            float dz;
            if (!CanFlying(p, 1.7f, out dz)) return;
            _nextTick = now + 0.12f;
            bool up = DodgeSide(p, dz) > 0f;
            float f = up ? 784f : 330f;
            Speech.Tone(Snd.Minigame, f, 45, 0.6f, 0.7f, 2, up ? f * 1.25f : f * 0.8f, 0);
        }

        private static float _robotSide = 1f;

        /// <summary>Last fight for the autopilot: pick up the bean cans lying around and throw them, stay off the robot's line,
        /// hit back when an enemy is close. (The game's own partner AI loses minutes to the enemies here.)</summary>
        public static void RobotFight(InputState s, Character me)
        {
            BOSS_Robottino r = Robot();
            if (r == null || !r.enabled) return;
            if (me.stateMachine.currentState is CharacterState_THROW) { s.Reset(); s.lookVector = Vector3.right; s.attack1 = InputState.ButtonState.UP; return; } // he throws when the button is let go
            if (!(me.stateMachine.currentState is CharacterState_IDLE || me.stateMachine.currentState is CharacterState_WALK)) return;
            Vector3 p = me.transform.position, q = r.transform.position;
            float now = Time.realtimeSinceStartup;
            s.Reset();
            bool tap = now >= _nextTap;
            RoboTin held = null;
            try { held = me.interactions.GetFirstItemInHands() as RoboTin; } catch { }
            if (held != null || me.interactions.HasItemInHands())
            {
                s.lookVector = Vector3.right;
                if (tap) { _nextTap = now + 0.25f; s.attack1 = InputState.ButtonState.DOWN; }
                return;
            }
            RoboTin best = null; float bd = 999f;
            foreach (RoboTin t in UnityEngine.Object.FindObjectsOfType<RoboTin>())
            {
                if (t == null || !t.isActiveAndEnabled || t.state == PickableItem.STATE.PICKED || t.state == PickableItem.STATE.DROPPING || t.transform.position.y > 2f) continue;
                float d = GameInfo.Flat(t.transform.position, p);
                if (d < bd) { bd = d; best = t; }
            }
            if (best != null)
            {
                IPickableItem first = null;
                try { if (me.interactions.HaveISomePickableItemsAround()) first = me.interactions.GetFirstPickableItem(); } catch { }
                if (first is RoboTin) { if (tap) { _nextTap = now + 0.25f; s.grab = InputState.ButtonState.DOWN; } return; }
                Go(s, best.transform.position - p, bd > 2.5f);
                return;
            }
            // no can left: he shoots new ones only at somebody on his line, so lure him in between
            // (a can that hits somebody is gone, only those that miss stay on the floor: step aside when they fly)
            float cz;
            if (CanFlying(p, 2.3f, out cz))
            {
                Go(s, new Vector3(0, 0, DodgeSide(p, cz)), true);
                return;
            }
            bool lure = Mathf.Repeat(now, 6f) < 4f;
            if (lure)
            {
                float lz = q.z - p.z;
                Vector3 l = new Vector3(q.x - p.x < 7f && q.x > p.x ? -2f : q.x - p.x > 14f ? 2f : 0f, 0, Mathf.Abs(lz) > 0.6f ? lz : 0f);
                if (l != Vector3.zero) Go(s, l, true);
                return;
            }
            if (Combat.NearestHostile != null && Combat.NearestHostileDist < 2.4f)
            {
                Vector3 e = Combat.NearestHostile.transform.position - p;
                if (Mathf.Abs(e.z) > 0.8f) { Go(s, e, false); return; }
                s.lookVector = new Vector3(Mathf.Sign(e.x), 0, 0);
                if (tap) { _nextTap = now + 0.12f; s.attack0 = InputState.ButtonState.DOWN; }
                return;
            }
            // off his line, at a distance
            float dz = p.z - q.z;
            if (!Free(p, _robotSide)) _robotSide = -_robotSide;
            Vector3 v = Vector3.zero;
            if (Mathf.Abs(dz) < 2.6f) v.z = _robotSide;
            if (q.x - p.x < 7f && q.x > p.x) v.x = -1f; else if (q.x - p.x > 13f) v.x = 1f;
            if (v != Vector3.zero) Go(s, v * 3f, true);
        }

        internal static void Go(InputState s, Vector3 v, bool run)
        {
            v.y = 0; v.z *= 2f;
            s.moveVector = s.lookVector = v.normalized;
            if (run) s.run = InputState.ButtonState.PRESSING;
        }

        // ---------------- boss in the amusement park: rocket, charge, lying on the floor ----------------
        private static readonly FieldInfo _pcTarget = AccessTools.Field(typeof(CharacterState_CHARGE_LUNAPARKBOSS), "chargeTarget");
        private static object _parkState;
        private static LVL_LUNAPARK_MiniRocketRail.STATE _parkRail;
        private static bool _parkRocket;
        private static float _parkMax;
        private static int _parkStep = 4;

        private static bool RocketLies(Minigame_LVL_LUNAPARKBOSS b)
        {
            return b.rocketRail.state == LVL_LUNAPARK_MiniRocketRail.STATE.EMPTY && b.pickableRocket.isActiveAndEnabled && b.pickableRocket.state == PickableItem.STATE.DEFAULT;
        }

        private static void ParkTick(Minigame_LVL_LUNAPARKBOSS b, Character me)
        {
            if (!Settings.MinigameHelp || b.boss == null || b.rocketRail == null || b.pickableRocket == null) return;
            Vector3 p = me.transform.position, q = b.boss.transform.position;
            float hp = Mathf.Max(0f, b.boss.stats.health);
            if (hp > _parkMax) { _parkMax = hp; _parkStep = 4; }
            object st = b.boss.stateMachine.currentState;
            bool fresh = st != _parkState;
            _parkState = st;
            int step = _parkMax > 0f ? Mathf.CeilToInt(4f * hp / _parkMax) : 4;
            if (step < _parkStep && step > 0) { _parkStep = step; if (Settings.BossInfo) Speech.Say(Loc.T("park_hp", step * 25), false); }
            LVL_LUNAPARK_MiniRocketRail.STATE rail = b.rocketRail.state;
            bool loaded = rail == LVL_LUNAPARK_MiniRocketRail.STATE.DEFAULT && _parkRail != rail;
            _parkRail = rail;
            bool lies = RocketLies(b), dropped = lies && !_parkRocket;
            _parkRocket = lies;
            if (Autopilot.On || hp <= 0f) return;
            bool bud = GameInfo.IsBud(me);
            if (fresh && st is CharacterState_HITTED_LUNAPARKBOSS)
            {
                Speech.Say(Loc.T("park_down", GameInfo.Direction(p, q)), true);
                return;
            }
            if (fresh && st is CharacterState_CHARGE_LUNAPARKBOSS)
            {
                // he runs in a straight line to the left edge: where does it cross my place?
                Vector3 to = (Vector3)_pcTarget.GetValue(st);
                float k = Mathf.Abs(q.x - to.x) > 1f ? Mathf.Clamp01((q.x - p.x) / (q.x - to.x)) : 0f;
                float z = Mathf.Lerp(q.z, to.z, k), dz = p.z - z;
                if (q.x < p.x || Mathf.Abs(dz) > 3f) { Speech.Say(Loc.T("park_charge"), true); return; }
                float side = dz >= 0f ? 1f : -1f;
                if (!Free(p, side)) side = -side;
                Speech.Say(Loc.T("park_charge_dodge", Loc.T(side > 0 ? "dir_up" : "dir_down")), true);
                return;
            }
            if (loaded) Speech.Say(Loc.T(bud ? "park_loaded_bud" : "park_loaded", GameInfo.Direction(p, b.rocketRail.interactionPoints[0].position), GameInfo.ActionButton("Grab")), false);
            else if (dropped && !bud) Speech.Say(Loc.T("park_rocket", GameInfo.Direction(p, b.pickableRocket.transform.position)), false);
        }

        // ---------------- island boss: the stages of the bridge ----------------
        private static LVL_ISLE_Bridge.STATE _isleState;

        private static void IsleTick(Minigame_LVL_ISLEBOSS b, Character me)
        {
            if (b.bridge == null || b.boss == null) return;
            LVL_ISLE_Bridge.STATE st = b.bridge.state;
            if (st == _isleState) return;
            _isleState = st;
            if (!Settings.MinigameHelp || Autopilot.On) return;
            if (st == LVL_ISLE_Bridge.STATE.SECOND) Speech.Say(Loc.T("isle_second"), false);
            else if (st == LVL_ISLE_Bridge.STATE.BREAKING) Speech.Say(Loc.T("isle_ground", GameInfo.Direction(me.transform.position, b.boss.transform.position)), false);
        }

        /// <summary>State of the park boss for the info key.</summary>
        public static string ParkText()
        {
            Minigame_LVL_LUNAPARKBOSS b = Minigames.Active as Minigame_LVL_LUNAPARKBOSS;
            Character me = GameInfo.Me;
            if (b == null || me == null || b.boss == null || _parkMax <= 0f) return "";
            Vector3 p = me.transform.position;
            string s = Loc.T("park_where", GameInfo.Direction(p, b.boss.transform.position), Mathf.CeilToInt(100f * Mathf.Max(0f, b.boss.stats.health) / _parkMax));
            if (b.rocketRail.state == LVL_LUNAPARK_MiniRocketRail.STATE.DEFAULT) s += " " + Loc.T("park_loaded", GameInfo.Direction(p, b.rocketRail.interactionPoints[0].position));
            else if (RocketLies(b)) s += " " + Loc.T("park_rocket", GameInfo.Direction(p, b.pickableRocket.transform.position)) + " " + Loc.T("park_rail", GameInfo.Direction(p, b.rocketRail.interactionPoints[0].position));
            else if (b.pickableRocket.state == PickableItem.STATE.PICKED) s += " " + Loc.T("park_rail", GameInfo.Direction(p, b.rocketRail.interactionPoints[0].position));
            return s;
        }

        // ---------------- crane hook at the harbour ----------------
        private static readonly FieldInfo _hAi = AccessTools.Field(typeof(LVL_HARBOR_Gancio), "AIst");
        private static readonly FieldInfo _hTarget = AccessTools.Field(typeof(LVL_HARBOR_Gancio), "currentAITarget");
        private static readonly FieldInfo _hLeaving = AccessTools.Field(typeof(LVL_HARBOR_Gancio), "_leaving");

        private static void HookTick(Character me)
        {
            if (!(LevelManager.exists) || Autopilot.On) return;
            float now = Time.realtimeSinceStartup;
            if (_hooks == null)
            {
                _hooks = UnityEngine.Object.FindObjectsOfType<LVL_HARBOR_Gancio>();
                foreach (LVL_HARBOR_Gancio h in _hooks) Log.Write("Kranhaken bei " + GameInfo.V(h.transform.position) + " selbststeuernd " + h.EnableAI + " schlaegt zu " + h.isDamager);
            }
            if (_hooks.Length == 0 || now < _nextTick || !Settings.Hints || GameInfo.Quiet) return;
            Vector3 p = me.transform.position;
            foreach (LVL_HARBOR_Gancio h in _hooks)
            {
                if (h == null || !h.isActiveAndEnabled || !h.EnableAI || !h.isDamager) continue;
                if (_hAi.GetValue(h).ToString() != "MOVING") continue;
                bool falling = (bool)_hLeaving.GetValue(h);
                Vector3 goal = (Vector3)_hTarget.GetValue(h), q = h.transform.position;
                // on its way to a place near you, or already coming down there
                if (Mathf.Abs(goal.x - p.x) > 3.2f || Mathf.Abs(goal.z - p.z) > 2.2f) continue;
                float left = GameInfo.Flat(q, goal);
                if (!falling && (left > 9f || q.y < h.takeHeight - 0.5f)) continue;
                _nextTick = now + Mathf.Lerp(0.08f, 0.35f, Mathf.Clamp01(left / 8f));
                Speech.Tone(Snd.Minigame, 1245, 40, GameInfo.StrongPan(goal.x - p.x), 0.85f, 2, 622, 0);
                if (!_hookSaid) { _hookSaid = true; Speech.Say(Loc.T("hook_warn"), true); }
                return;
            }
        }
    }
}
