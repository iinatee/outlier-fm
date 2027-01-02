using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the first step: the team as the tactic has it. Each of the eleven places is a card by itself: who is picked there, the role with the
// ball and without it, why it needs someone, and how many better ones have been found. Beside it the places that need someone most, and where the
// players come from (FindPlan.cs)
internal static partial class FindPlan
{
    private const uint Turf = Olr.Well;
    private static float SideW(float w) => Roomy(w) ? 480 : 344;

    private static void Team(Bx page, Recruiting f, RecruitView v, float w, float y, float h)
    {
        float sw = SideW(w), pw = w - Left * 2 - sw - Space, x = Left + pw + Space; var t = page.Add(new Bx { Key = "team", X = Left, Y = y, W = pw, H = h, Fill = Olr.Pitch, Round = 8, Clip = true }); Field(t, pw, h, 24, 14);
        foreach (var c in Cards(f.Needs, pw, h)) Card(t, f, v, c);
        int rows = 2 + (f.Found.Exists(p => p.Free) ? 1 : 0) + 1; float from = 2 + HeadH + 10 + rows * 30 + 10 + 36 + 14; Needed(page, f, v, x, y, sw, h - from - Space); Origins(page, f, v, x, y + h - from, sw, from);
    }

    // ---- the pitch ------------------------------------------------------------------------------------------------------------------------

    private static void Field(Bx t, float w, float h, float side, float end)
    {
        t.Add(new Bx { W = w, H = h, Sig = $"field {w:0} {h:0}", Draw = d =>
        {
            for (int i = 0; i < 6; i += 2) d.Rect(0, h * i / 6, w, h / 6, Olr.PitchMown, 1); const uint c = Olr.White; const float a = 0.16f, q = 1.3f; float l = side, r = w - side, u = end, b = h - end, m = w / 2, bw = w * 0.2f, bh = h * 0.14f;
            d.Path(new[] { l, u, r, u, r, b, l, b }, c, a, q, true); d.Line(l, h / 2, r, h / 2, c, a, q); d.Ring(m, h / 2, h * 0.13f, c, a, q); d.Path(new[] { m - bw, u, m - bw, u + bh, m + bw, u + bh, m + bw, u }, c, a, q); d.Path(new[] { m - bw, b, m - bw, b - bh, m + bw, b - bh, m + bw, b }, c, a, q);
        } });
    }
    // Where each place stands, 0 to 1 across and up: the lines in use at even steps, and those of a line from the left to the right of it
    internal static List<(Need N, int Line, int Lines, int In, int Of)> Lines(List<Need> needs)
    {
        static int Row(Need n) => n.At.Mask == 1 ? 0 : n.At.Y < 1.5f ? 1 : n.At.Y < 2.5f ? 2 : n.At.Y < 3.5f ? 3 : n.At.Y < 4.5f ? 4 : 5;
        var used = needs.Select(Row).Distinct().OrderBy(r => r).ToList(); var o = new List<(Need, int, int, int, int)>();
        foreach (var g in needs.GroupBy(Row)) { var l = g.OrderBy(n => n.At.X).ThenBy(n => n.Side).ThenBy(n => n.Slot).ToList(); for (int i = 0; i < l.Count; i++) o.Add((l[i], used.IndexOf(g.Key), used.Count, i, l.Count)); }
        return o;
    }
    internal readonly record struct Spot(Need N, float X, float Y, float W, float H);
    // The cards: as large as the room allows where the fullest line has them side by side, those at the wings at the sides, the others about the middle
    internal static List<Spot> Cards(List<Need> needs, float w, float h)
    {
        const float m = 14, gap = 10; var all = Lines(needs); int lines = Math.Max(1, all.Max(c => c.Lines)), most = all.Max(c => c.Of); float cw = (float)Math.Floor(Math.Min(290, (w - 2 * m - (most - 1) * gap) / most)), ch = (float)Math.Floor(Math.Min(cw < 250 ? 110 : 104, (h - 2 * m - (lines - 1) * 8) / lines));
        float step = lines < 2 ? 0 : (h - 2 * m - ch) / (lines - 1); var o = new List<Spot>();
        foreach (var line in all.GroupBy(c => c.Line))
        {
            var mid = line.Where(c => c.N.At.X == 0).OrderBy(c => c.In).ToList(); bool wings = line.Any(c => c.N.At.X != 0); float room = w - 2 * m - (wings ? 2 * (cw + gap) : 0), y = h - m - ch - line.Key * step, low = mid.Count > 0 && line.Key > 0 ? Math.Min(18, Math.Max(0, step - ch - 8)) : 0;
            float apart = mid.Count < 2 ? 0 : Math.Min(Math.Max(cw + gap, w * 0.25f), (room - cw) / (mid.Count - 1));
            for (int i = 0; i < mid.Count; i++) { float side = mid.Count == 1 && !wings ? 0 : i - (mid.Count - 1) / 2f; o.Add(new(mid[i].N, (float)Math.Round(w / 2 - cw / 2 + side * apart), (float)Math.Round(y), cw, ch)); }
            foreach (var c in line.Where(c => c.N.At.X != 0)) o.Add(new(c.N, c.N.At.X < 0 ? m : w - m - cw, (float)Math.Round(y + low), cw, ch));
        }
        return o;
    }
    private static void Card(Bx t, Recruiting f, RecruitView v, Spot c)
    {
        var n = c.N; var p = n.Man; bool need = n.State >= 2, wide = c.W >= 250; var b = t.Add(new Bx { X = c.X, Y = c.Y, W = c.W, H = c.H, Fill = Turf, FillA = 0.96f, Edge = need ? Olr.Gold : Olr.EdgeStrong, Round = 8, Do = "pos:" + n.Key, Lit = true, TipTitle = n.Name, Tip = Here(n) });
        const float foot = 28; float px = wide && c.W < 275 ? 10 : 12; float iw = c.W - 2, ih = c.H - 2, pw = Wide(n.At.Pill, 13, true) * 0.72f + 15, face = wide ? Math.Min(c.W < 275 ? 44 : 54, ih - foot - 14) : Math.Min(38, ih - foot - 40), top = (ih - foot - (wide ? 60 : face + 36)) / 2, nx = px + face + (c.W < 275 ? 9 : 12), ny = wide ? top : top + face / 2 - 11.5f;
        b.Add(new Bx { X = px, Y = wide ? (ih - foot - face) / 2 : top, W = face, H = face, Face = p?.P ?? new Named() });
        T(b, nx, ny, iw - nx - pw - px - 6, Short(p, iw - nx - pw - px - 6), 16, p == null ? Soft : White, true); var g = b.Add(new Bx { X = iw - px - pw, Y = ny + 1, W = pw, H = 21, Fill = n.At.Ink, Round = 4 }); g.Add(new Bx { W = pw, H = 21, Text = n.At.Pill, Size = 13, Ink = White, Bold = true, Narrow = true, Align = 0 });
        float rx = wide ? nx : px, ry = wide ? top + 24 : top + face + 1; var (with, without) = (n.With.Find(r => r.Own), n.Without.Find(r => r.Own));
        foreach (var (what, r) in new[] { ("IP", with), ("OOP", without) }) { if (r != null) { float rw = iw - px - rx - 35 + 4, z = 13; string name = RoleFit(r.Name, rw, z); while (z > 12 && Wide(name, z) > rw) z -= 0.5f; T(b, rx, ry + 1, 32, what, 12, Mute); T(b, rx + 35, ry, rw, name, z, Olr.Second); } ry += 18; }
        b.Add(new Bx { Y = ih - foot, W = iw, H = foot, Fill = Olr.White, FillA = 0.04f, Round = Olr.InPanel }); b.Add(new Bx { Y = ih - foot, W = iw, H = 1, Fill = Olr.White, FillA = 0.1f });
        string found = Found(f, n, v.Find, c.W < 275, out uint ink); float fw = Wide(found, 14, ink == Olr.GoodText) + 3, ww = iw - 2 * px - fw - 8; T(b, iw - px - fw, ih - foot + 4, fw, found, 14, ink, ink == Olr.GoodText, 1); string why = n.Why; why = Briefly(why, ww, 14);
        T(b, px, ih - foot + 4, ww, why, 14, need ? Olr.Gold : Olr.Second);
    }
    private static string Short(Prospect p, float w) => p == null ? "Nobody" : Last(p, w, 16);
    private static string Found(Recruiting f, Need n, FindView q, bool brief, out uint ink)
    {
        int k = FindRule.Better(f, n, q); ink = k > 0 ? Olr.GoodText : Mute; if (k > 0) return brief ? $"{k} better" : $"{k} better found"; if (!f.FoundIn && !f.Done) return "Reading\u2026"; return brief ? "None better" : "None better yet";
    }
    // A role's name as it fits: whole, or with the position at its end in letters
    private static readonly (string Long, string Short)[] Ends = { ("Defensive Midfielder", "DM"), ("Attacking Midfielder", "AM"), ("Central Midfielder", "CM"), ("Wide Midfielder", "WM"), ("Centre-Back", "CB"), ("Full-Back", "FB"), ("Wing-Back", "WB"), ("Centre Forward", "CF"), ("Goalkeeper", "GK"), ("Midfielder", "Mid") };
    internal static string RoleFit(string s, float w, float size) { if (Wide(s, size) <= w) return s; foreach (var (end, by) in Ends) if (s.Length > end.Length && s.EndsWith(end, StringComparison.Ordinal)) return s.Substring(0, s.Length - end.Length) + by; return s; }
    private static List<(string, string)> Here(Need n)
    {
        var l = RecruitRule.Ours(n).Take(5).Select(p => (p.P.Name, p.Now.Known ? RecruitRule.StarText(p.Now.Value) : "")).ToList(); if (l.Count == 0) l.Add(("You have nobody here", "")); else if (n.Open) l.Insert(0, ("Nobody is picked here yet", "")); l.Add(("Click to see who has been found", "")); return l;
    }

    // ---- beside it ------------------------------------------------------------------------------------------------------------------------

    private static void Needed(Bx page, Recruiting f, RecruitView v, float x, float y, float w, float h)
    {
        var t = page.Add(new Bx { Key = "needed", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, w - 2, HeadH); t.Add(new Bx { X = 18, Y = HeadH / 2 - 5, W = 9, H = 9, Fill = Olr.Gold, Round = 4.5f }); Head2(t, 37, 7.5f, "Needs a Player");
        const float px = 18; float iw = w - 2, room = h - 2 - HeadH; var l = f.Needs.Where(n => n.State >= 2).ToList(); if (l.Count == 0) { t.Add(new Bx { X = px, Y = HeadH + 24, W = iw - 2 * px, H = 44, Text = "Every place is well covered. Press any place to look for someone better.", Size = 15, Ink = Soft, Wrap = true }); return; }
        int most = Math.Clamp((int)(room / 104), 1, 5); float rh = Math.Min(122, (float)Math.Floor(room / Math.Min(l.Count, most))), at = HeadH; const float face = 46;
        foreach (var n in l.Take(most))
        {
            float py = (rh - 46 - 34 - 9) / 2; if (at > HeadH) t.Add(new Bx { Y = at, W = iw, H = 1, Fill = Olr.Rule }); var p = n.Man; t.Add(new Bx { X = px, Y = at + py, W = face, H = face, Face = p?.P ?? new Named() }); float nx = px + face + 13, nw = iw - px - nx;
            T(t, nx, at + py, nw, n.Name, 16, White, true); string why = p == null ? n.Why : Low(n.Why); T(t, nx, at + py + 23, nw, p == null ? why : Wide($"{p.P.Name}: {why}", 14) <= nw ? $"{p.P.Name}: {why}" : $"{p.Last}: {why}", 14, Olr.Gold);
            string found = Found(f, n, v.Find, false, out uint ink); T(t, px, at + py + 46 + 9 + 7, iw - 2 * px - 130, found, 14, ink, ink == Olr.GoodText); Button(t, iw - px - 120, at + py + 46 + 9, 120, "Find Players", "pos:" + n.Key, true); at += rh;
        }
        // and under them, where there is room, those who are neither needed nor well covered
        var next = f.Needs.Where(n => n.State == 1).ToList(); const float nh = 58; int can = Math.Min(next.Count, (int)((h - 2 - at - 34) / nh)); if (can <= 0) return;
        t.Add(new Bx { Y = at, W = iw, H = 1, Fill = Olr.Rule }); Head3(t, px, at + 11, iw - 2 * px, "Could Be Stronger"); at += 34;
        foreach (var n in next.Take(can))
        {
            var p = n.Man; var b = t.Add(new Bx { X = 1, Y = at, W = iw - 2, H = nh, Do = "pos:" + n.Key, Lit = true }); if (n != next[0]) b.Add(new Bx { X = px, W = iw - 2 - 2 * px, H = 1, Fill = Olr.Rule }); b.Add(new Bx { X = px, Y = 10, W = 38, H = 38, Face = p?.P ?? new Named() });
            string found = Found(f, n, v.Find, w < 400, out uint ink); float fw = Wide(found, 14, ink == Olr.GoodText) + 3, nx = px + 38 + 13, nw = iw - 2 - px - nx, tw = nw - fw - 8; string why = Low(n.Why), line = p == null ? n.Why : Wide($"{p.Last}: {why}", 13.5f) <= tw ? $"{p.Last}: {why}" : Briefly(n.Why, tw, 13.5f);
            T(b, nx, 7, nw, n.Name, 15, Txt, true); T(b, nx, 30, tw, line, 13.5f, Soft); T(b, iw - 2 - px - fw, 29.5f, fw, found, 14, ink, ink == Olr.GoodText, 1); at += nh;
        }
    }
    // Why a place needs someone, shorter where it has to be
    private static string Briefly(string s, float w, float size) => Wide(s, size) <= w ? s : s.Replace("Contract ends", "Ends").Replace("Below your team\u2019s level", "Below your level").Replace("Weakest in your team", "Your weakest").Replace("Nobody for this place", "Nobody");
    private static string Low(string s) => s == "" ? s : char.ToLowerInvariant(s[0]) + s.Substring(1);

    private static void Origins(Bx page, Recruiting f, RecruitView v, float x, float y, float w, float h)
    {
        var q = v.Find; var t = Panel(page, "origins", x, y, w, h, "Where Players Come From"); const float px = 18, rh = 30; float iw = w - 2, at = HeadH + 8; int leagues = f.Crowds.Values.Sum(c => c.All); int Of(Func<Prospect, bool> is_) => f.Found.Count(is_);
        int scouts = Of(p => (FindRule.From(p) & Src.Scouts) != 0), listed = Of(p => (FindRule.From(p) & Src.Shortlist) != 0), free = Of(p => p.Free), all = leagues + Of(p => (p.By & By.Data) == 0); if (all > 0) T(t, iw - px - 90, 9, 90, all.ToString("#,0", Inv), 14, Soft, false, 1);
        void Row(string what, string value, bool quiet = false) { if (at > HeadH + 8) t.Add(new Bx { X = px, Y = at, W = iw - 2 * px, H = 1, Fill = Olr.Rule }); T(t, px, at + 4, iw - 2 * px - 84, what, 15, Txt); T(t, iw - px - 84, at + 4, 84, value, 15, quiet ? Soft : White, !quiet, 1); at += rh; }
        string N_(int k) => k == 0 && !f.FoundIn && !f.Done ? "Reading\u2026" : k.ToString("#,0", Inv);
        Row(q.Picked.Count == 1 ? "The league you picked" : q.Picked.Count > 1 ? $"The {q.Picked.Count} leagues you picked" : "Leagues you picked", q.Picked.Count == 0 && leagues == 0 ? "None" : leagues == 0 && q.Busy ? "Reading\u2026" : leagues.ToString("#,0", Inv), leagues == 0);
        Row("Your scouts", N_(scouts), scouts == 0); Row("Your shortlist", N_(listed), listed == 0); if (free > 0) Row("Free agents", N_(free));
        float bw = (iw - 2 * px - 10) / 2; if (q.Leagues.Count > 0) Button(t, px, h - 2 - 14 - 36, bw, "Pick Leagues", "open:leagues", h: 36); Button(t, q.Leagues.Count > 0 ? px + bw + 10 : px, h - 2 - 14 - 36, bw, "Scout Reports", "go:Reports", h: 36);
    }

    // ---- the small one, beside the list: another place at a press ---------------------------------------------------------------------------

    private static void Mini(Bx t, Recruiting f, Need now, float x, float y, float w, float h)
    {
        var b = t.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Pitch, Round = 5, Clip = true }); Field(b, w, h, 8, 6); const float ph = 24;
        foreach (var line in Lines(f.Needs).GroupBy(c => c.Line))
        {
            var l = line.ToList(); var mid = l.Where(c => c.N.At.X == 0).OrderBy(c => c.In).ToList(); int lines = l[0].Lines; float cy = lines < 2 ? h / 2 : h - 18 - line.Key * (h - 36) / (lines - 1); float Pw(Need n) => Wide(n.At.Pill, 13, true) * 0.72f + 17; float beside = l.Count > mid.Count ? Math.Max(w * 0.13f, 3 + l.Where(c => c.N.At.X != 0).Max(c => Pw(c.N)) / 2) + l.Where(c => c.N.At.X != 0).Max(c => Pw(c.N)) / 2 + 5 : 6, apart = mid.Count < 2 ? 0 : Math.Min(w * 0.27f, (w - 2 * beside - Pw(mid[0].N)) / (mid.Count - 1));
            foreach (var c in l)
            {
                var n = c.N; bool on = n == now, need = n.State >= 2; float pw = Pw(n), cx = n.At.X < 0 ? w * 0.13f : n.At.X > 0 ? w * 0.87f : w / 2 + (mid.IndexOf(c) - (mid.Count - 1) / 2f) * apart, low = n.At.X != 0 && mid.Count > 0 ? 5 : 0;
                var q = b.Add(new Bx { X = Math.Clamp(cx - pw / 2, 3, w - pw - 3), Y = cy + low - ph / 2, W = pw, H = ph, Fill = on ? Main : Olr.Deep, FillA = on ? 1 : 0.85f, Edge = on ? Olr.White : need ? Olr.Gold : Olr.EdgeStrong, Round = 12, Do = on ? null : "pos:" + n.Key, Lit = !on, TipTitle = n.Name, Tip = new() { (n.Man?.P.Name ?? "Nobody", ""), (n.Why, "") } });
                q.Add(new Bx { W = pw - 2, H = ph - 2, Text = n.At.Pill, Size = 13, Ink = on ? White : Txt, Bold = true, Narrow = true, Align = 0 });
            }
        }
    }
}
