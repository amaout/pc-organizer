namespace PcOrganizer.Core.Scan;

public sealed class FolderNode
{
    public string Name { get; init; } = "";
    public string Path { get; init; } = "";
    public long Size { get; set; }
    public long FileCount { get; set; }
    /// <summary>Vrai pour le bloc « Fichiers » qui regroupe les fichiers directs d'un dossier.</summary>
    public bool IsFilesBlock { get; init; }
    public FolderNode? Parent { get; set; }
    public List<FolderNode> Children { get; } = new();
}

/// <summary>Calcule la taille de chaque dossier pour la carte (treemap).</summary>
public sealed class DiskScanner
{
    public int KeepDepth { get; init; } = 4;

    public Task<FolderNode> ScanAsync(string root, IProgress<string>? progress = null, CancellationToken ct = default) =>
        Task.Run(() =>
        {
            var node = new FolderNode { Name = DisplayName(root), Path = root };
            long counter = 0;
            Fill(node, 0, progress, ref counter, ct);
            return node;
        }, ct);

    private static readonly EnumerationOptions Options = new()
    {
        RecurseSubdirectories = false,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.ReparsePoint,
    };

    private void Fill(FolderNode node, int depth, IProgress<string>? progress, ref long counter, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (++counter % 200 == 0) progress?.Report(node.Path);

        long filesSize = 0, filesCount = 0;
        List<FileSystemInfo> entries;
        try { entries = new DirectoryInfo(node.Path).EnumerateFileSystemInfos("*", Options).ToList(); }
        catch { return; }

        foreach (var e in entries)
        {
            if (e is FileInfo f)
            {
                try { filesSize += f.Length; filesCount++; } catch { }
            }
            else if (e is DirectoryInfo d)
            {
                var child = new FolderNode { Name = d.Name, Path = d.FullName, Parent = node };
                Fill(child, depth + 1, progress, ref counter, ct);
                node.Size += child.Size;
                node.FileCount += child.FileCount;
                if (depth < KeepDepth && child.Size > 0) node.Children.Add(child);
            }
        }

        node.Size += filesSize;
        node.FileCount += filesCount;
        if (filesSize > 0 && node.Children.Count > 0)
        {
            node.Children.Add(new FolderNode
            {
                Name = "Fichiers", Path = node.Path, Size = filesSize, FileCount = filesCount,
                IsFilesBlock = true, Parent = node,
            });
        }
        node.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
    }

    private static string DisplayName(string path)
    {
        string name = System.IO.Path.GetFileName(System.IO.Path.TrimEndingDirectorySeparator(path));
        return string.IsNullOrEmpty(name) ? path : name;
    }
}
