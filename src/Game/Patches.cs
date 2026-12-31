using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SNBAccess
{
    /// <summary>Harmony patches on the game. Every patch is applied on its own, a failing one is only logged.</summary>
    public static class Patches
    {
        private static Harmony _h;

        public static void Apply(Harmony h)
        {
            _h = h;
            P(typeof(GUIManager), "SelectElement", null, "SelectPost");
            P(typeof(CharDialog), "Show", null, "BubblePost");
            P(typeof(HUDButtonHint), "Show", new Type[] { typeof(Character), typeof(IGameElement), typeof(string), typeof(Vector3) }, null, "HintPost");
            P(typeof(HUDButtonHint), "Show", new Type[] { typeof(Character), typeof(string), typeof(Vector3) }, null, "HintPortraitPost");
            P(typeof(HUDButtonHint), "Show", new Type[] { typeof(Vector3), typeof(string) }, null, "HintScreenPost");
            P(typeof(HUDGameOver), "Start", null, "GameOverPost");
            P(typeof(GameState_PAUSE), "Begin", null, "PausePost");
            P(typeof(Input_PLAYER), "Update", null, "InputPost");
            P(typeof(CharacterStats), "ApplyDamage", "DamagePre", "DamagePost");
            P(typeof(CharacterAttack), "PerformAttack", new Type[] { typeof(CharacterAttack.AttackArea), typeof(Character) }, null, "AttackPost");
            P(typeof(MGBeerSausagesSymbol), "SetInput", null, "SymbolPost");
            P(typeof(MGBeerSausagesSymbol), "Highlight", "HighlightPre", "HighlightPost");
            P(typeof(UnityStandardAssets.Vehicles.Car.CarUserControl), "UpdatePlayer1Controls", "RacePre", null);
            P(typeof(Chase_Cadillac), "Update", null, "HighwayPost");
            P(typeof(SNB.LVL_TRAINCHASE.Horse), "HitAnimation", "HorsePre", "HorsePost");
            P(typeof(Leaderboards.Leaderboard_STEAM), "AddScore", "ScorePre", null);
            // the game stands still while the mod menu is open
            P(typeof(GUIManager), "UpdateSelectables", "BlockPre", null);
            P(typeof(GUIContainer), "Update", "BlockPre", null);
            P(typeof(Game), "Update", "BlockPre", null);
            P(typeof(CharacterSwitcher), "Update", "BlockPre", null);
            P(typeof(Cutscene), "UpdateCutsceneInput", "BlockPre", null);
            P(typeof(Main), "Update", "BlockPre", null);
        }

        private static void P(Type t, string method, string prefix, string postfix)
        {
            P(t, method, null, prefix, postfix);
        }

        private static void P(Type t, string method, Type[] args, string prefix, string postfix)
        {
            try
            {
                MethodInfo m = args == null ? AccessTools.Method(t, method) : AccessTools.Method(t, method, args);
                if (m == null) { Log.Write("Patch: " + t.Name + "." + method + " nicht gefunden"); return; }
                HarmonyMethod pre = prefix != null ? new HarmonyMethod(typeof(Patches).GetMethod(prefix, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)) : null;
                HarmonyMethod post = postfix != null ? new HarmonyMethod(typeof(Patches).GetMethod(postfix, BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public)) : null;
                _h.Patch(m, pre, post);
                Log.Verbose("Patch ok: " + t.Name + "." + method);
            }
            catch (Exception e) { Log.Error("Patch " + t.Name + "." + method, e); }
        }

        private static void SelectPost(GUISelectableElement selectableElement)
        {
            try { UiReader.OnSelect(selectableElement); } catch (Exception e) { Log.Error("SelectPost", e); }
        }

        private static void BubblePost(string textToShow, Character character, float time, string id, bool isSkippable)
        {
            UiReader.OnBubble(textToShow, character, time, id, isSkippable);
        }

        private static void HintPost(Character character, IGameElement gameElement, string actionName)
        {
            Hints.OnShow(character, gameElement, actionName);
        }

        private static void HintPortraitPost(Character character, string actionName)
        {
            Hints.OnShowPortrait(character, actionName);
        }

        private static void HintScreenPost(string actionName)
        {
            Hints.OnShowScreen(actionName);
        }

        private static void GameOverPost()
        {
            try { UiReader.OnGameOver(); } catch (Exception e) { Log.Error("GameOverPost", e); }
        }

        private static void PausePost(GameState_PAUSE __instance)
        {
            UiReader.OnPause(__instance);
        }

        private static void InputPost(Input_PLAYER __instance)
        {
            try
            {
                if (ModMenu.IsOpen || Controls.IsOpen || SceneAi.Active || ModInput.StickChord) { __instance._state.Reset(); return; }
                Character me = GameInfo.Me;
                if (Autopilot.On && me != null && me.commander != null && object.ReferenceEquals(me.commander.input, __instance) && Autopilot.Apply(__instance, me)) return;
                Navigator.ApplyInput(__instance);
            }
            catch (Exception e) { Log.Error("InputPost", e); }
        }

        private static bool ScorePre(string leaderboardName)
        {
            try { return Fair.AllowUpload(leaderboardName); } catch { return true; }
        }

        private static void DamagePre(CharacterStats __instance, ref float damage)
        {
            Combat.FilterDamage(__instance, ref damage);
        }

        private static void DamagePost(CharacterStats __instance)
        {
            try { Combat.KeepAlive(__instance); } catch (Exception e) { Log.Error("DamagePost", e); }
        }

        private static void AttackPost(CharacterAttack __instance, Character targetCharacter, bool __result)
        {
            if (!__result) return;
            try { Combat.OnHit(__instance.character, targetCharacter); } catch { }
        }

        private static void SymbolPost(MGBeerSausagesSymbol __instance, MGBeerSausagesSymbol.Input _input, Character player)
        {
            Minigames.OnSymbol(__instance, _input, player);
        }

        private static void HighlightPre(MGBeerSausagesSymbol __instance, out bool __state)
        {
            __state = false;
            try { __state = __instance.highlight != null && __instance.highlight.Sprite.color.a == 0f; } catch { }
        }

        private static void HighlightPost(MGBeerSausagesSymbol __instance, bool __state)
        {
            if (__state) Minigames.OnHighlight(__instance);
        }

        private static void HorsePre(SNB.LVL_TRAINCHASE.Horse __instance, out float __state) { __state = __instance.hp; }

        /// <summary>The horse has its own health: the reliefs of the mod menu count for the horse of the player too.</summary>
        private static void HorsePost(SNB.LVL_TRAINCHASE.Horse __instance, float __state)
        {
            try
            {
                Minigame_TRAINCHASE m = __instance.minigame;
                if (m == null || __instance != (GameInfo.IsBud(GameInfo.Me) ? m.budHorse : m.terenceHorse)) return;
                if (Settings.Invulnerable) __instance.hp = __state;
                else if (Settings.HalfDamage) __instance.hp = __state - (__state - __instance.hp) * 0.5f;
                if (Settings.KeepAlive && __instance.hp < 1f) __instance.hp = 1f;
                if (Settings.HealthTones) Speech.Tone(Snd.Health, 180, 140, 0, 0.8f, 2, 120, 0);
                Log.Verbose("Pferd getroffen, noch " + __instance.hp);
            }
            catch (Exception e) { Log.Error("HorsePost", e); }
        }

        private static bool RacePre(UnityStandardAssets.Vehicles.Car.CarUserControl __instance)
        {
            try { return Racing.Controls(__instance); } catch (Exception e) { Log.Error("RacePre", e); return true; }
        }

        private static void HighwayPost(Chase_Cadillac __instance)
        {
            try { Racing.Highway(__instance); } catch (Exception e) { Log.Error("HighwayPost", e); }
        }

        private static bool BlockPre()
        {
            return !ModMenu.IsOpen && !Controls.IsOpen && !SceneAi.Active;
        }
    }
}
