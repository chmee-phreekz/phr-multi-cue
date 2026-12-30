using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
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
        // Die Oberfläche zeichnet ohne Grafikkarte, die gehört den Videos. Sonst wartet das Fenster samt Companion-API
        // auf die Grafik, wenn mpv sie auslastet; ganz ohne Grafikkarte waren das im Test bis zu 30 Sekunden.
        RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        MainWindow = new MainWindow();
        MainWindow.Show();
    }
}
