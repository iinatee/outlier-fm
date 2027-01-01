using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Over Time and Past Seasons as drawn (Fm Skin/datahub/over-time-v1; OverRule has the why): what stands where. No Unity or FM types here (tests: OverTests.cs; pictures: tools/club-preview, "over-").
internal static class OverPlan
{
    internal const float MinW = 1980, MinH = 800, Left = 24, LineY = 66, LineH = 176, Slot = 20;      // Slot: where the matches stand in the line's tile, from its top
    private const float Chip = 32, Bars = 96;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    internal static Bx Build(OverFacts f, OverPick p, float w, float h, Func<string, Named> who, bool on, int left)
    {
        var page = new Bx { W = w, H = h }; Head(page, f, p, w); float wide = w - 2 * Left;
        if (!on) Empty(page, w, h, "Statistics aren't being kept", "KeepStatistics is off in outlier.cfg, or this career could not be read. The log says which, under seasonkeep.");
        else if (f.Seasons.Count == 0 || !p.Past && f.Matches.Count == 0) Empty(page, w, h, left != 0 ? "Reading your matches" : "No matches yet", left < 0 ? "They come by themselves in a moment." : left > 0 ? $"{left} still to come from FM." : "Each match is kept by itself once it has been played.");
        else if (p.Past) Past(page, f, p, w, h, who);
        else Periods(page, f, p, w, h, who, left);
        if (page.Kids.Find(k => k.Key == "menu") is { } menu) { page.Kids.Remove(menu); page.Kids.Add(menu); } return page;
    }

    private static void Empty(Bx page, float w, float h, string head, string words)
    {
        var t = page.Add(new Bx { Key = "none", X = Left, Y = LineY, W = w - 2 * Left, H = h - LineY - 20 }); T(t, 0, t.H / 2 - 40, t.W, head, 18, Txt, true, 0); T(t, 0, t.H / 2 - 8, t.W, words, 15, Soft, false, 0);
    }

    // ---- the head ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static float Free(string s, float size, bool bold = false) => (float)Math.Ceiling(Wide(s, size, bold) * 1.02f) + 2;
    private static float Pick(Bx t, float x, string text, bool on, string act, bool can = true, bool edge = false, float pad = 22)
    {
        float w = Free(text, 14, true) + pad; var b = t.Add(new Bx { X = x, Y = 16, W = w, H = Chip, Round = 4, Fill = on ? Olr.Action : null, Edge = edge ? Olr.ActionEdge : null, Do = can ? act : null, Lit = can && !on }); float o = edge ? 1 : 0; T(b, -o, 6 - o, w, text, 14, on ? White : can ? Second : Olr.Dim, on || edge, 0); return x + w + 4;
    }
    private const uint Second = Olr.Second;

    private static void Head(Bx page, OverFacts f, OverPick p, float w)
    {
        var t = page.Add(new Bx { Key = "head", W = w, H = 58 }); float x = Left, r, pad = 22;
        bool tactic = f.Changes.Count > 0; string now = p.Period.StartsWith("tactic", StringComparison.Ordinal) ? tactic ? "tactic" : "10" : p.Period; bool own = now == "own"; string comp = (p.Comp == "" ? "All competitions" : p.Comp) + " \u25be", season = f.Season < 0 ? "" : f.Seasons[f.Season] + " \u25be";
        var spans = new List<(string K, string S)> { ("tactic", "Since tactic change"), ("5", "Last 5"), ("10", "Last 10"), ("jan", "Since January"), ("all", "Whole season") }; if (own) spans.Add(("own", "As dragged")); var with = new[] { ("before", "The time before"), ("same", "Same number before"), ("season", "Whole season"), ("last", "Last season") };
        if (!p.Past)
        {
            // as much room beside each word as there is: a competition's name may be long
            var all = spans.Select(q => q.S).Concat(with.Select(q => q.Item2)).Append("Periods").Append("Past seasons").ToList(); if (season != "") all.Add(season); if (f.Comps.Count > 1) all.Add(comp); pad = (float)Math.Floor(Math.Clamp((w - 2 * Left - Free("Compared with", 14) - 84 - all.Sum(q => Free(q, 14, true) + 4)) / all.Count, 8, 22));
        }
        float Right(float right, string text, bool on, string act, bool edge = false) { float q = Free(text, 14, true) + pad; Pick(t, right - q, text, on, act, true, edge, pad); return right - q - 4; }
        r = Right(w - Left, "Past seasons", p.Past, "view:past"); r = Right(r, "Periods", !p.Past, "view:now") - 16;
        if (p.Past)
        {
            if (f.League != null || p.Whole) { r = Right(r, "Whole league", p.Whole, "whole:1"); r = Right(r, "Team and squad", !p.Whole, "whole:0"); }
            for (int i = Math.Max(0, f.Seasons.Count - 9); i < f.Seasons.Count; i++) x = Pick(t, x, f.Seasons[i] + (i == f.Seasons.Count - 1 ? " so far" : ""), i == f.Season, "season:" + f.Seasons[i]); return;
        }
        float end = r; if (season != "") { end = r; r = Right(r, season, false, "menu:season", true) - 8; if (p.Menu == "season") Menu(page, f, p, end); } end = r; if (f.Comps.Count > 1) { Right(r, comp, false, "menu:comp"); if (p.Menu == "comp") Menu(page, f, p, end); }
        foreach (var (k, s) in spans) x = Pick(t, x, s, now == k, "period:" + k, k != "tactic" || tactic, false, pad); x += 20; T(t, x, 22, Free("Compared with", 14), "Compared with", 14, Mute); x += Free("Compared with", 14) + 8;
        foreach (var (k, s) in with) x = Pick(t, x, s, !own && p.With == k, "with:" + k, k != "last" || f.Season > 0, false, pad);
    }

    // Under its button, both ending at the right; over everything else of the page (Build puts it last)
    private static void Menu(Bx page, OverFacts f, OverPick p, float right)
    {
        var l = p.Menu == "season" ? f.Seasons.AsEnumerable().Reverse().Select(s => (s, "season:" + s, f.Season >= 0 && s == f.Seasons[f.Season])).ToList() : f.Comps.Select(c => (c, "comp:" + c, c == p.Comp)).Prepend(("All competitions", "comp:", p.Comp == "")).ToList(); if (l.Count > 16) l = l.Take(16).ToList();
        float wide = Math.Max(150, l.Max(q => Free(q.Item1, 14, true)) + 32); var back = new Bx { Key = "menu", W = page.W, H = page.H, Do = "shut" }; var t = back.Add(new Bx { X = right - wide, Y = 52, W = wide, H = l.Count * 32 + 10, Fill = Olr.Lifted, Edge = Olr.EdgeStrong, Round = 6, Solid = true });
        for (int i = 0; i < l.Count; i++) { var b = t.Add(new Bx { X = 4, Y = 4 + i * 32, W = wide - 10, H = 32, Round = 4, Do = l[i].Item2, Lit = !l[i].Item3, Fill = l[i].Item3 ? Olr.Picked : null }); T(b, 10, 6, wide - 30, l[i].Item1, 14, Txt, l[i].Item3); }
        page.Add(back);
    }

    // ---- periods -----------------------------------------------------------------------------------------------------------------------------------------------------

    internal static float Step(OverFacts f, float w) => (w - 2 * Left) / Math.Max(1, f.Matches.Count);      // how wide a match is on the line
    private static string Nth(double n) { int i = (int)Math.Round(n); return i + (i % 100 is 11 or 12 or 13 ? "th" : (i % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" }); }
    internal static string Say(double v, char how) => double.IsNaN(v) ? "-" : how switch { 'p' => v.ToString("0", Inv) + "%", '2' => v.ToString("0.00", Inv), '0' => v.ToString("0", Inv), _ => v.ToString(Math.Abs(v) >= 100 ? "0" : "0.0", Inv) };
    private static uint Ink(float at) => float.IsNaN(at) ? Txt : Scale.Band(at);

    private static void Periods(Bx page, OverFacts f, OverPick p, float w, float h, Func<string, Named> who, int left)
    {
        float wide = w - 2 * Left; Line(page, f, w, wide); float y = LineY + LineH + 6;
        var s = page.Add(new Bx { Key = "sum", X = Left, Y = y, W = wide, H = 30 }); float half = (float)Math.Floor(wide * 0.505f);
        void Said(float x, float room, string name, OverSum q)
        {
            string a = $"{name}: {q.N} {(q.N == 1 ? "match" : "matches")}"; T(s, x, 3, Free(a, 16, true), a, 16, White, true); if (q.N == 0) return; float at = x + Free(a, 16, true) + 14;
            foreach (string t in new[] { $"{q.Won} won, {q.Drawn} drawn, {q.Lost} lost", $"{q.Home} home, {q.Away} away", double.IsNaN(q.Place) ? "" : $"opponents {Nth(q.Place)} on average" }) if (t != "" && at + Free(t, 14) < x + room) { T(s, at, 5, Free(t, 14), t, 14, Soft); at += Free(t, 14) + 14; }
        }
        Said(0, half - 30, f.Early, f.Was); Said(half + 24, wide - half - 24, f.Late, f.Is); y += 38; float foot = h - 40, high = foot - y - 8;
        if (f.Man != null) One(page, f, Left, y, half - 20, high, who); else Team(page, f, Left, y, half - 20, high);
        page.Add(new Bx { Key = "mid", X = Left + half, Y = y, W = 1, H = high, Fill = Olr.Rule }); Men(page, f, p, Left + half + 24, y, wide - half - 24, high, who);
        var k = page.Add(new Bx { Key = "foot", X = Left, Y = foot, W = wide, H = 32 }); k.Add(new Bx { W = wide, H = 1, Fill = Olr.Rule }); float q = 0; void Word(string t) { T(k, q, 9, Free(t, 13), t, 13, Mute); q += Free(t, 13) + 24; } void Dot(Action<IPen> d, string sig) { k.Add(new Bx { X = q, Y = 11, W = 14, H = 14, Draw = d, Sig = sig }); q += 20; }
        Word("Bars: expected goals for, less those against"); Dot(c => c.Ring(7, 7, 5, White, 1, 2), "ring"); Word(f.Early); Dot(c => c.Disc(7, 7, 5.5f, Scale.Good, 1), "disc" + Scale.Good); Word(f.Late + ", in the colour of its rating");
        if (f.League != null) { Dot(c => c.Line(7, 0, 7, 14, Mute, 1, 1.5f, true), "dash"); Word("League median"); Word(f.Man != null ? $"Left end: the lowest of the league's players, right end: the highest, as of {Day(f.League.Day)}" : $"Left end: the league's worst club, right end: its best, as of {Day(f.League.Day)}"); } else Word("The league's figures come once the league has been read");
        string more = left > 0 ? $"{left} matches still to be read" : f.Thin > 0 ? $"FM has only the result of {f.Thin} {(f.Thin == 1 ? "match" : "matches")}" : ""; if (more != "" && q + Free(more, 13) < wide) T(k, wide - Free(more, 13), 9, Free(more, 13), more, 13, Soft, false, 1);
    }
    private static string Day(int day) { var d = BookRule.Date(day); return d.ToString("d MMM yyyy", Inv); }

    private static void Line(Bx page, OverFacts f, float w, float wide)
    {
        var t = page.Add(new Bx { Key = "line", X = Left, Y = LineY, W = wide, H = LineH }); int n = f.Matches.Count; float one = Step(f, w), mid = Slot + 8 + Bars * 0.56f; double most = Math.Max(1.2, f.Bars.Where(b => !double.IsNaN(b)).Select(Math.Abs).DefaultIfEmpty(1).Max());
        int a0 = f.A0, a1 = f.A1, b0 = f.B0, b1 = f.B1; bool In(int i) => i >= b0 && i < b1 || i >= a0 && i < a1; var won = f.Matches.Select(m => Math.Sign(m.For - m.Against)).ToArray(); var bars = f.Bars; var cuts = f.Changes.ConvertAll(c => c.At);
        string sig = $"{a0},{a1},{b0},{b1}|{string.Join(",", bars.Select(b => b.ToString("0.00", Inv)))}|{string.Concat(won.Select(x => x + 1))}|{string.Join(",", cuts)}|{Scale.Good}";
        t.Add(new Bx { W = wide, H = LineH, Sig = sig, Draw = c =>
        {
            if (a1 > a0) c.Rect(a0 * one + 1, Slot, (a1 - a0) * one - 2, Bars + 24, Olr.Bar, 1); if (b1 > b0) c.Rect(b0 * one + 1, Slot, (b1 - b0) * one - 2, Bars + 24, Olr.Action, 0.75f); c.Line(0, mid + 12, wide, mid + 12, Mute, 0.5f, 1);
            for (int i = 0; i < n; i++)
            {
                float x = (i + 0.5f) * one, a = In(i) ? 1 : 0.4f, bw = Math.Min(28, one * 0.5f); c.Disc(x, Slot + 10, Math.Min(4, one * 0.2f), Went(won[i]), a); if (double.IsNaN(bars[i])) continue; float h = (float)(bars[i] / most * Bars * 0.44f); uint ink = i >= b0 && i < b1 && h > 0 ? Olr.Accent : Mute;
                if (h > 0) c.Rect(x - bw / 2, mid + 12 - Math.Max(1, h), bw, Math.Max(1, h), ink, a); else c.Rect(x - bw / 2, mid + 12, bw, Math.Max(1, -h), Olr.Dim, a);
            }
            foreach (int k in cuts) c.Line(k * one, Slot - 1, k * one, Slot + Bars + 24, k == b0 ? Gold : Mute, k == b0 ? 1 : 0.8f, k == b0 ? 2 : 1, k != b0);
            void Grip(float x) { x = Math.Clamp(x, 3, wide - 3); c.Rect(x - 2.5f, Slot + 48, 5, 36, White, 0.95f); }
            if (n > 1) { if (a1 > a0) { Grip(a0 * one + 3); Grip(a1 * one - 4); } if (b1 > b0) { Grip(b0 * one + 4); Grip(b1 * one - 3); } }
        } });
        float end = -1; for (int i = 0; i < f.Changes.Count; i++) { var c = f.Changes[i]; float ww = Free(c.Name, 13, true) + 6, x = Math.Clamp(c.At * one - ww / 2, 0, wide - ww); if (x < end) continue; end = x + ww + 6; var b = t.Add(new Bx { X = x, W = ww, H = 20, Do = $"period:tactic:{i}", Lit = true, Round = 3 }); T(b, 0, 0, ww, c.Name, 13, c.At == b0 ? White : Soft, true, 0); }
        // all of them as FM names them, on two lines where one is too short; or all by three letters, two clubs of a city apart. Under 30 a match none
        float room = one - 6; var names = f.Matches.ConvertAll(m => Split(m.Opp, room)); if (names.Any(q => q == null)) names = f.Matches.ConvertAll(m => room >= 24 ? Code(m.Opp) : "");
        for (int i = 0; i < n; i++)
        {
            var m = f.Matches[i]; string name = names[i];
            var b = t.Add(new Bx { X = i * one, Y = Slot, W = one, H = LineH - Slot, Do = n > 1 && i > 0 ? "from:" + i : null, TipTitle = $"{(m.Home ? $"{m.Team} {m.For}-{m.Against} {m.Opp}" : $"{m.Opp} {m.Against}-{m.For} {m.Team}")}", Tip = new() { ("Date", Day(m.Day)), ("Competition", m.Comp) } });
            if (!double.IsNaN(f.Bars[i])) b.Tip.Add(("Expected goals, for less against", f.Bars[i].ToString("+0.00;-0.00;0.00", Inv))); if (m.Shape != "") b.Tip.Add(("Formation", m.Shape)); if (m.Thin) b.Tip.Add(("Figures", "FM has only the result")); string[] rows = name.Split('\n'); for (int k = 0; k < rows.Length; k++) if (rows[k] != "") T(b, 0, Bars + 29 + k * 15, one, rows[k], 12, In(i) ? Soft : Olr.Dim, false, 0);
        }
    }

    private static string Split(string name, float room)
    {
        if (Free(name, 12) <= room) return name; for (int at = name.IndexOf(' '); at > 0; at = name.IndexOf(' ', at + 1)) if (Free(name[..at], 12) <= room && Free(name[(at + 1)..], 12) <= room) return name[..at] + "\n" + name[(at + 1)..]; return null;
    }
    internal static string Code(string name)
    {
        var w = name.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Select(q => new string(q.Where(char.IsLetter).ToArray())).Where(q => q.Length > 1).ToList(); if (w.Count == 0) return ""; string s = w.Count > 1 ? w[0][..1] + w[^1][..2] : w[0][..Math.Min(3, w[0].Length)]; return s.ToUpperInvariant();
    }

    // The bar of a figure: where the two stand between the worst and the best, the median dotted
    private static void Dumb(Bx row, float x, float w, float rowH, float was, float at)
    {
        uint ink = Ink(at); row.Add(new Bx { X = x - 8, W = w + 16, H = rowH, Sig = $"{was:0.000}|{at:0.000}|{ink}|{w}", Draw = c =>
        {
            float y = rowH / 2; float X(float v) => 8 + v * w; c.Rect(8, y - 2, w, 4, Olr.Rule, 1); c.Line(X(0.5f), y - 11, X(0.5f), y + 11, Mute, 0.8f, 1, true);
            if (!float.IsNaN(was) && !float.IsNaN(at)) c.Rect(Math.Min(X(was), X(at)), y - 2, Math.Abs(X(at) - X(was)), 4, ink, 0.75f); if (!float.IsNaN(was)) { c.Disc(X(was), y, 5, Olr.Deep, 1); c.Ring(X(was), y, 5, White, 1, 2); } if (!float.IsNaN(at)) c.Disc(X(at), y, 6, ink, 1);
        } });
    }

    private static void Lines(Bx t, OverFacts f, List<OverLine> l, float y, float w, float high, string ruler)
    {
        float a = Math.Min(238, w * 0.285f), b = a + 78, c = b + 84, e = w - 134, heads = l.Select(q => q.Group).Where(g => g != "").Distinct().Count(), one = Math.Min(38, (high - y - 26 - heads * 27) / Math.Max(1, l.Count)); one = (float)Math.Floor(one);
        T(t, a - 20, y, 92, f.Early, 13, Mute); T(t, b, y, 70, f.Late, 13, Mute); T(t, c, y, e - c - 10, ruler, 13, Mute); T(t, e, y, 130, "The change", 13, Mute); y += 24; string g = "";
        foreach (var q in l)
        {
            if (q.Group != g) { g = q.Group; T(t, 0, y + 3, 200, g, 14, Head_, true); y += 27; } Hair(t, 0, y, w); var r = Box(t, 0, y, w, one); float m = one / 2; T(r, 0, m - 10, a - 24, q.Name, 14.5f); T(r, a - 20, m - 10, 90, Say(q.Was, q.How), 14.5f, Soft); T(r, b, m - 10, 76, Say(q.Is, q.How), 14.5f, Ink(q.At), true);
            if (float.IsNaN(q.At) && float.IsNaN(q.WasAt)) { if (f.League != null) T(r, c, m - 9, e - c - 20, "Not in the league's figures", 13, Olr.Dim); } else Dumb(r, c, e - c - 24, one, q.WasAt, q.At); T(r, e, m - 10, 132, q.Word, 14, q.Word == "Clear" ? White : q.Word == "Likely" ? Olr.Second : Mute, q.Word == "Clear"); y += one;
        }
    }
    private const uint Head_ = Olr.Accent;

    private static void Team(Bx page, OverFacts f, float x, float y, float w, float h) { var t = page.Add(new Bx { Key = "team", X = x, Y = y, W = w, H = h }); T(t, 0, 0, 200, "Team, per match", 13, Mute); Lines(t, f, f.Lines, 0, w, h, "Against the league"); }

    // A player's own figures in the place of the team's
    private static void One(Bx page, OverFacts f, float x, float y, float w, float h, Func<string, Named> who)
    {
        var t = page.Add(new Bx { Key = "team", X = x, Y = y, W = w, H = h }); Player(t, 0, 16, w - 200, who(f.Man.Name), 30, 16, true); var b = t.Add(new Bx { X = w - 130, Y = 2, W = 130, H = 28, Round = 4, Edge = Olr.ActionEdge, Do = "man:" + f.Man.Name, Lit = true }); T(b, -1, 3, 130, "Team figures", 13.5f, Txt, true, 0);
        T(t, 0, 42, 200, "Per 90 minutes", 13, Mute); if (f.ManLines.Count > 0) Lines(t, f, f.ManLines, 42, w, h, "Against " + Part(f.Man.Pos)); else T(t, 0, 80, w, "FM has no figures of theirs in these matches", 15, Soft);
    }
    private static string Part(string pos) => GroupRule.Of(pos) is { } g ? "the league's " + (g switch { "GK" => "goalkeepers", "DEF" => "defenders", "MID" => "midfielders", _ => "attackers" }) : "the league";

    private static void Men(Bx page, OverFacts f, OverPick p, float x, float y, float w, float h, Func<string, Named> who)
    {
        var t = page.Add(new Bx { Key = "men", X = x, Y = y, W = w, H = h }); float e = w - 78, d = e - w * 0.33f, c = d - 66, b = c - 66, a2 = b - 72, a1 = a2 - 92;
        T(t, 38, 0, 200, "Player", 13, Mute); T(t, a1, 0, 90, f.Early == "Before" ? "Mins before" : f.Early == "Season" ? "Mins season" : "Mins last", 13, Mute); T(t, a2, 0, b - a2 - 2, f.Late, 13, Mute); T(t, b, 0, c - b - 2, f.Early == "Last season" ? "Last" : f.Early, 13, Mute); T(t, c, 0, d - c - 2, f.Late, 13, Mute); T(t, d, 0, e - d + 70, "Data score, against their part of the team", 13, Mute);
        var all = f.Men; const float one = 38; string sig = $"men{all.Count}"; ulong holds = 17; foreach (var m in all) foreach (char ch in $"{m.Name}{m.WasMins:0}{m.Mins:0}{m.Was}{m.Score}{f.Early}{Scale.Good}{p.Man == m.Name}") holds = holds * 31 + ch;
        t.Add(new Bx { Y = 24, W = w, H = h - 24, Scrolls = true, Sig = sig, Holds = holds, Rows = all.Count, RowH = one, Row = i =>
        {
            var m = all[i]; var r = new Bx { Y = i * one, W = w - 8, H = one, Do = "man:" + m.Name, Lit = true, Fill = p.Man == m.Name ? Olr.Picked : null }; Hair(r, 0, 0, w - 8); var n = who(m.Name); float room = a1 - 40; Player(r, 0, one / 2, room - 46, n, 26, 14.5f, true); float after = 34 + 21 + Full(Fitted(n.Name, room - 46 - 55, 14.5f, true, true), 14.5f, true) + 8; if (after + 30 < a1) T(r, after, one / 2 - 9, 36, m.Pos, 12.5f, Mute);
            T(r, a1, 9, 70, m.WasMins > 0 ? N(m.WasMins) : "-", 14, Soft); T(r, a2, 9, 66, m.Mins > 0 ? N(m.Mins) : "-", 14, Soft); T(r, b, 9, 50, m.Was?.ToString() ?? "-", 14.5f, Soft); T(r, c, 9, 50, m.Score?.ToString() ?? "-", 14.5f, m.Score is { } q ? Scale.Band(q) : Mute, true);
            string why = f.League == null ? "" : m.Mins < OverRule.Least ? m.Mins > 0 ? "Under 180 minutes in this period" : "Didn't play in this period" : m.WasMins < OverRule.Least && m.Score != null ? m.WasMins > 0 ? "Under 180 minutes before" : "Didn't play before" : ""; if (why != "" && m.Score == null) T(r, d, 9, e - d + 60, why, 13, Mute); else if (m.Was != null || m.Score != null) Dumb(r, d + 6, e - d - 26, one, m.Was / 100f ?? float.NaN, m.Score / 100f ?? float.NaN);
            if (m.Change is { } z) T(r, e, 9, 62, z > 0 ? "+" + z : z.ToString(), 14.5f, White, true, 1); return r;
        } });
    }

    // ---- past seasons -----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Past(Bx page, OverFacts f, OverPick p, float w, float h, Func<string, Named> who)
    {
        float wide = w - 2 * Left; var t = page.Add(new Bx { Key = "line", X = Left, Y = 64, W = wide, H = 34 }); string head = $"{(p.Whole ? f.League?.Comp : f.Club)}, {f.Seasons[f.Season]}"; T(t, 0, 2, Free(head, 20, true), head, 20, White, true); float x = Free(head, 20, true) + 24;
        foreach (string s in new[] { p.Whole ? "" : f.League?.Comp ?? "", f.Matches.Count == 0 || p.Whole ? "" : $"{f.Matches.Count} matches, {(f.Thin == 0 ? "all with figures" : $"{f.Matches.Count - f.Thin} with figures")}", f.Is.N == 0 || p.Whole ? "" : $"{f.Is.Won} won, {f.Is.Drawn} drawn, {f.Is.Lost} lost", f.League != null ? $"League figures as of {Day(f.League.Day)}" : "The league's figures of this season weren't kept" }) if (s != "") { T(t, x, 7, Free(s, 14), s, 14, Soft); x += Free(s, 14) + 20; }
        float y = 108, foot = h - 40, high = foot - y - 8; var k = page.Add(new Bx { Key = "foot", X = Left, Y = foot, W = wide, H = 32 }); k.Add(new Bx { W = wide, H = 1, Fill = Olr.Rule });
        if (f.League == null) { var e = page.Add(new Bx { Key = "team", X = Left, Y = y, W = wide, H = high }); T(e, 0, high / 2 - 30, wide, "No league figures of this season", 18, Txt, true, 0); T(e, 0, high / 2, wide, "FM had already started its statistics anew when Outlier began to keep them. Its matches are under Periods.", 15, Soft, false, 0); return; }
        if (p.Whole) { League(page, f, Left, y, wide, high, who); T(k, 0, 9, wide, "Colours: where a club stands between the league's worst and best. Players with 900 minutes or more, by data score against their part of the team.", 13, Mute); return; }
        float half = (float)Math.Floor(wide * 0.48f); Years(page, f, Left, y, half - 24, high, who); page.Add(new Bx { Key = "mid", X = Left + half, Y = y, W = 1, H = high, Fill = Olr.Rule }); Squad(page, f, p, Left + half + 24, y, wide - half - 24, high, who);
        k.Add(new Bx { X = 0, Y = 16, W = 26, H = 2, Sig = "d", Draw = c => c.Line(0, 1, 26, 1, Mute, 1, 1.5f, true) }); string a = "League median"; T(k, 34, 9, Free(a, 13), a, 13, Mute); T(k, 34 + Free(a, 13) + 24, 9, wide - 200, f.Man != null ? "Dots: where they stood among the league's players of their part of the team" : "Dots: each season's place between the league's worst and best club, by league figures", 13, Mute);
    }

    private static void Years(Bx page, OverFacts f, float x, float y, float w, float h, Func<string, Named> who)
    {
        var t = page.Add(new Bx { Key = "team", X = x, Y = y, W = w, H = h }); bool man = f.Man != null; var l = man ? f.ManLines : f.Lines; float top = 0; if (man) { Player(t, 0, 16, w - 200, who(f.Man.Name), 30, 16, true); var b = t.Add(new Bx { X = w - 130, Y = 2, W = 130, H = 28, Round = 4, Edge = Olr.ActionEdge, Do = "man:" + f.Man.Name, Lit = true }); T(b, -1, 3, 130, "Team figures", 13.5f, Txt, true, 0); top = 42; }
        float a = w * 0.28f, c = w * 0.40f, d = w * 0.54f, e = w - 20; int n = f.Seasons.Count; T(t, 0, top, 200, man ? "Per 90 minutes" : "Team, per match", 13, Mute); T(t, a, top, 90, f.Seasons[f.Season], 13, Mute); T(t, c, top, 120, man ? "Better than" : "In the league", 13, Mute); if (n > 1) { T(t, d - 10, top, 90, f.Seasons[0], 13, Mute); T(t, e - 90, top, 100, f.Seasons[^1], 13, Mute, false, 1); }
        top += 24; float one = (float)Math.Floor(Math.Min(54, (h - top) / Math.Max(1, l.Count)));
        foreach (var q in l)
        {
            Hair(t, 0, top, w); var r = Box(t, 0, top, w, one); float m = one / 2; T(r, 0, m - 10, a - 8, q.Name, 14.5f); T(r, a, m - 10, c - a - 6, Say(q.Is, q.How), 14.5f, Ink(q.At), true); T(r, c, m - 10, d - c - 16, man ? float.IsNaN(q.At) ? "-" : $"{Math.Round(q.At * 100)}%" : q.Place > 0 ? Nth(q.Place) + (q.Of > 0 ? $" of {q.Of}" : "") : "-", 14, Soft);
            var at = q.Years.ConvertAll(v => v.At); int me = f.Season; r.Add(new Bx { X = d - 8, W = e - d + 16, H = one, Sig = string.Join(",", at.Select(v => v.ToString("0.000", Inv))) + me + Scale.Good, Draw = p =>
            {
                float X(int i) => 8 + (n == 1 ? (e - d) / 2 : (e - d) * i / (n - 1)); float Y(float v) => one - 9 - v * (one - 18); p.Line(8, Y(0.5f), 8 + e - d, Y(0.5f), Mute, 0.6f, 1, true); int last = -1;
                for (int i = 0; i < n; i++) { if (float.IsNaN(at[i])) continue; if (last == i - 1 && last >= 0) p.Line(X(last), Y(at[last]), X(i), Y(at[i]), Mute, 1, 2); last = i; } for (int i = 0; i < n; i++) if (!float.IsNaN(at[i])) { if (i == me) p.Disc(X(i), Y(at[i]), 7, White, 1); p.Disc(X(i), Y(at[i]), i == me ? 5 : 4.5f, Ink(at[i]), 1); }
            } }); top += one;
        }
    }

    private static void Squad(Bx page, OverFacts f, OverPick p, float x, float y, float w, float h, Func<string, Named> who)
    {
        var t = page.Add(new Bx { Key = "men", X = x, Y = y, W = w, H = h }); int n = f.Seasons.Count, from = Math.Max(0, n - 6); if (f.Season < from) from = f.Season; int shown = Math.Min(6, n - from); float a = w * 0.34f, b = a + 92, step = Math.Min(130, (w - b - 8) / Math.Max(1, shown)); T(t, 38, 0, 200, "Player", 13, Mute); T(t, a, 0, 80, "Minutes", 13, Mute); for (int i = 0; i < shown; i++) T(t, b + i * step, 0, step, f.Seasons[from + i], 13, from + i == f.Season ? Txt : Mute, from + i == f.Season);
        var all = f.Men; const float one = 40; ulong holds = 17; foreach (var m in all) foreach (char ch in $"{m.Name}{m.Mins:0}{string.Join(",", m.Years)}{Scale.Good}{p.Man == m.Name}{f.Season}") holds = holds * 31 + ch;
        t.Add(new Bx { Y = 24, W = w, H = h - 52, Scrolls = true, Sig = "squad" + f.Season, Holds = holds, Rows = all.Count, RowH = one, Row = i =>
        {
            var m = all[i]; var r = new Bx { Y = i * one, W = w - 8, H = one, Do = "man:" + m.Name, Lit = true, Fill = p.Man == m.Name ? Olr.Picked : null }; Hair(r, 0, 0, w - 8); var v = who(m.Name); Player(r, 0, one / 2, a - 60, v, 26, 14.5f, true); float after = 55 + Full(Fitted(v.Name, a - 115, 14.5f, true, true), 14.5f, true) + 8; if (after + 30 < a) T(r, after, one / 2 - 9, 36, m.Pos, 12.5f, Mute);
            T(r, a, 10, 80, N(m.Mins), 14, Soft); for (int k = 0; k < shown; k++) { int? s = m.Years[from + k]; T(r, b + k * step, 10, step, s?.ToString() ?? "-", 14.5f, s is { } q ? Scale.Band(q) : Olr.Dim, from + k == f.Season); } return r;
        } });
        T(t, 0, h - 24, w, "Data score of each season against their part of the team, from 300 minutes. Press a row for every figure behind it.", 13, Mute);
    }

    private static void League(Bx page, OverFacts f, float x, float y, float w, float h, Func<string, Named> who)
    {
        float cut = (float)Math.Floor(w * 0.68f); var t = page.Add(new Bx { Key = "team", X = x, Y = y, W = cut - 24, H = h }); var cols = f.Clubs.Count > 0 ? f.Clubs[0].Lines : new(); float a = 210, step = (cut - 24 - a) / Math.Max(1, cols.Count), one = (float)Math.Floor(Math.Min(38, (h - 58) / Math.Max(1, f.Clubs.Count)));
        for (int i = 0; i < cols.Count; i++) t.Add(new Bx { X = a + i * step, Y = 0, W = step - 2, H = 54, Text = cols[i].Name, Size = step < 84 ? 10.5f : 12.5f, Ink = Mute, Wrap = true }); float top = 58;
        foreach (var (name, l, ours) in f.Clubs) { Hair(t, 0, top, t.W); var r = t.Add(new Bx { Y = top, W = t.W, H = one, Fill = ours ? UsMark : null, FillA = UsWash }); float m = one / 2 - 10; T(r, 6, m, a - 12, name, 14, ours ? UsInk : Txt, ours); for (int i = 0; i < l.Count; i++) T(r, a + i * step, m, step - 6, Say(l[i].Is, l[i].How), 14, Ink(l[i].At), true); top += one; }
        page.Add(new Bx { Key = "mid", X = x + cut, Y = y, W = 1, H = h, Fill = Olr.Rule }); var b = page.Add(new Bx { Key = "men", X = x + cut + 24, Y = y, W = w - cut - 24, H = h }); float e = b.W - 60, d = e - 90; T(b, 38, 34, 200, "Player", 13, Mute); T(b, d, 34, 80, "Minutes", 13, Mute); T(b, e - 30, 34, 88, "Data score", 13, Mute, false, 1); var all = f.Best; const float row = 38; ulong holds = 17; foreach (var m in all) foreach (char ch in $"{m.Name}{m.Mins:0}{m.Score}{Scale.Good}") holds = holds * 31 + ch;
        b.Add(new Bx { Y = 58, W = b.W, H = h - 58, Scrolls = true, Sig = "best" + f.Season, Holds = holds, Rows = all.Count, RowH = row, Row = i => { var m = all[i]; var r = new Bx { Y = i * row, W = b.W - 8, H = row }; Hair(r, 0, 0, b.W - 8); var v = who(m.Name); Player(r, 0, row / 2, d - 60, v, 26, 14.5f, true); float after = 55 + Full(Fitted(v.Name, d - 115, 14.5f, true, true), 14.5f, true) + 8; if (after + 30 < d) T(r, after, row / 2 - 9, 36, m.Pos, 12.5f, Mute); T(r, d, 9, 80, N(m.Mins), 14, Soft); T(r, e, 9, 48, m.Score?.ToString() ?? "-", 14.5f, m.Score is { } q ? Scale.Band(q) : Mute, true, 1); return r; } });
    }

    // Which end of the two times is under this point of the line, and the gap between two matches nearest to it. x, y: in the tile (-1: none). Where two ends meet, the side it is on says which
    internal static int End(OverFacts f, float w, float x, float y)
    {
        if (f.Matches.Count < 2 || y < Slot || y > Slot + Bars + 24) return -1; float one = Step(f, w), best = Math.Min(14, one * 0.45f); int o = -1;
        var ends = f.A1 > f.A0 ? new[] { (2, f.B0), (3, f.B1), (1, f.A1), (0, f.A0) } : new[] { (2, f.B0), (3, f.B1) };
        foreach (var (k, at) in ends) { float d = Math.Abs(x - at * one); if (d < best || d == best && k == 1 && x < at * one) { best = d; o = k; } } if (o == 2 && f.A1 == f.B0 && f.A1 > f.A0 && x < f.B0 * one) o = 1; return o;
    }
    internal static int Gap(OverFacts f, float w, float x) => Math.Clamp((int)Math.Round(x / Step(f, w)), 0, f.Matches.Count);

    // Run once at the start screen on a thread of its own (Warm): a small made-up season, so that the first real one finds the code compiled
    internal static void Exercise()
    {
        var b = new Book { Career = "x" }; for (int i = 0; i < 8; i++) { var m = new BookMatch { Day = 1000 + i * 7, Team = "A", Opp = "B C", Comp = "L", Shape = i < 4 ? "4-4-2" : "4-3-3", For = i % 3, Against = 1, Us = Book.Row(b.TeamKeys, new[] { "ExpectedGoals", "TotalShots" }, new[] { 1.0 + i * 0.1, 9 + i }), Them = new[] { 1.0, 9 } }; for (int k = 0; k < 11; k++) m.Men.Add(new BookMan { Name = "P " + k, Pos = k == 0 ? 1 : 16, Began = true, Mins = 90, V = Book.Row(b.ManKeys, new[] { "TotalShots" }, new[] { 1.0 }) }); b.Put(m); }
        foreach (bool past in new[] { false, true }) { var p = new OverPick { Past = past }; var q = Build(OverRule.Work(b, p, "A", 1060), p, 1980, 860, n => new Named(n), true, 0); foreach (var k in q.Every()) foreach (var x in k.Every()) foreach (var z in x.Every()) { } }
    }
}
