namespace TNDrop.UI;

/// <summary>
/// The single rule for whether the edge trigger band is shown (v1.9). FullscreenDetector notifies
/// only on a change, so a handler that shows the band without looking at fullscreen (the shelf
/// closing during fullscreen, via the hotkey) brings it back and nothing hides it again.
/// </summary>
public static class EdgeTriggerRule
{
    public static bool ShouldShow(bool hoverEnabled, bool fullscreen, bool shelfVisible)
        => hoverEnabled && !fullscreen && !shelfVisible;
}
