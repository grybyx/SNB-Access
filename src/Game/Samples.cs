namespace SNBAccess
{
    /// <summary>All sounds of the mod in one place: the mod menu plays them on their entries, the tone test plays all.
    /// The parameters are the same as where the sounds are really played.</summary>
    public static class Samples
    {
        private static float KV { get { return Settings.KnockVolume / 100f; } }

        /// <summary>Echo sounder: enemy off your line (low, getting faster), then on your line (high), then weak (quieter).</summary>
        public static void Knock(float d)
        {
            float v = KV;
            float lo = Combat.LowPitch, hi = Combat.HighPitch;
            float[] at = { 0, 700, 1250, 1650, 1950, 2170 };
            foreach (float a in at) Speech.RawTone(lo, 60, -0.6f, v, 0, lo * 0.85f, d + a);
            for (int i = 0; i < 6; i++) Speech.RawTone(hi, 45, -0.6f, v * 0.8f * Settings.LineVolume / 100f, 0, hi, d + 2700 + i * 160);
            Speech.RawTone(lo, 60, -0.6f, v * 0.3f, 0, lo * 0.85f, d + 3900);
            Speech.RawTone(lo, 60, 0.6f, v, 2, lo * 0.85f, d + 4500);
        }

        /// <summary>The computer takes over / you play again.</summary>
        public static void Auto(bool on, float d)
        {
            Speech.Tone(Snd.Minigame, on ? 523 : 784, 90, 0, 0.7f, 1, on ? 523 : 784, d);
            Speech.Tone(Snd.Minigame, on ? 784 : 523, 140, 0, 0.7f, 1, on ? 784 : 523, d + 100);
        }

        /// <summary>The three steps of the echo sounder: off your line, on your line, can be hit.</summary>
        public static void ThreeSteps(float d)
        {
            for (int i = 0; i < 3; i++) Speech.RawTone(Combat.LowPitch, 60, 0.4f, KV, 0, Combat.LowPitch * 0.85f, d + i * 260);
            for (int i = 0; i < 3; i++) Speech.RawTone(Combat.HighPitch, 45, 0.4f, KV * 0.8f * Settings.LineVolume / 100f, 0, Combat.HighPitch, d + 900 + i * 200);
            for (int i = 0; i < 4; i++) Speech.RawTone(Combat.HitPitch, 30, 0.4f, KV * 0.8f * Settings.LineVolume / 100f, 0, Combat.HitPitch, d + 1600 + i * 130);
        }

        /// <summary>Steering tones: steer right, more to the right, then a little left.</summary>
        public static void Steering(float d)
        {
            for (int i = 0; i < 3; i++) Speech.Tone(Snd.Minigame, 440 + i * 180, 60, 0.9f, 0.7f, 1, 440 + i * 180, d + i * 200);
            for (int i = 0; i < 2; i++) Speech.Tone(Snd.Minigame, 440, 60, -0.7f, 0.6f, 1, 440, d + 900 + i * 260);
        }

        /// <summary>Scene description: picture taken / finished.</summary>
        public static void SceneStart()
        {
            Speech.Tone(1200, 35, 0, 0.5f, 1);
            Speech.Tone(1600, 50, 0, 0.5f, 1, 1600, 60);
        }

        public static void SceneDone() { Speech.Tone(1047, 220, 0, 0.6f, 0); }

        public static void Line(float d)
        {
            float v = KV, lo = Combat.LowPitch, hi = Combat.HighPitch;
            Speech.RawTone(lo, 60, 0.5f, v, 0, lo * 0.85f, d);
            Speech.RawTone(lo, 60, 0.5f, v, 0, lo * 0.85f, d + 400);
            Speech.RawTone(hi, 45, 0.5f, v * 0.8f * Settings.LineVolume / 100f, 0, hi, d + 800);
            Speech.RawTone(hi, 45, 0.5f, v * 0.8f * Settings.LineVolume / 100f, 0, hi, d + 1100);
        }

        public static void LineHigh(float d)
        {
            for (int i = 0; i < 4; i++) Speech.RawTone(Combat.HighPitch, 45, 0.3f, KV * 0.8f * Settings.LineVolume / 100f, 0, Combat.HighPitch, d + i * 180);
        }

        /// <summary>Off your line: a little higher when the enemy is further up, lower when further down.</summary>
        public static void Height(float d)
        {
            float lo = Combat.LowPitch;
            Speech.RawTone(lo * 1.22f, 60, 0, KV, 0, lo * 1.22f * 0.85f, d);
            Speech.RawTone(lo * 0.8f, 60, 0, KV, 0, lo * 0.8f * 0.85f, d + 500);
        }

        /// <summary>Enemy defeated (falling triad from its side), fight area cleared.</summary>
        public static void Fight(float d)
        {
            Speech.Tone(Snd.Fight, 784, 90, -0.5f, 0.8f, 1, 784, d);
            Speech.Tone(Snd.Fight, 659, 90, -0.5f, 0.8f, 1, 659, d + 95);
            Speech.Tone(Snd.Fight, 392, 180, -0.5f, 0.8f, 1, 392, d + 190);
            AreaClear(d + 900);
        }

        public static void AreaClear(float d)
        {
            Speech.Tone(Snd.Fight, 523, 120, 0, 0.7f, 0, 523, d);
            Speech.Tone(Snd.Fight, 659, 120, 0, 0.7f, 0, 659, d + 130);
            Speech.Tone(Snd.Fight, 784, 220, 0, 0.7f, 0, 1046, d + 260);
        }

        /// <summary>Damage, healing, low health.</summary>
        public static void Health(float d)
        {
            Speech.Tone(Snd.Health, 180, 140, 0, 0.8f, 2, 120, d);
            Speech.Tone(Snd.Health, 500, 220, 0, 0.7f, 0, 900, d + 600);
            Speech.Tone(Snd.Health, 110, 160, 0, 0.8f, 0, 100, d + 1300);
            Speech.Tone(Snd.Health, 110, 160, 0, 0.6f, 0, 100, d + 1560);
        }

        /// <summary>Partner hit (from his side), then partner knocked out (call from his side).</summary>
        public static void Partner(float d)
        {
            Speech.Tone(Snd.Partner, 260, 90, 0.6f, 0.5f, 2, 200, d);
            PartnerDown(0.6f, d + 600);
        }

        public static void PartnerDown(float pan) { PartnerDown(pan, 0); }

        public static void PartnerDown(float pan, float d)
        {
            Speech.Tone(Snd.Partner, 587, 120, pan, 0.7f, 1, 440, d);
            Speech.Tone(Snd.Partner, 587, 120, pan, 0.7f, 1, 440, d + 220);
        }

        /// <summary>A button hint of the game appeared (something to pick up, use, jump onto).</summary>
        public static void Interact(float d)
        {
            Speech.Tone(Snd.Interact, 660, 60, 0, 0.5f, 1, 990, d);
        }

        /// <summary>The game's hand: go on.</summary>
        public static void Arrow(float d)
        {
            Speech.Tone(Snd.Beacon, 523, 80, 0.4f, 0.6f, 0, 523, d);
            Speech.Tone(Snd.Beacon, 784, 120, 0.8f, 0.6f, 0, 784, d + 100);
        }

        public static void Minigame(float d)
        {
            Speech.Tone(Snd.Minigame, 392, 80, 0, 0.6f, 1, 392, d);
            Speech.Tone(Snd.Minigame, 523, 80, 0, 0.6f, 1, 523, d + 90);
            Speech.Tone(Snd.Minigame, 659, 80, 0, 0.6f, 1, 659, d + 180);
            Speech.Tone(Snd.Minigame, 784, 160, 0, 0.6f, 1, 784, d + 270);
        }

        public static void ItemAppears(float d)
        {
            Speech.Tone(Snd.Item, 784, 80, 0.5f, 0.6f, 0, 988, d);
            Speech.Tone(Snd.Item, 1046, 80, -0.5f, 0.6f, 0, 1568, d + 400);
        }

        public static void Pickup(float d)
        {
            Speech.Tone(Snd.Pickup, 880, 70, 0, 0.6f, 1, 880, d);
            Speech.Tone(Snd.Pickup, 1175, 70, 0, 0.6f, 1, 1175, d + 75);
            Speech.Tone(Snd.Pickup, 1760, 110, 0, 0.6f, 1, 1760, d + 150);
        }

        /// <summary>Jump place reached: press grab now.</summary>
        public static void JumpSpot(float d)
        {
            Speech.Tone(Snd.Beacon, 1400, 40, 0, 0.6f, 0, 1400, d);
            Speech.Tone(Snd.Beacon, 1870, 40, 0, 0.6f, 0, 1870, d + 70);
        }

        /// <summary>Edge of the walkable area.</summary>
        public static void Wall(float d) { Speech.Tone(Snd.Wall, 90, 160, 0.8f, 0.8f, 3, 90, d); }

        /// <summary>Screen border: the camera does not go on until the fight here is over.</summary>
        public static void Border(float d)
        {
            Speech.Tone(Snd.Wall, 300, 60, 0.8f, 0.6f, 2, 300, d);
            Speech.Tone(Snd.Wall, 300, 60, 0.8f, 0.6f, 2, 300, d + 110);
        }

        public static void Arrival(float d) { Speech.Tone(Snd.Beacon, 392, 250, 0, 0.7f, 0, 784, d); }

        /// <summary>Beacon to a target on the right, then to the story goal further up on the left, then target reached.</summary>
        public static void Beacon(float d)
        {
            Speech.Tone(Snd.Beacon, 330, 70, 0.8f, 0.7f, 1, 330, d);
            Speech.Tone(Snd.Beacon, 330, 70, 0.8f, 0.7f, 1, 330, d + 400);
            Speech.Tone(Snd.Beacon, 495, 70, -0.8f, 0.45f, 2, 495, d + 900);
            Speech.Tone(Snd.Beacon, 495, 70, -0.8f, 0.45f, 2, 495, d + 1300);
            Arrival(d + 1900);
        }

        /// <summary>All sounds in a row (Shift+F6 and the mod menu entry "Listen to all sounds").</summary>
        public static void All()
        {
            Speech.Say(Loc.T("tonetest"), true);
            float d = 3600;
            Beacon(d); d += 2700;
            Knock(d); d += 5000;
            Fight(d); d += 1700;
            Health(d); d += 2300;
            Partner(d); d += 1200;
            Interact(d); d += 600;
            Arrow(d); d += 700;
            ItemAppears(d); d += 900;
            Pickup(d); d += 700;
            JumpSpot(d); d += 600;
            Wall(d); d += 600;
            Border(d); d += 600;
            Minigame(d);
        }
    }
}
