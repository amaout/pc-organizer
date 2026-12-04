using System.IO.Hashing;
using System.Security.Cryptography;

namespace PcOrganizer.Core.Scan;

public sealed record FileEntry(string Path, long Size, DateTime Created, DateTime Modified);

public sealed record DuplicateGroup(long Size, string Hash, IReadOnlyList<FileEntry> Files)
{
    /// <summary>Espace récupérable si on ne garde qu'un exemplaire.</summary>
    public long Wasted => Size * (Files.Count - 1);
}

public sealed record ScanProgress(string Stage, long Done, long Total, string? Current = null)
{
    public double Percent => Total <= 0 ? 0 : Math.Min(100, Done * 100.0 / Total);
}

/// <summary>
/// Doublons en 3 passes : même taille → même empreinte rapide (xxHash64 du début et de la fin)
/// → même SHA-256 complet. Les fichiers renommés sont donc détectés aussi.
/// </summary>
public sealed class DuplicateFinder
{
    private const int SampleSize = 64 * 1024;

    public long MinSize { get; init; } = 1024 * 1024;

    public static readonly string[] ExcludedFolderNames =
    {
        "Windows", "Program Files", "Program Files (x86)", "ProgramData", "$Recycle.Bin",
        "System Volume Information", "AppData", "node_modules", ".git",
    };

    public Task<List<DuplicateGroup>> FindAsync(
        IEnumerable<string> roots, IProgress<ScanProgress>? progress = null, CancellationToken ct = default) =>
        Task.Run(() => Find(roots, progress, ct), ct);

    private List<DuplicateGroup> Find(IEnumerable<string> roots, IProgress<ScanProgress>? progress, CancellationToken ct)
    {
        // 1. Inventaire
        var files = new List<FileEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var root in roots)
        {
            foreach (var f in Enumerate(root, ct))
            {
                if (!seen.Add(f.Path)) continue;
                files.Add(f);
                if (files.Count % 500 == 0) progress?.Report(new ScanProgress("Inventaire des fichiers", files.Count, 0, f.Path));
            }
        }

        // 2. Regroupement par taille
        var bySize = files.Where(f => f.Size >= MinSize)
            .GroupBy(f => f.Size)
            .Where(g => g.Count() > 1)
            .ToList();

        // 3. Empreinte rapide
        long total = bySize.Sum(g => (long)g.Count());
        long done = 0;
        var candidates = new List<List<FileEntry>>();
        foreach (var group in bySize)
        {
            ct.ThrowIfCancellationRequested();
            var byQuick = new Dictionary<ulong, List<FileEntry>>();
            foreach (var f in group)
            {
                done++;
                progress?.Report(new ScanProgress("Comparaison rapide", done, total, f.Path));
                ulong? h = QuickHash(f.Path, f.Size);
                if (h is null) continue;
                if (!byQuick.TryGetValue(h.Value, out var list)) byQuick[h.Value] = list = new();
                list.Add(f);
            }
            candidates.AddRange(byQuick.Values.Where(l => l.Count > 1));
        }

        // 4. Confirmation SHA-256
        var result = new List<DuplicateGroup>();
        total = candidates.Sum(c => (long)c.Count);
        done = 0;
        foreach (var cand in candidates)
        {
            var byFull = new Dictionary<string, List<FileEntry>>();
            foreach (var f in cand)
            {
                ct.ThrowIfCancellationRequested();
                done++;
                progress?.Report(new ScanProgress("Vérification SHA-256", done, total, f.Path));
                string? h = FullHash(f.Path, ct);
                if (h is null) continue;
                if (!byFull.TryGetValue(h, out var list)) byFull[h] = list = new();
                list.Add(f);
            }
            foreach (var (hash, list) in byFull)
            {
                if (list.Count < 2) continue;
                result.Add(new DuplicateGroup(list[0].Size, hash, list.OrderBy(x => x.Created).ThenBy(x => x.Path.Length).ToList()));
            }
        }

        progress?.Report(new ScanProgress("Terminé", 1, 1));
        return result.OrderByDescending(g => g.Wasted).ToList();
    }

    private static IEnumerable<FileEntry> Enumerate(string root, CancellationToken ct)
    {
        if (!Directory.Exists(root)) yield break;
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = false,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint,
        };
        var stack = new Stack<string>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            var dir = stack.Pop();
            DirectoryInfo info = new(dir);
            IEnumerable<FileSystemInfo> entries;
            try { entries = info.EnumerateFileSystemInfos("*", options).ToList(); }
            catch { continue; }
            foreach (var e in entries)
            {
                if (e is DirectoryInfo d)
                {
                    if (!ExcludedFolderNames.Contains(d.Name, StringComparer.OrdinalIgnoreCase)) stack.Push(d.FullName);
                }
                else if (e is FileInfo fi)
                {
                    yield return new FileEntry(fi.FullName, fi.Length, fi.CreationTime, fi.LastWriteTime);
                }
            }
        }
    }

    internal static ulong? QuickHash(string path, long size)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan);
            var hasher = new XxHash64();
            var buffer = new byte[SampleSize];
            int read = fs.Read(buffer, 0, buffer.Length);
            hasher.Append(buffer.AsSpan(0, read));
            if (size > SampleSize * 2)
            {
                fs.Seek(-SampleSize, SeekOrigin.End);
                read = fs.Read(buffer, 0, buffer.Length);
                hasher.Append(buffer.AsSpan(0, read));
            }
            return hasher.GetCurrentHashAsUInt64();
        }
        catch { return null; }
    }

    internal static string? FullHash(string path, CancellationToken ct)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20, FileOptions.SequentialScan);
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[1 << 20];
            int read;
            while ((read = fs.Read(buffer, 0, buffer.Length)) > 0)
            {
                ct.ThrowIfCancellationRequested();
                sha.AppendData(buffer, 0, read);
            }
            return Convert.ToHexString(sha.GetHashAndReset());
        }
        catch (OperationCanceledException) { throw; }
        catch { return null; }
    }
}
