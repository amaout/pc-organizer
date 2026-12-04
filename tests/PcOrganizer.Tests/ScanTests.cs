using PcOrganizer.Core.Scan;

namespace PcOrganizer.Tests;

public class ScanTests
{
    [Fact]
    public async Task Les_doublons_renommes_sont_trouves_et_les_differents_ignores()
    {
        using var dir = new TempDir();
        string content = new string('A', 300_000);
        dir.File(@"a\vacances.mp4", content);
        dir.File(@"b\copie de vacances.mp4", content);
        dir.File(@"c\autre.mp4", new string('A', 299_999) + "B"); // même taille, contenu différent
        dir.File(@"d\petit.txt", "abc");
        dir.File(@"e\petit-copie.txt", "abc"); // trop petit, ignoré

        var finder = new DuplicateFinder { MinSize = 1024 };
        var groups = await finder.FindAsync(new[] { dir.Path });

        var group = Assert.Single(groups);
        Assert.Equal(2, group.Files.Count);
        Assert.Equal(300_000, group.Wasted);
        Assert.All(group.Files, f => Assert.Contains("vacances", f.Path));
    }

    [Fact]
    public async Task DiskScanner_additionne_les_tailles()
    {
        using var dir = new TempDir();
        dir.File(@"gros\a.bin", new string('x', 5000));
        dir.File(@"gros\sous\b.bin", new string('x', 3000));
        dir.File(@"petit\c.bin", new string('x', 100));
        dir.File("racine.bin", new string('x', 10));

        var root = await new DiskScanner().ScanAsync(dir.Path);

        Assert.Equal(8110, root.Size);
        Assert.Equal(4, root.FileCount);
        Assert.Equal("gros", root.Children[0].Name);
        Assert.Equal(8000, root.Children[0].Size);
        Assert.Contains(root.Children, c => c.IsFilesBlock && c.Size == 10);
    }

    [Fact]
    public void Treemap_remplit_toute_la_surface_sans_deborder()
    {
        var items = new List<(string Item, double Value)> { ("a", 60), ("b", 25), ("c", 10), ("d", 5) };
        var rects = Treemap.Layout(items, 0, 0, 400, 300);

        Assert.Equal(4, rects.Count);
        double area = rects.Sum(r => r.Width * r.Height);
        Assert.InRange(area, 400 * 300 - 1, 400 * 300 + 1);
        Assert.All(rects, r =>
        {
            Assert.InRange(r.X, -0.01, 400.01);
            Assert.InRange(r.Y, -0.01, 300.01);
            Assert.True(r.X + r.Width <= 400.01);
            Assert.True(r.Y + r.Height <= 300.01);
        });
        var a = rects.Single(r => r.Item == "a");
        Assert.InRange(a.Width * a.Height, 0.6 * 120000 - 1, 0.6 * 120000 + 1);
    }

    [Fact]
    public void Treemap_ignore_les_valeurs_nulles()
    {
        var rects = Treemap.Layout(new List<(string Item, double Value)> { ("a", 0), ("b", 10) }, 0, 0, 100, 100);
        Assert.Single(rects);
    }
}
