# WhereAreWe — ScummVM fork

[Deutsch](#deutsch) · [English](#english)

## Deutsch

Windows-Begleitprogramm für klassische Rollenspiele mit Automapping. Dieser Fork von Eric VanHeests [WhereAreWe](https://github.com/ericvanheest/WhereAreWe) ergänzt die DOSBox-Anbindung um **Might and Magic IV–V: World of Xeen** in **ScummVM 2026.4.0 (Windows x64)**. Die deutsche und die englische DOS-Spielversion wurden geprüft.

Beim ersten Start ein Spiel und den Emulator wählen. Das Profil wird gespeichert. Das Spiel separat im Emulator starten. Im Menü „Spiel“ lässt sich das Profil später ändern. Die Programmoberfläche ist zwischen Deutsch und Englisch umschaltbar.

| Emulator | Getestete Spielversionen |
| --- | --- |
| ScummVM 2026.4.0, Windows x64 | World of Xeen für DOS auf Deutsch und Englisch |
| DOSBox 0.74-3 | Englisches World of Xeen mit und ohne Sprachausgabe. Die geprüfte deutsche DOS-Ausgabe unterstützt unter anderem Automapping, Gruppenanzeige und Kartenbearbeitung. |

- **Automapping** zeichnet erkundete Felder auf. Die Karte passt sich an die Fenstergröße an und kann auf einen zweiten Bildschirm verschoben werden.
- **Reisespiegel** zeigt Hinweise zum Reiseziel und überträgt den Zielnamen auf Klick für die geprüften deutschen und englischen ScummVM-Ausgaben.
- **Kartenbuch und Gruppe** bieten Kartennotizen, eine automatische Sicherung sowie Übersichten zu Charakteren, Inventar und Aufgaben.

Weitere Details stehen im [Änderungsprotokoll](WhereAreWe/Extensions/Aenderungen.de.html) beschrieben. Für eine Übersicht der Einrichtung und optionalen Kartenbilder siehe die [Hilfe](WhereAreWe/Extensions/Hilfe.de.html). Eigene Spieldateien und der Emulator werden vorausgesetzt. Kampfzauber und Bonusinsel wurden in diesem Fork noch nicht live geprüft.

### Eye of the Beholder I

Wähle im Spielprofil **Eye of the Beholder I** und **DOSBox** oder **ScummVM**. Starte das Spiel separat und lade eine Partie. Die Live-Karte verbindet sich automatisch. Sie zeigt erkundete Felder, Wände, Türen, Hebel, Türknöpfe und die Blickrichtung. Wähle die aktuelle oder eine feste Ebene und passe den erkundeten Bereich an die Fenstergröße an. Erkundete Ebenen lassen sich als WhereAreWe-Kartenbuch (`.waw`) speichern.

Getestet mit **DOSBox 0.74-3** und **ScummVM 2026.4.0 (Windows x64)**, jeweils mit der deutschen DOS-Ausgabe 1.4 und der englischen GOG-Ausgabe 1.7. WhereAreWe benötigt für EOB1 den Windows-x64-Build.

- Per Rechtsklick auf ein Kartenfeld kannst du eine Notiz und ein optionales Symbol setzen. **Notizen suchen** springt bei Doppelklick zum Fundort.
- Mit **Kartenbuch öffnen** setzt du die Kartierung in einem gespeicherten EOB1-Kartenbuch fort.
- **Gruppe** zeigt Klasse, Stufe, Trefferpunkte, Rüstungsklasse, Zustände, Inventar und vorbereitete Zauber.
- **Begegnungen** zeigt Gegner aus dem aktuellen Sichtbereich mit Richtung, Entfernung und Trefferpunkten.

Die Karten aller drei Teile zeigen erkannte Treppen, Druckplatten und sichtbare Fallgruben auf erkundeten Feldern. Die Legende erklärt die Symbole, der Tooltip zeigt Feldkoordinaten und Notizen. Kräftige Wände heben die Gänge vom Raster ab. Teil I und II markieren auch Wandobjekte, Nischen und Teleporter, und Teil II zeigt Kraftwände. Kartenbücher speichern die Wand- und Bodensymbole. Teil III erkennt diese Objekte in der laufenden DOSBox-Partie.

### Eye of the Beholder II und III

- **II – The Legend of Darkmoon** unterstützt **DOSBox 0.74-3** und **ScummVM 2026.4.0 (Windows x64)**. Geprüft wurden die englische DOS-Ausgabe 1.0 und die deutsche DOS-Ausgabe 1.6. Verfügbar sind Live-Karte, Gruppenübersicht, Inventar, Zauber, sichtbare Begegnungen und Spielstandimport.
- **III – Assault on Myth Drannor** unterstützt die englische DOS-Ausgabe in **DOSBox 0.74-3**. Die Live-Karte für 14 Ebenen zeigt auch Türen, Hebel und Türknöpfe. Gruppenübersicht, Inventar, Zauber und sichtbare Begegnungen stehen zur Verfügung. Die Gruppenansicht zeigt Name, Stufen und Trefferpunkte. Begegnungen zeigen die aktuellen Trefferpunkte. Der Positionsimport liest `SAVEGAME/ITEMS_*.BIN` mit `EYE.RES` im Spielordner.
- Jedes Spiel hat sein eigenes Kartenbuch. Die Oberfläche bleibt für alle Profile zwischen Deutsch und Englisch umschaltbar.

Zum Kompilieren auf Windows die Projektmappe WhereAreWe.sln in Visual Studio mit .NET-Desktopentwicklung und dem .NET Framework 4.8 Developer Pack öffnen. Das Projekt WhereAreWe als Release für x64 erstellen.

## English

Windows companion app with automapping for classic RPGs. This fork of Eric VanHeest’s [WhereAreWe](https://github.com/ericvanheest/WhereAreWe) adds **Might and Magic IV–V: World of Xeen** support for **ScummVM 2026.4.0 (Windows x64)** alongside the existing DOSBox integration. Both German and English DOS editions were tested.

Choose your game and emulator on first launch. WhereAreWe saves your profile. Start the game separately in the emulator. Use the Game menu to switch profiles later. The interface can be switched between English and German.

| Emulator | Tested game editions |
| --- | --- |
| ScummVM 2026.4.0, Windows x64 | German and English World of Xeen for DOS |
| DOSBox 0.74-3 | English World of Xeen with and without voiced audio. The tested German DOS edition supports automapping, party information, and map editing. |

- **Automapping** tracks explored tiles. The map fits its window and can be moved to a second monitor.
- **Travel mirrors** show destination details and enter the selected destination in the tested German and English ScummVM editions.
- **Map book and party tools** provide map notes, automatic backups, and views for characters, inventory, and quests.

See the [changelog](WhereAreWe/Extensions/Changes.en.html) for the full list. The [help](WhereAreWe/Extensions/Help.en.html) covers setup and optional map backgrounds. Bring your own game files and emulator. Combat spells and the bonus island are pending live verification in this fork.

### Eye of the Beholder I

Choose **Eye of the Beholder I** and **DOSBox** or **ScummVM** in the game profile. Start the game separately and load a party. The live map connects automatically and shows explored tiles, walls, doors, levers, door buttons, and party facing. Follow the current level or select another level, and fit the explored area to the window. Explored levels can be saved as a WhereAreWe map book (`.waw`).

Tested with **DOSBox 0.74-3** and **ScummVM 2026.4.0 (Windows x64)**, each with the German DOS 1.4 edition and the English GOG 1.7 edition. The EOB1 profile requires the Windows x64 build of WhereAreWe.

- Right-click a tile to add a note and optional symbol. Double-click a result in **Find notes** to highlight that tile.
- Use **Open map book** to continue mapping in a saved EOB1 map book.
- **Party** shows class, level, hit points, armor class, conditions, inventory, and prepared spells.
- **Encounters** shows enemies in the current view with direction, distance, and hit points.

Maps for all three games show recognized stairs, pressure plates, and visible pits on explored tiles. The legend explains the symbols, and tooltips show tile coordinates and notes. High-contrast walls separate corridors from the grid. The first two games also mark wall objects, niches, and teleporters, and the second game shows walls of force. Map books preserve wall and floor symbols. Game III detects these objects during a live DOSBox session.

### Eye of the Beholder II and III

- **II – The Legend of Darkmoon** supports **DOSBox 0.74-3** and **ScummVM 2026.4.0 (Windows x64)**. The English DOS 1.0 and German DOS 1.6 editions were tested. Features include live mapping, party, inventory, spells, visible encounters, and save import.
- **III – Assault on Myth Drannor** supports the English DOS edition in **DOSBox 0.74-3**. The 14-level live map shows doors, levers, and door buttons. Party, inventory, spell, and visible encounter views are available. The party view shows names, levels, and hit points. Encounters show current hit points. Position import reads `SAVEGAME/ITEMS_*.BIN` with `EYE.RES` in the game folder.
- Each title has its own map book. The interface can be switched between English and German in all three profiles.

See [ThirdEye’s EOB III save format notes](https://github.com/psi29a/thirdeye/blob/main/docs/eob3_savegame_format.md) for the DOS save format.

To build on Windows, open WhereAreWe.sln in Visual Studio with the .NET desktop development workload and the .NET Framework 4.8 Developer Pack. Build the WhereAreWe project in Release for x64.

Original project by Eric VanHeest. [MIT License](LICENSE).

## Bilder / Screenshots

### Karte / Map

<details>
<summary>Beispielkarte von Vertigo anzeigen / Show the sample map of Vertigo</summary>

![Vertigo im Kartenbuch von WhereAreWe / Vertigo in the WhereAreWe map book](docs/screenshots/vertigo-map.png)

</details>

### Reisespiegel / Travel mirror

Flußstadt ist ausgewählt. Das Fenster zeigt den Zielnamen für die deutsche Spielversion und den Ankunftspunkt.

Flußstadt is selected. The window shows the destination name used by the German game and the arrival point.

![Reisespiegel mit ausgewählter Flußstadt / Travel mirror with Flußstadt selected](docs/screenshots/travel-mirror.png)

### Spielprofil / Game profile

World of Xeen mit ScummVM 2026.4.0 x64. Die Auswahl wird für den nächsten Start gespeichert.

World of Xeen with ScummVM 2026.4.0 x64. The selection is saved for the next launch.

![Spielprofil mit World of Xeen und ScummVM / Game profile with World of Xeen and ScummVM](docs/screenshots/game-profile.png)
