namespace TNDrop.UI;

public enum HotKeyAction { Ignore, Open, Close }

/// <summary>v1.9: the pure decisions behind <c>ShelfWindow.ToggleFromHotKey</c>.</summary>
public static class ShelfHotKeyToggle
{
    /// <summary>
    /// Drag in progress: ignore. Hidden or retracting: open (a press during the slide-out opens
    /// again rather than closing a shelf that is already closing). Otherwise close.
    /// </summary>
    public static HotKeyAction Decide(bool isVisible, bool slidingOut, bool dragBusy)
    {
        if (dragBusy)
            return HotKeyAction.Ignore;

        return !isVisible || slidingOut ? HotKeyAction.Open : HotKeyAction.Close;
    }

    public static bool HoldActive(DateTime nowUtc, DateTime holdUntilUtc) => nowUtc < holdUntilUtc;
}
