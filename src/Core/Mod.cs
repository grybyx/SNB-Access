using System;
using System.IO;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SNBAccess
{
    [BepInPlugin("grybyx.snbaccess", "SNBAccess", Mod.Version)]
    public class Plugin : BaseUnityPlugin
    {
        private void Awake()
        {
            Mod.Init(Paths.GameRootPath);
        }
    }

    public static class Mod
    {
        public const string Version = "0.2.1";
        public static string GameDir;
        public static string DataDir;
        /// <summary>Folder with the speech servers (always next to the game).</summary>
        public static string ToolDir;
        public static string ProtoDir;
        public static Harmony Harmony;
        public static Runner Runner;
        public static bool Ready;

        public static void Init(string gameRoot)
        {
            GameDir = gameRoot;
            DataDir = Path.Combine(gameRoot, "SNBAccess");
            ToolDir = DataDir;
            ProtoDir = Path.Combine(DataDir, "Protokolle");
            try { Directory.CreateDirectory(DataDir); Directory.CreateDirectory(ProtoDir); } catch { }
            // read-only game folder: use %LOCALAPPDATA%\SNBAccess for settings and logs
            if (!Writable(DataDir))
            {
                string alt = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SNBAccess");
                try { Directory.CreateDirectory(alt); Directory.CreateDirectory(Path.Combine(alt, "Protokolle")); } catch { }
                DataDir = alt;
                ProtoDir = Path.Combine(alt, "Protokolle");
            }
            Log.Init();
            Log.Write("SNBAccess " + Version + " startet. Unity " + Application.unityVersion + ", Spielordner " + gameRoot + ", " + (IntPtr.Size * 8) + " Bit");
            Settings.Load();
            Speech.Start();
            SceneAi.Init(ToolDir);
            try
            {
                Harmony = new Harmony("grybyx.snbaccess");
                Patches.Apply(Harmony);
            }
            catch (Exception e) { Log.Error("Patches", e); }
            GameObject go = new GameObject("SNBAccessRunner");
            UnityEngine.Object.DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideAndDontSave;
            Runner = go.AddComponent<Runner>();
            SceneManager.sceneLoaded += OnSceneLoaded;
            Ready = true;
        }

        private static bool Writable(string dir)
        {
            try
            {
                string f = Path.Combine(dir, "schreibtest.tmp");
                File.WriteAllText(f, "x");
                File.Delete(f);
                return true;
            }
            catch { return false; }
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            try
            {
                Log.Write("Szene geladen: " + scene.name + " (" + mode + ")");
                GameInfo.SceneName = scene.name;
                UiReader.OnSceneLoaded(scene.name);
                Combat.OnSceneLoaded();
                Navigator.OnSceneLoaded();
                Minigames.OnSceneLoaded();
                Climb.OnSceneLoaded();
                Autopilot.OnSceneLoaded();
                Racing.OnSceneLoaded();
                Stealth.OnSceneLoaded();
                Hazards.OnSceneLoaded();
                Puzzles.OnSceneLoaded(scene.name);
                Fair.OnSceneLoaded(scene.name);
            }
            catch (Exception e) { Log.Error("OnSceneLoaded", e); }
        }
    }

    /// <summary>Main loop object; lives for the whole game session.</summary>
    public class Runner : MonoBehaviour
    {
        private float _startTime;
        private bool _announced;
        private bool _firstMenuDone;
        private bool _germanSaid;
        private bool _anyKeySaid;

        private void Start()
        {
            _startTime = Time.realtimeSinceStartup;
        }

        private void Update()
        {
            try
            {
                ModInput.Poll();
                Speech.Update();
                GameInfo.Update();
                LocDump.Update();

                float up = Time.realtimeSinceStartup - _startTime;
                if (!_announced && up > 2.5f)
                {
                    _announced = true;
                    _germanSaid = Loc.IsGerman;
                    Speech.ApplyLanguage(true);
                    Speech.Say(Loc.T("start", Mod.Version), true);
                    if (Settings.FirstStartPending()) ModMenu.Open(true);
                    _firstMenuDone = true;
                }
                // the game loads its language with the options after the first key press: follow it
                if (_announced && Loc.IsGerman != _germanSaid)
                {
                    _germanSaid = Loc.IsGerman;
                    Speech.AnnounceLanguage();
                }
                if (_announced && !_anyKeySaid && !ModMenu.IsOpen)
                {
                    _anyKeySaid = true;
                    try { if (Main.instance != null && Main.instance.currentUser == null) Speech.Say(Loc.T("press_any_key"), false); } catch { }
                }

                if (ModInput.CtrlAlone() || ModInput.StopPadPressed()) Speech.Stop();
                Bindings.Update();
                SceneAi.Pump();

                if (ModMenu.IsOpen)
                {
                    ModMenu.Update();
                    return;
                }
                if (!_firstMenuDone) return;

                if (Controls.Update()) return;
                SceneAi.Update();
                if (SceneAi.Active) return;
                Racing.Update();
                Autopilot.Update();
                Hotkeys.Update();
                if (ModMenu.IsOpen) return;
                UiReader.Update();
                Combat.Update();
                Minigames.Update();
                Hazards.Update();
                Puzzles.Update();
                Fair.Update();
                Navigator.Update();
                Climb.Update();
                Stealth.Update();
            }
            catch (Exception e) { Log.Error("Update", e); }
        }

        private void OnGUI()
        {
            if (ModMenu.IsOpen) ModMenu.Draw();
        }

        private void LateUpdate()
        {
            try
            {
                if (ModMenu.IsOpen) return;
                UiReader.LateUpdate();
            }
            catch (Exception e) { Log.Error("LateUpdate", e); }
        }

        private void OnApplicationQuit()
        {
            Log.Write("Spiel wird beendet.");
            try { Settings.Save(); } catch { }
            try { SceneAi.Shutdown(); } catch { }
            try { Speech.Shutdown(); } catch { }
        }
    }
}
