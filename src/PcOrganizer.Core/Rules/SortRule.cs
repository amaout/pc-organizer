using PcOrganizer.Core.Util;

namespace PcOrganizer.Core.Rules;

/// <summary>
/// Règle de tri : les fichiers dont l'extension est dans <see cref="Extensions"/>
/// vont dans <see cref="Target"/>. Jetons acceptés dans Target :
/// {Documents} {Images} {Vidéos} {Musique} {Téléchargements} {Bureau} {Profil} {Année} {Mois}
/// </summary>
public sealed class SortRule
{
    public string Name { get; set; } = "";
    public List<string> Extensions { get; set; } = new();
    public string Target { get; set; } = "";
    public bool Enabled { get; set; } = true;

    public bool Matches(string extension) =>
        Enabled && Extensions.Any(e => string.Equals(Normalize(e), Normalize(extension), StringComparison.OrdinalIgnoreCase));

    public static string Normalize(string ext)
    {
        ext = ext.Trim();
        return ext.StartsWith('.') ? ext.ToLowerInvariant() : "." + ext.ToLowerInvariant();
    }

    public static List<string> ParseExtensions(string text) =>
        text.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Normalize)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

    [System.Text.Json.Serialization.JsonIgnore]
    public string ExtensionsText => string.Join(" ", Extensions);

    public static List<SortRule> Defaults() => new()
    {
        new() { Name = "PDF", Extensions = ParseExtensions(".pdf"), Target = @"{Documents}\PDF" },
        new() { Name = "Bureautique", Extensions = ParseExtensions(".doc .docx .odt .rtf .txt .xls .xlsx .ods .csv .ppt .pptx .odp"), Target = @"{Documents}\Bureautique" },
        new() { Name = "Images", Extensions = ParseExtensions(".jpg .jpeg .png .gif .bmp .webp .heic .tif .tiff"), Target = @"{Images}\{Année}\{Mois}" },
        new() { Name = "Vidéos", Extensions = ParseExtensions(".mp4 .mkv .avi .mov .wmv .webm .m4v"), Target = @"{Vidéos}\{Année}" },
        new() { Name = "Musique", Extensions = ParseExtensions(".mp3 .flac .wav .aac .m4a .ogg .wma"), Target = @"{Musique}" },
        new() { Name = "Installeurs", Extensions = ParseExtensions(".exe .msi .msix .appx"), Target = @"{Téléchargements}\Installeurs" },
        new() { Name = "Archives", Extensions = ParseExtensions(".zip .rar .7z .tar .gz .iso"), Target = @"{Téléchargements}\Archives" },
    };
}

public sealed class RuleStore
{
    private readonly string _path;
    public RuleStore(string? path = null) => _path = path ?? AppPaths.Rules;

    public List<SortRule> Load() => JsonStore.Load<List<SortRule>>(_path) ?? SortRule.Defaults();

    public void Save(IEnumerable<SortRule> rules) => JsonStore.Save(_path, rules.ToList());
}
