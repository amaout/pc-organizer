using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using PcOrganizer.App.Helpers;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Util;

namespace PcOrganizer.App.Views;

public sealed partial class SettingsPage : Page
{
    public SettingsViewModel VM { get; } = new();

    public SettingsPage() => InitializeComponent();

    private async void AddFolder_Click(object sender, RoutedEventArgs e)
    {
        string? folder = await Ui.PickFolderAsync();
        if (folder is not null) VM.AddFolder(folder);
    }

    private void RemoveFolder_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string path }) VM.RemoveFolder(path);
    }

    private void OpenData_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(AppPaths.DataDir);
        Ui.Reveal(AppPaths.DataDir);
    }
}
