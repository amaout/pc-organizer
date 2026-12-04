using System.Text.Json;
using System.Text.Json.Serialization;

namespace PcOrganizer.Core.Util;

/// <summary>Lecture / écriture JSON atomique (fichier temporaire puis remplacement).</summary>
public static class JsonStore
{
    public static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() },
    };

    public static T? Load<T>(string path) where T : class
    {
        try
        {
            if (!File.Exists(path)) return null;
            using var stream = File.OpenRead(path);
            return JsonSerializer.Deserialize<T>(stream, Options);
        }
        catch (Exception)
        {
            // Fichier corrompu : on le met de côté pour ne pas perdre la trace.
            try { File.Copy(path, path + ".corrompu", overwrite: true); } catch { }
            return null;
        }
    }

    public static void Save<T>(string path, T value)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string tmp = path + ".tmp";
        using (var stream = File.Create(tmp))
        {
            JsonSerializer.Serialize(stream, value, Options);
        }
        File.Move(tmp, path, overwrite: true);
    }
}

public static class AppPaths
{
    public static string DataDir { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PcOrganizer");

    public static string Settings => Path.Combine(DataDir, "settings.json");
    public static string Rules => Path.Combine(DataDir, "rules.json");
    public static string Journal => Path.Combine(DataDir, "journal.json");
}
