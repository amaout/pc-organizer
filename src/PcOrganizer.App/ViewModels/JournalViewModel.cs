using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using PcOrganizer.Core.Journal;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.ViewModels;

public sealed class JournalRow
{
    public JournalBatch Batch { get; init; } = null!;
    public string Key => Batch.Id.ToString();
    public string Title => Batch.Title;
    public string When => Format.When(Batch.When);
    public string Detail
    {
        get
        {
            string text = Format.Count(Batch.Entries.Count, "élément", "éléments");
            if (Batch.TotalSize > 0) text += " · " + Format.Bytes(Batch.TotalSize);
            return text;
        }
    }
    public string Status => Batch.Undone ? "Annulé" : Batch.Undoable ? "" : "Non annulable";
    public bool CanUndo => Batch.Undoable && !Batch.Undone;
}

public sealed partial class JournalViewModel : ObservableObject
{
    public ObservableCollection<JournalRow> Rows { get; } = new();

    [ObservableProperty] private bool _isEmpty;

    public void Load()
    {
        Rows.Clear();
        foreach (var b in Services.Journal.Batches) Rows.Add(new JournalRow { Batch = b });
        IsEmpty = Rows.Count == 0;
    }
}
