using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Charts;
using Microsoft.UI.Xaml.Controls.Tabular;
using Microsoft.UI.Xaml.Media;
using WinUIXMas.Film;
using WinUIXMas.World;

namespace WinUIXMas.Workshop;

/// <summary>A row on the list.</summary>
[WinRT.GeneratedBindableCustomProperty]
public sealed partial class Child(string name, string knownFor, int deeds)
{
    public string Name { get; } = name;

    public string KnownFor { get; } = knownFor;

    public int Deeds { get; } = deeds;

    public string Verdict => Deeds >= 50 ? "NICE" : "NAUGHTY";

    public Brush Seal => new SolidColorBrush(Deeds >= 50 ? Palette.Green : Palette.Red);
}

/// <summary>Act 4: real WinUI controls, dressed for Christmas and timed to the score.</summary>
public sealed partial class WorkshopStage : UserControl
{
    private static readonly string[] Regions = ["Asia", "Africa", "Europe", "Americas", "Oceania"];
    private static readonly double[] Presents = [92, 74, 61, 83, 38];
    private static readonly double[] Cookies = [46, 33, 86, 58, 71];

    private readonly MatrixTransform _camera = new();
    private InsetClip? _reveal;
    private bool? _sorted;
    private bool _sortingOnCue;
    private bool _sortedByHand;

    public WorkshopStage()
    {
        InitializeComponent();
        Room.RenderTransform = _camera;
        List.ItemsSource = new List<Child>
        {
            new("Theo", "testing for accessibility", 76),
            new("Hex", "hard-coding colors", 12),
            new("Ada", "always shipping Native AOT", 97),
            new("Freya", "shipping on a Friday", 5),
            new("Dot", "submitting detailed WinUI bug reports", 100),
            new("Nora", "testing with Narrator", 91),
            new("Warren", "ignoring build warnings", 9),
            new("Virgil", "virtualizing long lists", 84),
            new("Bo", "never using x:Bind", 18),
        };

        List.AddHandler(PointerPressedEvent, new PointerEventHandler((_, _) => Touched?.Invoke()), true);
        List.Sorting += (_, _) => _sortedByHand |= !_sortingOnCue;

        Deliveries.SizeChanged += FillChart;
        Deliveries.Axes.Add(new CategoryAxis { TickLabelBrush = new SolidColorBrush(Palette.Cream), AxisLineBrush = new SolidColorBrush(Palette.Gold), GridLines = GridLines.None });
        Deliveries.Axes.Add(new LinearAxis { Minimum = 0, Maximum = 100, Spacing = 25, TickLabelBrush = new SolidColorBrush(Palette.Cream), AxisLineBrush = new SolidColorBrush(Palette.Gold), GridLineMajorBrush = new SolidColorBrush(Palette.Hex(0xF4B942, 70)) });

        Visibility = Visibility.Collapsed;
    }

    /// <summary>Raised when someone uses the table themselves.</summary>
    public event Action? Touched;

    public void Update(double bar)
    {
        var visible = WorkshopShot.IsOn(bar);
        Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            // The next showing starts with a fresh list.
            (_sorted, _sortedByHand) = (null, false);
            return;
        }

        var shot = WorkshopShot.Transform(bar);
        _camera.Matrix = new Matrix(shot.M11, shot.M12, shot.M21, shot.M22, shot.M31, shot.M32);
        var into = bar - Timeline.WorkshopBar;

        SortList(into >= 2.5);
        RevealChart(Ease.Span(into, 9, 10.6));
    }

    private void SortList(bool sorted)
    {
        if (_sorted == sorted || _sortedByHand)
        {
            return;
        }

        _sorted = sorted;
        _sortingOnCue = true;
        if (sorted)
        {
            List.SortByColumn(DeedsColumn, SortDirection.Descending);
        }
        else
        {
            List.ClearSort();
        }

        _sortingOnCue = false;
    }

    /// <summary>
    /// Every mark in the plot is drawn by the Chart itself: bars, value labels, and a line whose markers
    /// are the baubles. The data is supplied once, when the chart has a size, so it never redraws mid-scene.
    /// </summary>
    private void FillChart(object sender, SizeChangedEventArgs e)
    {
        if (e.NewSize.Width < 1)
        {
            return;
        }

        Deliveries.SizeChanged -= FillChart;
        DispatcherQueue.TryEnqueue(() =>
        {
            Deliveries.Series.Add(new BarSeries
            {
                Title = "Presents",
                Orientation = BarOrientation.Vertical,
                Fill = new SolidColorBrush(Palette.Red),
                Stroke = new SolidColorBrush(Palette.Cream),
                StrokeThickness = 3,
                ShowDataLabels = true,
                DataLabelBrush = new SolidColorBrush(Palette.Hex(0xFFE08A)),
                XValues = new Samples { ItemsSource = Regions },
                YValues = new Samples { ItemsSource = Presents },
            });

            var cookies = new LineSeries
            {
                Title = "Cookies",
                Stroke = new SolidColorBrush(Palette.Gold),
                StrokeThickness = 3,
                ShowDataMarkers = true,
                MarkerShape = MarkerShape.Circle,
                XValues = new Samples { ItemsSource = Regions },
                YValues = new Samples { ItemsSource = Cookies },
            };
            for (uint i = 0; i < Cookies.Length; i++)
            {
                cookies.DataMarkerOverrides[i] = new DataMarkerOverride(MarkerShape.Circle, new SolidColorBrush(Palette.Bulbs[(i + 1) % Palette.Bulbs.Length]));
            }

            Deliveries.Series.Add(cookies);
        });
    }

    /// <summary>Unveils the finished chart from left to right by moving a clip on its container.</summary>
    private void RevealChart(float progress)
    {
        if (_reveal is null)
        {
            var visual = ElementCompositionPreview.GetElementVisual(Plot);
            visual.Clip = _reveal = visual.Compositor.CreateInsetClip();
        }

        _reveal.RightInset = (float)Plot.ActualWidth * (1 - Ease.InOut(progress));
    }
}
