using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// 0.10.16: Club > Club History as Nathan approved it (22 Dec 19:11), from what FM says of the club. No Unity or FM types here
// (tests: ClubPlanTests.cs; pictures: tools/club-preview).
internal static class ClubHistoryPlan
{
    internal static bool Fits(float w, float h) => ClubPlan.Fits(w, h);

    internal static Bx Build(HistoryFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float x1 = 17, w1 = (float)Math.Round((w - 34 - 12) * 0.6013f), x2 = x1 + w1 + 12, w2 = w - 17 - x2;
        float y1 = 13, low = h - 14, free = low - y1 - 24;
        float h1 = (float)Math.Round(free * 0.4203f), h3 = 195, h2 = free - h1 - h3, y2 = y1 + h1 + 12, y3 = y2 + h2 + 12;
        Trophies(page, f, x1, y1, w1, h1);
        Titles(page, f, x1, y2, w1, h2);
        Records(page, f, x1, y3, w1, h3);
        Best(page, f, x2, y1, w2, h1);
        League(page, f, x2, y2, w2, h2);
        Bosses(page, f, x2, y3, w2, h3);
        return page;
    }

    private static uint Accent(HistoryFacts f) => Sheet.Accent(f.Colour);
    private static HashSet<string> Leagues(HistoryFacts f) => f.Seasons.Select(s => s.Comp).ToHashSet();

    // ---- trophies --------------------------------------------------------------------------------------------------------------

    private static void Trophies(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "trophies", x, y, w, h, "Trophies");
        float iw = w - 2;
        bool mine = f.Mine && f.Began > 0;
        if (f.Began > 0) { float r = Tab(t, iw - 8, "Your time", mine, "time:mine", Accent(f)); Tab(t, r, "The club", !mine, "time:club", Accent(f)); }
        int Count(Trophy q) => mine ? q.WonIn.Count(z => z >= f.Began) : q.Won;
        int Last(Trophy q) => q.Last;
        var won = ClubRead.Cabinet(f.Honours, mine ? f.Began : 0);
        float cy = HeadH + 12, ch = h - 2 - cy - 46;
        if (won.Count == 0)
        {
            t.Add(new Bx { X = iw / 2 - 60, Y = cy + ch / 2 - 90, W = 100, H = 120, Art = "bowl-none" });
            T(t, 16, cy + ch / 2 + 42, iw - 32, !f.HonoursIn ? "Trophies not known" : mine ? "No trophies in your time yet" : "No trophies yet", 15, Txt, true, 0);
        }
        var leagues = Leagues(f);
        const float gap = 12;
        float cab = iw > 1300 ? 300 : 276;
        int big = Math.Min(3, won.Count), small = Math.Min(3, won.Count - big);
        for (int i = 0; i < big; i++)
        {
            var q = won[i]; var (shape, gold) = ClubRead.Art(q.Comp.Name, leagues);
            var c = t.Add(new Bx { X = 16 + i * (cab + gap), Y = cy, W = cab, H = ch, Fill = 0x18212B, Edge = Edge, Round = 8, TipTitle = q.Comp.Name, Tip = ClubPlan.TrophyTip(q) });
            float ih = ch - 2, th = ih - 88, tw = th / 1.2f;
            c.Add(new Bx { X = (cab - 2 - tw) / 2, Y = 14, W = tw, H = th, Art = $"{shape}-{(gold ? "gold" : "silver")}" });
            string n = Count(q).ToString(Inv); float nw = Wide(n, 38, true) * 0.85f + 4;
            c.Add(new Bx { X = 14, Y = ih - 47, W = 28, H = 28, Badge = q.Comp });
            c.Add(new Bx { X = 54, Y = ih - 54, W = cab - 2 - 54 - 18 - nw, H = Wide(q.Comp.Name, 14, true) > cab - 74 - nw ? 38 : 21, Text = q.Comp.Name, Size = Wide(q.Comp.Name, 14, true) > cab - 74 - nw ? 13 : 14, Ink = Txt, Bold = true, Wrap = true });
            if (Last(q) > 0 && Wide(q.Comp.Name, 14, true) <= cab - 74 - nw) T(c, 54, ih - 32, cab - 60 - 14 - nw, "Last won " + Last(q).ToString(Inv), 12, Soft);
            c.Add(new Bx { X = cab - 2 - 14 - nw, Y = ih - 58, W = nw, H = 50, Text = n, Size = 38, Ink = White, Bold = true, Narrow = true, Align = 1 });
        }
        float sx = 16 + 3 * (cab + gap), sw = iw - 16 - sx, sh = (ch - 17) / 3;
        for (int i = 0; i < small; i++)
        {
            var q = won[3 + i]; var (shape, gold) = ClubRead.Art(q.Comp.Name, leagues);
            var c = t.Add(new Bx { X = sx, Y = cy + i * (sh + 8.5f), W = sw, H = sh, Fill = 0x18212B, Edge = Edge, Round = 8, TipTitle = q.Comp.Name, Tip = ClubPlan.TrophyTip(q) });
            float ih = sh - 2, th = ih - 14;
            c.Add(new Bx { X = 14, Y = 7, W = th / 1.2f, H = th, Art = $"{shape}-{(gold ? "gold" : "silver")}" });
            string n = Count(q).ToString(Inv); float nw = Wide(n, 30, true) * 0.85f + 4, tx = 14 + th / 1.2f + 12, tw = sw - 2 - 14 - nw - 8 - tx;
            float size = Wide(q.Comp.Name, 13.5f, true) > tw ? 12 : 13.5f;
            T(c, tx, ih / 2 - 20, tw, q.Comp.Name, size, Txt, true);
            if (Last(q) > 0) T(c, tx, ih / 2 + 2, tw, "Last won " + Last(q).ToString(Inv), 12, Soft);
            c.Add(new Bx { X = sw - 2 - 14 - nw, Y = ih / 2 - 20, W = nw, H = 40, Text = n, Size = 30, Ink = White, Bold = true, Narrow = true, Align = 1 });
        }
        // what it comes to
        float ly = h - 2 - 34, lx = 16;
        void Say(string s, uint ink, bool bold = false) { float sw_ = Wide(s, 13, bold) + 5; T(t, lx, ly, sw_, s, 13, ink, bold); lx += sw_; }
        int all = f.Honours.Sum(q => q.Won), yours = ClubRead.WonSince(f.Honours, f.Began), rest = won.Count - big - small;
        if (f.Founded > 0) Say($"Founded in {f.Founded}.", 0xC9D2DC);
        if (f.Began > 0 && all > 0) { Say($"{yours} of {all}", ClubInk.Lift(Accent(f), 4.5), true); Say("trophies won since you took charge.", 0xC9D2DC); }
        else if (all > 0) { Say(all.ToString(Inv), White, true); Say(all == 1 ? "trophy won." : "trophies won.", 0xC9D2DC); }
        if (rest > 0) Say($"{rest} more {(rest == 1 ? "competition" : "competitions")} won: every one is in the list below.", Soft);
    }

    // ---- every title, by year ----------------------------------------------------------------------------------------------------

    private static void Titles(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "titles", x, y, w, h, "Every title");
        float iw = w - 2;
        uint accent = Accent(f);
        float r = iw - 16;
        void Key(string s, uint c, bool hollow)
        {
            float kw = Wide(s, 12) + 10;
            T(t, r - kw, 10, kw, s, 12, Soft);
            t.Add(hollow ? new Bx { X = r - kw - 15, Y = 11, W = 8, H = 16, Edge = c, Round = 2 } : new Bx { X = r - kw - 15, Y = 11, W = 8, H = 16, Fill = c, Round = 2 });
            r -= kw + 34;
        }
        Key("Runner-up", 0x8FA0B3, true);
        Key(f.Began > 0 ? "Won before" : "Won", Before, false);
        if (f.Began > 0) Key("Won under you", accent, false);

        var rows = f.Honours.Where(q => q.WonIn.Count + q.SecondIn.Count > 0).ToList();
        float top = HeadH, foot = 30, ph = h - 2 - top - foot;
        int most = (int)(ph / 21);
        if (rows.Count == 0) { T(t, 16, top + ph / 2 - 6, iw - 32, f.HonoursIn ? "No titles or finals on record" : "Titles and finals not known", 14, Soft, false, 0); return; }
        bool cut = rows.Count > most;
        // the scroll's own height where there are more than fit, 21 each
        float rh = cut ? 22 : Math.Min(39, ph / rows.Count), body = rh * rows.Count;
        const float left = 270, right = 26;
        int first = rows.SelectMany(q => q.WonIn.Concat(q.SecondIn)).Min();
        if (f.Founded > 0 && first - f.Founded < 40) first = Math.Min(first, f.Founded);
        int now = Math.Max(f.Now, rows.SelectMany(q => q.WonIn.Concat(q.SecondIn)).Max());
        int y0 = first / 10 * 10, y1 = Math.Max(now + 2, y0 + 20);
        float X(double yr) => left + (float)((iw - left - right) * (yr - y0) / (y1 - y0));
        int step = (y1 - y0) > 120 ? 20 : 10;
        for (int k = y0; k <= y1; k += step)
        {
            t.Add(new Bx { X = X(k), Y = top, W = 1, H = ph, Fill = Line, FillA = 0.09f });
            if (X(k) + 26 < iw) T(t, X(k) - 25, top + ph + 5, 50, k.ToString(Inv), 12, Soft, false, 0);
        }
        var view = t.Add(new Bx { Y = top, W = iw, H = ph, Scrolls = cut });
        for (int i = 0; i < rows.Count; i++)
        {
            var q = rows[i];
            var b = view.Add(new Bx { Y = i * rh, W = iw, H = rh, TipTitle = q.Comp.Name, Tip = ClubPlan.TrophyTip(q) });
            if (i % 2 == 0) { b.Fill = Line; b.FillA = 0.03f; }
            b.Add(new Bx { X = 14, Y = rh / 2 - 10, W = 20, H = 20, Badge = q.Comp });
            T(b, 44, rh / 2 - 10, left - 44 - 52, q.Comp.Name, Wide(q.Comp.Name, 13.5f) > left - 96 ? 12 : 13.5f, Txt);
            T(b, left - 54, rh / 2 - 11, 34, q.Won.ToString(Inv), 15, q.Won > 0 ? White : Mute, true, 1);
            float bw = Math.Clamp((iw - left - right) / (y1 - y0) - 2, 4, 8), hw = Math.Min(22, rh - 4), hs = Math.Min(14, rh - 8);
            b.Add(new Bx { W = iw, H = rh, Sig = $"{y0}-{y1}/{f.Began}/{accent}/{string.Join(",", q.WonIn)}/{string.Join(",", q.SecondIn)}", Draw = p =>
            {
                foreach (var z in q.SecondIn) p.Path(Rect(X(z) - bw / 2 + 0.8f, rh / 2 - hs / 2, bw - 1.6f, hs), 0x8FA0B3, 1, 1.5f, true);
                foreach (var z in q.WonIn) p.Rect(X(z) - bw / 2, rh / 2 - hw / 2, bw, hw, f.Began > 0 && z >= f.Began ? accent : Before, 1);
            } });
        }
        // the two days that split it, over the rows; their words where no mark stands in the way
        void Day(double yr, string words, uint c)
        {
            float dx = X(yr), dw = Wide(words, 12) + 6;
            t.Add(new Bx { X = dx - 1, Y = top, W = 2, H = ph, Draw = p => p.Line(1, 0, 1, ph, c, 1, 1.5f, true) });
            foreach (bool before in new[] { true, false })
            {
                float wx = before ? dx - dw - 6 : dx + 6;
                if (wx < left || wx + dw > iw - 4) continue;
                for (int i = 0; i < rows.Count && !cut; i++)
                {
                    if (rows[i].WonIn.Concat(rows[i].SecondIn).Any(z => X(z) + 6 > wx && X(z) - 6 < wx + dw)) continue;
                    T(t, wx, top + i * rh + rh / 2 - 9, dw, words, 12, ClubInk.Lift(c, 4.5), false, (sbyte)(before ? 1 : -1));
                    return;
                }
            }
        }
        if (f.Founded >= y0) Day(f.Founded + 0.5, "Founded", Head);
        if (f.Began > 0) Day(f.Began - 0.6, "You took charge", accent);
    }
    private static float[] Rect(float x, float y, float w, float h) => new[] { x, y, x + w, y, x + w, y + h, x, y + h };

    // ---- records -------------------------------------------------------------------------------------------------------------------

    private static void Records(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "records", x, y, w, h, "Records");
        float iw = w - 2, cw = (iw - 36 + 20) / 4, rh = (h - 2 - HeadH - 10) / 2;
        T(t, iw - 176, 9, 160, "All of FM's records", 13, 0xC4D6EA, false, 1).Do = "fm";
        t.Kids[^1].Lit = true;
        for (int i = 0; i < 8; i++)
        {
            var m = i < f.Marks.Count ? f.Marks[i] : null;
            if (m == null) continue;
            float rx = 18 + i % 4 * cw, ry = HeadH + 6 + i / 4 * rh, tw = cw - 20 - 38;
            t.Add(new Bx { X = rx, Y = ry + rh / 2 - 12, W = 24, H = 24, Style = m.Icon });
            T(t, rx + 38, ry + 5, tw, m.What, 12, Soft);
            bool there = m.Value != "";
            string v = Or(m.Value, "Not known");
            float size = Wide(v, 16, true) > tw ? 13.5f : 16;
            if (there && m.P is { Is: true }) Player(t, rx + 38, ry + 34, tw, m.P, 0, size, true);
            else T(t, rx + 38, ry + 34 - size * 0.7f, tw, v, size, there ? Txt : Mute, there);
            T(t, rx + 38, ry + 47, tw, m.Note, 12, Soft);
        }
    }

    // ---- the best eleven --------------------------------------------------------------------------------------------------------------

    private static void Best(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "best", x, y, w, h, "Best eleven");
        float iw = w - 2;
        if (f.SeasonsKnown)
        {
            string s = f.BestOf == "" ? "Season" : f.BestOf; float sw = Math.Max(64, Wide(s, 13) + 8), right = iw - 8;
            ClubPlan.Arrow(t, right - 26, f.BestOf != "" && f.Newer ? "best:1" : null, false);
            ClubPlan.Arrow(t, right - 52 - sw, f.Older ? "best:-1" : null, true);
            var tab = t.Add(new Bx { X = right - 26 - sw, W = sw, H = HeadH - 1, Do = f.BestOf == "" ? "best:-1" : null, Lit = f.BestOf == "" });
            T(tab, 0, 9, sw, s, 13, f.BestOf != "" ? White : Soft, f.BestOf != "", 0);
            if (f.BestOf != "") tab.Add(new Bx { X = 4, Y = HeadH - 4, W = sw - 8, H = 3, Fill = Accent(f) });
            Tab(t, right - 58 - sw, "All time", f.BestOf == "", "best:0", Accent(f));
        }
        var e = f.Best;
        if (!e.Known || e.Men.Count == 0) { T(t, 16, h / 2 - 6, iw - 32, "FM has no best eleven for this club yet", 14, Soft, false, 0); return; }
        const float lw = 372;
        var men = e.Men.OrderBy(m => Spots.Order(m.In)).ToList();
        float cGoals = 16 + lw - 46, cGames = cGoals - 52, cRating = cGames - 52, hy = HeadH + 5;
        T(t, 16, hy, 40, "Pos", 11.5f, Mute); T(t, 70, hy, 90, "Player", 11.5f, Mute);
        T(t, cRating - 6, hy, 52, "Rating", 11.5f, Mute, false, 1); T(t, cGames - 6, hy, 52, "Games", 11.5f, Mute, false, 1); T(t, cGoals - 6, hy, 52, "Goals", 11.5f, Mute, false, 1);
        float from = hy + 19, row = Math.Min(26, (h - 2 - from - 6) / Math.Max(11, men.Count));
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; float mid = from + (i + 0.5f) * row;
            Pill(t, 16, mid, 44, 18, Or(Spots.Name(m.In)), Spots.Colour(m.In), 11);
            Player(t, 70, mid, cRating - 70 - 4, m.P, 0, 13);
            T(t, cRating, mid - 9, 46, m.Rating > 0 ? m.Rating.ToString("0.00", Inv) : "-", 13, m.Rating > 0 ? RatingInk(m.Rating) : Mute, true, 1);
            T(t, cGames, mid - 9, 46, N(m.Games), 13, Txt, false, 1);
            T(t, cGoals, mid - 9, 46, N(m.Scored), 13, Txt, false, 1);
        }
        float px = 16 + lw + 18, pw = iw - 16 - px, py = HeadH + 10, ph = h - 2 - py - 12;
        var b = t.Add(new Bx { X = px, Y = py, W = pw, H = ph, Fill = 0x1D453A, Edge = White, EdgeA = 0.22f, Round = 4 });
        float qw = pw - 2, qh = ph - 2;
        b.Draw = p => Sheet.Pitch(p, qw, qh);
        var at = Spots.Place(men.Select(m => m.In).ToList());
        const float room = 96, face = 40;
        var spot = at.Select(a => (X: Math.Clamp((1 - a.Y) * qw, 44, qw - 44), Y: Math.Clamp(a.X * qh - 30, 3, qh - 63))).ToArray();
        string Shirt(int i) => men[i].Shirt != "" ? men[i].Shirt : men[i].P.Name;
        // two names side by side (the keeper's and the middle defender's) get smaller until they stand clear, then share the room
        var size = Enumerable.Repeat(11.5f, men.Count).ToArray(); var most = Enumerable.Repeat(room, men.Count).ToArray();
        for (int i = 0; i < men.Count; i++)
            for (int j = i + 1; j < men.Count; j++)
            {
                float gap = Math.Abs(spot[i].X - spot[j].X);
                if (Math.Abs(spot[i].Y - spot[j].Y) >= 15 || gap >= room) continue;
                bool Clear() => (Wide(Shirt(i), size[i], true) + Wide(Shirt(j), size[j], true)) / 2 + 3 <= gap;
                for (int k = 0; k < 3 && !Clear(); k++) { size[i] = Math.Max(10, size[i] - 0.5f); size[j] = Math.Max(10, size[j] - 0.5f); }
                if (Clear()) continue;
                // the shorter keeps its own width where that is less than half
                float wi = Math.Min(Wide(Shirt(i), size[i], true), gap - 3), wj = Math.Min(Wide(Shirt(j), size[j], true), gap - 3);
                if (wi < wj) wj = 2 * (gap - 3) - wi; else wi = 2 * (gap - 3) - wj;
                most[i] = Math.Min(most[i], wi); most[j] = Math.Min(most[j], wj);
            }
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i];
            var (cx, ty) = spot[i];
            uint c = Spots.Colour(m.In);
            b.Add(new Bx { X = cx - face / 2 - 2, Y = ty, W = face + 4, H = face + 4, Fill = Mix(c, 0xFFFFFF, 0.15), Round = face / 2 + 2 });
            b.Add(new Bx { X = cx - face / 2, Y = ty + 2, W = face, H = face, Fill = 0x22303A, Round = face / 2 });
            b.Add(new Bx { X = cx - face / 2, Y = ty + 2, W = face, H = face, Face = m.P });
            float rw = Math.Min(most[i], 2 * Math.Min(cx, qw - cx) - 2);
            T(b, cx - rw / 2, ty + face + 4, rw, Shirt(i), size[i], White, true, 0);
            b.Add(new Bx { X = cx - 24, Y = ty, W = 48, H = 62, TipTitle = m.P.Name, Tip = new() { ("Position", Spots.Name(m.In)), ("Average rating", m.Rating > 0 ? m.Rating.ToString("0.00", Inv) : "-"), ("Games", N(m.Games)), ("Goals", N(m.Scored)) } });
        }
    }

    // ---- the league -------------------------------------------------------------------------------------------------------------------

    private static void League(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "league", x, y, w, h, "League history");
        float iw = w - 2;
        if (f.Seasons.Count(s => s.Place > 0) < 2) { T(t, 16, h / 2 + 6, iw - 32, "No past seasons known", 14, Soft, false, 0); return; }
        if (f.CanCompare)
        {
            string s = f.OtherName == "" ? "Choose a club" : f.OtherName; float bw = Math.Min(240, Wide(s, 13) + 42);
            var b = t.Add(new Bx { X = iw - 12 - bw, Y = 6, W = bw, H = 26, Edge = Edge, Round = 4, Do = "compare", Lit = true });
            T(b, 10, 3, bw - 36, s, 13, f.OtherName == "" ? Txt : 0xCDB4EC);
            b.Add(new Bx { X = bw - 24, Y = 8, W = 12, H = 10, Draw = p => p.Path(new[] { 1.5f, 2, 6, 7, 10.5f, 2 }, Soft, 1, 1.8f) });
            T(t, iw - 12 - bw - 118, 9, 110, "Compare with", 13, Soft, false, 1);
        }
        LeagueGraph.Large(t, f.Seasons, 10, HeadH + 6, iw - 24, h - 2 - HeadH - 8, f.Began, Accent(f), f.OtherName == "" ? null : f.Other);
    }

    // ---- the managers ----------------------------------------------------------------------------------------------------------------

    private static void Bosses(Bx page, HistoryFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "managers", x, y, w, h, "Managers");
        float iw = w - 2;
        if (f.Since != "") T(t, 160, 9, iw - 176, "FM's records start on " + f.Since, 13, Soft, false, 1);
        if (f.Bosses.Count == 0) { T(t, 16, h / 2 + 4, iw - 32, "No past managers known", 14, Soft, false, 0); return; }
        bool tight = iw < 860;     // beside the main page list: the days in charge need the room
        float hy = HeadH + 5, cWon = iw - 16 - 60, cRate = cWon - (tight ? 152 : 176), cWdl = cRate - (tight ? 114 : 128), cGames = cWdl - (tight ? 50 : 58), cDays = tight ? 224 : 262;
        T(t, 16, hy, 90, "Manager", 11.5f, Mute); T(t, cDays, hy, 90, "In charge", 11.5f, Mute);
        T(t, cGames, hy, 52, "Games", 11.5f, Mute, false, 1); T(t, cWdl, hy, tight ? 98 : 106, "W-D-L", 11.5f, Mute, false, 1); T(t, cRate, hy, 90, "Win rate", 11.5f, Mute); T(t, cWon - 6, hy, 66, "Trophies", 11.5f, Mute, false, 1);
        const float row = 42;
        float from = hy + 20, room = h - 2 - from - 2;
        bool more = f.Bosses.Count * row > room;
        var view = t.Add(new Bx { Y = from, W = iw, H = room, Scrolls = more });
        for (int i = 0; i < f.Bosses.Count; i++)
        {
            var m = f.Bosses[i]; float mid = i * row + row / 2;
            Hair(view, 16, i * row, iw - 32);
            view.Add(new Bx { X = 16, Y = mid - 17, W = 34, H = 34, Face = m.P });
            T(view, 62, mid - 10, cDays - 72, m.P.Name, 14, Txt, true, -1, m.P);
            T(view, cDays, mid - 9, cGames - cDays - 4, m.From + (m.To == "" ? " to now" : " to " + m.To), 13, Soft);
            T(view, cGames, mid - 9, 46, m.Games < 0 ? "-" : m.Games.ToString(Inv), 13, Txt, false, 1);
            T(view, cWdl, mid - 9, tight ? 98 : 106, m.Games < 0 ? "-" : $"{m.W}-{Math.Max(0, m.D)}-{Math.Max(0, m.L)}", 13, Txt, false, 1);
            double pct = m.Games > 0 ? 100.0 * m.W / m.Games : m.Pct;
            view.Add(new Bx { X = cRate, Y = mid - 3.5f, W = 90, H = 7, Fill = Deep, Round = 3 });
            if (pct > 1) view.Add(new Bx { X = cRate, Y = mid - 3.5f, W = 90 * (float)Math.Min(1, pct / 100), H = 7, Fill = Steel, Round = 3 });
            T(view, cRate + 98, mid - 10, 56, double.IsNaN(pct) ? "-" : $"{Math.Round(pct).ToString("0", Inv)}%", 14, Txt, true);
            T(view, cWon, mid - 10, 60, m.Won < 0 ? "-" : m.Won.ToString(Inv), 14, m.Won > 0 ? White : Mute, true, 1);
        }
    }
}
