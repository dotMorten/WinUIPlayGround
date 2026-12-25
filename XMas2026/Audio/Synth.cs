using System.Runtime.CompilerServices;
using WinUIXMas.Film;

namespace WinUIXMas.Audio;

/// <summary>Renders a <see cref="Score"/> to interleaved stereo samples that loop without a seam.</summary>
public sealed class Synth
{
    public const int Rate = 44100;
    private const int SamplesPerBeat = 18900; // exact at 140 BPM
    private const int Frames = Timeline.EndBar * 4 * SamplesPerBeat;
    private const int Tail = Rate * 5;
    private const float Tau = MathF.PI * 2;

    private readonly Bus _music = new();
    private readonly Bus _drums = new();
    private readonly Bus _reverb = new();
    private readonly Bus _delay = new();

    public static float[] Render(Score score) => new Synth().RenderCore(score);

    private float[] RenderCore(Score score)
    {
        Parallel.For(0, score.Notes.Count, i => RenderNote(score.Notes[i], i));

        var duck = SidechainCurve(score);
        Parallel.Invoke(
            () => { Echo(_delay); },
            () => { Reverberate(_reverb); });

        var output = new float[Frames * 2];
        for (int i = 0; i < Frames + Tail; i++)
        {
            var gain = duck[i];
            var wet = .35f + .65f * gain;
            var l = _music.L[i] * gain + _drums.L[i] + (_reverb.L[i] + _delay.L[i]) * wet;
            var r = _music.R[i] * gain + _drums.R[i] + (_reverb.R[i] + _delay.R[i]) * wet;

            // Anything still ringing at the end folds back onto the opening, so the loop has no seam.
            var at = i % Frames * 2;
            var level = Arrange(i % Frames / (double)SamplesPerBeat);
            output[at] += l * level;
            output[at + 1] += r * level;
        }

        Master(output);
        return output;
    }

    /// <summary>Mix automation: a quiet opening, near silence before each drop, and a fade back into the loop.</summary>
    private static float Arrange(double beat)
    {
        foreach (var drop in (ReadOnlySpan<int>)[Timeline.NightBar * 4, Timeline.SantaBar * 4])
        {
            var gap = beat - (drop - 1);
            if (gap is >= 0 and < 1)
            {
                return .78f * (float)Math.Exp(-gap * 11);
            }
        }

        var bar = beat / 4;
        return bar switch
        {
            < Timeline.MorphBar => .40f + .10f * (float)(bar / Timeline.MorphBar),
            < Timeline.NightBar => .50f + .28f * (float)((bar - Timeline.MorphBar) / 8),
            >= Timeline.FinaleBar + 8 => .82f - .42f * (float)((bar - Timeline.FinaleBar - 8) / 8),
            >= Timeline.FinaleBar => .82f,
            _ => 1,
        };
    }

    private void RenderNote(Note note, int seed)
    {
        var start = (int)Math.Round(note.Beat * SamplesPerBeat);
        var held = (int)(note.Length * SamplesPerBeat);
        var f = 440f * MathF.Pow(2, (note.Midi - 69) / 12f);
        var v = note.Velocity;
        var rng = new Random(seed * 7919 + 17);

        switch (note.Voice)
        {
            case Voice.MusicBox:
                Mix(start, Rate * 2, (l, r) => Struck(l, r, f, v * .30f, [1, 2.0f, 4.02f, 6.27f], [1, .28f, .20f, .10f], .62f, rng), _music, 1, .34f, .18f);
                break;
            case Voice.Bell:
                Mix(start, Rate * 2, (l, r) => Struck(l, r, f, v * .17f, [1, 2.76f, 5.40f, 8.93f], [1, .42f, .22f, .08f], .50f, rng), _music, 1, .42f, .22f);
                break;
            case Voice.Lead:
                Mix(start, held + Rate / 6, (l, r) => Lead(l, r, f, v * .20f, held), _music, 1, .26f, .24f);
                break;
            case Voice.Pluck:
                Mix(start, Math.Max(held, Rate / 5) + Rate / 4, (l, r) => Pluck(l, r, f, v * .26f), _music, 1, .24f, .22f);
                break;
            case Voice.Chord:
                Mix(start, held + Rate / 12, (l, r) => SuperSaw(l, r, f, v * .062f, held, rng, 900, 7600, .012f, .07f), _music, 1, .22f, 0);
                break;
            case Voice.Pad:
                Mix(start, held + Rate / 2, (l, r) => SuperSaw(l, r, f, v * .040f, held, rng, 500, 1500 + 2600 * v, .35f, .45f), _music, 1, .4f, 0);
                break;
            case Voice.Sub:
                Mix(start, held + Rate / 50, (l, r) => Sub(l, r, f, v * .40f, held), _music, 1, 0, 0);
                break;
            case Voice.Kick:
                Mix(start, Rate * 2 / 5, (l, r) => Kick(l, r, v * .78f), _drums, 1, 0, 0);
                break;
            case Voice.Snare:
                Mix(start, Rate / 4, (l, r) => Snare(l, r, v * .42f, rng), _drums, 1, .16f, 0);
                break;
            case Voice.Clap:
                Mix(start, Rate / 3, (l, r) => Clap(l, r, v * .52f, rng), _drums, 1, .26f, 0);
                break;
            case Voice.Hat:
                Mix(start, Rate / 14, (l, r) => Hat(l, r, v * .20f, .018f, rng), _drums, 1, 0, 0);
                break;
            case Voice.OpenHat:
                Mix(start, Rate / 3, (l, r) => Hat(l, r, v * .17f, .09f, rng), _drums, 1, .05f, 0);
                break;
            case Voice.Sleigh:
                Mix(start, Rate / 3, (l, r) => Sleigh(l, r, v * .20f, rng), _drums, 1, .22f, 0);
                break;
            case Voice.Riser:
                Mix(start, held, (l, r) => Riser(l, r, f, v * .22f, rng), _drums, 1, .28f, 0);
                break;
            case Voice.Impact:
                Mix(start, held, (l, r) => Impact(l, r, v * .62f, rng), _drums, 1, .34f, 0);
                break;
            case Voice.Crash:
                Mix(start, held, (l, r) => Hat(l, r, v * .20f, .75f, rng), _drums, 1, .2f, 0);
                break;
            case Voice.Crackle:
                Mix(start, held, (l, r) => Crackle(l, r, v * .05f, rng), _drums, 1, 0, 0);
                break;
        }
    }

    private delegate void Generator(Span<float> left, Span<float> right);

    private void Mix(int start, int length, Generator generate, Bus bus, float dry, float reverb, float delay)
    {
        length = Math.Min(length, Frames + Tail - start);
        var l = new float[length];
        var r = new float[length];
        generate(l, r);
        bus.Add(start, l, r, dry);
        if (reverb > 0)
        {
            _reverb.Add(start, l, r, reverb);
        }

        if (delay > 0)
        {
            _delay.Add(start, l, r, delay);
        }
    }

    // ---- Tuned voices -------------------------------------------------------------------------

    private static void Struck(Span<float> l, Span<float> r, float f, float gain, float[] ratios, float[] levels, float decay, Random rng)
    {
        var pan = .5f + ((float)rng.NextDouble() - .5f) * .5f;
        for (int p = 0; p < ratios.Length; p++)
        {
            var step = Tau * f * ratios[p] / Rate;
            if (step > MathF.PI * .9f)
            {
                continue;
            }

            var tau = decay * Rate / (1 + p * 1.1f) * MathF.Pow(660 / MathF.Max(f, 200), .35f);
            var fade = MathF.Exp(-1 / tau);
            var env = gain * levels[p];
            var phase = 0f;
            for (int i = 0; i < l.Length; i++)
            {
                var s = MathF.Sin(phase) * env * Math.Min(1, i / 40f);
                l[i] += s * (1 - pan) * 1.4f;
                r[i] += s * pan * 1.4f;
                env *= fade;
                phase += step;
                if (phase > Tau)
                {
                    phase -= Tau;
                }
            }
        }
    }

    private static void Lead(Span<float> l, Span<float> r, float f, float gain, int held)
    {
        Span<float> phases = [0, .31f, .67f];
        Span<float> detune = [1, 1.006f, .994f];
        var sine = 0f;
        var fl = new Filter();
        var fr = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            var vibrato = 1 + .0045f * MathF.Sin(Tau * 5.6f * t) * Math.Min(1, t * 3);
            var scoop = 1 - .035f * MathF.Exp(-t * 55);
            var step = f * vibrato * scoop / Rate;
            var a = Saw(ref phases[0], step * detune[0]);
            var b = Saw(ref phases[1], step * detune[1]);
            var c = Saw(ref phases[2], step * detune[2]);
            sine += step;
            sine -= MathF.Floor(sine);
            var body = MathF.Sin(Tau * sine) * .8f;
            var cutoff = 2400 + 4200 * MathF.Exp(-t * 5);
            var env = Gate(i, held, Rate * .008f, Rate * .12f) * (.72f + .28f * MathF.Exp(-t * 6));
            l[i] = fl.Low((a + b) * .5f + body, cutoff, .9f) * gain * env;
            r[i] = fr.Low((a + c) * .5f + body, cutoff, .9f) * gain * env;
        }
    }

    private static void Pluck(Span<float> l, Span<float> r, float f, float gain)
    {
        float p1 = 0, p2 = .4f, sq = 0;
        var fl = new Filter();
        var fr = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            var step = f / Rate;
            var a = Saw(ref p1, step * 1.004f);
            var b = Saw(ref p2, step * .996f);
            sq += step;
            sq -= MathF.Floor(sq);
            var body = MathF.Sin(Tau * sq);
            var cutoff = 500 + 6500 * MathF.Exp(-t * 17);
            var env = MathF.Exp(-t * 6.5f) * Math.Min(1, i / 60f) * Math.Min(1, (l.Length - i) / 800f);
            l[i] = fl.Low(a * .8f + body * .6f, cutoff, .8f) * gain * env;
            r[i] = fr.Low(b * .8f + body * .6f, cutoff, .8f) * gain * env;
        }
    }

    private static void SuperSaw(Span<float> l, Span<float> r, float f, float gain, int held, Random rng, float low, float high, float attack, float release)
    {
        const int count = 7;
        Span<float> phases = stackalloc float[count];
        Span<float> steps = stackalloc float[count];
        for (int i = 0; i < count; i++)
        {
            phases[i] = (float)rng.NextDouble();
            steps[i] = f / Rate * (1 + (i - 3) * .0042f);
        }

        var fl = new Filter();
        var fr = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            float a = 0, b = 0;
            for (int v = 0; v < count; v++)
            {
                var s = Saw(ref phases[v], steps[v]);
                var pan = v / (count - 1f);
                a += s * (1 - pan);
                b += s * pan;
            }

            var t = i / (float)Rate;
            var env = Gate(i, held, attack * Rate, release * Rate);
            var cutoff = low + (high - low) * env * (.55f + .45f * MathF.Exp(-t * 4));
            l[i] = fl.Low(a, cutoff, .8f) * gain * env;
            r[i] = fr.Low(b, cutoff, .8f) * gain * env;
        }
    }

    private static void Sub(Span<float> l, Span<float> r, float f, float gain, int held)
    {
        var phase = 0f;
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            phase += f * (1 + .6f * MathF.Exp(-t * 45)) / Rate;
            phase -= MathF.Floor(phase);

            // Gentle saturation adds harmonics so the bass is still audible on laptop speakers.
            var s = MathF.Tanh(MathF.Sin(Tau * phase) * 2.1f) + .18f * MathF.Sin(Tau * 2 * phase);
            l[i] = r[i] = s * gain * Gate(i, held, 130, 700) * (.75f + .25f * MathF.Exp(-t * 3));
        }
    }

    // ---- Drums and effects --------------------------------------------------------------------

    private static void Kick(Span<float> l, Span<float> r, float gain)
    {
        var phase = 0f;
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            phase += (46 + 150 * MathF.Exp(-t * 34) + 700 * MathF.Exp(-t * 320)) / Rate;
            var s = MathF.Tanh(MathF.Sin(Tau * phase) * 1.7f) * MathF.Exp(-t * 9) * Math.Min(1, i / 20f);
            l[i] = r[i] = s * gain * Math.Min(1, (l.Length - i) / 600f);
        }
    }

    private static void Snare(Span<float> l, Span<float> r, float gain, Random rng)
    {
        var hl = new Filter();
        var hr = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            var tone = MathF.Sin(Tau * (185 * t + 5 * (1 - MathF.Exp(-t * 60)))) * MathF.Exp(-t * 24) * .8f;
            var env = MathF.Exp(-t * 17);
            l[i] = (tone + hl.High(Noise(rng), 1400, .8f) * env * .75f) * gain;
            r[i] = (tone + hr.High(Noise(rng), 1400, .8f) * env * .75f) * gain;
        }
    }

    private static void Clap(Span<float> l, Span<float> r, float gain, Random rng)
    {
        var bl = new Filter();
        var br = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            var burst = t < .033f ? MathF.Exp(-(t % .011f) * 190) : MathF.Exp(-(t - .033f) * 15);
            var body = MathF.Sin(Tau * 200 * t) * MathF.Exp(-t * 30) * .5f;
            l[i] = (bl.Band(Noise(rng), 1700, .9f) * burst * 1.3f + body) * gain;
            r[i] = (br.Band(Noise(rng), 1900, .9f) * burst * 1.3f + body) * gain;
        }
    }

    private static void Hat(Span<float> l, Span<float> r, float gain, float decay, Random rng)
    {
        var hl = new Filter();
        var hr = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var env = MathF.Exp(-i / (decay * Rate)) * Math.Min(1, (l.Length - i) / 300f);
            l[i] = hl.High(Noise(rng), 7800, .8f) * gain * env;
            r[i] = hr.High(Noise(rng), 8200, .8f) * gain * env;
        }
    }

    private static void Sleigh(Span<float> l, Span<float> r, float gain, Random rng)
    {
        Span<float> partials = [5210, 6330, 7490, 8840];
        var bl = new Filter();
        var br = new Filter();
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            var ring = 0f;
            foreach (var p in partials)
            {
                ring += MathF.Sin(Tau * p * t);
            }

            var env = MathF.Exp(-t * 20) * Math.Min(1, i / 90f);
            l[i] = (ring * .16f + bl.Band(Noise(rng), 6800, 1.6f)) * env * gain;
            r[i] = (ring * .16f + br.Band(Noise(rng), 7600, 1.6f)) * env * gain;
        }
    }

    private static void Riser(Span<float> l, Span<float> r, float f, float gain, Random rng)
    {
        var bl = new Filter();
        var br = new Filter();
        float p1 = 0, p2 = .5f;
        for (int i = 0; i < l.Length; i++)
        {
            var x = i / (float)l.Length;
            var cutoff = 300 * MathF.Pow(34, x);
            var step = f * MathF.Pow(2, x * 2) / Rate;
            var tone = .3f * x;
            var env = x * x * Math.Min(1, (l.Length - i) / 200f);
            l[i] = (bl.Band(Noise(rng), cutoff, 1.8f) + Saw(ref p1, step) * tone) * env * gain;
            r[i] = (br.Band(Noise(rng), cutoff * 1.08f, 1.8f) + Saw(ref p2, step * 1.01f) * tone) * env * gain;
        }
    }

    private static void Impact(Span<float> l, Span<float> r, float gain, Random rng)
    {
        var fl = new Filter();
        var fr = new Filter();
        var phase = 0f;
        for (int i = 0; i < l.Length; i++)
        {
            var t = i / (float)Rate;
            phase += (34 + 62 * MathF.Exp(-t * 5)) / Rate;
            var boom = MathF.Sin(Tau * phase) * MathF.Exp(-t * 2.2f);
            var cutoff = 260 + 6000 * MathF.Exp(-t * 6);
            var env = MathF.Exp(-t * 3.4f) * .55f;
            l[i] = (boom + fl.Low(Noise(rng), cutoff, .7f) * env) * gain;
            r[i] = (boom + fr.Low(Noise(rng), cutoff, .7f) * env) * gain;
        }
    }

    private static void Crackle(Span<float> l, Span<float> r, float gain, Random rng)
    {
        var hiss = new Filter();
        float pop = 0, side = .5f;
        for (int i = 0; i < l.Length; i++)
        {
            if (rng.NextDouble() < 9.0 / Rate)
            {
                pop = .4f + (float)rng.NextDouble();
                side = (float)rng.NextDouble();
            }

            pop *= .93f;
            var fade = Math.Min(1, Math.Min(i, l.Length - i) / (Rate * 1.5f));
            var n = hiss.Band(Noise(rng), 3200, .6f) * .05f;
            l[i] = (n + pop * (1 - side)) * gain * fade;
            r[i] = (n + pop * side) * gain * fade;
        }
    }

    // ---- Effects and mastering ----------------------------------------------------------------

    /// <summary>The pumping gain that makes room for each kick.</summary>
    private static float[] SidechainCurve(Score score)
    {
        var curve = new float[Frames + Tail];
        Array.Fill(curve, 1f);
        const int length = SamplesPerBeat * 9 / 10;
        foreach (var kick in score.Notes)
        {
            if (kick.Voice != Voice.Kick)
            {
                continue;
            }

            var start = (int)Math.Round(kick.Beat * SamplesPerBeat);
            var depth = .82f * Math.Min(1, kick.Velocity);
            for (int i = 0; i < length && start + i < curve.Length; i++)
            {
                var x = i / (float)length;
                curve[start + i] = Math.Min(curve[start + i], 1 - depth * MathF.Pow(1 - x, 1.8f) * Math.Min(1, i / 90f));
            }
        }

        return curve;
    }

    /// <summary>Dotted-eighth ping-pong delay.</summary>
    private static void Echo(Bus bus)
    {
        const int offset = SamplesPerBeat * 3 / 4;
        for (int i = offset; i < bus.L.Length; i++)
        {
            var l = bus.L[i];
            bus.L[i] += bus.R[i - offset] * .46f;
            bus.R[i] = bus.R[i] * .6f + (l + bus.L[i - offset]) * .42f;
        }
    }

    private static void Reverberate(Bus bus)
    {
        Parallel.Invoke(() => bus.L = Channel(bus.L, 0), () => bus.R = Channel(bus.R, 23));

        static float[] Channel(float[] input, int spread)
        {
            int[] combs = [1557, 1617, 1491, 1422, 1277, 1356, 1188, 1116];
            int[] allpasses = [556, 441, 341, 225];
            var output = new float[input.Length];
            foreach (var size in combs)
            {
                var buffer = new float[size + spread];
                float damp = 0;
                int at = 0;
                for (int i = 0; i < input.Length; i++)
                {
                    var echo = buffer[at];
                    damp = echo * .72f + damp * .28f;
                    buffer[at] = input[i] * .11f + damp * .875f + 1e-20f;
                    output[i] += echo;
                    if (++at == buffer.Length)
                    {
                        at = 0;
                    }
                }
            }

            foreach (var size in allpasses)
            {
                var buffer = new float[size + spread];
                int at = 0;
                for (int i = 0; i < output.Length; i++)
                {
                    var echo = buffer[at];
                    var x = output[i];
                    output[i] = echo - x;
                    buffer[at] = x + echo * .5f;
                    if (++at == buffer.Length)
                    {
                        at = 0;
                    }
                }
            }

            return output;
        }
    }

    private static void Master(float[] samples)
    {
        const float drive = 1.25f;
        var peak = 0f;
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] = MathF.Tanh(samples[i] * drive);
            peak = Math.Max(peak, Math.Abs(samples[i]));
        }

        var gain = .94f / Math.Max(peak, .01f);
        for (int i = 0; i < samples.Length; i++)
        {
            samples[i] *= gain;
        }
    }

    // ---- Building blocks ----------------------------------------------------------------------

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Noise(Random rng) => rng.NextSingle() * 2 - 1;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Gate(int i, int held, float attack, float release)
    {
        var up = Math.Min(1, i / Math.Max(attack, 1));
        return i < held ? up : up * Math.Max(0, 1 - (i - held) / release);
    }

    /// <summary>A sawtooth with its step smoothed (polyBLEP) to avoid harsh aliasing.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static float Saw(ref float phase, float step)
    {
        phase += step;
        if (phase >= 1)
        {
            phase -= 1;
        }

        var value = 2 * phase - 1;
        if (phase < step)
        {
            var x = phase / step;
            value -= x + x - x * x - 1;
        }
        else if (phase > 1 - step)
        {
            var x = (phase - 1) / step;
            value -= x * x + x + x + 1;
        }

        return value;
    }

    /// <summary>A state-variable filter that stays stable while its cutoff moves.</summary>
    private struct Filter
    {
        private float _a, _b;

        public float Low(float x, float cutoff, float q) => Run(x, cutoff, q).Low;

        public float Band(float x, float cutoff, float q) => Run(x, cutoff, q).Band;

        public float High(float x, float cutoff, float q)
        {
            var (low, band) = Run(x, cutoff, q);
            return x - band / q - low;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private (float Low, float Band) Run(float x, float cutoff, float q)
        {
            var g = MathF.Tan(MathF.PI * Math.Min(cutoff, Rate * .45f) / Rate);
            var k = 1 / q;
            var h = 1 / (1 + g * (g + k));
            var v3 = x - _b;
            var band = h * (_a + g * v3);
            var low = _b + g * band;
            _a = 2 * band - _a;
            _b = 2 * low - _b;
            return (low, band);
        }
    }

    private sealed class Bus
    {
        private readonly Lock _gate = new();

        public float[] L = new float[Frames + Tail];
        public float[] R = new float[Frames + Tail];

        public void Add(int start, float[] l, float[] r, float gain)
        {
            lock (_gate)
            {
                for (int i = 0; i < l.Length; i++)
                {
                    L[start + i] += l[i] * gain;
                    R[start + i] += r[i] * gain;
                }
            }
        }
    }
}
