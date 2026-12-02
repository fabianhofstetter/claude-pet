# Self-check: Server lokal starten wie bei limits-test.ps1 (Port 5099), dann dieses Skript ausfuehren.
# Geister-Krabbe: B verliert die Verbindung, ohne dass der Server es merkt (Schlaf, WLAN weg), und tritt mit neuer Verbindung wieder bei.
$url = [Uri]"ws://localhost:5099/ws"
function Open { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
function Recv($ws, [int]$ms = 1500) {
  # Ein Empfang, der in die Zeitgrenze lief, bleibt offen und wird beim naechsten Aufruf weiterverwendet.
  if (-not $script:pending.ContainsKey($ws)) { $buf = New-Object byte[] 8192; $script:pending[$ws] = @($buf, $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)) }
  $buf, $t = $script:pending[$ws]
  try { if (-not $t.Wait($ms)) { return "<timeout>" } } catch { $script:pending.Remove($ws); return "<close>" }
  $script:pending.Remove($ws)
  if ($t.Result.MessageType -eq 'Close') { return "<close>" }
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count)
}
$fail = 0
$pending = @{}
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }

$a = Open; Send $a '{"type":"create","name":"A"}'; $j = Recv $a | ConvertFrom-Json; $code = $j.code
$b1 = Open; Send $b1 "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"B`"}"; $jb = Recv $b1 | ConvertFrom-Json
[void](Recv $a) # playerJoined B1
# B1 bleibt offen (Server merkt den Abbruch nicht), B2 kommt mit dem Schlüssel aus "joined" wieder
$b2 = Open; Send $b2 "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"B`",`"rejoin`":`"$($jb.rejoin)`"}"; [void](Recv $b2)
$msgs = @(Recv $a; Recv $a)
Check "A bekommt playerLeft fuer die alte B-Verbindung: $msgs" (($msgs -join ' ') -like "*playerLeft*$($jb.id)*")
# Fremder Schluessel wirft niemanden raus
$c = Open; Send $c "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"C`",`"rejoin`":`"$($jb.id)`"}"; [void](Recv $c)
$m = @(Recv $a 800; Recv $a 800)
Check "Id als Schluessel wirft niemanden raus: $m" (-not (($m -join ' ') -like '*playerLeft*'))

# Ziehen: C setzt As Krabbe ab, A bekommt "placed" mit der Stelle
Send $c "{`"type`":`"place`",`"targetId`":`"$($j.id)`",`"x`":0.25,`"y`":0.5}"
$m = Recv $a
Check "A bekommt placed: $m" ($m -like '*placed*0.25*')
"FAILS=$fail"
