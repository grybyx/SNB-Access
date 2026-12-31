# SNBAccess – Accessibility mod for Bud Spencer & Terence Hill – Slaps And Beans

English first · [Deutsch weiter unten](#deutsch)

**SNBAccess** makes **Bud Spencer & Terence Hill – Slaps And Beans** playable for blind and visually impaired players. Menus, dialogs and hints are spoken, stereo tones show you where the enemies are, a navigator leads you through the levels, and in the minigames the computer can take over at the press of a button.

> **Preview version 0.2.1.** Played by a blind player up to the broken bridge in the western (version 0.1.2). What is new since then has been run in the real game, but without sound and with a simulated controller. Reports are welcome under [Issues](https://github.com/grybyx/SNB-Access/issues).

**[Download and release notes](https://github.com/grybyx/SNB-Access/releases)** · [Installation](#installation) · [Known limitations](#known-limitations)

## About the game

[**Bud Spencer & Terence Hill – Slaps And Beans** on Steam](https://store.steampowered.com/app/564050/) – by Trinity Team and Buddy Productions, released 2018.

A side-scrolling beat 'em up in pixel art. You play Bud Spencer and Terence Hill in a new story in the spirit of their films, from a western town over a train, Miami, a harbour and an island to an airport. There are brawls, funny conversations and many minigames such as eating contests, slap bursts, duels and a buggy race. Alone you can switch between the two heroes, the computer plays the other one; two players can play together on one PC.

## Features

- **Talking menus:** every selection with value and position, options, level and character selection, pause, results.
- **Speech bubbles and hints:** story dialogs, remarks during play, and the buttons the game shows above things, with their real names ("Pick up crate: Y").
- **Enemy echo sounder:** a tone from the side of the nearest enemy. Faster means closer, low means not on your line, high means on your line, very bright and short means you can hit him now.
- **Navigator:** beacon, guided navigation or automatic guiding to where the story goes on, to minigames, items and your partner. The guiding climbs ladders and stairs, smashes crates and panes of glass that block the way, solves the harbour puzzles on request, leads Terence over the beams of the broken bridge and works the freight lift in Miami.
- **Minigame helps:** tones and announcements for duels, chases, slap bursts, train boss, fruit battles, sneaking, buggy race, highway chase and the motorcycles at the airport.
- **The computer takes over:** press the right stick and the computer plays the minigame, race or sneaking part; press again and you are in control. Switchable: never, on key press, always.
- **Reliefs**, each a separate switch and off by default: half damage, health never drops to zero, invulnerable, automatic steering.
- **Controls announcement** when you can control a character for the first time, with the buttons as they are assigned.
- **On Demand Scene Description** (optional, off by default): an AI on your own PC describes the picture.
- **Own speech output:** OneCore or SAPI voices, on request your screen reader. No screen reader is needed.

The mod speaks German when the game is in German, otherwise English, with a voice of that language.

## Installation

1. Download `SNBAccess_0.2.1.zip` from the [releases page](https://github.com/grybyx/SNB-Access/releases).
2. In Steam, right-click the game, choose "Manage", then "Browse local files". `snb.exe` is in that folder.
3. Unpack the contents of the ZIP into that folder, so that `winhttp.dll` is next to `snb.exe`.
4. Start the game through Steam. After a few seconds you hear "SNBAccess 0.2.1 is ready". The mod menu opens on the first start; choose your helps and save.

**Uninstall:** delete `winhttp.dll`, `doorstop_config.ini`, the folders `BepInEx` and `SNBAccess` and the files `SNBAccess_*`.

**Requirements:** Windows 10 or 11, the Steam version of the game. Recommended: an Xbox-compatible controller.

## Most important keys

| Key | Controller | Action |
|---|---|---|
| F11 | View | mod menu |
| Ctrl+F8 | press right stick | automatic guiding; in minigames: the computer takes over |
| Shift+F8 | right stick up / down | choose a target |
| F3 | right stick left | where the story goes on, explanation of the minigame |
| F5 | right stick right | status |
| Alt+F8 | hold right stick | guided navigation |
| F4 | | controls of the game and the mod |
| F9 | | repeat |
| Shift+F11 | both sticks + LB + RB | describe the scene, if turned on |
| Control | | stop speech |

All keys, tones and menu entries are in `SNBAccess_README.txt` in the ZIP. In the mod menu, F1 or Y explains every entry.

## On Demand Scene Description

Turn it on at the main level of the mod menu and choose a model: LFM3 (1.25 GB, faster, recognition errors are quite possible) or Qwen (3.3 GB, more accurate, but slower depending on your PC). It is downloaded only after you confirm and accept the license. No picture is sent to the internet. The AI can be wrong. All mods by Grybyx share one copy in `%LOCALAPPDATA%\Grybyx\SceneAI`. The tested models are listed at [grybyx/SceneAI](https://github.com/grybyx/SceneAI).

## Known limitations

- Preview version: speech, tones and a real controller have not been tested on Windows with the functions that are new since 0.1.2. The scene description has not been tried with a real model in this game yet.
- With these functions every level from the western to the finale has been run through to its end, but in a test environment: protected against damage, fights shortened, minigames played by the computer. How well they can be played by hand and by ear still has to be found out.
- In game languages other than German and English the mod speaks English and reads the game's texts with the English voice.
- Two players on one PC: the mod helps player 1 only. This mode is untested.
- Only the current Steam version is supported. The mod is for this game, not for Slaps And Beans 2.
- **Online:** the game has no online matches, but it sends scores to Steam leaderboards. The mod does not send them when the computer, a relief or a solved puzzle helped you, so the leaderboards stay fair. Achievements are not affected and can be unlocked with help; switch the helps off if you want to earn them yourself.

## Building from source

`build.sh` needs PowerShell 7 (its Roslyn compiler), Mono's 4.5 reference assemblies, BepInEx 5.4.23.2 (x86) and the `Managed` folder of your own copy of the game; the paths are at the top of the script. `package.sh <version>` puts the release ZIP together and also needs `prism.dll` from [Prism](https://github.com/ethindp/prism) 0.18.3 (Windows x64). No game files are part of this repository.

## License and thanks

[GPL-3.0](LICENSE). The scene description helper in `scene` is a separate program under [AGPL-3.0](scene/LICENSE), taken from [SFRLD-Access](https://github.com/grybyx/SFRLD-Access). See [third-party notices](THIRD_PARTY_NOTICES.md). Thanks to BepInEx, HarmonyX and Prism.

This is a fan project, not affiliated with Trinity Team or Buddy Productions. You need your own copy of the game.

[More accessibility mods by Grybyx](https://github.com/grybyx/) · [Donation](https://buymeacoffee.com/blindretrogamer/)

---

# Deutsch

**SNBAccess** macht **Bud Spencer & Terence Hill – Slaps And Beans** für blinde und sehbehinderte Spieler spielbar. Menüs, Dialoge und Hinweise werden gesprochen, Stereotöne zeigen dir, wo die Gegner sind, ein Navigator führt dich durch die Level, und in den Minispielen kann auf Knopfdruck der Computer übernehmen.

> **Vorabversion 0.2.1.** Von einem blinden Spieler bis zur eingestürzten Brücke im Western gespielt (Version 0.1.2). Was seitdem neu ist, lief im echten Spiel, aber ohne Ton und mit nachgebildetem Controller. Rückmeldungen gern unter [Issues](https://github.com/grybyx/SNB-Access/issues).

**[Download und Versionshinweise](https://github.com/grybyx/SNB-Access/releases)** · [Installation](#installation-1) · [Bekannte Einschränkungen](#bekannte-einschränkungen)

## Über das Spiel

[**Bud Spencer & Terence Hill – Slaps And Beans** auf Steam](https://store.steampowered.com/app/564050/) – von Trinity Team und Buddy Productions, erschienen 2018.

Ein seitlich scrollendes Prügelspiel in Pixelgrafik. Du spielst Bud Spencer und Terence Hill in einer neuen Geschichte im Geist ihrer Filme, von einer Westernstadt über einen Zug, Miami, einen Hafen und eine Insel bis zum Flughafen. Es gibt Schlägereien, lustige Gespräche und viele Minispiele wie Wettessen, Ohrfeigen-Salven, Duelle und ein Buggy-Rennen. Allein kannst du zwischen beiden Helden wechseln, den anderen spielt der Computer; zu zweit geht es gemeinsam an einem PC.

## Funktionen

- **Gesprochene Menüs:** jede Auswahl mit Wert und Position, Optionen, Level- und Figurenwahl, Pause, Ergebnisse.
- **Sprechblasen und Hinweise:** Dialoge der Geschichte, Sprüche im Spiel und die Tasten, die das Spiel über Dingen zeigt, mit ihren echten Namen („Kiste aufheben: Y“).
- **Gegner-Echolot:** ein Ton von der Seite des nächsten Gegners. Schneller heißt näher, tief heißt nicht auf deiner Linie, hoch heißt auf deiner Linie, ganz hell und kurz heißt, du kannst ihn jetzt treffen.
- **Navigator:** Peilton, geführte Navigation oder automatisches Hinführen dorthin, wo es weitergeht, zu Minispielen, Gegenständen und deinem Partner. Das Hinführen steigt Leitern und Treppen, zerschlägt Kisten und Glasscheiben, die den Weg versperren, löst auf Wunsch die Rätsel im Hafen, bringt Terence über die Balken der eingestürzten Brücke und bedient den Lastenaufzug in Miami.
- **Hilfen für Minispiele:** Töne und Ansagen für Duelle, Verfolgungen, Ohrfeigen-Salven, Zugboss, Obstschlachten, Schleichen, Buggy-Rennen, Autobahn und die Motorräder am Flughafen.
- **Computer übernimmt:** Rechten Stick drücken, und der Computer spielt das Minispiel, das Rennen oder die Schleichstelle; nochmal drücken, und du steuerst wieder. Einstellbar: nie, auf Tastendruck, immer.
- **Erleichterungen**, jede ein eigener Schalter und ab Werk aus: halber Schaden, Gesundheit fällt nie auf null, unverwundbar, automatisch lenken.
- **Steuerungsansage**, wenn du zum ersten Mal eine Figur steuern kannst, mit den Tasten, wie sie belegt sind.
- **Szenenbeschreibung auf Abruf** (freiwillig, ab Werk aus): Eine KI auf deinem PC beschreibt das Bild.
- **Eigene Sprachausgabe:** OneCore- oder SAPI-Stimmen, auf Wunsch dein Screenreader. Ein Screenreader ist nicht nötig.

Läuft das Spiel auf Deutsch, spricht der Mod Deutsch, sonst Englisch, jeweils mit einer Stimme dieser Sprache.

## Installation

1. `SNBAccess_0.2.1.zip` von der [Release-Seite](https://github.com/grybyx/SNB-Access/releases) laden.
2. In Steam Rechtsklick auf das Spiel, „Verwalten“, dann „Lokale Dateien durchsuchen“. In diesem Ordner liegt `snb.exe`.
3. Den Inhalt der ZIP-Datei dorthin entpacken, sodass `winhttp.dll` neben `snb.exe` liegt.
4. Das Spiel über Steam starten. Nach einigen Sekunden hörst du „SNBAccess 0.2.1 ist bereit“. Beim ersten Start öffnet sich das Mod-Menü; Hilfen wählen und speichern.

**Deinstallieren:** `winhttp.dll`, `doorstop_config.ini`, die Ordner `BepInEx` und `SNBAccess` und die Dateien `SNBAccess_*` löschen.

**Voraussetzungen:** Windows 10 oder 11, die Steam-Fassung des Spiels. Empfohlen: ein Xbox-kompatibler Controller.

## Die wichtigsten Tasten

| Taste | Controller | Aktion |
|---|---|---|
| F11 | Ansicht | Mod-Menü |
| Strg+F8 | rechten Stick drücken | automatisches Hinführen; im Minispiel: Computer übernimmt |
| Umschalt+F8 | rechter Stick hoch / runter | Ziel wählen |
| F3 | rechter Stick links | wo es weitergeht, Erklärung des Minispiels |
| F5 | rechter Stick rechts | Status |
| Alt+F8 | rechten Stick halten | geführte Navigation |
| F4 | | Steuerung des Spiels und des Mods |
| F9 | | wiederholen |
| Umschalt+F11 | beide Sticks + LB + RB | Szene beschreiben, wenn eingeschaltet |
| Strg | | Sprache stoppen |

Alle Tasten, Töne und Menüeinträge stehen in `SNBAccess_README.txt` in der ZIP-Datei. Im Mod-Menü erklärt F1 oder Y jeden Eintrag.

## Szenenbeschreibung auf Abruf

Auf der Hauptebene des Mod-Menüs einschalten und ein Modell wählen: LFM3 (1,25 GB, schneller, Erkennungsfehler sind durchaus möglich) oder Qwen (3,3 GB, genauer, je nach Rechnerleistung aber auch langsamer). Geladen wird es erst, wenn du zustimmst und die Lizenz annimmst. Es geht kein Bild ins Internet. Die KI kann sich irren. Alle Mods by Grybyx teilen sich eine Kopie in `%LOCALAPPDATA%\Grybyx\SceneAI`. Die geprüften Modelle stehen unter [grybyx/SceneAI](https://github.com/grybyx/SceneAI).

## Bekannte Einschränkungen

- Vorabversion: Sprache, Töne und ein echter Controller sind mit den Funktionen, die seit 0.1.2 neu sind, unter Windows noch nicht getestet. Die Szenenbeschreibung lief in diesem Spiel noch nicht mit einem echten Modell.
- Mit diesen Funktionen lief jedes Level vom Western bis zum Finale bis zum Ende durch, aber in einer Testumgebung: vor Schaden geschützt, Kämpfe abgekürzt, Minispiele vom Computer gespielt. Wie gut sie sich von Hand und nach Gehör spielen lassen, muss sich noch zeigen.
- In anderen Spielsprachen als Deutsch und Englisch spricht der Mod Englisch und liest die Texte des Spiels mit der englischen Stimme.
- Zu zweit an einem PC: Der Mod hilft nur Spieler 1. Dieser Modus ist ungetestet.
- Unterstützt wird nur die aktuelle Steam-Fassung. Der Mod ist für dieses Spiel, nicht für Slaps And Beans 2.
- **Online:** Das Spiel hat keine Online-Partien, meldet aber Ergebnisse an Steam-Bestenlisten. Der Mod schickt sie nicht ab, wenn der Computer, eine Erleichterung oder ein gelöstes Rätsel geholfen hat, damit die Listen fair bleiben. Erfolge sind davon nicht betroffen und lassen sich auch mit Hilfe freischalten; schalte die Hilfen aus, wenn du sie selbst verdienen willst.

## Selbst bauen

`build.sh` braucht PowerShell 7 (dessen Roslyn-Compiler), die 4.5-Referenzbibliotheken von Mono, BepInEx 5.4.23.2 (x86) und den Ordner `Managed` deines eigenen Spiels; die Pfade stehen oben im Skript. `package.sh <Version>` stellt die ZIP-Datei zusammen und braucht außerdem `prism.dll` aus [Prism](https://github.com/ethindp/prism) 0.18.3 (Windows x64). Spieldateien sind nicht Teil dieses Repositorys.

## Lizenz und Dank

[GPL-3.0](LICENSE). Das Hilfsprogramm für die Szenenbeschreibung in `scene` ist ein eigenes Programm unter [AGPL-3.0](scene/LICENSE), übernommen aus [SFRLD-Access](https://github.com/grybyx/SFRLD-Access). Siehe [Lizenzen von Fremdteilen](THIRD_PARTY_NOTICES.md). Danke an BepInEx, HarmonyX und Prism.

Dies ist ein Fanprojekt ohne Verbindung zu Trinity Team oder Buddy Productions. Du brauchst ein eigenes Exemplar des Spiels.

[Weitere Zugänglichkeits-Mods by Grybyx](https://github.com/grybyx/) · [Spenden](https://buymeacoffee.com/blindretrogamer/)
