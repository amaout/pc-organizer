using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PcOrganizer.App.Helpers;

namespace PcOrganizer.App.Controls;

/// <summary>En-tête de page aux couleurs du module : icône, titre, sous-titre, actions à droite.</summary>
public sealed partial class PageHeader : UserControl
{
    public PageHeader() => InitializeComponent();

    /// <summary>Identifiant du module (home, sort, duplicates…) : choisit l'icône.</summary>
    public string Module
    {
        get => (string)GetValue(ModuleProperty);
        set => SetValue(ModuleProperty, value);
    }
    public static readonly DependencyProperty ModuleProperty = DependencyProperty.Register(
        nameof(Module), typeof(string), typeof(PageHeader),
        new PropertyMetadata("home", (d, e) => ((PageHeader)d).IconElement.Glyph = ModuleTheme.Glyph((string)e.NewValue)));

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(PageHeader),
        new PropertyMetadata("", (d, e) => ((PageHeader)d).TitleElement.Text = (string)e.NewValue));

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }
    public static readonly DependencyProperty SubtitleProperty = DependencyProperty.Register(
        nameof(Subtitle), typeof(string), typeof(PageHeader),
        new PropertyMetadata("", (d, e) =>
        {
            var h = (PageHeader)d;
            h.SubtitleElement.Text = (string)e.NewValue ?? "";
            h.SubtitleElement.Visibility = string.IsNullOrEmpty((string)e.NewValue) ? Visibility.Collapsed : Visibility.Visible;
        }));

    public object? Actions
    {
        get => GetValue(ActionsProperty);
        set => SetValue(ActionsProperty, value);
    }
    public static readonly DependencyProperty ActionsProperty = DependencyProperty.Register(
        nameof(Actions), typeof(object), typeof(PageHeader),
        new PropertyMetadata(null, (d, e) => ((PageHeader)d).ActionsElement.Content = e.NewValue));
}
