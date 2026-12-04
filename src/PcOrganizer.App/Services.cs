using Microsoft.UI.Dispatching;
using PcOrganizer.Core.Journal;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Rules;
using PcOrganizer.Core.Settings;
using PcOrganizer.Core.Startup;

namespace PcOrganizer.App;

/// <summary>Services partagés par toutes les pages.</summary>
public static class Services
{
    public static SettingsStore SettingsStore { get; } = new();
    public static RuleStore RuleStore { get; } = new();
    public static AppSettings Settings { get; private set; } = new();
    public static List<SortRule> Rules { get; private set; } = new();
    public static ActionJournal Journal { get; private set; } = null!;
    public static PlanExecutor Executor { get; private set; } = null!;
    public static StartupManager Startup { get; } = new();
    public static FolderWatcher Watcher { get; } = new();

    private static DispatcherQueue? _dispatcher;
    private static readonly HashSet<string> _arrived = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Nombre de fichiers arrivés depuis la dernière analyse (badge du menu).</summary>
    public static event EventHandler<int>? PendingChanged;

    public static void Initialize()
    {
        Settings = SettingsStore.Load();
        Rules = RuleStore.Load();
        Journal = new ActionJournal();
        Executor = new PlanExecutor(Journal, startup: Startup);
        Watcher.FileArrived += OnFileArrived;
        ApplyWatcher();
    }

    public static void AttachDispatcher(DispatcherQueue dispatcher) => _dispatcher = dispatcher;

    public static void SaveSettings() => SettingsStore.Save(Settings);

    public static void SaveRules() => RuleStore.Save(Rules);

    public static RuleEngine CreateEngine() => new(Rules);

    public static void ApplyWatcher()
    {
        if (Settings.WatchEnabled) Watcher.Start(Settings.WatchedFolders);
        else Watcher.Stop();
    }

    public static int PendingCount
    {
        get { lock (_arrived) return _arrived.Count; }
    }

    public static void ClearPending()
    {
        lock (_arrived) _arrived.Clear();
        RaisePending();
    }

    private static void OnFileArrived(object? sender, string path)
    {
        // On ne signale que les fichiers qu'une règle sait ranger.
        if (CreateEngine().Match(path) is null) return;
        lock (_arrived) _arrived.Add(path);
        RaisePending();
    }

    private static void RaisePending()
    {
        int count = PendingCount;
        if (_dispatcher is null) PendingChanged?.Invoke(null, count);
        else _dispatcher.TryEnqueue(() => PendingChanged?.Invoke(null, count));
    }

    public static void RunOnUi(Action action)
    {
        if (_dispatcher is null || _dispatcher.HasThreadAccess) action();
        else _dispatcher.TryEnqueue(() => action());
    }

    public static string Summary(ExecutionReport r, string verb)
    {
        string text = $"{r.Succeeded} {verb}";
        if (r.Failed > 0) text += $", {r.Failed} en échec";
        return text + ".";
    }
}
