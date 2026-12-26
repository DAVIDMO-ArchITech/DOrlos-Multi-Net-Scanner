using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace MultiNetScanner.Views;

/// <summary>
/// Touches of colour for summary lines ("33 live · 2 new · ⚠ 1 need a look"): numbers in the accent colour, a
/// "⚠ …" part in the warning colour, the "·" separators dimmed. Set <c>v:RichText.Highlighted</c> instead of Text.
/// </summary>
public static partial class RichText
{
    public static readonly DependencyProperty HighlightedProperty = DependencyProperty.RegisterAttached(
        "Highlighted", typeof(string), typeof(RichText), new PropertyMetadata(null, (d, e) => { if (d is TextBlock t) Build(t, e.NewValue as string ?? ""); }));

    public static string? GetHighlighted(DependencyObject d) => (string?)d.GetValue(HighlightedProperty);
    public static void SetHighlighted(DependencyObject d, string? value) => d.SetValue(HighlightedProperty, value);

    [GeneratedRegex(@"\d[\d,.]*")] private static partial Regex Number();

    private static void Build(TextBlock t, string text)
    {
        t.Inlines.Clear();
        var parts = text.Split('·');
        for (int i = 0; i < parts.Length; i++)
        {
            if (i > 0)
            {
                var dot = new Run("·");
                dot.SetResourceReference(TextElement.ForegroundProperty, "TextFillColorTertiaryBrush");
                t.Inlines.Add(dot);
            }
            var part = parts[i];
            if (part.TrimStart().StartsWith('⚠'))
            {
                var warn = new Run(part);
                warn.SetResourceReference(TextElement.ForegroundProperty, "WarnTextBrush");
                t.Inlines.Add(warn);
                continue;
            }
            int at = 0;
            foreach (Match m in Number().Matches(part))
            {
                if (m.Index > at) t.Inlines.Add(new Run(part[at..m.Index]));
                var n = new Run(m.Value);
                n.SetResourceReference(TextElement.ForegroundProperty, "AccentBrush");
                t.Inlines.Add(n);
                at = m.Index + m.Length;
            }
            if (at < part.Length) t.Inlines.Add(new Run(part[at..]));
        }
    }
}
