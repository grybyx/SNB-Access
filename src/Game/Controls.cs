using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Announcement of the controls when the player can control a hero for the first time: the game stands
    /// still, the real button assignment is read, any key goes on (guide of the project, "Steuerungsansage").</summary>
    public static class Controls
    {
        /// <summary>Raise when the controls of the mod change in a way the player must know.</summary>
        public const int Version = 1;

        public static bool IsOpen { get; private set; }
        private static bool _done;
        private static float _openedAt, _canSince = -1f;
        private static string _text = "";
        private static bool _leaving;

        public static string Text()
        {
            StringBuilder sb = new StringBuilder(Loc.T("controls_intro"));
            sb.Append(" ").Append(Loc.T("controls_move", Loc.T(ModInput.PadConnected ? "controls_stick" : "controls_arrows"))).Append(" ");
            sb.Append(Hotkeys.ButtonLayout()).Append(" ");
            if (ModInput.PadConnected && Settings.PadKeys)
                sb.Append(Loc.T("controls_mod_pad", Bindings.MenuKeyMode() == 1 ? Loc.T("btn_back") : Bindings.MenuKeyMode() == 2 ? Loc.T("btn_ls_rs") : "F11"));
            else sb.Append(Loc.T("controls_mod_keys"));
            if (Settings.SceneEnabled) sb.Append(" ").Append(SceneAi.KeyText());
            return sb.ToString();
        }

        /// <summary>True while the announcement holds the game (nothing else may react then).</summary>
        public static bool Update()
        {
            float now = Time.realtimeSinceStartup;
            if (IsOpen) { Hold(now); return true; }
            if (_done || Settings.ControlsMode == 0) return false;
            if (Settings.ControlsMode == 1 && Settings.ControlsShown >= Version) { _done = true; return false; }
            // only when the hero can really be controlled: no cutscene, no minigame, for a moment
            if (!GameInfo.CanAct || GameInfo.InMinigame || Speech.IsSpeaking || !Bindings.Known && ModInput.PadConnected && GameInfo.LevelTime < 8f) { _canSince = -1f; return false; }
            if (_canSince < 0) _canSince = now;
            if (now - _canSince < 0.7f) return false;
            Open(now);
            return true;
        }

        private static void Open(float now)
        {
            _done = true; _leaving = false;
            IsOpen = true; _openedAt = now;
            _text = Text() + " " + Loc.T("controls_go"); // before the game's controls are switched off
            ModMenu.Freeze();
            Settings.ControlsShown = Version;
            Settings.Save();
            Speech.Say(_text, true);
            Log.Write("Steuerungsansage");
        }

        private static bool AnyKey()
        {
            if (ModInput.AnyPadButton()) return true;
            if (!Input.anyKey) return false;
            // keys that do not belong to the game: Ctrl stops the speech, Alt and Tab switch windows
            foreach (KeyCode k in new KeyCode[] { KeyCode.LeftControl, KeyCode.RightControl, KeyCode.LeftAlt, KeyCode.RightAlt, KeyCode.AltGr, KeyCode.Tab, KeyCode.LeftWindows, KeyCode.RightWindows, KeyCode.CapsLock, KeyCode.Insert })
                if (Input.GetKey(k)) return false;
            return true;
        }

        private static void Hold(float now)
        {
            if (Time.timeScale != 0f) Time.timeScale = 0f;
            if (now - _openedAt < 0.5f) return;
            if (ModInput.Key(KeyCode.F9) || ModInput.PadDown(Pad.RS)) { _openedAt = now; Speech.Say(_text, true); return; }
            if (!_leaving)
            {
                if (!AnyKey() || ModInput.PadHeld(Pad.RS)) return;
                _leaving = true;
                Speech.Stop();
                return;
            }
            if (Input.anyKey || ModInput.AnyPadButton()) return; // go on only after everything is released
            IsOpen = false;
            ModMenu.Unfreeze();
        }
    }
}
