# Self-check Chat, Zwicken, Emotes, Profil und Aktionen: Server lokal starten wie bei limits-test.ps1 (Port 5099), dann dieses Skript ausfuehren.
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
$p = Open; Send $p '{"type":"create","name":"Offen","public":true,"color":"teal","hat":"hut"}'; [void](Recv $p)
$l = Open; Send $l '{"type":"list"}'; $m = Recv $l | ConvertFrom-Json
Check "Liste zeigt die offene Lobby, nicht die private" ($m.type -eq "lobbies" -and ($m.lobbies | Where-Object host -eq "Offen").count -eq 1 -and -not ($m.lobbies | Where-Object code -eq $code))
$o = $m.lobbies | Where-Object host -eq "Offen"
Check "Liste zeigt Farbe und Zubehoer des Gastgebers" ($o.color -eq "teal" -and $o.hat -eq "hut")
# Profil aendern, auch in der Lobby: alle anderen sehen es, spaeter Beitretende auch
Start-Sleep -Milliseconds 500
Send $a '{"type":"profile","name":"Neu","color":"teal","hat":"hut"}'
$m = Recv $b | ConvertFrom-Json
Check "B sieht As neues Profil" ($m.type -eq "profile" -and $m.id -eq $j.id -and $m.name -eq "Neu" -and $m.color -eq "teal" -and $m.hat -eq "hut")
Start-Sleep -Milliseconds 500
Send $a '{"type":"profile","name":"Neu","color":"gruen-bunt","hat":"<x>"}'
$m = Recv $b | ConvertFrom-Json
Check "unbekannte Farbe wird orange, unbekanntes Zubehoer faellt weg" ($m.color -eq "orange" -and $null -eq $m.hat)
Send $a '{"type":"profile","name":"Neu","color":"teal","hat":"brille"}'
Check "zweites Profil in 400 ms faellt weg" ((Recv $b 300) -eq "<timeout>")
Start-Sleep -Milliseconds 500
Send $a '{"type":"profile","name":"Neu","color":"teal","hat":"brille"}'
[void](Recv $b)
$c = Open; Send $c "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"C`",`"hat`":`"schleife`"}"; $jc = Recv $c | ConvertFrom-Json
$pa = $jc.players | Where-Object id -eq $j.id
Check "C sieht As Profil schon beim Beitritt" ($pa.name -eq "Neu" -and $pa.color -eq "teal" -and $pa.hat -eq "brille")
[void](Recv $a); [void](Recv $b) # playerJoined C

# Aktionen
Send $a "{`"type`":`"interact`",`"targetId`":`"$($jb.id)`",`"anim`":`"hug`"}"
$m = Recv $b | ConvertFrom-Json
Check "B wird von A umarmt" ($m.type -eq "interacted" -and $m.anim -eq "hug" -and $m.text -eq "Neu")
Check "C bekommt eine Umarmung fuer B nicht" ((Recv $c 500) -eq "<timeout>")
Start-Sleep -Milliseconds 700
Send $a "{`"type`":`"interact`",`"targetId`":`"$($jb.id)`",`"anim`":`"<script>`"}"
Check "unbekannte Aktion faellt weg" ((Recv $b 500) -eq "<timeout>")
Send $a '{"type":"interact","anim":"hug"}'
Check "Umarmen ohne Ziel faellt weg" ((Recv $b 500) -eq "<timeout>")
Start-Sleep -Milliseconds 700
Send $a '{"type":"interact","anim":"dance"}'
$m1 = Recv $b | ConvertFrom-Json; $m2 = Recv $c | ConvertFrom-Json
Check "Tanzen ohne Ziel erreicht alle anderen" ($m1.anim -eq "dance" -and $m2.anim -eq "dance")
Send $a "{`"type`":`"interact`",`"targetId`":`"$($jb.id)`",`"anim`":`"tickle`"}"
Check "zweite Aktion in 0,6 s faellt weg" ((Recv $b 300) -eq "<timeout>")
"FAILS=$fail"
