using System;
using System.Collections.Generic;
using System.Globalization;

namespace SNBAccess
{
    /// <summary>Text pairs written where they are used (scene description).</summary>
    internal static class L
    {
        public static bool En { get { return !Loc.IsGerman; } }
        public static string T(string de, string en) { return En ? en : de; }
        public static string F(string de, string en, params object[] a) { return string.Format(T(de, en), a); }
    }

    /// <summary>Mod texts in German and English. Game languages other than German get English mod texts.</summary>
    public static class Loc
    {
        private static readonly Dictionary<string, string[]> _t = new Dictionary<string, string[]>();

        public static bool IsGerman
        {
            get
            {
                if (Settings.ModLang == 1) return true;
                if (Settings.ModLang == 2) return false;
                if (GameInfo.LanguageKnown) return GameInfo.LangId == "ger";
                try { return CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "de"; } catch { return true; }
            }
        }

        private static void A(string key, string de, string en) { _t[key] = new string[] { de, en }; }

        public static string TryT(string key)
        {
            string[] v;
            if (!_t.TryGetValue(key, out v)) return null;
            return IsGerman ? v[0] : v[1];
        }

        public static string T(string key, params object[] args)
        {
            string s = TryT(key);
            if (s == null) return key;
            if (args != null && args.Length > 0)
            {
                try { return string.Format(s, args); } catch { return s; }
            }
            return s;
        }

        static Loc()
        {
            // ---- general ----
            A("start", "SNBAccess {0} ist bereit. F11 öffnet das Mod-Menü.", "SNBAccess {0} is ready. F11 opens the mod menu.");
            A("press_any_key", "Titelbildschirm: Drücke eine beliebige Taste.", "Title screen: press any key.");
            A("on", "an", "on");
            A("off", "aus", "off");
            A("pos", "{0} von {1}", "{0} of {1}");
            A("submenu", "Untermenü", "submenu");
            A("rate", "Sprechtempo {0}", "Speech rate {0}");
            A("lang_auto", "automatisch wie das Spiel", "automatic, like the game");
            A("lang_auto_short", "automatisch", "automatic");
            A("lang_de", "Deutsch", "German");
            A("lang_en", "Englisch", "English");
            A("lang_changed", "Der Mod spricht jetzt {0}.", "The mod now speaks {0}.");
            A("speech_onecore", "OneCore-Stimmen", "OneCore voices");
            A("speech_sapi", "SAPI-Stimmen", "SAPI voices");
            A("speech_reader", "Screenreader", "Screen reader");
            A("speech_fallback", "OneCore ist nicht verfügbar, ich spreche mit {0}.", "OneCore is not available, speaking with {0}.");
            A("speech_noreader", "Kein Screenreader gefunden, ich spreche mit {0}.", "No screen reader found, speaking with {0}.");
            A("voice_auto", "automatisch", "automatic");
            A("unit_m", "Meter", "meters");
            A("meters", "{0} Meter", "{0} meters");
            A("cm", "{0} Zentimeter", "{0} centimeters");
            A("dir_right", "rechts", "right");
            A("dir_left", "links", "left");
            A("dir_up", "nach oben", "up");
            A("dir_down", "nach unten", "down");
            A("dir_higher", "{0} höher", "{0} higher");
            A("dir_lower", "{0} tiefer", "{0} lower");
            A("dir_here", "direkt hier", "right here");
            A("side_right", "rechts", "right");
            A("side_left", "links", "left");
            A("side_center", "vor dir", "in front of you");
            A("tonetest", "Tontest: Peilton zu einem Ziel rechts, dann zum Story-Ziel oben links, Ziel erreicht. Gegner-Echolot: tief und immer schneller, wenn der Gegner näher kommt, hoch, wenn er auf deiner Linie steht, leiser bei einem geschwächten Gegner, Rechteck bei einem bewaffneten. Gegner besiegt und Bereich frei. Schaden, Heilung, kritische Gesundheit. Partner getroffen, Partner k.o. Hinweis des Spiels. Weiter-Hand. Gegenstand erscheint, aufgehoben. Sprungstelle. Rand. Bildschirmrand. Minispiel.",
                "Tone test: beacon to a target on the right, then to the story goal up on the left, target reached. Enemy echo sounder: low and faster as the enemy comes closer, high when it is on your line, quieter for a weakened enemy, square for an armed one. Enemy defeated and area clear. Damage, healing, critical health. Partner hit, partner knocked out. Game hint. Go-on hand. Item appears, picked up. Jump place. Edge. Screen border. Minigame.");
            A("protocol_saved", "Protokoll gespeichert.", "Protocol saved.");
            A("selected", "Ausgewählt: {0}", "Selected: {0}");
            A("screen_empty", "Kein Text auf dem Bildschirm.", "No text on the screen.");
            A("locked", "gesperrt", "locked");
            A("key_named", "Taste {0}", "key {0}");
            A("btn_back", "Ansicht-Taste", "View button");
            A("btn_ls", "linker Stick drücken", "left stick press");
            A("btn_rs", "rechter Stick drücken", "right stick press");
            A("btn_ls_rs", "beide Sticks zusammen drücken", "both sticks pressed together");
            A("dpad_up", "Steuerkreuz hoch", "D-pad up");
            A("dpad_down", "Steuerkreuz runter", "D-pad down");
            A("dpad_left", "Steuerkreuz links", "D-pad left");
            A("dpad_right", "Steuerkreuz rechts", "D-pad right");
            A("bind_unknown", "Die Belegung des Spiels ist noch nicht bekannt.", "The game's button layout is not known yet.");
            A("bind_none", "Das Spiel benutzt keine dieser Zusatztasten.", "The game uses none of these extra buttons.");
            A("bind_used", "Das Spiel benutzt selbst: {0}.", "The game itself uses: {0}.");
            A("act_Attack0", "Angriff 1", "Attack 1");
            A("act_Attack1", "Angriff 2", "Attack 2");
            A("act_Block", "Blocken", "Block");
            A("act_Grab", "Greifen", "Grab");
            A("act_Run", "Rennen", "Run");
            A("act_Switch", "Figur wechseln", "Switch character");
            A("act_Menu_Confirm", "A", "A");
            A("layout_tail", "Doppelt in eine Richtung drücken lässt auch rennen.", "Pushing twice in one direction also runs.");

            // ---- menus and screens ----
            A("slider_edit", "Wert mit links und rechts ändern, {0} bestätigt.", "Change the value with left and right, {0} confirms.");
            A("bubble_next", "Weiter mit {0}.", "Continue with {0}.");
            A("game_over", "Game Over.", "Game over.");
            A("gameover_menu", "Weiter oder zurück zum Hauptmenü.", "Continue or back to the main menu.");
            A("pause", "Pause.", "Pause.");
            A("pause_switch", "Hier kannst du auch zu {0} wechseln.", "You can also switch to {0} here.");
            A("selector_open", "Figurenwahl: Stick nach links für Bud, nach rechts für Terence, dann bestätigen. Die andere Figur steuert der Computer, du kannst im Spiel wechseln.",
                "Character selection: stick left for Bud, right for Terence, then confirm. The computer plays the other one; you can switch during the game.");
            A("sel_bud", "Bud", "Bud");
            A("sel_terence", "Terence", "Terence");
            A("sel_none", "keine Figur gewählt", "no character chosen");
            A("sel_confirm", "Bestätigen mit {0}.", "Confirm with {0}.");
            A("arrow_right", "Weiter nach rechts.", "Go on to the right.");
            A("arrow_left", "Weiter nach links.", "Go on to the left.");
            A("arrow_up", "Weiter nach oben.", "Go on upwards.");
            A("arrow_down", "Weiter nach unten.", "Go on downwards.");
            A("arrow_target", "Das Spiel zeigt auf etwas: {0}.", "The game points at something: {0}.");
            A("hints_hidden", "Die Hinweise und Sprechblasen des Spiels sind ausgeblendet. Strg und H blendet sie wieder ein.", "The game's hints and speech bubbles are hidden. Control and H shows them again.");

            // ---- hints ----
            A("hint_press", "{0}: {1}", "{0}: {1}");
            A("hint_generic", "Aktion", "Action");
            A("hint_revive", "{0} aufhelfen, mehrmals", "Help {0} up, several times");
            A("hint_block", "Blocken", "Block");
            A("hint_special", "Spezialaktion möglich", "Special move possible");
            A("hint_pickup", "{0} aufheben", "Pick up {0}");
            A("hint_break", "{0} zerschlagen", "Smash {0}");
            A("hint_climb", "Hochklettern", "Climb up");
            A("hint_jump", "Hinüberspringen", "Jump across");
            A("hint_ladder", "Leiter benutzen", "Use the ladder");
            A("hint_talk", "Ansprechen", "Talk");
            A("talk", "Gespräch", "Conversation");
            A("hint_grab_enemy", "Gegner packen und werfen", "Grab the enemy and throw him");
            A("hint_drag", "{0} schieben, Taste halten und Stick drücken", "Push {0}, hold the button and use the stick");
            A("thing_table", "Tisch", "Table");
            A("thing_glass", "Fenster", "Window");
            A("thing_lamp", "Lampe", "Lamp");
            A("thing_door", "Tür", "Door");
            A("hint_use", "{0} benutzen", "Use {0}");
            A("hint_blocked", "Du wirst festgehalten: {0} und {1} abwechselnd drücken.", "You are being held: press {0} and {1} in turn.");
            A("hint_skip", "{0} halten spult die Zwischensequenz vor.", "Hold {0} to fast-forward the cutscene.");

            // ---- names ----
            A("item", "Gegenstand", "Item");
            A("food", "Essen", "Food");
            A("food_beans", "Bohnen", "Beans");
            A("food_beer", "Bier", "Beer");
            A("food_sausage", "Würstchen", "Sausage");
            A("food_banana", "Banane", "Banana");
            A("food_pizza", "Pizza", "Pizza");
            A("food_chicken", "Hähnchen", "Chicken");
            A("item_pan", "Pfanne", "Pan");
            A("item_bottle", "Flasche", "Bottle");
            A("item_chair", "Stuhl", "Chair");
            A("item_barrel", "Fass", "Barrel");
            A("item_stick", "Waffe", "Weapon");
            A("item_bigbox", "Große Kiste", "Big crate");
            A("item_box", "Kiste", "Crate");
            A("breakable", "Zerbrechlich", "Breakable");
            A("ladder", "Leiter", "Ladder");
            A("enemy", "Gegner", "Enemy");
            A("enemy_fat", "Dicker Gegner", "Fat enemy");
            A("enemy_muscled", "Muskelprotz", "Muscleman");
            A("boss", "Boss", "Boss");

            // ---- fight ----
            A("enemy_new", "{0}, {1}.", "{0}, {1}.");
            A("enemies_new", "{0} Gegner: {1}.", "{0} enemies: {1}.");
            A("n_left", "{0} links", "{0} left");
            A("n_right", "{0} rechts", "{0} right");
            A("n_center", "{0} vor dir", "{0} in front of you");
            A("boss_appears", "Boss, {0}.", "Boss, {0}.");
            A("boss_defeated", "Boss besiegt!", "Boss defeated!");
            A("area_clear", "Bereich frei.", "Area clear.");
            A("healed", "Gesundheit {0} Prozent.", "Health {0} percent.");
            A("switched", "Du spielst jetzt {0}.", "You now play {0}.");
            A("me_down", "Du bist k.o. {0} kann dir aufhelfen.", "You are knocked out. {0} can help you up.");
            A("friend_down", "{0} ist k.o., {1}. Geh hin und drück mehrmals {2}.", "{0} is knocked out, {1}. Go there and press {2} several times.");
            A("friend_up", "{0} ist wieder auf den Beinen.", "{0} is back on his feet.");
            A("item_appears", "{0}, {1}.", "{0}, {1}.");
            A("picked", "{0} in der Hand. Werfen mit {1}.", "{0} in hand. Throw with {1}.");
            A("status_none", "Gerade nicht im Spiel.", "Not in a level right now.");
            A("status_me", "{0}: Gesundheit {1} Prozent, Spezial {2} Prozent.", "{0}: health {1} percent, special {2} percent.");
            A("status_friend", "{0}: {1} Prozent, {2}.", "{0}: {1} percent, {2}.");
            A("status_friend_down", "Er ist k.o.", "He is knocked out.");
            A("status_holding", "In der Hand: {0}.", "Holding: {0}.");
            A("count_none", "Keine Gegner.", "No enemies.");
            A("count_horde", "Noch {0} Gegner in diesem Abschnitt, {1} im Bild.", "{0} enemies left in this section, {1} on screen.");
            A("count_visible", "{0} Gegner im Bild.", "{0} enemies on screen.");
            A("count_nearest", "Nächster: {0} {1}.", "Nearest: {0} {1}.");

            // ---- navigator ----
            A("no_targets", "Keine Ziele.", "No targets.");
            A("t_story", "Weiter in der Geschichte", "Story goes on");
            A("t_story_talk", "Weiter: Gespräch, mit dem die Geschichte weitergeht", "Go on: conversation that continues the story");
            A("t_story_use", "Weiter: {0} benutzen", "Go on: use {0}");
            A("t_minigame", "Minispiel {0}", "Minigame {0}");
            A("t_arrow", "Das Spiel zeigt hierhin", "The game points here");
            A("t_friend", "Partner {0}", "Partner {0}");
            A("t_friend_down", "{0} ist k.o.", "{0} is knocked out");
            A("t_use", "{0}", "{0}");
            A("t_jump", "Sprungstelle", "Jump place");
            A("t_climb", "Kletterstelle", "Climbing place");
            A("t_beam", "Balken zum Schwingen", "Beam to swing on");
            A("t_cross", "Über die Balken hinüber", "Across the beams");
            A("arrived_climb", "{0} erreicht, Terence klettert.", "{0} reached, Terence climbs.");
            A("cross_done", "Drüben angekommen.", "Made it across.");
            A("cross_noway", "Ich finde hier keinen Weg hinauf zu den Balken.", "I find no way up to the beams from here.");
            A("cross_to_beam", "Zum Balken.", "To the beam.");
            A("cross_to_climb", "Zur Kletterstelle {0}.", "To the climbing place {0}.");
            A("cross_swing_self", "Jetzt selbst schwingen: {0} halten und Stick nach rechts.", "Swing yourself now: hold {0} and push the stick right.");
            A("beam_n", "Balken {0} von {1}.", "Beam {0} of {1}.");
            A("swing_auto", "Der Mod schwingt dich hinüber, am letzten Balken springst du ab. Eigener Stick übernimmt.", "The mod swings you across and drops you at the last beam. Your own stick takes over.");
            A("swing_manual", "{0} gedrückt halten und Stick nach rechts halten: Terence schwingt und greift den nächsten Balken. Am letzten Balken Stick nach unten: abspringen.", "Hold {0} and hold the stick right: Terence swings and grabs the next beam. At the last beam push the stick down to drop.");
            A("beam_one", "Am Balken.", "On the beam.");
            A("beam_up", "Stick nach oben: hochklettern.", "Stick up: climb up.");
            A("beam_down", "Stick nach unten: loslassen.", "Stick down: let go.");
            A("beam_last", "Letzter Balken: Stick nach unten springt ab.", "Last beam: stick down drops off.");
            A("beam_last_auto", "Letzter Balken, gleich Absprung.", "Last beam, dropping soon.");
            A("beam_above", "Balken über dir: {0} greift ihn.", "Beam above you: {0} grabs it.");
            A("fell_cross", "Heruntergefallen. Ziel Über die Balken hinüber führt dich wieder hinauf.", "You fell. The target Across the beams leads you back up.");
            A("landed", "Gelandet.", "Landed.");
            A("bridge_done_terence", "Das Fass steht richtig. Jetzt kletterst du als Terence hinüber: Ziel Über die Balken hinüber und rechten Stick drücken, der Mod führt dich. Selbst: zum Fass, {0} klettert hinauf, oben {0} greift den Balken.", "The barrel is in place. Now you climb across as Terence: target Across the beams and press the right stick, the mod guides you. By yourself: go to the barrel, {0} climbs up, on top {0} grabs the beam.");
            A("m_swinghelp", "Schwinghilfe an Balken (Terence)", "Swing help on beams (Terence)");
            A("m_swinghelp_help", "Wenn Terence an einer Reihe von Balken hängt: automatisch schwingt der Mod wie die Spiel-Hilfe von Balken zu Balken und springt am letzten ab, dein Stick übernimmt jederzeit. Ansagen und Töne sagen nur, was zu tun ist.", "When Terence hangs on a row of beams: automatic swings from beam to beam like the game's helper and drops at the last one, your stick takes over any time. Announcements and tones only tell you what to do.");
            A("swing_off", "aus", "off");
            A("swing_tones", "Ansagen und Töne", "announcements and tones");
            A("swing_autoopt", "automatisch", "automatic");
            A("t_enemy", "Nächster {0}", "Nearest {0}");
            A("only_bud", "(nur Bud)", "(Bud only)");
            A("only_terence", "(nur Terence)", "(Terence only)");
            A("arr_use", "{0} drücken.", "Press {0}.");
            A("arr_story", "Es geht weiter.", "It goes on.");
            A("arr_minigame", "Hier beginnt das Minispiel, wenn beide da sind.", "The minigame starts here when both are here.");
            A("arr_arrow", "Hier zeigt das Spiel hin.", "This is where the game points.");
            A("arr_friend_down", "Jetzt mehrmals {0} drücken.", "Now press {0} several times.");
            A("arr_pickup", "Aufheben mit {0}.", "Pick up with {0}.");
            A("arr_jump", "Springen mit {0}.", "Jump with {0}.");
            A("arr_break", "Zuschlagen mit {0}.", "Hit with {0}.");
            A("arr_enemy", "Auf seiner Linie, zuschlagen!", "On his line, attack!");
            A("arrived", "{0} erreicht.", "{0} reached.");
            A("wrong_hero", "Das kann nur der andere. Wechsle mit {0}.", "Only the other one can do this. Switch with {0}.");
            A("story_done", "Geschafft, es geht weiter.", "Done, it goes on.");
            A("target_gone", "Das Ziel ist weg.", "The target is gone.");
            A("goal_fight", "Erst kämpfen. {0}", "Fight first. {0}");
            A("goal_none", "Gerade kein Ziel. Meist geht es nach rechts weiter.", "No goal right now. Usually it goes on to the right.");
            A("beacon_on", "Peilton an.", "Beacon on.");
            A("beacon_off", "Peilton aus.", "Beacon off.");
            A("beacon_next", "Ziel erledigt. Peilton jetzt zu {0}.", "Target done. Beacon now to {0}.");
            A("guide_on", "Geführte Navigation zu {0}.", "Guided navigation to {0}.");
            A("guide_off", "Geführte Navigation aus.", "Guided navigation off.");
            A("guide_last", "Gleich da, {0}.", "Almost there, {0}.");
            A("guide_partial", "Weiter komme ich nicht, {0}.", "I cannot get further, {0}.");
            A("guide_jump", "Sprungstelle: an die Kante laufen und {0} drücken.", "Jump place: walk to the edge and press {0}.");
            A("walk_on", "Hinführen zu {0}.", "Guiding to {0}.");
            A("walk_off", "Hinführen beendet.", "Guiding stopped.");
            A("walk_user", "Hinführen beendet, du steuerst.", "Guiding stopped, you are steering.");
            A("walk_enemy_no", "Erst die Gegner.", "Enemies first.");
            A("walk_enemy_stop", "Gegner in der Nähe, Hinführen angehalten.", "Enemies nearby, guiding stopped.");
            A("walk_noway", "Ich finde keinen Weg dorthin.", "I cannot find a way there.");
            A("walk_partial", "Näher komme ich nicht heran. Das Ziel liegt {0}.", "I cannot get closer. The target is {0}.");
            A("walk_stuck", "Ich komme hier nicht weiter.", "I am stuck here.");
            A("walk_stuck_dir", "Ich komme hier nicht weiter. Das Ziel liegt {0}.", "I am stuck here. The target is {0}.");
            A("near_hint", "Wenn du davor stehst und dich hindrehst: {0}", "When you stand in front of it, facing it: {0}");
            A("border_enemies", "Bildschirmrand: Hier geht es erst weiter, wenn alle Gegner besiegt sind.", "Screen border: you can only go on when all enemies are defeated.");
            A("border_wait", "Bildschirmrand: Hier geht es gerade nicht weiter.", "Screen border: you cannot go on here right now.");
            A("edge", "Rand, {0} geht es nicht weiter.", "Edge, you cannot go further {0}.");

            // ---- minigames ----
            A("mg_generic", "Minispiel", "Minigame");
            A("mg_start", "{0}.", "{0}.");
            A("mg_end", "Minispiel vorbei.", "Minigame over.");
            A("mg_slapsburst", "Ohrfeigen-Salve", "Slap burst");
            A("mg_Minigame_PUNGIBALL", "Boxautomat", "Punching ball");
            A("mg_Minigame_FLYING_CONTAINER", "Kampf auf dem Container", "Fight on the container");
            A("mg_Minigame_Duel", "Duell", "Duel");
            A("mg_MGBeerSausages", "Bier und Würstchen", "Beer and sausages");
            A("mg_Minigame_BUMPERCARS", "Autoscooter", "Bumper cars");
            A("mg_Minigame_TRAINROOF", "Zugdach", "Train roof");
            A("mg_Minigame_TRAINCHASE", "Verfolgung am Zug", "Train chase");
            A("mg_Minigame_PLANECHASE", "Verfolgung am Flugzeug", "Plane chase");
            A("mg_Minigame_ThrowBattle", "Wurfschlacht", "Throwing battle");
            A("mg_Minigame_Doors", "Türen", "Doors");
            A("mg_Minigame_WESTERNBRIDGE", "Brücke", "Bridge");
            A("mg_MG_DK", "Fässer-Kletterei", "Barrel climb");
            A("mg_MG_Guns", "Schießstand", "Shooting gallery");
            A("mg_MG_TUTORIAL", "Übung", "Tutorial");
            A("mg_MG_TUTORIAL2", "Übung", "Tutorial");
            A("mg_MG_AIRPORT_SCROLL", "Flughafen-Verfolgung", "Airport chase");
            A("mg_MG_AIRPORT_BOSS", "Bosskampf am Flughafen", "Airport boss fight");
            A("mg_Minigame_LVL_ISLEBOSS", "Bosskampf auf der Insel", "Island boss fight");
            A("mg_Minigame_LVL_LUNAPARKBOSS", "Bosskampf im Vergnügungspark", "Amusement park boss fight");
            A("mg_Minigame_LVL_TRAINBOSS", "Bosskampf am Zug", "Train boss fight");
            A("mg_LVL_SUPERMARKET_BOSS_TANGO", "Bosskampf im Supermarkt", "Supermarket boss fight");
            A("mg_LVL_PLANE_BOSS_ROBOTTINO", "Bosskampf gegen den Roboter", "Robot boss fight");
            A("mg_LVL_PLANE_BOSS_ROBOTTINO_2", "Bosskampf gegen den Roboter", "Robot boss fight");
            A("mg_DialogueMinigame", "Gespräch", "Conversation");
            A("mgh_mash", "So schnell wie möglich abwechselnd {0} und {1} drücken.", "Press {0} and {1} in turn as fast as you can.");
            A("mgh_Minigame_Duel", "Das Fadenkreuz wandert von selbst von Ziel zu Ziel, die Zeit läuft langsamer. Läuft es auf einen Gegner zu, ticken Töne schneller und höher. Beim hellen Dauerton {0} drücken. Die Kugeln sind begrenzt, ein Fehlschuss kostet eine.", "The cross hair wanders from target to target by itself, time runs slower. When it moves towards an enemy, ticks get faster and higher. Press {0} at the bright steady tone. Bullets are limited, a miss costs one.");
            A("duel_aim", "Zielen! {0} Gegner, {1} Kugeln.", "Aim! {0} enemies, {1} bullets.");
            A("duel_fake", "Manche Ziele sind keine Gegner, dort bleibt es still.", "Some targets are not enemies, it stays silent there.");
            A("duel_hit", "Treffer! Noch {0} Kugeln.", "Hit! {0} bullets left.");
            A("duel_miss", "Daneben. Noch {0} Kugeln.", "Missed. {0} bullets left.");
            A("duel_time", "Noch 5 Sekunden.", "5 seconds left.");
            A("duel_won", "Duell gewonnen!", "Duel won!");
            A("duel_lost", "Duell verloren. Es geht gleich noch einmal los.", "Duel lost. It starts again in a moment.");
            A("mgh_MGBeerSausages", "Der Mod sagt jedes Zeichen an, ein hoher Ton heißt: jetzt drücken.", "The mod names each symbol, a high tone means: press now.");
            A("mgh_Minigame_WESTERNBRIDGE", "Die Brücke ist eingestürzt. Bud schiebt das Fass nach rechts an die Bruchstelle, dann klettert Terence hinüber. Am Fass {3} halten und mit dem Stick schieben, ein Ton zeigt die Richtung zur richtigen Stelle.", "The bridge collapsed. Bud pushes the barrel to the right to the gap, then Terence climbs across. Hold {3} at the barrel and push with the stick; a tone shows the direction to the right place.");
            A("bridge_barrel", "Das Fass ist {0}.", "The barrel is {0}.");
            A("bridge_goal", "Ziel für das Fass: {0}.", "Goal for the barrel: {0}.");
            A("bridge_switch", "Nur Bud kann es schieben, wechsle mit {0}.", "Only Bud can push it, switch with {0}.");
            A("bridge_drag", "Du schiebst das Fass. Ziel {0}. Taste gedrückt halten.", "You are pushing the barrel. Goal {0}. Keep holding the button.");
            A("bridge_done", "Das Fass steht richtig. Terence klettert jetzt hinüber.", "The barrel is in place. Terence climbs across now.");
            A("mgh_unknown", "Die Tasten, die das Spiel zeigt, sage ich an.", "I will name the buttons the game shows.");
            A("mgh_LVL_SUPERMARKET_BOSS_TANGO", "Tango bezahlt seine Leute: Sie stehen immer wieder auf und werden stärker, bis sein Geld weg ist. Kämpfe wie sonst, das Echolot zeigt nur die, die gerade kämpfen. Geh nicht zu den Wachen ganz rechts, sie schlagen zu, sobald du nah kommst.", "Tango pays his men: they get up again and again and grow stronger until his money is gone. Fight as usual, the echo sounder shows only those who are fighting. Stay away from the guards on the far right, they hit you as soon as you come close.");
            A("mgh_Minigame_Doors", "Die Gegner kommen nacheinander aus den Türen. Besiege alle.", "The enemies come out of the doors one after another. Defeat them all.");
            A("mgh_Minigame_FLYING_CONTAINER", "Von rechts springen nacheinander 25 Gegner herüber. Besiege alle.", "25 enemies jump over from the right one after another. Defeat them all.");
            A("mgh_MG_AIRPORT_SCROLL", "Das Bild läuft von selbst nach rechts. Geh mit und besiege die Gegner, die dir entgegenkommen.", "The picture moves to the right by itself. Keep up and defeat the enemies coming towards you.");
            A("mgh_MG_AIRPORT_BOSS", "Motorräder fahren hin und her und werfen dich um. Schnelle Ticks heißen: Ein Motorrad kommt auf deiner Linie, hoch nach oben ausweichen, tief nach unten. Bleibt eins stehen, sage ich es: Geh neben das Motorrad und schlag drauf, bis es kaputt ist. Danach kämpft der Boss zu Fuß.", "Motorcycles ride back and forth and knock you over. Fast ticks mean: a motorcycle comes on your line, high dodge up, low dodge down. When one stops I say so: go beside the motorcycle and hit it until it breaks. After that the boss fights on foot.");
            A("bike_stands", "Motorrad steht, {0}.", "Motorcycle stands, {0}.");
            A("bike_boss_stands", "Motorrad vom Boss steht, {0}.", "The boss's motorcycle stands, {0}.");
            A("bike_where", "Motorrad {0}.", "Motorcycle {0}.");
            A("bike_boss_where", "Motorrad vom Boss {0}, {1} Prozent.", "The boss's motorcycle {0}, {1} percent.");
            A("bike_boss_hp", "Motorrad vom Boss: {0} Prozent.", "The boss's motorcycle: {0} percent.");
            A("bike_gone", "Motorrad kaputt.", "Motorcycle destroyed.");
            A("bike_boss_gone", "Motorrad vom Boss kaputt! Jetzt kämpft er zu Fuß.", "The boss's motorcycle is destroyed! Now he fights on foot.");
            A("ladder_up", "Leiter hinauf.", "Up the ladder.");
            A("ladder_down", "Leiter hinunter.", "Down the ladder.");
            A("ladder_hint_up", "Leiter: {0} drücken, dann Stick nach oben halten.", "Ladder: press {0}, then hold the stick up.");
            A("ladder_hint_down", "Leiter: {0} drücken, dann Stick nach unten halten.", "Ladder: press {0}, then hold the stick down.");
            A("ladder_on", "Auf der Leiter. Stick nach oben klettert hinauf, nach unten hinunter.", "On the ladder. Stick up climbs up, down climbs down.");
            A("t_lift", "Lastenaufzug", "Freight lift");
            A("t_lift_switch", "Schalter vom Lastenaufzug, oben auf dem Gerüst", "Switch of the freight lift, up on the scaffolding");
            A("arr_lift", "Bleib auf dem Aufzug stehen, Terence klettert auf das Gerüst und drückt den Schalter.", "Stay on the lift, Terence climbs the scaffolding and presses the switch.");
            A("arr_lift_switch", "Unter dem Gerüst {0} drücken, dann den Stick nach oben. Oben nach rechts zum Schalter und noch einmal {0}, sobald Bud auf dem Aufzug steht.", "Press {0} below the scaffolding, then the stick up. On top go right to the switch and press {0} again when Bud stands on the lift.");
            A("lift_wait", "Am Schalter. Bud ist noch nicht auf dem Aufzug, ich rufe ihn mit dem Schalter.", "At the switch. Bud is not on the lift yet, I call him with the switch.");
            A("way_smash", "{0} versperrt den Weg, ich schlage zu.", "{0} blocks the way, I smash it.");
            A("way_blocked", "Weg versperrt: {0}, {1}. Zerschlagen mit {2}.", "Way blocked: {0}, {1}. Smash it with {2}.");
            A("thing_forklift", "Gabelstapler", "Forklift");
            A("thing_switch", "Schalter", "Switch");
            A("thing_switch_lift", "Schalter für den Aufzug", "Elevator switch");
            A("mgh_Minigame_PUNGIBALL", "Stell dich an den Boxautomaten. Ein Ton steigt und fällt mit der Kraftanzeige. Wird er ganz hell, sofort {3} drücken. Daneben ist nicht schlimm, nach einer Sekunde geht es weiter.", "Stand at the punching ball. A tone rises and falls with the power bar. When it turns very bright, press {3} at once. A miss does not matter, it goes on after a second.");
            A("pz_key", "{0}: Der Mod löst es für dich.", "{0}: the mod solves it for you.");
            A("pz_gate", "Rätsel lösen lassen: Tor am Hafen", "Let the mod solve the puzzle: harbour gate");
            A("pz_storage", "Rätsel lösen lassen: Lagertor", "Let the mod solve the puzzle: warehouse shutter");
            A("pz_room", "Rätselraum überspringen", "Skip the puzzle room");
            A("pzh_gate", "Rätsel: Das Tor ist zu. Mit dem Gabelstapler müsste Terence hinübergehoben werden und den Schalter dahinter drücken.", "Puzzle: the gate is closed. Terence would have to be lifted over with the forklift and press the switch behind it.");
            A("pzh_storage", "Rätsel: Das Lagertor hat zwei Schalter, die beide innerhalb von drei Sekunden gedrückt werden müssen.", "Puzzle: the warehouse shutter has two switches, both must be pressed within three seconds.");
            A("pzh_room", "Rätsel: ein Lagerraum mit Fließbändern, Kisten und Kran, den man ohne Sicht kaum schaffen kann.", "Puzzle: a warehouse room with conveyor belts, crates and a crane that can hardly be solved without seeing it.");
            A("pz_gate_done", "Das Tor geht auf.", "The gate opens.");
            A("pz_storage_done", "Beide Schalter gedrückt, das Lagertor geht auf.", "Both switches pressed, the shutter opens.");
            A("pz_room_done", "Raum übersprungen, es geht am nächsten Speicherpunkt weiter.", "Room skipped, the game goes on at the next checkpoint.");
            A("robot_where", "Der Roboter ist {0}, {1} Prozent.", "The robot is {0}, {1} percent.");
            A("isle_second", "Die kleinen Pfosten sind weg. Jetzt die großen: Ihr müsst sie zu zweit fast gleichzeitig treffen. Schlag immer weiter auf einen, dein Partner nimmt den anderen.", "The small posts are gone. Now the big ones: the two of you must hit them almost at the same time. Keep hitting one, your partner takes the other.");
            A("isle_ground", "Die Brücke bricht! Der Boss ist unten, {0}. Schlag zu!", "The bridge breaks! The boss is down, {0}. Hit him!");
            A("park_where", "Der Boss ist {0}, {1} Prozent.", "The boss is {0}, {1} percent.");
            A("park_hp", "Boss: {0} Prozent.", "Boss: {0} percent.");
            A("park_down", "Der Boss liegt am Boden, {0}. Lauf hin und schlag zu!", "The boss is down, {0}. Run there and hit him!");
            A("park_charge", "Der Boss stürmt los.", "The boss charges.");
            A("park_charge_dodge", "Der Boss stürmt auf dich zu, weich {0} aus!", "The boss charges at you, dodge {0}!");
            A("park_loaded", "Rakete auf der Schiene, {0}.", "Rocket on the rail, {0}.");
            A("park_loaded_bud", "Rakete auf der Schiene, {0}. Dort {1} drücken.", "Rocket on the rail, {0}. Press {1} there.");
            A("park_rocket", "Rakete liegt {0}.", "Rocket lies {0}.");
            A("park_rail", "Schiene {0}.", "Rail {0}.");
            A("robot_hp", "Roboter: {0} Prozent.", "Robot: {0} percent.");
            A("item_beancan", "Bohnendose", "Bean can");
            A("hook_warn", "Kranhaken über dir, lauf zur Seite!", "Crane hook above you, run aside!");
            A("fight_left", "Noch {0} Gegner.", "Enemies left: {0}.");
            A("tango_money", "Tango hat noch {0} Prozent von seinem Geld.", "Tango has {0} percent of his money left.");
            A("tango_broke", "Tango hat kein Geld mehr!", "Tango is out of money!");
            A("mgh_LVL_PLANE_BOSS_ROBOTTINO_2", "Der große Roboter kommt jetzt auf dich zu. Heb die Bohnendosen auf, die er verschießt, mit {3}, und wirf sie mit {1}, sie treffen ihn von selbst. Er schießt, sobald du auf seiner Linie stehst: Ticken heißt, eine Dose fliegt auf dich zu, hoch nach oben ausweichen, tief nach unten. Dosen, die niemanden treffen, bleiben liegen.", "The big robot comes at you now. Pick up the bean cans he shoots with {3} and throw them with {1}, they hit him by themselves. He shoots as soon as you stand on his line: ticks mean a can flies at you, high dodge up, low dodge down. Cans that hit nobody stay on the floor.");
            A("mgh_DialogueMinigame", "", "");

            // ---- the computer takes over, minigame helps (0.2.0) ----
            A("key_rs_press", "Rechten Stick drücken", "Press the right stick");
            A("key_ctrl_f8", "Strg F8", "Control F8");
            A("auto_hint", "{0}: Der Computer übernimmt für dich.", "{0}: the computer takes over for you.");
            A("auto_running", "Der Computer spielt gerade für dich. {0}: Du steuerst wieder.", "The computer is playing for you. {0}: you are in control again.");
            A("auto_on", "Der Computer übernimmt.", "The computer takes over.");
            A("auto_off", "Du steuerst wieder.", "You are in control again.");
            A("auto_you", "Du steuerst wieder.", "You are in control again.");
            A("auto_never", "nie", "never");
            A("auto_key", "auf Tastendruck", "on key press");
            A("auto_always", "immer", "always");
            A("mgh_Minigame_TRAINROOF", "Kämpfe wie sonst. Kommt ein Hindernis auf das Zugdach zu, läuft die Zeit langsamer: dann sofort {2} zum Ducken.", "Fight as usual. When an obstacle comes towards the train roof, time slows down: press {2} at once to duck.");
            A("mgh_Minigame_TRAINCHASE", "Du reitest neben dem Zug her. Stick nach rechts holt auf, Stick nach oben und unten weicht den Fässern aus, {0} springt. Ticken heißt: Fass auf deiner Linie, hoch nach oben ausweichen, tief nach unten. Heller Doppelton: jetzt springen.", "You ride beside the train. Stick right catches up, stick up and down dodges the barrels, {0} jumps. Ticking means a barrel on your line: high dodge up, low dodge down. Bright double tone: jump now.");
            A("mgh_Minigame_PLANECHASE", "Du fährst Motorrad und holst das Flugzeug ein, du hast eine Minute. Stick nach rechts gibt Gas, nach oben und unten weichst du aus. Ticken heißt: Hindernis auf deiner Linie, hoch nach oben ausweichen, tief nach unten.", "You ride a motorcycle and catch up with the plane, you have one minute. Stick right accelerates, up and down dodges. Ticking means an obstacle on your line: high dodge up, low dodge down.");
            A("mgh_Minigame_LVL_TRAINBOSS", "Zwei Abschnitte im Wechsel: Dynamit aufheben und auf den Boss werfen, danach hinter den Kisten das Maschinengewehr treffen.", "Two parts in turn: pick up dynamite and throw it at the boss, then hit the machine gun from behind the crates.");
            A("mgh_Minigame_ThrowBattle", "Obst aufheben mit {3}, mit {3} werfen, möglichst auf der Linie eines Gegners. Ein Rechteck-Ton warnt, wenn dich ein Wurf treffen würde: hoch heißt nach oben ausweichen, tief nach unten.", "Pick up fruit with {3}, throw with {3}, best on the line of an enemy. A square tone warns when a throw would hit you: high means dodge up, low means dodge down.");
            A("mgh_Minigame_BUMPERCARS", "Drück dich an den Wagen vorbei und schlag auf die Autoscooter, bis alle kaputt sind.", "Get past the cars and hit the bumper cars until all are wrecked.");
            A("mgh_Minigame_LVL_ISLEBOSS", "Der Boss läuft oben über eine Brücke und wirft Kokosnüsse. Schlag die Pfosten der Brücke kaputt, dann fällt er herunter und du kannst ihn besiegen.", "The boss walks on a bridge above and throws coconuts. Smash the posts of the bridge, then he falls down and you can defeat him.");
            A("mgh_Minigame_LVL_LUNAPARKBOSS", "Kämpfe gegen die Helfer. Den Boss triffst du mit der Rakete: Terence holt sie und legt sie auf die Schiene, Bud stößt sie an. Getroffen liegt der Boss kurz am Boden, dann schlag zu.", "Fight the helpers. You hit the boss with the rocket: Terence fetches it and puts it on the rail, Bud launches it. After a hit the boss lies on the floor for a moment, hit him then.");
            A("mgh_LVL_PLANE_BOSS_ROBOTTINO", "Oben sitzt ein Schütze, unten schießt ein Roboter mit Bohnendosen. Heb die Dosen mit {3} auf und wirf sie mit {1}, sie treffen den Schützen von selbst. Der Roboter schießt, sobald du auf seiner Linie stehst: Ticken heißt, eine Dose fliegt auf dich zu, hoch nach oben ausweichen, tief nach unten. Dosen, die niemanden treffen, bleiben liegen.", "A gunman sits above, a robot below shoots bean cans. Pick up the cans with {3} and throw them with {1}, they hit the gunman by themselves. The robot shoots as soon as you stand on his line: ticks mean a can flies at you, high dodge up, low dodge down. Cans that hit nobody stay on the floor.");
            A("tb_tnt", "Dynamit: aufheben mit {0}, werfen mit {1}.", "Dynamite: pick up with {0}, throw with {1}.");
            A("tb_gun", "Maschinengewehr! Hinter die Kisten, dann {0} zum Zielen. Beim hellen Dauerton noch einmal {0}: Schuss.", "Machine gun! Get behind the crates, then {0} to aim. At the bright steady tone press {0} again to shoot.");
            A("cabin", "Terence muss das Karussell anhalten: an der Kabine hochklettern, über das Dach nach rechts und hinten hinein, unten den Schalter drücken.", "Terence has to stop the carousel: climb up at the cabin, over the roof to the right and the back, down inside and press the switch.");
            A("cabin_auto", "Terence muss das Karussell anhalten: an der Kabine hochklettern, über das Dach nach rechts und hinten hinein, unten den Schalter drücken. Rechten Stick drücken: Der Computer übernimmt.", "Terence has to stop the carousel: climb up at the cabin, over the roof to the right and the back, down inside and press the switch. Press the right stick: the computer takes over.");
            A("locked_out", "Du warst ausgesperrt und stehst jetzt neben {0}.", "You were locked out and now stand next to {0}.");
            A("partner_fetched", "{0} ist jetzt bei dir.", "{0} is with you now.");
            A("mg_goto", "Es beginnt, wenn ihr beide am Startplatz steht. {0}: Ich bringe dich hin.", "It begins when you both stand at the starting place. {0}: I take you there.");
            A("mgh_bridge_terence", "Die Brücke ist eingestürzt.", "The bridge collapsed.");
            A("bridge_partner", "Bud schiebt das Fass gerade selbst nach rechts an die Bruchstelle, du musst nur warten. Selbst schieben: mit {0} zu Bud wechseln.", "Bud is pushing the barrel to the gap by himself, you only have to wait. To push it yourself switch to Bud with {0}.");
            A("bridge_drag_partner", "Bud schiebt das Fass.", "Bud is pushing the barrel.");
            A("cross_loop", "Ich komme vom Fass nicht an den Balken. Stell dich etwas weiter oben ans Fass und versuch es noch einmal, oder drück oben auf dem Fass selbst {0}.", "I cannot get from the barrel to the beam. Stand a little further up at the barrel and try again, or press {0} yourself on top of the barrel.");
            A("chase_percent", "{0} Prozent.", "{0} percent.");
            A("chase_time", "Noch {0} Sekunden.", "{0} seconds left.");
            A("chase_near", "Du bist am Zug, weiter nach rechts!", "You reached the train, keep going right!");
            A("stealth_auto", "Schleichstelle, der Computer schleicht für dich.", "Sneaking part, the computer sneaks for you.");
            A("stealth_start", "Schleichen: Hohe Ticks heißen, der Weg ist frei, geh zum nächsten Versteck auf der Seite des Tons. Tiefe Töne heißen warten, stehen bleiben.", "Sneaking: high ticks mean the way is free, go to the next hiding place on the side of the tone. Low tones mean wait and stand still.");

            // ---- car levels ----
            A("race_name", "Buggy-Rennen, zwei Runden, du musst unter die ersten drei", "Dune buggy race, two laps, you must finish in the top three");
            A("race_help", "Gas mit {0}, lenken mit {1}.", "Accelerate with {0}, steer with {1}.");
            A("race_tones", "Hörst du rechts einen Ton, lenke nach rechts, links nach links. Bei Stille fährst du richtig.", "A tone on the right means steer right, on the left steer left. Silence means you are on course.");
            A("race_autosteer", "Der Mod lenkt, du gibst nur Gas.", "The mod steers, you only give gas.");
            A("race_gas_def", "RT", "RT");
            A("race_stick", "dem linken Stick", "the left stick");
            A("race_keys", "den Pfeiltasten links und rechts", "the left and right arrow keys");
            A("hw_keys", "den Pfeiltasten hoch und runter", "the up and down arrow keys");
            A("race_go", "Los!", "Go!");
            A("race_gas", "Gas geben mit {0}.", "Accelerate with {0}.");
            A("race_place", "Platz {0} von {1}.", "Place {0} of {1}.");
            A("race_placeshort", "Platz {0}.", "Place {0}.");
            A("race_lap", "Runde {0} von {1}.", "Lap {0} of {1}.");
            A("race_lapn", "Runde {0}.", "Lap {0}.");
            A("race_lastlap", "Letzte Runde.", "Last lap.");
            A("race_curve", "Gleich {0}.", "Bend {0}.");
            A("race_curve_sharp", "Gleich scharf {0}.", "Sharp bend {0}.");
            A("race_stuck", "Festgefahren, ich setze dich zurück auf die Strecke.", "Stuck, I put you back on the track.");
            A("race_finish", "Im Ziel, Platz {0}.", "Finished, place {0}.");
            A("race_won", "Geschafft!", "You made it!");
            A("race_lost", "Das reicht nicht, es geht noch einmal von vorn los.", "Not enough, it starts again.");
            A("hw_name", "Verfolgung auf der Autobahn", "Chase on the highway");
            A("hw_help", "Hole den Lastwagen ein. Gas mit {0}, Spur wechseln mit {1} nach oben und unten. {2} halten und loslassen schiebt Autos weg, {3} ist Turbo.", "Catch the truck. Accelerate with {0}, change lanes with {1} up and down. Holding and releasing {2} pushes cars away, {3} is turbo.");
            A("hw_tones", "Hohe Töne: Spur nach oben wechseln, tiefe Töne: nach unten. Je schneller, desto näher das Hindernis.", "High tones: change lane upwards, low tones: downwards. The faster, the closer the obstacle.");
            A("hw_ahead", "{0} Meter vor dir", "{0} meters ahead");
            A("hw_behind", "{0} Meter hinter dir", "{0} meters behind you");
            A("hw_truck", "Lastwagen {0}.", "Truck {0}.");
            A("hw_far", "Der Abstand wird zu groß!", "The gap is getting too big!");
            A("hw_wait", "Das Spiel wartet auf dich: Gas geben mit {0}.", "The game is waiting for you: accelerate with {0}.");
            A("hw_phase2", "Lastwagen eingeholt! Bleib dran, höchstens 100 Meter Abstand.", "You reached the truck! Stay close, at most 100 meters away.");
            A("hw_won", "Geschafft!", "You made it!");

            // ---- controls ----
            A("controls_intro", "So steuerst du:", "These are the controls:");
            A("controls_move", "Laufen mit {0}.", "Walk with {0}.");
            A("controls_stick", "dem linken Stick", "the left stick");
            A("controls_arrows", "den Bewegungstasten", "the movement keys");
            A("controls_mod_pad", "Hilfen des Mods: rechter Stick hoch und runter wählt ein Ziel, rechten Stick drücken lässt dich hinlaufen, im Minispiel übernimmt damit der Computer. Rechter Stick links sagt das Ziel, rechts die Gesundheit. {0} öffnet das Mod-Menü.", "Helps of the mod: right stick up and down chooses a target, pressing the right stick walks you there, in a minigame it lets the computer take over. Right stick left says the goal, right your health. {0} opens the mod menu.");
            A("controls_mod_keys", "Hilfen des Mods: Umschalt F8 wählt ein Ziel, Strg F8 lässt dich hinlaufen, im Minispiel übernimmt damit der Computer. F3 sagt das Ziel, F5 die Gesundheit, F11 öffnet das Mod-Menü.", "Helps of the mod: Shift F8 chooses a target, Control F8 walks you there, in a minigame it lets the computer take over. F3 says the goal, F5 your health, F11 opens the mod menu.");
            A("controls_go", "Eine beliebige Taste startet das Spiel, F9 oder rechter Stick wiederholt.", "Any key starts the game, F9 or pressing the right stick repeats.");
            A("controls_first", "beim ersten Mal", "the first time");
            A("controls_always", "bei jedem Spielstart", "at every start");
            A("m_controls", "Steuerung zu Beginn ansagen", "Announce the controls at the beginning");
            A("m_controls_help", "Wenn du zum ersten Mal eine Figur steuern kannst, hält das Spiel an und der Mod nennt alle Tasten so, wie sie im Spiel belegt sind. Eine beliebige Taste geht weiter.", "When you can control a character for the first time, the game stops and the mod names all buttons as they are assigned in the game. Any key continues.");
            A("m_saycontrols", "Steuerung ansagen", "Say the controls");
            A("m_saycontrols_help", "Nennt jetzt alle Tasten. Im Spiel auch mit F4.", "Names all buttons now. In the game also with F4.");

            // ---- reliefs and minigames in the mod menu ----
            A("m_sub_mini", "Minispiele und Rennen", "Minigames and races");
            A("m_sub_relief", "Erleichterungen", "Reliefs");
            A("m_halfdamage", "Halber Schaden", "Half damage");
            A("m_halfdamage_help", "Deine Figur verliert nur die Hälfte. Alle Erleichterungen lassen sich frei kombinieren.", "Your character loses only half. All reliefs can be combined freely.");
            A("m_keepalive", "Gesundheit fällt nie auf null", "Health never drops to zero");
            A("m_keepalive_help", "Du wirst getroffen und verlierst Gesundheit, gehst aber nie k.o.", "You are hit and lose health but are never knocked out.");
            A("m_invulnerable", "Unverwundbar", "Invulnerable");
            A("m_invulnerable_help", "Deine Figur verliert keine Gesundheit. Gegner bleiben besiegbar.", "Your character loses no health. Enemies can still be defeated.");
            A("m_autosteer", "Automatisch lenken in den Auto-Levels", "Steer automatically in the car levels");
            A("m_autosteer_help", "Im Buggy-Rennen und bei der Verfolgung auf der Autobahn lenkt der Mod, du gibst selbst Gas.", "In the buggy race and the highway chase the mod steers, you accelerate yourself.");
            A("m_autopilot", "Computer übernimmt", "Computer takes over");
            A("m_autopilot_help", "Minispiele, Rennen und Schleichstellen kann der Computer für dich spielen. Auf Tastendruck: im Minispiel rechten Stick drücken oder Strg F8, nochmal gibt dir die Steuerung zurück. Immer: er übernimmt jedes Mal von selbst.", "The computer can play minigames, races and sneaking parts for you. On key press: press the right stick or Control F8 in the minigame, once more gives you back control. Always: it takes over every time by itself.");
            A("m_racetones", "Lenktöne und Kurvenansagen", "Steering tones and curve announcements");
            A("m_racetones_help", "Im Rennen kommt der Ton von der Seite, zu der du lenken musst, bei Stille stimmt die Richtung. Auf der Autobahn heißt hoch: Spur nach oben, tief: Spur nach unten.", "In the race the tone comes from the side you must steer to, silence means the direction is right. On the highway high means change lane up, low means down.");
            A("m_hittone", "Dritter Ton: jetzt treffbar", "Third tone: can be hit now");
            A("m_hittone_help", "Steht der Gegner auf deiner Linie, in Reichweite und du schaust zu ihm, wird das Echolot ganz hell und kurz: jetzt zuschlagen. Die Reichweite lernt der Mod aus deinen Treffern.", "When the enemy is on your line, within reach and you face him, the echo sounder becomes very bright and short: attack now. The mod learns the reach from your hits.");

            // ---- mod menu ----
            A("menu_first", "SNBAccess Mod-Menü, erster Start. Wähle die Hilfen und speichere, dann geht es ins Spiel. Pfeiltasten oder Steuerkreuz wählen, links und rechts ändern, Eingabe oder A schaltet, F1 oder Y erklärt, F11 oder Start speichert.",
                "SNBAccess mod menu, first start. Choose the helps and save, then the game begins. Arrow keys or D-pad choose, left and right change, Enter or A toggles, F1 or Y explains, F11 or Start saves.");
            A("menu_updated", "SNBAccess wurde aktualisiert, es gibt neue Einstellungen. Mod-Menü.", "SNBAccess was updated, there are new settings. Mod menu.");
            A("menu_open", "Mod-Menü.", "Mod menu.");
            A("menu_saved", "Gespeichert.", "Saved.");
            A("menu_discarded", "Verworfen.", "Discarded.");
            A("url_opened", "Öffne {0} im Browser. Mit Alt und Tab kommst du zurück ins Spiel.", "Opening {0} in the browser. Alt and Tab brings you back to the game.");
            A("url_failed", "Der Browser ließ sich nicht öffnen. Adresse: {0}", "The browser could not be opened. Address: {0}");
            A("view_main", "Hauptebene", "Main level");
            A("view_keys", "Pfeile/Steuerkreuz wählen · links/rechts ändern · Eingabe/A schalten · F1/Y erklären · Rücktaste/B zurück · F11/Start speichern · Strg stoppt die Sprache",
                "Arrows/D-pad choose · left/right change · Enter/A toggle · F1/Y explain · Backspace/B back · F11/Start save · Ctrl stops speech");
            A("m_back", "Zurück", "Back");
            A("m_back_help", "Zurück zur Hauptebene.", "Back to the main level.");
            A("m_sub_speech", "Sprache und Stimme", "Language and voice");
            A("m_sub_texts", "Vorlesen", "Reading");
            A("m_sub_fight", "Gegner und Kampf", "Enemies and fighting");
            A("m_sub_nav", "Navigation und Hinführen", "Navigation and guiding");
            A("m_sub_sound", "Töne und Lautstärke", "Sounds and volume");
            A("m_sub_more", "Erweitert", "Advanced");
            A("m_donation", "Donation", "Donation");
            A("m_donation_help", "Öffnet die Spendenseite buymeacoffee.com/blindretrogamer im Browser.", "Opens the donation page buymeacoffee.com/blindretrogamer in the browser.");
            A("m_grybyx", "Accessibility Mods by Grybyx", "Accessibility Mods by Grybyx");
            A("m_grybyx_help", "Öffnet github.com/grybyx mit weiteren Zugänglichkeits-Mods im Browser.", "Opens github.com/grybyx with more accessibility mods in the browser.");
            A("m_save", "Speichern und schließen", "Save and close");
            A("m_save_help", "Speichert alle Einstellungen und kehrt ins Spiel zurück.", "Saves all settings and returns to the game.");
            A("m_discard", "Verwerfen", "Discard");
            A("m_discard_help", "Stellt alle Werte wie beim Öffnen wieder her und kehrt ins Spiel zurück.", "Restores all values as they were when the menu opened and returns to the game.");

            A("m_modlang", "Sprache des Mods", "Language of the mod");
            A("m_modlang_help", "Automatisch spricht der Mod Deutsch, wenn das Spiel auf Deutsch läuft, sonst Englisch.", "Automatic: the mod speaks German when the game is in German, otherwise English.");
            A("m_speech", "Sprachausgabe", "Speech output");
            A("m_speech_help", "OneCore-Stimmen (zum Beispiel Katja), klassische SAPI-Stimmen oder dein Screenreader (NVDA, JAWS und andere, auch Braille). Ein Wechsel gilt sofort.", "OneCore voices (for example Katja), classic SAPI voices or your screen reader (NVDA, JAWS and others, also braille). A change applies at once.");
            A("m_voice", "Stimme für {0}", "Voice for {0}");
            A("m_voice_help", "Stimme für die Sprache, die der Mod gerade spricht. Automatisch nimmt die erste Stimme dieser Sprache.", "Voice for the language the mod speaks now. Automatic takes the first voice of that language.");
            A("m_rate", "Sprechtempo", "Speech rate");
            A("m_rate_help", "Von minus 5 bis 10. Im Spiel auch mit F7 und Umschalt+F7.", "From minus 5 to 10. In the game also with F7 and Shift+F7.");
            A("m_speechvol", "Lautstärke der Sprache", "Speech volume");
            A("m_speechvol_help", "Lautstärke der Mod-Stimme.", "Volume of the mod voice.");

            A("m_menus", "Menüs vorlesen", "Read menus");
            A("m_menus_help", "Liest die Auswahl in allen Menüs des Spiels mit Wert und Position.", "Reads the selection in all menus of the game with value and position.");
            A("m_dialogs", "Dialoge vorlesen", "Read dialogues");
            A("m_dialogs_help", "Liest die Sprechblasen der Zwischensequenzen.", "Reads the speech bubbles of cutscenes.");
            A("m_chatter", "Sprechblasen im Spiel", "Speech bubbles in the game");
            A("m_chatter_help", "Liest Sprechblasen außerhalb von Zwischensequenzen, zum Beispiel Tipps in der Übung und Sprüche im Kampf.", "Reads speech bubbles outside cutscenes, for example tips in the tutorial and remarks in fights.");
            A("m_speakers", "Sprecher nennen", "Name the speaker");
            A("m_speakers_help", "Sagt Bud oder Terence vor ihren Sprechblasen.", "Says Bud or Terence before their speech bubbles.");
            A("m_hints", "Hinweise des Spiels", "Game hints");
            A("m_hints_help", "Das Spiel zeigt Tasten über Dingen, die du aufheben, benutzen, zerschlagen oder überspringen kannst. Der Mod sagt sie mit einem kurzen Ton an.", "The game shows buttons above things you can pick up, use, smash or jump across. The mod says them with a short tone.");
            A("m_vol_interact", "Lautstärke Hinweiston", "Hint tone volume");
            A("m_vol_interact_help", "Lautstärke des Tons vor einem Hinweis des Spiels.", "Volume of the tone before a game hint.");
            A("m_screentexts", "Weitere Bildschirmtexte", "Other screen texts");
            A("m_screentexts_help", "Liest Texte, die neu auf dem Bildschirm erscheinen, zum Beispiel Überschriften, Erklärungen und Ergebnisse.", "Reads texts that newly appear on the screen, for example titles, explanations and results.");
            A("m_arrow", "Weiter-Hand ansagen", "Announce the go-on hand");
            A("m_arrow_help", "Das Spiel zeigt eine Hand, wenn es weitergeht. Der Mod sagt die Richtung mit einem Ton an.", "The game shows a hand when you can go on. The mod says the direction with a tone.");
            A("m_minigame", "Minispiele", "Minigames");
            A("m_minigame_help", "Nennt Minispiele, erklärt sie kurz, wo bekannt, und sagt die Tasten an, die das Spiel zeigt.", "Names minigames, explains them briefly where known and says the buttons the game shows.");
            A("m_vol_minigame", "Lautstärke Minispiel-Töne", "Minigame tone volume");
            A("m_vol_minigame_help", "Lautstärke der Töne in Minispielen.", "Volume of the tones in minigames.");

            A("m_radar", "Gegner-Echolot", "Enemy echo sounder");
            A("m_radar_help", "Ein Ton aus der Richtung des nächsten Gegners. Schneller heißt näher. Tief heißt nicht auf deiner Linie, hoch heißt auf deiner Linie, jetzt zuschlagen. Leiser: geschwächt. Härterer Klang: bewaffnet. Etwas tiefer: Boss.", "A tone from the direction of the nearest enemy. Faster means closer. Low means not on your line, high means on your line, attack now. Quieter: weakened. Harder sound: armed. A little lower: boss.");
            A("m_knockvol", "Lautstärke Echolot", "Echo sounder volume");
            A("m_knockvol_help", "0 bis 200 Prozent, damit der Ton im Kampflärm hörbar bleibt.", "0 to 200 percent, so the tone stays audible in the noise of a fight.");
            A("m_linetone", "Hoher Ton auf deiner Linie", "High tone on your line");
            A("m_linetone_help", "Steht der Gegner auf deiner Höhe in der Tiefe, wird der Ton hoch und kurz.", "When the enemy is at your depth, the tone becomes high and short.");
            A("m_vol_line", "Lautstärke hoher Ton", "High tone volume");
            A("m_vol_line_help", "Lautstärke des hohen Tons auf deiner Linie.", "Volume of the high tone on your line.");
            A("m_radarheight", "Echolot: oben oder unten", "Echo sounder: up or down");
            A("m_radarheight_help", "Der tiefe Ton wird etwas höher, wenn der Gegner weiter oben steht, und etwas tiefer, wenn er weiter unten steht.", "The low tone gets a little higher when the enemy is further up and a little lower when further down.");
            A("m_radarrange", "Reichweite Echolot", "Echo sounder range");
            A("m_radarrange_help", "Gegner weiter weg erzeugen keinen Ton.", "Enemies further away make no tone.");
            A("m_enemyannounce", "Gegner ansagen", "Announce enemies");
            A("m_enemyannounce_help", "Sagt neue Gegner mit Seite und Entfernung an und wann ein Abschnitt frei ist.", "Announces new enemies with side and distance and when a section is clear.");
            A("m_defeat", "Ton bei besiegtem Gegner", "Tone for defeated enemies");
            A("m_defeat_help", "Fallender Dreiklang von der Seite des Gegners, aufsteigender Dreiklang, wenn der Abschnitt frei ist.", "Falling triad from the enemy's side, rising triad when the section is clear.");
            A("m_vol_fight", "Lautstärke Kampftöne", "Fight tone volume");
            A("m_vol_fight_help", "Lautstärke der Töne für besiegte Gegner und freie Abschnitte.", "Volume of the tones for defeated enemies and clear sections.");
            A("m_boss", "Boss ansagen", "Announce bosses");
            A("m_boss_help", "Sagt an, wenn ein Boss erscheint und wenn er besiegt ist.", "Announces when a boss appears and when it is defeated.");
            A("m_health", "Gesundheitstöne", "Health tones");
            A("m_health_help", "Ton bei Schaden und bei Heilung, tiefer Puls bei weniger als 30 Prozent Gesundheit.", "Tone for damage and healing, low pulse below 30 percent health.");
            A("m_vol_health", "Lautstärke Gesundheitstöne", "Health tone volume");
            A("m_vol_health_help", "Lautstärke der Gesundheitstöne.", "Volume of the health tones.");
            A("m_partner", "Partner beachten", "Watch your partner");
            A("m_partner_help", "Ton, wenn dein Partner getroffen wird, und Ansage mit Richtung, wenn er k.o. ist und deine Hilfe braucht.", "Tone when your partner is hit, and an announcement with the direction when he is knocked out and needs your help.");
            A("m_vol_partner", "Lautstärke Partner-Töne", "Partner tone volume");
            A("m_vol_partner_help", "Lautstärke der Töne für deinen Partner.", "Volume of the tones for your partner.");
            A("m_items", "Gegenstände ansagen", "Announce items");
            A("m_items_help", "Sagt an, wenn Essen oder Waffen ins Bild kommen, und bestätigt das Aufheben.", "Announces when food or weapons come into view and confirms picking them up.");
            A("m_vol_item", "Lautstärke Gegenstand-Ton", "Item tone volume");
            A("m_vol_item_help", "Lautstärke des Tons für neue Gegenstände.", "Volume of the tone for new items.");
            A("m_vol_pickup", "Lautstärke Aufheben-Ton", "Pick-up tone volume");
            A("m_vol_pickup_help", "Lautstärke des Tons beim Aufheben.", "Volume of the pick-up tone.");

            A("m_padkeys", "Controller-Tasten des Mods", "Mod controller buttons");
            A("m_padkeys_help", "Rechter Stick kurz drücken: Hinführen. Halten: geführte Navigation. Rechter Stick hoch und runter: Ziel wählen, links: wohin es weitergeht, rechts: Status. Ansicht-Taste: Mod-Menü.", "Right stick short press: guiding. Hold: guided navigation. Right stick up and down: choose a target, left: where to go on, right: status. View button: mod menu.");
            A("m_menupad", "Mod-Menü am Controller", "Mod menu on the controller");
            A("m_menupad_help", "Welche Controller-Taste das Mod-Menü öffnet und schließt. Automatisch nimmt die Ansicht-Taste, wenn das Spiel sie nicht benutzt, sonst beide Sticks zusammen.", "Which controller button opens and closes the mod menu. Automatic takes the View button when the game does not use it, otherwise both sticks together.");
            A("m_stoppad", "Sprache stoppen am Controller", "Stop speech on the controller");
            A("m_stoppad_help", "Eine Controller-Taste, die die Sprache unterbricht wie Strg. Wähle eine Taste, die das Spiel nicht benutzt.", "A controller button that stops speech like Ctrl. Choose a button the game does not use.");
            A("m_rshold", "Rechten Stick halten", "Right stick held");
            A("m_rshold_help", "Rechten Stick kurz drücken startet oder beendet das Hinführen. Halten schaltet die geführte Navigation oder den Peilton. Den linken Stick drücken braucht das Spiel zum Rennen.", "Pressing the right stick briefly starts or stops guiding. Holding it switches guided navigation or the beacon. The game needs the left stick press for running.");
            A("rshold_guide", "geführte Navigation", "guided navigation");
            A("rshold_beacon", "Peilton", "beacon");
            A("m_walktones", "Töne beim Hinführen", "Tones while guiding");
            A("m_walktones_help", "Während der Mod deine Figur steuert, hörst du leise den Ton zum nächsten Wegpunkt.", "While the mod steers your character, you hear the tone to the next waypoint quietly.");
            A("m_vol_beacon", "Lautstärke Peiltöne", "Beacon volume");
            A("m_vol_beacon_help", "Lautstärke von Peilton und geführter Navigation. Höher heißt: Ziel weiter oben, tiefer: weiter unten.", "Volume of the beacon and guided navigation. Higher means: target further up, lower: further down.");
            A("m_autowalkstop", "Bei Gegnern anhalten", "Stop for enemies");
            A("m_autowalkstop_help", "Hinführen und Peilton pausieren, wenn Gegner näher als etwa 4 Meter sind.", "Guiding and beacon pause when enemies are closer than about 4 meters.");
            A("m_walkrun", "Rennen beim Hinführen", "Run while guiding");
            A("m_walkrun_help", "Auf langen geraden Strecken rennt die Figur.", "On long straight stretches the character runs.");
            A("m_autojump", "Springen beim Hinführen", "Jump while guiding");
            A("m_autojump_help", "Führt der Weg über eine Sprungstelle, drückt das Hinführen dort die Greifen-Taste.", "When the way leads over a jump place, guiding presses the grab button there.");
            A("m_deadend", "Rand ansagen", "Announce edges");
            A("m_deadend_help", "Rauschen, wenn du gegen den Rand der begehbaren Fläche läufst; Doppelton am Bildschirmrand, wenn es erst nach dem Kampf weitergeht.", "Noise when you walk against the edge of the walkable area; double tone at the screen border when you can only go on after the fight.");
            A("m_vol_wall", "Lautstärke Rand", "Edge volume");
            A("m_vol_wall_help", "Lautstärke der Randtöne.", "Volume of the edge tones.");

            A("m_tonevol", "Lautstärke aller Töne", "Volume of all tones");
            A("m_tonevol_help", "Grundlautstärke aller Orientierungstöne.", "Base volume of all orientation tones.");
            A("m_duckspeech", "Spiel leiser bei Sprache", "Lower the game while speaking");
            A("m_duckspeech_help", "Das Spiel wird leiser, solange der Mod spricht.", "The game gets quieter while the mod speaks.");
            A("m_ducktones", "Spiel leiser bei Tönen", "Lower the game for tones");
            A("m_ducktones_help", "Das Spiel wird auch bei Tönen leiser.", "The game also gets quieter for tones.");
            A("m_ducklevel", "Lautstärke des Spiels beim Absenken", "Game volume while lowered");
            A("m_ducklevel_help", "Auf wie viel Prozent das Spiel leiser wird.", "To how many percent the game is lowered.");
            A("m_menusamples", "Töne im Menü vorspielen", "Play sounds in the menu");
            A("m_menusamples_help", "Spielt nach jedem Eintrag, der zu einem Ton gehört, diesen Ton vor.", "Plays the sound of an entry after reading it.");
            A("m_tonetest", "Alle Töne vorspielen", "Listen to all sounds");
            A("m_tonetest_help", "Spielt alle Töne des Mods mit Erklärung, auch im Spiel mit Umschalt+F6.", "Plays all sounds of the mod with explanations, in the game also with Shift+F6.");

            A("m_verbose", "Ausführliches Protokoll", "Detailed log");
            A("m_verbose_help", "Schreibt mehr Einzelheiten ins Protokoll, für die Fehlersuche.", "Writes more details into the log, for troubleshooting.");
            A("m_everystart", "Mod-Menü bei jedem Start", "Mod menu at every start");
            A("m_everystart_help", "Zeigt dieses Menü bei jedem Spielstart.", "Shows this menu at every start of the game.");
        }
    }
}
