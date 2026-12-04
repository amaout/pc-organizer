using System.Runtime.InteropServices;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Helpers;

/// <summary>Écrit les erreurs dans %LOCALAPPDATA%\PcOrganizer\crash.log et prévient l'utilisateur.</summary>
public static class CrashLog
{
    public static string Path => System.IO.Path.Combine(AppPaths.DataDir, "crash.log");

    public static void Write(string where, Exception? ex)
    {
        try
        {
            Directory.CreateDirectory(AppPaths.DataDir);
            File.AppendAllText(Path,
                $"===== {DateTime.Now:yyyy-MM-dd HH:mm:ss} · {where} · v{typeof(CrashLog).Assembly.GetName().Version}\n{ex}\n\n");
        }
        catch { }
    }

    /// <summary>Erreur fatale : on l'écrit puis on l'affiche dans une boîte de dialogue Windows.</summary>
    public static void Fatal(string where, Exception ex)
    {
        Write(where, ex);
        if (Environment.GetEnvironmentVariable("PCORG_SMOKE") == "1") return; // test automatique : pas de fenêtre bloquante
        try
        {
            MessageBoxW(IntPtr.Zero,
                $"PC Organizer n'a pas pu démarrer.\n\n{ex.GetType().Name} : {ex.Message}\n\nDétails enregistrés dans :\n{Path}",
                "PC Organizer", 0x10);
        }
        catch { }
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
}
