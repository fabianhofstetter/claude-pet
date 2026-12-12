# Einladungslinks und einfachere Lobby – Plan und Übergabe

**Spec:** `docs/superpowers/specs/2026-12-11-einladungslinks-design.md` (von Fabian am 11.12.2026 freigegeben, „Ja, bauen“). Zuerst lesen; hier steht nur, was dort fehlt.

## Stand
- Task 1 bis 4 auf `claude/objective-ptolemy-2283d9` (`f38d0ae`, `383715f`, `cdf2f59`, `70c6b5a`), Task 5 (`be5a05f`) und 6 auf `claude/bold-faraday-601159`, der darauf aufbaut. Enthält das unveröffentlichte Auto-Update (Merge `d0a5e24`). Design: `6f66e25`.
- Alle Tests grün: `tests/InviteTests.cs`, `tests/UpdaterTests.cs`, die vier Server-Skripte (jedes braucht einen frischen Server auf Port 5099), `link-test.ps1`, `lobby-back-test.ps1`, `invite-friends-test.ps1`, `update-test.ps1`. Fenster und Link-Seite angesehen.
- Entschieden: Der erste Rundgang pausiert für eine Einladung und wird danach nachgeholt. „Freunde einladen“ geht nur dann in die gemerkte Lobby zurück, wenn sie auf dem eingetragenen Server lag, sonst entsteht eine neue; ist sie voll, kommt die Meldung des Servers. Solange eine Einladung wartet, zeigt das Fenster nur „Beitreten“. „Eigener Server …“ steht auch in der Lobby im Menü; Link und Neuverbinden nehmen den Server der Lobby.
- Kleinigkeiten, bewusst offen: ohne Maus fehlt bei „Lobby wechseln?“ im Fenster der Knopf „Beitreten“; wer im Fenster „Eigener Server …“ speichert, während die Lobby schon offen ist, ändert deren Link nicht (gewollt).
- Offen, nur durch Fabian: Browser-Klick auf „In der Krabbe öffnen“ mit einem normal gestarteten Release-Build (Registry). Vorschau des Links in Discord/WhatsApp geht erst nach dem Ausrollen.
- Reihenfolge beim Veröffentlichen, jeder Schritt nur mit Ok: erst Server (ein Proxy davor muss neben `/ws` auch `/j/…` durchreichen), dann Release.

## Regeln
- Nie ändern: `--updated`, `--profile`, `--join`, `--rejoin`, Mutex `ClaudePet-<profil>`, Ereignis `ClaudePet-ready-<profil>`, Format von `Invite.Token` (nutzt `Updater.RestartArgs`).
- Die echte Server-Adresse nie ins Repo.
- Nichts pushen, releasen oder ausrollen ohne Fabians Ok.
- Registry-Schreibzugriffe aus Claudes Shell landen in einer privaten Kopie: zum Testen `run_in_terminal`.

## Prüfen (die Fälle, die am ehesten wehtun)
1. Link mitten in einer Nachricht, mit Punkt oder `>` dahinter → wird erkannt.
2. `claudepet:`-Aufruf mit untergeschobenen weiteren Argumenten → nur das erste zählt.
3. Zweiter Link, während die Frage noch offen ist → die neue Frage gilt.
4. Gemerkte oder verlinkte Lobby gibt es nicht mehr → Meldung, Merker gelöscht, „Freunde einladen“ erstellt eine neue.
5. Update-Neustart in einer Lobby → wie bisher zurück, ohne „Zurück in deine Lobby?“.

## Tasks

- [x] **1. Link-Format** (statt `FromArgs` gibt es `Invite.SafeArgs(args)`: in `Program.Main` als Erstes anwenden) — `ClaudePet/Net/Invite.cs`, Test `tests/InviteTests.cs` (Aufbau wie `tests/UpdaterTests.cs`, Start `dotnet run --file tests/InviteTests.cs`)
  - Neu `Link(string code, string serverUrl)`; `Parse` liest zusätzlich Link und `claudepet:<Link>`; `Format` ergibt `Komm in meine Claude-Pet-Lobby: <Link>`; `FromArgs(string[]) -> string?` nach der Argument-Regel im Spec.
  - Tests: `wss://h:8443/ws` ↔ `https://h:8443/j/K7M3QX`; `ws://localhost:5080/ws` ↔ `http://localhost:5080/j/K7M3QX`; Pfad `/pet/ws`; falscher Code, `ftp://` abgelehnt; altes `CODE@wss://` geht; Prüf-Fälle 1 und 2.
- [x] **2. Server** — `ClaudePet.Server/Program.cs`, neu `ClaudePet.Server/InvitePage.cs`
  - `app.MapGet("/j/{code}", …)` neben `MapGet("/")` (Zeile 18), feste Seite im Krabben-Stil, Knopf-Ziel per JS `"claudepet:" + location.href`.
  - `Limits.EmptyLobbySeconds = 86400`; in `LeaveAsync` (Zeile 406) bei leerer Lobby immer `EmptySince` setzen, nie sofort löschen.
  - Neues Skript `ClaudePet.Server/invite-test.ps1`: erstellen, `leave`, neu beitreten klappt; `/j/K7M3QX` liefert HTML. `chat-test.ps1`, `limits-test.ps1`, `rejoin-test.ps1` bleiben grün.
- [x] **3. Link öffnet die Krabbe** — neu `ClaudePet/Net/LinkHandler.cs` (`Register(exePath)`, `TrySend(profile, link)`, `Listen(profile, onLink)`; Pipe `ClaudePet-link-<profil|default>`, `PipeOptions.CurrentUserOnly`), `Program.cs`, `LocalPetWindow.cs` (`OpenInvite(string link)`)
  - Frage über `ShowChoice` (`PetWindow.cs:414`). Vorrang vor Rundgang (`EndTour`, `LocalPetWindow.cs:509`) und Verstecken.
  - Test: lokaler Server, `--profile 2` plus Link als Argument, einmal kalt, einmal bei laufender Instanz.
- [x] **4. Zurück in die Lobby** — `AppSettings.cs` (`LastLobbyCode`, `LastLobbyServer`, `LastLobbyAt`), `LobbySession.cs` (bei `Joined` merken; `LeaveAsync(bool forget = true)`; bei `Protocol.UnknownCodeText` vergessen), `LocalPetWindow.cs` (`QuitAsync`, Zeile 940, mit `forget: false`; Frage beim Start)
- [x] **5. Menü und Fenster** (`WatchClipboard` ist schon weg; `LobbyWindow.OfferInvite` und `_offeredInvite` sind der Weg einer Einladung ins Fenster, beim Umbau behalten und die beiden Tests anpassen; „Freunde einladen“ nutzt `LastLobbyCode`) — `LocalPetWindow.cs` (`BuildMenuModel` 781, `LobbyMenu` 843, `CopyInvite` 859 → `InviteFriends()`; `WatchClipboard` 356–387 löschen), `LobbyWindow.cs` (Ohne-Lobby-Teil und Code-Block ersetzen, Verlassen mit einem Klick), neu `Windows/ServerWindow.cs`, `Invite.cs` (`FromClipboard` nur noch für „Link einfügen“)
  - Menüpunkt „Lobby …“ behalten: der Rundgang verweist darauf (`LocalPetWindow.cs:549`, `:559`).
  - Fenster per Screenshot prüfen (ohne Lobby, erster Besuch, in der Lobby allein und zu zweit).
- [x] **6. Texte und Gesamttest** — `README.md` (Zeilen um 54–61, 73, 91–101, 151; dort stehen auch noch „2 Minuten“), `Windows/HelpWindow.cs:94`; alle Tests und Skripte; `ClaudePet/update-test.ps1` einmal. Fabian den Browser-Klick mit einem Release-Build testen lassen.
