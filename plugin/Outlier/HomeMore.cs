using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// For 0.19 (Nathan 23 Dec 2026 19:49, on Home in 0.18.0: "Very nice. Add a few more custom presets."): four more, each made of what one kind of
// day at the club needs, with FM's own messages always at the left. Squad: who plays, who can't and who leads. Numbers: how the team and its players
// compare. Boardroom: money, transfers, contracts and what the board thinks. Calendar: five weeks at a glance. No Unity types (tests: HomePlanTests.cs).

// One of your best by data score, and the measures he stands out in
internal sealed class HomeScore { public Named P = new(); public string Pos = ""; public int Score; public readonly List<(string What, int Pct)> Top = new(); }
// A contract that ends soon
internal sealed class HomeEnd { public Named P = new(); public string When = "", Wage = ""; public bool Soon; }
// One line of the boardroom: what, how it stands, 1 good, -1 needs a look
internal sealed class HomeLine { public string What = "", Value = "", Go = ""; public int Good; }

internal sealed class HomeExtra
{
    public Eleven Team = new() { Average = true };
    public readonly List<HomeScore> Best = new();
    public readonly List<HomeEnd> Ends = new();
    public readonly List<HomeLine> Deals = new(), Mood = new();
    public string Balance = "", Forecast = "", ForecastSaid = "", BalanceSaid = "";
    public int BestOf = -1;                      // Squad.Version the best are of
    public bool TeamIn, EndsIn, BestIn, ChancesIn;           // read, if only to find nothing
}

internal static partial class HomePlan
{
    internal const int SquadRoom = 2, Numbers = 3, Boardroom = 4, Calendar = 5;

    private static Places LayMore(int design, float w, float h)
    {
        var p = new Places { None = true };
        float x0 = SideX, x1 = w - SideX, y1 = h - Foot, all = y1 - Top, wide = x1 - x0;
        float wm = R(Math.Clamp(wide * 0.235f, 470, 520)), wr = R(Math.Clamp(wide * 0.239f, 470, 540)), xc = x0 + wm + Gap, xr = x1 - wr, wc = xr - Gap - xc, hs = R(Math.Clamp(all * 0.312f, 250, 300));
        p.Messages = new(x0, Top, wm, all);
        p.Stage = new(xr, Top, wr, hs);
        p.Button = new(xr + wr - 8 - ButtonW, Top + (HeadH - ButtonH) / 2, ButtonW, ButtonH);
        float yr = Top + hs + Gap, low = y1 - yr, half = R((wc - Gap) / 2);
        switch (design)
        {
            case SquadRoom:
                float hp = R(Math.Clamp(all * 0.27f, 212, 250)), ho = R(low * 0.52f);
                p.A = new(xc, Top, wc, all - hp - Gap); p.Week = new(xc, y1 - hp, wc, hp);
                p.B = new(xr, yr, wr, ho); p.Players = new(xr, yr + ho + Gap, wr, low - ho - Gap);
                break;
            case Numbers:
                float ht = R(all * 0.5f);
                p.A = new(xc, Top, half, ht); p.B = new(xc + half + Gap, Top, wc - half - Gap, ht); p.C = new(xc, Top + ht + Gap, wc, all - ht - Gap);
                p.Table = new(xr, yr, wr, low);
                break;
            case Boardroom:
                float hm = R(Math.Clamp(all * 0.19f, 156, 180)), hd = R((all - hm - 2 * Gap) * 0.56f), yd = Top + hm + Gap, yn = yd + hd + Gap;
                p.A = new(xc, Top, wc, hm); p.B = new(xc, yd, half, hd); p.C = new(xc + half + Gap, yd, wc - half - Gap, hd);
                p.D = new(xc, yn, wc, y1 - yn); p.Table = new(xr, yr, wr, low);
                break;
            default:
                float hq = R(low * 0.44f);
                p.A = new(xc, Top, wc, all); p.B = new(xr, yr, wr, low - hq - Gap); p.Players = new(xr, y1 - hq, wr, hq);
                break;
        }
        return p;
    }

    private static void More(Bx page, HomeFacts f, int design, Places p)
    {
        Card(page, f, p.Stage);
        switch (design)
        {
            case SquadRoom: Side(page, f, p.A); Players(page, f, p.Players); Away(page, f, p.B); if (!f.FmWeek) Week(page, f, p.Week); break;
            case Numbers: Compare(page, f, p.A); Chances(page, f, p.B); Scores(page, f, p.C); Table(page, f, p.Table); break;
            case Boardroom: Purses(page, f, p.A); Lines(page, "deals", "Transfers", "go:deals", f.More.Deals, p.B, f.Settled); Ends(page, f, p.C); Moods(page, f, p.D); Table(page, f, p.Table); break;
            default: Month(page, f, p.A); Away(page, f, p.B); Players(page, f, p.Players); break;
        }
    }

    private static void Empty(Bx t, float w, float h, string s, bool say) => T(t, 16, HeadH + (h - HeadH) / 2 - 10, w - 34, say ? s : "", 14, Soft, false, 0);

    // ---- Squad ---------------------------------------------------------------------------------------------------------------------------------------

    private static void Side(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "eleven", c.X, c.Y, c.W, c.H, "Expected team", "go:tactics");
        var e = f.More.Team;
        if (e.Men.Count == 0) { Empty(t, c.W, c.H, f.More.TeamIn ? "FM has no expected team yet" : "Reading the expected team\u2026", f.Settled); return; }
        Aside(t, c.W, "Expected team", string.Join(", ", new[] { e.InShape, "average ratings this season" }.Where(s => s != "")));
        ClubPlan.Pitch(t, e, 10, HeadH - 14, c.W - 22, c.H - HeadH - 22, false, "", true, new[] { 66f, 58, 50, 44, 38, 32 });
    }

    // Everybody who can't play or may not, with what is wrong
    private static void Away(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Unavailable";
        var t = TileAt(page, "away", c.X, c.Y, c.W, c.H, title, "go:squad");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var all = f.Us.Out.Where(o => o.State != 2).Concat(f.Us.Out.Where(o => o.State == 2)).ToList();
        if (all.Count == 0) { Empty(t, c.W, c.H, "No players unavailable", f.Settled); return; }
        Aside(t, c.W, title, all.Count.ToString(Inv));
        const float least = 46; int fit = Math.Max(1, (int)(h / least)), n = all.Count <= fit ? all.Count : fit - 1;
        float rh = Math.Min(56, h / Math.Max(all.Count <= fit ? n : n + 1, 3));
        for (int i = 0; i < n; i++)
        {
            var o = all[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = w, H = rh });
            if (i > 0) Hair(r, 0, 0, w, 0.09f);
            if (o.State == 2) r.Add(new Bx { X = 17, Y = rh / 2 - 8, W = 16, H = 16, Fill = Olr.Amber, Round = 8 }); else ReportPlan.Cross(r, 16, rh / 2 - 9, 18, Loss);
            ReportPlan.Fit(r, 48, rh / 2 - 21, w - 64, o.Name, 15, White, true);
            string why = Or(o.Why, "Out");
            ReportPlan.Fit(r, 48, rh / 2 + 1, w - 64, o.State == 2 ? $"Doubtful{(o.Why == "" ? "" : ", " + char.ToLowerInvariant(why[0]) + why.Substring(1))}" : char.ToUpperInvariant(why[0]) + why.Substring(1), 13.5f, Soft);
        }
        if (n < all.Count) T(t, 48, HeadH + n * rh + rh / 2 - 10, w - 64, $"And {all.Count - n} more", 14, Soft);
        t.Add(new Bx { Y = HeadH, W = w, H = h, TipTitle = title, Tip = all.Select(o => (o.Name, o.Why)).ToList(), Card = () => OutCard(f.Us) });
    }

    // ---- Numbers -------------------------------------------------------------------------------------------------------------------------------------

    private static void Compare(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Team performance";
        var t = TileAt(page, "compare", c.X, c.Y, c.W, c.H, title, "go:datahub");
        Aside(t, c.W, title, "Compared with the league");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var s = f.Wheel.Where(q => !double.IsNaN(q.Value)).ToList();
        var (head, good, points) = ReportPlan.Told(f.Summary, f.Us.Team.Name, f.Wheel);
        if (s.Count < 3 && head == "") { Empty(t, c.W, c.H, "No figures yet", f.Settled); return; }
        float foot = head == "" ? 0 : 58, d = Math.Min(h - foot - 84, w - 260), cx = w / 2, cy = HeadH + (h - foot) / 2;
        if (s.Count >= 3)
        {
            Wheel(t, s, cx - d / 2, cy - d / 2, d, "compare");
            for (int i = 0; i < s.Count; i++)
            {
                double a = i * 2 * Math.PI / s.Count; float px = cx + (d / 2 + 14) * (float)Math.Sin(a), py = cy - (d / 2 + 14) * (float)Math.Cos(a), sx = (float)Math.Sin(a);
                string say = ReportPlan.Called(s[i].Label, s[i].Whole), v = ReportPlan.Figure(s[i].Value);
                sbyte al = Math.Abs(sx) < 0.2f ? (sbyte)0 : sx > 0 ? (sbyte)-1 : (sbyte)1;
                float room = al == 0 ? 200 : al < 0 ? w - px - 8 : px - 8, lx = al == 0 ? px - 100 : al < 0 ? px : 8;
                py = Math.Clamp(py, HeadH + 21, cy + (h - foot) / 2 - 21);
                if (al == 0) py += Math.Cos(a) > 0 ? -5 : 5;
                T(t, lx, py - 19, room, v, 14.5f, White, true, al);
                ReportPlan.Fit(t, lx, py, room, say, 12.5f, Soft, false, al).About("compare", s[i].Label);
            }
        }
        if (head == "") return;
        Hair(t, 16, HeadH + h - foot, w - 32, 0.11f);
        ReportPlan.Fit(t, 16, HeadH + h - foot + 7, w - 32, head, 15, good > 0 ? Olr.Good : good < 0 ? Loss : White, true, 0);
        ReportPlan.Fit(t, 16, HeadH + h - foot + 30, w - 32, points.Count > 0 ? points[0] : "", 13.5f, Soft, false, 0);
    }

    // Every team of the league by the chances it makes and gives away a match: up and to the right is good
    private static void Chances(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Chances";
        var t = TileAt(page, "chances", c.X, c.Y, c.W, c.H, title, "go:table");
        Aside(t, c.W, title, "Expected goals a match");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        double G(CompRow r) => double.TryParse(r.Played, System.Globalization.NumberStyles.Any, Inv, out double n) && n > 0 ? n : double.NaN;
        var all = f.Table.Where(r => !double.IsNaN(r.Xg) && !double.IsNaN(r.Xga) && !double.IsNaN(G(r))).Select(r => (R: r, X: r.Xg / G(r), Y: r.Xga / G(r))).ToList();
        if (all.Count < 4) { Empty(t, c.W, c.H, f.More.ChancesIn ? "No figures for this league yet" : "Reading the figures\u2026", f.Settled); return; }
        const float l = 34, top = 34, right = 20, bottom = 34;
        float pw = w - l - right, ph = h - top - bottom, y0 = HeadH + top;
        double x0 = all.Min(a => a.X), x1 = all.Max(a => a.X), z0 = all.Min(a => a.Y), z1 = all.Max(a => a.Y), mx = all.Average(a => a.X), mz = all.Average(a => a.Y);
        double ex = Math.Max(0.1, (x1 - x0) * 0.09), ez = Math.Max(0.1, (z1 - z0) * 0.09); x0 -= ex; x1 += ex; z0 -= ez; z1 += ez;
        float Px(double v) => (float)((v - x0) / (x1 - x0)) * pw; float Py(double v) => (float)((v - z0) / (z1 - z0)) * ph;       // fewer given away: higher
        float ax = Px(mx), ay = Py(mz);
        t.Add(new Bx { X = l, Y = y0, W = pw, H = ph, Fill = Olr.Well, Round = 4 });
        t.Add(new Bx { X = l + ax, Y = y0, W = pw - ax, H = ay, Fill = Win, FillA = 0.07f });
        t.Add(new Bx { X = l, Y = y0 + ay, W = ax, H = ph - ay, Fill = Loss, FillA = 0.07f });
        t.Add(new Bx { X = l + ax, Y = y0, W = 1, H = ph, Fill = Line, FillA = 0.25f }); t.Add(new Bx { X = l, Y = y0 + ay, W = pw, H = 1, Fill = Line, FillA = 0.25f });
        T(t, l, HeadH + 9, pw / 2, "Low xG, low xG against", 12.5f, Soft); T(t, l + pw / 2, HeadH + 9, pw / 2, "High xG, low xG against", 12.5f, Olr.GoodText, false, 1);
        T(t, l, y0 + ph + 8, pw / 2, "Low xG, high xG against", 12.5f, Olr.BadText); T(t, l + pw / 2, y0 + ph + 8, pw / 2, "High xG, high xG against", 12.5f, Soft, false, 1);
        foreach (var (r, x, y) in all.OrderBy(a => a.R.Ours))
        {
            float d = r.Ours ? 36 : 24, qx = l + Px(x), qy = y0 + Py(y);
            if (r.Ours) t.Add(new Bx { X = qx - 23, Y = qy - 23, W = 46, H = 46, Fill = Accent(f.Colour), FillA = 0.35f, Round = 23 });
            t.Add(new Bx { X = qx - d / 2, Y = qy - d / 2, W = d, H = d, Badge = r.Team });
            string us = r.Team.Name; double mine = x, theirs = y;
            t.Add(new Bx { X = qx - d / 2, Y = qy - d / 2, W = d, H = d, TipTitle = us, Tip = new() { ("Made", x.ToString("0.00", Inv)), ("xG against", y.ToString("0.00", Inv)) }, Card = () => TeamCard(r, mine, theirs) });
        }
    }
    private static Bx TeamCard(CompRow r, double made, double given)
    {
        float w = Room(290, 460, new[] { Wide(r.Team.Name, 15.5f, true) + 48 });
        var c = CardOf(w);
        float y = Headed(c, r.Team.Name, r.Pos > 0 ? Nth(r.Pos) : "");
        foreach (var (what, v) in new[] { ("Expected goals a match", made), ("Expected goals against", given) })
        {
            T(c, CardPad, y, 190, what, 13.5f, Soft); T(c, w - 2 - CardPad - 60, y, 60, v.ToString("0.00", Inv), 14.5f, White, true, 1); y += 25;
        }
        return Closed(c, y + 5);
    }

    private static void Scores(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Best by data score";
        var t = TileAt(page, "scores", c.X, c.Y, c.W, c.H, title, "go:squad");
        Aside(t, c.W, title, "Out of 100, compared with players in the same position");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        var all = f.More.Best.Where(b => b.P.Is).Take(5).ToList();
        if (all.Count == 0) { Empty(t, c.W, c.H, f.More.BestIn ? "No players with enough minutes yet" : "Reading your squad\u2026", f.Settled); return; }
        float pw = w / Math.Max(4, all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i]; float x = R(i * pw), iw = R((i + 1) * pw) - x;
            var b = t.Add(new Bx { X = x, Y = HeadH, W = iw, H = h, Fill = Tint(f.Colour, i == 0 ? 0.2 : 0.06) });
            if (i > 0) b.Add(new Bx { W = 1, H = h, Fill = Line, FillA = 0.11f });
            const float d = 84; string v = s.Score.ToString(Inv); float vw = Slim(v, 44) + 6, at = (iw - d - 14 - vw) / 2;
            uint ink = Scale.Band(s.Score);
            Ringed(b, at, 18, d, s.P, i == 0 ? Accent(f.Colour) : Olr.EdgeStrong, i == 0 ? 3 : 2);
            Big(b, at + d + 14, 29, vw, v, 44, ink);
            Who(b, 6, 112, iw - 12, s.P, 15.5f);
            ReportPlan.Fit(b, 8, 135, iw - 16, s.Pos, 13.5f, Soft, false, 0);
            float y = 168, step = Math.Min(52, (h - y - 8) / 4);
            foreach (var (what, pct) in s.Top.Take(4))
            {
                string p = Nth(pct); float nw = Wide(p, 13, true) + 4;
                ReportPlan.Fit(b, 16, y, iw - 36 - nw, what, 13, Txt); T(b, iw - 16 - nw, y, nw, p, 13, Scale.Band(pct), true, 1);
                b.Add(new Bx { X = 16, Y = y + 22, W = iw - 32, H = 6, Fill = Olr.Picked, Round = 4 });
                b.Add(new Bx { X = 16, Y = y + 22, W = Math.Max(6, (iw - 32) * pct / 100f), H = 6, Fill = Scale.Band(pct), Round = 4 });
                y += step;
            }
        }
    }

    // ---- Boardroom -----------------------------------------------------------------------------------------------------------------------------------

    private static void Purses(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "purses", c.X, c.Y, c.W, c.H, "Money", "go:finances");
        float w = c.W - 2, h = c.H - 2 - HeadH; var m = f.More;
        var all = new List<(string What, string V, string Under, double Part)>();
        if (f.Transfer != "") all.Add(("Transfer budget", f.Transfer, f.Spent, f.TransferLeft));
        if (f.Wages != "") all.Add(("Wage budget", f.Wages, f.Paid, f.WagesUsed));
        if (m.Balance != "") all.Add(("Bank balance", m.Balance, m.BalanceSaid, double.NaN));
        if (m.Forecast != "") all.Add(("Forecast this season", m.Forecast, m.ForecastSaid, double.NaN));
        if (all.Count == 0) { Empty(t, c.W, c.H, "No figures yet", f.Settled); return; }
        float pw = w / all.Count;
        for (int i = 0; i < all.Count; i++)
        {
            if (i > 0) t.Add(new Bx { X = R(i * pw), Y = HeadH + 14, W = 1, H = h - 28, Fill = Line, FillA = 0.11f });
            Money(t, R(i * pw) + 20, HeadH + (h - 88) / 2, pw - 40, all[i].What, all[i].V, all[i].Under, all[i].Part);
        }
    }

    private static uint Shade(int good) => good > 0 ? Olr.Good : good < 0 ? Olr.Amber : White;
    private static void Lines(Bx page, string key, string title, string go, List<HomeLine> lines, Cell c, bool settled)
    {
        var t = TileAt(page, key, c.X, c.Y, c.W, c.H, title, go);
        float w = c.W - 2, h = c.H - 2 - HeadH;
        if (lines.Count == 0) { Empty(t, c.W, c.H, "No data", settled); return; }
        int n = Math.Min(lines.Count, (int)(h / 34)); float rh = Math.Min(54, h / n);
        for (int i = 0; i < n; i++)
        {
            var l = lines[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = w, H = rh });
            if (i > 0) Hair(r, 0, 0, w, 0.09f);
            float vw = Math.Min(w * 0.6f, Wide(l.Value, 15, true) + 6);
            ReportPlan.Fit(r, 16, rh / 2 - 10.5f, w - vw - 44, l.What, 14.5f, Txt);
            ReportPlan.Fit(r, w - 16 - vw, rh / 2 - 10.5f, vw, l.Value, 15, Shade(l.Good), true, 1);
            if (l.Go != "") r.Add(new Bx { X = 4, Y = 2, W = w - 8, H = rh - 4, Round = 6, Do = l.Go, Lit = true });
        }
    }

    private static void Ends(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Contracts ending";
        var t = TileAt(page, "ends", c.X, c.Y, c.W, c.H, title, "go:contracts");
        float w = c.W - 2, h = c.H - 2 - HeadH; var all = f.More.Ends;
        if (all.Count == 0) { Empty(t, c.W, c.H, f.More.EndsIn ? "No contract ends this season or next" : "Reading the contracts\u2026", f.Settled); return; }
        Aside(t, c.W, title, "By expiry date");
        int n = Math.Min(all.Count, (int)(h / 44)); float rh = Math.Min(54, h / Math.Max(n, 5));
        for (int i = 0; i < n; i++)
        {
            var e = all[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = w, H = rh });
            if (i > 0) Hair(r, 0, 0, w, 0.09f);
            float d = Math.Min(38, rh - 8), vw = Math.Max(Wide(e.When, 14.5f, true), Wide(e.Wage, 13)) + 6;
            r.Add(new Bx { X = 14, Y = (rh - d) / 2, W = d, H = d, Face = e.P });
            Player2(r, 26 + d, rh / 2 - 10.5f, w - d - 58 - vw, e.P, 15);
            T(r, w - 16 - vw, rh / 2 - 20, vw, e.When, 14.5f, e.Soon ? Olr.Amber : White, true, 1); T(r, w - 16 - vw, rh / 2 + 1, vw, e.Wage, 13, Soft, false, 1);
        }
    }

    // What the board and the supporters think, and what follows from it, side by side
    private static void Moods(Bx page, HomeFacts f, Cell c)
    {
        var t = TileAt(page, "mood", c.X, c.Y, c.W, c.H, "Manager status", "go:vision");
        float w = c.W - 2, h = c.H - 2 - HeadH; var all = f.More.Mood.Take(6).ToList();
        if (all.Count == 0) { Empty(t, c.W, c.H, "No data", f.Settled); return; }
        int across = all.Count > 3 ? 3 : all.Count, down = (all.Count + across - 1) / across; float bw = (w - 32 - (across - 1) * 12) / across, bh = Math.Min(104, (h - 28 - (down - 1) * 12) / down), y0 = HeadH + (h - down * bh - (down - 1) * 12) / 2;
        for (int i = 0; i < all.Count; i++)
        {
            var b = t.Add(new Bx { X = 16 + i % across * (bw + 12), Y = y0 + i / across * (bh + 12), W = bw, H = bh, Fill = Olr.Bar, Round = 6 });
            b.Add(new Bx { X = 0, Y = 8, W = 3, H = bh - 16, Fill = Shade(all[i].Good), Round = 1.5f });
            T(b, 18, bh / 2 - 27, bw - 30, all[i].What, 13.5f, Soft);
            ReportPlan.Fit(b, 18, bh / 2 - 3, bw - 30, all[i].Value, 18, Shade(all[i].Good), true);
        }
    }

    // ---- Calendar ------------------------------------------------------------------------------------------------------------------------------------

    // Five weeks from the Monday of this one: the matches large, this week's sessions small
    private static void Month(Bx page, HomeFacts f, Cell c)
    {
        const string title = "Calendar"; const int weeks = 5;
        var t = TileAt(page, "month", c.X, c.Y, c.W, c.H, title, "go:fixtures");
        float w = c.W - 2, h = c.H - 2 - HeadH;
        if (f.Today.Y == 0) { Empty(t, c.W, c.H, "Date not known", f.Settled); return; }
        var today = new DateTime(f.Today.Y, f.Today.M, f.Today.D); var from = today.AddDays(-(((int)today.DayOfWeek + 6) % 7)); var to = from.AddDays(weeks * 7 - 1);
        Aside(t, c.W, title, $"{from.Day} {Months[from.Month]} to {to.Day} {Months[to.Month]}");
        const float head = 28; float cw = w / 7, ch = (h - head) / weeks;
        for (int k = 0; k < 7; k++) T(t, R(k * cw), HeadH + 5, cw, from.AddDays(k).DayOfWeek.ToString(), 13, k == ((int)today.DayOfWeek + 6) % 7 ? White : Mute, k == ((int)today.DayOfWeek + 6) % 7, 0);
        for (int i = 0; i < weeks * 7; i++)
        {
            var on = from.AddDays(i); float x = R(i % 7 * cw), iw = R((i % 7 + 1) * cw) - x, y = HeadH + head + i / 7 * ch;
            string day = $"{on.Day}/{on.Month}/{on.Year}"; var g = f.Games.FirstOrDefault(q => ClubRead.DayNumber(q.Day) == ClubRead.DayNumber(day)); var d = f.Week.FirstOrDefault(q => q.Date == day);
            bool now = on == today, past = on < today;
            var b = t.Add(new Bx { X = x, Y = y, W = iw, H = ch });
            if (now) b.Add(new Bx { X = 1, Y = 1, W = iw - 1, H = ch - 1, Fill = Now }); else if (g != null && !past) b.Add(new Bx { X = 1, Y = 1, W = iw - 1, H = ch - 1, Fill = Olr.Bar });
            Hair(b, 0, 0, iw, 0.11f); if (i % 7 > 0) b.Add(new Bx { W = 1, H = ch, Fill = Line, FillA = 0.11f });
            T(b, 10, 7, iw - 20, now ? "Today" : on.Day == 1 || i == 0 ? $"{on.Day} {Months[on.Month].Substring(0, 3)}" : on.Day.ToString(Inv), 13.5f, now ? White : past ? Mute : Soft, now);
            if (g != null)
            {
                if (g.Over && g.Result != 2) b.Add(new Bx { X = 1, Y = ch - 4, W = iw - 1, H = 4, Fill = Results[Math.Clamp(g.Result, -1, 1) + 1] });
                string at = g.Neutral ? "Neutral" : g.Home ? "Home" : "Away"; T(b, iw - 70, 7, 60, at, 12.5f, Soft, false, 1);
                float bd = Math.Min(54, ch - 92), by = 30;
                b.Add(new Bx { X = (iw - bd) / 2, Y = by, W = bd, H = bd, Badge = g.Opp });
                var (n, z) = CompSitePlan.NameFor(g.Opp, iw - 12, 14.5f, true);
                T(b, 6, by + bd + 13 - z * 0.7f, iw - 12, n, z, White, true, 0);
                T(b, 6, by + bd + 26, iw - 12, g.Over ? g.Score : g.Time, 14, g.Over ? White : Olr.Second, true, 0);
                b.Add(new Bx { W = iw, H = ch, TipTitle = g.Opp.Name, Tip = Told(f, g), Card = () => MatchCard(f, g), Do = "go:fixtures", Lit = true });
            }
            else if (d != null)
            {
                float sy = 34, sh = Math.Min(30, (ch - sy - 6) / Math.Max(3, d.Sessions.Count));
                foreach (var s in d.Sessions.Take(4))
                {
                    b.Add(new Bx { X = 10, Y = sy + (sh - 14) / 2, W = 3, H = 14, Fill = Kinds[Math.Clamp(s.Kind, 0, 8)], Round = 1.5f });
                    float z = 13; while (z > 7 && Wide(s.Name, z) > iw - 25) z -= 0.25f;
                    T(b, 19, sy + sh / 2 - z * 0.7f, iw - 25, s.Name, z, past ? Mute : Txt); sy += sh;
                }
                b.Add(new Bx { W = iw, H = ch, TipTitle = d.Date, Tip = d.Sessions.Select(s => (s.Time, s.Name)).ToList(), Card = () => DayCard(f, d), Do = "go:training", Lit = true });
            }
        }
    }
}
