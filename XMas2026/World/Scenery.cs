using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.UI;

namespace WinUIXMas.World;

/// <summary>A pane that can be lit from behind.</summary>
public readonly record struct Pane(Rect Area, int Seed, bool Arched = false)
{
    public Vector2 Center => new((float)(Area.X + Area.Width / 2), (float)(Area.Y + Area.Height / 2));
}

/// <summary>Paints the scenery sheets and remembers where the living parts (windows, chimneys) are.</summary>
public sealed class Scenery
{
    private readonly PaperKit _paper;

    public Scenery(PaperKit paper, float scale)
    {
        _paper = paper;
        FarPeaks = paper.Bake(new Rect(-500, 180, 3000, 760), scale, ds => Mountains(ds, 11, 420, 600, Palette.Hex(0x5468AE), Palette.Hex(0x34437F), 190));
        NearPeaks = paper.Bake(new Rect(-500, 300, 3100, 760), scale, ds => Mountains(ds, 29, 540, 700, Palette.Hex(0x3A4C8C), Palette.Hex(0x202E63), 150));
        Hills = paper.Bake(new Rect(-500, 480, 3300, 640), scale, HillsWithForest);
        Village = paper.Bake(new Rect(-500, 330, 3700, 900), scale, PaintVillage);
        Lake = paper.Bake(new Rect(-500, 760, 4000, 420), scale, PaintLake);
        Front = paper.Bake(new Rect(-500, 260, 5200, 960), Math.Min(scale, 1.2f), PaintFront);
    }

    public Sheet FarPeaks { get; }

    public Sheet NearPeaks { get; }

    public Sheet Hills { get; }

    public Sheet Village { get; }

    public Sheet Lake { get; }

    public Sheet Front { get; }

    public List<Pane> Windows { get; } = [];

    public List<Vector2> Chimneys { get; } = [];

    /// <summary>Where the camera flies in at the end of the night scene.</summary>
    public Pane WorkshopWindow { get; private set; }

    public static float VillageGround(float x) => 742 + 26 * MathF.Sin(x * .0031f + 1.1f) + 12 * MathF.Sin(x * .0083f);

    // ---- Distant land -------------------------------------------------------------------------

    private void Mountains(CanvasDrawingSession ds, int seed, float ridge, float foot, Color lit, Color shade, float amplitude)
    {
        var rng = new Random(seed);
        var x = -620f;
        var peaks = new List<(Vector2 Top, float Half)>();
        while (x < 2800)
        {
            var half = 170 + rng.NextSingle() * 190;
            peaks.Add((new Vector2(x, ridge - amplitude * (rng.NextSingle() - .35f)), half));
            x += half * (.95f + rng.NextSingle() * .5f);
        }

        // Smaller peaks sit behind the tall ones.
        foreach (var (top, half) in peaks.OrderByDescending(p => p.Top.Y))
        {
            var bottom = foot + 420;
            var spread = half * (bottom - top.Y) / (foot - top.Y);
            var left = Jagged(rng, top, new Vector2(top.X - spread, bottom), 9, 13);
            var right = Jagged(rng, top, new Vector2(top.X + spread, bottom), 9, 13);
            var spine = Jagged(rng, top, new Vector2(top.X + spread * .16f, bottom), 9, 20);

            using var whole = _paper.Polygon([.. left.AsEnumerable().Reverse(), .. right.Skip(1)]);
            using var fill = _paper.Vertical(top.Y, foot + 160, lit, Palette.Mix(lit, shade, .55f));
            _paper.Cut(ds, whole, fill, 16, .18f);

            using (ds.CreateLayer(1, whole))
            {
                using var dark = _paper.Polygon([.. spine, .. right.AsEnumerable().Reverse()]);
                ds.FillGeometry(dark, shade.Fade(.62f));

                // The snow cap ends in long uneven teeth that follow the slope.
                var depth = (foot - top.Y) * .46f;
                var cap = new List<Vector2> { new(top.X - spread, top.Y - 40), new(top.X + spread, top.Y - 40) };
                var teeth = 11;
                for (int i = 0; i <= teeth; i++)
                {
                    var u = 1 - i / (float)teeth * 2;
                    var reach = i % 2 == 0 ? .52f + rng.NextSingle() * .24f : .84f + rng.NextSingle() * .4f;
                    var y = top.Y + depth * reach;
                    cap.Add(new Vector2(top.X + u * half * 1.05f * reach * .62f, y));
                }

                using var snow = _paper.Polygon([.. cap]);
                using var snowFill = _paper.Vertical(top.Y, top.Y + depth, Palette.Snow, Palette.SnowShade);
                ds.FillGeometry(snow, snowFill);
                using var snowDark = snow.CombineWith(dark, Matrix3x2.Identity, CanvasGeometryCombine.Intersect);
                ds.FillGeometry(snowDark, Palette.SnowDeep.Fade(.72f));
            }
        }

        // Valley mist, so each range separates from the next.
        using var mist = _paper.Vertical(foot - 90, foot + 130, Palette.Haze.Fade(0), Palette.Hex(0x7E8FCB, 150));
        ds.FillRectangle(-700, foot - 90, 3800, 700, mist);
    }

    private static Vector2[] Jagged(Random rng, Vector2 from, Vector2 to, int steps, float rough)
    {
        var points = new Vector2[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            var p = Vector2.Lerp(from, to, i / (float)steps);
            points[i] = i is 0 || i == steps ? p : p + new Vector2((rng.NextSingle() - .5f) * rough * 2, (rng.NextSingle() - .5f) * rough);
        }

        return points;
    }

    private void HillsWithForest(CanvasDrawingSession ds)
    {
        var rng = new Random(5);
        static float Back(float x) => 640 + 38 * MathF.Sin(x * .0026f) + 16 * MathF.Sin(x * .007f + 2);
        static float Near(float x) => 700 + 34 * MathF.Sin(x * .0033f + 2.4f) + 12 * MathF.Sin(x * .009f);

        Ridge(Back, Palette.Hex(0x8FA5DD), Palette.Hex(0x5167AE), 46, 62, Palette.Hex(0x2A3E78), Palette.Hex(0x1D2D5F));
        Ridge(Near, Palette.Hex(0xA9BDEC), Palette.Hex(0x5D74BA), 58, 92, Palette.Hex(0x1E3463), Palette.Hex(0x14254C));

        void Ridge(Func<float, float> ground, Color top, Color bottom, float minTree, float maxTree, Color treeLight, Color treeDark)
        {
            // Trees stand in clumps rather than an even row.
            for (var x = -480f; x < 2800; x += 17 + rng.NextSingle() * 24)
            {
                if (MathF.Sin(x * .0061f + minTree) + .5f * MathF.Sin(x * .017f) > -.25f)
                {
                    Pine(ds, x, ground(x) + 8, minTree + rng.NextSingle() * (maxTree - minTree), treeLight, treeDark, 3, .7f, rng);
                }
            }

            using var land = _paper.Ground(ground, -500, 2800, 1120, 24);
            using var fill = _paper.Vertical(610, 860, top, bottom);
            _paper.Cut(ds, land, fill, 14, .3f);
        }
    }

    // ---- The village --------------------------------------------------------------------------

    private void PaintVillage(CanvasDrawingSession ds)
    {
        var rng = new Random(21);
        for (var x = -460f; x < 3200; x += 60 + rng.NextSingle() * 90)
        {
            Pine(ds, x, VillageGround(x) + 6, 110 + rng.NextSingle() * 90, Palette.Hex(0x1C4A57), Palette.Hex(0x10303F), 4, .9f, rng);
        }

        House(ds, -260, 170, 120, 100, Palette.Hex(0x9A4A3A), 1, rng);
        House(ds, 95, 190, 130, 112, Palette.Hex(0xB5483C), 2, rng);
        House(ds, 330, 150, 168, 104, Palette.Hex(0xC98B4B), 3, rng);
        House(ds, 560, 200, 122, 118, Palette.Hex(0x3F7A74), 4, rng);
        Church(ds, 806);
        House(ds, 1050, 170, 150, 108, Palette.Hex(0xA8433F), 5, rng);
        House(ds, 1275, 190, 126, 116, Palette.Hex(0xD0A15A), 6, rng);
        House(ds, 1490, 150, 160, 102, Palette.Hex(0x4A6FA0), 7, rng);
        ElfWorkshop(ds, 1785);
        House(ds, 2110, 180, 136, 110, Palette.Hex(0xB5483C), 8, rng);
        House(ds, 2340, 160, 160, 104, Palette.Hex(0x3F7A74), 9, rng);
        House(ds, 2590, 190, 126, 116, Palette.Hex(0xC98B4B), 10, rng);

        using var land = _paper.Ground(x => VillageGround(x) - 2, -500, 3200, 1230, 20);
        using var fill = _paper.Vertical(720, 960, Palette.Snow, Palette.Hex(0x8CA3DC), Palette.Hex(0x5B72B8));
        _paper.Cut(ds, land, fill, 12, .5f);

        // Drifts and warm light spilling from the doors.
        for (var x = -420f; x < 3150; x += 150 + rng.NextSingle() * 120)
        {
            var y = VillageGround(x) + 34 + rng.NextSingle() * 46;
            var w = 90 + rng.NextSingle() * 130;
            using var drift = _paper.Smooth([new(x - w, y + 10), new(x - w * .4f, y - 9), new(x + w * .3f, y - 5), new(x + w, y + 10), new(x, y + 20)]);
            ds.FillGeometry(drift, Palette.Hex(0xFFFFFF, 70));
        }

        foreach (var pine in (ReadOnlySpan<float>)[212, 446, 690, 925, 1160, 1385, 2225, 2470])
        {
            Pine(ds, pine, VillageGround(pine) + 26, 84 + rng.NextSingle() * 44, Palette.Hex(0x2A6B5E), Palette.Hex(0x174740), 4, 1, rng);
        }
    }

    private void House(CanvasDrawingSession ds, float x, float w, float h, float roof, Color wall, int seed, Random rng)
    {
        var ground = VillageGround(x) + 10;
        var top = ground - h;
        var l = x - w / 2;

        var chimneyX = x + w * (seed % 2 == 0 ? .24f : -.26f);
        var chimneyTop = top - roof * .92f;
        using (var chimney = CanvasGeometry.CreateRectangle(_paper.Device, chimneyX - 11, chimneyTop, 22, roof * .8f))
        {
            _paper.Cut(ds, chimney, Palette.Mix(wall, Palette.DeepWood, .55f), 5);
        }

        SnowLump(ds, chimneyX, chimneyTop, 30, 11);
        Chimneys.Add(new Vector2(chimneyX, chimneyTop - 8));

        using (var body = CanvasGeometry.CreateRectangle(_paper.Device, l, top, w, h + 16))
        using (var fill = _paper.Vertical(top, ground, Palette.Mix(wall, Colors.White, .10f), Palette.Mix(wall, Palette.Night, .42f)))
        {
            _paper.Cut(ds, body, fill, 9);
        }

        // Clapboard lines keep the walls from looking flat.
        for (var y = top + 14; y < ground; y += 13)
        {
            ds.DrawLine(l, y, l + w, y, Palette.Hex(0x05081C, 34), 1.5f);
        }

        Gable(ds, x, top, w, roof, wall, seed);

        var columns = w > 175 ? 3 : 2;
        var paneW = 24f;
        for (int c = 0; c < columns; c++)
        {
            var cx = h > 140 ? l + w * (c + .5f) / columns : l + w * (c + 1) / (columns + 1f);
            if (h > 140)
            {
                Window(ds, cx - paneW / 2, top + 24, paneW, 32, seed * 10 + c);
            }

            if (c != seed % columns || h > 140)
            {
                Window(ds, cx - paneW / 2, ground - 74, paneW, 34, seed * 10 + c + 4);
            }
        }

        var doorX = l + w * (seed % columns + 1) / (columns + 1f);
        Door(ds, h > 140 ? x : doorX, ground, h > 140 ? 24 : 27, 50, Palette.Mix(Palette.Green, wall, .2f));
    }

    private void Gable(CanvasDrawingSession ds, float x, float top, float w, float roof, Color wall, int seed)
    {
        var over = 18f;
        using (var gable = _paper.Polygon(new(x - w / 2, top + 2), new(x, top - roof + 12), new(x + w / 2, top + 2)))
        {
            _paper.Cut(ds, gable, Palette.Mix(wall, Palette.Night, .12f), 0, 0);
        }

        Window(ds, x - 10, top - roof * .52f, 20, 24, seed * 10 + 9, true);

        // A thick quilt of snow with icicles along the eaves.
        var thick = 22f;
        var peak = new Vector2(x, top - roof);
        var points = new List<Vector2> { new(x - w / 2 - over, top + 5), peak - new Vector2(0, thick * .9f), new(x + w / 2 + over, top + 5) };
        for (int side = 1; side >= -1; side -= 2)
        {
            var from = side > 0 ? new Vector2(x + w / 2 + over - 5, top + 13) : peak + new Vector2(0, 13);
            var to = side > 0 ? peak + new Vector2(0, 13) : new Vector2(x - w / 2 - over + 5, top + 13);
            for (int i = 0; i <= 8; i++)
            {
                var p = Vector2.Lerp(from, to, i / 8f);
                points.Add(p + new Vector2(0, i % 2 == 1 ? 7 : -2));
            }
        }

        using var quilt = _paper.Polygon([.. points]);
        using var soft = quilt.Stroke(9, new CanvasStrokeStyle { LineJoin = CanvasLineJoin.Round });
        using var snow = quilt.CombineWith(soft, Matrix3x2.Identity, CanvasGeometryCombine.Union);
        using var fill = _paper.Vertical(top - roof - 20, top + 20, Colors.White, Palette.SnowShade);
        _paper.Cut(ds, snow, fill, 8, .5f);
    }

    private void Church(CanvasDrawingSession ds, float x)
    {
        var ground = VillageGround(x) + 10;
        var stone = Palette.Hex(0xB9A58F);
        using (var hall = CanvasGeometry.CreateRectangle(_paper.Device, x - 20, ground - 132, 160, 148))
        using (var fill = _paper.Vertical(ground - 132, ground, stone, Palette.Mix(stone, Palette.Night, .5f)))
        {
            _paper.Cut(ds, hall, fill, 9);
        }

        using (var roof = _paper.Polygon(new(x - 34, ground - 128), new(x + 14, ground - 208), new(x + 112, ground - 208), new(x + 156, ground - 128)))
        using (var fill = _paper.Vertical(ground - 210, ground - 128, Colors.White, Palette.SnowShade))
        {
            _paper.Cut(ds, roof, fill, 8, .5f);
        }

        using (var tower = CanvasGeometry.CreateRectangle(_paper.Device, x - 62, ground - 216, 72, 232))
        using (var fill = _paper.Vertical(ground - 216, ground, Palette.Mix(stone, Colors.White, .15f), Palette.Mix(stone, Palette.Night, .42f)))
        {
            _paper.Cut(ds, tower, fill, 10);
        }

        using (var spire = _paper.Polygon(new(x - 74, ground - 212), new(x - 26, ground - 366), new(x + 22, ground - 212)))
        using (var fill = _paper.Vertical(ground - 366, ground - 212, Colors.White, Palette.SnowShade))
        {
            _paper.Cut(ds, spire, fill, 9, .5f);
        }

        ds.DrawLine(x - 26, ground - 366, x - 26, ground - 396, Palette.Gold, 4);
        Star(ds, new Vector2(x - 26, ground - 402), 13, Palette.Gold);

        Window(ds, x - 37, ground - 186, 22, 40, 60, true);
        for (int i = 0; i < 3; i++)
        {
            Window(ds, x + 26 + i * 36, ground - 96, 20, 48, 61 + i, true);
        }

        Door(ds, x - 26, ground, 32, 60, Palette.DeepWood);
    }

    private void ElfWorkshop(CanvasDrawingSession ds, float x)
    {
        var ground = VillageGround(x) + 10;
        var wall = Palette.Hex(0xC23A3F);
        const float w = 330, h = 190;
        var top = ground - h;

        foreach (var offset in (ReadOnlySpan<float>)[-122, 118])
        {
            using var chimney = CanvasGeometry.CreateRectangle(_paper.Device, x + offset - 15, top - 128, 30, 130);
            _paper.Cut(ds, chimney, Palette.Hex(0x7B2B33), 6);
            SnowLump(ds, x + offset, top - 128, 42, 14);
            Chimneys.Add(new Vector2(x + offset, top - 138));
        }

        using (var body = CanvasGeometry.CreateRectangle(_paper.Device, x - w / 2, top, w, h + 16))
        using (var fill = _paper.Vertical(top, ground, Palette.Mix(wall, Colors.White, .08f), Palette.Mix(wall, Palette.Night, .4f)))
        {
            _paper.Cut(ds, body, fill, 12);
        }

        for (var y = top + 15; y < ground; y += 15)
        {
            ds.DrawLine(x - w / 2, y, x + w / 2, y, Palette.Hex(0x05081C, 36), 1.5f);
        }

        Gable(ds, x, top, w, 150, wall, 11);

        // The great arched window the camera flies through.
        WorkshopWindow = new Pane(new Rect(x - 62, ground - 146, 124, 116), 100, true);
        Window(ds, x - 62, ground - 146, 124, 116, 100, true, 7);
        Window(ds, x - 140, ground - 118, 40, 52, 101, true);
        Window(ds, x + 100, ground - 118, 40, 52, 102, true);

        foreach (var side in (ReadOnlySpan<int>)[-1, 1])
        {
            CandyCane(ds, new Vector2(x + side * 186, ground + 6), 108, side);
        }
    }

    private void CandyCane(CanvasDrawingSession ds, Vector2 foot, float height, int facing)
    {
        using var path = new CanvasPathBuilder(_paper.Device);
        path.BeginFigure(foot);
        path.AddLine(foot.X, foot.Y - height * .72f);
        path.AddArc(new Vector2(foot.X + facing * height * .36f, foot.Y - height * .72f), height * .18f, height * .18f, 0,
            facing > 0 ? CanvasSweepDirection.Clockwise : CanvasSweepDirection.CounterClockwise, CanvasArcSize.Small);
        path.EndFigure(CanvasFigureLoop.Open);
        using var line = CanvasGeometry.CreatePath(path);
        using var outline = line.Stroke(13, new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round });
        _paper.Cut(ds, outline, Colors.White, 7);
        ds.DrawGeometry(line, Vector2.Zero, Palette.Red, 13, new CanvasStrokeStyle { CustomDashStyle = [.75f, .85f] });
    }

    private void Window(CanvasDrawingSession ds, float x, float y, float w, float h, int seed, bool arched = false, float frame = 4)
    {
        var area = new Rect(x, y, w, h);
        using (var outer = PaneShape(_paper.Device, new Rect(x - frame, y - frame, w + frame * 2, h + frame * 2), arched))
        {
            _paper.Cut(ds, outer, Palette.Cream, 4, .4f);
        }

        using (var glass = PaneShape(_paper.Device, area, arched))
        {
            ds.FillGeometry(glass, Palette.Hex(0x1A2450));
        }

        SnowLump(ds, x + w / 2, y + h + frame, w + frame * 3, 6 + frame);
        if (seed != 100)
        {
            Windows.Add(new Pane(area, seed, arched));
        }
    }

    public static CanvasGeometry PaneShape(ICanvasResourceCreator device, Rect area, bool arched)
    {
        if (!arched)
        {
            return CanvasGeometry.CreateRectangle(device, area);
        }

        var (l, t, r, b) = ((float)area.Left, (float)area.Top, (float)area.Right, (float)area.Bottom);
        var radius = (r - l) / 2;
        var rise = Math.Min(radius, (b - t) * .5f);
        using var path = new CanvasPathBuilder(device);
        path.BeginFigure(l, b);
        path.AddLine(l, t + rise);
        path.AddArc(new Vector2(r, t + rise), radius, rise, 0, CanvasSweepDirection.Clockwise, CanvasArcSize.Small);
        path.AddLine(r, b);
        path.EndFigure(CanvasFigureLoop.Closed);
        return CanvasGeometry.CreatePath(path);
    }

    private void Door(CanvasDrawingSession ds, float x, float ground, float w, float h, Color color)
    {
        using var door = PaneShape(_paper.Device, new Rect(x - w / 2, ground - h, w, h + 4), true);
        _paper.Cut(ds, door, color, 4);
        ds.DrawCircle(x, ground - h * .62f, w * .2f, Palette.Hex(0x2FA56B), 5);
        ds.FillCircle(x, ground - h * .62f + w * .22f, 3.4f, Palette.Red);
        ds.FillCircle(x + w * .3f, ground - h * .36f, 2.2f, Palette.Gold);
    }

    private void SnowLump(CanvasDrawingSession ds, float x, float y, float w, float h)
    {
        using var lump = _paper.Smooth([new(x - w / 2, y + h * .25f), new(x - w * .3f, y - h * .7f), new(x + w * .08f, y - h), new(x + w * .38f, y - h * .5f), new(x + w / 2, y + h * .3f), new(x, y + h * .42f)]);
        _paper.Cut(ds, lump, Palette.Snow, 3, .4f);
    }

    public void Star(CanvasDrawingSession ds, Vector2 at, float radius, Color color)
    {
        var points = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            var (s, c) = MathF.SinCos(i * MathF.PI / 5);
            points[i] = at + new Vector2(s, -c) * (i % 2 == 0 ? radius : radius * .45f);
        }

        using var star = _paper.Polygon(points);
        _paper.Cut(ds, star, color, 4, .5f);
    }

    // ---- Lake and foreground ------------------------------------------------------------------

    private void PaintLake(CanvasDrawingSession ds)
    {
        static float Shore(float x) => 836 + 14 * MathF.Sin(x * .0042f) + 7 * MathF.Sin(x * .011f + 1);
        using (var bank = _paper.Ground(Shore, -500, 3500, 1180, 20))
        using (var fill = _paper.Vertical(820, 1080, Palette.Hex(0xDCE7FF), Palette.Hex(0x7C93D2), Palette.Hex(0x4A60A6)))
        {
            _paper.Cut(ds, bank, fill, 14, .45f);
        }

        using var ice = _paper.Smooth(
        [
            new(560, 930), new(760, 888), new(1120, 872), new(1560, 876), new(1980, 880), new(2300, 906),
            new(2380, 946), new(2180, 988), new(1720, 1008), new(1240, 1004), new(820, 990), new(600, 964),
        ]);
        using (var rim = ice.Stroke(20))
        {
            ds.FillGeometry(rim, Palette.Hex(0xF4F8FF, 190));
        }

        using var frozen = _paper.Vertical(872, 1008, Palette.Hex(0x355C9E), Palette.Hex(0x7FB4DC), Palette.Hex(0xB9DDF2));
        ds.FillGeometry(ice, frozen);
        using (ds.CreateLayer(1, ice))
        {
            // Skate marks.
            var rng = new Random(9);
            for (int i = 0; i < 26; i++)
            {
                var c = new Vector2(700 + rng.NextSingle() * 1550, 895 + rng.NextSingle() * 95);
                ds.DrawEllipse(c, 60 + rng.NextSingle() * 170, 8 + rng.NextSingle() * 16, Palette.Hex(0xFFFFFF, 60), 1.6f);
            }
        }
    }

    private void PaintFront(CanvasDrawingSession ds)
    {
        var rng = new Random(77);
        static float Bank(float x) => 1008 + 26 * MathF.Sin(x * .0029f + .5f) + 10 * MathF.Sin(x * .009f);

        // Tall pines frame the shot in clusters, leaving gaps to look through.
        foreach (var (x, height) in (ReadOnlySpan<(float, float)>)
                 [(-330, 560), (-120, 690), (60, 520), (190, 380), (1700, 300), (1830, 440), (1960, 330), (3080, 420), (3230, 640), (3420, 540), (4180, 600), (4380, 700)])
        {
            Pine(ds, x, Bank(x) + 24, height, Palette.Hex(0x16404A), Palette.Hex(0x0A2230), 6, 1, rng);
        }

        using var bank = _paper.Ground(Bank, -500, 4700, 1220, 20);
        using var fill = _paper.Vertical(990, 1130, Palette.Hex(0xB9CAF2), Palette.Hex(0x4C62A8), Palette.Hex(0x24346F));
        _paper.Cut(ds, bank, fill, 22, .5f);
    }

    /// <summary>A pine made of overlapping scalloped tiers, each dusted with snow.</summary>
    public void Pine(CanvasDrawingSession ds, float x, float ground, float height, Color light, Color dark, int tiers, float snow, Random rng)
    {
        var lift = height * .028f;
        using (var trunk = CanvasGeometry.CreateRectangle(_paper.Device, x - height * .028f, ground - height * .14f, height * .056f, height * .15f))
        {
            _paper.Cut(ds, trunk, Palette.DeepWood, 0, 0);
        }

        for (int i = 0; i < tiers; i++)
        {
            var u = i / (float)tiers;
            var bottom = ground - height * (.10f + u * .74f);
            var rise = height * (.40f - .13f * u);
            var half = height * (.27f - .185f * u);
            var teeth = Math.Max(3, 7 - i);
            var points = new List<Vector2> { new(x, bottom - rise) };
            var crest = new List<Vector2> { new(x, bottom - rise) };
            points.Add(new Vector2(x + half, bottom));
            for (int t = 1; t < teeth * 2; t++)
            {
                var px = x + half - half * t / teeth;
                points.Add(new Vector2(px, bottom + (t % 2 == 0 ? half * .05f : -half * .17f) + (rng.NextSingle() - .5f) * half * .06f));
            }

            points.Add(new Vector2(x - half, bottom));

            using var tier = _paper.Polygon([.. points]);
            using var fill = _paper.Vertical(bottom - rise, bottom, light, dark);
            _paper.Cut(ds, tier, fill, lift, .10f);

            // Snow settles on the upper part of each tier with a scalloped hem.
            crest.Add(new Vector2(x + half * .80f, bottom - rise * .16f));
            var scallops = teeth * 2;
            for (int t = 1; t < scallops; t++)
            {
                var v = t / (float)scallops;
                var arch = MathF.Sin(v * MathF.PI);
                crest.Add(new Vector2(x + half * .80f - half * 1.6f * v, bottom - rise * (.16f + .30f * arch) + (t % 2 == 0 ? rise * .10f : -rise * .02f)));
            }

            crest.Add(new Vector2(x - half * .80f, bottom - rise * .16f));
            using var dust = _paper.Polygon([.. crest]);
            using var white = _paper.Vertical(bottom - rise, bottom, Palette.Mix(light, Palette.Snow, snow), Palette.Mix(light, Palette.SnowShade, snow));
            ds.FillGeometry(dust, white);
        }
    }
}
