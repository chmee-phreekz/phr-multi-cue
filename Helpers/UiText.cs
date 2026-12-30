using System.ComponentModel;

namespace PhrMultiCue.Helpers;

/// <summary>Feste Beschriftungen für das XAML, dort als <c>{h:Text Play}</c>.</summary>
public sealed class UiText : INotifyPropertyChanged
{
    public static UiText Current { get; } = new();

    private UiText() { }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Nach einem Sprachwechsel alle Beschriftungen neu lesen.</summary>
    public void Refresh() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    /// <summary>Name mit Versionsnummer aus der Projektdatei, z. B. "phr-multi-cue v0.8.7".</summary>
    public string AppTitle { get; } = "phr-multi-cue v" + typeof(UiText).Assembly.GetName().Version?.ToString(3);

    public string RowPlayTip => Loc.T("Send this item to the output", "Dieses Medium auf die Ausgabe schalten");
    public string AtEndTip => Loc.T("What happens after this item", "Was nach diesem Medium passiert");
    public string StartTip => Loc.T("Start time hh:mm:ss:ff", "Startzeit hh:mm:ss:ff");
    public string EndTip => Loc.T("End time hh:mm:ss:ff", "Endzeit hh:mm:ss:ff");
    public string LevelTip => Loc.T("Level in dB (mouse wheel ±0.5)", "Pegel in dB (Mausrad ±0,5)");
    public string MuteTip => Loc.T("Mute this item's audio", "Ton dieses Mediums stummschalten");
    public string GripTip => Loc.T("Drag to reorder (Alt + arrow keys)", "Zum Umsortieren ziehen (Alt + Pfeiltasten)");
    public string RemoveTip => Loc.T("Remove from the list (Del)", "Aus der Liste entfernen (Entf)");

    public string PreviewHeader => Loc.T("Preview", "Vorschau");
    public string FrameBackTip => Loc.T("1 frame back", "1 Frame zurück");
    public string FrameForwardTip => Loc.T("1 frame forward", "1 Frame vor");
    public string GoToStart => Loc.T("Go to start", "Zum Start");
    public string GoToEnd => Loc.T("Go to end", "Zum Ende");
    public string SetStart => Loc.T("Set start", "Start setzen");
    public string SetStartTip => Loc.T("Use the current preview position as start time", "Aktuelle Position als Startzeit übernehmen");
    public string SetEnd => Loc.T("Set end", "Ende setzen");
    public string SetEndTip => Loc.T("Use the current preview position as end time", "Aktuelle Position als Endzeit übernehmen");
    public string PreviewPosition => Loc.T("Position in the preview", "Position in der Vorschau");

    public string PlayTip => Loc.T("Send the selected item to the output", "Gewähltes Medium auf die Ausgabe schalten");
    public string Play => Loc.T("Play", "Abspielen");
    public string StopTip => Loc.T("Stop, the output turns black", "Stop, die Ausgabe wird schwarz");
    public string PreviousTip => Loc.T("Previous (presenter: Page Up / left arrow)", "Zurück (Presenter: Bild auf / Pfeil links)");
    public string SetStartShort => "Start";
    public string SetEndShort => Loc.T("End", "Ende");
    public string CueTotalTip => Loc.T("Position in the file and its full length", "Position in der Datei und ihre Gesamtlänge");
    public string JumpTip => Loc.T("Jump to 10 seconds before the end", "10 Sekunden vor das Ende springen");
    public string NextTip => Loc.T("Next (presenter: Page Down / right arrow)", "Weiter (Presenter: Bild ab / Pfeil rechts)");
    public string ElapsedTip => Loc.T("Elapsed and total time", "Laufzeit und Gesamtzeit");
    public string RemainingTip => Loc.T("Remaining time", "Restzeit");

    public string Minimize => Loc.T("Minimize", "Minimieren");
    public string Maximize => Loc.T("Maximize or restore", "Maximieren oder verkleinern");
    public string Close => Loc.T("Close", "Schließen");

    public string Settings => Loc.T("Settings", "Einstellungen");
    public string AddMedia => Loc.T("Add media", "Medien hinzufügen");
    public string DropHere => Loc.T("Drop files or folders here", "Dateien oder Ordner hierher ziehen");

    public string ColumnNumber => Loc.T("No.", "Nr.");
    public string ColumnNumberTip => Loc.T("Number for Companion, for example PLAY 3", "Nummer für Companion, zum Beispiel PLAY 3");
    public string ColumnLength => Loc.T("Length", "Dauer");
    public string ColumnAtEnd => Loc.T("At end", "Am Ende");
    public string ColumnEnd => Loc.T("End", "Ende");
    public string ColumnLevel => Loc.T("Level", "Pegel");
}
