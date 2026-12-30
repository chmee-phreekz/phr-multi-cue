using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using PhrMultiCue.Helpers;
using PhrMultiCue.Native;

namespace PhrMultiCue;

// Dialoge liegen im Fenster über der Bedienoberfläche. Wiedergabe und API laufen weiter; die Monitore sind solange
// verborgen, denn über den nativen Videofenstern kann WPF nichts zeichnen. Dazu die Tasten der eigenen Titelleiste.
public sealed partial class MainWindow
{
    private readonly SemaphoreSlim _overlayFree = new(1, 1);
    private TaskCompletionSource? _overlay;

    private bool OverlayOpen => _overlay != null;

    /// <summary>Zeigt den Inhalt bis <see cref="CloseOverlay"/>. Ein zweiter Dialog wartet, bis der erste zu ist.</summary>
    private async Task ShowOverlay(FrameworkElement content)
    {
        await _overlayFree.WaitAsync();
        var before = Keyboard.FocusedElement;
        try
        {
            _overlay = new TaskCompletionSource();
            SetHostsVisible(false);
            OverlayCard.Child = content;
            Overlay.Visibility = Visibility.Visible;
            Keyboard.Focus(OverlayCard);
            await _overlay.Task;
        }
        finally
        {
            _overlay = null;
            Overlay.Visibility = Visibility.Collapsed;
            OverlayCard.Child = null;
            SetHostsVisible(true);
            Keyboard.Focus(before as UIElement is { IsVisible: true } element ? element : MediaList);
            _overlayFree.Release();
        }
    }

    private void CloseOverlay() => _overlay?.TrySetResult();

    /// <summary>Esc schließt ohne zu speichern; ein offenes Auswahlfeld schließt zuerst sich selbst.</summary>
    private void Overlay_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        CloseOverlay();
    }

    private async Task ShowMessage(string title, string text)
    {
        var ok = StyledButton("MainButtonStyle", "OK");
        ok.IsDefault = true;
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.Click += (_, _) => CloseOverlay();

        var panel = new Stack { Spacing = 16, Margin = new Thickness(28, 24, 28, 24), Width = 460 };
        panel.Children.Add(Label(title, 18, strong: true));
        panel.Children.Add(Label(text));
        panel.Children.Add(ok);
        ok.Loaded += (_, _) => ok.Focus();
        await ShowOverlay(panel);
    }

    // ------------------------------------------------------------------ Titelleiste

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void Maximize_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object? sender, System.EventArgs e)
    {
        MaximizeIcon.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
        // Maximiert ragt ein Fenster mit eigener Titelleiste um seinen unsichtbaren Rahmen über das Display hinaus
        Dispatcher.BeginInvoke(FitMaximized, DispatcherPriority.Loaded);
    }

    private void FitMaximized()
    {
        var margin = new Thickness();
        var handle = new WindowInteropHelper(this).Handle;
        if (WindowState == WindowState.Maximized && Win32.WorkArea(handle) is { } work && Win32.GetWindowRect(handle, out var window))
        {
            double scale = System.Windows.Media.VisualTreeHelper.GetDpi(this).DpiScaleX;
            double Over(int pixels) => System.Math.Max(0, pixels / scale);
            margin = new Thickness(Over(work.Left - window.Left), Over(work.Top - window.Top), Over(window.Right - work.Right), Over(window.Bottom - work.Bottom));
        }
        Shell.Margin = margin;
    }
}
