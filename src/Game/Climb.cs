using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityEngine.AI;

namespace SNBAccess
{
    /// <summary>Terence's climbing: hanging and swinging on beams (CharacterState_CLIMB.ClimbTypeH) and the way over a
    /// row of beams (broken bridge in the western). The swing works like the game's own helper AI
    /// (MG_TERENCE_WESTERNBRIDGE): hold grab, stick in swing direction, at the last beam drop to the right.</summary>
    public static class Climb
    {
        private static readonly FieldInfo _fAng = AccessTools.Field(typeof(CharacterState_CLIMB.ClimbTypeH), "_swingAng");
        private static readonly FieldInfo _fAmp = AccessTools.Field(typeof(CharacterState_CLIMB.ClimbTypeH), "_swingAmp");
        private static readonly FieldInfo _fSwing = AccessTools.Field(typeof(CharacterState_CLIMB.ClimbTypeH), "_swingingOrAttacking");

        private static bool _hanging;
        private static ClimbableElement _beam;
        private static float _lastDir;
        private static bool _wasClimb;
        private static float _landCheckAt = -1f;
        private static bool _fellFromBeam;
        private static bool _explained;
        private static float _lastHangStart;
        private static bool _dropLogged;
        private static float _lastBeamAt;

        public static bool Hanging { get { return _hanging; } }

        public static void OnSceneLoaded()
        {
            _hanging = false; _beam = null; _wasClimb = false; _landCheckAt = -1f; _fellFromBeam = false; _cacheBeam = null;
        }

        // ---------------- geometry ----------------
        public static Vector3 Mid(JumpableElement j) { return (j.edgeA.position + j.edgeB.position) * 0.5f; }

        /// <summary>Point on the edge line at the given depth (the game offers the jump while you stand under this line).</summary>
        public static Vector3 EdgeAt(JumpableElement j, float z)
        {
            Vector3 a = j.edgeA.position, b = j.edgeB.position;
            float t = Mathf.Abs(b.z - a.z) < 0.01f ? 0.5f : Mathf.Clamp01((z - a.z) / (b.z - a.z));
            return Vector3.Lerp(a, b, t);
        }

        /// <summary>Height of the ground below the start side of the element.</summary>
        public static float GroundY(JumpableElement j, Vector3 from)
        {
            Vector3 f = j.GetNearestFloorPoint(from);
            return LevelManager.instance.rayCastManager.GetGroundPointFromPosition(f + Vector3.up * 0.2f).y;
        }

        /// <summary>Where to stand to use the element: under its edge line, a bit to the start side, on the ground.</summary>
        public static Vector3 StandPoint(JumpableElement j, Vector3 from)
        {
            // not at the ends of the edge: climbing up there puts the hero beside the beam above (he fell off the barrel again)
            float z0 = Mathf.Min(j.edgeA.position.z, j.edgeB.position.z), z1 = Mathf.Max(j.edgeA.position.z, j.edgeB.position.z);
            float m = (z1 - z0) * 0.28f;
            Vector3 e = EdgeAt(j, Mathf.Clamp(from.z, z0 + m, z1 - m));
            float side = 0.3f;
            try { if (j is ClimbableElement && ((ClimbableElement)j).isLeft) side = -0.3f; } catch { }
            return new Vector3(e.x - side, GroundY(j, from), e.z);
        }

        /// <summary>Places to stand for using the element, best first: under the edge line, a little further to the start
        /// side, the game's own start point (it walks you there itself once it offers the climb).</summary>
        public static Vector3[] StandCandidates(JumpableElement j, Vector3 from)
        {
            Vector3 sp = StandPoint(j, from);
            float side = 1f;
            try { if (j is ClimbableElement && ((ClimbableElement)j).isLeft) side = -1f; } catch { }
            Vector3 f = j.GetNearestFloorPoint(new Vector3(from.x, from.y, sp.z));
            return new Vector3[] { sp, sp - Vector3.right * 0.3f * side, new Vector3(f.x, sp.y, sp.z) };
        }

        /// <summary>Starts the climb the way the game does on the grab button (used when the hero stands at the start
        /// point but the game's check from above does not hit the edge).</summary>
        public static bool ForceClimb(Character me, ClimbableElement c)
        {
            try
            {
                if (!me.stats.HasTag(CharacterStats.TAGS.CAN_CLIMB)) return false;
                me.stateMachine.ChangeState<CharacterState_CLIMB>().SetClimbable(c);
                Log.Write("Klettern: Kletterstelle " + c.name + " direkt gestartet bei " + GameInfo.V(me.transform.position));
                return true;
            }
            catch (Exception e) { Log.Error("ForceClimb", e); return false; }
        }

        /// <summary>A beam you hang on and swing (much higher than the ground below it).</summary>
        public static bool IsBeam(JumpableElement j)
        {
            if (!(j is ClimbableElement)) return false;
            try { Vector3 m = Mid(j); return m.y - GroundY(j, m) > 4f; } catch { return false; }
        }

        /// <summary>Row of beams at the same height next to each other (spacing at most 8 units), sorted left to right.</summary>
        public static List<ClimbableElement> Chain(ClimbableElement cur)
        {
            List<ClimbableElement> res = new List<ClimbableElement>();
            if (cur == null || cur.edgeA == null || cur.edgeB == null) return res;
            Vector3 cm = Mid(cur);
            List<ClimbableElement> all = new List<ClimbableElement>();
            foreach (ClimbableElement c in UnityEngine.Object.FindObjectsOfType<ClimbableElement>())
            {
                if (c == null || !c.isActiveAndEnabled || c.edgeA == null || c.edgeB == null) continue;
                Vector3 m = Mid(c);
                if (Mathf.Abs(m.y - cm.y) > 1f || Mathf.Abs(m.x - cm.x) > 40f) continue;
                if (c != cur && !IsBeam(c)) continue;
                all.Add(c);
            }
            all.Sort((p, q) => Mid(p).x.CompareTo(Mid(q).x));
            int i = all.IndexOf(cur);
            if (i < 0) { res.Add(cur); return res; }
            int a = i, b = i;
            while (a > 0 && Mid(all[a]).x - Mid(all[a - 1]).x <= 8f) a--;
            while (b < all.Count - 1 && Mid(all[b + 1]).x - Mid(all[b]).x <= 8f) b++;
            return all.GetRange(a, b - a + 1);
        }

        public static CharacterState_CLIMB.ClimbTypeH HangOf(Character me, out CharacterState_CLIMB cs)
        {
            cs = null;
            try
            {
                cs = me.stateMachine.currentState as CharacterState_CLIMB;
                if (cs == null) return null;
                return cs.climb as CharacterState_CLIMB.ClimbTypeH;
            }
            catch { return null; }
        }

        private static float Get(FieldInfo f, object o, float def)
        {
            try { return f != null ? (float)f.GetValue(o) : def; } catch { return def; }
        }

        // ---------------- per frame ----------------
        public static void Update()
        {
            Character me = GameInfo.Me;
            if (me == null) { _hanging = false; return; }
            float now = Time.realtimeSinceStartup;
            CharacterState_CLIMB cs;
            CharacterState_CLIMB.ClimbTypeH h = HangOf(me, out cs);
            bool climbing = cs != null;
            if (h != null && cs._climbableElement != null)
            {
                ClimbableElement beam = cs._climbableElement;
                if (!_hanging)
                {
                    _hanging = true; _beam = beam; _lastDir = h.swingDir; _dropLogged = false; _lastHangStart = now; _lastBeamAt = now;
                    OnGrab(beam);
                }
                else if (beam != _beam)
                {
                    _beam = beam; _lastBeamAt = now; _dropLogged = false;
                    OnNext(beam);
                }
                if (Settings.SwingHelp >= 1 && h.swingDir != _lastDir)
                {
                    _lastDir = h.swingDir;
                    float amp = Get(_fAmp, h, 1.5f);
                    float pitch = Mathf.Lerp(300f, 700f, Mathf.Clamp01((amp - 1.5f) / 3f));
                    Speech.Tone(Snd.Interact, pitch, 40, h.swingDir * 0.6f, 0.35f, 0, pitch, 0);
                }
            }
            else if (_hanging)
            {
                _hanging = false;
                _fellFromBeam = true;
            }
            if (_wasClimb && !climbing) _landCheckAt = now + 0.5f;
            _wasClimb = climbing;
            if (_landCheckAt > 0 && now >= _landCheckAt && !climbing && !GameInfo.IsStateOf<CharacterState_FALL>(me))
            {
                _landCheckAt = -1f;
                OnLanded(me, _fellFromBeam);
                _fellFromBeam = false;
            }
        }

        private static ClimbableElement _cacheBeam;
        private static int _cacheIdx, _cacheN;

        private static void Index(ClimbableElement beam, out int idx, out int n)
        {
            if (beam != _cacheBeam || beam == null)
            {
                List<ClimbableElement> ch = Chain(beam);
                _cacheBeam = beam;
                _cacheIdx = Mathf.Max(0, ch.IndexOf(beam)); _cacheN = Mathf.Max(1, ch.Count);
            }
            idx = _cacheIdx; n = _cacheN;
        }

        private static void OnGrab(ClimbableElement beam)
        {
            int i, n;
            Index(beam, out i, out n);
            Log.Write("Klettern: haengt an " + beam.name + " (" + (i + 1) + " von " + n + ")");
            if (Settings.SwingHelp == 0) return;
            Samples.JumpSpot(0);
            string s;
            if (n >= 2)
            {
                s = Loc.T("beam_n", i + 1, n) + " ";
                if (Settings.SwingHelp == 2) s += Loc.T("swing_auto");
                else s += Loc.T("swing_manual", GameInfo.ActionButton("Grab"));
            }
            else
            {
                s = Loc.T("beam_one");
                if (beam.canClimbup) s += " " + Loc.T("beam_up");
                if (beam.canFall) s += " " + Loc.T("beam_down");
            }
            if (_explained && n >= 2) s = Loc.T("beam_n", i + 1, n);
            _explained = true;
            Speech.Say(s, true);
        }

        private static void OnNext(ClimbableElement beam)
        {
            int i, n;
            Index(beam, out i, out n);
            Log.Write("Klettern: naechster Balken " + beam.name + " (" + (i + 1) + " von " + n + ")");
            if (Settings.SwingHelp == 0) return;
            float p = 440f * Mathf.Pow(1.25f, i);
            Speech.Tone(Snd.Interact, p, 90, 0.3f, 0.6f, 0, p * 1.5f, 0);
            string s = Loc.T("beam_n", i + 1, n);
            if (i == n - 1) s += " " + (Settings.SwingHelp == 2 ? Loc.T("beam_last_auto") : Loc.T("beam_last"));
            Speech.Say(s, true);
        }

        private static void OnLanded(Character me, bool fromBeam)
        {
            if (Settings.SwingHelp == 0) return;
            Vector3 pp = me.transform.position;
            Log.Write("Klettern: steht bei " + GameInfo.V(pp) + (fromBeam ? " (vom Balken), " + Navigator.ReachLine(pp) : ""));
            JumpableElement je;
            if (me.interactions.HaveISomeJumpableElementAbove(out je) && je != null && IsBeam(je))
            {
                Speech.Say(Loc.T("beam_above", GameInfo.ActionButton("Grab")), true);
                return;
            }
            if (fromBeam)
            {
                if (Navigator.CrossAvailable) Speech.Say(Loc.T("fell_cross"), true);
                else Speech.Say(Loc.T("landed"), true);
            }
        }

        // ---------------- input (called from the Input_PLAYER postfix) ----------------
        /// <summary>Automatic swinging. True when the input was handled here (hero hangs on a beam).</summary>
        public static bool Apply(Input_PLAYER ip, Character me)
        {
            if (!_hanging || Settings.SwingHelp != 2) return false;
            CharacterState_CLIMB cs;
            CharacterState_CLIMB.ClimbTypeH h = HangOf(me, out cs);
            if (h == null || cs._climbableElement == null) return false;
            InputState s = ip._state;
            if (s.moveVector.magnitude > 0.35f) return true; // the player swings himself
            int i, n;
            Index(cs._climbableElement, out i, out n);
            if (n < 2)
            {
                // single beam: no automatic, except on the way up the scaffolding (stick up pulls Terence onto it)
                if (Navigator.PullUp && Time.realtimeSinceStartup - _lastHangStart > 0.8f) { s.moveVector = s.lookVector = Vector3.forward; }
                else if (Navigator.HangDir != 0f && Navigator.WalkActive) s.moveVector = s.lookVector = new Vector3(0, 0, Navigator.HangDir);
                return true;
            }
            float now = Time.realtimeSinceStartup;
            Vector3 swing = Vector3.right * h.swingDir;
            if (i < n - 1)
            {
                s.grab = InputState.ButtonState.PRESSING;
                s.moveVector = swing; s.lookVector = swing;
                return true;
            }
            // last beam: swing, then drop to the right while swinging forwards
            bool swinging = false;
            try { swinging = _fSwing != null && (bool)_fSwing.GetValue(h); } catch { }
            float ang = Get(_fAng, h, 0f);
            if ((swinging && h.swingDir > 0f && ang > 0f) || now - _lastBeamAt > 6f)
            {
                s.moveVector = new Vector3(1f, 0f, -1f);
                s.lookVector = Vector3.right;
                if (!_dropLogged) { _dropLogged = true; Log.Write("Klettern: Absprung am letzten Balken bei " + GameInfo.V(me.transform.position)); }
            }
            else { s.moveVector = swing; s.lookVector = swing; }
            return true;
        }
    }
}
