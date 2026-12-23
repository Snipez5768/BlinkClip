namespace BlinkClip;

/// <summary>Only for troubleshooting: writes lines to the file named in BLINKCLIP_LOG, otherwise nothing.</summary>
internal static class Log
{
    private static readonly string? File_ = Environment.GetEnvironmentVariable("BLINKCLIP_LOG");

    public static void Line(string s)
    {
        System.Diagnostics.Debug.WriteLine(s);
        if (File_ == null) return;
        try { System.IO.File.AppendAllText(File_, $"{DateTime.Now:HH:mm:ss.fff} {s}{Environment.NewLine}"); } catch { }
    }
}
