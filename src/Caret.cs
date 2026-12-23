using System.Drawing;
using System.Runtime.InteropServices;

namespace BlinkClip;

/// <summary>
/// (Taken from Blink.) Where the user is typing (screen, physical px): the Win32 caret of the window in front, otherwise the caret that
/// apps like Chrome, Edge or Office show to screen readers (MSAA caret object). Null when neither knows one.
/// </summary>
internal static partial class Caret
{
    public static Rectangle? Find(nint foreground)
    {
        if (foreground == 0) return null;
        var gi = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        uint tid = GetWindowThreadProcessId(foreground, 0);
        nint focus = foreground;
        if (tid != 0 && GetGUIThreadInfo(tid, ref gi))
        {
            if (gi.hwndFocus != 0) focus = gi.hwndFocus;
            if (gi.hwndCaret != 0 && gi.rcCaret.Right > gi.rcCaret.Left - 1 && gi.rcCaret.Bottom > gi.rcCaret.Top)
            {
                var p = new POINT { X = gi.rcCaret.Left, Y = gi.rcCaret.Top };
                if (ClientToScreen(gi.hwndCaret, ref p) && (p.X != 0 || p.Y != 0))
                    return new Rectangle(p.X, p.Y, Math.Max(1, gi.rcCaret.Right - gi.rcCaret.Left), gi.rcCaret.Bottom - gi.rcCaret.Top);
            }
        }
        return Accessible(focus);
    }

    private static Rectangle? Accessible(nint hwnd)
    {
        try
        {
            var iid = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71"); // IAccessible
            if (AccessibleObjectFromWindow(hwnd, OBJID_CARET, ref iid, out var obj) != 0 || obj is not Accessibility.IAccessible acc) return null;
            acc.accLocation(out int x, out int y, out int w, out int h, 0);
            Marshal.ReleaseComObject(acc);
            if (h <= 0 || (x == 0 && y == 0)) return null;
            return new Rectangle(x, y, Math.Max(1, w), h);
        }
        catch (Exception) { return null; }
    }

    private const uint OBJID_CARET = 0xFFFFFFF8;

    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize; public uint flags;
        public nint hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
        public RECT rcCaret;
    }

    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO gi);
    [LibraryImport("user32.dll")] private static partial uint GetWindowThreadProcessId(nint h, nint pid);
    [LibraryImport("user32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool ClientToScreen(nint h, ref POINT p);
    [DllImport("oleacc.dll")]
    private static extern int AccessibleObjectFromWindow(nint hwnd, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out object? obj);
}
