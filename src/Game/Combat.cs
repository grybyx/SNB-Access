using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Enemies (echo sounder, announcements, defeats), health of both heroes, knocked-out partner, items
    /// that appear, damage protection and the hit statistics for the "on your line" tolerance.</summary>
    public static class Combat
    {
        public const float LowPitch = 220f, HighPitch = 740f, HitPitch = 1100f;
        /// <summary>Depth difference (game units) within which an enemy counts as "on your line". Checked against the
        /// hit statistics in the log ("Treffer auf ... dz").</summary>
        public static float LineDepth = 1.0f;
        private static float _radarExtra;

        private static float _nextKnock;
        private static readonly HashSet<int> _known = new HashSet<int>();
        private static readonly Dictionary<int, Character> _alive = new Dictionary<int, Character>();
        private static readonly Dictionary<int, Vector3> _lastPos = new Dictionary<int, Vector3>();
        private static float _lastEnemySpeech = -100f;
        private static Character _pendEnemy;
        private static int _pendCount;
        private static bool _pendBoss;
        private static float _pendAt;
        private static readonly List<Character> _pendList = new List<Character>();

        private static readonly HashSet<int> _down = new HashSet<int>();
        private static float _lastFightAt = -100f;
        private static bool _clearSaid = true;
        /// <summary>Enemies on screen, or the game still has enemies for this section.</summary>
        public static bool FightPending
        {
            get
            {
                int horde = 0;
                try { horde = LevelManager.instance.enemiesCountOfCurrentLogicElement; } catch { }
                return VisibleCount > 0 || horde > 0;
            }
        }

        /// <summary>Time of the last enemy defeat or knockdown (for "area clear" with the go-on hand).</summary>
        public static float LastFightAt { get { return _lastFightAt; } }

        public static float NearestHostileDist = 999f;
        public static Character NearestHostile;
        public static int VisibleCount;

        public static void OnSceneLoaded()
        {
            _known.Clear(); _alive.Clear(); _lastPos.Clear();
            _pendEnemy = null; _pendList.Clear();
            _myHp = -1; _friendHp = -1; _friendDown = false; _meDown = false;
            _down.Clear(); _clearSaid = true;
            _items.Clear();
            _maxDz = 0; _hits = 0;
        }

        /// <summary>Living enemies of the level (the evil faction), active in the scene.</summary>
        public static List<Character> Enemies()
        {
            List<Character> list = new List<Character>();
            if (!LevelManager.exists) return list;
            try
            {
                HashSet<Character> behind = Minigames.BehindDoors();
                foreach (CharacterCommander cc in LevelManager.instance.GetCommandersByFaction(Character.Faction.EVIL))
                {
                    if (cc == null) continue;
                    Character c = cc.character;
                    if (c == null || !c.gameObject.activeInHierarchy) continue;
                    if (c.stats == null || IsDead(c)) continue;
                    if (behind != null && behind.Contains(c)) continue; // waits behind a door
                    list.Add(c);
                }
            }
            catch (Exception e) { Log.Error("Enemies", e); }
            return list;
        }

        /// <summary>Really defeated: the game's final dead state. Health 0 alone only knocks an enemy down; he gets up
        /// again with full health (CharacterState_STUNNED), and the fake dead state also gets up.</summary>
        public static bool IsDead(Character c)
        {
            try
            {
                object st = c.stateMachine.currentState;
                return st is CharacterState_DEAD && !(st is CharacterState_FAKEDEAD_ENEMY);
            }
            catch { return false; }
        }

        public static bool IsDown(Character c)
        {
            return GameInfo.IsStateOf<CharacterState_STUNNED>(c) || GameInfo.IsStateOf<CharacterState_FAKEDEAD_ENEMY>(c);
        }

        /// <summary>Enemy that can fight now (not dead, not thrown away, not in a cutscene pose).</summary>
        public static bool Hostile(Character c)
        {
            try
            {
                if (c == null || !c.gameObject.activeInHierarchy || IsDead(c) || IsDown(c)) return false;
                if (c.IsIgnorable()) return false;
                return true;
            }
            catch { return false; }
        }

        public static bool IsBoss(Character c)
        {
            try { return c != null && c.stats.HasTag(CharacterStats.TAGS.BOSS); } catch { return false; }
        }

        public static bool Armed(Character c)
        {
            try { return c != null && c.interactions != null && c.interactions.HasItemInHands(); } catch { return false; }
        }

        public static void Update()
        {
            UpdateHealth();
            if (GameInfo.Quiet) { _pendEnemy = null; return; }
            Character me = GameInfo.Me;
            if (me == null) return;
            Vector3 pp = me.transform.position;
            float now = Time.realtimeSinceStartup;
            List<Character> enemies = Enemies();
            NearestHostileDist = 999f; NearestHostile = null;
            Character radar = null;
            float bestRadar = 999f;
            int visible = 0;
            List<Character> newOnes = new List<Character>();
            HashSet<int> aliveNow = new HashSet<int>();
            foreach (Character e in enemies)
            {
                int id = e.GetInstanceID();
                aliveNow.Add(id);
                _alive[id] = e;
                _lastPos[id] = e.transform.position;
                bool inView = false;
                try { inView = e.IsInView(); } catch { }
                if (!inView) continue;
                visible++;
                float d = GameInfo.Flat(pp, e.transform.position);
                if (Hostile(e))
                {
                    if (d < NearestHostileDist) { NearestHostileDist = d; NearestHostile = e; }
                    if (d < bestRadar) { bestRadar = d; radar = e; }
                }
                if (!_known.Contains(id) && (Hostile(e) || IsDown(e))) { _known.Add(id); newOnes.Add(e); }
            }
            VisibleCount = visible;

            // knocked down (lies on the floor, can be picked up with grab, gets up again)
            foreach (Character e in enemies)
            {
                int id = e.GetInstanceID();
                bool down = IsDown(e);
                bool was = _down.Contains(id);
                if (down && !was)
                {
                    _down.Add(id);
                    if (Settings.DefeatTones) Speech.Tone(Snd.Fight, 330, 70, GameInfo.StrongPan(e.transform.position.x - pp.x), 0.6f, 0, 196, 0);
                    _lastFightAt = now;
                }
                else if (!down && was) _down.Remove(id);
            }

            // defeated: gone from the living list since the last frame
            List<int> gone = new List<int>();
            foreach (KeyValuePair<int, Character> kv in _alive) if (!aliveNow.Contains(kv.Key)) gone.Add(kv.Key);
            foreach (int id in gone)
            {
                Character c = _alive[id];
                _alive.Remove(id);
                Vector3 lp;
                float pan = _lastPos.TryGetValue(id, out lp) ? GameInfo.StrongPan(lp.x - pp.x) : 0f;
                _lastPos.Remove(id);
                bool dead = c == null || IsDead(c) || !c.gameObject.activeInHierarchy;
                if (!dead) continue;
                _known.Remove(id);
                if (Settings.DefeatTones) DefeatTriad(pan);
                _lastFightAt = now;
                _clearSaid = false;
                if (c != null && IsBoss(c) && Settings.BossInfo) Speech.Say(Loc.T("boss_defeated"), false);
                Log.Verbose("Gegner besiegt: " + (c != null ? c.name : "?"));
            }

            // fight area cleared: nobody left standing on screen, and the game has no more enemies for this section
            int horde = 0;
            try { horde = LevelManager.instance.enemiesCountOfCurrentLogicElement; } catch { }
            int standing = 0;
            foreach (Character e in enemies) { bool v2 = false; try { v2 = e.IsInView(); } catch { } if (v2) standing++; }
            if (Minigames.MoreEnemies) _clearSaid = true;   // waves: the next enemy comes in a moment
            if (!_clearSaid && standing == 0 && horde == 0 && now - _lastFightAt > 1.0f)
            {
                _clearSaid = true;
                Samples.AreaClear(0);
                if (Settings.EnemyAnnounce) Speech.Say(Loc.T("area_clear"), false);
                Log.Write("Bereich frei");
            }

            // new enemies: wait a moment, several arriving together are named together
            if (newOnes.Count > 0 && Settings.EnemyAnnounce)
            {
                Character first = newOnes[0];
                bool boss = IsBoss(first);
                foreach (Character e in newOnes) if (IsBoss(e)) { first = e; boss = true; }
                if (boss || now - _lastEnemySpeech > 5f || visible - newOnes.Count == 0)
                {
                    _lastEnemySpeech = now;
                    _pendEnemy = first; _pendBoss = boss; _pendCount = newOnes.Count; _pendAt = now;
                    _pendList.Clear();
                    _pendList.AddRange(newOnes);
                }
            }
            SayPendingEnemy(pp, now);

            // echo sounder for the nearest enemy
            float range = Mathf.Max(2f, Settings.RadarRange) / GameInfo.MetersPerUnit;
            if (Settings.Radar && radar != null && bestRadar <= range && now >= _nextKnock)
            {
                float t = Mathf.Clamp01((bestRadar - 1.4f) / (range - 1.4f));
                float interval = Mathf.Lerp(0.12f, 1.4f, t * t * 0.4f + t * 0.6f);
                _nextKnock = now + interval;
                Vector3 ep = radar.transform.position;
                float hp = 1f;
                try { hp = radar.stats.health / Mathf.Max(1f, radar.stats.maxHealth); } catch { }
                // bigger enemies (bosses) can be hit from further away in depth
                _radarExtra = 0f;
                try { _radarExtra = Mathf.Max(0f, radar.stats.radius - 0.75f) * 0.5f; } catch { }
                Knock(ep.x - pp.x, ep.z - pp.z, ep.y - pp.y, hp, IsBoss(radar), Armed(radar), CanHit(me, radar));
            }

            UpdateItems(me, now);
        }

        private static void SayPendingEnemy(Vector3 pp, float now)
        {
            if (_pendEnemy == null) return;
            if (now - _pendAt > 4f || _pendEnemy == null || !_pendEnemy.gameObject.activeInHierarchy) { _pendEnemy = null; return; }
            if (now - _pendAt < 0.4f) return; // gather enemies arriving together
            if (Speech.IsSpeaking && !_pendBoss) return;
            _pendList.RemoveAll(e => e == null || !e.gameObject.activeInHierarchy || IsDead(e));
            if (!_pendBoss && _pendList.Count >= 2)
            {
                // count per side
                int left = 0, right = 0, center = 0;
                foreach (Character e in _pendList)
                {
                    float dx = e.transform.position.x - pp.x;
                    if (Mathf.Abs(dx) < 1.4f) center++; else if (dx < 0) left++; else right++;
                }
                List<string> parts = new List<string>();
                if (left > 0) parts.Add(Loc.T("n_left", left));
                if (right > 0) parts.Add(Loc.T("n_right", right));
                if (center > 0) parts.Add(Loc.T("n_center", center));
                Speech.Say(Loc.T("enemies_new", _pendList.Count, string.Join(", ", parts.ToArray())), false);
                _pendEnemy = null; _pendList.Clear();
                return;
            }
            Vector3 ep = _pendEnemy.transform.position;
            string where = GameInfo.SideWord(ep.x - pp.x) + ", " + GameInfo.Meters(GameInfo.Flat(pp, ep));
            string s = _pendBoss ? Loc.T("boss_appears", where) : Loc.T("enemy_new", Names.Enemy(_pendEnemy), where);
            Speech.Say(s, false);
            _pendEnemy = null; _pendList.Clear();
        }

        /// <summary>Echo sounder: one tone per beat from the enemy's side. Low = not on your line, high = on your line
        /// (your attacks can reach it). Faster = closer, quieter = weaker, square wave = armed, lower = boss.</summary>
        private static void Knock(float dx, float dz, float dy, float hp, bool boss, bool armed, bool hit)
        {
            bool line = Settings.LineTone && Mathf.Abs(dz) <= LineDepth + _radarExtra;
            float pitch = line ? HighPitch : LowPitch;
            if (!line && Settings.RadarHeight) pitch *= dz > 0 ? 1.22f : 0.8f;
            if (boss) pitch *= 0.85f;
            float vol = (0.25f + 0.75f * Mathf.Clamp01(hp)) * Settings.KnockVolume / 100f;
            float pan = GameInfo.StrongPan(dx);
            if (hit && line && Settings.HitTone)
            {
                // third step: on your line, within reach and you face it - attack now
                float hf = boss ? HitPitch * 0.85f : HitPitch;
                Speech.RawTone(hf, 30, pan, vol * 0.8f * Settings.LineVolume / 100f, armed ? 2 : 0, hf, 0);
                return;
            }
            Speech.RawTone(pitch, line ? 45 : 60, pan, vol * (line ? 0.8f * Settings.LineVolume / 100f : 1f), armed ? 2 : 0, line ? pitch : pitch * 0.85f, 0);
        }

        /// <summary>The same echo tones for something that is no enemy (standing motorcycles), square wave.</summary>
        public static void EchoTone(float dx, float dz, bool line, bool hit, bool boss)
        {
            float pitch = hit ? HitPitch : line ? HighPitch : LowPitch * (dz > 0 ? 1.22f : 0.8f);
            if (boss) pitch *= 0.85f;
            Speech.RawTone(pitch, hit ? 30 : line ? 45 : 60, GameInfo.StrongPan(dx), 0.8f * Settings.KnockVolume / 100f, 2, pitch, 0);
        }

        public static void PreviewKnock()
        {
            Knock(-6f, 3f, 0, 1f, false, false, false);
            Speech.RawTone(HighPitch, 45, -0.7f, 0.8f * Settings.KnockVolume / 100f * Settings.LineVolume / 100f, 0, HighPitch, 350);
        }

        public static void DefeatTriad(float pan)
        {
            Speech.Tone(Snd.Fight, 784, 90, pan, 0.8f, 1, 784, 0);
            Speech.Tone(Snd.Fight, 659, 90, pan, 0.8f, 1, 659, 95);
            Speech.Tone(Snd.Fight, 392, 180, pan, 0.8f, 1, 392, 190);
        }

        // ---------------- health ----------------
        private static float _myHp = -1, _friendHp = -1;
        private static float _nextCritical;
        private static bool _friendDown, _meDown;
        private static float _nextFriendReminder;
        private static Character _lastMe;
        private static Character _lineFor;

        /// <summary>The reach of your basic attacks decides what counts as "on your line".</summary>
        private static void ComputeLineDepth(Character me)
        {
            try
            {
                float min = 99f;
                List<string> radii = new List<string>();
                foreach (CharacterAttack.GROUP g in new CharacterAttack.GROUP[] { CharacterAttack.GROUP.ATTACK0, CharacterAttack.GROUP.ATTACK1 })
                {
                    List<CharacterAttack> list = me.attacks.GetAllFromGroup(g);
                    if (list == null) continue;
                    foreach (CharacterAttack a in list)
                        if (a != null && a.targetAreas != null)
                            foreach (CharacterAttack.AttackArea ar in a.targetAreas)
                                if (ar != null && ar.radius > 0.05f) { min = Mathf.Min(min, ar.radius); radii.Add(ar.radius.ToString("F2")); }
                }
                float max = 0f;
                foreach (string r in radii) max = Mathf.Max(max, float.Parse(r, System.Globalization.CultureInfo.InvariantCulture));
                if (max > 0f) LineDepth = Mathf.Clamp(max * 0.85f, 0.8f, 2.0f);
                Log.Write("Linie fuer " + me.name + ": Angriffsradien " + string.Join(" ", radii.ToArray()) + " -> Tiefe " + LineDepth.ToString("F2"));
            }
            catch (Exception e) { Log.Error("ComputeLineDepth", e); }
        }

        private static void UpdateHealth()
        {
            Character me = GameInfo.Me;
            if (me == null || !GameInfo.InLevel) { _myHp = -1; _friendHp = -1; return; }
            if (me != _lineFor) { _lineFor = me; ComputeLineDepth(me); }
            float now = Time.realtimeSinceStartup;
            // switched character (single player)
            if (_lastMe != null && me != _lastMe && _lastMe != null)
            {
                _myHp = -1; _friendHp = -1;
                if (!GameInfo.InCutscene) Speech.Say(Loc.T("switched", GameInfo.HeroName(me)), true);
            }
            _lastMe = me;
            float hp = me.stats.health, max = Mathf.Max(1f, me.stats.maxHealth);
            bool quiet = GameInfo.Quiet;
            if (_myHp >= 0 && !quiet && Settings.HealthTones)
            {
                if (hp < _myHp - 0.5f) Speech.Tone(Snd.Health, 180, 140, 0, 0.8f, 2, 120, 0);
                else if (hp > _myHp + 0.5f)
                {
                    Speech.Tone(Snd.Health, 500, 220, 0, 0.7f, 0, 900, 0);
                    Speech.Say(Loc.T("healed", Mathf.RoundToInt(hp * 100f / max)), false);
                }
            }
            if (!quiet && Settings.HealthTones && hp > 0 && hp < max * 0.3f && now >= _nextCritical)
            {
                _nextCritical = now + 2.5f;
                Speech.Tone(Snd.Health, 110, 160, 0, 0.8f, 0, 100, 0);
            }
            _myHp = hp;

            // knocked out: the partner must help (grab button next to him)
            bool meDown = GameInfo.IsKo(me);
            if (meDown && !_meDown && Settings.PartnerInfo)
                Speech.Say(Loc.T("me_down", GameInfo.HeroName(GameInfo.Friend)), true);
            _meDown = meDown;

            Character f = GameInfo.Friend;
            if (f == null) return;
            float fhp = f.stats.health;
            bool down = GameInfo.IsKo(f);
            Vector3 pp = me.transform.position, fp = f.transform.position;
            float pan = GameInfo.StrongPan(fp.x - pp.x);
            if (Settings.PartnerInfo && !quiet)
            {
                if (_friendHp >= 0 && fhp < _friendHp - 0.5f) Speech.Tone(Snd.Partner, 260, 90, pan, 0.5f, 2, 200, 0);
                if (down && !_friendDown && Autopilot.On) { }
                else if (down && !_friendDown)
                {
                    Speech.Say(Loc.T("friend_down", GameInfo.HeroName(f), GameInfo.Direction(pp, fp), GameInfo.ActionButton("Grab")), true);
                    _nextFriendReminder = now + 8f;
                }
                else if (down && now >= _nextFriendReminder)
                {
                    _nextFriendReminder = now + 6f;
                    if (!Autopilot.On) Samples.PartnerDown(pan);
                }
                else if (!down && _friendDown && fhp > 0 && !Autopilot.On) Speech.Say(Loc.T("friend_up", GameInfo.HeroName(f)), false);
            }
            _friendDown = down;
            _friendHp = fhp;
        }

        /// <summary>Prefix of CharacterStats.ApplyDamage: protection for the player's hero (mod menu).</summary>
        public static void FilterDamage(CharacterStats stats, ref float damage)
        {
            if ((!Settings.HalfDamage && !Settings.Invulnerable) || stats == null) return;
            try
            {
                Character me = GameInfo.Me;
                if (me == null || stats != me.stats) return;
                if (damage <= 0f) return; // healing
                if (Settings.HalfDamage) damage *= 0.5f;
                if (Settings.Invulnerable) damage = 0f;
            }
            catch { }
        }

        /// <summary>Postfix: the health of the player's hero stays at least 1 (own switch).</summary>
        public static void KeepAlive(CharacterStats stats)
        {
            if (!Settings.KeepAlive || stats == null || stats.health >= 1f) return;
            Character me = GameInfo.Me;
            if (me != null && stats == me.stats) stats.health = 1f;
        }

        // ---------------- reach: learned from your own hits ----------------
        private static readonly List<float> _reachBud = new List<float>(), _reachTer = new List<float>();
        private const float DefaultReach = 2.0f;

        private static float Reach(Character me)
        {
            int v = GameInfo.IsBud(me) ? Settings.ReachBud : Settings.ReachTerence;
            return v > 50 ? v / 100f : DefaultReach;
        }

        /// <summary>The enemy stands on your line, within the learned reach, and you face it.</summary>
        public static bool CanHit(Character me, Character e)
        {
            try
            {
                float dx = e.transform.position.x - me.transform.position.x;
                if (Mathf.Abs(dx) > Reach(me) + _radarExtra) return false;
                return Mathf.Abs(dx) < 0.4f || Mathf.Sign(me.direction.x) == Mathf.Sign(dx);
            }
            catch { return false; }
        }

        private static void Learn(Character me, float dx)
        {
            if (dx > 4.5f) return; // thrown things
            List<float> l = GameInfo.IsBud(me) ? _reachBud : _reachTer;
            l.Add(dx);
            if (l.Count < 15 || l.Count % 5 != 0) return;
            if (l.Count > 60) l.RemoveRange(0, l.Count - 60);
            List<float> s = new List<float>(l);
            s.Sort();
            float r = Mathf.Clamp(s[(int)(s.Count * 0.8f)], 1.2f, 3.5f);
            int v = Mathf.RoundToInt(r * 100f);
            if (GameInfo.IsBud(me)) Settings.ReachBud = v; else Settings.ReachTerence = v;
            if (l.Count % 30 == 0) Log.Verbose("Reichweite gelernt fuer " + me.name + ": " + r.ToString("F2") + " aus " + s.Count + " Treffern");
        }

        // ---------------- hit statistics ----------------
        private static float _maxDz;
        private static int _hits;

        /// <summary>Postfix of CharacterAttack.PerformAttack(area, target): your attack reached an enemy.</summary>
        public static void OnHit(Character attacker, Character target)
        {
            try
            {
                Character me = GameInfo.Me;
                if (attacker == null || target == null || attacker != me) return;
                Vector3 a = attacker.transform.position, t = target.transform.position;
                float dz = Mathf.Abs(t.z - a.z);
                _hits++;
                Learn(me, Mathf.Abs(t.x - a.x));
                Log.Write("Treffer auf " + target.name + " dx " + (t.x - a.x).ToString("F2") + " dz " + (t.z - a.z).ToString("F2") + " dy " + (t.y - a.y).ToString("F2"));
                if (dz > _maxDz) { _maxDz = dz; Log.Write("Groesster Tiefenabstand bei Treffer bisher: " + dz.ToString("F2") + " nach " + _hits + " Treffern"); }
            }
            catch { }
        }

        // ---------------- items that appear ----------------
        private class ItemInfo { public PickableItem Item; public bool Said; }
        private static readonly Dictionary<int, ItemInfo> _items = new Dictionary<int, ItemInfo>();
        private static float _nextItemScan;
        private static float _lastItemSpeech;

        public static List<PickableItem> Pickables()
        {
            List<PickableItem> list = new List<PickableItem>();
            try
            {
                foreach (PickableItem p in UnityEngine.Object.FindObjectsOfType<PickableItem>())
                {
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    if (p.state == PickableItem.STATE.PICKED || p.state == PickableItem.STATE.DROPPING) continue;
                    if (p.pickableBy == PickableItem.PICKABLEBY.EVIL) continue;
                    PowerupItem pu = p as PowerupItem;
                    if (pu != null && pu.powerUpState == PowerupItem.POWERUP_STATE.CONSUMED) continue;
                    list.Add(p);
                }
            }
            catch (Exception e) { Log.Error("Pickables", e); }
            return list;
        }

        private static void UpdateItems(Character me, float now)
        {
            if (now < _nextItemScan) return;
            _nextItemScan = now + 0.5f;
            Vector3 pp = me.transform.position;
            HashSet<int> seen = new HashSet<int>();
            foreach (PickableItem p in Pickables())
            {
                int id = p.GetInstanceID();
                seen.Add(id);
                ItemInfo info;
                if (!_items.TryGetValue(id, out info)) { info = new ItemInfo { Item = p }; _items[id] = info; }
                if (info.Said) continue;
                bool inView = false;
                try { inView = CameraManager.instance != null && CameraManager.instance.gameCamera != null && IsOnScreen(p.transform.position); } catch { }
                if (!inView) continue;
                info.Said = true;
                if (!Settings.ItemAnnounce) continue;
                Vector3 ip = p.transform.position;
                Speech.Tone(Snd.Item, p is PowerupItem ? 1046 : 784, 80, GameInfo.StrongPan(ip.x - pp.x), 0.6f, 0, p is PowerupItem ? 1568 : 988, 0);
                if (!Autopilot.On && now - _lastItemSpeech > 3f && NearestHostileDist > 8f)
                {
                    _lastItemSpeech = now;
                    Speech.Say(Loc.T("item_appears", Names.Item(p), GameInfo.Direction(pp, ip)), false);
                }
            }
            // picked up by you: confirm
            List<int> removed = new List<int>();
            foreach (KeyValuePair<int, ItemInfo> kv in _items)
            {
                if (seen.Contains(kv.Key)) continue;
                removed.Add(kv.Key);
                PickableItem p = kv.Value.Item;
                bool mine = false;
                try { mine = p != null && me.interactions.GetFirstItemInHands() == (IPickableItem)p; } catch { }
                if (mine && Settings.ItemAnnounce && !Autopilot.On)
                {
                    Samples.Pickup(0);
                    Speech.Say(Loc.T("picked", Names.Item(p), GameInfo.ActionButton("Attack1")), false);
                }
            }
            foreach (int k in removed) _items.Remove(k);
        }

        public static bool IsOnScreen(Vector3 pos)
        {
            try
            {
                Camera cam = CameraManager.instance.gameCamera;
                Vector3 v = cam.WorldToViewportPoint(pos);
                return v.z > 0 && v.x > -0.02f && v.x < 1.02f && v.y > -0.1f && v.y < 1.1f;
            }
            catch { return true; }
        }

        // ---------------- status ----------------
        public static string StatusText()
        {
            Character me = GameInfo.Me;
            if (me == null) return Loc.T("status_none");
            StringBuilder sb = new StringBuilder();
            float max = Mathf.Max(1f, me.stats.maxHealth);
            sb.Append(Loc.T("status_me", GameInfo.HeroName(me), Mathf.RoundToInt(me.stats.health * 100f / max), Mathf.RoundToInt(me.stats.specialAttackCharge)));
            Character f = GameInfo.Friend;
            if (f != null)
            {
                float fm = Mathf.Max(1f, f.stats.maxHealth);
                sb.Append(" ").Append(Loc.T("status_friend", GameInfo.HeroName(f), Mathf.RoundToInt(f.stats.health * 100f / fm), GameInfo.Direction(me.transform.position, f.transform.position)));
                if (GameInfo.IsKo(f)) sb.Append(" ").Append(Loc.T("status_friend_down"));
            }
            try
            {
                IPickableItem it = me.interactions.GetFirstItemInHands();
                if (it is PickableItem) sb.Append(" ").Append(Loc.T("status_holding", Names.Item((PickableItem)it)));
            }
            catch { }
            sb.Append(" ").Append(EnemyCountText());
            return sb.ToString();
        }

        public static string EnemyCountText()
        {
            Character me = GameInfo.Me;
            List<Character> en = Enemies();
            int vis = 0;
            Character near = null;
            float best = 999f;
            foreach (Character e in en)
            {
                bool v = false;
                try { v = e.IsInView(); } catch { }
                if (!v || !Hostile(e) && !IsDown(e)) continue;
                vis++;
                if (me != null)
                {
                    float d = GameInfo.Flat(me.transform.position, e.transform.position);
                    if (d < best) { best = d; near = e; }
                }
            }
            int horde = 0;
            try { horde = LevelManager.instance.enemiesCountOfCurrentLogicElement; } catch { }
            if (vis == 0 && horde == 0) return Loc.T("count_none");
            string s = horde > 0 ? Loc.T("count_horde", horde, vis) : Loc.T("count_visible", vis);
            if (near != null && me != null) s += " " + Loc.T("count_nearest", Names.Enemy(near), GameInfo.Direction(me.transform.position, near.transform.position));
            return s;
        }
    }
}
