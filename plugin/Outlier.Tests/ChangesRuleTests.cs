using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Outlier.ChangesRule;

namespace Outlier.Tests;

public class ChangesRuleTests
{
    private static readonly Change Tempo = new("Tempo", "Higher", "Much Higher"), Kicks = new("Goal Kicks", "Long", "Short");

    [Fact] public void SaysWhatWasChanged()
    {
        Assert.Equal("1 change", Count(1)); Assert.Equal("2 changes", Count(2));
        Assert.Equal("Tempo to Much Higher", List(new[] { Tempo }));
        Assert.Equal("Tempo to Much Higher, Goal Kicks to Short", List(new[] { Tempo, Kicks }));
        Assert.Equal("Was Higher", Was("Higher")); Assert.Equal("", Was(""));
    }

    // every number of changes there can be, with the longest name: whole names only, all counted, within the room
    [Fact] public void NeverCutsAName()
    {
        for (int n = 1; n <= 28; n++)
        {
            var all = Enumerable.Range(0, n).Select(_ => new Change("Short Goalkeeper Distribution", "No", "Over Opposition Defence")).ToList();
            string s = List(all); int said = s.Split("Short Goalkeeper Distribution to Over Opposition Defence").Length - 1;
            int more = s.Contains(" and ") ? int.Parse(s[(s.IndexOf(" and ") + 5)..].Split(' ')[0]) : 0;
            Assert.Equal(n, said + more); Assert.True(s.Length <= Room, s);
        }
    }

    [Fact] public void AChoiceWithoutWordsStillHasItsName() => Assert.Equal("Tempo", List(new List<Change> { new("Tempo", "", "") }));
}
