using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// „English or Deutsch?“ The installer itself (Velopack) has no pages of its own, so it asks here, right after it put
/// BlinkClip in place; once only, until something was picked. English is chosen already: Enter, Esc and closing take it.
/// </summary>
internal sealed class LanguagePick : Window
{
    private const double Edge = 28;
    private readonly Settings _set;
    private readonly Border[] _rows = new Border[2];
    private readonly Border _panel;
    private int _sel;
    private bool _done;

    public LanguagePick(Settings set)
    {
        _set = set;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = Font;
        Foreground = White;
        UseLayoutRounding = true;
        Title = "BlinkClip";

        var sp = new StackPanel { Width = 264 };
        sp.Children.Add(new Border { Height = 44, Margin = new Thickness(0, 4, 0, 10), Child = new Eyes(19, 34, 10, 12, 20.8).Face });
        sp.Children.Add(new TextBlock { Text = "Choose your language", FontSize = 16, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center });
        sp.Children.Add(new TextBlock { Text = "Sprache wählen", FontSize = 12, Foreground = Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 16) });
        sp.Children.Add(_rows[0] = Row(0, "English"));
        sp.Children.Add(_rows[1] = Row(1, "Deutsch"));
        sp.Children.Add(new TextBlock
        {
            Text = "You can change this in the settings.\nDas geht später auch in den Einstellungen.", FontSize = 11, Foreground = Gray, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 12, 0, 0),
        });
        _panel = new Border
        {
            Margin = new Thickness(Edge), Padding = new Thickness(20, 20, 20, 18), CornerRadius = new CornerRadius(24), Background = Brushes.Black, BorderBrush = Hairline, BorderThickness = new Thickness(.5), Child = sp,
            Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 8, Direction = 270, Opacity = .4, Color = Colors.Black },
        };
        Content = _panel;
        Paint();
        PreviewKeyDown += Key;
        Loaded += (_, _) => { Activate(); BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.18))); };
        Closing += (_, _) => Take();
    }

    private Border Row(int i, string name)
    {
        var b = new Border
        {
            Height = 42, CornerRadius = new CornerRadius(14), Cursor = Cursors.Hand, Margin = new Thickness(0, i == 0 ? 0 : 6, 0, 0),
            Child = new TextBlock { Text = name, FontSize = 14, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        b.MouseEnter += (_, _) => { _sel = i; Paint(); };
        b.MouseLeftButtonUp += (_, e) => { e.Handled = true; _sel = i; Close(); };
        return b;
    }

    private void Paint()
    {
        for (int i = 0; i < 2; i++) _rows[i].Background = i == _sel ? Blue : Surface;
    }

    private void Key(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case System.Windows.Input.Key.Up or System.Windows.Input.Key.Down or System.Windows.Input.Key.Tab: _sel = 1 - _sel; Paint(); break;
            case System.Windows.Input.Key.Enter: Close(); break;
            case System.Windows.Input.Key.Escape: _sel = 0; Close(); break;
            default: return;
        }
        e.Handled = true;
    }

    private void Take()
    {
        if (_done) return;
        _done = true;
        _set.Language = _sel == 1 ? Lang.De : Lang.En;
        _set.Save();
    }

#if DEBUG
    /// <summary>draws it into a PNG, without showing it and without saving a choice</summary>
    public void Snapshot(string path)
    {
        Content = null;
        _panel.SetValue(System.Windows.Documents.TextElement.ForegroundProperty, White);
        _panel.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, Font);
        _panel.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        _panel.Arrange(new Rect(_panel.DesiredSize));
        _panel.UpdateLayout();
        var rt = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(_panel.DesiredSize.Width * 2), (int)(_panel.DesiredSize.Height * 2), 192, 192, PixelFormats.Pbgra32);
        rt.Render(_panel);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rt));
        using var f = System.IO.File.Create(path);
        enc.Save(f);
    }
#endif
}
