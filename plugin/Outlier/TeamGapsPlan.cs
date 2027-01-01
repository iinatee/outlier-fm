using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// "Team Selection", the box FM opens in place of "Proceed to match?" while somebody picked can't play (owner 25 Dec 2026, on 0.35: "Uses FM
// screen. List the players with an option to auto-pick each position."; drawing screens/fm-windows/v1, "Build all as drawn"). Here: who has to be
// replaced, who is the best there is for each place, and what the box looks like. TeamGaps.cs asks FM and makes the changes. No Unity or FM types
// (tests: TeamGapsTests.cs; pictures: tools/club-preview/MatchDays.cs).

// One of the squad
internal sealed class GapMan
{
    internal const int Unsaid = int.MinValue;
    public Named P = new(); public object Who, Also; public bool Stray;         // FM's value for him, and another one it has in the tactic; Stray: only known from there
    public string Plays = "", Injury = "", Long = "";                         // FM's words: "WB/AM (L)", "Pulled hamstring", "3 weeks"
    public int Status = Unsaid; public bool Hurt, Named;                      // Status: FM's PlayerTacticsUnavailabilityStatus (MatchShapeFacts.cs); Named: FM's sentence is about him
    public DealRule.Stars Best;                                               // in the role that suits him best
    public readonly Dictionary<int, DealRule.Stars> As = new();               // in the role of a place in the eleven, by its number
    public bool Out => Status >= 1 || Named || Status == Unsaid && Hurt;
    public string Chip => Status switch { 2 => "Away", 3 => "Sus", 4 => "Out", _ => "Inj" };
    public string Why => Status switch
    {
        2 => "Away from the club", 3 => "Suspended",
        _ => Injury != "" ? Long != "" ? $"{Injury}, {Long}" : Injury : Long != "" ? $"Injured, {Long}" : Status == 4 ? "Not available" : "Injured",
    };
}

// A place to be filled. Slot: FM's number of it, 0 to 10 in the eleven, from 11 the bench
internal sealed class GapPlace
{
    public int Slot, Mask; public string Label = "";
    public GapMan Was, For; public int From = -1;                              // From: the bench place For comes from
    public DealRule.Stars Stars;
    public bool Done, Busy; public string Failed = "";
    public GapPlace After; public string Moved = "";                           // left by a substitute who moved into the eleven; "Moved to WB (L)"
    public bool Bench => Slot >= 11;
}

internal sealed class GapFacts
{
    public string Said = "", Ok = "Ok";                                        // FM's sentence and its button
    public readonly List<GapPlace> Rows = new();
    public bool Auto;                                                          // FM's table is there to make the changes in
    public bool Busy => Rows.Any(r => r.Busy);
    public bool AllDone => Rows.Count > 0 && Rows.All(r => r.Done);
}

internal static class GapRule
{
    internal static string SubLabel(int slot) => "S" + (slot - 10);
    internal static string Label(int slot, int mask) => slot >= 11 ? SubLabel(slot) : Posn.Of(mask)?.Pill ?? Spots.Name(mask);

    // who: whom FM has in each place, nobody where it is empty; masks: where the places in the eleven are. The eleven first, then the bench
    internal static List<GapPlace> Find(IReadOnlyDictionary<int, GapMan> who, IReadOnlyDictionary<int, int> masks)
    {
        var o = new List<GapPlace>();
        foreach (var (slot, man) in who.OrderBy(q => q.Key))
            if (man == null ? slot < 11 : man.Out) { int mask = masks.GetValueOrDefault(slot); o.Add(new GapPlace { Slot = slot, Mask = mask, Was = man, Label = Label(slot, mask) }); }
        return o;
    }

    // The line of the team he belongs to first, by FM's words for his positions: 0 the goalkeeper to 6 the strikers
    private static readonly int[] Lines = { 0, 1, 1, 2, 3, 3, 4 };
    private static HashSet<int> LinesOf(GapMan m)
    {
        int all = Posn.Parse(m?.Plays); var o = new HashSet<int>();
        for (int bit = 1; bit <= 1 << 16; bit <<= 1) if ((all & bit) != 0 && Spots.Line(bit).Row is >= 0 and var row) o.Add(Lines[row]);
        return o;
    }
    private static bool Keeper(GapMan m) => (Posn.Parse(m.Plays) & 1) != 0;

    // The best for a place. In the eleven: by the stars FM gives him in its role, the one who plays there before one who doesn't. On the bench: somebody for the same part
    // of the team as the one who drops out, by his own best role. A goalkeeper is only ever replaced by a goalkeeper, and never anybody else by one.
    internal static GapMan Best(GapPlace g, IEnumerable<GapMan> free)
    {
        bool keeper = g.Bench ? g.Was != null && Keeper(g.Was) : (g.Mask & 1) != 0;
        var all = free.Where(m => m.P.Is && !m.Out && Keeper(m) == keeper).ToList();
        if (!g.Bench) return all.Where(m => m.As.TryGetValue(g.Slot, out var s) && s.Known).OrderByDescending(m => Value(m.As[g.Slot])).ThenByDescending(m => (Posn.Parse(m.Plays) & g.Mask) != 0).ThenByDescending(m => Value(m.Best)).ThenBy(m => m.P.Name, StringComparer.Ordinal).FirstOrDefault();
        var lines = LinesOf(g.Was); var like = all.Where(m => LinesOf(m).Overlaps(lines)).ToList();
        return (like.Count > 0 ? like : all).OrderByDescending(m => Value(m.Best)).ThenBy(m => m.P.Name, StringComparer.Ordinal).FirstOrDefault();
    }
    // Stars beside the youth team are worth less than any beside the first team
    private static double Value(DealRule.Stars s) => !s.Known ? -100 : s.Youth ? s.Value - 10 : s.Value;

    // Who is to come in at each place still open, nobody twice: the eleven's places first, as they may take somebody from the bench
    internal static void Plan(List<GapPlace> rows, IReadOnlyDictionary<int, GapMan> who, IReadOnlyList<GapMan> men)
    {
        var taken = new HashSet<GapMan>(rows.Where(r => (r.Done || r.Busy) && r.For != null).Select(r => r.For));
        foreach (var g in rows.Where(r => !r.Done && !r.Busy).OrderBy(r => r.Slot))
        {
            var free = men.Where(m => !taken.Contains(m) && m != g.Was && (who.FirstOrDefault(q => q.Value == m) is { Value: not null } at ? !g.Bench && at.Key >= 11 : true));
            g.For = Best(g, free); if (g.For == null) { g.From = -1; g.Stars = default; continue; }
            taken.Add(g.For); g.From = who.FirstOrDefault(q => q.Value == g.For) is { Value: not null } b ? b.Key : -1;
            g.Stars = g.Bench ? g.For.Best : g.For.As[g.Slot];
        }
    }

    // Is FM's sentence about him?
    internal static bool Names(string said, string name) => name.Length > 2 && (said ?? "").Contains(name, StringComparison.OrdinalIgnoreCase);
}

internal static class TeamGapsPlan
{
    // After 0.55.0: FM's page comes first. What is read ahead for the box are 240 asks, and while they went out Team Selection never counted as filled: it stood out of sight to the last moment it
    // may, 0.2 s longer. opening: it isn't there yet; since: FM opened it so long ago
    internal const float Lets = 1.5f;
    internal static bool Starts(bool opening, float since) => !opening || since >= Lets;

    internal const float BoxW = 1040, HeadH = 46, RowH = 66, FootH = 66;
    private const float ListAt = 134, Side = 18, ChipW = 58, FaceA = 92, NameA = 143, Arrow = 384, FaceB = 426, NameB = 477, StarsAt = 757, TickAt = 884, ButtonW = 104, Right = BoxW - 2 - Side;
    internal static float High(int rows, float h) => ListAt + Math.Min(rows * RowH, (float)Math.Floor((h - 60 - ListAt - FootH) / RowH) * RowH) + FootH;

    internal static Bx Page(GapFacts f, float w, float h)
    {
        float bh = High(f.Rows.Count, h);
        var page = new Bx { W = w, H = h };
        page.Add(new Bx { Key = "shade", W = w, H = h, Fill = Olr.Deep, FillA = 0.3f });
        var b = page.Add(new Bx { Key = "box", X = (float)Math.Round((w - BoxW) / 2), Y = (float)Math.Round((h - bh) * 0.46f), W = BoxW, H = bh, Fill = Olr.Well, Edge = Olr.EdgeStrong, Round = Olr.Panel });
        float iw = BoxW - 2; Band(b, iw, HeadH);
        b.Add(new Bx { X = Side, Y = 11, W = 400, H = 24, Text = "TEAM SELECTION", Size = Olr.HeadSize, Ink = Sheet.Head, Bold = true, Narrow = true });
        bool open = f.Auto && f.Rows.Count(r => !r.Done && r.For != null) > 1; float room = iw - 2 * Side - (open ? 121 + 24 : 0);
        string said = f.AllDone ? "Every unavailable player is replaced." : f.Said; float size = 15; while (size > 12 && ReportPlan.Lines(said, size, room) > 2) size--;
        b.Add(new Bx { X = Side, Y = HeadH + 8, W = room, H = 50, Text = said, Size = size, Ink = Txt, Wrap = true, Mid = true });
        if (open) Button(b, Right - 121, HeadH + 15, 121, 36, "Auto-pick all", f.Busy ? null : "all", false);
        void Col(float x, string s) => T(b, x, 109, 180, s, Olr.ColSize, Mute);
        Col(Side, "Position"); Col(FaceA, "Unavailable"); Col(FaceB, f.AllDone ? "Picked" : "Best available"); Col(StarsAt, "Role ability");
        float lh = bh - 2 - ListAt - FootH + 2; var list = b.Add(new Bx { Y = ListAt, W = iw, H = lh, Scrolls = f.Rows.Count * RowH > lh + 1 });
        for (int i = 0; i < f.Rows.Count; i++) Row(list, i * RowH, iw, f, f.Rows[i]);
        b.Add(new Bx { Y = ListAt + lh, W = iw, H = 1, Fill = Line, FillA = 0.16f });
        if (!f.Auto && !f.AllDone) T(b, Side, bh - 2 - 15 - 28, Right - 150 - 2 * Side, "Auto-pick needs the player list on Tactics > Team Shape.", 13, Soft);
        Button(b, Right - 150, bh - 2 - 15 - 36, 150, 36, f.Ok, f.Busy ? null : "ok", f.AllDone);
        return page;
    }

    // act null: seen, but not to be pressed just now
    private static void Button(Bx p, float x, float y, float w, float h, string s, string act, bool main)
    {
        if (act != null) { HomePlan.Press(p, x, y, w, h, s, act, main); return; }
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.Edge, Round = Olr.Chip }); T(b, 0, (h - 22) / 2, w - 2, s, 14, Olr.Dim, false, 0);
    }

    private static void Row(Bx list, float y, float w, GapFacts f, GapPlace g)
    {
        var r = list.Add(new Bx { Y = y, W = w, H = RowH }); if (g.Done) r.Add(new Bx { W = w, H = RowH, Fill = Olr.Good, FillA = 0.09f });
        r.Add(new Bx { W = w, H = 1, Fill = Line, FillA = 0.12f });
        var chip = r.Add(new Bx { X = Side, Y = 21, W = ChipW, H = 24, Fill = g.Bench ? Olr.Edge : Spots.Line(g.Mask).Row == 2 ? Olr.Defence : Spots.Colour(g.Mask), Round = Olr.Chip }); T(chip, 0, 3, ChipW, g.Label, 13, White, true, 0);
        if (g.Was is { } was)
        {
            r.Add(new Bx { X = FaceA, Y = 13, W = 40, H = 40, Face = was.P });
            string name = Fitted(was.P.Name, 180, 15); float nz = 15; while (nz > 12 && Wide(name, nz) > 180) nz--; float nw = Math.Min(Wide(name, nz) + 4, 190); T(r, NameA, 13, nw, name, nz, Txt);
            if (g.After == null) { string c = was.Chip; float cw = Wide(c, 12, true) + 10; var q = r.Add(new Bx { X = NameA + nw + 4, Y = 14, W = cw, H = 18, Fill = Olr.Card, Round = Olr.Chip }); T(q, 0, 1, cw, c, 12, White, true, 0); }
            Small(r, NameA, 34, Arrow - NameA - 12, g.After != null ? g.Moved : Wide(was.Why, 11) <= Arrow - NameA - 12 ? was.Why : was.Long != "" ? $"Injured, {was.Long}" : "Injured", Soft);
        }
        else T(r, FaceA, 24, 240, "No player picked", 14, Soft);
        r.Add(new Bx { X = Arrow, Y = 26, W = 16, H = 14, Sig = "to" }).Draw = p => { p.Path(new[] { 1f, 7f, 14f, 7f }, Soft, 1, 1.6f); p.Path(new[] { 9f, 2f, 14f, 7f, 9f, 12f }, Soft, 1, 1.6f); };
        if (g.For is not { } man) { T(r, FaceB, 24, 280, "No one available", 14, Soft); return; }
        r.Add(new Bx { X = FaceB, Y = 13, W = 40, H = 40, Face = man.P });
        if (!g.Done) r.Add(new Bx { X = FaceB, Y = 13, W = 40, H = 40, Fill = Olr.Well, FillA = 0.4f, Round = 20 });
        T(r, NameB, 13, StarsAt - NameB - 12, Fitted(man.P.Name, StarsAt - NameB - 16, 15), 15, g.Done ? Txt : Soft);
        string from = g.From >= 11 ? $"from the bench ({GapRule.SubLabel(g.From)})" : "not on the bench";
        Small(r, NameB, 34, StarsAt - NameB - 12, g.Failed != "" ? g.Failed : man.Plays == "" ? char.ToUpperInvariant(from[0]) + from.Substring(1) : $"{man.Plays}, {from}", g.Failed != "" ? Olr.Amber : g.Done ? Soft : Mute);
        if (g.Stars.Known) r.Add(new Bx { X = StarsAt, Y = 25, W = 72, H = 16, Stars = g.Stars });
        if (g.Done) MatchDayPlan.Tick(r, TickAt, 25, 16, Olr.Good);
        if (!f.Auto || g.After != null || g.Done && g.Was == null) return;
        Button(r, Right - ButtonW, 15, ButtonW, 36, g.Done ? "Undo" : "Auto-pick", f.Busy ? null : (g.Done ? "undo:" : "auto:") + g.Slot, false);
    }

    private static void Small(Bx r, float x, float y, float w, string s, uint ink) { float z = 13; if (Wide(s, 11) > w) s = ReportPlan.Within(s, 11, w, 1); while (z > 11 && Wide(s, z) > w) z--; T(r, x, y, w, s, z, ink); }
}
