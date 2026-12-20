using TNDrop.UI;

public class ShelfHotKeyToggleTests
{
    [Fact]
    public void Hidden_Opens() =>
        Assert.Equal(HotKeyAction.Open, ShelfHotKeyToggle.Decide(false, false, false));

    [Fact]
    public void SlidingOut_Opens() =>
        Assert.Equal(HotKeyAction.Open, ShelfHotKeyToggle.Decide(true, true, false));

    [Fact]
    public void Shown_Closes() =>
        Assert.Equal(HotKeyAction.Close, ShelfHotKeyToggle.Decide(true, false, false));

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DragBusy_Ignores(bool isVisible, bool slidingOut) =>
        Assert.Equal(HotKeyAction.Ignore, ShelfHotKeyToggle.Decide(isVisible, slidingOut, true));

    [Fact]
    public void HoldActive_BeforeAndAfterDeadline()
    {
        var deadline = new DateTime(2026, 1, 1, 0, 0, 5, DateTimeKind.Utc);
        Assert.True(ShelfHotKeyToggle.HoldActive(deadline.AddMilliseconds(-1), deadline));
        Assert.False(ShelfHotKeyToggle.HoldActive(deadline, deadline));
        Assert.False(ShelfHotKeyToggle.HoldActive(deadline.AddMilliseconds(1), deadline));
    }
}
