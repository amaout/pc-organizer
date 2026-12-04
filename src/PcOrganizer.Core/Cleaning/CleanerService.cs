using PcOrganizer.Core.Platform;

namespace PcOrganizer.Core.Cleaning;

public enum CleanKind
{
    /// <summary>Liste de fichiers envoyés à la Corbeille (annulable).</summary>
    Files,
    /// <summary>Vidage de la Corbeille (définitif, jamais coché par défaut).</summary>
    EmptyRecycleBin,
    /// <summary>Nettoyage des composants Windows Update via DISM (admin).</summary>
    WindowsUpdate,
}

public sealed class CleanCategory
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Description { get; init; } = "";
    public CleanKind Kind { get; init; } = CleanKind.Files;
    public bool RequiresAdmin { get; init; }
    public bool CheckedByDefault { get; init; } = true;
    public bool Irreversible { get; init; }
    public long Size { get; set; }
    public List<(string Path, long Size)> Files { get; } = new();
}

/// <summary>Analyse ce qui peut être nettoyé. Rien n'est supprimé ici.</summary>
public sealed class CleanerService
{
    private readonly IRecycleBin _bin;
    public TimeSpan TempMinAge { get; init; } = TimeSpan.FromDays(1);
    public TimeSpan InstallerMinAge { get; init; } = TimeSpan.FromDays(90);

    public CleanerService(IRecycleBin? bin = null) => _bin = bin ?? WindowsRecycleBin.Instance;

    public Task<List<CleanCategory>> AnalyzeAsync(IProgress<string>? progress = null, CancellationToken ct = default) =>
        Task.Run(() => Analyze(progress, ct), ct);

    private List<CleanCategory> Analyze(IProgress<string>? progress, CancellationToken ct)
    {
        var list = new List<CleanCategory>();
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        DateTime now = DateTime.Now;

        // 1. Fichiers temporaires de l'utilisateur
        progress?.Report("Fichiers temporaires…");
        var temp = new CleanCategory
        {
            Id = "temp", Name = "Fichiers temporaires",
            Description = "Dossier TEMP de ta session, fichiers de plus de 24 h",
        };
        AddFiles(temp, Path.GetTempPath(), recurse: true, f => now - f.LastWriteTime > TempMinAge, ct);
        list.Add(temp);

        // 2. Caches des navigateurs
        progress?.Report("Caches des navigateurs…");
        var browsers = new CleanCategory
        {
            Id = "browsers", Name = "Cache Chrome et Edge",
            Description = "Images et pages en cache. Ferme les navigateurs pour tout libérer",
        };
        foreach (var root in new[] { @"Google\Chrome\User Data", @"Microsoft\Edge\User Data", @"BraveSoftware\Brave-Browser\User Data" })
        {
            string userData = Path.Combine(local, root);
            if (!Directory.Exists(userData)) continue;
            IEnumerable<string> profiles;
            try { profiles = Directory.EnumerateDirectories(userData).ToList(); } catch { continue; }
            foreach (var profile in profiles)
            {
                foreach (var cache in new[] { @"Cache\Cache_Data", "Code Cache", "GPUCache", @"Service Worker\CacheStorage" })
                    AddFiles(browsers, Path.Combine(profile, cache), recurse: true, _ => true, ct);
            }
        }
        list.Add(browsers);

        // 3. Rapports d'erreurs Windows
        progress?.Report("Rapports d'erreurs…");
        var wer = new CleanCategory
        {
            Id = "wer", Name = "Rapports d'erreurs Windows",
            Description = "Rapports de plantage déjà envoyés ou en attente",
        };
        AddFiles(wer, Path.Combine(local, @"Microsoft\Windows\WER\ReportArchive"), true, _ => true, ct);
        AddFiles(wer, Path.Combine(local, @"Microsoft\Windows\WER\ReportQueue"), true, _ => true, ct);
        AddFiles(wer, Path.Combine(local, "CrashDumps"), true, _ => true, ct);
        list.Add(wer);

        // 4. Vieux installeurs
        progress?.Report("Vieux installeurs…");
        var installers = new CleanCategory
        {
            Id = "installers", Name = "Installeurs déjà utilisés",
            Description = "Fichiers .exe et .msi des Téléchargements de plus de 3 mois",
        };
        string downloads = KnownFolders.Downloads;
        Func<FileInfo, bool> oldInstaller = f =>
            (f.Extension.Equals(".exe", StringComparison.OrdinalIgnoreCase) || f.Extension.Equals(".msi", StringComparison.OrdinalIgnoreCase))
            && now - f.LastWriteTime > InstallerMinAge;
        AddFiles(installers, downloads, recurse: false, oldInstaller, ct);
        AddFiles(installers, Path.Combine(downloads, "Installeurs"), recurse: false, oldInstaller, ct);
        list.Add(installers);

        // 5. Corbeille
        progress?.Report("Corbeille…");
        var (binBytes, _) = SafeQuery();
        list.Add(new CleanCategory
        {
            Id = "recyclebin", Name = "Vider la Corbeille",
            Description = "Suppression définitive : ne peut pas être annulée",
            Kind = CleanKind.EmptyRecycleBin, CheckedByDefault = false, Irreversible = true, Size = binBytes,
        });

        // 6. Windows Update
        list.Add(new CleanCategory
        {
            Id = "winupdate", Name = "Anciennes mises à jour Windows",
            Description = "Nettoyage des composants par DISM. Taille inconnue avant l'opération",
            Kind = CleanKind.WindowsUpdate, RequiresAdmin = true, CheckedByDefault = false, Irreversible = true,
        });

        return list;
    }

    private (long, long) SafeQuery()
    {
        try { return _bin.Query(); } catch { return (0, 0); }
    }

    private static void AddFiles(CleanCategory cat, string folder, bool recurse, Func<FileInfo, bool> filter, CancellationToken ct)
    {
        if (!Directory.Exists(folder)) return;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = recurse,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System,
        };
        try
        {
            foreach (var f in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    if (!filter(f)) continue;
                    cat.Files.Add((f.FullName, f.Length));
                    cat.Size += f.Length;
                }
                catch { }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { }
    }

    /// <summary>Lance DISM en administrateur (invite UAC). False si refusé.</summary>
    public static bool StartWindowsUpdateCleanup()
    {
        string dism = Path.Combine(Environment.SystemDirectory, "Dism.exe");
        return Elevation.RunElevated(dism, "/Online /Cleanup-Image /StartComponentCleanup", wait: false) is not null;
    }
}
