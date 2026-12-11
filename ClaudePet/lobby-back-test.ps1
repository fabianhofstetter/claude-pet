# End-to-end: crab asks after a restart whether to go back to the last lobby. Needs debug builds; run from the repo root.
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

$srv = $null; $pet = $null
function Saved { Get-Content $settings -Raw | ConvertFrom-Json }
function Restart {
  if ($script:pet -and -not $script:pet.HasExited) { Stop-Process -Id $script:pet.Id -Force; $script:pet.WaitForExit(5000) | Out-Null }
  $script:pet = Start-Process $exe -ArgumentList "--profile linktest" -PassThru
}
try {
  $env:PORT = "5099"
  $srv = Start-Process dotnet -ArgumentList "`"$server`"" -PassThru -WindowStyle Hidden
  Start-Sleep -Seconds 3
  $h1 = Open; Send $h1 '{"type":"create","name":"Host1"}'; $c1 = (WaitFor $h1 "joined").code

  Set-Content $settings '{"Name":"Linktest","NameChosen":true,"Welcomed":true,"ShowTyping":false,"HelpSeen":true}' -Encoding utf8
  $pet = Start-Process $exe -ArgumentList "--profile linktest claudepet:http://localhost:5099/j/$c1" -PassThru
  Check "join by link" ((Click $pet.Id "Beitreten") -and $null -ne (WaitFor $h1 "playerJoined"))
  Start-Sleep -Seconds 1
  Check "lobby is remembered" ((Saved).LastLobbyCode -eq $c1)

  Restart # killed, like a PC shutdown
  Check "asks after restart" ($null -ne (WaitText $pet.Id "Zur*ck in deine Lobby?*" 15))
  Check "click Ja" (Click $pet.Id "Ja")
  Check "back in the lobby" ($null -ne (WaitFor $h1 "playerJoined"))
  Start-Sleep -Seconds 1

  Restart
  Check "asks again" ($null -ne (WaitText $pet.Id "Zur*ck in deine Lobby?*" 15))
  Check "click Nein danke" (Click $pet.Id "Nein danke")
  Start-Sleep -Seconds 1
  Check "forgotten after Nein danke" ((Saved).LastLobbyCode -eq "")
  Restart
  Check "no question any more" ($null -eq (WaitText $pet.Id "Zur*ck in deine Lobby?*" 7))

  Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null
  $now = [DateTime]::UtcNow.ToString("o")
  Set-Content $settings "{`"Name`":`"Linktest`",`"NameChosen`":true,`"Welcomed`":true,`"ShowTyping`":false,`"HelpSeen`":true,`"LastLobbyCode`":`"ZZZZZZ`",`"LastLobbyServer`":`"ws://localhost:5099/ws`",`"LastLobbyAt`":`"$now`"}" -Encoding utf8
  Restart
  Check "asks for a lobby that is gone" ((Click $pet.Id "Ja"))
  Check "says it is gone" ($null -ne (WaitText $pet.Id "Diese Lobby gibt es nicht mehr*"))
  Start-Sleep -Seconds 1
  Check "gone lobby is forgotten" ((Saved).LastLobbyCode -eq "")

  Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null
  $old = [DateTime]::UtcNow.AddHours(-25).ToString("o")
  Set-Content $settings "{`"Name`":`"Linktest`",`"NameChosen`":true,`"Welcomed`":true,`"ShowTyping`":false,`"HelpSeen`":true,`"LastLobbyCode`":`"$c1`",`"LastLobbyServer`":`"ws://localhost:5099/ws`",`"LastLobbyAt`":`"$old`"}" -Encoding utf8
  Restart
  Check "older than 24 hours: no question" ($null -eq (WaitText $pet.Id "Zur*ck in deine Lobby?*" 7))
}
finally {
  if ($pet -and -not $pet.HasExited) { Stop-Process -Id $pet.Id -Force; $pet.WaitForExit(5000) | Out-Null }
  if ($srv) { Stop-Process -Id $srv.Id -Force }
  Remove-Item $settings -ErrorAction SilentlyContinue
}
if ($fail) { "$fail failed" } else { "All OK" }
