using Microsoft.UI.Xaml.Controls;

namespace WinUIXMas.Workshop;

/// <summary>A snow-capped wooden sign naming one of the new preview controls.</summary>
public sealed partial class FeatureSign : ContentControl
{
    public FeatureSign() => InitializeComponent();

    public string Feature { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;
}
