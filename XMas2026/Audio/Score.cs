using System.Globalization;
using WinUIXMas.Film;

namespace WinUIXMas.Audio;

public enum Voice
{
    MusicBox, Bell, Lead, Pluck, Chord, Pad, Sub,
    Kick, Snare, Clap, Hat, OpenHat, Sleigh, Riser, Impact, Crash, Crackle,
}

/// <summary>One musical event. Beats are absolute from the start of the film.</summary>
public readonly record struct Note(Voice Voice, double Beat, double Length, int Midi, float Velocity)
{
    public double Seconds => Beat * Timeline.SecondsPerBeat;
}

/// <summary>
/// An electronic remix of four public-domain carols, written on one 4/4 grid. Silent Night and
/// We Wish You a Merry Christmas are 3/4 tunes re-phrased into 4/4 so both drops stay on the bar.
/// The same events drive the visuals.
/// </summary>
public sealed class Score
{
    private const string SilentA = "G5:1.5 A5:.5 G5:2 | E5:4 | G5:1.5 A5:.5 G5:2 | E5:4 | D6:2.5 D6:1.5 | B5:4 | C6:2.5 C6:1.5 | G5:4";
    private const string SilentB = "A5:2.5 A5:1.5 | C6:1.5 B5:.5 A5:2 | G5:1.5 A5:.5 G5:2 | E5:4";
    private const string SilentPeace = "D6:2.5 D6:1.5 | F6:1.5 D6:.5 B5:2 | C6:4 | E6:4";
    private const string SilentEnd = "C6:1.5 G5:.5 E5:2 | G5:1.5 F5:.5 D5:2 | C5:4 | C5:4";

    private const string DeckA = "G5:1.5 F5:.5 E5:1 D5:1 | C5:1 D5:1 E5:1 C5:1 | D5:.5 E5:.5 F5:.5 D5:.5 E5:1.5 D5:.5 | C5:1 B4:1 C5:2";
    private const string DeckB = "D5:1.5 E5:.5 F5:1 D5:1 | E5:1.5 F5:.5 G5:1 D5:1 | E5:.5 F#5:.5 G5:1 A5:.5 B5:.5 C6:1 | B5:1 A5:1 G5:2";
    private const string DeckC = "G5:1.5 F5:.5 E5:1 D5:1 | C5:1 D5:1 E5:1 C5:1 | A5:.5 A5:.5 A5:.5 A5:.5 G5:1.5 F5:.5 | E5:1 D5:1 C5:2";

    private const string JingleA = "E5:1 E5:1 E5:2 | E5:1 E5:1 E5:2 | E5:1 G5:1 C5:1.5 D5:.5 | E5:4 | F5:1 F5:1 F5:1.5 F5:.5 | F5:1 E5:1 E5:1 E5:.5 E5:.5";
    private const string JingleEnd1 = "E5:1 D5:1 D5:1 E5:1 | D5:2 G5:2";
    private const string JingleEnd2 = "G5:1 G5:1 F5:1 D5:1 | C5:4";

    private const string Wish = "C5:1 C5:.5 D5:.5 C5:1 B4:1 | A4:1 A4:1 A4:1 A4:1 | D5:1 D5:.5 E5:.5 D5:1 C5:1 | B4:1 G4:1 G4:1 G4:1 | " +
                                "E5:1 E5:.5 F5:.5 E5:1 D5:1 | C5:1 A4:1 G4:1 G4:.5 G4:.5 | A4:1.5 D5:1.5 B4:1 | C5:4";

    private readonly List<Note> _notes = [];
    private readonly Dictionary<Voice, double[]> _times = [];

    public Score()
    {
        BlankPage();
        BuildUp();
        FirstDrop();
        Workshop();
        SecondDrop();
        Finale();

        Notes = _notes.OrderBy(n => n.Beat).ToArray();
        foreach (var group in Notes.GroupBy(n => n.Voice))
        {
            _times[group.Key] = [.. group.Select(n => n.Seconds).Distinct()];
        }

        Melody = [.. Notes.Where(n => n.Voice is Voice.Lead or Voice.MusicBox or Voice.Pluck && n.Midi >= 60 && n.Velocity > .5f)];
    }

    public IReadOnlyList<Note> Notes { get; }

    public Note[] Melody { get; }

    /// <summary>A decaying pulse, 1 at the instant <paramref name="voice"/> last played.</summary>
    public float Pulse(Voice voice, double seconds, double decay = .18)
    {
        if (!_times.TryGetValue(voice, out var times))
        {
            return 0;
        }

        var i = Array.BinarySearch(times, seconds);
        i = i >= 0 ? i : ~i - 1;
        return i < 0 ? 0 : (float)Math.Exp(-(seconds - times[i]) / decay);
    }

    /// <summary>How many times <paramref name="voice"/> has played by the given time.</summary>
    public int CountUntil(Voice voice, double seconds)
    {
        if (!_times.TryGetValue(voice, out var times))
        {
            return 0;
        }

        var i = Array.BinarySearch(times, seconds);
        return i >= 0 ? i + 1 : ~i;
    }

    private void BlankPage()
    {
        const int bar = Timeline.TypingBar;
        Tune(Voice.MusicBox, bar, $"{SilentA} | {SilentB} | {SilentB}", .85f, 0);
        int[][] chords = [C, Am7, C, Am7, G, Em7, Am7, C, F, F, C, Am7, F, Fm6, C, G];
        for (int i = 0; i < 16; i++)
        {
            for (int step = 0; step < 8; step++)
            {
                var note = chords[i][(step * 2 + i) % chords[i].Length];
                Add(Voice.MusicBox, (bar + i) * 4 + step * .5 + (step % 2) * .04, 1, note + 12, step == 0 ? .34f : .2f);
            }

            if (i >= 4)
            {
                Pad(bar + i, 1, chords[i], .18f + .02f * i);
            }

            // A soft lo-fi beat creeps in behind the music box.
            if (i >= 8)
            {
                Drums(bar + i, "x.....x...x.....", "", "........x.......", "..x...x...x...x.", .16f + .025f * (i - 8));
            }
        }

        Add(Voice.Crackle, 0, 64, 0, .5f);
    }

    private void BuildUp()
    {
        const int bar = Timeline.MorphBar;
        Tune(Voice.MusicBox, bar, SilentPeace, .9f, 0);
        Tune(Voice.Pluck, bar, SilentPeace, .55f, 0);
        int[][] chords = [Dm7, G, Am7, F, Dm7, Em7, F, G];
        for (int i = 0; i < 8; i++)
        {
            Pad(bar + i, i == 7 ? .75 : 1, chords[i], .45f + .06f * i);
            for (int s = 0; s < 8 && !(i == 7 && s >= 6); s++)
            {
                Add(Voice.Sleigh, (bar + i) * 4 + s * .5, .3, 0, .22f + .05f * i);
            }
        }

        // Rising arpeggio over the last four bars, stopping for one beat of silence before the drop.
        for (int s = 0; s < 60; s++)
        {
            var chord = chords[4 + s / 16];
            Add(Voice.Pluck, (bar + 4) * 4 + s * .25, .24, chord[s % chord.Length] + 12 + 12 * (s / 32), .3f + .006f * s);
        }

        SnareRoll(bar + 4);
        Add(Voice.Riser, (bar + 2) * 4, 21, 48, .9f);
    }

    private void FirstDrop()
    {
        const int bar = Timeline.NightBar;
        Add(Voice.Impact, bar * 4, 8, 29, 1);
        Add(Voice.Crash, bar * 4, 6, 0, .9f);
        Add(Voice.Crash, (bar + 8) * 4, 5, 0, .6f);

        Tune(Voice.Lead, bar, $"{SilentA} | {SilentPeace} | {SilentEnd}", .8f, 0);
        Tune(Voice.Bell, bar, $"{SilentA} | {SilentPeace} | {SilentEnd}", .5f, 12);

        int[][] chords = [F, Am7, C, Am7, G, Em7, Am7, C, Dm7, G, F, Am7, Am7, G, F, C];
        for (int i = 0; i < 16; i++)
        {
            Stabs(bar + i, chords[i], i % 4 == 3 ? "x..x..x.x.x.xxxx" : "x..x..x...x.x...", .62f);
            Bass(bar + i, chords[i][0], i % 2 == 0 ? "x.........x....." : "x.....x...x.....", .95f);
            var fill = i % 8 == 7;
            Drums(bar + i, i % 2 == 0 ? "x.........x....." : "x.....x...x...x.", fill ? "........x..xx.xx" : "........x.......",
                "........x.......", i % 4 == 3 ? "x.x.x.xxx.x.xxxx" : "x.x.x.x.x.x.x.x.", .95f);
            Bells(bar + i, .3f);
        }
    }

    private void Workshop()
    {
        const int bar = Timeline.WorkshopBar;
        Tune(Voice.Pluck, bar, $"{DeckA} | {DeckA} | {DeckB} | {DeckC} | {DeckA}", .85f, 0);
        Tune(Voice.Bell, bar + 8, $"{DeckB} | {DeckC} | {DeckA}", .4f, 12);
        Add(Voice.Crash, bar * 4, 5, 0, .5f);

        int[][] a = [C, Am7, G, C];
        int[][] b = [G, C, Am7, G];
        int[][] c = [C, Am7, F, C];
        int[][] chords = [.. a, .. a, .. b, .. c, .. a, F, G, Am7, G];
        for (int i = 0; i < 20; i++)
        {
            Stabs(bar + i, chords[i], "..x...x...x..x..", .34f);
            Bass(bar + i, chords[i][0], "x..x..x.x..x..x.", .7f);
            Drums(bar + i, "x...x...x...x...", i % 4 == 3 ? "............x.xx" : "", "....x.......x...", "..x...x...x...x.", i < 4 ? .6f : .8f);
            Bells(bar + i, .24f);
        }

        // Second build-up: the launch countdown.
        for (int i = 20; i < 24; i++)
        {
            Pad(bar + i, i == 23 ? .75 : 1, chords[i], .75f);
        }

        for (int s = 0; s < 60; s++)
        {
            var chord = chords[20 + s / 16];
            Add(Voice.Pluck, (bar + 20) * 4 + s * .25, .24, chord[s % chord.Length] + 12 + 12 * (s / 24), .32f + .007f * s);
        }

        SnareRoll(bar + 20);
        Add(Voice.Riser, (bar + 19) * 4, 19, 50, 1);
    }

    private void SecondDrop()
    {
        const int bar = Timeline.SantaBar;
        var tune = $"{JingleA} | {JingleEnd1} | {JingleA} | {JingleEnd2}";
        Add(Voice.Impact, bar * 4, 8, 29, 1);
        Add(Voice.Crash, bar * 4, 6, 0, 1);
        Add(Voice.Crash, (bar + 8) * 4, 6, 0, .9f);
        Tune(Voice.Lead, bar, tune, .9f, 12);
        Tune(Voice.Bell, bar, tune, .55f, 24);
        Tune(Voice.Pluck, bar + 8, $"{JingleA} | {JingleEnd2}", .5f, 0);

        int[][] chords = [C, Am7, F, C, F, C, Dm7, G, C, Am7, F, C, F, Am7, G, C];
        for (int i = 0; i < 16; i++)
        {
            Stabs(bar + i, chords[i], i % 4 == 3 ? "x..x..xxx.x.xxxx" : "x..x..x.x..x..x.", .72f);
            Bass(bar + i, chords[i][0], i % 2 == 0 ? "x..x....x.x....." : "x..x..x.x.x...x.", 1);
            Drums(bar + i, i % 2 == 0 ? "x.....x...x....." : "x..x..x...x...x.", i % 8 == 7 ? "....x...x.x.xxxx" : "....x.......x...",
                "....x.......x...", "x.xxx.x.x.xxx.x.", 1);
            Bells(bar + i, .36f);
        }
    }

    private void Finale()
    {
        const int bar = Timeline.FinaleBar;
        Add(Voice.Crash, bar * 4, 6, 0, .7f);
        Tune(Voice.Pluck, bar, Wish, .75f, 12);
        Tune(Voice.Bell, bar, Wish, .5f, 24);
        Tune(Voice.MusicBox, bar + 8, Wish, .9f, 12);

        int[][] chords = [C, F, Dm7, G, C, Am7, F, C];
        for (int i = 0; i < 16; i++)
        {
            var chord = chords[i % 8];
            Pad(bar + i, 1, chord, i < 8 ? .5f : .5f - .045f * (i - 8));
            if (i < 8)
            {
                Bass(bar + i, chord[0], "x.......x.......", .7f);
                Drums(bar + i, "x.........x.....", "", "........x.......", "x.x.x.x.x.x.x.x.", .75f - .05f * i);
                Bells(bar + i, .26f);
            }
            else
            {
                for (int s = 0; s < 8; s++)
                {
                    Add(Voice.MusicBox, (bar + i) * 4 + s * .5, 1, chord[(s * 2) % chord.Length] + 12, .24f);
                }
            }
        }

        Add(Voice.Crackle, (bar + 8) * 4, 32, 0, .5f);
    }

    // Chord voicings: root first, then the notes stacked above middle C.
    private static readonly int[] C = [48, 64, 67, 72, 74];
    private static readonly int[] Dm7 = [50, 62, 65, 69, 72];
    private static readonly int[] Em7 = [52, 62, 64, 67, 71];
    private static readonly int[] F = [53, 64, 65, 69, 72];
    private static readonly int[] Fm6 = [53, 62, 65, 68, 72];
    private static readonly int[] G = [55, 62, 67, 69, 71];
    private static readonly int[] Am7 = [57, 64, 67, 69, 72];

    private void Add(Voice voice, double beat, double length, int midi, float velocity) =>
        _notes.Add(new Note(voice, beat, length, midi, velocity));

    private void Tune(Voice voice, int bar, string melody, float velocity, int transpose)
    {
        double beat = bar * 4;
        foreach (var token in melody.Split([' ', '|'], StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = token.Split(':');
            var length = double.Parse(parts[1], CultureInfo.InvariantCulture);
            Add(voice, beat, length, Midi(parts[0]) + transpose, velocity);
            beat += length;
        }
    }

    private static int Midi(string name)
    {
        int[] offsets = [9, 11, 0, 2, 4, 5, 7];
        var sharp = name[1] == '#' ? 1 : 0;
        return offsets[name[0] - 'A'] + sharp + 12 * (name[^1] - '0' + 1);
    }

    private void Pad(int bar, double bars, int[] chord, float velocity)
    {
        foreach (var note in chord.AsSpan(1))
        {
            Add(Voice.Pad, bar * 4, bars * 4, note, velocity);
        }
    }

    private void Stabs(int bar, int[] chord, string pattern, float velocity)
    {
        for (int s = 0; s < 16; s++)
        {
            if (pattern[s] != 'x')
            {
                continue;
            }

            var next = pattern.IndexOf('x', s + 1);
            var length = Math.Min(((next < 0 ? 16 : next) - s) * .25, .9);
            foreach (var note in chord.AsSpan(1))
            {
                Add(Voice.Chord, bar * 4 + s * .25, length, note, velocity * (s == 0 ? 1 : .86f));
            }
        }
    }

    private void Bass(int bar, int root, string pattern, float velocity)
    {
        root = root > 52 ? root - 24 : root - 12;
        for (int s = 0; s < 16; s++)
        {
            if (pattern[s] == 'x')
            {
                var next = pattern.IndexOf('x', s + 1);
                Add(Voice.Sub, bar * 4 + s * .25, ((next < 0 ? 16 : next) - s) * .25, root, velocity);
            }
        }
    }

    private void Drums(int bar, string kick, string snare, string clap, string hat, float velocity)
    {
        void Lane(Voice voice, string pattern, float level)
        {
            for (int s = 0; s < pattern.Length; s++)
            {
                if (pattern[s] == 'x')
                {
                    Add(voice, bar * 4 + s * .25, .5, 0, level * velocity * (s % 4 == 0 ? 1 : .8f));
                }
            }
        }

        Lane(Voice.Kick, kick, 1);
        Lane(Voice.Snare, snare, .8f);
        Lane(Voice.Clap, clap, .9f);
        Lane(Voice.Hat, hat, .5f);
        if (velocity > .7f)
        {
            Add(Voice.OpenHat, bar * 4 + 3.5, .5, 0, .4f * velocity);
        }
    }

    private void Bells(int bar, float velocity)
    {
        for (int s = 0; s < 8; s++)
        {
            Add(Voice.Sleigh, bar * 4 + s * .5, .3, 0, velocity * (s % 2 == 0 ? 1 : .6f));
        }
    }

    /// <summary>Four bars of accelerating snare that leave the final beat silent.</summary>
    private void SnareRoll(int bar)
    {
        double beat = bar * 4;
        var end = beat + 15;
        while (beat < end - 1e-6)
        {
            var into = beat - bar * 4;
            Add(Voice.Snare, beat, .25, 0, .28f + .042f * (float)into);
            if (into < 12 && into % 1 == 0)
            {
                Add(Voice.Kick, beat, .5, 0, .65f);
            }

            beat += into < 4 ? 1 : into < 8 ? .5 : into < 12 ? .25 : .125;
        }
    }
}
