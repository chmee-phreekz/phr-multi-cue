namespace PhrMultiCue.Helpers;

/// <summary>Feste Beschriftungen für x:Bind im XAML. Nach einem Sprachwechsel liest Bindings.Update() sie neu.</summary>
public static class UiText
{
    /// <summary>Name mit Versionsnummer aus der Projektdatei, z. B. "phr-multi-cue v0.8.7".</summary>
    public static string AppTitle { get; } = "phr-multi-cue v" + typeof(UiText).Assembly.GetName().Version?.ToString(3);

    public static string RowPlayTip => Loc.T("Send this item to the output", "Dieses Medium auf die Ausgabe schalten");
    public static string AtEndTip => Loc.T("What happens after this item", "Was nach diesem Medium passiert");
    public static string StartTip => Loc.T("Start time hh:mm:ss:ff", "Startzeit hh:mm:ss:ff");
    public static string EndTip => Loc.T("End time hh:mm:ss:ff", "Endzeit hh:mm:ss:ff");
    public static string LevelTip => Loc.T("Level in dB (mouse wheel ±0.5)", "Pegel in dB (Mausrad ±0,5)");
    public static string MuteTip => Loc.T("Mute this item's audio", "Ton dieses Mediums stummschalten");
    public static string GripTip => Loc.T("Drag to reorder (Alt + arrow keys)", "Zum Umsortieren ziehen (Alt + Pfeiltasten)");
    public static string RemoveTip => Loc.T("Remove from the list (Del)", "Aus der Liste entfernen (Entf)");

    public static string PreviewHeader => Loc.T("Preview", "Vorschau");
    public static string FrameBackTip => Loc.T("1 frame back", "1 Frame zurück");
    public static string FrameForwardTip => Loc.T("1 frame forward", "1 Frame vor");
    public static string GoToStart => Loc.T("Go to start", "Zum Start");
    public static string GoToEnd => Loc.T("Go to end", "Zum Ende");
    public static string SetStart => Loc.T("Set start", "Start setzen");
    public static string SetStartTip => Loc.T("Use the current preview position as start time", "Aktuelle Position als Startzeit übernehmen");
    public static string SetEnd => Loc.T("Set end", "Ende setzen");
    public static string SetEndTip => Loc.T("Use the current preview position as end time", "Aktuelle Position als Endzeit übernehmen");
    public static string PreviewPosition => Loc.T("Position in the preview", "Position in der Vorschau");

    public static string PlayTip => Loc.T("Send the selected item to the output", "Gewähltes Medium auf die Ausgabe schalten");
    public static string Play => Loc.T("Play", "Abspielen");
    public static string StopTip => Loc.T("Stop, the output turns black", "Stop, die Ausgabe wird schwarz");
    public static string PreviousTip => Loc.T("Previous (presenter: Page Up / left arrow)", "Zurück (Presenter: Bild auf / Pfeil links)");
    public static string NextTip => Loc.T("Next (presenter: Page Down / right arrow)", "Weiter (Presenter: Bild ab / Pfeil rechts)");
    public static string ElapsedTip => Loc.T("Elapsed and total time", "Laufzeit und Gesamtzeit");
    public static string RemainingTip => Loc.T("Remaining time", "Restzeit");

    public static string Settings => Loc.T("Settings", "Einstellungen");
    public static string AddMedia => Loc.T("Add media", "Medien hinzufügen");
    public static string DropHere => Loc.T("Drop files or folders here", "Dateien oder Ordner hierher ziehen");

    public static string ColumnNumber => Loc.T("No.", "Nr.");
    public static string ColumnNumberTip => Loc.T("Number for Companion, for example PLAY 3", "Nummer für Companion, zum Beispiel PLAY 3");
    public static string ColumnLength => Loc.T("Length", "Dauer");
    public static string ColumnAtEnd => Loc.T("At end", "Am Ende");
    public static string ColumnEnd => Loc.T("End", "Ende");
    public static string ColumnLevel => Loc.T("Level", "Pegel");
}
