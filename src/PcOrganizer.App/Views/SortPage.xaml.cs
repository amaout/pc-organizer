using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Platform;
using PcOrganizer.Core.Rules;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Views;

public sealed partial class SortPage : Page
{
    public SortViewModel VM { get; } = new();

    public SortPage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        VM.LoadRules();
        await VM.AnalyzeAsync();
    }

    private async void Analyze_Click(object sender, RoutedEventArgs e) => await VM.AnalyzeAsync();

    private void SelectAll_Click(object sender, RoutedEventArgs e) => VM.SelectAll(true);

    private void SelectNone_Click(object sender, RoutedEventArgs e) => VM.SelectAll(false);

    private async void Validate_Click(object sender, RoutedEventArgs e)
    {
        var actions = VM.SelectedActions();
        if (actions.Count == 0) return;

        bool ok = await Ui.ConfirmAsync(XamlRoot, "Ranger les fichiers ?",
            $"{Format.Count(actions.Count, "fichier va être déplacé", "fichiers vont être déplacés")} " +
            "vers leurs dossiers. Tu pourras tout remettre en place depuis le Journal.",
            "Ranger");
        if (!ok) return;

        VM.IsBusy = true;
        try
        {
            var report = await Services.Executor.ExecuteAsync(
                $"Tri de {Format.Count(actions.Count, "fichier", "fichiers")}", actions);
            VM.RemoveDone(report.Outcomes.Where(o => o.Success).Select(o => o.Action));
            Show(report.Failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
                Services.Summary(report, "fichiers rangés"),
                report.Outcomes.FirstOrDefault(o => !o.Success)?.Error);
        }
        finally { VM.IsBusy = false; }
    }

    private void Show(InfoBarSeverity severity, string title, string? message = null)
    {
        Info.Severity = severity;
        Info.Title = title;
        Info.Message = message ?? "";
        Info.IsOpen = true;
    }

    private async void AddRule_Click(object sender, RoutedEventArgs e)
    {
        var rule = await EditRuleAsync(new SortRule(), isNew: true);
        if (rule is null) return;
        Services.Rules.Add(rule);
        Services.SaveRules();
        VM.LoadRules();
        await VM.AnalyzeAsync();
    }

    private async void Rule_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not RuleItem item) return;
        var edited = await EditRuleAsync(item.Rule, isNew: false);
        if (edited is null) return;
        Services.SaveRules();
        VM.LoadRules();
        await VM.AnalyzeAsync();
    }

    /// <summary>Fenêtre de création / modification d'une règle.</summary>
    private async Task<SortRule?> EditRuleAsync(SortRule rule, bool isNew)
    {
        var name = new TextBox { Header = "Nom", Text = rule.Name, PlaceholderText = "Factures" };
        var exts = new TextBox { Header = "Extensions (séparées par des espaces)", Text = rule.ExtensionsText, PlaceholderText = ".pdf .docx" };
        var target = new TextBox { Header = "Dossier de destination", Text = rule.Target, PlaceholderText = @"{Documents}\Factures\{Année}" };
        var help = new TextBlock
        {
            Text = "Jetons possibles : " + string.Join(" ", KnownFolders.Tokens.Select(t => "{" + t + "}")) + " {Année} {Mois}",
            TextWrapping = TextWrapping.Wrap,
            Style = (Style)Application.Current.Resources["StatLabelStyle"],
        };
        var error = new TextBlock { Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["SystemFillColorCriticalBrush"], TextWrapping = TextWrapping.Wrap };

        var panel = new StackPanel { Spacing = 12, MinWidth = 420 };
        panel.Children.Add(name);
        panel.Children.Add(exts);
        panel.Children.Add(target);
        panel.Children.Add(help);
        panel.Children.Add(error);

        var dialog = new ContentDialog
        {
            Title = isNew ? "Nouvelle règle" : "Modifier la règle",
            Content = panel,
            PrimaryButtonText = "Enregistrer",
            CloseButtonText = "Annuler",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };
        if (!isNew) dialog.SecondaryButtonText = "Supprimer";

        dialog.PrimaryButtonClick += (_, args) =>
        {
            var list = SortRule.ParseExtensions(exts.Text);
            var engine = new RuleEngine(Array.Empty<SortRule>());
            if (string.IsNullOrWhiteSpace(name.Text)) { error.Text = "Donne un nom à la règle."; args.Cancel = true; }
            else if (list.Count == 0) { error.Text = "Ajoute au moins une extension."; args.Cancel = true; }
            else if (engine.ExpandTemplate(target.Text, DateTime.Now) is null) { error.Text = "Dossier de destination invalide (jeton inconnu ?)."; args.Cancel = true; }
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
        {
            bool sure = await Ui.ConfirmAsync(XamlRoot, "Supprimer la règle ?", $"La règle « {rule.Name} » sera supprimée. Aucun fichier n'est touché.", "Supprimer", danger: true);
            if (sure)
            {
                Services.Rules.Remove(rule);
                return rule;
            }
            return null;
        }
        if (result != ContentDialogResult.Primary) return null;

        rule.Name = name.Text.Trim();
        rule.Extensions = SortRule.ParseExtensions(exts.Text);
        rule.Target = target.Text.Trim();
        return rule;
    }
}
