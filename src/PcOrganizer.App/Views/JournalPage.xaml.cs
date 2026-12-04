using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Views;

public sealed partial class JournalPage : Page
{
    public JournalViewModel VM { get; } = new();

    public JournalPage() => InitializeComponent();

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        VM.Load();
    }

    private async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string key } || !Guid.TryParse(key, out var id)) return;
        var batch = Services.Journal.Find(id);
        if (batch is null) return;

        bool ok = await Ui.ConfirmAsync(XamlRoot, "Annuler cette action ?",
            $"« {batch.Title} »\n{Format.Count(batch.Entries.Count, "élément sera remis", "éléments seront remis")} comme avant.",
            "Annuler l'action");
        if (!ok) return;

        var report = await Services.Executor.UndoAsync(id);
        Info.Severity = report.Failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        Info.Title = Services.Summary(report, "éléments restaurés");
        Info.Message = report.Outcomes.FirstOrDefault(o => !o.Success)?.Error ?? "";
        Info.IsOpen = true;
        VM.Load();
    }
}
