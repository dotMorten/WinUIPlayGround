using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Brushes;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.Graphics.DirectX;
using Windows.UI;

namespace WinUIXMas.World;

public static class Palette
{
    public static readonly Color Ink = Hex(0x070B1E);
    public static readonly Color Night = Hex(0x0E1738);
    public static readonly Color Dusk = Hex(0x1B2A5E);
    public static readonly Color Haze = Hex(0x4A5C9E);
    public static readonly Color Snow = Hex(0xEAF1FF);
    public static readonly Color SnowShade = Hex(0xAFC1EA);
    public static readonly Color SnowDeep = Hex(0x6F86C4);
    public static readonly Color Warm = Hex(0xFFC866);
    public static readonly Color Amber = Hex(0xFF9A3C);
    public static readonly Color Gold = Hex(0xF4B942);
    public static readonly Color Cream = Hex(0xFFF4DC);
    public static readonly Color Red = Hex(0xD7263D);
    public static readonly Color DeepRed = Hex(0x8E1B2E);
    public static readonly Color Green = Hex(0x1F6B4A);
    public static readonly Color DeepGreen = Hex(0x0F3D33);
    public static readonly Color Wood = Hex(0x7A4527);
    public static readonly Color DeepWood = Hex(0x47261A);
    public static readonly Color Skin = Hex(0xF6C9A4);

    public static readonly Color[] Bulbs = [Hex(0xFF4D5E), Hex(0xFFC04D), Hex(0x4DE08A), Hex(0x53B8FF), Hex(0xE07BFF)];

    public static Color Hex(uint rgb, byte alpha = 255) =>
        Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb(
            (byte)(a.A + (b.A - a.A) * t),
            (byte)(a.R + (b.R - a.R) * t),
            (byte)(a.G + (b.G - a.G) * t),
            (byte)(a.B + (b.B - a.B) * t));
    }

    public static Color Fade(this Color c, float alpha) =>
        Color.FromArgb((byte)(c.A * Math.Clamp(alpha, 0, 1)), c.R, c.G, c.B);
}

/// <summary>A pre-rendered sheet of artwork that can be moved cheaply every frame.</summary>
public sealed class Sheet(CanvasRenderTarget image, Rect area)
{
    public Rect Area { get; } = area;

    public void Draw(CanvasDrawingSession ds, float opacity = 1) =>
        ds.DrawImage(image, Area, image.Bounds, opacity, CanvasImageInterpolation.Linear);

    /// <summary>Draws one vertical slice, given as fractions of the width.</summary>
    public void DrawSlice(CanvasDrawingSession ds, Rect target, float from, float width, float opacity)
    {
        var bounds = image.Bounds;
        ds.DrawImage(image, target, new Rect(bounds.Width * from, 0, bounds.Width * width, bounds.Height), opacity, CanvasImageInterpolation.Linear);
    }
}

/// <summary>Draws shapes as cut paper: a soft cast shadow, a fill and a thin lit edge.</summary>
public sealed class PaperKit
{
    private readonly CanvasBitmap _grain;

    public PaperKit(ICanvasResourceCreator device)
    {
        Device = device;
        const int size = 256;
        var pixels = new byte[size * size * 4];
        var rng = new Random(4);
        for (int i = 0; i < size * size; i++)
        {
            // Fine speckle with a hint of horizontal fibre.
            var fibre = Math.Sin(i / size * .9 + rng.NextDouble() * .4) * 5;
            var v = (byte)Math.Clamp(128 + (rng.NextDouble() - .5) * 46 + fibre, 0, 255);
            pixels[i * 4] = pixels[i * 4 + 1] = pixels[i * 4 + 2] = v;
            pixels[i * 4 + 3] = 255;
        }

        _grain = CanvasBitmap.CreateFromBytes(device, pixels, size, size, DirectXPixelFormat.B8G8R8A8UIntNormalized);
        Glow = CreateGlow(device);
        Flakes = [CreateDot(device), CreateFlake(device, 0), CreateFlake(device, 1), CreateFlake(device, 2)];
    }

    public ICanvasResourceCreator Device { get; }

    /// <summary>A white radial falloff, tinted and added to make things glow.</summary>
    public CanvasRenderTarget Glow { get; }

    public CanvasRenderTarget[] Flakes { get; }

    public Sheet Bake(Rect area, float scale, Action<CanvasDrawingSession> draw)
    {
        // Painting straight into a bitmap, rather than recording and replaying, keeps hundreds of shadows affordable.
        var (width, height) = ((float)area.Width * scale, (float)area.Height * scale);
        var target = new CanvasRenderTarget(Device, width, height, 96);
        using var content = new CanvasRenderTarget(Device, width, height, 96);
        using (var ds = content.CreateDrawingSession())
        {
            ds.Clear(Colors.Clear);
            ds.Transform = Matrix3x2.CreateTranslation(-(float)area.X, -(float)area.Y) * Matrix3x2.CreateScale(scale);
            draw(ds);
        }
        using var grain = new BorderEffect { Source = _grain, ExtendX = CanvasEdgeBehavior.Wrap, ExtendY = CanvasEdgeBehavior.Wrap };
        using var textured = new BlendEffect { Background = content, Foreground = grain, Mode = BlendEffectMode.SoftLight };
        using var clipped = new AlphaMaskEffect { Source = textured, AlphaMask = content };
        using (var ds = target.CreateDrawingSession())
        {
            ds.Clear(Colors.Clear);
            ds.DrawImage(clipped);
        }

        return new Sheet(target, area);
    }

    /// <summary>Cuts one shape out of paper and lays it down.</summary>
    public void Cut(CanvasDrawingSession ds, CanvasGeometry shape, ICanvasBrush fill, float lift = 8, float edge = .22f)
    {
        // Blur only where it can be seen; small pieces get a stepped shadow that costs next to nothing.
        if (lift >= 8)
        {
            using var silhouette = new CanvasCommandList(Device);
            using (var s = silhouette.CreateDrawingSession())
            {
                s.FillGeometry(shape, Colors.Black);
            }

            using var shadow = new ShadowEffect { Source = silhouette, BlurAmount = lift * .8f, ShadowColor = Palette.Hex(0x03061A, 150), Optimization = EffectOptimization.Speed };
            ds.DrawImage(shadow, new Vector2(lift * .25f, lift * .55f));
        }
        else if (lift > 0)
        {
            for (int i = 3; i > 0; i--)
            {
                ds.FillGeometry(shape, new Vector2(lift * .11f, lift * .27f) * i, Palette.Hex(0x03061A, 38));
            }
        }

        ds.FillGeometry(shape, fill);
        if (edge > 0)
        {
            ds.DrawGeometry(shape, Vector2.Zero, Colors.White.Fade(edge), 1.2f);
        }
    }
    public void Cut(CanvasDrawingSession ds, CanvasGeometry shape, Color fill, float lift = 8, float edge = .22f)
    {
        using var brush = new CanvasSolidColorBrush(Device, fill);
        Cut(ds, shape, brush, lift, edge);
    }

    public CanvasLinearGradientBrush Vertical(float top, float bottom, params ReadOnlySpan<Color> colors)
    {
        var stops = new CanvasGradientStop[colors.Length];
        for (int i = 0; i < colors.Length; i++)
        {
            stops[i] = new CanvasGradientStop { Color = colors[i], Position = i / (float)Math.Max(1, colors.Length - 1) };
        }

        return new CanvasLinearGradientBrush(Device, stops) { StartPoint = new Vector2(0, top), EndPoint = new Vector2(0, bottom) };
    }

    public CanvasGeometry Polygon(params Vector2[] points) => CanvasGeometry.CreatePolygon(Device, points);

    /// <summary>A closed shape whose outline runs smoothly through the given points.</summary>
    public CanvasGeometry Smooth(ReadOnlySpan<Vector2> points, bool closed = true)
    {
        using var path = new CanvasPathBuilder(Device);
        path.BeginFigure(points[0]);
        var n = points.Length;
        for (int i = 0; i < (closed ? n : n - 1); i++)
        {
            var p0 = closed ? points[(i - 1 + n) % n] : points[Math.Max(i - 1, 0)];
            var p1 = points[i];
            var p2 = points[(i + 1) % n];
            var p3 = closed ? points[(i + 2) % n] : points[Math.Min(i + 2, n - 1)];
            path.AddCubicBezier(p1 + (p2 - p0) / 6, p2 - (p3 - p1) / 6, p2);
        }

        path.EndFigure(closed ? CanvasFigureLoop.Closed : CanvasFigureLoop.Open);
        return CanvasGeometry.CreatePath(path);
    }

    /// <summary>Ground: a smooth top edge filled down to <paramref name="bottom"/>.</summary>
    public CanvasGeometry Ground(Func<float, float> height, float from, float to, float bottom, float step = 40)
    {
        using var path = new CanvasPathBuilder(Device);
        path.BeginFigure(from, bottom);
        for (var x = from; x <= to; x += step)
        {
            path.AddLine(x, height(x));
        }

        path.AddLine(to, height(to));
        path.AddLine(to, bottom);
        path.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(path);
    }

    public void DrawGlow(CanvasDrawingSession ds, Vector2 at, float radius, Color color, float strength)
    {
        if (strength <= .004f)
        {
            return;
        }

        var blend = ds.Blend;
        ds.Blend = CanvasBlend.Add;
        using (var sprites = ds.CreateSpriteBatch())
        {
            var k = Math.Clamp(strength, 0, 1);
            sprites.Draw(Glow, new Rect(at.X - radius, at.Y - radius, radius * 2, radius * 2),
                new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, k));
        }

        ds.Blend = blend;
    }

    private static CanvasRenderTarget CreateGlow(ICanvasResourceCreator device)
    {
        var target = new CanvasRenderTarget(device, 128, 128, 96);
        using var ds = target.CreateDrawingSession();
        ds.Clear(Colors.Clear);
        CanvasGradientStop[] stops =
        [
            new() { Position = 0, Color = Palette.Hex(0xFFFFFF) },
            new() { Position = .18f, Color = Palette.Hex(0xFFFFFF, 140) },
            new() { Position = .45f, Color = Palette.Hex(0xFFFFFF, 42) },
            new() { Position = 1, Color = Palette.Hex(0xFFFFFF, 0) },
        ];
        using var brush = new CanvasRadialGradientBrush(device, stops) { Center = new(64, 64), RadiusX = 64, RadiusY = 64 };
        ds.FillRectangle(0, 0, 128, 128, brush);
        return target;
    }

    private static CanvasRenderTarget CreateDot(ICanvasResourceCreator device)
    {
        var target = new CanvasRenderTarget(device, 32, 32, 96);
        using var ds = target.CreateDrawingSession();
        ds.Clear(Colors.Clear);
        using var brush = new CanvasRadialGradientBrush(device,
        [
            new() { Position = 0, Color = Palette.Hex(0xFFFFFF) },
            new() { Position = .5f, Color = Palette.Hex(0xFFFFFF, 235) },
            new() { Position = 1, Color = Palette.Hex(0xFFFFFF, 0) },
        ]) { Center = new(16, 16), RadiusX = 16, RadiusY = 16 };
        ds.FillCircle(16, 16, 16, brush);
        return target;
    }

    /// <summary>Six-fold crystals, like flakes folded and snipped from paper.</summary>
    private static CanvasRenderTarget CreateFlake(ICanvasResourceCreator device, int kind)
    {
        var target = new CanvasRenderTarget(device, 128, 128, 96);
        using var ds = target.CreateDrawingSession();
        ds.Clear(Colors.Clear);
        using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };
        for (int arm = 0; arm < 6; arm++)
        {
            ds.Transform = Matrix3x2.CreateRotation(arm * MathF.PI / 3) * Matrix3x2.CreateTranslation(64, 64);
            ds.DrawLine(0, 0, 0, -56, Colors.White, 5, round);
            var branches = kind == 0 ? 3 : 2;
            for (int b = 0; b < branches; b++)
            {
                var y = -22 - b * (kind == 1 ? 18 : 13);
                var reach = (kind == 2 ? 11 + b * 5 : 17 - b * 3);
                ds.DrawLine(0, y, -reach, y - reach * .8f, Colors.White, 4, round);
                ds.DrawLine(0, y, reach, y - reach * .8f, Colors.White, 4, round);
            }

            if (kind == 1)
            {
                using var petal = CanvasGeometry.CreatePolygon(device, [new(0, -8), new(9, -20), new(0, -34), new(-9, -20)]);
                ds.FillGeometry(petal, Colors.White);
            }
            else if (kind == 2)
            {
                ds.FillCircle(0, -56, 6, Colors.White);
            }
        }

        ds.Transform = Matrix3x2.CreateTranslation(64, 64);
        ds.FillCircle(0, 0, 8, Colors.White);
        return target;
    }
}

internal static class Colors
{
    public static readonly Color White = Palette.Hex(0xFFFFFF);
    public static readonly Color Black = Palette.Hex(0x000000);
    public static readonly Color Clear = Palette.Hex(0x000000, 0);
}
