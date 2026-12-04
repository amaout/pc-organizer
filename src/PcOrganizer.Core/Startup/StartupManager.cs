using Microsoft.Win32;

namespace PcOrganizer.Core.Startup;

public sealed class StartupItem
{
    /// <summary>Identifiant stable : « HKCU|Run|Nom », « HKLM|Run32|Nom », « Folder|User|Nom.lnk ».</summary>
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Command { get; init; } = "";
    public string Source { get; init; } = "";
    public bool Enabled { get; set; }
    public bool RequiresAdmin { get; init; }
    public string? ExePath { get; init; }
    public long ExeSize { get; init; }

    /// <summary>Impact estimé d'après la taille du programme (Windows ne fournit pas la mesure réelle).</summary>
    public string Impact => ExeSize switch
    {
        > 30L * 1024 * 1024 => "Élevé",
        > 5L * 1024 * 1024 => "Moyen",
        > 0 => "Faible",
        _ => "Inconnu",
    };
}

public interface IStartupToggler
{
    void SetEnabled(string id, bool enabled);
}

/// <summary>
/// Programmes lancés au démarrage. L'activation/désactivation utilise les mêmes clés
/// « StartupApproved » que le Gestionnaire des tâches : rien n'est supprimé.
/// </summary>
public sealed class StartupManager : IStartupToggler
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Run32Key = @"Software\WOW6432Node\Microsoft\Windows\CurrentVersion\Run";
    private const string ApprovedBase = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";

    public List<StartupItem> List()
    {
        var items = new List<StartupItem>();
        ReadRun(items, Registry.CurrentUser, RunKey, "HKCU", "Run", "Registre (utilisateur)", admin: false);
        ReadRun(items, Registry.LocalMachine, RunKey, "HKLM", "Run", "Registre (tous les utilisateurs)", admin: true);
        ReadRun(items, Registry.LocalMachine, Run32Key, "HKLM", "Run32", "Registre 32 bits (tous)", admin: true);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.Startup), "User", "Dossier Démarrage", admin: false);
        ReadFolder(items, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), "Common", "Dossier Démarrage (tous)", admin: true);
        return items.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    public void SetEnabled(string id, bool enabled)
    {
        var parts = id.Split('|', 3);
        if (parts.Length != 3) throw new ArgumentException("Identifiant invalide : " + id);
        var (hive, approvedSub) = parts[0] switch
        {
            "HKCU" => (Registry.CurrentUser, parts[1]),
            "HKLM" => (Registry.LocalMachine, parts[1]),
            "Folder" => (parts[1] == "User" ? Registry.CurrentUser : Registry.LocalMachine, "StartupFolder"),
            _ => throw new ArgumentException("Source inconnue : " + parts[0]),
        };

        using var key = hive.CreateSubKey(ApprovedBase + approvedSub, writable: true)
            ?? throw new UnauthorizedAccessException("Clé de registre inaccessible.");
        key.SetValue(parts[2], BuildApprovedValue(enabled, DateTime.UtcNow), RegistryValueKind.Binary);
    }

    // ---- Valeur StartupApproved : octet 0 pair = activé, impair = désactivé ; octets 4-11 = date FILETIME ----
    public static bool IsApprovedEnabled(byte[]? value) => value is null || value.Length == 0 || (value[0] & 1) == 0;

    public static byte[] BuildApprovedValue(bool enabled, DateTime utc)
    {
        var data = new byte[12];
        data[0] = enabled ? (byte)0x02 : (byte)0x03;
        if (!enabled) BitConverter.GetBytes(utc.ToFileTimeUtc()).CopyTo(data, 4);
        return data;
    }

    /// <summary>Extrait le chemin de l'exécutable d'une ligne de commande Run.</summary>
    public static string? ExtractExe(string command)
    {
        if (string.IsNullOrWhiteSpace(command)) return null;
        string cmd = Environment.ExpandEnvironmentVariables(command.Trim());
        if (cmd.StartsWith('"'))
        {
            int end = cmd.IndexOf('"', 1);
            return end > 1 ? cmd[1..end] : null;
        }
        int exe = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
        return exe > 0 ? cmd[..(exe + 4)] : cmd.Split(' ')[0];
    }

    private static void ReadRun(List<StartupItem> items, RegistryKey hive, string path, string hiveName, string approvedSub, string source, bool admin)
    {
        try
        {
            using var run = hive.OpenSubKey(path);
            if (run is null) return;
            using var approved = hive.OpenSubKey(ApprovedBase + approvedSub);
            foreach (var name in run.GetValueNames())
            {
                if (string.IsNullOrEmpty(name)) continue;
                string command = run.GetValue(name)?.ToString() ?? "";
                string? exe = ExtractExe(command);
                items.Add(new StartupItem
                {
                    Id = $"{hiveName}|{approvedSub}|{name}",
                    Name = name,
                    Command = command,
                    Source = source,
                    Enabled = IsApprovedEnabled(approved?.GetValue(name) as byte[]),
                    RequiresAdmin = admin,
                    ExePath = exe,
                    ExeSize = SafeSize(exe),
                });
            }
        }
        catch { /* accès refusé : ignoré */ }
    }

    private static void ReadFolder(List<StartupItem> items, string folder, string scope, string source, bool admin)
    {
        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
        var hive = scope == "User" ? Registry.CurrentUser : Registry.LocalMachine;
        try
        {
            using var approved = hive.OpenSubKey(ApprovedBase + "StartupFolder");
            foreach (var file in Directory.EnumerateFiles(folder))
            {
                string fileName = Path.GetFileName(file);
                if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                items.Add(new StartupItem
                {
                    Id = $"Folder|{scope}|{fileName}",
                    Name = Path.GetFileNameWithoutExtension(file),
                    Command = file,
                    Source = source,
                    Enabled = IsApprovedEnabled(approved?.GetValue(fileName) as byte[]),
                    RequiresAdmin = admin,
                    ExePath = file,
                    ExeSize = SafeSize(file),
                });
            }
        }
        catch { }
    }

    private static long SafeSize(string? path)
    {
        try { return path is not null && File.Exists(path) ? new FileInfo(path).Length : 0; }
        catch { return 0; }
    }
}
