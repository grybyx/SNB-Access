using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SNBAccess
{
    /// <summary>Helpers to read the game: language, player, quiet states, units, button names, text cleanup.</summary>
    public static class GameInfo
    {
        /// <summary>One game unit in metres (Terence is 4.3 units tall, about 1.8 m).</summary>
        public const float MetersPerUnit = 0.42f;

        public static bool LanguageKnown;
        public static string LangId = "eng";
        public static string SceneName = "";
        private static string _pendingLang;
        private static float _pendingSince;
        public static float LangChangedAt = -100f;

        private static readonly FieldInfo _locInst = AccessTools.Field(typeof(Localization), "_instance");
        private static readonly FieldInfo _gameInst = AccessTools.Field(typeof(Game), "_instance");
        private static readonly FieldInfo _gameState = AccessTools.Field(typeof(Game), "_currentState");
        private static readonly FieldInfo _optInst = AccessTools.Field(typeof(Options), "_instance");

        public static void Update()
        {
            SceneName = SceneManager.GetActiveScene().name;
            try
            {
                Localization loc = _locInst != null ? _locInst.GetValue(null) as Localization : null;
                if (loc == null) return;
                string id = loc.currentLangID;
                if (string.IsNullOrEmpty(id)) return;
                // the saved language is applied when the game loads its options
                bool optionsLoaded = false;
                try { optionsLoaded = _optInst != null && _optInst.GetValue(null) != null; } catch { }
                if (!optionsLoaded && Time.realtimeSinceStartup < 20f) return;
                float now = Time.realtimeSinceStartup;
                if (id != _pendingLang) { _pendingLang = id; _pendingSince = now; }
                // the game starts with English and switches to the saved language a moment later: wait until it is stable
                if (id != LangId || !LanguageKnown)
                {
                    if (now - _pendingSince < 1.2f) return;
                    bool first = !LanguageKnown;
                    string old = LangId;
                    LangId = id;
                    LanguageKnown = true;
                    LangChangedAt = now;
                    Log.Write(first ? "Spielsprache: " + id : "Spielsprache gewechselt: " + old + " -> " + id);
                    LocDump.Request(id);
                }
            }
            catch (Exception e) { Log.Error("GameInfo.Update", e); }
        }

        // ---------------- game objects ----------------
        public static Game GameObj
        {
            get { try { Game g = _gameInst.GetValue(null) as Game; return g != null ? g : null; } catch { return null; } }
        }

        public static GameState CurrentState
        {
            get
            {
                Game g = GameObj;
                if (g == null) return null;
                try { return _gameState.GetValue(g) as GameState; } catch { return null; }
            }
        }

        public static bool InLevel { get { return LevelManager.exists && GameObj != null; } }

        /// <summary>The character of the blind player (player 1), null outside a level.</summary>
        public static Character Me
        {
            get
            {
                if (!LevelManager.exists) return null;
                try
                {
                    LevelManager lm = LevelManager.instance;
                    global::Player p = PlayerManager.players[0];
                    Character c = null;
                    if (p.character == global::Player.CHARACTER.BUD) c = lm.bud;
                    else if (p.character == global::Player.CHARACTER.TERENCE) c = lm.terence;
                    if (c == null)
                    {
                        if (lm.terence != null && lm.terence.commander is CharacterCommander_PLAYER) c = lm.terence;
                        else c = lm.bud;
                    }
                    return c != null ? c : null;
                }
                catch { return null; }
            }
        }

        /// <summary>The other one of the two heroes (computer partner in single player).</summary>
        public static Character Friend
        {
            get
            {
                Character me = Me;
                if (me == null) return null;
                try
                {
                    Character f = LevelManager.instance.GetFriend(me);
                    return f != null ? f : null;
                }
                catch { return null; }
            }
        }

        public static bool IsBud(Character c)
        {
            try { return c != null && LevelManager.exists && c == LevelManager.instance.bud; } catch { return false; }
        }

        public static bool IsHero(Character c)
        {
            try { return c != null && LevelManager.exists && (c == LevelManager.instance.bud || c == LevelManager.instance.terence); } catch { return false; }
        }

        public static string HeroName(Character c)
        {
            if (c == null) return "";
            if (LevelManager.exists)
            {
                if (c == LevelManager.instance.bud) return "Bud";
                if (c == LevelManager.instance.terence) return "Terence";
            }
            return Readable(c.name);
        }

        public static bool InCutscene { get { try { return Cutscene.currentCutscene != null; } catch { return false; } } }
        public static bool InMinigame { get { try { return Minigames.Active != null; } catch { return false; } } }

        public static bool Paused
        {
            get
            {
                Game g = GameObj;
                if (g == null) return false;
                try { return g.isPaused; } catch { return false; }
            }
        }

        public static bool IsStateOf<T>(Character c)
        {
            try { return c != null && c.stateMachine != null && c.stateMachine.currentState is T; } catch { return false; }
        }

        private static readonly System.Reflection.FieldInfo _die = HarmonyLib.AccessTools.Field(typeof(CharacterState_STUNNED_PLAYER), "goingToDie");

        /// <summary>Knocked out: lies there until the partner helps. A heavy blow uses the same state, but then the hero
        /// gets up again by himself (goingToDie off).</summary>
        public static bool IsKo(Character c)
        {
            if (!IsStateOf<CharacterState_STUNNED_PLAYER>(c)) return false;
            try { return (bool)_die.GetValue(c.stateMachine.currentState); } catch { return true; }
        }

        /// <summary>True when orientation sounds and gameplay announcements must be silent.</summary>
        public static bool Quiet
        {
            get
            {
                if (ModMenu.IsOpen || Controls.IsOpen || SceneAi.Active) return true;
                if (!InLevel) return true;
                if (Paused) return true;
                GameState st = CurrentState;
                if (st != null && !(st is GameState_BEATEMUP)) return true;
                if (InCutscene) return true;
                if (Time.timeScale < 0.01f) return true;
                try { if (LevelManager.instance.isGameOver) return true; } catch { }
                Character me = Me;
                if (me == null || !me.gameObject.activeInHierarchy) return true;
                if (IsStateOf<CharacterState_CUTSCENE>(me) || IsStateOf<CharacterState_MINIGAME>(me)) return true;
                return false;
            }
        }

        /// <summary>Seconds since the scene was loaded.</summary>
        public static float LevelTime { get { return Time.timeSinceLevelLoad / Mathf.Max(0.5f, Time.timeScale); } }

        /// <summary>The player can move the character right now.</summary>
        public static bool CanAct
        {
            get
            {
                if (Quiet) return false;
                Character me = Me;
                if (IsStateOf<CharacterState_DEAD>(me) || IsStateOf<CharacterState_STUNNED>(me)) return false;
                return true;
            }
        }

        // ---------------- buttons ----------------
        /// <summary>Spoken name of the button the game uses for an action ("Attack0", "Grab", "Block", ...).</summary>
        public static string ActionButton(string action)
        {
            string s = FindButton(action);
            string known;
            string key = action + (ModInput.PadConnected ? "/p" : "/k");
            if (s != null) { _buttons[key] = s; return s; }
            // the maps are off while the mod menu is open: the last known name
            return _buttons.TryGetValue(key, out known) ? known : Loc.T("act_" + action);
        }

        private static readonly Dictionary<string, string> _buttons = new Dictionary<string, string>();

        /// <summary>Remembers the buttons of all actions (before the mod menu switches the controls off).</summary>
        public static void RememberButtons()
        {
            foreach (string a in new string[] { "Attack0", "Attack1", "Block", "Grab", "Run", "Switch" }) ActionButton(a);
        }

        private static string FindButton(string action)
        {
            try
            {
                Character me = Me;
                Input_PLAYER ip = null;
                if (me != null && me.commander is CharacterCommander_PLAYER) ip = me.commander.input as Input_PLAYER;
                if (ip == null && LevelManager.exists)
                {
                    foreach (Character c in new Character[] { LevelManager.instance.terence, LevelManager.instance.bud })
                        if (c != null && c.commander is CharacterCommander_PLAYER) { ip = c.commander.input as Input_PLAYER; break; }
                }
                if (ip != null)
                {
                    Rewired.ControllerType ct;
                    string b = ip.GetActionButton(action, out ct);
                    if (!string.IsNullOrEmpty(b)) return ElementName(b, ct == Rewired.ControllerType.Keyboard);
                }
                // outside a level: the first joystick map of player 1
                if (Rewired.ReInput.isReady)
                {
                    Rewired.Player rp = Rewired.ReInput.players.GetPlayer(0);
                    Rewired.InputAction ia = Rewired.ReInput.mapping.GetAction(action);
                    if (rp != null && ia != null)
                    {
                        Rewired.ActionElementMap m = rp.controllers.maps.GetFirstElementMapWithAction(Rewired.ControllerType.Joystick, ia.id, true);
                        if (m != null) return ElementName(m.elementIdentifierName, false);
                        m = rp.controllers.maps.GetFirstElementMapWithAction(Rewired.ControllerType.Keyboard, ia.id, true);
                        if (m != null) return ElementName(m.elementIdentifierName, true);
                    }
                }
            }
            catch (Exception e) { Log.Error("ActionButton", e); }
            return null;
        }

        /// <summary>Spoken name of a Rewired element ("Right Shoulder" -> "RB").</summary>
        public static string ElementName(string n, bool keyboard)
        {
            if (string.IsNullOrEmpty(n)) return "";
            string s = n.Replace(" Button", "").Replace(" button", "").Trim();
            if (keyboard) return Loc.T("key_named", s);
            string l = s.ToLowerInvariant();
            if (l == "a" || l == "b" || l == "x" || l == "y") return s.ToUpperInvariant();
            if (l.Contains("left shoulder") || l == "lb" || l == "l1") return "LB";
            if (l.Contains("right shoulder") || l == "rb" || l == "r1") return "RB";
            if (l.Contains("left trigger") || l == "lt" || l == "l2") return "LT";
            if (l.Contains("right trigger") || l == "rt" || l == "r2") return "RT";
            if (l.Contains("left stick")) return Loc.T("btn_ls");
            if (l.Contains("right stick")) return Loc.T("btn_rs");
            if (l.Contains("back") || l.Contains("view") || l.Contains("select") || l.Contains("share")) return Loc.T("btn_back");
            if (l.Contains("start") || l.Contains("menu") || l.Contains("options")) return "Start";
            if (l.Contains("d-pad") || l.Contains("dpad"))
            {
                if (l.Contains("up")) return Loc.T("dpad_up");
                if (l.Contains("down")) return Loc.T("dpad_down");
                if (l.Contains("left")) return Loc.T("dpad_left");
                if (l.Contains("right")) return Loc.T("dpad_right");
            }
            // PlayStation names
            if (l.Contains("cross")) return "A";
            if (l.Contains("circle")) return "B";
            if (l.Contains("square")) return "X";
            if (l.Contains("triangle")) return "Y";
            return s;
        }

        /// <summary>Name of an action as the game itself writes it (ACTION_ATTACK0 = "SCHNELLER ANGRIFF" -> "Schneller Angriff").</summary>
        public static string ActName(string action)
        {
            string key = null;
            switch (action)
            {
                case "Attack0": key = "ACTION_ATTACK0"; break;
                case "Attack1": key = "ACTION_ATTACK1"; break;
                case "Block": key = "ACTION_BLOCK"; break;
                case "Grab": key = "ACTION_GRAB"; break;
                case "Run": key = "ACTION_RUN"; break;
                case "Switch": key = "ACTION_SWITCHPLAYER"; break;
            }
            // the game's language must match the mod's, otherwise the mod's own names
            if (key != null && LanguageKnown && (LangId == "ger") == Loc.IsGerman && (LangId == "ger" || LangId == "eng"))
            {
                try
                {
                    Localization loc = _locInst.GetValue(null) as Localization;
                    string s = loc != null ? loc.GetSentence(key) : null;
                    if (!string.IsNullOrEmpty(s) && s != key)
                    {
                        s = Clean(s);
                        if (s == s.ToUpper())
                        {
                            string[] w = s.ToLower().Split(' ');
                            for (int i = 0; i < w.Length; i++) if (w[i].Length > 0) w[i] = char.ToUpper(w[i][0]) + w[i].Substring(1);
                            s = string.Join(" ", w);
                        }
                        return s;
                    }
                }
                catch { }
            }
            return Loc.T("act_" + action);
        }

        /// <summary>"Grab" -> "B, Greifen".</summary>
        public static string ActionWithName(string action)
        {
            return ActionButton(action) + " (" + ActName(action) + ")";
        }

        // ---------------- units and directions ----------------
        public static float M(float units) { return units * MetersPerUnit; }

        public static string Meters(float units)
        {
            float m = Mathf.Abs(units) * MetersPerUnit;
            if (m < 0.95f) return Loc.T("cm", Mathf.Max(10, Mathf.RoundToInt(m * 10f) * 10));
            if (m < 9.95f) return Loc.T("meters", Num(Mathf.Round(m * 10f) / 10f));
            return Loc.T("meters", Mathf.RoundToInt(m).ToString());
        }

        /// <summary>Number with a decimal comma in German ("2,5").</summary>
        public static string Num(float v)
        {
            string s = (Mathf.Round(v * 10f) / 10f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
            return Loc.IsGerman ? s.Replace('.', ',') : s;
        }

        /// <summary>"rechts 3 Meter, 1 Meter nach oben".</summary>
        public static string Direction(Vector3 from, Vector3 to)
        {
            float dx = to.x - from.x;
            float dz = to.z - from.z;
            List<string> parts = new List<string>();
            if (Mathf.Abs(dx) >= 1.4f) parts.Add(Loc.T(dx > 0 ? "dir_right" : "dir_left") + " " + Meters(dx));
            if (Mathf.Abs(dz) >= 1.0f) parts.Add(Meters(dz) + " " + Loc.T(dz > 0 ? "dir_up" : "dir_down"));
            float dy = to.y - from.y;
            if (Mathf.Abs(dy) >= 2.5f) parts.Add(Loc.T(dy > 0 ? "dir_higher" : "dir_lower", Meters(dy)));
            if (parts.Count == 0) return Loc.T("dir_here");
            return string.Join(", ", parts.ToArray());
        }

        public static string SideWord(float dx)
        {
            if (Mathf.Abs(dx) < 1.4f) return Loc.T("side_center");
            return Loc.T(dx > 0 ? "side_right" : "side_left");
        }

        /// <summary>Clear stereo side: more than half a metre to the side is at least half way to that ear.</summary>
        public static float StrongPan(float dx)
        {
            float a = Mathf.Abs(dx);
            if (a < 0.7f) return dx / 0.7f * 0.25f;
            float v = 0.5f + 0.5f * Mathf.Clamp01((a - 0.7f) / 8f);
            return dx > 0 ? v : -v;
        }

        public static float Flat(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x, dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        // ---------------- text helpers ----------------
        private static readonly Regex _tags = new Regex("<[^>]+>|\\^[A-Za-z0-9]{1,8}");

        public static string Clean(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = _tags.Replace(s, "");
            s = s.Replace("#n", " ").Replace("\r", " ").Replace("\n", " ").Replace("\t", " ");
            while (s.Contains("  ")) s = s.Replace("  ", " ");
            return s.Trim();
        }

        public static bool HasLetters(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (char.IsLetter(c)) return true;
            return false;
        }

        /// <summary>Object name made readable: "Enemy_Fat (3)(Clone)" -> "Enemy fat".</summary>
        public static string Readable(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Replace("(Clone)", "");
            s = Regex.Replace(s, "\\(\\d+\\)", "");
            s = Regex.Replace(s, "_\\d+$", "");
            s = s.Replace('_', ' ').Trim();
            s = Regex.Replace(s, "([a-z])([A-Z])", "$1 $2");
            if (s.Length > 1) s = char.ToUpper(s[0]) + s.Substring(1).ToLower();
            return s;
        }

        public static string Path(Transform t)
        {
            if (t == null) return "";
            StringBuilder sb = new StringBuilder(t.name);
            Transform p = t.parent;
            int n = 0;
            while (p != null && n++ < 8) { sb.Insert(0, p.name + "/"); p = p.parent; }
            return sb.ToString();
        }

        public static string V(Vector3 v) { return "(" + v.x.ToString("F2") + "; " + v.y.ToString("F2") + "; " + v.z.ToString("F2") + ")"; }
    }
}
