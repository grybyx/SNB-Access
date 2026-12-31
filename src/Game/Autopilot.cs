using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SNB.LVL_TRAINBOSS;
using SNB.LVL_TRAINCHASE;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>"The computer takes over": in minigames that can hardly be played by ear the mod plays for the player.
    /// Where the game brings its own computer control for the partner (AI templates), that one steers the hero
    /// (Input_PLAYER.PlugAI); everything else presses the same buttons the player would press.
    /// Switched with the key of the automatic guiding (right stick button, Ctrl+F8).</summary>
    public static class Autopilot
    {
        public enum Job { None, Template, Slap, TrainChase, PlaneChase, Roof, TrainBoss, Beer, Fruit, Duel, Race, CarChase, Stealth, Bikes, Punch, Cabin }

        public static Job Current { get; private set; }
        public static bool On { get; private set; }
        public static bool Available { get { return Settings.Autopilot != 0 && Current != Job.None; } }

        private static readonly FieldInfo _aiField = AccessTools.Field(typeof(Input_PLAYER), "_currentAI");
        private static string _plugged;
        private static Input_PLAYER _pluggedIn;
        private static CharacterCommander _pluggedCmd;
        private static float _nextTap;
        private static int _tap;
        private static bool _userOff;     // switched off by hand for this minigame ("always" must not switch it on again)
        private static object _jobKey;

        public static void OnSceneLoaded()
        {
            On = false; Current = Job.None; _plugged = null; _pluggedIn = null; _pluggedCmd = null; _userOff = false; _jobKey = null;
        }

        // ---------------- which job ----------------
        private static object _keyNow;

        private static Job Detect()
        {
            _keyNow = null;
            if (Racing.RaceRunning) { _keyNow = "race"; return Job.Race; }
            if (Racing.ChaseRunning) { _keyNow = "chase"; return Job.CarChase; }
            Character me = GameInfo.Me;
            if (me == null || !(me.commander is CharacterCommander_PLAYER)) return Job.None;
            LMinigame m = null;
            try { m = Minigames.Active; } catch { }
            if (m != null && m.isActiveAndEnabled)
            {
                _keyNow = m;
                if (m is Minigame_TRAINCHASE) return Job.TrainChase;
                if (m is Minigame_PLANECHASE) return Job.PlaneChase;
                if (m is Minigame_TRAINROOF) return Job.Roof;
                if (m is Minigame_LVL_TRAINBOSS) return Job.TrainBoss;
                if (m is MGBeerSausages) return Job.Beer;
                if (m is Minigame_ThrowBattle) return Job.Fruit;
                if (m is Minigame_Duel) return Job.Duel;
                if (m.GetType().Name.StartsWith("Minigame_SLAPSBURST")) { if (Minigames.Running(m)) return Job.Slap; _keyNow = null; }
                if (m is Minigame_BUMPERCARS || m is Minigame_LVL_LUNAPARKBOSS || m is Minigame_LVL_ISLEBOSS || m is LVL_PLANE_BOSS_ROBOTTINO || m is LVL_PLANE_BOSS_ROBOTTINO_2) return Job.Template;
                if (m is Minigame_PUNGIBALL) { if (Minigames.PunchPower(me) >= 0f || (Current == Job.Punch && On)) return Job.Punch; _keyNow = null; return Job.None; }
                if (m is MG_AIRPORT_BOSS) { if (Hazards.BikesRunning) return Job.Bikes; _keyNow = null; return Job.None; }
                if (Minigames.PlainFight(m)) { if (Minigames.Running(m)) return Job.Template; _keyNow = null; }
                if (m is Minigame_WESTERNBRIDGE && GameInfo.IsBud(me) && !Minigames.BridgeReady) return Job.Template;
            }
            if (Stealth.Active) { _keyNow = "stealth"; return Job.Stealth; }
            if (CabinNow && !GameInfo.IsBud(me)) { _keyNow = "cabin"; return Job.Cabin; }
            _keyNow = null;
            return Job.None;
        }

        /// <summary>Amusement park: Terence has to stop the carousel (over the roof into the cabin, then the switch).</summary>
        public static bool CabinNow
        {
            get
            {
                LevelLogic l = LevelLogic.Instance;
                return l != null && !GameInfo.InCutscene && l.currentLogicItem != null && l.currentLogicItem.name == "TR_switchOff_horses";
            }
        }

        private static readonly FieldInfo _isleGround = AccessTools.Field(typeof(Minigame_LVL_ISLEBOSS), "_zoltanOnGround");

        /// <summary>The game's computer control that fits the moment (the same choice the game makes for the partner).</summary>
        private static string Template(Character me)
        {
            bool bud = GameInfo.IsBud(me);
            if (Current == Job.Stealth) return Stealth.Guard != null ? null : bud ? "Bud/StealthAI" : "Terence/StealthAI";
            if (Current == Job.TrainBoss) return "Terence/MG_WesternBossAI";
            if (Current == Job.Roof) return "Terence/Main";
            if (Current == Job.Fruit) return "Terence/Idle";
            if (Current == Job.Bikes) return "Terence/Main";
            if (Current == Job.Cabin) return "Terence/MG_LunaParkHorsesAI";
            LMinigame m = Minigames.Active;
            int near = 0;
            try { near = LevelManager.instance.GetOppositeCharacters(me, 10f).Count; } catch { }
            if (m is Minigame_BUMPERCARS) return near > 0 ? "Terence/Main" : "Terence/MG_BumperAI";
            if (m is Minigame_LVL_LUNAPARKBOSS)
            {
                if (near > 0) return "Terence/Main";
                if (!bud) return "Terence/MG_LunaParkBossAI";
                return "Bud/MG_LunaParkBossAI";
            }
            if (m is Minigame_LVL_ISLEBOSS)
            {
                bool ground = false;
                try { ground = (bool)_isleGround.GetValue(m); } catch { }
                if (ground) return "Terence/Main";
                // mostly the bridge posts (that ends the fight above), now and then the enemies around
                return near > 0 ? "Terence/Main" : "Terence/MG_IsleBossAI";
            }
            if (Minigames.PlainFight(m)) return "Terence/Main";
            if (m is LVL_PLANE_BOSS_ROBOTTINO || m is LVL_PLANE_BOSS_ROBOTTINO_2) return "Terence/MG_RobottinoBossAI";
            if (m is Minigame_WESTERNBRIDGE) return "Bud/MG_WesternBridgeAI";
            return null;
        }

        private static bool UsesTemplate(Job j)
        {
            return j == Job.Template || j == Job.TrainBoss || j == Job.Roof || j == Job.Fruit || j == Job.Stealth || j == Job.Bikes || j == Job.Cabin;
        }

        // ---------------- switching ----------------
        public static void Toggle()
        {
            if (On) { _userOff = true; Set(false, true); return; }
            if (!Available) return;
            _userOff = false;
            Set(true, true);
        }

        private static void Set(bool on, bool say)
        {
            if (on == On) return;
            On = on;
            Log.Write("Computer uebernimmt: " + (on ? "an" : "aus") + " (" + Current + ")");
            if (!on) { Unplug(); FruitOff(); }
            _nextTap = 0; _tap = 0;
            if (say)
            {
                Samples.Auto(on, 0);
                Speech.Say(Loc.T(on ? "auto_on" : "auto_off"), true);
            }
        }

        private static void Plug(Character me, string t)
        {
            Input_PLAYER ip = me.commander.input as Input_PLAYER;
            if (ip == null) return;
            if (_pluggedIn != null && (_pluggedIn != ip || _pluggedCmd != me.commander)) Unplug();
            bool lost = _aiField != null && _aiField.GetValue(ip) == null;
            if (_plugged == t && !lost) return;
            try
            {
                ip.PlugAI<AI_FC>(me.commander, t);
                _plugged = t; _pluggedIn = ip; _pluggedCmd = me.commander;
                Log.Write("Computer uebernimmt: Steuerung " + t);
            }
            catch (Exception e) { Log.Error("Plug " + t, e); _plugged = t; }
        }

        private static void Unplug()
        {
            try
            {
                if (_pluggedIn != null) { _pluggedIn.RemoveAI(); _pluggedIn._state.Reset(); }
            }
            catch (Exception e) { Log.Error("Unplug", e); }
            _pluggedIn = null; _plugged = null; _pluggedCmd = null;
        }

        /// <summary>The game's computer control of the player's hero is ours (the input patch must let it through).</summary>
        public static bool Steers { get { return On && _pluggedIn != null; } }

        // ---------------- per frame ----------------
        public static void Update()
        {
            Job j = Detect();
            if (j != Current || !object.Equals(_keyNow, _jobKey))
            {
                bool was = On;
                Job old = Current;
                Unplug(); FruitOff();
                Current = j; _jobKey = _keyNow;
                if (j != Job.None) _userOff = false;
                if (j == Job.Cabin && Settings.MinigameHelp) Speech.Say(Loc.T(Settings.Autopilot != 0 ? "cabin_auto" : "cabin"), false);
                if (was) { On = false; Log.Write("Computer uebernimmt: fertig (" + old + ")"); }
                if (was && old != Job.None && j == Job.None && Settings.MinigameHelp && old != Job.Race && old != Job.CarChase && !GameInfo.InCutscene && !(old == Job.Stealth && Stealth.Resuming)) Speech.Say(Loc.T("auto_you"), false);
            }
            if (Current == Job.None) return;
            if (!On && Settings.Autopilot == 2 && !_userOff) Set(true, false);
            if (!On) return;
            Character me = GameInfo.Me;
            if (me == null) return;
            if (UsesTemplate(Current) && !GameInfo.Paused)
            {
                string t = Template(me);
                if (t != null) Plug(me, t); else if (_plugged != null) Unplug();
                if (Current == Job.Fruit) FruitOn(me);
            }
        }

        // ---------------- input (postfix of Input_PLAYER.Update) ----------------
        private static bool Tap(float interval)
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextTap) return false;
            _nextTap = now + interval;
            _tap++;
            return true;
        }

        /// <summary>True when the input of this frame was made here.</summary>
        public static bool Apply(Input_PLAYER ip, Character me)
        {
            if (!On) return false;
            InputState s = ip._state;
            try
            {
                switch (Current)
                {
                    case Job.Slap:
                        s.moveVector = Vector3.zero;
                        s.attack0 = s.attack1 = InputState.ButtonState.OFF;
                        if (Tap(0.09f)) { if ((_tap & 1) == 0) s.attack0 = InputState.ButtonState.DOWN; else s.attack1 = InputState.ButtonState.DOWN; }
                        return true;
                    case Job.TrainChase:
                    case Job.PlaneChase:
                        Rolling.Drive(s, me);
                        return true;
                    case Job.Duel:
                        s.attack0 = Minigames.DuelOnTarget && Tap(0.5f) ? InputState.ButtonState.DOWN : InputState.ButtonState.OFF;
                        s.attack1 = InputState.ButtonState.OFF;
                        s.moveVector = Vector3.zero;
                        return true;
                    case Job.Beer:
                        Beer(s, me);
                        return true;
                    case Job.Roof:
                        {
                            Minigame_TRAINROOF r = Minigames.Active as Minigame_TRAINROOF;
                            if (r != null && r.state == Minigame_TRAINROOF.TrainRoofPhase.QUICKTIME && Tap(0.3f)) s.block = InputState.ButtonState.DOWN;
                            return true;
                        }
                    case Job.TrainBoss:
                        TrainBoss(s, me);
                        return true;
                    case Job.Template:
                        if (Minigames.Active is LVL_PLANE_BOSS_ROBOTTINO_2) Hazards.RobotFight(s, me);
                        else if (Minigames.Active is Minigame_LVL_ISLEBOSS) IsleBoss(s, me);
                        else if (Minigames.Active is Minigame_LVL_LUNAPARKBOSS) { if (!ParkBoss(s, me)) RocketFirst(s, me); }
                        return true;
                    case Job.Fruit:
                        return true;
                    case Job.Punch:
                        s.moveVector = Vector3.zero;
                        s.grab = InputState.ButtonState.OFF;
                        if (Minigames.PunchPower(me) > 0.86f && Tap(0.8f)) s.grab = InputState.ButtonState.DOWN;
                        return true;
                    case Job.Bikes:
                        Hazards.Fight(s, me);
                        return true;
                    case Job.Stealth:
                        // at the last hiding place the game's partner waits for the player: go on out of the area
                        if (Stealth.AtEnd(me)) { s.Reset(); s.moveVector = s.lookVector = Vector3.right; }
                        else if (Stealth.Guard != null) Stealth.SneakPastGuard(s, me);
                        return true;
                }
            }
            catch (Exception e) { Log.Error("Autopilot.Apply", e); }
            return false;
        }

        // ---------------- train boss: the gatling is hit with the cross hair ----------------
        private static readonly FieldInfo _csOffset = AccessTools.Field(typeof(CrossSight), "_offset");

        public static CrossSight MyCross(Character me)
        {
            Minigame_LVL_TRAINBOSS b = Minigames.Active as Minigame_LVL_TRAINBOSS;
            if (b == null) return null;
            return GameInfo.IsBud(me) ? b.budCrossSight : b.terenceCrossSight;
        }

        public static float CrossOffset(CrossSight c)
        {
            try { return ((Vector3)_csOffset.GetValue(c)).magnitude; } catch { return 9f; }
        }

        private static void TrainBoss(InputState s, Character me)
        {
            Minigame_LVL_TRAINBOSS b = Minigames.Active as Minigame_LVL_TRAINBOSS;
            if (b == null || b._minigameState != Minigame_LVL_TRAINBOSS.MINIGAME_STATE.GATLING) return;
            if (!(me.stateMachine.currentState is CharacterState_IDLE)) return;
            CrossSight c = MyCross(me);
            if (c == null) return;
            if (!c.isOn) { if (Tap(0.6f)) s.attack0 = InputState.ButtonState.DOWN; return; }
            s.moveVector = Vector3.zero;
            if (CrossOffset(c) < 0.28f && Tap(0.4f)) s.attack0 = InputState.ButtonState.DOWN;
        }

        /// <summary>Island boss: straight to the posts of the bridge, an enemy close by is fought off now and then; on the ground
        /// the boss himself. The partner template wanders between posts and helpers for many minutes.</summary>
        private static void IsleBoss(InputState s, Character me)
        {
            Minigame_LVL_ISLEBOSS b = Minigames.Active as Minigame_LVL_ISLEBOSS;
            if (b == null || b.bridge == null) return;
            if (me.stateMachine.currentState is CharacterState_THROW) { s.Reset(); s.attack1 = InputState.ButtonState.UP; return; }
            if (!(me.stateMachine.currentState is CharacterState_IDLE || me.stateMachine.currentState is CharacterState_WALK)) return;
            Vector3 pp = me.transform.position;
            if (me.interactions.HasItemInHands()) { s.Reset(); if (Tap(0.3f)) s.attack1 = InputState.ButtonState.DOWN; return; }
            float phase = Mathf.Repeat(Time.realtimeSinceStartup, 7f);
            bool ground = false;
            try { ground = (bool)_isleGround.GetValue(b); } catch { }
            if (Combat.NearestHostile != null && Combat.NearestHostileDist < 2.2f && phase < 2.5f && !(ground && Combat.NearestHostile == b.boss)) return; // the template fights
            Vector3 at, look;
            if (ground)
            {
                if (b.boss == null || b.boss.stats.health <= 0f) return;
                look = b.boss.transform.position;
                at = look + new Vector3(pp.x < look.x ? -1.8f : 1.8f, 0, 0);
            }
            else
            {
                BreakableItem best = null; float bd = 999f;
                BreakableItem[] posts = b.bridge.state == LVL_ISLE_Bridge.STATE.FIRST ? b.bridge.smallTrunks : b.bridge.state == LVL_ISLE_Bridge.STATE.SECOND ? b.bridge.bigTrunks : null;
                if (posts == null) return;
                foreach (BreakableItem x in posts)
                {
                    if (x == null || !x.isActiveAndEnabled) continue;
                    float d = GameInfo.Flat(pp, x.GetNearestAttackPosition(pp));
                    if (d < bd) { bd = d; best = x; }
                }
                if (best == null) return;
                look = best.transform.position; at = best.GetNearestAttackPosition(pp);
            }
            s.Reset();
            Vector3 v = look - pp; v.y = 0;
            if (GameInfo.Flat(pp, at) < 0.45f || (Mathf.Abs(v.z) < 0.8f && Mathf.Abs(v.x) < 2.3f))
            {
                s.lookVector = new Vector3(v.x < 0 ? -1f : 1f, 0, 0);
                if (Tap(0.1f)) s.attack0 = InputState.ButtonState.DOWN;
                return;
            }
            bool ok;
            Vector3 n = Utils.GetFirstPathNode(pp, at, out ok) - pp; n.y = 0;
            if (!ok || n.magnitude < 0.05f) n = at - pp;
            Hazards.Go(s, n, GameInfo.Flat(pp, at) > 5f);
        }

        /// <summary>Amusement park boss: while he lies on the floor every hit counts, so run there and hit him. The templates of
        /// the game's partner do not do that, and they hold on to things they picked up beside the rail.</summary>
        private static bool ParkBoss(InputState s, Character me)
        {
            Minigame_LVL_LUNAPARKBOSS b = Minigames.Active as Minigame_LVL_LUNAPARKBOSS;
            if (b == null || b.boss == null) return false;
            if (me.stateMachine.currentState is CharacterState_THROW) { s.Reset(); s.attack1 = InputState.ButtonState.UP; return true; }
            if (me.interactions.HasItemInHands())
            {
                if (me.interactions.GetFirstItemInHands() == b.pickableRocket) return false;
                s.Reset();
                if (Tap(0.3f)) s.attack1 = InputState.ButtonState.DOWN;
                return true;
            }
            CharacterState st = b.boss.stateMachine.currentState as CharacterState;
            bool down = st is CharacterState_STUNNED_LUNAPARKBOSS || st is CharacterState_HITTED_LUNAPARKBOSS;
            if (!down && b.rocketRail.state != LVL_LUNAPARK_MiniRocketRail.STATE.FLYING) return false;
            if (!(me.stateMachine.currentState is CharacterState_IDLE || me.stateMachine.currentState is CharacterState_WALK)) return false;
            Vector3 pp = me.transform.position, q = b.boss.transform.position, d = q - pp; d.y = 0;
            s.Reset();
            if (Mathf.Abs(d.z) < 0.7f && Mathf.Abs(d.x) < 2.4f)
            {
                s.lookVector = new Vector3(d.x < 0 ? -1f : 1f, 0, 0);
                if (down && Tap(0.1f)) s.attack0 = InputState.ButtonState.DOWN;
                return true;
            }
            bool ok;
            Vector3 goal = q + new Vector3(d.x < 0 ? 1.8f : -1.8f, 0, 0);
            Vector3 v = Utils.GetFirstPathNode(pp, goal, out ok) - pp; v.y = 0;
            if (!ok || v.magnitude < 0.05f) v = goal - pp;
            v.y = 0;
            Hazards.Go(s, v, d.magnitude > 4f);
            return true;
        }

        /// <summary>Amusement park boss as Terence: the game's Bud launches the rocket only after somebody has used the
        /// rail once. Terence goes there and hits it.</summary>
        private static void RocketFirst(InputState s, Character me)
        {
            Minigame_LVL_LUNAPARKBOSS b = Minigames.Active as Minigame_LVL_LUNAPARKBOSS;
            if (b == null || GameInfo.IsBud(me) || _plugged != "Terence/MG_LunaParkBossAI" || b.rocketRail.someoneAlreadyUsedMe || b.rocketRail.state != LVL_LUNAPARK_MiniRocketRail.STATE.DEFAULT) return;
            Vector3 pp = me.transform.position, goal = b.rocketRail.interactionPoints[0].transform.position;
            s.Reset();
            if (GameInfo.Flat(pp, goal) < 0.8f)
            {
                s.lookVector = b.rocketRail.transform.position - pp;
                if (Tap(0.8f)) s.grab = InputState.ButtonState.DOWN;
                return;
            }
            bool ok;
            Vector3 v = Utils.GetFirstPathNode(pp, goal, out ok) - pp; v.y = 0;
            s.moveVector = s.lookVector = v.normalized;
        }

        // ---------------- beer and sausages ----------------
        private static readonly FieldInfo _bSym = AccessTools.Field(typeof(MGBeerSausagesTrack), "currentSymbol");
        private static readonly MethodInfo _bArea = AccessTools.Method(typeof(MGBeerSausagesTrack), "SymbolInSuccessArea");
        private static readonly MethodInfo _bCan = AccessTools.Method(typeof(MGBeerSausagesTrack), "CanDrink");
        private static MGBeerSausagesSymbol _bLast;

        private static void Beer(InputState s, Character me)
        {
            s.Reset();
            MGBeerSausages g = Minigames.Active as MGBeerSausages;
            if (g == null) return;
            MGBeerSausagesTrack t = GameInfo.IsBud(me) ? g.BudTrack : g.TerenceTrack;
            if (t == null) return;
            if (t.status == MGBeerSausagesTrack.STATUS.DRINKING) { if (Tap(0.35f)) s.grab = InputState.ButtonState.DOWN; return; }
            if (t.status != MGBeerSausagesTrack.STATUS.EATING) return;
            MGBeerSausagesSymbol sym = _bSym.GetValue(t) as MGBeerSausagesSymbol;
            if (sym != null && sym != _bLast && (bool)_bArea.Invoke(t, null))
            {
                _bLast = sym;
                switch (sym.input)
                {
                    case MGBeerSausagesSymbol.Input.Left: s.moveVector = Vector3.left; break;
                    case MGBeerSausagesSymbol.Input.Right: s.moveVector = Vector3.right; break;
                    case MGBeerSausagesSymbol.Input.Up: s.moveVector = Vector3.forward; break;
                    case MGBeerSausagesSymbol.Input.Down: s.moveVector = Vector3.back; break;
                    case MGBeerSausagesSymbol.Input.Attack0: s.attack0 = InputState.ButtonState.DOWN; break;
                    case MGBeerSausagesSymbol.Input.Attack1: s.attack1 = InputState.ButtonState.DOWN; break;
                    case MGBeerSausagesSymbol.Input.Block: s.block = InputState.ButtonState.DOWN; break;
                }
                return;
            }
            if (t.currentSpeed > 0.6f && (bool)_bCan.Invoke(t, null) && Tap(0.5f)) s.grab = InputState.ButtonState.DOWN;
        }

        // ---------------- fruit battle: the game's own throwing control, as for the partner ----------------
        private static readonly FieldInfo _fBud = AccessTools.Field(typeof(Minigame_ThrowBattle), "aiBud");
        private static readonly FieldInfo _fTer = AccessTools.Field(typeof(Minigame_ThrowBattle), "aiTerence");
        private static Minigame_ThrowBattle _fruit;
        private static FieldInfo _fruitField;

        private static void FruitOn(Character me)
        {
            Minigame_ThrowBattle m = Minigames.Active as Minigame_ThrowBattle;
            if (m == null || _fruit == m) return;
            _fruit = m;
            _fruitField = GameInfo.IsBud(me) ? _fBud : _fTer;
            try
            {
                me.interactions.DropAllItems();
                ThrowBattle_EnemyAI ai = new ThrowBattle_EnemyAI();
                ai.Init(me, m.itemAI, m.launchPositionsAI, new List<Character>(m.enemies), true);
                ai.minPauseBetweenThrow = 0.6f; ai.maxPauseBetweenThrow = 1.2f;
                ai.Start();
                _fruitField.SetValue(m, ai);
            }
            catch (Exception e) { Log.Error("FruitOn", e); }
        }

        private static void FruitOff()
        {
            if (_fruit == null) return;
            try { _fruitField.SetValue(_fruit, null); } catch { }
            _fruit = null;
        }
    }

    /// <summary>Horse and motorcycle chases: rolling barrels and crates come from the right. Warning ticks for the player,
    /// steering for the autopilot.</summary>
    public static class Rolling
    {
        private static readonly FieldInfo _tb = AccessTools.Field(typeof(Minigame_TRAINCHASE), "_barrels");
        private static readonly FieldInfo _pb = AccessTools.Field(typeof(Minigame_PLANECHASE), "_barrels");
        private const float Lane = 1.7f;
        private static float _nextTick, _nextJumpTone;
        private const float Clear = 2.4f;
        private static float _lo, _hi, _lastZ, _lastV;
        private static int _still;
        private static float _nextJump;
        private static int _lastPercent = -1;
        private static float _nextLog;

        public static void Begin() { _lastPercent = -1; _nextTick = 0; _lo = _hi = 0; _lastV = 0; _still = 0; }

        private static bool Get(Character me, out Vector3 p, out IList barrels, out bool horse)
        {
            p = Vector3.zero; barrels = null; horse = false;
            LMinigame m = Minigames.Active;
            bool bud = GameInfo.IsBud(me);
            if (m is Minigame_TRAINCHASE)
            {
                Minigame_TRAINCHASE t = (Minigame_TRAINCHASE)m;
                p = (bud ? t.budHorse : t.terenceHorse).transform.position;
                barrels = _tb.GetValue(t) as IList; horse = true;
                return true;
            }
            if (m is Minigame_PLANECHASE)
            {
                Minigame_PLANECHASE t = (Minigame_PLANECHASE)m;
                p = (bud ? t.budMoto : t.terenceMoto).transform.position;
                barrels = _pb.GetValue(t) as IList;
                return true;
            }
            return false;
        }

        /// <summary>Nearest barrel ahead in the own lane; dx = distance ahead, dz = barrel further up (+) or down (-).</summary>
        private static bool Threat(Vector3 p, IList barrels, float range, float lane, out float dx, out float dz)
        {
            dx = 999f; dz = 0f;
            if (barrels == null) return false;
            foreach (object o in barrels)
            {
                RollingBarrel b = o as RollingBarrel;
                if (b == null) continue;
                Vector3 q = b.transform.position;
                float x = q.x - p.x, z = q.z - p.z;
                if (x < -1.2f || x > range || Mathf.Abs(z) > lane) continue;
                if (x < dx) { dx = x; dz = z; }
            }
            return dx < 900f;
        }

        public static void Drive(InputState s, Character me)
        {
            Vector3 p; IList bs; bool horse;
            s.Reset();
            if (!Get(me, out p, out bs, out horse)) return;
            float dx, dz;
            Vector3 v;
            float xGoal = horse ? 3f : -224f;
            Minigame_TRAINCHASE t = Minigames.Active as Minigame_TRAINCHASE;
            if (t != null && t.state == Minigame_TRAINCHASE.MINIGAME_STATE.TRAIN_NEAR) v = Vector3.right;
            else v = new Vector3(Mathf.Clamp((horse ? 0.43f : 0.25f) + (xGoal - p.x) * 0.25f, -0.4f, 1f), 0, 0);
            // the free line with the least danger, near the own one; the edges are learned when the vehicle does not move further
            if (_hi <= _lo) { _lo = horse ? -8.6f : -9.6f; _hi = horse ? -3f : -0.8f; }
            if (Mathf.Abs(_lastV) > 0.5f)
            {
                if (Mathf.Abs(p.z - _lastZ) < 0.004f) { if (++_still > 12) { if (_lastV > 0) _hi = Mathf.Max(_lo + 3f, p.z - 0.05f); else _lo = Mathf.Min(_hi - 3f, p.z + 0.05f); _still = 0; } }
                else _still = 0;
            }
            _lastZ = p.z;
            float best = float.MaxValue, goal = p.z;
            for (float z = _lo; z <= _hi + 0.01f; z += 0.4f)
            {
                float c = Mathf.Abs(z - p.z) * 0.12f + Mathf.Abs(z - (_lo + _hi) * 0.5f) * 0.03f;
                if (bs != null)
                    foreach (object o in bs)
                    {
                        RollingBarrel br = o as RollingBarrel;
                        if (br == null) continue;
                        Vector3 q = br.transform.position;
                        float x = q.x - p.x;
                        if (x < -2.5f || x > 20f) continue;
                        float d = Mathf.Abs(q.z - z);
                        if (d < Clear) c += (Clear - d + 0.6f) * 14f / (Mathf.Max(0f, x) + 2f);
                        // do not drive through a barrel right beside you
                        if (x < 3f && (q.z - p.z) * (z - p.z) > 0 && Mathf.Abs(z - p.z) > Mathf.Abs(q.z - p.z)) c += 6f;
                    }
                if (c < best) { best = c; goal = z; }
            }
            float gz = goal - p.z;
            v.z = Mathf.Abs(gz) < 0.12f ? 0f : Mathf.Clamp(gz * 1.6f, -1f, 1f) * (horse ? 1f : 2f);
            _lastV = v.z;
            if (Threat(p, bs, 3.6f, 1.6f, out dx, out dz) && horse && Time.time > _nextJump) { _nextJump = Time.time + 1.2f; s.attack0 = InputState.ButtonState.DOWN; }
            s.moveVector = v; s.lookVector = Vector3.right;
            if (Time.realtimeSinceStartup > _nextLog) { _nextLog = Time.realtimeSinceStartup + 5f; Log.Verbose("Verfolgung: " + GameInfo.V(p) + " Faesser " + (bs != null ? bs.Count : 0)); }
        }

        /// <summary>Warning ticks: a barrel rolls towards you in your lane. Faster = closer. High = dodge up, low = dodge
        /// down. A bright double tone means jump now (horse only).</summary>
        public static void Tick(Character me)
        {
            Vector3 p; IList bs; bool horse;
            if (!Settings.MinigameHelp || !Get(me, out p, out bs, out horse)) return;
            float now = Time.realtimeSinceStartup;
            Progress();
            if (Autopilot.On) return;
            float dx, dz;
            if (!Threat(p, bs, 16f, Lane, out dx, out dz)) return;
            if (horse && dx < 4.2f && dx > 1f)
            {
                if (now >= _nextJumpTone)
                {
                    _nextJumpTone = now + 1f;
                    Speech.Tone(Snd.Minigame, 1318, 45, 0, 0.9f, 1, 1318, 0);
                    Speech.Tone(Snd.Minigame, 1760, 70, 0, 0.9f, 1, 1760, 60);
                }
                return;
            }
            if (now < _nextTick) return;
            _nextTick = now + Mathf.Lerp(0.09f, 0.4f, Mathf.Clamp01(dx / 14f));
            bool up = dz <= 0;
            if (p.z > (horse ? -2.5f : -1.2f)) up = false;
            if (p.z < -8.8f) up = true;
            float f = up ? 784f : 330f;
            Speech.Tone(Snd.Minigame, f, 45, 0.35f, 0.7f, 0, up ? f * 1.2f : f * 0.83f, 0);
        }

        private static readonly FieldInfo _startCount = AccessTools.Field(typeof(Minigame_PLANECHASE), "_startCountDown");

        /// <summary>Every quarter of the chase is announced.</summary>
        private static void Progress()
        {
            int pc = -1; string extra = "";
            Minigame_TRAINCHASE t = Minigames.Active as Minigame_TRAINCHASE;
            Minigame_PLANECHASE a = Minigames.Active as Minigame_PLANECHASE;
            if (t != null) pc = t.state == Minigame_TRAINCHASE.MINIGAME_STATE.TRAIN_FAR ? Mathf.RoundToInt(100f * t.chaseValue / Mathf.Max(1f, t.chaseMax)) : (t.state == Minigame_TRAINCHASE.MINIGAME_STATE.TRAIN_NEAR ? 100 : -1);
            else if (a != null && a.state == Minigame_PLANECHASE.MINIGAME_STATE.PLANE_FAR)
            {
                pc = Mathf.RoundToInt(100f * (1f - Mathf.Clamp01(a.airplaneDX / 30f)));
                extra = " " + Loc.T("chase_time", Mathf.CeilToInt(a.countdown));
            }
            if (pc < 0) return;
            int step = pc / 25;
            if (_lastPercent < 0) { _lastPercent = step; return; }
            if (step == _lastPercent) return;
            bool more = step > _lastPercent;
            _lastPercent = step;
            if (t != null && step == 4) Speech.Say(Loc.T("chase_near"), false);
            else if (more || step == 0) Speech.Say(Loc.T("chase_percent", step * 25) + extra, false);
        }
    }

    /// <summary>Sneaking in the laboratory (cameras, lasers, guards behind windows).</summary>
    public static class Stealth
    {
        private static float _next;
        private static bool _wasActive;
        private static bool _wasSafe;
        private static float _saidAt;
        public static bool Resuming { get { return _resume; } }

        private static bool _resume;   // the automatic guiding was running when the sneaking part began

        public static void OnSceneLoaded() { _wasActive = false; _resume = false; }

        // ---------------- the guard behind the windows ----------------
        // He walks up and down and sees everything within 5 units in the direction he walks (both sides when he stands).
        // Standing still behind a table hides. The game's own sneaking control does not look out for him, because the
        // game does not raise the alarm for the computer partner.
        private static readonly FieldInfo _gStatus = AccessTools.Field(typeof(LVL_LAB_WindowGuard), "enemy_guard_status");
        private static readonly FieldInfo _gIdx = AccessTools.Field(typeof(LVL_LAB_WindowGuard), "iPosition");
        private static LVL_LAB_WindowGuard _guard;
        private static LVL_LAB_Stealth_TriggerArea _guardArea;

        /// <summary>The guard of the present sneaking area, null when it has none.</summary>
        public static LVL_LAB_WindowGuard Guard
        {
            get
            {
                LVL_LAB_Stealth_TriggerArea a = LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea;
                if (a == null) return null;
                if (a != _guardArea)
                {
                    _guardArea = a; _guard = null; _sneakTo = null;
                    foreach (LVL_LAB_WindowGuard g in UnityEngine.Object.FindObjectsOfType<LVL_LAB_WindowGuard>()) if (g.myStealthArea == a) _guard = g;
                }
                return _guard;
            }
        }

        private static LVL_LAB_Stealth_SafeNode OnNode(Character me)
        {
            return GameInfo.IsBud(me) ? LVL_LAB_Stealth_SafeNode.BudOnSafeNode : LVL_LAB_Stealth_SafeNode.TerenceOnSafeNode;
        }

        /// <summary>The way from here to x can be run without being seen by the guard.</summary>
        private static bool FreeOfGuard(LVL_LAB_WindowGuard g, float from, float to)
        {
            const float Time = 1.5f;                        // seconds one leg takes, with reserve
            string st = _gStatus.GetValue(g).ToString();
            float gx = g.enemy.transform.position.x, off = gx - g.enemy.transform.localPosition.x;
            float turn = g.positions[(int)_gIdx.GetValue(g)] + off;
            float lo = Mathf.Min(from, to), hi = Mathf.Max(from, to), see = g.SAFE_DISTANCE + 0.8f;
            float gLo = gx, gHi = gx;
            bool turns = false;
            if (st == "SX") { gLo = gx - g.speed * Time; turns = gLo <= turn; }
            else if (st == "DX") { gHi = gx + g.speed * Time; turns = gHi >= turn; }
            else { gLo -= g.speed * Time * 0.7f; gHi += g.speed * Time * 0.7f; turns = true; }
            if (hi < gLo - see || lo > gHi + see) return true;    // far away all the time
            if (turns) return false;                              // he stops or turns while you are near
            return st == "SX" ? lo > gx + 0.7f : hi < gx - 0.7f;  // behind his back
        }

        private static readonly FieldInfo _lIdx = AccessTools.Field(typeof(LVL_LAB_Laser), "iPosition");

        /// <summary>No laser beam on the way hangs low or comes down.</summary>
        private static bool FreeOfLasers(float from, float to)
        {
            float lo = Mathf.Min(from, to) - 0.5f, hi = Mathf.Max(from, to) + 0.5f;
            foreach (LVL_LAB_Laser l in UnityEngine.Object.FindObjectsOfType<LVL_LAB_Laser>())
            {
                Vector3 p = l.transform.position;
                if (p.x < lo || p.x > hi) continue;
                bool rising = false;
                try { rising = l.positions[(int)_lIdx.GetValue(l)] > p.y; } catch { }
                if (p.y < 4.6f || (!rising && p.y < 5.6f)) return false;
            }
            return true;
        }

        /// <summary>The way to the next hiding place is free of guards, lasers and cameras right now.</summary>
        public static bool WayFree(Character me, Vector3 pp, LVL_LAB_Stealth_SafeNode next)
        {
            if (next == null) return true;
            LVL_LAB_WindowGuard g = Guard;
            if (g != null && !FreeOfGuard(g, pp.x, next.transform.position.x)) return false;
            foreach (LVL_LAB_StealthObstacle o in next.NextObstables)
                if (o != null && !(o is LVL_LAB_WindowGuard) && !o.IsSafe(me)) return false;
            return FreeOfLasers(pp.x, next.transform.position.x);
        }

        private static LVL_LAB_Stealth_SafeNode _sneakTo;
        private static float _hopAt;

        public static void SneakPastGuard(InputState s, Character me)
        {
            s.Reset();
            LVL_LAB_Stealth_TriggerArea area = LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea;
            Vector3 pp = me.transform.position;
            if (_sneakTo == null)
            {
                LVL_LAB_Stealth_SafeNode next = null;
                foreach (LVL_LAB_Stealth_SafeNode n in area.SafeNodes) if (n.transform.position.x > pp.x + 1f) { next = n; break; }
                if (next == null) return;
                bool first = next == area.SafeNodes[0];
                if (!first && !WayFree(me, pp, next)) return; // wait hidden
                _sneakTo = next; _hopAt = Time.time;
                Log.Verbose("Schleichen: zu " + next.name + ", Waechter " + _gStatus.GetValue(Guard) + " bei " + Guard.enemy.transform.position.x.ToString("F1") + ", ich " + pp.x.ToString("F1"));
            }
            Vector3 d = _sneakTo.transform.position - pp; d.y = 0;
            if (d.magnitude < 0.35f || (OnNode(me) == _sneakTo && Mathf.Abs(d.x) < 0.4f && Mathf.Abs(d.z) < 0.6f) || Time.time - _hopAt > 6f) { _sneakTo = null; return; }
            d.z *= 2f;
            s.moveVector = s.lookVector = d.normalized;
            if (Mathf.Abs(d.x) > 2f) s.run = InputState.ButtonState.PRESSING;
        }

        public static bool AtEnd(Character me)
        {
            LVL_LAB_Stealth_TriggerArea area = LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea;
            bool bud = GameInfo.IsBud(me);
            LVL_LAB_Stealth_SafeNode on = bud ? LVL_LAB_Stealth_SafeNode.BudOnSafeNode : LVL_LAB_Stealth_SafeNode.TerenceOnSafeNode;
            if (area == null || area.SafeNodes.Count == 0) return false;
            LVL_LAB_Stealth_SafeNode last = area.SafeNodes[area.SafeNodes.Count - 1];
            return on == last || me.transform.position.x > last.transform.position.x;
        }

        public static bool Active
        {
            get
            {
                try
                {
                    if (GameInfo.SceneName != "LVL_LAB" || LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea == null || GameInfo.InCutscene) return false;
                    Character me = GameInfo.Me;
                    return me != null && me.interactions.stealthMode;
                }
                catch { return false; }
            }
        }

        public static void Update()
        {
            bool a = Active;
            Character me = GameInfo.Me;
            float now = Time.realtimeSinceStartup;
            if (a && !_wasActive && Navigator.WalkActive)
            {
                // the automatic guiding would run straight into the cameras: the computer sneaks, then the guiding goes on
                Navigator.StopWalk(null);
                Autopilot.Update();
                if (Settings.Autopilot != 0) { _resume = true; if (!Autopilot.On) Autopilot.Toggle(); _saidAt = now; Speech.Say(Loc.T("stealth_auto"), true); }
            }
            if (!a && _wasActive && _resume)
            {
                _resume = false;
                if (!GameInfo.Quiet && !Navigator.WalkActive) Navigator.ToggleWalk();
            }
            if (a && !Autopilot.On) _resume = false;
            if (a && !_wasActive && now - _saidAt > 20f && Settings.MinigameHelp)
            {
                _saidAt = now;
                Samples.Minigame(0);
                Speech.Say(Loc.T("stealth_start") + " " + Minigames.AutoHint(), true);
                Log.Write("Schleichstelle: " + LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea.name);
            }
            _wasActive = a;
            if (!a || !Settings.MinigameHelp || Autopilot.On || GameInfo.Quiet || now < _next) return;
            try
            {
                LVL_LAB_Stealth_TriggerArea area = LVL_LAB_Stealth_TriggerArea.currentStealthTriggerArea;
                bool bud = GameInfo.IsBud(me);
                LVL_LAB_Stealth_SafeNode on = bud ? LVL_LAB_Stealth_SafeNode.BudOnSafeNode : LVL_LAB_Stealth_SafeNode.TerenceOnSafeNode;
                LVL_LAB_Stealth_SafeNode goal = bud ? area.BudNextNode : area.TerenceNextNode;
                Vector3 pp = me.transform.position;
                bool safe = WayFree(me, pp, goal);
                // high ticks = the way is free, low = wait. The side is the direction of the next hiding place.
                float pan = goal != null ? GameInfo.StrongPan(goal.transform.position.x - pp.x) : 0.6f;
                _next = now + (safe ? 0.22f : 0.6f);
                float f = safe ? 1046f : 196f;
                Speech.Tone(Snd.Minigame, f, safe ? 45 : 90, pan, safe ? 0.8f : 0.6f, 0, f, 0);
                if (safe != _wasSafe) Log.Verbose("Schleichen: " + (safe ? "frei" : "warten") + (on != null ? " bei " + on.name : ""));
                _wasSafe = safe;
            }
            catch (Exception e) { Log.Error("Stealth", e); _next = now + 2f; }
        }
    }
}
