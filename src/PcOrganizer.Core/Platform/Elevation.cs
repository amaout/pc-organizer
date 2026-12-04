using System.Diagnostics;
using System.Security.Principal;

namespace PcOrganizer.Core.Platform;

/// <summary>Droits administrateur « à la demande ».</summary>
public static class Elevation
{
    public static bool IsElevated
    {
        get
        {
            try
            {
                using var id = WindowsIdentity.GetCurrent();
                return new WindowsPrincipal(id).IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }

    /// <summary>Relance l'application en administrateur (invite UAC). Renvoie false si l'utilisateur refuse.</summary>
    public static bool RestartElevated(string arguments)
    {
        string? exe = Environment.ProcessPath;
        if (exe is null) return false;
        return RunElevated(exe, arguments, wait: false) is not null;
    }

    /// <summary>Lance un programme avec l'invite UAC. Null si refusé.</summary>
    public static Process? RunElevated(string file, string arguments, bool wait)
    {
        try
        {
            var p = Process.Start(new ProcessStartInfo(file, arguments)
            {
                UseShellExecute = true,
                Verb = "runas",
            });
            if (wait) p?.WaitForExit();
            return p;
        }
        catch (System.ComponentModel.Win32Exception)
        {
            return null; // UAC refusé
        }
    }
}
