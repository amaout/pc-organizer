using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Views;

public sealed partial class DuplicatesPage : Page
{
    public DuplicatesViewModel VM { get; } = new();

    public DuplicatesPage()
    {
        InitializeComponent();
        NavigationCacheMode = Microsoft.UI.Xaml.Navigation.NavigationCacheMode.Enabled; // garde les résultats
    }

    private async void Scan_Click(object sender, RoutedEventArgs e)
    {
        Info.IsOpen = false;
        await VM.ScanAsync();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => VM.Cancel();

    private async void AddRoot_Click(object sender, RoutedEventArgs e)
    {
        string? folder = await Ui.PickFolderAsync();
        if (folder is null || VM.Roots.Contains(folder, StringComparer.OrdinalIgnoreCase)) return;
        VM.Roots.Add(folder);
        VM.SaveRoots();
    }

    private void RemoveRoot_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path })
        {
            VM.Roots.Remove(path);
            VM.SaveRoots();
        }
    }

    private void Reveal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) Ui.Reveal(path);
    }

    private async void Recycle_Click(object sender, RoutedEventArgs e)
    {
        var plan = VM.BuildPlan();
        if (plan.Count == 0) return;
        long bytes = plan.Sum(a => a.Size);

        bool ok = await Ui.ConfirmAsync(XamlRoot, "Envoyer les doublons à la Corbeille ?",
            $"{Format.Count(plan.Count, "fichier", "fichiers")} ({Format.Bytes(bytes)}) vont aller à la Corbeille. " +
            "Un exemplaire de chaque fichier est conservé. Tu pourras tout restaurer depuis le Journal.",
            "Envoyer à la Corbeille");
        if (!ok) return;

        var report = await Services.Executor.ExecuteAsync($"Doublons : {Format.Count(plan.Count, "fichier", "fichiers")} à la Corbeille", plan);
        VM.RemoveDone(report.Outcomes.Where(o => o.Success).Select(o => o.Action.Source));

        Info.Severity = report.Failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning;
        Info.Title = Services.Summary(report, "fichiers envoyés à la Corbeille") + $" {Format.Bytes(report.BytesProcessed)} libérés.";
        Info.Message = report.Failed > 0 ? "Certains fichiers sont ouverts dans un programme : ferme-le puis réessaie." : "";
        Info.IsOpen = true;
    }
}
