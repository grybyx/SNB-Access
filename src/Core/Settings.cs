using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;

namespace SNBAccess
{
    /// <summary>Groups of sounds with their own volume in the mod menu.</summary>
    public enum Snd { Radar, Line, Health, Fight, Partner, Beacon, Interact, Item, Wall, Pickup, Minigame }

    /// <summary>All switches and values of the mod (SNBAccess\SNBAccess.ini).</summary>
    public static class Settings
    {
        public const int CurrentMenuVersion = 3;

        // Vorlesen
        public static bool Menus = true;
        public static bool Dialogs = true;       // story dialogues (cutscenes)
        public static bool Chatter = true;       // speech bubbles outside cutscenes (tutorial lines, fight remarks)
        public static bool SpeakerNames = true;  // "Bud: ..." before a speech bubble
        public static bool Hints = true;         // button hints of the game ("Grab: B, pick up")
        public static bool ScreenTexts = true;   // other texts that appear on screen
        public static bool ArrowAnnounce = true; // the game's "go on" hand
        public static bool MinigameHelp = true;

        // Kampf
        public static bool Radar = true;
        public static int KnockVolume = 100;
        public static bool LineTone = true;
        public static bool RadarHeight = false;
        public static int RadarRange = 10;       // metres
        public static bool EnemyAnnounce = true;
        public static bool DefeatTones = true;
        public static bool BossInfo = true;
        public static bool HealthTones = true;
        public static bool PartnerInfo = true;
        public static bool ItemAnnounce = true;
        public static int DamageHelp = 0;        // old value (up to 0.1.3), taken over once into the single switches
        public static bool HalfDamage = false;   // each relief is a switch of its own, they can be combined
        public static bool KeepAlive = false;    // health never falls below 1
        public static bool Invulnerable = false;
        public static bool HitTone = true;       // third step of the echo sounder: can be hit now
        public static int ReachBud = 0, ReachTerence = 0; // learned reach of the attacks (hundredths of a unit)

        // Minispiele
        public static int Autopilot = 1;         // computer takes over: 0 nie, 1 auf Taste, 2 immer
        public static bool RaceTones = true;     // steering tones and curve announcements in the car levels
        public static bool AutoSteer = false;    // the mod steers, you give gas

        // Navigation
        public static bool PadKeys = true;
        public static int RsHold = 0;            // right stick held: 0 geführte Navigation, 1 Peilton
        public static bool WalkTones = true;     // guide tones while the mod steers
        public static bool WalkRun = true;
        public static bool AutoWalkStopForEnemies = true;
        public static bool AutoJump = true;      // guiding presses the grab button at jump places
        public static int SwingHelp = 2;         // Terence on beams: 0 aus, 1 Ansagen und Töne, 2 automatisch schwingen
        public static bool DeadEnd = true;       // noise when you walk against the edge of the walkable area
        public static int MenuPadKey = 0;
        public static int StopPadKey = 0;        // 0 aus, 1 LB, 2 RB, 3 LT, 4 RT, 5 Ansicht        // 0 automatisch, 1 Ansicht, 2 L3 und R3 zusammen, 3 aus

        // Szenenbeschreibung auf Abruf
        public static bool SceneEnabled = false;
        public static int ScenePad = 1;          // 0 aus, 1 beide Sticks + LB + RB, 2 beide Sticks + LT + RT
        public static int SceneKey = 0;          // 0 Umschalt F11, 1 Strg Umschalt F5, 2 aus
        public static bool SceneAutoUpdate = true;
        public static bool SceneNoteShown = false;
        public static int SceneCount = 0;

        // Töne
        public static int ToneVolume = 70;
        public static int LineVolume = 100, HealthVolume = 100, FightVolume = 100, PartnerVolume = 100, BeaconVolume = 100,
            InteractVolume = 100, ItemVolume = 100, WallVolume = 100, PickupVolume = 100, MinigameVolume = 100;
        public static bool DuckSpeech = true;
        public static bool DuckTones = false;
        public static int DuckLevel = 60;
        public static bool MenuSamples = true;

        // Sprache
        public static int ModLang = 0;          // 0 automatisch, 1 Deutsch, 2 English
        public static int SpeechEngine = 0;     // 0 OneCore (Prism), 1 SAPI, 2 Screenreader (Prism)
        public static string VoicesSapi = "";
        public static string VoicesOneCore = "";
        public static int Rate = 2;
        public static int SpeechVolume = 100;

        // Erweitert
        public static bool VerboseLog = false;
        public static bool MenuEveryStart = false;
        public static int ControlsMode = 1;     // announce the controls: 0 aus, 1 beim ersten Mal, 2 bei jedem Start
        public static int ControlsShown = 0;
        public static int MenuVersion = 0;
        public static bool Assisted = false;     // help was used at least once: the total score is not sent to the leaderboard

        public static int GroupVolume(Snd g)
        {
            switch (g)
            {
                case Snd.Radar: return KnockVolume;
                case Snd.Line: return LineVolume;
                case Snd.Health: return HealthVolume;
                case Snd.Fight: return FightVolume;
                case Snd.Partner: return PartnerVolume;
                case Snd.Beacon: return BeaconVolume;
                case Snd.Interact: return InteractVolume;
                case Snd.Item: return ItemVolume;
                case Snd.Wall: return WallVolume;
                case Snd.Pickup: return PickupVolume;
                case Snd.Minigame: return MinigameVolume;
            }
            return 100;
        }

        private static string FilePath { get { return Path.Combine(Mod.DataDir, "SNBAccess.ini"); } }

        public static bool FirstStartPending()
        {
            return MenuVersion < CurrentMenuVersion || MenuEveryStart || !File.Exists(FilePath);
        }

        private static IEnumerable<FieldInfo> Fields()
        {
            foreach (FieldInfo f in typeof(Settings).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (f.IsLiteral) continue;
                yield return f;
            }
        }

        public static Dictionary<string, object> Snapshot()
        {
            Dictionary<string, object> d = new Dictionary<string, object>();
            foreach (FieldInfo f in Fields()) d[f.Name] = f.GetValue(null);
            return d;
        }

        public static void Restore(Dictionary<string, object> d)
        {
            foreach (FieldInfo f in Fields())
            {
                object v;
                if (d.TryGetValue(f.Name, out v)) f.SetValue(null, v);
            }
        }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) { Log.Write("Keine Einstellungen gefunden, Standardwerte."); return; }
                Dictionary<string, FieldInfo> map = new Dictionary<string, FieldInfo>(StringComparer.OrdinalIgnoreCase);
                foreach (FieldInfo f in Fields()) map[f.Name] = f;
                foreach (string raw in File.ReadAllLines(FilePath, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#") || line.StartsWith("[")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    FieldInfo fi;
                    if (!map.TryGetValue(k, out fi)) continue;
                    try
                    {
                        if (fi.FieldType == typeof(bool)) fi.SetValue(null, v == "1" || v.ToLower() == "true" || v.ToLower() == "an");
                        else if (fi.FieldType == typeof(int)) fi.SetValue(null, int.Parse(v, CultureInfo.InvariantCulture));
                        else if (fi.FieldType == typeof(string)) fi.SetValue(null, v);
                    }
                    catch { }
                }
                if (DamageHelp == 1) HalfDamage = true;
                else if (DamageHelp == 2) Invulnerable = true;
                DamageHelp = 0;
                Log.Write("Einstellungen geladen.");
            }
            catch (Exception e) { Log.Error("Settings.Load", e); }
        }

        /// <summary>Voice stored for a primary language in a list "7:Name;9:Name" ("" = automatic).</summary>
        public static string GetVoice(string list, int prim)
        {
            if (string.IsNullOrEmpty(list)) return "";
            string key = prim.ToString("X") + ":";
            foreach (string part in list.Split(';'))
                if (part.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return part.Substring(key.Length);
            return "";
        }

        public static string SetVoice(string list, int prim, string name)
        {
            string key = prim.ToString("X") + ":";
            List<string> parts = new List<string>();
            if (!string.IsNullOrEmpty(list))
                foreach (string part in list.Split(';'))
                    if (part.Length > 0 && !part.StartsWith(key, StringComparison.OrdinalIgnoreCase)) parts.Add(part);
            if (!string.IsNullOrEmpty(name)) parts.Add(key + name.Replace(";", ","));
            return string.Join(";", parts.ToArray());
        }

        public static void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("; SNBAccess Einstellungen (werden vom Mod-Menue geschrieben, F11)\r\n[SNBAccess]\r\n");
                foreach (FieldInfo f in Fields())
                {
                    object v = f.GetValue(null);
                    string s;
                    if (v is bool) s = ((bool)v) ? "1" : "0";
                    else if (v is int) s = ((int)v).ToString(CultureInfo.InvariantCulture);
                    else s = v == null ? "" : v.ToString();
                    sb.Append(f.Name).Append('=').Append(s).Append("\r\n");
                }
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
                Log.Write("Einstellungen gespeichert.");
            }
            catch (Exception e) { Log.Error("Settings.Save", e); }
        }
    }
}
