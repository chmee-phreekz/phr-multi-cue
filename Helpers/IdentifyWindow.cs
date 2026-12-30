using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using PhrMultiCue.Native;

namespace PhrMultiCue.Helpers;

/// <summary>
/// Testbild zur Zuordnung: farbige Nummer des Outputs, weißer Rand sowie Rahmen in 4:3 und 1:2.35.
/// Liegt als eigenes Fenster über der Ausgabe, die Wiedergabe darunter läuft unverändert weiter.
/// </summary>
internal sealed class IdentifyWindow : Window
{
    private const double Line = 2;   // Linienstärke in physischen Pixeln

    public IdentifyWindow(IReadOnlyList<int> outputs)
    {
        Title = "Identify";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.Manual;
        ShowInTaskbar = false;
        ShowActivated = false;   // der Fokus bleibt in den Einstellungen
        Topmost = true;
        Background = Brushes.Black;
        Content = BuildImage(outputs);
    }

    public void ShowOn(ScreenInfo screen)
    {
        // Als Werkzeugfenster fehlt es in Alt+Tab. Lage in physischen Pixeln, daher nicht über Left und Top.
        var handle = new WindowInteropHelper(this).EnsureHandle();
        Win32.SetWindowLongPtr(handle, Win32.GWL_EXSTYLE,
            new IntPtr(Win32.GetWindowLongPtr(handle, Win32.GWL_EXSTYLE).ToInt64() | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE));
        Place();
        Show();
        Place();   // hat das Display eine andere Skalierung, passt WPF die Größe beim Wechsel an

        // Das Ausgabefenster liegt immer im Vordergrund, das Testbild muss darüber
        void Place() => Win32.SetWindowPos(handle, Win32.HWND_TOPMOST, screen.X, screen.Y, screen.Width, screen.Height, Win32.SWP_NOACTIVATE);
    }

    /// <summary>Mehrere Nummern erscheinen, wenn mehrere Outputs auf demselben Display liegen.</summary>
    private static FrameworkElement BuildImage(IReadOnlyList<int> outputs)
    {
        static Border Frame() => new() { BorderBrush = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        Border edge = Frame(), academy = Frame(), scope = Frame();
        var badges = new Stack { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        var root = new Grid { Background = Brushes.Black };
        root.Children.Add(edge);
        root.Children.Add(academy);
        root.Children.Add(scope);
        root.Children.Add(badges);

        root.SizeChanged += (_, e) =>
        {
            double scale = VisualTreeHelper.GetDpi(root).DpiScaleX;
            double w = e.NewSize.Width * scale, h = e.NewSize.Height * scale;

            // Größtes Rechteck des Seitenverhältnisses, das auf das Display passt, auf ganze Pixel gerundet
            void Fit(Border b, double ratio)
            {
                double fw = Math.Min(w, h * ratio);
                b.Width = Math.Round(fw) / scale;
                b.Height = Math.Round(fw / ratio) / scale;
                b.BorderThickness = new Thickness(Line / scale);
            }
            Fit(edge, w / h);
            Fit(academy, 4.0 / 3);
            Fit(scope, 2.35);

            double size = Math.Min(e.NewSize.Height * 0.36, e.NewSize.Width * 0.6 / outputs.Count);
            badges.Spacing = size * 0.15;
            badges.Children.Clear();
            foreach (int number in outputs) badges.Children.Add(OutputBadge.Create(number, size));
        };
        return root;
    }
}
