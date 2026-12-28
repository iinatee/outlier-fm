using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Performance Feedback, Tactics (Nathan 23 Dec 12:46, on 0.13: "tactics isn't great"; its rows were far higher than what stood in them, with
// one figure each). The shapes on the left, with what they brought; beside them a box an area: what the board say of it, and the team's own
// figures for it on the league's scale, the ones Team Instructions shows ("How It Is Working"). The boxes are as high as they need to be.
internal static partial class FeedbackPlan
{
    private const float FormW = 520, FigH = 52;

    private static void Tactics(Bx page, FeedbackFacts f, float y, float iw, float end)
    {
        float h = end - y; bool posts = f.Posts.Count > 0;
        float fh = posts ? Math.Min(400, h * 0.55f) : h;
        Formation(page, f, X0, y, FormW, fh);
        if (posts) Posts(page, f, X0, y + fh + Gap, FormW, h - fh - Gap);

        float x = X0 + FormW + Gap, w = (iw - FormW - 2 * Gap) / 2;
        // two rows of two; a row is as high as the fuller of its two needs, and what is over is shared
        float Need(int k) => HeadH + 2 + 28 + Math.Max(FigH * Figs(f, k).Count, f.Tactics[k].Said.All.Sum(q => RowOf(q.Text, SaidW(f, w) - 28, 44)));
        float a = Math.Max(Need(1), Need(2)), b = Math.Max(Need(3), Need(4)), room = h - Gap, spare = room - a - b;
        if (spare >= 0) { float more = spare * a / (a + b); a += more; b += spare - more; } else { float least = room * 0.35f; a = Math.Clamp(room * a / (a + b), least, room - least); b = room - a; }
        for (int i = 0; i < 4; i++) Area(page, f, i + 1, x + i % 2 * (w + Gap), y + (i < 2 ? 0 : a + Gap), w, i < 2 ? a : b);
    }

    private static List<TeamFigure> Figs(FeedbackFacts f, int area) => f.Figures.Where(g => g.Area == area).OrderBy(g => g.Order).ToList();
    // the words have the whole box where there are no figures at all
    private static float SaidW(FeedbackFacts f, float w) => f.Figures.Any(g => g.Area > 0) ? (w - 2 - 2 * Pad - 48) * 0.52f : w - 2 - 2 * Pad;

    private static void Area(Bx page, FeedbackFacts f, int k, float x, float y, float w, float h)
    {
        var a = f.Tactics[k]; var t = TileAt(page, "area" + k, x, y, w, h, a.Name);
        float i = w - 2, sw = SaidW(f, w), top = HeadH + 14, room = h - 2 - top - 14;
        var figs = Figs(f, k);
        if (a.Said.All.Count == 0) T(t, Pad, top + 8, sw, a.Said.In ? "No board feedback." : Silent, Body, Mute);
        else List(t, Pad, top, sw, room, a.Said.All, 44);
        if (figs.Count == 0) return;
        if (k == 2 && f.Figures.Any(g => !float.IsNaN(g.Mid)))
        {
            const string median = "Median"; float kw = Wide(median, 12.5f) + 4;
            T(t, i - Pad - kw, 10, kw, median, 12.5f, Soft, false, 1); Dots(t, i - Pad - kw - 9, 13);
        }
        float fx = Pad + sw + 48, fw = i - Pad - fx, each = Math.Min(74, room / figs.Count);
        t.Add(new Bx { X = fx - 24, Y = top, W = 1, H = room, Fill = Sheet.Line, FillA = 0.09f });
        for (int q = 0; q < figs.Count && FigH * (q + 1) <= room + 6; q++) Figure(t, fx, top + q * each, fw, figs[q], f.League);
    }

    // Its name and value, and the bar with the league's median on it; its place where the league table gives one
    private static void Figure(Bx p, float x, float y, float w, TeamFigure g, string league)
    {
        uint ink = g.Place > 0 && float.IsNaN(g.At) ? PlaceInk(g) : float.IsNaN(g.At) ? Txt : Scale.Band(g.At);
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = FigH - 4, TipTitle = g.What, Tip = new() { ("Yours", g.Value) } });
        if (g.MedianText != "") b.Tip.Add(("Median", g.MedianText));
        if (g.MeanText != "") b.Tip.Add(("Mean", g.MeanText));
        if (g.Place > 0) b.Tip.Add(("Place in the " + (league == "" ? "league" : league), OppLeague.Ordinal(g.Place)));
        float vw = Wide(g.Value, 16, true) + 6, pw = g.Place > 0 ? 40 : 0;
        T(b, 0, 3, w - vw - pw - 8, g.What, 13, Txt);
        if (pw > 0) T(b, w - vw - pw, 3, pw - 6, OppLeague.Ordinal(g.Place), 12.5f, Soft, false, 1);
        T(b, w - vw, 1, vw, g.Value, 16, ink, true, 1);
        if (float.IsNaN(g.At)) { Hair(b, 0, 34, w); return; }
        float at = g.At;
        b.Add(new Bx { Y = 31, W = w, H = 7, Fill = Olr.Deep, Round = 4 });
        b.Add(new Bx { Y = 31, W = Math.Max(7, w * at), H = 7, Fill = ink, Round = 4 });
        if (!float.IsNaN(g.Mid)) Dots(b, Math.Clamp(w * g.Mid - 1, 0, w - 2), 28);
    }

    // the median, dotted as on every graph
    private static void Dots(Bx into, float x, float y) { for (int k = 0; k < 4; k++) into.Add(new Bx { X = x, Y = y + k * 3.6f, W = 2, H = 2, Fill = Txt, Round = 1 }); }

    // The lines of a shape from its name, the back one first ("5-2-2-1 DM AM"); null where it is not ten men
    internal static int[] LinesOf(string shape)
    {
        var n = (shape ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()?.Split('-');
        if (n == null || n.Length is < 2 or > 6) return null;
        var o = new int[n.Length];
        for (int i = 0; i < n.Length; i++) if (!int.TryParse(n[i], out o[i]) || o[i] is < 1 or > 6) return null;
        return o.Sum() == 10 ? o : null;
    }

    private static void Formation(Bx page, FeedbackFacts f, float x, float y, float w, float h)
    {
        var t = TileAt(page, "formation", x, y, w, h, "Formation");
        float i = w - 2, pw = (i - 2 * Pad - 20) / 2, bottom = h - 2 - 10;
        var said = f.Tactics[0].Said;
        var pts = f.Figures.FirstOrDefault(g => g.Area == 0);
        if (pts != null)
        {
            string s = pts.Place > 0 ? $"{pts.Value} points a game, {OppLeague.Ordinal(pts.Place)}" : $"{pts.Value} points a game";
            T(t, i - Pad - 300, 10, 300, s, 12.5f, Soft, false, 1);
        }
        // from the bottom: what the board say, then the shapes and their figures, and the pitches have the rest
        float sayH = said.All.Count == 0 ? 30 : Math.Min(130, said.All.Sum(q => RowOf(q.Text, i - 2 * Pad - 40)));
        float sy = bottom - sayH;
        Hair(t, 0, sy - 6, i, 0.12f);
        if (said.All.Count == 0) T(t, Pad, sy + 4, i - 2 * Pad, said.In ? "No board feedback on the formation." : Silent, Body, Mute);
        else List(t, Pad, sy, i - 2 * Pad, sayH, said.All);
        // one pitch over the other where the box has the page's height, else side by side
        float top = HeadH + 12, room = sy - 6 - 12 - top;
        bool tall = room > 460; float bw = tall ? i - 2 * Pad : pw, bh = tall ? (room - 16) / 2 : room;
        for (int k = 0; k < 2; k++)
        {
            var l = OppPlan.Order(f.Shapes[1 - k]).ToList(); float px = Pad + (tall ? 0 : k * (pw + 20)), y0 = top + (tall ? k * (bh + 16) : 0);
            T(t, px, y0, 200, k == 0 ? "In possession" : "Out of possession", 13, White, true);
            int n = tall ? Math.Clamp(l.Count, 1, 2) : 1; float ph = bh - 24 - 8 - (tall ? 23 * n : 44);
            Field(t, px, y0 + 24, bw, ph, l.Count > 0 ? LinesOf(l[0].Name) : null);
            float ry = y0 + 24 + ph + 8;
            if (l.Count == 0) { T(t, px, ry, bw, f.ShapesKnown ? "No matches yet" : Silent, Body, Mute); continue; }
            for (int q = 0; q < Math.Min(l.Count, n); q++, ry += 23)
            {
                uint ink = q == 0 ? Txt : Soft; string min = $"{l[q].Share * 100:0}% of minutes", made = l[q].Rated ? $"{OppPlan.Rate(l[q].Per90)} {(k == 0 ? "chances a game" : "against a game")}" : "";
                T(t, px, ry, tall ? 170 : pw, l[q].Name, 13, ink, true);
                if (tall) { T(t, px + 172, ry, 110, min, 12.5f, Soft); T(t, px + bw - 200, ry, 200, made, 12.5f, ink, false, 1); }
                else T(t, px, ry + 21, pw, made == "" ? min : $"{l[q].Share * 100:0}%, {made}", 12, Soft);
            }
        }
    }

    private static void Field(Bx p, float x, float y, float w, float h, int[] lines)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Pitch, Edge = White, EdgeA = 0.22f, Round = 4, Sig = lines == null ? "" : string.Join("-", lines) });
        float iw = w - 2, ih = h - 2, r = Math.Clamp(ih / 26, 4, 8.5f);
        // seen from the side, the goal kept at the left
        b.Draw = d =>
        {
            Sheet.Pitch(d, iw, ih);
            void Man(float mx, float my) { d.Disc(mx, my, r + 1.5f, 0x10251F, 1); d.Disc(mx, my, r, Olr.Second, 1); }
            if (lines == null) return;
            Man(iw * 0.06f, ih / 2);
            for (int k = 0; k < lines.Length; k++)
            {
                float mx = iw * (0.21f + 0.63f * k / (lines.Length - 1)); int n = lines[k];
                float span = n switch { 1 => 0, 2 => 0.34f, 3 => 0.56f, 4 => 0.74f, _ => 0.84f } * ih;
                for (int m = 0; m < n; m++)
                {
                    float u = n == 1 ? 0 : 2f * m / (n - 1) - 1;
                    // the outer men of a line of four or five stand a little higher
                    Man(mx + (n >= 4 && Math.Abs(u) > 0.9f ? iw * 0.03f : 0), ih / 2 + u * span / 2);
                }
            }
        };
    }

    private static void Posts(Bx page, FeedbackFacts f, float x, float y, float w, float h)
    {
        var s = TileAt(page, "posts", x, y, w, h, "Supporters: comments");
        float pi = w - 2, tx = Pad + 50, tw = pi - tx - 82, ph = h - 2 - HeadH, at = 0;
        var ns = f.Posts.Select(p => Math.Max(68, Lines(p.Text, Body, tw) * Line(Body) + 24 + 20)).ToList();
        bool more = ns.Sum() > ph + 0.5f;
        var pl = s.Add(new Bx { Y = HeadH, W = pi, H = ph, Scrolls = more });
        for (int k = 0; k < f.Posts.Count; k++)
        {
            var p = f.Posts[k]; float rh = ns[k], need = rh - 20, py = at + 10;
            if (k > 0) Hair(pl, 0, at, pi - (more ? 12 : 0));
            var c = pl.Add(new Bx { X = Pad, Y = at + rh / 2 - 19, W = 38, H = 38, Fill = Olr.Lifted, Round = 19 });
            c.Add(new Bx { W = 38, H = 38, Text = p.Initials != "" ? p.Initials : FeedbackRule.Initials(p.Name), Size = 13, Ink = Olr.Second, Bold = true, Align = 0 });
            T(pl, tx, py, tw, p.Name == "" ? "A supporter" : p.Name, Body, Txt, true);
            Para(pl, tx, py + 22, tw, need - 22, p.Text, Body, Said);
            if (p.Likes != "") { Thumb(pl, pi - Pad - 58, at + rh / 2 - 8, true, 15); T(pl, pi - Pad - 40, at + rh / 2 - 10, 40, p.Likes, 12.5f, Soft, false, 1); }
            at += rh;
        }
    }
    private static uint PlaceInk(TeamFigure g) => g.Of < 2 ? Soft : Scale.Band((int)Math.Round((1 - (g.Place - 1.0) / (g.Of - 1)) * 99));
}
