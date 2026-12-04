using System.Globalization;

namespace PcOrganizer.Core.Util;

public static class Format
{
    private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
    private static readonly string[] Units = { "o", "Ko", "Mo", "Go", "To" };

    /// <summary>Taille lisible en français : 1,2 Go, 340 Mo…</summary>
    public static string Bytes(long bytes)
    {
        if (bytes < 0) bytes = 0;
        double value = bytes;
        int unit = 0;
        while (value >= 1024 && unit < Units.Length - 1)
        {
            value /= 1024;
            unit++;
        }
        string pattern = unit == 0 || value >= 100 ? "0" : "0.#";
        return value.ToString(pattern, Fr) + " " + Units[unit];
    }

    public static string Count(int n, string singular, string plural) =>
        n.ToString("N0", Fr) + " " + (n > 1 ? plural : singular);

    public static string Number(long n) => n.ToString("N0", Fr);

    public static string When(DateTime local)
    {
        var today = DateTime.Today;
        if (local.Date == today) return "Aujourd'hui " + local.ToString("HH:mm", Fr);
        if (local.Date == today.AddDays(-1)) return "Hier " + local.ToString("HH:mm", Fr);
        return local.ToString("dd/MM/yyyy HH:mm", Fr);
    }
}
