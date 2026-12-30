using PhrMultiCue.Models;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace PhrMultiCue.Helpers;

/// <summary>Funktionen für x:Bind (Farben und Sichtbarkeit abhängig vom Medium).</summary>
public static class UiConv
{
    private static readonly SolidColorBrush Transparent = new(Colors.Transparent);
    private static readonly SolidColorBrush SelectedRow = new(Color.FromArgb(0xFF, 0x2C, 0x2E, 0x33));
    private static readonly SolidColorBrush Ink = new(Color.FromArgb(0xFF, 0xF3, 0xF4, 0xF5));
    private static readonly SolidColorBrush Muted = new(Color.FromArgb(0xFF, 0xB3, 0xB6, 0xBC));
    private static readonly SolidColorBrush Dim = new(Color.FromArgb(0xFF, 0x8D, 0x91, 0x98));
    private static readonly SolidColorBrush Problem = new(Color.FromArgb(0xFF, 0xFF, 0xB4, 0xA9));
    private static readonly SolidColorBrush Danger = new(Color.FromArgb(0xFF, 0xD9, 0x2D, 0x20));

    /// <summary>Auf Sendung: getönt in der Farbe des Outputs. Gewählt: heller.</summary>
    public static Brush RowBackground(bool active, bool selected, int output) =>
        active && output > 0 ? OutputBadge.Brush(output, (byte)(selected ? 0x73 : 0x40)) : selected ? SelectedRow : Transparent;

    public static Brush NameBrush(bool missing) => missing ? Problem : Ink;
    public static Brush FormatBrush(bool missing) => missing ? Problem : Muted;
    /// <summary>Unveränderte Werte treten zurück.</summary>
    public static Brush ValueBrush(bool changed) => changed ? Ink : Dim;
    public static Brush LevelBrush(double db, bool muted, bool hasAudio) => hasAudio && (muted || db != 0) ? Ink : Dim;
    public static Brush RemoveBackground(bool ask) => ask ? Danger : Transparent;
    public static double LevelOpacity(bool muted) => muted ? 0.45 : 1;

    public static Visibility Show(bool visible) => visible ? Visibility.Visible : Visibility.Collapsed;
    public static Visibility Hide(bool hidden) => hidden ? Visibility.Collapsed : Visibility.Visible;

    // Erste Spalte: Nummer, bei laufenden Medien der Zustand, unter dem Mauszeiger und in der gewählten Zeile Abspielen
    public static Visibility ShowNumber(bool active, bool selected, bool hovered) => Show(!active && !selected && !hovered);
    public static Visibility ShowState(bool active, bool selected, bool hovered) => Show(active && !selected && !hovered);
    public static Visibility ShowPlay(bool selected, bool hovered) => Show(selected || hovered);

    public static Visibility ShowMuted(bool muted, bool hasAudio) => Show(muted && hasAudio);
    public static Visibility ShowLevel(bool selected, bool hasAudio) => Show(selected && hasAudio);
    public static Visibility HideLevel(bool selected, bool hasAudio) => Hide(selected && hasAudio);

    // Zeichen aus Segoe Fluent Icons
    public static string StateGlyph(PlayState state) => state switch
    {
        PlayState.Playing => "\uE768",
        PlayState.Paused => "\uE769",
        PlayState.Held => "\uE71A",
        _ => ""
    };

    public static string AtEndGlyph(LoopMode mode, EndAction action) => mode == LoopMode.Loop ? "\uE8EE" : action switch
    {
        EndAction.Stop => "\uE71A",
        EndAction.Pause => "\uE769",
        _ => "\uE893"
    };

    public static string MuteGlyph(bool muted) => muted ? "\uE74F" : "\uE767";

    /// <summary>Symbol, solange oder falls es kein Vorschaubild gibt.</summary>
    public static string MediaGlyph(bool missing, bool hasVideo, bool image) =>
        missing ? "\uE7BA" : !hasVideo ? "\uE8D6" : image ? "\uE91B" : "\uE714";
}
