using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.UI;
using WinUIXMas.Film;
using WinUIXMas.World;

namespace WinUIXMas.Title;

/// <summary>
/// The word that is both XAML and XMAS. Letters are thick Composition strokes rather than glyphs, so
/// the L can bend into an S with a path animation and dashes can wind around them like a candy cane.
/// The path animations are paused and scrubbed by film time.
/// </summary>
public sealed partial class WordView : Grid
{
    private const float Slot = 356;
    private const float Weight = 84;
    private const float Box = 700;

    private readonly Compositor _compositor;
    private readonly ContainerVisual _root;
    private readonly Letter _x, _a, _m, _s;
    private readonly SpriteVisual _halo;
    private AnimationController? _bend;

    public WordView()
    {
        IsHitTestVisible = false;
        _compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        _root = _compositor.CreateContainerVisual();
        _root.Size = new Vector2(FilmFrame.Width, FilmFrame.Height);
        _root.CenterPoint = new Vector3(FilmFrame.Width / 2, FilmFrame.Height / 2, 0);

        _halo = _compositor.CreateSpriteVisual();
        _halo.Size = new Vector2(2200, 1100);
        _halo.AnchorPoint = new Vector2(.5f);
        _halo.Offset = new Vector3(FilmFrame.Width / 2, FilmFrame.Height / 2, 0);
        var glow = _compositor.CreateRadialGradientBrush();
        glow.ColorStops.Add(_compositor.CreateColorGradientStop(0, Palette.Hex(0xFFD98A, 170)));
        glow.ColorStops.Add(_compositor.CreateColorGradientStop(.5f, Palette.Hex(0xFFE9C0, 70)));
        glow.ColorStops.Add(_compositor.CreateColorGradientStop(1, Palette.Hex(0xFFF4DC, 0)));
        _halo.Brush = glow;
        _root.Children.InsertAtTop(_halo);

        _x = new Letter(_compositor, Lines([[new(-108, -160), new(108, 160)], [new(108, -160), new(-108, 160)]]), Palette.Red);
        _a = new Letter(_compositor, Lines([[new(-122, 160), new(0, -160), new(122, 160)], [new(-70, 52), new(70, 52)]]), Palette.Hex(0xE09A1E));
        _m = new Letter(_compositor, Lines([[new(-134, 160), new(-112, -160), new(0, 62), new(112, -160), new(134, 160)]]), Palette.Green);
        _s = new Letter(_compositor, LetterL(), Palette.Hex(0xC2182F));
        foreach (var letter in (Letter[])[_x, _m, _s, _a])
        {
            _root.Children.InsertAtTop(letter.Visual);
        }

        ElementCompositionPreview.SetElementChildVisual(this, _root);
        PrepareBend();
        Visibility = Visibility.Collapsed;
    }

    public void Update(double bar)
    {
        var opening = bar is >= Timeline.MorphBar - 1.2 and < Timeline.NightBar + .16;
        var closing = bar is >= Timeline.FinaleBar + 10 and < Timeline.EndBar;
        Visibility = opening || closing ? Visibility.Visible : Visibility.Collapsed;
        if (opening)
        {
            Opening(bar - Timeline.MorphBar);
        }
        else if (closing)
        {
            Closing(bar - Timeline.FinaleBar);
        }
    }

    /// <summary>XAML becomes XMAS. <paramref name="at"/> counts bars from the start of the act.</summary>
    private void Opening(double at)
    {
        var born = Ease.OutBack(Ease.Span(at, -1.2, -.7));
        var grow = Ease.InOut(Ease.Span(at, 0, 1.5));
        var swap = Ease.Span(at, 2, 3.5);
        var bend = Ease.Span(at, 4, 5.6);
        var charge = Ease.Span(at, 5.8, 7.7);
        var hold = Ease.Span(at, 7.75, 8);
        var blast = Ease.Span(at, 8, 8.16);

        var shake = charge * charge * (1 - hold) * 7;
        _root.Offset = new Vector3(
            Ease.Lerp(EditorStage.WordCenter.X - FilmFrame.Width / 2, 0, grow) + shake * MathF.Sin((float)at * 190),
            Ease.Lerp(EditorStage.WordCenter.Y - FilmFrame.Height / 2, -20, grow) + shake * MathF.Cos((float)at * 233),
            0);
        var size = Ease.Lerp(EditorStage.WordScale * born, 1.02f, grow) * (1 + .05f * charge - .16f * Ease.Smooth(hold) + 1.5f * Ease.Out(blast));
        _root.Scale = new Vector3(size, size, 1);
        _root.Opacity = 1 - blast;
        _halo.Opacity = Ease.Smooth(charge);
        Pose(swap, bend, Ease.Clamp01(charge * 1.8), at);
    }

    /// <summary>The way home: XMAS settles back into XAML while the storm rolls in.</summary>
    private void Closing(double at)
    {
        var fall = Ease.Span(at, 10, 11);
        var unbend = 1 - Ease.Span(at, 12, 13.3);
        var unswap = 1 - Ease.Span(at, 12.9, 14.2);
        _root.Offset = new Vector3(0, -900 * (1 - Ease.OutBack(fall, 1.2f)) - 30, 0);
        _root.Scale = new Vector3(1.02f, 1.02f, 1);
        _root.Opacity = 1 - Ease.Span(at, 14.9, 15.6);
        _halo.Opacity = .55f * Ease.Smooth(fall);
        Pose(unswap, unbend, 1 - Ease.Span(at, 13.4, 14.6), at);
    }

    private void Pose(float swap, float bend, float festive, double at)
    {
        var center = new Vector2(FilmFrame.Width / 2, FilmFrame.Height / 2);
        Vector2 SlotAt(float i) => center + new Vector2((i - 1.5f) * Slot, 0);

        _x.Place(SlotAt(0), 0, Vector2.One);
        Hop(_a, 1, 2, swap, 300, MathF.Tau, SlotAt);
        Hop(_m, 2, 1, Ease.Span(swap, .06, .94), -70, 0, SlotAt);

        // The bend overshoots and quivers, like something springy.
        if (_bend is not null)
        {
            _bend.Progress = Ease.Clamp01(Ease.InOut(bend) + .05f * MathF.Sin(bend * 18) * bend * (1 - bend) * 4);
        }

        var stretch = MathF.Sin(bend * MathF.PI);
        _s.Place(SlotAt(3) + new Vector2(0, -34 * stretch), -.22f * MathF.Sin(bend * MathF.Tau), new Vector2(1 - .10f * stretch, 1 + .14f * stretch));

        // The S earns its stripes as it bends; the others join in for the build-up.
        var spin = (float)at * -96f;
        _s.Dress(Math.Max(Ease.Span(bend, .45, 1), festive), spin);
        _x.Dress(festive, spin);
        _a.Dress(festive, spin);
        _m.Dress(festive, spin);
    }

    private static void Hop(Letter letter, int from, int to, float u, float height, float spin, Func<float, Vector2> slot)
    {
        // Crouch, leap, then squash on landing.
        var crouch = Ease.Window(u, 0, .22, .10);
        var air = Ease.Span(u, .16, .82);
        var land = Ease.Window(u, .80, 1, .09);
        var arc = MathF.Sin(air * MathF.PI);
        var at = slot(Ease.Lerp(from, to, Ease.Smooth(air))) - new Vector2(0, height * arc) + new Vector2(0, 26 * (crouch + land));
        var squash = height > 0 ? .16f * (crouch + land) - .08f * arc : .10f * arc;
        letter.Place(at, spin * Ease.Smooth(air), new Vector2(1 + squash, 1 - squash));
    }

    // ---- Letter shapes ------------------------------------------------------------------------

    private static CanvasGeometry Lines(Vector2[][] figures)
    {
        using var path = new CanvasPathBuilder(CanvasDevice.GetSharedDevice());
        foreach (var figure in figures)
        {
            path.BeginFigure(figure[0]);
            foreach (var point in figure.AsSpan(1))
            {
                path.AddLine(point);
            }

            path.EndFigure(CanvasFigureLoop.Open);
        }

        return CanvasGeometry.CreatePath(path);
    }

    // L and S are both six cubic segments, which is what lets one interpolate into the other.
    private static CanvasGeometry LetterL()
    {
        Vector2[] p = [new(-82, -160), new(-82, -54), new(-82, 54), new(-82, 160), new(-22, 160), new(40, 160), new(102, 160)];
        using var path = new CanvasPathBuilder(CanvasDevice.GetSharedDevice());
        path.BeginFigure(p[0]);
        for (int i = 1; i < p.Length; i++)
        {
            path.AddCubicBezier(Vector2.Lerp(p[i - 1], p[i], 1 / 3f), Vector2.Lerp(p[i - 1], p[i], 2 / 3f), p[i]);
        }

        path.EndFigure(CanvasFigureLoop.Open);
        return CanvasGeometry.CreatePath(path);
    }

    private static CanvasGeometry LetterS()
    {
        using var path = new CanvasPathBuilder(CanvasDevice.GetSharedDevice());
        path.BeginFigure(98, -104);
        path.AddCubicBezier(new(86, -140), new(46, -162), new(0, -162));
        path.AddCubicBezier(new(-58, -162), new(-102, -130), new(-102, -84));
        path.AddCubicBezier(new(-102, -34), new(-56, -14), new(0, 0));
        path.AddCubicBezier(new(56, 14), new(102, 34), new(102, 84));
        path.AddCubicBezier(new(102, 130), new(58, 162), new(0, 162));
        path.AddCubicBezier(new(-46, 162), new(-86, 140), new(-98, 104));
        path.EndFigure(CanvasFigureLoop.Open);
        return CanvasGeometry.CreatePath(path);
    }

    private void PrepareBend()
    {
        var animation = _compositor.CreatePathKeyFrameAnimation();
        var linear = _compositor.CreateLinearEasingFunction();
        animation.InsertKeyFrame(0, new CompositionPath(LetterL()), linear);
        animation.InsertKeyFrame(1, new CompositionPath(LetterS()), linear);
        animation.Duration = TimeSpan.FromSeconds(1);
        _s.Geometry.StartAnimation(nameof(CompositionPathGeometry.Path), animation);
        _bend = _s.Geometry.TryGetAnimationController(nameof(CompositionPathGeometry.Path));
        _bend?.Pause();
    }

    private sealed class Letter
    {
        private readonly CompositionColorBrush _face;
        private readonly CompositionColorBrush _stripes;
        private readonly CompositionSpriteShape _winding;
        private readonly Color _color;

        public Letter(Compositor compositor, CanvasGeometry shape, Color color)
        {
            _color = color;
            Geometry = compositor.CreatePathGeometry(new CompositionPath(shape));
            _face = compositor.CreateColorBrush(Plain);
            _stripes = compositor.CreateColorBrush(color.Fade(0));

            var shapes = compositor.CreateShapeVisual();
            shapes.Size = new Vector2(Box);
            var origin = new Vector2(Box / 2);

            CompositionSpriteShape Stroke(CompositionBrush brush, float width, Vector2 offset)
            {
                var stroke = compositor.CreateSpriteShape(Geometry);
                stroke.StrokeBrush = brush;
                stroke.StrokeThickness = width;
                stroke.StrokeStartCap = stroke.StrokeEndCap = CompositionStrokeCap.Round;
                stroke.StrokeLineJoin = CompositionStrokeLineJoin.Round;
                stroke.Offset = origin + offset;
                shapes.Shapes.Add(stroke);
                return stroke;
            }

            // A stepped paper shadow, white edge, face, wound stripes, then a highlight along the upper left.
            for (int i = 4; i > 0; i--)
            {
                Stroke(compositor.CreateColorBrush(Palette.Hex(0x1B2A5E, 26)), Weight + 8 + i * 8, new Vector2(6, 15));
            }

            Stroke(compositor.CreateColorBrush(Palette.Hex(0xFFFFFF)), Weight + 16, Vector2.Zero);
            Stroke(_face, Weight, Vector2.Zero);
            _winding = Stroke(_stripes, Weight, Vector2.Zero);
            _winding.StrokeStartCap = _winding.StrokeEndCap = CompositionStrokeCap.Flat;
            _winding.StrokeDashCap = CompositionStrokeCap.Flat;
            _winding.StrokeDashArray.Add(37);
            _winding.StrokeDashArray.Add(37);
            Stroke(compositor.CreateColorBrush(Palette.Hex(0xFFFFFF, 92)), 11, new Vector2(-19, -19));

            shapes.CenterPoint = new Vector3(Box / 2, Box / 2, 0);
            Visual = shapes;
        }

        private static Color Plain => Palette.Hex(0x2C4FC4);

        public CompositionPathGeometry Geometry { get; }

        public ShapeVisual Visual { get; }

        public void Place(Vector2 at, float angle, Vector2 scale)
        {
            Visual.Offset = new Vector3(at - new Vector2(Box / 2), 0);
            Visual.RotationAngle = angle;
            Visual.Scale = new Vector3(scale, 1);
        }

        public void Dress(float festive, float spin)
        {
            _face.Color = Palette.Mix(Plain, Palette.Hex(0xFFF9EE), festive);
            _stripes.Color = _color.Fade(festive);
            _winding.StrokeDashOffset = spin;
        }
    }
}
