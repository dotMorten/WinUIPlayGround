using System.Runtime.InteropServices;
using Windows.Media;
using Windows.Media.Audio;
using Windows.Media.MediaProperties;
using Windows.Media.Render;
using WinRT;
using WinUIXMas.Film;

namespace WinUIXMas.Audio;

/// <summary>Streams the rendered remix in a sample-accurate loop and keeps the film clock on it.</summary>
public sealed partial class MusicPlayer : IDisposable
{
    private static readonly Guid BufferByteAccess = new("5B0D3235-4DBA-4D44-865E-8F1D0E4FD04D");

    private readonly FilmClock _clock;
    private readonly float[] _samples;
    private readonly int _frames;
    private AudioGraph? _graph;
    private AudioFrameInputNode? _input;
    private AudioDeviceOutputNode? _output;
    private readonly Lock _gate = new();
    private int _cursor;
    private int _version;
    private bool _muted;

    private MusicPlayer(FilmClock clock, float[] samples)
    {
        _clock = clock;
        _samples = samples;
        _frames = samples.Length / 2;
        _clock.Changed += OnClockChanged;
    }

    public bool IsMuted
    {
        get => _muted;
        set
        {
            _muted = value;
            if (_output is not null)
            {
                _output.OutgoingGain = value ? 0 : 1;
            }
        }
    }

    /// <summary>Prepares playback. Without an audio device the film still runs, silently, on its own clock.</summary>
    public static async Task<MusicPlayer> CreateAsync(FilmClock clock, float[] samples)
    {
        var player = new MusicPlayer(clock, samples);
        try
        {
            await player.OpenAsync();
        }
        catch (Exception e) when (e is COMException or InvalidOperationException or UnauthorizedAccessException)
        {
            player.Close();
        }

        return player;
    }

    public void Dispose()
    {
        _clock.Changed -= OnClockChanged;
        Close();
    }

    private async Task OpenAsync()
    {
        var created = await AudioGraph.CreateAsync(new AudioGraphSettings(AudioRenderCategory.Media));
        if (created.Status != AudioGraphCreationStatus.Success)
        {
            throw new InvalidOperationException($"No audio graph: {created.Status}");
        }

        _graph = created.Graph;
        var output = await _graph.CreateDeviceOutputNodeAsync();
        if (output.Status != AudioDeviceNodeCreationStatus.Success)
        {
            throw new InvalidOperationException($"No audio output: {output.Status}");
        }

        _output = output.DeviceOutputNode;
        _output.OutgoingGain = _muted ? 0 : 1;

        var format = AudioEncodingProperties.CreatePcm(Synth.Rate, 2, 32);
        format.Subtype = MediaEncodingSubtypes.Float;
        _input = _graph.CreateFrameInputNode(format);
        _input.Stop();
        _input.AddOutgoingConnection(_output);
        _input.QuantumStarted += OnQuantumStarted;
        _graph.Start();
        OnClockChanged();
    }

    private void Close()
    {
        _input?.Dispose();
        _output?.Dispose();
        _graph?.Dispose();
        (_input, _output, _graph) = (null, null, null);
    }

    private void OnClockChanged()
    {
        if (_input is null)
        {
            return;
        }

        _input.Stop();
        _input.DiscardQueuedFrames();
        lock (_gate)
        {
            _version = _clock.Version;
            _cursor = (int)(_clock.Now * Synth.Rate) % _frames;
        }

        if (_clock.IsPlaying)
        {
            _input.Start();
        }
    }

    private unsafe void OnQuantumStarted(AudioFrameInputNode sender, FrameInputNodeQuantumStartedEventArgs args)
    {
        var count = args.RequiredSamples;
        if (count <= 0)
        {
            return;
        }

        var frame = new AudioFrame((uint)(count * 2 * sizeof(float)));
        int cursor;
        int version;
        lock (_gate)
        {
            (cursor, version) = (_cursor, _version);
            _cursor = (cursor + count) % _frames;
        }

        using (var buffer = frame.LockBuffer(AudioBufferAccessMode.Write))
        using (var reference = buffer.CreateReference())
        {
            var target = new Span<float>(DataOf(reference), count * 2);
            var first = Math.Min(count, _frames - cursor);
            _samples.AsSpan(cursor * 2, first * 2).CopyTo(target);
            _samples.AsSpan(0, (count - first) * 2).CopyTo(target[(first * 2)..]);
        }

        sender.AddFrame(frame);

        var latency = _graph is { } graph ? graph.LatencyInSamples / (double)graph.EncodingProperties.SampleRate : 0;
        _clock.SteerTowards(cursor / (double)Synth.Rate - latency, version);
    }

    private static unsafe void* DataOf(Windows.Foundation.IMemoryBufferReference reference)
    {
        var unknown = ((IWinRTObject)reference).NativeObject.ThisPtr;
        Marshal.ThrowExceptionForHR(Marshal.QueryInterface(unknown, in BufferByteAccess, out var access));
        try
        {
            byte* data;
            uint capacity;
            var getBuffer = (delegate* unmanaged[Stdcall]<nint, byte**, uint*, int>)(*(void***)access)[3];
            Marshal.ThrowExceptionForHR(getBuffer(access, &data, &capacity));
            return data;
        }
        finally
        {
            Marshal.Release(access);
        }
    }
}
