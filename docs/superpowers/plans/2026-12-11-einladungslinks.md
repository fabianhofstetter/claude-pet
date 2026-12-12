# Einladungslinks und einfachere Lobby – Plan und Übergabe

**Spec:** `docs/superpowers/specs/2026-12-11-einladungslinks-design.md` (von Fabian am 11.12.2026 freigegeben, „Ja, bauen“). Zuerst lesen; hier steht nur, was dort fehlt.

## Stand
- Zweig `claude/objective-ptolemy-2283d9`. Enthält das unveröffentlichte Auto-Update (Merge `d0a5e24`). Design: `6f66e25`.
- Task 1 (`f38d0ae`), 2 (`383715f`), 3 (`cdf2f59`) und 4 (`70c6b5a`) sind fertig und getestet: `tests/InviteTests.cs`, die Server-Skripte, `ClaudePet/link-test.ps1`, `ClaudePet/lobby-back-test.ps1` (beide brauchen Debug-Builds von App und Server).
- Task 5 ist fertig und getestet: `ClaudePet/invite-friends-test.ps1` (Menü über das Tray-Symbol und Lobby-Fenster, ohne Maus), dazu Screenshots aller Fensterzustände.
- Offen: Link-Seite noch nicht im Browser angesehen; Browser-Klick mit Release-Build (Registry) ungetestet; „Beenden“ nicht per Klick geprüft.
- Entschieden: Der erste Rundgang pausiert für eine Einladung und wird danach nachgeholt (gebaut, in `link-test.ps1` geprüft).
- Entschieden (Task 5): „Freunde einladen“ geht nur dann in die gemerkte Lobby zurück, wenn sie auf dem eingetragenen Server lag, sonst entsteht eine neue. Solange eine Einladung wartet, zeigt das Fenster nur „Beitreten“. „Eigener Server …“ steht auch in der Lobby im Menü; Link und Neuverbinden nehmen den Server der Lobby.
- Nächster Schritt: Task 6.
- Ausführung: selbst in der Sitzung (superpowers:executing-plans), ein Commit je Task.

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
- [ ] **6. Texte und Gesamttest** — `README.md` (Zeilen um 54–61, 73, 91–101, 151; dort stehen auch noch „2 Minuten“), `Windows/HelpWindow.cs:94`; alle Tests und Skripte; `ClaudePet/update-test.ps1` einmal. Fabian den Browser-Klick mit einem Release-Build testen lassen.
