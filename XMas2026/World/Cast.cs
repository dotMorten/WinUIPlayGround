using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.UI;

namespace WinUIXMas.World;

/// <summary>
/// The cast. Every body part is baked once as a paper sheet and then posed with transforms, so
/// characters keep their shadows and texture without costing anything per frame.
/// Each character is drawn around its own origin, facing right.
/// </summary>
public sealed class Cast
{
    private const float Detail = 2;

    private readonly PaperKit _paper;
    private readonly Sheet _deerBody, _deerHead, _deerHeadRed, _deerThigh, _deerShin;
    private readonly Sheet _sleigh, _santa, _santaArm, _parachute;
    private readonly Sheet[] _gifts;
    private readonly ElfParts[] _elves;
    private readonly SkaterParts[] _skaters;

    public Cast(PaperKit paper)
    {
        _paper = paper;
        _deerBody = Bake(-90, -60, 180, 110, DeerBody);
        _deerHead = Bake(-30, -110, 120, 140, ds => DeerHead(ds, false));
        _deerHeadRed = Bake(-30, -110, 120, 140, ds => DeerHead(ds, true));
        _deerThigh = Bake(-20, -14, 40, 56, ds => Limb(ds, 9, 5, 30, Palette.Hex(0x8A5A3A)));
        _deerShin = Bake(-20, -10, 40, 56, DeerShin);
        _sleigh = Bake(-190, -140, 400, 260, PaintSleigh);
        _santa = Bake(-90, -190, 190, 220, PaintSanta);
        _santaArm = Bake(-24, -90, 60, 110, SantaArm);
        _parachute = Bake(-70, -120, 140, 120, PaintParachute);
        _gifts =
        [
            Gift(Palette.Red, Palette.Gold, 46, 40),
            Gift(Palette.Green, Palette.Cream, 40, 46),
            Gift(Palette.Hex(0x3C6FD1), Palette.Hex(0xFFE08A), 50, 34),
            Gift(Palette.Hex(0x8E4EC6), Palette.Hex(0xFFC1DC), 38, 38),
        ];
        _elves =
        [
            new(this, Palette.Hex(0x2C8A5C), Palette.Red, Palette.Hex(0xF6C9A4), Palette.Hex(0xB5532A)),
            new(this, Palette.Hex(0xC8324A), Palette.Hex(0x2C8A5C), Palette.Hex(0xA86B45), Palette.Hex(0x2C1A16)),
            new(this, Palette.Hex(0x2F72B8), Palette.Gold, Palette.Hex(0xF2D0B4), Palette.Hex(0xE8C25A)),
        ];
        _skaters =
        [
            new(this, Palette.Red, Palette.Cream, Palette.Hex(0xF6C9A4)),
            new(this, Palette.Hex(0x2F9E6E), Palette.Gold, Palette.Hex(0x8D5A3B)),
            new(this, Palette.Hex(0xE7A13A), Palette.Red, Palette.Hex(0xF2D0B4)),
            new(this, Palette.Hex(0x6C58C9), Palette.Hex(0x9BE0FF), Palette.Hex(0xC98B62)),
        ];
    }

    public int GiftCount => _gifts.Length;

    // ---- Santa and his team -------------------------------------------------------------------

    /// <summary>Draws the full flying team. <paramref name="at"/> is the center of the sleigh.</summary>
    public void Team(CanvasDrawingSession ds, Matrix3x2 world, Vector2 at, float scale, double t, float climb, int pairs, float wave)
    {
        const float spacing = 178;
        var time = (float)t;
        var place = Matrix3x2.CreateRotation(climb) * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(at) * world;
        Vector2 Seat(int i) => new(300 + i * spacing, -34 + 11 * MathF.Sin(time * 5.2f - i * .9f) - i * 5);

        var sway = 6 * MathF.Sin(time * 2.6f);
        ds.Transform = place;
        for (int i = pairs - 1; i >= 0; i--)
        {
            var from = i == 0 ? new Vector2(128, 6 + sway) : Seat(i - 1) + new Vector2(44, -8);
            var to = Seat(i) + new Vector2(18, -8);
            using var path = new CanvasPathBuilder(_paper.Device);
            path.BeginFigure(from);
            path.AddQuadraticBezier((from + to) / 2 + new Vector2(0, 26), to);
            path.EndFigure(CanvasFigureLoop.Open);
            using var rein = CanvasGeometry.CreatePath(path);
            ds.DrawGeometry(rein, Vector2.Zero, Palette.Hex(0xB98A2E), 3.4f);
        }

        for (int i = pairs - 1; i >= 0; i--)
        {
            // The far animal of each pair is slightly behind, darker through distance.
            Reindeer(ds, Matrix3x2.CreateScale(.94f) * Matrix3x2.CreateTranslation(Seat(i) + new Vector2(26, -20)) * place, time, i * .7f + 1.4f, false, .82f);
            Reindeer(ds, Matrix3x2.CreateTranslation(Seat(i)) * place, time, i * .7f, i == pairs - 1, 1);
        }

        var ride = Matrix3x2.CreateRotation(.025f * MathF.Sin(time * 2.6f + .6f)) * Matrix3x2.CreateTranslation(0, sway) * place;
        ds.Transform = Matrix3x2.CreateTranslation(18, -24) * ride;
        _santa.Draw(ds);
        ds.Transform = Matrix3x2.CreateRotation(.25f + wave * (.55f + .4f * MathF.Sin(time * 9))) * Matrix3x2.CreateTranslation(44, -84) * ride;
        _santaArm.Draw(ds);
        ds.Transform = ride;
        _sleigh.Draw(ds);

        var nose = Vector2.Transform(Seat(pairs - 1) + new Vector2(115, -69), place);
        ds.Transform = Matrix3x2.Identity;
        var unit = scale * world.M11;
        _paper.DrawGlow(ds, nose, 40 * unit, Palette.Hex(0xFF3B3B), .6f + .25f * MathF.Sin(time * 7));
    }

    private void Reindeer(CanvasDrawingSession ds, Matrix3x2 place, float t, float phase, bool leader, float opacity)
    {
        var gait = t * 7.5f + phase;
        void Leg(float x, float y, float offset)
        {
            var swing = MathF.Sin(gait + offset) * .72f;
            var knee = .25f + .85f * MathF.Max(0, MathF.Cos(gait + offset));
            var hip = Matrix3x2.CreateRotation(swing) * Matrix3x2.CreateTranslation(x, y) * place;
            ds.Transform = Matrix3x2.CreateRotation(x < 0 ? knee : -knee * .3f + .35f) * Matrix3x2.CreateTranslation(0, 28) * hip;
            _deerShin.Draw(ds, opacity);
            ds.Transform = hip;
            _deerThigh.Draw(ds, opacity);
        }

        Leg(-40, 6, .5f);
        Leg(40, 6, 2.6f);
        ds.Transform = place;
        _deerBody.Draw(ds, opacity);
        Leg(-48, 8, 0);
        Leg(32, 10, 2.1f);
        ds.Transform = Matrix3x2.CreateRotation(.07f * MathF.Sin(gait + 1)) * Matrix3x2.CreateTranslation(48, -14) * place;
        (leader ? _deerHeadRed : _deerHead).Draw(ds, opacity);
    }

    /// <summary>A gift swinging under a striped parachute.</summary>
    public void ParachuteGift(CanvasDrawingSession ds, Matrix3x2 world, Vector2 at, float scale, float swing, int kind, float open)
    {
        var place = Matrix3x2.CreateRotation(swing) * Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(at) * world;
        if (open > 0)
        {
            ds.Transform = Matrix3x2.CreateScale(open, .4f + .6f * open) * Matrix3x2.CreateTranslation(0, -58) * place;
            _parachute.Draw(ds, open);
            ds.Transform = place;
            foreach (var x in (ReadOnlySpan<float>)[-54, -20, 20, 54])
            {
                ds.DrawLine(x * open, -62, 0, -20, Palette.Hex(0xF3E6C8, (byte)(220 * open)), 1.8f);
            }
        }

        ds.Transform = place;
        _gifts[kind % _gifts.Length].Draw(ds);
    }

    public void DrawGift(CanvasDrawingSession ds, Matrix3x2 place, int kind, float opacity = 1)
    {
        ds.Transform = place;
        _gifts[kind % _gifts.Length].Draw(ds, opacity);
    }

    // ---- Elves and skaters --------------------------------------------------------------------

    /// <summary>
    /// An elf standing on <paramref name="feet"/>. Arm angles are radians: 0 hangs down and
    /// positive raises the arm towards the way the elf is facing.
    /// </summary>
    public void Elf(CanvasDrawingSession ds, Matrix3x2 world, Vector2 feet, float scale, int kind, double t, float near, float far, float bounce, bool flip)
    {
        var elf = _elves[kind % _elves.Length];
        var time = (float)t + kind * 1.7f;
        var squash = 1 - .06f * bounce;
        var place = Matrix3x2.CreateScale((flip ? -1 : 1) * scale * (1 + .03f * bounce), scale * squash) * Matrix3x2.CreateTranslation(feet) * world;

        ds.Transform = place;
        elf.Legs.Draw(ds);
        var lean = .025f * MathF.Sin(time * 1.6f);
        var torso = Matrix3x2.CreateRotation(lean, new Vector2(0, -70)) * Matrix3x2.CreateTranslation(0, 7 * bounce) * place;

        ds.Transform = Matrix3x2.CreateRotation(-far) * Matrix3x2.CreateTranslation(24, -122) * torso;
        elf.Arm.Draw(ds);
        ds.Transform = torso;
        elf.Body.Draw(ds);

        var nod = Matrix3x2.CreateRotation(.06f * MathF.Sin(time * 2.1f) + .05f * bounce) * Matrix3x2.CreateTranslation(0, -132) * torso;
        ds.Transform = nod;
        elf.Head.Draw(ds);
        if (time * .29f % 1 > .035f)
        {
            ds.FillEllipse(2, -30, 3.6f, 5, Palette.Hex(0x2A1A18));
            ds.FillEllipse(22, -30, 3.6f, 5, Palette.Hex(0x2A1A18));
            ds.FillCircle(3.4f, -32, 1.3f, Colors.White);
            ds.FillCircle(23.4f, -32, 1.3f, Colors.White);
        }
        else
        {
            ds.DrawLine(-2, -29, 6, -29, Palette.Hex(0x2A1A18), 2.2f);
            ds.DrawLine(18, -29, 26, -29, Palette.Hex(0x2A1A18), 2.2f);
        }

        ds.Transform = Matrix3x2.CreateRotation(-near) * Matrix3x2.CreateTranslation(-20, -120) * torso;
        elf.Arm.Draw(ds);
    }

    public void Skater(CanvasDrawingSession ds, Matrix3x2 world, Vector2 feet, float scale, int kind, double t, float direction, float spin)
    {
        var skater = _skaters[kind % _skaters.Length];
        var stride = MathF.Sin((float)t * 3.4f + kind);
        var turn = MathF.Abs(spin) > .01f ? MathF.Cos(spin) : direction;
        var place = Matrix3x2.CreateRotation(.12f * stride) * Matrix3x2.CreateScale(turn * scale, scale) * Matrix3x2.CreateTranslation(feet) * world;

        ds.Transform = Matrix3x2.CreateRotation(.55f * MathF.Max(0, stride) + .08f) * Matrix3x2.CreateTranslation(-3, -34) * place;
        skater.Leg.Draw(ds);
        ds.Transform = Matrix3x2.CreateRotation(-.35f * MathF.Max(0, -stride)) * Matrix3x2.CreateTranslation(3, -34) * place;
        skater.Leg.Draw(ds);
        ds.Transform = place;
        skater.Body.Draw(ds);
        ds.Transform = Matrix3x2.CreateRotation(.25f + .18f * MathF.Sin((float)t * 6 + kind)) * Matrix3x2.CreateTranslation(-6, -68) * place;
        skater.Scarf.Draw(ds);
    }

    // ---- Artwork ------------------------------------------------------------------------------

    private Sheet Bake(float x, float y, float w, float h, Action<CanvasDrawingSession> draw) =>
        _paper.Bake(new Rect(x, y, w, h), Detail, draw);

    private void Shape(CanvasDrawingSession ds, Color top, Color bottom, float lift, params ReadOnlySpan<Vector2> points)
    {
        using var shape = _paper.Smooth(points);
        var bounds = shape.ComputeBounds();
        using var fill = _paper.Vertical((float)bounds.Top, (float)bounds.Bottom, top, bottom);
        _paper.Cut(ds, shape, fill, lift);
    }

    private void Oval(CanvasDrawingSession ds, float x, float y, float rx, float ry, Color color, float lift = 3)
    {
        using var oval = CanvasGeometry.CreateEllipse(_paper.Device, x, y, rx, ry);
        _paper.Cut(ds, oval, color, lift);
    }

    private void Limb(CanvasDrawingSession ds, float topRadius, float bottomRadius, float length, Color color)
    {
        Shape(ds, color, Palette.Mix(color, Palette.Night, .22f), 2,
            new(-topRadius, -2), new(0, -topRadius), new(topRadius, -2), new(bottomRadius, length), new(0, length + bottomRadius), new(-bottomRadius, length));
    }

    private void DeerBody(CanvasDrawingSession ds)
    {
        var coat = Palette.Hex(0xA9704A);
        Shape(ds, Palette.Hex(0xF3E4D0), Palette.Hex(0xD9C3A8), 2, new(-60, -14), new(-72, -30), new(-62, -34), new(-50, -18));
        Shape(ds, Palette.Mix(coat, Colors.White, .10f), Palette.Mix(coat, Palette.DeepWood, .4f), 4,
            new(-62, -8), new(-46, -27), new(-6, -23), new(38, -30), new(62, -16), new(56, 12), new(24, 20), new(-20, 15), new(-54, 18));

        // Saddle blanket with a gold hem.
        Shape(ds, Palette.Red, Palette.DeepRed, 3, new(-26, -27), new(10, -27), new(14, 10), new(-8, 15), new(-30, 10));
        ds.DrawLine(-29, 8, 13, 9, Palette.Gold, 4);
        Oval(ds, -8, -8, 6, 6, Palette.Gold, 1);

        // Harness with bells.
        ds.DrawLine(44, -30, 40, 20, Palette.DeepRed, 6);
        foreach (var y in (ReadOnlySpan<float>)[-22, -8, 6])
        {
            Oval(ds, 42, y, 4.2f, 4.2f, Palette.Gold, 1.5f);
        }
    }

    private void DeerHead(CanvasDrawingSession ds, bool red)
    {
        var coat = Palette.Hex(0xA9704A);
        using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round, LineJoin = CanvasLineJoin.Round };
        void Antler(float x, Color color)
        {
            using var path = new CanvasPathBuilder(_paper.Device);
            path.BeginFigure(x, -64);
            path.AddQuadraticBezier(new(x - 14, -82), new(x - 6, -102));
            path.EndFigure(CanvasFigureLoop.Open);
            path.BeginFigure(x - 8, -78);
            path.AddQuadraticBezier(new(x - 22, -84), new(x - 24, -97));
            path.EndFigure(CanvasFigureLoop.Open);
            path.BeginFigure(x - 9, -88);
            path.AddQuadraticBezier(new(x + 4, -90), new(x + 9, -101));
            path.EndFigure(CanvasFigureLoop.Open);
            using var line = CanvasGeometry.CreatePath(path);
            using var antler = line.Stroke(5.5f, round);
            _paper.Cut(ds, antler, color, 2);
        }

        Antler(34, Palette.Hex(0xB98F5E));
        Shape(ds, coat, Palette.Mix(coat, Palette.DeepWood, .25f), 4, new(-14, 10), new(-8, -22), new(12, -54), new(34, -58), new(36, -38), new(20, -14), new(12, 14));
        Shape(ds, Palette.Hex(0xF3E4D0), Palette.Hex(0xDCC6AB), 1, new(12, 12), new(20, -10), new(30, -30), new(24, -4));
        Shape(ds, Palette.Mix(coat, Colors.White, .08f), coat, 3, new(14, -58), new(28, -72), new(46, -68), new(66, -58), new(68, -47), new(52, -42), new(26, -42));
        Shape(ds, Palette.Hex(0xEAD3B8), Palette.Hex(0xD9BC9C), 1, new(52, -56), new(66, -58), new(69, -48), new(56, -43));
        Shape(ds, coat, Palette.Mix(coat, Palette.DeepWood, .3f), 2, new(18, -64), new(4, -78), new(-2, -70), new(12, -58));
        Antler(26, Palette.Hex(0xD9B07A));
        ds.FillEllipse(42, -60, 3.4f, 4.4f, Palette.Hex(0x23130F));
        ds.FillCircle(43.2f, -61.6f, 1.2f, Colors.White);
        Oval(ds, 67, -55, red ? 7.5f : 5, red ? 7 : 4.4f, red ? Palette.Hex(0xFF3B3B) : Palette.Hex(0x33201A), 1.5f);

        // Collar.
        ds.DrawLine(-6, -20, 22, -10, Palette.Red, 6);
        Oval(ds, 12, -8, 5, 5, Palette.Gold, 2);
    }

    private void DeerShin(CanvasDrawingSession ds)
    {
        Limb(ds, 5.4f, 3.6f, 28, Palette.Hex(0x7A4C30));
        Shape(ds, Palette.Hex(0x3A231B), Palette.Hex(0x21130F), 1, new(-5, 28), new(5, 28), new(7, 39), new(-6, 39));
    }

    private void PaintSleigh(CanvasDrawingSession ds)
    {
        using var round = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round, LineJoin = CanvasLineJoin.Round };

        // Sack of presents behind the seat.
        DrawGiftArt(ds, new Vector2(-104, -78), Palette.Green, Palette.Cream, 46, 44);
        DrawGiftArt(ds, new Vector2(-52, -88), Palette.Hex(0x3C6FD1), Palette.Hex(0xFFE08A), 42, 52);
        DrawGiftArt(ds, new Vector2(-78, -108), Palette.Red, Palette.Gold, 38, 34);
        Shape(ds, Palette.Hex(0xA5673B), Palette.Hex(0x6B3D22), 6, new(-134, 0), new(-142, -50), new(-112, -78), new(-64, -80), new(-34, -58), new(-30, 0));
        ds.DrawLine(-124, -62, -46, -66, Palette.Gold, 6, round);

        // Runner.
        using (var path = new CanvasPathBuilder(_paper.Device))
        {
            path.BeginFigure(-150, 72);
            path.AddLine(108, 72);
            path.AddCubicBezier(new(168, 72), new(178, 20), new(146, 14));
            path.AddCubicBezier(new(124, 12), new(124, 40), new(144, 38));
            path.EndFigure(CanvasFigureLoop.Open);
            using var line = CanvasGeometry.CreatePath(path);
            using var runner = line.Stroke(9, round);
            using var gold = _paper.Vertical(10, 78, Palette.Hex(0xFFD978), Palette.Hex(0xC98A23));
            _paper.Cut(ds, runner, gold, 5, .5f);
        }

        foreach (var x in (ReadOnlySpan<float>)[-92, -10, 66])
        {
            ds.DrawLine(x, 34, x - 8, 70, Palette.Hex(0xD79A33), 7, round);
        }

        // Body: a high curled back sweeping down to a curled prow.
        using (var path = new CanvasPathBuilder(_paper.Device))
        {
            path.BeginFigure(-148, -62);
            path.AddCubicBezier(new(-128, -30), new(-86, -12), new(-30, -14));
            path.AddCubicBezier(new(24, -16), new(44, -20), new(72, -44));
            path.AddCubicBezier(new(98, -66), new(140, -58), new(138, -26));
            path.AddCubicBezier(new(136, -6), new(112, -6), new(114, -24));
            path.AddCubicBezier(new(108, 22), new(74, 46), new(20, 46));
            path.AddLine(-84, 46);
            path.AddCubicBezier(new(-142, 44), new(-172, -6), new(-148, -62));
            path.EndFigure(CanvasFigureLoop.Closed);
            using var body = CanvasGeometry.CreatePath(path);
            using var fill = _paper.Vertical(-60, 48, Palette.Hex(0xE8324A), Palette.Hex(0x84162A));
            _paper.Cut(ds, body, fill, 9, .3f);
            using (ds.CreateLayer(1, body))
            {
                ds.DrawGeometry(body, Vector2.Zero, Palette.Gold, 11);
            }
        }

        // Painted holly and a trail of gold stars.
        foreach (var (x, y) in (ReadOnlySpan<(float, float)>)[(-108, 8), (-66, 20), (-20, 22), (26, 18), (64, 2)])
        {
            var points = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                var (s, c) = MathF.SinCos(i * MathF.PI / 5);
                points[i] = new Vector2(x + s * (i % 2 == 0 ? 9 : 4), y - c * (i % 2 == 0 ? 9 : 4));
            }

            using var star = _paper.Polygon(points);
            _paper.Cut(ds, star, Palette.Hex(0xFFD978), 2);
        }
    }

    private void PaintSanta(CanvasDrawingSession ds)
    {
        // Coat.
        Shape(ds, Palette.Hex(0xE23A4E), Palette.Hex(0x9A1C30), 6, new(-48, 20), new(-54, -24), new(-38, -66), new(0, -82), new(36, -66), new(50, -22), new(46, 20));
        using (var trim = CanvasGeometry.CreateRoundedRectangle(_paper.Device, -9, -74, 18, 90, 8, 8))
        {
            _paper.Cut(ds, trim, Palette.Snow, 2);
        }

        using (var belt = CanvasGeometry.CreateRectangle(_paper.Device, -54, -24, 106, 14))
        {
            _paper.Cut(ds, belt, Palette.Hex(0x2A1A18), 2);
        }

        using (var buckle = CanvasGeometry.CreateRoundedRectangle(_paper.Device, -12, -28, 26, 22, 4, 4))
        {
            _paper.Cut(ds, buckle, Palette.Gold, 2);
            ds.FillRectangle(-6, -22, 14, 10, Palette.Hex(0x2A1A18));
        }

        // Head, beard, moustache and hat.
        Oval(ds, 2, -106, 29, 28, Palette.Skin, 4);
        Shape(ds, Colors.White, Palette.Hex(0xD9E2F6), 5,
            new(-30, -108), new(-34, -82), new(-20, -58), new(4, -46), new(28, -58), new(38, -84), new(32, -108), new(18, -96), new(2, -94), new(-14, -96));
        Oval(ds, 12, -106, 7, 6, Palette.Hex(0xE98B7A), 1.5f);
        Shape(ds, Colors.White, Palette.Hex(0xE6ECFA), 2, new(12, -100), new(-4, -104), new(-18, -94), new(-4, -90), new(12, -95), new(26, -90), new(36, -96), new(24, -104));
        ds.FillEllipse(-4, -114, 3, 4, Palette.Hex(0x23130F));
        ds.FillEllipse(18, -114, 3, 4, Palette.Hex(0x23130F));
        ds.DrawLine(-10, -123, 2, -125, Colors.White, 4);
        ds.DrawLine(13, -125, 25, -123, Colors.White, 4);
        ds.FillCircle(-13, -105, 5, Palette.Hex(0xF08A7A, 130));
        ds.FillCircle(27, -105, 5, Palette.Hex(0xF08A7A, 130));

        Shape(ds, Palette.Hex(0xEE4055), Palette.Hex(0xA81F35), 5, new(-28, -126), new(-22, -158), new(-2, -176), new(-34, -180), new(-62, -160), new(-66, -142), new(-48, -150), new(-36, -146), new(-30, -132));
        Shape(ds, Palette.Hex(0xEE4055), Palette.Hex(0xB9243B), 0, new(-28, -126), new(-24, -156), new(0, -174), new(26, -150), new(32, -126));
        using (var band = CanvasGeometry.CreateRoundedRectangle(_paper.Device, -34, -136, 72, 17, 8, 8))
        {
            _paper.Cut(ds, band, Palette.Snow, 4, .5f);
        }

        Oval(ds, -66, -138, 11, 11, Palette.Snow, 4);
    }

    private void SantaArm(CanvasDrawingSession ds)
    {
        Shape(ds, Palette.Hex(0xEE4055), Palette.Hex(0xB3233A), 5, new(-14, 4), new(0, 13), new(14, 4), new(12, -46), new(-10, -46));
        using (var cuff = CanvasGeometry.CreateRoundedRectangle(_paper.Device, -14, -56, 30, 14, 7, 7))
        {
            _paper.Cut(ds, cuff, Palette.Snow, 3);
        }

        Shape(ds, Palette.Hex(0x2C8A5C), Palette.Hex(0x1C5E3F), 3, new(-9, -54), new(-12, -74), new(0, -84), new(12, -74), new(20, -70), new(18, -62), new(10, -54));
    }

    private void PaintParachute(CanvasDrawingSession ds)
    {
        using var path = new CanvasPathBuilder(_paper.Device);
        path.BeginFigure(-58, -4);
        path.AddCubicBezier(new(-58, -70), new(-26, -104), new(0, -104));
        path.AddCubicBezier(new(26, -104), new(58, -70), new(58, -4));
        for (int i = 0; i < 4; i++)
        {
            path.AddQuadraticBezier(new(58 - 29 * i - 14.5f, -18), new(58 - 29 * (i + 1), -4));
        }

        path.EndFigure(CanvasFigureLoop.Closed);
        using var canopy = CanvasGeometry.CreatePath(path);
        _paper.Cut(ds, canopy, Palette.Snow, 5, .5f);
        using (ds.CreateLayer(1, canopy))
        {
            for (int i = 0; i < 4; i += 2)
            {
                using var gore = _paper.Polygon(new(0, -110), new(-58 + 29 * i, 4), new(-58 + 29 * (i + 1), 4));
                ds.FillGeometry(gore, Palette.Red);
            }

            using var shade = _paper.Vertical(-104, 0, Palette.Hex(0xFFFFFF, 40), Palette.Hex(0x0E1738, 70));
            ds.FillGeometry(canopy, shade);
        }
    }

    private Sheet Gift(Color paper, Color ribbon, float w, float h) =>
        Bake(-40, -50, 80, 90, ds => DrawGiftArt(ds, Vector2.Zero, paper, ribbon, w, h));

    private void DrawGiftArt(CanvasDrawingSession ds, Vector2 at, Color paper, Color ribbon, float w, float h)
    {
        var (l, t) = (at.X - w / 2, at.Y - h / 2);
        using (var box = CanvasGeometry.CreateRoundedRectangle(_paper.Device, l, t, w, h, 3, 3))
        using (var fill = _paper.Vertical(t, t + h, Palette.Mix(paper, Colors.White, .12f), Palette.Mix(paper, Palette.Night, .25f)))
        {
            _paper.Cut(ds, box, fill, 4);
        }

        ds.FillRectangle(at.X - 4, t, 8, h, ribbon);
        ds.FillRectangle(l, at.Y - 3, w, 7, ribbon);
        Shape(ds, ribbon, Palette.Mix(ribbon, Palette.DeepWood, .2f), 2, new(at.X, t), new(at.X - 16, t - 13), new(at.X - 19, t - 3));
        Shape(ds, ribbon, Palette.Mix(ribbon, Palette.DeepWood, .2f), 2, new(at.X, t), new(at.X + 16, t - 13), new(at.X + 19, t - 3));
        Oval(ds, at.X, t - 2, 4.5f, 4.5f, ribbon, 1.5f);
    }

    /// <summary>Alternating bands clipped to a shape, for stockings and scarves.</summary>
    private void Stripes(CanvasDrawingSession ds, CanvasGeometry shape, Color a, Color b, float width)
    {
        _paper.Cut(ds, shape, a, 3);
        var bounds = shape.ComputeBounds();
        using (ds.CreateLayer(1, shape))
        {
            for (var y = (float)bounds.Top; y < bounds.Bottom; y += width * 2)
            {
                ds.FillRectangle((float)bounds.Left - 4, y, (float)bounds.Width + 8, width, b);
            }
        }
    }

    private sealed class ElfParts
    {
        public ElfParts(Cast cast, Color tunic, Color accent, Color skin, Color hair)
        {
            var paper = cast._paper;
            Legs = cast.Bake(-60, -80, 130, 90, ds =>
            {
                foreach (var x in (ReadOnlySpan<float>)[14, -14])
                {
                    using var leg = CanvasGeometry.CreateRectangle(paper.Device, x - 8, -66, 16, 58);
                    cast.Stripes(ds, leg, Palette.Cream, accent, 7);
                    cast.Shape(ds, Palette.Mix(tunic, Colors.White, .1f), Palette.Mix(tunic, Palette.Night, .3f), 3,
                        new(x - 13, 0), new(x - 13, -15), new(x + 4, -17), new(x + 22, -10), new(x + 33, -21), new(x + 31, -4), new(x + 18, 1));
                    cast.Oval(ds, x + 33, -20, 4.5f, 4.5f, Palette.Gold, 1.5f);
                }
            });
            Body = cast.Bake(-60, -150, 120, 110, ds =>
            {
                cast.Shape(ds, Palette.Mix(tunic, Colors.White, .12f), Palette.Mix(tunic, Palette.Night, .28f), 6,
                    new(-22, -134), new(20, -134), new(32, -100), new(40, -56), new(26, -62), new(13, -52), new(0, -62), new(-13, -52), new(-26, -62), new(-40, -56), new(-32, -100));
                using (var belt = CanvasGeometry.CreateRectangle(paper.Device, -35, -90, 70, 11))
                {
                    paper.Cut(ds, belt, Palette.Hex(0x2A1A18), 2);
                }

                using (var buckle = CanvasGeometry.CreateRoundedRectangle(paper.Device, -8, -93, 18, 17, 3, 3))
                {
                    paper.Cut(ds, buckle, Palette.Gold, 2);
                }

                // A leaf collar.
                for (int i = -2; i <= 2; i++)
                {
                    cast.Shape(ds, accent, Palette.Mix(accent, Palette.Night, .2f), 2, new(i * 11 - 8, -138), new(i * 11 + 8, -138), new(i * 13, -114));
                }
            });
            Arm = cast.Bake(-24, -16, 48, 86, ds =>
            {
                cast.Limb(ds, 10, 8, 42, tunic);
                using var cuff = CanvasGeometry.CreateRoundedRectangle(paper.Device, -10, 38, 20, 10, 5, 5);
                paper.Cut(ds, cuff, accent, 2);
                cast.Oval(ds, 0, 55, 8.5f, 9, skin, 2);
            });
            Head = cast.Bake(-90, -130, 160, 150, ds =>
            {
                cast.Shape(ds, skin, Palette.Mix(skin, Palette.Amber, .2f), 3, new(-26, -30), new(-58, -44), new(-46, -22), new(-26, -16));
                cast.Shape(ds, skin, Palette.Mix(skin, Palette.Amber, .2f), 3, new(34, -32), new(58, -46), new(50, -24), new(34, -18));
                cast.Shape(ds, hair, Palette.Mix(hair, Palette.Night, .2f), 3, new(-34, -14), new(-38, -46), new(0, -64), new(40, -46), new(38, -16), new(28, -40), new(-22, -40));
                cast.Oval(ds, 4, -26, 33, 31, skin, 4);
                ds.FillCircle(-14, -17, 7, Palette.Hex(0xF0705F, 90));
                ds.FillCircle(32, -17, 6, Palette.Hex(0xF0705F, 90));
                cast.Oval(ds, 14, -21, 5, 4.4f, Palette.Mix(skin, Palette.Hex(0xE8604F), .4f), 1);
                using (var path = new CanvasPathBuilder(paper.Device))
                {
                    path.BeginFigure(0, -12);
                    path.AddQuadraticBezier(new(12, 0), new(24, -12));
                    path.EndFigure(CanvasFigureLoop.Open);
                    using var smile = CanvasGeometry.CreatePath(path);
                    ds.DrawGeometry(smile, Vector2.Zero, Palette.Hex(0x7A2E2A), 2.6f, new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round });
                }

                cast.Shape(ds, Palette.Mix(tunic, Colors.White, .1f), Palette.Mix(tunic, Palette.Night, .25f), 5,
                    new(-34, -46), new(-26, -84), new(-40, -112), new(-68, -110), new(-52, -122), new(-20, -118), new(20, -92), new(42, -46));
                using (var band = _Band(paper))
                {
                    paper.Cut(ds, band, accent, 4);
                }

                cast.Oval(ds, -68, -108, 8, 8, Palette.Gold, 3);
            });

            static CanvasGeometry _Band(PaperKit paper) => paper.Polygon(
                new(-38, -40), new(-30, -56), new(-20, -44), new(-8, -58), new(4, -45), new(16, -58), new(26, -44), new(38, -56), new(46, -40), new(4, -36));
        }

        public Sheet Legs { get; }

        public Sheet Body { get; }

        public Sheet Arm { get; }

        public Sheet Head { get; }
    }

    private sealed class SkaterParts
    {
        public SkaterParts(Cast cast, Color coat, Color scarf, Color skin)
        {
            var paper = cast._paper;
            Leg = cast.Bake(-14, -6, 34, 48, ds =>
            {
                cast.Limb(ds, 6, 4.5f, 24, Palette.Hex(0x2D3A6B));
                cast.Shape(ds, Palette.Cream, Palette.Hex(0xD9C8A8), 1.5f, new(-6, 24), new(5, 24), new(11, 32), new(-6, 32));
                ds.DrawLine(-8, 35, 14, 35, Palette.Hex(0xDDE8FF), 2.4f);
            });
            Body = cast.Bake(-34, -112, 68, 90, ds =>
            {
                cast.Shape(ds, Palette.Mix(coat, Colors.White, .12f), Palette.Mix(coat, Palette.Night, .3f), 4,
                    new(-12, -70), new(12, -70), new(17, -44), new(22, -26), new(0, -23), new(-22, -26), new(-17, -44));
                cast.Limb(ds, 0.1f, 0.1f, 1, coat);
                using (var arm = paper.Smooth([new(6, -66), new(26, -56), new(30, -50), new(24, -48), new(6, -54)]))
                {
                    paper.Cut(ds, arm, Palette.Mix(coat, Palette.Night, .12f), 2);
                }

                cast.Oval(ds, 29, -50, 5, 5, scarf, 1.5f);
                cast.Oval(ds, 2, -82, 13, 13, skin, 3);
                ds.FillCircle(5, -83, 1.7f, Palette.Hex(0x23130F));
                ds.FillCircle(11, -83, 1.7f, Palette.Hex(0x23130F));
                ds.FillCircle(1, -78, 2.6f, Palette.Hex(0xF0705F, 110));
                cast.Shape(ds, coat, Palette.Mix(coat, Palette.Night, .2f), 2, new(-13, -86), new(-9, -100), new(4, -104), new(15, -96), new(17, -86));
                using (var band = CanvasGeometry.CreateRoundedRectangle(paper.Device, -14, -91, 32, 7, 3.5f, 3.5f))
                {
                    paper.Cut(ds, band, scarf, 1.5f);
                }

                cast.Oval(ds, 2, -106, 5, 5, scarf, 2);
                using (var wrap = CanvasGeometry.CreateRoundedRectangle(paper.Device, -12, -72, 26, 8, 4, 4))
                {
                    paper.Cut(ds, wrap, scarf, 1.5f);
                }
            });
            Scarf = cast.Bake(-40, -8, 46, 24, ds =>
                cast.Shape(ds, scarf, Palette.Mix(scarf, Palette.Night, .2f), 2, new(0, -3), new(-16, -6), new(-32, 0), new(-34, 8), new(-16, 3), new(0, 5)));
        }

        public Sheet Leg { get; }

        public Sheet Body { get; }

        public Sheet Scarf { get; }
    }
}
