using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace BlinkClip;

/// <summary>
/// „Angeheftetes behalten“ (off unless switched on): the pinned texts, encrypted for this Windows account (DPAPI), in
/// %APPDATA%\BlinkClip\angeheftet.dat. Passwords, pictures and everything that is not pinned never get there; switched
/// off, the file is deleted.
/// </summary>
internal sealed class PinFile(string path)
{
    public sealed record Item(ClipKind Kind, string Text, string[]? Files, string App, DateTime Time, string? Html, string? Rtf);

    public static string Standard => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BlinkClip", "angeheftet.dat");

    private string? _last;      // what the file holds right now

    public List<ClipEntry> Load()
    {
        if (!File.Exists(path)) return [];
        try
        {
            string json = System.Text.Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser));
            var items = JsonSerializer.Deserialize<List<Item>>(json) ?? [];
            _last = json;
            return [.. items.Select(i => new ClipEntry { Kind = i.Kind, Text = i.Text, Files = i.Files, App = i.App, Time = i.Time, Html = i.Html, Rtf = i.Rtf, Pinned = true })];
        }
        catch (Exception e)
        {
            // unreadable (another account, damaged): put aside, not overwritten
            Log.Line("pins: " + e.Message);
            try { File.Move(path, path + ".unlesbar", true); } catch { }
            return [];
        }
    }

    public void Save(IEnumerable<ClipEntry> all)
    {
        var items = all.Where(e => e.Pinned && !e.Secret && e.Kind != ClipKind.Image).Select(e => new Item(e.Kind, e.Text, e.Files, e.App, e.Time, e.Html, e.Rtf)).ToList();
        string json = JsonSerializer.Serialize(items);
        if (json == _last) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // whole or not at all: a half-written file would lose the pins
            File.WriteAllBytes(path + ".neu", ProtectedData.Protect(System.Text.Encoding.UTF8.GetBytes(json), null, DataProtectionScope.CurrentUser));
            File.Move(path + ".neu", path, true);
            _last = json;
        }
        catch (Exception e) { Log.Line("pins: " + e.Message); }
    }

    public void Delete()
    {
        _last = null;
        try { File.Delete(path); } catch (Exception e) { Log.Line("pins: " + e.Message); }
    }
}
