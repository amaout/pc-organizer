using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Rules;

namespace PcOrganizer.Tests;

public class RuleEngineTests
{
    private static (RuleEngine Engine, TempDir Dir) Create()
    {
        var dir = new TempDir();
        var folders = new DictionaryFolderResolver(new()
        {
            ["Documents"] = Path.Combine(dir.Path, "Documents"),
            ["Images"] = Path.Combine(dir.Path, "Images"),
            ["Téléchargements"] = Path.Combine(dir.Path, "Downloads"),
        });
        var rules = new List<SortRule>
        {
            new() { Name = "PDF", Extensions = SortRule.ParseExtensions("pdf"), Target = @"{Documents}\PDF" },
            new() { Name = "Images", Extensions = SortRule.ParseExtensions(".JPG .png"), Target = @"{Images}\{Année}\{Mois}" },
            new() { Name = "Inconnu", Extensions = SortRule.ParseExtensions(".xyz"), Target = @"{Nimporte}\Quoi" },
        };
        return (new RuleEngine(rules, folders), dir);
    }

    [Fact]
    public void Match_ignore_la_casse_et_le_point()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        Assert.Equal("Images", engine.Match(@"C:\x\photo.jpg")?.Name);
        Assert.Equal("PDF", engine.Match(@"C:\x\FACTURE.PDF")?.Name);
        Assert.Null(engine.Match(@"C:\x\notes.md"));
    }

    [Fact]
    public void Les_telechargements_en_cours_ne_sont_jamais_touches()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        Assert.Null(engine.Match(@"C:\x\video.mp4.crdownload"));
        Assert.Null(engine.Match(@"C:\x\film.part"));
    }

    [Fact]
    public void Les_jetons_annee_et_mois_sont_remplaces()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        string? target = engine.ResolveTarget(@"C:\x\photo.png", new DateTime(2026, 3, 9));
        Assert.Equal(Path.Combine(dir.Path, "Images", "2026", "03"), target);
    }

    [Fact]
    public void Un_jeton_inconnu_donne_null()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        Assert.Null(engine.ResolveTarget(@"C:\x\a.xyz", DateTime.Now));
    }

    [Fact]
    public void BuildPlan_renomme_en_cas_de_conflit_et_ignore_les_fichiers_deja_ranges()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        string a = dir.File(@"Downloads\facture.pdf");
        dir.File(@"Documents\PDF\facture.pdf"); // déjà présent à destination
        string deja = dir.File(@"Documents\PDF\autre.pdf");

        var plan = engine.BuildPlan(new[] { a, deja });

        var action = Assert.Single(plan);
        Assert.Equal(ActionKind.Move, action.Kind);
        Assert.Equal(a, action.Source);
        Assert.Equal(Path.Combine(dir.Path, "Documents", "PDF", "facture (2).pdf"), action.Destination);
        Assert.StartsWith("Renommé", action.Detail);
    }

    [Fact]
    public void BuildPlan_ne_donne_pas_deux_fois_la_meme_destination()
    {
        var (engine, dir) = Create();
        using var _ = dir;
        string a = dir.File(@"Downloads\scan.pdf");
        string b = dir.File(@"Bureau\scan.pdf");

        var plan = engine.BuildPlan(new[] { a, b });

        Assert.Equal(2, plan.Count);
        Assert.NotEqual(plan[0].Destination, plan[1].Destination);
    }

    [Fact]
    public void ParseExtensions_accepte_virgules_espaces_et_doublons()
    {
        var list = SortRule.ParseExtensions("pdf, .DOCX;docx  txt");
        Assert.Equal(new[] { ".pdf", ".docx", ".txt" }, list);
    }
}
