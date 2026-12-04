using System.Security.Principal;
using System.Text;

namespace PcOrganizer.Core.Platform;

public interface IRecycleBin
{
    /// <summary>Envoie les chemins à la Corbeille. Renvoie ceux qui ont bien disparu.</summary>
    IReadOnlyList<string> Send(IReadOnlyList<string> paths);

    /// <summary>Restaure l'élément supprimé le plus récemment depuis ce chemin d'origine.</summary>
    bool TryRestore(string originalPath, out string? error);

    (long Bytes, long Items) Query();

    void Empty();
}

/// <summary>Corbeille Windows réelle.</summary>
public sealed class WindowsRecycleBin : IRecycleBin
{
    public static readonly WindowsRecycleBin Instance = new();
    private const int BatchSize = 200;

    public IReadOnlyList<string> Send(IReadOnlyList<string> paths)
    {
        var gone = new List<string>(paths.Count);
        for (int i = 0; i < paths.Count; i += BatchSize)
        {
            var batch = paths.Skip(i).Take(BatchSize).Where(p => File.Exists(p) || Directory.Exists(p)).ToList();
            if (batch.Count == 0) continue;

            // pFrom = liste de chemins séparés par \0 et terminée par \0\0
            var sb = new StringBuilder();
            foreach (var p in batch) sb.Append(Path.GetFullPath(p)).Append('\0');
            sb.Append('\0');

            var op = new Native.SHFILEOPSTRUCT
            {
                wFunc = Native.FO_DELETE,
                pFrom = sb.ToString(),
                fFlags = (ushort)(Native.FOF_ALLOWUNDO | Native.FOF_NOCONFIRMATION | Native.FOF_SILENT | Native.FOF_NOERRORUI),
            };
            Native.SHFileOperation(ref op);

            // Les fichiers verrouillés restent en place : on vérifie un par un.
            gone.AddRange(batch.Where(p => !File.Exists(p) && !Directory.Exists(p)));
        }
        return gone;
    }

    public bool TryRestore(string originalPath, out string? error)
    {
        error = null;
        try
        {
            string? root = Path.GetPathRoot(Path.GetFullPath(originalPath));
            string? sid = WindowsIdentity.GetCurrent().User?.Value;
            if (root is null || sid is null)
            {
                error = "Emplacement de Corbeille introuvable.";
                return false;
            }

            string binDir = Path.Combine(root, "$Recycle.Bin", sid);
            if (!Directory.Exists(binDir))
            {
                error = "Corbeille vide pour ce disque.";
                return false;
            }

            var options = new EnumerationOptions { AttributesToSkip = 0, IgnoreInaccessible = true };
            string? bestInfo = null;
            long bestTime = long.MinValue;
            foreach (var info in Directory.EnumerateFiles(binDir, "$I*", options))
            {
                var meta = RecycleInfoFile.TryRead(info);
                if (meta is null) continue;
                if (!string.Equals(meta.Value.OriginalPath, originalPath, StringComparison.OrdinalIgnoreCase)) continue;
                if (meta.Value.DeletedFileTime > bestTime)
                {
                    bestTime = meta.Value.DeletedFileTime;
                    bestInfo = info;
                }
            }

            if (bestInfo is null)
            {
                error = "Élément introuvable dans la Corbeille (déjà restauré ou vidé ?).";
                return false;
            }

            string dataPath = Path.Combine(binDir, "$R" + Path.GetFileName(bestInfo).Substring(2));
            if (File.Exists(originalPath) || Directory.Exists(originalPath))
            {
                error = "Un fichier porte déjà ce nom à l'emplacement d'origine.";
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(originalPath)!);
            if (File.Exists(dataPath)) File.Move(dataPath, originalPath);
            else if (Directory.Exists(dataPath)) Directory.Move(dataPath, originalPath);
            else
            {
                error = "Contenu introuvable dans la Corbeille.";
                return false;
            }
            File.Delete(bestInfo);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    public (long Bytes, long Items) Query()
    {
        var info = new Native.SHQUERYRBINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<Native.SHQUERYRBINFO>() };
        return Native.SHQueryRecycleBin(null, ref info) == 0 ? (info.i64Size, info.i64NumItems) : (0, 0);
    }

    public void Empty() =>
        Native.SHEmptyRecycleBin(IntPtr.Zero, null,
            Native.SHERB_NOCONFIRMATION | Native.SHERB_NOPROGRESSUI | Native.SHERB_NOSOUND);
}

/// <summary>Lecture des fichiers $I de la Corbeille (Windows Vista à 11).</summary>
public static class RecycleInfoFile
{
    public readonly record struct Meta(string OriginalPath, long Size, long DeletedFileTime);

    public static Meta? TryRead(string path)
    {
        try { return Parse(File.ReadAllBytes(path)); }
        catch { return null; }
    }

    public static Meta? Parse(byte[] data)
    {
        if (data.Length < 24) return null;
        long version = BitConverter.ToInt64(data, 0);
        long size = BitConverter.ToInt64(data, 8);
        long time = BitConverter.ToInt64(data, 16);
        string pathText;
        if (version == 2)
        {
            if (data.Length < 28) return null;
            int chars = BitConverter.ToInt32(data, 24);
            int bytes = Math.Min(chars * 2, data.Length - 28);
            pathText = Encoding.Unicode.GetString(data, 28, bytes);
        }
        else if (version == 1)
        {
            pathText = Encoding.Unicode.GetString(data, 24, Math.Min(520, data.Length - 24));
        }
        else return null;

        int nul = pathText.IndexOf('\0');
        if (nul >= 0) pathText = pathText[..nul];
        return new Meta(pathText, size, time);
    }

    /// <summary>Construit un fichier $I version 2 (utilisé par les tests).</summary>
    public static byte[] Build(string originalPath, long size, DateTime deletedUtc)
    {
        var path = originalPath + "\0";
        var ms = new MemoryStream();
        var w = new BinaryWriter(ms, Encoding.Unicode);
        w.Write(2L);
        w.Write(size);
        w.Write(deletedUtc.ToFileTimeUtc());
        w.Write(path.Length);
        w.Write(Encoding.Unicode.GetBytes(path));
        return ms.ToArray();
    }
}
