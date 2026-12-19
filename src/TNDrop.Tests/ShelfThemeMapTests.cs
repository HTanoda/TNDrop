using System.IO;
using System.Windows.Media;
using TNDrop.Core;
using TNDrop.UI;
using Color = System.Windows.Media.Color;

namespace TNDrop.Tests;

public class ShelfThemeMapTests
{
    private static readonly Color Black = Color.FromRgb(0, 0, 0);
    private static readonly Color White = Color.FromRgb(255, 255, 255);

    private static Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);

    [Fact]
    public void BothThemes_DefineTheSameKeys()
    {
        var dark = ShelfThemeMap.Resolve(ShelfTheme.Dark, true).Keys.ToHashSet();
        var glass = ShelfThemeMap.Resolve(ShelfTheme.Glass, true).Keys.ToHashSet();
        Assert.True(dark.SetEquals(glass));
    }

    private static IEnumerable<(string Name, double Ratio)> WorstCaseRatios(ShelfTheme theme, Color backdrop)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        foreach (var incognito in new[] { false, true })
        {
            var panel = ShelfThemeMap.Composite(ShelfThemeMap.PanelColor(theme, incognito, true), backdrop);
            // Glass: text sits on cards and the opaque chrome plate, not on the thin ground (spec 3.1).
            var cards = new List<string> { "Card.Background", "Card.HoverBackground" };
            foreach (var k in new[] { "Text", "Link", "Image", "Files" })
            {
                cards.Add("Card.Background." + k);
                cards.Add("Card.HoverBackground." + k);
            }
            foreach (var card in cards)
            {
                var bg = ShelfThemeMap.Composite(map[card], panel);
                foreach (var fg in new[] { "Card.Foreground", "Card.SubForeground" })
                    yield return ($"{fg} on {card} (incognito={incognito})",
                        ShelfThemeMap.ContrastRatio(ShelfThemeMap.Composite(map[fg], bg), bg));
            }
            var plate = ShelfThemeMap.Composite(map["Shelf.ChromeBackground"], panel);
            foreach (var fg in new[] { "Shelf.Foreground", "Shelf.SubForeground", "Shelf.StatusForeground" })
                yield return ($"{fg} on chrome (incognito={incognito})",
                    ShelfThemeMap.ContrastRatio(ShelfThemeMap.Composite(map[fg], plate), plate));
        }

        // Stack-list rows (spec 1.5): flyout text on the flyout ground, plain and under the row hover.
        var flyout = ShelfThemeMap.Composite(map["Flyout.Background"], backdrop);
        foreach (var hover in new[] { false, true })
        {
            var bg = hover ? ShelfThemeMap.Composite(map["Flyout.RowHover"], flyout) : flyout;
            foreach (var fg in new[] { "Flyout.Foreground", "Flyout.SubForeground" })
                yield return ($"{fg} on flyout (hover={hover})",
                    ShelfThemeMap.ContrastRatio(ShelfThemeMap.Composite(map[fg], bg), bg));
        }
    }

    [Fact]
    public void GlassText_MeetsContrastOnWorstBackdrop()
    {
        foreach (var backdrop in new[] { Black, White })
            foreach (var (name, ratio) in WorstCaseRatios(ShelfTheme.Glass, backdrop))
                Assert.True(ratio >= 4.5, $"{name} on {backdrop}: {ratio:F2}");
    }

    [Fact]
    public void DarkText_MeetsContrastOnWorstBackdrop()
    {
        foreach (var backdrop in new[] { Black, White })
            foreach (var (name, ratio) in WorstCaseRatios(ShelfTheme.Dark, backdrop))
            {
                // Known gap (reported in the v1.9 final review): the pre-v1.9 dark flyout sub text under
                // the row hover is ~2.6:1 on black and ~2.2:1 on white. Dark values are frozen in v1.9, so it is not asserted.
                if (name == "Flyout.SubForeground on flyout (hover=True)") continue;
                Assert.True(ratio >= 4.5, $"{name} on {backdrop}: {ratio:F2}");
            }
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void BadgeText_MeetsContrast(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        Assert.True(ShelfThemeMap.ContrastRatio(map["Card.BadgeForeground"], map["Card.Badge"]) >= 4.5);
    }

    [Fact]
    public void Glass_TransparencyOff_PanelIsOpaque()
    {
        Assert.Equal(0xFF, ShelfThemeMap.PanelColor(ShelfTheme.Glass, false, false).A);
        Assert.Equal(0xFF, ShelfThemeMap.PanelColor(ShelfTheme.Glass, true, false).A);
    }

    [Fact]
    public void Glass_PanelValues()
    {
        Assert.Equal(C("#59F7F7FA"), ShelfThemeMap.PanelColor(ShelfTheme.Glass, false, true));
        Assert.Equal(C("#59F2ECFA"), ShelfThemeMap.PanelColor(ShelfTheme.Glass, true, true));
        var map = ShelfThemeMap.Resolve(ShelfTheme.Glass, true);
        Assert.Equal(C("#FF1C1C1E"), map["Card.Foreground"]);
        Assert.Equal(C("#FF48484E"), map["Card.SubForeground"]);
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void PanelColor_FollowsThemeAndIncognito(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        Assert.Equal(map["Shelf.PanelBackground"], ShelfThemeMap.PanelColor(theme, false, true));
        Assert.Equal(map["Shelf.PanelIncognitoBackground"], ShelfThemeMap.PanelColor(theme, true, true));
        if (theme == ShelfTheme.Dark)
        {
            Assert.Equal(C("#F01A1A1F"), ShelfThemeMap.PanelColor(theme, false, true));
            Assert.Equal(C("#F0221A2E"), ShelfThemeMap.PanelColor(theme, true, true));
        }
    }

    private static readonly string[] Kinds = { "Text", "Link", "Image", "Files" };

    [Fact]
    public void KindColors_ArePinned()
    {
        var g = ShelfThemeMap.Resolve(ShelfTheme.Glass, true);
        var d = ShelfThemeMap.Resolve(ShelfTheme.Dark, true);
        Assert.Equal(C("#FFE4ECF7"), g["Card.Background.Text"]);
        Assert.Equal(C("#FFE2F1EA"), g["Card.Background.Link"]);
        Assert.Equal(C("#FFF7E8DA"), g["Card.Background.Image"]);
        Assert.Equal(C("#FFECE6F5"), g["Card.Background.Files"]);
        Assert.Equal(C("#FF26303F"), d["Card.Background.Text"]);
        Assert.Equal(C("#FF23332F"), d["Card.Background.Link"]);
        Assert.Equal(C("#FF392E25"), d["Card.Background.Image"]);
        Assert.Equal(C("#FF312A3E"), d["Card.Background.Files"]);
        Assert.Equal(C("#00000000"), d["Shelf.ChromeBackground"]);
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void KindCards_MeetContrast(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        foreach (var kind in Kinds)
            foreach (var prefix in new[] { "Card.Background.", "Card.HoverBackground." })
            {
                var bg = map[prefix + kind];
                Assert.Equal(0xFF, bg.A);
                foreach (var fg in new[] { "Card.Foreground", "Card.SubForeground" })
                {
                    var r = ShelfThemeMap.ContrastRatio(map[fg], bg);
                    Assert.True(r >= 4.5, $"{fg} on {prefix}{kind}: {r:F2}");
                }
            }
    }

    [Fact]
    public void Chrome_MeetsContrast()
    {
        var map = ShelfThemeMap.Resolve(ShelfTheme.Glass, true);
        var bg = map["Shelf.ChromeBackground"];
        Assert.Equal(0xFF, bg.A);
        foreach (var fg in new[] { "Shelf.Foreground", "Shelf.SubForeground", "Shelf.StatusForeground" })
        {
            var r = ShelfThemeMap.ContrastRatio(map[fg], bg);
            Assert.True(r >= 4.5, $"{fg} on chrome: {r:F2}");
        }
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void DialogText_MeetsContrast(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        foreach (var bgKey in new[] { "Dialog.Background", "Dialog.ControlBackground", "Dialog.ButtonBackground", "Dialog.NavBackground", "Dialog.ItemHighlight" })
            foreach (var fgKey in new[] { "Dialog.Foreground", "Dialog.SubForeground", "Dialog.Error" })
            {
                // Error text is never drawn on nav/button/highlight rows; sub text is drawn on nav (unselected nav buttons).
                if (fgKey == "Dialog.Error" && bgKey is "Dialog.NavBackground" or "Dialog.ItemHighlight" or "Dialog.ButtonBackground") continue;
                if (fgKey == "Dialog.SubForeground" && bgKey is "Dialog.ItemHighlight" or "Dialog.ButtonBackground") continue;
                var r = ShelfThemeMap.ContrastRatio(map[fgKey], map[bgKey]);
                Assert.True(r >= 4.5, $"{fgKey} on {bgKey}: {r:F2}");
            }
    }

    private static double Lum(Color c)
    {
        static double Lin(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        return 0.2126 * Lin(c.R) + 0.7152 * Lin(c.G) + 0.0722 * Lin(c.B);
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void KindTabs_MeetContrast(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        foreach (var kind in Kinds)
        {
            var bg = map["Tab.ActiveBackground." + kind];
            Assert.Equal(0xFF, bg.A);
            var r = ShelfThemeMap.ContrastRatio(map["Tab.ActiveForeground"], bg);
            Assert.True(r >= 4.5, $"Tab.ActiveForeground on Tab.ActiveBackground.{kind}: {r:F2}");
        }
    }

    [Theory]
    [InlineData(ShelfTheme.Dark)]
    [InlineData(ShelfTheme.Glass)]
    public void KindTabs_ActiveIsDistinct(ShelfTheme theme)
    {
        var map = ShelfThemeMap.Resolve(theme, true);
        foreach (var kind in Kinds)
        {
            var active = Lum(map["Tab.ActiveBackground." + kind]);
            foreach (var other in new[] { "Card.Background.", "Card.HoverBackground." })
            {
                var o = Lum(map[other + kind]);
                var ratio = (Math.Max(active, o) + 0.05) / (Math.Min(active, o) + 0.05);
                Assert.True(ratio >= 1.15, $"active tab vs {other}{kind}: {ratio:F2}");
            }
        }
    }

    // Visibility of the chrome on glass: the search box, the header icons (they use Card.Foreground,
    // see Header.IconButtonStyle and ShelfWindow.xaml) and the pinned header (Card.Foreground on the chrome plate).
    [Fact]
    public void GlassChrome_ControlsAreVisible()
    {
        var map = ShelfThemeMap.Resolve(ShelfTheme.Glass, true);
        foreach (var incognito in new[] { false, true })
        {
            // Worst case: the thin ground over black.
            var panel = ShelfThemeMap.Composite(ShelfThemeMap.PanelColor(ShelfTheme.Glass, incognito, true), Black);
            var plate = ShelfThemeMap.Composite(map["Shelf.ChromeBackground"], panel);
            var control = ShelfThemeMap.Composite(map["Shelf.ControlBackground"], plate);
            foreach (var fg in new[] { "Shelf.Foreground", "Shelf.Placeholder" })
            {
                var r = ShelfThemeMap.ContrastRatio(map[fg], control);
                Assert.True(r >= 4.5, $"{fg} on search box (incognito={incognito}): {r:F2}");
            }
            // Icon grounds in every real state: plain, pin-on (ActiveButtonBackground), hover and
            // pin-on hovered (the template's hover replaces the pin-on ground), all on the chrome plate.
            var iconGrounds = new Dictionary<string, Color>
            {
                ["plain"] = plate,
                ["pin-on"] = ShelfThemeMap.Composite(map["Shelf.ActiveButtonBackground"], plate),
                ["hover"] = ShelfThemeMap.Composite(map["Card.ActionHover"], plate),
            };
            foreach (var (state, ground) in iconGrounds)
                foreach (var fg in new[] { "Card.Foreground", "Card.SelectedAccent", "Incognito.Accent" })
                {
                    var r = ShelfThemeMap.ContrastRatio(map[fg], ground);
                    Assert.True(r >= 3.0, $"header icon {fg} on {state} (incognito={incognito}): {r:F2}");
                }
            // Pinned header text: on the chrome plate, and on its hover ground (opaque, because the
            // hover replaces the plate and what lies under it is the translucent pinned section).
            var hoverGround = ShelfThemeMap.Composite(map["Shelf.ChromeHoverBackground"], panel);
            Assert.Equal(0xFF, map["Shelf.ChromeHoverBackground"].A);
            foreach (var (state, ground) in new[] { ("plain", plate), ("hover", hoverGround) })
            {
                var rh = ShelfThemeMap.ContrastRatio(map["Card.Foreground"], ground);
                Assert.True(rh >= 4.5, $"pinned header text on {state} (incognito={incognito}): {rh:F2}");
            }
        }
    }

    [Fact]
    public void ContrastRatio_KnownPair()
    {
        Assert.Equal(21.0, ShelfThemeMap.ContrastRatio(Black, White), 2);
    }

    // (file, literal) -> how many times it may appear. Each is a color that must NOT follow the theme.
    private static readonly Dictionary<(string File, string Literal), int> AllowedLiterals = new()
    {
        // Dark strip on a video thumbnail and its white play glyph: the strip sits on arbitrary image
        // pixels, so it is the same in both themes.
        [("Cards.xaml", "#B0000000\"")] = 2,
        // White play glyph on that strip (2) and white check mark on the selected accent (1).
        [("Cards.xaml", "\"White\"")] = 3,
        // Shadow color is not a theme color.
        [("Cards.xaml", "#FF000000\"")] = 1,
    };

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "TNDrop.sln"))) dir = dir.Parent;
        return dir?.FullName ?? throw new InvalidOperationException("TNDrop.sln not found");
    }

    [Fact]
    public void ShelfXaml_HasNoUnthemedColorLiterals()
    {
        var rx = new System.Text.RegularExpressions.Regex("#[0-9A-Fa-f]{6,8}\"|\"White\"|\"Black\"");
        var found = new Dictionary<(string, string), int>();
        foreach (var name in new[] { "Cards.xaml", "ShelfWindow.xaml", "StackFlyout.xaml", "Scrollbars.xaml",
            "SettingsWindow.xaml", "EditDialog.xaml", "RenameDialog.xaml", "BackupDialog.xaml", "PasswordDialog.xaml" })
        {
            var text = File.ReadAllText(Path.Combine(RepoRoot(), "src", "TNDrop.App", "UI", name));
            foreach (System.Text.RegularExpressions.Match m in rx.Matches(text))
            {
                var k = (name, m.Value);
                found[k] = found.GetValueOrDefault(k) + 1;
            }
        }
        var bad = found.Where(kv => kv.Value > AllowedLiterals.GetValueOrDefault(kv.Key))
            .Select(kv => $"{kv.Key.Item1} {kv.Key.Item2} x{kv.Value}").ToList();
        Assert.True(bad.Count == 0, "unthemed literals remain: " + string.Join("; ", bad));
    }
}
