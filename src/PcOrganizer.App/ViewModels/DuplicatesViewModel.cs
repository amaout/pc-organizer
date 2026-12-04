using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Scan;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed partial class DupFileItem : ObservableObject
{
    private readonly DupGroupItem _group;
    public FileEntry Entry { get; }

    public DupFileItem(DupGroupItem group, FileEntry entry, bool keep)
    {
        _group = group;
        Entry = entry;
        _keep = keep;
    }

    [ObservableProperty] private bool? _keep;

    public string Folder => Path.GetDirectoryName(Entry.Path) ?? "";
    public string FileName => Path.GetFileName(Entry.Path);
    public string DateText => "Créé le " + Entry.Created.ToString("dd/MM/yyyy");

    partial void OnKeepChanged(bool? value) => _group.OnKeepChanged(this);
}

public sealed class DupGroupItem
{
    private readonly Action _changed;
    private bool _fixing;
    public DuplicateGroup Group { get; }
    public ObservableCollection<DupFileItem> Files { get; } = new();

    public DupGroupItem(DuplicateGroup group, Action changed)
    {
        Group = group;
        _changed = changed;
        for (int i = 0; i < group.Files.Count; i++)
            Files.Add(new DupFileItem(this, group.Files[i], keep: i == 0)); // on garde le plus ancien
    }

    public string Header => Path.GetFileName(Group.Files[0].Path);
    public string Detail => $"{Format.Bytes(Group.Size)} × {Group.Files.Count} exemplaires · {Format.Bytes(Group.Wasted)} récupérables";

    internal void OnKeepChanged(DupFileItem item)
    {
        if (_fixing) return;
        // Il faut toujours garder au moins un exemplaire.
        if (Files.All(f => f.Keep != true))
        {
            _fixing = true;
            item.Keep = true;
            _fixing = false;
        }
        _changed();
    }

    public IEnumerable<DupFileItem> ToRecycle => Files.Where(f => f.Keep != true);
}

public sealed partial class DuplicatesViewModel : ObservableObject
{
    private CancellationTokenSource? _cts;

    public ObservableCollection<string> Roots { get; } = new(Services.Settings.DuplicateRoots);
    public ObservableCollection<DupGroupItem> Groups { get; } = new();

    [ObservableProperty] private double _minSizeMb = Services.Settings.DuplicateMinSizeMb;
    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private double _progress;
    [ObservableProperty] private string _progressText = "";
    [ObservableProperty] private string _summary = "Choisis les dossiers à analyser puis lance la recherche.";
    [ObservableProperty] private string _recycleText = "Envoyer à la Corbeille";
    [ObservableProperty] private bool _canRecycle;

    partial void OnMinSizeMbChanged(double value)
    {
        if (double.IsNaN(value) || value < 0) return;
        Services.Settings.DuplicateMinSizeMb = value;
        Services.SaveSettings();
    }

    public void SaveRoots()
    {
        Services.Settings.DuplicateRoots = Roots.ToList();
        Services.SaveSettings();
    }

    public async Task ScanAsync()
    {
        _cts = new CancellationTokenSource();
        IsScanning = true;
        Groups.Clear();
        Refresh();
        var progress = new Progress<ScanProgress>(p =>
        {
            Progress = p.Percent;
            ProgressText = p.Total > 0 ? $"{p.Stage} · {Format.Number(p.Done)} / {Format.Number(p.Total)}" : $"{p.Stage} · {Format.Number(p.Done)} fichiers";
        });
        try
        {
            double mb = double.IsNaN(MinSizeMb) ? 1 : Math.Max(0, MinSizeMb);
            var finder = new DuplicateFinder { MinSize = (long)(mb * 1024 * 1024) };
            var groups = await finder.FindAsync(Roots.ToList(), progress, _cts.Token);
            foreach (var g in groups) Groups.Add(new DupGroupItem(g, Refresh));
            Refresh();
        }
        catch (OperationCanceledException)
        {
            Summary = "Recherche annulée.";
        }
        finally
        {
            IsScanning = false;
            ProgressText = "";
        }
        // Après la fin du scan : résumé et bouton « Envoyer à la Corbeille » mis à jour
        if (!_cts.IsCancellationRequested) Refresh();
        else RecycleText = "Envoyer à la Corbeille";
    }

    public void Cancel() => _cts?.Cancel();

    public List<PlannedAction> BuildPlan() =>
        Groups.SelectMany(g => g.ToRecycle)
            .Select(f => new PlannedAction(ActionKind.Recycle, f.Entry.Path, null, f.Entry.Size, "Doublon"))
            .ToList();

    public void RemoveDone(IEnumerable<string> paths)
    {
        var set = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var g in Groups.ToList())
        {
            foreach (var f in g.Files.Where(f => set.Contains(f.Entry.Path)).ToList()) g.Files.Remove(f);
            if (g.Files.Count < 2) Groups.Remove(g);
        }
        Refresh();
    }

    public void Refresh()
    {
        var plan = Groups.SelectMany(g => g.ToRecycle).ToList();
        long bytes = plan.Sum(f => f.Entry.Size);
        if (!IsScanning)
        {
            Summary = Groups.Count == 0
                ? "Aucun doublon trouvé pour l'instant."
                : $"{Format.Count(Groups.Count, "groupe", "groupes")} de doublons · {Format.Bytes(Groups.Sum(g => g.Group.Wasted))} récupérables. Le plus ancien exemplaire est gardé par défaut.";
        }
        RecycleText = plan.Count == 0 ? "Envoyer à la Corbeille" : $"Envoyer {Format.Bytes(bytes)} à la Corbeille";
        CanRecycle = plan.Count > 0 && !IsScanning;
    }
}
