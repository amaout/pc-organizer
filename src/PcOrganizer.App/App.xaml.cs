using Microsoft.UI.Xaml;
using PcOrganizer.App.Helpers;

namespace PcOrganizer.App;

public partial class App : Application
{
    public static MainWindow? Window { get; private set; }

    public App()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, e) => CrashLog.Fatal("AppDomain", e.ExceptionObject as Exception ?? new Exception("Erreur inconnue"));
        TaskScheduler.UnobservedTaskException += (_, e) => { CrashLog.Write("Tâche", e.Exception); e.SetObserved(); };

        try
        {
            InitializeComponent();
        }
        catch (Exception ex)
        {
            CrashLog.Fatal("App.InitializeComponent", ex);
            throw;
        }

        UnhandledException += (_, e) =>
        {
            CrashLog.Write("UI", e.Exception);
            e.Handled = true;
            Window?.ShowError("Erreur inattendue", e.Exception?.Message ?? e.Message);
        };
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        try
        {
            var cmd = Environment.GetCommandLineArgs();
            string? page = cmd.FirstOrDefault(a => a.StartsWith("--page=", StringComparison.OrdinalIgnoreCase))?["--page=".Length..];
            bool minimized = cmd.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

            try
            {
                // Les ressources ne sont accessibles qu'à partir d'ici (pas dans le constructeur).
                ModuleTheme.Install(Resources);
            }
            catch (Exception ex)
            {
                // Le thème n'est pas indispensable : on continue avec les couleurs Windows.
                CrashLog.Write("ModuleTheme.Install", ex);
            }

            Services.Initialize();
            Window = new MainWindow(page ?? "home");
            Services.AttachDispatcher(Window.DispatcherQueue);
            Window.Activate();
            if (minimized) Window.Minimize();
            if (cmd.Any(a => a.Equals("--smoke", StringComparison.OrdinalIgnoreCase))) StartSmokeTour();
        }
        catch (Exception ex)
        {
            CrashLog.Fatal("OnLaunched", ex);
            Exit();
        }
    }

    /// <summary>Test automatique (build GitHub) : ouvre chaque écran toutes les 4 s puis quitte.</summary>
    private void StartSmokeTour()
    {
        string[] pages = { "home", "sort", "duplicates", "disk", "clean", "startup", "journal", "settings" };
        int index = 0;
        Window!.Maximize();
        var timer = Window.DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(4);
        timer.Tick += (t, _) =>
        {
            index++;
            if (index >= pages.Length)
            {
                t.Stop();
                Exit();
                return;
            }
            try { Window.Navigate(pages[index]); }
            catch (Exception ex) { CrashLog.Write("Navigation " + pages[index], ex); }
        };
        timer.Start();
    }
}
