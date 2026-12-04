namespace PcOrganizer.Core.Models;

/// <summary>Type d'action qu'on peut prévisualiser, exécuter puis annuler.</summary>
public enum ActionKind
{
    /// <summary>Déplacer un fichier de Source vers Destination.</summary>
    Move = 0,
    /// <summary>Envoyer Source à la Corbeille.</summary>
    Recycle = 1,
    /// <summary>Désactiver un programme au démarrage (Source = identifiant StartupItem).</summary>
    DisableStartup = 2,
    /// <summary>Réactiver un programme au démarrage (Source = identifiant StartupItem).</summary>
    EnableStartup = 3,
}

/// <summary>Une action unitaire du plan présenté à l'utilisateur avant validation.</summary>
public sealed record PlannedAction(
    ActionKind Kind,
    string Source,
    string? Destination = null,
    long Size = 0,
    string? Detail = null);

/// <summary>Résultat d'une action exécutée (ou annulée).</summary>
public sealed record ActionOutcome(
    PlannedAction Action,
    bool Success,
    string? FinalDestination = null,
    string? Error = null);

/// <summary>Bilan d'un lot d'actions.</summary>
public sealed class ExecutionReport
{
    public List<ActionOutcome> Outcomes { get; } = new();
    public int Succeeded => Outcomes.Count(o => o.Success);
    public int Failed => Outcomes.Count(o => !o.Success);
    public long BytesProcessed => Outcomes.Where(o => o.Success).Sum(o => o.Action.Size);
    public Guid? BatchId { get; set; }
}
