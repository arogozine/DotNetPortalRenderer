using SoftwareRendererModels.RenderState;

namespace Tests;

public class PlayerFrameTests
{
    [Fact]
    public void CopyTo_EveryProperty_IsCopied()
    {
        var source = new PlayerFrame
        {
            Sector = 1, Angle = 2f, Sin = 3f, Cos = 4f, X = 5f, Y = 6f, Z = 7f,
            Velocity = (8f, 9f, 10f), Yaw = 11f, AnimationSeconds = 12f
        };
        var target = new PlayerFrame();

        source.CopyTo(target);

        Assert.All(typeof(PlayerFrame).GetProperties(),
            property => Assert.Equal(property.GetValue(source), property.GetValue(target)));
    }
}
