# Lobby-Schlüssel Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Auf einem Server mit `CREATE_KEY` erstellt nur Lobbys, wer schon einmal über eine Einladung beigetreten ist.

**Architecture:** Ein gemeinsamer Schlüssel. Der Server gibt ihn in `joined` mit und verlangt ihn in `create`; die App speichert ihn neben der Server-Adresse.

**Tech Stack:** .NET 11, ASP.NET Core WebSocket, WPF, PowerShell-Tests.

**Spec:** `docs/superpowers/specs/2026-12-22-lobby-schluessel-design.md`

## Global Constraints

- Ohne (oder mit leerem) `CREATE_KEY` verhält sich der Server wie bisher; `limits-`, `rejoin-`, `chat-`, `invite-test.ps1` laufen unverändert.
- Der Schlüssel steht nie in einer Adresse, einem Link oder einem Log und geht nur an den Server, zu dem er gehört.
- Ablehnung wörtlich: „Neue Lobbys kann hier nur öffnen, wer schon einmal eingeladen war. Lass dir einen Link schicken und tritt einmal bei. Hilft das nicht, such im Menü nach Updates.“
- Keine neuen Abhängigkeiten. Nur lokal: kein Push, kein Release, keine Änderung am Pi.

## Review Focus

- Abgelehnt, während man in einer Lobby ist: man bleibt drin (Task 1).
- Schlüssel durchprobieren: nach 20 Versuchen pro Minute und Anschluss ist Schluss, auch mit dem richtigen (Task 1).
- Fremder holt sich den Schlüssel über die Liste offener Lobbys: `joined` ohne `key` (Task 1).
- Beitritt auf einem anderen Server ohne Schlüssel: der alte ist weg (Task 2).
- Adresse im Fenster geändert: das Schlüsselfeld ist leer (Task 2).

---

### Task 1: Server verlangt und verteilt den Schlüssel

**Files:**
- Modify: `ClaudePet.Shared/Protocol.cs` (`NetMessage`), `ClaudePet.Server/Program.cs` (Start, `LobbyManager`)
- Test: `ClaudePet.Server/create-key-test.ps1` (neu)

**Interfaces:**
- Produces: `public string? NetMessage.Key`; Umgebungsvariable `CREATE_KEY`; `LobbyManager(ILogger log, string? createKey)`

- [ ] **Step 1: Test schreiben.** Gegen einen Server auf Port 5099 mit `CREATE_KEY=test-key`:
  - `create` ohne `key` und mit `"key":"falsch"` → `error` mit `*schon einmal eingeladen*`
  - `create` mit `"key":"test-key"` → `joined`
  - `join` in diese Lobby → `joined` mit `key` = `test-key`
  - der Gast schickt `create` mit falschem Schlüssel → `error`, und der Gastgeber bekommt **kein** `playerLeft`
  - Lobby mit `"public":true` → `join` liefert `joined` ohne `key`
  - 20 falsche Versuche von einer Adresse, dann der richtige Schlüssel → `error` mit `*Zu viele Versuche*`
- [ ] **Step 2: Laufen lassen,** erwartet: FAIL bei allen Ablehnungen (der Server kennt den Schlüssel noch nicht).
- [ ] **Step 3: Umsetzen.** Prüfung in `CreateAsync` vor `LeaveAsync(c)`, erst `_joins.Allow(c.Ip)`, dann `CryptographicOperations.FixedTimeEquals` über die UTF-8-Bytes. `JoinAsync` setzt `Key = lobby.Public ? null : _createKey`. Beim Start eine Logzeile, ob ein Schlüssel verlangt wird.
- [ ] **Step 4: Laufen lassen,** erwartet: `FAILS=0`; danach die vier alten Server-Tests ohne `CREATE_KEY`, ebenfalls ohne Fehler.
- [ ] **Step 5: Commit.**

### Task 2: App merkt sich den Schlüssel

**Files:**
- Modify: `ClaudePet/AppSettings.cs`, `ClaudePet/Net/LobbySession.cs` (`CreateAsync`, `Joined`), `ClaudePet/Windows/ServerWindow.cs`, `README.md`
- Test: `ClaudePet/invite-friends-test.ps1` (Abschnitt 12)

**Interfaces:**
- Consumes: `NetMessage.Key`
- Produces: `public string? AppSettings.ServerKey` (null = keiner)

- [ ] **Step 1: Test schreiben.** Server neu starten mit `CREATE_KEY=test-key`, dann mit der echten App:
  - „Freunde einladen“ ohne Schlüssel → Text `*schon einmal eingeladen*`, keine Lobby gemerkt
  - über einen Link beitreten → `ServerKey` in den Einstellungen ist `test-key`
  - Lobby verlassen, „Freunde einladen“ → neue Lobby, Link in der Zwischenablage enthält den Schlüssel nicht
  - Fenster „Eigener Server“: Feld „Schlüssel“ zeigt `test-key`; Adresse ändern → Feld leer
  - gespeicherte Adresse `ws://127.0.0.1:5098/ws` mit Schlüssel `alt`, Beitritt auf einem Server ohne Schlüssel → `ServerKey` leer
- [ ] **Step 2: Laufen lassen,** erwartet: FAIL in Abschnitt 12, die Abschnitte 1 bis 11 OK.
- [ ] **Step 3: Umsetzen.** In `Joined`: Ändert `_pendingServer` die Adresse (ohne Groß/Klein), `ServerKey = null`. Danach `m.Key` übernehmen, wenn `_connectedUrl` die eingetragene Adresse ist. Beides vor `RememberLobby()`, das speichert.
- [ ] **Step 4: README:** `CREATE_KEY` unter „Eigener Lobby-Server“, „ohne Anmeldung offen“, Datenschutz deutsch und englisch, Testliste.
- [ ] **Step 5: Laufen lassen,** erwartet: `All OK`; dazu `link-test.ps1` und `lobby-back-test.ps1`.
- [ ] **Step 6: Commit.**

---

## Übergabe (22.12.2026; nach dem Bau löschen)

- **Freigabe:** Fabian hat den Entwurf freigegeben und „lokal bauen“ gesagt. Direkt in der Sitzung umsetzen (superpowers:executing-plans), nicht noch einmal fragen.
- **Zweig:** `claude/server-creation-access-control-c8eed0` (Worktree), nichts gepusht. Entwurf: Commit `f3626ad`.
- **Stand:** Task 1 offen, Task 2 offen. Noch kein Produktcode geändert; der Debug-Build der Lösung läuft ohne Fehler und Warnungen.
- **Offene Review-Punkte:** keine, es gab noch kein Review. Zu prüfen sind die fünf Punkte unter „Review Focus“.
- **Achtung beim Testen:** Eine laufende `ClaudePet.exe` ist Fabians eigene Krabbe, nicht beenden. Die App-Tests überschreiben kurz die Zwischenablage und stellen sie wieder her.
- **Nächster Schritt:** Task 1, Step 1 (`ClaudePet.Server/create-key-test.ps1`).
