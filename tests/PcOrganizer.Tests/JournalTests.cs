using PcOrganizer.Core.Journal;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Startup;

namespace PcOrganizer.Tests;

/// <summary>Corbeille simulée : les fichiers sont déplacés dans un dossier « bin ».</summary>
internal sealed class FakeRecycleBin : IRecycleBin
{
    private readonly string _bin;
    private readonly Dictionary<string, string> _items = new(StringComparer.OrdinalIgnoreCase);

    public FakeRecycleBin(string bin)
    {
        _bin = bin;
        Directory.CreateDirectory(bin);
    }

    public IReadOnlyList<string> Send(IReadOnlyList<string> paths)
    {
        var gone = new List<string>();
        foreach (var p in paths.Where(File.Exists))
        {
            string dest = Path.Combine(_bin, Guid.NewGuid().ToString("N"));
            File.Move(p, dest);
            _items[p] = dest;
            gone.Add(p);
        }
        return gone;
    }

    public bool TryRestore(string originalPath, out string? error)
    {
        error = null;
        if (!_items.Remove(originalPath, out var stored)) { error = "absent"; return false; }
        File.Move(stored, originalPath);
        return true;
    }

    public (long Bytes, long Items) Query() => (0, _items.Count);
    public void Empty() => _items.Clear();
}

internal sealed class FakeStartup : IStartupToggler
{
    public Dictionary<string, bool> State { get; } = new();
    public void SetEnabled(string id, bool enabled) => State[id] = enabled;
}

public class JournalTests
{
    [Fact]
    public void Deplacer_puis_annuler_remet_le_fichier_en_place()
    {
        using var dir = new TempDir();
        string src = dir.File(@"Downloads\rapport.pdf", "contenu");
        string dest = Path.Combine(dir.Path, @"Documents\PDF\rapport.pdf");
        var journal = new ActionJournal(Path.Combine(dir.Path, "journal.json"));
        var exec = new PlanExecutor(journal, new FakeRecycleBin(dir.Sub("bin")), new FakeStartup());

        var report = exec.Execute("Tri", new[] { new PlannedAction(ActionKind.Move, src, dest, 7) });

        Assert.Equal(1, report.Succeeded);
        Assert.False(File.Exists(src));
        Assert.True(File.Exists(dest));

        var undo = exec.Undo(report.BatchId!.Value);

        Assert.Equal(1, undo.Succeeded);
        Assert.True(File.Exists(src));
        Assert.False(File.Exists(dest));
        Assert.True(journal.Find(report.BatchId.Value)!.Undone);
    }

    [Fact]
    public void Corbeille_puis_annuler_restaure_le_fichier()
    {
        using var dir = new TempDir();
        string f = dir.File(@"Bureau\doublon.mp4", "video");
        var journal = new ActionJournal(Path.Combine(dir.Path, "journal.json"));
        var exec = new PlanExecutor(journal, new FakeRecycleBin(dir.Sub("bin")), new FakeStartup());

        var report = exec.Execute("Doublons", new[] { new PlannedAction(ActionKind.Recycle, f, null, 5) });
        Assert.False(File.Exists(f));

        exec.Undo(report.BatchId!.Value);
        Assert.True(File.Exists(f));
        Assert.Equal("video", File.ReadAllText(f));
    }

    [Fact]
    public void Annuler_une_desactivation_reactive_le_programme()
    {
        using var dir = new TempDir();
        var startup = new FakeStartup();
        var journal = new ActionJournal(Path.Combine(dir.Path, "journal.json"));
        var exec = new PlanExecutor(journal, new FakeRecycleBin(dir.Sub("bin")), startup);

        var report = exec.Execute("Démarrage", new[] { new PlannedAction(ActionKind.DisableStartup, "HKCU|Run|Steam") });
        Assert.False(startup.State["HKCU|Run|Steam"]);

        exec.Undo(report.BatchId!.Value);
        Assert.True(startup.State["HKCU|Run|Steam"]);
    }

    [Fact]
    public void Le_journal_est_relu_apres_redemarrage()
    {
        using var dir = new TempDir();
        string path = Path.Combine(dir.Path, "journal.json");
        string src = dir.File("a.txt");
        var exec = new PlanExecutor(new ActionJournal(path), new FakeRecycleBin(dir.Sub("bin")), new FakeStartup());
        var report = exec.Execute("Tri", new[] { new PlannedAction(ActionKind.Move, src, Path.Combine(dir.Path, @"X\a.txt"), 1) });

        var reloaded = new ActionJournal(path);
        var batch = Assert.Single(reloaded.Batches);
        Assert.Equal(report.BatchId, batch.Id);
        Assert.Equal(ActionKind.Move, batch.Entries[0].Action.Kind);
        Assert.Equal(src, batch.Entries[0].Action.Source);

        // Et l'annulation marche avec le journal relu.
        var exec2 = new PlanExecutor(reloaded, new FakeRecycleBin(dir.Sub("bin2")), new FakeStartup());
        Assert.Equal(1, exec2.Undo(batch.Id).Succeeded);
        Assert.True(File.Exists(src));
    }

    [Fact]
    public void Un_fichier_introuvable_est_signale_sans_planter()
    {
        using var dir = new TempDir();
        var exec = new PlanExecutor(new ActionJournal(Path.Combine(dir.Path, "j.json")), new FakeRecycleBin(dir.Sub("bin")), new FakeStartup());
        var report = exec.Execute("Tri", new[] { new PlannedAction(ActionKind.Move, Path.Combine(dir.Path, "absent.txt"), Path.Combine(dir.Path, "x.txt")) });
        Assert.Equal(1, report.Failed);
        Assert.Null(report.BatchId);
    }
}
