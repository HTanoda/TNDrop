namespace TNDrop.Core;

/// <summary>Maps the <see cref="ShelfHotKey"/> presets to RegisterHotKey modifier flags and a virtual key.</summary>
public static class HotKeyMap
{
    public const uint MOD_ALT = 0x1;
    public const uint MOD_CONTROL = 0x2;
    public const uint MOD_SHIFT = 0x4;
    public const uint MOD_NOREPEAT = 0x4000;
    private const uint VK_X = 0x58;

    /// <summary>Null for <see cref="ShelfHotKey.Off"/> (nothing to register).</summary>
    public static (uint Modifiers, uint VirtualKey)? Resolve(ShelfHotKey key) => key switch
    {
        ShelfHotKey.CtrlShiftX => (MOD_CONTROL | MOD_SHIFT | MOD_NOREPEAT, VK_X),
        ShelfHotKey.CtrlAltX => (MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, VK_X),
        _ => null,
    };
}
