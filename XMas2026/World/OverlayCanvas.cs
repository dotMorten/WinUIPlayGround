using System.Numerics;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.UI.Composition;
using Microsoft.Graphics.DirectX;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Windows.Foundation;

namespace WinUIXMas.World;

/// <summary>
/// A Win2D layer painted onto a Composition visual in the same pass as the XAML around it, so painted and
/// live layers always change on the same frame. A CanvasAnimatedControl draws on its own thread and can lag
/// a frame behind at a cut; in Windows App SDK 2.7.1-experimental it also hides XAML it is placed over.
/// </summary>
public sealed partial class OverlayCanvas : Grid
{
    private readonly SpriteVisual _visual;
    private readonly CompositionGraphicsDevice _graphics;
    private CompositionDrawingSurface? _surface;
    private Size _size;

    public OverlayCanvas()
    {
        IsHitTestVisible = false;
        var compositor = ElementCompositionPreview.GetElementVisual(this).Compositor;
        _graphics = CanvasComposition.CreateCompositionGraphicsDevice(compositor, CanvasDevice.GetSharedDevice());
        _visual = compositor.CreateSpriteVisual();
        _visual.RelativeSizeAdjustment = Vector2.One;
        ElementCompositionPreview.SetElementChildVisual(this, _visual);
    }

    /// <summary>Paints one frame. Sizes are in physical pixels.</summary>
    public void Render(Action<CanvasDrawingSession, Size> paint)
    {
        var scale = XamlRoot?.RasterizationScale ?? 1;
        var size = new Size(Math.Ceiling(ActualWidth * scale), Math.Ceiling(ActualHeight * scale));
        if (size.Width < 1 || size.Height < 1)
        {
            return;
        }

        if (_surface is null)
        {
            _surface = _graphics.CreateDrawingSurface(size, DirectXPixelFormat.B8G8R8A8UIntNormalized, DirectXAlphaMode.Premultiplied);
            var brush = _visual.Compositor.CreateSurfaceBrush(_surface);
            brush.Stretch = CompositionStretch.Fill;
            _visual.Brush = brush;
        }
        else if (size != _size)
        {
            CanvasComposition.Resize(_surface, size);
        }

        _size = size;
        using var ds = CanvasComposition.CreateDrawingSession(_surface);
        ds.Clear(Colors.Clear);
        paint(ds, size);
    }
}
