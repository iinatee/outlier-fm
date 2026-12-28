using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// The rounds in which a match's figures are asked for. FM is stood in for by what the owner's match on 0.20.0 showed: it works a figure out as the
// first ask for it is opened, and gives every later ask the same answer until nobody has it open any more.
public class MatchBeatTests
{
    private sealed class Fm
    {
        public readonly Dictionary<string, int> Now = new(), Held = new(), Kept = new(), Let = new();
        public readonly List<string> Asks = new(); public int Frame, Open; public bool Silent;
        public int? Ask(string name)
        {
            Asks.Add(name); Open++;
            if (!Held.TryGetValue(name, out int many) || many == 0)
            {
                // let go in this very frame: FM has not cleared it yet
                if (Let.TryGetValue(name, out int at) && at == Frame && Kept.ContainsKey(name)) { }
                else Kept[name] = Now[name];
            }
            Held[name] = many + 1; return Silent ? null : Kept[name];
        }
        public void Go(string name) { Held[name]--; Open--; Let[name] = Frame; }
    }

    private static (MatchBeat B, Fm F, Dictionary<string, int> Seen) Make(float every, params string[] names)
    {
        var b = new MatchBeat(every); var fm = new Fm(); var seen = new Dictionary<string, int>();
        foreach (string n in names)
        {
            fm.Now[n] = 0; MatchBeat.Figure f = null!;
            f = b.Add(n, () => { if (fm.Ask(n) is { } v && b.Heard(f, v.ToString())) seen[n] = v; }, () => fm.Go(n));
        }
        return (b, fm, seen);
    }
    // so many frames of 1/60 s, the match a slice further each
    private static float Play(MatchBeat b, Fm fm, float from, int frames, bool moves = true, bool seen = true, System.Func<bool>? time = null)
    {
        for (int i = 0; i < frames; i++) { fm.Frame++; from += 1 / 60f; b.Tick(from, fm.Frame, moves ? fm.Frame : 7, seen, time ?? (() => true)); }
        return from;
    }

    [Fact]
    public void AFigureFollowsTheMatch()
    {
        var (b, fm, seen) = Make(1, "shots"); float now = Play(b, fm, 0, 10);
        Assert.Equal(0, seen["shots"]);
        for (int i = 1; i < 6; i++) { fm.Now["shots"] = i; now = Play(b, fm, now, 70); Assert.Equal(i, seen["shots"]); }
        Assert.Equal(5, b.Changes - 1);
    }

    [Fact]
    public void NothingIsHeldBetweenTheRounds()
    {
        var (b, fm, _) = Make(1, "shots", "passes", "goals"); Play(b, fm, 0, 20);
        Assert.True(b.Resting); Assert.Equal(0, fm.Open); Assert.All(fm.Held.Values, v => Assert.Equal(0, v));
    }

    [Fact]
    public void ARoundSaysWhetherAFigureWasAnswered()
    {
        var (b, fm, _) = Make(1, "place"); b.Add("mood", () => { }, () => { }); Assert.False(b.Answered("place")); Play(b, fm, 0, 60);
        Assert.True(b.Rounds > 0); Assert.True(b.Answered("place")); Assert.False(b.Answered("mood"));
    }

    [Fact]
    public void AStillMatchIsNotAskedAgain()
    {
        var (b, fm, _) = Make(1, "shots"); float now = Play(b, fm, 0, 30, false); int n = fm.Asks.Count;
        Play(b, fm, now, 600, false); Assert.Equal(1, n); Assert.Equal(1, fm.Asks.Count);
    }

    [Fact]
    public void AFigureAddedLaterIsAskedInAStillMatchToo()
    {
        var (b, fm, seen) = Make(1, "shots"); float now = Play(b, fm, 0, 30, false);
        fm.Now["mood"] = 4; MatchBeat.Figure f = null!; f = b.Add("mood", () => { if (fm.Ask("mood") is { } v && b.Heard(f, $"{v}")) seen["mood"] = v; }, () => fm.Go("mood"));
        Play(b, fm, now, 10, false); Assert.Equal(4, seen["mood"]);
    }

    [Fact]
    public void ARoundGoesOnOverSeveralFramesWhereThereIsNoTime()
    {
        var names = Enumerable.Range(0, 30).Select(i => $"f{i}").ToArray(); var (b, fm, seen) = Make(5, names);
        Play(b, fm, 0, 20, true, true, () => false); Assert.InRange(fm.Asks.Count, 15, 20); Assert.False(b.Resting);
        Play(b, fm, 1, 45, true, true, () => false); Assert.Equal(30, seen.Count); Assert.Equal(30, fm.Asks.Count); Assert.Equal(1, b.Rounds);
    }

    [Fact]
    public void AFigureFmDoesntAnswerIsWaitedForThreeTimesAndNamed()
    {
        var (b, fm, seen) = Make(0.5f, "gone"); fm.Silent = true; float now = Play(b, fm, 0, 20);
        Assert.False(b.Resting); Assert.Equal(0, b.Rounds);                    // 0.4 seconds of patience
        now = Play(b, fm, now, 10); Assert.Equal(1, b.Rounds); Assert.Equal(new[] { "gone" }, b.Silent);
        now = Play(b, fm, now, 90); Assert.True(b.Rounds >= 3); Assert.Empty(seen);
        int rounds = b.Rounds; Play(b, fm, now, 60); Assert.True(b.Rounds > rounds); Assert.True(b.Resting);
        fm.Silent = false; Play(b, fm, now + 2, 60); Assert.Equal(0, seen["gone"]); Assert.Empty(b.Silent);       // it is still asked for
    }

    [Fact]
    public void APageOutOfSightIsAskedForSeldom()
    {
        var (b, fm, _) = Make(1, "shots"); float now = Play(b, fm, 0, 10, true, false); int n = fm.Asks.Count;
        now = Play(b, fm, now, 600, true, false); Assert.Equal(n, fm.Asks.Count);
        b.Hurry(); fm.Now["shots"] = 3; Play(b, fm, now, 5); Assert.Equal(n + 1, fm.Asks.Count);                  // its page comes up
    }

    [Fact]
    public void TheLogSaysWhatChanged()
    {
        var (b, fm, _) = Make(1, "shots", "passes"); float now = Play(b, fm, 0, 10);
        Assert.Equal(new[] { "shots - > 0", "passes - > 0" }, b.Last);
        fm.Now["passes"] = 12; Play(b, fm, now, 70); Assert.Equal(new[] { "passes 0 > 12" }, b.Last); Assert.Equal(2, b.Came);
    }

    [Fact]
    public void ItsEndLetsEverythingGo()
    {
        var (b, fm, _) = Make(1, "shots", "passes"); fm.Silent = true; Play(b, fm, 0, 5); Assert.Equal(2, fm.Open); b.End(); Assert.Equal(0, fm.Open);
    }

    // asks of an older kind let go in this frame: the first round waits, or it would get their old answer
    [Fact]
    public void TheFirstRoundWaitsForWhatWasLetGo()
    {
        var b = new MatchBeat(1, 100); int asked = 0; b.Add("shots", () => asked++, () => { });
        b.Tick(5, 100, 1, true, () => true); b.Tick(5, 101, 1, true, () => true); Assert.Equal(0, asked);
        b.Tick(5, 102, 1, true, () => true); Assert.Equal(1, asked);
    }
}
