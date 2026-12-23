using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using static BlinkClip.Ui.Look;

namespace BlinkClip.Ui;

/// <summary>
/// Win + V (docs/mockups/win-v-blink.html): a black, rounded window at the caret, in two looks.
/// Kompakt (B, 430 px): on top the eyes, the search, the copy stack and the settings; the pictures as rounded tiles
/// (on hover ⓘ, Anschauen, Bearbeiten along their bottom edge; ⓘ shows a small card under the picture); under them the rows in sections Angeheftet, Heute,
/// Gestern, Früher in two lines – the text, under it app and age. The chosen entry shows round buttons with name
/// bubbles and the blue Einfügen.
/// Breit (C, setting „Ansicht“, 780 px): filter chips, small tiles and the list on the left, on the right the chosen
/// entry big (the whole text, the picture, the colour) with all its buttons under it.
/// Marked entries (Tab, Strg + Klick, the circle at the side) stand numbered in a Stapel card beside the window, where
/// dragging sorts them. The eyes top left turn into an ✕ on hover and close the window.
/// Stapel-Einfügen: Tab, Strg + Klick or the Markieren button number the entries; a blue bar at the bottom then
/// offers „Alle einfügen“ (or Enter). The gear slides the settings in as a page of the same window.
/// </summary>
internal sealed partial class ClipWindow : Window
{
    private const double Tallest = 940;       // the window is always this high (or as high as the screen), see Stage
    private const double SettingsTall = 545;  // about the height of the settings page, with its margins
    private const double M = 14, CW = 262;   // CW: room for the Stapel card beside the window
    private bool _wide;
    private double Pw => PwOf(_wide);
    private static double PwOf(bool wide) => wide ? 780 : 430;

    private readonly ClipStore _store;
    private readonly Settings _set;
    private readonly KeyHook _keys;
    private readonly CopyStack _copyStack;

    private readonly Grid _anim;
    private readonly ScaleTransform _scale = new(.6, .6);
    private readonly BlurEffect _blur = new() { Radius = 0 };
    private readonly Grid _pages;
    private readonly FrameworkElement _listPage;
    private FrameworkElement? _setPage;
    private readonly TextBox _search;
    private readonly TextBlock _placeholder;
    private readonly Border _stackBtn;
    private readonly Border _gear;
    private readonly Tips _tips = new(.25);
    /// <summary>the buttons of the chosen entry (they come in one after the other when the window opens), its Einfügen, and „Alle einfügen“</summary>
    private readonly List<Border> _acts = [];
    private (ClipEntry For, Border B)? _paste;
    private Border? _allBtn;
    private int _badgeWas;
    /// <summary>so long a closing window still says „Eingefügt“ or „Kopiert“; pasting does not wait for it</summary>
    private const double Stay = .5;
    private readonly TextBlock _stackBadgeText = new() { FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Blue, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _stackBadge;
    private readonly StackPanel _pics = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock _picHead = new() { FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Gray, Margin = new Thickness(18, 12, 18, 0) };
    private readonly StackPanel _chips = new() { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 12, 10, 0) };
    private readonly Border _panel, _preview, _leftBox;
    private readonly Grid _body, _left;
    private readonly Stage _root;
    private readonly Border _info = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(12, 2, 12, 0) };
    private readonly Border _stackCard;
    private Grid? _stackList;
    // the Leiste beside the list (marking): a dot per row, blue line, green between two marked neighbours
    private readonly Canvas _rail = new() { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Opacity = 0 };
    private Dictionary<ClipEntry, int> _railNums = new();
    private HashSet<(ClipEntry, ClipEntry)> _railGreen = new();
    private bool _railOn, _railAnimNext;
    private string _railKey = "";
    // the Stapel card: its rows, how many it showed last (the green line grows from there), the row being dragged
    private const double Step = 45;
    private readonly List<Border> _stackRows = new();
    private int _stackShown, _dragTo, _dragFrom = -1;
    private double _dragY0;
    private ClipEntry? _infoFor;
    private bool _cardLeft;
    private int _cardGen;
    private bool _cardGoes;
    private Action? _unmorph;
    // the eyes top left: one pair for the list and the settings. _faceRests: the pages are still moving
    private readonly Border _face;
    private bool _faceOver, _faceRests;
    private Action _remorph = null!;
    private ClipKind? _filter;
    private readonly ScrollViewer _picScroll;
    private readonly Border _picBar;
    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private readonly Grid _empty;
    private readonly Border _bottom;
    private readonly Eyes _eyes = new(7.6, 13.5, 4, 4.8, 8.3);

    private List<ClipEntry> _flat = [];
    private readonly List<ClipEntry> _marked = [];
    private readonly Dictionary<ClipEntry, IView> _views = [];
    private int _sel, _picCount;

    private nint _hwnd, _before;
    private bool _open, _opening, _flip, _press, _onSettings;
    private int _hideGen;
    private Native.RECT _work, _anchor;
    private int _top;       // where the window was put
    private double _s = 1;
    private Native.POINT _lastMouse;

    public bool IsOpen => _open;
    public bool OnSettings => _onSettings;

    public ClipWindow(ClipStore store, Settings set, KeyHook keys, CopyStack copyStack, Updates updates)
    {
        _store = store;
        _set = set;
        _keys = keys;
        _copyStack = copyStack;
        _updates = updates;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Topmost = true;
        ShowInTaskbar = false;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.Height;
        Width = Pw + 2 * M + CW;
        Left = -20000; Top = -20000;
        FontFamily = Font;
        FontSize = 12.5;
        Foreground = White;
        UseLayoutRounding = true;
        Title = "BlinkClip";

        // ---- header: eyes, search, copy stack, settings
        var searchIcon = Icons.Make(Icons.Search, 13, Gray);
        searchIcon.HorizontalAlignment = HorizontalAlignment.Left;
        _search = new TextBox
        {
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = White, CaretBrush = White,
            FontSize = 12.5, Padding = new Thickness(0), Margin = new Thickness(20, 0, 0, 0), VerticalContentAlignment = VerticalAlignment.Center,
            SelectionBrush = Blue, FocusVisualStyle = null,
        };
        _placeholder = new TextBlock { Foreground = Gray, Margin = new Thickness(22, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        var searchGrid = new Grid();
        searchGrid.Children.Add(searchIcon);
        searchGrid.Children.Add(_placeholder);
        searchGrid.Children.Add(_search);
        var searchBox = new Border { Height = 32, CornerRadius = new CornerRadius(15), Background = Surface, Padding = new Thickness(12, 0, 12, 0), Child = searchGrid, Margin = new Thickness(8, 0, 0, 0) };

        var headLens = new Lens();
        _stackBtn = Parts.Round(Icons.Stack, () => { if (_marked.Count > 0) StackMarked(); else { Away(true); _copyStack.Toggle(); } }, Loc("Copy stack", "Kopier-Stapel"), lens: headLens);
        _stackBadge = new Border
        {
            MinWidth = 15, Height = 15, CornerRadius = new CornerRadius(8), Background = White, Padding = new Thickness(3, 0, 3, 0), Child = _stackBadgeText,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -3, -3, 0), Visibility = Visibility.Collapsed, IsHitTestVisible = false,
        };
        var stackHost = new Grid();
        stackHost.Children.Add(_stackBtn);
        stackHost.Children.Add(_stackBadge);
        var gear = _gear = Parts.Round(Icons.Gear, () => ShowSettings(true), Loc("Settings", "Einstellungen"), lens: headLens);

        var head = new Grid { Margin = new Thickness(14, 14, 12, 0) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition());
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var eyes = new Border { Width = 32, Height = 32 };      // the place of the eyes; they lie over both pages (_face)
        Grid.SetColumn(searchBox, 1);
        Grid.SetColumn(stackHost, 2);
        var gearHost = new Grid { Children = { gear, _gearDot } };
        Grid.SetColumn(gearHost, 3);
        head.Children.Add(eyes);
        head.Children.Add(searchBox);
        head.Children.Add(stackHost);
        head.Children.Add(gearHost);
        // only in the empty list, where the eyes are down at the edge (ClipWindow.Void.cs)
        _closeBtn = Parts.Round(Icons.X, () => Away(true), Loc("Close", "Schließen"), "Esc", headLens);
        _close.Children.Add(_closeBtn);
        Grid.SetColumn(_close, 3);
        head.Children.Add(_close);

        // ---- pictures in a row
        _picScroll = new ScrollViewer
        {
            Content = new Grid { Children = { _picGhosts, _pics } }, HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Margin = new Thickness(10, 2, 10, 0), Focusable = false, Padding = new Thickness(0),
        };
        _picBar = new Border { CornerRadius = new CornerRadius(16), Background = Surface, Margin = new Thickness(14, 6, 14, 0), Padding = new Thickness(13, 5, 5, 5), Visibility = Visibility.Collapsed };
        _pics.Margin = _picGhosts.Margin = new Thickness(6, 7, 6, 5);

        // ---- rows
        _empty = Void();
        var listStack = new StackPanel();
        var rowsHost = new Grid();
        rowsHost.Children.Add(_pill);
        rowsHost.Children.Add(_ghosts);
        rowsHost.Children.Add(_rows);
        rowsHost.Children.Add(_rail);
        listStack.Children.Add(rowsHost);
        _rows.SizeChanged += (_, ev) => { if (_railOn && ev.HeightChanged) DrawRail(false); if (!_moving) Follow(true); };
        listStack.Children.Add(_empty);
        _scroll = new ScrollViewer
        {
            Content = listStack, MaxHeight = 360, Margin = new Thickness(0, 4, 0, 0),
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false,
        }.Smooth();

        _bottom = new Border();

        // the left side (or, compact, all of it): chips, pictures, the chosen picture's bar, the rows
        var left = _left = new Grid();
        for (int i = 0; i < 5; i++) left.RowDefinitions.Add(new RowDefinition { Height = i == 4 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        Grid.SetRow(_picHead, 1);
        Grid.SetRow(_picScroll, 2);
        Grid.SetRow(_picBar, 3);
        Grid.SetRow(_scroll, 4);
        left.Children.Add(_chips);
        left.Children.Add(_picHead);
        left.Children.Add(_picScroll);
        left.Children.Add(_picBar);
        left.Children.Add(_scroll);
        Grid.SetRow(_info, 4);
        Panel.SetZIndex(_info, 10);
        left.Children.Add(_info);
        _leftBox = new Border { Child = left, BorderBrush = Surface };
        _preview = new Border { Visibility = Visibility.Collapsed };
        Grid.SetColumn(_preview, 1);
        _body = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        _body.ColumnDefinitions.Add(new ColumnDefinition());
        _body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(0) });
        _body.Children.Add(_leftBox);
        _body.Children.Add(_preview);

        _listStrip = new Strip(head, _body, _bottom);
        _listPage = _listStrip.Page;

        _pages = new Grid { ClipToBounds = true };
        _pages.Children.Add(_listPage);

        _face = Face();
        var panel = _panel = new Border
        {
            Width = Pw, CornerRadius = new CornerRadius(24), Background = Brushes.Black,
            BorderBrush = Hairline, BorderThickness = new Thickness(.5), Child = new Grid { Children = { _pages, _float, _face } },
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 8, Direction = 270, Opacity = .32, Color = Colors.Black },
        };
        foreach (var layer in new[] { _pages, _float }) layer.SizeChanged += (_, _) => layer.Clip = new RectangleGeometry(new Rect(layer.RenderSize), 23.5, 23.5);
        _anim = new Grid { Margin = new Thickness(M), RenderTransform = _scale, Opacity = 0, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        _anim.Children.Add(panel);
        _stackCard = new Border
        {
            Width = CW - 12, Background = Brushes.Black, CornerRadius = new CornerRadius(22), BorderBrush = Hairline, BorderThickness = new Thickness(.5), Padding = new Thickness(12),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed,
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 8, Direction = 270, Opacity = .32, Color = Colors.Black },
        };
        _root = new Stage(_anim, _stackCard) { Tall = Tallest };
        _root.Children.Add(_anim);
        _root.Children.Add(_stackCard);
        _root.Children.Add(_over);
        _root.Children.Add(_tips);
        _root.SetValue(Tips.LayerProperty, _tips);
        Content = _root;
        SetSide();

        _search.TextChanged += (_, _) => { _placeholder.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; _sel = 0; _flat = []; Paint(); };
        PreviewKeyDown += Key;
        _root.PreviewMouseMove += (_, _) => { if (_dragging) DragStep(Where(_root)); };
        _root.PreviewMouseLeftButtonUp += (_, e) => { if (_dragging) { e.Handled = true; EndDrag(); } };
        _root.LostMouseCapture += (_, _) => { if (_dragging) EndDrag(); };
        _dragTimer.Tick += (_, _) => { if (_dragging) DragStep(Where(_root), timer: true); };
        Deactivated += (_, _) => { if (_open && !_opening && !_out) Away(false); };
        // its width changes only with the look, and that one sees to its place itself (SwitchView)
        SizeChanged += (_, e) => { if (_open && e.HeightChanged) Place(); };
        _overCard = () => _stackCard.IsMouseOver;
        _stackCard.MouseLeave += (_, _) => Later(.2, ReleaseStack);
        DpiChanged += (_, _) => { if (_open) Dispatcher.BeginInvoke(() => Place()); };
        MouseDown += (_, e) => { if (!_anim.IsMouseOver && !_stackCard.IsMouseOver) Away(false); };
        store.Changed += () =>
        {
            if (!_open || _onSettings) return;
            if (_edit != null) _paintAfter = true; else Paint();
        };
        copyStack.StateChanged += PaintStackButton;
        Relabel();
        set.Changed += () => { if (_german != Lang.German) Relabel(); };
        SetUpMore();
        SetUpUpdates();

        SourceInitialized += (_, _) => { _hwnd = new WindowInteropHelper(this).Handle; Native.ToolWindow(_hwnd); };
        new WindowInteropHelper(this).EnsureHandle();
    }

    /// <summary>shown once off screen at the start, so the first Win + V opens at once</summary>
    public void Warm()
    {
        Show();
        Hide();
    }

    // ---------------------------------------------------------------- building blocks

    private enum FaceIs { Eyes, Cross, Back }

    /// <summary>the eyes top left; on hover they close, slide together and turn into two strokes: an ✕ that closes the
    /// window, or on the settings page a &lt; that goes back to the list</summary>
    private Border Face()
    {
        double w = _eyes.Face.Width, mid = _eyes.Face.Height / 2;
        var turn = new[] { new RotateTransform(), new RotateTransform() };
        for (int i = 0; i < 2; i++) (_eyes.Balls[i].RenderTransform, _eyes.Balls[i].RenderTransformOrigin) = (turn[i], new Point(.5, .5));

        var face = new Border
        {
            Width = 32, Height = 32, CornerRadius = new CornerRadius(16), Background = Brushes.Transparent, Child = new Grid { Children = { _eyes.Face }, RenderTransform = _faceAt }, Cursor = Cursors.Hand,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(14, 14, 0, 0),
        };
        var now = FaceIs.Eyes;
        void Morph(FaceIs to)
        {
            if (to == now) return;
            bool wasEyes = now == FaceIs.Eyes, x = to != FaceIs.Eyes;
            now = to;
            _eyes.Off = x;
            var spring = new Bezier(.34, 1.4, .5, 1);
            var delay = TimeSpan.FromSeconds(x && wasEyes ? .05 : 0);
            // the strokes of the < meet at its tip: half as far apart as they are high
            const double Long = 10.5, Half = (Long - 2.4) / 1.41421356 / 2;
            for (int i = 0; i < 2; i++)
            {
                var (eye, r, pupil) = (_eyes.Balls[i], turn[i], _eyes.Pupils[i]);
                var (wide, high, left, top) = to switch
                {
                    FaceIs.Cross => (2.4, 16.0, w / 2 - 1.2, mid - 8),
                    FaceIs.Back => (2.4, Long, w / 2 - 1.2 - .5, mid - Long / 2 + (i == 0 ? -Half : Half)),
                    _ => (7.6, 13.5, i == 0 ? 0 : 11.6, 0.0),
                };
                eye.CornerRadius = new CornerRadius(x ? 1.2 : 3.8);
                eye.BeginAnimation(WidthProperty, new DoubleAnimation(wide, S(.2)) { BeginTime = delay });
                eye.BeginAnimation(HeightProperty, new DoubleAnimation(high, S(.32)) { EasingFunction = spring, BeginTime = delay });
                eye.BeginAnimation(Canvas.LeftProperty, new DoubleAnimation(left, S(.32)) { EasingFunction = spring, BeginTime = delay });
                eye.BeginAnimation(Canvas.TopProperty, new DoubleAnimation(top, S(.32)) { EasingFunction = spring, BeginTime = delay });
                r.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(x ? (i == 0 ? 45 : -45) : 0, S(.36)) { EasingFunction = new Bezier(.34, 1.5, .5, 1), BeginTime = TimeSpan.FromSeconds(x && wasEyes ? .1 : 0) });
                pupil.BeginAnimation(OpacityProperty, new DoubleAnimation(x ? 0 : 1, S(.12)));
            }
            face.Background = x ? Surface2 : Brushes.Transparent;
        }
        _remorph = () => Morph(!_faceOver || _faceRests ? FaceIs.Eyes : _onSettings ? FaceIs.Back : FaceIs.Cross);
        _unmorph = () => { _faceOver = false; _remorph(); };
        face.MouseEnter += (_, _) => { _faceOver = true; _remorph(); };
        face.MouseLeave += (_, _) => { _faceOver = false; _remorph(); };
        face.MouseLeftButtonDown += (_, e) => e.Handled = true;
        face.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (_faceRests) return;     // the second click of a double click on < must not close the window
            if (_onSettings) ShowSettings(false); else Away(true);
        };
        Parts.Tip(face, Loc("Close", "Schließen"), "Esc");
        return face;
    }

    /// <summary>the pages change: the eyes are eyes until the new page stands, then they mean what belongs to it</summary>
    private void FaceRests(bool rests)
    {
        _faceRests = rests;
        _remorph();
        if (rests) { _tips.Hide(); Parts.Tip(_face, _onSettings ? Loc("Back", "Zurück") : Loc("Close", "Schließen"), "Esc"); }
        else if (_faceOver) _tips.Show(_face);
    }

    private bool _german;

    /// <summary>everything that is built only once gets its words here, at the start and when the language changes; the rest is built anew each time anyway</summary>
    private void Relabel()
    {
        _german = Lang.German;
        _placeholder.Text = Loc("Type to search", "Tippen zum Suchen");
        _picHead.Text = Loc("IMAGES", "BILDER");
        _chips.Children.Clear();
        foreach (var (k, n) in new (ClipKind?, string)[] { (null, Loc("All", "Alles")), (ClipKind.Text, "Text"), (ClipKind.Link, "Links"), (ClipKind.Image, Loc("Images", "Bilder")), (ClipKind.Code, "Code") })
            _chips.Children.Add(Chip(k, n));
        PaintChips();
        PaintGear();
        Parts.Tip(_closeBtn, Loc("Close", "Schließen"), "Esc");
        Parts.Tip(_face, _onSettings ? Loc("Back", "Zurück") : Loc("Close", "Schließen"), "Esc");
        PaintStackButton();
        if (_bottom.Child != null) _bottom.Child = Hints();
        if (_open && !_onSettings) Paint(still: true);
        // the settings are open (the switch is in there): the same page again, in the new language
        if (!_onSettings || _setPage == null || !_pages.Children.Contains(_setPage)) return;
        _keys.Recorder = null;
        _pages.Children.Remove(_setPage);
        _pages.Children.Add(_setPage = BuildSettings());
    }

    private void PaintStackButton()
    {
        bool on = _copyStack.On;
        Knob.Of(_stackBtn)!.Paint((on ? Blue : Surface).Color, on ? Colors.White : C("#AEAEB2"));
        int left = on ? _copyStack.Left : 0;
        _stackBadgeText.Text = left.ToString();
        _stackBadge.Visibility = left > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (left > _badgeWas && _open) Pop(_stackBadge, 0);
        _badgeWas = left;
        if (on) Parts.Tip(_stackBtn, Loc("End copy stack", "Kopier-Stapel beenden"), _set.StackKey.ToString());
        else Parts.Tip(_stackBtn, Loc("Copy stack", "Kopier-Stapel"), _set.StackKey.ToString(), Loc("Whatever you copy next comes out in order with Ctrl + V", "Was du danach kopierst, kommt mit Strg + V der Reihe nach heraus"));
    }

    // ---------------------------------------------------------------- open / close

    public void Toggle(bool fromTray = false)
    {
        if (_open) { Away(true); return; }
        Open(fromTray);
    }

#if DEBUG
    /// <summary>debug preview (--render): draws the window into a PNG without showing it</summary>
    public void Render(string path, string scene)
    {
        _open = true;
        bool wasWide = _set.ListWide;
        _set.ListWide = scene.StartsWith("wide");
        ApplyMode();
        _search.Text = "";
        _marked.Clear();
        _sel = 0;
        _still = true;
        _root.Tall = 0;
        Paint();
        if (scene == "wide-text") { _sel = _picCount + 1; Mark(true); }
        if (scene == "row") { _sel = _picCount + 2; _marked.AddRange([_flat[_picCount + 1], _flat[_picCount + 3], _flat[0], _flat[_picCount + 2], _flat[Math.Min(_flat.Count - 1, _picCount + 5)]]); Mark(true); PaintBottom(); }
        if (scene == "search") { _search.Text = "exa"; }
        if (scene.StartsWith("settings")) ShowSettings(true, instant: true);
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        _root.Measure(new Size(Pw + 2 * M + CW, double.PositiveInfinity));
        _root.Arrange(new Rect(_root.DesiredSize));
        _root.UpdateLayout();
        if (scene == "settings-knobs")
        {
            static IEnumerable<DependencyObject> All(DependencyObject o) => Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(o)).Select(i => VisualTreeHelper.GetChild(o, i)).SelectMany(c => All(c).Prepend(c));
            var head = All(_setPage!).OfType<TextBlock>().First(t => t.Text.Equals(Loc("Buttons", "Knöpfe"), StringComparison.OrdinalIgnoreCase));
            var sv = All(_setPage!).OfType<ScrollViewer>().First();
            sv.ScrollToVerticalOffset(head.TranslatePoint(default, (UIElement)sv.Content).Y - 10);
            _root.UpdateLayout();
        }
        if (_railOn)
        {
            _railKey = "";
            DrawRail(false);
            _rail.BeginAnimation(OpacityProperty, null);
            _rail.Opacity = 1;
            _railKey = "";
            DrawRail(false);
            _root.UpdateLayout();
        }
        if (_marked.Count > 0) { StackItems(animate: false); _root.UpdateLayout(); }
        Follow(true);
        int pi = 0;
        foreach (var pv in _views.Values.OfType<PicView>()) pv.Settle(scene == "row" && pi++ == 1);
        _root.UpdateLayout();
        if (scene == "info" && _picCount > 0)
        {
            ToggleInfo(_flat[0]);
            _info.BeginAnimation(OpacityProperty, null);
            _info.Opacity = 1;
            _info.RenderTransform = null;
            _root.Measure(new Size(Pw + 2 * M + CW, double.PositiveInfinity));
            _root.Arrange(new Rect(_root.DesiredSize));
            _root.UpdateLayout();
        }
        double w = _root.DesiredSize.Width, h = _root.DesiredSize.Height;
        var bg = new System.Windows.Shapes.Rectangle { Width = w, Height = h, Fill = new LinearGradientBrush(C("#3E5A8C"), C("#C48C8C"), 45) };
        bg.Measure(new Size(w, h)); bg.Arrange(new Rect(0, 0, w, h));
        var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)(w * 1.5), (int)(h * 1.5), 144, 144, PixelFormats.Pbgra32);
        rtb.Render(bg);
        rtb.Render(_root);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
        using var f = System.IO.File.Create(path);
        enc.Save(f);
        _open = false;
        _set.ListWide = wasWide;
    }
#endif

#if DEBUG
    /// <summary>the buttons under a made-up mouse. The window itself is never shown (Show would let Place move it onto the
    /// main screen): its content hangs in a message-only window, which Windows cannot display. The clipboard is not touched</summary>
    internal void KnobTest(Shot.KnobProbe p)
    {
        _open = _opening = true;
        ApplyMode();
        _sel = _picCountForTest();
        Content = null;
        using var src = new HwndSource(new HwndSourceParameters("BlinkClip-Test") { ParentWindow = -3, WindowStyle = 0 }) { RootVisual = _root };
        _hwnd = src.Handle;
        _anim.Opacity = 1;
        _scale.ScaleX = _scale.ScaleY = 1;
        System.Windows.Documents.TextElement.SetForeground(_root, White);   // what the window hands down otherwise
        System.Windows.Documents.TextElement.SetFontFamily(_root, FontFamily);
        int paints = 0;
        _store.Changed += () => paints++;
        p.Root(_root, Pw + 2 * M + CW, 640);
        Color Back(Border b) => ((SolidColorBrush)b.Background).Color;
        Symbol Ico(Border b) => b.Child as Symbol ?? ((Panel)b.Child).Children.OfType<Symbol>().First();
        double Big(Border b) => ((ScaleTransform)Ico(b).RenderTransform).ScaleX;

        p.Is("Auftritt", _acts.Count >= 5);
        int nth = 0;
        foreach (var b in _acts) Knob.Of(b)!.Appear(nth++);
        p.Wait(150); p.Snap("menue-auftritt");
        p.Is("Auftritt endet vollständig", p.Until(() => _acts.All(b => b.Opacity == 1 && ((ScaleTransform)((TransformGroup)b.RenderTransform).Children[1]).ScaleX == 1), 2500));
        p.Snap("menue-ruhe");
        var bin = _acts.First(b => Ico(b).Shown == Icons.Trash);
        p.Over(bin);
        p.Is("Papierkorb: nur das Symbol wird rot und größer", p.Until(() => Math.Abs(Big(bin) - 1.25) < .001 && Shot.KnobProbe.Same(((SolidColorBrush)((System.Windows.Shapes.Path)((Canvas)Ico(bin).Child).Children[0]).Stroke).Color, C("#FF5A50"))) && Back(bin).A == 0);
        p.Wait(250); p.Snap("menue-papierkorb");
        p.Is($"Papierkorb bleibt rot (neu gezeichnet: {paints}, sichtbar: {bin.IsVisible}, dabei: {_acts.Contains(bin)})", bin.IsVisible && Math.Abs(Big(bin) - 1.25) < .001);
        p.Is("Schild Löschen", _tips.Showing && _tips.Text.StartsWith("Löschen"));
        p.Leave(bin);
        p.Over(_gear);
        p.Is("Zahnrad füllt sich nicht", p.Still(_gear, () => Back(_gear) == Surface.Color));
        p.Leave(_gear);
        var pb = _paste!.Value.B;
        p.Over(pb); p.Wait(300);
        p.Is("Einfügen bleibt blau", Back(pb) == Blue.Color);

        // Kopieren: a green check in place of the symbol
        var cp = _acts.First(b => Ico(b).Shown == Icons.Copy);
        Knob.Of(cp)!.Done(); p.Wait(300); p.Snap("menue-kopiert");
        p.Is("Kopieren wird zum Haken", Ico(cp).Shown == Icons.Check);

        // Einfügen: says so while the window goes, then everything is hidden
        Away(false, pb, "Eingefügt");
        p.Is("schon zu, aber noch zu sehen", !_open && _anim.Opacity == 1 && !_root.IsHitTestVisible);
        p.Is("Einfügen sagt Eingefügt, grün", p.Until(() => p.Word(pb) == "Eingefügt" && Shot.KnobProbe.Same(Back(pb), Parts.Green.Color), 450));
        p.Wait(150); p.Snap("menue-eingefuegt");
        p.Is("danach versteckt", p.Until(() => _anim.Opacity == 0 && !_open, 1500));
        p.Is("Durchklicken war an", ((long)Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) != 0);

        // the stack card
        Native.ClickThrough(_hwnd, false); _root.IsHitTestVisible = true;
        _open = true; _hideGen++;
        _anim.BeginAnimation(OpacityProperty, null); _anim.Opacity = 1;
        Mark(instant: true);
        _marked.AddRange(_flat.Take(3)); Mark(instant: true); PaintBottom();
        p.Wait(400);
        Away(false, _allBtn, "Eingefügt");
        p.Is("Alle einfügen sagt Eingefügt", p.Until(() => p.Word(_allBtn!) == "Eingefügt", 400));
        p.Wait(250); p.Snap("menue-alle-eingefuegt");
        // opened again in the meantime: the old goodbye must not close it
        _hideGen++; _open = true; _root.IsHitTestVisible = true; Native.ClickThrough(_hwnd, false);
        p.Wait(900);
        p.Is("wieder geöffnet bleibt offen", _open && _anim.Opacity == 1);
        p.Is("Durchklicken wieder aus", ((long)Native.GetWindowLongPtr(_hwnd, Native.GWL_EXSTYLE) & Native.WS_EX_TRANSPARENT) == 0);
        _marked.Clear();
        Away(false);
        p.Is("ohne Wort sofort weg", _anim.Opacity == 0);

        int _picCountForTest() { Paint(); int at = _picCount + 1; _sel = at; Mark(true); return at; }
    }
#endif

    /// <summary>from the tray: the window opens straight on its settings page</summary>
    public void OpenSettings()
    {
        if (!_open) Open(fromTray: true);
        ShowSettings(true, instant: true);
        UpdateLayout();
        Place();
    }

    private void Open(bool fromTray)
    {
        _before = Native.GetForegroundWindow();
        string cls = _before != 0 ? Native.ClassOf(_before) : "";
        if (_before == _hwnd || cls is "Shell_TrayWnd" or "NotifyIconOverflowWindow" or "Progman" or "WorkerW") _before = 0;
        _press = !fromTray && _before != 0;

        var caret = fromTray ? null : Caret.Find(_before);
        if (caret is { } c) _anchor = new Native.RECT(c.Left, c.Top, c.Right, c.Bottom);
        else { var p = Native.Cursor(); _anchor = new Native.RECT(p.X, p.Y, p.X + 1, p.Y + 18); }
        var mon = Native.MonitorAt(_anchor.Left, _anchor.Top);
        _s = Native.ScaleOf(mon);
        _work = Native.Monitor(mon).rcWork;

        _root.Tall = Math.Min(Tallest, (_work.Bottom - _work.Top) / _s);

        EndMore();
        ShowSettings(false, instant: true);
        EndView();
        ApplyMode();
        _unmorph?.Invoke();
        PaintVoid(false, 0);    // an empty list shows its eyes anew
        HideInfo();
        _search.Text = "";
        _sel = 0;
        _flat = []; // a fresh start: the newest entry is chosen, not the one chosen last time
        _marked.Clear();
        _lastMouse = Native.Cursor();
        PaintStackButton();
        Paint();

        _hideGen++;
        // it may still be there, saying „Eingefügt“
        _root.IsHitTestVisible = true;
        Native.ClickThrough(_hwnd, false);
        _tips.Hide();
        _open = true;
        _opening = true;
        _flip = false;
        _anim.Opacity = 0;
        Show();
        UpdateLayout();
        Follow(true);
        Place(first: true);
        Native.ForceForeground(_hwnd);
        Activate();
        _search.Focus();
        Keyboard.Focus(_search);
        Dispatcher.BeginInvoke(() => _opening = false, System.Windows.Threading.DispatcherPriority.Background);

        // springs out of the blur, growing from the caret
        Native.GetWindowRect(_hwnd, out var wr);
        double ox = ((_anchor.Left - wr.Left) / _s - M - (_cardLeft ? CW : 0)) / Pw;
        _anim.RenderTransformOrigin = new Point(Math.Clamp(ox, 0, 1), _flip ? 1 : 0);
        _anim.Effect = _blur;
        var ease = new Bezier(.3, 1.35, .5, 1);
        _scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.6, 1, S(.45)) { EasingFunction = ease });
        _scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.6, 1, S(.45)) { EasingFunction = ease });
        _anim.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.25)));
        var b = new DoubleAnimation(6, 0, S(.3));
        b.Completed += (_, _) => { if (_open) _anim.Effect = null; };
        _blur.BeginAnimation(BlurEffect.RadiusProperty, b);
        int nth = 2;
        foreach (var btn in new[] { _stackBtn, _gear }.Concat(_acts)) Knob.Of(btn)!.Appear(nth++);
    }

    /// <summary>below the caret, or above when there is no room; always fully on the screen. The panel is put there, not
    /// the window: that one is higher, and what is empty of it lets every click through</summary>
    private void Place(bool first = false)
    {
        if (_hwnd == 0) return;
        int h = (int)Math.Round(_root.ActualHeight * _s), ph = (int)Math.Round(_root.PanelHeight * _s), m = (int)Math.Round(M * _s);
        var (x, left) = Spot(_wide);
        if (left != _cardLeft) { _cardLeft = left; SetSide(); }
        int below = _anchor.Bottom + (int)Math.Round(8 * _s) - m;
        int above = _anchor.Top - (int)Math.Round(8 * _s) - ph + m;
        if (first) _flip = below + ph > _work.Bottom && above >= _work.Top;
        int py = Math.Clamp(_flip ? above : below, _work.Top, Math.Max(_work.Top, _work.Bottom - ph));
        // opened upwards there is also room downwards, for the settings page: it hangs from the upper edge
        int y = Math.Clamp(_flip ? py + Math.Max(ph, (int)Math.Round(SettingsTall * _s)) - h : py, _work.Top, Math.Max(_work.Top, _work.Bottom - h));
        _top = y;
        _root.Stand((_flip ? py + ph - y : py - y) / _s, _flip);
        Native.SetWindowPos(_hwnd, Native.HWND_TOPMOST, x, y, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
    }

    /// <summary>where the window begins in this look, and whether the Stapel card goes left of the panel (no room on the right)</summary>
    private (int X, bool Left) Spot(bool wide)
    {
        int pw = (int)Math.Round((PwOf(wide) + 2 * M) * _s), cw = (int)Math.Round(CW * _s);
        int px = Math.Clamp(_anchor.Left - (int)Math.Round((M + 18) * _s), _work.Left, Math.Max(_work.Left, _work.Right - pw));
        bool left = px + pw + cw > _work.Right && px - cw >= _work.Left;
        return (left ? px - cw : px, left);
    }

    /// <summary>closes; giveBack = the window the user typed in comes back to the front (Esc, Einfügen).
    /// said = the button that says what was done: the window stays half a second for it, without the focus and
    /// without catching clicks; opening it again in the meantime works as always</summary>
    private void Away(bool giveBack, Border? said = null, string? word = null)
    {
        if (!_open) return;
        _open = false;
        _keys.Recorder = null;
        if (_dragging) EndDrag();
        EndMore();
        if (giveBack && _before != 0) Native.ForceForeground(_before);
        _tips.Hide();
        int gen = ++_hideGen;
        if (said == null || !said.IsVisible) { Vanish(gen); return; }
        _root.IsHitTestVisible = false;
        Native.ClickThrough(_hwnd, true);
        Knob.Of(said)!.Done(word);
        _eyes.Glad();
        Later(Stay, () =>
        {
            if (_open || gen != _hideGen) return;
            foreach (var el in new UIElement[] { _anim, _stackCard }) el.BeginAnimation(OpacityProperty, new DoubleAnimation(0, S(.12)));
            Later(.13, () => { if (!_open && gen == _hideGen) Vanish(gen); });
        });
    }

    private static void Later(double sec, Action a)
    {
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(sec) };
        t.Tick += (_, _) => { t.Stop(); a(); };
        t.Start();
    }

    private void Vanish(int gen)
    {
        _anim.BeginAnimation(OpacityProperty, null);
        _anim.Opacity = 0;
        _cardGen++;
        _stackCard.BeginAnimation(OpacityProperty, null);
        _stackCard.Visibility = Visibility.Collapsed;
        _held = false;
        HideInfo();
        // hide only once the empty frame is really on the screen – a window hidden at once keeps its last picture,
        // and the next Win + V would flash the old window for a moment before it opens
        Later(.08, () => { if (!_open && gen == _hideGen) Hide(); });
    }

    // ---------------------------------------------------------------- list

    private static string DayOf(DateTime t)
    {
        var d = t.Date;
        if (d == DateTime.Today) return Loc("Today", "Heute");
        if (d == DateTime.Today.AddDays(-1)) return Loc("Yesterday", "Gestern");
        return Loc("Earlier", "Früher");
    }

    /// <summary>still: nothing moves, the list just stands there</summary>
    private void Paint(bool still = false)
    {
        string q = _query = _search.Text.Trim();
        var was = still ? null : Before();
        var shown = _store.Entries.Where(e => (q.Length == 0 || Matches(e, q.ToLowerInvariant())) && (_filter == null || e.Kind == _filter)).ToList();
        var pics = shown.Where(e => e.Kind == ClipKind.Image).ToList();
        var pinned = shown.Where(e => e.Kind != ClipKind.Image && e.Pinned).ToList();
        var rest = shown.Where(e => e.Kind != ClipKind.Image && !e.Pinned).ToList();
        var chosen = _sel < _flat.Count ? _flat[_sel] : null;
        _flat = [.. pics, .. pinned, .. rest];
        _picCount = pics.Count;
        _marked.RemoveAll(e => !_store.Entries.Contains(e));
        if (chosen != null && _flat.IndexOf(chosen) is >= 0 and var at) _sel = at;
        _sel = Math.Clamp(_sel, 0, Math.Max(0, _flat.Count - 1));

        HideInfo();
        _views.Clear();
        _pics.Children.Clear();
        for (int i = 0; i < pics.Count; i++)
        {
            var v = new PicView(this, pics[i], i, _wide);
            _views[pics[i]] = v;
            _pics.Children.Add(v);
        }
        _picScroll.Visibility = pics.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _picHead.Visibility = !_wide && pics.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

        _rows.Children.Clear();
        int idx = pics.Count;
        void Section(string title) => _rows.Children.Add(new TextBlock { Text = title.ToUpperInvariant(), FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = Gray, Margin = new Thickness(18, 10, 18, 4) });
        if (pinned.Count > 0)
        {
            Section(Loc("Pinned", "Angeheftet"));
            foreach (var e in pinned) AddRow(e, idx++);
        }
        string day = "";
        foreach (var e in rest)
        {
            string d = DayOf(e.Time);
            if (d != day) { day = d; Section(d); }
            AddRow(e, idx++);
        }
        if (_rows.Children.Count > 0) _rows.Children.Add(new Border { Height = 4 });
        EmptyLook(_flat.Count == 0);
        _scroll.Visibility = _rows.Children.Count > 0 || _flat.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        _moving = was != null;
        Mark(instant: true);
        PaintBottom();
        if (was != null) Play(was); else Settle();
        PaintVoid(_flat.Count == 0, was != null ? Dims : .25);
        _known = [.. _store.Entries];
    }

    private void AddRow(ClipEntry e, int index)
    {
        var v = new RowView(this, e, index, _wide);
        _views[e] = v;
        _rows.Children.Add(v);
    }

    private static bool Matches(ClipEntry e, string q) => e.Kind switch
    {
        ClipKind.Image => (e.Shot ? "screenshot bild image picture" : "bild image picture").Contains(q) || e.Found?.Contains(q, StringComparison.OrdinalIgnoreCase) == true || e.App.Contains(q, StringComparison.OrdinalIgnoreCase),
        _ when e.Secret => false,
        _ => e.Text.Contains(q, StringComparison.OrdinalIgnoreCase) || e.App.Contains(q, StringComparison.OrdinalIgnoreCase),
    };

    /// <summary>the chosen entry gets the grey and shows its buttons; marked ones their number</summary>
    private void Mark(bool instant = false)
    {
        bool marking = _marked.Count > 0 || _dragging;
        UpdateRail(instant);
        for (int i = 0; i < _flat.Count; i++)
            if (_views.TryGetValue(_flat[i], out var v)) v.Update(i == _sel, _marked.IndexOf(_flat[i]) + 1, marking);
        if (_wide) PaintPreview(); else _picBar.Visibility = Visibility.Collapsed;
        if (_sel < _flat.Count && _views.TryGetValue(_flat[_sel], out var cur) && !instant && !_dragging) ((FrameworkElement)cur).BringIntoView();
        if (!_moving) Follow(instant);
    }

    /// <summary>ⓘ on a picture: a small card right under it (over the list) with the picture, its size, where it is
    /// from and when – and only Kopieren and Einfügen</summary>
    private void ToggleInfo(ClipEntry e)
    {
        if (_infoFor == e) { HideInfo(); return; }
        _infoFor = e;
        if (e.Image is not { } img || !_views.TryGetValue(e, out var v) || v is not FrameworkElement tile) { HideInfo(); return; }

        static FrameworkElement Fact(string k, string val)
        {
            var g = new Grid { Margin = new Thickness(0, 1, 0, 1) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = k, FontSize = 11.5, Foreground = Gray });
            var t = new TextBlock { Text = val, FontSize = 11.5, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(10, 0, 0, 0) };
            Grid.SetColumn(t, 1);
            g.Children.Add(t);
            return g;
        }
        var facts = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        facts.Children.Add(Fact(Loc("Dimensions", "Maße"), $"{img.PixelWidth} × {img.PixelHeight}"));
        facts.Children.Add(Fact(Loc("Size", "Größe"), (img.PixelWidth * (double)img.PixelHeight / 1e6).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo(Loc("en-US", "de-DE"))) + Loc(" megapixels", " Megapixel")));
        facts.Children.Add(Fact(e.Shot ? Loc("Capture", "Aufnahme") : Loc("From", "Aus"), e.Shot ? "Screenshot" : e.App.Length > 0 ? e.App : Loc("Clipboard", "Zwischenablage")));
        var age = Ago(e.Time);
        facts.Children.Add(Fact(Loc("Time", "Zeit"), age == Loc("now", "jetzt") ? Loc("just now", "gerade eben") : Loc(age + " ago", "vor " + age)));
        var btns = new Grid { Margin = new Thickness(0, 8, 0, 0) };
        btns.ColumnDefinitions.Add(new ColumnDefinition());
        btns.ColumnDefinitions.Add(new ColumnDefinition());
        Border copy = null!, paste = null!;
        copy = Parts.Mini(Icons.Copy, Loc("Copy", "Kopieren"), () => CopyOne(e, copy));
        copy.Height = 30; copy.CornerRadius = new CornerRadius(15); copy.Margin = new Thickness(0, 0, 3, 0);
        paste = Parts.Pill(Icons.Enter, Loc("Paste", "Einfügen"), () => PasteOne(e, paste));
        paste.Margin = new Thickness(3, 0, 0, 0);
        Grid.SetColumn(paste, 1);
        btns.Children.Add(copy);
        btns.Children.Add(paste);
        facts.Children.Add(btns);

        var row = new Grid();
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.Children.Add(new Border
        {
            Width = 104, Height = 78, CornerRadius = new CornerRadius(10), Background = B("#0B0B0C"), Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new Image { Source = e.Thumb ?? img, Stretch = Stretch.Uniform, Margin = new Thickness(5) },
        });
        Grid.SetColumn(facts, 1);
        row.Children.Add(facts);

        var fill = B("#1C1C1E");
        var card = new Border { Background = fill, CornerRadius = new CornerRadius(16), BorderBrush = Hairline, BorderThickness = new Thickness(.5), Padding = new Thickness(10), Child = row, Margin = new Thickness(0, 6, 0, 0) };
        // a little pointer up to the picture
        double ax = tile.TranslatePoint(new Point(tile.ActualWidth / 2, 0), _left).X - _info.Margin.Left - 6;
        var arrow = new Border { Width = 12, Height = 12, Background = fill, BorderBrush = Hairline, BorderThickness = new Thickness(.5, .5, 0, 0), RenderTransform = new RotateTransform(45), RenderTransformOrigin = new Point(.5, .5), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(Math.Max(10, ax), 0, 0, 0) };
        var g2 = new Grid { Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 8, Direction = 270, Opacity = .45, Color = Colors.Black } };
        g2.Children.Add(card);
        g2.Children.Add(arrow);
        _info.Child = g2;
        _info.Visibility = Visibility.Visible;
        var sc = new ScaleTransform(.9, .9);
        _info.RenderTransform = sc;
        _info.RenderTransformOrigin = new Point(Math.Clamp((ax + 6) / Math.Max(1, _left.ActualWidth - 24), 0, 1), 0);
        var ease = new Bezier(.34, 1.4, .5, 1);
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.9, 1, S(.3)) { EasingFunction = ease });
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.9, 1, S(.3)) { EasingFunction = ease });
        _info.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.16)));
    }

    private void HideInfo()
    {
        _infoFor = null;
        _info.BeginAnimation(OpacityProperty, null);
        _info.Visibility = Visibility.Collapsed;
        _info.Child = null;
    }

    /// <summary>panel and Stapel card: the card right of the panel, or left of it near the right screen edge</summary>
    private void SetSide()
    {
        _anim.Margin = new Thickness(M + (_cardLeft ? CW : 0), M, M, M);
        _stackCard.Margin = _cardLeft ? new Thickness(M, M, 0, M) : new Thickness(M + Pw + 12, M, 0, M);
        _stackCard.RenderTransformOrigin = new Point(_cardLeft ? 1 : 0, 0);
    }

    // ================= the Leiste =================

    /// <summary>marking on: the Leiste shows over the symbol column of the rows (nothing moves); off: it goes</summary>
    private void UpdateRail(bool instant)
    {
        bool on = _marked.Count > 0 && _rows.Children.OfType<RowView>().Any();
        if (on != _railOn)
        {
            _railOn = on;
            _rail.BeginAnimation(OpacityProperty, instant ? null : new DoubleAnimation(on ? 1 : 0, S(on ? .25 : .15)));
            if (instant) _rail.Opacity = on ? 1 : 0;
            if (!on) { _railNums = new(); _railGreen = new(); _railKey = ""; return; }
        }
        if (on) Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () => DrawRail(!instant));
    }

    private static readonly SolidColorBrush GreenDark = B("#003D12");

    /// <summary>a dot for every row: blue ring when free, green with its number when marked; the line is blue, and
    /// green only between two marked rows right under each other – with a small arrow towards the higher number</summary>
    private void DrawRail(bool animate)
    {
        if (!_railOn) return;
        animate |= _railAnimNext;
        var rows = _rows.Children.OfType<RowView>().ToList();
        if (rows.Count == 0 || _rows.ActualHeight <= 0) return;
        var tops = rows.Select(r => VisualTreeHelper.GetOffset(r).Y).ToList();
        var ys = rows.Select((r, i) => tops[i] + r.ActualHeight / 2).ToList();
        var bots = rows.Select((r, i) => tops[i] + r.ActualHeight).ToList();
        var nums = new Dictionary<ClipEntry, int>();
        for (int k = 0; k < _marked.Count; k++) nums[_marked[k]] = k + 1;
        string key = string.Join(",", rows.Select((r, i) => (nums.TryGetValue(r.Entry, out int n) ? n : 0) + ":" + Math.Round(ys[i])));
        if (key == _railKey && !_railAnimNext) return;
        _railKey = key;
        _railAnimNext = false;
        _rail.Children.Clear();
        const double X = 31; // the middle of the rows' symbol column
        var spring = new Bezier(.34, 1.25, .5, 1);

        // the pieces of line between two rows: one piece, or two when a section title lies between them
        List<(double A, double B)> Pieces(int r) => bots[r] + 6 < tops[r + 1]
            ? [(ys[r], bots[r] - 2), (tops[r + 1] + 2, ys[r + 1])]
            : [(ys[r], ys[r + 1])];
        for (int r = 0; r + 1 < rows.Count; r++)
            foreach (var (a, b) in Pieces(r))
            {
                var bar = new Border { Width = 4, Height = Math.Max(0, b - a), CornerRadius = new CornerRadius(2), Background = Blue, Opacity = .55 };
                Canvas.SetLeft(bar, X - 2);
                Canvas.SetTop(bar, a);
                _rail.Children.Add(bar);
            }

        var green = new HashSet<(ClipEntry, ClipEntry)>();
        var newest = _marked.Count > 0 ? _marked[^1] : null;
        for (int r = 0; r + 1 < rows.Count; r++)
        {
            var a = rows[r].Entry;
            var b = rows[r + 1].Entry;
            if (!nums.TryGetValue(a, out int na) || !nums.TryGetValue(b, out int nb)) continue;
            green.Add((a, b));
            bool down = nb > na;
            var chev = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(down ? "M0.5,0 L3,2.6 L5.5,0" : "M0.5,2.6 L3,0 L5.5,2.6"), Stroke = GreenDark, StrokeThickness = 1.7,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var pieces = Pieces(r);
            for (int q = 0; q < pieces.Count; q++)
            {
                var (pa, pb) = pieces[q];
                var seg = new Border
                {
                    Width = 6, Height = Math.Max(0, pb - pa), CornerRadius = new CornerRadius(3), Background = Parts.Green, Child = q == pieces.Count - 1 ? chev : null,
                    Effect = new DropShadowEffect { Color = Parts.Green.Color, BlurRadius = 8, ShadowDepth = 0, Opacity = .7 },
                };
                Canvas.SetLeft(seg, X - 3);
                Canvas.SetTop(seg, pa);
                _rail.Children.Add(seg);
                if (animate && !_railGreen.Contains((a, b)))
                {
                    // grows out of the dot that was just marked
                    var sc = new ScaleTransform(1, 0);
                    seg.RenderTransform = sc;
                    seg.RenderTransformOrigin = new Point(.5, b == newest ? 1 : 0);
                    sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0, 1, S(.45)) { EasingFunction = spring, BeginTime = TimeSpan.FromSeconds(.12) });
                }
            }
        }

        for (int r = 0; r < rows.Count; r++)
        {
            var e = rows[r].Entry;
            Border node;
            if (nums.TryGetValue(e, out int n))
            {
                node = new Border
                {
                    Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = Parts.Green, BorderBrush = Brushes.Black, BorderThickness = new Thickness(2.5),
                    Child = new TextBlock { Text = n.ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
                    ToolTip = Loc("Take off the stack", "Aus dem Stapel nehmen"),
                };
                if (animate)
                {
                    if (!_railNums.TryGetValue(e, out int was)) Pop(node, .08);
                    else if (was != n) Hop(node, .04 * n);
                }
            }
            else node = new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Background = Brushes.Black, BorderBrush = Blue, BorderThickness = new Thickness(2.2), ToolTip = Loc("Add to stack", "Zum Stapel") };
            node.Cursor = Cursors.Hand;
            var entry = e;
            // a dot lies over the circle of its row, so it has to do the same: one press ticks, pulling on ticks the next ones
            node.MouseLeftButtonDown += (_, ev) => { ev.Handled = true; BeginDrag(_flat.IndexOf(entry)); };
            Canvas.SetLeft(node, X - node.Width / 2);
            Canvas.SetTop(node, ys[r] - node.Height / 2);
            _rail.Children.Add(node);
        }
        _railNums = nums;
        _railGreen = green;
    }

    /// <summary>pops in from nothing</summary>
    private static void Pop(FrameworkElement el, double delay)
    {
        var sc = new ScaleTransform(0, 0);
        el.RenderTransform = sc;
        el.RenderTransformOrigin = new Point(.5, .5);
        var a = new DoubleAnimation(0, 1, S(.4)) { EasingFunction = new Bezier(.3, 1.7, .5, 1), BeginTime = TimeSpan.FromSeconds(delay) };
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, a);
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, a);
    }

    /// <summary>a short hop: its number changed</summary>
    private static void Hop(FrameworkElement el, double delay)
    {
        var sc = el.RenderTransform as ScaleTransform ?? new ScaleTransform();
        el.RenderTransform = sc;
        el.RenderTransformOrigin = new Point(.5, .5);
        var k = new DoubleAnimationUsingKeyFrames { Duration = S(.4), BeginTime = TimeSpan.FromSeconds(delay) };
        k.KeyFrames.Add(new EasingDoubleKeyFrame(1.35, KeyTime.FromPercent(.4)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        k.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromPercent(1)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } });
        sc.BeginAnimation(ScaleTransform.ScaleXProperty, k);
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, k);
    }

    // ================= the Stapel card =================

    /// <summary>the marked entries in their own card beside the window: a timeline – the green line runs down to the
    /// last one, a free place waits under it; drag to sort (the others move out of the way), ✕ takes one out</summary>
    private void PaintStackCard()
    {
        if (_marked.Count == 0)
        {
            _stackShown = 0;
            _held = false;
            if (_stackCard.Visibility != Visibility.Visible) return;
            int gen = ++_cardGen;
            _cardGoes = true;
            var o = new DoubleAnimation(0, S(.14));
            o.Completed += (_, _) => { if (gen == _cardGen) _stackCard.Visibility = Visibility.Collapsed; };
            _stackCard.BeginAnimation(OpacityProperty, o);
            return;
        }
        if (_dragFrom >= 0) return;
        bool appear = _stackCard.Visibility != Visibility.Visible || _stackCard.Opacity < 1 || _cardGoes;     // in its first moment a leaving card is still fully there
        _cardGoes = false;
        if (appear) { _stackShown = 0; _drawn = null; _held = false; }
        _cardGen++;
        var page = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 2, 4, 0) };
        head.Children.Add(Icons.Make(Icons.Stack, 14, White));
        head.Children.Add(new TextBlock { Text = Loc("Stack ·", "Stapel ·"), FontSize = 12.5, FontWeight = FontWeights.SemiBold, Margin = new Thickness(7, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center });
        var count = new TextBlock { Text = _marked.Count.ToString(), FontSize = 12.5, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
        head.Children.Add(count);
        if (!appear && _marked.Count > _stackShown) Pop(count, 0);   // the number hops when one is added
        page.Children.Add(head);
        page.Children.Add(new TextBlock { Text = Loc("Order from top to bottom · drag to sort", "Reihenfolge von oben nach unten · ziehen zum Sortieren"), FontSize = 10.5, Foreground = Gray, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(4, 2, 4, 10) });

        _stackList = new Grid { Background = Brushes.Transparent };
        _stackList.MouseMove += (_, _) => { if (_dragFrom >= 0) DragStack(Where(_stackList).Y); };
        _stackList.MouseLeftButtonUp += (_, _) => DropStack();
        _stackList.LostMouseCapture += (_, _) => DropStack();
        StackItems(animate: true);
        double scrolled = appear ? 0 : _stackScroll?.VerticalOffset ?? 0;
        _stackScroll = new ScrollViewer { Content = _stackList, MaxHeight = Step * 9, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }.Smooth();
        _stackScroll.ScrollToVerticalOffset(scrolled);
        page.Children.Add(_stackScroll);

        var two = new Grid { Margin = new Thickness(0, 6, 0, 0) };
        two.ColumnDefinitions.Add(new ColumnDefinition());
        two.ColumnDefinitions.Add(new ColumnDefinition());
        var clear = Parts.Mini(null, Loc("Clear", "Aufheben"), UnmarkAll);
        Parts.Tip(clear, Loc("Clear the selection", "Markierung aufheben"), "Esc");
        clear.Height = 32; clear.CornerRadius = new CornerRadius(16); clear.Margin = new Thickness(0, 0, 3, 0);
        Border stack = null!;
        stack = Parts.Mini(Icons.Stack, Loc("As stack", "Als Stapel"), () => StackMarked(stack));
        Parts.Tip(stack, Loc("As copy stack", "Als Kopier-Stapel"), null, Loc("every Ctrl + V pastes the next one", "jedes Strg + V fügt den nächsten ein"));
        stack.Height = 32; stack.CornerRadius = new CornerRadius(16); stack.Margin = new Thickness(3, 0, 0, 0);
        Grid.SetColumn(stack, 1);
        two.Children.Add(clear);
        two.Children.Add(stack);
        page.Children.Add(two);
        var all = _allBtn = Parts.Pill(Icons.Enter, Loc("Paste all", "Alle einfügen"), PasteMarked, Loc("Paste in this order", "In dieser Reihenfolge einfügen"), "↵", green: true);
        all.Height = 34; all.CornerRadius = new CornerRadius(17); all.Margin = new Thickness(0, 6, 0, 0);
        page.Children.Add(all);
        _stackCard.Child = page;
        _stackCard.Visibility = Visibility.Visible;
        if (appear)
        {
            var sc = new ScaleTransform(.85, .85);
            _stackCard.RenderTransform = sc;
            var ease = new Bezier(.34, 1.4, .5, 1);
            sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(.85, 1, S(.34)) { EasingFunction = ease });
            sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(.85, 1, S(.34)) { EasingFunction = ease });
            _stackCard.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, S(.18)));
        }
    }

    private void StartStackDrag(int from, double y)
    {
        if (_stackList == null || from >= _stackRows.Count) return;
        _dragFrom = from;
        _dragTo = from;
        _dragY0 = y;
        _stackList.CaptureMouse();
        var row = _stackRows[from];
        Panel.SetZIndex(row, 5);
        var (_, item, lift, _) = ((Border, Border, ScaleTransform, TranslateTransform))row.Tag;
        item.Background = Chosen;
        item.BorderBrush = B("#8C30D158");
        row.Effect = new DropShadowEffect { BlurRadius = 22, ShadowDepth = 10, Direction = 270, Opacity = .55, Color = Colors.Black };
        var up = new DoubleAnimation(1.04, S(.2)) { EasingFunction = new Bezier(.34, 1.4, .5, 1) };
        lift.BeginAnimation(ScaleTransform.ScaleXProperty, up);
        lift.BeginAnimation(ScaleTransform.ScaleYProperty, up);
    }

    /// <summary>the dragged entry follows the mouse, the others spring out of its way, the numbers count along</summary>
    private void DragStack(double y)
    {
        int n = _stackRows.Count, from = _dragFrom;
        double dy = Math.Clamp(y - _dragY0, -from * Step - 10, (n - 1 - from) * Step + 10);
        var (_, _, _, move) = ((Border, Border, ScaleTransform, TranslateTransform))_stackRows[from].Tag;
        move.BeginAnimation(TranslateTransform.YProperty, null);
        move.Y = dy;
        int to = Math.Clamp((int)Math.Round(from + dy / Step), 0, n - 1);
        if (to == _dragTo) return;
        _dragTo = to;
        var order = Enumerable.Range(0, n).ToList();
        order.RemoveAt(from);
        order.Insert(to, from);
        for (int j = 0; j < n; j++)
        {
            var (dot, _, _, mv) = ((Border, Border, ScaleTransform, TranslateTransform))_stackRows[j].Tag;
            if (j != from)
            {
                double target = from < to && j > from && j <= to ? -Step : to < from && j >= to && j < from ? Step : 0;
                mv.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(target, S(.34)) { EasingFunction = new Bezier(.34, 1.3, .5, 1) });
            }
            var num = (TextBlock)dot.Child;
            string now = (order.IndexOf(j) + 1).ToString();
            if (num.Text != now) { num.Text = now; Hop(dot, 0); }
        }
    }

    /// <summary>the dragged entry springs into its place, then the new order counts (also on the Leiste)</summary>
    private void DropStack()
    {
        if (_dragFrom < 0) return;
        int from = _dragFrom, to = _dragTo;
        _dragFrom = -1;
        if (_stackList?.IsMouseCaptured == true) _stackList.ReleaseMouseCapture();
        if (from >= _stackRows.Count) return;
        var row = _stackRows[from];
        if (from >= _marked.Count) return;
        var m = _marked[from];
        var (_, item, lift, move) = ((Border, Border, ScaleTransform, TranslateTransform))row.Tag;
        var ease = new Bezier(.34, 1.35, .5, 1);
        var down = new DoubleAnimation(1, S(.3)) { EasingFunction = ease };
        lift.BeginAnimation(ScaleTransform.ScaleXProperty, down);
        lift.BeginAnimation(ScaleTransform.ScaleYProperty, down);
        var settle = new DoubleAnimation((to - from) * Step, S(.36)) { EasingFunction = ease };
        settle.Completed += (_, _) =>
        {
            // by the entry, not by its number: another one may have been taken out in the meantime
            if (to != from && _marked.Remove(m)) _marked.Insert(Math.Min(to, _marked.Count), m);
            StackItems(animate: false);
            _railAnimNext = true;
            Mark(instant: true);
            ReleaseStack();
        };
        move.BeginAnimation(TranslateTransform.YProperty, settle);
        item.Background = Surface;
        item.BorderBrush = Brushes.Transparent;
        row.Effect = null;
    }

    /// <summary>round buttons with name bubbles – Stapel, Anheften, (pictures: Text, Anschauen, Bearbeiten, Speichern),
    /// Kopieren, Löschen – and the blue Einfügen; spread: the buttons on the left, Einfügen on the right</summary>
    private FrameworkElement Actions(ClipEntry e, bool pin, bool spread = false, double size = 30)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        bool marked = _marked.Contains(e);
        var lens = new Lens();
        sp.Children.Add(Parts.Icon(Icons.StackPlus, () => ToggleMark(e), marked ? Loc("Take off the stack", "Vom Stapel nehmen") : Loc("Select for stack pasting", "Für Stapel-Einfügen markieren"), "Tab", on: marked, size: size, lens: lens));
        // in the wide look there is room for everything, in a row the rest waits behind „…“
        if (spread)
        {
            if (CanEdit(e)) sp.Children.Add(Parts.Icon(Icons.Pencil, () => StartEdit(e), Loc("Edit text", "Text ändern"), "F2", size: size, lens: lens));
            foreach (var d in Fitting(e)) sp.Children.Add(Parts.Icon(d.Icon, d.Run, d.Name, d.Key, size: size, lens: lens));
        }
        if (pin)
        {
            Border p = null!;
            bool said = false;
            // the list is sorted anew right after: first the check, then the entry moves
            p = Parts.Icon(Icons.Pin, () => { if (said) return; said = true; Knob.Of(p)!.Done(); Later(.4, () => _store.Pin(e)); }, e.Pinned ? Loc("Unpin", "Lösen") : Loc("Pin", "Anheften"), on: e.Pinned, onBg: Chosen, size: size, lens: lens);
            sp.Children.Add(p);
        }
        if (e.Kind == ClipKind.Image && e.Image is { } img)
        {
            Border? text = null;
            text = Parts.Icon(Icons.Scan, () => CopyPictureText(img, text!), Loc("Copy text (with the image)", "Text kopieren (mit dem Bild)"), size: size, lens: lens);
            sp.Children.Add(text);
            sp.Children.Add(Parts.Icon(Icons.Eye, () => ViewPicture(e, img), Loc("View large · select text", "Groß anschauen · Text markieren"), size: size, lens: lens));
            sp.Children.Add(Parts.Icon(Icons.Pencil, () => EditPicture(e, img), Loc("Edit", "Bearbeiten"), size: size, lens: lens));
            sp.Children.Add(Parts.Icon(Icons.Download, () => SavePicture(img), Loc("Save as file …", "Als Datei speichern …"), size: size, lens: lens));
        }
        Border copy = null!, paste = null!;
        copy = Parts.Icon(Icons.Copy, () => CopyOne(e, copy), Loc("Copy (to the clipboard only)", "Kopieren (nur in die Zwischenablage)"), size: size, lens: lens);
        sp.Children.Add(copy);
        sp.Children.Add(Parts.Icon(Icons.Trash, () => Delete([e]), Loc("Delete", "Löschen"), Loc("Del", "Entf"), danger: true, size: size, lens: lens));
        if (!spread)
        {
            Border more = null!;
            more = Parts.Icon(Icons.Dots, () => ShowMenu(e, default, more), Loc("More", "Mehr"), Loc("Right click", "Rechtsklick"), size: size, lens: lens);
            sp.Children.Add(more);
        }
        paste = Parts.Pill(Icons.Enter, Loc("Paste", "Einfügen"), () => PasteOne(e, paste), Loc("Paste", "Einfügen"), "↵");
        _acts.Clear();
        _acts.AddRange(sp.Children.OfType<Border>());
        _acts.Add(paste);
        _paste = (e, paste);
        if (!spread) { sp.Children.Add(paste); return sp; }
        var g = new Grid { VerticalAlignment = VerticalAlignment.Center };
        g.ColumnDefinitions.Add(new ColumnDefinition());
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(paste, 1);
        g.Children.Add(sp);
        g.Children.Add(paste);
        return g;
    }

    /// <summary>closes first: the new order of the entries must not redraw the button that says „Kopiert“</summary>
    private void CopyOne(ClipEntry e, Border? said)
    {
        Away(true, said, Loc("Copied", "Kopiert"));
        _store.Copy(e);
    }

    private void SavePicture(System.Windows.Media.Imaging.BitmapSource img)
    {
        var mon = Native.MonitorAt(_anchor.Left, _anchor.Top);
        Away(true);
        if (Shot.ShotFiles.Save(img, null) is { } path) Shot.TextToast.Saved(mon, path);
    }

    /// <summary>Bearbeiten: the picture opens in the editor (in the middle of the screen the window is on)</summary>
    private void EditPicture(ClipEntry e, System.Windows.Media.Imaging.BitmapSource img)
    {
        var mon = Native.MonitorAt(_anchor.Left, _anchor.Top);
        // it grows out of its tile
        Native.RECT? from = null;
        if (_views.TryGetValue(e, out var v) && v is PicView { IsVisible: true } tile)
        {
            var p = tile.Picture.PointToScreen(new Point(0, 0));
            from = new Native.RECT((int)p.X, (int)p.Y, (int)(p.X + tile.Picture.ActualWidth * _s), (int)(p.Y + tile.Picture.ActualHeight * _s));
        }
        Away(false);
        new Shot.ShotEditor(_store, e, img, mon, from).Show();
    }

    /// <summary>a filter chip (wide look): Alles, Text, Links, Bilder, Code</summary>
    private Border Chip(ClipKind? kind, string name)
    {
        var t = new TextBlock { Text = name, FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
        var b = new Border { Height = 28, Padding = new Thickness(11, 0, 11, 0), CornerRadius = new CornerRadius(14), Child = t, Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 5, 0), Tag = kind };
        void Paint1(bool hover)
        {
            bool on = _filter == kind;
            b.Background = on ? White : Surface;
            t.Foreground = on ? Brushes.Black : hover ? White : Gray2;
            t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }
        b.MouseEnter += (_, _) => Paint1(true);
        b.MouseLeave += (_, _) => Paint1(false);
        b.MouseLeftButtonDown += (_, ev) => ev.Handled = true;
        b.MouseLeftButtonUp += (_, ev) =>
        {
            ev.Handled = true;
            _filter = kind;
            _sel = 0;
            _flat = [];
            Paint();
            PaintChips();
            _search.Focus();
        };
        Paint1(false);
        return b;
    }

    private void PaintChips()
    {
        foreach (Border b in _chips.Children)
        {
            bool on = Equals(b.Tag, _filter);
            b.Background = on ? White : Surface;
            var t = (TextBlock)b.Child;
            t.Foreground = on ? Brushes.Black : Gray2;
            t.FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    /// <summary>Kompakt or Breit (setting „Ansicht“): the width, the preview column, the chips. room: the window is at least this wide (the old look is still to be seen)</summary>
    private void ApplyMode(double room = 0)
    {
        _wide = _set.ListWide;
        if (!_wide) _filter = null;
        Width = Math.Max(room, Pw + 2 * M + CW);
        _panel.Width = Pw;
        SetSide();
        _body.ColumnDefinitions[0].Width = _wide ? new GridLength(330) : new GridLength(1, GridUnitType.Star);
        _body.ColumnDefinitions[1].Width = _wide ? new GridLength(1, GridUnitType.Star) : new GridLength(0);
        _body.Height = _wide ? WideTall + (_void ? HintsTall : 0) : double.NaN;
        _body.Margin = new Thickness(0, _wide ? 10 : 4, 0, 0);
        _leftBox.BorderThickness = new Thickness(0, _wide ? .5 : 0, _wide ? .5 : 0, 0);
        _preview.Visibility = _wide ? Visibility.Visible : Visibility.Collapsed;
        _chips.Visibility = _wide ? Visibility.Visible : Visibility.Collapsed;
        _scroll.MaxHeight = _wide ? double.PositiveInfinity : 380;
        _picBar.Visibility = Visibility.Collapsed;
        PaintChips();
    }

    /// <summary>the wide look's right side: what it is, the entry big, and all its buttons under it</summary>
    private void PaintPreview()
    {
        _picBar.Visibility = Visibility.Collapsed;
        if (_sel >= _flat.Count)
        {
            _preview.Child = null;
            return;
        }
        var e = _flat[_sel];
        var root = new Grid { Margin = new Thickness(16, 14, 16, 14) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition());
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var meta = new StackPanel { Orientation = Orientation.Horizontal };
        var kindIcon = KindIcon(e, 22);
        kindIcon.Margin = new Thickness(0, 0, 8, 0);
        meta.Children.Add(kindIcon);
        string what = e.Kind == ClipKind.Image ? $"{(e.Shot ? "Screenshot" : Loc("Image", "Bild"))} · {e.Image?.PixelWidth} × {e.Image?.PixelHeight}" : e.App;
        meta.Children.Add(new TextBlock { Text = what.Length > 0 ? $"{what} · {Ago(e.Time)}" : Ago(e.Time), FontSize = 11.5, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center });
        root.Children.Add(meta);

        var big = new Border { CornerRadius = new CornerRadius(18), Background = B("#111113"), Margin = new Thickness(0, 10, 0, 10), ClipToBounds = true };
        if (e.Kind == ClipKind.Image && e.Image is { } img)
            big.Child = new Border
            {
                Margin = new Thickness(16), CornerRadius = new CornerRadius(10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true,
                Child = new Image { Source = img, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly },
            };
        else if (e.Kind == ClipKind.Color && RowView.TryColor(e.Text) is { } col)
            big.Child = new Border
            {
                Width = 160, Height = 160, CornerRadius = new CornerRadius(40), Background = new SolidColorBrush(col), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { Color = col, BlurRadius = 40, ShadowDepth = 10, Direction = 270, Opacity = .5 },
            };
        else
        {
            string full = e.Kind == ClipKind.File ? string.Join(Environment.NewLine, e.Files ?? []) : e.Text;
            var t = new TextBlock { Text = e.Secret ? "••••••••••" : full.Length > 20000 ? full[..20000] + " …" : full, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 21, Margin = new Thickness(18, 16, 18, 16) };
            if (e.Kind == ClipKind.Code && !e.Secret) { t.FontFamily = new FontFamily("Cascadia Mono, Consolas"); t.FontSize = 12.5; t.LineHeight = 19; t.Foreground = B("#D7B4FF"); }
            if (e.Kind == ClipKind.Link) t.Foreground = B("#64B5FF");
            big.Child = new ScrollViewer { Content = t, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false }.Smooth();
        }
        Grid.SetRow(big, 1);
        root.Children.Add(big);

        var bar = new Border { CornerRadius = new CornerRadius(22), Background = B("#111113"), Padding = new Thickness(6, 5, 5, 5), Child = Actions(e, pin: e.Kind != ClipKind.Image, spread: true) };
        Grid.SetRow(bar, 2);
        root.Children.Add(bar);
        _preview.Child = root;
    }

    /// <summary>the coloured kind symbol (a colour shows itself)</summary>
    private static FrameworkElement KindIcon(ClipEntry e, double size)
    {
        var (icon, color) = Icons.Kind(e.Kind);
        if (e.Kind == ClipKind.Color && RowView.TryColor(e.Text) is { } col)
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * .3), Background = new SolidColorBrush(col), BorderBrush = Hairline, BorderThickness = new Thickness(.5), VerticalAlignment = VerticalAlignment.Center };
        return new Border
        {
            Width = size, Height = size, CornerRadius = new CornerRadius(size * .3), Background = new SolidColorBrush(Color.FromArgb(0x26, color.R, color.G, color.B)),
            Child = Icons.Make(icon, size * .52, new SolidColorBrush(color)), VerticalAlignment = VerticalAlignment.Center,
        };
    }

    /// <summary>Text kopieren: reads the picture (Windows' own recognition) and puts text and picture on the clipboard</summary>
    private async void CopyPictureText(System.Windows.Media.Imaging.BitmapSource img, Border button)
    {
        button.Opacity = .5;
        var r = await Shot.ShotText.Read(img);
        button.Opacity = 1;
        if (r.Text.Length == 0)
        {
            Parts.Tip(button, Loc("No text found in the image", "Kein Text im Bild gefunden"));
            button.Background = Parts.Red;
            var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(.8) };
            button.Tag = "flash";
            back.Tick += (_, _) => { back.Stop(); button.Tag = null; button.Background = Brushes.Transparent; };
            back.Start();
            return;
        }
        Away(true, button);
        _store.AddText(r.Text, Loc("Text from image", "Text aus Bild"), img);
    }

    /// <summary>Anschauen: the picture grows out of its round preview into the big view</summary>
    private void ViewPicture(ClipEntry e, System.Windows.Media.Imaging.BitmapSource img)
    {
        var r = new Native.RECT(_anchor.Left, _anchor.Top, _anchor.Left + 2, _anchor.Top + 2);
        if (_views.TryGetValue(e, out var v) && v is FrameworkElement fe && fe.IsVisible)
        {
            var p = fe.PointToScreen(new Point(0, 0));
            r = new Native.RECT((int)p.X, (int)p.Y, (int)(p.X + fe.ActualWidth * _s), (int)(p.Y + fe.ActualHeight * _s));
        }
        var mon = Native.MonitorAt(r.Left, r.Top);
        Away(false);
        new Shot.ShotViewer(_store, e, img, r, mon).Show();
    }

    /// <summary>the key hints; with marked entries or after deleting the capsule or the pill over them</summary>
    private void PaintBottom()
    {
        PaintStackCard();
        _bottom.Child ??= Hints();
        PaintFloat();
    }

    private FrameworkElement Hints()
    {
        var hints = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 12), Height = BottomH };
        Border Hint(string label, string cap)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(Parts.Cap(cap));
            sp.Children.Add(new TextBlock { Text = label, FontSize = 10.5, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center });
            var b = new Border { Child = sp, Background = B("#111113"), CornerRadius = new CornerRadius(10), Padding = new Thickness(4, 3, 9, 3), Margin = new Thickness(3, 0, 3, 0) };
            hints.Children.Add(b);
            return b;
        }
        Hint(Loc("paste", "einfügen"), "↵");
        Hint(Loc("select", "auswählen"), "tab");
        var all = Hint(Loc("all", "alle"), Loc("ctrl A", "strg A"));
        all.Cursor = Cursors.Hand;
        all.MouseEnter += (_, _) => all.Background = Surface2;
        all.MouseLeave += (_, _) => all.Background = B("#111113");
        all.MouseLeftButtonUp += (_, ev) => { ev.Handled = true; MarkAll(); _search.Focus(); };
        Parts.Tip(all, Loc("Select all", "Alle auswählen"), Loc("Ctrl A", "Strg A"), Loc("Hold Ctrl to see numbers: Ctrl + 1 to 9 pastes right away", "Strg halten zeigt Zahlen: Strg + 1 bis 9 fügt sofort ein"));
        Hint(Loc("close", "zu"), "esc");
        return hints;
    }

    private const double BottomH = 24;

    private void ToggleMark(ClipEntry e)
    {
        if (!_marked.Remove(e)) _marked.Add(e);
        _held = false;
        Mark();
        PaintBottom();
    }

    private void Hover(int index)
    {
        if (_edit != null) return;
        // only a real move chooses (the window may open under a resting mouse)
        var p = Native.Cursor();
        if (p.X == _lastMouse.X && p.Y == _lastMouse.Y) return;
        _lastMouse = p;
        if (index != _sel) { _sel = index; Mark(); }
    }

    private void Click(ClipEntry e, int index)
    {
        if (_edit != null) return;
        _sel = index;
        // once something is marked, a click adds to the stack; Strg + Klick always marks
        if (_marked.Count > 0 || Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) ToggleMark(e);
        else PasteOne(e);
        _search.Focus();
    }

    private void Key(object sender, KeyEventArgs e)
    {
        if (_onSettings)
        {
            if (e.Key == System.Windows.Input.Key.Escape) { e.Handled = true; ShowSettings(false); }
            return;
        }
        if (_edit != null) { EditKey(e); return; }
        var k = e.Key == System.Windows.Input.Key.System ? e.SystemKey : e.Key;
        if (MoreKey(k, Keyboard.Modifiers, e.IsRepeat)) { e.Handled = true; return; }
        bool plain = Keyboard.Modifiers == ModifierKeys.Shift;
        switch (k)
        {
            case System.Windows.Input.Key.Escape:
                e.Handled = true;
                if (_infoFor != null) HideInfo();
                else if (_marked.Count > 0) UnmarkAll();
                else if (_search.Text.Length > 0) _search.Text = "";
                else Away(true);
                break;
            case System.Windows.Input.Key.Enter:
                e.Handled = true;
                if (_marked.Count > 0) PasteMarked(plain);
                else if (_sel < _flat.Count) PasteOne(_flat[_sel], plain: plain);
                break;
            case System.Windows.Input.Key.Down:
                e.Handled = true;
                if (_sel < _picCount && _picCount < _flat.Count) _sel = _picCount; // out of the row of pictures
                else if (_sel < _flat.Count - 1) _sel++;
                Mark();
                break;
            case System.Windows.Input.Key.Up:
                e.Handled = true;
                if (_sel >= _picCount && _sel > 0) _sel = _sel == _picCount ? Math.Max(0, Math.Min(_lastPic, _picCount - 1)) : _sel - 1;
                Mark();
                break;
            case System.Windows.Input.Key.Right when _sel < _picCount:
                e.Handled = true;
                if (_sel < _picCount - 1) { _sel++; Mark(); }
                break;
            case System.Windows.Input.Key.Left when _sel < _picCount:
                e.Handled = true;
                if (_sel > 0) { _sel--; Mark(); }
                break;
            case System.Windows.Input.Key.Tab:
                e.Handled = true;
                if (_sel < _flat.Count)
                {
                    var cur = _flat[_sel];
                    ToggleMark(cur);
                    if (_marked.Contains(cur) && _sel < _flat.Count - 1) { _sel++; Mark(); }
                }
                break;
            // in the search field Entf deletes letters, as long as there are some behind the cursor
            case System.Windows.Input.Key.Delete when _search.SelectionLength == 0 && _search.CaretIndex == _search.Text.Length:
                e.Handled = true;
                if (_marked.Count > 0) Delete(_marked.ToList());
                else if (_sel < _flat.Count) Delete([_flat[_sel]]);
                break;
        }
        if (_sel < _picCount) _lastPic = _sel;
    }

    private int _lastPic;

    /// <summary>„Eingefügt“ – or „Kopiert“ when there was no window to paste into (opened from the tray)</summary>
    private string PastedWord => _press ? Loc("Pasted", "Eingefügt") : Loc("Copied", "Kopiert");

    private async void PasteOne(ClipEntry entry, Border? said = null, bool plain = false)
    {
        if (!_open) return;
        Away(false, said ?? (_paste is { } p && p.For == entry ? p.B : null), PastedWord);
        await _store.Paste(entry, _before, _press, plain);
    }

    private void PasteMarked() => PasteMarked(false);

    private async void PasteMarked(bool plain)
    {
        if (!_open || _marked.Count == 0) return;
        var list = _marked.ToList();
        Away(false, _allBtn, PastedWord);
        await _store.PasteStack(list, _before, _press, plain);
    }

    /// <summary>Als Stapel: the marked entries, in their numbered order, become the copy stack – each Strg + V pastes the next</summary>
    private void StackMarked() => StackMarked(null);

    private void StackMarked(Border? said)
    {
        if (_marked.Count == 0) return;
        var list = _marked.ToList();
        _marked.Clear();
        Away(true, said, Loc("Ready", "Liegt bereit"));
        _copyStack.Add(list);
    }

    // ---------------------------------------------------------------- ticking at the side, by dragging

    private bool _dragging, _dragAdd;
    private readonly List<int> _dragPath = [];
    private readonly Dictionary<ClipEntry, int> _dragUnmarked = [];
    private readonly HashSet<ClipEntry> _dragAdded = [];
    private readonly System.Windows.Threading.DispatcherTimer _dragTimer = new() { Interval = TimeSpan.FromMilliseconds(30) };

    /// <summary>pressed on the circle at the side: ticks it (or unticks a ticked one), then follows the mouse
    /// up or down, numbering in the order it passes – going back the same way takes the ticks off again</summary>
    private void BeginDrag(int index)
    {
        if (index < 0 || index >= _flat.Count) return;
        _dragging = true;
        _held = false;
        _dragPath.Clear();
        _dragUnmarked.Clear();
        _dragAdded.Clear();
        _dragAdd = !_marked.Contains(_flat[index]);
        Apply(index);
        Mouse.Capture(_root);
        _dragTimer.Start();
        Mark(instant: true);
        PaintBottom();
    }

    private void Apply(int i)
    {
        _dragPath.Add(i);
        var e = _flat[i];
        if (_dragAdd) { if (!_marked.Contains(e)) { _marked.Add(e); _dragAdded.Add(e); } }
        else if (_marked.IndexOf(e) is >= 0 and var at) { _marked.RemoveAt(at); _dragUnmarked[e] = at; }
    }

    private void Undo()
    {
        var e = _flat[_dragPath[^1]];
        _dragPath.RemoveAt(_dragPath.Count - 1);
        if (_dragAdded.Remove(e)) _marked.Remove(e);
        else if (_dragUnmarked.Remove(e, out var at)) _marked.Insert(Math.Min(at, _marked.Count), e);
    }

    /// <summary>where the mouse is, seen from this element</summary>
    private Point Where(UIElement el) => _played is { } p ? _root.TranslatePoint(p, el) : Mouse.GetPosition(el);

    private Point? _played = null;      // only in tests: a made-up mouse

    private void DragStep(Point p, bool timer = false)
    {
        // near the top or bottom edge of the list it scrolls on by itself, faster the further out
        var sp = _root.TranslatePoint(p, _scroll);
        bool beside = sp.X >= -40 && sp.X <= _scroll.ActualWidth + 40;
        if (timer && beside && _scroll.ScrollableHeight > 0)
        {
            double speed = sp.Y < 18 ? -Math.Min(18, 18 - sp.Y) : sp.Y > _scroll.ActualHeight - 18 ? Math.Min(18, sp.Y - _scroll.ActualHeight + 18) : 0;
            if (speed != 0) { _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset + speed * .7); _scroll.UpdateLayout(); }
        }
        int at = IndexAt(p);
        if (at < 0 || _dragPath.Count == 0 || at == _dragPath[^1]) return;
        int last = _dragPath[^1];
        bool sameZone = (at < _picCount) == (last < _picCount);
        var steps = sameZone ? Enumerable.Range(1, Math.Abs(at - last)).Select(k => last + k * Math.Sign(at - last)) : [at];
        foreach (int i in steps)
        {
            if (_dragPath.Count >= 2 && _dragPath[^2] == i) Undo(); // back the way it came
            else if (!_dragPath.Contains(i)) Apply(i);
        }
        Mark(instant: true);
        PaintBottom();
    }

    /// <summary>the entry under the mouse: rows by their height only (the mouse may wander off sideways), pictures by their box</summary>
    private int IndexAt(Point p)
    {
        var top = _scroll.TranslatePoint(new Point(0, 0), _root);
        bool inList = _scroll.IsVisible && p.Y >= top.Y && p.Y <= top.Y + _scroll.ActualHeight;
        for (int i = 0; i < _flat.Count; i++)
        {
            if (!_views.TryGetValue(_flat[i], out var v) || v is not FrameworkElement { IsVisible: true } fe) continue;
            var tl = fe.TranslatePoint(new Point(0, 0), _root);
            bool inY = p.Y >= tl.Y - 1 && p.Y < tl.Y + fe.ActualHeight + 2;
            if (i < _picCount) { if (inY && p.X >= tl.X - 6 && p.X < tl.X + fe.ActualWidth + 6) return i; }
            else if (inList && inY) return i;
        }
        return -1;
    }

    private void EndDrag()
    {
        if (!_dragging) return;
        _dragging = false;
        _dragTimer.Stop();
        if (Mouse.Captured == _root) _root.ReleaseMouseCapture();
        _dragPath.Clear();
        _dragUnmarked.Clear();
        _dragAdded.Clear();
        Mark(instant: true);
        PaintBottom();
        if (_open) _search.Focus();
    }

    // ---------------------------------------------------------------- settings page (4A)

    private FrameworkElement BuildSettings()
    {
        // head: the title beside the eyes (_face), which stay where they are and turn into the way back
        var head = new Grid { Margin = new Thickness(14, 14, 14, 0), Height = 32 };
        head.Children.Add(new TextBlock { Text = Loc("Settings", "Einstellungen"), FontSize = 14, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(32 + 8, 0, 0, 0) });

        var body = new StackPanel { Margin = new Thickness(14, 0, 14, 14), MaxWidth = 520 };

        // Updates: at the top when there is one
        void UpdateGroup()
        {
            body.Children.Add(Parts.Group("Updates"));
            body.Children.Add(UpdateCard());
        }
        bool news = _updates.Waiting;
        if (news) UpdateGroup();

        // Allgemein
        body.Children.Add(Parts.Group(Loc("General", "Allgemein")));
        var auto = Parts.Row(Loc("Start with Windows", "Mit Windows starten"), null, Parts.Switch(Autostart.On, on => { try { Autostart.On = on; } catch (Exception ex) { Log.Line("autostart: " + ex.Message); } }), out _);
        bool winV = _set.ListKey == new Settings().ListKey;
        var take = Parts.Row(Loc($"Take over {_set.ListKey}", $"{_set.ListKey} übernehmen"), winV ? Loc("off = Windows' own clipboard", "aus = Windows' eigene Zwischenablage") : Loc("off = the shortcut does nothing", "aus = das Tastenkürzel ruht"),
            Parts.Switch(_set.TakeListKey, on => { _set.TakeListKey = on; _set.Save(); }), out _);
        var clear = Parts.Row(Loc("Clear history", "Verlauf leeren"), Loc("Pinned entries stay", "Angeheftetes bleibt"), null, out var clearText);
        clearText.Foreground = Parts.Red;
        clear.Cursor = Cursors.Hand;
        clear.Background = Brushes.Transparent;
        DateTime armed = DateTime.MinValue;
        clear.MouseLeftButtonUp += (_, _) =>
        {
            if (DateTime.Now - armed > TimeSpan.FromSeconds(4)) { armed = DateTime.Now; clearText.Text = Loc("Really clear? Click again", "Wirklich leeren? Nochmal klicken"); clearText.FontWeight = FontWeights.SemiBold; return; }
            _store.Clear();
            armed = DateTime.MinValue;
            clearText.Text = Loc("History cleared", "Verlauf geleert");
            clearText.FontWeight = FontWeights.Normal;
            clearText.Foreground = Gray;
        };
        var quit = Parts.Row(Loc("Quit BlinkClip", "BlinkClip beenden"), null, null, out var quitText);
        quit.Cursor = Cursors.Hand;
        quit.Background = Brushes.Transparent;
        quit.MouseLeftButtonUp += (_, _) => Application.Current.Shutdown();
        // not translated: whoever ended up in the wrong language has to find it
        var language = Parts.Row("Language · Sprache", null, Parts.Segments(["English", "Deutsch"], Lang.German ? 1 : 0, i => { _set.Language = i == 1 ? Lang.De : Lang.En; _set.Save(); }), out _);
        body.Children.Add(Parts.Card(language, auto, take, clear, quit));

        if (!news) UpdateGroup();

        // Verlauf
        body.Children.Add(Parts.Group(Loc("History", "Verlauf")));
        body.Children.Add(Parts.Card(
            Parts.Row(Loc("Keep pinned entries", "Angeheftetes behalten"), Loc("even after quitting, encrypted on this PC", "auch nach dem Beenden, verschlüsselt auf diesem PC"), Parts.Switch(_set.KeepPins, on => { _set.KeepPins = on; _set.Save(); }), out _),
            Parts.Row(Loc("Entries to keep", "Einträge behalten"), Loc("Pinned entries don't count", "Angeheftetes zählt nicht mit"), Parts.Stepper(_set.KeepEntries, 10, 200, 10, v => { _set.KeepEntries = v; _set.Save(); }), out _),
            Parts.Row(Loc("Of these, images", "Davon Bilder"), Loc("Images live in memory only", "Bilder liegen nur im Arbeitsspeicher"), Parts.Stepper(_set.KeepImages, 5, 100, 5, v => { _set.KeepImages = v; _set.Save(); }), out _),
            Parts.Row(Loc("Find text in images", "Text in Bildern finden"), Loc("search also knows the words in images", "die Suche kennt auch Wörter auf Bildern"), Parts.Switch(_set.PictureSearch, on => { _set.PictureSearch = on; _set.Save(); }), out _),
            Parts.Row(Loc("Paste with formatting", "Formatierung mit einfügen"), Loc("Shift + ↵ always pastes just the text", "Umschalt + ↵ fügt immer nur den Text ein"), Parts.Switch(_set.KeepFormat, on => { _set.KeepFormat = on; _set.Save(); }), out _),
            Parts.Row(Loc("Delete passwords after 1 minute", "Passwörter nach 1 Minute löschen"), Loc("recognized passwords and keys", "erkannte Passwörter und Schlüssel"), Parts.Switch(_set.SecretsExpire, on => { _set.SecretsExpire = on; _set.Save(); }), out _),
            Parts.Row(Loc("View", "Ansicht"), Loc("Wide: the entry large on the right · Ctrl + B switches", "Breit: rechts groß der Eintrag · Strg + B wechselt"), Parts.Segments([Loc("Compact", "Kompakt"), Loc("Wide", "Breit")], _set.ListWide ? 1 : 0, i => { _set.ListWide = i == 1; _set.Save(); }), out _),
            Parts.Row(Loc("Ring around the stack count", "Ring um die Stapel-Zahl"), Loc("the island shows how much is left as a ring", "die Insel zeigt als Ring, wie viel noch übrig ist"), Parts.Switch(_set.StackRing, on => { _set.StackRing = on; _set.Save(); }), out _)));

        // Screenshot
        body.Children.Add(Parts.Group("Screenshot"));
        body.Children.Add(Parts.Card(
            Parts.Row(Loc("Starts with", "Startet mit"), null, Parts.Segments([Loc("Area", "Bereich"), Loc("Window", "Fenster"), Loc("Full", "Ganz")], _set.ShotMode, i => { _set.ShotMode = i; _set.Save(); }), out _),
            Parts.Row(Loc("Preview in the corner", "Vorschau in der Ecke"), Loc("bottom right, to view or save", "unten rechts zum Anschauen oder Speichern"), Parts.Switch(_set.ShotIsland, on => { _set.ShotIsland = on; _set.Save(); }), out _),
            Parts.Row(Loc("Shape on border and fill", "Form auf Rand und Füllung"), Loc("in the editor, the rectangle shows squares instead of dots", "im Editor zeigt das Rechteck Quadrate statt Punkte"), Parts.Switch(_set.ShapeIcons, on => { _set.ShapeIcons = on; _set.Save(); }), out _)));

        // Knöpfe: the lens, its strength and whether the neighbours join in
        body.Children.Add(Parts.Group(Loc("Buttons", "Knöpfe")));
        var power = Parts.Row(Loc("Strength", "Stärke"), null, Parts.Slider(_set.LensPercent, 110, 170, 5, " %", v => { _set.LensPercent = v; Lens.From(_set); }, _set.Save), out _);
        var near = Parts.Row(Loc("Neighbors grow too", "Nachbarn wachsen mit"), Loc("the icons next to it, a little", "die Symbole daneben ein wenig"), Parts.Switch(_set.LensNear, on => { _set.LensNear = on; _set.Save(); }), out _);
        void LensRows()
        {
            foreach (var r in new[] { power, near }) { r.Opacity = _set.Lens ? 1 : .4; r.IsHitTestVisible = _set.Lens; }
        }
        LensRows();
        body.Children.Add(Parts.Card(
            Parts.Row(Loc("Magnify icons", "Lupe für Symbole"), Loc("the icon under the mouse gets bigger", "das Symbol unter der Maus wird größer"), Parts.Switch(_set.Lens, on => { _set.Lens = on; _set.Save(); LensRows(); }), out _), power, near));

        // Tastenkürzel
        body.Children.Add(Parts.Group(Loc("Shortcuts", "Tastenkürzel")));
        var note = new TextBlock { FontSize = 11, Foreground = Gray, Margin = new Thickness(4, 8, 4, 0), TextWrapping = TextWrapping.Wrap, Text = Loc("Click a shortcut, then press the new keys. Esc cancels.", "Klick auf ein Kürzel, dann die neuen Tasten drücken. Esc bricht ab.") };
        body.Children.Add(Parts.Card(
            KeyRow(Loc("Open list", "Liste öffnen"), () => _set.ListKey, c => _set.ListKey = c, note),
            KeyRow("Screenshot", () => _set.ShotKey, c => _set.ShotKey = c, note),
            KeyRow(Loc("Repeat screenshot", "Screenshot wiederholen"), () => _set.AgainKey, c => _set.AgainKey = c, note),
            KeyRow(Loc("Text from screen", "Text vom Bildschirm"), () => _set.TextKey, c => _set.TextKey = c, note),
            KeyRow(Loc("Copy stack on/off", "Kopier-Stapel an/aus"), () => _set.StackKey, c => _set.StackKey = c, note)));
        body.Children.Add(note);

        body.Children.Add(new TextBlock
        {
            FontSize = 11, Foreground = Gray, Margin = new Thickness(4, 14, 4, 0), TextWrapping = TextWrapping.Wrap,
            Text = Loc("Copied things and screenshots live in memory only and are gone after quitting. The only things saved on this PC are these settings, a screenshot if you click “Save”, and pinned entries if you switch that on above (without images and passwords).", "Kopiertes und Screenshots liegen nur im Arbeitsspeicher und sind nach dem Beenden weg. Auf dem PC gespeichert werden nur diese Einstellungen, ein Screenshot nur, wenn du auf „Speichern“ klickst, und Angeheftetes nur, wenn du es oben einschaltest (ohne Bilder und Passwörter)."),
        });

        var scroll = new ScrollViewer
        {
            Content = body, MaxHeight = 470, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false,
        }.Smooth();
        return SettingsPage(head, body, scroll);
    }

    private Grid KeyRow(string title, Func<Combo> get, Action<Combo> set, TextBlock note)
    {
        var caps = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var host = new Border { Child = caps, Background = Brushes.Transparent, Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center, ToolTip = Loc("Click and press new keys", "Klicken und neue Tasten drücken") };
        Parts.Keys(caps, get().Parts(), false);
        void Arm()
        {
            Parts.Keys(caps, [], true);
            _keys.Recorder = combo => Dispatcher.BeginInvoke(() =>
            {
                if (!_open || !_onSettings) return;
                if (combo is not { } c) { Parts.Keys(caps, get().Parts(), false); note.Foreground = Gray; note.Text = Loc("Cancelled.", "Abgebrochen."); return; }
                if (!c.Usable) { note.Foreground = Parts.Red; note.Text = Loc($"{c} won't work: please use Ctrl, Alt or Win (or an F key).", $"{c} geht nicht: bitte mit Strg, Alt oder Win (oder eine F-Taste)."); Arm(); return; }
                var mine = new[] { _set.ListKey, _set.ShotKey, _set.StackKey, _set.TextKey, _set.AgainKey };
                if (c != get() && mine.Contains(c)) { note.Foreground = Parts.Red; note.Text = Loc($"{c} is already taken.", $"{c} ist schon vergeben."); Arm(); return; }
                set(c);
                _set.Save();
                Parts.Keys(caps, c.Parts(), false);
                note.Foreground = Gray;
                note.Text = Loc($"Saved: {c}.", $"Gespeichert: {c}.");
                PaintStackButton();
            });
        }
        host.MouseLeftButtonUp += (_, e) => { e.Handled = true; Arm(); };
        return Parts.Row(title, null, host, out _);
    }

    // ---------------------------------------------------------------- one entry

    private interface IView
    {
        void Update(bool sel, int markNo, bool marking);
        /// <summary>Strg is held: the number that pastes it (0: none); wait: they come one after the other</summary>
        void Quick(int n, double wait);
    }

    /// <summary>the circle to tick an entry for the stack: empty ring, or the blue number once ticked</summary>
    private static Border Ring(double size, bool onPicture) => new()
    {
        Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), BorderThickness = new Thickness(1.6),
        BorderBrush = onPicture ? White : B("#8E8E93"), Background = onPicture ? B("#99000000") : Brushes.Transparent,
        Visibility = Visibility.Collapsed, IsHitTestVisible = false,
    };

    /// <summary>a picture as a rounded tile: the age on it, on hover Anschauen, Bearbeiten and Kopieren on it;
    /// chosen = blue ring; the circle to tick it top left (where its number goes)</summary>
    private sealed class PicView : Grid, IView
    {
        private readonly ClipWindow _w;
        private readonly ClipEntry _e;
        private readonly Border _frame;
        private readonly StackPanel? _hov;
        private readonly Border? _age;
        private readonly ScaleTransform _scale = new(1, 1);
        private Border? _num;
        private readonly Border _ring = Ring(20, onPicture: true), _tick;
        private bool? _wasSel;
        private int _wasMark = -1;
        private bool _hover, _marking, _sel;
        public ClipEntry Entry => _e;
        public FrameworkElement Picture { get; }

        public PicView(ClipWindow w, ClipEntry e, int index, bool wide)
        {
            _w = w;
            _e = e;
            double tw = wide ? 64 : 94, th = wide ? 44 : 72, r = wide ? 10 : 14;
            Margin = new Thickness(0, 0, 8, 0);
            Cursor = Cursors.Hand;
            Background = Brushes.Transparent;
            var img = new Border { Width = tw, Height = th, CornerRadius = new CornerRadius(r), Background = e.Thumb != null ? new ImageBrush(e.Thumb) { Stretch = Stretch.UniformToFill } : Surface2 };
            var inner = new Grid();
            inner.Children.Add(Picture = img);
            if (!wide)
            {
                inner.Children.Add(_age = new Border
                {
                    Background = B("#8C000000"), CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 1, 6, 2), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(6, 0, 0, 5), IsHitTestVisible = false, Child = new TextBlock { Text = Ago(e.Time), FontSize = 9.5, Foreground = White },
                });
                // on hover: Infos, Anschauen, Bearbeiten along the bottom of the picture (the age makes room) –
                // the top left stays free for the circle that ticks it for the Stapel
                _hov = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 5, 5), Opacity = 0 };
                var lens = new Lens();
                _hov.Children.Add(OnPic(Icons.Info, Loc("Info", "Infos"), () => _w.ToggleInfo(_e), lens));
                if (e.Image is { } pic)
                {
                    _hov.Children.Add(OnPic(Icons.Eye, Loc("View large", "Groß anschauen"), () => _w.ViewPicture(_e, pic), lens));
                    _hov.Children.Add(OnPic(Icons.Pencil, Loc("Edit", "Bearbeiten"), () => _w.EditPicture(_e, pic), lens));
                }
                inner.Children.Add(_hov);
            }
            _frame = new Border { CornerRadius = new CornerRadius(r + 4), BorderThickness = new Thickness(2), BorderBrush = Brushes.Transparent, Padding = new Thickness(2), Child = inner, RenderTransform = _scale, RenderTransformOrigin = new Point(.5, .5) };
            Children.Add(_frame);
            _ring.HorizontalAlignment = HorizontalAlignment.Center;
            _ring.VerticalAlignment = VerticalAlignment.Center;
            _tick = new Border
            {
                Width = 26, Height = 26, Background = Brushes.Transparent, Child = _ring, Cursor = Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(2, 2, 0, 0),
                ToolTip = Parts.Bubble(Loc("Check for the stack – hold and drag to check several", "Für den Stapel anhaken – gedrückt ziehen hakt mehrere an")),
            };
            _tick.MouseLeftButtonDown += (_, ev) => { ev.Handled = true; _w.BeginDrag(index); };
            Children.Add(_tick);
            MouseEnter += (_, _) => { _hover = true; ShowRing(); Grow(); };
            MouseLeave += (_, _) => { _hover = false; ShowRing(); Grow(); };
            ToolTip = Parts.Bubble(e.Line);
            ToolTipService.SetInitialShowDelay(this, 600);
            ToolTipOpening += (_, ev) => ev.Handled |= _w._tips.Showing;   // the name of a button on it comes first
            MouseMove += (_, _) => _w.Hover(index);
            MouseLeftButtonUp += (_, ev) => { ev.Handled = true; _w.Click(_e, index); };
            MouseRightButtonUp += (_, ev) => { ev.Handled = true; _w.ShowMenu(_e, ev.GetPosition(_w._over)); };
            _w.Pullable(this, _e);
        }

        private QuickKey? _quick;
        public void Quick(int n, double wait) => (_quick ??= new QuickKey(this, B("#E62C2C2E"))).Show(n, wait);

        private static Border OnPic(string icon, string name, Action click, Lens lens)
        {
            var ink = new SolidColorBrush(Colors.White);
            var ico = new Symbol(icon, 13, ink);
            var b = new Border { Width = 24, Height = 24, CornerRadius = new CornerRadius(12), Background = B("#99000000"), Child = ico, Margin = new Thickness(3, 0, 0, 0), Cursor = Cursors.Hand };
            _ = new Knob(b, ico, null, ink, null, Colors.White, click, lens);
            Parts.Tip(b, name);
            return b;
        }

        private void Grow()
        {
            var a = new DoubleAnimation(_hover || _sel ? 1.04 : 1, S(.3)) { EasingFunction = new Bezier(.3, 1.4, .5, 1) };
            _scale.BeginAnimation(ScaleTransform.ScaleXProperty, a);
            _scale.BeginAnimation(ScaleTransform.ScaleYProperty, a);
            _hov?.BeginAnimation(OpacityProperty, new DoubleAnimation(_hover || _sel ? 1 : 0, S(.18)));
            _age?.BeginAnimation(OpacityProperty, new DoubleAnimation(_hover || _sel ? 0 : 1, S(.18)));
        }

#if DEBUG
        /// <summary>headless renders: the hover state without its animation</summary>
        public void Settle(bool hover)
        {
            _hover = hover;
            ShowRing();
            if (_hov != null) { _hov.BeginAnimation(OpacityProperty, null); _hov.Opacity = hover || _sel ? 1 : 0; }
            if (_age != null) { _age.BeginAnimation(OpacityProperty, null); _age.Opacity = hover || _sel ? 0 : 1; }
        }
#endif

        private void ShowRing() => _ring.Visibility = _wasMark <= 0 && (_hover || _marking) ? Visibility.Visible : Visibility.Collapsed;

        public void Update(bool sel, int markNo, bool marking)
        {
            _marking = marking;
            if (_wasSel != sel)
            {
                _sel = sel;
                _frame.BorderBrush = sel ? Blue : Brushes.Transparent;
                Grow();
                _wasSel = sel;
            }
            if (_wasMark != markNo)
            {
                if (_num != null) Children.Remove(_num);
                _num = null;
                if (markNo > 0)
                {
                    _num = Parts.Number(markNo);
                    _num.HorizontalAlignment = HorizontalAlignment.Left;
                    _num.VerticalAlignment = VerticalAlignment.Top;
                    _num.Margin = new Thickness(5, 5, 0, 0);
                    Children.Add(_num);
                }
                _wasMark = markNo;
            }
            ShowRing();
        }
    }

    /// <summary>one row: kind symbol, the text and under it app · age; chosen = grey with its buttons.
    /// Wide: one line (text, app · age on the right), no buttons – they stand under the preview</summary>
    private sealed class RowView : Border, IView
    {
        private readonly ClipWindow _w;
        private readonly ClipEntry _e;
        private readonly Grid _g;
        private readonly TextBlock _meta;
        private FrameworkElement? _acts;
        private readonly FrameworkElement _icon;
        private readonly Grid _handle = new() { Width = 46, Background = Brushes.Transparent, Cursor = Cursors.Hand };
        private readonly Border _ring = Ring(22, onPicture: false);
        private bool? _wasSel;
        private int _wasMark = -1;
        private bool _hover, _marking;
        private static readonly SolidColorBrush MarkedBg = B("#1A30D158");
        public ClipEntry Entry => _e;

        private readonly bool _wide;

        public RowView(ClipWindow w, ClipEntry e, int index, bool wide)
        {
            _w = w;
            _e = e;
            _wide = wide;
            MinHeight = wide ? 44 : 50;
            CornerRadius = new CornerRadius(14);
            Margin = new Thickness(8, 0, 8, 2);
            Padding = new Thickness(0, 0, 8, 0);
            Background = Brushes.Transparent;
            Cursor = Cursors.Hand;

            var ic = KindIcon(e, 28);
            ic.HorizontalAlignment = HorizontalAlignment.Center;
            _icon = ic;
            RenderTransformOrigin = new Point(.5, .5);

            // the side: the kind symbol, an empty circle to tick it (hover / while ticking), or its number;
            // press and drag up or down ticks every row it passes, numbered in that order
            _ring.HorizontalAlignment = HorizontalAlignment.Center;
            _ring.VerticalAlignment = VerticalAlignment.Center;
            _handle.Children.Add(ic);
            _handle.Children.Add(_ring);
            _handle.ToolTip = Loc("Check for the stack – hold and drag up or down to check several in order", "Für den Stapel anhaken – gedrückt hoch oder runter ziehen hakt mehrere der Reihe nach an");
            _handle.MouseEnter += (_, _) => { _hover = true; ShowSide(); };
            _handle.MouseLeave += (_, _) => { _hover = false; ShowSide(); };
            _handle.MouseLeftButtonDown += (_, ev) => { ev.Handled = true; _w.BeginDrag(index); };

            var text = new TextBlock { Text = e.Line, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 13 };
            if (e.Kind == ClipKind.Code && !e.Secret) { text.FontFamily = new FontFamily("Cascadia Mono, Consolas"); text.FontSize = 12; text.Foreground = B("#D7B4FF"); }
            if (e.Kind == ClipKind.Link) text.Foreground = B("#64B5FF");
            _meta = new TextBlock { FontSize = 11, Foreground = Gray, VerticalAlignment = VerticalAlignment.Center, Text = e.App.Length > 0 ? $"{e.App} · {Ago(e.Time)}" : Ago(e.Time) };
            if (!e.Secret && w._query.Length > 0) { Found(text, w._query); Found(_meta, w._query); }
            if (!wide) ToolTip = e.Secret ? null : e.Kind == ClipKind.Image ? null : (e.Text.Length > 600 ? e.Text[..600] + " …" : e.Text);

            _g = new Grid();
            _g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _g.ColumnDefinitions.Add(new ColumnDefinition());
            _g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _g.Children.Add(_handle);
            if (wide)
            {
                Grid.SetColumn(text, 1);
                Grid.SetColumn(_meta, 3);
                _g.Children.Add(text);
                _g.Children.Add(_meta);
            }
            else
            {
                // two lines: the text, under it app and age
                _meta.Margin = new Thickness(0, 1, 8, 0);
                _meta.TextTrimming = TextTrimming.CharacterEllipsis;
                var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 6, 0, 6) };
                lines.Children.Add(text);
                lines.Children.Add(_meta);
                Grid.SetColumn(lines, 1);
                _g.Children.Add(lines);
            }
            Child = _g;

            ToolTipOpening += (_, ev) => ev.Handled |= _w._tips.Showing;
            MouseMove += (_, _) => _w.Hover(index);
            MouseLeftButtonUp += (_, ev) => { ev.Handled = true; _w.Click(_e, index); };
            MouseRightButtonUp += (_, ev) => { ev.Handled = true; _w.ShowMenu(_e, ev.GetPosition(_w._over)); };
            _w.Pullable(this, _e);
            // the open field (or what is typed into it) grows: it stays in sight
            SizeChanged += (_, _) => { if (_field != null) BringIntoView(); };
        }

        private QuickKey? _quick;
        public void Quick(int n, double wait)
        {
            if (_quick == null)
            {
                // left of the buttons of the chosen row; in the wide look in place of the app and the age
                _quick = new QuickKey(_g, Surface2);
                _quick.Key.HorizontalAlignment = HorizontalAlignment.Right;
                _quick.Key.Margin = new Thickness(0, 0, _wide ? 0 : 6, 0);
                Grid.SetColumn(_quick.Key, _wide ? 3 : 2);
            }
            if (_wide) Glide.Run(_meta, OpacityProperty, _meta.Opacity, n > 0 ? 0 : 1, .14, Glide.Soft, wait);
            _quick.Show(n, wait);
        }

        private FrameworkElement? _field;

        /// <summary>the row turns into this (a field to type in) and takes its height; null: a row again</summary>
        public void Become(FrameworkElement? field, bool instant = false)
        {
            double from = ActualHeight;
            _field = field;
            Child = field ?? (FrameworkElement)_g;
            Padding = new Thickness(0, 0, field != null ? 0 : 8, 0);
            Cursor = field != null ? Cursors.Arrow : Cursors.Hand;
            ToolTipService.SetIsEnabled(this, field == null);
            BeginAnimation(HeightProperty, null);
            Height = double.NaN;
            if (instant || from <= 0) return;
            Measure(new Size(ActualWidth + Margin.Left + Margin.Right, double.PositiveInfinity));
            double to = DesiredSize.Height - Margin.Top - Margin.Bottom;
            ClipToBounds = true;
            Glide.Run(this, HeightProperty, from, to, .32, Glide.Calm, 0, () => { if (_field == field) { Height = double.NaN; ClipToBounds = false; } });
            Glide.Run(Child, OpacityProperty, 0, 1, .16, Glide.Soft);
        }

        private void ShowSide()
        {
            bool ring = _hover && !_marking;
            _ring.Visibility = ring ? Visibility.Visible : Visibility.Collapsed;
            // while marking, the Leiste's dot stands where the symbol is
            _icon.Visibility = ring || (_marking && _w._railOn) ? Visibility.Hidden : Visibility.Visible;
        }

        public void Update(bool sel, int markNo, bool marking)
        {
            _marking = marking;
            if (_wasSel != sel || _wasMark != markNo)
            {
                Background = Rest(sel, markNo);
                if (_acts != null) _g.Children.Remove(_acts);
                _acts = null;
                if (sel && !_wide)
                {
                    _acts = _w.Actions(_e, pin: true);
                    Grid.SetColumn(_acts, 3);
                    _g.Children.Add(_acts);
                }
            }
            _wasSel = sel;
            _wasMark = markNo;
            ShowSide();
        }

        /// <summary>the grey of the chosen row is not its own: it glides from row to row (_pill)</summary>
        private static SolidColorBrush Rest(bool sel, int markNo) => !sel && markNo > 0 ? MarkedBg : Brushes.Transparent;

        /// <summary>lies above the others while it travels, then its lighter grey goes</summary>
        public void Lift(double travel)
        {
            Panel.SetZIndex(this, 5);
            var c = new SolidColorBrush(Surface2.Color);
            Background = c;
            var k = new ColorAnimationUsingKeyFrames { Duration = S(travel + .25) };
            k.KeyFrames.Add(new DiscreteColorKeyFrame(Surface2.Color, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(travel))));
            k.KeyFrames.Add(new LinearColorKeyFrame(Color.FromArgb(0, Surface2.Color.R, Surface2.Color.G, Surface2.Color.B), KeyTime.FromTimeSpan(TimeSpan.FromSeconds(travel + .25))));
            k.Completed += (_, _) => { if (Background == c) Background = Rest(_wasSel == true, _wasMark); Panel.SetZIndex(this, 0); };
            c.BeginAnimation(SolidColorBrush.ColorProperty, k);
        }

        /// <summary>what slides in from above: only the content, the row itself is its window</summary>
        public FrameworkElement Content => _g;

        public static Color? TryColor(string s) => CssColor.Parse(s);
    }

    private static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalSeconds < 60) return Loc("now", "jetzt");
        if (d.TotalMinutes < 60) return Loc($"{(int)d.TotalMinutes} min", $"{(int)d.TotalMinutes} Min.");
        if (d.TotalHours < 24) return Loc($"{(int)d.TotalHours} h", $"{(int)d.TotalHours} Std.");
        return Loc($"{(int)d.TotalDays} d", $"{(int)d.TotalDays} T.");
    }
}
