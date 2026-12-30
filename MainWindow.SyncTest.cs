using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PhrMultiCue.Engine;
using PhrMultiCue.Helpers;
using PhrMultiCue.Models;
using PhrMultiCue.Mpv;

namespace PhrMultiCue;

// Sync-Test: startet den mitgelieferten Testclip aus den Einstellungen auf allen aktiven Outputs gemeinsam
public sealed partial class MainWindow
{
    private static string SyncClipPath => Path.Combine(AppContext.BaseDirectory, "TestMedia", "Sync-Test_1080p50_20s.mp4");

    private bool _syncStarting;

    private bool SyncTestRunning => _channels.Any(c => c.SyncItem != null && ReferenceEquals(c.Engine?.Current, c.SyncItem));

    /// <summary>Liefert die Meldung für den Einstellungsdialog.</summary>
    private async Task<string> StartSyncTest()
    {
        var path = SyncClipPath;
        if (!File.Exists(path)) return Loc.T("Test clip not found: ", "Testclip nicht gefunden: ") + path;

        var (probe, error) = await Task.Run(() => MediaProbe.Probe(path));
        if (probe == null) return Loc.T("Test clip not readable: ", "Testclip nicht lesbar: ") + error;
        if (_closed) return "";

        // Jeder Output braucht einen eigenen Eintrag, weil der Eintrag den Wiedergabezustand trägt
        var channels = _channels.Where(c => c.Engine != null).ToList();
        var starts = channels.Select(c =>
        {
            var item = new MediaItem { Path = path, Mode = LoopMode.Loop };
            item.ApplyProbe(probe);
            return (Engine: c.Engine!, Item: item);
        }).ToList();

        if (!await PlaybackEngine.PlayTogether(starts, TimeSpan.FromSeconds(10)))
            return Loc.T("Not started: at least one output was not ready in time.", "Nicht gestartet: Mindestens ein Output war nicht rechtzeitig bereit.");

        for (int i = 0; i < channels.Count; i++)
        {
            channels[i].SyncItem = starts[i].Item;
            if (!starts[i].Engine.OutputVisible) starts[i].Engine.ToggleOutput();
        }
        if (_view != null) UpdateOutputTexts(_view);
        OnStateChanged();
        return Loc.T("Running on: ", "Läuft auf: ") + string.Join(", ", channels.Select(c => c.Title));
    }

    private void StopSyncTest()
    {
        foreach (var ch in _channels)
        {
            if (ch.SyncItem != null && ReferenceEquals(ch.Engine?.Current, ch.SyncItem))
            {
                ch.Engine.Stop();
                ch.Engine.Preroll(ch.Selected);   // Standby war vom Testclip belegt
            }
            ch.SyncItem = null;
        }
    }
}
