using System.Numerics;
using Microsoft.Graphics.Canvas;
using Windows.Foundation;

namespace WinUIXMas.World;

/// <summary>Maps the 1920x1080 design space onto the window. Art bleeds past it on wide or tall windows.</summary>
public readonly struct FilmFrame
{
    public const float Width = 1920;
    public const float Height = 1080;

    public FilmFrame(Size pixels)
    {
        var w = (float)Math.Max(pixels.Width, 1);
        var h = (float)Math.Max(pixels.Height, 1);
        Scale = Math.Min(w / Width, h / Height);
        ToWindow = Matrix3x2.CreateTranslation(-Width / 2, -Height / 2) * Matrix3x2.CreateScale(Scale) * Matrix3x2.CreateTranslation(w / 2, h / 2);
        Visible = new Rect(Width / 2 - w / Scale / 2, Height / 2 - h / Scale / 2, w / Scale, h / Scale);
    }

    public float Scale { get; }

    public Matrix3x2 ToWindow { get; }

    /// <summary>The part of design space that is on screen.</summary>
    public Rect Visible { get; }

    public float Left => (float)Visible.Left;

    public float Right => (float)Visible.Right;

    public float Top => (float)Visible.Top;

    public float Bottom => (float)Visible.Bottom;
}

/// <summary>A camera over parallax layers. Depth 0 is infinitely far away, 1 is the subject.</summary>
public readonly record struct Camera(float X, float Y, float Zoom, Vector2 Focus)
{
    public Matrix3x2 For(float depth, Matrix3x2 toWindow)
    {
        var zoom = 1 + (Zoom - 1) * depth;
        return Matrix3x2.CreateTranslation(-X * depth, -Y * (.5f + .5f * depth)) * Matrix3x2.CreateScale(zoom, Focus) * toWindow;
    }
}

/// <summary>Snowfall as a pure function of time, so any frame can be revisited exactly.</summary>
public sealed class Snowfall
{
    private readonly (float X, float Y, float Depth, float Sway, int Kind)[] _flakes;

    public Snowfall(int seed, int count, float crystals)
    {
        var rng = new Random(seed);
        _flakes = new (float, float, float, float, int)[count];
        for (int i = 0; i < count; i++)
        {
            var depth = MathF.Pow(rng.NextSingle(), 1.7f);
            _flakes[i] = (rng.NextSingle(), rng.NextSingle(), depth, rng.NextSingle() * 6.28f, rng.NextSingle() < crystals * depth ? 1 + rng.Next(3) : 0);
        }
    }

    public void Draw(CanvasDrawingSession ds, PaperKit paper, in FilmFrame frame, double t, float minSize, float maxSize, float wind, float amount, float opacity, float speed = 1)
    {
        var width = (float)frame.Visible.Width + 200;
        var height = (float)frame.Visible.Height + 120;
        var count = (int)(_flakes.Length * Math.Clamp(amount, 0, 1));
        using var sprites = ds.CreateSpriteBatch(CanvasSpriteSortMode.Bitmap);
        for (int i = 0; i < count; i++)
        {
            var (fx, fy, depth, sway, kind) = _flakes[i];
            var fall = (38 + 130 * depth) * speed;
            var y = Mod(fy * height + fall * t, height);
            var x = Mod(fx * width + wind * (.35f + depth) * t + Math.Sin(t * (.5 + depth) + sway) * (12 + 26 * depth), width);
            var size = minSize + (maxSize - minSize) * depth;
            var at = new Vector2((float)x + frame.Left - 100, (float)y + frame.Top - 60);
            var alpha = opacity * (.35f + .65f * depth) * (kind == 0 ? .9f : .8f);
            var tint = new Vector4(.95f, .97f, 1, alpha);
            var bitmap = paper.Flakes[kind];
            var half = (float)bitmap.Size.Width / 2;
            var scale = size * (kind == 0 ? 1 : 2.3f) / half / 2;
            sprites.Draw(bitmap, at, tint, new Vector2(half), kind == 0 ? 0 : (float)(t * (.3 + sway * .12) + sway), new Vector2(scale), CanvasSpriteFlip.None);
        }
    }

    private static double Mod(double a, double b)
    {
        a %= b;
        return a < 0 ? a + b : a;
    }
}
