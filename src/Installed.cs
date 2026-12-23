using System.Diagnostics;
using System.IO;
using Velopack;

namespace BlinkClip;

/// <summary>
/// What belongs to the installer (scripts/release.ps1): it puts BlinkClip into %LOCALAPPDATA%\BlinkClip, for this user
/// only and without admin rights. Settings and kept pins live in %APPDATA%\BlinkClip, so an uninstall leaves them alone.
/// </summary>
internal static class Installed
{
    /// <summary>the installer has just put this copy there and starts it for the first time</summary>
    public static bool First { get; private set; }

    /// <summary>this copy has just replaced an older one and starts for the first time: its number</summary>
    public static string? Updated { get; private set; }

    /// <summary>comes before everything else: the installer starts the program with its own arguments for a moment</summary>
    public static void Hooks()
    {
        VelopackApp.Build()
            .OnFirstRun(_ => First = true)
            .OnRestarted(v => Updated = v.ToString())
            .OnBeforeUninstallFastCallback(_ => { if (Autostart.Mine) Autostart.On = false; })
            .Run();
        if (!First) return;
        // a copy from another folder would keep Win + V for itself, and Windows would go on starting that one
        foreach (var p in Others())
            using (p)
                try { p.Kill(); p.WaitForExit(5000); }
                catch (Exception e) { Log.Line("taking over: " + e.Message); }
        try { if (Autostart.On) Autostart.On = true; }
        catch (Exception e) { Log.Line("autostart: " + e.Message); }
    }

    /// <summary>BlinkClip of this user from another folder; whatever else has that name stays untouched</summary>
    public static List<Process> Others()
    {
        using var me = Process.GetCurrentProcess();
        var found = new List<Process>();
        foreach (var p in Process.GetProcessesByName("BlinkClip"))
        {
            try
            {
                if (p.Id != me.Id && p.SessionId == me.SessionId && p.MainModule is { } m
                    && m.FileVersionInfo.ProductName == "BlinkClip" && !string.Equals(m.FileName, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase))
                { found.Add(p); continue; }
            }
            catch (Exception e) { Log.Line("looking for others: " + e.Message); }
            p.Dispose();
        }
        return found;
    }
}
