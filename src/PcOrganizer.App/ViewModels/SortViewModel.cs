using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Rules;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed partial class RuleItem : ObservableObject
{
    public SortRule Rule { get; }

    public RuleItem(SortRule rule)
    {
        Rule = rule;
        _enabled = rule.Enabled;
    }

    public string Name => Rule.Name;
    // Sans le point : Windows ne coupe jamais une ligne juste avant un « . »
    public string Extensions => string.Join("  ·  ", Rule.Extensions.Select(e => e.TrimStart('.').ToUpperInvariant()));
    public string Target => Rule.Target;

    [ObservableProperty] private bool _enabled;

    partial void OnEnabledChanged(bool value)
    {
        Rule.Enabled = value;
        Services.SaveRules();
    }
}

public sealed partial class PlanItem : ObservableObject
{
    public PlannedAction Action { get; }

    public PlanItem(PlannedAction action) => Action = action;

    [ObservableProperty] private bool? _selected = true;

    public string FileName => Path.GetFileName(Action.Source);
    public string To => Action.Destination is null ? "" : Path.GetDirectoryName(Action.Destination) ?? "";
    public string SizeText => Format.Bytes(Action.Size);
    public string Detail => Action.Detail ?? "";
    public bool IsRenamed => Action.Detail?.StartsWith("Renommé", StringComparison.Ordinal) == true;
}

public sealed partial class SortViewModel : ObservableObject
{
    public ObservableCollection<RuleItem> Rules { get; } = new();
    public ObservableCollection<PlanItem> Plan { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _planSummary = "Clique sur « Analyser » pour voir ce qui peut être rangé.";
    [ObservableProperty] private string _validateText = "Valider";
    [ObservableProperty] private bool _canValidate;
    [ObservableProperty] private bool _watchEnabled = Services.Settings.WatchEnabled;

    public string WatchedFolders => string.Join(" · ", Services.Settings.WatchedFolders.Select(f => Path.GetFileName(f.TrimEnd('\\')) is { Length: > 0 } n ? n : f));

    public string WatchedFoldersText => "Dossiers surveillés : " + WatchedFolders;

    partial void OnWatchEnabledChanged(bool value)
    {
        Services.Settings.WatchEnabled = value;
        Services.SaveSettings();
        Services.ApplyWatcher();
    }

    public void LoadRules()
    {
        Rules.Clear();
        foreach (var r in Services.Rules) Rules.Add(new RuleItem(r));
    }

    public async Task AnalyzeAsync()
    {
        IsBusy = true;
        try
        {
            var engine = Services.CreateEngine();
            var folders = Services.Settings.WatchedFolders.ToList();
            var plan = await Task.Run(() => engine.BuildPlan(RuleEngine.TopLevelFiles(folders)));

            foreach (var p in Plan) p.PropertyChanged -= OnPlanItemChanged;
            Plan.Clear();
            foreach (var a in plan.OrderBy(a => a.Detail).ThenBy(a => a.Source))
            {
                var item = new PlanItem(a);
                item.PropertyChanged += OnPlanItemChanged;
                Plan.Add(item);
            }
            Services.ClearPending();
            Refresh();
        }
        finally { IsBusy = false; }
    }

    public void SelectAll(bool value)
    {
        foreach (var p in Plan) p.Selected = value;
    }

    public List<PlannedAction> SelectedActions() => Plan.Where(p => p.Selected == true).Select(p => p.Action).ToList();

    public void RemoveDone(IEnumerable<PlannedAction> done)
    {
        var set = done.ToHashSet();
        foreach (var item in Plan.Where(p => set.Contains(p.Action)).ToList())
        {
            item.PropertyChanged -= OnPlanItemChanged;
            Plan.Remove(item);
        }
        Refresh();
    }

    private void OnPlanItemChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        int selected = Plan.Count(p => p.Selected == true);
        long size = Plan.Where(p => p.Selected == true).Sum(p => p.Action.Size);
        PlanSummary = Plan.Count == 0
            ? "Rien à ranger : tout est déjà à sa place."
            : $"{Format.Count(Plan.Count, "fichier", "fichiers")} à ranger · {Format.Count(selected, "sélectionné", "sélectionnés")} ({Format.Bytes(size)})";
        ValidateText = selected == 0 ? "Valider" : $"Valider {Format.Count(selected, "déplacement", "déplacements")}";
        CanValidate = selected > 0;
    }
}
