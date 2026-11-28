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

Mit dem Spielprofil **Eye of the Beholder I → ScummVM** öffnet sich die Live-Karte. Getestet mit der deutschen DOS-Ausgabe und dem offiziellen ScummVM 2026.4.0 für Windows x64. Starte ScummVM separat und lade die Partie. Die Karte zeigt erkundete Felder, Wände, Türen und die Blickrichtung. Sie folgt der aktuellen Ebene oder zeigt eine ausgewählte Ebene. Erkundete Ebenen können als WhereAreWe-Kartenbuch (`.waw`) gespeichert werden.

- Per Rechtsklick auf ein Kartenfeld kannst du eine Notiz und ein optionales Symbol setzen. **Notizen suchen** springt bei Doppelklick zum Fundort.
- Mit **Kartenbuch öffnen** setzt du die Kartierung in einem gespeicherten EOB1-Kartenbuch fort.
- **Gruppe** zeigt Klasse, Stufe, Trefferpunkte, Rüstungsklasse, Zustände, Inventar und vorbereitete Zauber.
- **Begegnungen** zeigt Gegner aus dem aktuellen Sichtbereich mit Richtung, Entfernung und Trefferpunkten.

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

Select **Eye of the Beholder I → ScummVM** in the game profile to open the live map. Tested with the German DOS edition and the official ScummVM 2026.4.0 Windows x64 build. Start ScummVM separately and load a game. The map shows explored tiles, walls, doors, and party facing. It can follow the current level or display a selected level. Save explored levels as a WhereAreWe map book (`.waw`).

- Right-click a tile to add a note and optional symbol. Double-click a result in **Find notes** to highlight that tile.
- Use **Open map book** to continue mapping in a saved EOB1 map book.
- **Party** shows class, level, hit points, armor class, conditions, inventory, and prepared spells.
- **Encounters** shows enemies in the current view with direction, distance, and hit points.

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
