using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// For 0.19 (Nathan 23 Dec 2026 19:49, on 0.18.0: "Very nice. Add a few more custom presets. Pop ups need work."; in his picture the date of a
// match ran over three lines and into the next one). What Home shows when the mouse rests on something: a card of its own, drawn as boxes
// like the page, so every line has its measured room. Nothing in it is asked of FM for the purpose. No Unity types (tests: HomePlanTests.cs).
internal static partial class HomePlan
{
    private const float CardPad = 16;
    private const uint CardFill = Olr.Well, CardEdge = Olr.ActionEdge;

    private static Bx CardOf(float w) => new() { Key = "card", W = w, Fill = CardFill, Edge = CardEdge, Round = 8 };
    private static Bx Closed(Bx c, float y) { c.H = R(y) + 2; return c; }

    // A heading in a bar of its own; what stands under it begins at the number returned
    private static float Headed(Bx c, string title, string beside = "")
    {
        float w = c.W - 2;
        c.Add(new Bx { W = w, H = 35, Fill = Bar, Round = 7 }); c.Add(new Bx { Y = 12, W = w, H = 24, Fill = Bar });
        Hair(c, 0, 36, w, 0.12f);
        float bw = beside == "" ? 0 : Wide(beside, 13) + 6;
        ReportPlan.Fit(c, CardPad, 7, w - 2 * CardPad - (bw > 0 ? bw + 12 : 0), title, 15, White, true);
        if (bw > 0) T(c, w - CardPad - bw, 9, bw, beside, 13, Soft, false, 1);
        return 46;
    }

    // The room words need between two widths, on one line where that is enough
    private static float Room(float least, float most, IEnumerable<float> words) => R(Math.Clamp(words.DefaultIfEmpty(0).Max() + 2 * CardPad + 8, least, most));

    private static float Say(Bx c, float y, string s, float size, uint ink = Txt, bool bold = false, sbyte align = -1, float x = CardPad, float right = CardPad)
    {
        if (s == "") return y;
        float w = c.W - 2 - x - right;
        if (Wide(s, size, bold) <= w) { T(c, x, y, w, s, size, ink, bold, align); return y + (float)Math.Ceiling(size * 1.4f) + 2; }
        float h = ReportPlan.High(ReportPlan.Lines(s, size, w, bold), size);
        c.Add(new Bx { X = x, Y = y, W = w, H = h, Text = s, Size = size, Ink = ink, Bold = bold, Align = align, Wrap = true });
        return y + h + 2;
    }

    // ---- a match -----------------------------------------------------------------------------------------------------------------------------------

    // Both badges with the score or the time between them, the home side at the left; when and where; and what is known of it already
    internal static Bx MatchCard(HomeFacts f, Game g)
    {
        string when = ReportPlan.When(g), where = Placed(g);
        var more = Known(f, g);
        float w = Room(370, 460, new[] { Wide(when, 14.5f, true), Wide(where, 13.5f) }.Concat(more.Select(m => Wide(m, 13.5f))));
        var c = CardOf(w); float iw = w - 2;
        Named left = g.Home || g.Neutral ? f.Us.Team : g.Opp, right = g.Home || g.Neutral ? g.Opp : f.Us.Team;
        // as FM's scores of ours put us first, one played away is turned round to stand under its badges
        string mid = g.Over ? g.Home || g.Neutral ? g.Score : Turned(g.Score) : g.Time != "" ? g.Time : "v";
        float mw = Slim(mid, 32) + 10, side = (iw - mw) / 2;
        // both names in one size
        float size = Math.Min(CompSitePlan.NameFor(left, side - 12, 14.5f, true).Size, CompSitePlan.NameFor(right, side - 12, 14.5f, true).Size);
        foreach (var n in new[] { left, right })
        {
            string s = CompSitePlan.NameFor(n, side - 12, 14.5f, true).Text;
            while (size > 7 && Wide(s, size, true) > side - 12) size -= 0.25f;
        }
        void Club(Named n, float x)
        {
            c.Add(new Bx { X = x + (side - 50) / 2, Y = 16, W = 50, H = 50, Badge = n });
            var (s, _) = CompSitePlan.NameFor(n, side - 12, 14.5f, true);
            T(c, x + 6, 82 - size * 0.7f, side - 12, s, size, White, true, 0);
        }
        Club(left, 0); Club(right, iw - side);
        Big(c, side, 20, mw, mid, 32, White, 0);
        Hair(c, CardPad, 100, iw - 2 * CardPad, 0.12f);
        float y = Say(c, 109, when, 14.5f, White, true, 0);
        y = Say(c, y, where, 13.5f, Soft, false, 0);
        if (more.Count > 0)
        {
            Hair(c, CardPad, y + 6, iw - 2 * CardPad, 0.12f); y += 14;
            foreach (string s in more) y = Say(c, y, s, 13.5f, Txt, false, 0);
        }
        Closed(c, y + 9);
        if (g.Over && g.Result != 2) c.Add(new Bx { X = 8, Y = c.H - 5, W = iw - 16, H = 3, Fill = Results[Math.Clamp(g.Result, -1, 1) + 1] });
        return c;
    }
    internal static string Turned(string score) { var p = (score ?? "").Split('-'); return p.Length == 2 ? $"{p[1].Trim()} - {p[0].Trim()}" : score ?? ""; }
    private static string Placed(Game g)
    {
        string comp = Or(g.Comp.Brief, g.Comp.Name), at = g.Neutral ? "on neutral ground" : g.Home ? "at home" : "away";
        if (g.Ground != "") at = g.Neutral ? $"at {g.Ground}" : g.Home ? $"at home, {g.Ground}" : $"away at {g.Ground}";
        return comp == "" ? char.ToUpperInvariant(at[0]) + at.Substring(1) : $"{comp}, {at}";
    }

    // Where they stand in your league, and how you did against them the last time
    internal static List<string> Known(HomeFacts f, Game g)
    {
        var o = new List<string>();
        if (g.Over) return o;
        if (f.Table.FirstOrDefault(r => !r.Ours && r.Team.Name == g.Opp.Name) is { Pos: > 0 } t)
            o.Add($"{Nth(t.Pos)} in {The(Or(f.League.Brief, f.League.Name))}{(t.Points == "" ? "" : $", {t.Points} points")}");
        var last = f.Games.LastOrDefault(q => q.Over && q.Result != 2 && q.Opp.Name == g.Opp.Name) ?? (g == f.Next ? f.Meeting : null);
        if (last is { Score: not "" })
        {
            var (_, m, d) = TransferPlan.DateOf(last.Day);
            string on = m > 0 ? $" on {d} {Months[m]}" : "";
            o.Add(last.Result == 0 ? $"Last meeting: drew {last.Score}{on}" : last.Result > 0 ? $"Last meeting: won {last.Score}{on}" : $"Last meeting: lost {last.Score}{on}");
        }
        return o;
    }
    private static string Nth(int n) => n + (n % 100 is 11 or 12 or 13 ? "th" : (n % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    // ---- who can't play ----------------------------------------------------------------------------------------------------------------------------

    internal static Bx OutCard(HomeSide s)
    {
        var all = s.Out.Where(o => o.State != 2).Concat(s.Out.Where(o => o.State == 2)).ToList();
        string Why(Absent o) { string y = Or(o.Why, o.State == 2 ? "Doubtful" : "Out"); return o.State == 2 && o.Why != "" ? $"Doubtful, {char.ToLowerInvariant(y[0])}{y.Substring(1)}" : char.ToUpperInvariant(y[0]) + y.Substring(1); }
        float w = Room(300, 470, all.SelectMany(o => new[] { Wide(o.Name, 14.5f, true) + 28, Wide(Why(o), 13.5f) + 28 }));
        var c = CardOf(w);
        float y = Headed(c, "Unavailable", s.Team.Is && Wide(s.Team.Name, 13) < w - 160 ? s.Team.Name : "");
        foreach (var o in all.Take(10))
        {
            if (o.State == 2) c.Add(new Bx { X = CardPad + 1, Y = y + 3, W = 14, H = 14, Fill = Olr.Amber, Round = 7 }); else ReportPlan.Cross(c, CardPad, y + 2, 16, Loss);
            y = Say(c, y, o.Name, 14.5f, White, true, -1, CardPad + 28);
            y = Say(c, y - 1, Why(o), 13.5f, Soft, false, -1, CardPad + 28) + 7;
        }
        if (all.Count > 10) y = Say(c, y, $"And {all.Count - 10} more", 13.5f, Soft) + 6;
        return Closed(c, y + 3);
    }

    // ---- somebody ----------------------------------------------------------------------------------------------------------------------------------

    internal static Bx ManCard(Named who, string said, string note = "")
    {
        float w = Room(270, 440, new[] { Wide(who.Name, 16, true) + 70, Wide(said, 14) + 70, Wide(note, 13.5f) + 70 });
        var c = CardOf(w);
        c.Add(new Bx { X = CardPad, Y = 14, W = 54, H = 54, Fill = Olr.Lifted, Round = 27 });
        c.Add(new Bx { X = CardPad, Y = 14, W = 54, H = 54, Face = who });
        float y = Say(c, note == "" ? 18 : 12, who.Name, 16, White, true, -1, CardPad + 68);
        y = Say(c, y, said, 14, Txt, false, -1, CardPad + 68);
        y = Say(c, y, note, 13.5f, Olr.BadText, false, -1, CardPad + 68);
        return Closed(c, Math.Max(y + 8, 82));
    }

    // ---- a day of the week -------------------------------------------------------------------------------------------------------------------------

    internal static Bx DayCard(HomeFacts f, HomeDay d)
    {
        var g = d.Date == "" ? null : f.Games.FirstOrDefault(q => ClubRead.DayNumber(q.Day) == ClubRead.DayNumber(d.Date));
        string title = d.Date != "" ? Dated(d.Date) : $"{d.Name} {d.No}".Trim(), beside = d.Today ? "Today" : "";
        string Name(HomeSession s) => s.Kind == 7 ? $"{s.Name}{(g == null ? "" : g.Neutral ? ", neutral ground" : g.Home ? ", at home" : ", away")}" : s.Name;
        float w = Room(280, 440, d.Sessions.Select(s => Wide(Name(s), 14.5f, true) + 20 + (s.Time == "" ? 0 : Wide(s.Time, 14.5f, true) + 16)).Append(Wide(title, 15, true) + (beside == "" ? 0 : 60)));
        var c = CardOf(w); float iw = w - 2, y = Headed(c, title, beside);
        for (int i = 0; i < d.Sessions.Count; i++)
        {
            var s = d.Sessions[i]; float x = CardPad;
            c.Add(new Bx { X = x, Y = y + 2, W = 4, H = 18, Fill = s.Kind == 7 ? Accent(f.Colour) : Kinds[Math.Clamp(s.Kind, 0, 8)], Round = 2 }); x += 14;
            float tw = s.Time == "" ? 0 : Wide(s.Time, 14.5f, true) + 6;
            if (tw > 0) T(c, iw - CardPad - tw, y, tw, s.Time, 14.5f, White, true, 1);
            y = Say(c, y, Name(s), 14.5f, d.Passed ? Soft : White, s.Kind == 7, -1, x, CardPad + (tw > 0 ? tw + 10 : 0)) + 5;
        }
        if (d.Sessions.Count == 0) y = Say(c, y, "No events", 14, Soft) + 5;
        return Closed(c, y + 5);
    }
    // "Thursday 6 October"
    internal static string Dated(string day)
    {
        var (y, m, d) = TransferPlan.DateOf(day);
        return y == 0 ? day ?? "" : $"{new DateTime(y, m, d).DayOfWeek} {d} {Months[m]}";
    }

    // ---- the Data Hub ------------------------------------------------------------------------------------------------------------------------------

    internal static Bx FiguresCard(HomeFacts f)
    {
        var (head, good, points) = ReportPlan.Told(f.Summary, f.Us.Team.Name, f.Wheel);
        var c = CardOf(400);
        float y = Headed(c, "Data Hub");
        if (head != "") y = Say(c, y, head, 15, good > 0 ? Olr.Good : good < 0 ? Loss : White, true) + 4;
        foreach (string p in points.Take(5)) { c.Add(new Bx { X = CardPad, Y = y + 7, W = 5, H = 5, Fill = Olr.Accent, Round = 2 }); y = Say(c, y, p, 13.5f, Txt, false, -1, CardPad + 15) + 4; }
        if (head == "" && points.Count == 0) y = Say(c, y, "Team performance against the league", 14, Soft) + 4;
        return Closed(c, y + 6);
    }
}
