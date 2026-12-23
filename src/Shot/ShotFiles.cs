using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace BlinkClip.Shot;

/// <summary>
/// The only way a picture reaches the disk: the user clicks „Speichern“ and picks the place. Nothing is written
/// otherwise (and no temporary files either).
/// </summary>
internal static class ShotFiles
{
    private static string? _lastDir;

    /// <summary>„Speichern unter …“; the full path when it was saved, null when cancelled or failed</summary>
    public static string? Save(BitmapSource img, Window? owner)
    {
        string pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        string shots = Path.Combine(pictures, "Screenshots");
        var dlg = new SaveFileDialog
        {
            Title = Loc("Save screenshot", "Screenshot speichern"),
            FileName = $"Screenshot {DateTime.Now:yyyy-MM-dd HH-mm-ss}",
            DefaultExt = ".png",
            Filter = Loc("PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg", "PNG-Bild (*.png)|*.png|JPEG-Bild (*.jpg)|*.jpg"),
            InitialDirectory = _lastDir is { } d && Directory.Exists(d) ? d : Directory.Exists(shots) ? shots : pictures,
            AddExtension = true,
            OverwritePrompt = true,
        };
        if (dlg.ShowDialog(owner) != true) return null;
        try
        {
            BitmapEncoder enc = dlg.FilterIndex == 2 || dlg.FileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || dlg.FileName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase)
                ? new JpegBitmapEncoder { QualityLevel = 92 }
                : new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(img));
            using (var f = File.Create(dlg.FileName)) enc.Save(f);
            _lastDir = Path.GetDirectoryName(dlg.FileName);
            Log.Line("screenshot saved by the user: " + dlg.FileName);
            return dlg.FileName;
        }
        catch (Exception ex)
        {
            Log.Line("screenshot save: " + ex.Message);
            string msg = Loc("The image could not be saved:\n", "Das Bild konnte nicht gespeichert werden:\n") + ex.Message;
            if (owner != null) MessageBox.Show(owner, msg, "BlinkClip", MessageBoxButton.OK, MessageBoxImage.Warning);
            else MessageBox.Show(msg, "BlinkClip", MessageBoxButton.OK, MessageBoxImage.Warning);
            return null;
        }
    }
}
