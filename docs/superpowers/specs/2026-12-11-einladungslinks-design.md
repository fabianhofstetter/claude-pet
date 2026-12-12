# Einladungslinks und einfachere Lobby

## Wozu
Heute kopiert man eine Einladung, der Freund öffnet das Lobby-Fenster und fügt sie ein. Künftig klickt er auf einen Link und sagt der Krabbe „Beitreten“. Gleichzeitig bekommt die Lobby weniger Knöpfe.

## Ablauf

```
Einladen:   Rechtsklick → Freunde einladen → „Link kopiert!“

Beitreten:  Link anklicken (https://dein-server/j/K7M3QX)
              → Seite:   [ In der Krabbe öffnen ]   [ ClaudePet.exe herunterladen ]
              → Krabbe:  „Du bist eingeladen. Lobby beitreten?“   [ Beitreten ] [ Nein danke ]

Neustart:   Krabbe:  „Zurück in deine Lobby?“   [ Ja ] [ Nein danke ]
```

## Ziele, Nicht-Ziele
- **Ziel:** Beitreten ohne Kopieren und Einfügen. Wer die App nicht hat, bekommt sie auf derselben Seite.
- **Nicht:** keine Konten, keine Dauer-Lobbys, kein Installer.
- **Darf nie passieren:** Ein Link lässt jemanden ohne Nachfrage beitreten. Eine alte Installation kann nicht mehr updaten.

## Von Fabian entschieden
- Die Krabbe fragt, bevor sie über einen Link beitritt.
- Ein Link gilt, solange jemand in der Lobby ist, und noch 24 Stunden danach.
- Auf der Seite kann man die exe herunterladen.
- Vereinfachungen: ein Knopf „Freunde einladen“; „Offene Lobbys“ weg; das Code-Feld und das Beobachten der Zwischenablage weg, „Link einfügen“ bleibt als Notlösung; „Eigener Server“ wandert ins Menü.
- Nach einem Neustart fragt die Krabbe, ob man zurück in die Lobby will.

## Wege, die zur Wahl standen
Wie der Klick im Browser bei der Krabbe ankommt (Wahl von Claude):

| Weg | Dafür | Dagegen |
|---|---|---|
| **A: Seite auf dem Lobby-Server, die App meldet `claudepet:` bei Windows an** (gewählt) | geht, egal ob die Krabbe läuft | ein Eintrag in der Registry; Server muss neu ausgerollt werden |
| B: die Seite spricht über einen lokalen Port mit der laufenden Krabbe | kein Registry-Eintrag | nur wenn sie läuft; Browser sperren den Zugriff aufs eigene Netz zunehmend |
| C: die Seite kopiert die Einladung, die Krabbe liest die Zwischenablage | nichts anzumelden | braucht das Mitlesen, das weg soll |

## So wird es gebaut

Alles ab hier sind Entscheidungen von Claude, soweit nicht oben genannt.

### Der Link
- Er entsteht aus der Server-Adresse: `wss://host/ws` → `https://host/j/CODE`, `ws://` → `http://`. Zurück genauso, auch mit Pfad davor (`wss://host/pet/ws` ↔ `https://host/pet/j/CODE`).
- Kopiert wird: `Komm in meine Claude-Pet-Lobby: https://host/j/CODE`
- Gelesen werden: der Link (auch mitten in einer Nachricht), `claudepet:<Link>` und weiterhin das alte `CODE@wss://…`.
- Gültig ist nur `http`/`https`, Pfad endet auf `/j/CODE`, Code aus 6 Zeichen des Code-Alphabets.

### Die Seite (Server, `GET /j/{code}`)
- Eine feste HTML-Seite, für jeden Code gleich. Sie prüft nichts und verrät nicht, ob es die Lobby gibt (sonst könnte man Codes durchprobieren; außerdem rufen Discord und WhatsApp Links für die Vorschau selbst auf).
- Knopf **In der Krabbe öffnen**: führt zu `claudepet:` + Adresse der Seite. Kein automatisches Weiterleiten.
- Knopf **ClaudePet.exe herunterladen**: `https://github.com/fabianhofstetter/claude-pet/releases/latest/download/ClaudePet.exe`.
- Darunter kurz: „Neu hier? Herunterladen, starten, dann oben auf *In der Krabbe öffnen*.“ Dazu der SmartScreen-Hinweis (*Weitere Informationen* → *Trotzdem ausführen*) und „Passiert beim Öffnen nichts? Dann lade die neue Version.“

### Die App öffnen
- Bei jedem Start trägt die App `claudepet:` unter `HKCU\Software\Classes` ein, mit dem Pfad der laufenden exe. Nur bei echten Releases (`Updater.Enabled`) und ohne `--profile`, damit Test-Builds den Eintrag nicht an sich ziehen.
- Der Link ist fremde Eingabe: Beginnt das erste Argument mit `claudepet:`, zählt nur dieses, alle anderen werden ignoriert.
- Läuft die Krabbe schon, reicht der zweite Start den Link über eine Named Pipe `ClaudePet-link-<profil>` weiter (nur für denselben Benutzer) und beendet sich. Hört niemand zu (alte Version), bleibt es bei „Claude Pet läuft schon“.
- Unverändert: `--updated`, `--profile`, `--join`, `--rejoin`, der Mutex und das Bereit-Ereignis.

### Die Frage
- „Du bist eingeladen. Lobby beitreten?“ Zeigt der Link auf einen anderen als den gespeicherten Server, steht dessen Name dabei.
- In einer anderen Lobby: „Du bist eingeladen. Lobby wechseln?“ In derselben: nur „Du bist schon drin.“
- Sie hat Vorrang: Eine versteckte Krabbe kommt zurück, ein laufender Rundgang pausiert und geht danach beim selben Hinweis weiter (von Fabian entschieden, 11.12.2026). Während eines Updates passiert nichts.
- Noch nie einen Namen gewählt: Nach **Beitreten** geht das Lobby-Fenster auf, mit Namensfeld und einem Knopf **Beitreten**.
- Gibt es die Lobby nicht mehr: „Diese Lobby gibt es nicht mehr. Frag nach einem neuen Link.“
- Keine Antwort (45 s): nichts passiert, man kann den Link noch einmal anklicken.

### 24 Stunden
- Der Server behält eine leere Lobby 24 Stunden, egal ob die letzte Person gegangen ist oder die Verbindung abriss.
- Wie bisher weicht bei 100 Lobbys die am längsten leere, und ein Neustart des Servers löscht alle.
- **Lobby verlassen** braucht nur noch einen Klick: Der zweite war da, weil die Lobby sonst unwiederbringlich weg war.
- `list` und `public` bleiben im Server, damit alte Apps weiter funktionieren.

### Zurück in deine Lobby
- Die App merkt sich Code, Server und Zeitpunkt der Lobby, in der man ist. **Lobby verlassen** vergisst sie, **Beenden** nicht.
- Beim Start fragt die Krabbe „Zurück in deine Lobby?“, wenn man in den letzten 24 Stunden drin war und der Start weder von einem Link noch von einem Update kommt. **Nein danke** vergisst sie, keine Antwort nicht.
- **Freunde einladen** geht zuerst in diese gemerkte Lobby zurück (gleicher Link wie vorher) und erstellt nur dann eine neue, wenn es sie nicht mehr gibt.

### Menü
- Ohne Lobby: **Freunde einladen** (erstellt eine Lobby und kopiert den Link) und **Lobby …** (Fenster).
- In der Lobby: im Untermenü wird aus „Einladung kopieren“ **Freunde einladen**.
- Noch nie einen Namen gewählt: **Freunde einladen** im Menü öffnet erst das Lobby-Fenster mit dem Namensfeld.
- Neu: **Eigener Server …**, ein kleines Fenster mit einem Feld. Ohne bekannten Server öffnet **Freunde einladen** dieses Fenster mit dem Satz „Du hast noch keinen Server. Klick den Link eines Freundes an, oder trag hier deinen eigenen ein.“

### Lobby-Fenster

```
Ohne Lobby                              In der Lobby
┌─────────────────────────────┐         ┌─────────────────────────────┐
│ 🦀 Krabben-Lobby            │         │ Spieler (2/16)              │
│ Du bist Fabian       Ändern │         │ …                           │
│                             │         │ Chat und Emotes wie bisher  │
│ [    Freunde einladen    ]  │         │ [    Freunde einladen    ]  │
│                             │         │ ☐ Scheren beim Tippen …     │
│ Link bekommen? Klick ihn an.│         │ Lobby verlassen             │
│ Link einfügen               │         └─────────────────────────────┘
└─────────────────────────────┘
```

- **Link einfügen** liest die Zwischenablage nur beim Klick und tritt direkt bei. Ohne Link darin: „Kopier zuerst den Link.“
- Es entfallen: „Neue Lobby erstellen“, der Haken und die Liste „Offene Lobbys“, das Code-Feld, der Aufklapper „Eigener Server“ und die große Code-Anzeige (ohne Feld zum Abtippen nutzt der Code niemandem).
- Die Warnung bei einer `localhost`-Adresse bleibt.

### Texte
README (Lobby-Abschnitt, Datenschutz auf Deutsch und der englische Absatz unter „Code signing policy“) und „So geht's“ (`HelpWindow.cs`): Einladungen sind Links, die Zwischenablage wird nicht mehr beobachtet.

## Testen
- `tests/InviteTests.cs` (wie `UpdaterTests.cs`): Link ↔ Server-Adresse, ungültige und `claudepet:`-Eingaben, altes Format.
- Server-Skript: Beitreten klappt, nachdem alle gegangen sind; `/j/CODE` liefert die Seite.
- Lokal: Server auf `localhost`, zwei Instanzen, Link als Argument, laufende Krabbe bekommt ihn.
- Klick im echten Browser: braucht einen Release-Build, der normal gestartet wird (nicht aus Claude heraus, dort landet der Registry-Eintrag nur in einer Kopie). Diesen Klick macht Fabian.
- Nicht lokal prüfbar: ob der Link in Discord über den Pi funktioniert. Das geht erst nach dem Ausrollen.

## Gut zu wissen
- Reihenfolge beim Veröffentlichen, jeweils nur mit Fabians Ok: erst den Server ausrollen (alte Apps merken nichts), dann das Release.
- Wer eine alte Version hat, kann mit dem Link nichts anfangen, bis er die neue lädt.
- Dieser Zweig enthält das noch nicht veröffentlichte Auto-Update.
