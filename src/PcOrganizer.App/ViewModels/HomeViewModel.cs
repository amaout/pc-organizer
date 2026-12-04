using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Rules;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed class DriveItem
{
    public string Name { get; init; } = "";
    public string Label { get; init; } = "";
    public double UsedPercent { get; init; }
    public string Detail { get; init; } = "";
}

public sealed class RecentItem
{
    public string Title { get; init; } = "";
    public string When { get; init; } = "";
    public string Detail { get; init; } = "";
}

public sealed partial class HomeViewModel : ObservableObject
{
    public string Greeting { get; } = (DateTime.Now.Hour < 18 ? "Bonjour " : "Bonsoir ") + Environment.UserName;

    [ObservableProperty] private string _freeSpace = "—";
    [ObservableProperty] private string _toSort = "…";
    [ObservableProperty] private string _journalCount = "0";
    [ObservableProperty] private bool _hasRecent;

    public ObservableCollection<DriveItem> Drives { get; } = new();
    public ObservableCollection<RecentItem> Recent { get; } = new();

    public async Task LoadAsync()
    {
        Drives.Clear();
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
        {
            long used = d.TotalSize - d.AvailableFreeSpace;
            Drives.Add(new DriveItem
            {
                Name = d.Name.TrimEnd('\\'),
                Label = string.IsNullOrEmpty(d.VolumeLabel) ? "Disque local" : d.VolumeLabel,
                UsedPercent = d.TotalSize > 0 ? used * 100.0 / d.TotalSize : 0,
                Detail = $"{Format.Bytes(d.AvailableFreeSpace)} libres sur {Format.Bytes(d.TotalSize)}",
            });
        }

        string system = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
        var sys = DriveInfo.GetDrives().FirstOrDefault(d => d.IsReady && d.Name.Equals(system, StringComparison.OrdinalIgnoreCase));
        FreeSpace = sys is null ? "—" : Format.Bytes(sys.AvailableFreeSpace);

        Recent.Clear();
        var batches = Services.Journal.Batches;
        JournalCount = Format.Number(batches.Count);
        foreach (var b in batches.Take(6))
        {
            Recent.Add(new RecentItem
            {
                Title = b.Title,
                When = Format.When(b.When),
                Detail = b.Undone ? "Annulé" : Format.Count(b.Entries.Count, "élément", "éléments"),
            });
        }
        HasRecent = Recent.Count > 0;

        var engine = Services.CreateEngine();
        var folders = Services.Settings.WatchedFolders.ToList();
        int count = await Task.Run(() => engine.BuildPlan(RuleEngine.TopLevelFiles(folders)).Count);
        ToSort = Format.Number(count);
    }
}
