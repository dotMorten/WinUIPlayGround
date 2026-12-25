using System.Diagnostics;

namespace WinUIXMas.Film;

/// <summary>
/// The single source of film time. It runs on a high-resolution timer for smooth motion and is
/// steered towards the audio position, so picture and sound cannot drift apart.
/// Safe to read from any thread.
/// </summary>
public sealed class FilmClock
{
    private readonly Lock _gate = new();
    private readonly Stopwatch _watch = new();
    private double _origin;
    private int _version;

    public event Action? Changed;

    public bool IsPlaying
    {
        get
        {
            lock (_gate)
            {
                return _watch.IsRunning;
            }
        }
    }

    public double Now
    {
        get
        {
            lock (_gate)
            {
                return Wrap(_origin + _watch.Elapsed.TotalSeconds);
            }
        }
    }

    /// <summary>Changes with every play, pause and seek, so late audio callbacks can be recognized.</summary>
    public int Version
    {
        get
        {
            lock (_gate)
            {
                return _version;
            }
        }
    }

    public void Play()
    {
        lock (_gate)
        {
            _version++;
            _watch.Start();
        }

        Changed?.Invoke();
    }

    public void Pause()
    {
        lock (_gate)
        {
            _version++;
            _watch.Stop();
        }

        Changed?.Invoke();
    }

    public void Seek(double seconds)
    {
        lock (_gate)
        {
            _version++;
            _origin = Wrap(seconds);
            if (_watch.IsRunning)
            {
                _watch.Restart();
            }
            else
            {
                _watch.Reset();
            }
        }

        Changed?.Invoke();
    }

    /// <summary>
    /// Nudges film time towards what the listener is hearing right now. Ignored when paused, or when the
    /// clock has been played, paused or moved since <paramref name="version"/>.
    /// </summary>
    public void SteerTowards(double audible, int version)
    {
        lock (_gate)
        {
            if (!_watch.IsRunning || version != _version)
            {
                return;
            }

            var error = Wrap(audible) - Wrap(_origin + _watch.Elapsed.TotalSeconds);
            if (error > Timeline.Duration / 2)
            {
                error -= Timeline.Duration;
            }
            else if (error < -Timeline.Duration / 2)
            {
                error += Timeline.Duration;
            }

            _origin += Math.Abs(error) > .12 ? error : error * .02;
        }
    }

    private static double Wrap(double t)
    {
        t %= Timeline.Duration;
        return t < 0 ? t + Timeline.Duration : t;
    }
}
