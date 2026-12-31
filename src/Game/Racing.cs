using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using UnityStandardAssets.Utility;
using UnityStandardAssets.Vehicles.Car;

namespace SNBAccess
{
    /// <summary>The two car levels: the dune buggy race (LVL_DUNEBUGGY, a real circuit) and the highway chase (LVL_CHASE,
    /// four lanes seen from the side). Steering tones, curve and position announcements, automatic steering as a separate
    /// relief, and the driving of the autopilot.</summary>
    public static class Racing
    {
        // ================= dune buggy =================
        private static CarUserControl _car;
        private static WaypointProgressTracker _track;
        private static CarController _ctl;
        private static Rigidbody _rb;
        private static DuneBugged_Car _tag;
        private static MG_Chase_Manager _chase;
        private static Chase_Cadillac _caddy;
        private static float _nextFind;
        private static bool _introSaid, _goSaid, _finishSaid;
        private static int _place = -1, _placeSaid = -1;
        private static float _placeSince;
        private static int _lap = -1;
        private static float _nextTone, _nextCurve, _stuckSince = -1f, _nextStuck;
        private static readonly FieldInfo _isDumb = AccessTools.Field(typeof(CarUserControl), "isDumb");
        private static readonly FieldInfo _cDumb = AccessTools.Field(typeof(Chase_Cadillac), "isDumb");
        private static readonly FieldInfo _cSteer = AccessTools.Field(typeof(Chase_Cadillac), "steering");
        private static readonly FieldInfo _cAcc = AccessTools.Field(typeof(Chase_Cadillac), "accelerator");

        public static void OnSceneLoaded()
        {
            _car = null; _track = null; _ctl = null; _rb = null; _tag = null; _chase = null; _caddy = null; _nextFind = 0;
            _introSaid = _goSaid = _finishSaid = false; _place = _placeSaid = -1; _lap = -1; _stuckSince = -1f;
            _phase = -99; _laneGoal = -1; _gasSaidAt = -100f; _gapSaid = -1f; _farSaid = false; _backUntil = 0; _curveSaid = 0;
        }

        public static bool RaceScene { get { return _car != null; } }
        public static bool ChaseScene { get { return _caddy != null; } }
        public static bool RaceRunning { get { try { return _car != null && DuneBugged_RaceManager.RaceStatus != DuneBugged_RaceManager.RacePhase.FINISH; } catch { return false; } } }
        public static bool ChaseRunning { get { return _caddy != null && _chase != null && _chase.chase_phase != 5; } }

        private static bool Frozen
        {
            get
            {
                if (ModMenu.IsOpen || SceneAi.Active || GameInfo.Paused) return true;
                GameState st = GameInfo.CurrentState;
                return st is GameState_PAUSE;
            }
        }

        private static void Find()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextFind) return;
            _nextFind = now + 1f;
            string sc = GameInfo.SceneName;
            if (_car == null && sc == "LVL_DUNEBUGGY" && DuneBugged_RaceManager.Instance != null && DuneBugged_RaceManager.Instance.player1Car != null)
            {
                GameObject go = DuneBugged_RaceManager.Instance.player1Car;
                if (!go.activeInHierarchy) return;
                _car = go.GetComponent<CarUserControl>();
                _track = go.GetComponent<WaypointProgressTracker>();
                _ctl = go.GetComponent<CarController>();
                _rb = go.GetComponent<Rigidbody>();
                _tag = go.GetComponentInChildren<DuneBugged_Car>();
                Log.Write("Rennen: Wagen " + go.name);
            }
            if (_caddy == null && sc == "LVL_CHASE" && MG_Chase_Manager.Instance != null)
            {
                _chase = MG_Chase_Manager.Instance;
                _caddy = UnityEngine.Object.FindObjectOfType<Chase_Cadillac>();
                if (_caddy != null) Log.Write("Autobahn: Wagen " + _caddy.name);
            }
        }

        public static void Update()
        {
            Find();
            if (_car != null) RaceTick();
            if (_caddy != null) ChaseTick();
        }

        /// <summary>F3: what this is, where you stand.</summary>
        public static string GoalText()
        {
            if (RaceRunning)
            {
                string s = Loc.T("race_name") + ". " + Loc.T("race_help", Gas(), Steer());
                if (_place > 0) s = Loc.T("race_place", _place, DuneBugged_RaceManager.Instance.CarList.Count) + " " + Loc.T("race_lap", Mathf.Max(1, _lap + 1), DuneBugged_RaceManager.TotalLaps) + " " + s;
                return s + " " + Minigames.AutoHint();
            }
            if (ChaseRunning)
            {
                return Loc.T("hw_name") + ". " + Loc.T("hw_truck", TruckText()) + " " + Loc.T("hw_help", Gas2(), Steer2(), GameInfo.ActionButton("Block"), GameInfo.ActionButton("Attack1")) + " " + Minigames.AutoHint();
            }
            return null;
        }

        private static string AxisName(string action, string de)
        {
            try
            {
                Rewired.Player rp = _car != null ? _car.rePlayerOne : _caddy != null ? _caddy.rePlayerOne : null;
                Rewired.InputAction ia = Rewired.ReInput.mapping.GetAction(action);
                if (rp == null || ia == null) return Loc.T(de);
                Rewired.ControllerType ct = ModInput.PadConnected ? Rewired.ControllerType.Joystick : Rewired.ControllerType.Keyboard;
                Rewired.ActionElementMap m = null;
                foreach (Rewired.ActionElementMap e in rp.controllers.maps.ElementMapsWithAction(ct, ia.id, true))
                    if (e.axisContribution == Rewired.Pole.Positive) { m = e; break; }
                if (m == null) return Loc.T(de);
                return GameInfo.ElementName(m.elementIdentifierName, ct == Rewired.ControllerType.Keyboard);
            }
            catch { return Loc.T(de); }
        }

        private static string Gas() { return AxisName("AcceleratorY", "race_gas_def"); }
        private static string Gas2() { return AxisName("AcceleratorY0", "race_gas_def"); }
        private static string Steer() { return ModInput.PadConnected ? Loc.T("race_stick") : Loc.T("race_keys"); }
        private static string Steer2() { return ModInput.PadConnected ? Loc.T("race_stick") : Loc.T("hw_keys"); }

        // ---- route ----
        private static float Speed { get { return _rb != null ? _rb.velocity.magnitude : 0f; } }

        private static Vector3 RouteDir(float ahead) { return _track.Circuit.GetRoutePoint(_track.progressDistance + ahead).direction; }

        /// <summary>Angle from the nose of the car to the point of the route ahead (about 1.4 seconds), right is positive.</summary>
        private static float SteerAngle()
        {
            float ahead = Mathf.Clamp(4f + Speed * 0.8f, 7f, 32f);
            Vector3 p = _track.Circuit.GetRoutePoint(_track.progressDistance + ahead).position;
            Vector3 l = _car.transform.InverseTransformPoint(p);
            return Mathf.Atan2(l.x, l.z) * Mathf.Rad2Deg;
        }

        private static float Turn(float from, float to)
        {
            Vector3 a = RouteDir(from), b = RouteDir(to);
            a.y = 0; b.y = 0;
            float ang = Vector3.Angle(a, b);
            return Vector3.Cross(a, b).y >= 0 ? ang : -ang;
        }

        private static float _backUntil;

        /// <summary>Prefix of CarUserControl.UpdatePlayer1Controls: automatic steering, or the whole driving.
        /// False = handled here.</summary>
        public static bool Controls(CarUserControl c)
        {
            if (c != _car || _track == null || _ctl == null) return true;
            if (ModMenu.IsOpen || SceneAi.Active) return false;
            bool auto = Autopilot.On && Autopilot.Current == Autopilot.Job.Race;
            if (!auto && !Settings.AutoSteer) return true;
            if (!DuneBugged_RaceManager.IsStarted) return true;
            if (auto && (bool)_isDumb.GetValue(c))
            {
                _isDumb.SetValue(c, false);
                try { if (c.gamepadTriggerHint != null) c.gamepadTriggerHint.SetActive(false); } catch { }
                Time.timeScale = 1.4f;
            }
            if ((bool)_isDumb.GetValue(c)) return true;
            float gas = auto ? AutoGas() : c.rePlayerOne.GetAxis("AcceleratorY");
            float ang = SteerAngle();
            float steer = Mathf.Clamp(ang * 0.045f, -1f, 1f);
            if (gas < -0.1f && Vector3.Dot(_rb.velocity, _car.transform.forward) < 1f) steer = -steer;
            _ctl.Move(steer, gas, gas, 0f, false);
            return false;
        }

        private static float AutoGas()
        {
            float now = Time.time;
            if (now < _backUntil) return -1f;
            float v = Speed;
            if (v < 1.5f)
            {
                if (_stuckSince < 0) _stuckSince = now;
                if (now - _stuckSince > 6f) { _stuckSince = -1f; Log.Write("Rennen: haengt fest, zurueck auf die Strecke"); Back(); return 1f; }
                if (now - _stuckSince > 2f && now - _stuckSince < 2.1f) { _backUntil = now + 1.2f; return -1f; }
            }
            else if (v > 4f) _stuckSince = -1f;
            float turn = Mathf.Abs(Turn(2f, 6f + v * 1.6f));
            float nose = Mathf.Abs(SteerAngle());
            if ((turn > 60f && v > 17f) || (nose > 45f && v > 12f)) return -0.4f;
            if ((turn > 35f && v > 22f) || (nose > 25f && v > 17f)) return 0.15f;
            return 1f;
        }

        /// <summary>Back onto the route (like the game's own reset, without giving the car away).</summary>
        private static void Back()
        {
            WaypointCircuit.RoutePoint rp = _track.Circuit.GetRoutePoint(_track.progressDistance);
            _car.transform.position = rp.position + Vector3.up * 1.5f;
            _car.transform.rotation = Quaternion.LookRotation(new Vector3(rp.direction.x, 0, rp.direction.z));
            _rb.velocity = rp.direction.normalized * 5f;
            _rb.angularVelocity = Vector3.zero;
        }

        private static float _curveSaid;

        private static void RaceTick()
        {
            float now = Time.realtimeSinceStartup;
            if (Frozen) return;
            if (!_introSaid)
            {
                _introSaid = true;
                Autopilot.Update();
                Samples.Minigame(0);
                Speech.Say(Loc.T("race_name") + ". " + Loc.T("race_help", Gas(), Steer()) + " " + (Settings.AutoSteer ? Loc.T("race_autosteer") : Settings.RaceTones ? Loc.T("race_tones") : "") + " " + Minigames.AutoHint(), true);
            }
            if (DuneBugged_RaceManager.RaceStatus == DuneBugged_RaceManager.RacePhase.FINISH)
            {
                if (!_finishSaid)
                {
                    _finishSaid = true;
                    int pl = Place();
                    Samples.AreaClear(0);
                    Speech.Say(Loc.T("race_finish", pl) + " " + Loc.T(pl <= 3 ? "race_won" : "race_lost"), true);
                    Log.Write("Rennen: Ziel, Platz " + pl);
                }
                return;
            }
            if (!DuneBugged_RaceManager.IsStarted) return;
            if (!_goSaid) { _goSaid = true; Speech.Say(Loc.T("race_go"), true); Speech.Tone(Snd.Minigame, 1046, 300, 0, 0.8f, 1, 1046, 0); }

            // place, laps
            int place = Place();
            if (place != _place) { _place = place; _placeSince = now; }
            if (Settings.MinigameHelp && place > 0 && place != _placeSaid && now - _placeSince > 1.2f)
            {
                bool better = place < _placeSaid;
                if (_placeSaid > 0) { float f = better ? 660 : 440; Speech.Tone(Snd.Minigame, f, 90, 0, 0.6f, 0, better ? 990 : 294, 0); }
                Speech.Say(Loc.T("race_placeshort", place), false);
                _placeSaid = place;
            }
            int lap = _tag != null ? _tag.newLaps : 0;
            if (lap != _lap)
            {
                if (_lap >= 0 && lap > _lap && lap < DuneBugged_RaceManager.TotalLaps) Speech.Say(Loc.T(lap == DuneBugged_RaceManager.TotalLaps - 1 ? "race_lastlap" : "race_lapn", lap + 1), true);
                _lap = lap;
            }
            if (Autopilot.On) return;

            // the car does not move although there is gas
            float gas = 0f;
            try { gas = _car.rePlayerOne.GetAxis("AcceleratorY"); } catch { }
            if (Speed < 1.5f && now - _placeSince > 0)
            {
                if (_stuckSince < 0) _stuckSince = now;
                if (now - _stuckSince > 3f && now > _nextStuck)
                {
                    _nextStuck = now + 8f;
                    if (gas > 0.3f)
                    {
                        Speech.Say(Loc.T("race_stuck"), true);
                        Back();
                        Log.Write("Rennen: Spieler haengt fest, zurueck auf die Strecke");
                    }
                    else Speech.Say(Loc.T("race_gas", Gas()), true);
                }
            }
            else if (Speed > 4f) _stuckSince = -1f;

            if (!Settings.RaceTones) return;
            // curves ahead
            float look = Mathf.Max(18f, Speed * 1.8f);
            float turn = Turn(look * 0.5f, look * 1.5f);
            if (now > _nextCurve && Mathf.Abs(turn) > 28f && Speed > 3f && !(Mathf.Sign(turn) == Mathf.Sign(_curveSaid) && now - _nextCurve < 0.4f))
            {
                _curveSaid = turn;
                _nextCurve = now + 3f;
                string k = Mathf.Abs(turn) > 70f ? "race_curve_sharp" : "race_curve";
                if (!Settings.AutoSteer) Speech.Say(Loc.T(k, Loc.T(turn > 0 ? "side_right" : "side_left")), true);
            }
            // steering tone: silent while the nose points at the route, otherwise on the side to steer to
            if (Settings.AutoSteer || now < _nextTone) return;
            float a = SteerAngle();
            float abs = Mathf.Abs(a);
            if (abs < 8f) return;
            float t = Mathf.Clamp01((abs - 8f) / 50f);
            _nextTone = now + Mathf.Lerp(0.28f, 0.1f, t);
            float pitch = Mathf.Lerp(440f, 880f, t);
            Speech.Tone(Snd.Minigame, pitch, 60, Mathf.Sign(a) * Mathf.Lerp(0.6f, 1f, t), Mathf.Lerp(0.5f, 0.9f, t), 1, pitch, 0);
        }

        private static int Place()
        {
            try { return DuneBugged_RaceManager.Instance.CarList.IndexOf(_tag) + 1; } catch { return 0; }
        }

        // ================= highway =================
        private static int _phase = -99;
        private static int _laneGoal = -1;
        private static float _laneAt;
        private static float _gasSaidAt = -100f;
        private static float _gapSaid = -1f;
        private static bool _farSaid;
        private static float _nextLaneTone;
        private static float _myDist;

        private static float Gap { get { return _chase.BossRoot.position.z - _chase.CarRoot.position.z; } }

        private static string TruckText()
        {
            float g = Gap;
            return Loc.T(g >= 0 ? "hw_ahead" : "hw_behind", Mathf.RoundToInt(Mathf.Abs(g)));
        }

        private static readonly FieldInfo _spawned = AccessTools.Field(typeof(Chase_NPC_Spawner), "spawnedCars");
        private static Chase_Obstacle[] _obstacles = new Chase_Obstacle[0];
        private static float _nextObstacles;
        private const float Horizon = 5f;

        /// <summary>Seconds until the car would reach something on this lane at the present speed (at most 5).
        /// 0 = something is beside or right in front. dist = distance to it.</summary>
        private static float FreeTime(float laneX, out float dist)
        {
            Vector3 p = _caddy.transform.position;
            float x0 = p.x + laneX - _caddy.transform.localPosition.x;
            float v = _caddy.rigidbody.velocity.z;
            Vector3 my = _caddy.collider.bounds.extents;
            float best = Horizon; dist = 60f;
            List<Chase_Car> cars = Chase_NPC_Spawner.Instance != null ? _spawned.GetValue(Chase_NPC_Spawner.Instance) as List<Chase_Car> : null;
            int n = cars != null ? cars.Count : 0;
            for (int i = -1; i < n; i++)
            {
                Chase_Car c = i < 0 ? _chase.BossRoot.GetComponent<Chase_Car>() : cars[i];
                if (c == null || !c.gameObject.activeInHierarchy || c.collider == null || c.rigidbody == null) continue;
                Vector3 e = c.collider.bounds.extents;
                Vector3 q = c.collider.bounds.center;
                // where it will be sideways in a moment (cars change lanes too)
                float qx = q.x + c.rigidbody.velocity.x * 0.35f;
                if (Mathf.Min(Mathf.Abs(q.x - x0), Mathf.Abs(qx - x0)) > my.x + e.x + 0.35f) continue;
                Check(q.z - p.z, my.z + e.z, v - c.rigidbody.velocity.z, ref best, ref dist);
            }
            float now = Time.realtimeSinceStartup;
            if (now > _nextObstacles) { _nextObstacles = now + 1f; _obstacles = UnityEngine.Object.FindObjectsOfType<Chase_Obstacle>(); }
            foreach (Chase_Obstacle o in _obstacles)
            {
                if (o == null || o.collider == null || (o.obstacleType != ChaseObstacleType.STATIC && o.obstacleType != ChaseObstacleType.MEDIUM)) continue;
                Bounds b = o.collider.bounds;
                if (b.center.z < p.z - 8f || b.center.z > p.z + 90f || Mathf.Abs(b.center.x - x0) > my.x + b.extents.x + 0.3f) continue;
                Check(b.center.z - p.z, my.z + b.extents.z, v, ref best, ref dist);
            }
            return best;
        }

        private static void Check(float dz, float len, float closing, ref float best, ref float dist)
        {
            if (dz < -len - 1.5f) return;                        // behind
            float gap = dz - len;
            if (gap < 1.2f) { best = 0f; dist = Mathf.Min(dist, Mathf.Max(0f, gap)); return; }
            if (gap > 60f) return;
            dist = Mathf.Min(dist, gap);
            if (closing <= 0.3f) { if (gap < 3f) best = Mathf.Min(best, 1f); return; }
            best = Mathf.Min(best, gap / closing);
        }

        private static int NearestLane()
        {
            float x = _caddy.transform.localPosition.x; int n = 0; float b = 999f;
            for (int i = 0; i < _chase.StreetLanesX.Length; i++) { float d = Mathf.Abs(_chase.StreetLanesX[i] - x); if (d < b) { b = d; n = i; } }
            return n;
        }

        private static float _myTime;

        /// <summary>The lane on which the way is free the longest; the own lane and its neighbours are preferred.</summary>
        private static void ChooseLane()
        {
            float now = Time.time;
            if (now < _laneAt) return;
            _laneAt = now + 0.06f;
            int cur = NearestLane();
            float[] f = new float[_chase.StreetLanesX.Length];
            for (int i = 0; i < f.Length; i++) { float d; f[i] = FreeTime(_chase.StreetLanesX[i], out d); if (i == cur) _myDist = d; }
            _myTime = f[cur];
            int best = _laneGoal >= 0 ? _laneGoal : cur;
            float bs = Score(f, best, cur) + 0.5f;
            for (int i = 0; i < f.Length; i++)
            {
                float s = Score(f, i, cur);
                if (s > bs) { bs = s; best = i; }
            }
            _laneGoal = best;
        }

        private static float Score(float[] f, int lane, int cur)
        {
            float s = f[lane] - 0.35f * Mathf.Abs(lane - cur);
            // lanes you must cross need room beside you
            int d = lane > cur ? 1 : -1;
            for (int i = cur; i != lane; i += d) if (f[i + d] < 0.45f) s -= 20f;
            return s;
        }

        // ---- horn and turbo for the autopilot: the same as the buttons of the game do ----
        private static readonly FieldInfo _hCool = AccessTools.Field(typeof(Chase_Cadillac), "superhornsInCooldown");
        private static readonly FieldInfo _hTimer = AccessTools.Field(typeof(Chase_Cadillac), "timerSuperHorns");
        private static readonly FieldInfo _nUse = AccessTools.Field(typeof(Chase_Cadillac), "nitroInUse");
        private static readonly FieldInfo _nCool = AccessTools.Field(typeof(Chase_Cadillac), "nitroInCooldown");
        private static readonly FieldInfo _nTimer = AccessTools.Field(typeof(Chase_Cadillac), "nitroInUseTimer");
        private static readonly FieldInfo _turbo = AccessTools.Field(typeof(Chase_Cadillac), "TURBO");
        private static readonly FieldInfo _nEvent = AccessTools.Field(typeof(Chase_Cadillac), "fmod_turbo_event");

        private static void Horn(Chase_Cadillac c)
        {
            if ((bool)_hCool.GetValue(c)) return;
            _hTimer.SetValue(c, 0f); _hCool.SetValue(c, true);
            c.superHornIcon.InCooldown(true, 5f);
            AudioManager.instance.PlayOneShot("event:/LEVELS/HIGHWAY/BigHorn_SHOOT", c.gameObject);
            c.waveParticleSystem.Emit(100);
            foreach (RaycastHit h in Physics.SphereCastAll(c.transform.position + Vector3.forward * 3f, 3.5f, Vector3.forward, 15f))
            {
                Chase_Car o = h.transform.GetComponent<Chase_Car>();
                if (o == null || o == c) continue;
                o.rigidbody.drag = 0.1f;
                o.collisionCounter = 0;
                o.CollisionCounterEnd();
                o.rigidbody.AddForce((o.transform.position - c.transform.position).normalized * 25000f, ForceMode.Impulse);
                bool up = o.transform.position.x < c.transform.position.x;
                o.state = up ? ChaseCarState.UP : ChaseCarState.DOWN;
                o.myLane = Mathf.Clamp(o.myLane + (up ? -1 : 1), 0, 3);
            }
            Log.Verbose("Autobahn: Hupe");
        }

        private static void Nitro(Chase_Cadillac c)
        {
            if ((bool)_nUse.GetValue(c) || (bool)_nCool.GetValue(c)) return;
            FMOD.Studio.EventInstance e = FMODUnity.RuntimeManager.CreateInstance("event:/LEVELS/HIGHWAY/Boost");
            e.set3DAttributes(FMODUnity.RuntimeUtils.To3DAttributes(c.gameObject, c.rigidbody));
            FMODUnity.RuntimeManager.AttachInstanceToGameObject(e, c.transform, c.rigidbody);
            e.start();
            _nEvent.SetValue(c, e);
            _nTimer.SetValue(c, 0f); _turbo.SetValue(c, 1.5f); _nUse.SetValue(c, true);
            c.nitroIcon.InUse(true, 3.5f);
            Log.Verbose("Autobahn: Turbo");
        }

        /// <summary>Postfix of Chase_Cadillac.Update: automatic steering, or the whole driving.</summary>
        public static void Highway(Chase_Cadillac c)
        {
            if (c != _caddy || _chase == null) return;
            bool auto = Autopilot.On && Autopilot.Current == Autopilot.Job.CarChase;
            if (_chase.chase_phase < 0 || _chase.chase_phase == 5) return;
            if (auto && (bool)_cDumb.GetValue(c))
            {
                _cDumb.SetValue(c, false);
                try { if (c.gamepadTriggerHint != null) c.gamepadTriggerHint.SetActive(false); } catch { }
                if (!ModMenu.IsOpen && !GameInfo.Paused) Time.timeScale = 1f;
            }
            if (!auto && !Settings.AutoSteer) return;
            ChooseLane();
            float dx = _chase.StreetLanesX[_laneGoal] - c.transform.localPosition.x;
            float steer = Mathf.Abs(dx) < 0.2f ? 0f : Mathf.Clamp(dx * 0.6f, -1f, 1f);
            _cSteer.SetValue(c, steer);
            if (!auto) return;
            _cAcc.SetValue(c, _myTime < 0.7f && _myDist < 9f ? 0.1f : 1f);
            if (_myDist < 13f && _myTime < 1.6f && Mathf.Abs(dx) < 1.5f) Horn(c);
            float gap = Gap;
            if (_myTime > 3f && c.rigidbody.velocity.z > 15f && (_chase.chase_phase == 0 || gap > 30f)) Nitro(c);
        }

        private static void ChaseTick()
        {
            float now = Time.realtimeSinceStartup;
            if (Frozen) return;
            if (!_introSaid)
            {
                _introSaid = true;
                Autopilot.Update();
                Samples.Minigame(0);
                Speech.Say(Loc.T("hw_name") + ". " + Loc.T("hw_help", Gas2(), Steer2(), GameInfo.ActionButton("Block"), GameInfo.ActionButton("Attack1")) + " " + (Settings.AutoSteer ? Loc.T("race_autosteer") : Settings.RaceTones ? Loc.T("hw_tones") : "") + " " + Minigames.AutoHint(), true);
            }
            int ph = _chase.chase_phase;
            if (ph != _phase)
            {
                Log.Write("Autobahn: Abschnitt " + ph + ", " + TruckText());
                _phase = ph;
                if (ph == 2) Speech.Say(Loc.T("hw_phase2"), false);
                if (ph == 5) { Samples.AreaClear(0); Speech.Say(Loc.T("hw_won"), false); }
            }
            if (ph < 0 || ph == 5) return;
            // the game stands still until gas is given (controller): say so instead of leaving silence
            if ((bool)_cDumb.GetValue(_caddy) && Time.timeScale < 0.01f && !Autopilot.On && now - _gasSaidAt > 6f)
            {
                _gasSaidAt = now;
                Speech.Say(Loc.T("hw_wait", Gas2()), false);
                return;
            }
            if (Settings.MinigameHelp)
            {
                float g = Mathf.Abs(Gap);
                if (ph == 0)
                {
                    float step = g > 150f ? 100f : 40f;
                    if (_gapSaid < 0) _gapSaid = g;
                    else if (Mathf.Abs(g - _gapSaid) >= step) { _gapSaid = g; Speech.Say(Loc.T("hw_truck", TruckText()), false); }
                }
                else if (ph == 2)
                {
                    if (g > 60f && !_farSaid) { _farSaid = true; Speech.Say(Loc.T("hw_truck", TruckText()) + " " + Loc.T("hw_far"), true); }
                    else if (g < 35f) _farSaid = false;
                }
            }
            if (Autopilot.On || Settings.AutoSteer || !Settings.RaceTones) return;
            ChooseLane();
            int cur = NearestLane();
            if (now < _nextLaneTone) return;
            if (_laneGoal != cur && _myTime < 3.5f)
            {
                // lanes with smaller x are further up on the screen
                bool up = _laneGoal < cur;
                float t = Mathf.Clamp01(_myTime / 3.5f);
                _nextLaneTone = now + Mathf.Lerp(0.1f, 0.35f, t);
                float f = up ? 880f : 330f;
                Speech.Tone(Snd.Minigame, f, 55, 0.3f, Mathf.Lerp(0.9f, 0.6f, t), 1, up ? f * 1.2f : f * 0.83f, 0);
            }
            else if (_myDist < 14f && _myTime < 2f)
            {
                _nextLaneTone = now + Mathf.Lerp(0.12f, 0.4f, _myDist / 14f);
                Speech.Tone(Snd.Minigame, 200f, 60, 0.3f, 0.7f, 2, 200f, 0);
            }
        }
    }
}
