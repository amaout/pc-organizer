using System.Collections.Concurrent;

namespace PcOrganizer.Core.Rules;

/// <summary>
/// Surveille les dossiers (premier niveau) et signale les nouveaux fichiers terminés.
/// Ne déplace rien lui-même : l'utilisateur valide toujours l'aperçu.
/// </summary>
public sealed class FolderWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = new();
    private readonly ConcurrentDictionary<string, DateTime> _pending = new(StringComparer.OrdinalIgnoreCase);
    private readonly Timer _timer;
    private readonly TimeSpan _settle;

    /// <summary>Déclenché (sur un thread du pool) quand un fichier est arrivé et n'est plus en cours d'écriture.</summary>
    public event EventHandler<string>? FileArrived;

    public FolderWatcher(TimeSpan? settle = null)
    {
        _settle = settle ?? TimeSpan.FromSeconds(3);
        _timer = new Timer(_ => Flush(), null, Timeout.Infinite, Timeout.Infinite);
    }

    public bool IsRunning => _watchers.Count > 0;

    public void Start(IEnumerable<string> folders)
    {
        Stop();
        foreach (var folder in folders.Where(Directory.Exists))
        {
            try
            {
                var w = new FileSystemWatcher(folder)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                    InternalBufferSize = 64 * 1024,
                };
                w.Created += (_, e) => Touch(e.FullPath);
                w.Renamed += (_, e) => Touch(e.FullPath);
                w.Changed += (_, e) => { if (_pending.ContainsKey(e.FullPath)) Touch(e.FullPath); };
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
            }
            catch { /* dossier inaccessible : ignoré */ }
        }
        _timer.Change(1000, 1000);
    }

    public void Stop()
    {
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        foreach (var w in _watchers) w.Dispose();
        _watchers.Clear();
        _pending.Clear();
    }

    private void Touch(string path)
    {
        if (RuleEngine.PartialExtensions.Contains(Path.GetExtension(path))) return;
        _pending[path] = DateTime.UtcNow;
    }

    private void Flush()
    {
        var now = DateTime.UtcNow;
        foreach (var (path, last) in _pending.ToArray())
        {
            if (now - last < _settle) continue;
            if (!File.Exists(path)) { _pending.TryRemove(path, out _); continue; }
            if (!IsReady(path)) { _pending[path] = now; continue; }
            if (_pending.TryRemove(path, out _)) FileArrived?.Invoke(this, path);
        }
    }

    private static bool IsReady(string path)
    {
        try
        {
            using var _ = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return true;
        }
        catch { return false; }
    }

    public void Dispose()
    {
        Stop();
        _timer.Dispose();
    }
}
