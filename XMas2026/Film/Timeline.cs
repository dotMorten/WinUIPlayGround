namespace WinUIXMas.Film;

/// <summary>The film's bar grid. Every act starts on a bar line so cuts always land on the music.</summary>
public static class Timeline
{
    public const double Bpm = 140;
    public const double SecondsPerBeat = 60 / Bpm;
    public const double SecondsPerBar = SecondsPerBeat * 4;

    public const int TypingBar = 0;
    public const int MorphBar = 16;
    public const int NightBar = 24;
    public const int WorkshopBar = 40;
    public const int MandalaBar = 45;
    public const int ChartBar = 49;
    public const int LightsBar = 54;
    public const int TunnelBar = 60;
    public const int SantaBar = 64;
    public const int FinaleBar = 80;
    public const int EndBar = 96;

    public const double Duration = EndBar * SecondsPerBar;

    public static readonly (int Bar, string Name)[] Acts =
    [
        (TypingBar, "Blank page"),
        (MorphBar, "XAML to XMAS"),
        (NightBar, "The night"),
        (WorkshopBar, "Elf workshop"),
        (SantaBar, "Santa's flight"),
        (FinaleBar, "Finale"),
    ];

    public static double Bars(double seconds) => seconds / SecondsPerBar;

    public static double Seconds(double bars) => bars * SecondsPerBar;

    public static int ActAt(double seconds)
    {
        var bar = Bars(seconds) + 1e-6;
        for (int i = Acts.Length - 1; i > 0; i--)
        {
            if (bar >= Acts[i].Bar)
            {
                return i;
            }
        }

        return 0;
    }
}

public static class Ease
{
    public static float Clamp01(double x) => (float)Math.Clamp(x, 0, 1);

    /// <summary>Progress of <paramref name="t"/> through [from, to], clamped to 0..1.</summary>
    public static float Span(double t, double from, double to) => Clamp01((t - from) / (to - from));

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static float Smooth(float x) => x * x * (3 - 2 * x);

    public static float InOut(float x) => x < .5f ? 4 * x * x * x : 1 - MathF.Pow(-2 * x + 2, 3) / 2;

    public static float Out(float x) => 1 - MathF.Pow(1 - x, 3);

    public static float In(float x) => x * x * x;

    public static float OutBack(float x, float overshoot = 1.7f)
    {
        var y = x - 1;
        return 1 + (overshoot + 1) * y * y * y + overshoot * y * y;
    }

    public static float OutElastic(float x) =>
        x <= 0 ? 0 : x >= 1 ? 1 : MathF.Pow(2, -10 * x) * MathF.Sin((x * 10 - .75f) * (2 * MathF.PI / 3)) + 1;

    /// <summary>Rises from 0 to 1 at the start of a window and falls back at its end.</summary>
    public static float Window(double t, double from, double to, double fade) =>
        Math.Min(Smooth(Span(t, from, from + fade)), 1 - Smooth(Span(t, to - fade, to)));
}
