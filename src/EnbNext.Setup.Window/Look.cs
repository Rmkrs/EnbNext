using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;

namespace EnbNext.Setup;

/// <summary>The colours and the parts the window is made of.</summary>
internal static class Look
{
    public static readonly IBrush Gold = Of(0xFFFFD94D), Plain = Of(0xFFE9EEFB), Words = Of(0xFFC5CFEA), Quiet = Of(0xFFB7C3E4), State = Of(0xFFAEBBE0), Blue = Of(0xFF9CC3FF), Dark = Of(0xFF1B1F38), Box = Of(0xCC0A1028), BoxEdge = Of(0xFF2F3D6E), Warm = Of(0xFFFFC2AB);
    public static readonly FontFamily Font = new("Segoe UI, Inter, sans-serif");

    public static IBrush Of(uint colour) => new SolidColorBrush(Color.FromUInt32(colour)).ToImmutable();
    public static IBrush Down(uint from, uint to) => new LinearGradientBrush { StartPoint = new(0, 0, RelativeUnit.Relative), EndPoint = new(0, 1, RelativeUnit.Relative), GradientStops = { new(Color.FromUInt32(from), 0), new(Color.FromUInt32(to), 1) } }.ToImmutable();

    // ---- buttons

    private static FuncControlTemplate<Button> Shape() => new((button, _) => new Border
    {
        Child = new ContentPresenter { [~ContentPresenter.ContentProperty] = button[~ContentControl.ContentProperty], [~ContentPresenter.PaddingProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.PaddingProperty], [~ContentPresenter.ForegroundProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty], HorizontalContentAlignment = HorizontalAlignment.Center, VerticalContentAlignment = VerticalAlignment.Center },
        [~Border.BackgroundProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty], [~Border.BorderBrushProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty], [~Border.BorderThicknessProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.BorderThicknessProperty],
        [~Border.CornerRadiusProperty] = button[~Avalonia.Controls.Primitives.TemplatedControl.CornerRadiusProperty],
    });

    public static void AddTo(Styles styles)
    {
        void For(string kind, string? state, params (AvaloniaProperty Property, object? Value)[] values)
        {
            var style = new Style(x => state is null ? x.OfType<Button>().Class(kind) : x.OfType<Button>().Class(kind).Class(state));
            foreach (var (property, value) in values) style.Setters.Add(new Setter(property, value));
            styles.Add(style);
        }

        var (back, edge, fore) = (Avalonia.Controls.Primitives.TemplatedControl.BackgroundProperty, Avalonia.Controls.Primitives.TemplatedControl.BorderBrushProperty, Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty);
        For("first", null, (back, Down(0xFFFFE27A, 0xFFF2BF33)), (edge, Of(0xFFFFE99C)), (fore, Dark));
        For("first", ":pointerover", (back, Down(0xFFFFEDA6, 0xFFFFD158)), (edge, Of(0xFFFFF6CF)), (fore, Dark));
        For("first", ":pressed", (back, Down(0xFFE9C14B, 0xFFD9A520)), (fore, Dark));
        For("first", ":disabled", (back, Down(0xFF4A4D5C, 0xFF3C3F4E)), (edge, Of(0xFF5B5F70)), (fore, Of(0xFFA9AFC2)));
        For("second", null, (back, Down(0xFF2B3A6D, 0xFF1A2549)), (edge, Of(0xFF54679F)), (fore, Plain));
        For("second", ":pointerover", (back, Down(0xFF3A4D8C, 0xFF253465)), (edge, Of(0xFF7E95D8)), (fore, Plain));
        For("second", ":pressed", (back, Down(0xFF1A2549, 0xFF1A2549)), (fore, Plain));
        For("link", null, (back, Brushes.Transparent), (edge, Brushes.Transparent), (fore, Blue));
        For("link", ":pointerover", (back, Brushes.Transparent), (edge, Brushes.Transparent), (fore, Gold));
        For("bar", null, (back, Brushes.Transparent), (edge, Brushes.Transparent), (fore, Of(0xFFC9D4F2)));
        For("bar", ":pointerover", (back, Of(0x40FFFFFF)), (fore, Brushes.White));
        // Where the keys are: a white line around it, on every ground to be seen.
        var focus = new FuncTemplate<Control>(() => new Border { BorderBrush = Brushes.White, BorderThickness = new(2), CornerRadius = new(9), Margin = new(-3), [Avalonia.Controls.Primitives.AdornerLayer.IsClipEnabledProperty] = false });
        styles.Add(new Style(static x => x.Is<Button>()) { Setters = { new Setter(Control.FocusAdornerProperty, focus) } });
        styles.Add(new Style(static x => x.Is<ToggleTile>()) { Setters = { new Setter(Control.FocusAdornerProperty, focus) } });
    }

    private static Button Button(string kind, object content, string name, Action pressed, Thickness padding, double corner)
    {
        var button = new Button { Content = content, Padding = padding, CornerRadius = new(corner), BorderThickness = new(1), Template = Shape(), FontFamily = Font, VerticalAlignment = VerticalAlignment.Center, Cursor = new Cursor(StandardCursorType.Hand) };
        button.Classes.Add(kind);
        AutomationProperties.SetName(button, name);
        button.Click += (_, _) => pressed();
        return button;
    }

    public static Button First(string text, Action pressed, double size = 16) => Button("first", new TextBlock { Text = text, FontSize = size, FontWeight = FontWeight.SemiBold }, text, pressed, size > 20 ? new(64, 12) : new(24, 9), 7);
    public static Button Second(string text, Action pressed) => Button("second", new TextBlock { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold }, text, pressed, new(24, 9), 7);
    public static Button Link(string text, Action pressed, double size = 16) => Button("link", new TextBlock { Text = text, FontSize = size, TextDecorations = TextDecorations.Underline }, text, pressed, new(0), 3);
    public static Button OfBar(string sign, string name, Action pressed) => Button("bar", new TextBlock { Text = sign, FontSize = 14, TextAlignment = TextAlignment.Center, Width = 20 }, name, pressed, new(10, 4), 3);

    // ---- texts

    /// <summary>*bold*, |in the colour of the title|. Windows allows neither sign in the name of a file or a folder, so such a name is shown as it is.</summary>
    public static TextBlock Say(string text, double size = 16, IBrush? colour = null, FontWeight weight = FontWeight.Normal)
    {
        var block = new TextBlock { FontSize = size, Foreground = colour ?? Plain, FontWeight = weight, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, FontFamily = Font, LineHeight = Math.Round(size * 1.4) };
        if (text.IndexOfAny(['*', '|']) < 0)
        {
            block.Text = text;
            return block;
        }

        bool bold = false, gold = false;
        int from = 0;
        for (int i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && text[i] is not ('*' or '|')) continue;
            if (i > from) block.Inlines!.Add(new Run(text[from..i]) { FontWeight = bold || gold ? FontWeight.SemiBold : weight, Foreground = gold ? Gold : colour ?? Plain });
            if (i < text.Length && text[i] == '*') bold = !bold;
            else gold = !gold;
            from = i + 1;
        }

        AutomationProperties.SetName(block, Bare(text));
        return block;
    }

    /// <summary>A text from outside, a name or a folder, in which nothing is a sign.</summary>
    public static TextBlock Raw(string text, double size = 16, IBrush? colour = null, FontWeight weight = FontWeight.Normal)
    {
        var block = Say("", size, colour, weight);
        block.Text = text;
        return block;
    }

    public static string Bare(string text) => text.Replace("*", "").Replace("|", "");
    public static TextBlock Small(string text) => Say(text, 15, Quiet);
    public static TextBlock Head(string text) => Say(text, 18, null, FontWeight.SemiBold);

    // ---- places

    public static StackPanel Column(double space, params Control[] all)
    {
        var panel = new StackPanel { Spacing = space };
        panel.Children.AddRange(all);
        return panel;
    }

    public static StackPanel Row(double space, params Control[] all)
    {
        var panel = new StackPanel { Spacing = space, Orientation = Orientation.Horizontal };
        panel.Children.AddRange(all);
        return panel;
    }

    /// <summary>One at the left and one at the right edge.</summary>
    public static DockPanel Ends(Control left, Control right)
    {
        DockPanel.SetDock(right, Dock.Right);
        return new DockPanel { Children = { right, left } };
    }

    public static Border Boxed(Control inside, double across = 14, double down = 9) => new() { Child = inside, Background = Box, BorderBrush = BoxEdge, BorderThickness = new(1), CornerRadius = new(6), Padding = new(across, down) };

    /// <summary>A thing that went wrong, or right, with a broad line at its left. A screen reader says it as soon as it is there.</summary>
    public static Border Notice(Control inside, bool bad)
    {
        var all = new Border { Child = inside, Background = Of(bad ? 0x803A1D26 : 0x701D5A3C), BorderBrush = Of(bad ? 0xFFFF9A76 : 0xFF4FC389), BorderThickness = new(4, 0, 0, 0), CornerRadius = new(5), Padding = new(14, 8) };
        AutomationProperties.SetLiveSetting(all, AutomationLiveSetting.Assertive);
        return all;
    }

    public static Border Fault(string what, string? more = null)
    {
        var head = Say(what, 17, Warm, FontWeight.SemiBold);
        var all = Notice(more is null ? head : Column(2, head, Say(more)), true);
        AutomationProperties.SetName(all, what + " " + more);
        return all;
    }

    /// <summary>Points with their numbers.</summary>
    public static StackPanel Points(string[] points)
    {
        var all = new StackPanel { Spacing = 3 };
        for (int i = 0; i < points.Length; i++)
        {
            var number = new Border { Width = 20, Height = 20, CornerRadius = new(10), Background = Of(0xFF31437F), VerticalAlignment = VerticalAlignment.Top, Margin = new(0, 2, 10, 0), Child = new TextBlock { Text = (i + 1).ToString(), FontSize = 12.5, FontWeight = FontWeight.SemiBold, Foreground = Brushes.White, FontFamily = Font, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            DockPanel.SetDock(number, Dock.Left);
            all.Children.Add(new DockPanel { Children = { number, Say(points[i]) } });
        }

        return all;
    }

    public static TextBox Line(string name, bool isPassword)
    {
        var line = new TextBox { Height = 34, FontSize = 16, FontFamily = Font, Background = Of(0xFF060B1E), Foreground = Brushes.White, CaretBrush = Brushes.White, BorderBrush = Of(0xFF5269AD), BorderThickness = new(1), CornerRadius = new(5), Padding = new(9, 5), VerticalContentAlignment = VerticalAlignment.Center, SelectionBrush = Of(0xFF3F5DA8), SelectionForegroundBrush = Brushes.White, MaxLength = 200 };
        if (isPassword) line.PasswordChar = '•';
        AutomationProperties.SetName(line, name);
        return line;
    }
}

/// <summary>A choice of which one or none is on: one of the two looks, or a small box with a tick and its words. The space bar and a click turn it.</summary>
internal sealed class ToggleTile : Avalonia.Controls.Primitives.ToggleButton
{
    protected override Type StyleKeyOverride => typeof(ToggleTile);

    /// <summary>Of several of which one is always on: whether another one is.</summary>
    public Func<bool>? Other;

    public ToggleTile(string name, Func<bool, Control> shown, bool on, Action<bool> turned)
    {
        (IsChecked, Cursor, Template) = (on, new Cursor(StandardCursorType.Hand), new FuncControlTemplate<ToggleTile>(static (tile, _) => new ContentPresenter { [~ContentPresenter.ContentProperty] = tile[~ContentProperty], Background = Brushes.Transparent }));
        Content = shown(on);
        AutomationProperties.SetName(this, name);
        IsCheckedChanged += (_, _) =>
        {
            if (IsChecked != true && Other?.Invoke() == false)
            {
                IsChecked = true;
                return;
            }

            Content = shown(IsChecked == true);
            turned(IsChecked == true);
        };
    }
}
