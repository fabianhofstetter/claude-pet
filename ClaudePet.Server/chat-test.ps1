# Self-check Chat und Zwicken: Server lokal starten wie bei limits-test.ps1 (Port 5099), dann dieses Skript ausfuehren.
$url = [Uri]"ws://localhost:5099/ws"
function Open { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
function Recv($ws, [int]$ms = 1500) {
  if (-not $script:pending.ContainsKey($ws)) { $buf = New-Object byte[] 8192; $script:pending[$ws] = @($buf, $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)) }
  $buf, $t = $script:pending[$ws]
  try { if (-not $t.Wait($ms)) { return "<timeout>" } } catch { $script:pending.Remove($ws); return "<close>" }
  $script:pending.Remove($ws)
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count)
}
$fail = 0
$pending = @{}
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }

$a = Open; Send $a '{"type":"create","name":"A"}'; $j = Recv $a | ConvertFrom-Json; $code = $j.code
$b = Open; Send $b "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"B`"}"; $jb = Recv $b | ConvertFrom-Json
[void](Recv $a) # playerJoined B

$long = "x" * 300
Send $a "{`"type`":`"chat`",`"text`":`"Hallo\nWelt $long`"}"
$m = Recv $b | ConvertFrom-Json
Check "B bekommt den Chat von A mit As Id" ($m.type -eq "chat" -and $m.id -eq $j.id)
Check "ohne Zeilenumbruch, auf 100 Zeichen gekuerzt: $($m.text.Length)" ($m.text.Length -eq 100 -and $m.text -notmatch "`n")
Send $a '{"type":"chat","text":"gleich nochmal"}'
Check "zweite Zeile in derselben Sekunde faellt weg" ((Recv $b 800) -eq "<timeout>")
Start-Sleep -Milliseconds 1100
Send $a '{"type":"chat","text":"   "}'
Check "leere Zeile geht nicht raus" ((Recv $b 800) -eq "<timeout>")

Send $b "{`"type`":`"poke`",`"targetId`":`"$($j.id)`"}"
$m = Recv $a | ConvertFrom-Json
Check "A wird von B gezwickt" ($m.type -eq "poked" -and $m.text -eq "B")

# Emotes und offene Lobbys
Send $a '{"type":"emote","anim":"baeh"}'
$m = Recv $b | ConvertFrom-Json
Check "B sieht As Emote" ($m.type -eq "emote" -and $m.anim -eq "baeh" -and $m.id -eq $j.id)
Start-Sleep -Milliseconds 600
Send $a '{"type":"emote","anim":"<script>"}'
Check "unbekanntes Emote faellt weg" ((Recv $b 800) -eq "<timeout>")
$p = Open; Send $p '{"type":"create","name":"Offen","public":true}'; [void](Recv $p)
$l = Open; Send $l '{"type":"list"}'; $m = Recv $l | ConvertFrom-Json
Check "Liste zeigt die offene Lobby, nicht die private" ($m.type -eq "lobbies" -and ($m.lobbies | Where-Object host -eq "Offen").count -eq 1 -and -not ($m.lobbies | Where-Object code -eq $code))
"FAILS=$fail"
