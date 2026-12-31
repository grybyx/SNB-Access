using System;
using System.Collections.Generic;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>The game's button hints above objects ("Grab" over a crate, a ladder, a knocked-out friend) and the
    /// cutscene skip button. Each hint is said once while it stays; it comes back after it was gone for a while.</summary>
    public static class Hints
    {
        private static string _lastKey = "";
        private static float _lastAt;
        private static readonly Dictionary<string, float> _said = new Dictionary<string, float>();
        private static bool _skipSaid;
        private static float _blockedSaidAt = -100f;
        private static int _grabCount;
        private static float _grabSaidAt = -100f;

        public static string ElementWord(IGameElement el, string action, Character me, out string key)
        {
            key = action;
            if (el == null) return Loc.T("hint_generic");
            if (el is Character)
            {
                Character c = (Character)el;
                key += ":" + c.GetInstanceID();
                if (GameInfo.IsHero(c) && c != me && GameInfo.IsKo(c)) return Loc.T("hint_revive", GameInfo.HeroName(c));
                if (GameInfo.IsHero(c)) return GameInfo.ActName(action);
                // a knocked-down enemy can be picked up and thrown
                if (action == "Grab") return Loc.T("hint_grab_enemy");
                return Loc.T("hint_special");
            }
            Component comp = el as Component;
            if (comp != null) key += ":" + comp.GetInstanceID();
            if (el is PowerupItem) return Loc.T("hint_pickup", Names.Item((PickableItem)el));
            if (el is PickableItem) return Loc.T("hint_pickup", Names.Item((PickableItem)el));
            if (el is BreakableItem) return Loc.T("hint_break", Names.Breakable((BreakableItem)el));
            if (el is ClimbableElement) return Loc.T("hint_climb");
            if (el is JumpableElement) return Loc.T("hint_jump");
            if (el is LadderItem) return Loc.T("hint_ladder");
            if (el is DraggableItem) return Loc.T("hint_drag", Names.Interactive((InteractiveItem)el));
            if (el is InteractiveItem && Names.IsTalk((InteractiveItem)el)) return Loc.T("hint_talk");
            if (el is InteractiveItem) return Loc.T("hint_use", Names.Interactive((InteractiveItem)el));
            return Loc.T("hint_generic");
        }

        /// <summary>Postfix of HUDButtonHint.Show(Character, IGameElement, string, Vector3).</summary>
        public static void OnShow(Character character, IGameElement el, string action)
        {
            try
            {
                if (el == null || Autopilot.On) return;
                Character me = GameInfo.Me;
                if (character != null && me != null && character != me) return; // hints of the second player
                Character stood = el as Character;
                if (stood != null && GameInfo.IsHero(stood) && GameInfo.IsStateOf<CharacterState_STUNNED_PLAYER>(stood) && !GameInfo.IsKo(stood)) return; // gets up by himself
                string key;
                string what = ElementWord(el, action, me, out key);
                float now = Time.realtimeSinceStartup;
                // the game hides and shows its hint every few frames: only a new hint counts
                bool same = key == _lastKey && now - _lastAt < 1.2f;
                _lastKey = key; _lastAt = now;
                if (same) return;
                float t;
                if (_said.TryGetValue(key, out t) && now - t < 8f) return;
                _said[key] = now;
                // knocked-down enemies come all the time in fights: after the third time only the tone, speech every 30 s
                if (el is Character && !GameInfo.IsHero((Character)el) && action == "Grab")
                {
                    _grabCount++;
                    if (_grabCount > 3 && now - _grabSaidAt < 30f) { if (Settings.Hints) Samples.Interact(0); return; }
                    _grabSaidAt = now;
                }
                // fighting back from a hold (blocked): two buttons alternate
                if (el is Character && (Character)el == me && GameInfo.IsStateOf<CharacterState_BLOCKED>(me))
                {
                    if (now - _blockedSaidAt < 4f) return;
                    _blockedSaidAt = now;
                    Speak(Loc.T("hint_blocked", GameInfo.ActionButton("Attack0"), GameInfo.ActionButton("Attack1")), key);
                    return;
                }
                Speak(Loc.T("hint_press", what, GameInfo.ActionButton(action)), key);
            }
            catch (Exception e) { Log.Error("Hints.OnShow", e); }
        }

        /// <summary>Postfix of HUDButtonHint.Show(Character, string, Vector3): a hint over the player's portrait.</summary>
        public static void OnShowPortrait(Character character, string action)
        {
            try
            {
                Character me = GameInfo.Me;
                if (character != null && me != null && character != me) return;
                if (Autopilot.On) return;
                string key = "portrait:" + action;
                float now = Time.realtimeSinceStartup;
                float t;
                if (_said.TryGetValue(key, out t) && now - t < 8f) return;
                _said[key] = now;

                Speak(Loc.T("hint_press", GameInfo.ActName(action), GameInfo.ActionButton(action)), key);
            }
            catch (Exception e) { Log.Error("Hints.OnShowPortrait", e); }
        }

        /// <summary>Postfix of HUDButtonHint.Show(Vector3, string): the cutscene skip button.</summary>
        public static void OnShowScreen(string action)
        {
            if (_skipSaid || !Settings.Hints) return;
            _skipSaid = true;
            Speech.Say(Loc.T("hint_skip", GameInfo.ActionButton(action)), false);
        }

        private static void Speak(string s, string key)
        {
            Log.Text("hinweis", s);
            if (!Settings.Hints) return;
            Samples.Interact(0);
            Speech.Say(s, false);
        }
    }

    /// <summary>Readable names for things in the level.</summary>
    public static class Names
    {
        public static string Item(PickableItem p)
        {
            if (p == null) return Loc.T("item");
            string n = (p.name ?? "").ToLowerInvariant();
            if (n.Contains("pan") && !n.Contains("panin")) return Loc.T("item_pan");
            if (p is PowerupItem)
            {
                if (n.Contains("bean") || n.Contains("fagiol")) return Loc.T("food_beans");
                if (n.Contains("beer") || n.Contains("birra")) return Loc.T("food_beer");
                if (n.Contains("sausage") || n.Contains("salsicc")) return Loc.T("food_sausage");
                if (n.Contains("banana")) return Loc.T("food_banana");
                if (n.Contains("pizza")) return Loc.T("food_pizza");
                if (n.Contains("chicken") || n.Contains("pollo")) return Loc.T("food_chicken");
                return Loc.T("food") + " (" + GameInfo.Readable(p.name) + ")";
            }
            if (n.Contains("pan") || p.type == PickableItem.Type.PAN) return Loc.T("item_pan");
            if (p is RoboTin) return Loc.T("item_beancan");
            if (n.Contains("bottle")) return Loc.T("item_bottle");
            if (n.Contains("chair") || n.Contains("sedia")) return Loc.T("item_chair");
            if (n.Contains("barrel") || n.Contains("botte")) return Loc.T("item_barrel");
            if (p.type == PickableItem.Type.STICK) return Loc.T("item_stick") + " (" + GameInfo.Readable(p.name) + ")";
            if (p.type == PickableItem.Type.BIG_BOX) return Loc.T("item_bigbox") + " (" + GameInfo.Readable(p.name) + ")";
            if (p.type == PickableItem.Type.SMALL_BOX) return Loc.T("item_box") + " (" + GameInfo.Readable(p.name) + ")";
            return GameInfo.Readable(p.name);
        }

        public static string Breakable(BreakableItem b)
        {
            if (b == null) return Loc.T("breakable");
            string k = Thing(b.name);
            return k != null ? k : Loc.T("breakable") + " (" + GameInfo.Readable(b.name) + ")";
        }

        /// <summary>Common things by their object name ("Breakable barrel a" -> "Fass").</summary>
        public static string Thing(string name)
        {
            string n = (name ?? "").ToLowerInvariant();
            if (n.Contains("barrel") || n.Contains("botte")) return Loc.T("item_barrel");
            if (n.Contains("crate") || n.Contains("box") || n.Contains("cassa")) return Loc.T("item_box");
            if (n.Contains("table") || n.Contains("tavol")) return Loc.T("thing_table");
            if (n.Contains("chair") || n.Contains("sedia")) return Loc.T("item_chair");
            if (n.Contains("bottle")) return Loc.T("item_bottle");
            if (n.Contains("window") || n.Contains("glass")) return Loc.T("thing_glass");
            if (n.Contains("lamp")) return Loc.T("thing_lamp");
            if (n.Contains("door")) return Loc.T("thing_door");
            return null;
        }

        /// <summary>Optional conversations in the level (objects "Dialog ...", "TR_dialog_bud").</summary>
        public static bool IsTalk(InteractiveItem i)
        {
            string n = i != null ? (i.name ?? "").ToLowerInvariant() : "";
            return n.Contains("dialog");
        }

        /// <summary>The conversation runs a script for this hero, so the story goes on with it.</summary>
        public static bool GoesOn(DialogItem d, Character me)
        {
            if (d == null || d.script == null || me == null || d.transform.position == Vector3.zero) return false;
            System.Collections.Generic.List<DialogSentence> l = d.SameForBudAndTerence || GameInfo.IsBud(me) ? d.sentencesBud : d.sentencesTerence;
            if (l == null) return false;
            foreach (DialogSentence x in l) if (x != null && !string.IsNullOrEmpty(x.script)) return true;
            return false;
        }

        public static string Interactive(InteractiveItem i)
        {
            if (i == null) return "";
            if (i is LadderItem) return Loc.T("ladder");
            if (IsTalk(i)) return Loc.T("talk");
            if (i is MulettoScript) return Loc.T("thing_forklift");
            if (i is LVL_LUNAPARK_Pungiball) return Loc.T("mg_Minigame_PUNGIBALL");
            string low = (i.name ?? "").ToLowerInvariant();
            if (low.Contains("elevator") && low.Contains("switch")) return Loc.T("thing_switch_lift");
            if (low.Contains("switch")) return Loc.T("thing_switch");
            string k = Thing(i.name);
            return k != null ? k : GameInfo.Readable(i.name);
        }

        public static string Enemy(Character c)
        {
            if (c == null) return Loc.T("enemy");
            try
            {
                if (c.stats.HasTag(CharacterStats.TAGS.BOSS)) return Loc.T("boss");
                if (c.stats.HasTag(CharacterStats.TAGS.ISFAT)) return Loc.T("enemy_fat");
                if (c.stats.HasTag(CharacterStats.TAGS.ISMUSCLED)) return Loc.T("enemy_muscled");
            }
            catch { }
            return Loc.T("enemy");
        }
    }
}
