using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using TNDrop.Core;
using Color = System.Windows.Media.Color;

namespace TNDrop.UI;

/// <summary>
/// The one place that holds the shelf's colors per <see cref="ShelfTheme"/>. Every color role has a
/// resource key; both themes define all of them (a test compares the key sets). Dark values are
/// copied verbatim from the pre-v1.9 XAML/code so the dark look does not change.
/// </summary>
public static class ShelfThemeMap
{
    private static Color Argb(uint v) =>
        Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);

    /// <summary>Simple sRGB "over" blend of <paramref name="top"/> on <paramref name="bottom"/>.</summary>
    public static Color Composite(Color top, Color bottom)
    {
        double ta = top.A / 255.0, ba = bottom.A / 255.0;
        double oa = ta + ba * (1 - ta);
        if (oa <= 0) return Color.FromArgb(0, 0, 0, 0);
        byte Ch(byte t, byte b) => (byte)Math.Round((t * ta + b * ba * (1 - ta)) / oa);
        return Color.FromArgb((byte)Math.Round(oa * 255), Ch(top.R, bottom.R), Ch(top.G, bottom.G), Ch(top.B, bottom.B));
    }

    /// <summary>WCAG contrast ratio of two colors (alpha ignored).</summary>
    public static double ContrastRatio(Color a, Color b)
    {
        double la = Luminance(a), lb = Luminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double Luminance(Color c)
    {
        static double Lin(byte v)
        {
            var s = v / 255.0;
            return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4);
        }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    private static Color WithOpaque(Color c) => Color.FromArgb(0xFF, c.R, c.G, c.B);

    /// <summary>Panel ground. Glass goes opaque when Windows' transparency effects are off, so the
    /// dark text keeps its contrast; the dark look is left as it was.</summary>
    public static Color PanelColor(ShelfTheme theme, bool incognito, bool transparencyEnabled)
    {
        if (theme == ShelfTheme.Glass)
        {
            var c = incognito ? Argb(0xE6F2ECFA) : Argb(0xE6F7F7FA);
            return transparencyEnabled ? c : WithOpaque(c);
        }
        return incognito ? Argb(0xF0221A2E) : Argb(0xF01A1A1F);
    }

    // Glass cards are black overlays on the opaque panel tint, flattened into opaque colors.
    private static readonly Color GlassPanelOpaque = Argb(0xFFF7F7FA);
    private static Color GlassInk(byte alpha) => Composite(Color.FromArgb(alpha, 0, 0, 0), GlassPanelOpaque);

    public static IReadOnlyDictionary<string, Color> Resolve(ShelfTheme theme, bool transparencyEnabled) =>
        theme == ShelfTheme.Glass ? Glass(transparencyEnabled) : Dark(transparencyEnabled);

    private static Dictionary<string, Color> Dark(bool transparencyEnabled) => new()
    {
        ["Shelf.PanelBackground"] = PanelColor(ShelfTheme.Dark, false, transparencyEnabled), // ShelfWindow.xaml:27, .cs:2345
        ["Shelf.PanelIncognitoBackground"] = PanelColor(ShelfTheme.Dark, true, transparencyEnabled), // .cs:2346
        ["Shelf.PanelBorder"] = Argb(0x00000000),              // ShelfWindow.xaml:28 (Transparent)
        ["Shelf.IncognitoBorder"] = Argb(0xFF6B4E9E),          // .cs:2350
        ["Shelf.Foreground"] = Argb(0xFFF2F2F7),               // ShelfWindow.xaml:74, 156, 405
        ["Shelf.SubForeground"] = Argb(0xFFA5A5AD),            // ShelfWindow.xaml:355
        ["Shelf.Placeholder"] = Argb(0xFF6B6B73),              // ShelfWindow.xaml:169
        ["Shelf.StatusForeground"] = Argb(0xFFFF9F4A),         // ShelfWindow.xaml:396
        ["Shelf.ControlBackground"] = Argb(0xFF2A2A31),        // ShelfWindow.xaml:154, 404
        ["Shelf.ActiveButtonBackground"] = Argb(0x22FFFFFF),   // ShelfWindow.xaml.cs:2408 (pin button on)
        ["Shelf.PinnedSectionBackground"] = Argb(0x12FFFFFF),  // ShelfWindow.xaml:224
        ["Shelf.PinnedSectionBorder"] = Argb(0x22FFFFFF),      // ShelfWindow.xaml:225
        ["Card.Background"] = Argb(0xFF2A2A31),                // Cards.xaml:18
        ["Card.HoverBackground"] = Argb(0xFF34343C),           // Cards.xaml:19
        ["Card.Foreground"] = Argb(0xFFF2F2F7),                // Cards.xaml:20
        ["Card.SubForeground"] = Argb(0xFFA5A5AD),             // Cards.xaml:21
        ["Card.StackLayer1"] = Argb(0xFF3A3A42),               // Cards.xaml:22
        ["Card.StackLayer2"] = Argb(0xFF333339),               // Cards.xaml:23
        ["Card.StackLayer3"] = Argb(0xFF2E2E34),               // Cards.xaml:24
        ["Card.Badge"] = Argb(0xFF3F6FD1),                     // Cards.xaml:25 was #5B8DEF; darkened, white text was 3.2:1
        ["Card.BadgeForeground"] = Argb(0xFFFFFFFF),           // Cards.xaml:219, 408, 476 (White)
        ["Card.ActionHover"] = Argb(0x40FFFFFF),               // Cards.xaml:26
        ["Card.PillBackground"] = Argb(0xE61E1E23),            // Cards.xaml:34
        ["Card.PillSeparator"] = Argb(0x33FFFFFF),             // Cards.xaml:35
        ["Card.SelectedAccent"] = Argb(0xFF0A84FF),            // Cards.xaml:39, ShelfWindow.xaml.cs:54, 88
        ["Tab.ActiveBackground"] = Argb(0xFF3A3A42),           // ShelfWindow.xaml.cs:49
        ["Tab.ActiveForeground"] = Argb(0xFFF2F2F7),           // ShelfWindow.xaml.cs:50
        ["Tab.BadgeBackground"] = Argb(0x40FFFFFF),            // ShelfWindow.xaml.cs:51
        ["Scrollbar.Thumb"] = Argb(0x55FFFFFF),                // Scrollbars.xaml:62
        ["Scrollbar.ThumbHover"] = Argb(0x88FFFFFF),           // Scrollbars.xaml:75, 78
        ["Incognito.Accent"] = Argb(0xFFBF5AF2),               // ShelfWindow.xaml:107, .cs:2347
        ["Incognito.BadgeBackground"] = Argb(0xFF3A2B52),      // ShelfWindow.xaml:80
        ["Incognito.BadgeForeground"] = Argb(0xFFD5B8F5),      // ShelfWindow.xaml:87
        // Added: StackFlyout.xaml's own palette.
        ["Flyout.Background"] = Argb(0xF02A2A31),              // StackFlyout.xaml:34
        ["Flyout.Border"] = Argb(0x40FFFFFF),                  // :35
        ["Flyout.Foreground"] = Argb(0xFFF2F2F7),              // :36
        ["Flyout.SubForeground"] = Argb(0xFFA5A5AD),           // :37
        ["Flyout.MissingForeground"] = Argb(0xFF6B6B73),       // :40
        ["Flyout.RowHover"] = Argb(0x40FFFFFF),                // :41
        ["Flyout.HeaderDivider"] = Argb(0x26FFFFFF),           // :42
        ["Flyout.ButtonBackground"] = Argb(0x33FFFFFF),        // :43
        ["Flyout.ButtonBackgroundHover"] = Argb(0x55FFFFFF),   // :44
    };

    private static Dictionary<string, Color> Glass(bool transparencyEnabled) => new()
    {
        ["Shelf.PanelBackground"] = PanelColor(ShelfTheme.Glass, false, transparencyEnabled),
        ["Shelf.PanelIncognitoBackground"] = PanelColor(ShelfTheme.Glass, true, transparencyEnabled),
        ["Shelf.PanelBorder"] = Argb(0x99FFFFFF),
        ["Shelf.IncognitoBorder"] = Argb(0xFF9B7BD0),
        ["Shelf.Foreground"] = Argb(0xFF1C1C1E),
        ["Shelf.SubForeground"] = Argb(0xFF48484E),
        ["Shelf.Placeholder"] = Argb(0xFF6E6E73),
        ["Shelf.StatusForeground"] = Argb(0xFF8A3C05),
        ["Shelf.ControlBackground"] = GlassInk(0x14),
        ["Shelf.ActiveButtonBackground"] = Argb(0x26000000),
        ["Shelf.PinnedSectionBackground"] = Argb(0x0D000000),
        ["Shelf.PinnedSectionBorder"] = Argb(0x1F000000),
        ["Card.Background"] = GlassInk(0x0F),                  // black 6%
        ["Card.HoverBackground"] = GlassInk(0x1A),             // black 10%
        ["Card.Foreground"] = Argb(0xFF1C1C1E),
        ["Card.SubForeground"] = Argb(0xFF48484E),
        ["Card.StackLayer1"] = GlassInk(0x1A),
        ["Card.StackLayer2"] = GlassInk(0x21),
        ["Card.StackLayer3"] = GlassInk(0x29),
        ["Card.Badge"] = Argb(0xFF0A5BD1),
        ["Card.BadgeForeground"] = Argb(0xFFFFFFFF),
        ["Card.ActionHover"] = Argb(0x33000000),
        ["Card.PillBackground"] = Argb(0xF2FFFFFF),
        ["Card.PillSeparator"] = Argb(0x26000000),
        ["Card.SelectedAccent"] = Argb(0xFF0A6CFF),
        ["Tab.ActiveBackground"] = GlassInk(0x1F),
        ["Tab.ActiveForeground"] = Argb(0xFF1C1C1E),
        ["Tab.BadgeBackground"] = Argb(0x26000000),
        ["Scrollbar.Thumb"] = Argb(0x66000000),
        ["Scrollbar.ThumbHover"] = Argb(0x99000000),
        ["Incognito.Accent"] = Argb(0xFF9333D6),
        ["Incognito.BadgeBackground"] = Argb(0xFFE6D9F7),
        ["Incognito.BadgeForeground"] = Argb(0xFF4A2A7A),
        ["Flyout.Background"] = Argb(0xF2FFFFFF),
        ["Flyout.Border"] = Argb(0x33000000),
        ["Flyout.Foreground"] = Argb(0xFF1C1C1E),
        ["Flyout.SubForeground"] = Argb(0xFF48484E),
        ["Flyout.MissingForeground"] = Argb(0xFF6E6E73),
        ["Flyout.RowHover"] = Argb(0x1A000000),
        ["Flyout.HeaderDivider"] = Argb(0x26000000),
        ["Flyout.ButtonBackground"] = Argb(0x14000000),
        ["Flyout.ButtonBackgroundHover"] = Argb(0x26000000),
    };

    /// <summary>Writes every color of the theme into <paramref name="resources"/> as a frozen
    /// SolidColorBrush under its key. DynamicResource users repaint on the dictionary change.</summary>
    public static void Apply(ShelfTheme theme, bool transparencyEnabled, ResourceDictionary resources)
    {
        foreach (var (key, color) in Resolve(theme, transparencyEnabled))
        {
            var brush = new SolidColorBrush(color);
            brush.Freeze();
            resources[key] = brush;
        }
    }
}
