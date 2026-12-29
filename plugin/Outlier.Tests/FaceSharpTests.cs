using Xunit;

namespace Outlier.Tests;

// The players' pictures on the tactics pitches (owner 28 Dec 2026: "can you make the player sharper")
public class FaceSharpTests
{
    [Fact]
    public void Only_a_copy_FM_made_to_size_is_written_to()
    {
        Assert.True(FaceSharp.Ours("UI: person_1234 47x47", 47, 47));
        Assert.False(FaceSharp.Ours("person_1234", 47, 47));                  // the picture itself, which every page shares
        Assert.False(FaceSharp.Ours("UI: person_1234 47x47", 250, 250));      // another texture under that name
        Assert.False(FaceSharp.Ours("UI: person_1234 180x180", 180, 180));    // larger than FM's copies
        Assert.False(FaceSharp.Ours("", 47, 47)); Assert.False(FaceSharp.Ours(null!, 47, 47));
    }

    [Fact]
    public void A_copy_is_sharpened_once()
        => Assert.False(FaceSharp.Ours("UI: person_1234 47x47" + FaceSharp.Mark, 47, 47));

    [Fact]
    public void No_more_than_FM_gives_its_smallest_pictures() => Assert.InRange(FaceSharp.Amount, 0.31f, 0.4f);
}
