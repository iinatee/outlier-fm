using System.Collections.Generic;
using Outlier;
using Xunit;

// The owner 25 Dec 2026 18:32, on 0.33.0: "Some attribute colours seem broken" (key and preferable attributes and both feet white)
public class AttrStepsTests
{
    // FM's style setter as far as it matters here: it remembers what it gave, and gives the same thing no second time
    private sealed class Setter
    {
        public readonly HashSet<string> On = new();
        private string _gave;
        public void Fill(string cls, bool walked)
        {
            if (walked) AttrSteps.Off(c => On.Remove(c), cls);
            if (cls != _gave) { if (_gave != null) On.Remove(_gave); On.Add(cls); _gave = cls; }
            if (walked) AttrSteps.On(On.Contains, c => On.Add(c), cls);
        }
    }

    private static void Walk(Setter s, int to) { AttrSteps.Off(c => s.On.Remove(c), null); s.On.Add(AttrSteps.Class(to)); }

    [Fact]
    public void A_figure_has_one_colour_however_often_FM_fills_it_in()
    {
        for (int was = 0; was < Scale.Steps; was++) for (int walk = 0; walk < Scale.Steps; walk++) for (int next = 0; next < Scale.Steps; next++)
        {
            var s = new Setter(); s.Fill(AttrSteps.Class(was), false); Walk(s, walk);
            for (int again = 0; again < 3; again++) { s.Fill(AttrSteps.Class(next), true); Assert.Equal(new[] { AttrSteps.Class(next) }, s.On); }
        }
    }

    [Fact]
    public void Only_the_attributes_steps_are_ours()
    {
        Assert.True(AttrSteps.Ours("olr-attr-16")); Assert.False(AttrSteps.Ours(null)); Assert.False(AttrSteps.Ours("attributes-row-number-key"));
        Assert.Equal(3, AttrSteps.Of(c => c == AttrSteps.Class(3))); Assert.Equal(-1, AttrSteps.Of(_ => false));
    }
}
