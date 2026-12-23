using System.Reflection;
using System.Windows;
using System.Windows.Threading;
using Velopack;
using Velopack.Sources;

namespace BlinkClip;

internal enum UpdateState { Idle, Checking, Current, Found, Loading, Restarting, Failed }

/// <summary>where new versions come from; the tests bring their own</summary>
internal interface IUpdateFeed
{
    /// <summary>only what the installer put there can replace itself</summary>
    bool Installed { get; }
    /// <summary>the number of a newer version, or null</summary>
    Task<string?> Find();
    Task Load(Action<int> percent);
    /// <summary>puts the loaded version in place as soon as BlinkClip has quit, and starts it</summary>
    void Swap();
}

/// <summary>
/// Looks for a new version: once a day by itself (can be switched off) and whenever asked. Nothing is loaded or
/// installed without a click. The settings page and the island (UpdateIsland) show what is going on.
/// </summary>
internal sealed class Updates
{
    /// <summary>„Restarting“ can be read for so long before BlinkClip quits</summary>
    private const double Goodbye = 1.3;
    private readonly Settings _set;
    private readonly IUpdateFeed _feed;
    private readonly DispatcherTimer _daily = new() { Interval = TimeSpan.FromHours(1) };
    private DateTime _last = DateTime.MinValue;

    public UpdateState State { get; private set; }
    public string? Version { get; private set; }
    public int Percent { get; private set; }
    public bool Possible => _feed.Installed;
    public bool Waiting => State is UpdateState.Found or UpdateState.Loading or UpdateState.Restarting || State == UpdateState.Failed && Version != null;

    public event Action? Changed;
    /// <summary>found without being asked, for the first time</summary>
    public event Action? News;
    /// <summary>everything is ready, now BlinkClip has to quit</summary>
    public event Action? Quit;

    public Updates(Settings set, IUpdateFeed feed)
    {
        _set = set;
        _feed = feed;
        _daily.Tick += (_, _) => Daily();
    }

    public static string Mine { get; } = Assembly.GetExecutingAssembly().GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "?";

    /// <summary>a little after the start, then once a day</summary>
    public void Watch()
    {
        if (!Possible) return;
        _daily.Start();
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(20) };
        t.Tick += (_, _) => { t.Stop(); Daily(); };
        t.Start();
    }

    private void Daily()
    {
        if (_set.AutoUpdate && DateTime.Now - _last > TimeSpan.FromHours(23.5) && !Waiting && State != UpdateState.Checking) _ = Check(asked: false);
    }

    public async Task Check(bool asked)
    {
        if (!Possible || State is UpdateState.Checking or UpdateState.Loading or UpdateState.Restarting) return;
        var was = State;
        _last = DateTime.Now;
        To(UpdateState.Checking);
        try
        {
            var find = _feed.Find();
            // an answer that is there at once looks as if nobody had looked
            if (asked) await Task.Delay(900);
            Version = await find.WaitAsync(TimeSpan.FromSeconds(25));
            To(Version != null ? UpdateState.Found : UpdateState.Current);
        }
        catch (Exception e)
        {
            Log.Line("update: " + e.Message);
            Version = null;
            To(asked ? UpdateState.Failed : UpdateState.Idle);      // nobody asked: no complaints when offline
            return;
        }
        if (asked || Version == null || Version == _set.UpdateSeen) return;
        _set.UpdateSeen = Version;      // the island comes once for each version, the dot on the gear stays
        _set.Save();
        News?.Invoke();
    }

    public async Task Install()
    {
        if (Version == null || State is not (UpdateState.Found or UpdateState.Failed)) return;
        Percent = 0;
        To(UpdateState.Loading);
        try
        {
            var ui = Dispatcher.CurrentDispatcher;
            var told = System.Diagnostics.Stopwatch.StartNew();
            await _feed.Load(p => ui.BeginInvoke(() =>
            {
                if (State != UpdateState.Loading || p <= Percent) return;
                Percent = Math.Min(p, 100);
                // each step starts the moves of ring and island anew: not more often than they need to get somewhere
                if (told.ElapsedMilliseconds < 120) return;
                told.Restart();
                Changed?.Invoke();
            }));
            Percent = 100;
            To(UpdateState.Restarting);
            await Task.Delay(TimeSpan.FromSeconds(Goodbye));
            _feed.Swap();
            Quit?.Invoke();
        }
        catch (Exception e)
        {
            Log.Line("update: " + e.Message);
            To(UpdateState.Failed);
        }
    }

    private void To(UpdateState s)
    {
        State = s;
        Changed?.Invoke();
    }
}

/// <summary>the releases on GitHub, through Velopack: scripts/release.ps1 writes the files that belong into a release</summary>
internal sealed class ReleaseFeed : IUpdateFeed
{
    public const string Home = "https://github.com/Snipez5768/BlinkClip";
    private readonly UpdateManager? _man;
    private readonly string[] _args;
    private UpdateInfo? _info;

    public ReleaseFeed(IUpdateSource? source = null, params string[] restartArgs)
    {
        _args = restartArgs;
        try { _man = new UpdateManager(source ?? new GithubSource(Home, null, prerelease: false)); }
        catch (Exception e) { Log.Line("update: " + e.Message); }
    }

    public bool Installed => _man?.IsInstalled == true;

    public async Task<string?> Find()
    {
        _info = await Task.Run(() => _man!.CheckForUpdatesAsync());
        return _info?.TargetFullRelease.Version.ToString();
    }

    public Task Load(Action<int> percent) => Task.Run(() => _man!.DownloadUpdatesAsync(_info!, percent));

    public void Swap() => _man!.WaitExitThenApplyUpdates(_info!.TargetFullRelease, silent: true, restart: true, _args);
}

#if DEBUG
/// <summary>only for testing: no network, no files</summary>
internal sealed class MadeUpFeed(string? newer = "1.2.0") : IUpdateFeed
{
    public string? Newer = newer;
    public bool Broken, Swapped, Installs = true;
    public int StepMs = 25;
    public bool Installed => Installs;
    public Task<string?> Find() => Broken ? Task.FromException<string?>(new Exception("made up: offline")) : Task.FromResult(Newer);
    public async Task Load(Action<int> percent)
    {
        for (int i = 0; i <= 100; i += 5) { if (Broken && i > 40) throw new Exception("made up: broke off"); percent(i); await Task.Delay(StepMs); }
    }
    public void Swap() => Swapped = true;
}
#endif
