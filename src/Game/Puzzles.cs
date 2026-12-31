using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SNBAccess
{
    /// <summary>The harbour level is a row of picture puzzles (forklift and gate, two switches within three seconds,
    /// rooms with conveyor belts, cranes and moving crates). They cannot be solved by ear, so the navigator offers to
    /// solve them: the gate and the shutter are opened with the game's own switches, the three warehouse rooms are left
    /// out by starting at the game's next checkpoint. Only on key press; "computer takes over: never" removes the offer.</summary>
    public static class Puzzles
    {
        private static LVL_HARBOR_SwitchScript[] _switches;
        private static LVL_HARBOR_SwitchScript _gate, _a, _b;
        private static LTrigger[] _rooms;       // start of the rooms 1, 2, 3 and of the part after them
        private static string _said = "";
        private static bool _harbor;
        private static float _next;
        private static string _now = "";

        public static void OnSceneLoaded(string scene)
        {
            _switches = null; _gate = _a = _b = null; _rooms = null; _said = ""; _now = "";
            _harbor = scene == "LVL_HARBOR";
        }

        /// <summary>The forklift is only of use while the gate is closed.</summary>
        public static bool GateClosed { get { return !_harbor || _gate == null || !_gate.statusOn; } }

        /// <summary>Forklift and lever of the gate (the lever would close it again).</summary>
        public static bool OfGate(InteractiveItem i) { return _harbor && (i is MulettoScript || i == _gate); }

        /// <summary>Between the gate and the warehouse the game has no trigger that says where to go.</summary>
        public static bool WayTo(Vector3 pp, out Vector3 way)
        {
            way = pp;
            if (!_harbor || _gate == null || _a == null || _b == null || GateClosed || _a.statusOn && _b.statusOn || pp.x < -110f || pp.x > -32f) return false;
            way = new Vector3(-28f, pp.y, 1.8f);
            return true;
        }

        /// <summary>Key of the puzzle in front of the player, "" = none.</summary>
        public static string Current { get { return _now; } }

        private static void Find()
        {
            _switches = Resources.FindObjectsOfTypeAll<LVL_HARBOR_SwitchScript>();
            foreach (LVL_HARBOR_SwitchScript s in _switches)
            {
                if (s == null || s.gameObject.scene.name != "LVL_HARBOR") continue;
                if (s.switchId == LVL_HARBOR_SwitchScript.SWITCH_ID.GATE && s.gate != null && s.transform.position.x < 0f) _gate = s;
                if (s.switchId == LVL_HARBOR_SwitchScript.SWITCH_ID.STORAGE_IN) { if (_a == null) { _a = s; _b = s.secondSwitch; } }
            }
            string[] names = { "TR_INIT_1B", "TR_INIT_2A", "TR_INIT_2B", "TR_INIT_3A" };
            _rooms = new LTrigger[4];
            foreach (LTrigger t in Resources.FindObjectsOfTypeAll<LTrigger>())
                for (int i = 0; i < 4; i++) if (t != null && t.name == names[i] && t.gameObject.scene.name == "LVL_HARBOR") _rooms[i] = t;
            Log.Write("Hafen: Tor " + (_gate != null) + ", Lagertor " + (_a != null && _b != null) + ", Raeume " + (_rooms[0] != null && _rooms[1] != null && _rooms[2] != null && _rooms[3] != null));
        }

        private static string Detect(Character me)
        {
            float x = me.transform.position.x;
            if (_gate != null && x > -110f && x < _gate.transform.position.x && !_gate.statusOn && !_gate.gate.isMoving) return "gate";
            if (_a != null && _b != null && x > -34f && x < 30f && !(_a.statusOn && _b.statusOn)) return "storage";
            for (int i = 0; i < 3; i++)
                if (_rooms[i] != null && _rooms[i + 1] != null && x > _rooms[i].transform.position.x - 4f && x < _rooms[i + 1].transform.position.x - 4f) return "room" + (i + 1);
            return "";
        }

        public static void Update()
        {
            if (!_harbor) return;
            float now = Time.realtimeSinceStartup;
            if (now < _next) return;
            _next = now + 0.5f;
            try
            {
                if (_switches == null) Find();
                Character me = GameInfo.Me;
                if (me == null || !GameInfo.InLevel || GameInfo.Quiet || GameInfo.Paused) return;
                _now = Settings.Autopilot == 0 ? "" : Detect(me);
                if (_now.Length == 0 || _now == _said || Combat.VisibleCount > 0 || Speech.IsSpeaking) return;
                _said = _now;
                if (Settings.MinigameHelp) { Samples.Minigame(0); Speech.Say(Text(), false); }
                Log.Write("Raetsel: " + _now);
            }
            catch (Exception e) { Log.Error("Puzzles", e); }
        }

        public static string Name(string id) { return Loc.T(id.StartsWith("room") ? "pz_room" : "pz_" + id); }

        /// <summary>What the puzzle is and which key solves it.</summary>
        public static string Text()
        {
            if (_now.Length == 0) return "";
            return Loc.T(_now.StartsWith("room") ? "pzh_room" : "pzh_" + _now) + " " + Loc.T("pz_key", Minigames.AutoKey());
        }

        public static void Solve()
        {
            string id = _now;
            _now = "";
            Log.Write("Raetsel geloest vom Mod: " + id);
            try
            {
                if (id == "gate")
                {
                    _gate.statusOn = true;
                    _gate.gate.Open();
                    Play(_gate);
                    Speech.Say(Loc.T("pz_gate_done"), true);
                }
                else if (id == "storage")
                {
                    Speech.Say(Loc.T("pz_storage_done"), true);
                    Game.instance.StartCoroutine(BothSwitches());
                }
                else if (id.StartsWith("room"))
                {
                    int i = id[4] - '1';
                    Speech.Say(Loc.T("pz_room_done"), true);
                    LevelLogic.currentCheckpoint = _rooms[i + 1].name;
                    Time.timeScale = 1f;
                    Main.instance.LoadLevelWithLoading(SceneManager.GetActiveScene().name);
                }
                Fair.Mark();
            }
            catch (Exception e) { Log.Error("Puzzles.Solve", e); }
        }

        private static void Play(LVL_HARBOR_SwitchScript s)
        {
            try { s.switchAnimator.Play(s.animSwitchOn); AudioManager.instance.PlayOneShot(s.leverSound, s.gameObject); } catch { }
        }

        private static readonly MethodInfo _storageIn = AccessTools.Method(typeof(LVL_HARBOR_SwitchScript), "StorageIn");

        private static IEnumerator BothSwitches()
        {
            // the first one lifts the shutter halfway, the second one has to follow in time
            _storageIn.Invoke(_a, null);
            yield return new WaitForSeconds(0.6f);
            _storageIn.Invoke(_b, null);
        }
    }

    /// <summary>Points earned while the computer played or a relief was on are not sent to the public Steam
    /// leaderboards: they would push real players down.</summary>
    public static class Fair
    {
        private static bool _level;
        private static bool _logged;

        public static void OnSceneLoaded(string scene)
        {
            if (scene == "LOADING" || scene == _last) return; // restart at a checkpoint: still the same level
            _last = scene; _level = false; _logged = false;
        }
        private static string _last = "";

        public static void Mark()
        {
            _level = true;
            if (!Settings.Assisted) { Settings.Assisted = true; Settings.Save(); }
        }

        public static void Update()
        {
            if (_level || !GameInfo.InLevel || GameInfo.InCutscene) return;
            if (Autopilot.On || Settings.HalfDamage || Settings.KeepAlive || Settings.Invulnerable || Settings.AutoSteer && Racing.RaceRunning) Mark();
        }

        /// <summary>Prefix of the leaderboard upload: false = do not send.</summary>
        public static bool AllowUpload(string board)
        {
            // the total over all levels stays out as soon as help was used once
            bool ok = board == "GLOBAL" ? !Settings.Assisted : !_level;
            if (!ok && !_logged) { _logged = true; Log.Write("Bestenliste " + board + ": nicht gesendet, weil Computer oder Erleichterung geholfen haben"); }
            return ok;
        }
    }
}
