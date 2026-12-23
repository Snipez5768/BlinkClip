using System.Runtime.InteropServices;

namespace BlinkClip;

/// <summary>The few Windows functions BlinkClip needs (physical pixels throughout).</summary>
internal static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left, Top, Right, Bottom;
        public RECT(int l, int t, int r, int b) { Left = l; Top = t; Right = r; Bottom = b; }
        public readonly int W => Right - Left;
        public readonly int H => Bottom - Top;
        public readonly bool Empty => W <= 0 || H <= 0;
        public readonly bool Contains(int x, int y) => x >= Left && x < Right && y >= Top && y < Bottom;
        public readonly RECT Intersect(RECT o) =>
            new(Math.Max(Left, o.Left), Math.Max(Top, o.Top), Math.Min(Right, o.Right), Math.Min(Bottom, o.Bottom));
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint type;
        [FieldOffset(8)] public ushort vk;
        [FieldOffset(10)] public ushort scan;
        [FieldOffset(12)] public uint flags;
        [FieldOffset(16)] public uint time;
        [FieldOffset(24)] public nint extra;
    }

    public const int GWL_EXSTYLE = -20;
    public const long WS_EX_TOOLWINDOW = 0x80, WS_EX_TRANSPARENT = 0x20, WS_EX_NOACTIVATE = 0x08000000;
    public static readonly nint HWND_TOPMOST = -1;
    public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10;

    [DllImport("shell32.dll")] private static extern int SHQueryUserNotificationState(out int state);
    /// <summary>a game, a film or a presentation fills the screen: nothing may pop up over it</summary>
    public static bool FullScreen => SHQueryUserNotificationState(out int s) == 0 && s is 2 or 3 or 4;
    [DllImport("user32.dll")] public static extern nint GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(nint h);
    [DllImport("user32.dll")] public static extern bool BringWindowToTop(nint h);
    [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(nint h, out uint pid);
    [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] public static extern nint MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(nint mon, ref MONITORINFO mi);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(nint mon, int type, out uint x, out uint y);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int hgt, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(nint h, out RECT r);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] private static extern uint SendInput(uint n, [In] INPUT[] inputs, int size);
    [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern nint GetWindowLongPtr(nint h, int i);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern nint SetWindowLongPtr(nint h, int i, nint v);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassNameW(nint h, System.Text.StringBuilder s, int n);

    private delegate bool MonitorProc(nint mon, nint hdc, nint rect, nint data);
    [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorProc proc, nint data);

    public static List<nint> Monitors()
    {
        var list = new List<nint>();
        EnumDisplayMonitors(0, 0, (m, _, _, _) => { list.Add(m); return true; }, 0);
        return list;
    }

    public static MONITORINFO Monitor(nint mon)
    {
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfoW(mon, ref mi);
        return mi;
    }

    /// <summary>1 = 100 %, 1.5 = 150 % …</summary>
    public static double ScaleOf(nint mon) => GetDpiForMonitor(mon, 0, out uint x, out _) == 0 && x > 0 ? x / 96.0 : 1;

    public static nint MonitorAt(int x, int y) => MonitorFromPoint(new POINT { X = x, Y = y }, 2 /*NEAREST*/);

    [DllImport("user32.dll")] private static extern nint WindowFromPoint(POINT p);
    [DllImport("user32.dll")] private static extern nint GetAncestor(nint h, uint what);

    /// <summary>the program window at this spot</summary>
    public static nint TopAt(POINT p) => WindowFromPoint(p) is var h && h != 0 ? GetAncestor(h, 2 /*ROOT*/) : 0;

    public static POINT Cursor() { GetCursorPos(out var p); return p; }

    [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint cbSize, dwTime; }
    [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO i);

    /// <summary>seconds since the last key or mouse move anywhere</summary>
    public static double IdleSeconds()
    {
        var i = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
        return GetLastInputInfo(ref i) ? unchecked((uint)Environment.TickCount - i.dwTime) / 1000.0 : 0;
    }

    public static bool KeyHeld(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    /// <summary>Windows only hands the focus over when we share the input state of the window in front</summary>
    public static void ForceForeground(nint h)
    {
        if (h == 0) return;
        uint fg = GetWindowThreadProcessId(GetForegroundWindow(), out _), me = GetCurrentThreadId();
        bool attach = fg != 0 && fg != me && AttachThreadInput(me, fg, true);
        BringWindowToTop(h);
        SetForegroundWindow(h);
        if (attach) AttachThreadInput(me, fg, false);
    }

    /// <summary>a window that never takes the focus and stays out of Alt + Tab (island, flying picture)</summary>
    public static void NoActivate(nint h)
    {
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE);
        SetWindowLongPtr(h, GWL_EXSTYLE, (nint)(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
    }

    public static void ToolWindow(nint h)
    {
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE);
        SetWindowLongPtr(h, GWL_EXSTYLE, (nint)(ex | WS_EX_TOOLWINDOW));
    }

    /// <summary>while a closing window still says „Eingefügt“, clicks already reach what is behind it</summary>
    public static void ClickThrough(nint h, bool on)
    {
        long ex = GetWindowLongPtr(h, GWL_EXSTYLE);
        SetWindowLongPtr(h, GWL_EXSTYLE, (nint)(on ? ex | WS_EX_TRANSPARENT : ex & ~WS_EX_TRANSPARENT));
    }

    public static string ClassOf(nint h)
    {
        var sb = new System.Text.StringBuilder(64);
        GetClassNameW(h, sb, 64);
        return sb.ToString();
    }

    /// <summary>marks BlinkClip's own key presses (dwExtraInfo), so its keyboard hook can tell them apart</summary>
    public const nint Mine = 0x424C4B43;

    public static void CtrlV()
    {
        const ushort VK_CONTROL = 0x11, VK_V = 0x56;
        const uint KEYUP = 2;
        INPUT[] k =
        [
            new() { type = 1, vk = VK_CONTROL, extra = Mine }, new() { type = 1, vk = VK_V, extra = Mine },
            new() { type = 1, vk = VK_V, flags = KEYUP, extra = Mine }, new() { type = 1, vk = VK_CONTROL, flags = KEYUP, extra = Mine },
        ];
        SendInput((uint)k.Length, k, Marshal.SizeOf<INPUT>());
    }

    /// <summary>an unassigned key press, so releasing the Windows key does not open the Start menu</summary>
    public static void DummyKey()
    {
        INPUT[] k = [new() { type = 1, vk = 0xE8, extra = Mine }, new() { type = 1, vk = 0xE8, flags = 2, extra = Mine }];
        SendInput(2, k, Marshal.SizeOf<INPUT>());
    }
}
