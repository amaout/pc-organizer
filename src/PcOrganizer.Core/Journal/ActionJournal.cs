using PcOrganizer.Core.Models;
using PcOrganizer.Core.Util;

namespace PcOrganizer.Core.Journal;

public sealed class JournalEntry
{
    public PlannedAction Action { get; set; } = new(ActionKind.Move, "");
    public string? FinalDestination { get; set; }
    public bool Undone { get; set; }
}

public sealed class JournalBatch
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime When { get; set; } = DateTime.Now;
    public string Title { get; set; } = "";
    public bool Undoable { get; set; } = true;
    public bool Undone { get; set; }
    public List<JournalEntry> Entries { get; set; } = new();
    public long TotalSize => Entries.Sum(e => e.Action.Size);
}

/// <summary>Historique de toutes les actions, enregistré dans %LOCALAPPDATA%\PcOrganizer\journal.json.</summary>
public sealed class ActionJournal
{
    private readonly string _path;
    private readonly object _lock = new();
    private List<JournalBatch> _batches;

    public int MaxBatches { get; init; } = 300;

    public event EventHandler? Changed;

    public ActionJournal(string? path = null)
    {
        _path = path ?? AppPaths.Journal;
        _batches = JsonStore.Load<List<JournalBatch>>(_path) ?? new();
    }

    public IReadOnlyList<JournalBatch> Batches
    {
        get { lock (_lock) return _batches.OrderByDescending(b => b.When).ToList(); }
    }

    public JournalBatch? Find(Guid id)
    {
        lock (_lock) return _batches.FirstOrDefault(b => b.Id == id);
    }

    public void Add(JournalBatch batch)
    {
        lock (_lock)
        {
            _batches.Add(batch);
            if (_batches.Count > MaxBatches)
                _batches = _batches.OrderByDescending(b => b.When).Take(MaxBatches).ToList();
            Save();
        }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Update(JournalBatch batch)
    {
        lock (_lock) Save();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Save()
    {
        try { JsonStore.Save(_path, _batches); } catch { /* disque plein, etc. */ }
    }
}
