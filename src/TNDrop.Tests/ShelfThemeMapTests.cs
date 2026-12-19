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
            foreach (var card in new[] { "Card.Background", "Card.HoverBackground" })
            {
                var bg = ShelfThemeMap.Composite(map[card], panel);
                foreach (var fg in new[] { "Card.Foreground", "Card.SubForeground" })
                    yield return ($"{fg} on {card} (incognito={incognito})",
                        ShelfThemeMap.ContrastRatio(ShelfThemeMap.Composite(map[fg], bg), bg));
            }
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
                Assert.True(ratio >= 4.5, $"{name} on {backdrop}: {ratio:F2}");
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
        Assert.Equal(C("#E6F7F7FA"), ShelfThemeMap.PanelColor(ShelfTheme.Glass, false, true));
        Assert.Equal(C("#E6F2ECFA"), ShelfThemeMap.PanelColor(ShelfTheme.Glass, true, true));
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

    [Fact]
    public void ContrastRatio_KnownPair()
    {
        Assert.Equal(21.0, ShelfThemeMap.ContrastRatio(Black, White), 2);
    }
}
