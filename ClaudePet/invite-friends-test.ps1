# End-to-end: menu and lobby window ("Freunde einladen", "Link einfuegen", "Eigener Server", leaving). Needs debug builds of app and
# server; run from the repo root. Writes the clipboard (and puts the old content back); mouse and keyboard stay free.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type -TypeDefinition @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices; using System.Text;
public static class Tray {
  delegate bool Cb(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(Cb c, IntPtr l);
  [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  // NotifyIcon's callback message with WM_RBUTTONUP: opens the tray menu (same entries as the crab's menu) without touching the mouse.
  public static void OpenMenu(int pid) {
    EnumWindows((h, l) => { int p; GetWindowThreadProcessId(h, out p); var s = new StringBuilder(256); GetClassName(h, s, 256);
      if (p == pid && s.ToString().StartsWith("WindowsForms")) PostMessage(h, 0x0800, (IntPtr)1, (IntPtr)0x0205); return true; }, IntPtr.Zero);
  }
}
'@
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
# Short-lived probe connections, each with its own test address: the server drops sockets that nobody reads and limits joins per address.
$probes = 0
function Send($ws, [string]$json) { $b = [Text.Encoding]::UTF8.GetBytes($json); $ws.SendAsync((New-Object ArraySegment[byte] -ArgumentList (,$b)), 'Text', $true, [Threading.CancellationToken]::None).Wait() }
function Ask([string]$json) {
  $ws = New-Object System.Net.WebSockets.ClientWebSocket
  $script:probes++
  $ws.Options.SetRequestHeader("X-Forwarded-For", "10.9.0.$($script:probes)")
  $ws.ConnectAsync($url, [Threading.CancellationToken]::None).Wait()
  Send $ws $json
  $buf = New-Object byte[] 8192
  $answer = $null
  while (-not $answer) {
    $t = $ws.ReceiveAsync((New-Object ArraySegment[byte] -ArgumentList (,$buf)), [Threading.CancellationToken]::None)
    if (-not $t.Wait(5000)) { break }
    $m = [Text.Encoding]::UTF8.GetString($buf, 0, $t.Result.Count) | ConvertFrom-Json
    if ($m.type -eq "joined" -or $m.type -eq "error") { $answer = $m }
  }
  Send $ws '{"type":"leave"}'
  $ws.Dispose()
  $answer
}
function NewLobby { (Ask '{"type":"create","name":"Host"}').code }
# Waits until the crab under test is (not) in this lobby.
function InLobby($code, $present = $true, $sec = 8) {
  $end = (Get-Date).AddSeconds($sec)
  do {
    $names = @((Ask "{`"type`":`"join`",`"code`":`"$code`",`"name`":`"Probe`"}").players | ForEach-Object { $_.name })
    if (($names -contains "Linktest") -eq $present) { return $true }
    Start-Sleep -Milliseconds 700
  } while ((Get-Date) -lt $end)
  $false
}
function Elements($procId) {
  $cond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $procId)
  foreach ($w in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $cond)) {
    $w
    $w.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)
  }
}
# First visible element whose name matches, optionally of one control type ("Button", "MenuItem", "Edit").
function Find($pattern, $type = $null, $sec = 8) {
  $end = (Get-Date).AddSeconds($sec)
  do {
    foreach ($e in Elements $script:pet.Id) {
      try {
        if (-not $e.Current.IsOffscreen -and $e.Current.Name -like $pattern -and (-not $type -or $e.Current.ControlType -eq [System.Windows.Automation.ControlType]::$type)) { return $e }
      } catch {}
    }
    Start-Sleep -Milliseconds 300
  } while ((Get-Date) -lt $end)
}
function Click($pattern, $type = "Button") {
  $e = Find $pattern $type
  if (-not $e) { return $false }
  try { $e.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke() } catch { return $false }
  Start-Sleep -Milliseconds 500
  $true
}
# Menu "Freunde einladen" -> @("Freunde einladen"); submenu -> @("Lobby", "Lobby-Fenster*")
function Menu([string[]]$path) {
  for ($try = 0; $try -lt 3; $try++) { if (MenuOnce $path) { return $true } } # the menu closes by itself when another program takes the focus
  $false
}
function MenuOnce([string[]]$path) {
  [Tray]::OpenMenu($script:pet.Id)
  Start-Sleep -Milliseconds 700
  for ($i = 0; $i -lt $path.Count - 1; $i++) {
    $e = Find $path[$i] "MenuItem" 3
    if (-not $e) { return $false }
    try { $e.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand() } catch { return $false }
    Start-Sleep -Milliseconds 500
  }
  Click $path[-1] "MenuItem"
}
function Saved { Get-Content $settings -Raw | ConvertFrom-Json }
function Clip { [string](Get-Clipboard -Raw) }
function Start-Pet([hashtable]$values, $link = "") {
  Stop-Pet
  $all = @{ Name = "Linktest"; NameChosen = $true; Welcomed = $true; ShowTyping = $false; HelpSeen = $true; GesturesShown = $true }
  foreach ($k in $values.Keys) { $all[$k] = $values[$k] }
  Set-Content $settings ($all | ConvertTo-Json) -Encoding utf8
  $script:pet = Start-Process $exe -ArgumentList "--profile linktest $link" -PassThru
  Start-Sleep -Seconds 3
}
function Stop-Pet { if ($script:pet -and -not $script:pet.HasExited) { Stop-Process -Id $script:pet.Id -Force; $script:pet.WaitForExit(5000) | Out-Null } }
# an old date: the remembered lobby is used by "Freunde einladen", but the crab does not ask on start
function Remembered($code, $server = "ws://localhost:5099/ws") {
  @{ ServerUrl = "ws://localhost:5099/ws"; LastLobbyCode = $code; LastLobbyServer = $server; LastLobbyAt = [DateTime]::UtcNow.AddDays(-3).ToString("o") }
}

$srv = $null; $pet = $null
try { $old = [System.Windows.Forms.Clipboard]::GetDataObject() } catch { "ABORT: clipboard is locked by another program"; exit 1 }
$keep = New-Object System.Windows.Forms.DataObject
if ($old) { foreach ($f in $old.GetFormats($false)) { try { $d = $old.GetData($f, $false); if ($null -ne $d) { $keep.SetData($f, $false, $d) } } catch {} } }
try {
  $env:PORT = "5099"
  $srv = Start-Process dotnet -ArgumentList "`"$server`"" -PassThru -WindowStyle Hidden
  Start-Sleep -Seconds 3
  $c1 = NewLobby
  $c2 = NewLobby

  # 1. menu: back into the remembered lobby, link copied
  Start-Pet (Remembered $c1)
  Set-Clipboard "nichts"
  Check "menu has 'Freunde einladen'" (Menu @("Freunde einladen"))
  Check "back in the remembered lobby" (InLobby $c1)
  Start-Sleep -Seconds 1
  Check "link of the same lobby is copied: $(Clip)" ((Clip) -like "*http://localhost:5099/j/$c1*")

  Start-Sleep -Seconds 7 # the localhost warning goes first
  Ask "{`"type`":`"join`",`"code`":`"$c1`",`"name`":`"Freundin`"}" | Out-Null
  Check "crab says who arrived" ($null -ne (Find "Freundin ist da!*" $null 4))

  # 2. in the lobby: menu and window
  Set-Clipboard "nichts"
  Check "menu still has 'Freunde einladen'" (Menu @("Freunde einladen"))
  Check "menu copies the link" ((Clip) -like "*/j/$c1*")
  Check "open the lobby window" (Menu @("Lobby", "Lobby-Fenster*"))
  Set-Clipboard "nichts"
  Check "window button 'Freunde einladen'" (Click "Freunde einladen")
  Check "button says the link is copied" ($null -ne (Find "Link kopiert!" "Button" 3))
  Check "window copies the link" ((Clip) -like "*/j/$c1*")
  Check "no code field, no open lobbies" (($null -eq (Find "Offene Lobbys" $null 1)) -and ($null -eq (Find "Code dieser Lobby*" $null 1)))

  # 3. leaving takes one click and forgets the lobby
  Check "click 'Lobby verlassen'" (Click "Lobby verlassen")
  Check "host 1 sees the guest leave" (InLobby $c1 $false 4)
  Check "lobby is forgotten" ((Saved).LastLobbyCode -eq "")

  # 4. "Link einfuegen" reads the clipboard on click only
  Set-Clipboard "hallo"
  Check "click 'Link einfuegen' without a link" (Click "Link einf*gen")
  Check "says to copy the link first" ($null -ne (Find "Kopier zuerst den Link.*" $null 3))
  Set-Clipboard "Komm in meine Claude-Pet-Lobby: http://localhost:5099/j/$c2"
  Check "click 'Link einfuegen' with a link" (Click "Link einf*gen")
  Check "joins directly" (InLobby $c2)
  Check "leave again" (Click "Lobby verlassen")

  # 5. the remembered lobby is gone: a new one, without an error message
  Start-Pet (Remembered "ZZZZZZ")
  Set-Clipboard "nichts"
  Check "menu 'Freunde einladen' (lobby gone)" (Menu @("Freunde einladen"))
  Check "no 'gibt es nicht mehr'" ($null -eq (Find "Diese Lobby gibt es nicht mehr*" $null 4))
  $new = (Saved).LastLobbyCode
  Check "created a new lobby: $new" ($new -match '^[A-Z0-9]{6}$' -and $new -ne "ZZZZZZ")
  Check "its link is copied" ((Clip) -like "*/j/$new*")

  # 6. the remembered lobby is on another server than the own one: a new one here
  Start-Pet (Remembered $c1 "ws://127.0.0.1:5099/ws")
  Check "menu 'Freunde einladen' (own server changed)" (Menu @("Freunde einladen"))
  Start-Sleep -Seconds 2
  Check "does not go back to the other server" ((Saved).LastLobbyCode -ne $c1 -and (Saved).LastLobbyCode.Length -eq 6)

  # 7. no server yet: the server window opens with the explanation
  Start-Pet @{ ServerUrl = "" }
  Check "menu 'Freunde einladen' (no server)" (Menu @("Freunde einladen"))
  Check "asks for a server" ($null -ne (Find "Du hast noch keinen Server.*"))
  $box = Find "Server-Adresse" "Edit"
  Check "has an address field" ($null -ne $box)
  if ($box) {
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("http://falsch")
    Check "click 'Speichern und einladen'" (Click "Speichern und einladen")
    Check "rejects a wrong address" (($null -ne (Find "*ws://*wss://*" "Text" 3)) -and (Saved).ServerUrl -eq "")
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue("ws://localhost:5099/ws")
    Set-Clipboard "nichts"
    Check "click 'Speichern und einladen' again" (Click "Speichern und einladen")
    Check "server is saved" ((Saved).ServerUrl -eq "ws://localhost:5099/ws")
    Start-Sleep -Seconds 2
    Check "goes on by itself: lobby created" ((Saved).LastLobbyCode.Length -eq 6)
    Check "and link copied" ((Clip) -like "*http://localhost:5099/j/*")
  }
  Check "menu has 'Eigener Server'" (Menu @("Eigener Server*"))
  Check "the server window opens" ($null -ne (Find "Server-Adresse" "Edit"))

  # 8. name never chosen: first the window with the name field, then the lobby
  Start-Pet @{ ServerUrl = "ws://localhost:5099/ws"; NameChosen = $false }
  Set-Clipboard "nichts"
  Check "menu 'Freunde einladen' (new user)" (Menu @("Freunde einladen"))
  Check "name field is there" ($null -ne (Find "Dein Name" "Edit"))
  Check "nothing created yet" (-not (Saved).LastLobbyCode)
  Check "click 'Freunde einladen' in the window" (Click "Freunde einladen")
  Start-Sleep -Seconds 2
  Check "lobby created and copied" ((Saved).LastLobbyCode.Length -eq 6 -and (Clip) -like "*/j/$((Saved).LastLobbyCode)*")

  # 9. quitting keeps the lobby: "Freunde einladen" and the question after a restart lead back
  $code = (Saved).LastLobbyCode
  Check "click 'Beenden'" (Menu @("Beenden"))
  Check "the app quits" ($pet.WaitForExit(5000))
  Check "lobby is still remembered" ((Saved).LastLobbyCode -eq $code)

  # 10. an invite can be answered from the menu (no mouse needed), and it survives a failed attempt
  Start-Pet @{ ServerUrl = "ws://localhost:5099/ws" } "claudepet:http://localhost:5099/j/$c2"
  Check "crab asks" ($null -ne (Find "Du bist eingeladen*"))
  Check "menu 'Einladung annehmen'" (Menu @("Einladung annehmen"))
  Check "alone in the lobby: says that it will tell" ($null -ne (Find "Du bist drin! Noch ist niemand da.*"))
  Check "joined from the menu" (InLobby $c2)
  # a failed switch must not cost the lobby one was in
  Start-Process $exe -ArgumentList "--profile linktest claudepet:http://localhost:5098/j/$c1"
  Check "asks to switch" ($null -ne (Find "Du bist eingeladen*wechseln*"))
  Check "menu 'Einladung annehmen' (dead server)" (Menu @("Einladung annehmen"))
  Check "says that it goes back" ($null -ne (Find "*antwortet nicht*Ich gehe zur*ck in deine Lobby." $null 12))
  Check "is back in the old lobby" (InLobby $c2)
  Start-Pet @{} "claudepet:http://localhost:5098/j/$c2"
  Check "server does not answer" (Menu @("Einladung annehmen"))
  Check "says so" ($null -ne (Find "Der Server aus der Einladung antwortet nicht*" $null 12))
  Check "offers another try" ($null -ne (Find "Nochmal" "Button"))
  Check "the invite is still in the window" ((Menu @("Lobby *")) -and $null -ne (Find "Beitreten" "Button") -and $null -ne (Find "Nein danke" "Button"))
  Check "click 'Nein danke'" (Click "Nein danke")
  Check "the invite is gone" ((Menu @("Lobby *")) -and $null -ne (Find "Link einf*gen" "Button") -and $null -eq (Find "Beitreten" "Button" 1))

  # 11. straight to color and accessories from the menu, "Fertig" closes the window again
  Start-Pet @{ ServerUrl = "ws://localhost:5099/ws" }
  Check "menu 'Aussehen'" (Menu @("Aussehen *"))
  Check "the picker is open" ($null -ne (Find "Zubeh*r Zylinder" "RadioButton"))
  Check "click 'Fertig'" (Click "Fertig")
  Check "the window is closed" ($null -eq (Find "Dein Name" "Edit" 1))

  # 12. a key for creating lobbies: it belongs to one server and comes with the first join
  Start-Pet @{ ServerUrl = "ws://localhost:5098/ws"; ServerKey = "alt" } "claudepet:http://localhost:5099/j/$c2"
  Check "join on another server without a key" ((Menu @("Einladung annehmen")) -and (InLobby $c2))
  Check "the old server's key is gone" ((Saved).ServerUrl -eq "ws://localhost:5099/ws" -and -not (Saved).ServerKey)

  Stop-Process -Id $srv.Id -Force; $srv.WaitForExit(5000) | Out-Null
  $env:CREATE_KEY = "test-key"
  $srv = Start-Process dotnet -ArgumentList "`"$server`"" -PassThru -WindowStyle Hidden
  $env:CREATE_KEY = $null
  Start-Sleep -Seconds 3
  $c3 = (Ask '{"type":"create","name":"Host","key":"test-key"}').code
  Start-Pet @{ ServerUrl = "ws://localhost:5099/ws" }
  Check "menu 'Freunde einladen' (no key)" (Menu @("Freunde einladen"))
  Check "says who may create" ($null -ne (Find "*schon einmal eingeladen*"))
  Check "nothing created" (-not (Saved).LastLobbyCode)
  Start-Pet @{ ServerUrl = "ws://localhost:5099/ws" } "claudepet:http://localhost:5099/j/$c3"
  Check "join with an invite" ((Menu @("Einladung annehmen")) -and (InLobby $c3))
  Check "the key is saved" ((Saved).ServerKey -eq "test-key")
  Check "leave" ((Menu @("Lobby", "Lobby-Fenster*")) -and (Click "Lobby verlassen"))
  Set-Clipboard "nichts"
  Check "menu 'Freunde einladen' (with key)" (Menu @("Freunde einladen"))
  Start-Sleep -Seconds 2
  $new = (Saved).LastLobbyCode
  Check "created an own lobby: $new" ($new.Length -eq 6 -and $new -ne $c3)
  Check "the link does not contain the key: $(Clip)" ((Clip) -like "*/j/$new*" -and (Clip) -notlike "*test-key*")
  Check "menu 'Eigener Server'" (Menu @("Eigener Server*"))
  $value = [System.Windows.Automation.ValuePattern]::Pattern
  Check "the window shows the key" ((Find "Schl*ssel" "Edit").GetCurrentPattern($value).Current.Value -eq "test-key")
  (Find "Server-Adresse" "Edit").GetCurrentPattern($value).SetValue("ws://localhost:5098/ws")
  Check "another address clears it" ((Find "Schl*ssel" "Edit").GetCurrentPattern($value).Current.Value -eq "")
  (Find "Schl*ssel" "Edit").GetCurrentPattern($value).SetValue(" own-key ")
  Check "click 'Speichern'" (Click "Speichern")
  Check "a typed key is saved with its address" ((Saved).ServerKey -eq "own-key" -and (Saved).ServerUrl -eq "ws://localhost:5098/ws")
}
catch { "ABORTED: $_"; $fail++ } # sonst meldete ein abgebrochener Lauf "All OK"
finally {
  Stop-Pet
  if ($srv) { Stop-Process -Id $srv.Id -Force }
  Remove-Item $settings -ErrorAction SilentlyContinue
  if ($keep.GetFormats().Count) { [System.Windows.Forms.Clipboard]::SetDataObject($keep, $true) } else { [System.Windows.Forms.Clipboard]::Clear() }
}
if ($fail) { "$fail failed" } else { "All OK" }
