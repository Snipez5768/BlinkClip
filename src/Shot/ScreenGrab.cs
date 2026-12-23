using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace BlinkClip.Shot;

/// <summary>The frozen screen (all monitors in one picture, physical pixels) and the windows on it.</summary>
internal static class ScreenGrab
{
    public record Win(nint Handle, Native.RECT Rect);

    public static Native.RECT Virtual()
    {
        int x = Native.GetSystemMetrics(76), y = Native.GetSystemMetrics(77);
        return new Native.RECT(x, y, x + Native.GetSystemMetrics(78), y + Native.GetSystemMetrics(79));
    }

    /// <summary>the screen as it is now, in memory only</summary>
    public static BitmapSource Grab(Native.RECT r)
    {
        using var bmp = new System.Drawing.Bitmap(Math.Max(1, r.W), Math.Max(1, r.H), System.Drawing.Imaging.PixelFormat.Format32bppRgb);
        using (var g = System.Drawing.Graphics.FromImage(bmp))
            g.CopyFromScreen(r.Left, r.Top, 0, 0, new System.Drawing.Size(r.W, r.H), System.Drawing.CopyPixelOperation.SourceCopy);
        var data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, bmp.Width, bmp.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, bmp.PixelFormat);
        try
        {
            var bs = BitmapSource.Create(bmp.Width, bmp.Height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * bmp.Height, data.Stride);
            bs.Freeze();
            return bs;
        }
        finally { bmp.UnlockBits(data); }
    }

    /// <summary>a part of the frozen screen as a picture of its own</summary>
    public static BitmapSource Crop(BitmapSource all, Native.RECT virt, Native.RECT r)
    {
        var c = new CroppedBitmap(all, new Int32Rect(r.Left - virt.Left, r.Top - virt.Top, r.W, r.H));
        var wb = new WriteableBitmap(c);
        wb.Freeze();
        return wb;
    }

    /// <summary>the visible top-level windows, front to back, with their visible frame (from Blink's WindowList)</summary>
    public static List<Win> Windows()
    {
        var list = new List<Win>();
        uint me = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            if (!IsWindowVisible(h) || IsIconic(h)) return true;
            Native.GetWindowThreadProcessId(h, out uint pid);
            if (pid == me) return true;
            if (DwmGetWindowAttribute(h, 14 /*DWMWA_CLOAKED*/, out int cloaked, 4) == 0 && cloaked != 0) return true;
            if (Native.ClassOf(h) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return true;
            if (DwmGetWindowAttribute(h, 9 /*DWMWA_EXTENDED_FRAME_BOUNDS*/, out Native.RECT r, Marshal.SizeOf<Native.RECT>()) != 0 && !Native.GetWindowRect(h, out r)) return true;
            if (r.W < 8 || r.H < 8) return true;
            var t = new StringBuilder(4);
            if (GetWindowTextW(h, t, 4) == 0 && GetWindowTextLengthW(h) == 0) return true; // invisible helpers without a title
            list.Add(new Win(h, r));
            return true;
        }, 0);
        return list;
    }

    private delegate bool EnumProc(nint h, nint l);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc cb, nint l);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(nint h);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(nint h, StringBuilder s, int n);
    [DllImport("user32.dll")] private static extern int GetWindowTextLengthW(nint h);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint h, int attr, out int v, int size);
    [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(nint h, int attr, out Native.RECT v, int size);
}
