using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using PhrMultiCue.Api;
using PhrMultiCue.Engine;
using PhrMultiCue.Helpers;
using PhrMultiCue.Models;
using PhrMultiCue.Mpv;
using PhrMultiCue.Native;
using Microsoft.UI.Input;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.System;

namespace PhrMultiCue;

internal sealed record Choice(string Label, string Value, bool Enabled = true);

public sealed partial class MainWindow : Window
{
    private static readonly string[] MediaExt =
    {
        ".mp4", ".m4v", ".mov", ".mkv", ".avi", ".wmv", ".webm", ".mpg", ".mpeg", ".ts", ".mts", ".m2ts", ".mxf", ".flv",
        ".mp3", ".wav", ".flac", ".aac", ".m4a", ".ogg",
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".tif", ".tiff"
    };

    private readonly AppSettings _settings = AppSettings.Load();
    private IntPtr _hwnd;

    // Mehrere Outputs: _view = in der Oberfläche gezeigter Output, _ctx = Ziel einer API-Operation (sonst _view)
    private readonly List<OutputChannel> _channels = new();
    private readonly ObservableCollection<MediaItem> _noItems = new();
    private OutputChannel? _view, _ctx;
    private bool _switching;
    private OutputChannel? Ctx => _ctx ?? _view;
    private ObservableCollection<MediaItem> _items => Ctx?.Items ?? _noItems;
    private PlaybackEngine? _engine => Ctx?.Engine;
    private NativeHost? _cueHost => _view?.CueHost;
    private NativeHost? _progHost => _view?.ProgHost;
    private CommandServer? _api;
    private bool _cueUpdating, _cueDragging, _closed;

    public MainWindow()
    {
        Loc.Set(_settings.Language);
        _runningKey = CurrentRestartKey();
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(TitleBar);
        AppLogo.Child = OutputBadge.CreateLogo(13);
        // Taskleiste und Alt+Tab; ohne die Datei startet die App trotzdem
        try { AppWindow.SetIcon(System.IO.Path.Combine(AppContext.BaseDirectory, "Assets", "phr-multi-cue.ico")); }
        catch (Exception ex) { AppPaths.Log("Icon: " + ex.Message); }
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1500, 980));

        _hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
        MediaList.ItemsSource = _noItems;

        // Eigene Zeitleiste liegt darunter, siehe CueRange
        foreach (var key in new[] { "SliderTrackFill", "SliderTrackValueFill" })
            foreach (var state in new[] { "", "PointerOver", "Pressed", "Disabled" })
                CueSlider.Resources[key + state] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);

        CueSlider.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) => _cueDragging = true), true);
        CueSlider.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler((_, _) => _cueDragging = false), true);
        CueSlider.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler((_, _) => _cueDragging = false), true);

        Closed += MainWindow_Closed;
    }

    // ------------------------------------------------------------------ Start / Ende

    private void Root_Loaded(object sender, RoutedEventArgs e)
    {
        if (_channels.Count > 0) return;
        var watchError = ApplyWatchStartOption();   // läuft erst mit den Outputs an, siehe StartWatch() unten

        if (!MpvNative.IsAvailable(out var msg))
        {
            ShowEmptyState();
            Notify(msg, sticky: true);
            _ = ShowMessage(Loc.T("libmpv not found", "libmpv nicht gefunden"), msg);
            return;
        }

        var errors = new List<string>();
        for (int i = 0; i < _settings.Outputs.Count; i++)
        {
            var cfg = _settings.Outputs[i];
            if (cfg.Screen == "OFF") continue;
            var ch = new OutputChannel(i + 1, cfg);
            try
            {
                ch.CueHost = new NativeHost(_hwnd);
                ch.ProgHost = new NativeHost(_hwnd);
                ch.CueHost.SetVisible(false);
                ch.ProgHost.SetVisible(false);
                ch.Engine = new PlaybackEngine(_settings, cfg, ch.Number, ch.ProgHost.Handle, ch.CueHost.Handle);
                ch.Engine.NextOf = it => Neighbour(ch.Items, ch.Items.IndexOf(it), +1);
                ch.Engine.Ticked += () => { UpdateTabTime(ch); if (ReferenceEquals(ch, _view)) OnTick(); };
                ch.Engine.StateChanged += () => { UpdateTabTime(ch); if (ReferenceEquals(ch, _view)) OnStateChanged(); };
                ch.Engine.Failed += m => DispatcherQueue.TryEnqueue(() => Notify($"{ch.Title}: {m}"));
            }
            catch (Exception ex)
            {
                AppPaths.Log($"Start {ch.Title}: " + ex);
                errors.Add($"{ch.Title}: {ex.Message}");
                try { ch.Engine?.Dispose(); } catch { }
                try { ch.CueHost?.Dispose(); ch.ProgHost?.Dispose(); } catch { }
                continue;
            }

            foreach (var it in PlaylistStore.Load(ch.PlaylistFile))
            {
                it.IsMissing = !File.Exists(it.Path);
                it.State = PlayState.None;
                ch.Items.Add(it);
            }
            ch.Items.CollectionChanged += (_, _) => ListChanged(ch);
            _channels.Add(ch);
            ListChanged(ch);
        }

        Root.LayoutUpdated += (_, _) => UpdateHosts();

        if (_channels.Count == 0)
        {
            ShowEmptyState();
            if (errors.Count > 0) _ = ShowMessage(Loc.T("Start failed", "Start fehlgeschlagen"), string.Join("\n", errors));
            return;
        }

        foreach (var ch in _channels)
        {
            OutputBar.Children.Add(CreateOutputTab(ch));
            UpdateTabTime(ch);
        }
        SwitchView(_channels[0]);

        if (StartApi() is { } apiError) errors.Add(apiError);
        if (watchError != null) errors.Add(watchError);
        if (errors.Count > 0) Notify(string.Join("\n", errors), sticky: true);
        StartWatch();
        _ = FileLoop();
    }

    /// <summary>Reiter mit farbiger Nummer und Restzeit; der gewählte ist in der Farbe des Outputs getönt.</summary>
    private ToggleButton CreateOutputTab(OutputChannel ch)
    {
        // Feste Breite: die Reiter dürfen nicht unter dem Mauszeiger wandern, wenn ein Medium startet oder endet
        var time = new TextBlock { Foreground = MutedText, VerticalAlignment = VerticalAlignment.Center, MinWidth = 78 };
        _tabTimes[ch] = time;

        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        content.Children.Add(OutputBadge.Create(ch.Number, 28));
        content.Children.Add(new TextBlock { Text = ch.Title, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(time);

        var tab = new ToggleButton
        {
            Content = content, Tag = ch, Height = 40, Padding = new Thickness(6, 0, 14, 0),
            CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(0), FontSize = 13
        };
        AutomationProperties.SetName(tab, ch.Title);
        tab.Resources["ToggleButtonBackground"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var state in new[] { "Checked", "CheckedPointerOver", "CheckedPressed" })
        {
            tab.Resources["ToggleButtonBackground" + state] = OutputBadge.Brush(ch.Number, 0x4D);
            tab.Resources["ToggleButtonForeground" + state] = new SolidColorBrush(Microsoft.UI.Colors.White);
        }
        tab.Click += (_, _) =>
        {
            SwitchView(ch);
            UpdateOutputTabs();   // ein Klick auf den gewählten Reiter würde ihn sonst abwählen
        };
        return tab;
    }

    private readonly Dictionary<OutputChannel, TextBlock> _tabTimes = new();

    /// <summary>Restzeit im Reiter, auch für Outputs, die gerade nicht gezeigt werden.</summary>
    private void UpdateTabTime(OutputChannel ch)
    {
        if (_closed || !_tabTimes.TryGetValue(ch, out var time)) return;
        var cur = ch.Engine?.Current;
        time.Text = cur != null ? Timecode.Format(Times(ch.Engine!).Remaining, cur.FpsSafe) : Loc.T("Black", "Schwarz");
    }

    /// <summary>Laufzeit, Gesamtzeit und Restzeit des laufenden Mediums in Sekunden.</summary>
    private static (double Elapsed, double Total, double Remaining) Times(PlaybackEngine e)
    {
        double total = Math.Max(0.001, e.CurrentEnd - e.CurrentStart);
        double elapsed = Math.Clamp(e.PositionSec - e.CurrentStart, 0, total);
        return (elapsed, total, total - elapsed);
    }

    private void UpdateOutputTabs()
    {
        foreach (var tab in OutputBar.Children.OfType<ToggleButton>())
            tab.IsChecked = ReferenceEquals(tab.Tag, _view);
    }

    /// <summary>Nummern, Farbe und Vorschaubilder nach jeder Änderung einer Liste nachführen.</summary>
    private void ListChanged(OutputChannel ch)
    {
        for (int i = 0; i < ch.Items.Count; i++)
        {
            ch.Items[i].Number = i + 1;
            ch.Items[i].Output = ch.Number;
        }
        QueueThumbs(ch.Items);
        if (!ReferenceEquals(ch, _view)) return;
        ShowEmptyState();
        UpdateAfterText();
    }

    private void ShowEmptyState()
    {
        bool none = _view == null;
        EmptyPanel.Visibility = none || _view!.Items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        EmptyAddBtn.Visibility = none ? Visibility.Collapsed : Visibility.Visible;
        AddBtn.IsEnabled = PlayBtn.IsEnabled = OutputBtn.IsEnabled = !none;
        EmptyText.Text = none
            ? Loc.T("No output is active. Choose a display in the settings.", "Kein Output aktiv. Bitte in den Einstellungen ein Display wählen.")
            : UiText.DropHere;
    }

    private static string DisplayLabel(OutputChannel ch)
    {
        string screen = ch.Config.Screen;
        if (screen == "WINDOW") return Loc.T("Test window", "Testfenster");
        var s = ch.Engine != null ? PlaybackEngine.ResolveScreen(screen, ch.Number) : null;
        return s == null ? Loc.T("Test window (no display)", "Testfenster (kein Display)") : $"Display {DisplayNumber(s)} · {s.Width}×{s.Height}";
    }

    /// <summary>Display 1 = Hauptdisplay; die übrigen werden nach Gerätename ab 2 durchnummeriert.</summary>
    internal static int DisplayNumber(ScreenInfo s)
    {
        var all = Win32.GetScreens();
        var ordered = all.Where(x => x.IsPrimary)
                         .Concat(all.Where(x => !x.IsPrimary).OrderBy(x => x.DeviceName, StringComparer.OrdinalIgnoreCase))
                         .ToList();
        int i = ordered.FindIndex(x => x.DeviceName == s.DeviceName);
        return i < 0 ? 0 : i + 1;
    }

    private void SwitchView(OutputChannel ch)
    {
        if (ReferenceEquals(ch, _view)) return;

        _view?.CueHost?.SetVisible(false);
        _view?.ProgHost?.SetVisible(false);

        _switching = true;
        try
        {
            _view = ch;
            MediaList.ItemsSource = ch.Items;
            MediaList.SelectedItem = ch.Selected != null && ch.Items.Contains(ch.Selected) ? ch.Selected : null;
        }
        finally { _switching = false; }
        MarkSelected();

        ch.CueHost?.SetVisible(true);
        ch.ProgHost?.SetVisible(true);
        UpdateFrames();
        UpdateHosts();

        UpdateOutputTabs();
        ProgramBadge.Child = OutputBadge.Create(ch.Number, 24);
        ShowEmptyState();
        UpdateOutputTexts(ch);
        ResetCueSlider(ch.Engine?.CueItem);
        OnStateChanged();
        OnTick();
    }

    private void UpdateOutputTexts(OutputChannel ch)
    {
        ProgramHeader.Text = ch.Title;
        ToolTipService.SetToolTip(ProgramHeader, DisplayLabel(ch));
        bool visible = ch.Engine is { OutputVisible: true };
        OutputIcon.Glyph = visible ? "\uE7B3" : "\uED1A";
        OutputLabel.Text = visible ? Loc.T("Hide", "Ausblenden") : Loc.T("Show", "Einblenden");
        OutputBtn.Background = (Brush)Application.Current.Resources[visible ? "ControlBrush" : "NoticeBrush"];
        OutputBtn.Foreground = (Brush)Application.Current.Resources[visible ? "InkBrush" : "DarkInkBrush"];
        ToolTipService.SetToolTip(OutputBtn, visible
            ? Loc.T("Hide the output window", "Ausgabefenster ausblenden")
            : Loc.T("The output window is hidden", "Das Ausgabefenster ist ausgeblendet"));
    }

    /// <summary>Stellt die Oberfläche sofort um. Die Wiedergabe bleibt davon unberührt.</summary>
    private void ApplyLanguage(string language)
    {
        _settings.Language = language;
        Loc.Set(language);
        Bindings.Update();

        ShowEmptyState();
        foreach (var c in _channels) UpdateTabTime(c);
        var ch = _view;
        if (ch == null) return;
        _switching = true;                       // Zeilen neu aufbauen, ohne Preview und Standby neu zu laden
        try
        {
            MediaList.ItemsSource = null;
            MediaList.ItemsSource = ch.Items;
            MediaList.SelectedItem = ch.Selected != null && ch.Items.Contains(ch.Selected) ? ch.Selected : null;
        }
        finally { _switching = false; }
        MarkSelected();
        UpdateOutputTexts(ch);
        OnStateChanged();
        OnTick();
    }

    private void SavePlaylist(OutputChannel? ch = null)
    {
        ch ??= Ctx;
        if (ch != null) PlaylistStore.Save(ch.Items, ch.PlaylistFile);
    }

    /// <summary>Wählt ein Medium des Kontext-Outputs aus (Oberfläche nur, wenn dieser Output gerade angezeigt wird).</summary>
    private void Select(MediaItem? it)
    {
        var ch = Ctx;
        if (ch == null) return;
        ch.Selected = it;
        if (ReferenceEquals(ch, _view))
        {
            MediaList.SelectedItem = it;           // löst MediaList_SelectionChanged aus
            if (it != null) MediaList.ScrollIntoView(it);
        }
        else
        {
            ch.Engine?.LoadCue(it);
            ch.Engine?.Preroll(it);
        }
    }

    // ------------------------------------------------------------------ TCP-API (Companion)

    /// <summary>Liefert eine Fehlermeldung oder null.</summary>
    private string? StartApi()
    {
        if (!_settings.ApiEnabled) return null;
        try
        {
            _api = new CommandServer(_settings.ApiPort, HandleApiCommand);
            _api.Start();
            return null;
        }
        catch (Exception ex)
        {
            AppPaths.Log("API-Start: " + ex);
            _api = null;
            return Loc.T($"API failed to start (port {_settings.ApiPort}): {ex.Message}", $"API-Start fehlgeschlagen (Port {_settings.ApiPort}): {ex.Message}");
        }
    }

    /// <summary>Wird vom API-Thread aufgerufen; die Ausführung läuft auf dem UI-Thread.</summary>
    private Task<string> HandleApiCommand(string line)
    {
        var tcs = new TaskCompletionSource<string>();
        if (_closed || !DispatcherQueue.TryEnqueue(() =>
        {
            try { tcs.SetResult(ExecuteApi(line)); }
            catch (Exception ex) { tcs.SetResult("ERR " + ex.Message); }
        }))
            tcs.SetResult("ERR busy");
        return tcs.Task;
    }

    private string ExecuteApi(string line)
    {
        var parts = line.Split(new[] { ' ', '\t', ':', '=' }, StringSplitOptions.RemoveEmptyEntries).ToList();
        if (parts.Count == 0) return "ERR empty";

        // Output wählen: "OUT2 PLAY NEXT", "O2 PLAY 3" oder "OUT 2 PLAY NEXT"; OUT0 = alle, ohne Präfix gilt Output 1
        int outNr = 0;
        int given = parts.Count;
        var first = parts[0].ToUpperInvariant();
        var m = System.Text.RegularExpressions.Regex.Match(first, @"^(OUT|OUTPUT|O)(\d+)$");
        if (m.Success) { outNr = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture); parts.RemoveAt(0); }
        else if ((first == "OUT" || first == "OUTPUT") && parts.Count > 1 && int.TryParse(parts[1], out var n2)) { outNr = n2; parts.RemoveRange(0, 2); }
        if (parts.Count == 0) return "ERR empty";
        bool all = outNr == 0 && parts.Count < given;

        if (parts[0].Equals("OUTPUTS", StringComparison.OrdinalIgnoreCase) && (all || parts.Count == given))
            return $"OK OUTPUTS {string.Join(",", _channels.Select(c => c.Number))}";

        // LIST ohne Output-Angabe liefert alle Listen, daher vor der Wahl des Ziel-Outputs
        if (parts[0].Equals("LIST", StringComparison.OrdinalIgnoreCase))
            return ListReply.Build(_channels.Select(c => (c.Number, (IReadOnlyList<MediaItem>)c.Items)).ToList(),
                outNr, parts.Skip(1).ToArray());

        // Bei nur einem Output ist OUT0 dasselbe wie der Befehl ohne Präfix, auch in der Antwort
        if (all && _channels.Count > 1) return ExecuteApiAll(parts.ToArray());

        var target = outNr == 0 ? _channels.FirstOrDefault() : _channels.FirstOrDefault(c => c.Number == outNr);
        if (target == null) return outNr == 0 ? "ERR no output" : $"ERR unknown output {outNr}";

        return For(target, () => ExecuteApiCommand(parts.ToArray()));
    }

    /// <summary>Führt etwas mit diesem Output als Ziel aus, unabhängig vom gerade angezeigten.</summary>
    private T For<T>(OutputChannel ch, Func<T> action)
    {
        var saved = _ctx;
        _ctx = ch;
        try { return action(); }
        finally { _ctx = saved; }
    }

    private string ExecuteApiCommand(string[] parts)
    {
        if (_engine == null) return "ERR engine";
        string cmd = parts[0].ToUpperInvariant();
        string arg = parts.Length > 1 ? parts[1].ToUpperInvariant() : "";

        switch (cmd)
        {
            case "PLAY":
                if (arg == "")
                {
                    // pausiert: fortsetzen, sonst gewähltes (bzw. erstes) Medium abspielen
                    if (_engine.State == PlayState.Paused) { _engine.TogglePause(); return "OK PLAY"; }
                    if (_items.Count == 0) return "ERR list empty";
                    StartPlay(Selected ?? _items[0], select: true);
                    return "OK PLAY";
                }
                if (arg == "NEXT") { Advance(+1); return "OK PLAY NEXT"; }
                if (arg == "PREV" || arg == "PREVIOUS" || arg == "BACK") { Advance(-1); return "OK PLAY PREV"; }
                if (int.TryParse(arg, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n))
                {
                    if (n < 1 || n > _items.Count) return $"ERR index {n} (1-{_items.Count})";
                    StartPlay(_items[n - 1], select: true);
                    return "OK PLAY " + n;
                }
                return "ERR argument";

            case "NEXT": Advance(+1); return "OK NEXT";
            case "PREV":
            case "PREVIOUS": Advance(-1); return "OK PREV";

            case "STOP": _engine.Stop(); return "OK STOP";

            case "PAUSE":
                if (arg == "ON" || arg == "1") { if (_engine.State == PlayState.Playing) _engine.TogglePause(); }
                else if (arg == "OFF" || arg == "0") { if (_engine.State == PlayState.Paused) _engine.TogglePause(); }
                else _engine.TogglePause();
                return "OK PAUSE";

            case "STATUS":
                {
                    var cur = _engine.Current;
                    int idx = cur != null ? _items.IndexOf(cur) + 1 : 0;
                    return $"OK STATUS {_engine.State.ToString().ToUpperInvariant()} {idx} {_items.Count}";
                }

            case "POLL":
            case "TIME":
                {
                    // OK POLL <ZUSTAND>;<Index>;<Anzahl>;<Laufzeit>;<Gesamt>;<Rest>;<Name>
                    var cur = _engine.Current;
                    string state = _engine.State.ToString().ToUpperInvariant();
                    int count = _items.Count;
                    if (cur == null)
                        return $"OK POLL {state};0;{count};--:--:--:--;--:--:--:--;--:--:--:--;";

                    double fps = cur.FpsSafe;
                    double total = Math.Max(0.001, _engine.CurrentEnd - _engine.CurrentStart);
                    double elapsed = Math.Clamp(_engine.PositionSec - _engine.CurrentStart, 0, total);
                    return $"OK POLL {state};{_items.IndexOf(cur) + 1};{count};" +
                           $"{Timecode.Format(elapsed, fps)};{Timecode.Format(total, fps)};" +
                           $"{Timecode.Format(Math.Max(0, total - elapsed), fps)};{cur.Name}";
                }

            default: return "ERR unknown command";
        }
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args) => Shutdown();

    /// <summary>Speichert Listen und Einstellungen und gibt Outputs und API-Port frei.</summary>
    private void Shutdown()
    {
        if (_closed) return;
        _closed = true;
        HideIdentify();
        StopWatch();
        try { _api?.Dispose(); } catch { }
        foreach (var ch in _channels)
        {
            try { PlaylistStore.Save(ch.Items, ch.PlaylistFile); } catch { }
            try { ch.Engine?.Dispose(); } catch (Exception ex) { AppPaths.Log("Engine dispose: " + ex); }
            ch.Engine = null;
            try { ch.CueHost?.Dispose(); ch.ProgHost?.Dispose(); } catch { }
        }
        try { _settings.Save(); } catch { }
    }

    // ------------------------------------------------------------------ Layout der nativen Fenster

    /// <summary>16:9 über die Kartenbreite, höchstens 36 % der Fensterhöhe, damit für die Liste genug Platz bleibt.</summary>
    private double FrameWidth(double cell)
    {
        double byHeight = Root.ActualHeight > 0 ? Root.ActualHeight * 0.36 * 16 / 9 : 640;
        return Math.Floor(Math.Max(160, Math.Min(cell > 0 ? cell : 448, byHeight)));
    }

    private void UpdateFrames()
    {
        double w = FrameWidth(CueCell.ActualWidth);
        CueFrame.Width = w; CueFrame.Height = Math.Round(w * 9 / 16);
        double pw = FrameWidth(ProgramCell.ActualWidth);
        ProgramFrame.Width = pw; ProgramFrame.Height = Math.Round(pw * 9 / 16);
        UpdateCueRange();
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        // In schmalen Fenstern bliebe neben den Tasten zu wenig Platz für die große Restzeit
        RemText.FontSize = Math.Clamp(16 + (e.NewSize.Width - 1160) * 0.043, 16, 28);
        UpdateFrames();
        UpdateHosts();
    }

    private void CueCell_SizeChanged(object sender, SizeChangedEventArgs e) { UpdateFrames(); UpdateHosts(); }
    private void ProgramCell_SizeChanged(object sender, SizeChangedEventArgs e) { UpdateFrames(); UpdateHosts(); }

    private void UpdateHosts()
    {
        if (_closed || Root.XamlRoot == null) return;
        Place(_cueHost, CueFrame);
        Place(_progHost, ProgramFrame);
    }

    private void Place(NativeHost? host, FrameworkElement frame)
    {
        if (host == null || frame.ActualWidth < 2) return;
        try
        {
            double scale = Root.XamlRoot.RasterizationScale;
            var p = frame.TransformToVisual(Root).TransformPoint(new Windows.Foundation.Point(0, 0));
            host.SetBounds((int)Math.Round(p.X * scale), (int)Math.Round(p.Y * scale),
                           (int)Math.Round(frame.ActualWidth * scale), (int)Math.Round(frame.ActualHeight * scale));
        }
        catch { /* Element noch nicht im visuellen Baum */ }
    }

    private void SetHostsVisible(bool v)
    {
        _cueHost?.SetVisible(v);
        _progHost?.SetVisible(v);
    }

    // ------------------------------------------------------------------ Dialoge

    private async Task ShowMessage(string title, string text)
    {
        SetHostsVisible(false);
        try
        {
            var dlg = new ContentDialog
            {
                Title = title,
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                CloseButtonText = "OK",
                XamlRoot = Root.XamlRoot,
                DefaultButton = ContentDialogButton.Close
            };
            await dlg.ShowAsync();
        }
        finally { SetHostsVisible(true); }
    }

    // ------------------------------------------------------------------ Import

    private async void AddFiles_Click(object sender, RoutedEventArgs e)
    {
        var picker = new FileOpenPicker();
        WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
        picker.FileTypeFilter.Add("*");
        var files = await picker.PickMultipleFilesAsync();
        if (files == null || files.Count == 0) return;
        await ImportPaths(files.Select(f => f.Path).ToList());
    }

    private void Root_DragOver(object sender, DragEventArgs e)
    {
        if (e.DataView.Contains(StandardDataFormats.StorageItems))
        {
            e.AcceptedOperation = DataPackageOperation.Copy;
            e.DragUIOverride.Caption = Loc.T("Add to list", "Zur Liste hinzufügen");
        }
    }

    private async void Root_Drop(object sender, DragEventArgs e)
    {
        if (!e.DataView.Contains(StandardDataFormats.StorageItems)) return;
        var def = e.GetDeferral();
        try
        {
            var items = await e.DataView.GetStorageItemsAsync();
            var paths = new List<string>();
            foreach (var si in items)
            {
                if (si.IsOfType(StorageItemTypes.Folder)) paths.AddRange(EnumerateFolder(si.Path));
                else paths.Add(si.Path);
            }
            await ImportPaths(paths);
        }
        catch (Exception ex) { AppPaths.Log("Drop: " + ex); Notify(Loc.T("Drop failed: ", "Drop fehlgeschlagen: ") + ex.Message); }
        finally { def.Complete(); }
    }

    private static IEnumerable<string> EnumerateFolder(string dir)
    {
        try
        {
            return Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories)
                            .OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch { return Array.Empty<string>(); }
    }

    private async Task ImportPaths(List<string> paths)
    {
        var wanted = paths.Where(p => !string.IsNullOrEmpty(p) && IsMedia(p)).ToList();
        if (wanted.Count == 0) { Notify(Loc.T("No supported files.", "Keine unterstützten Dateien.")); return; }

        var target = Ctx;               // Ziel-Output beim Start festhalten (Tabwechsel während des Einlesens)
        if (target == null) { Notify(Loc.T("No output available.", "Kein Output vorhanden.")); return; }
        var errors = new List<string>();
        int ok = 0;
        for (int i = 0; i < wanted.Count; i++)
        {
            var path = wanted[i];
            Notify(Loc.T($"Reading item {i + 1}/{wanted.Count}: {Path.GetFileName(path)}…", $"Lese Medium {i + 1}/{wanted.Count}: {Path.GetFileName(path)} …"), sticky: true);
            var (item, err) = await Task.Run(() => MediaProbe.Probe(path));
            if (item == null) { errors.Add($"{Path.GetFileName(path)}: {err}"); continue; }
            target.Items.Add(item);
            ok++;
        }
        SavePlaylist(target);
        Notify((ok == 1 ? Loc.T($"{target.Title}: 1 item added", $"{target.Title}: 1 Medium hinzugefügt") : Loc.T($"{target.Title}: {ok} items added", $"{target.Title}: {ok} Medien hinzugefügt"))
            + (errors.Count > 0 ? Loc.T($", {errors.Count} not imported", $", {errors.Count} nicht importiert") : ""));
        if (errors.Count > 0) await ShowMessage(Loc.T("Not imported", "Nicht importiert"), string.Join("\n", errors.Take(12)));
    }

    // ------------------------------------------------------------------ Liste

    private MediaItem? Selected => Ctx?.Selected;

    private void MediaList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_switching) MarkSelected();
        if (_switching || _view?.Engine == null) return;
        var it = MediaList.SelectedItem as MediaItem;
        _view.Selected = it;
        _view.Engine.LoadCue(it);
        _view.Engine.Preroll(it);     // Standby-Deck vorladen -> sofortiger Start
        ResetCueSlider(_view.Engine.CueItem);
    }

    /// <summary>Nur die gewählte Zeile zeigt Eingabefelder.</summary>
    private void MarkSelected()
    {
        if (_askRemove != null && !ReferenceEquals(_askRemove, MediaList.SelectedItem)) CancelAskRemove();
        if (_view == null) return;
        foreach (var it in _view.Items) it.IsSelected = ReferenceEquals(it, MediaList.SelectedItem);
    }

    private MediaItem? _hovered;

    private void Row_PointerEntered(object sender, PointerRoutedEventArgs e) => SetHovered(ItemOf(sender));
    private void Row_PointerExited(object sender, PointerRoutedEventArgs e) { if (ReferenceEquals(_hovered, ItemOf(sender))) SetHovered(null); }

    private void SetHovered(MediaItem? it)
    {
        if (_hovered != null) _hovered.IsHovered = false;
        _hovered = it;
        if (it != null) it.IsHovered = true;
    }

    private MediaItem? _dragSelected;

    private void MediaList_DragItemsStarting(object sender, DragItemsStartingEventArgs e)
    {
        _listDragging = true;
        _dragSelected = MediaList.SelectedItem as MediaItem;
    }

    private void MediaList_DragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args)
    {
        _listDragging = false;
        SetHovered(null);   // beim Ziehen bleibt die Meldung "Mauszeiger weg" aus
        // Die Liste entfernt die gezogene Zeile kurz und fügt sie neu ein; dabei kann die Auswahl verloren gehen
        if (MediaList.SelectedItem == null && _dragSelected != null && _view?.Items.Contains(_dragSelected) == true)
            MediaList.SelectedItem = _dragSelected;
        _dragSelected = null;
        SavePlaylist();
    }

    private void Remove_Click(object sender, RoutedEventArgs e) => RemoveSelected();

    private void RemoveSelected()
    {
        var ch = _view;
        var it = ch?.Selected;
        if (ch == null || it == null) return;

        if (ReferenceEquals(ch.Engine?.Current, it))
        {
            if (!ReferenceEquals(_askRemove, it))
            {
                Notify(Loc.T($"On air on {ch.Title}. Click again to stop and remove it.", $"Läuft gerade auf {ch.Title}. Zum Stoppen und Entfernen noch einmal klicken."));
                _askRemove = it;
                it.AskRemove = true;
                return;
            }
            ch.Engine!.Stop();
        }
        CancelAskRemove();
        _watchSync?.Ignore(it);

        // Auswahl rückt auf den folgenden Eintrag, am Listenende auf den vorherigen. Vor dem Entfernen,
        // sonst fällt sie kurz auf "nichts" und die Preview wird zwischendurch geleert.
        int i = ch.Items.IndexOf(it);
        var next = i + 1 < ch.Items.Count ? ch.Items[i + 1] : i > 0 ? ch.Items[i - 1] : null;
        if (next != null) Select(next);
        SetHovered(null);
        ch.Items.Remove(it);
        it.IsSelected = false;
        SavePlaylist(ch);
        // Der Fokus saß in der entfernten Zeile; ohne ihn liefen Entf und die Presenter-Tasten ins Leere
        if (next != null) (MediaList.ContainerFromItem(next) as Control)?.Focus(FocusState.Programmatic);

        _undo.Push(() => PutBack(ch, it, i));
        Notify(Loc.T($"{it.Name} removed", $"{it.Name} entfernt"), offerUndo: true);
    }

    private void PutBack(OutputChannel ch, MediaItem it, int index)
    {
        // Der Watchfolder kann dieselbe Datei inzwischen selbst wieder aufgenommen haben
        if (ch.Items.Contains(it) || (_watchSync?.IsManaged(ch.Number, it.Path) == true &&
            ch.Items.Any(x => x.Path.Equals(it.Path, StringComparison.OrdinalIgnoreCase)))) return;
        ch.Items.Insert(Math.Min(index, ch.Items.Count), it);
        For(ch, () => { Select(it); return true; });
        SavePlaylist(ch);
    }

    private void Move(int delta)
    {
        var it = Selected;
        if (it == null) return;
        int i = _items.IndexOf(it), j = i + delta;
        if (j < 0 || j >= _items.Count) return;
        _items.Move(i, j);
        Select(it);
        SavePlaylist();
    }

    // ------------------------------------------------------------------ Program

    private void Play_Click(object sender, RoutedEventArgs e)
    {
        var it = Selected ?? _items.FirstOrDefault();
        if (it != null) StartPlay(it);
    }

    private void RowPlay_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.Tag is MediaItem it)
        {
            Select(it);
            StartPlay(it);
        }
    }

    private void StartPlay(MediaItem it, bool select = false)
    {
        if (_engine == null) return;
        if (select && !ReferenceEquals(Selected, it)) Select(it);   // lädt Preview und Standby-Deck vor
        if (!CanPlay(it)) return;
        if (!_engine.Play(it)) { Notify(Loc.T("Playback failed: ", "Abspielen fehlgeschlagen: ") + it.Name); return; }

        PrerollAfter(it);
    }

    private bool CanPlay(MediaItem it)
    {
        if (!File.Exists(it.Path))
        {
            // Startet trotzdem: Die Engine zeigt dafür das Ersatzbild "File removed"
            it.IsBusy = false;
            it.IsMissing = true;
            Notify(Loc.T("File not found: ", "Datei nicht gefunden: ") + it.Name);
            return true;
        }
        if (it.IsBusy) { Notify(Loc.T("File is being replaced: ", "Datei wird gerade ersetzt: ") + it.Name); return false; }
        it.IsMissing = false;
        return true;
    }

    /// <summary>Lädt das nächste Medium im Standby-Deck vor, damit "Weiter" ohne Ladezeit schaltet.</summary>
    private void PrerollAfter(MediaItem it)
    {
        if (_engine == null) return;
        int idx = _items.IndexOf(it);
        if (idx >= 0 && Neighbour(_items, idx, +1) is { } next) _engine.Preroll(next);
    }

    // ------------------------------------------------------------------ Weiter / Zurück (USB-Presenter)

    private void Next_Click(object sender, RoutedEventArgs e) => Advance(+1);
    private void Prev_Click(object sender, RoutedEventArgs e) => Advance(-1);

    /// <summary>
    /// Weiter schaltet das nächste Medium der Liste auf die Ausgabe, nach dem letzten wieder das erste.
    /// Zurück schaltet das vorherige und bleibt am Anfang der Liste stehen.
    /// </summary>
    private void Advance(int delta)
    {
        if (AdvanceTarget(delta) is { } it) StartPlay(it, select: true);
    }

    /// <summary>Medium, auf das Weiter/Zurück schaltet; null am Anfang der Liste oder wenn nichts abspielbar ist.</summary>
    private MediaItem? AdvanceTarget(int delta)
    {
        if (_engine == null || _items.Count == 0) return null;

        var baseItem = _engine.Upcoming ?? _engine.Current;   // schnelles Weiter-Weiter zählt ab dem Medium, das gleich startet
        if (baseItem == null || ReferenceEquals(baseItem, Ctx?.SyncItem))
        {
            // noch nichts auf Sendung (oder nur der Sync-Test): erste Taste startet das gewählte (bzw. erste) Medium
            return Selected ?? _items[0];
        }

        int idx = _items.IndexOf(baseItem);
        if (idx < 0) idx = Math.Max(0, Selected != null ? _items.IndexOf(Selected) : 0);
        var target = Neighbour(_items, idx, delta);
        if (target == null)
            Notify(delta > 0 ? Loc.T("No playable item in the list.", "Kein abspielbares Medium in der Liste.") : Loc.T("Start of list.", "Anfang der Liste."));
        return target;
    }

    /// <summary>
    /// Nächstes Medium in dieser Richtung; gerade überschriebene Dateien werden übersprungen. Fehlende nicht, für sie
    /// erscheint das Ersatzbild.
    /// Vorwärts geht es nach dem letzten beim ersten weiter, notfalls bis zum Ausgangspunkt selbst.
    /// </summary>
    private static MediaItem? Neighbour(IList<MediaItem> items, int index, int delta)
    {
        for (int n = 1; n <= items.Count; n++)
        {
            int i = index + n * delta;
            if (i < 0) return null;
            var it = items[i % items.Count];
            if (it.IsBusy) continue;
            if (!File.Exists(it.Path)) it.IsMissing = true;
            return it;
        }
        return null;
    }

    private void Root_PreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        // Eingabe in Textfeldern/Auswahlfeldern nicht stören (Pfeiltasten gehören dort dem Feld)
        bool editing = e.OriginalSource is TextBox or ComboBox or ComboBoxItem or Slider;

        if (e.Key is VirtualKey.Up or VirtualKey.Down && (e.KeyStatus.IsMenuKeyDown || IsDown(VirtualKey.Menu)))
        {
            e.Handled = true;
            Move(e.Key == VirtualKey.Up ? -1 : +1);
            return;
        }
        if (!editing && (e.Key == VirtualKey.Delete || (e.Key == VirtualKey.Z && IsDown(VirtualKey.Control))))
        {
            e.Handled = true;
            if (e.Key == VirtualKey.Delete) RemoveSelected();
            else Undo();
            return;
        }

        int delta = 0;
        switch (e.Key)
        {
            case VirtualKey.PageDown: delta = +1; break;   // Presenter "Weiter"
            case VirtualKey.PageUp: delta = -1; break;     // Presenter "Zurück"
            case VirtualKey.Right when !editing: delta = +1; break;
            case VirtualKey.Left when !editing: delta = -1; break;
        }
        if (delta == 0) return;

        e.Handled = true;
        Advance(delta);
    }

    private static bool IsDown(VirtualKey key) =>
        InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    private void Pause_Click(object sender, RoutedEventArgs e) => _engine?.TogglePause();
    private void Stop_Click(object sender, RoutedEventArgs e) => _engine?.Stop();

    private void ToggleOutput_Click(object sender, RoutedEventArgs e)
    {
        _engine?.ToggleOutput();
        if (_view != null) UpdateOutputTexts(_view);
    }

    private void OnStateChanged()
    {
        if (_closed || _engine == null) return;
        var state = _engine.State;
        bool any = _engine.Current != null;
        PauseBtn.IsEnabled = StopBtn.IsEnabled = any;
        bool waiting = state is PlayState.Paused or PlayState.Held;
        PauseBtn.Background = waiting ? (Brush)Application.Current.Resources["NoticeBrush"] : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        PauseBtn.Foreground = (Brush)Application.Current.Resources[waiting ? "DarkInkBrush" : "InkBrush"];
        SetTip(PauseBtn, state switch
        {
            PlayState.Paused => Loc.T("Resume", "Weiterspielen"),
            PlayState.Held => Loc.T("Play again from the start", "Von vorn abspielen"),
            _ => "Pause"
        });
        NowText.Text = _engine.Current?.Name ?? Loc.T("Black", "Schwarz");
        if (!any) ClearProgramTimes();
        UpdateAfterText();
    }

    private static void SetTip(FrameworkElement element, string text)
    {
        ToolTipService.SetToolTip(element, text);
        AutomationProperties.SetName(element, text);
    }

    /// <summary>Was nach dem laufenden Medium passiert. Ohne Dateizugriff, denn es läuft bei jeder Änderung der Liste.</summary>
    private void UpdateAfterText()
    {
        var engine = _view?.Engine;
        var cur = engine?.Current;
        AfterText.Text =
            cur == null ? ""
            : engine!.State == PlayState.Held ? Loc.T("Holding the last frame", "Letztes Bild steht")
            : cur.Mode == LoopMode.Loop ? "Loop"
            : cur.EndAction == EndAction.Stop ? Loc.T("Then black", "Danach Schwarz")
            : cur.EndAction == EndAction.Pause ? Loc.T("Then holds the last frame", "Danach Standbild")
            : Following(cur) is { } next ? Loc.T("Then ", "Danach ") + next.Name
            : Loc.T("Then black", "Danach Schwarz");
    }

    private MediaItem? Following(MediaItem it)
    {
        var items = _view!.Items;
        int i = items.IndexOf(it);
        if (i < 0) return null;
        return Enumerable.Range(1, items.Count).Select(n => items[(i + n) % items.Count]).FirstOrDefault(x => !x.IsBusy);
    }

    private void ClearProgramTimes()
    {
        ElapsedText.Text = TotalText.Text = RemText.Text = "--:--:--:--";
        RemText.Foreground = MutedText;
        PosFill.Width = 0;
    }

    private static readonly SolidColorBrush LastSeconds = new(Windows.UI.Color.FromArgb(0xFF, 0xFF, 0x8A, 0x80));

    private void OnTick()
    {
        if (_closed || _engine == null) return;

        // Program
        var cur = _engine.Current;
        if (cur != null)
        {
            double fps = cur.FpsSafe;
            var (elapsed, total, rest) = Times(_engine);
            ElapsedText.Text = Timecode.Format(elapsed, fps);
            TotalText.Text = Timecode.Format(total, fps);
            RemText.Text = Timecode.Format(rest, fps);
            bool ending = rest <= 10 && cur.Mode != LoopMode.Loop && _engine.State != PlayState.Held;
            RemText.Foreground = ending ? LastSeconds : (Brush)Application.Current.Resources["InkBrush"];
            if (PosFill.Parent is FrameworkElement track) PosFill.Width = track.ActualWidth * elapsed / total;
        }

        // Preview
        var cue = _engine.CueItem;
        if (cue != null)
        {
            double pos = Math.Clamp(_engine.CuePositionSec, 0, cue.Duration);
            CueText.Text = Timecode.Format(pos, cue.FpsSafe);
            if (!_cueDragging)
            {
                _cueUpdating = true;
                try { CueSlider.Value = pos; } finally { _cueUpdating = false; }
            }
            ShowCuePlaying(_engine.CuePlaying);
        }
    }

    // ------------------------------------------------------------------ Preview

    private bool? _cueShownPlaying;

    private void ShowCuePlaying(bool playing)
    {
        if (_cueShownPlaying == playing) return;
        _cueShownPlaying = playing;
        CuePlayIcon.Glyph = playing ? "\uE769" : "\uE768";
        SetTip(CuePlayBtn, playing ? Loc.T("Pause the preview", "Vorschau anhalten") : Loc.T("Play the preview", "Vorschau abspielen"));
    }

    /// <summary>Heller Abschnitt der Zeitleiste zwischen Start und Ende.</summary>
    private void UpdateCueRange()
    {
        const double thumb = 18;   // der Regler läuft von halber zu halber Griffbreite
        var it = _view?.Engine?.CueItem;
        double width = CueSlider.ActualWidth - thumb;
        if (it == null || it.IsImage || it.Duration <= 0 || width <= 0) { CueRange.Width = 0; return; }
        CueRange.Margin = new Thickness(thumb / 2 + width * it.StartSec / it.Duration, 0, 0, 0);
        CueRange.Width = Math.Max(2, width * (it.EndEff - it.StartSec) / it.Duration);
    }

    private void ResetCueSlider(MediaItem? it)
    {
        _cueUpdating = true;
        try
        {
            bool playable = it != null && !it.IsImage;
            CueSlider.IsEnabled = CueSetStartBtn.IsEnabled = CueSetEndBtn.IsEnabled = playable;
            foreach (var b in CueTransport.Children.OfType<Button>()) b.IsEnabled = playable;
            CueSlider.Maximum = it != null ? Math.Max(0.1, it.Duration) : 1;
            CueSlider.StepFrequency = it != null ? 1.0 / it.FpsSafe : 0.01;
            CueSlider.Value = 0;
        }
        finally { _cueUpdating = false; }

        CueText.Text = it == null ? "--:--:--:--" : Timecode.Format(it.StartSec, it.FpsSafe);
        CueName.Text = _view?.Selected?.Name ?? "";
        _cueShownPlaying = null;
        ShowCuePlaying(false);
        UpdateCueRange();
    }

    private void CueSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_cueUpdating || _engine == null) return;
        _engine.CueSeek(e.NewValue);
    }

    private void CuePlay_Click(object sender, RoutedEventArgs e) => _engine?.CueTogglePlay();
    private void CueStepBack_Click(object sender, RoutedEventArgs e) => _engine?.CueStep(false);
    private void CueStepFwd_Click(object sender, RoutedEventArgs e) => _engine?.CueStep(true);
    private void CueGoStart_Click(object sender, RoutedEventArgs e) => _engine?.CueSeek(Selected?.StartSec ?? 0);
    private void CueGoEnd_Click(object sender, RoutedEventArgs e)
    {
        var it = Selected;
        if (it != null) _engine?.CueSeek(Math.Max(0, it.EndEff - 1.0 / it.FpsSafe));
    }

    private void CueSetStart_Click(object sender, RoutedEventArgs e)
    {
        var it = _engine?.CueItem;
        if (it == null || _engine == null) return;
        double t = Timecode.SnapToFrame(_engine.CuePositionSec, it.FpsSafe);
        if (t >= it.EndEff) { Notify(Loc.T("The start time must be before the end time.", "Startzeit muss vor der Endzeit liegen.")); return; }
        it.StartSec = t;
        AfterTimingChange(it);
    }

    private void CueSetEnd_Click(object sender, RoutedEventArgs e)
    {
        var it = _engine?.CueItem;
        if (it == null || _engine == null) return;
        double t = Timecode.SnapToFrame(_engine.CuePositionSec, it.FpsSafe);
        if (t <= it.StartSec) { Notify(Loc.T("The end time must be after the start time.", "Endzeit muss nach der Startzeit liegen.")); return; }
        it.EndSec = t >= it.Duration - 0.001 ? 0 : t;
        AfterTimingChange(it);
    }

    private void AfterTimingChange(MediaItem it)
    {
        SavePlaylist();
        if (_engine?.Current == it) _engine.ApplyLoopLive(it);
        UpdateCueRange();
        UpdateAfterText();
    }

    // ------------------------------------------------------------------ Zellen bearbeiten

    private static MediaItem? ItemOf(object sender) => (sender as FrameworkElement)?.Tag as MediaItem;

    private void Cell_GotFocus(object sender, RoutedEventArgs e)
    {
        if (sender is TextBox tb) tb.SelectAll();
    }

    /// <summary>Loop, Stop, Pause und Weiter als eine Auswahl; gespeichert bleiben sie als Mode und EndAction.</summary>
    private void AtEnd_Click(object sender, RoutedEventArgs e)
    {
        if (ItemOf(sender) is not { } it) return;
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };

        void Add(LoopMode mode, EndAction action, string text, string hint)
        {
            var entry = new MenuFlyoutItem
            {
                Text = text, KeyboardAcceleratorTextOverride = hint, MinWidth = 210,
                Icon = new FontIcon { Glyph = UiConv.AtEndGlyph(mode, action) }
            };
            entry.Click += (_, _) => SetAtEnd(it, mode, action);
            menu.Items.Add(entry);
        }
        Add(LoopMode.Loop, it.EndAction, "Loop", "");
        Add(LoopMode.Once, EndAction.Stop, "Stop", Loc.T("Black", "Schwarz"));
        Add(LoopMode.Once, EndAction.Pause, "Pause", Loc.T("Last frame", "Letztes Bild"));
        Add(LoopMode.Once, EndAction.Next, Loc.T("Next", "Weiter"), Loc.T("Next item", "Nächstes"));
        menu.ShowAt((FrameworkElement)sender);
    }

    private void SetAtEnd(MediaItem it, LoopMode mode, EndAction action)
    {
        if (it.Mode == mode && it.EndAction == action) return;
        bool modeChanged = it.Mode != mode;
        it.EndAction = action;
        it.Mode = mode;
        if (modeChanged) AfterTimingChange(it);   // schaltet auch ein laufendes Medium um
        else { SavePlaylist(); UpdateAfterText(); }
    }

    private void MuteCell_Click(object sender, RoutedEventArgs e)
    {
        var it = ItemOf(sender);
        if (it == null || !it.HasAudio) return;
        it.Muted = !it.Muted;
        _engine?.ApplyMuteLive(it);
        SavePlaylist();
    }

    // Start
    private void StartCell_LostFocus(object sender, RoutedEventArgs e) => CommitStart(sender);
    private void StartCell_KeyDown(object sender, KeyRoutedEventArgs e) { if (e.Key == VirtualKey.Enter) { CommitStart(sender); e.Handled = true; } }

    private void CommitStart(object sender)
    {
        var it = ItemOf(sender);
        if (it == null || sender is not TextBox tb) return;
        if (Timecode.TryParse(tb.Text, it.FpsSafe, out var sec))
        {
            sec = Timecode.SnapToFrame(sec, it.FpsSafe);
            if (sec >= 0 && sec < it.EndEff) { it.StartSec = sec; AfterTimingChange(it); return; }
        }
        it.StartSec = it.StartSec;           // zurücksetzen -> Anzeige aktualisieren
        tb.Text = it.StartText;
    }

    // Ende
    private void EndCell_LostFocus(object sender, RoutedEventArgs e) => CommitEnd(sender);
    private void EndCell_KeyDown(object sender, KeyRoutedEventArgs e) { if (e.Key == VirtualKey.Enter) { CommitEnd(sender); e.Handled = true; } }

    private void CommitEnd(object sender)
    {
        var it = ItemOf(sender);
        if (it == null || sender is not TextBox tb) return;
        if (Timecode.TryParse(tb.Text, it.FpsSafe, out var sec))
        {
            sec = Timecode.SnapToFrame(sec, it.FpsSafe);
            if (sec > it.StartSec)
            {
                it.SetEnd(sec);
                AfterTimingChange(it);
                return;
            }
        }
        it.EndSec = it.EndSec;
        tb.Text = it.EndText;
    }

    // Pegel
    private void VolCell_LostFocus(object sender, RoutedEventArgs e) => CommitVolume(sender);
    private void VolCell_KeyDown(object sender, KeyRoutedEventArgs e) { if (e.Key == VirtualKey.Enter) { CommitVolume(sender); e.Handled = true; } }

    private void CommitVolume(object sender)
    {
        var it = ItemOf(sender);
        if (it == null || sender is not TextBox tb) return;
        var text = tb.Text.Replace("dB", "", StringComparison.OrdinalIgnoreCase).Replace(',', '.').Trim();
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var db))
        {
            SetVolume(it, db);
            return;
        }
        it.VolumeDb = it.VolumeDb;
        tb.Text = it.VolumeText;
    }

    private void LevelSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        // Nur Eingaben des Benutzers: beim Aufbau und Wiederverwenden einer Zeile setzt auch die Bindung den Wert
        if (sender is not Slider { FocusState: not FocusState.Unfocused } || ItemOf(sender) is not { IsSelected: true } it) return;
        if (Math.Abs(it.VolumeDb - e.NewValue) >= 0.05) SetVolume(it, e.NewValue);
    }

    private void VolCell_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        var it = ItemOf(sender);
        if (it == null) return;
        int delta = e.GetCurrentPoint(null).Properties.MouseWheelDelta;
        if (delta == 0) return;
        SetVolume(it, it.VolumeDb + (delta > 0 ? 0.5 : -0.5));
        e.Handled = true;
    }

    private void SetVolume(MediaItem it, double db)
    {
        it.VolumeDb = Math.Round(Math.Clamp(db, -12, 12) * 10) / 10;
        _engine?.ApplyVolumeLive(it);
        SavePlaylist();
    }
}
