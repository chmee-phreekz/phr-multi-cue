using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using PhrMultiCue.Helpers;
using System.Windows.Media;

namespace PhrMultiCue.Models;

public enum LoopMode { Loop, Once }
public enum EndAction { Stop, Pause, Next }
public enum PlayState { None, Playing, Paused, Held }

/// <summary>Erkennungsmerkmal einer Dateifassung; ändert es sich, wurde die Datei ersetzt.</summary>
public sealed record FileStamp(long Size, DateTime ModifiedUtc);

/// <summary>Ein Eintrag in der Medienliste inkl. Probe-Ergebnis und Cue-Einstellungen.</summary>
public sealed partial class MediaItem : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    // Wir melden bei jeder Änderung "alles geändert" (leerer Name) - die Liste ist klein.
    private void N() => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));

    // ---------- Probe-Daten (persistiert) ----------
    public string Path { get; set; } = "";
    public double Duration { get; set; }
    public double Fps { get; set; } = 25;
    public string VideoCodec { get; set; } = "";
    public string AudioCodec { get; set; } = "";
    public int Width { get; set; }
    public int Height { get; set; }
    public bool HasVideo { get; set; }
    public bool HasAudio { get; set; }
    /// <summary>Standbild (JPG/PNG ...): "Duration" ist die Anzeigedauer und frei einstellbar.</summary>
    public bool IsImage { get; set; }
    /// <summary>Erster Zeitstempel in der Datei (meist 0); null in Listen älterer Versionen.</summary>
    public double? FileStart { get; set; }
    /// <summary>Ende des letzten Videoframes, oft etwas vor <see cref="Duration"/>; null = nicht ermittelt oder kein Video.</summary>
    public double? VideoEnd { get; set; }
    /// <summary>Fassung der Datei beim Einlesen; null in Listen älterer Versionen.</summary>
    public FileStamp? Stamp
    {
        get => _stamp;
        set { _stamp = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(InfoText))); }
    }
    private FileStamp? _stamp;

    /// <summary>Übernimmt die Daten einer ersetzten Datei; die Cue-Einstellungen bleiben, soweit sie noch passen.</summary>
    public void ApplyProbe(MediaItem fresh)
    {
        bool wholeFile = EndSec <= 0 || EndSec >= Duration - 0.001;
        if (!(IsImage && fresh.IsImage)) Duration = fresh.Duration;   // eingestellte Anzeigedauer behalten
        Fps = fresh.Fps;
        VideoCodec = fresh.VideoCodec;
        AudioCodec = fresh.AudioCodec;
        Width = fresh.Width;
        Height = fresh.Height;
        HasVideo = fresh.HasVideo;
        HasAudio = fresh.HasAudio;
        IsImage = fresh.IsImage;
        FileStart = fresh.FileStart;
        VideoEnd = fresh.VideoEnd;
        Stamp = fresh.Stamp;
        if (wholeFile || _endSec > Duration) _endSec = Duration;
        if (_startSec >= EndEff) _startSec = 0;
        N();
    }

    // ---------- Cue-Einstellungen (persistiert) ----------
    private LoopMode _mode = LoopMode.Once;
    public LoopMode Mode { get => _mode; set { _mode = value; N(); } }

    private EndAction _endAction = EndAction.Stop;
    public EndAction EndAction { get => _endAction; set { _endAction = value; N(); } }

    private double _startSec;
    public double StartSec { get => _startSec; set { _startSec = value; N(); } }

    private double _endSec;
    /// <summary>0 oder >= Duration bedeutet: bis zum Ende der Datei.</summary>
    public double EndSec { get => _endSec; set { _endSec = value; N(); } }

    /// <summary>Endzeit aus der Tabelle. Bei Standbildern ist sie zugleich die Anzeigedauer und nach oben offen.</summary>
    public void SetEnd(double sec)
    {
        if (IsImage) Duration = sec;
        EndSec = sec >= Duration - 0.001 ? 0 : sec;
    }

    private bool _muted;
    public bool Muted { get => _muted; set { _muted = value; N(); } }

    private double _volumeDb;
    public double VolumeDb { get => _volumeDb; set { _volumeDb = value; N(); } }

    // ---------- Laufzeit (nicht persistiert) ----------
    private PlayState _state = PlayState.None;
    [JsonIgnore] public PlayState State { get => _state; set { _state = value; N(); } }

    private bool _missing;
    [JsonIgnore] public bool IsMissing { get => _missing; set { if (_missing == value) return; _missing = value; N(); } }

    /// <summary>Die Datei wird gerade überschrieben (Watchfolder) und ist noch nicht vollständig.</summary>
    [JsonIgnore] public bool IsBusy { get; set; }

    // ---------- Darstellung in der Liste (nicht persistiert) ----------
    // Diese Werte melden nur sich selbst: "alles geändert" würde ein Textfeld zurücksetzen, in das gerade getippt wird.
    private void Set<T>(ref T field, T value, [CallerMemberName] string name = "")
    {
        if (Equals(field, value)) return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
        foreach (var look in RowLook) PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(look));
    }

    private int _number, _output;
    /// <summary>Position in der Liste ab 1, wie im API-Befehl PLAY.</summary>
    [JsonIgnore] public int Number { get => _number; set => Set(ref _number, value); }
    /// <summary>Output, zu dessen Liste der Eintrag gehört; bestimmt die Farbe der aktiven Zeile.</summary>
    [JsonIgnore] public int Output { get => _output; set => Set(ref _output, value); }

    private bool _selected, _hovered, _askRemove;
    /// <summary>Nur die gewählte Zeile zeigt Eingabefelder.</summary>
    [JsonIgnore] public bool IsSelected { get => _selected; set => Set(ref _selected, value); }
    [JsonIgnore] public bool IsHovered { get => _hovered; set => Set(ref _hovered, value); }
    /// <summary>Entfernen wartet auf den zweiten Klick, weil das Medium gerade auf Sendung ist.</summary>
    [JsonIgnore] public bool AskRemove { get => _askRemove; set => Set(ref _askRemove, value); }

    private ImageSource? _thumb;
    [JsonIgnore] public ImageSource? Thumb { get => _thumb; set => Set(ref _thumb, value); }

    // ---------- Abgeleitet ----------
    [JsonIgnore] public double FpsSafe => Fps > 0 ? Fps : 25;
    [JsonIgnore] public double EndEff => (EndSec <= 0 || EndSec > Duration) ? Duration : EndSec;
    [JsonIgnore] public string Name => System.IO.Path.GetFileName(Path);
    [JsonIgnore] public bool IsActive => State != PlayState.None;
    [JsonIgnore] public string DurationText => Timecode.Format(Duration, FpsSafe);

    /// <summary>Tatsächlich gespielte Länge zwischen Start und Ende.</summary>
    [JsonIgnore] public string LengthText => Timecode.Format(EndEff - StartSec, FpsSafe);

    [JsonIgnore] public string CodecText
    {
        get
        {
            if (IsImage) return Loc.T("Image · ", "Bild · ") + VideoCodec;
            string v = HasVideo ? VideoCodec : "–";
            string a = HasAudio ? AudioCodec : "–";
            return HasVideo ? $"{v} / {a}" : a;
        }
    }

    /// <summary>Hinweis am Namen: voller Dateiname, Ordner und Angaben zur Datei. Ohne Dateizugriff.</summary>
    [JsonIgnore] public string InfoText
    {
        get
        {
            var file = new List<string>();
            if (!IsMissing)
            {
                file.Add((IsImage ? Loc.T("Shown for ", "Anzeigedauer ") : Loc.T("Length ", "Dauer ")) + DurationText);
                if (Stamp is { } s)
                {
                    var culture = Loc.German ? German : CultureInfo.InvariantCulture;
                    file.Add(s.Size >= 1e9 ? string.Format(culture, "{0:0.0} GB", s.Size / 1e9) : string.Format(culture, "{0:0.0} MB", s.Size / 1e6));
                    file.Add(s.ModifiedUtc.ToLocalTime().ToString(Loc.German ? "dd.MM.yyyy HH:mm" : "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture));
                }
            }
            string format = IsMissing ? FormatText : HasVideo && !IsImage ? FormatText + " · " + CodecText : IsImage ? CodecText + " · " + FormatText : "Audio · " + CodecText;
            return string.Join("\n", new[] { Name, System.IO.Path.GetDirectoryName(Path) ?? "", format, string.Join(" · ", file) }.Where(line => line != ""));
        }
    }
    private static readonly CultureInfo German = CultureInfo.GetCultureInfo("de-DE");

    [JsonIgnore] public string FormatText =>
        IsMissing ? Loc.T("File missing", "Datei fehlt")
        : !HasVideo ? "Audio"
        : IsImage ? string.Format(CultureInfo.InvariantCulture, "{0}×{1}", Width, Height)
        : string.Format(CultureInfo.InvariantCulture, "{0}×{1} @ {2:0.##}", Width, Height, Fps);

    [JsonIgnore] public string StartText => Timecode.Format(StartSec, FpsSafe);
    [JsonIgnore] public string EndText => Timecode.Format(EndEff, FpsSafe);
    [JsonIgnore] public string VolumeText => string.Format(CultureInfo.InvariantCulture, "{0:+0.0;-0.0;0.0} dB", VolumeDb);

    /// <summary>Loop, sonst die Aktion am Ende. Beides zusammen ist in der Liste eine Auswahl.</summary>
    [JsonIgnore] public string AtEndText => Mode == LoopMode.Loop ? "Loop" : EndAction switch
    {
        EndAction.Stop => "Stop",
        EndAction.Pause => "Pause",
        _ => Loc.T("Next", "Weiter")
    };

    // Zeilen ohne Eingabefelder zeigen nur, was vom Üblichen abweicht
    [JsonIgnore] public bool HasOwnStart => StartSec > 0.0005;
    [JsonIgnore] public bool HasOwnEnd => EndEff < Duration - 0.001;
    [JsonIgnore] public string StartRestText => HasOwnStart ? StartText : "—";
    [JsonIgnore] public string EndRestText => HasOwnEnd ? EndText : "—";
    [JsonIgnore] public string VolumeRestText => !HasAudio ? "—" : Muted ? Loc.T("Muted", "Stumm") : VolumeText;
}
