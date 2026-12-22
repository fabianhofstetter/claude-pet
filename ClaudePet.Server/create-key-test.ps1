# Self-check für CREATE_KEY. Server lokal starten: $env:PORT="5099"; $env:CREATE_KEY="test-key"; dotnet run --project ClaudePet.Server, dann dieses Skript ausführen.
$url = [Uri]"ws://localhost:5099/ws"
$fail = 0
# Jede Verbindung mit eigener Test-Adresse: Versuche zählen je Adresse.
function Open([string]$ip) { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.Options.SetRequestHeader("X-Forwarded-For", $ip); $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
function Recv($ws, [int]$ms = 1500) {
  $buf = New-Object byte[] 8192
  $t = $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)
  try { if (-not $t.Wait($ms)) { return "<timeout>" } } catch { return "<close>" }
  if ($t.Result.MessageType -eq 'Close') { return "<close>" }
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count)
}
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }

# 1) Erstellen nur mit dem richtigen Schlüssel
$s = Open "203.0.113.1"
Send $s '{"type":"create","name":"Fremd"}'; $r = Recv $s
Check "ohne Schlüssel abgelehnt: $r" ($r -like '*error*schon einmal eingeladen*')
Send $s '{"type":"create","name":"Fremd","key":"falsch"}'; $r = Recv $s
Check "falscher Schlüssel abgelehnt: $r" ($r -like '*error*schon einmal eingeladen*')
$h = Open "203.0.113.2"
Send $h '{"type":"create","name":"Host","key":"test-key"}'; $r = Recv $h
Check "richtiger Schlüssel: $r" ($r -like '*joined*')
$code = ($r | ConvertFrom-Json).code

# 2) Wer beitritt, bekommt den Schlüssel; eine Ablehnung wirft niemanden aus seiner Lobby
$g = Open "203.0.113.3"
Send $g "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"Gast`"}"; $r = Recv $g
Check "Gast bekommt den Schlüssel: $r" (($r | ConvertFrom-Json).key -eq 'test-key')
[void](Recv $h) # playerJoined
Send $g '{"type":"create","name":"Gast","key":"falsch"}'; [void](Recv $g)
$r = Recv $h 800
Check "abgelehnter Gast bleibt in der Lobby: $r" ($r -eq '<timeout>')

# 3) Offene Lobbys kann jeder abfragen: dort gibt es keinen Schlüssel
$p = Open "203.0.113.4"
Send $p '{"type":"create","name":"Offen","key":"test-key","public":true}'; $open = (Recv $p | ConvertFrom-Json).code
$f = Open "203.0.113.5"
Send $f "{`"type`":`"join`",`"code`":`"$open`",`"name`":`"Fremd`"}"; $r = Recv $f
Check "offene Lobby verrät ihn nicht: $r" ($r -like '*joined*' -and $r -notlike '*test-key*')

# 4) Durchprobieren wird gebremst, auch wenn der richtige dabei wäre
$t = Open "203.0.113.6"
1..20 | % { Send $t "{`"type`":`"create`",`"key`":`"x$_`"}"; [void](Recv $t) }
Send $t '{"type":"create","key":"test-key"}'; $r = Recv $t
Check "21. Versuch gebremst: $r" ($r -like '*error*Zu viele Versuche*')
"FAILS=$fail"
