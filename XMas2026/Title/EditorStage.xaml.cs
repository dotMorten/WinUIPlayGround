using System.Numerics;
using System.Text.RegularExpressions;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Markup;
using Microsoft.UI.Xaml.Media;
using Windows.UI;
using WinUIXMas.Film;
using WinUIXMas.World;

namespace WinUIXMas.Title;

/// <summary>Act 1: XAML is typed on a blank page and really runs, one element at a time.</summary>
public sealed partial class EditorStage : UserControl
{
    private const double FirstBar = .5;
    private const double LastBar = 14.9;
    private const double LineHeight = 38;
    private const double CharWidth = 12.9;

    /// <summary>Where the typed word sits in the preview, and how small it is before it takes over the screen.</summary>
    public static readonly Vector2 WordCenter = new(1560, 828);
    public const float WordScale = .29f;

    private static readonly string[] Code =
    [
        "<Canvas Width=\"400\" Height=\"500\">",
        "  <Polygon Fill=\"SeaGreen\"    Points=\"200,70 292,180 108,180\" />",
        "  <Polygon Fill=\"SeaGreen\"    Points=\"200,130 322,290 78,290\" />",
        "  <Polygon Fill=\"ForestGreen\" Points=\"200,215 356,410 44,410\" />",
        "  <Rectangle Fill=\"SaddleBrown\" Canvas.Left=\"178\" Canvas.Top=\"410\"",
        "             Width=\"44\" Height=\"56\" />",
        "  <Ellipse Fill=\"Crimson\" Canvas.Left=\"146\" Canvas.Top=\"232\"",
        "           Width=\"34\" Height=\"34\" />",
        "  <Ellipse Fill=\"Gold\" Canvas.Left=\"228\" Canvas.Top=\"330\"",
        "           Width=\"38\" Height=\"38\" />",
        "  <Ellipse Fill=\"DeepSkyBlue\" Canvas.Left=\"112\" Canvas.Top=\"346\"",
        "           Width=\"32\" Height=\"32\" />",
        "",
        "  <Polygon Fill=\"Gold\"",
        "    Points=\"200,14 214,56 258,57 223,84 236,126",
        "            200,101 164,126 177,84 142,57 186,56\" />",
        "",
        "  <TextBlock Text=\"XAML\" />",
        "</Canvas>",
    ];

    private readonly List<Line> _lines = [];
    private readonly List<(double Bar, UIElement Element, Vector2 Center)> _parts = [];
    private int _typed = -1;

    public EditorStage()
    {
        InitializeComponent();
        WriteCode();
        ParseParts();
    }

    public void Update(double bar)
    {
        var visible = bar < Timeline.MorphBar + 1.6;
        Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            return;
        }

        var arrive = Ease.Out(Ease.Span(bar, 0, .9));
        var leave = Ease.In(Ease.Span(bar, Timeline.MorphBar, Timeline.MorphBar + 1.3));
        Surface.Opacity = arrive;
        CodeSheet.Translation = new Vector3(-1350 * leave, 40 * (1 - arrive), 48);
        PreviewSheet.Translation = new Vector3(760 * leave, 40 * (1 - arrive), 48);

        Type(bar);
        foreach (var (at, element, center) in _parts)
        {
            var pop = Ease.Span(bar, at, at + .75);
            element.Opacity = pop > 0 ? 1 : 0;
            element.CenterPoint = new Vector3(center, 0);
            element.Scale = new Vector3(Ease.OutElastic(pop));
        }
    }

    private void Type(double bar)
    {
        var caretLine = 0;
        var caretColumn = 0;
        var total = 0;
        foreach (var line in _lines)
        {
            var count = (int)Math.Round(line.Length * Ease.Span(bar, line.Start, line.End));
            total += count;
            if (bar >= line.Start)
            {
                (caretLine, caretColumn) = (line.Row, count);
            }
        }

        var typing = bar > FirstBar && bar < LastBar;
        Caret.Margin = new Thickness(66 + caretColumn * CharWidth, 26 + caretLine * LineHeight, 0, 0);
        Caret.Opacity = typing || Timeline.Seconds(bar) * 1.9 % 1 < .55 ? 1 : 0;
        if (total == _typed)
        {
            return;
        }

        _typed = total;
        foreach (var line in _lines)
        {
            line.Reveal((int)Math.Round(line.Length * Ease.Span(bar, line.Start, line.End)));
        }
    }

    private void WriteCode()
    {
        // Each line gets time in proportion to its length, plus a beat to think at the end.
        double Cost(string line) => line.Length == 0 ? 3 : line.TrimStart().Length + 7;
        var scale = (LastBar - FirstBar) / Code.Sum(Cost);
        var bar = FirstBar;
        var row = 0;
        foreach (var text in Code)
        {
            var line = new Line(text, row, bar, bar + Math.Max(text.TrimStart().Length, .1) * scale);
            _lines.Add(line);
            CodeLines.Children.Add(line.Block);
            LineNumbers.Children.Add(new TextBlock
            {
                Text = $"{row + 1}",
                Height = LineHeight,
                FontFamily = Line.Font,
                FontSize = 18,
                Padding = new Thickness(0, 5, 0, 0),
                Foreground = new SolidColorBrush(Palette.Hex(0xB4C0DE)),
            });
            bar += Cost(text) * scale;
            row++;
        }
    }

    private void ParseParts()
    {
        const string space = "xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"";
        for (int i = 1; i < Code.Length - 1; i++)
        {
            if (!Code[i].TrimStart().StartsWith('<'))
            {
                continue;
            }

            var last = i;
            while (!Code[last].EndsWith("/>", StringComparison.Ordinal))
            {
                last++;
            }

            var source = string.Join(' ', Code[i..(last + 1)]).Trim();
            if (source.StartsWith("<TextBlock", StringComparison.Ordinal))
            {
                // WordView takes over from here.
                continue;
            }
            var gap = source.IndexOf(' ');
            var element = (FrameworkElement)XamlReader.Load($"{source[..gap]} {space}{source[gap..]}");
            Preview.Children.Add(element);
            _parts.Add((_lines[last].End, element, CenterOf(element)));
        }
    }

    private static Vector2 CenterOf(FrameworkElement element) => element switch
    {
        Microsoft.UI.Xaml.Shapes.Polygon polygon => new Vector2((float)polygon.Points.Average(p => p.X), (float)polygon.Points.Max(p => p.Y)),
        _ => new Vector2((float)element.Width / 2, (float)element.Height / 2),
    };

    /// <summary>One colored line of code that can be revealed up to any character.</summary>
    private sealed partial class Line
    {
        public static readonly FontFamily Font = new("Cascadia Code, Consolas");

        private readonly List<(Run Run, string Text)> _runs = [];

        public Line(string text, int row, double start, double end)
        {
            (Row, Start, End, Length) = (row, start, end, text.Length);
            Block = new TextBlock { Height = LineHeight, FontFamily = Font, FontSize = 22, IsTextSelectionEnabled = false, Padding = new Thickness(0, 1, 0, 0) };
            foreach (Match token in Tokens().Matches(text))
            {
                var color = token.Value[0] switch
                {
                    '"' or (>= '0' and <= '9') => Palette.Hex(0xA8690A),
                    '<' or '/' or '>' => Palette.Hex(0x1F6B4A),
                    '=' => Palette.Hex(0x7C8AB5),
                    _ => Palette.Hex(0xC2182F),
                };
                var run = new Run { Foreground = new SolidColorBrush(color) };
                Block.Inlines.Add(run);
                _runs.Add((run, token.Value));
            }
        }

        public TextBlock Block { get; }

        public int Row { get; }

        public int Length { get; }

        public double Start { get; }

        public double End { get; }

        public void Reveal(int count)
        {
            foreach (var (run, text) in _runs)
            {
                var take = Math.Clamp(count, 0, text.Length);
                if (run.Text.Length != take)
                {
                    run.Text = text[..take];
                }

                count -= take;
            }
        }

        [GeneratedRegex("\"[^\"]*\"?|\\d[\\d, ]*\"?|</?[\\w:]+|/?>|=|[\\w:.]+|\\s+")]
        private static partial Regex Tokens();
    }
}
