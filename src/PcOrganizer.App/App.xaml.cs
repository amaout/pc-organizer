using Microsoft.UI.Xaml;
using PcOrganizer.App.Helpers;

namespace PcOrganizer.App;

public partial class App : Application
{
    public static MainWindow? Window { get; private set; }

    public App()
    {
        InitializeComponent();
        ModuleTheme.Install(Resources);
        UnhandledException += (_, e) =>
        {
            e.Handled = true;
            Window?.ShowError("Erreur inattendue", e.Exception?.Message ?? e.Message);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var cmd = Environment.GetCommandLineArgs();
        string? page = cmd.FirstOrDefault(a => a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase))?["--page=".Length..];
        bool minimized = cmd.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        Services.Initialize();
        Window = new MainWindow(page ?? "home");
        Services.AttachDispatcher(Window.DispatcherQueue);
        Window.Activate();
        if (minimized) Window.Minimize();
    }
}
