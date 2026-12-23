using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using BlinkClip.Ui;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Shot;

/// <summary>
/// „Anschauen“: the screenshot big over a darkened screen. It grows out of where it was (the corner card, or the
/// picture in Win + V); under it a black pill with its size, Text kopieren, Bearbeiten, Bild kopieren, Speichern and ✕.
/// Text in the picture is marked like in a document, letter by letter (<see cref="LiveText"/>): over text the pointer
/// becomes the text cursor, a double click marks a word, three clicks the line, Strg + A all. Strg + C
/// or „Auswahl kopieren“ (the Text button; with nothing marked it takes all the text) puts the marked text and the picture together on the clipboard. Esc first drops the
/// marking, then closes; so do a click beside it and ✕.
/// </summary>
internal sealed class ShotViewer : Window
{
    private readonly ClipStore _store;
    private readonly ClipEntry _entry;
    private readonly BitmapSource _img;
    private readonly Native.RECT _start, _work;
    private readonly double _s;
    private readonly Border _back, _pic, _bar;
    private readonly ScaleTransform _picScale = new(1, 1);
    private readonly TranslateTransform _picMove = new();
    private readonly TranslateTransform _barMove = new(0, 14);
    private readonly TextBlock _textText;
    private readonly Border _copyBtn, _saveBtn;
    private readonly Border _textBtn;
    private readonly Canvas _textLayer;
    private readonly double _pw;
    /// <summary>the recognized words over the shown picture, and what of them is marked</summary>
    private readonly LiveText _text = new();
    private nint _hwnd;
    private bool _closing, _saving;
    private readonly System.Diagnostics.Stopwatch _age = System.Diagnostics.Stopwatch.StartNew();

    public ShotViewer(ClipStore store, ClipEntry entry, BitmapSource img, Native.RECT start, nint mon)
    {
        _store = store;
        _entry = entry;
        _img = img;
        _start = start;
        _work = Native.Monitor(mon).rcWork;
        _s = Native.ScaleOf(mon);

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        Left = -30000; Top = -30000; Width = 10; Height = 10;
        FontFamily = Font;
        FontSize = 12.5;
        Foreground = White;
        Title = "BlinkClip Screenshot";

        double ww = _work.W / _s, wh = _work.H / _s;
        // as large as it is (1 : 1 on this screen), at most what fits with room for the pill
        double k = Math.Min(1, Math.Min((ww - 120) / (img.PixelWidth / _s), (wh - 150) / (img.PixelHeight / _s)));
        double pw = Math.Max(40, img.PixelWidth / _s * k), ph = Math.Max(30, img.PixelHeight / _s * k);

        _back = new Border { Background = B("#A6000000"), Opacity = 0 };
        _back.MouseLeftButtonUp += (_, e) => { e.Handled = true; Done(); };

        var tg = new TransformGroup();
        tg.Children.Add(_picScale);
        tg.Children.Add(_picMove);
        _pic = new Border
        {
            Width = pw, Height = ph, CornerRadius = new CornerRadius(12), Background = new ImageBrush(img) { Stretch = Stretch.Fill },
            RenderTransform = tg, RenderTransformOrigin = new Point(0, 0),
            Effect = new DropShadowEffect { BlurRadius = 40, ShadowDepth = 12, Direction = 270, Opacity = .45 },
        };
        // one handler: letting go ends a marking (and keeps the click from closing the view)
        _pic.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (_text.Dragging) { _text.Up(); _pic.ReleaseMouseCapture(); }
        };
        _pw = pw;
        _textLayer = new Canvas { Width = pw, Height = ph, ClipToBounds = true, IsHitTestVisible = false };
        _pic.Child = _textLayer;
        _pic.MouseLeftButtonDown += PicDown;
        _pic.MouseMove += PicMove;
        _pic.LostMouseCapture += (_, _) => _text.Up();

        var size = new TextBlock { Text = $"{img.PixelWidth} × {img.PixelHeight}", Foreground = Gray2, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 10, 0) };
        // always there: dim while the text is still being read, then „Text kopieren“ (or „Kein Text“)
        _textBtn = Parts.Mini(Icons.Scan, Loc("Reading text …", "Text wird gelesen …"), CopyText, Loc("Copy the recognized text – the selection or all of it (with the image)", "Den erkannten Text kopieren – markierter Text oder alles (mit Bild)"));
        _textBtn.Opacity = .5;
        _textText = (TextBlock)((StackPanel)_textBtn.Child).Children[1];
        var copy = Parts.Mini(Icons.Photo, Loc("Copy image", "Bild kopieren"), Copy, Loc("Puts the image on the clipboard", "Das Bild in die Zwischenablage"));
        var edit = Parts.Mini(Icons.Pencil, Loc("Edit", "Bearbeiten"), Edit, Loc("Draw, text, pixelate, crop (E)", "Zeichnen, Text, Verpixeln, Zuschneiden (E)"));
        var save = Parts.Mini(Icons.Download, Loc("Save", "Speichern"), Save, Loc("Save as file …", "Als Datei speichern …"), primary: true);
        var close = Parts.Mini(Icons.X, null, Done, Loc("Close (Esc)", "Schließen (Esc)"));
        (_copyBtn, _saveBtn) = (copy, save);
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(size);
        row.Children.Add(_textBtn);
        row.Children.Add(edit);
        row.Children.Add(copy);
        row.Children.Add(save);
        row.Children.Add(close);
        _bar = new Border
        {
            Background = Brushes.Black, BorderBrush = Hairline, BorderThickness = new Thickness(.5), CornerRadius = new CornerRadius(20), Padding = new Thickness(10, 7, 7, 7),
            Child = row, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 18, 0, 0), Opacity = 0, RenderTransform = _barMove,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 6, Direction = 270, Opacity = .3 },
        };
        _bar.MouseLeftButtonUp += (_, e) => e.Handled = true;

        var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        middle.Children.Add(_pic);
        middle.Children.Add(_bar);
        var root = new Grid();
        root.Children.Add(_back);
        root.Children.Add(middle);
        Content = root;

        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape) { e.Handled = true; if (_text.Any) { _text.Clear(); DrawMarked(); } else Done(); }
            else if (e.Key == Key.C && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; CopyKey(); }
            else if (e.Key == Key.E && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Edit(); }
            else if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; _text.All(); DrawMarked(); }
            else if (_text.Key(e.Key, Keyboard.Modifiers)) { e.Handled = true; DrawMarked(); }
            else if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Save(); }
        };

        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Native.ToolWindow(_hwnd);
            Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, _work.Left, _work.Top, _work.W, _work.H, 0);
        };
        Activated += (_, _) => Log.Line("viewer: activated");
        Deactivated += (_, _) =>
        {
            Log.Line($"viewer: deactivated (saving {_saving}, {_age.ElapsedMilliseconds} ms)");
            if (_saving || _closing) return;
            // right after opening Windows may hand the focus back to the app that had it: take it again
            if (_age.ElapsedMilliseconds < 700) { Dispatcher.BeginInvoke(() => Native.ForceForeground(_hwnd)); return; }
            Done();
        };
        LoadText();
        Loaded += (_, _) => { Native.ForceForeground(_hwnd); Activate(); Focus(); Dispatcher.BeginInvoke(Enter, System.Windows.Threading.DispatcherPriority.Loaded); };
    }

    /// <summary>grows from where it was to the middle, the screen darkens, the pill comes up</summary>
    private void Enter()
    {
        UpdateLayout();
        var at = _pic.TranslatePoint(new Point(0, 0), this);
        double sx = (_start.Left - _work.Left) / _s, sy = (_start.Top - _work.Top) / _s;
        double kx = Math.Max(.02, _start.W / _s / _pic.ActualWidth), ky = Math.Max(.02, _start.H / _s / _pic.ActualHeight);
        var ease = new Bezier(.3, 1.12, .5, 1);
        var d = S(.42);
        _picScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(kx, 1, d) { EasingFunction = ease });
        _picScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(ky, 1, d) { EasingFunction = ease });
        _picMove.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(sx - at.X, 0, d) { EasingFunction = ease });
        _picMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(sy - at.Y, 0, d) { EasingFunction = ease });
        _back.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.25)));
        _bar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.22)) { BeginTime = TimeSpan.FromSeconds(.16) });
        _barMove.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(14, 0, S(.4)) { BeginTime = TimeSpan.FromSeconds(.16), EasingFunction = Bezier.Springy });
    }

    /// <summary>the text recognition's result: the words become markable; a soft glow shows once where text is</summary>
    private async void LoadText()
    {
        var r = await ShotText.Read(_img);
        if (_closing) return;
        if (r.Lines.Count == 0) { _textText.Text = Loc("No text", "Kein Text"); _textBtn.ToolTip = Loc("No text was found in this image", "In diesem Bild wurde kein Text erkannt"); return; }
        double k = _pw / _img.PixelWidth;
        _text.Load(r.Lines.SelectMany((l, li) => l.Words.Select(w => (w.Text, li, new Rect(w.Box.X * k, w.Box.Y * k, w.Box.Width * k, w.Box.Height * k), w.Cuts.Select(c => c * k).ToArray()))));
        if (_text.Words.Count == 0) { _textText.Text = Loc("No text", "Kein Text"); return; }
        _textBtn.Opacity = 1;
        _textText.Text = Loc("Copy text", "Text kopieren");
        _pic.ToolTip = null;

        // the glow: every line lights up softly once and fades (like Live Text finding text)
        var glow = new Canvas { IsHitTestVisible = false, Opacity = 0 };
        foreach (var box in _text.Boxes(0, _text.Full.Length, 3, 2))
        {
            var g = new Border { Width = box.Width, Height = box.Height, CornerRadius = new CornerRadius(4), Background = B("#40FFFFFF") };
            Canvas.SetLeft(g, box.X);
            Canvas.SetTop(g, box.Y);
            glow.Children.Add(g);
        }
        _textLayer.Children.Add(glow);
        var a = new DoubleAnimationUsingKeyFrames { BeginTime = TimeSpan.FromSeconds(.35) };
        a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(.25))));
        a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(.9)), new CubicEase()));
        a.Completed += (_, _) => _textLayer.Children.Remove(glow);
        glow.BeginAnimation(OpacityProperty, a);
    }

    private void PicDown(object sender, MouseButtonEventArgs e)
    {
        if (_text.Words.Count == 0) return;
        _text.Down(e.GetPosition(_textLayer), e.ClickCount, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), 1);
        if (_text.Dragging) _pic.CaptureMouse();
        DrawMarked();
    }

    private void PicMove(object sender, MouseEventArgs e)
    {
        if (_text.Words.Count == 0) return;
        var p = e.GetPosition(_textLayer);
        if (_text.Dragging) { _text.Drag(p); DrawMarked(); return; }
        _pic.Cursor = _text.Over(p, 1) ? Cursors.IBeam : null;
    }

    private void DrawMarked()
    {
        for (int i = _textLayer.Children.Count - 1; i >= 0; i--)
            if (_textLayer.Children[i] is Border { Tag: "sel" }) _textLayer.Children.RemoveAt(i);
        if (_text.Words.Count == 0) return;
        _textText.Text = _text.Any ? Loc("Copy selection", "Auswahl kopieren") : Loc("Copy text", "Text kopieren");
        if (!_text.Any) return;
        foreach (var r in _text.Boxes(_text.Lo, _text.Hi, 3, 2))
        {
            var m = new Border { Tag = "sel", Width = r.Width, Height = r.Height, CornerRadius = new CornerRadius(3), Background = B("#800A84FF") };
            Canvas.SetLeft(m, r.X);
            Canvas.SetTop(m, r.Y);
            _textLayer.Children.Add(m);
        }
    }

    /// <summary>Text kopieren: the marked letters, or (nothing marked) all the text; with the picture</summary>
    private void CopyText()
    {
        if (_text.Words.Count == 0) return;
        if (!_text.Any) { _text.All(); DrawMarked(); }
        _store.AddText(_text.Text, Loc("Text from screenshot", "Text aus Screenshot"), _img);
        Knob.Of(_textBtn)!.Done(Loc("Text copied", "Text kopiert"), 1.6);
    }

    /// <summary>Strg + C: marked text if there is some, otherwise the picture</summary>
    private void CopyKey()
    {
        if (_text.Any) CopyText(); else Copy();
    }

    private void Copy()
    {
        _store.Copy(_entry);
        Knob.Of(_copyBtn)!.Done(Loc("Image copied", "Bild kopiert"), 1.6);
    }

    /// <summary>Bearbeiten: the big view gives way to the editor</summary>
    private void Edit()
    {
        if (_closing) return;
        var mon = Native.MonitorAt(_work.Left + _work.W / 2, _work.Top + _work.H / 2);
        Done();
        new ShotEditor(_store, _entry, _img, mon).Show();
    }

    private void Save()
    {
        _saving = true;
        if (ShotFiles.Save(_img, this) != null) Knob.Of(_saveBtn)!.Done(Loc("Saved", "Gespeichert"), 1.6);
        _saving = false;
        Native.ForceForeground(_hwnd);
    }

    private void Done()
    {
        if (_closing) return;
        _closing = true;
        Log.Line("viewer: closing");
        var e = Bezier.Standard;
        _pic.RenderTransformOrigin = new Point(.5, .5);
        var o = new DoubleAnimation(0, S(.2)) { EasingFunction = e };
        o.Completed += (_, _) => Close();
        _back.BeginAnimation(OpacityProperty, o);
        _bar.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.12)));
        _pic.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.2)) { EasingFunction = e });
        _picScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.96, S(.2)) { EasingFunction = e });
        _picScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.96, S(.2)) { EasingFunction = e });
    }
}
