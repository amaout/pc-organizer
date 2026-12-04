using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Cleaning;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed partial class CleanItem : ObservableObject
{
    private readonly Action _changed;
    public CleanCategory Category { get; }

    public CleanItem(CleanCategory category, Action changed)
    {
        Category = category;
        _changed = changed;
        _selected = category.CheckedByDefault && (category.Size > 0 || category.Kind == CleanKind.WindowsUpdate);
    }

    [ObservableProperty] private bool? _selected;

    partial void OnSelectedChanged(bool? value) => _changed();

    public string Name => Category.Name;
    public string Description => Category.Description;
    public string SizeText => Category.Kind == CleanKind.WindowsUpdate ? "—" : Format.Bytes(Category.Size);
    public bool RequiresAdmin => Category.RequiresAdmin;
    public bool Irreversible => Category.Irreversible;
}

public sealed partial class CleanViewModel : ObservableObject
{
    public ObservableCollection<CleanItem> Items { get; } = new();

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _total = "—";
    [ObservableProperty] private bool _canClean;

    public async Task AnalyzeAsync()
    {
        IsBusy = true;
        Items.Clear();
        var progress = new Progress<string>(s => Status = s);
        try
        {
            var cats = await new CleanerService().AnalyzeAsync(progress);
            foreach (var c in cats) Items.Add(new CleanItem(c, Refresh));
            Status = "Coche ce que tu veux nettoyer. Les fichiers vont à la Corbeille.";
        }
        finally
        {
            IsBusy = false;
            Refresh();
        }
    }

    public List<CleanItem> Selected() => Items.Where(i => i.Selected == true).ToList();

    public void Refresh()
    {
        var sel = Selected();
        Total = Format.Bytes(sel.Sum(i => i.Category.Size));
        CanClean = sel.Count > 0 && !IsBusy;
    }
}
