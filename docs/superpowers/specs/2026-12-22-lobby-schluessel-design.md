# Lobbys erstellen nur für Eingeladene

## Wozu
Heute kann jeder, der die Adresse eines Lobby-Servers kennt, dort Lobbys erstellen. Geheim ist die Adresse nicht: Sie steht in jeder Einladung, und Bots finden sie von selbst. Fremde könnten so alle Lobby-Plätze belegen oder den Server auslasten. Künftig erstellt nur, wer schon einmal eingeladen war.

## Ablauf

```
Betreiber:  setzt CREATE_KEY am Server und trägt denselben Schlüssel einmal unter „Eigener Server …“ ein

Freund:     Link anklicken → Beitreten → die App bekommt den Schlüssel und merkt ihn sich
            später: Freunde einladen → neue Lobby, wie bisher

Fremder:    kennt nur die Adresse → Freunde einladen →
            „Neue Lobbys kann hier nur öffnen, wer schon einmal eingeladen war. Lass dir einen Link schicken und
             tritt einmal bei. Hilft das nicht, such im Menü nach Updates.“
```

## Ziele, Nicht-Ziele
- **Ziel:** Freunde merken nichts davon. Kein Konto, nichts einzutippen.
- **Nicht:** keine Schlüssel je Person, kein Sperren einzelner Leute, keine Verwaltungsseite.
- **Darf nie passieren:** Der Schlüssel steht in einem Link, in einem Log oder geht an einen anderen Server. Ein Server ohne `CREATE_KEY` verhält sich anders als heute.

## Von Fabian entschieden
- Jeder, der einmal über einen Link beigetreten ist, darf Lobbys erstellen. Damit auch, wer einen weitergeleiteten Link benutzt.

## Wege, die zur Wahl standen

| Weg | Dafür | Dagegen |
|---|---|---|
| **A: Der Server gibt den Schlüssel beim Beitreten mit** (gewählt) | Freunde müssen nichts tun | wer einen gültigen Link hat, zählt als Freund |
| B: Der Betreiber verteilt den Schlüssel von Hand | genauer | jeder tippt etwas ein, weitergeben geht trotzdem |
| C: Anmeldung vor dem Server (Konten, VPN, Zugangsdienst) | am strengsten | Beitreten per Klick ginge nicht mehr |

## So wird es gebaut

**Protokoll:** `NetMessage` bekommt ein Feld `Key`: in `create` vom Client, in `joined` vom Server. Bewusst nicht in der Adresse, die landet in Logs und in Einladungen.

**Server** (`ClaudePet.Server/Program.cs`)
- Umgebungsvariable `CREATE_KEY`. Leer oder nicht gesetzt: alles wie heute. Beim Start steht im Log, was gilt (nie der Schlüssel selbst).
- `CreateAsync` prüft zuerst, noch vor `LeaveAsync`: Wer abgelehnt wird, bleibt in seiner Lobby. Der Vergleich dauert immer gleich lang (`CryptographicOperations.FixedTimeEquals`). Versuche zählen wie Beitritte, also höchstens 20 pro Minute und Anschluss.
- `JoinAsync` schickt den Schlüssel in `joined` mit, außer bei Lobbys mit `Public`: Die stehen in einer Liste, die jeder abfragen kann.

**App**
- `AppSettings.ServerKey` gehört immer zu `ServerUrl`. Ändert sich die Adresse durch einen Beitritt, ist der alte Schlüssel weg.
- `LobbySession`: `create` schickt ihn mit. `joined` speichert ihn, aber nur, wenn die Verbindung zum eingetragenen Server gehört.
- `ServerWindow`: ein zweites Feld „Schlüssel (falls der Server einen verlangt)“. Wird die Adresse geändert, leert es sich.

**Tests und Texte**
- Neu: `ClaudePet.Server/create-key-test.ps1`: ohne, mit falschem und mit richtigem Schlüssel; Schlüssel kommt beim Beitreten an, bei `Public` nicht; eine Ablehnung wirft niemanden aus seiner Lobby.
- `invite-friends-test.ps1`: Die echte App merkt sich den Schlüssel nach dem Beitritt und erstellt damit eine Lobby.
- Die übrigen Server-Tests laufen unverändert, ohne `CREATE_KEY`.
- README: Abschnitt „Eigener Lobby-Server“, „ohne Anmeldung offen“ und die Datenschutz-Absätze.

## Einführen
Jeder Schritt braucht ein eigenes Ok.
1. App veröffentlichen. Der alte Server übergeht das neue Feld einfach.
2. Server mit `CREATE_KEY` ausrollen. Der Neustart löscht alle offenen Lobbys.
3. Fabian trägt den Schlüssel ein und lädt alle einmal ein. Ab dann haben ihn auch die Freunde, sofern ihre App aktuell ist.

**Schlüssel wechseln:** `CREATE_KEY` ändern, neu starten, Schritt 3 wiederholen.

## Bleibt offen
- Beitreten und Verbinden geht weiter ohne Schlüssel, es gelten die bisherigen Grenzen (200 Verbindungen, 20 je Anschluss). Eine gezielte Überlastung verhindert das nicht.
- Ältere App-Versionen können nach Schritt 2 beitreten, aber keine Lobby erstellen.
