using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MultiNetScanner.Views;

/// <summary>
/// A label that shows <see cref="Full"/> when it fits and <see cref="Short"/> when it doesn't, for column headers
/// such as "App Intelligence Detection" / "App.I.D." that should shrink with the column instead of being cut off.
/// </summary>
public sealed class FitLabel : Decorator
{
    private readonly TextBlock _text = new() { TextTrimming = TextTrimming.CharacterEllipsis };

    public FitLabel() => Child = _text;

    public static readonly DependencyProperty FullProperty = DependencyProperty.Register(nameof(Full), typeof(string), typeof(FitLabel),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty ShortProperty = DependencyProperty.Register(nameof(Short), typeof(string), typeof(FitLabel),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure));

    public string Full { get => (string)GetValue(FullProperty); set => SetValue(FullProperty, value); }
    public string Short { get => (string)GetValue(ShortProperty); set => SetValue(ShortProperty, value); }

    protected override Size MeasureOverride(Size constraint)
    {
        var full = Full ?? "";
        bool fits = double.IsInfinity(constraint.Width) || TextWidth(full) <= constraint.Width;
        var want = fits || string.IsNullOrEmpty(Short) ? full : Short;
        if (_text.Text != want) _text.Text = want;
        return base.MeasureOverride(constraint);
    }

    private double TextWidth(string text) =>
        new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection, new Typeface(_text.FontFamily, _text.FontStyle, _text.FontWeight, _text.FontStretch),
            _text.FontSize, _text.Foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip).WidthIncludingTrailingWhitespace;
}
