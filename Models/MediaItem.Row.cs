using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Media;
using PhrMultiCue.Helpers;

namespace PhrMultiCue.Models;

// Aussehen der Zeile in der Medienliste, für die Bindungen in MainWindow.xaml (nicht persistiert)
public sealed partial class MediaItem
{
    /// <summary>Was von Auswahl, Mauszeiger, Rückfrage und Output abhängt. Texte gehören nicht dazu, siehe Set().</summary>
    private static readonly string[] RowLook =
    {
        nameof(RowBackground), nameof(ShowNumber), nameof(ShowState), nameof(ShowPlay), nameof(ShowFields), nameof(ShowTexts),
        nameof(ShowLevelField), nameof(ShowLevelText), nameof(RemoveBackground)
    };

    [JsonIgnore] public Brush RowBackground => UiConv.RowBackground(IsActive, IsSelected, Output);
    [JsonIgnore] public Brush NameBrush => UiConv.NameBrush(IsMissing);
    [JsonIgnore] public Brush FormatBrush => UiConv.FormatBrush(IsMissing);
    [JsonIgnore] public Brush StartBrush => UiConv.ValueBrush(HasOwnStart);
    [JsonIgnore] public Brush EndBrush => UiConv.ValueBrush(HasOwnEnd);
    [JsonIgnore] public Brush LevelBrush => UiConv.LevelBrush(VolumeDb, Muted, HasAudio);
    [JsonIgnore] public Brush RemoveBackground => UiConv.RemoveBackground(AskRemove);
    [JsonIgnore] public double LevelOpacity => UiConv.LevelOpacity(Muted);

    [JsonIgnore] public Visibility ShowNumber => UiConv.ShowNumber(IsActive, IsSelected, IsHovered);
    [JsonIgnore] public Visibility ShowState => UiConv.ShowState(IsActive, IsSelected, IsHovered);
    [JsonIgnore] public Visibility ShowPlay => UiConv.ShowPlay(IsSelected, IsHovered);
    [JsonIgnore] public Visibility ShowThumb => UiConv.Hide(IsMissing);
    /// <summary>Eingabefelder der gewählten Zeile; alle anderen zeigen Text.</summary>
    [JsonIgnore] public Visibility ShowFields => UiConv.Show(IsSelected);
    [JsonIgnore] public Visibility ShowTexts => UiConv.Hide(IsSelected);
    [JsonIgnore] public Visibility ShowLevelField => UiConv.ShowLevel(IsSelected, HasAudio);
    [JsonIgnore] public Visibility ShowLevelText => UiConv.HideLevel(IsSelected, HasAudio);
    [JsonIgnore] public Visibility ShowMuted => UiConv.ShowMuted(Muted, HasAudio);

    [JsonIgnore] public string StateGlyph => UiConv.StateGlyph(State);
    [JsonIgnore] public string MediaGlyph => UiConv.MediaGlyph(IsMissing, HasVideo, IsImage);
    [JsonIgnore] public string AtEndGlyph => UiConv.AtEndGlyph(Mode, EndAction);
    [JsonIgnore] public string MuteGlyph => UiConv.MuteGlyph(Muted);
}
