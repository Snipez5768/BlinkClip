using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.Win32;

namespace BlinkClip;

/// <summary>A key combination: modifiers plus one key (a Windows virtual-key code).</summary>
internal readonly record struct Combo(bool Win, bool Ctrl, bool Alt, bool Shift, int Vk)
{
    public IEnumerable<string> Parts()
    {
        if (Win) yield return "Win";
        if (Ctrl) yield return Loc("Ctrl", "Strg");
        if (Alt) yield return "Alt";
        if (Shift) yield return Loc("Shift", "Umschalt");
        yield return KeyName(Vk);
    }

    public override string ToString() => string.Join(" + ", Parts());

    /// <summary>a plain key alone would break typing: only F-keys, Druck and Pause may go without a modifier</summary>
    public bool Usable => Vk != 0 && (Win || Ctrl || Alt || Vk is >= 0x70 and <= 0x87 or 0x2C or 0x13);

    public static string KeyName(int vk) => vk switch
    {
        >= 0x70 and <= 0x87 => "F" + (vk - 0x6F),
        0x20 => Loc("Space", "Leertaste"), 0x0D => "Enter", 0x09 => "Tab", 0x08 => Loc("Backspace", "Rück"), 0x2C => Loc("PrtSc", "Druck"), 0x13 => "Pause",
        0x2D => Loc("Ins", "Einfg"), 0x2E => Loc("Del", "Entf"), 0x24 => Loc("Home", "Pos1"), 0x23 => Loc("End", "Ende"), 0x21 => Loc("PgUp", "Bild ↑"), 0x22 => Loc("PgDn", "Bild ↓"),
        0x25 => "←", 0x26 => "↑", 0x27 => "→", 0x28 => "↓", 0x1B => "Esc",
        >= 0x60 and <= 0x69 => "Num " + (vk - 0x60),
        _ => MapVirtualKeyW((uint)vk, 2) is var c and > 32 ? char.ToUpperInvariant((char)(c & 0xFFFF)).ToString() : Loc($"Key {vk}", $"Taste {vk}"),
    };

    [DllImport("user32.dll")] private static extern uint MapVirtualKeyW(uint code, uint type);
}

/// <summary>
/// What the user set in the Win + V window (Einstellungen). Only these settings are written to disk
/// (%APPDATA%\BlinkClip\settings.json) – never a picture, and nothing that was copied unless the user switches on
/// „Angeheftetes behalten“ (<see cref="PinFile"/>).
/// </summary>
internal sealed class Settings
{
    /// <summary>"en" or "de"; null: not asked yet (LanguagePick), English until then</summary>
    public string? Language { get; set; }
    /// <summary>asks GitHub for a new version once a day; loading and installing always takes a click</summary>
    public bool AutoUpdate { get; set; } = true;
    /// <summary>the island has already told about this version</summary>
    public string? UpdateSeen { get; set; }
    public bool TakeListKey { get; set; } = true;
    public int KeepEntries { get; set; } = 80;
    public int KeepImages { get; set; } = 30;
    public bool SecretsExpire { get; set; } = true;
    /// <summary>pinned texts survive a restart, encrypted on the disk</summary>
    public bool KeepPins { get; set; }
    /// <summary>Einfügen brings fonts, colours and links along; Umschalt + Enter never does</summary>
    public bool KeepFormat { get; set; } = true;
    /// <summary>pictures are read in the background, so the search finds the words in them</summary>
    public bool PictureSearch { get; set; } = true;
    /// <summary>0 Bereich, 1 Fenster, 2 Ganz</summary>
    public int ShotMode { get; set; }
    public bool ShotIsland { get; set; } = true;
    /// <summary>Win + V wide: the list on the left, the chosen entry big on the right (off = the compact window)</summary>
    public bool ListWide { get; set; }
    /// <summary>Stapel-Insel: a ring around the count shows how much of the stack is left</summary>
    public bool StackRing { get; set; }
    /// <summary>Editor: „Rand“ and „Füllung“ show the shape (squares for Rechteck) instead of dots</summary>
    public bool ShapeIcons { get; set; } = true;
    /// <summary>Lupe: the symbol under the mouse grows to this size (the button around it does not)</summary>
    public bool Lens { get; set; } = true;
    public int LensPercent { get; set; } = 125;
    /// <summary>Lupe: the symbols beside it grow a little too</summary>
    public bool LensNear { get; set; }
    public Combo ListKey { get; set; } = new(true, false, false, false, 0x56);   // Win + V
    public Combo ShotKey { get; set; } = new(false, true, true, false, 0x53);   // Strg + Alt + S
    public Combo StackKey { get; set; } = new(false, true, true, false, 0x56);  // Strg + Alt + V
    public Combo TextKey { get; set; } = new(false, true, true, false, 0x54);   // Strg + Alt + T: Text vom Bildschirm
    public Combo AgainKey { get; set; } = new(false, true, true, false, 0x52);  // Strg + Alt + R: denselben Bereich nochmal

    public event Action? Changed;
#if DEBUG
    /// <summary>tests: tells everyone, without writing the settings of this PC</summary>
    public void Touch() => Changed?.Invoke();
#endif

    private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlinkClip");
    private static string FilePath => Path.Combine(Folder, "settings.json");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static Settings Load()
    {
        try
        {
            if (File.Exists(FilePath) && JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), Json) is { } s)
            {
                s.KeepEntries = Math.Clamp(s.KeepEntries, 10, 200);
                s.KeepImages = Math.Clamp(s.KeepImages, 5, 100);
                s.ShotMode = Math.Clamp(s.ShotMode, 0, 2);
                s.LensPercent = Math.Clamp(s.LensPercent, 110, 170);
                if (!s.ListKey.Usable) s.ListKey = new Settings().ListKey;
                if (!s.ShotKey.Usable) s.ShotKey = new Settings().ShotKey;
                if (!s.StackKey.Usable) s.StackKey = new Settings().StackKey;
                if (!s.TextKey.Usable) s.TextKey = new Settings().TextKey;
                if (!s.AgainKey.Usable) s.AgainKey = new Settings().AgainKey;
                Lang.From(s);
                return s;
            }
        }
        catch (Exception e) { Log.Line("settings: " + e.Message); }
        return new Settings();
    }

    /// <summary>saves and tells everyone who cares</summary>
    public void Save()
    {
#if DEBUG
        if (ClipStore.Quiet) { Lang.From(this); Changed?.Invoke(); return; }     // tests never write the settings of this PC
#endif
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
        }
        catch (Exception e) { Log.Line("settings: " + e.Message); }
        Lang.From(this);
        Changed?.Invoke();
    }
}

/// <summary>„Mit Windows starten“: the Run key of the current user.</summary>
internal static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "BlinkClip";

    public static bool On
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(RunName) != null;
        }
        set
        {
            using var k = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) k.SetValue(RunName, $"\"{Environment.ProcessPath}\"");
            else k.DeleteValue(RunName, false);
        }
    }

    /// <summary>Windows starts this very copy, not one from another folder</summary>
    public static bool Mine
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return string.Equals(k?.GetValue(RunName) as string, $"\"{Environment.ProcessPath}\"", StringComparison.OrdinalIgnoreCase);
        }
    }
}
