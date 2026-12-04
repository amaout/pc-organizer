using System.Diagnostics;
using Microsoft.Win32;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Util;

namespace PcOrganizer.Core.Settings;

public sealed class AppSettings
{
    public List<string> WatchedFolders { get; set; } = new();
    public bool WatchEnabled { get; set; } = true;
    public List<string> DuplicateRoots { get; set; } = new();
    public double DuplicateMinSizeMb { get; set; } = 1;
    public bool LaunchAtStartup { get; set; }
    public bool WeeklyReminder { get; set; }
    /// <summary>"Default", "Light" ou "Dark".</summary>
    public string Theme { get; set; } = "Default";

    public static AppSettings CreateDefault()
    {
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return new AppSettings
        {
            WatchedFolders = { KnownFolders.Downloads, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) },
            DuplicateRoots =
            {
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
                Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
                KnownFolders.Downloads,
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            },
        };
    }
}

public sealed class SettingsStore
{
    private readonly string _path;
    public SettingsStore(string? path = null) => _path = path ?? AppPaths.Settings;
    public AppSettings Load() => JsonStore.Load<AppSettings>(_path) ?? AppSettings.CreateDefault();
    public void Save(AppSettings settings) => JsonStore.Save(_path, settings);
}

/// <summary>Intégration Windows : lancement au démarrage et rappel hebdomadaire.</summary>
public static class SystemIntegration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunName = "PcOrganizer";
    private const string TaskName = @"PC Organizer\Rappel hebdomadaire";

    public static void SetLaunchAtStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled && Environment.ProcessPath is { } exe)
            key.SetValue(RunName, $"\"{exe}\" --minimized");
        else
            key.DeleteValue(RunName, throwOnMissingValue: false);
    }

    public static bool IsLaunchAtStartup()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(RunName) is not null;
    }

    /// <summary>Tâche planifiée : chaque dimanche à 20 h, ouvre PC Organizer sur l'accueil.</summary>
    public static bool SetWeeklyReminder(bool enabled)
    {
        string args = enabled && Environment.ProcessPath is { } exe
            ? $"/Create /F /SC WEEKLY /D SUN /ST 20:00 /TN \"{TaskName}\" /TR \"\\\"{exe}\\\" --rappel\""
            : $"/Delete /F /TN \"{TaskName}\"";
        try
        {
            using var p = Process.Start(new ProcessStartInfo("schtasks.exe", args)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            });
            p?.WaitForExit(10_000);
            return p?.ExitCode == 0 || !enabled;
        }
        catch { return false; }
    }
}
