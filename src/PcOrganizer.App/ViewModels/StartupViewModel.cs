using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Startup;

namespace PcOrganizer.App.ViewModels;

public sealed partial class StartupRow : ObservableObject
{
    private readonly Func<StartupRow, bool, Task<bool>> _toggle;
    private bool _reverting;
    public StartupItem Item { get; }

    public StartupRow(StartupItem item, Func<StartupRow, bool, Task<bool>> toggle)
    {
        Item = item;
        _toggle = toggle;
        _enabled = item.Enabled;
    }

    [ObservableProperty] private bool _enabled;

    partial void OnEnabledChanged(bool value)
    {
        if (_reverting) return;
        _ = ApplyAsync(value);
    }

    private async Task ApplyAsync(bool value)
    {
        bool ok = await _toggle(this, value);
        if (!ok)
        {
            _reverting = true;
            Enabled = !value;
            _reverting = false;
        }
    }

    public string Name => Item.Name;
    public string Source => Item.Source;
    public string Command => Item.Command;
    public string Impact => "Impact " + Item.Impact.ToLowerInvariant();
    public bool RequiresAdmin => Item.RequiresAdmin;
}

public sealed partial class StartupViewModel : ObservableObject
{
    public ObservableCollection<StartupRow> Items { get; } = new();

    [ObservableProperty] private string _summary = "";
    [ObservableProperty] private bool _showAdminHint;

    /// <summary>Message d'erreur à afficher (posé par la page).</summary>
    public Action<string>? OnError { get; set; }

    public async Task LoadAsync()
    {
        var list = await Task.Run(() => Services.Startup.List());
        Items.Clear();
        foreach (var i in list) Items.Add(new StartupRow(i, ToggleAsync));
        ShowAdminHint = !Elevation.IsElevated && list.Any(i => i.RequiresAdmin);
        Refresh();
    }

    private async Task<bool> ToggleAsync(StartupRow row, bool enable)
    {
        if (row.RequiresAdmin && !Elevation.IsElevated)
        {
            OnError?.Invoke($"« {row.Name} » est réglé pour tous les utilisateurs : relance PC Organizer en administrateur pour le modifier.");
            return false;
        }
        var action = new PlannedAction(enable ? ActionKind.EnableStartup : ActionKind.DisableStartup, row.Item.Id, null, 0, row.Name);
        var report = await Services.Executor.ExecuteAsync(
            (enable ? "Réactivé au démarrage : " : "Désactivé au démarrage : ") + row.Name, new[] { action });
        if (report.Failed > 0)
        {
            OnError?.Invoke(report.Outcomes[0].Error ?? "Modification impossible.");
            return false;
        }
        row.Item.Enabled = enable;
        Refresh();
        return true;
    }

    private void Refresh()
    {
        int on = Items.Count(i => i.Enabled);
        Summary = $"{on} programme(s) lancé(s) au démarrage sur {Items.Count}. Désactiver ne supprime rien : tu peux réactiver à tout moment.";
    }
}
