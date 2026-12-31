using System;
using System.Collections.Generic;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Mod keys during the game (keyboard F keys, controller stick buttons and right stick).</summary>
    public static class Hotkeys
    {
        private static float _rsDown;
        private static bool _rsHoldDone;
        private static bool _chordSeen;

        public static void Update()
        {
            if (ModInput.KeyPlain(KeyCode.F11) || (Settings.PadKeys && ModInput.MenuPadPressed())) { ModMenu.Open(false); return; }
            if (ModInput.KeyPlain(KeyCode.F9)) Speech.Repeat();
            if (ModInput.KeyPlain(KeyCode.F10)) Speech.Stop();
            if (ModInput.KeyPlain(KeyCode.F7)) ChangeRate(1);
            if (ModInput.KeyShift(KeyCode.F7)) ChangeRate(-1);

            if (ModInput.KeyPlain(KeyCode.F2)) UiReader.ReadScreen();
            if (ModInput.KeyPlain(KeyCode.F3)) Navigator.SayGoal();
            if (ModInput.KeyPlain(KeyCode.F4) && !ModInput.Alt()) Speech.Say(Controls.Text(), true);
            if (ModInput.KeyPlain(KeyCode.F5)) Speech.Say(Combat.StatusText(), true);
            if (ModInput.KeyShift(KeyCode.F5)) Navigator.Describe();
            if (ModInput.KeyCtrl(KeyCode.F5)) Speech.Say(Combat.EnemyCountText(), true);
            if (ModInput.KeyPlain(KeyCode.F6)) Navigator.SayTarget(true);
            if (ModInput.KeyShift(KeyCode.F6)) Samples.All();

            if (Input.GetKeyDown(KeyCode.F8))
            {
                bool shift = ModInput.Shift(), ctrl = ModInput.CtrlNow(), alt = ModInput.Alt();
                if (alt) Navigator.ToggleGuide();
                else if (shift && ctrl) Navigator.Cycle(-1);
                else if (shift) Navigator.Cycle(1);
                else if (ctrl) { if (Autopilot.On || Autopilot.Available) Autopilot.Toggle(); else Navigator.ToggleWalk(); }
                else Navigator.ToggleBeacon();
            }
            if (ModInput.KeyCtrl(KeyCode.F12)) Navigator.Protocol();

            if (!Settings.PadKeys || !ModInput.PadConnected) return;
            float now = Time.realtimeSinceStartup;
            // the computer takes over: also in minigames in which the hero himself does not act
            if ((Autopilot.On || Autopilot.Available) && !GameInfo.Paused && !GameInfo.InCutscene)
            {
                if (ModInput.StickChord) _chordSeen = true;
                if (ModInput.PadDown(Pad.RS)) _rsDown = now;
                if (!ModInput.PadHeld(Pad.RS) && _rsDown > 0)
                {
                    if (!_chordSeen) Autopilot.Toggle();
                    _rsDown = 0f;
                }
                if (!ModInput.PadHeld(Pad.LS) && !ModInput.PadHeld(Pad.RS)) _chordSeen = false;
                Flick();
                return;
            }
            if (GameInfo.Quiet) { _rsDown = 0; return; }
            if (ModInput.StickChord) _chordSeen = true;

            // right stick button: short = automatic guiding, hold = guided navigation (or beacon, mod menu).
            // The left stick button belongs to the game (run).
            if (ModInput.PadDown(Pad.RS)) { _rsDown = now; _rsHoldDone = false; }
            if (ModInput.PadHeld(Pad.RS) && _rsDown > 0 && !_rsHoldDone && !_chordSeen && now - _rsDown >= 0.6f)
            {
                _rsHoldDone = true;
                if (Settings.RsHold == 1) Navigator.ToggleBeacon(); else Navigator.ToggleGuide();
            }
            if (!ModInput.PadHeld(Pad.RS) && _rsDown > 0)
            {
                if (!_rsHoldDone && !_chordSeen && !Bindings.IsUsed(Bindings.Btn.RS)) Navigator.ToggleWalk();
                _rsDown = 0f;
            }
            if (!ModInput.PadHeld(Pad.LS) && !ModInput.PadHeld(Pad.RS)) _chordSeen = false;

            Flick();
        }

        private static void Flick()
        {
            switch (ModInput.RightStickFlick())
            {
                case StickDir.Up: Navigator.Cycle(-1); break;
                case StickDir.Down: Navigator.Cycle(1); break;
                case StickDir.Left: Navigator.SayGoal(); break;
                case StickDir.Right: Speech.Say(Combat.StatusText(), true); break;
            }
        }

        private static void ChangeRate(int d)
        {
            Settings.Rate = Mathf.Clamp(Settings.Rate + d, -5, 10);
            Speech.Config("rate", Settings.Rate.ToString());
            Speech.Say(Loc.T("rate", Settings.Rate), true);
            Settings.Save();
        }

        /// <summary>F4: the game's buttons for its actions.</summary>
        public static string ButtonLayout()
        {
            List<string> parts = new List<string>();
            foreach (string a in new string[] { "Attack0", "Attack1", "Block", "Grab", "Run", "Switch" })
                parts.Add(GameInfo.ActName(a) + ": " + GameInfo.ActionButton(a));
            return string.Join(", ", parts.ToArray()) + ". " + Loc.T("layout_tail");
        }
    }
}
