using TNDrop.UI;

/// <summary>
/// The edge trigger band's visibility rule (v1.9). FullscreenDetector only notifies on a change, so
/// the shelf closing during fullscreen must not bring the band back.
/// </summary>
public class EdgeTriggerRuleTests
{
    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, false, true)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    [InlineData(true, true, true, false)]
    public void ShouldShow_AllCombinations(bool hover, bool fullscreen, bool shelfVisible, bool expected)
    {
        Assert.Equal(expected, EdgeTriggerRule.ShouldShow(hover, fullscreen, shelfVisible));
    }

    [Fact]
    public void Hidden_WhileFullscreen_EvenAfterShelfCloses()
    {
        Assert.False(EdgeTriggerRule.ShouldShow(true, true, false));
    }

    [Fact]
    public void Shown_WhenHoverOnNotFullscreenShelfHidden()
    {
        Assert.True(EdgeTriggerRule.ShouldShow(true, false, false));
    }
}
