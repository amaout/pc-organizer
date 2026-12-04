using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Startup;
using PcOrganizer.Core.Util;

namespace PcOrganizer.Tests;

public class PlatformTests
{
    [Fact]
    public void Fichier_I_de_la_corbeille_relu_correctement()
    {
        var when = new DateTime(2026, 12, 4, 10, 0, 0, DateTimeKind.Utc);
        var data = RecycleInfoFile.Build(@"C:\Users\Youssef\Downloads\film.mkv", 123456, when);
        var meta = RecycleInfoFile.Parse(data);

        Assert.NotNull(meta);
        Assert.Equal(@"C:\Users\Youssef\Downloads\film.mkv", meta!.Value.OriginalPath);
        Assert.Equal(123456, meta.Value.Size);
        Assert.Equal(when.ToFileTimeUtc(), meta.Value.DeletedFileTime);
    }

    [Theory]
    [InlineData(new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 0x06, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 0x03, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8 }, false)]
    public void StartupApproved_octet_pair_ou_impair(byte[] value, bool enabled) =>
        Assert.Equal(enabled, StartupManager.IsApprovedEnabled(value));

    [Fact]
    public void StartupApproved_ecrit_une_valeur_coherente()
    {
        Assert.True(StartupManager.IsApprovedEnabled(StartupManager.BuildApprovedValue(true, DateTime.UtcNow)));
        var off = StartupManager.BuildApprovedValue(false, DateTime.UtcNow);
        Assert.False(StartupManager.IsApprovedEnabled(off));
        Assert.Equal(12, off.Length);
    }

    [Theory]
    [InlineData("\"C:\\Program Files\\Steam\\steam.exe\" -silent", "C:\\Program Files\\Steam\\steam.exe")]
    [InlineData("C:\\Tools\\app.exe --tray", "C:\\Tools\\app.exe")]
    [InlineData("", null)]
    public void Chemin_exe_extrait_de_la_commande(string command, string? expected) =>
        Assert.Equal(expected, StartupManager.ExtractExe(command));

    [Fact]
    public void MakeUnique_ajoute_un_numero()
    {
        var taken = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { @"C:\a\x.txt", @"C:\a\x (2).txt" };
        Assert.Equal(@"C:\a\x (3).txt", PathUtil.MakeUnique(@"C:\a\x.txt", taken.Contains));
        Assert.Equal(@"C:\a\y.txt", PathUtil.MakeUnique(@"C:\a\y.txt", taken.Contains));
    }

    [Theory]
    [InlineData(0, "0 o")]
    [InlineData(1536, "1,5 Ko")]
    [InlineData(5L * 1024 * 1024 * 1024, "5 Go")]
    [InlineData(150L * 1024 * 1024, "150 Mo")]
    public void Format_des_tailles_en_francais(long bytes, string expected) =>
        Assert.Equal(expected, Format.Bytes(bytes));
}
