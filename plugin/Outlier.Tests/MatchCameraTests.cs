using Outlier;
using Xunit;

public class MatchCameraTests
{
    private static CameraSeen C(string name, bool main = false, bool flat = false, int w = 3440, int h = 1440, bool into = false, float depth = 0) => new(name, main, flat, w, h, into, depth);

    [Fact]
    public void TheCameraThatDrawsTheMatchIsFound()
    {
        Assert.Equal(-1, MatchGroundPlan.Camera(new CameraSeen[0], 3440, 1440));
        Assert.Equal(-1, MatchGroundPlan.Camera(new[] { C("Portrait", into: true, w: 512, h: 512), C("Flat", flat: true), C("UICamera"), C("Small", w: 600, h: 400) }, 3440, 1440));
        Assert.Equal(1, MatchGroundPlan.Camera(new[] { C("Portrait", into: true, w: 512, h: 512), C("Match", into: true) }, 3440, 1440));       // FM may show it through a picture
        Assert.Equal(1, MatchGroundPlan.Camera(new[] { C("Copy", into: true, depth: -9), C("Match") }, 3440, 1440));
        Assert.Equal(1, MatchGroundPlan.Camera(new[] { C("First", depth: -5), C("Tagged", main: true, depth: 3) }, 3440, 1440));
        Assert.Equal(1, MatchGroundPlan.Camera(new[] { C("Overlay", depth: 2), C("Match", depth: 0), C("Third", depth: 1) }, 3440, 1440));
    }
}
