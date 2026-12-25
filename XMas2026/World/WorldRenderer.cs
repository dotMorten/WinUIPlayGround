using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using Windows.Foundation;
using Windows.UI;
using WinUIXMas.Audio;
using WinUIXMas.Film;

namespace WinUIXMas.World;

/// <summary>Everything painted behind the XAML layer. Each frame is a pure function of film time.</summary>
public sealed class WorldRenderer : IDisposable
{
    private readonly Score _score;
    private readonly Art _art;
    private readonly PaperKit _paper;
    private readonly Scenery _scenery;
    private readonly PixelShaderEffect _sky;
    private readonly Snowfall _farSnow = new(3, 900, 0);
    private readonly (Vector2 At, float Size, float Phase)[] _stars;
    private readonly LightSculpture _lights;
    private readonly CandyTunnel _tunnel;
    private CanvasRenderTarget? _skyTarget;

    public WorldRenderer(Art art, Score score, byte[] skyShader, byte[] tunnelShader)
    {
        _lights = new LightSculpture(art.Paper, score);
        _tunnel = new CandyTunnel(art, score, tunnelShader);
        _score = score;
        _art = art;
        _paper = art.Paper;
        _scenery = art.Scenery;
        _sky = new PixelShaderEffect(skyShader);
        var rng = new Random(12);
        _stars = new (Vector2, float, float)[420];
        for (int i = 0; i < _stars.Length; i++)
        {
            _stars[i] = (new Vector2(rng.NextSingle() * 3200 - 640, rng.NextSingle() * 1500 - 760), 1.2f + MathF.Pow(rng.NextSingle(), 4) * 4.2f, rng.NextSingle() * 6.28f);
        }
    }

    public void Dispose()
    {
        _skyTarget?.Dispose();
        _sky.Dispose();
        _tunnel.Dispose();
    }

    public void Draw(CanvasDrawingSession ds, Size size, double t)
    {
        var frame = new FilmFrame(size);
        var bar = Timeline.Bars(t);
        switch (bar)
        {
            case < Timeline.NightBar - .5:
                // The page is still blank: the XAML layer covers everything.
                break;
            case < Timeline.WorkshopBar:
                Night(ds, frame, t, bar);
                break;
            case < Timeline.LightsBar:
                Workshop(ds, frame, t, bar);
                break;
            case < Timeline.TunnelBar:
                _lights.Draw(ds, frame, t, bar - Timeline.LightsBar, Ease.Span(bar, Timeline.LightsBar, Timeline.LightsBar + .4) * (1 - Ease.Span(bar, Timeline.TunnelBar - .3, Timeline.TunnelBar)));
                break;
            case < Timeline.SantaBar:
                _tunnel.Draw(ds, frame, size, t, bar - Timeline.TunnelBar, Timeline.SantaBar - Timeline.TunnelBar);
                break;
            case < Timeline.FinaleBar:
                Flight(ds, frame, t, bar);
                break;
            default:
                Square(ds, frame, t, bar);
                break;
        }

        ds.Transform = Matrix3x2.Identity;
    }

    // ---- Act 4: the elf workshop --------------------------------------------------------------

    private void Workshop(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        ds.Transform = WorkshopShot.Transform(bar) * frame.ToWindow;
        _art.Room.Draw(ds);
        var kick = _score.Pulse(Voice.Kick, t, .2);
        for (int s = 0; s < _art.RoomLights.Count; s++)
        {
            Bulbs(ds, _art.RoomLights[s], t, s, .68f + .30f * kick, 9);
        }
    }

    /// <summary>Colored bulbs that chase along their wire on the beat.</summary>
    private void Bulbs(CanvasDrawingSession ds, in Strand strand, double t, int offset, float level, float size)
    {
        var step = (int)Math.Floor(t / Timeline.SecondsPerBeat);
        for (int i = 0; i < strand.Bulbs; i++)
        {
            var at = strand.At((i + .5f) / strand.Bulbs) + new Vector2(0, size * 1.1f);
            var color = Palette.Bulbs[(i + offset) % Palette.Bulbs.Length];
            var on = level * ((i + step) % 3 == 0 ? 1 : .62f);
            Bulb(ds, at, size, color, on);
        }
    }

    private void Bulb(CanvasDrawingSession ds, Vector2 at, float size, Color color, float on)
    {
        ds.FillRectangle(at.X - size * .35f, at.Y - size * 1.5f, size * .7f, size * .7f, Palette.Hex(0x1C3B2E));
        ds.FillEllipse(at, size * .72f, size, Palette.Mix(Palette.Mix(color, Palette.Ink, .55f), color, on));
        ds.FillEllipse(at - new Vector2(size * .2f, size * .3f), size * .22f, size * .34f, Palette.Hex(0xFFFFFF, (byte)(110 + 130 * Math.Clamp(on, 0, 1))));
        _paper.DrawGlow(ds, at, size * 5.4f, color, .62f * on);
    }

    // ---- Act 5: Santa's flight ----------------------------------------------------------------

    private void Flight(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        const int start = Timeline.SantaBar;
        if (bar < start + 5)
        {
            // Across an enormous moon.
            var u = Ease.Span(bar, start, start + 5);
            var camera = new Camera(500 + 240 * u, -470 + 40 * u, 1, new Vector2(960, 540));
            var moon = new Vector2(1070 - 60 * u, 470);
            Sky(ds, frame, camera, t, .8f, _score.Pulse(Voice.Kick, t), moon, 330);
            Ranges(ds, frame, camera);
            CloudBank(ds, frame, t, 1050, 90, .95f, 1.35f);
            var rush = Ease.Out(Ease.Span(bar, start, start + 1.2));
            var x = Ease.Lerp(-1500, 330, rush) + 1250 * Ease.In(Ease.Span(bar, start + 1.2, start + 5)) + 300 * u;
            var at = new Vector2(x, 640 - 210 * u + 16 * MathF.Sin((float)t * 2));
            Sparkles(ds, frame, t, age => at - new Vector2(age * 520 + 60, -age * 46 - 20), 1);
            _art.Cast.Team(ds, frame.ToWindow, at, .92f, t, -.12f, 4, 1);
        }
        else
        {
            var u = Ease.Span(bar, start + 5, start + 16);
            var leave = Ease.In(Ease.Span(bar, start + 13.5, start + 16));
            var camera = new Camera(100 + 2150 * u, -150 * Ease.Smooth(Ease.Span(bar, start + 5, start + 6)) - 260 * leave, 1, new Vector2(960, 540));
            Landscape(ds, frame, camera, t, .8f, new Vector2(1560, 190), 1, false);
            CloudBank(ds, frame, t, 200, 260, .34f, .7f);

            var enter = Ease.Out(Ease.Span(bar, start + 5, start + 6.2));
            var at = new Vector2(Ease.Lerp(-900, 1000, enter) + 1500 * leave, 372 + 26 * MathF.Sin((float)t * 1.5f) - 620 * leave);
            var climb = -.03f + .05f * MathF.Cos((float)t * 1.5f) - .42f * leave;
            var scale = .62f - .30f * leave;
            Presents(ds, frame, t, bar);
            Sparkles(ds, frame, t, age => at - new Vector2(age * 620 + 40, -age * (30 + 260 * leave) - 16), .8f);
            Banner(ds, frame, t, bar, at + new Vector2(-104, 6) * scale, 1 - Ease.Span(bar, start + 13.6, start + 14.6));
            _art.Cast.Team(ds, frame.ToWindow, at, scale, t, climb, 4, .6f);
            CloudBank(ds, frame, t, 1110, 620, 1, 1.5f);
        }
    }

    /// <summary>The towed banner, drawn in slices so the cloth ripples.</summary>
    private void Banner(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar, Vector2 hitch, float opacity)
    {
        var each = (bar - Timeline.SantaBar - 5.6) / 4;
        var index = (int)Math.Floor(each);
        if (index < 0 || index >= _art.Banners.Length || opacity <= 0)
        {
            return;
        }

        var phase = each - index;
        var show = Ease.OutBack(Ease.Span(phase, 0, .08), 1.1f) * (1 - Ease.In(Ease.Span(phase, .95, 1)));
        const float width = 860, height = 163;
        const int slices = 60;
        var right = hitch.X - 46;
        ds.Transform = frame.ToWindow;
        ds.DrawLine(hitch, new Vector2(right - 4, hitch.Y - 40 * show), Palette.Gold, 3);
        ds.DrawLine(hitch, new Vector2(right - 4, hitch.Y + 40 * show), Palette.Gold, 3);
        var banner = _art.Banners[index];
        for (int i = 0; i < slices; i++)
        {
            var u = i / (float)slices;
            var free = 1 - u;
            var wave = MathF.Sin((float)t * 7.5f + free * 9) * 15 * free + MathF.Sin((float)t * 4.1f + free * 5) * 9 * free;
            var x = right - width * show * free;
            var w = width * show / slices + .8f;
            banner.DrawSlice(ds, new Rect(x, hitch.Y - height * show / 2 + wave, w, height * show), u, 1f / slices, opacity);
            var slope = MathF.Cos((float)t * 7.5f + free * 9);
            var shade = (byte)(46 * Math.Abs(slope) * free * opacity);
            ds.FillRectangle(new Rect(x, hitch.Y - height * show * .39f + wave, w, height * show * .76f), slope > 0 ? Palette.Hex(0x0E1738, shade) : Palette.Hex(0xFFFFFF, shade));
        }
    }

    private void Presents(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        // One drop per beat, released from the sleigh and left behind as it flies on.
        var first = Timeline.SantaBar + 6;
        for (int i = 0; i < 30; i++)
        {
            var released = first + i * .25;
            var age = (float)((bar - released) * Timeline.SecondsPerBar);
            if (age < 0 || age > 5.5f)
            {
                continue;
            }

            var open = Ease.OutBack(Ease.Span(age, .45, .85));
            var fall = age < .5f ? 300 * age * age : 75 + 118 * (age - .5f);
            var at = new Vector2(960 - age * (250 + i * 53 % 90) + 24 * MathF.Sin(age * 2 + i), 420 + fall);
            _art.Cast.ParachuteGift(ds, frame.ToWindow, at, .78f + i * 31 % 5 * .06f, .22f * MathF.Sin(age * 2.6f + i), i, open);
        }
    }

    private void Sparkles(CanvasDrawingSession ds, in FilmFrame frame, double t, Func<float, Vector2> path, float strength)
    {
        ds.Transform = frame.ToWindow;
        ds.Blend = CanvasBlend.Add;
        using (var sprites = ds.CreateSpriteBatch())
        {
            const int count = 210;
            const double life = 1.5;
            for (int i = 0; i < count; i++)
            {
                var cycle = t / life + i / (double)count;
                var age = (float)(cycle % 1 * life);
                var seed = (int)Math.Floor(cycle) * 131 + i * 17;
                var a = Hash(seed) * 6.28f;
                var spread = (14 + age * 62) * Hash(seed + 5);
                var at = path(age) + new Vector2(MathF.Cos(a), MathF.Sin(a)) * spread + new Vector2(0, age * age * 40);
                var fade = (1 - age / (float)life) * strength * (.55f + .45f * MathF.Sin((float)t * 14 + i));
                var r = 5 + 11 * Hash(seed + 9);
                var warm = Hash(seed + 3);
                sprites.Draw(_paper.Glow, new Rect(at.X - r, at.Y - r, r * 2, r * 2), new Vector4(1, .78f + .2f * warm, .42f + .5f * warm, Math.Max(0, fade)));
            }
        }

        ds.Blend = CanvasBlend.SourceOver;
    }

    private void CloudBank(CanvasDrawingSession ds, in FilmFrame frame, double t, float y, float speed, float opacity, float scale)
    {
        var span = (float)frame.Visible.Width + 1100 * scale;
        for (int i = 0; i < 7; i++)
        {
            var x = frame.Left - 550 * scale + (float)(((i * span / 7 - t * speed) % span + span) % span);
            ds.Transform = Matrix3x2.CreateScale(scale * (1 + i % 3 * .18f)) * Matrix3x2.CreateTranslation(x, y + i * 47 % 60) * frame.ToWindow;
            _art.Clouds[i % _art.Clouds.Length].Draw(ds, opacity);
        }
    }

    private static float Hash(int n)
    {
        var x = Math.Sin(n * 12.9898) * 43758.5453;
        return (float)(x - Math.Floor(x));
    }

    // ---- Act 6: the finale --------------------------------------------------------------------

    private void Square(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        const int start = Timeline.FinaleBar;
        var push = Ease.Smooth(Ease.Span(bar, start, start + 14));
        var arrive = 1 - Ease.Out(Ease.Span(bar, start, start + 2.2));
        var camera = new Camera(420 + 60 * push, -420 * arrive, 1 + .06f * push, new Vector2(700, 760));
        Landscape(ds, frame, camera, t, 1, new Vector2(1500, 210), 1, false);

        var stage = Matrix3x2.CreateTranslation(0, 420 * arrive) * Matrix3x2.CreateScale(1 + .10f * push, new Vector2(700, 760)) * frame.ToWindow;
        ds.Transform = stage;
        _art.Square.Draw(ds);

        var root = new Vector2(560, 962);
        ds.Transform = stage;
        ds.FillEllipse(root + new Vector2(14, 34), 262, 26, Palette.Hex(0x16245C, 90));
        ds.Transform = Matrix3x2.CreateTranslation(root) * stage;
        _art.Tree.Draw(ds);

        // The tree lights bulb by bulb over three bars, then the star bursts.
        var lit = Ease.Span(bar, start + .5, start + 3.6) * (_art.TreeBulbs.Count + 1);
        var beat = _score.Pulse(Voice.Kick, t, .25);
        for (int i = 0; i < _art.TreeBulbs.Count; i++)
        {
            var on = Ease.Clamp01(lit - i);
            var twinkle = .74f + .26f * MathF.Sin((float)t * 3.4f + i * 2.4f);
            Bulb(ds, _art.TreeBulbs[i], 9, Palette.Bulbs[i * 3 % Palette.Bulbs.Length], on * twinkle * (.86f + .14f * beat));
        }

        var star = Ease.Span(bar, start + 3.75, start + 4.1);
        var burst = Ease.Window(bar, start + 3.7, start + 5.6, .25);
        var top = Art.TreeTop;
        _paper.DrawGlow(ds, top, 300 + 480 * burst, Palette.Hex(0xFFE08A), .30f * star + .55f * burst);
        ds.Transform = Matrix3x2.CreateScale(.8f + .35f * Ease.OutElastic(star)) * Matrix3x2.CreateRotation(.08f * MathF.Sin((float)t * 1.4f)) * Matrix3x2.CreateTranslation(top) * Matrix3x2.CreateTranslation(root) * stage;
        _scenery.Star(ds, Vector2.Zero, 46, Palette.Mix(Palette.Hex(0x8F7A45), Palette.Hex(0xFFD24D), star));

        for (int i = 0; i < 6; i++)
        {
            _art.Cast.DrawGift(ds, Matrix3x2.CreateScale(1.5f + i % 2 * .35f) * Matrix3x2.CreateTranslation(root + new Vector2(-210 + i * 82, 14 + i * 29 % 34)) * stage, i);
        }

        // The whole cast dances around the tree on the beat.
        var hop = MathF.Abs(MathF.Sin((float)(t / Timeline.SecondsPerBeat * Math.PI / 2)));
        for (int i = 0; i < 3; i++)
        {
            var x = i switch { 0 => 200, 1 => 330, _ => 850 };
            var raise = 1.9f + .5f * MathF.Sin((float)t * 5 + i);
            _art.Cast.Elf(ds, stage, new Vector2(x, 1022 + i % 2 * 14 - 26 * hop), .98f, i, t, -raise - .6f, 3.3f - raise * .5f, 1 - hop, i == 2);
        }
    }
    // ---- Act 3: the night ---------------------------------------------------------------------

    private void Night(CanvasDrawingSession ds, in FilmFrame frame, double t, double bar)
    {
        const int start = Timeline.NightBar;
        var tilt = Ease.InOut(Ease.Span(bar, start + .5, start + 4.5));
        var pan = Ease.Smooth(Ease.Span(bar, start + 3.5, start + 13.5));
        var dive = Ease.In(Ease.Span(bar, start + 12.5, start + 16));

        const float subject = .55f;
        var window = _scenery.WorkshopWindow.Center;
        var endX = (window.X - FilmFrame.Width / 2) / subject;
        var camera = new Camera(
            Ease.Lerp(60, endX, pan),
            Ease.Lerp(-880, 0, tilt),
            1 + dive * 24,
            new Vector2(FilmFrame.Width / 2, window.Y));

        Landscape(ds, frame, camera, t, 1, new Vector2(1330, 250), 1, true);
    }

    private void Landscape(CanvasDrawingSession ds, in FilmFrame frame, Camera camera, double t, float aurora, Vector2 moon, float villageLife, bool foreground)
    {
        var kick = _score.Pulse(Voice.Kick, t, .22);
        var moonAt = moon + new Vector2(-camera.X * .03f, -camera.Y * .45f);
        Sky(ds, frame, camera, t, aurora, kick, moonAt, 78);
        Ranges(ds, frame, camera);


        ds.Transform = frame.ToWindow;
        _farSnow.Draw(ds, _paper, frame, t, 2.2f, 6, 16, .8f, .75f);

        ds.Transform = camera.For(.55f, frame.ToWindow);
        Smoke(ds, t);
        _scenery.Village.Draw(ds);
        VillageLights(ds, t, villageLife);

        ds.Transform = camera.For(.75f, frame.ToWindow);
        _scenery.Lake.Draw(ds);
        Skaters(ds, camera.For(.75f, frame.ToWindow), t);

        if (foreground)
        {
            ds.Transform = camera.For(1.3f, frame.ToWindow);
            _scenery.Front.Draw(ds);
        }
    }

    private void Ranges(CanvasDrawingSession ds, in FilmFrame frame, Camera camera)
    {        ds.Transform = camera.For(.10f, frame.ToWindow);
        _scenery.FarPeaks.Draw(ds);
        ds.Transform = camera.For(.17f, frame.ToWindow);
        _scenery.NearPeaks.Draw(ds);
        ds.Transform = camera.For(.30f, frame.ToWindow);
        _scenery.Hills.Draw(ds);    }

    private void Sky(CanvasDrawingSession ds, in FilmFrame frame, Camera camera, double t, float aurora, float pulse, Vector2 moon, float moonRadius)
    {
        // Aurora and gradients are soft, so half resolution is indistinguishable and far cheaper.
        var w = (float)Math.Ceiling(frame.Visible.Width * frame.Scale / 2);
        var h = (float)Math.Ceiling(frame.Visible.Height * frame.Scale / 2);
        if (_skyTarget is null || _skyTarget.Size.Width != w || _skyTarget.Size.Height != h)
        {
            _skyTarget?.Dispose();
            _skyTarget = new CanvasRenderTarget(_paper.Device, w, h, 96);
        }

        _sky.Properties["size"] = new Vector2(w, h);
        _sky.Properties["time"] = (float)t;
        _sky.Properties["aurora"] = aurora;
        _sky.Properties["pulse"] = pulse;
        _sky.Properties["dawn"] = .25f;
        _sky.Properties["moon"] = new Vector2((moon.X - frame.Left) / (float)frame.Visible.Width, (moon.Y - frame.Top) / (float)frame.Visible.Height);
        using (var sky = _skyTarget.CreateDrawingSession())
        {
            sky.DrawImage(_sky);
        }

        ds.Transform = frame.ToWindow;
        ds.DrawImage(_skyTarget, frame.Visible, _skyTarget.Bounds, 1, CanvasImageInterpolation.Linear);

        ds.Blend = CanvasBlend.Add;
        using (var sprites = ds.CreateSpriteBatch())
        {
            var shift = new Vector2(-camera.X * .02f, -camera.Y * .4f);
            foreach (var (at, size, phase) in _stars)
            {
                var p = at + shift;
                var fade = 1 - Ease.Span(p.Y, 330, 620);
                var twinkle = .55f + .45f * MathF.Sin((float)t * (1.1f + phase * .5f) + phase * 5);
                var k = fade * (.35f + .65f * twinkle);
                var r = size * (1.6f + .4f * twinkle);
                sprites.Draw(_paper.Glow, new Rect(p.X - r * 2, p.Y - r * 2, r * 4, r * 4), new Vector4(.85f, .91f, 1, k));
            }
        }

        ds.Blend = CanvasBlend.SourceOver;
        Moon(ds, moon, moonRadius);
    }

    public void Moon(CanvasDrawingSession ds, Vector2 at, float radius)
    {
        _paper.DrawGlow(ds, at, radius * 4.6f, Palette.Hex(0xBFD0FF), .42f);
        using (var fill = _paper.Vertical(at.Y - radius, at.Y + radius, Palette.Hex(0xFFFDF2), Palette.Hex(0xE3E2F2)))
        {
            ds.FillCircle(at, radius, fill);
        }

        using var disc = Microsoft.Graphics.Canvas.Geometry.CanvasGeometry.CreateCircle(_paper.Device, at, radius);
        using (ds.CreateLayer(1, disc))
        {
            foreach (var (x, y, r) in (ReadOnlySpan<(float, float, float)>)[(-.35f, -.25f, .24f), (.28f, .12f, .32f), (-.18f, .46f, .18f), (.42f, -.46f, .13f), (-.62f, .22f, .12f), (.08f, -.62f, .10f)])
            {
                ds.FillCircle(at + new Vector2(x, y) * radius, r * radius, Palette.Hex(0xBFC4E2, 105));
                ds.FillCircle(at + new Vector2(x + .03f, y + .035f) * radius, r * radius * .86f, Palette.Hex(0xE9E9F5, 130));
            }
        }
    }

    private void Skaters(CanvasDrawingSession ds, Matrix3x2 world, double t)
    {
        Span<(float Y, int Index)> order = stackalloc (float, int)[7];
        for (int i = 0; i < order.Length; i++)
        {
            order[i] = (MathF.Sin(Angle(i, t)), i);
        }

        order.Sort((a, b) => a.Y.CompareTo(b.Y));
        foreach (var (depth, i) in order)
        {
            var angle = Angle(i, t);
            var reach = .62f + i % 3 * .13f;
            var at = new Vector2(1470 + 780 * reach * MathF.Cos(angle), 946 + 42 * reach * depth);
            var scale = .92f + .16f * depth;
            ds.Transform = world;
            ds.FillEllipse(at + new Vector2(3, 3), 24 * scale, 5 * scale, Palette.Hex(0x16305E, 90));

            // Every so often one of them pirouettes.
            var twirl = Ease.Span((t * .21 + i * .37) % 1, .80, 1);
            _art.Cast.Skater(ds, world, at, scale, i, t, depth > 0 ? -1 : 1, twirl is > 0 and < 1 ? twirl * MathF.Tau * 3 + .02f : 0);
        }

        static float Angle(int i, double t) => (float)(t * (.34 + i % 4 * .05) + i * .92);
    }

    /// <summary>Windows light up one by one with the melody, then keep breathing with it.</summary>
    private void VillageLights(CanvasDrawingSession ds, double t, float life)
    {
        var lit = _score.CountUntil(Voice.Lead, t) - _score.CountUntil(Voice.Lead, Timeline.Seconds(Timeline.NightBar) - .01);
        var beat = _score.Pulse(Voice.Lead, t, .35);
        for (int i = 0; i < _scenery.Windows.Count; i++)
        {
            var pane = _scenery.Windows[i];
            var order = pane.Seed * 37 % 29;
            var on = Ease.Clamp01(lit - order * .8f) * life;
            if (on > 0)
            {
                LightPane(ds, pane, on * (.80f + .20f * MathF.Sin((float)t * 2 + pane.Seed) * .4f + .2f * beat));
            }
        }

        LightPane(ds, _scenery.WorkshopWindow, life * (.92f + .08f * beat));
    }

    private void LightPane(CanvasDrawingSession ds, in Pane pane, float level)
    {
        var (x, y, w, h) = ((float)pane.Area.X, (float)pane.Area.Y, (float)pane.Area.Width, (float)pane.Area.Height);
        using (var shape = Scenery.PaneShape(_paper.Device, pane.Area, pane.Arched))
        using (var fill = _paper.Vertical(y, y + h, Palette.Hex(0xFFE9A8).Fade(level), Palette.Hex(0xFF9F3F).Fade(level)))
        {
            ds.FillGeometry(shape, fill);
        }

        var bar = Math.Max(2, w * .06f);
        ds.DrawLine(x + w / 2, y, x + w / 2, y + h, Palette.Cream, bar);
        ds.DrawLine(x, y + h * .52f, x + w, y + h * .52f, Palette.Cream, bar);
        _paper.DrawGlow(ds, pane.Center, Math.Max(w, h) * 2.3f, Palette.Amber, .42f * level);
    }

    private void Smoke(CanvasDrawingSession ds, double t)
    {
        using var sprites = ds.CreateSpriteBatch();
        for (int c = 0; c < _scenery.Chimneys.Count; c++)
        {
            var from = _scenery.Chimneys[c];
            const int puffs = 9;
            for (int i = 0; i < puffs; i++)
            {
                var age = (float)((t * .16 + i / (double)puffs + c * .37) % 1);
                var r = 9 + age * 44;
                var at = from + new Vector2(age * 62 + MathF.Sin(age * 7 + c) * 10 * age, -age * 170);
                var alpha = MathF.Min(1, age * 7) * (1 - age) * .34f;
                sprites.Draw(_paper.Flakes[0], new Rect(at.X - r, at.Y - r, r * 2, r * 2), new Vector4(.80f, .85f, .97f, alpha));
            }
        }
    }
}
