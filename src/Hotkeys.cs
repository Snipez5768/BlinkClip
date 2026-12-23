using System.Runtime.InteropServices;

namespace BlinkClip;

/// <summary>
/// All of BlinkClip's keys in one low-level keyboard hook on its own thread (so a busy UI thread never makes Windows
/// drop it): the list (Win + V), the screenshot (Strg + Alt + S), its repetition (Strg + Alt + R) and the copy stack (Strg + Alt + V), each one
/// changeable in the settings. A matched combination is swallowed, so no app sees it; when Win or Alt are down a
/// harmless unassigned key (0xE8) is sent in between, so releasing them does not open the Start menu or a menu bar.
/// It also records a new combination for the settings, sees Strg + V while the copy stack runs, and gives Esc / Enter
/// to the screenshot overlay while it is open (whoever has the focus).
/// (Win + V part taken from Blink's WinVHook.)
/// </summary>
internal sealed class KeyHook : IDisposable
{
    private const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_KEYUP = 0x101, WM_SYSKEYDOWN = 0x104, WM_SYSKEYUP = 0x105, WM_QUIT = 0x12;
    private const int VK_V = 0x56, VK_LWIN = 0x5B, VK_RWIN = 0x5C, VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_ESCAPE = 0x1B, VK_RETURN = 0x0D;
    private const uint LLKHF_INJECTED = 0x10;

    public sealed record Keys(Combo List, Combo Shot, Combo Stack, Combo Text, Combo Again, bool ListOn);

    private readonly HookProc _proc;
    private readonly HashSet<int> _swallowed = [];
    private uint _threadId;
    private nint _hook;
    private bool _lwin, _rwin, _vHeld;

    public volatile Keys Combos;
    /// <summary>on while the screenshot overlay is open: Esc and Enter go to <see cref="OverlayKey"/></summary>
    public volatile bool CaptureKeys;
    /// <summary>on while the copy stack runs: every real Strg + V raises <see cref="PasteSeen"/></summary>
    public volatile bool WatchPaste;
    /// <summary>runs on the key thread right before a Strg + V reaches the app: the copy stack catches up there, so
    /// fast presses never paste the same entry twice (it may hold the key a moment, at most 200 ms)</summary>
    public Action? PasteCatchUp;
    /// <summary>set: the next combination goes here and nowhere else (null = Esc, cancelled)</summary>
    public volatile Action<Combo?>? Recorder;

    // all raised on the hook thread; the receiver hands them to its own thread at once
    public event Action? List, Shot, Stack, Text, Again, PasteSeen;
    public event Action<int>? OverlayKey;

    public KeyHook(Keys keys, bool start = true)
    {
        Combos = keys;
        _proc = Proc;
        if (start) new Thread(Run) { IsBackground = true, Name = "BlinkClip keys" }.Start();
    }

    private void Run()
    {
        _threadId = Native.GetCurrentThreadId();
        _hook = SetWindowsHookExW(WH_KEYBOARD_LL, Marshal.GetFunctionPointerForDelegate(_proc), GetModuleHandleW(0), 0);
        if (_hook == 0) { Log.Line("keyboard hook failed: " + Marshal.GetLastWin32Error()); return; }
        while (GetMessageW(out _, 0, 0, 0) > 0) { }
        UnhookWindowsHookEx(_hook);
    }

    private static bool IsModifier(int vk) => vk is VK_SHIFT or VK_CONTROL or VK_MENU or VK_LWIN or VK_RWIN or (>= 0xA0 and <= 0xA5);

    private nint Proc(int code, nint wParam, nint lParam)
    {
        if (code >= 0)
        {
            var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            int msg = (int)wParam, vk = (int)k.vkCode;
            bool down = msg is WM_KEYDOWN or WM_SYSKEYDOWN, up = msg is WM_KEYUP or WM_SYSKEYUP;
            // only BlinkClip's own presses are skipped; other injected keys (macro keyboards, AutoHotkey) count
            bool injected = (k.flags & LLKHF_INJECTED) != 0 && k.extra == Native.Mine;
            if (vk == VK_LWIN) _lwin = down || (!up && _lwin);
            if (vk == VK_RWIN) _rwin = down || (!up && _rwin);

            // a key we took: its repeats and its release are ours too
            if (!injected && _swallowed.Contains(vk))
            {
                if (up) _swallowed.Remove(vk);
                if (up || down) return 1;
            }

            if (down && !injected && !IsModifier(vk))
            {
                bool win = _lwin || _rwin, ctrl = Native.KeyHeld(VK_CONTROL), alt = Native.KeyHeld(VK_MENU), shift = Native.KeyHeld(VK_SHIFT);
                var now = new Combo(win, ctrl, alt, shift, vk);

                if (Recorder is { } rec)
                {
                    Recorder = null;
                    Take(vk, win || alt);
                    bool cancel = vk == VK_ESCAPE && !win && !ctrl && !alt && !shift;
                    try { rec(cancel ? null : now); } catch { }
                    return 1;
                }

                var keys = Combos;
                Action? hit = keys.ListOn && now == keys.List ? List : now == keys.Shot ? Shot : now == keys.Stack ? Stack : now == keys.Text ? Text : now == keys.Again ? Again : null;
                if (hit != null)
                {
                    Take(vk, win || alt);
                    Raise(hit);
                    return 1;
                }

                if (WatchPaste && vk == VK_V && ctrl && !alt && !win && !_vHeld)
                {
                    _vHeld = true;
                    try { PasteCatchUp?.Invoke(); } catch { }
                    Raise(PasteSeen);
                }
            }
            if (up && vk == VK_V) _vHeld = false;

            // while the screenshot overlay is open: Esc and Enter belong to it, even without the focus
            if (CaptureKeys && vk is VK_ESCAPE or VK_RETURN)
            {
                if (down) { try { OverlayKey?.Invoke(vk); } catch { } }
                return 1;
            }
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    private void Take(int vk, bool dummy)
    {
        _swallowed.Add(vk);
        if (dummy) Native.DummyKey(); // Win or Alt coming up "alone" would open the Start menu or a menu bar
    }

    private static void Raise(Action? a)
    {
        try { a?.Invoke(); } catch { }
    }

    public void Dispose()
    {
        if (_threadId != 0) PostThreadMessageW(_threadId, WM_QUIT, 0, 0);
    }

    private delegate nint HookProc(int code, nint wParam, nint lParam);

    [StructLayout(LayoutKind.Sequential)]
    private struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public nint extra; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG { public nint hwnd; public uint message; public nint wParam, lParam; public uint time; public int x, y; }

    [DllImport("user32.dll", SetLastError = true)] private static extern nint SetWindowsHookExW(int id, nint fn, nint mod, uint thread);
    [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(nint h);
    [DllImport("user32.dll")] private static extern nint CallNextHookEx(nint h, int code, nint w, nint l);
    [DllImport("user32.dll")] private static extern int GetMessageW(out MSG m, nint h, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool PostThreadMessageW(uint thread, int msg, nint w, nint l);
    [DllImport("kernel32.dll")] private static extern nint GetModuleHandleW(nint name);
}
