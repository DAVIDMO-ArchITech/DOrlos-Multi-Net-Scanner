using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MultiNetScanner.Views;

/// <summary>Builders shared by the code-built pages so they match the XAML scan page.</summary>
internal static class PageKit
{
    public static ScrollViewer Scroll(UIElement content) => new()
    {
        Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
    };

    public static StackPanel Column(double maxWidth = 980) => new() { Margin = new Thickness(28, 22, 28, 28), MaxWidth = maxWidth, HorizontalAlignment = HorizontalAlignment.Left };

    public static TextBlock Title(string text) => Styled(new TextBlock { Text = text }, "PageTitle");
    public static TextBlock Subtitle(string text) => Styled(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, "PageSubtitle");
    public static TextBlock Muted(string text) => Styled(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap }, "Muted");
    public static TextBlock Label(string text) => Styled(new TextBlock { Text = text }, "FieldLabel");

    public static TextBlock Heading(string text) => new()
    {
        Text = text, FontSize = 16, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8),
    };

    public static Border Card(UIElement child, double bottom = 16) =>
        Styled(new Border { Child = child, Margin = new Thickness(0, 0, 0, bottom) }, "Card");

    public static StackPanel Stack(params UIElement[] children)
    {
        var p = new StackPanel();
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var p = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var c in children) p.Children.Add(c);
        return p;
    }

    public static Button Button(string text, string? glyph = null, bool primary = false, RoutedEventHandler? click = null)
    {
        var b = new Button { Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(14, 6, 14, 6) };
        if (primary) b.SetResourceReference(FrameworkElement.StyleProperty, "PrimaryButton");
        if (glyph == null) b.Content = text;
        else
        {
            var icon = Styled(new TextBlock { Text = glyph, Margin = new Thickness(0, 0, 8, 0), FontSize = 14 }, "Icon");
            if (primary) icon.Foreground = Brushes.White;
            b.Content = Row(icon, new TextBlock { Text = text });
        }
        if (click != null) b.Click += click;
        return b;
    }

    public static T Styled<T>(T e, string key) where T : FrameworkElement
    {
        e.SetResourceReference(FrameworkElement.StyleProperty, key);
        return e;
    }

    public static DataGrid Grid() => new()
    {
        AutoGenerateColumns = false, IsReadOnly = true, HeadersVisibility = DataGridHeadersVisibility.Column,
        GridLinesVisibility = DataGridGridLinesVisibility.None, CanUserAddRows = false, CanUserDeleteRows = false,
        SelectionMode = DataGridSelectionMode.Extended, RowHeaderWidth = 0, BorderThickness = new Thickness(0),
        EnableRowVirtualization = true, RowHeight = 32,
        CellStyle = (Style)Application.Current.FindResource("CenteredCell"),
    };

    public static DataGridTextColumn Col(string header, string path, double width = double.NaN, bool star = false) => new()
    {
        Header = header, Binding = new System.Windows.Data.Binding(path),
        Width = star ? new DataGridLength(1, DataGridLengthUnitType.Star) : double.IsNaN(width) ? DataGridLength.Auto : new DataGridLength(width),
    };
}
