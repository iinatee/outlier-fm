using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// 0.10.16: a club's page as the owner approved it (22 Dec 19:11 "Build both as drawn"; 19:13: "The data screen should be for the
// team's listed players, ordered by position. player rows need hovers next to them. Transfers need to be cleaner."), from
// what FM says of the club. No Unity or FM types here (tests: ClubPlanTests.cs; pictures: tools/club-preview).
//
// Made for any club: with no honours, no match yet or nothing sold its tiles say so in a line and keep their place.
internal static class ClubPlan
{
    // Opened over Breaking News it has 824, under the line with Close (MatchOutPlan.cs); at 840 it gave way to FM's page there (owner 27 Dec, on 0.43)
    internal const float MinW = 1980, MinH = 800, Gap = 12, SideX = 17;
    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    // A club's page is known by its first column, #FirstTeam. FM gives parts of some twenty other pages that name as well (the squad's
    // table, Team News, offering players out), but only there does the club's news stand in the same row.
    internal static bool IsClubs(IEnumerable<string> row) => row.Contains("News");

    // the page, w by h: FM's page under its top bar
    internal static Bx Build(ClubFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float y = 124, low = h - 14, top = (float)Math.Round((low - y - Gap) * 0.516f), y2 = y + top + Gap, bottom = low - y2;
        // (beside the main page list the page is 2,061 wide: the side tiles give some of their room, or the two pitches would lose all of it)
        float give = Math.Clamp((2250 - w) / 190, 0, 1), c1 = SideX, w1 = 430 - 32 * give, w3 = 456 - 24 * give, x4 = w - SideX - w3, x3 = x4 - Gap - w3, x2 = c1 + w1 + Gap, w2 = x3 - Gap - x2;
        Banner(page, f, w, x4, w3);
        Season(page, f, c1, y, w1, top);
        People(page, f, c1, y2, w1, bottom);
        float news = 119;
        Team(page, f, x2, y, w2, low - y - Gap - news);
        News(page, f, x2, low - news, w2, news);
        Data(page, f, x3, y, w3, top);
        Honours(page, f, x3, y2, w3, bottom);
        Transfers(page, f, x4, y, w3, top);
        Club(page, f, x4, y2, w3, bottom);
        return page;
    }

    private static uint Accent(ClubFacts f) => Sheet.Accent(f.Colour);

    // ---- the club, over the page's whole width -----------------------------------------------------------------------------

    private static void Banner(Bx page, ClubFacts f, float w, float x4, float w3)
    {
        var b = page.Add(new Bx { Key = "banner", W = w, H = 112, Fill = HomePlan.Ground });
        float big = Wide(f.Club.Name, 26, true) + 4, under = (f.Nation.Is ? 42 + Wide(f.Nation.Name, 14) : 0) + (f.Founded != "" ? Wide("Founded " + f.Founded, 14) + 4 : 0);
        float nameW = Math.Max(Math.Max(180, under), big <= 430 ? big : Math.Min(600, Wide(f.Club.Name, 21, true) + 4)), field = 130 + nameW + 130;
        HomePlan.Fields(b, w, 112, field, new HomeSide { Team = f.Club, One = f.Colour }, null, 0, false);
        b.Add(new Bx { X = 22, Y = 12, W = 88, H = 88, Badge = f.Club });
        float bz = big > 430 ? 21 : 26; while (bz > 16 && Wide(f.Club.Name, bz, true) + 4 > nameW) bz -= 0.5f;   // a name is never cut
        T(b, 130, 20 + (26 - bz) * 0.3f, nameW, f.Club.Name, bz, White, true);
        float x = 130;
        if (f.Nation.Is)
        {
            b.Add(new Bx { X = x, Y = 65, W = 20, H = 20, Badge = f.Nation });
            T(b, x + 28, 65, Wide(f.Nation.Name, 14) + 4, f.Nation.Name, 14, Olr.Second);
            x += 28 + Wide(f.Nation.Name, 14) + 14;
        }
        if (f.Founded != "") T(b, x, 65, 150, "Founded " + f.Founded, 14, Olr.Second);
        // After 0.29.0 (owner 25 Dec 12:08, on 0.28: "This needs better framing and we can use kits in game where available."): the kits over the page's
        // last column, the facts spread evenly in a frame over what is between them and the club
        float right = Kits(b, f, x4, w3, w - SideX) - 12;
        float from = field + HomePlan.Rim + 12;
        if (f.Board != null) { ClubBoard.Draw(page, b, f, from, right); return; }      // his own club's (owner 1 Jan 2027: "I shouldn't have to travel to this screen for board requests")
        if (f.Home)      // the board could not be read: FM's own page has its requests
        {
            float bw = Wide("staff and finances", 13, true) + 32;
            var go = b.Add(new Bx { X = right - bw, Y = 8, W = bw, H = 96, Edge = Edge, Fill = Bar, Round = 6, Do = "fm", Lit = true });
            T(go, 0, 29, bw - 2, "Board,", 13, White, true, 0); T(go, 0, 48, bw - 2, "staff and finances", 13, White, true, 0);
            right -= bw + 12;
        }
        float free = right - from;
        b.Add(new Bx { X = from, Y = 8, W = free, H = 96, Fill = Tile, Edge = Edge, EdgeA = 0.75f, Round = 6 });
        var told = new[] { ("Status", f.Status), ("Reputation", f.Reputation), ("Finances", f.Finances), ("Squad personality", f.Mood), ("Stadium", f.Ground), ("Capacity", f.Holds) };
        float size = 16;
        List<(string What, string Text, float W)> Sized() => told.Select(q => (q.Item1, Or(q.Item2), Math.Max(Wide(q.Item1, 12), Wide(Or(q.Item2), size)) * 1.05f + 4)).ToList();
        var facts = Sized();
        if (facts.Sum(q => q.W + 26) > free) { size = 15; facts = Sized(); }
        // a long name takes the room of the last of them
        while (facts.Count > 1 && facts.Sum(q => q.W + 22) > free) facts.RemoveAt(facts.Count - 1);
        float air = (free - facts.Sum(q => q.W)) / facts.Count, at = from;
        foreach (var (what, text, fw) in facts)
        {
            if (at > from) b.Add(new Bx { X = (float)Math.Round(at), Y = 30, W = 1, H = 52, Fill = Line, FillA = 0.14f });
            T(b, at + air / 2, 35, fw, what, 12, Soft);
            T(b, at + air / 2, 55, fw, text, size, Txt);
            at += fw + air;
        }
    }

    // A frame for each kit, together as wide as the column under them: the shirt close up, so that its badge and sponsor can be read (owner
    // 25 Dec 12:24, "B: Close-up of the shirts"), cut off by its name. Lighter than the header: a black third shirt was hardly seen on it.
    // Gives back where they begin.
    private static float Kits(Bx b, ClubFacts f, float x, float w, float end)
    {
        string[] names = { "Home", "Away", "Third" };
        var kits = names.Select((n, i) => (Name: n, Kit: f.Kits[i])).Where(k => k.Kit != null).ToList();
        if (kits.Count == 0) return end + 12;
        const float apart = 8;
        float each = kits.Count == 1 ? 212 : (w - apart * (kits.Count - 1)) / kits.Count, from = end - each * kits.Count - apart * (kits.Count - 1);
        for (int i = 0; i < kits.Count; i++)
        {
            var p = b.Add(new Bx { X = from + i * (each + apart), Y = 8, W = each, H = 96, Fill = Olr.Lifted, Round = 6, Clip = true });
            float size = kits[i].Kit.Pic != null ? 130 : 68;            // Outlier's own shirt has nothing on it to read: whole
            p.Add(new Bx { X = (float)Math.Round((each - size) / 2), Y = kits[i].Kit.Pic != null ? 2 : 4, W = size, H = size, Shirt = kits[i].Kit });
            p.Add(new Bx { Y = 74, W = each, H = 22, Fill = Bar });
            T(p, 0, 76, each, kits[i].Name, 12, Txt, false, 0);
        }
        return from;
    }

    // ---- the season -----------------------------------------------------------------------------------------------------------

    // "18 points from 6 games", or as much of it as there is room for
    internal static string Sofar(ClubFacts f, float w)
    {
        if (double.IsNaN(f.Played) && !f.TableIn) return "Points not known";
        if (double.IsNaN(f.Played) || f.Played <= 0) return "Not started";
        string p = N(f.Points), g = N(f.Played), games = f.Played == 1 ? "game" : "games";
        foreach (var s in new[] { $"{p} {(f.Points == 1 ? "point" : "points")} from {g} {games}", $"{p} pts from {g} {games}", $"{p} pts, {g} {games}" })
            if (Wide(s, 12) <= w) return s;
        return $"{p} pts";
    }

    private static void Season(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "season", x, y, w, h, "Season");
        float iw = w - 2;
        string place = Or(f.Place);
        float pw = Wide(place, 36, true) * 0.82f + 6;
        t.Add(new Bx { X = 16, Y = 48, W = pw, H = 48, Text = place, Size = 36, Ink = White, Bold = true, Narrow = true });
        // The league's name is never cut (0.13: "Premier Leag..." beside "Predicted to finish 2nd", whose width it had to leave free). It has
        // the row up to the heading "Media prediction"; a longer one has the whole row, with the prediction in one line under it, then
        // smaller letters, then two lines.
        const string says = "Media prediction"; const float air = 12;
        string league = Or(f.League.Name, "No league"), media = ClubRead.Foretold(f.Media);
        float lx = 16 + pw + 12, room = iw - 16 - lx, head = Wide(says, 12), least = Wide(Sofar(f, 0), 12) + air;
        bool foretold = media != "", beside = foretold && Wide(league, 14) <= room - head - air;
        float wide = beside ? room - head - air : room, low = 73;
        float size = new[] { 14, 13, 12.5f, 12 }.FirstOrDefault(q => Wide(league, q) <= wide);
        if (size > 0) T(t, lx, 51, wide, league, size, Txt, false, -1, f.League);
        else { low = 82; t.Add(new Bx { X = lx, Y = 44, W = wide, H = 37, Text = league, Size = 12.5f, Ink = Txt, Wrap = true, Link = f.League }); }
        // another sentence of FM's is longer than a place: smaller letters before the points lose theirs
        float ms = new[] { 14, 13, 12f }.FirstOrDefault(q => Wide(media, q) + least <= room, 12), told = Math.Min(Wide(media, ms), room - least);
        // under a long name the heading stands before the prediction where both fit; else FM's sentence says it by itself
        bool before = foretold && !beside && least + head + 6 + told <= room;
        float left = room - (foretold ? told + air : 0) - (before ? head + 6 : 0);
        T(t, lx, low, left, Sofar(f, left), 12, Soft);
        if (beside) T(t, iw - 22 - head, 51, head + 6, says, 12, Soft, false, 1);
        if (before) T(t, iw - 28 - told - head, low, head + 6, says, 12, Soft, false, 1);
        if (foretold) T(t, iw - 22 - told, beside ? 71 : low - 1.5f, told + 6, media, ms, Txt, false, 1);
        T(t, 16, 108, 200, "Last five", 12, Mute, true);
        const float gap = 7; float cw = (iw - 32 - 4 * gap) / 5;
        if (f.Last.Count == 0) T(t, 16, 160, iw - 32, f.GamesIn ? "No match played yet" : "Results not known", 14, Soft, false, 0);
        for (int i = 0; i < f.Last.Count && i < 5; i++)
        {
            var g = f.Last[i];
            uint c = g.Result == 1 ? Win : g.Result == -1 ? Loss : Draw;
            var b = t.Add(new Bx { X = 16 + i * (cw + gap), Y = 132, W = cw, H = 98, Fill = Mix(Tile, c, 0.13), Round = 6, TipTitle = g.Opp.Name, Tip = new() { ("Score", Or(g.Score)), ("Played", (g.Neutral ? "Neutral ground" : g.Home ? "Home" : "Away") + (g.Day == "" ? "" : ", " + g.Day)), ("Competition", Or(g.Comp.Name)) } });
            b.Add(new Bx { W = cw, H = 3, Fill = c });
            b.Add(new Bx { X = (cw - 28) / 2, Y = 13, W = 28, H = 28, Badge = g.Opp });
            T(b, 0, 43, cw, Or(g.Score), 15, White, true, 0);
            b.Add(new Bx { X = cw / 2 - 19, Y = 69, W = 15, H = 20, Text = g.Place, Size = 12, Ink = Soft, Align = 1 });
            b.Add(new Bx { X = cw / 2 + 2, Y = 71, W = 16, H = 16, Badge = g.Comp });
        }
        T(t, 16, 242, 200, "Next", 12, Mute, true);
        float row = Math.Min(32, (h - 2 - 262 - 6) / 3);
        if (f.Next.Count == 0) T(t, 16, 285, iw - 32, f.GamesIn ? "No fixture scheduled" : "Next matches not known", 14, Soft, false, 0);
        for (int i = 0; i < f.Next.Count && i < 3; i++)
        {
            var g = f.Next[i]; float ry = 263 + i * row, mid = ry + row / 2;
            if (i > 0) Hair(t, 16, ry, iw - 32);
            T(t, 16, mid - 9, 56, ClubRead.ShortDay(g.Day), 13, Soft);
            t.Add(new Bx { X = 74, Y = mid - 11, W = 20, H = 20, Badge = g.Opp });
            T(t, 105, mid - 10, iw - 105 - 80, g.Opp.Name, 14, Txt, false, -1, g.Opp);
            T(t, iw - 70, mid - 9, 20, g.Place, 13, Soft, false, 0);
            t.Add(new Bx { X = iw - 36, Y = mid - 10, W = 20, H = 20, Badge = g.Comp });
        }
    }

    private static void People(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "people", x, y, w, h, "Key people");
        float iw = w - 2, row = (h - 2 - HeadH) / 4;
        for (int i = 0; i < 4; i++)
        {
            float ry = HeadH + i * row, mid = ry + row / 2;
            if (i > 0) Hair(t, 16, ry, iw - 32, 0.12f);
            var p = i < f.People.Count ? f.People[i] : null;
            if (p == null) continue;
            bool there = p.P.Is;
            if (there) t.Add(new Bx { X = 16, Y = mid - 26, W = 52, H = 52, Face = p.P });
            else t.Add(new Bx { X = 16, Y = mid - 26, W = 52, H = 52, Fill = Bar, Round = 26 });
            float bw = Math.Max(Math.Min(Drawn(p.Big, 14), Wide(p.Big, 14, true)), Wide(p.Small, 12)) + 6, tx = 82,      // no more than the figures take: the rest is the name's
                   tw = iw - tx - 16 - bw - 8;
            T(t, tx, mid - 30, tw, p.Role, 12, Soft);
            if (there && p.Player) Player(t, tx, mid - 1, tw, p.P, 0, 14, true);
            else T(t, tx, mid - 11, tw, there ? Fitted(p.P.Name, tw, 14, true) : "None", 14, there ? Txt : Mute, true, -1, p.P);
            T(t, tx, mid + 11, tw, p.Line, 12, Soft);
            if (there && p.Big != "")
            {
                T(t, iw - 16 - bw, mid - 20, bw, p.Big, 14, Txt, true, 1);
                T(t, iw - 16 - bw, mid + 1, bw, p.Small, 12, Soft, false, 1);
            }
        }
    }

    // ---- the eleven --------------------------------------------------------------------------------------------------------------

    internal static Eleven Shown(ClubFacts f) => f.ShowExpected ? f.Expected : f.Played11;

    private static void Team(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "team", x, y, w, h, "First team", f.Links ? "go:squad" : null);
        float iw = w - 2;
        var e = Shown(f);
        float r = Tab(t, iw - 8, "Expected", f.ShowExpected, "show:expected", Accent(f));
        r = Tab(t, r, "Last played", !f.ShowExpected, "show:played", Accent(f));
        if (e.Said != "" && (e.Men.Count > 0 || !e.Average)) T(t, 150, 9, r - 160, e.Said, 13, Soft, false, 1);
        const float lh = 62;
        float lw = iw / 3;
        bool tight = lw < 265;     // beside the main page list: the figure stands over the name's end, not beside it
        for (int i = 0; i < 3; i++)
        {
            if (i > 0) t.Add(new Bx { X = i * lw, Y = HeadH + 10, W = 1, H = lh - 20, Fill = Line, FillA = 0.12f });
            var l = i < f.Leaders.Count ? f.Leaders[i] : null;
            if (l == null) continue;
            float lx = i * lw + 16, vw = l.Value == "" ? 0 : Math.Max(34, Wide(l.Value, l.Ink != null ? 15 : 19, true) + (l.Ink != null ? 14 : 4));
            if (l.P.Is) t.Add(new Bx { X = lx, Y = HeadH + 11, W = 40, H = 40, Face = l.P });
            float ww = lw - 84 - vw;
            string what = Wide(l.What, 12) > ww ? l.What.Replace("Best average", "Average") : l.What;
            if (Wide(what, 12) > ww) what = what.Replace("Average rating", "Rating");      // 16:9
            T(t, lx + 52, HeadH + 11, ww, what, 12, Soft);
            if (l.P.Is) Player(t, lx + 52, HeadH + 41, lw - (tight ? 80 : 88 + vw), l.P, 0, 14, true);
            else T(t, lx + 52, HeadH + 31, lw - 84, "None yet", 14, Mute);
            if (vw > 0) T(t, (i + 1) * lw - 16 - vw, HeadH + (l.Ink != null ? 20 : 17) - (tight ? 11 : 0), vw, l.Value, l.Ink != null ? 15 : 19, l.Ink ?? White, true, 1).Plate = l.Ink != null;
        }
        Hair(t, 0, HeadH + lh, iw, 0.12f);
        float py = HeadH + lh + 10, ph = h - 2 - py - 24 - 14;
        if (!e.Known || e.Men.Count == 0)
        {
            T(t, 16, py + 20 + ph / 2 - 10, iw - 32, NoTeam(f), 14, Soft, false, 0);
            return;
        }
        if (e.Two)
        {
            float pw = (iw - 32 - Gap) / 2;
            Pitch(t, e, 16, py, pw, ph, false, "In possession" + (e.InShape == "" ? "" : " \u00b7 " + e.InShape));
            Pitch(t, e, 16 + pw + Gap, py, pw, ph, true, "Out of possession" + (e.OutShape == "" ? "" : " \u00b7 " + e.OutShape + (e.Moves || e.InShape == "" ? "" : ", unchanged")));
        }
        else Pitch(t, e, 16, py, iw - 32, ph, false, e.InShape, true);
    }

    // What stands in place of a team there is none of. "None" is said only once FM has answered.
    internal static string NoTeam(ClubFacts f) =>
        !f.ShowExpected ? f.Last.Count > 0 ? "FM gives no team for their last match" : f.GamesIn ? "No match played yet" : "Last match not known"
        : f.ExpectedIn ? "FM has no expected team for this club yet" : "Reading the expected team\u2026";

    // side: the pitch lying down, for a team FM gives one shape for
    // 0.10.23 (owner 23 Dec 00:17, on 0.10.22: "This is good. Player faces on the pitch."): their pictures in place of the shirts;
    // the number is in the tooltip.
    internal static void Pitch(Bx t, Eleven e, float x, float y, float w, float h, bool without, string title, bool side = false, float[] discs = null)
    {
        T(t, x, y, w, title, 12, Olr.Second, true, 0);
        var b = t.Add(new Bx { X = x, Y = y + 24, W = w, H = h, Fill = Olr.Pitch, Edge = White, EdgeA = 0.22f, Round = 4 });
        float iw = w - 2, ih = h - 2;
        b.Draw = p => Sheet.Pitch(p, iw, ih);
        var men = e.Men;
        bool rated = e.Average || men.Any(m => m.Rating > 0);       // averages have their room from the start, so nothing moves when they come
        float figures = rated ? FigureH : 0;
        var (d, at) = Lay(men.Select(m => without && m.Out != 0 ? m.Out : m.In != 0 ? m.In : m.Out).ToList(), men.Select(OnShirt).ToList(), iw, ih, side, figures, discs);
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; var (cx, ty, tx, fit) = at[i];
            string n = OnShirt(m);
            b.Add(new Bx { X = cx - d / 2, Y = ty, W = d, H = d, Fill = Olr.Second, FillA = 0.9f, Round = d / 2 });
            b.Add(new Bx { X = cx - d / 2 + 2, Y = ty + 2, W = d - 4, H = d - 4, Fill = Olr.Picked, Round = d / 2 - 2 });
            b.Add(new Bx { X = cx - d / 2 + 2, Y = ty + 2, W = d - 4, H = d - 4, Face = m.P });
            // the words on a ground of their own, so the pitch's lines don't run through them
            bool has = m.Rating > 0;
            float words = Math.Max(NameWide(n) * fit, has ? 34 : 0) + 4, wy = ty + d + 2;
            b.Add(new Bx { X = tx - words / 2, Y = wy, W = words, H = NameLine + (has ? FigureH - 1 : 0), Fill = 0x10251F, FillA = 0.72f, Round = 4 });
            T(b, tx - words / 2, wy + (NameLine - NameSize * fit * 1.4f) / 2, words, n, NameSize * fit, White, true, 0);
            if (has) T(b, tx - 17, wy + NameLine - 1, 34, m.Rating.ToString("0.00", Inv), 12, RatingInk(m.Rating), true, 0);
            // goals, and assists under them, on the picture's upper right; by the touchline on its left
            int most = Math.Min(3, Math.Max(m.Goals, m.Assists));
            float gx = cx + d * 0.3f; int way = gx + 12 * most + 4 > iw ? -1 : 1;
            if (way < 0) gx = cx - d * 0.3f - 15;
            void Marks(int count, string icon, float gy)
            {
                for (int k = 0; k < Math.Min(3, count); k++)
                {
                    b.Add(new Bx { X = gx + way * 12 * k - 1, Y = gy - 1, W = 17, H = 17, Fill = 0x10251F, Round = 8.5f });
                    b.Add(new Bx { X = gx + way * 12 * k + 0.5f, Y = gy + 0.5f, W = 14, H = 14, Style = icon });
                }
            }
            Marks(m.Goals, "game-concepts-goal_small", ty - 2);
            Marks(m.Assists, "game-concepts-assist_small", ty + (m.Goals > 0 ? 14 : -2));
            b.Add(new Bx { X = cx - d / 2, Y = ty, W = d, H = d + 2, TipTitle = m.P.Name, Tip = About(m, e.Average) });
        }
    }
    private static string OnShirt(Man m) => m.Shirt != "" ? m.Shirt : m.P.Name;
    private static List<(string, string)> About(Man m, bool average)
    {
        var o = new List<(string, string)>();
        string a = Spots.Name(m.In), b = Spots.Name(m.Out);
        o.Add(("Position", a == b || b == "" ? a : $"{a}, {b} out of possession"));
        if (m.No > 0) o.Add(("Shirt number", m.No.ToString(Inv)));
        if (m.Rating > 0) o.Add((average ? "Average rating" : "Rating", m.Rating.ToString("0.00", Inv)));
        if (m.Goals > 0) o.Add(("Goals", m.Goals.ToString(Inv)));
        if (m.Assists > 0) o.Add(("Assists", m.Assists.ToString(Inv)));
        return o;
    }

    // ---- where the eleven stand ----------------------------------------------------------------------------------------------------

    internal const float NameSize = 12.5f, NameLine = 17, FigureH = 18;
    private static readonly float[] Discs = { 44, 38, 32 };        // a picture of 40, 34 or 28 in its rim
    internal static float NameWide(string s) => Wide(s, NameSize, true) + 3;

    // X: the middle of his picture; Y: its top; At: the middle of his words, under it or beside that where his name needs the room
    // there; Fit: his name's size, of NameSize
    internal readonly record struct Stood(float X, float Y, float At, float Fit);

    // Any formation, on a pitch standing up (attacking up) or lying down (attacking right). No name is ever cut (owner 23 Dec 00:32):
    // it takes the room its neighbours leave, then the pictures are smaller, then the names of that line.
    // least: how wide each man's words are at the least (a line under his name); icon: the room to the right of a picture that others' words
    // keep clear of; size: of a name; discs, backs: the pictures' sizes and how far one steps back from his neighbours, tried in this order.
    internal static (float Disc, Stood[] At, float Fit) Lay(IReadOnlyList<int> spots, IReadOnlyList<string> names, float w, float h, IReadOnlyList<float> least, float icon, float size, float[] discs, float[] backs, float figuresH)
    {
        (float Disc, Stood[] At, float Fit) best = (0, null, -1);
        foreach (float d in discs)
            foreach (float back in backs)
            {
                float words = NameLine + figuresH;
                var at = Standing(spots, w, h, d + 2 + words, back);
                float fit = Write(at, names, w, d, words, 0, least, icon, size);
                if (at.Max(a => a.Y) + d + 2 + words > h - 2) fit = Math.Min(fit, 0);
                if (fit > best.Fit + 0.01f || best.At == null) best = (d, at, fit);
                if (fit >= 0.999f) return best;
            }
        return best;
    }

    internal static (float Disc, Stood[] At) Lay(IReadOnlyList<int> spots, IReadOnlyList<string> names, float w, float h, bool side, float figuresH = FigureH, float[] discs = null)
    {
        (float Disc, Stood[] At) best = default; float most = -1;
        // lying down, one man behind the other in the middle (a diamond) have their names side by side: line by line, one stands a little
        // higher and the next a little lower where that gives the names more room (Club History's pitch is small)
        int column = side ? Lines(spots).GroupBy(a => a.Line).Max(g => g.Count()) : 0;
        discs ??= Discs;
        foreach (float d in discs)
        {
            float words = NameLine + figuresH, man = d + 2 + words;
            if (column * man > h - 6 && d != discs[^1]) continue;
            foreach (float wave in side ? new[] { 0, words, words * 1.6f } : new[] { 0f })
            {
                var at = side ? Lying(spots, w, h, d, man, wave) : Standing(spots, w, h, man, words + 1);
                float fit = Write(at, names, w, d, words, figuresH > 0 ? 34 : 0);
                if (fit > most + 0.01f) { best = (d, at); most = fit; }
                if (fit >= 0.92f) return best;
            }
        }
        return best;
    }

    // Which line each stands in and on which side of it (Spots.Line). Wing-backs stand with the holding midfielders, or as the wide men
    // of a defence that has no others.
    private static (int Line, int Wing)[] Lines(IReadOnlyList<int> spots)
    {
        var at = spots.Select(Spots.Line).Select(l => l.Row < 0 ? (Row: 4, Side: 0) : l).ToArray();
        int backs = at.Any(a => a.Row == 3) ? 3 : at.Any(a => a.Row == 1 && a.Side != 0) ? 2 : 1;
        return at.Select(a => (a.Row == 2 ? backs : a.Row, a.Row == 6 ? 0 : a.Side)).ToArray();
    }
    private static float SideOf(int spot) => (spot & Spots.LeftOf) != 0 || spot == 65536 ? -1 : (spot & Spots.RightOf) != 0 || spot == 32768 ? 1 : 0;

    // Standing up: only lines that have players take room. Where there is height to spare, neighbours in a line of five, four or three
    // stand one behind the other by the height of their words, so their names are not side by side.
    private static Stood[] Standing(IReadOnlyList<int> spots, float w, float h, float man, float back)
    {
        int n = spots.Count;
        var at = Lines(spots);
        var lines = Enumerable.Range(0, n).GroupBy(i => at[i].Line).OrderByDescending(g => g.Key).Select(g => g.ToList()).ToList();
        float spare = h - 6 - lines.Count * man;
        var deep = new HashSet<List<int>>();
        foreach (var l in lines.Where(l => l.Count >= 3).OrderByDescending(l => l.Count)) if (spare >= back) { deep.Add(l); spare -= back; }
        float gap = spare / Math.Max(1, lines.Count - 1), y = 3;
        var o = new Stood[n];
        foreach (var l in lines)
        {
            var mid = l.Where(i => at[i].Wing == 0).OrderBy(i => SideOf(spots[i])).ToList();
            var wide = l.Where(i => at[i].Wing != 0).ToList();
            int m = mid.Count;
            float apart = m <= 1 ? 0 : wide.Count > 0 ? (m == 2 ? 0.29f : 0.2f) : m == 2 ? 0.34f : m == 3 ? 0.29f : 0.8f / m, low = deep.Contains(l) ? back : 0;
            for (int k = 0; k < m; k++)
            {
                bool behind = m == 2 || m == 1 ? wide.Count > 0 : m == 3 ? (k == 1) != (wide.Count > 0) : k % 2 == 1;
                o[mid[k]] = new(w * (0.5f + (m == 1 ? SideOf(spots[mid[k]]) * 0.14f : (k - (m - 1) / 2f) * apart)), y + (behind ? low : 0), 0, 1);
            }
            foreach (int i in wide) o[i] = new(w * (0.5f + at[i].Wing * 0.4f), y, 0, 1);
            y += man + low + gap;
        }
        return o;
    }

    // Lying down: the lines spread evenly over its length, their wide men a little ahead
    private static Stood[] Lying(IReadOnlyList<int> spots, float w, float h, float d, float man, float wave)
    {
        float end = w < 500 ? 36 : 58;
        int n = spots.Count;
        var at = Lines(spots);
        var lines = at.Select(a => a.Line).Distinct().OrderBy(r => r).ToList();
        float step = (w - 2 * end) / Math.Max(1, lines.Count - 1);
        var across = Spots.Place(spots);
        var o = new Stood[n];
        foreach (var l in Enumerable.Range(0, n).GroupBy(i => at[i].Line))
        {
            var row = l.OrderBy(i => across[i].X).ToList();
            float off = lines.IndexOf(l.Key) % 2 == 0 ? -wave / 2 : wave / 2;
            var y = row.Select(i => across[i].X * h - man / 2 + off).ToArray();
            // none over the one under him: pushed apart, down and then up from the lower edge
            for (int k = 0; k < y.Length; k++) y[k] = Math.Max(y[k], k == 0 ? 3 : y[k - 1] + man);
            for (int k = y.Length - 1; k >= 0; k--) y[k] = Math.Min(y[k], k == y.Length - 1 ? h - man - 3 : y[k + 1] - man);
            for (int k = 0; k < y.Length; k++)
            {
                int i = row[k]; bool back = Spots.Line(spots[i]).Row == 2;
                float ahead = at[i].Wing == 0 ? 0 : back && at[i].Line == 1 ? 0.42f : back ? 0 : 0.12f;
                o[i] = new(Math.Min(end + (lines.IndexOf(at[i].Line) + ahead) * step, w - d / 2 - 3), y[k], 0, 1);
            }
        }
        return o;
    }

    // Where the words go and how large the names are (a manager's best eleven too: ManagerPlan.Stand). Returns the smallest name's
    // size, of NameSize; 0: some have no room.
    internal static float Write(Stood[] at, IReadOnlyList<string> names, float w, float d, float words, float least, IReadOnlyList<float> own = null, float icon = 0, float size = NameSize)
    {
        const float edge = 3, clear = 2, apart = 5;
        int n = at.Length;
        var lo = new float[n]; var hi = new float[n];
        for (int i = 0; i < n; i++)
        {
            lo[i] = edge; hi[i] = w - edge;
            float top = at[i].Y + d + 2;
            for (int j = 0; j < n; j++)
            {
                if (j == i || Math.Min(top + words, at[j].Y + d) - Math.Max(top, at[j].Y) <= 1) continue;     // another's picture at their height
                if (at[j].X > at[i].X) hi[i] = Math.Min(hi[i], at[j].X - d / 2 - clear); else lo[i] = Math.Max(lo[i], at[j].X + d / 2 + clear + icon);
            }
        }
        float smallest = 1;
        var left = Enumerable.Range(0, n).ToList();
        while (left.Count > 0)
        {
            // those whose words are at one height, left to right
            var row = new List<int> { left[0] }; left.RemoveAt(0);
            for (int k = 0; k < row.Count; k++)
                foreach (int j in left.Where(j => Math.Abs(at[j].Y - at[row[k]].Y) < words - 1).ToList()) { row.Add(j); left.Remove(j); }
            row = row.OrderBy(i => at[i].X).ToList();
            for (float fit = 1; ; fit -= 0.04f)
            {
                var from = new float[row.Count]; var need = row.Select(i => Math.Max((Wide(names[i], size, true) + 3) * fit, own != null ? own[i] : least)).ToArray();
                float free = float.MinValue; bool fits = true;
                // moved aside as far as they still stand under his picture
                float Own(int k) => at[row[k]].X; float Under(int k) => Math.Min(need[k] / 2, d * 0.3f);
                for (int k = 0; k < row.Count; k++) { from[k] = Math.Max(Math.Max(lo[row[k]], free), Own(k) - need[k] / 2); free = from[k] + need[k] + apart; }
                free = float.MaxValue;
                for (int k = row.Count - 1; k >= 0; k--)
                {
                    from[k] = Math.Min(from[k], Math.Min(Math.Min(hi[row[k]], free) - need[k], Own(k) - Under(k)));
                    free = from[k] - apart; fits &= from[k] >= Math.Max(lo[row[k]], Own(k) + Under(k) - need[k]) - 0.01f;
                }
                if (!fits && fit > 0.5f) continue;
                for (int k = 0; k < row.Count; k++) at[row[k]] = at[row[k]] with { At = from[k] + need[k] / 2, Fit = fit };
                smallest = Math.Min(smallest, fits ? fit : 0);
                break;
            }
        }
        return smallest;
    }

    private static void News(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "news", x, y, w, h, null);
        float iw = w - 2, sw = iw / 3;
        if (f.News.Count == 0) { T(t, 16, h / 2 - 11, iw - 32, f.NewsIn ? "No news about this club" : "News not known", 14, Soft, false, 0); return; }
        for (int i = 0; i < 3 && i < f.News.Count; i++)
        {
            if (i > 0) t.Add(new Bx { X = i * sw, Y = 12, W = 1, H = h - 26, Fill = Line, FillA = 0.12f });
            var n = f.News[i];
            var b = t.Add(new Bx { X = i * sw + 6, Y = 6, W = sw - 12, H = h - 14 });
            if (n.Opens) { b.Do = $"news:{i}"; b.Lit = true; b.Round = 6; }
            bool much = Wide(n.Title, 14, true) > 2.6f * (sw - 30);   // a long one: four lines of smaller type
            b.Add(new Bx { X = 8, Y = much ? 9 : 14, W = sw - 30, H = much ? 65 : 56, Text = n.Title, Size = much ? 12.5f : 14, Ink = White, Bold = true, Wrap = true });
            T(b, 8, 76, sw - 30, n.Age, 12, Soft);
        }
    }

    // ---- the eleven on data -----------------------------------------------------------------------------------------------------

    private static void Data(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "data", x, y, w, h, "Team data");
        float iw = w - 2;
        if (f.Peers != "") T(t, 140, 9, iw - 156, f.Peers, 12.5f, Soft, false, 1);
        var men = (Shown(f).Known ? Shown(f).Men : new()).OrderBy(m => Spots.Order(m.In != 0 ? m.In : m.Out)).ToList();
        if (men.Count == 0) { T(t, 16, h / 2 - 5, iw - 32, NoTeam(f), 14, Soft, false, 0); return; }
        const float cPos = 14, cName = 66, headY = HeadH + 3;
        float cPct = iw - 14 - 34, cBest = cPct - 86, cScore = cBest - 44;
        T(t, cPos, headY, 40, "Pos", 11.5f, Mute); T(t, cName, headY, 90, "Player", 11.5f, Mute);
        T(t, cScore, headY, 44, "Score", 11.5f, Mute); T(t, cBest, headY, 90, "Best measure", 11.5f, Mute); T(t, cPct - 6, headY, 40, "Pct.", 11.5f, Mute, false, 1);
        float from = headY + 19, row = Math.Min(30, (h - 2 - from - 3) / Math.Max(11, men.Count));
        for (int i = 0; i < men.Count; i++)
        {
            var m = men[i]; float ry = from + i * row, mid = ry + row / 2;
            Hair(t, 14, ry, iw - 28);
            int pos = m.In != 0 ? m.In : m.Out;
            Pill(t, cPos, mid, 44, 19, Or(Spots.Name(pos)), Spots.Colour(pos), 11);
            Player(t, cName, mid, cScore - cName - 8, m.P, FaceSize.Small, 13);
            if (m.Score is not { } s) { T(t, cScore, mid - 9, iw - 14 - cScore, m.Why, 12, Mute); continue; }
            Pill(t, cScore, mid, 34, 19, s.ToString(Inv), Scale.Band(s), 12, Deep);
            if (m.Pct is not { } q) continue;
            T(t, cBest, mid - 9, cPct - cBest + 2, m.Best, 12, Soft);
            T(t, cPct, mid - 9, 34, q.ToString(Inv), 13, Scale.Band(q), true, 1);
        }
    }

    // ---- honours ------------------------------------------------------------------------------------------------------------------

    private static void Honours(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "honours", x, y, w, h, "Honours");
        float iw = w - 2;
        var won = ClubRead.Cabinet(f.Honours);
        var leagues = f.Seasons.Select(s => s.Comp).Append(f.League.Name).ToHashSet();
        int second = f.Honours.Sum(q => q.Second);
        if (won.Count == 0)
        {
            t.Add(new Bx { X = iw / 2 - 45, Y = 80, W = 90, H = 108, Art = "bowl-none" });
            T(t, 16, 206, iw - 32, f.HonoursIn ? "No trophies yet" : "Trophies not known", 15, Txt, true, 0);
            T(t, 16, 230, iw - 32, second > 0 ? $"Runner-up {Times(second)}" : "", 13, Soft, false, 0);
            return;
        }
        int n = Math.Min(4, won.Count);
        float cw = (iw - 20) / Math.Max(3, n), x0 = (iw - n * cw) / 2;
        bool three = won.Take(n).Any(q => Engraved(q.Comp.Name, cw - 6).Lines > 2);
        float ny = HeadH + (three ? 166 : 169), wy = HeadH + (three ? 208 : 206);
        for (int i = 0; i < n; i++)
        {
            var q = won[i]; var (shape, gold) = ClubRead.Art(q.Comp.Name, leagues);
            float cx = x0 + i * cw;
            t.Add(new Bx { X = cx + (cw - 95) / 2, Y = HeadH + 12, W = 95, H = 114, Art = $"{shape}-{(gold ? "gold" : "silver")}" });
            t.Add(new Bx { X = cx, Y = HeadH + 130, W = cw, H = 38, Text = q.Won.ToString(Inv), Size = 29, Ink = White, Bold = true, Narrow = true, Align = 0 });
            var (size, lines) = Engraved(q.Comp.Name, cw - 6);
            t.Add(new Bx { X = cx + 1, Y = ny, W = cw - 2, H = Math.Max(36, (float)Math.Ceiling(lines * size * 1.3f)), Text = q.Comp.Name, Size = size, Ink = Txt, Wrap = true, Align = 0 });
            if (q.Last > 0) T(t, cx, wy, cw, q.Last.ToString(Inv), 12, Soft, false, 0);
            t.Add(new Bx { X = cx, Y = HeadH + 6, W = cw, H = 220, TipTitle = q.Comp.Name, Tip = TrophyTip(q) });
        }
        Hair(t, 16, h - 50, iw - 32, 0.12f);
        int all = f.Honours.Sum(q => q.Won);
        string a = all.ToString(Inv), b = second.ToString(Inv);
        float ax = 16, aw = Wide(a, 15, true) + 6;
        T(t, ax, h - 40, aw, a, 15, White, true);
        string words = (all == 1 ? "trophy" : "trophies") + (won.Count > n ? $" in {won.Count} competitions" : "");
        float ww = Wide(words, 13) + 4;
        T(t, ax + aw, h - 39, ww, words, 13, Soft);
        if (second > 0) { ax += aw + ww + 22; aw = Wide(b, 15, true) + 6; T(t, ax, h - 40, aw, b, 15, White, true); T(t, ax + aw, h - 39, iw - ax - aw - 16, "times runner-up", 13, Soft); }
    }
    // A cup's name under its picture isn't cut (0.43: "Keuken Kampioen Divi..."): two lines, in smaller letters where it needs them, or three. FM's letters
    // are a tenth narrower than Wide has them (measured in the owner's picture of 27 Dec: 14%)
    internal static (float Size, int Lines) Engraved(string name, float w)
    {
        int Lines(float size)
        {
            int n = 1; string at = "";
            foreach (string word in (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (Wide(word, size) / 1.1f > w) return 9;
                string with = at == "" ? word : at + " " + word;
                if (Wide(with, size) / 1.1f > w) { n++; at = word; } else at = with;
            }
            return n;
        }
        foreach (int most in new[] { 2, 3 }) foreach (float size in new[] { 13f, 12f, 11f }) if (Lines(size) is var n && n <= most) return (size, n);
        return (10, 3);
    }
    private static string Times(int n) => n == 1 ? "once" : n == 2 ? "twice" : $"{n} times";
    internal static List<(string, string)> TrophyTip(Trophy q)
    {
        var o = new List<(string, string)> { ("Won", q.Won.ToString(Inv)) };
        // the years, eight to a line
        for (int i = 0; i < q.WonIn.Count && i < 40; i += 8) o.Add((i == 0 ? "Years" : "", string.Join(", ", q.WonIn.Skip(i).Take(8))));
        if (q.Second > 0) o.Add(("Runner-up", q.Second.ToString(Inv)));
        if (q.Third > 0) o.Add(("Third", q.Third.ToString(Inv)));
        return o;
    }

    // ---- transfers: the largest each way, one figure a row -----------------------------------------------------------------------
    // 0.10.16 to 0.10.22 only those with a fee: a club whose sales were free, undisclosed or loans showed one of its four and half
    // an empty tile (Groningen, the owner 23 Dec 00:17). Now every kind of deal counts, those with a fee first, and a side with few leaves
    // its room to the other.

    internal const int DealRows = 7;
    // how many of each side's stand in the tile's rows
    internal static (int In, int Out) Share(int ins, int outs, int rows)
    {
        int half = rows / 2;
        if (ins <= half) return (ins, Math.Min(outs, rows - Math.Max(1, ins)));      // "No signings" takes a row too
        if (outs <= half) return (Math.Min(ins, rows - Math.Max(1, outs)), outs);
        return (half, half);
    }
    // the order they are listed in: a fee, undisclosed, nominal, on loan, free, not said
    internal static int DealOrder(double fee, bool loan) => loan ? 3 : fee > 0 ? 0 : fee == TransferPlan.Undisclosed ? 1 : fee == TransferPlan.Nominal ? 2 : fee == 0 ? 4 : 5;
    internal static string DealSaid(double fee, bool loan, Func<double, string> money) =>
        loan ? "On loan" : fee > 0 ? money(fee) : fee == TransferPlan.Undisclosed ? "Undisclosed" : fee == TransferPlan.Nominal ? "Nominal" : fee == 0 ? "Free" : "-";

    private static void Transfers(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "transfers", x, y, w, h, "Transfers", f.Links ? "go:transfers" : null);
        float iw = w - 2;
        if (f.SeasonOf != "")
        {
            float sw = Wide(f.SeasonOf, 13) + 6, right = iw - 8;
            Arrow(t, right - 26, f.Newer ? "season:1" : null, false); Arrow(t, right - 52 - sw, f.Older ? "season:-1" : null, true);
            T(t, right - 26 - sw, 9, sw, f.SeasonOf, 13, Txt, false, 0);
        }
        const float head = 33;
        float room = h - 2 - HeadH - 14 - 4 - 2 * head;
        var (a, b) = Share(f.In.Count, f.Out.Count, Math.Clamp((int)(room / 33), 2, DealRows));
        int ra = Math.Max(1, a), rb = Math.Max(1, b);
        float row = Math.Min(38, room / (ra + rb)), half = (room + 2 * head) / 2 + 4;
        // the lower half starts in the middle, or right after the upper one where one side has more
        float second = ra * row + head <= half && rb * row + head <= half ? half : ra * row + head + Math.Min(12, room - (ra + rb) * row + 4);
        Side(t, "In", f.InN, f.InSum, f.In, a, HeadH + 5, row, iw);
        Side(t, "Out", f.OutN, f.OutSum, f.Out, b, HeadH + 5 + second, row, iw);
    }
    // the page before or after: an arrow drawn, quiet where there is none
    internal static void Arrow(Bx t, float x, string act, bool back)
    {
        var b = t.Add(new Bx { X = x, Y = 5, W = 26, H = 27, Do = act, Lit = act != null, Round = 4 });
        uint c = act != null ? Soft : Olr.Edge;
        b.Draw = p => p.Path(back ? new[] { 15.5f, 8, 10, 13.5f, 15.5f, 19 } : new[] { 10.5f, 8, 16, 13.5f, 10.5f, 19 }, c, 1, 2);
    }
    private static void Side(Bx t, string name, int n, string sum, List<Move> rows, int shown, float y, float row, float iw)
    {
        float nw = Wide(name, 15, true) + 8;
        T(t, 16, y + 6, nw, name, 15, Txt, true);
        if (n >= 0) T(t, 16 + nw, y + 7, 60, n.ToString(Inv), 13, Soft);
        T(t, iw - 176, y + 6, 160, sum, 15, Txt, true, 1);
        float ry = y + 33;
        if (rows.Count == 0) { Hair(t, 16, ry, iw - 32); T(t, 16, ry + row / 2 - 9, iw - 32, n != 0 ? "Not known" : name == "In" ? "No signings" : "No sales", 13, Mute); return; }
        for (int i = 0; i < shown; i++, ry += row)
        {
            var m = rows[i]; float mid = ry + row / 2;
            Hair(t, 16, ry, iw - 32);
            Player(t, 16, mid, iw - 16 - 16 - 84 - 32, m.P, FaceSize.Row, 14);
            t.Add(new Bx { X = iw - 16 - 84 - 23, Y = mid - 10.5f, W = 20, H = 20, Badge = m.Club });
            if (m.Club.Is) t.Add(new Bx { X = iw - 16 - 84 - 26, Y = mid - 14, W = 28, H = 28, TipTitle = m.Club.Name, Tip = new() { (m.Loan ? name == "In" ? "On loan from" : "On loan to" : name == "In" ? "Signed from" : m.Fee > 0 ? "Sold to" : "Went to", m.Club.Name) } });
            bool sum_ = m.Fee > 0 && !m.Loan || m.Shown.Any(char.IsDigit);      // a word in place of a figure is quieter
            T(t, iw - 16 - 84, mid - (sum_ ? 10 : 8.5f), 84, m.Shown, sum_ ? 14 : 12, sum_ ? Txt : Soft, sum_, 1);
        }
    }

    // ---- the club ------------------------------------------------------------------------------------------------------------------

    private static void Club(Bx page, ClubFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "club", x, y, w, h, "The club", f.Links ? "go:club" : null);
        float iw = w - 2, foot = 118;
        T(t, 16, HeadH + 10, 200, "League finishes", 12, Mute, true);
        float gy = HeadH + 32, gh = h - 2 - foot - gy - 6;
        if (f.Seasons.Count >= 2) LeagueGraph.Small(t, f.Seasons, 12, gy, iw - 24, gh);
        else T(t, 16, gy + gh / 2 - 12, iw - 32, "No past seasons known", 13, Soft, false, 0);
        Hair(t, 16, h - 2 - foot, iw - 32, 0.12f);
        var facts = new[] { ("Average attendance", f.Crowd), ("Season tickets", f.Tickets), ("Owner", f.Owner), ("Training", f.Training), ("Youth facilities", f.Youth), ("Corporate facilities", f.Business) };
        // three columns, each as wide as its own words need ("Enjoying life at the club" beside "Superb")
        var need = new float[3];
        for (int i = 0; i < 6; i++) need[i % 3] = Math.Max(need[i % 3], Math.Max(Wide(facts[i].Item1, 12), Wide(Or(facts[i].Item2), 14)) + 12);
        float all = need.Sum(), room = iw - 32;
        for (int i = 0; i < 3; i++) need[i] = all > room ? need[i] * room / all : need[i] + (room - all) / 3;
        for (int i = 0; i < 6; i++)
        {
            int c = i % 3; float cw = need[c];
            float fx = 16 + need.Take(c).Sum(), fy = h - 2 - foot + 10 + i / 3 * 51;
            T(t, fx, fy, cw - 4, facts[i].Item1, Wide(facts[i].Item1, 12) > cw - 4 ? 11f : 12, Soft);
            string v = Or(facts[i].Item2);
            T(t, fx, fy + 19, cw - 6, v, Wide(v, 14) > cw - 6 ? 12f : 14, Txt);
        }
    }
}

// The league places of past seasons: a band a division, the top of each its first place.
internal static class LeagueGraph
{
    private static List<LeagueYear> Shown(IReadOnlyList<LeagueYear> all, int most) => all.Where(s => s.Place > 0).Skip(Math.Max(0, all.Count(s => s.Place > 0) - most)).ToList();
    private static string Said(IEnumerable<LeagueYear> s) => string.Join(",", s.Select(q => q == null ? "" : $"{q.Level}.{q.Place}.{q.Teams}.{q.Fate}"));
    private static uint Ink(LeagueYear s) => s.Fate == 1 ? Win : s.Fate == 2 ? Loss : s.Place == 1 && s.Level <= 1 ? Gold : Before;
    internal static string ShortYear(string y)
    {
        var m = System.Text.RegularExpressions.Regex.Match(y ?? "", @"(\d{2})?(\d{2})\s*/\s*(?:\d{2})?(\d{2})");
        return m.Success ? m.Groups[2].Value + "/" + m.Groups[3].Value : y ?? "";
    }

    private sealed class Grid
    {
        public float L, T, R, B; public int N; public List<int> Levels; public Dictionary<int, int> Teams; public float Pad, PadX;
        public float X(int i) => N < 2 ? (L + R) / 2 : L + PadX + (R - L - 2 * PadX) * i / (N - 1);
        public float Band => (B - T) / Levels.Count;
        public float Y(int level, int place) { float t = T + Levels.IndexOf(level) * Band; return t + Pad + (Band - 2 * Pad) * (place - 1) / Math.Max(1, Teams[level] - 1); }
    }
    private static Grid Of(List<LeagueYear> s, float l, float t, float r, float b, float pad, float padX, IEnumerable<LeagueYear> with = null)
    {
        var all = with == null ? s : s.Concat(with).ToList();
        var levels = all.Select(q => q.Level).Distinct().OrderBy(q => q).ToList();
        return new Grid { L = l, T = t, R = r, B = b, N = s.Count, Levels = levels, Pad = pad, PadX = padX, Teams = levels.ToDictionary(k => k, k => all.Where(q => q.Level == k).Max(q => Math.Max(q.Teams, q.Place))) };
    }
    private static void Bands(Bx t, Grid g, List<LeagueYear> s, float x, float y, float size)
    {
        for (int i = 0; i < g.Levels.Count; i++)
        {
            float by = g.T + i * g.Band;
            t.Add(new Bx { X = x + g.L, Y = y + by, W = g.R - g.L, H = g.Band - 1, Fill = Head, FillA = i % 2 == 0 ? 0.075f : 0.03f });
            string n = s.LastOrDefault(q => q.Level == g.Levels[i])?.CompShort ?? "";
            T(t, x, y + by + g.Band / 2 - size * 0.7f, g.L - 8, n, size, Soft, true, 1);
        }
    }

    internal static void Small(Bx t, IReadOnlyList<LeagueYear> all, float x, float y, float w, float h)
    {
        var s = Shown(all, 20);
        float left = Math.Clamp(s.Max(q => Wide(q.CompShort, 12, true)) + 12, 30, 104);
        var g = Of(s, left, 0, w, h - 20, 8, 12);
        Bands(t, g, s, x, y, 12);
        t.Add(new Bx { X = x, Y = y, W = w, H = h - 20, Sig = Said(s), Draw = p =>
        {
            p.Path(s.SelectMany((q, i) => new[] { g.X(i), g.Y(q.Level, q.Place) }).ToArray(), Steel, 1, 2);
            for (int i = 0; i < s.Count; i++) p.Disc(g.X(i), g.Y(s[i].Level, s[i].Place), Ink(s[i]) == Before ? 3 : 4.5f, Ink(s[i]), 1);
        } });
        Tips(t, g, s, x, y, h - 20);
        int step = Math.Max(1, (int)Math.Ceiling(s.Count * 58f / (w - left)));
        for (int i = s.Count - 1; i >= 0; i -= step) T(t, x + Math.Min(g.X(i) - 24, w - 48), y + h - 18, 48, ShortYear(s[i].Year), 11.5f, Soft, false, 0);
    }
    private static void Tips(Bx t, Grid g, List<LeagueYear> s, float x, float y, float h)
    {
        float step = s.Count < 2 ? 40 : g.X(1) - g.X(0);
        for (int i = 0; i < s.Count; i++)
        {
            var q = s[i];
            var tip = new List<(string, string)> { ("Finished", $"{Ordinal(q.Place)} of {(q.Teams > 0 ? q.Teams : q.Place)}"), ("League", q.Comp != "" ? q.Comp : q.CompShort) };
            if (q.Fate == 1) tip.Add(("Then", "Promoted")); else if (q.Fate == 2) tip.Add(("Then", "Relegated"));
            float l = Math.Max(g.L, g.X(i) - step / 2), r = Math.Min(g.R, g.X(i) + step / 2);
            t.Add(new Bx { X = x + l, Y = y, W = r - l, H = h, TipTitle = q.Year, Tip = tip });
        }
    }
    internal static string Ordinal(int p) => p + (p % 100 is 11 or 12 or 13 ? "th" : (p % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });

    // The history page's: places written in the dots; from the season you took charge in the club's colour; another club's line behind
    internal static void Large(Bx t, IReadOnlyList<LeagueYear> all, float x, float y, float w, float h, int began, uint accent, IReadOnlyList<LeagueYear> other)
    {
        var s = Shown(all, 20);
        var o = other == null ? new List<LeagueYear>() : s.Select(q => other.FirstOrDefault(z => z.Year == q.Year && z.Place > 0)).ToList();
        float left = Math.Clamp(s.Max(q => Wide(q.CompShort, 13, true)) + 14, 40, 114), bottom = h - 26;
        var g = Of(s, left, 6, w, bottom, 16, 24, o.Where(q => q != null));
        Bands(t, g, s.Concat(o.Where(q => q != null)).ToList(), x, y, 13);
        int from = began <= 0 ? -1 : s.FindIndex(q => ClubRead.YearOf(q.Year) >= began);
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h - 20, Sig = $"{Said(s)}/{Said(o)}/{from}/{accent}" });
        b.Draw = p =>
        {
            if (from > 0) { float bx = (g.X(from - 1) + g.X(from)) / 2; p.Line(bx, g.T, bx, g.B, accent, 0.7f, 1.3f, true); }
            // the other club's, in runs: it may have been in a league FM keeps no places for
            var run = new List<float>();
            for (int i = 0; i <= o.Count; i++)
            {
                if (i < o.Count && o[i] != null) { run.Add(g.X(i)); run.Add(g.Y(o[i].Level, o[i].Place)); continue; }
                if (run.Count > 2) p.Path(run.ToArray(), 0xB58BE0, 0.85f, 2);
                run.Clear();
            }
            for (int i = 0; i < o.Count; i++) if (o[i] != null) p.Disc(g.X(i), g.Y(o[i].Level, o[i].Place), 4, 0xB58BE0, 1);
            var pts = s.Select((q, i) => (X: g.X(i), Y: g.Y(q.Level, q.Place))).ToList();
            int cut = from < 0 ? pts.Count : from;
            if (cut > 1) p.Path(pts.Take(Math.Min(pts.Count, cut + (from > 0 ? 1 : 0))).SelectMany(q => new[] { q.X, q.Y }).ToArray(), Steel, 1, 2);
            if (from >= 0 && pts.Count - from > 1) p.Path(pts.Skip(from).SelectMany(q => new[] { q.X, q.Y }).ToArray(), accent, 1, 2.5f);
            for (int i = 0; i < s.Count; i++)
            {
                uint c = Ink(s[i]);
                p.Disc(pts[i].X, pts[i].Y, 11, c == Before ? Olr.Lifted : c, 1); p.Ring(pts[i].X, pts[i].Y, 11, c, 1, 1.5f);
            }
        };
        for (int i = 0; i < s.Count; i++)
            b.Add(new Bx { X = g.X(i) - 12, Y = g.Y(s[i].Level, s[i].Place) - 9, W = 24, H = 18, Text = s[i].Place.ToString(Inv), Size = 11.5f, Bold = true, Align = 0, Ink = Ink(s[i]) == Before ? Txt : Olr.Deep });
        if (from > 0)
        {
            const string words = "You took charge"; float bx = (g.X(from - 1) + g.X(from)) / 2, ww = Wide(words, 12) + 4;
            bool leftOf = bx - ww - 8 > left;
            // where the line of places doesn't run: the foot of the bands, if they start low, else their top
            T(t, x + (leftOf ? bx - ww - 7 : bx + 7), y + g.B - 20, ww, words, 12, ClubInk.Lift(accent, 4.5), false, (sbyte)(leftOf ? 1 : -1));
        }
        Tips(t, g, s, x, y, h - 20);
        int step = Math.Max(1, (int)Math.Ceiling(s.Count * 50f / (w - left)));
        for (int i = s.Count - 1; i >= 0; i -= step) T(t, x + Math.Min(g.X(i) - 25, w - 50), y + h - 19, 50, ShortYear(s[i].Year), 12, Soft, false, 0);
    }
}
