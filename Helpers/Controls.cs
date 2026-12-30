using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace PhrMultiCue.Helpers;

/// <summary>Angaben für die Vorlagen in App.xaml, die WPF an seinen Steuerelementen nicht kennt.</summary>
public static class Ui
{
    /// <summary>Eckenradius von Schaltflächen und Feldern.</summary>
    public static readonly DependencyProperty RadiusProperty = DependencyProperty.RegisterAttached(
        "Radius", typeof(CornerRadius), typeof(Ui), new FrameworkPropertyMetadata(new CornerRadius(9)));
    public static CornerRadius GetRadius(DependencyObject o) => (CornerRadius)o.GetValue(RadiusProperty);
    public static void SetRadius(DependencyObject o, CornerRadius value) => o.SetValue(RadiusProperty, value);

    /// <summary>Hintergrund eines gewählten Reiters.</summary>
    public static readonly DependencyProperty AccentProperty = DependencyProperty.RegisterAttached(
        "Accent", typeof(Brush), typeof(Ui), new FrameworkPropertyMetadata(null));
    public static Brush? GetAccent(DependencyObject o) => (Brush?)o.GetValue(AccentProperty);
    public static void SetAccent(DependencyObject o, Brush? value) => o.SetValue(AccentProperty, value);

    /// <summary>Hinweis in einem leeren Textfeld.</summary>
    public static readonly DependencyProperty PlaceholderProperty = DependencyProperty.RegisterAttached(
        "Placeholder", typeof(string), typeof(Ui), new FrameworkPropertyMetadata(""));
    public static string GetPlaceholder(DependencyObject o) => (string)o.GetValue(PlaceholderProperty);
    public static void SetPlaceholder(DependencyObject o, string value) => o.SetValue(PlaceholderProperty, value);
}

/// <summary>Beschriftung im XAML: <c>{h:Text Play}</c> zeigt UiText.Play und folgt einem Sprachwechsel.</summary>
public sealed class TextExtension : Binding
{
    public TextExtension(string name) : base(name)
    {
        Source = UiText.Current;
        Mode = BindingMode.OneWay;
    }
}

/// <summary>StackPanel mit Abstand zwischen den sichtbaren Elementen.</summary>
public sealed class Stack : Panel
{
    public static readonly DependencyProperty OrientationProperty = DependencyProperty.Register(nameof(Orientation), typeof(Orientation),
        typeof(Stack), new FrameworkPropertyMetadata(Orientation.Vertical, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public Orientation Orientation { get => (Orientation)GetValue(OrientationProperty); set => SetValue(OrientationProperty, value); }

    public static readonly DependencyProperty SpacingProperty = DependencyProperty.Register(nameof(Spacing), typeof(double),
        typeof(Stack), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public double Spacing { get => (double)GetValue(SpacingProperty); set => SetValue(SpacingProperty, value); }

    private bool Across => Orientation == Orientation.Horizontal;

    protected override Size MeasureOverride(Size available)
    {
        double along = 0, thick = 0;
        bool first = true;
        var room = Across ? new Size(double.PositiveInfinity, available.Height) : new Size(available.Width, double.PositiveInfinity);
        foreach (UIElement child in InternalChildren)
        {
            child.Measure(room);
            if (child.Visibility == Visibility.Collapsed) continue;
            var size = child.DesiredSize;
            along += (first ? 0 : Spacing) + (Across ? size.Width : size.Height);
            thick = Math.Max(thick, Across ? size.Height : size.Width);
            first = false;
        }
        return Across ? new Size(along, thick) : new Size(thick, along);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double at = 0;
        foreach (UIElement child in InternalChildren)
        {
            if (child.Visibility == Visibility.Collapsed) continue;
            var size = child.DesiredSize;
            child.Arrange(Across ? new Rect(at, 0, size.Width, final.Height) : new Rect(0, at, final.Width, size.Height));
            at += (Across ? size.Width : size.Height) + Spacing;
        }
        return final;
    }
}

/// <summary>Grid mit Abstand zwischen den Spalten. Er wird beim ersten Messen als linker Rand der Elemente gesetzt.</summary>
public sealed class GapGrid : Grid
{
    public double ColumnGap { get; set; }
    private bool _applied;

    protected override Size MeasureOverride(Size constraint)
    {
        if (!_applied)
        {
            _applied = true;
            foreach (UIElement child in InternalChildren)
                if (child is FrameworkElement f && GetColumn(f) > 0)
                    f.Margin = new Thickness(f.Margin.Left + ColumnGap, f.Margin.Top, f.Margin.Right, f.Margin.Bottom);
        }
        return base.MeasureOverride(constraint);
    }
}

/// <summary>Ein Symbol aus Segoe Fluent Icons (Windows 11) bzw. Segoe MDL2 Assets (Windows 10); die Zeichen sind dieselben.</summary>
public sealed class FontIcon : TextBlock
{
    private static readonly FontFamily Icons = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public FontIcon()
    {
        FontFamily = Icons;
        FontWeight = FontWeights.Normal;
    }

    // Als Vorgabe, nicht im Konstruktor: Dort gesetzte Werte hätten Vorrang vor denen in einer Vorlage
    static FontIcon()
    {
        HorizontalAlignmentProperty.OverrideMetadata(typeof(FontIcon), new FrameworkPropertyMetadata(HorizontalAlignment.Center));
        VerticalAlignmentProperty.OverrideMetadata(typeof(FontIcon), new FrameworkPropertyMetadata(VerticalAlignment.Center));
    }
}

/// <summary>
/// Regler, der beim Klicken sofort an die Stelle springt und sich im selben Zug weiterziehen lässt.
/// <see cref="Slider.TickFrequency"/> ist die Schrittweite beim Ziehen.
/// </summary>
public sealed class SeekSlider : Slider
{
    /// <summary>Durchmesser des Griffs in App.xaml; er läuft von halber zu halber Griffbreite.</summary>
    public const double ThumbSize = 18;

    public bool IsDragging { get; private set; }

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        Focus();
        if (!CaptureMouse()) return;
        IsDragging = true;
        Follow(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (IsDragging) Follow(e);
    }

    protected override void OnPreviewMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!IsDragging) return;
        e.Handled = true;
        ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        IsDragging = false;
    }

    private void Follow(MouseEventArgs e)
    {
        double width = ActualWidth - ThumbSize;
        if (width <= 0) return;
        double value = Minimum + (Maximum - Minimum) * Math.Clamp((e.GetPosition(this).X - ThumbSize / 2) / width, 0, 1);
        if (TickFrequency > 0) value = Minimum + Math.Round((value - Minimum) / TickFrequency) * TickFrequency;
        SetCurrentValue(ValueProperty, Math.Clamp(value, Minimum, Maximum));   // lässt eine Bindung bestehen
    }
}
