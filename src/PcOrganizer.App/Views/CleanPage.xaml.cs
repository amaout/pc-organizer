using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Cleaning;
using PcOrganizer.Core.Models;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Views;

public sealed partial class CleanPage : Page
{
    public CleanViewModel VM { get; } = new();

    public CleanPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await VM.AnalyzeAsync();
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e)
    {
        Info.IsOpen = false;
        await VM.AnalyzeAsync();
    }

    private async void Clean_Click(object sender, RoutedEventArgs e)
    {
        var selected = VM.Selected();
        if (selected.Count == 0) return;

        var lines = selected.Select(s => $"• {s.Name} ({s.SizeText})");
        bool hasIrreversible = selected.Any(s => s.Irreversible);
        string message = string.Join("\n", lines) + "\n\n" +
            (hasIrreversible
                ? "Attention : les éléments marqués « définitif » ne pourront pas être annulés."
                : "Les fichiers vont à la Corbeille : tu pourras les restaurer depuis le Journal.");
        if (!await Ui.ConfirmAsync(XamlRoot, "Lancer le nettoyage ?", message, "Nettoyer", danger: hasIrreversible)) return;

        VM.IsBusy = true;
        VM.Refresh();
        var results = new List<string>();
        try
        {
            // 1. Fichiers → Corbeille (annulable)
            var plan = selected.Where(s => s.Category.Kind == CleanKind.Files)
                .SelectMany(s => s.Category.Files.Select(f => new PlannedAction(ActionKind.Recycle, f.Path, null, f.Size, s.Name)))
                .ToList();
            if (plan.Count > 0)
            {
                VM.Status = $"Envoi de {Format.Number(plan.Count)} fichiers à la Corbeille…";
                var report = await Services.Executor.ExecuteAsync("Nettoyage : " + string.Join(", ", selected.Where(s => s.Category.Kind == CleanKind.Files).Select(s => s.Name)), plan);
                results.Add($"{Format.Bytes(report.BytesProcessed)} envoyés à la Corbeille");
                if (report.Failed > 0) results.Add($"{Format.Number(report.Failed)} fichiers en cours d'utilisation laissés en place");
            }

            // 2. Vidage de la Corbeille (définitif)
            var bin = selected.FirstOrDefault(s => s.Category.Kind == CleanKind.EmptyRecycleBin);
            if (bin is not null)
            {
                VM.Status = "Vidage de la Corbeille…";
                long size = bin.Category.Size;
                await Task.Run(() => WindowsRecycleBin.Instance.Empty());
                Services.Executor.LogIrreversible("Corbeille vidée", size);
                results.Add($"Corbeille vidée ({Format.Bytes(size)})");
            }

            // 3. Windows Update (admin, DISM)
            if (selected.Any(s => s.Category.Kind == CleanKind.WindowsUpdate))
            {
                if (CleanerService.StartWindowsUpdateCleanup())
                {
                    Services.Executor.LogIrreversible("Nettoyage Windows Update lancé (DISM)", 0);
                    results.Add("Nettoyage Windows Update lancé dans une fenêtre séparée (quelques minutes)");
                }
                else results.Add("Nettoyage Windows Update annulé (autorisation administrateur refusée)");
            }

            Info.Severity = InfoBarSeverity.Success;
            Info.Title = "Nettoyage terminé";
            Info.Message = string.Join(" · ", results);
            Info.IsOpen = true;
        }
        finally
        {
            VM.IsBusy = false;
        }
        await VM.AnalyzeAsync();
    }
}
