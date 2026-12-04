using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.Views;
using PcOrganizer.Core.Platform;
using Windows.Graphics;

namespace PcOrganizer.App;

public sealed partial class MainWindow : Window
{
    private static readonly Dictionary<string, Type> Pages = new()
    {
        ["home"] = typeof(HomePage),
        ["sort"] = typeof(SortPage),
        ["duplicates"] = typeof(DuplicatesPage),
        ["disk"] = typeof(DiskPage),
        ["clean"] = typeof(CleanPage),
        ["startup"] = typeof(StartupPage),
        ["journal"] = typeof(JournalPage),
        ["settings"] = typeof(SettingsPage),
    };

    private bool _syncingSelection;

    public MainWindow(string startPage)
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(1280, 840));
        try { AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "app.ico")); } catch { }
        if (AppWindow.Presenter is OverlappedPresenter p) { p.PreferredMinimumWidth = 900; p.PreferredMinimumHeight = 600; }

        AdminBadge.Visibility = Elevation.IsElevated ? Visibility.Visible : Visibility.Collapsed;

        // Thème Aurora : couleur par module, suit le mode clair / sombre
        ModuleTheme.AttachWindow(WinRT.Interop.WindowNative.GetWindowHandle(this));
        RootGrid.ActualThemeChanged += (_, _) => OnThemeChanged();
        ApplyTheme(Services.Settings.Theme);
        OnThemeChanged();

        // Nom en français quelle que soit la langue de Windows
        Nav.Loaded += (_, _) =>
        {
            if (Nav.SettingsItem is NavigationViewItem settings)
            {
                settings.Content = "Réglages";
                settings.Tag = "settings";
                if (settings.Icon is FontIcon icon)
                    icon.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(ModuleTheme.ColorFor("settings", RootGrid.ActualTheme == ElementTheme.Dark));
            }
        };

        Services.PendingChanged += (_, count) => UpdateBadge(count);
        UpdateBadge(Services.PendingCount);

        Navigate(Pages.ContainsKey(startPage) ? startPage : "home");
    }

    public void Minimize()
    {
        if (AppWindow.Presenter is OverlappedPresenter p) p.Minimize();
    }

    public void Maximize()
    {
        if (AppWindow.Presenter is OverlappedPresenter p) p.Maximize();
    }

    public void ApplyTheme(string theme)
    {
        RootGrid.RequestedTheme = theme switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default,
        };
    }

    private void OnThemeChanged()
    {
        bool dark = RootGrid.ActualTheme == ElementTheme.Dark;
        ModuleTheme.SetDark(dark);

        // Chaque icône du menu garde sa propre couleur, même quand l'élément n'est pas sélectionné
        foreach (var item in Nav.MenuItems.Concat(Nav.FooterMenuItems).OfType<NavigationViewItem>())
        {
            if (item.Tag is string tag && item.Icon is FontIcon icon)
                icon.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(ModuleTheme.ColorFor(tag, dark));
        }
    }

    public void Navigate(string tag)
    {
        if (!Pages.TryGetValue(tag, out var type)) return;
        ModuleTheme.SetModule(tag);
        if (ContentFrame.CurrentSourcePageType != type)
            ContentFrame.Navigate(type, null, new EntranceNavigationTransitionInfo());

        _syncingSelection = true;
        if (tag == "settings") Nav.SelectedItem = Nav.SettingsItem;
        else
        {
            Nav.SelectedItem = Nav.MenuItems.Concat(Nav.FooterMenuItems)
                .OfType<NavigationViewItem>()
                .FirstOrDefault(i => (string)i.Tag == tag);
        }
        _syncingSelection = false;
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (_syncingSelection) return;
        if (args.IsSettingsSelected) Navigate("settings");
        else if (args.SelectedItem is NavigationViewItem item && item.Tag is string tag) Navigate(tag);
    }

    private void UpdateBadge(int count)
    {
        SortBadge.Value = count;
        SortBadge.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public async void ShowError(string title, string message)
    {
        if (Content?.XamlRoot is null) return;
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "OK",
            XamlRoot = Content.XamlRoot,
        };
        try { await dialog.ShowAsync(); } catch { /* un dialogue est déjà ouvert */ }
    }
}
