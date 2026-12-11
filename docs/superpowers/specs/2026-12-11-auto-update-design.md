# Automatisches Update

## Wozu
Heute muss man jede neue Version selbst auf GitHub suchen, herunterladen und starten. Künftig meldet sich die Krabbe, fragt einmal und erledigt den Rest. Das ist der erste Schritt, die App insgesamt einfacher zu machen; die Einladungslinks folgen als eigenes Vorhaben.

## Ablauf

```
┌──────────────────────────────────────┐
│ Version 0.7.0 ist da.                │
│ Jetzt aktualisieren?                 │
│          [ Ja ]   [ Später ]         │
└──────────────────────────────────────┘
   Ja → „Lade Update … 40 %“ → Neustart → „Ich bin jetzt Version 0.7.0“
```

- Geprüft wird beim Start und danach alle 24 Stunden: das neueste **veröffentlichte** Release auf GitHub. Entwürfe zählen nicht.
- Die Frage kommt nur, wenn die Krabbe sichtbar ist, kein Rundgang läuft und sie gerade nichts anderes sagt (wie bei der Einladung in der Zwischenablage).
- **Später** (oder keine Antwort): erst beim nächsten Start wieder fragen.
- Solange ein Update aussteht, steht im Menü **Update auf 0.7.0**.
- Menü-Schalter **Nach Updates suchen**, standardmäßig an. Aus = keine Anfrage an GitHub.
- Während des Downloads läuft die Krabbe normal weiter und zeigt den Fortschritt.
- Nach dem Neustart ist alles wie vorher: Einstellungen, Monitor und Position, und die Lobby (automatisch wieder beigetreten). Nur der Chatverlauf ist leer.

## Ziele, Nicht-Ziele
- **Ziel:** Niemand muss mehr eine exe von Hand laden.
- **Nicht:** kein Installer, kein Update ohne Nachfrage, keine Änderungsliste in der Sprechblase.
- **Darf nie passieren:** Nach einem Update läuft gar keine Krabbe mehr, oder die Lobby ist weg.

## Wege, die zur Wahl standen
| Weg | Dafür | Dagegen |
|---|---|---|
| **A: die App tauscht ihre exe selbst** (gewählt) | bleibt eine Datei ohne Installation, keine neue Bibliothek | Fehlerfälle fangen wir selbst ab |
| B: Update-Framework (Velopack) | erprobt, kleine Delta-Downloads | wird zum Installer, alle müssten neu installieren |
| C: Hilfsskript tauscht die Datei | | mehr bewegliche Teile, reizt Virenscanner |

## So wird es gebaut

**Version**
- Der Release-Workflow baut mit der Version aus dem Tag (`v0.7.0` → `0.7.0`).
- Ohne Angabe ist die Version `0.0.0` (`dotnet run`, lokale Builds). Dann wird nie nach Updates gesucht.
- Verglichen werden immer drei Stellen.

**Prüfen und Laden**
- `GET https://api.github.com/repos/fabianhofstetter/claude-pet/releases/latest` mit `User-Agent: ClaudePet`. Schlägt das fehl (offline, Limit), passiert still nichts.
- Geladen wird das Asset `ClaudePet.exe` in denselben Ordner wie die laufende exe, unter einem vorläufigen Namen.
- Vor dem Tausch müssen Größe und SHA-256 zu den Angaben von GitHub passen.

**Tauschen und Neustarten**
- Pfad ist immer der der laufenden exe (`Environment.ProcessPath`), auch wenn sie `ClaudePet (1).exe` heißt.
- Laufende exe in `….old` umbenennen, neue an ihren Platz, neue starten. Klappt das Starten nicht, wird zurückbenannt.
- Die neue Instanz bekommt `--updated`, das bisherige `--profile` und in einer Lobby `--join CODE@server --rejoin SCHLÜSSEL`.
- Mit `--updated` wartet sie, bis die alte beendet ist, statt „Claude Pet läuft schon“ zu zeigen.
- Die alte Instanz speichert vorher ihre Position und beendet sich **ohne** die Lobby zu verlassen. So hält der Server die Lobby offen, auch wenn man allein darin ist. Am Server ändert sich nichts.
- `….old` wird beim nächsten Start gelöscht.

**Wenn etwas schiefgeht** (Download bricht ab, Prüfsumme falsch, Ordner schreibgeschützt): Die alte Version läuft weiter, die Krabbe sagt, dass es nicht geklappt hat, und der Menüeintrag bleibt zum Wiederholen.

**README:** Der Datenschutz-Absatz nennt die Update-Prüfung bei GitHub und den Schalter.

## Testen ohne Release
Eine Umgebungsvariable ersetzt die GitHub-Adresse durch eine lokale (nur `localhost` wird akzeptiert). Damit: Build als `0.0.1` starten, ein lokal bereitgestelltes `0.0.2` anbieten und Update, Neustart, Lobby-Rückkehr und Fehlerfälle durchspielen.

## Gut zu wissen
Wer v0.6.0 oder älter hat, muss die erste Version mit Update-Funktion noch einmal selbst laden.
