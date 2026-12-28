using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// The four pages over a match as high as the screen (RowFill.OverMatch), with a stand-in for FM's bar at their foot: what waits at its left end, FM's buttons at
// its right. Set Pieces is FM's own page and Tactics' head and pitch are FM's too: not drawn here.
internal static class MatchFoots
{
    internal const float W = 2258, H = 945, Top = 48, FM = 864;           // the match's bar; ten of FM's rows, in the middle of what is under it
    private const float From = Top + (H - Top - FM) / 2, BarH = 43, Foot = From + FM - BarH;

    internal static IEnumerable<(string, Bx)> Pages()
    {
        var f = MatchOpposition.Full(); f.Still = OppoRule.Now(f); f.Waits = true; var m = f.Men.First(x => x.Says == "Hannibal"); m.Set[1] = 2; m.Set[3] = 2; OppoRule.Match(f); var (count, who) = OppoRule.Waiting(f);
        Sides(f.Of()); PenFacts some = MatchPenalties.Full(), none = MatchPenalties.Nobody(); Sides(some.Of()); Sides(none.Of());
        yield return ("foot-oppo", Of(MatchOppoPlan.Build(f, W, Foot - Top), 0, Top, count, who));
        yield return ("foot-pens", Of(MatchPensPlan.Build(some, W, Foot - Top), 0, Top));
        yield return ("foot-pens-nobody", Of(MatchPensPlan.Build(none, W, Foot - Top), 0, Top));
        yield return ("foot-tac", Of(MatchGrids.ShapePage(1704, Foot - 12 - From - 77), 524, From + 77, "Changes waiting", "Tempo to Much Higher")); yield return ("foot-bar", Of(new Bx(), 0, 0));
    }
    // The clubs' colours, for their field at the head of a page
    private static void Sides(StageFacts s)
    {
        (s.Home.Team, s.Home.One, s.Home.Two) = (s.Now.Home.Team, 0xD71920, 0x15181B); (s.Away.Team, s.Away.One, s.Away.Two) = (s.Now.Away.Team, 0x8A2A52, 0x99D6EA);
    }
    private static Bx Of(Bx page, float x, float y, string count = "", string who = "")
    {
        var d = new Bx { W = W, H = H }; foreach (var t in page.Every().ToList()) { t.X += x; t.Y += y; d.Add(t); }
        var b = d.Add(new Bx { Key = "foot", X = 20, Y = Foot, W = W - 40, H = BarH, Fill = Olr.Tile, Edge = Olr.Edge, Round = 6 }); if (count == "") T(b, 14, 11, 300, "No changes waiting", 14, Olr.Soft); else { T(b, 14, 11, 400, count, 14, White, true); T(b, 14 + Wide(count, 14, true) + 13, 11, 1500, who, 14, Olr.Soft); }
        float r = W - 52; foreach (var (s, main) in new[] { ("Confirm Changes", true), ("Undo", false), ("Cancel", false) }) { float w = Wide(s, 14, true) + (main ? 34 : 24); r -= w; MatchStage.Button(b, r, 5, w, 31, s, count == "" && s != "Cancel" ? null : "x", main && count != ""); r -= 12; } return d;
    }
}
