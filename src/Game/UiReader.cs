using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Menus, on-screen texts, speech bubbles, the character selection and other screens.</summary>
    public static class UiReader
    {
        // ---------------- menu selection ----------------
        private static GUISelectableElement _pendingSel;
        private static float _pendingAt;
        private static GUISelectableElement _cur;
        private static string _curText = "";
        private static bool _sliderEdit;
        private static float _lastSelSpeech;
        private static string _lastSelSpoken = "";
        private static float _valueChangedAt;
        private static bool _valuePending;
        private static readonly FieldInfo _gmList = AccessTools.Field(typeof(GUIManager), "_selectableElements");
        private static readonly FieldInfo _gmInst = AccessTools.Field(typeof(GUIManager), "_instance");

        /// <summary>Postfix of GUIManager.SelectElement: the game moved its menu cursor.</summary>
        public static void OnSelect(GUISelectableElement el)
        {
            if (el == null) return;
            _pendingSel = el;
            _pendingAt = Time.realtimeSinceStartup;
        }

        private static GUIManager GM
        {
            get { try { GUIManager g = _gmInst.GetValue(null) as GUIManager; return g != null ? g : null; } catch { return null; } }
        }

        /// <summary>All visible texts below a transform (TextMesh and tk2d), without duplicates (shadows).</summary>
        public static List<string> TextsBelow(Transform root, bool includeInactive)
        {
            List<string> list = new List<string>();
            if (root == null) return list;
            try
            {
                foreach (TextMesh tm in root.GetComponentsInChildren<TextMesh>(includeInactive))
                {
                    if (!includeInactive && !tm.gameObject.activeInHierarchy) continue;
                    string t = GameInfo.Clean(tm.text);
                    if (t.Length > 0 && !list.Contains(t)) list.Add(t);
                }
                foreach (tk2dTextMesh tm in root.GetComponentsInChildren<tk2dTextMesh>(includeInactive))
                {
                    if (!includeInactive && !tm.gameObject.activeInHierarchy) continue;
                    string t = GameInfo.Clean(tm.text);
                    if (t.Length > 0 && !list.Contains(t)) list.Add(t);
                }
            }
            catch { }
            return list;
        }

        /// <summary>Text of a menu entry: its button text, or the texts below it, plus "locked" for locked levels.</summary>
        public static string ElementText(GUISelectableElement el)
        {
            if (el == null) return "";
            string s = "";
            try
            {
                GUIButton b = el as GUIButton;
                if (b != null && b.text != null)
                {
                    TextMesh tm = b.text.GetComponent<TextMesh>();
                    if (tm != null) s = GameInfo.Clean(tm.text);
                }
                if (s.Length == 0) s = string.Join(", ", TextsBelow(el.transform, false).ToArray());
                if (s.Length == 0 && b != null) s = string.Join(", ", TextsBelow(el.transform, true).ToArray());
                GUILevelButton lb = el as GUILevelButton;
                if (lb != null && lb.lockSprite != null && lb.lockSprite.activeInHierarchy) s += ", " + Loc.T("locked");
                if (s.Length == 0) s = GameInfo.Readable(el.name);
                s = s.Replace(" : ", ": ");
            }
            catch (Exception e) { Log.Error("ElementText", e); }
            return s;
        }

        private static string Position(GUISelectableElement el)
        {
            try
            {
                GUIManager gm = GM;
                if (gm == null) return "";
                List<GUISelectableElement> all = _gmList.GetValue(gm) as List<GUISelectableElement>;
                if (all == null) return "";
                List<GUISelectableElement> vis = new List<GUISelectableElement>();
                foreach (GUISelectableElement e in all)
                    if (e != null && e.isActiveAndEnabled && e.gameObject.activeInHierarchy) vis.Add(e);
                if (vis.Count < 2) return "";
                if (Camera.main != null) vis.Sort(GUISelectableElement.CompareMeY);
                int i = vis.IndexOf(el);
                if (i < 0) return "";
                return Loc.T("pos", i + 1, vis.Count);
            }
            catch { return ""; }
        }

        private static void UpdateMenu()
        {
            float now = Time.realtimeSinceStartup;
            if (_pendingSel != null && now - _pendingAt >= 0.08f)
            {
                GUISelectableElement el = _pendingSel;
                _pendingSel = null;
                if (el != null && el.gameObject.activeInHierarchy)
                {
                    _cur = el;
                    _valuePending = false;
                    _curText = ElementText(el);
                    _sliderEdit = false;
                    if (Settings.Menus)
                    {
                        string pos = Position(el);
                        string intro = TakeScreenTexts(_curText);
                        string s = (intro.Length > 0 ? intro + ". " : "") + _curText + (pos.Length > 0 ? ". " + pos : "");
                        if (s != _lastSelSpoken || now - _lastSelSpeech > 0.6f)
                        {
                            Speech.Say(s, now - _introAt > 1.2f);
                            Log.Text("auswahl", s);
                        }
                        _lastSelSpoken = s; _lastSelSpeech = now;
                    }
                }
            }
            // values of the selected entry (toggles, sliders, enum buttons) change in place
            if (_cur != null)
            {
                if (!_cur.gameObject.activeInHierarchy) { _cur = null; return; }
                string t = ElementText(_cur);
                if (t != _curText)
                {
                    _curText = t;
                    _valueChangedAt = now;
                    _valuePending = true;
                }
                // a held slider changes every frame: say the value when it rests for a moment
                if (_valuePending && now - _valueChangedAt > 0.15f)
                {
                    _valuePending = false;
                    if (Settings.Menus) { Speech.Say(_curText, true); Log.Text("wert", _curText); }
                }
                GUIManager gm = GM;
                bool edit = _cur is GUIOptionSlider && gm != null && !gm.toggle;
                if (edit && !_sliderEdit && Settings.Menus) Speech.Say(Loc.T("slider_edit", GameInfo.ActionButton("Menu_Confirm")), false);
                _sliderEdit = edit;
            }
        }

        // ---------------- other texts on the screen ----------------
        private class Seen { public float Last; public int Changes; public float ChangeWindow; public float MutedUntil; public string Text; }
        private static readonly Dictionary<int, Seen> _seen = new Dictionary<int, Seen>();
        private static readonly Dictionary<string, float> _goneTexts = new Dictionary<string, float>();
        private static readonly HashSet<string> _visibleNow = new HashSet<string>();
        private static readonly List<string> _newTexts = new List<string>();
        private static float _nextScan;
        private static float _sceneAt;

        private static bool Hidden(Component c)
        {
            if (c == null || !c.gameObject.activeInHierarchy) return true;
            Renderer r = c.GetComponent<Renderer>();
            if (r == null || !r.enabled) return true;
            return false;
        }

        /// <summary>Text that belongs to something read in another way (menus, bubbles, HUD numbers, button icons).</summary>
        private static readonly Dictionary<int, bool> _exclCache = new Dictionary<int, bool>();

        private static bool Excluded(Transform t)
        {
            int id = t.GetInstanceID();
            bool v;
            if (_exclCache.TryGetValue(id, out v)) return v;
            v = ExcludedNow(t);
            _exclCache[id] = v;
            return v;
        }

        private static bool ExcludedNow(Transform t)
        {
            if (t.GetComponentInParent<GUISelectableElement>() != null) return true;
            if (t.GetComponentInParent<CharDialog>() != null) return true;
            if (t.GetComponentInParent<HUDButtonHint>() != null) return true;
            if (t.GetComponentInParent<HUDButtonMG>() != null) return true;
            if (t.GetComponentInParent<HUDCharacter>() != null) return true;
            if (t.GetComponentInParent<HUDComboCounter>() != null) return true;
            if (t.GetComponentInParent<HUDGameOver>() != null) return true;
            if (t.GetComponentInParent<KeyboardButtonIcon>() != null) return true;
            if (t.GetComponentInParent<KeyboardAxisIcon>() != null) return true;
            string n = t.name.ToLowerInvariant();
            if (n.Contains("version") || n.Contains("copyright") || n.Contains("debug") || n.Contains("fps")) return true;
            return false;
        }

        private static bool Noise(string s)
        {
            if (s.Length == 0 || !GameInfo.HasLetters(s)) return true;
            string l = s.ToLowerInvariant();
            if (l.Contains("©") || l.Contains("copyright") || l.Contains("all rights") || l.StartsWith("v.") || l.StartsWith("ver ")) return true;
            if (s.Length <= 1) return true;
            int digits = 0;
            foreach (char c in s) if (char.IsDigit(c)) digits++;
            if (!GameInfo.Quiet || GameInfo.InMinigame) { if (digits * 10 > s.Length * 3) return true; }
            return false;
        }

        private static void Consider(Component c, string raw, float now)
        {
            string t = GameInfo.Clean(raw);
            int id = c.GetInstanceID();
            Seen s;
            if (!_seen.TryGetValue(id, out s)) { s = new Seen(); s.Text = null; s.ChangeWindow = now; _seen[id] = s; }
            s.Last = now;
            if (t == s.Text) { if (t.Length > 0) _visibleNow.Add(t); return; }
            // a field changing often is a counter (score, timer): keep it quiet for a while
            if (s.Text != null)
            {
                if (now - s.ChangeWindow > 3f) { s.ChangeWindow = now; s.Changes = 0; }
                s.Changes++;
                if (s.Changes > 4) s.MutedUntil = now + 10f;
            }
            s.Text = t;
            if (t.Length == 0) return;
            _visibleNow.Add(t);
            if (now < s.MutedUntil) return;
            if (Noise(t)) return;
            float gone;
            if (_goneTexts.TryGetValue(t, out gone) && now - gone < 3f) return; // blinking text
            if (_lastVisible.Contains(t)) return;
            if (!_newTexts.Contains(t)) _newTexts.Add(t);
        }

        private static HashSet<string> _lastVisible = new HashSet<string>();

        private static void Scan()
        {
            float now = Time.realtimeSinceStartup;
            _visibleNow.Clear();
            try
            {
                // name tags, places and lap counters of all cars change all the time; the mod says them itself (Racing)
                if (!Racing.RaceRunning)
                foreach (TextMesh tm in UnityEngine.Object.FindObjectsOfType<TextMesh>())
                {
                    if (Hidden(tm) || tm.color.a < 0.05f || Excluded(tm.transform)) continue;
                    Consider(tm, tm.text, now);
                }
                foreach (tk2dTextMesh tm in UnityEngine.Object.FindObjectsOfType<tk2dTextMesh>())
                {
                    if (Hidden(tm) || tm.color.a < 0.05f || Excluded(tm.transform)) continue;
                    Consider(tm, tm.text, now);
                }
            }
            catch (Exception e) { Log.Error("UiReader.Scan", e); }
            foreach (string t in _lastVisible) if (!_visibleNow.Contains(t)) _goneTexts[t] = now;
            _lastVisible = new HashSet<string>(_visibleNow);
            if (_seen.Count > 600)
            {
                List<int> old = new List<int>();
                foreach (KeyValuePair<int, Seen> kv in _seen) if (now - kv.Value.Last > 10f) old.Add(kv.Key);
                foreach (int k in old) _seen.Remove(k);
            }
        }

        /// <summary>New screen texts gathered so far, without the text of the selected entry (spoken before it).</summary>
        private static string TakeScreenTexts(string selText)
        {
            Scan();
            List<string> parts = new List<string>();
            foreach (string t in _newTexts)
            {
                if (t == selText || selText.StartsWith(t) || parts.Count >= 6) continue;
                parts.Add(t);
            }
            _newTexts.Clear();
            if (!Settings.ScreenTexts) return "";
            foreach (string p in parts) Log.Text("bildschirm", p);
            return string.Join(". ", parts.ToArray());
        }

        private static void UpdateScreenTexts()
        {
            float now = Time.realtimeSinceStartup;
            if (now < _nextScan) return;
            bool fight = !GameInfo.Quiet;
            _nextScan = now + (fight ? 0.5f : 0.25f);
            Scan();
            if (_newTexts.Count == 0) return;
            if (_pendingSel != null) return; // spoken together with the selection
            if (now - _sceneAt < 0.4f) return;
            List<string> parts = new List<string>();
            foreach (string t in _newTexts)
            {
                if (t == _curText && _cur != null) continue;
                if (parts.Count < 6) parts.Add(t);
            }
            _newTexts.Clear();
            if (parts.Count == 0 || !Settings.ScreenTexts) return;
            string s = string.Join(". ", parts.ToArray());
            foreach (string p in parts) Log.Text("bildschirm", p);
            Speech.Say(s, false);
        }

        // ---------------- speech bubbles ----------------
        private static bool _skipHintSaid;
        private static string _lastBubble = "";
        private static float _lastBubbleAt;

        /// <summary>Postfix of CharDialog.Show: a speech bubble appeared.</summary>
        public static void OnBubble(string text, Character who, float time, string id, bool skippable)
        {
            try
            {
                string t = GameInfo.Clean(text);
                if (t.Length == 0) return;
                bool story = skippable || GameInfo.InCutscene;
                string speaker = GameInfo.IsHero(who) ? GameInfo.HeroName(who) : "";
                Log.Text(story ? "dialog" : "sprechblase", (who != null ? who.name : "?") + " [" + id + "]: " + t);
                if (story ? !Settings.Dialogs : !Settings.Chatter) return;
                float now = Time.realtimeSinceStartup;
                if (t == _lastBubble && now - _lastBubbleAt < 3f) return;
                _lastBubble = t; _lastBubbleAt = now;
                string s = (Settings.SpeakerNames && speaker.Length > 0 ? speaker + ": " : "") + t;
                if (skippable && !_skipHintSaid)
                {
                    _skipHintSaid = true;
                    s += " " + Loc.T("bubble_next", GameInfo.ActionButton("Attack0"));
                }
                Speech.Say(s, skippable);
            }
            catch (Exception e) { Log.Error("OnBubble", e); }
        }

        // ---------------- game over, pause, character selection ----------------
        private static float _introAt = -100f;

        public static void OnGameOver()
        {
            _introAt = Time.realtimeSinceStartup;
            Speech.Say(Loc.T("game_over"), true);
            Log.Write("Game Over");
        }

        public static void OnPause(GameState_PAUSE st)
        {
            _introAt = Time.realtimeSinceStartup;
            try
            {
                if (st is GameState_GAMEOVER) { Speech.Say(Loc.T("gameover_menu"), false); return; }
                string s = Loc.T("pause");
                if (st.switchButton != null && st.switchButton.activeSelf && PlayerManager.gameInstance != null)
                {
                    string other = PlayerManager.gameInstance.IsBudTheOnlyPlayer() ? "Terence" : "Bud";
                    s += " " + Loc.T("pause_switch", other);
                }
                Speech.Say(s, true);
            }
            catch (Exception e) { Log.Error("OnPause", e); }
        }

        private static CharacterSelector _selector;
        private static int _selValue = -99;
        private static float _nextSelectorCheck;
        private static readonly FieldInfo _selAssign = AccessTools.Field(typeof(CharacterSelector), "playersAssignment");

        private static void UpdateSelector()
        {
            float now = Time.realtimeSinceStartup;
            if (_selector == null)
            {
                if (now < _nextSelectorCheck) return;
                _nextSelectorCheck = now + 0.5f;
                _selector = UnityEngine.Object.FindObjectOfType<CharacterSelector>();
                if (_selector == null) { _selValue = -99; return; }
            }
            if (!_selector.isActiveAndEnabled) { _selector = null; _selValue = -99; return; }
            try
            {
                Array arr = _selAssign.GetValue(_selector) as Array;
                if (arr == null || arr.Length == 0) return;
                CharacterSelector.PlayerAssignmentState p = arr.GetValue(0) as CharacterSelector.PlayerAssignmentState;
                if (p == null) return;
                if (_selValue == -99)
                {
                    _selValue = p.value;
                    _introAt = now;
                    Speech.Say(Loc.T("selector_open"), true);
                    return;
                }
                if (p.value != _selValue)
                {
                    _selValue = p.value;
                    string who = p.value < 0 ? Loc.T("sel_bud") : p.value > 0 ? Loc.T("sel_terence") : Loc.T("sel_none");
                    _introAt = now;
                    Speech.Say(who + (p.value != 0 ? " " + Loc.T("sel_confirm", GameInfo.ActionButton("Menu_Confirm")) : ""), true);
                }
            }
            catch (Exception e) { Log.Error("UpdateSelector", e); }
        }

        // ---------------- the game's "go on" hand ----------------
        private static bool _arrowVisible;
        private static float _arrowSince;
        private static bool _arrowSaid;

        public static HUDArrowDirection Arrow
        {
            get
            {
                try
                {
                    if (LevelLogic.Instance != null && LevelLogic.Instance.arrowDirection != null) return LevelLogic.Instance.arrowDirection;
                    HUDArrowDirection a = HUDArrowDirection.Instance;
                    return a != null ? a : null;
                }
                catch { return null; }
            }
        }

        public static bool ArrowShown
        {
            get { HUDArrowDirection a = Arrow; try { return a != null && a.gameObject.activeInHierarchy && a.IsVisible(); } catch { return false; } }
        }

        private static void UpdateArrow()
        {
            bool vis = ArrowShown && !GameInfo.Quiet;
            float now = Time.realtimeSinceStartup;
            if (vis && !_arrowVisible) { _arrowSince = now; _arrowSaid = false; }
            _arrowVisible = vis;
            // the hand often blinks on and off for a moment when the logic changes; say it once it stays
            if (vis && !_arrowSaid && now - _arrowSince > 0.8f)
            {
                _arrowSaid = true;
                if (!Settings.ArrowAnnounce) return;
                HUDArrowDirection a = Arrow;
                string s;
                Character me = GameInfo.Me;
                if (a.target != null && me != null)
                    s = Loc.T("arrow_target", GameInfo.Direction(me.transform.position, a.target.position));
                else
                {
                    switch (a.direction)
                    {
                        case HUDArrowDirection.DIRECTION.LEFT: s = Loc.T("arrow_left"); break;
                        case HUDArrowDirection.DIRECTION.UP: s = Loc.T("arrow_up"); break;
                        case HUDArrowDirection.DIRECTION.DOWN: s = Loc.T("arrow_down"); break;
                        default: s = Loc.T("arrow_right"); break;
                    }
                }
                Samples.Arrow(0);
                Speech.Say(s, false);
                Log.Write("Hand des Spiels: " + s);
            }
        }

        // ---------------- hidden hints (Ctrl+H) ----------------
        private static bool _hintsOffSaid;
        private static void UpdateHintToggle()
        {
            if (!GameInfo.InLevel) return;
            if (!HintManager.toggle && !_hintsOffSaid)
            {
                _hintsOffSaid = true;
                Speech.Say(Loc.T("hints_hidden"), false);
                Log.Write("Hinweise des Spiels ausgeblendet (HintManager.toggle = false)");
            }
            else if (HintManager.toggle) _hintsOffSaid = false;
        }

        /// <summary>F2: all texts that are on the screen now, then the selected menu entry.</summary>
        public static void ReadScreen()
        {
            List<string> parts = new List<string>();
            try
            {
                foreach (TextMesh tm in UnityEngine.Object.FindObjectsOfType<TextMesh>())
                {
                    if (Hidden(tm) || tm.color.a < 0.05f || Excluded(tm.transform)) continue;
                    string t = GameInfo.Clean(tm.text);
                    if (!Noise(t) && !parts.Contains(t)) parts.Add(t);
                }
                foreach (tk2dTextMesh tm in UnityEngine.Object.FindObjectsOfType<tk2dTextMesh>())
                {
                    if (Hidden(tm) || tm.color.a < 0.05f || tm.GetComponentInParent<CharDialog>() != null) continue;
                    if (Excluded(tm.transform) && tm.GetComponentInParent<CharDialog>() == null) continue;
                    string t = GameInfo.Clean(tm.text);
                    if (!Noise(t) && !parts.Contains(t)) parts.Add(t);
                }
                DialogManager dm = AccessTools.Field(typeof(DialogManager), "_instance").GetValue(null) as DialogManager;
                if (dm != null)
                    foreach (CharDialog d in dm.OpenDialogsList)
                        if (d != null && d.txt != null) { string t = GameInfo.Clean(d.txt.text); if (t.Length > 0 && !parts.Contains(t)) parts.Add(t); }
            }
            catch (Exception e) { Log.Error("ReadScreen", e); }
            if (_cur != null && _cur.gameObject.activeInHierarchy) parts.Add(Loc.T("selected", ElementText(_cur)));
            Speech.Say(parts.Count > 0 ? string.Join(". ", parts.ToArray()) : Loc.T("screen_empty"), true);
        }

        public static void OnSceneLoaded(string scene)
        {
            _sceneAt = Time.realtimeSinceStartup;
            _seen.Clear();
            _exclCache.Clear();
            _goneTexts.Clear();
            _lastVisible.Clear();
            _newTexts.Clear();
            _cur = null; _pendingSel = null;
            _selector = null; _selValue = -99;
            _arrowVisible = false;
        }

        public static void Update()
        {
            UpdateMenu();
            UpdateSelector();
            UpdateArrow();
            UpdateHintToggle();
        }

        public static void LateUpdate()
        {
            UpdateScreenTexts();
        }
    }

    /// <summary>Writes all texts of the game's language file once into the protocols (helps to find names and ids).</summary>
    public static class LocDump
    {
        private static string _pending;
        private static readonly HashSet<string> _done = new HashSet<string>();

        public static void Request(string lang) { if (!_done.Contains(lang)) _pending = lang; }

        public static void Update()
        {
            if (_pending == null) return;
            string lang = _pending;
            _pending = null;
            _done.Add(lang);
            try
            {
                Dictionary<string, LocalizationSentence> d = Localization.instance.GetSentences();
                if (d == null) return;
                string f = System.IO.Path.Combine(Mod.ProtoDir, "lokalisierung_" + lang + ".txt");
                if (System.IO.File.Exists(f)) return;
                StringBuilder sb = new StringBuilder();
                foreach (KeyValuePair<string, LocalizationSentence> kv in d)
                    sb.Append(kv.Key).Append(" = ").Append(kv.Value != null ? (kv.Value.text ?? "").Replace("\n", "#n") : "").Append("\r\n");
                System.IO.File.WriteAllText(f, sb.ToString(), new UTF8Encoding(false));
                Log.Write("Texte der Sprache " + lang + " gespeichert: " + d.Count);
            }
            catch (Exception e) { Log.Error("LocDump", e); }
        }
    }
}
