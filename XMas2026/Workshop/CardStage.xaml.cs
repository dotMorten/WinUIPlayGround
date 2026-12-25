using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;
using Windows.UI.Core;
using Windows.UI.Input.Inking;
using WinUIXMas.Film;
using WinUIXMas.World;

namespace WinUIXMas.Workshop;

/// <summary>The finale's card, signed stroke by stroke on an InkCanvas.</summary>
public sealed partial class CardStage : UserControl
{
    private const double Arrive = 4.4;
    private const double Sign = 5.4;
    private const double Signed = 8.2;
    private const double Leave = 9.3;

    // Pen positions for "Santa" and a flourish; each row is one stroke.
    private static readonly Vector2[][] Pen =
    [
        [new(150, 62), new(122, 40), new(84, 48), new(74, 78), new(104, 102), new(134, 128), new(126, 166), new(84, 180), new(48, 158)],
        [new(232, 114), new(204, 102), new(180, 124), new(180, 158), new(206, 170), new(230, 146), new(236, 112), new(234, 150), new(248, 172), new(268, 156), new(280, 114), new(278, 170), new(284, 134), new(308, 110), new(324, 126), new(322, 158), new(338, 172), new(358, 154), new(384, 62), new(374, 136), new(382, 170), new(404, 166), new(420, 146)],
        [new(350, 100), new(384, 94), new(418, 92)],
        [new(486, 114), new(458, 102), new(434, 124), new(434, 158), new(460, 170), new(484, 146), new(490, 112), new(488, 150), new(504, 172), new(536, 158), new(574, 122)],
        [new(566, 176), new(600, 196), new(470, 214), new(280, 212), new(110, 222), new(66, 238), new(170, 246), new(380, 232), new(560, 226)],
    ];

    private readonly List<(int Stroke, Vector2 At)> _trail = [];
    // What the viewer has drawn. Put back if the signature has to start over.
    private readonly List<InkStroke> _guestStrokes = [];
    private int _drawn = -1;

    public CardStage()
    {
        InitializeComponent();
        var presenter = Ink.InkPresenter;
        presenter.InputDeviceTypes = CoreInputDeviceTypes.Mouse | CoreInputDeviceTypes.Pen | CoreInputDeviceTypes.Touch;
        presenter.UpdateDefaultDrawingAttributes(new InkDrawingAttributes { Color = Palette.Green, Size = new Size(6, 6), FitToCurve = true });
        presenter.StrokeInput.StrokeStarted += (_, _) => Touched?.Invoke();
        presenter.StrokesCollected += (_, e) => _guestStrokes.AddRange(e.Strokes.Select(s => s.Clone()));
        for (int s = 0; s < Pen.Length; s++)
        {
            Trace(s, Pen[s]);
        }

        Visibility = Visibility.Collapsed;
    }

    /// <summary>Raised when someone starts drawing on the card.</summary>
    public event Action? Touched;

    public void Update(double bar)
    {
        var into = bar - Timeline.FinaleBar;
        var visible = into is >= Arrive and < Leave + .7;
        Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        if (!visible)
        {
            // The next showing starts with a clean card.
            _guestStrokes.Clear();
            _drawn = -1;
            return;
        }

        var enter = Ease.OutBack(Ease.Span(into, Arrive, Arrive + .8), 1.2f);
        var exit = Ease.In(Ease.Span(into, Leave, Leave + .7));
        // A render transform, not Translation: in 2.7.1-experimental an InkCanvas under a translated parent gets no input.
        CardMotion.TranslateY = 1000 * (1 - enter) - 1100 * exit;
        CardMotion.Rotation = 2.2 + 9 * (1 - enter) - 12 * exit;
        var sign = Ease.OutBack(Ease.Span(into, Arrive + .5, Arrive + 1.1));
        InkSign.Translation = new Vector3(0, 340 * (1 - sign) + 400 * exit, 0);

        Write((int)(Ease.Span(into, Sign, Signed) * _trail.Count), into);
    }

    private void Write(int count, double into)
    {
        var tip = _trail[Math.Clamp(count, 1, _trail.Count) - 1].At;
        var away = Ease.InOut(Ease.Span(into, Signed + .05, Signed + .7)) + 1 - Ease.Smooth(Ease.Span(into, Sign - .5, Sign));
        Quill.Translation = new Vector3(tip + new Vector2(260, -420) * away, 0);
        Quill.Opacity = 1 - Ease.Clamp01(away * 1.4 - .3);
        if (count == _drawn)
        {
            return;
        }

        // Ink is only ever added while Santa writes. Clearing and redrawing it each frame lets an empty
        // canvas reach the screen, which flickers. Only jumping backwards starts the signature over.
        var ink = Ink.InkPresenter.StrokeContainer;
        if (_drawn < 0 || count < _drawn)
        {
            ink.Clear();
            ink.AddStrokes(_guestStrokes.Select(s => s.Clone()));
            _drawn = 0;
        }

        var builder = new InkStrokeBuilder();
        builder.SetDefaultDrawingAttributes(new InkDrawingAttributes
        {
            Color = Palette.Hex(0xB3172F),
            Size = new Size(8, 8),
            PenTip = PenTipShape.Circle,
            IgnorePressure = false,
            FitToCurve = false,
        });

        // Each new piece starts on the last point already drawn, so the pieces join up.
        var from = Math.Max(_drawn - 1, 0);
        foreach (var piece in Enumerable.Range(from, count - from).GroupBy(i => _trail[i].Stroke))
        {
            var points = piece.Select(i => new InkPoint(new Point(_trail[i].At.X, _trail[i].At.Y), Pressure(i))).ToList();
            if (points.Count > 1)
            {
                ink.AddStroke(builder.CreateStrokeFromInkPoints(points, Matrix3x2.Identity));
            }
        }

        _drawn = count;
    }

    // Slow curves press harder than fast sweeps, like a real nib.
    private float Pressure(int i)
    {
        var speed = i == 0 || _trail[i - 1].Stroke != _trail[i].Stroke ? 0 : Vector2.Distance(_trail[i].At, _trail[i - 1].At);
        return Math.Clamp(.85f - speed * .055f, .30f, .85f);
    }
    private void Trace(int stroke, Vector2[] p)
    {
        const int steps = 9;
        for (int i = 0; i < p.Length - 1; i++)
        {
            var (a, b, c, d) = (p[Math.Max(i - 1, 0)], p[i], p[i + 1], p[Math.Min(i + 2, p.Length - 1)]);
            for (int s = 0; s < steps; s++)
            {
                _trail.Add((stroke, Spline(a, b, c, d, s / (float)steps)));
            }
        }

        _trail.Add((stroke, p[^1]));
    }

    // Catmull-Rom: a smooth curve through b and c, shaped by their neighbours.
    private static Vector2 Spline(Vector2 a, Vector2 b, Vector2 c, Vector2 d, float t) =>
        .5f * ((2 * b) + ((c - a) * t) + (((2 * a) - (5 * b) + (4 * c) - d) * t * t) + (((3 * b) - a - (3 * c) + d) * t * t * t));
}
