using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.UI;
using WinUIXMas.Audio;
using WinUIXMas.Film;

namespace WinUIXMas.World;

/// <summary>A mandala of cut-paper rosettes. A new one blooms from the center on every beat.</summary>
public sealed class Mandala
{
    private const float Reach = 500;

    private readonly PaperKit _paper;
    private readonly Sheet[] _rosettes;

    public Mandala(PaperKit paper)
    {
        _paper = paper;
        (Color, Color)[] colors =
        [
            (Palette.Red, Palette.DeepRed), (Palette.Cream, Palette.Hex(0xE9D3A2)), (Palette.Green, Palette.DeepGreen), (Palette.Hex(0xFFD36B), Palette.Hex(0xC98A23)),
            (Palette.Hex(0x3557B5), Palette.Dusk), (Palette.Snow, Palette.SnowShade), (Palette.Hex(0xB3233A), Palette.Hex(0x5E1020)), (Palette.Hex(0x37A06E), Palette.Green),
        ];
        _rosettes = [.. colors.Select((c, i) => paper.Bake(new Rect(-540, -540, 1080, 1080), 1.25f, ds => Paint(ds, i, c.Item1, c.Item2)))];
    }

    public void Draw(CanvasDrawingSession ds, in FilmFrame frame, double bar, double start, double end)
    {
        if (bar < start || bar >= end)
        {
            return;
        }

        // The last beat opens a star-shaped hole onto whatever comes next.
        var open = Ease.In(Ease.Span(bar, end - .5, end));
        ds.Transform = frame.ToWindow;
        if (open > 0)
        {
            using var all = CanvasGeometry.CreateRectangle(_paper.Device, frame.Visible);
            using var star = Outline(12, 2600 * open + 1, .62f, (float)bar * .6f);
            using var rest = all.CombineWith(star, Matrix3x2.CreateTranslation(960, 540), CanvasGeometryCombine.Exclude);
            using (ds.CreateLayer(1, rest))
            {
                Layers(ds, frame, bar, start);
            }
        }
        else
        {
            Layers(ds, frame, bar, start);
        }
    }

    private void Layers(CanvasDrawingSession ds, in FilmFrame frame, double bar, double start)
    {
        // Growth is stepped: a burst on the beat, then a slow drift until the next one.
        var beats = (bar - start) * 4;
        var whole = Math.Floor(beats);
        var phase = beats - whole;
        var clock = whole + .72f * Ease.OutBack(Ease.Clamp01(phase / .45), 1.3f) + .28 * phase;
        var newest = (int)whole;
        for (int i = Math.Max(0, newest - 11); i <= newest; i++)
        {
            var age = clock - i;
            var scale = (float)(.13 * Math.Pow(1.50, age) * Math.Min(1, age * 1.4 + .02));
            var spin = (float)(age * (i % 2 == 0 ? .16 : -.13) + i * .4);
            ds.Transform = Matrix3x2.CreateRotation(spin) * Matrix3x2.CreateScale(Math.Max(scale, .001f)) * Matrix3x2.CreateTranslation(960, 540) * frame.ToWindow;
            _rosettes[i % _rosettes.Length].Draw(ds);
        }
    }

    private CanvasGeometry Outline(int points, float radius, float inner, float turn)
    {
        var p = new Vector2[points * 2];
        for (int i = 0; i < p.Length; i++)
        {
            var (s, c) = MathF.SinCos(turn + i * MathF.PI / points);
            p[i] = new Vector2(s, -c) * radius * (i % 2 == 0 ? 1 : inner);
        }

        return _paper.Polygon(p);
    }

    private void Paint(CanvasDrawingSession ds, int kind, Color light, Color dark)
    {
        var fold = kind % 4 == 1 ? 16 : 12;
        var shape = (kind % 4) switch
        {
            0 => Outline(fold, Reach, .74f, 0),
            1 => Scallops(fold),
            2 => Outline(fold, Reach, .52f, 0),
            _ => Scallops(fold),
        };

        // Snip folded-paper holes out of every sector.
        for (int i = 0; i < fold; i++)
        {
            var turn = Matrix3x2.CreateRotation(i * MathF.Tau / fold + (kind % 2 == 0 ? 0 : MathF.PI / fold));
            using var tear = _paper.Smooth([new(0, -Reach * .80f), new(Reach * .055f, -Reach * .66f), new(0, -Reach * .52f), new(-Reach * .055f, -Reach * .66f)]);
            shape = Snip(shape, tear, turn);
            using var diamond = _paper.Polygon(new(0, -Reach * .50f), new(Reach * .05f, -Reach * .42f), new(0, -Reach * .34f), new(-Reach * .05f, -Reach * .42f));
            shape = Snip(shape, diamond, turn * Matrix3x2.CreateRotation(MathF.PI / fold));
            using var dot = CanvasGeometry.CreateCircle(_paper.Device, 0, -Reach * .27f, Reach * .026f);
            shape = Snip(shape, dot, turn);
        }

        using (var fill = _paper.Vertical(-Reach, Reach, light, dark))
        {
            _paper.Cut(ds, shape, fill, 20, .5f);
        }

        // Gilded detail between the cuts.
        using var gold = new CanvasStrokeStyle { StartCap = CanvasCapStyle.Round, EndCap = CanvasCapStyle.Round };
        var trim = kind % 4 == 3 ? Palette.DeepRed : Palette.Hex(0xFFE08A);
        for (int i = 0; i < fold; i++)
        {
            var home = ds.Transform;
            ds.Transform = Matrix3x2.CreateRotation((i + .5f) * MathF.Tau / fold + (kind % 2 == 0 ? 0 : MathF.PI / fold)) * home;
            ds.DrawLine(0, -Reach * .56f, 0, -Reach * .68f, trim, 7, gold);
            ds.DrawLine(0, -Reach * .60f, -Reach * .035f, -Reach * .65f, trim, 6, gold);
            ds.DrawLine(0, -Reach * .60f, Reach * .035f, -Reach * .65f, trim, 6, gold);
            ds.FillCircle(0, -Reach * .73f, 8, trim);
            ds.Transform = home;
        }

        shape.Dispose();
    }

    private static CanvasGeometry Snip(CanvasGeometry shape, CanvasGeometry hole, Matrix3x2 at)
    {
        var cut = shape.CombineWith(hole, at, CanvasGeometryCombine.Exclude);
        shape.Dispose();
        return cut;
    }

    private CanvasGeometry Scallops(int count)
    {
        var points = new Vector2[count * 4];
        for (int i = 0; i < points.Length; i++)
        {
            var (s, c) = MathF.SinCos(i * MathF.Tau / points.Length);
            points[i] = new Vector2(s, -c) * Reach * (i % 4) switch { 0 => 1, 2 => .80f, _ => .95f };
        }

        return _paper.Smooth(points);
    }
}

/// <summary>Thousands of lights in 3D that gather into a tree, a star, a bauble and a snowflake.</summary>
public sealed class LightSculpture
{
    private const int Count = 3400;

    // Bars at which each shape is fully formed, relative to the start.
    private static readonly double[] Cues = [.0, 1, 2.5, 3.75, 5, 6];

    private readonly PaperKit _paper;
    private readonly Score _score;
    private readonly (Vector3 At, Vector3 Color)[][] _shapes;
    private readonly float[] _seed;

    public LightSculpture(PaperKit paper, Score score)
    {
        _paper = paper;
        _score = score;
        var rng = new Random(2026);
        _seed = [.. Enumerable.Range(0, Count).Select(_ => rng.NextSingle())];
        _shapes = [Shape(rng, Swarm), Shape(rng, Tree), Shape(rng, Star), Shape(rng, Bauble), Shape(rng, Snowflake), Shape(rng, Burst)];
    }

    public void Draw(CanvasDrawingSession ds, in FilmFrame frame, double t, double into, float opacity)
    {
        ds.Transform = frame.ToWindow;
        using (var back = _paper.Vertical(frame.Top, frame.Bottom, Palette.Hex(0x05081C), Palette.Hex(0x101B4A), Palette.Hex(0x070B22)))
        {
            ds.FillRectangle(frame.Visible, back);
        }

        var kick = _score.Pulse(Voice.Kick, t, .2);
        _paper.DrawGlow(ds, new Vector2(960, 520), 900, Palette.Hex(0x3557B5), (.34f + .14f * kick) * opacity);

        var cue = 0;
        while (cue < Cues.Length - 2 && into >= Cues[cue + 1])
        {
            cue++;
        }

        // Hold each shape, then flow into the next during the final part of its slot.
        var travel = cue == 0 ? Ease.Span(into, 0, Cues[1]) : Ease.Span(into, Cues[cue + 1] - .62, Cues[cue + 1]);
        var (from, to) = (_shapes[cue], _shapes[cue + 1]);
        var yaw = (float)t * .85f + 1.2f * Ease.Smooth(travel);
        var (sin, cos) = MathF.SinCos(yaw);
        var (tiltSin, tiltCos) = MathF.SinCos(.20f + .06f * MathF.Sin((float)t * .7f));
        var pulse = 1 + .045f * kick;

        ds.Blend = CanvasBlend.Add;
        using (var sprites = ds.CreateSpriteBatch())
        {
            for (int i = 0; i < Count; i++)
            {
                var seed = _seed[i];
                var u = Ease.InOut(Ease.Clamp01(travel * 1.5f - seed * .5f));
                var p = Vector3.Lerp(from[i].At, to[i].At, u);
                var swirl = MathF.Sin(u * MathF.PI);
                if (swirl > 0)
                {
                    var a = seed * MathF.Tau + (float)t * 3;
                    p += new Vector3(MathF.Cos(a) * 190, MathF.Sin(a * 1.7f) * 130, MathF.Sin(a) * 190) * swirl;
                }

                p *= pulse;
                var x = p.X * cos + p.Z * sin;
                var z = p.Z * cos - p.X * sin;
                var y = p.Y * tiltCos - z * tiltSin;
                z = z * tiltCos + p.Y * tiltSin;
                var lens = 1250 / (1250 + z);
                if (lens is <= 0 or > 9)
                {
                    continue;
                }

                var twinkle = .62f + .38f * MathF.Sin((float)t * (3 + seed * 5) + seed * 60);
                var near = Math.Clamp((lens - .68f) * 1.6f, .12f, 1);
                var color = Vector3.Lerp(from[i].Color, to[i].Color, u);
                var r = (6.5f + 9 * seed * seed) * lens * (1 + .35f * kick);
                var at = new Vector2(960 + x * lens, 520 + y * lens);
                sprites.Draw(_paper.Glow, new Rect(at.X - r, at.Y - r, r * 2, r * 2), new Vector4(color, twinkle * near * opacity));

                // A faint reflection in polished ice.
                var mirror = 1880 - at.Y;
                if (mirror < frame.Bottom + r && mirror > 900)
                {
                    var dim = .20f * (1 - Ease.Span(mirror, 900, 1130));
                    sprites.Draw(_paper.Glow, new Rect(at.X - r * 1.5f, mirror - r * .7f, r * 3, r * 1.4f), new Vector4(color, twinkle * near * dim * opacity));
                }
            }
        }

        ds.Blend = CanvasBlend.SourceOver;
    }

    private static (Vector3, Vector3)[] Shape(Random rng, Func<Random, float, (Vector3, Color)> make)
    {
        var points = new (Vector3, Vector3)[Count];
        for (int i = 0; i < Count; i++)
        {
            var (at, c) = make(rng, i / (float)Count);
            points[i] = (at, new Vector3(c.R, c.G, c.B) / 255);
        }

        return points;
    }

    private static Vector3 OnSphere(Random rng)
    {
        var z = rng.NextSingle() * 2 - 1;
        var (s, c) = MathF.SinCos(rng.NextSingle() * MathF.Tau);
        var r = MathF.Sqrt(1 - z * z);
        return new Vector3(r * c, z, r * s);
    }

    private static (Vector3, Color) Swarm(Random rng, float u) =>
        (OnSphere(rng) * (700 + 900 * rng.NextSingle()), Palette.Hex(0x7FA0FF));

    private static (Vector3, Color) Burst(Random rng, float u) =>
        (OnSphere(rng) * (1000 + 900 * rng.NextSingle()), Palette.Hex(0xFFE3A8));

    private static (Vector3, Color) Tree(Random rng, float u)
    {
        if (u > .95f)
        {
            // The star on top.
            var p = StarPoint(rng, 58);
            return (p + new Vector3(0, -415, 0), Palette.Hex(0xFFD75E));
        }

        var h = MathF.Pow(rng.NextSingle(), .72f);
        var radius = 24 + 300 * h;
        var garland = u > .62f;
        var angle = garland ? h * MathF.Tau * 5.5f + rng.NextSingle() * .10f : rng.NextSingle() * MathF.Tau;
        var tier = garland ? 1.04f : .80f + .24f * (h * 6 % 1);
        var at = new Vector3(MathF.Cos(angle) * radius * tier, -350 + 700 * h, MathF.Sin(angle) * radius * tier);
        var color = garland ? Palette.Bulbs[(int)(h * 60) % Palette.Bulbs.Length] : Palette.Mix(Palette.Hex(0x1FA866), Palette.Hex(0x8BF0B0), rng.NextSingle());
        return (at, color);
    }

    private static Vector3 StarPoint(Random rng, float size)
    {
        var arm = rng.Next(10);
        Vector2 Corner(int i)
        {
            var (s, c) = MathF.SinCos(i * MathF.PI / 5);
            return new Vector2(s, -c) * (i % 2 == 0 ? 1 : .42f);
        }

        // Mostly edges, with a lightly filled face puffed towards the middle.
        var edge = Vector2.Lerp(Corner(arm), Corner(arm + 1), rng.NextSingle());
        var inward = rng.NextSingle() < .5f ? 1 : MathF.Sqrt(rng.NextSingle());
        var flat = edge * inward;
        return new Vector3(flat.X, flat.Y, (rng.Next(2) * 2 - 1) * .30f * (1 - inward)) * size;
    }

    private static (Vector3, Color) Star(Random rng, float u) =>
        (StarPoint(rng, 430), Palette.Mix(Palette.Hex(0xFFB52E), Palette.Hex(0xFFF1BD), rng.NextSingle()));

    private static (Vector3, Color) Bauble(Random rng, float u)
    {
        if (u > .95f)
        {
            // Cap and loop.
            var (s, c) = MathF.SinCos(rng.NextSingle() * MathF.Tau);
            return rng.NextSingle() < .5f
                ? (new Vector3(c * 62, -330 - rng.NextSingle() * 44, s * 62), Palette.Hex(0xFFD36B))
                : (new Vector3(c * 40, -412 + s * 40, 0), Palette.Hex(0xFFD36B));
        }

        var p = OnSphere(rng);
        var angle = MathF.Atan2(p.Z, p.X);
        var zig = .13f * MathF.Abs(angle / MathF.PI * 6 % 2 - 1);
        var band = MathF.Abs(p.Y - zig) < .07f || MathF.Abs(p.Y + .34f + zig) < .05f || MathF.Abs(p.Y - .44f - zig) < .05f;
        return (p * 330, band ? Palette.Hex(0xFFE7A6) : Palette.Mix(Palette.Hex(0xE0203C), Palette.Hex(0xFF6B7E), rng.NextSingle()));
    }

    private static (Vector3, Color) Snowflake(Random rng, float u)
    {
        var arm = rng.Next(6) * MathF.PI / 3;
        var along = rng.NextSingle();
        var p = new Vector2(0, -430 * along);
        if (rng.NextSingle() < .58f)
        {
            // Side branches, longest in the middle of the arm.
            var joint = 1 + rng.Next(4);
            var reach = joint switch { 1 => 78, 2 => 150, 3 => 118, _ => 66 };
            var side = rng.Next(2) * 2 - 1;
            var d = rng.NextSingle() * reach;
            p = new Vector2(side * d * .82f, -92 * joint - d * .58f);
        }

        var q = Vector2.Transform(p, Matrix3x2.CreateRotation(arm));
        return (new Vector3(q, (rng.NextSingle() - .5f) * 26), Palette.Mix(Palette.Hex(0x8CC9FF), Palette.Hex(0xFFFFFF), rng.NextSingle()));
    }
}

/// <summary>A flight down a candy-striped tunnel that accelerates with the build-up.</summary>
public sealed class CandyTunnel(Art art, Score score, byte[] shader) : IDisposable
{
    private readonly PixelShaderEffect _shader = new(shader);

    public void Dispose() => _shader.Dispose();

    public void Draw(CanvasDrawingSession ds, in FilmFrame frame, Size size, double t, double into, double length)
    {
        // Distance is the integral of a speed that keeps growing, so any moment can be revisited.
        var x = (float)Math.Clamp(into / length, 0, 1);
        var travel = 9 * x + 15 * x * x * x;
        var silence = Ease.Span(into, length - .25, length - .19);
        var fade = Ease.Smooth(Ease.Span(into, 0, .45)) * (1 - silence);

        _shader.Properties["size"] = new Vector2((float)size.Width, (float)size.Height) * (ds.Dpi / 96);
        _shader.Properties["travel"] = travel;
        _shader.Properties["time"] = (float)t;
        _shader.Properties["twist"] = .16f;
        _shader.Properties["glow"] = .35f + 1.1f * x;
        _shader.Properties["fade"] = fade;
        _shader.Properties["beat"] = score.Pulse(Voice.Kick, t, .2);
        ds.Transform = Matrix3x2.Identity;
        ds.DrawImage(_shader);

        // Presents and flakes tumble past on their way to the sleigh.
        const int count = 34;
        const float spacing = .95f;
        const float far = count * spacing;
        Span<(float Z, int Index)> order = stackalloc (float, int)[count];
        for (int i = 0; i < count; i++)
        {
            var z = (i * spacing - travel * 1.25f) % far;
            order[i] = (z < 0 ? z + far : z, i);
        }

        order.Sort((a, b) => b.Z.CompareTo(a.Z));
        foreach (var (z, i) in order)
        {
            if (z < .28f)
            {
                continue;
            }

            var angle = i * 2.39996f + (float)t * .25f;
            var near = 1 / z;
            var at = new Vector2(960, 540) + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (300 + i * 37 % 90) * near;
            var alpha = fade * Ease.Clamp01((9 - z) / 4) * Ease.Clamp01((z - .28f) * 5);
            if (alpha <= 0)
            {
                continue;
            }

            var place = Matrix3x2.CreateRotation((float)t * (i % 2 == 0 ? 1.3f : -1.1f) + i) * Matrix3x2.CreateScale(1.9f * near) * Matrix3x2.CreateTranslation(at) * frame.ToWindow;
            if (i % 3 == 0)
            {
                ds.Transform = place;
                var flake = art.Paper.Flakes[1 + i % 3];
                ds.DrawImage(flake, new Rect(-44, -44, 88, 88), flake.Bounds, alpha, CanvasImageInterpolation.Linear);
            }
            else
            {
                art.Cast.DrawGift(ds, place, i, alpha);
            }
        }

        // In the silent beat only a distant star is left.
        if (silence > 0)
        {
            ds.Transform = frame.ToWindow;
            var charge = Ease.In(Ease.Span(into, length - .2, length));
            art.Paper.DrawGlow(ds, new Vector2(960, 540), 60 + 260 * charge, Palette.Hex(0xFFF1C9), 1);
        }
    }
}
