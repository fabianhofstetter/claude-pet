# End-to-end: link as argument -> crab asks -> button click -> host sees the guest. Needs debug builds of app and server; run from the repo root.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$exe = (Resolve-Path "ClaudePet\bin\Debug\net11.0-windows\ClaudePet.exe").Path
$server = (Resolve-Path "ClaudePet.Server\bin\Debug\net11.0\ClaudePet.Server.dll").Path
$dir = Join-Path $env:APPDATA "ClaudePet"
$settings = Join-Path $dir "settings-linktest.json"
if (Test-Path $settings) { "ABORT: $settings already exists"; exit 1 }
if (Get-NetTCPConnection -LocalPort 5099 -State Listen -ErrorAction SilentlyContinue) { "ABORT: port 5099 busy"; exit 1 }
New-Item -ItemType Directory -Force $dir | Out-Null

$fail = 0
function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }
$url = [Uri]"ws://localhost:5099/ws"
function Open { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
$pending = @{}
function WaitFor($ws, $type, $ms = 8000) {
  $end = (Get-Date).AddMilliseconds($ms)
  while ((Get-Date) -lt $end) {
    if (-not $pending.ContainsKey($ws)) { $buf = New-Object byte[] 8192; $pending[$ws] = @($buf, $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)) }
    $buf, $t = $pending[$ws]
    $left = [Math]::Max(1, [int]($end - (Get-Date)).TotalMilliseconds)
    if (-not $t.Wait($left)) { return $null }
    $pending.Remove($ws)
    $m = [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count) | ConvertFrom-Json
    if ($m.type -eq $type) { return $m }
  }
  $null
}
function Elements($procId) {
  $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $procId)
  foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $cond)) {
    $w
    $w.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)
  }
}
function WaitText($procId, $pattern, $sec = 10) {
  $end = (Get-Date).AddSeconds($sec)
  while ((Get-Date) -lt $end) {
    $hit = Elements $procId | ForEach-Object { try { if (-not $_.Current.IsOffscreen) { $_.Current.Name } } catch {} } | Where-Object { $_ -like $pattern } | Select-Object -First 1
    if ($hit) { return $hit }
    Start-Sleep -Milliseconds 300
  }
  $null
}
function Click($procId, $name) {
  $end = (Get-Date).AddSeconds(8)
  while ((Get-Date) -lt $end) {
    foreach ($e in Elements $procId) {
      try {
        if ($e.Current.Name -eq $name -and $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and -not $e.Current.IsOffscreen) {
          $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke(); return $true
        }
      } catch {}
    }
    Start-Sleep -Milliseconds 300
  }
  $false
}
function Link($code, $h = "localhost") { "claudepet:http://${h}:5099/j/$code" }
function Second($link) {
  $p = Start-Process $exe -ArgumentList "--profile linktest $link" -PassThru
  if (-not $p.WaitForExit(10000)) { Stop-Process -Id $p.Id -Force; return $false }
  Start-Sleep -Milliseconds 800
  $true
}

# CreateProcess instead of the shell: SmartScreen would stop an exe with a download mark.
function Restart {
  if ($script:pet -and -not $script:pet.HasExited) { Stop-Process -Id $script:pet.Id -Force; $script:pet.WaitForExit(5000) | Out-Null }
  $info = New-Object System.Diagnostics.ProcessStartInfo($exe, "--profile linktest")
  $info.UseShellExecute = $false
  $script:pet = [System.Diagnostics.Process]::Start($info)
}

$srv = $null; $pet = $null
try {
  $env:PORT = "5099"
  $srv = Start-Process dotnet -ArgumentList "`"$server`"" -PassThru -WindowStyle Hidden
  Start-Sleep -Seconds 3
  $h1 = Open; Send $h1 '{"type":"create","name":"Host1"}'; $c1 = (WaitFor $h1 "joined").code
  $h2 = Open; Send $h2 '{"type":"create","name":"Host2"}'; $c2 = (WaitFor $h2 "joined").code

  # 1. cold start, name never chosen, no server known
  Set-Content $settings '{"Name":"Linktest","NameChosen":false,"Welcomed":true,"ShowTyping":false,"HelpSeen":true}' -Encoding utf8
  $pet = Start-Process $exe -ArgumentList "--profile linktest $(Link $c1)" -PassThru
  $q = WaitText $pet.Id "Du bist eingeladen*" 15
  Check "cold start asks in the name window: $q" ($q -eq "Du bist eingeladen." -and $null -ne (WaitText $pet.Id "Dein Name"))
  Check "nobody joins before an answer" ($null -eq (WaitFor $h1 "playerJoined" 1500))
  Check "one click on Beitreten" (Click $pet.Id "Beitreten")
  $m = WaitFor $h1 "playerJoined"
  Check "host 1 sees the guest" ($m.name -eq "Linktest")
  foreach ($e in Elements $pet.Id) { try { if ($e.Current.Name -like "*Lobby*" -and $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window) { $e.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } } catch {} }
  Start-Sleep -Seconds 1

  # 2. same lobby again, crab already running
  Check "second start hands over and exits" (Second (Link $c1))
  Check "same lobby: already in" ($null -ne (WaitText $pet.Id "Du bist schon drin.*"))

  # 3. switch to another lobby
  Check "second start for lobby 2" (Second (Link $c2))
  $q = WaitText $pet.Id "Du bist eingeladen*"
  Check "asks to switch: $q" ($q -like "Du bist eingeladen. Lobby wechseln?*")
  Check "click Beitreten" (Click $pet.Id "Beitreten")
  Check "host 2 sees the guest" ($null -ne (WaitFor $h2 "playerJoined"))
  Check "crab says who is there" ($null -ne (WaitText $pet.Id "Du bist drin! Host2 ist hier.*" 4))
  Check "host 1 sees the guest leave" ($null -ne (WaitFor $h1 "playerLeft"))
  Start-Sleep -Seconds 1

  # 4. second link while the question is open: the newer one wins
  Check "link to a missing lobby" (Second (Link "ZZZZZZ"))
  Check "link to lobby 1 on top" (Second (Link $c1))
  Check "click Beitreten" (Click $pet.Id "Beitreten")
  Check "newer link wins" ($null -ne (WaitFor $h1 "playerJoined"))
  Start-Sleep -Seconds 1

  # 5. other server host is named; declining does nothing
  Check "link via another host name" (Second (Link $c2 "127.0.0.1"))
  $q = WaitText $pet.Id "Du bist eingeladen*"
  Check "question names the server: $q" ($q -like "*(Server: 127.0.0.1*")
  Check "click Nein danke" (Click $pet.Id "Nein danke")
  Check "nothing happens" ($null -eq (WaitFor $h2 "playerJoined" 1500))

  # 6. lobby is gone
  Check "link to a missing lobby" (Second (Link "ZZZZZZ"))
  Check "click Beitreten" (Click $pet.Id "Beitreten")
  $e = WaitText $pet.Id "Diese Lobby gibt es nicht mehr*"
  Check "says the lobby is gone: $e" ($null -ne $e)

  # 7. first start: the tour pauses for the invite and goes on afterwards
  Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null
  Set-Content $settings '{"Name":"Linktest","NameChosen":false,"Welcomed":false,"ShowTyping":false}' -Encoding utf8
  $pet = Start-Process $exe -ArgumentList "--profile linktest" -PassThru
  Check "first start reaches the color question" ($null -ne (WaitText $pet.Id "Welche Farbe*" 90))
  Check "link during the color question" (Second (Link $c2))
  Check "invite comes first" ($null -ne (WaitText $pet.Id "Du bist eingeladen*"))
  Check "no tour while the name window is open" ($null -eq (WaitText $pet.Id "Welche Farbe*" 7))
  Check "click Beitreten in the window" (Click $pet.Id "Beitreten")
  Check "host 2 sees the guest" ($null -ne (WaitFor $h2 "playerJoined"))
  foreach ($w in Elements $pet.Id) { try { if ($w.Current.Name -like "*Lobby*" -and $w.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window) { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } } catch {} }
  Check "the color question comes back" ($null -ne (WaitText $pet.Id "Welche Farbe*" 30))

  # The server drops hosts that nobody reads for long: fresh ones for the last part.
  $h1 = Open; Send $h1 '{"type":"create","name":"Host1"}'; $c1 = (WaitFor $h1 "joined").code

  # 8. the exe was downloaded from an invitation page: the crab asks by itself, until the invite is answered
  Set-Content $settings '{"Name":"Linktest","NameChosen":false,"Welcomed":true,"ShowTyping":false,"HelpSeen":true}' -Encoding utf8
  Set-Content -LiteralPath $exe -Stream Zone.Identifier "[ZoneTransfer]`r`nZoneId=3`r`nHostUrl=http://127.0.0.1/asset?sig=1#http://localhost:5099/j/$c1"
  Restart
  Check "first start asks without a link" ($null -ne (WaitText $pet.Id "Du bist eingeladen."))
  Restart
  Check "unanswered: asks again" ($null -ne (WaitText $pet.Id "Du bist eingeladen."))
  Check "click Beitreten" (Click $pet.Id "Beitreten")
  Check "host 1 sees the guest" ($null -ne (WaitFor $h1 "playerJoined"))
  Start-Sleep -Seconds 1 # the crab gets its own answer from the server and saves
  Check "invite is noted as done" ((Get-Content $settings -Raw | ConvertFrom-Json).DownloadInvite -like "$c1@*")
  Restart
  Check "joined: does not ask again" ($null -eq (WaitText $pet.Id "Du bist eingeladen*" 5))
  Set-Content -LiteralPath $exe -Stream Zone.Identifier "[ZoneTransfer]`r`nZoneId=3`r`nHostUrl=http://127.0.0.1/asset?sig=1#http://localhost:5099/j/$c2"
  Restart
  Check "a new download asks in the bubble" ($null -ne (WaitText $pet.Id "Du bist eingeladen. Lobby beitreten?*"))
  Check "click Nein danke" (Click $pet.Id "Nein danke")
  Start-Sleep -Seconds 1
  Restart
  Check "declined: does not ask again" ($null -eq (WaitText $pet.Id "Du bist eingeladen*" 5))

  # 9. the real thing for an invited friend: no settings at all, a fresh download, the tour not yet begun
  Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null
  Remove-Item $settings
  $h3 = Open; Send $h3 '{"type":"create","name":"Host3"}'; $c3 = (WaitFor $h3 "joined").code
  Set-Content -LiteralPath $exe -Stream Zone.Identifier "[ZoneTransfer]`r`nZoneId=3`r`nHostUrl=http://127.0.0.1/asset?sig=1#http://localhost:5099/j/$c3"
  Restart
  Check "very first start asks" ($null -ne (WaitText $pet.Id "Du bist eingeladen."))
  Check "the tour waits" ($null -eq (WaitText $pet.Id "Hallo! Streichle*" 9))
  Check "click Beitreten" (Click $pet.Id "Beitreten")
  Check "host 3 sees the guest" ($null -ne (WaitFor $h3 "playerJoined"))
  foreach ($w in Elements $pet.Id) { try { if ($w.Current.Name -like "*Lobby*" -and $w.Current.ControlType -eq [System.Windows.Automation.ControlType]::Window) { $w.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } } catch {} }
  Check "then the tour begins" ($null -ne (WaitText $pet.Id "Hallo! Streichle*" 30))
}
catch { "ABORTED: $_"; $fail++ } # sonst meldete ein abgebrochener Lauf "All OK"
finally {
  if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null }
  if ($srv) { Stop-Process -Id $srv.Id -Force }
  Remove-Item -LiteralPath $exe -Stream Zone.Identifier -ErrorAction SilentlyContinue
  Remove-Item $settings -ErrorAction SilentlyContinue
}
if ($fail) { "$fail failed" } else { "All OK" }
