using System.Windows;
using PhrMultiCue.Models;

namespace PhrMultiCue;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        // Ein Fehler in der Oberfläche darf den laufenden Show-Betrieb nicht beenden.
        DispatcherUnhandledException += (_, x) =>
        {
            AppPaths.Log("Unbehandelte Ausnahme: " + x.Exception);
            x.Handled = true;
        };
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
