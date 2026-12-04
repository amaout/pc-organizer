using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PcOrganizer.App.ViewModels;
using PcOrganizer.Core.Platform;

namespace PcOrganizer.App.Views;

public sealed partial class StartupPage : Page
{
    public StartupViewModel VM { get; } = new();

    public StartupPage()
    {
        InitializeComponent();
        VM.OnError = message =>
        {
            Info.Title = "Modification impossible";
            Info.Message = message;
            Info.IsOpen = true;
        };
    }

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await VM.LoadAsync();
    }

    private void Elevate_Click(object sender, RoutedEventArgs e)
    {
        if (Elevation.RestartElevated("--page=startup"))
            Application.Current.Exit();
    }
}
