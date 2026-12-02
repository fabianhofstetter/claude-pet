# Self-check der Server-Grenzen. Server lokal starten: $env:PORT="5099"; dotnet run --project ClaudePet.Server, dann dieses Skript ausführen.
$url = [Uri]"ws://localhost:5099/ws"
$fail = 0
function Open([string]$fwd) {
  $ws = New-Object System.Net.WebSockets.ClientWebSocket
  if ($fwd) { $ws.Options.SetRequestHeader("X-Forwarded-For", $fwd) }
  $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws
}
function Send($ws, [string]$json) {
  $b = [Text.Encoding]::UTF8.GetBytes($json)
  $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait()
}
function Recv($ws, [int]$ms = 1500) {
  $buf = New-Object byte[] 8192
  $t = $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)
  try { if (-not $t.Wait($ms)) { return "<timeout>" } } catch { return "<close>" }
  if ($t.Result.MessageType -eq 'Close') { return "<close>" }
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count)
}
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }

# 1) 12 Verbindungen je Adresse erlaubt, die 13. bekommt einen Fehlertext
$conns = 1..12 | % { Open "203.0.113.5" }
$extra = Open "203.0.113.5"
$r = Recv $extra
Check "13. Verbindung abgewiesen: $r" ($r -like '*zu viele Krabben*')
# andere Adresse kommt weiter rein (Header vom lokalen Proxy wird geglaubt)
$other = Open "198.51.100.7"
Send $other '{"type":"create","name":"T","color":"orange"}'
$r = Recv $other
Check "andere Adresse darf rein: $r" ($r -like '*joined*')
# gefälschter erster Eintrag zählt nicht: letzter Eintrag ist 203.0.113.5 -> abgewiesen
$spoof = Open "1.2.3.4, 203.0.113.5"
$r = Recv $spoof
Check "gefälschter Vorspann ändert nichts: $r" ($r -like '*zu viele Krabben*')
$conns | % { $_.Abort() }; $extra.Abort(); $spoof.Abort()
Start-Sleep -Milliseconds 300

# 2) Beitrittsversuche: 20 pro Minute, der 21. wird gebremst
$j = Open "192.0.2.9"
$last = ""
1..21 | % { Send $j '{"type":"join","code":"AAAAAA","name":"T"}'; $last = Recv $j }
Check "21. Beitritt gebremst: $last" ($last -like '*Beitrittsversuche*')
$j.Abort()

# 3) Flut: mehr als 40 Nachrichten in einer Sekunde -> Verbindung zu
$f = Open "192.0.2.10"
try { 1..60 | % { Send $f '{"type":"state","x":0.5}' } } catch {}
$r = Recv $f 2000
Check "Flut beendet die Verbindung: $r" ($r -eq '<close>' -or $f.State -ne 'Open')

# 4) Lobby-Obergrenze: 100 offen, die 101. bekommt einen Fehlertext
$owners = 0..100 | % { $c = Open "10.9.$([int]($_ / 100)).$($_ % 100)"; Send $c '{"type":"create","name":"T"}'; [void](Recv $c); $c }
$o = Open "10.99.0.1"
Send $o '{"type":"create","name":"T"}'
$r = Recv $o
Check "101. Lobby abgewiesen: $r" ($r -like '*zu viele Lobbys*')
"FAILS=$fail"

