using System.Runtime.InteropServices;

namespace PcOrganizer.Core.Platform;

/// <summary>Résout les jetons {Documents}, {Images}… utilisés dans les règles de tri.</summary>
public interface IFolderResolver
{
    string? Resolve(string token);
}

public sealed class KnownFolders : IFolderResolver
{
    public static readonly KnownFolders Instance = new();

    public static readonly string[] Tokens =
    {
        "Documents", "Images", "Vidéos", "Musique", "Téléchargements", "Bureau", "Profil",
    };

    public string? Resolve(string token) => token.ToLowerInvariant() switch
    {
        "documents" => Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        "images" => Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
        "vidéos" or "videos" => Environment.GetFolderPath(Environment.SpecialFolder.MyVideos),
        "musique" or "music" => Environment.GetFolderPath(Environment.SpecialFolder.MyMusic),
        "téléchargements" or "telechargements" or "downloads" => Downloads,
        "bureau" or "desktop" => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        "profil" or "userprofile" => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        _ => null,
    };

    public static string Downloads
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                try
                {
                    if (Native.SHGetKnownFolderPath(Native.FOLDERID_Downloads, 0, IntPtr.Zero, out var ptr) == 0)
                    {
                        string? path = Marshal.PtrToStringUni(ptr);
                        Marshal.FreeCoTaskMem(ptr);
                        if (!string.IsNullOrEmpty(path)) return path;
                    }
                }
                catch { }
            }
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
    }
}

/// <summary>Résolveur à base de dictionnaire, utilisé par les tests.</summary>
public sealed class DictionaryFolderResolver : IFolderResolver
{
    private readonly Dictionary<string, string> _map;
    public DictionaryFolderResolver(Dictionary<string, string> map) =>
        _map = new Dictionary<string, string>(map, StringComparer.OrdinalIgnoreCase);
    public string? Resolve(string token) => _map.TryGetValue(token, out var v) ? v : null;
}
