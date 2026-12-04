using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Startup;
using PcOrganizer.Core.Util;

namespace PcOrganizer.Core.Journal;

/// <summary>
/// Exécute un plan validé par l'utilisateur, l'inscrit au journal, et sait l'annuler.
/// </summary>
public sealed class PlanExecutor
{
    private readonly ActionJournal _journal;
    private readonly IRecycleBin _bin;
    private readonly IStartupToggler _startup;

    public PlanExecutor(ActionJournal journal, IRecycleBin? bin = null, IStartupToggler? startup = null)
    {
        _journal = journal;
        _bin = bin ?? WindowsRecycleBin.Instance;
        _startup = startup ?? new StartupManager();
    }

    public Task<ExecutionReport> ExecuteAsync(string title, IReadOnlyList<PlannedAction> plan,
        IProgress<double>? progress = null, CancellationToken ct = default) =>
        Task.Run(() => Execute(title, plan, progress, ct), ct);

    public ExecutionReport Execute(string title, IReadOnlyList<PlannedAction> plan,
        IProgress<double>? progress = null, CancellationToken ct = default)
    {
        var report = new ExecutionReport();
        int done = 0;

        // Les envois à la Corbeille sont groupés (beaucoup plus rapide).
        var recycle = plan.Where(a => a.Kind == ActionKind.Recycle).ToList();
        if (recycle.Count > 0)
        {
            var gone = new HashSet<string>(_bin.Send(recycle.Select(a => a.Source).ToList()), StringComparer.OrdinalIgnoreCase);
            foreach (var a in recycle)
            {
                bool ok = gone.Contains(a.Source);
                report.Outcomes.Add(new ActionOutcome(a, ok, null, ok ? null : "Fichier utilisé par un programme ou introuvable."));
            }
            done += recycle.Count;
            progress?.Report(done * 100.0 / plan.Count);
        }

        foreach (var action in plan.Where(a => a.Kind != ActionKind.Recycle))
        {
            if (ct.IsCancellationRequested) break;
            report.Outcomes.Add(Run(action));
            done++;
            progress?.Report(done * 100.0 / plan.Count);
        }

        var batch = new JournalBatch
        {
            Title = title,
            Entries = report.Outcomes.Where(o => o.Success)
                .Select(o => new JournalEntry { Action = o.Action, FinalDestination = o.FinalDestination })
                .ToList(),
        };
        if (batch.Entries.Count > 0)
        {
            _journal.Add(batch);
            report.BatchId = batch.Id;
        }
        return report;
    }

    /// <summary>Inscrit au journal une action non annulable (vidage de Corbeille, DISM…).</summary>
    public void LogIrreversible(string title, long size)
    {
        _journal.Add(new JournalBatch
        {
            Title = title,
            Undoable = false,
            Entries = { new JournalEntry { Action = new PlannedAction(ActionKind.Recycle, "-", null, size, "Non annulable") } },
        });
    }

    private ActionOutcome Run(PlannedAction a)
    {
        try
        {
            switch (a.Kind)
            {
                case ActionKind.Move:
                {
                    if (a.Destination is null) return new(a, false, null, "Destination manquante.");
                    if (!File.Exists(a.Source)) return new(a, false, null, "Fichier introuvable.");
                    string dest = PathUtil.MakeUnique(a.Destination);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Move(a.Source, dest);
                    return new(a, true, dest);
                }
                case ActionKind.DisableStartup:
                    _startup.SetEnabled(a.Source, false);
                    return new(a, true);
                case ActionKind.EnableStartup:
                    _startup.SetEnabled(a.Source, true);
                    return new(a, true);
                case ActionKind.Recycle:
                {
                    var gone = _bin.Send(new[] { a.Source });
                    return gone.Count == 1 ? new(a, true) : new(a, false, null, "Impossible d'envoyer à la Corbeille.");
                }
                default:
                    return new(a, false, null, "Action inconnue.");
            }
        }
        catch (UnauthorizedAccessException)
        {
            return new(a, false, null, "Accès refusé (droits administrateur nécessaires ?).");
        }
        catch (Exception ex)
        {
            return new(a, false, null, ex.Message);
        }
    }

    /// <summary>Annule un lot : remet les fichiers à leur place, restaure depuis la Corbeille, réactive les programmes.</summary>
    public Task<ExecutionReport> UndoAsync(Guid batchId, IProgress<double>? progress = null) =>
        Task.Run(() => Undo(batchId, progress));

    public ExecutionReport Undo(Guid batchId, IProgress<double>? progress = null)
    {
        var report = new ExecutionReport();
        var batch = _journal.Find(batchId);
        if (batch is null || !batch.Undoable || batch.Undone) return report;

        var entries = batch.Entries.Where(e => !e.Undone).Reverse().ToList();
        int done = 0;
        foreach (var e in entries)
        {
            var outcome = UndoOne(e);
            report.Outcomes.Add(outcome);
            if (outcome.Success) e.Undone = true;
            progress?.Report(++done * 100.0 / entries.Count);
        }
        batch.Undone = batch.Entries.All(e => e.Undone);
        _journal.Update(batch);
        return report;
    }

    private ActionOutcome UndoOne(JournalEntry e)
    {
        var a = e.Action;
        try
        {
            switch (a.Kind)
            {
                case ActionKind.Move:
                {
                    string? current = e.FinalDestination ?? a.Destination;
                    if (current is null || !File.Exists(current)) return new(a, false, null, "Le fichier n'est plus à l'emplacement de destination.");
                    if (File.Exists(a.Source)) return new(a, false, null, "Un fichier existe déjà à l'emplacement d'origine.");
                    Directory.CreateDirectory(Path.GetDirectoryName(a.Source)!);
                    File.Move(current, a.Source);
                    return new(a, true, a.Source);
                }
                case ActionKind.Recycle:
                    return _bin.TryRestore(a.Source, out var err) ? new(a, true, a.Source) : new(a, false, null, err);
                case ActionKind.DisableStartup:
                    _startup.SetEnabled(a.Source, true);
                    return new(a, true);
                case ActionKind.EnableStartup:
                    _startup.SetEnabled(a.Source, false);
                    return new(a, true);
                default:
                    return new(a, false, null, "Action inconnue.");
            }
        }
        catch (Exception ex)
        {
            return new(a, false, null, ex.Message);
        }
    }
}
