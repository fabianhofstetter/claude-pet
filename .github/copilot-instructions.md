# Hinweise für Copilot (Code-Review)

- Antworte auf Deutsch, knapp. Nur echte Fehler melden (falsches Verhalten, Absturz, Sicherheit, Datenschutz), keine Stilvorschläge.
- Windows-Desktop-App (WPF/WinForms, .NET) in `ClaudePet/`, Lobby-Server (ASP.NET, WebSocket) in `ClaudePet.Server/`, gemeinsames Protokoll in `ClaudePet.Shared/`.
- Der Server ist ohne Anmeldung offen: Eingaben vom Netz immer prüfen und begrenzen (Länge, Rate, Anzahl), die Grenzen im README gelten.
- Tastendrücke und Inhalt der Zwischenablage dürfen nie gesendet oder gespeichert werden; gesendet wird nur, was das README unter „Privacy“ nennt.
- Barrierefreiheit (Tastatur, Screenreader, „Ruhig“-Modus) nicht verschlechtern.
