# Lasttest Lobby: Server lokal starten (Port 5099, siehe ClaudePet.Server/limits-test.ps1), App bauen, dann dieses Skript ausfuehren.
# Drei Gast-Krabben laufen herum, die App tritt mit eigenem Profil bei. Gemessen: CPU der App (in % eines Kerns),
# danach zieht das Skript die eigene Krabbe 4 s lang hin und her (die Maus gehoert so lange dem Skript) und misst den Abstand Zeiger zu Krabbe.
# Der Mittelwert ist vor allem der feste Griff-Versatz; ein Hoechstwert weit darueber heisst: sie ist zwischendurch hinterhergehangen.
param([string]$Exe = "$PSScriptRoot\bin\Debug\net11.0-windows\ClaudePet.exe", [int]$Seconds = 8, [switch]$NoDrag)
$ErrorActionPreference = 'Stop'
Add-Type -ReferencedAssemblies System.Net.WebSockets, System.Net.WebSockets.Client -TypeDefinition @'
using System; using System.Text; using System.Threading; using System.Net.WebSockets; using System.Runtime.InteropServices;
public static class Bench {
  static ClientWebSocket Open() { var ws = new ClientWebSocket(); ws.ConnectAsync(new Uri("ws://localhost:5099/ws"), CancellationToken.None).Wait(); return ws; }
  static void Send(ClientWebSocket ws, string s) { var b = Encoding.UTF8.GetBytes(s); ws.SendAsync(new ArraySegment<byte>(b), WebSocketMessageType.Text, true, CancellationToken.None).Wait(); }
  static string Recv(ClientWebSocket ws) { var buf = new byte[8192]; var r = ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None).Result; return Encoding.UTF8.GetString(buf, 0, r.Count); }
  static void Drain(ClientWebSocket ws) { var buf = new byte[8192]; ws.ReceiveAsync(new ArraySegment<byte>(buf), CancellationToken.None).ContinueWith(t => { if (!t.IsFaulted && ws.State == WebSocketState.Open) Drain(ws); }); }
  public static volatile bool Stop;
  // Gastgeber plus zwei Gaeste; alle laufen links im Bild hin und her (die eigene Krabbe steht in der Mitte).
  public static string StartFakes() {
    var socks = new ClientWebSocket[3];
    socks[0] = Open(); Send(socks[0], "{\"type\":\"create\",\"name\":\"Fake0\",\"color\":\"blue\"}");
    var joined = Recv(socks[0]); int i = joined.IndexOf("\"code\":\"") + 8; string code = joined.Substring(i, 6);
    for (int k = 1; k < 3; k++) { socks[k] = Open(); Send(socks[k], "{\"type\":\"join\",\"code\":\"" + code + "\",\"name\":\"Fake" + k + "\",\"color\":\"green\"}"); }
    foreach (var s in socks) Drain(s);
    new Thread(() => { var t0 = DateTime.Now; while (!Stop) {
      double t = (DateTime.Now - t0).TotalSeconds;
      for (int k = 0; k < 3; k++) {
        double x = 0.15 + 0.13 * Math.Sin(t * 0.6 + k * 2); int facing = Math.Cos(t * 0.6 + k * 2) > 0 ? 1 : -1;
        int legs = (int)(t * 8) % 2 + 1;
        try { Send(socks[k], "{\"type\":\"state\",\"x\":" + x.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",\"y\":0,\"facing\":" + facing + ",\"pose\":" + ((legs << 6) | ((facing + 1) << 8)) + ",\"anim\":\"walk\"}"); } catch { }
      }
      Thread.Sleep(100); } }) { IsBackground = true }.Start();
    return code;
  }
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("winmm.dll")] static extern int timeBeginPeriod(int ms);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, IntPtr e);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern IntPtr FindWindow(string c, string t);
  delegate bool EnumProc(IntPtr h, IntPtr p);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr p);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
  static IntPtr Find(string part) { IntPtr hit = IntPtr.Zero; var sb = new StringBuilder(256);
    EnumWindows((h, p) => { sb.Clear(); GetWindowText(h, sb, 256); if (sb.ToString().EndsWith(part)) { hit = h; return false; } return true; }, IntPtr.Zero); return hit; }
  public static IntPtr Pet() { return FindWindow(null, "Claude Pet"); }
  // Zieht die Krabbe: Druck auf ihre Mitte, dann waagerecht hin und her. Liefert den mittleren Abstand Zeiger zu Krabbe in Pixeln.
  public static string Drag(int crabH) {
    RECT r; GetWindowRect(Pet(), out r);
    int x0 = (r.L + r.R) / 2, y0 = r.B - crabH / 2;
    SetCursorPos(x0, y0); Thread.Sleep(150); mouse_event(2, 0, 0, 0, IntPtr.Zero); Thread.Sleep(50);
    double sum = 0, worst = 0; int n = 0, guestMoves = 0; var sw = System.Diagnostics.Stopwatch.StartNew();
    timeBeginPeriod(1); // sonst schlaeft Sleep(1) 15 ms: eine echte Maus meldet bis zu 1000-mal je Sekunde
    IntPtr guest = Find("Fake0"); if (guest == IntPtr.Zero) return "Gast-Fenster nicht gefunden"; RECT g0; GetWindowRect(guest, out g0);
    while (sw.Elapsed.TotalSeconds < 4) {
      double t = sw.Elapsed.TotalSeconds; int x = x0 + (int)(300 * Math.Sin(t * 3)); // bis ca. 900 px/s
      SetCursorPos(x, y0); Thread.Sleep(1);
      if (t < 0.3) continue;
      GetWindowRect(Pet(), out r); double off = Math.Abs((r.L + r.R) / 2 - x);
      sum += off; worst = Math.Max(worst, off); n++;
      RECT g; GetWindowRect(guest, out g); if (g.L != g0.L) { guestMoves++; g0 = g; }
    }
    mouse_event(4, 0, 0, 0, IntPtr.Zero);
    return string.Format("Ziehen: Abstand Zeiger-Krabbe im Mittel {0:F0} px, hoechstens {1:F0} px ({2} Proben); ein Gast hat sich dabei {3}-mal bewegt", sum / n, worst, n, guestMoves);
  }
}
'@
[void][Bench]::SetProcessDPIAware()
$code = [Bench]::StartFakes()
"Lobby $code mit 3 Gast-Krabben"

$cfg = "$env:APPDATA\ClaudePet\settings-bench.json"
'{"Name":"Bench","Color":"orange","NameChosen":true,"ServerUrl":"ws://localhost:5099/ws","Scale":5,"Walking":false,"ShowTyping":false,"Welcomed":true,"HelpSeen":true,"MonitorX":0.5}' | Set-Content $cfg
$app = Start-Process $Exe -ArgumentList "--profile bench --join $code@ws://localhost:5099/ws" -PassThru
Start-Sleep 25 # der JIT optimiert in den ersten ~20 s nach: vorher misst man den Start, nicht die Krabben

function Cpu($what, [scriptblock]$during) {
  $a0 = $app.TotalProcessorTime; $t0 = Get-Date
  $out = & $during
  $app.Refresh(); $s = ((Get-Date) - $t0).TotalSeconds
  "{0,-10} App {1,5:F1} % eines Kerns" -f $what, (($app.TotalProcessorTime - $a0).TotalSeconds / $s * 100)
  $out
}
Cpu "Laufen" { Start-Sleep $Seconds }
if (-not $NoDrag) { Cpu "Ziehen" { [Bench]::Drag(18 * 8) } } # Krabbe 18 Sprite-Pixel hoch, Mittel: 5 * 1.5 = 8 px je Sprite-Pixel bei 150 %
Start-Sleep 2
[Bench]::Stop = $true
Stop-Process $app
