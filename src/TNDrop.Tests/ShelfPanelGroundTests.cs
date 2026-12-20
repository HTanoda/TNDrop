using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using TNDrop.UI;

namespace TNDrop.Tests;

/// <summary>v1.9: ApplyTheme replaces the panel ground. At startup the ground is the frozen
/// theme brush, and stopping an animation on a frozen brush throws (the 1.9.0 build failed to
/// start because of it).</summary>
public class ShelfPanelGroundTests
{
    [StaFact]
    public void ReplacePanelGround_FrozenBrush_DoesNotThrow()
    {
        var frozen = new SolidColorBrush(Colors.Black);
        frozen.Freeze();
        var panel = new Border { Background = frozen };

        ShelfWindow.ReplacePanelGround(panel, Color.FromArgb(0xE6, 0xF7, 0xF7, 0xFA));

        var ground = Assert.IsType<SolidColorBrush>(panel.Background);
        Assert.Equal(Color.FromArgb(0xE6, 0xF7, 0xF7, 0xFA), ground.Color);
        Assert.False(ground.IsFrozen);
    }

    [StaFact]
    public void ReplacePanelGround_AnimatingBrush_StopsTheAnimation()
    {
        var animating = new SolidColorBrush(Colors.Black);
        animating.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(Colors.White, TimeSpan.FromSeconds(10)));
        var panel = new Border { Background = animating };

        ShelfWindow.ReplacePanelGround(panel, Colors.Gray);

        Assert.False(animating.HasAnimatedProperties);
        Assert.Equal(Colors.Gray, ((SolidColorBrush)panel.Background).Color);
    }
}
