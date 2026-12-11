# Update einmal echt durchspielen: zwei Releases bauen (0.0.1 und 0.0.2), 0.0.1 starten, ihr lokal 0.0.2 anbieten, "Ja" druecken.
# Geprueft wird: die exe ist getauscht, die neue Version laeuft, und die Lobby, in der die Krabbe allein war, gibt es noch.
# -Corrupt: die Pruefsumme stimmt nicht, dann muss alles beim Alten bleiben (schreibt einen Eintrag in %AppData%\ClaudePet\error.log).
# Braucht das .NET-SDK und die freien Ports 5098/5099. Eigenes Profil "updatetest", Maus und Tastatur bleiben frei.
param([switch]$Corrupt)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes

$repo = Split-Path $PSScriptRoot
$tmp = [IO.Path]::GetFullPath("$env:TEMP\claudepet-update-$PID")
$exe = "$tmp\alt\ClaudePet.exe"
$cfg = "$env:APPDATA\ClaudePet\settings-updatetest.json"
$log = "$env:APPDATA\ClaudePet\error.log"
$feed = 'http://localhost:5098/'
$lobby = 'ws://localhost:5099/ws'
$fail = 0
$pending = @{}

function Check($name, $ok) { if ($ok) { "OK   $name" } else { "FAIL $name"; $script:fail++ } }
function Open { $ws = New-Object System.Net.WebSockets.ClientWebSocket; $ws.ConnectAsync([Uri]$lobby, [Threading.CancellationToken]::None).Wait(); $ws }
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
# Naechste Nachricht als Objekt, $null nach $ms. Ein Empfang, der in die Zeitgrenze lief, bleibt offen und wird weiterverwendet.
function Recv($ws, [int]$ms = 5000) {
  if (-not $script:pending.ContainsKey($ws)) { $buf = New-Object byte[] 8192; $script:pending[$ws] = @($buf, $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)) }
  $buf, $t = $script:pending[$ws]
  if (-not $t.Wait($ms)) { return $null }
  $script:pending.Remove($ws)
  [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count) | ConvertFrom-Json
}
# Wartet, bis in einem Fenster des Prozesses ein Element mit passendem Namen auftaucht.
function Find-Ui([int]$processId, [string]$like, [int]$seconds, [switch]$Button) {
  $mine = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $processId)
  $until = (Get-Date).AddSeconds($seconds)
  do {
    foreach ($window in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $mine)) {
      foreach ($e in $window.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)) {
        if ($e.Current.Name -like $like -and (-not $Button -or $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button)) { return $e }
      }
    }
    Start-Sleep -Milliseconds 300
  } while ((Get-Date) -lt $until)
}
# genau die Schalter aus .github/workflows/release.yml: nur so ist das Entpacken beim ersten Start mit dabei
function Publish($version, $dir) {
  $flags = '-c', 'Release', '-r', 'win-x64', '--self-contained', '-p:PublishSingleFile=true', '-p:IncludeNativeLibrariesForSelfExtract=true',
    '-p:IncludeAllContentForSelfExtract=true', '-p:EnableCompressionInSingleFile=true', '-p:DebugType=none'
  dotnet publish "$repo\ClaudePet" @flags -o $dir "-p:Version=$version" | Out-Host
  if ($LASTEXITCODE) { throw "publish $version fehlgeschlagen" }
}
function Version-Of($path) { (Get-Item $path).VersionInfo.FileVersion }

$app = $null; $server = $null; $job = $null
$envBefore = $env:CLAUDEPET_UPDATE_URL, $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR, $env:PORT
try {
  [void](New-Item -ItemType Directory -Force $tmp)
  Publish '0.0.1' "$tmp\alt"
  Publish '0.0.2' "$tmp\neu"
  Check "gebaut: alt ist $(Version-Of $exe)" ((Version-Of $exe) -like '0.0.1*')
  Check "gebaut: neu ist $(Version-Of "$tmp\neu\ClaudePet.exe")" ((Version-Of "$tmp\neu\ClaudePet.exe") -like '0.0.2*')

  dotnet build "$repo\ClaudePet.Server" -c Release -o "$tmp\server" | Out-Host
  if ($LASTEXITCODE) { throw "Server-Build fehlgeschlagen" }
  $env:PORT = '5099'
  # direkt die exe (nicht "dotnet run"), damit Beenden auch wirklich den Server trifft; nur auf localhost
  $server = Start-Process "$tmp\server\ClaudePet.Server.exe" -ArgumentList '--Kestrel:Endpoints:Http:Url=http://localhost:5099' -WindowStyle Hidden -PassThru

  $sha = (Get-FileHash "$tmp\neu\ClaudePet.exe" -Algorithm SHA256).Hash.ToLower()
  if ($Corrupt) { $sha = '0' * 64 }
  $job = Start-Job -ArgumentList "$tmp\neu\ClaudePet.exe", $sha, $feed -ScriptBlock {
    param($file, $sha, $feed)
    $bytes = [IO.File]::ReadAllBytes($file)
    $json = '{"tag_name":"v0.0.2","assets":[{"name":"ClaudePet.exe","size":' + $bytes.Length + ',"digest":"sha256:' + $sha + '","browser_download_url":"' + $feed + 'ClaudePet.exe"}]}'
    $listener = New-Object System.Net.HttpListener
    $listener.Prefixes.Add($feed)
    $listener.Start()
    while ($true) {
      $next = $listener.GetContextAsync()
      while (-not $next.Wait(200)) { }
      $context = $next.Result
      $body = $bytes
      if ($context.Request.Url.AbsolutePath -eq '/latest') { $body = [Text.Encoding]::UTF8.GetBytes($json) }
      try { $context.Response.ContentLength64 = $body.Length; $context.Response.OutputStream.Write($body, 0, $body.Length); $context.Response.Close() } catch { }
    }
  }

  # erst starten, wenn beide antworten: die App fragt nur einmal, 5 s nach dem Start
  $a = $null; $up = $false
  $until = (Get-Date).AddSeconds(60)
  while (-not ($a -and $up)) {
    if ((Get-Date) -gt $until) { throw "Server oder Feed antworten nicht" }
    if (-not $a) { try { $a = Open } catch { } }
    if (-not $up) { try { [void](Invoke-WebRequest "$($feed)latest" -UseBasicParsing -TimeoutSec 2); $up = $true } catch { } }
    Start-Sleep -Milliseconds 300
  }

  [void](New-Item -ItemType Directory -Force (Split-Path $cfg))
  '{"Welcomed":true,"HelpSeen":true,"NameChosen":true,"GesturesShown":true,"ShowTyping":false}' | Set-Content $cfg
  Send $a '{"type":"create","name":"A"}'
  $code = (Recv $a).code
  Check "Gast A hat die Lobby $code erstellt" ([bool]$code)

  $env:CLAUDEPET_UPDATE_URL = "$($feed)latest"
  $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR = "$tmp\entpackt"
  $logBefore = if (Test-Path $log) { (Get-Item $log).Length } else { 0 }
  $app = Start-Process $exe -ArgumentList '--profile', 'updatetest', '--join', "$code@$lobby" -PassThru
  $m = $null
  $until = (Get-Date).AddSeconds(60)
  while ($m.type -ne 'playerJoined' -and (Get-Date) -lt $until) { $m = Recv $a }
  Check "Krabbe 0.0.1 ist in der Lobby" ($m.type -eq 'playerJoined')
  Send $a '{"type":"leave"}' # jetzt ist die Krabbe allein

  $yes = Find-Ui $app.Id 'Ja' 30 -Button
  Check "Krabbe fragt, Knopf 'Ja' ist da" ($null -ne $yes)
  if (-not $yes) { throw "ohne Knopf geht es nicht weiter" }
  Check "Frage nennt die Version" ($null -ne (Find-Ui $app.Id 'Version 0.0.2 ist da. Jetzt aktualisieren*' 2))
  $yes.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()

  if ($Corrupt) {
    Check "Krabbe sagt, dass es nicht geklappt hat" ($null -ne (Find-Ui $app.Id 'Das Update hat nicht geklappt*' 30))
    Start-Sleep 20
    Check "nach 20 s: exe ist noch $(Version-Of $exe)" ((Version-Of $exe) -like '0.0.1*')
    Check "alte Krabbe laeuft noch" (-not $app.HasExited)
    Check "keine .new-Datei" (-not (Test-Path "$exe.new"))
    $added = ''
    if (Test-Path $log) { $stream = [IO.File]::Open($log, 'Open', 'Read', 'ReadWrite'); [void]$stream.Seek($logBefore, 'Begin'); $added = (New-Object IO.StreamReader($stream)).ReadToEnd(); $stream.Dispose() }
    Check "Fehler steht in error.log" ($added -like '*InvalidDataException*')
  }
  else {
    $new = @()
    $until = (Get-Date).AddSeconds(90)
    do {
      Start-Sleep -Milliseconds 500
      $new = @(Get-Process ClaudePet -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe -and $_.Id -ne $app.Id })
    } until (($app.HasExited -and $new.Count -eq 1) -or (Get-Date) -gt $until)
    Check "alte Instanz hat sich beendet" $app.HasExited
    Check "genau eine neue Instanz laeuft" ($new.Count -eq 1)
    Check "exe ist jetzt $(Version-Of $exe)" ((Version-Of $exe) -like '0.0.2*')
    if ($new.Count -eq 1) { Check "neue Krabbe meldet ihre Version" ($null -ne (Find-Ui $new[0].Id 'Ich bin jetzt Version 0.0.2*' 20)) }

    $b = Open
    Send $b "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"B`"}"
    $joined = Recv $b
    Check "Lobby $code gibt es noch (Antwort: $($joined.type) $($joined.text))" ($joined.type -eq 'joined')
    $others = @{}
    foreach ($p in $joined.players) { $others[$p.id] = $p.name }
    # die neue Krabbe kann gerade erst beitreten, die alte Verbindung gerade erst gehen: kurz mithoeren
    $until = (Get-Date).AddSeconds(8)
    while ((Get-Date) -lt $until) {
      $m = Recv $b 500
      if ($m.type -eq 'playerJoined') { $others[$m.id] = $m.name }
      if ($m.type -eq 'playerLeft') { $others.Remove($m.id) }
    }
    Check "Gast B sieht genau einen Spieler ($($others.Count))" ($others.Count -eq 1)
    Check "neue Instanz laeuft noch" ($new.Count -eq 1 -and -not (Get-Process -Id $new[0].Id).HasExited)
  }
}
catch { Check "abgebrochen: $_" $false }
finally {
  # nur eigene Prozesse: alles, was aus dem Temp-Ordner laeuft, plus Server und Feed
  Get-Process ClaudePet -ErrorAction SilentlyContinue | Where-Object { $_.Path -and $_.Path.StartsWith("$tmp\", 'OrdinalIgnoreCase') } | Stop-Process -Force
  if ($server) { Stop-Process -Id $server.Id -Force -ErrorAction SilentlyContinue }
  if ($job) { Remove-Job $job -Force }
  $env:CLAUDEPET_UPDATE_URL, $env:DOTNET_BUNDLE_EXTRACT_BASE_DIR, $env:PORT = $envBefore
  Start-Sleep 2 # bis Windows die Dateien freigibt
  Remove-Item $cfg -ErrorAction SilentlyContinue
  Remove-Item $tmp -Recurse -Force -ErrorAction SilentlyContinue
}
"FAILS=$fail"
exit $fail
