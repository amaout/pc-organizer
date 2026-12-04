using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Scan;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed class Crumb
{
    public FolderNode Node { get; init; } = null!;
    public override string ToString() => Node.Name;
}

public sealed class TopFolderItem
{
    public FolderNode Node { get; init; } = null!;
    public string Name => Node.Name;
    public string SizeText => Format.Bytes(Node.Size);
    public double Percent { get; init; }
}

public sealed partial class DiskViewModel : ObservableObject
{
    private CancellationTokenSource? _cts;

    public ObservableCollection<string> Locations { get; } = new();
    public ObservableCollection<Crumb> Path { get; } = new();
    public ObservableCollection<TopFolderItem> Top { get; } = new();

    [ObservableProperty] private string? _selectedLocation;
    [ObservableProperty] private bool _isScanning;
    [ObservableProperty] private string _status = "Choisis un disque ou un dossier puis lance l'analyse.";
    [ObservableProperty] private FolderNode? _current;
    [ObservableProperty] private string _currentTitle = "";

    public DiskViewModel()
    {
        foreach (var d in DriveInfo.GetDrives().Where(d => d.IsReady && d.DriveType is DriveType.Fixed or DriveType.Removable))
            Locations.Add(d.Name);
        Locations.Add(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        SelectedLocation = Locations.FirstOrDefault();
    }

    public async Task ScanAsync()
    {
        if (string.IsNullOrEmpty(SelectedLocation)) return;
        _cts = new CancellationTokenSource();
        IsScanning = true;
        Status = "Analyse en cours…";
        int seen = 0;
        var started = DateTime.Now;
        var progress = new Progress<string>(p =>
        {
            seen += 200;
            Status = $"Analyse en cours · {Format.Number(seen)} dossiers · {(int)(DateTime.Now - started).TotalSeconds} s · {p}";
        });
        try
        {
            var root = await new DiskScanner().ScanAsync(SelectedLocation, progress, _cts.Token);
            Path.Clear();
            Open(root);
            Status = $"{Format.Bytes(root.Size)} dans {Format.Number(root.FileCount)} fichiers. Clique sur un bloc pour entrer dans le dossier.";
        }
        catch (OperationCanceledException) { Status = "Analyse annulée."; }
        finally { IsScanning = false; }
    }

    public void Cancel() => _cts?.Cancel();

    public void Open(FolderNode node)
    {
        if (node.IsFilesBlock) return;
        int index = Path.ToList().FindIndex(c => c.Node == node);
        if (index >= 0)
        {
            while (Path.Count > index + 1) Path.RemoveAt(Path.Count - 1);
        }
        else Path.Add(new Crumb { Node = node });

        Current = node;
        CurrentTitle = $"{node.Path} · {Format.Bytes(node.Size)}";
        Top.Clear();
        foreach (var c in node.Children.Take(12))
            Top.Add(new TopFolderItem { Node = c, Percent = node.Size > 0 ? c.Size * 100.0 / node.Size : 0 });
    }
}
