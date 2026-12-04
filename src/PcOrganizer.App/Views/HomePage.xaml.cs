using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Navigation;
using PcOrganizer.App.ViewModels;

namespace PcOrganizer.App.Views;

public sealed partial class HomePage : Page
{
    public HomeViewModel VM { get; } = new();

    public HomePage() => InitializeComponent();

    protected override async void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        await VM.LoadAsync();
    }

    private void Quick_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string tag }) App.Window?.Navigate(tag);
    }
}
