using Microsoft.Graphics.Canvas;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.ViewManagement;
using WinUIXMas.Audio;
using WinUIXMas.Film;
using WinUIXMas.World;

namespace WinUIXMas;

/// <summary>The film: a Win2D world, a XAML stage in front of it, and falling snow over everything.</summary>
public sealed partial class MainPage : Page
{
    /// <summary>A finished, calm picture for people who have turned animations off in Windows.</summary>
    private const double StillBar = Timeline.FinaleBar + 9;

    private readonly FilmClock _clock = new();
    private readonly Score _score = new();
    private readonly Microsoft.UI.Dispatching.DispatcherQueueTimer _hideTimer;
    private volatile WorldRenderer? _world;
    private volatile FrontRenderer? _front;
    private MusicPlayer? _music;
    private bool _updatingScrubber;
    private bool _ready;

    public MainPage()
    {
        InitializeComponent();
        _hideTimer = DispatcherQueue.CreateTimer();
        _hideTimer.Interval = TimeSpan.FromSeconds(2.5);
        _hideTimer.IsRepeating = false;
        _hideTimer.Tick += (_, _) => HideControls();
        Workshop.Touched += HoldForViewer;
        Card.Touched += HoldForViewer;
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        var bakeScale = (float)Math.Clamp(XamlRoot.RasterizationScale, 1, 1.5);
        var music = Task.Run(() => Synth.Render(_score));
        CompositionTarget.Rendering += (_, _) => UpdateStage(_clock.Now);

        // The scenery finishes painting behind the opening act, long before it is needed.
        var painting = Task.Run(() =>
        {
            var art = new Art(CanvasDevice.GetSharedDevice(), bakeScale);
            byte[] Shader(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "World", name));
            _world = new WorldRenderer(art, _score, Shader("Sky.cso"), Shader("Tunnel.cso"));
            _front = new FrontRenderer(art, _score);
        });

        _music = await MusicPlayer.CreateAsync(_clock, await music);
        var options = LaunchOptions.Current;
        SetMuted(options.Muted);

        var still = !new UISettings().AnimationsEnabled && options.StartBar == 0;
        var start = still ? StillBar : options.StartBar;
        if (start >= Timeline.MorphBar)
        {
            await painting;
        }

        _clock.Changed += () => DispatcherQueue.TryEnqueue(ShowPlayState);
        _clock.Seek(Timeline.Seconds(start));
        if (!options.Paused && !still)
        {
            _clock.Play();
        }

        _ready = true;
        ShowPlayState();
        await painting;
    }

    private void UpdateStage(double t)
    {
        // Someone who skips ahead before the scenery is painted waits on the blank page.
        var bar = Timeline.Bars(t);
        Back.Render((ds, size) => _world?.Draw(ds, size, t));
        Front.Render((ds, size) => _front?.Draw(ds, size, t));
        var blank = bar is < Timeline.NightBar or > Timeline.EndBar - .3 || _world is null;
        BlankPage.Visibility = blank ? Visibility.Visible : Visibility.Collapsed;
        Editor.Update(bar);
        Word.Update(bar);
        Workshop.Update(bar);
        Card.Update(bar);
        Punchline.Opacity = Ease.Window(bar, Timeline.MorphBar + 5.7, Timeline.MorphBar + 7.7, .3);
        App.Window?.UseDarkTitleBar(!blank);

        _updatingScrubber = true;
        Scrubber.Value = bar;
        _updatingScrubber = false;
    }

    // ---- Player controls ----------------------------------------------------------------------

    private void OnScrubbed(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (!_updatingScrubber && _ready)
        {
            _clock.Seek(Timeline.Seconds(e.NewValue));
        }
    }

    private void OnShortcut(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        switch (sender.Key)
        {
            case VirtualKey.Space:
                TogglePlay();
                break;
            case VirtualKey.Left:
                Skip(-1);
                break;
            case VirtualKey.Right:
                Skip(1);
                break;
            case VirtualKey.M:
                SetMuted(!(_music?.IsMuted ?? false));
                break;
            case VirtualKey.F11:
                App.Window?.ToggleFullScreen();
                break;
            case VirtualKey.Escape:
                args.Handled = App.Window?.LeaveFullScreen() ?? false;
                break;
        }
    }

    private void OnPlayPause(object sender, RoutedEventArgs e) => TogglePlay();

    private void OnPrevious(object sender, RoutedEventArgs e) => Skip(-1);

    private void OnNext(object sender, RoutedEventArgs e) => Skip(1);

    private void OnMute(object sender, RoutedEventArgs e) => SetMuted(!(_music?.IsMuted ?? false));

    private void OnFullScreen(object sender, RoutedEventArgs e) => App.Window?.ToggleFullScreen();

    private void TogglePlay()
    {
        if (!_ready)
        {
            return;
        }

        if (_clock.IsPlaying)
        {
            _clock.Pause();
        }
        else
        {
            _clock.Play();
        }
    }

    /// <summary>Someone is using a control on stage, so the film waits for them to press play.</summary>
    private void HoldForViewer()
    {
        if (_ready && _clock.IsPlaying)
        {
            _clock.Pause();
        }

        ShowControls();
    }

    private void Skip(int direction)
    {
        if (!_ready)
        {
            return;
        }

        // Going back shortly after an act starts means the act before it.
        var now = _clock.Now;
        var act = Timeline.ActAt(now);
        var into = now - Timeline.Seconds(Timeline.Acts[act].Bar);
        var target = direction > 0 ? act + 1 : into > 2 ? act : act - 1;
        var count = Timeline.Acts.Length;
        _clock.Seek(Timeline.Seconds(Timeline.Acts[(target + count) % count].Bar));
    }

    private void SetMuted(bool muted)
    {
        if (_music is not null)
        {
            _music.IsMuted = muted;
        }

        MuteIcon.Glyph = muted ? "\uE74F" : "\uE767";
        AutomationProperties.SetName(MuteButton, muted ? "Unmute" : "Mute");
    }

    private void ShowPlayState()
    {
        PlayIcon.Glyph = _clock.IsPlaying ? "\uE769" : "\uE768";
        AutomationProperties.SetName(PlayButton, _clock.IsPlaying ? "Pause" : "Play");
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e) => ShowControls();

    private void OnControlsFocused(object sender, RoutedEventArgs e) => ShowControls();

    private void ShowControls()
    {
        Controls.Opacity = 1;
        _hideTimer.Stop();
        _hideTimer.Start();
    }

    private void HideControls()
    {
        // Keyboard users keep the controls for as long as focus is on them.
        if (FocusManager.GetFocusedElement(XamlRoot) is Control { FocusState: FocusState.Keyboard })
        {
            _hideTimer.Start();
            return;
        }

        Controls.Opacity = 0;
    }
}
