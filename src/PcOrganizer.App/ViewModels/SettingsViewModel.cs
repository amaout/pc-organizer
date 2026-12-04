using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Settings;

namespace PcOrganizer.App.ViewModels;

public sealed partial class SettingsViewModel : ObservableObject
{
    public ObservableCollection<string> WatchedFolders { get; } = new(Services.Settings.WatchedFolders);

    public List<string> Themes { get; } = new() { "Suivre Windows", "Clair", "Sombre" };

    [ObservableProperty] private bool _watchEnabled = Services.Settings.WatchEnabled;
    [ObservableProperty] private bool _launchAtStartup = SystemIntegration.IsLaunchAtStartup();
    [ObservableProperty] private bool _weeklyReminder = Services.Settings.WeeklyReminder;
    [ObservableProperty] private int _themeIndex = Services.Settings.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };

    public string Version => "Version " + (typeof(SettingsViewModel).Assembly.GetName().Version?.ToString(3) ?? "0.1.0");

    partial void OnWatchEnabledChanged(bool value)
    {
        Services.Settings.WatchEnabled = value;
        Save();
    }

    partial void OnLaunchAtStartupChanged(bool value)
    {
        try { SystemIntegration.SetLaunchAtStartup(value); } catch { }
        Services.Settings.LaunchAtStartup = value;
        Save();
    }

    partial void OnWeeklyReminderChanged(bool value)
    {
        SystemIntegration.SetWeeklyReminder(value);
        Services.Settings.WeeklyReminder = value;
        Save();
    }

    partial void OnThemeIndexChanged(int value)
    {
        string theme = value switch { 1 => "Light", 2 => "Dark", _ => "Default" };
        Services.Settings.Theme = theme;
        App.Window?.ApplyTheme(theme);
        Save();
    }

    public void AddFolder(string path)
    {
        if (WatchedFolders.Contains(path, StringComparer.OrdinalIgnoreCase)) return;
        WatchedFolders.Add(path);
        Save();
    }

    public void RemoveFolder(string path)
    {
        WatchedFolders.Remove(path);
        Save();
    }

    private void Save()
    {
        Services.Settings.WatchedFolders = WatchedFolders.ToList();
        Services.SaveSettings();
        Services.ApplyWatcher();
    }
}
