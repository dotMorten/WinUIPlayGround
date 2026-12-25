using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Geometry;
using Windows.Foundation;
using Windows.UI;
using WinUIXMas.Audio;
using WinUIXMas.Film;

namespace WinUIXMas.World;

/// <summary>Everything in front of the XAML layer: snow, elves at the controls, the shattering page and the white-out.</summary>
public sealed class FrontRenderer
{
    /// <summary>The color of the blank page, so the film can dissolve into and out of it.</summary>
    public static readonly Color Page = Palette.Hex(0xF7F9FF);

    private readonly Art _art;
    private readonly Score _score;
    private readonly Snowfall _snow = new(8, 260, .55f);
    private readonly Snowfall _blizzard = new(15, 1500, .25f);
    private readonly Shard[] _shards;

    public FrontRenderer(Art art, Score score)
    {
        _art = art;
        _score = score;
        _shards = Shatter(new Random(6));
    }

    public void Draw(CanvasDrawingSession ds, Size size, double t)
    {
        var frame = new FilmFrame(size);
        var bar = Timeline.Bars(t);
        ds.Transform = frame.ToWindow;

        if (bar is >= Timeline.NightBar and < Timeline.WorkshopBar)
        {
            _snow.Draw(ds, _art.Paper, frame, t, 5, 21, 34, 1, .9f);
            Shards(ds, frame, (float)(t - Timeline.Seconds(Timeline.NightBar)));
            Wash(ds, frame, Palette.Hex(0xFFC46B), Ease.In(Ease.Span(bar, Timeline.WorkshopBar - .9, Timeline.WorkshopBar - .05)));
        }
        else if (bar is >= Timeline.WorkshopBar and < Timeline.SantaBar)
        {
            if (WorkshopShot.IsOn(bar))
            {
                Elves(ds, frame, t, bar);
            }

            _art.Mandala.Draw(ds, frame, bar, Timeline.MandalaBar - .5, Timeline.ChartBar);
            ds.Transform = frame.ToWindow;
            if (bar < Timeline.LightsBar)
            {
                Wash(ds, frame, Palette.Hex(0x05081C), Ease.Smooth(Ease.Span(bar, Timeline.LightsBar - .45, Timeline.LightsBar - .02)));
            }

            Wash(ds, frame, Palette.Hex(0xFFC46B), 1 - Ease.Out(Ease.Span(bar, Timeline.WorkshopBar, Timeline.WorkshopBar + .9)));
        }
        else if (bar is >= Timeline.SantaBar and < Timeline.FinaleBar)
        {
            _snow.Draw(ds, _art.Paper, frame, t, 5, 22, -520, 1, .85f, 1.5f);
            Wash(ds, frame, Colors.White, 1 - Ease.Out(Ease.Span(bar, Timeline.SantaBar, Timeline.SantaBar + .7)));
        }
        else if (bar >= Timeline.FinaleBar)
        {
            _snow.Draw(ds, _art.Paper, frame, t, 5, 21, 20, 1, .9f);
            var storm = Ease.Smooth(Ease.Span(bar, Timeline.EndBar - 4.5, Timeline.EndBar - .6));
            if (storm > 0)
            {
                _blizzard.Draw(ds, _art.Paper, frame, t, 8, 64, 260, storm, storm, 3);
                Wash(ds, frame, Page, Ease.In(Ease.Span(bar, Timeline.EndBar - 3, Timeline.EndBar - .25)));
            }
        }

        ds.Transform = Matrix3x2.Identity;
    }

    private static void Wash(CanvasDrawingSession ds, in FilmFrame frame, Color color, float level)
    {
        if (level > 0)
        {
            ds.FillRectangle(frame.Visible, color.Fade(level));
        }
    }

    // ---- Workshop crew ------------------------------------------------------------------------

    private void Elves(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        var world = WorkshopShot.Transform(bar) * frame.ToWindow;
        var into = bar - Timeline.WorkshopBar;
        var hop = MathF.Abs(MathF.Sin((float)(t / Timeline.SecondsPerBeat * Math.PI)));
        var bounce = 1 - hop;
        var wiggle = MathF.Sin((float)t * 6);

        // Station 1: one elf reads the list out, the other pulls the sort cord on cue.
        var pull = Ease.Window(into, 2.2, 3.0, .2);
        _art.Cast.Elf(ds, world, new Vector2(236, 1010), 1.62f, 0, t, 1.45f + .16f * wiggle, 1.1f, bounce, false);
        _art.Cast.Elf(ds, world, new Vector2(1690, 1010), 1.62f, 1, t, -2.75f + 1.1f * pull, .9f + .1f * wiggle, bounce, true);

        // Station 2: cheering as the bars grow.
        var cheer = 2.2f + .5f * wiggle;
        _art.Cast.Elf(ds, world, new Vector2(1920 + 230, 1010), 1.62f, 2, t, -cheer - .3f, cheer + .2f, bounce, false);
        _art.Cast.Elf(ds, world, new Vector2(1920 + 1700, 1010), 1.62f, 0, t, 1.7f + .2f * wiggle, .3f, bounce, true);
    }

    // ---- The shattering page ------------------------------------------------------------------

    private readonly record struct Shard(Vector2 A, Vector2 B, Vector2 C, Vector2 Drift, float Spin, float Flip, float Delay, int Flake)
    {
        public Vector2 Center => (A + B + C) / 3;
    }

    private static Shard[] Shatter(Random rng)
    {
        const int columns = 18, rows = 11;
        const float left = -760, top = -420, width = 3440, height = 1920;
        var grid = new Vector2[columns + 1, rows + 1];
        for (int x = 0; x <= columns; x++)
        {
            for (int y = 0; y <= rows; y++)
            {
                var jitter = new Vector2(rng.NextSingle() - .5f, rng.NextSingle() - .5f) * 120;
                grid[x, y] = new Vector2(left + x * width / columns, top + y * height / rows) + jitter;
            }
        }

        var shards = new List<Shard>();
        for (int x = 0; x < columns; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                var (a, b, c, d) = (grid[x, y], grid[x + 1, y], grid[x + 1, y + 1], grid[x, y + 1]);
                shards.Add(Make(a, b, c));
                shards.Add(Make(a, c, d));
            }
        }

        return [.. shards];

        Shard Make(Vector2 a, Vector2 b, Vector2 c)
        {
            var out_ = (a + b + c) / 3 - new Vector2(960, 520);
            var distance = Math.Max(out_.Length(), 60);
            return new Shard(a, b, c, out_ / distance * (420 + 900 * rng.NextSingle()), (rng.NextSingle() - .5f) * 7, 3 + rng.NextSingle() * 7, distance / 5200, 1 + rng.Next(3));
        }
    }

    private void Shards(CanvasDrawingSession ds, in FilmFrame frame, float age)
    {
        if (age > 3.2f)
        {
            return;
        }

        // A ring of light rolls outwards from the impact.
        var ring = Ease.Out(Ease.Clamp01(age / .9f));
        ds.Transform = frame.ToWindow;
        ds.Blend = CanvasBlend.Add;
        ds.DrawCircle(960, 520, 80 + 1500 * ring, Palette.Hex(0xBFE3FF).Fade(.7f * (1 - ring)), 60 * (1 - ring) + 2);
        ds.Blend = CanvasBlend.SourceOver;
        _art.Paper.DrawGlow(ds, new Vector2(960, 520), 1300, Colors.White, .9f * (1 - Ease.Clamp01(age / .5f)));

        foreach (var shard in _shards)
        {
            var life = age - shard.Delay;
            var travel = life <= 0 ? 0 : 1 - MathF.Exp(-life * 1.9f);
            var at = shard.Center + shard.Drift * travel + new Vector2(0, life > 0 ? 95 * life * life : 0);
            var melt = life <= 0 ? 0 : Ease.Smooth(Ease.Clamp01((life - .25f) / .85f));
            var turn = life <= 0 ? 0 : shard.Spin * life;
            var flip = life <= 0 ? 1 : MathF.Cos(shard.Flip * life);

            if (melt < 1)
            {
                var place = Matrix3x2.CreateTranslation(-shard.Center) * Matrix3x2.CreateScale(flip * (1 - melt * .9f), 1 - melt * .9f) * Matrix3x2.CreateRotation(turn) * Matrix3x2.CreateTranslation(at);
                ds.Transform = place * frame.ToWindow;
                using var piece = CanvasGeometry.CreatePolygon(_art.Paper.Device, [shard.A, shard.B, shard.C]);
                var shade = Palette.Mix(Page, Palette.Hex(0x9DB4EC), life <= 0 ? 0 : .55f * (1 - MathF.Abs(flip)));
                ds.FillGeometry(piece, shade.Fade(1 - melt * melt));
                if (life <= 0)
                {
                    ds.DrawGeometry(piece, Vector2.Zero, Page, 1.5f);
                }
            }

            if (melt > 0)
            {
                var fade = melt * (1 - Ease.Clamp01((life - 1.7f) / 1.2f));
                var r = 19 + shard.Flip * 2.4f;
                ds.Transform = Matrix3x2.CreateRotation(turn) * Matrix3x2.CreateTranslation(at) * frame.ToWindow;
                var flake = _art.Paper.Flakes[shard.Flake];
                ds.DrawImage(flake, new Rect(-r, -r, r * 2, r * 2), flake.Bounds, fade, CanvasImageInterpolation.Linear);
            }
        }
    }
}
