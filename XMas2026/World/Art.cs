using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Microsoft.Graphics.Canvas.Text;
using Windows.Foundation;
using Windows.UI;
using WinUIXMas.Film;

namespace WinUIXMas.World;

/// <summary>A strand of bulbs hanging between two points.</summary>
public readonly record struct Strand(Vector2 From, Vector2 To, float Sag, int Bulbs)
{
    public Vector2 At(float u) => Vector2.Lerp(From, To, u) + new Vector2(0, Sag * 4 * u * (1 - u));
}

/// <summary>Camera moves shared by the painted room and the XAML controls inside it.</summary>
public static class WorkshopShot
{
    public const float StationWidth = 1920;

    public static float CameraX(double bar)
    {
        return bar < Timeline.MandalaBar + 2 ? 0 : StationWidth;
    }

    /// <summary>True while a station is on screen, including the cuts in and out of it.</summary>
    public static bool IsOn(double bar) =>
        bar is >= Timeline.WorkshopBar and < Timeline.MandalaBar + 1 or >= Timeline.ChartBar - .6 and < Timeline.LightsBar;
    /// <summary>
    /// The camera only cuts, never drifts: zooming live text makes every line snap to the pixel grid
    /// separately, which reads as flicker.
    /// </summary>
    public static Matrix3x2 Transform(double bar) => Matrix3x2.CreateTranslation(-CameraX(bar), 0);
}

/// <summary>All pre-painted artwork. Built once on a background thread and shared by both canvases.</summary>
public sealed class Art
{
    public Art(ICanvasResourceCreator device, float scale)
    {
        Paper = new PaperKit(device);
        Scenery = new Scenery(Paper, scale);
        Cast = new Cast(Paper);
        Room = Paper.Bake(new Rect(-700, -260, 5240, 1600), Math.Min(scale, 1.15f), PaintRoom);
        Square = Paper.Bake(new Rect(-700, 780, 3320, 560), scale, PaintSquare);
        Tree = Paper.Bake(new Rect(-420, -960, 840, 1060), scale, PaintTree);
        Clouds = [.. Enumerable.Range(0, 4).Select(i => Paper.Bake(new Rect(-330, -130, 660, 260), 1, ds => PaintCloud(ds, 40 + i)))];
        Banners = [.. Greetings.Select(text => Paper.Bake(new Rect(0, 0, 900, 170), 1.6f, ds => PaintBanner(ds, text)))];
        Mandala = new Mandala(Paper);
    }

    private static readonly string[] Greetings = ["Merry XAML!", "and a happy dotnet new winui"];

    public PaperKit Paper { get; }

    public Scenery Scenery { get; }

    public Cast Cast { get; }

    public Sheet Room { get; }

    public Sheet Square { get; }

    public Sheet Tree { get; }

    public Sheet[] Clouds { get; }

    public Sheet[] Banners { get; }

    public Mandala Mandala { get; }

    public List<Strand> RoomLights { get; } = [];

    /// <summary>Tree bulbs in lighting order, bottom to top.</summary>
    public List<Vector2> TreeBulbs { get; } = [];

    public static Vector2 TreeTop => new(0, -872);

    // ---- The workshop -------------------------------------------------------------------------

    private void PaintRoom(CanvasDrawingSession ds)
    {
        var rng = new Random(31);
        const float left = -700, right = 4540, floor = 912;

        using (var wall = Paper.Vertical(-260, floor, Palette.Hex(0x3B1F1A), Palette.Hex(0x7C4429), Palette.Hex(0x9A5A34)))
        {
            ds.FillRectangle(left, -260, right - left, 1400, wall);
        }

        // Tongue-and-groove planks with grain and knots.
        for (var x = left; x < right; x += 74)
        {
            var tone = (rng.NextSingle() - .5f) * .22f;
            ds.FillRectangle(x, -260, 74, 1200, tone > 0 ? Palette.Hex(0xFFC98A, (byte)(tone * 160)) : Palette.Hex(0x1A0906, (byte)(-tone * 420)));
            ds.DrawLine(x, -260, x, floor, Palette.Hex(0x1C0B08, 120), 3);
            ds.DrawLine(x + 3, -260, x + 3, floor, Palette.Hex(0xFFD9A8, 34), 1.5f);
            for (int g = 0; g < 3; g++)
            {
                var gx = x + 12 + rng.NextSingle() * 50;
                using var path = new CanvasPathBuilder(Paper.Device);
                path.BeginFigure(gx, -260);
                path.AddCubicBezier(new(gx + 14 * (rng.NextSingle() - .5f), 100), new(gx + 26 * (rng.NextSingle() - .5f), 500), new(gx, floor));
                path.EndFigure(CanvasFigureLoop.Open);
                using var grain = CanvasGeometry.CreatePath(path);
                ds.DrawGeometry(grain, Vector2.Zero, Palette.Hex(0x2A110B, 60), 1.6f);
            }

            if (rng.NextSingle() < .5f)
            {
                var knot = new Vector2(x + 20 + rng.NextSingle() * 34, 40 + rng.NextSingle() * 780);
                ds.FillEllipse(knot, 6, 10, Palette.Hex(0x2A110B, 110));
                ds.DrawEllipse(knot, 10, 17, Palette.Hex(0x2A110B, 60), 1.4f);
            }
        }

        // Lamplight pools behind each station.
        foreach (var x in (ReadOnlySpan<float>)[960, 2880])
        {
            Paper.DrawGlow(ds, new Vector2(x, 470), 980, Palette.Hex(0xFFB45C), .46f);
        }

        // Windows between the stations look out on the snowy night.
        foreach (var x in (ReadOnlySpan<float>)[-30, 1920, 3840])
        {
            RoomWindow(ds, x, 330);
        }

        // Shelves of toys.
        foreach (var (x, y) in (ReadOnlySpan<(float, float)>)[(1712, 596), (2128, 596), (3632, 596), (208, 596)])
        {
            Shelf(ds, x, y, 230, rng);
        }

        // Ceiling beam and posts.
        foreach (var x in (ReadOnlySpan<float>)[-330, 1564, 2276, 3484])
        {
            Beam(ds, new Rect(x - 25, 40, 50, floor - 30));
        }

        Beam(ds, new Rect(left - 20, 6, right - left + 40, 66));
        for (var x = left; x < right; x += 23)
        {
            // Snow would not settle indoors, but fir garland does.
            var y = 74 + 16 * MathF.Abs(MathF.Sin(x * .0082f));
            using var sprig = Paper.Polygon(new(x - 20, y - 16), new(x + 20, y - 18), new(x + 6 + rng.NextSingle() * 10, y + 20), new(x - 12 + rng.NextSingle() * 8, y + 13));
            Paper.Cut(ds, sprig, Palette.Mix(Palette.Green, Palette.DeepGreen, rng.NextSingle()), 4, .14f);
        }

        for (var x = left + 60; x < right; x += 640)
        {
            RoomLights.Add(new Strand(new Vector2(x, 84), new Vector2(x + 640, 84), 74, 13));
        }

        foreach (var strand in RoomLights)
        {
            Wire(ds, strand);
        }

        // Floorboards.
        using (var boards = CanvasGeometry.CreateRectangle(Paper.Device, left, floor, right - left, 500))
        using (var fill = Paper.Vertical(floor, 1200, Palette.Hex(0xA9683E), Palette.Hex(0x5A3020), Palette.Hex(0x32180F)))
        {
            Paper.Cut(ds, boards, fill, 14, .3f);
        }

        for (var y = floor + 24; y < 1340; y += 24 + (y - floor) * .22f)
        {
            ds.DrawLine(left, y, right, y, Palette.Hex(0x210D07, 110), 2.4f);
        }

        // Red runner rug.
        using (var rug = Paper.Polygon(new(left, 966), new(right, 966), new(right, 1052), new(left, 1052)))
        {
            Paper.Cut(ds, rug, Palette.DeepRed, 5, .2f);
        }

        for (var x = left; x < right; x += 60)
        {
            using var diamond = Paper.Polygon(new(x, 1009), new(x + 22, 988), new(x + 44, 1009), new(x + 22, 1030));
            ds.FillGeometry(diamond, Palette.Hex(0xF4B942, 170));
        }

        ds.DrawLine(left, 976, right, 976, Palette.Hex(0xF4B942, 170), 3);
        ds.DrawLine(left, 1042, right, 1042, Palette.Hex(0xF4B942, 170), 3);
    }

    private void Beam(CanvasDrawingSession ds, Rect area)
    {
        using var beam = CanvasGeometry.CreateRectangle(Paper.Device, area);
        using var fill = Paper.Vertical((float)area.Top, (float)area.Bottom, Palette.Hex(0x5E331F), Palette.Hex(0x3A1C12));
        Paper.Cut(ds, beam, fill, 12, .3f);
    }

    private void Wire(CanvasDrawingSession ds, Strand strand)
    {
        var points = new Vector2[17];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = strand.At(i / 16f);
        }

        using var wire = Paper.Smooth(points, false);
        ds.DrawGeometry(wire, new Vector2(2, 5), Palette.Hex(0x140806, 110), 4);
        ds.DrawGeometry(wire, Vector2.Zero, Palette.Hex(0x12382B), 4);
    }

    private void RoomWindow(CanvasDrawingSession ds, float x, float y)
    {
        var glass = new Rect(x - 130, y - 170, 260, 320);
        using (var outer = Scenery.PaneShape(Paper.Device, new Rect(x - 152, y - 192, 304, 364), true))
        {
            Paper.Cut(ds, outer, Palette.Hex(0xE9D6B4), 12, .4f);
        }

        using var pane = Scenery.PaneShape(Paper.Device, glass, true);
        using (var night = Paper.Vertical(y - 170, y + 150, Palette.Hex(0x0E1840), Palette.Hex(0x2F6E8C), Palette.Hex(0x5B6FB6)))
        {
            ds.FillGeometry(pane, night);
        }

        using (ds.CreateLayer(1, pane))
        {
            var rng = new Random((int)x);
            for (int i = 0; i < 3; i++)
            {
                Scenery.Pine(ds, x - 90 + i * 84, y + 158, 130 + rng.NextSingle() * 70, Palette.Hex(0x1F4F5C), Palette.Hex(0x12323F), 4, 1, rng);
            }

            using var drift = Paper.Smooth([new(x - 160, y + 170), new(x - 130, y + 108), new(x - 40, y + 128), new(x + 60, y + 116), new(x + 150, y + 96), new(x + 160, y + 170)]);
            Paper.Cut(ds, drift, Palette.Snow, 6);
        }

        ds.DrawLine(x, y - 170, x, y + 150, Palette.Hex(0xE9D6B4), 11);
        ds.DrawLine(x - 130, y - 10, x + 130, y - 10, Palette.Hex(0xE9D6B4), 11);
        using var sill = CanvasGeometry.CreateRoundedRectangle(Paper.Device, x - 172, y + 164, 344, 24, 6, 6);
        Paper.Cut(ds, sill, Palette.Hex(0xF4E4C4), 9, .4f);
    }

    private void Shelf(CanvasDrawingSession ds, float x, float y, float w, Random rng)
    {
        for (int i = 0; i < 4; i++)
        {
            var at = new Vector2(x - w / 2 + 34 + i * (w - 68) / 3, y);
            switch ((i + (int)x) % 4)
            {
                case 0:
                    var home = ds.Transform;
                    Cast.DrawGift(ds, Matrix3x2.CreateTranslation(at - new Vector2(0, 22)) * home, rng.Next(4));
                    ds.Transform = home;
                    break;
                case 1:
                    Ball(ds, at - new Vector2(0, 22), 22);
                    break;
                case 2:
                    Blocks(ds, at);
                    break;
                default:
                    Drum(ds, at);
                    break;
            }
        }

        using var plank = CanvasGeometry.CreateRectangle(Paper.Device, x - w / 2, y, w, 15);
        Paper.Cut(ds, plank, Palette.Hex(0x5E331F), 9, .35f);
        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            using var bracket = Paper.Polygon(new(x + side * w * .36f, y + 15), new(x + side * (w * .36f + 16), y + 15), new(x + side * w * .36f, y + 44));
            Paper.Cut(ds, bracket, Palette.Gold, 4);
        }
    }

    private void Ball(CanvasDrawingSession ds, Vector2 at, float r)
    {
        using var ball = CanvasGeometry.CreateCircle(Paper.Device, at, r);
        Paper.Cut(ds, ball, Palette.Hex(0x3C8FD1), 4, .4f);
        using (ds.CreateLayer(1, ball))
        {
            ds.FillRectangle(at.X - r, at.Y - 6, r * 2, 12, Palette.Cream);
            ds.FillCircle(at, 9, Palette.Red);
        }
    }

    private void Blocks(CanvasDrawingSession ds, Vector2 at)
    {
        foreach (var (dx, dy, color) in (ReadOnlySpan<(float, float, Color)>)[(-15, -15, Palette.Red), (15, -15, Palette.Gold), (0, -44, Palette.Green)])
        {
            using var block = CanvasGeometry.CreateRoundedRectangle(Paper.Device, at.X + dx - 14, at.Y + dy - 14, 28, 28, 4, 4);
            Paper.Cut(ds, block, color, 3, .4f);
            ds.DrawRoundedRectangle(at.X + dx - 9, at.Y + dy - 9, 18, 18, 2, 2, Palette.Hex(0xFFF4DC, 190), 2);
        }
    }

    private void Drum(CanvasDrawingSession ds, Vector2 at)
    {
        using (var body = CanvasGeometry.CreateRoundedRectangle(Paper.Device, at.X - 25, at.Y - 40, 50, 40, 5, 5))
        {
            Paper.Cut(ds, body, Palette.Red, 4);
        }

        for (int i = 0; i < 4; i++)
        {
            ds.DrawLine(at.X - 25 + i * 12.5f, at.Y - 36, at.X - 12.5f + i * 12.5f, at.Y - 4, Palette.Gold, 2);
        }

        ds.FillRectangle(at.X - 27, at.Y - 43, 54, 7, Palette.Cream);
        ds.FillRectangle(at.X - 27, at.Y - 6, 54, 6, Palette.Cream);
    }

    // ---- The village square -------------------------------------------------------------------

    private void PaintSquare(CanvasDrawingSession ds)
    {
        static float Ground(float x) => 914 + 18 * MathF.Sin(x * .0026f + 1) + 8 * MathF.Sin(x * .008f);
        using var ground = Paper.Ground(Ground, -700, 2620, 1340, 20);
        using var fill = Paper.Vertical(900, 1180, Palette.Hex(0xF2F6FF), Palette.Hex(0xA4B8EA), Palette.Hex(0x5268B0));
        Paper.Cut(ds, ground, fill, 18, .5f);
        var rng = new Random(8);
        for (int i = 0; i < 16; i++)
        {
            var x = -600 + i * 210f;
            var y = 980 + rng.NextSingle() * 190;
            var w = 100 + rng.NextSingle() * 150;
            using var drift = Paper.Smooth([new(x - w, y + 10), new(x - w * .4f, y - 10), new(x + w * .3f, y - 6), new(x + w, y + 10), new(x, y + 22)]);
            ds.FillGeometry(drift, Palette.Hex(0xFFFFFF, 62));
        }
    }

    private void PaintTree(CanvasDrawingSession ds)
    {
        Scenery.Pine(ds, 0, 40, 900, Palette.Hex(0x2B7A5C), Palette.Hex(0x0F3F38), 8, .85f, new Random(2));

        // Garlands swag across each tier; bulbs hang along them.
        for (int row = 0; row < 7; row++)
        {
            var y = -112f - row * 102;
            var half = 232f - row * 29;
            var strand = new Strand(new Vector2(-half, y - 16), new Vector2(half, y + 12), 34, 11 - row);
            var points = new Vector2[13];
            for (int i = 0; i < points.Length; i++)
            {
                points[i] = strand.At(i / 12f);
            }

            using var line = Paper.Smooth(points, false);
            ds.DrawGeometry(line, new Vector2(2, 5), Palette.Hex(0x04151A, 120), 6);
            ds.DrawGeometry(line, Vector2.Zero, Palette.Hex(0xD79A33), 5);
            for (int i = 0; i < strand.Bulbs; i++)
            {
                TreeBulbs.Add(strand.At((i + .5f) / strand.Bulbs) + new Vector2(0, 8));
            }
        }
    }

    // ---- Sky dressing -------------------------------------------------------------------------

    private void PaintCloud(CanvasDrawingSession ds, int seed)
    {
        var rng = new Random(seed);
        using var path = new CanvasPathBuilder(Paper.Device);
        CanvasGeometry? cloud = null;
        for (int i = 0; i < 9; i++)
        {
            var u = i / 8f;
            var r = 34 + 58 * MathF.Sin(u * MathF.PI) * (.75f + rng.NextSingle() * .5f);
            var puff = CanvasGeometry.CreateEllipse(Paper.Device, -250 + 500 * u, 30 - r * .55f, r * 1.25f, r);
            cloud = cloud is null ? puff : cloud.CombineWith(puff, Matrix3x2.Identity, CanvasGeometryCombine.Union);
        }

        using var below = CanvasGeometry.CreateRectangle(Paper.Device, -330, 44, 660, 200);
        using var shape = cloud!.CombineWith(below, Matrix3x2.Identity, CanvasGeometryCombine.Exclude);
        using var fill = Paper.Vertical(-90, 50, Palette.Hex(0xC9D6FA), Palette.Hex(0x7185C6));
        Paper.Cut(ds, shape, fill, 12, .5f);
    }

    private void PaintBanner(CanvasDrawingSession ds, string text)
    {
        using (var cloth = Paper.Polygon(new(8, 18), new(886, 18), new(886, 148), new(8, 148), new(58, 83)))
        using (var fill = Paper.Vertical(18, 148, Palette.Hex(0xFFF8E6), Palette.Hex(0xF0DDB4)))
        {
            Paper.Cut(ds, cloth, fill, 7, .5f);
            using (ds.CreateLayer(1, cloth))
            {
                ds.FillRectangle(0, 18, 900, 13, Palette.Red);
                ds.FillRectangle(0, 135, 900, 13, Palette.Red);
                ds.FillRectangle(0, 33, 900, 3, Palette.Gold);
                ds.FillRectangle(0, 130, 900, 3, Palette.Gold);
            }
        }

        const string command = "dotnet new winui";
        var code = text.IndexOf(command, StringComparison.Ordinal);
        using var title = new CanvasTextFormat { FontFamily = "Georgia", FontSize = code < 0 ? 66 : 50, FontWeight = new Windows.UI.Text.FontWeight(700), HorizontalAlignment = CanvasHorizontalAlignment.Center, VerticalAlignment = CanvasVerticalAlignment.Center, WordWrapping = CanvasWordWrapping.NoWrap };
        using var layout = new CanvasTextLayout(ds, text, title, 824, 94);
        if (code >= 0)
        {
            layout.SetFontFamily(code, command.Length, "Cascadia Code");
            layout.SetColor(code, command.Length, Palette.Green);
        }

        ds.DrawTextLayout(layout, 62, 34, Palette.DeepRed);
    }
}