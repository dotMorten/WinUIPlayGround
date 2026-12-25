using System.Globalization;

namespace WinUIXMas.Film;

/// <summary>Command-line switches for jumping straight to a moment: --bar 30 --paused --muted.</summary>
public sealed record LaunchOptions(double StartBar, bool Paused, bool Muted)
{
    public static LaunchOptions Current { get; } = Parse(Environment.GetCommandLineArgs());

    private static LaunchOptions Parse(string[] args)
    {
        var at = Array.IndexOf(args, "--bar");
        var bar = at >= 0 && at + 1 < args.Length && double.TryParse(args[at + 1], CultureInfo.InvariantCulture, out var value) ? value : 0;
        return new LaunchOptions(Math.Clamp(bar, 0, Timeline.EndBar), args.Contains("--paused"), args.Contains("--muted"));
    }
}
