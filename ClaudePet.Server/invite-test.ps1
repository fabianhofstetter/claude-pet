# Self-check Einladungslinks: Server lokal starten wie bei limits-test.ps1 (Port 5099), dann dieses Skript ausfuehren.
$url = [Uri]"ws://localhost:5099/ws"
function Open { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
function Recv($ws) {
  $buf = New-Object byte[] 8192
  $t = $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)
  if (-not $t.Wait(1500)) { return '{"type":"timeout"}' }
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count)
}
$fail = 0
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }

# Der Link gilt weiter, nachdem alle gegangen sind
$a = Open; Send $a '{"type":"create","name":"A"}'; $code = (Recv $a | ConvertFrom-Json).code
Send $a '{"type":"leave"}'
Start-Sleep -Milliseconds 300
$b = Open; Send $b "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"B`"}"; $j = Recv $b | ConvertFrom-Json
Check "Beitreten klappt, nachdem die letzte Person gegangen ist" ($j.type -eq "joined" -and $j.code -eq $code)

# Die Seite hinter dem Link: fuer jeden Code gleich
$page = Invoke-WebRequest "http://localhost:5099/j/$code" -UseBasicParsing
$other = Invoke-WebRequest "http://localhost:5099/j/ZZZZZZ" -UseBasicParsing
Check "Link liefert eine HTML-Seite" ($page.StatusCode -eq 200 -and $page.Headers["Content-Type"] -like "text/html*")
Check "Seite oeffnet claudepet: und bietet die exe an" ($page.Content -like '*claudepet:*' -and $page.Content -like '*releases/latest/download/ClaudePet.exe*')
Check "Download traegt die Einladung hinter #" ($page.Content -like '*a.href += "#" + link*')
Check "unbekannter Code sieht genauso aus" ($page.Content -eq $other.Content)

# Vorschaubild fuer Discord, WhatsApp und Co.
$img = Invoke-WebRequest "http://localhost:5099/og.png" -UseBasicParsing
Check "Vorschaubild ist ein PNG" ($img.StatusCode -eq 200 -and $img.Headers["Content-Type"] -eq "image/png")
Check "Seite nennt das Vorschaubild mit voller Adresse" ($page.Content -like '*og:image" content="https://localhost:5099/og.png"*')

if ($fail) { "$fail fehlgeschlagen"; exit 1 } else { "Alles OK" }
