using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using PhrMultiCue.Engine;
using PhrMultiCue.Helpers;
using PhrMultiCue.Models;
using PhrMultiCue.Mpv;
using PhrMultiCue.Native;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI;

namespace PhrMultiCue;

// Einstellungsdialog: links die Bereiche, rechts der gewählte. Er liegt über dem ganzen Fenster, die Monitore sind solange verborgen.
public sealed partial class MainWindow
{
    private static Brush Res(string key) => (Brush)Application.Current.Resources[key];
    private static Brush MutedText => Res("MutedBrush");

    private static Button StyledButton(string style, string text, string? glyph = null)
    {
        var button = new Button { Style = (Style)Application.Current.Resources[style] };
        SetLabel(button, text, glyph);
        return button;
    }

    private static void SetLabel(Button button, string text, string? glyph)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        if (glyph != null) row.Children.Add(new FontIcon { Glyph = glyph, FontSize = 16 });
        row.Children.Add(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center });
        button.Content = row;
        AutomationProperties.SetName(button, text);
    }

    /// <summary>Eingeschaltet erscheint die Schaltfläche hell.</summary>
    private static void SetActive(Button button, bool active)
    {
        button.Background = Res(active ? "InkBrush" : "RaisedBrush");
        button.Foreground = Res(active ? "DarkInkBrush" : "InkBrush");
    }

    /// <summary>Zeile, in der das Element an <paramref name="stretch"/> den freien Platz bekommt.</summary>
    private static Grid Row(int stretch, params FrameworkElement[] children)
    {
        var g = new Grid { ColumnSpacing = 10 };
        for (int i = 0; i < children.Length; i++)
        {
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = i == stretch ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            Grid.SetColumn(children[i], i);
            g.Children.Add(children[i]);
        }
        return g;
    }

    /// <summary>Verteilt die Elemente auf gleich breite Spalten.</summary>
    private static Grid Columns(int columns, double spacing, params FrameworkElement[] children)
    {
        var g = new Grid { ColumnSpacing = spacing, RowSpacing = spacing };
        for (int c = 0; c < columns; c++)
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < children.Length; i++)
        {
            if (i % columns == 0) g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(children[i], i % columns);
            Grid.SetRow(children[i], i / columns);
            g.Children.Add(children[i]);
        }
        return g;
    }

    private static TextBlock Label(string text, double size = 14, bool strong = false, double width = double.NaN) => new()
    {
        Text = text, FontSize = size, Width = width, VerticalAlignment = VerticalAlignment.Center,
        FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap
    };

    private static ToggleSwitch Switch(bool on, string name)
    {
        var toggle = new ToggleSwitch { IsOn = on, OnContent = "", OffContent = "", MinWidth = 0, Width = 44, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(toggle, name);
        return toggle;
    }

    private static ComboBox ChoiceBox(string name, List<Choice> choices, string value)
    {
        var box = new ComboBox { HorizontalAlignment = HorizontalAlignment.Stretch, MinHeight = 40, CornerRadius = new CornerRadius(9) };
        AutomationProperties.SetName(box, name);
        foreach (var c in choices) box.Items.Add(new ComboBoxItem { Content = c.Label, Tag = c.Value, IsEnabled = c.Enabled });
        box.SelectedIndex = Math.Max(0, choices.FindIndex(c => c.Value == value && c.Enabled));
        return box;
    }

    private static string Chosen(ComboBox box) => (box.SelectedItem as ComboBoxItem)?.Tag as string ?? "";

    /// <summary>Behält ein gerade nicht angeschlossenes Gerät als Auswahl, damit Speichern es nicht verwirft.</summary>
    private static List<Choice> WithCurrent(List<Choice> choices, string value) =>
        choices.Any(c => c.Value == value)
            ? choices
            : choices.Append(new Choice(Loc.T("Not connected: ", "Nicht angeschlossen: ") + value, value)).ToList();

    /// <summary>Kachel eines Outputs in seiner Farbe. <c>Read</c> liefert die gewählten Werte.</summary>
    private static (FrameworkElement View, Func<(string Screen, string Audio)> Read) BuildOutputTile(
        int number, OutputConfig cfg, List<Choice> screens, List<Choice> audio, Action changed)
    {
        bool used = cfg.Screen != "OFF";
        string title = $"Output {number}";
        string screen = used ? cfg.Screen : "";   // beim Einschalten zuerst "Automatisch"

        var badge = OutputBadge.Create(number, 36);
        var name = Label(title, 16, strong: true);
        var toggle = Switch(used, title);
        var header = Row(1, badge, name, toggle);
        header.ColumnSpacing = 12;

        string audioName = Loc.T("Audio", "Ton");
        var screenBox = ChoiceBox($"{title}: Display", WithCurrent(screens, screen), screen);
        var audioBox = ChoiceBox($"{title}: {audioName}", WithCurrent(audio, cfg.AudioDevice), cfg.AudioDevice);
        var fields = new StackPanel { Spacing = 8 };
        fields.Children.Add(Row(1, Label("Display", width: 52), screenBox));
        fields.Children.Add(Row(1, Label(audioName, width: 52), audioBox));

        var panel = new StackPanel { Spacing = 14 };
        panel.Children.Add(header);
        panel.Children.Add(fields);
        // Feste Mindesthöhe: beim Ein- und Ausschalten verschiebt sich nichts
        var tile = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(14), MinHeight = 166, Child = panel };

        void Update()
        {
            fields.Visibility = toggle.IsOn ? Visibility.Visible : Visibility.Collapsed;
            badge.Opacity = name.Opacity = toggle.IsOn ? 1 : 0.45;
            tile.Background = toggle.IsOn ? OutputBadge.Brush(number, 0x26) : new SolidColorBrush(Color.FromArgb(0x0A, 0xFF, 0xFF, 0xFF));
        }
        toggle.Toggled += (_, _) => { Update(); changed(); };
        screenBox.SelectionChanged += (_, _) => changed();
        audioBox.SelectionChanged += (_, _) => changed();
        Update();

        return (tile, () => (toggle.IsOn ? Chosen(screenBox) : "OFF", Chosen(audioBox)));
    }

    // ------------------------------------------------------------------ Identify

    private readonly List<IdentifyWindow> _identify = new();

    /// <summary>Zeigt auf jedem Display die Nummern der Outputs, die nach der übergebenen Auswahl dort laufen. Liefert die Zahl der Displays.</summary>
    private int ShowIdentify(IEnumerable<string> screens)
    {
        HideIdentify();
        var byDisplay = screens
            .Select((setting, i) => (Number: i + 1, Screen: setting == "OFF" ? null : PlaybackEngine.ResolveScreen(setting, i + 1)))
            .Where(x => x.Screen != null)
            .GroupBy(x => x.Screen!);
        foreach (var display in byDisplay)
        {
            var w = new IdentifyWindow(display.Select(x => x.Number).ToList());
            _identify.Add(w);   // vor dem Anzeigen, damit es auch nach einem Fehler geschlossen wird
            w.ShowOn(display.Key);
        }
        return _identify.Count;
    }

    private void HideIdentify()
    {
        foreach (var w in _identify) w.Close();
        _identify.Clear();
    }

    /// <summary>Startet die Anwendung neu. Erst nach dem Aufräumen, damit die neue Instanz Listen und API-Port frei vorfindet.</summary>
    private void Restart()
    {
        Shutdown();
        var start = new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = true };
        // Der Schalter wird nicht gespeichert; hier soll er so bleiben, wie er gerade steht. Der Ordner ist gespeichert.
        if (_watchEnabled) start.Arguments = WatchStartOption.Name + " enable";
        try { Process.Start(start)?.Dispose(); }
        catch (Exception ex) { AppPaths.Log("Neustart: " + ex); }
        Application.Current.Exit();
    }

    /// <summary>Alles, was erst nach einem Neustart gilt, als ein Vergleichswert.</summary>
    private static string RestartKey(IEnumerable<(string Screen, string Audio)> outputs, string hwDec, bool api, int port) =>
        string.Join("|", outputs.Select(o => o.Screen == "OFF" ? "OFF" : $"{o.Screen};{o.Audio}")) + $"|{hwDec}|{(api ? port : 0)}";

    private string CurrentRestartKey() =>
        RestartKey(_settings.Outputs.Select(o => (o.Screen, o.AudioDevice)), _settings.HwDec, _settings.ApiEnabled, _settings.ApiPort);

    /// <summary>Stand, mit dem die App läuft. Gespeichertes kann davon abweichen, bis neu gestartet wird.</summary>
    private readonly string _runningKey;

    /// <summary>Watchfolder: Schalter und Pfad. Ausschalten behält den Pfad, er muss nicht neu gesucht werden.</summary>
    private (FrameworkElement View, TextBox Path, ToggleSwitch Enabled) BuildWatchFolderPage()
    {
        string title = Loc.T("Watch folder", "Watchfolder");
        var path = new TextBox { Text = _settings.WatchFolder, PlaceholderText = Loc.T("No folder selected", "Kein Ordner gewählt"),
                                 MinHeight = 40, CornerRadius = new CornerRadius(9), VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(path, title);
        var pick = StyledButton("PillButtonStyle", Loc.T("Browse", "Auswählen"), "\uE8B7");
        pick.Background = Res("RaisedBrush");
        pick.Height = 40;
        var enabled = Switch(_watchEnabled, title);
        pick.Click += async (_, _) =>
        {
            try
            {
                // Startet unter "Videos", danach merkt sich Windows den zuletzt gewählten Ordner. Die eigene Kennung
                // trennt das vom Dialog "Medien hinzufügen".
                var picker = new FolderPicker
                {
                    SuggestedStartLocation = PickerLocationId.VideosLibrary,
                    SettingsIdentifier = "Watchfolder"
                };
                WinRT.Interop.InitializeWithWindow.Initialize(picker, _hwnd);
                picker.FileTypeFilter.Add("*");
                var folder = await picker.PickSingleFolderAsync();
                if (folder == null) return;
                // Die Videos-Bibliothek selbst hat keinen Pfad: dann den Ordner dahinter nehmen
                if (!string.IsNullOrEmpty(folder.Path)) path.Text = folder.Path;
                else if (folder.IsEqual(KnownFolders.VideosLibrary))
                    path.Text = Environment.GetFolderPath(Environment.SpecialFolder.MyVideos);
            }
            catch (Exception ex) { AppPaths.Log("Ordnerauswahl: " + ex); }
        };

        // Zwei Bilder statt Erklärung: welcher Ordner welche Liste füllt
        static FrameworkElement Fills(string folder, int output) => Row(1,
            new FontIcon { Glyph = "\uE8B7", FontSize = 18 }, Label(folder),
            new FontIcon { Glyph = "\uE72A", FontSize = 14, Foreground = MutedText }, OutputBadge.Create(output, 26));
        static Border Picture(string heading, params FrameworkElement[] rows)
        {
            var panel = new StackPanel { Spacing = 10 };
            panel.Children.Add(Label(heading, strong: true));
            foreach (var row in rows) panel.Children.Add(row);
            return new Border { Background = Res("ControlBrush"), CornerRadius = new CornerRadius(14), Padding = new Thickness(16), Child = panel };
        }

        var header = Row(0, Label(title, 16, strong: true),
            new TextBlock { Text = Loc.T("Off after every start", "Nach jedem Start aus"), Foreground = MutedText, FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, enabled);
        var page = new StackPanel { Spacing = 18 };
        page.Children.Add(header);
        page.Children.Add(Row(0, path, pick));
        page.Children.Add(Columns(2, 12,
            Picture(Loc.T("Without subfolders", "Ohne Unterordner"), Fills(Loc.T("Your folder", "Dein Ordner"), 1)),
            Picture(Loc.T("With subfolders", "Mit Unterordnern"), Enumerable.Range(1, AppSettings.MaxOutputs).Select(n => Fills("Display" + n, n)).ToArray())));
        return (page, path, enabled);
    }

    private enum SettingsResult { Cancel, Save, Restart }

    private async void Settings_Click(object sender, RoutedEventArgs e)
    {
        var window = Root.XamlRoot.Size;
        double width = Math.Clamp(window.Width - 60, 560, 1000);
        double height = Math.Clamp(window.Height - 60, 360, 600);

        // Display 1 = Hauptdisplay mit der App; Outputs laufen auf Display 2, 3, …
        var screenChoices = new List<Choice> { new(Loc.T("Automatic", "Automatisch"), "") };
        var screens = Win32.GetScreens();
        if (screens.Any(x => x.IsPrimary))
            screenChoices.Add(new(Loc.T("Display 1, this window", "Display 1, diese Oberfläche"), "MAIN", Enabled: false));
        foreach (var s in screens.Where(x => !x.IsPrimary).OrderBy(x => x.DeviceName, StringComparer.OrdinalIgnoreCase))
            screenChoices.Add(new($"Display {DisplayNumber(s)}, {s.Width}×{s.Height}", s.DeviceName));
        screenChoices.Add(new(Loc.T("Test window", "Testfenster"), "WINDOW"));

        var audioChoices = new List<Choice> { new(Loc.T("Windows default device", "Windows-Standardgerät"), "") };
        foreach (var (name, desc) in AudioDevices.List())
            audioChoices.Add(new(desc, name));

        var hwChoices = new List<Choice>
        {
            new(Loc.T("Automatic (safe)", "Automatisch (sicher)"), "auto-safe"),
            new(Loc.T("Automatic", "Automatisch"), "auto"),
            new("Direct3D 11", "d3d11va"),
            new(Loc.T("Off (software)", "Aus (Software)"), "no")
        };
        if (hwChoices.All(c => c.Value != _settings.HwDec)) hwChoices.Add(new(_settings.HwDec, _settings.HwDec));   // von Hand eingetragen
        var languageChoices = new List<Choice> { new("English", Loc.English), new("Deutsch", Loc.GermanCode) };

        var result = SettingsResult.Cancel;
        ContentDialog? dlg = null;
        void CloseWith(SettingsResult r) { result = r; dlg?.Hide(); }

        // ---- Fußzeile
        var note = new TextBlock { FontSize = 14, Foreground = Res("NoticeBrush"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetLiveSetting(note, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        var cancel = StyledButton("PillButtonStyle", Loc.T("Cancel", "Abbrechen"));
        var saveOnly = StyledButton("PillButtonStyle", Loc.T("Save", "Speichern"));
        var save = StyledButton("MainButtonStyle", Loc.T("Save", "Speichern"));
        var restart = StyledButton("MainButtonStyle", Loc.T("Save and restart", "Speichern und neu starten"));
        foreach (var b in new[] { cancel, saveOnly }) { b.Height = 44; b.CornerRadius = new CornerRadius(22); b.Padding = new Thickness(18, 0, 18, 0); b.FontSize = 14; }
        cancel.Click += (_, _) => CloseWith(SettingsResult.Cancel);
        saveOnly.Click += (_, _) => CloseWith(SettingsResult.Save);
        save.Click += (_, _) => CloseWith(SettingsResult.Save);

        // Läuft gerade etwas, braucht es einen zweiten Klick
        Button? asked = null;
        bool Confirmed(Button button, bool interrupts, string question)
        {
            if (asked == button || !interrupts) { asked = null; return true; }
            asked = button;
            note.Text = question + Loc.T(" Click again.", " Noch einmal klicken.");
            return false;
        }
        bool AnyPlaying() => _channels.Any(c => c.Engine?.Current != null);
        restart.Click += (_, _) =>
        {
            if (Confirmed(restart, AnyPlaying(), Loc.T("This interrupts all outputs.", "Unterbricht alle Outputs."))) CloseWith(SettingsResult.Restart);
        };

        // ---- Outputs
        var outputs = new List<(FrameworkElement View, Func<(string Screen, string Audio)> Read)>();
        var identify = StyledButton("PillButtonStyle", Loc.T("Identify", "Identifizieren"), "\uE7F4");
        ToolTipService.SetToolTip(identify, Loc.T("Shows the number of the output on every display", "Zeigt auf jedem Display die Nummer des Outputs"));
        bool identifying = false;
        void UpdateIdentify()
        {
            SetActive(identify, identifying);
            if (!identifying) { HideIdentify(); return; }
            try
            {
                // Folgt der Auswahl in den Kacheln, auch bevor sie gespeichert ist
                if (ShowIdentify(outputs.Select(o => o.Read().Screen)) == 0)
                    note.Text = Loc.T("No active output has a connected display.", "Kein aktiver Output hat ein angeschlossenes Display.");
            }
            catch (Exception ex)
            {
                AppPaths.Log("Identify: " + ex);
                note.Text = Loc.T("Identify failed: ", "Identifizieren fehlgeschlagen: ") + ex.Message;
            }
        }
        identify.Click += (_, _) => { asked = null; note.Text = ""; identifying = !identifying; UpdateIdentify(); };
        SetActive(identify, false);

        var sync = StyledButton("PillButtonStyle", "");
        ToolTipService.SetToolTip(sync, Loc.T("Test clip with timecode, flash and beep on all outputs at the same time", "Testclip mit Timecode, Blitz und Beep auf allen Outputs gleichzeitig"));
        void UpdateSync()
        {
            bool running = SyncTestRunning;
            SetLabel(sync, running ? Loc.T("Stop sync test", "Sync-Test stoppen") : Loc.T("Start sync test", "Sync-Test starten"), "\uE895");
            SetActive(sync, running);
            sync.IsEnabled = !_syncStarting && _channels.Count > 0;
        }
        sync.Click += async (_, _) =>
        {
            if (_syncStarting) return;
            if (SyncTestRunning) { asked = null; StopSyncTest(); note.Text = ""; UpdateSync(); return; }
            if (!Confirmed(sync, AnyPlaying(), Loc.T("This replaces what is playing.", "Ersetzt die laufende Wiedergabe."))) return;
            _syncStarting = true;
            UpdateSync();
            note.Text = Loc.T("Loading the test clip…", "Testclip wird geladen …");
            try { note.Text = await StartSyncTest(); }
            catch (Exception ex)
            {
                AppPaths.Log("Sync-Test: " + ex);
                note.Text = Loc.T("Sync test failed: ", "Sync-Test fehlgeschlagen: ") + ex.Message;
            }
            _syncStarting = false;
            UpdateSync();
        };
        UpdateSync();

        // ---- Companion, Allgemein
        var apiSwitch = Switch(_settings.ApiEnabled, Loc.T("TCP API", "TCP-API"));
        var portBox = new NumberBox { Minimum = 1024, Maximum = 65535, Value = _settings.ApiPort, Width = 120, CornerRadius = new CornerRadius(9),
                                      SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Hidden };
        AutomationProperties.SetName(portBox, "Port");
        int Port() => double.IsNaN(portBox.Value) ? _settings.ApiPort : (int)Math.Clamp(portBox.Value, 1024, 65535);
        string hwName = Loc.T("Hardware acceleration", "Hardware-Beschleunigung");
        var hwBox = ChoiceBox(hwName, hwChoices, _settings.HwDec);
        var languageBox = ChoiceBox("Language / Sprache", languageChoices, Loc.German ? Loc.GermanCode : Loc.English);
        hwBox.Width = languageBox.Width = 280;

        // Neustart nur anbieten, wenn die Auswahl vom laufenden Stand abweicht
        void Changed()
        {
            asked = null;
            note.Text = "";
            bool needs = RestartKey(outputs.Select(o => o.Read()), Chosen(hwBox), apiSwitch.IsOn, Port()) != _runningKey;
            saveOnly.Visibility = restart.Visibility = needs ? Visibility.Visible : Visibility.Collapsed;
            save.Visibility = needs ? Visibility.Collapsed : Visibility.Visible;
        }
        for (int i = 0; i < _settings.Outputs.Count; i++)
            outputs.Add(BuildOutputTile(i + 1, _settings.Outputs[i], screenChoices, audioChoices, () => { Changed(); if (identifying) UpdateIdentify(); }));
        apiSwitch.Toggled += (_, _) => Changed();
        portBox.ValueChanged += (_, _) => Changed();
        hwBox.SelectionChanged += (_, _) => Changed();

        var outputTools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        outputTools.Children.Add(identify);
        outputTools.Children.Add(sync);
        var outputPage = new StackPanel { Spacing = 16 };
        outputPage.Children.Add(Columns(width >= 820 ? 2 : 1, 12, outputs.Select(o => o.View).ToArray()));
        outputPage.Children.Add(outputTools);

        var (watchPage, watchBox, watchSwitch) = BuildWatchFolderPage();

        var apiPage = new StackPanel { Spacing = 18 };
        apiPage.Children.Add(Row(0, Label(Loc.T("TCP API", "TCP-API"), 16, strong: true), apiSwitch));
        apiPage.Children.Add(Row(0, Label("Port"), portBox));

        var generalPage = new StackPanel { Spacing = 12 };
        generalPage.Children.Add(Row(0, Label("Language / Sprache"), languageBox));
        generalPage.Children.Add(Row(0, Label(hwName), hwBox));

        // ---- Navigation
        var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(28, 0, 28, 0) };
        var nav = new StackPanel { Spacing = 4 };
        nav.Children.Add(new TextBlock { Text = Loc.T("Settings", "Einstellungen"), FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(12, 0, 0, 14) });
        var navButtons = new List<Button>();
        void AddPage(string glyph, string text, FrameworkElement page)
        {
            var b = StyledButton("PillButtonStyle", text, glyph);
            b.Height = 40;
            b.CornerRadius = new CornerRadius(12);
            b.Padding = new Thickness(12, 0, 12, 0);
            b.FontSize = 14;
            b.HorizontalAlignment = HorizontalAlignment.Stretch;
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            b.Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            b.Click += (_, _) =>
            {
                foreach (var other in navButtons)
                {
                    other.Background = other == b ? Res("RaisedBrush") : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
                    AutomationProperties.SetItemStatus(other, other == b ? Loc.T("selected", "gewählt") : "");
                }
                scroll.Content = page;
                scroll.ChangeView(null, 0, null, true);
            };
            navButtons.Add(b);
            nav.Children.Add(b);
        }
        AddPage("\uE7F4", "Outputs", outputPage);
        AddPage("\uE8B7", Loc.T("Watch folder", "Watchfolder"), watchPage);
        AddPage("\uE968", "Companion", apiPage);
        AddPage("\uE713", Loc.T("General", "Allgemein"), generalPage);
        navButtons[0].Background = Res("RaisedBrush");
        scroll.Content = outputPage;
        Changed();

        // ---- Aufbau
        var close = new Button { Style = (Style)Application.Current.Resources["IconButtonStyle"], Width = 36, Height = 36,
                                 HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 8, 12, 8),
                                 Content = new FontIcon { Glyph = "\uE8BB", FontSize = 12 } };
        SetTip(close, Loc.T("Close", "Schließen"));
        close.Click += (_, _) => CloseWith(SettingsResult.Cancel);

        var footer = Row(0, note, cancel, saveOnly, save, restart);
        footer.ColumnSpacing = 8;
        footer.Margin = new Thickness(28, 16, 28, 20);

        var main = new Grid();
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        main.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        main.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Grid.SetRow(scroll, 1);
        Grid.SetRow(footer, 2);
        main.Children.Add(close);
        main.Children.Add(scroll);
        main.Children.Add(footer);
        var side = new Border { Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x14, 0x15, 0x18)), Padding = new Thickness(12, 20, 12, 20),
                                Width = width >= 820 ? 216 : 176, Child = nav };
        var content = Row(1, side, main);
        content.ColumnSpacing = 0;
        content.Width = width;
        content.Height = height;

        SetHostsVisible(false);
        try
        {
            dlg = new ContentDialog
            {
                Content = content,
                Background = new SolidColorBrush(Color.FromArgb(0xFF, 0x1B, 0x1C, 0x20)),
                BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(20),
                XamlRoot = Root.XamlRoot
            };
            // Ohne diese Werte begrenzt WinUI den Dialog auf 548 × 756 und setzt einen Rand um den Inhalt
            dlg.Resources["ContentDialogMaxWidth"] = width;
            dlg.Resources["ContentDialogMaxHeight"] = height;
            dlg.Resources["ContentDialogPadding"] = new Thickness(0);
            dlg.Resources["ContentDialogTopOverlay"] = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
            await dlg.ShowAsync();
        }
        finally
        {
            HideIdentify();
            SetHostsVisible(true);
        }

        if (_closed || result == SettingsResult.Cancel) return;

        for (int i = 0; i < outputs.Count; i++)
            (_settings.Outputs[i].Screen, _settings.Outputs[i].AudioDevice) = outputs[i].Read();
        _settings.OutputScreen = _settings.Outputs[0].Screen == "OFF" ? "" : _settings.Outputs[0].Screen;
        _settings.HwDec = Chosen(hwBox);
        _settings.ApiEnabled = apiSwitch.IsOn;
        _settings.ApiPort = Port();
        ApplyLanguage(Chosen(languageBox));
        var watchError = ApplyWatchFolder(watchBox.Text, watchSwitch.IsOn);
        _settings.Save();
        if (result == SettingsResult.Restart && watchError == null) { Restart(); return; }
        Notify(watchError ?? (CurrentRestartKey() == _runningKey
            ? Loc.T("Settings saved", "Einstellungen gespeichert")
            : Loc.T("Saved. Outputs, Companion and hardware change after a restart.", "Gespeichert. Outputs, Companion und Hardware gelten nach einem Neustart.")));
    }
}
