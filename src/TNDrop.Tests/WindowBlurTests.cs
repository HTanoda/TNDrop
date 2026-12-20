using System.Windows;
using TNDrop.Core;
using TNDrop.Platform;

namespace TNDrop.Tests;

public class WindowBlurTests
{
    [Theory]
    [InlineData(ShelfTheme.Glass, true, true)]
    [InlineData(ShelfTheme.Glass, false, false)]
    [InlineData(ShelfTheme.Dark, true, false)]
    [InlineData(ShelfTheme.Dark, false, false)]
    public void ShouldBlur_OnlyGlassWithTransparency(ShelfTheme theme, bool transparency, bool expected)
        => Assert.Equal(expected, WindowBlur.ShouldBlur(theme, transparency));

    // 340 x 520 DIP at 1.25: 425 x 650 px. Radius 12 DIP = 15 px, ellipse = 30 px.
    // Left edge (corners 0,12,12,0): left side square, so Left = -15. Right = 425.
    [Fact]
    public void Region_LeftEdge_ExtendsPastLeftSide()
        => Assert.Equal(new WindowBlur.RegionSpec(-15, 0, 425, 650, 30, 30),
            WindowBlur.ComputeRegion(340, 520, new CornerRadius(0, 12, 12, 0), 1.25));

    // Right edge (corners 12,0,0,12): right side square, so Right = 425 + 15 = 440.
    [Fact]
    public void Region_RightEdge_ExtendsPastRightSide()
        => Assert.Equal(new WindowBlur.RegionSpec(0, 0, 440, 650, 30, 30),
            WindowBlur.ComputeRegion(340, 520, new CornerRadius(12, 0, 0, 12), 1.25));

    // Scale 1.0: 340 px wide, radius 12, ellipse 24.
    [Fact]
    public void Region_Scale1_LeftEdge()
        => Assert.Equal(new WindowBlur.RegionSpec(-12, 0, 340, 520, 24, 24),
            WindowBlur.ComputeRegion(340, 520, new CornerRadius(0, 12, 12, 0), 1.0));
}
