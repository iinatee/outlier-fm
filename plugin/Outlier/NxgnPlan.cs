using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// FM's NXGN message as Outlier's page: the first five large, everyone else in columns, so that the fifty stand on one page at 21:9; our own in the club's colour, a player's position
// in the colour it has everywhere, and signs for who is being scouted and who is on a shortlist. Above it the two buttons. (FM's: a paragraph with our players in it and fifty cards,
// three screens of them, without a position.) Fewer columns where the message is narrower; then the list scrolls. No FM types (NxgnTests, tools/club-preview).
internal static class NxgnPlan
{
    internal const float MinW = 620, MinH = 360;
    internal const string List = "nx:list";
    internal const string Glass = "game-concepts-scouting-magnifying-glass_small", Star = "game-concepts-shortlist_small";
    private const float Pad = 16, Gap = 12, HeadRow = 34, RowMin = 32, RowMost = 38;

    internal static Bx Build(NxgnFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        float iw = w - 2 * Pad, y = 12;
        Head(page, f, Pad, y, iw);
        y += HeadRow + 12;
        int top = Math.Min(f.Men.Count, Math.Clamp((int)((iw + Gap) / 285), 1, 5));
        float card = (iw - (top - 1) * Gap) / Math.Max(1, top), ch = 118;
        for (int i = 0; i < top; i++) First(page, f.Men[i], Pad + i * (card + Gap), y, card, ch);
        y += ch + Gap;
        Rest(page, f, top, Pad, y, iw, h - y - 12);
        return page;
    }

    // What the signs mean, with how many there are, and the buttons
    private static void Head(Bx page, NxgnFacts f, float x, float y, float w)
    {
        var t = page.Add(new Bx { Key = "head", X = x, Y = y, W = w, H = HeadRow });
        var (ours, scouted, listed) = NxgnRule.Counts(f);
        float right = w;
        var (words, can) = NxgnRule.Shortlist(f);
        right = Button(t, right, words, can, List, f.State == NxgnList.Working || f.State == NxgnList.Done, f);
        var (scout, may) = NxgnRule.Scout(f);
        float bw = Room(scout);
        if (may && f.Records != null) t.Add(new Bx { X = right - bw, Y = 2, W = bw, H = 30, Act = new FmAct { Id = RecruitDraw.Do.Scout, On = f.Records, Text = scout, Main = true, Key = f.Set, With = new[] { ("human", f.Human) } } });
        else Still(t, right - bw, bw, scout, false);
        right -= bw + 12;
        float at = 0;
        void Part(string s, Action<float> sign) { float n = Wide(s, 14, false) + 6; if (at + 24 + n > right) return; sign(at); T(t, at + 24, 7, n, s, 14, Second_); at += 24 + n + 18; }
        Part($"{ours} yours", q => t.Add(new Bx { X = q, Y = 10, W = 14, H = 14, Fill = UsMark, Round = 3 }));
        Part($"{scouted} being scouted", q => t.Add(new Bx { X = q, Y = 9, W = 16, H = 16, Style = Glass }));
        Part($"{listed} shortlisted", q => t.Add(new Bx { X = q, Y = 9, W = 16, H = 16, Style = Star }));
    }
    private const uint Second_ = Olr.Second;
    private static float Room(string s) => Wide(s, 13, true) + 28;

    private static float Button(Bx t, float right, string s, bool can, string act, bool told, NxgnFacts f)
    {
        float w = Room(s), x = right - w;
        if (!can) { Still(t, x, w, s, told); return x - 8; }
        var b = t.Add(new Bx { X = x, Y = 2, W = w, H = 30, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Do = act, Lit = true, Hot = Olr.Rule });
        b.Add(new Bx { W = w - 2, H = 28, Text = s, Size = 13, Ink = Txt, Align = 0 });
        return x - 8;
    }
    // One that can't be pressed: dimmed, or in plain words what became of it
    private static void Still(Bx t, float x, float w, string s, bool told)
    {
        var b = t.Add(new Bx { X = x, Y = 2, W = w, H = 30, Edge = told ? null : Olr.Rule, Round = 4 });
        b.Add(new Bx { W = w - (told ? 0 : 2), H = told ? 30 : 28, Text = s, Size = 13, Ink = told ? Olr.GoodText : Mute, Bold = told, Align = 0 });
    }

    private static string Years(double age) => double.IsNaN(age) ? "" : ((int)age).ToString(Inv);

    private static void First(Bx page, NxgnMan m, float x, float y, float w, float h)
    {
        bool us = m.Ours == true;
        var t = page.Add(new Bx { Key = "top" + m.Rank, X = x, Y = y, W = w, H = h, Fill = Tile, Edge = us ? UsMark : Edge, EdgeA = us ? 0.8f : 1, Round = 8, Clip = true });
        if (us) t.Add(new Bx { W = w - 2, H = h - 2, Fill = UsMark, FillA = UsWash, Round = Olr.InPanel });
        float face = w >= 270 ? 84 : 64, fy = (h - 2 - face) / 2, fx = 40;
        t.Add(new Bx { X = 8, Y = 8, W = 34, H = 34, Text = m.Rank > 0 ? m.Rank.ToString(Inv) : "", Size = 26, Ink = us ? UsInk : Head_, Bold = true });
        t.Add(new Bx { X = fx, Y = fy, W = face, H = face, Face = m.P });
        float tx = fx + face + 10, tw = w - 2 - tx - 10;
        Player(t, tx, 24, tw, m.P, 0, 15, true, us ? UsInk : White);
        float px = tx;
        px = Place(t, px, 48, m);
        string age = Years(m.Age); if (age != "") { T(t, px, 38, 70, age + " years", 13, Soft); px += 70; }
        if (m.Nation.Is && px + 18 <= tx + tw) t.Add(new Bx { X = px, Y = 39, W = 18, H = 18, Badge = m.Nation });
        ClubAt(t, tx, 73, tw, m, 13);
        if (m.Value != "" && !us) T(t, tx, 87, tw - 44, m.Value, 13, Soft); else if (us && m.Away) T(t, tx, 87, tw - 4, "On loan", 13, Soft);
        Signs(t, w - 10, 97, m);
    }
    private const uint Head_ = Olr.Accent;

    // The position on its colour. Returns where it ends
    private static float Place(Bx t, float x, float mid, NxgnMan m)
    {
        string s = Short(m); if (s == "") return x;
        Pill(t, x, mid, PillW, 19, s, Posn.Of(m.Mask) is { } p ? p.Ink : Olr.EdgeStrong, 11.5f);
        return x + PillW + 8;
    }
    private const float PillW = 52;
    internal static string Short(NxgnMan m) => Posn.Of(m.Mask) is { } p && Wide(m.Pos, 11.5f, true) > PillW - 4 ? p.Pill : m.Pos;

    private static void ClubAt(Bx t, float x, float mid, float w, NxgnMan m, float size)
    {
        if (!m.Club.Is) { T(t, x, mid - size * 0.7f, w, "No club", size, Mute); return; }
        t.Add(new Bx { X = x, Y = mid - 9, W = 18, H = 18, Badge = m.Club });
        T(t, x + 24, mid - size * 0.7f, w - 24, m.Club.Name, size, Soft, false, -1, m.Club);
    }

    // From the right: on a shortlist, being scouted
    private static void Signs(Bx t, float right, float mid, NxgnMan m)
    {
        if (m.Ours == true) return;
        void One(string style, string says) { right -= 16; t.Add(new Bx { X = right, Y = mid - 8, W = 16, H = 16, Style = style, Tip = new(), TipTitle = says }); right -= 6; }
        if (m.Listed == true) One(Star, "On a shortlist");
        if (m.Scouted == true) One(Glass, "Being scouted");
    }

    private static void Rest(Bx page, NxgnFacts f, int from, float x, float y, float w, float h)
    {
        int n = f.Men.Count - from; if (n <= 0) return;
        int cols = w >= 1330 ? 3 : w >= 860 ? 2 : 1, per = (n + cols - 1) / cols;
        float row = Math.Clamp((float)Math.Floor((h - 2) / per), RowMin, RowMost), full = per * row;
        bool scrolls = full > h - 2; float high = scrolls ? h : full + 2;
        var t = page.Add(new Bx { Key = "rest", X = x, Y = y, W = w, H = high });
        var home = scrolls ? t.Add(new Bx { W = w, H = high, Scrolls = true, Sig = "nxgn" }) : t;
        float room = scrolls ? w - 10 : w, cw = (room - (cols - 1) * Gap) / cols;
        for (int c = 0; c < cols; c++)
        {
            // down each column where all are in sight; across where the list scrolls, so that nobody goes down and up again to read on
            int first = scrolls ? from + c : from + c * per, step = scrolls ? cols : 1, count = scrolls ? (n - c + cols - 1) / cols : Math.Min(per, f.Men.Count - first); if (count <= 0) break;
            var box = home.Add(new Bx { X = c * (cw + Gap), W = cw, H = count * row + 2, Fill = Tile, Edge = Edge, Round = 8, Clip = true });
            for (int i = 0; i < count; i++) Line_(box, f.Men[first + i * step], i * row, cw - 2, row, i > 0);
        }
    }

    private static void Line_(Bx box, NxgnMan m, float y, float w, float h, bool hair)
    {
        bool us = m.Ours == true; float mid = h / 2;
        var r = box.Add(new Bx { Y = y, W = w, H = h });
        if (us) { r.Add(new Bx { W = w, H = h, Fill = UsMark, FillA = UsWash }); r.Add(new Bx { W = 3, H = h, Fill = UsMark }); }
        if (hair) Hair(r, 10, 0, w - 20);
        T(r, 6, mid - 9.8f, 28, m.Rank > 0 ? m.Rank.ToString(Inv) : "", 14, us ? UsInk : Head_, true, 1);
        const float signs = 44; float club = Math.Clamp((float)Math.Floor(w * 0.265f), 110, 190), clubX = w - signs - club, ageX = clubX - 27, posX = ageX - PillW - 4;
        Player(r, 40, mid, posX - 40 - 6, m.P, 26, 13, us, us ? UsInk : Txt);
        Place(r, posX, mid, m);
        T(r, ageX, mid - 9.1f, 24, Years(m.Age), 13, Soft, false, 0);
        ClubAt(r, clubX, mid, club, m, 13);
        if (us && m.Away) T(r, w - signs + 2, mid - 8.4f, signs - 8, "Loan", 12, Soft, false, 1); else Signs(r, w - 8, mid, m);
    }
}
