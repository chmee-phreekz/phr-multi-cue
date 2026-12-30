using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Media;

namespace PhrMultiCue.Helpers;

/// <summary>
/// Laufende Zeit, in der jede Ziffer gleich breit ist. In Segoe UI ist die 1 schmaler als die anderen Ziffern,
/// die Anzeige würde sonst bei jedem Bild springen. Der Strich in "--:--:--:--" zählt wie eine Ziffer.
/// </summary>
public sealed class TimeText : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(TimeText),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(TimeText));
    public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }

    public static readonly DependencyProperty FontWeightProperty = TextElement.FontWeightProperty.AddOwner(typeof(TimeText));
    public FontWeight FontWeight { get => (FontWeight)GetValue(FontWeightProperty); set => SetValue(FontWeightProperty, value); }

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(TimeText));
    public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private static bool IsCell(char c) => char.IsAsciiDigit(c) || c == '-';

    /// <summary>Ziffern einzeln, alles andere (":", "Schwarz") am Stück.</summary>
    private static IEnumerable<string> Parts(string text)
    {
        for (int i = 0; i < text.Length;)
        {
            int end = i + 1;
            if (!IsCell(text[i])) while (end < text.Length && !IsCell(text[end])) end++;
            yield return text[i..end];
            i = end;
        }
    }

    private FormattedText Format(string part) => new(part, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
        new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeight, FontStretches.Normal),
        FontSize, Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private double CellWidth()
    {
        double width = 0;
        for (char c = '0'; c <= '9'; c++) width = Math.Max(width, Format(c.ToString()).WidthIncludingTrailingWhitespace);
        return width;
    }

    protected override Size MeasureOverride(Size available)
    {
        double cell = CellWidth(), width = 0;
        foreach (var part in Parts(Text)) width += IsCell(part[0]) ? cell : Format(part).WidthIncludingTrailingWhitespace;
        return new Size(width, Format("0").Height);
    }

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // der Hinweis soll auch zwischen den Ziffern erscheinen
        double cell = CellWidth(), x = 0;
        foreach (var part in Parts(Text))
        {
            var glyphs = Format(part);
            double own = glyphs.WidthIncludingTrailingWhitespace, room = IsCell(part[0]) ? cell : own;
            dc.DrawText(glyphs, new Point(x + (room - own) / 2, (RenderSize.Height - glyphs.Height) / 2));
            x += room;
        }
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private sealed class Peer : FrameworkElementAutomationPeer
    {
        public Peer(TimeText owner) : base(owner) { }
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;
        protected override string GetClassNameCore() => nameof(TimeText);
        protected override string GetNameCore() => ((TimeText)Owner).Text;
    }
}
