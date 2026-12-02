using System.Runtime.InteropServices;

namespace ClaudePet.Input;

/// <summary>
/// Globaler Tastatur-Hook. Zählt nur, DASS eine Taste gedrückt wurde – welche, wird nirgends gespeichert.
/// </summary>
public sealed class KeyboardHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13;
    private const int WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string? name);

    private readonly LowLevelKeyboardProc _proc; // Referenz halten, sonst räumt der GC den Callback weg
    private readonly HashSet<int> _down = new();
    private IntPtr _hook;

    public event Action? KeyPressed;

    public KeyboardHook() => _proc = Callback;

    public bool IsRunning => _hook != IntPtr.Zero;

    /// <summary>Hook einhängen. Ohne Aufruf (oder nach <see cref="Stop"/>) bekommt die App von Tastatureingaben nichts mit.</summary>
    public void Start()
    {
        if (_hook != IntPtr.Zero) return;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
    }

    public void Stop()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
        _down.Clear();
    }

    private IntPtr Callback(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0)
        {
            int vk = Marshal.ReadInt32(lParam);
            int msg = (int)wParam;
            if (msg is WM_KEYDOWN or WM_SYSKEYDOWN)
            {
                // Gedrückt halten (Auto-Repeat) zählt nur einmal
                if (_down.Add(vk))
                {
                    try { KeyPressed?.Invoke(); } catch { }
                }
            }
            else if (msg is WM_KEYUP or WM_SYSKEYUP)
            {
                _down.Remove(vk);
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    public void Dispose() => Stop();
}
