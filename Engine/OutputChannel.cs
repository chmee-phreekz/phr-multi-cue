using System.Collections.ObjectModel;
using PhrMultiCue.Models;
using PhrMultiCue.Native;

namespace PhrMultiCue.Engine;

/// <summary>Ein Output: eigenes Ausgabefenster/Display, eigene Wiedergabe-Engine, eigene Medienliste, eigener HDMI-Ton.</summary>
internal sealed class OutputChannel
{
    public int Number { get; }
    public OutputConfig Config { get; }
    public ObservableCollection<MediaItem> Items { get; } = new();
    public PlaybackEngine? Engine { get; set; }
    public NativeHost? CueHost { get; set; }
    public NativeHost? ProgHost { get; set; }
    /// <summary>In der Liste gewählt, liegt in der Preview. Eine neue Auswahl gilt auch als nächstes Ziel.</summary>
    public MediaItem? Selected
    {
        get => _selected;
        set { _selected = value; _cued = null; }
    }
    private MediaItem? _selected, _cued;

    /// <summary>
    /// Was "Play" über Companion oder "Weiter" ohne laufendes Medium startet: das zuletzt per Weiter, Zurück oder Companion
    /// geschaltete Medium, solange danach nichts gewählt wurde, sonst das gewählte. Preview und Auswahl bleiben davon unberührt.
    /// </summary>
    public MediaItem? Cued
    {
        get => _cued != null && Items.Contains(_cued) ? _cued : _selected;
        set => _cued = value;
    }
    /// <summary>Testclip des Sync-Tests auf diesem Output; steht nicht in der Medienliste.</summary>
    public MediaItem? SyncItem { get; set; }

    public string Title => $"Output {Number}";
    public string PlaylistFile => AppPaths.PlaylistFor(Number);

    public OutputChannel(int number, OutputConfig config)
    {
        Number = number;
        Config = config;
    }
}
