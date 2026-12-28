using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.RecruitRule;
using static Outlier.Sheet;

namespace Outlier;

// Recruitment > Transfers, called Deals until 24 Dec 2026 (owner 23 Dec 2026 04:51: "one place where I can easily access, manage and negotiate all incoming and outgoing
// transfer offers"): every offer in and out with whose turn it is and FM's buttons to answer it; all there is to know about the chosen
// one; and under them who else could buy or sell. Boxes only.
internal static class DealsPlan
{
    private const float RightW = 660, HeadLine = 44, Labels = 24, GroupH = 30, RowH = 56, NextH = 46, Between = 5, LowRow = 34, LowTop = 74;

    private static float High(Batch b) => b.Offers.Count == 1 ? RowH : b.Offers.Count * NextH + 2;

    // What is listed, and the chosen player of it. A player who needs an answer comes with all of the player's offers
    internal static (Batch Who, List<Batch> In, List<Batch> Out, List<Batch> All) Chosen(Recruiting f, RecruitView v)
    {
        var all = ByPlayer(f.Deals);
        if (v.Show == "need" && !all.Exists(b => b.Asked) || v.Show == "in" && !all.Exists(b => b.In) || v.Show == "out" && all.TrueForAll(b => b.In)) v.Show = "";
        var on = all.Where(b => v.Show switch { "need" => b.Asked, "in" => b.In, "out" => !b.In, _ => true }).ToList();
        var into = on.Where(b => b.In).ToList(); var outs = on.Where(b => !b.In).ToList();
        var who = on.Find(b => b.Key == v.Offer) ?? on.Find(b => b.Answer) ?? on.FirstOrDefault();
        v.Offer = who?.Key ?? "";
        return (who, into, outs, all);
    }

    internal static Bx Build(Recruiting f, RecruitView v, float w, float h)
    {
        var page = new Bx { W = w, H = h };
        Money(page, f, w, "FM\u2019s Transfer Activity", true);
        var (who, into, outs, all) = Chosen(f, v);
        page.Pick = "offer:" + who?.Key;
        float y = Top + StripH + Space, body = h - y - Top, lw = w - Left * 2 - RightW - Space;
        // the list as high as all the offers, whichever are chosen, so that nothing moves with the choice; the two below keep three rows
        float high = who == null ? 128 : HeadLine + Labels + Need(all) + 8;
        high = Math.Min(high, body - Space - (LowTop + LowRow * 3 + 10));
        List(page, f, v, into, outs, Left, y, lw, high);
        float ly = y + high + Space, lh = body - high - Space, half = (float)Math.Floor((lw - Space) / 2);
        Followed(page, f, Left, ly, half, lh);
        Looking(page, f, Left + half + Space, ly, lw - half - Space, lh);
        float rx = Left + lw + Space;
        if (who == null) Start(page, f, rx, y, RightW, body);
        else if (who.Offers.Count == 1) One(page, f, who.Offers[0], rx, y, RightW, body);
        else Several(page, f, who, rx, y, RightW, body);
        return page;
    }

    // ---- every offer ---------------------------------------------------------------------------------------------------------------------------

    private static float Need(List<Batch> l) => (l.Exists(b => b.In) ? GroupH : 0) + (l.Exists(b => !b.In) ? GroupH : 0) + l.Sum(b => High(b) + Between);

    private static void List(Bx page, Recruiting f, RecruitView v, List<Batch> into, List<Batch> outs, float x, float y, float w, float h)
    {
        int need = f.Deals.Count(Waits), ins = f.Deals.Count(d => d.In), all = f.Deals.Count;
        var t = Panel(page, "offers", x, y, w, h, "Transfer Offers");
        const float px = 12; float iw = w - 2 - px * 2, bx = w - 2 - Pad - 130;
        Button(t, bx, 4, 130, "Find a Player", "go:Targets", false, null, 28);
        Button(t, bx - 138, 4, 130, "Transfer History", "go:History", false, null, 28);
        if (all == 0)
        {
            T(t, Pad, 60, iw, f.DealsIn ? "No active transfer offers." : Wait(f, "Reading your offers\u2026"), 14, f.DealsIn ? Txt : Mute);
            if (f.DealsIn) T(t, Pad, 84, iw, "Make one from Targets, or offer one of your own to other clubs from the list below.", 13.5f, Soft);
            return;
        }
        float cx = Pad + Wide("TRANSFER OFFERS", 16, true) * 0.86f + 22;
        foreach (var (key, name, n) in new[] { ("", "All", all), ("need", "Needs You", need), ("in", "Players In", ins), ("out", "Players Out", all - ins) })
            cx = Choice(t, cx, 4, $"{name}  {n}", v.Show == key, "show:" + key, n > 0);

        var c = Columns(iw - 2 - 16, 14, 222, 116, -1.15f, 134, -1, Bw * 4 + 18);
        string[] heads = { "Player", "Value", "Club", "Fee", "Status", "" };
        for (int i = 0; i < c.Length; i++) Label(t, px + 9 + c[i].X, HeadLine + 1, c[i].W, heads[i], (sbyte)(i is 3 ? 1 : -1));
        float top = HeadLine + Labels, room = h - 2 - top - 4, at = top, ax = px, full = Need(into) + Need(outs);
        t.Add(new Bx { X = px, Y = top - 1, W = iw, H = 1, Fill = Olr.Edge });
        var to = t;
        if (full > room + 0.5f) { to = t.Add(new Bx { X = px, Y = top, W = iw + 8, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var (l, title) in new[] { (into, "Players in"), (outs, "Players out") })
        {
            if (l.Count == 0) continue;
            Head3(to, ax + 9, at + 6, 300, title);
            at += GroupH;
            foreach (var b in l) { Block(to, f, b, c, ax, at, iw); at += High(b) + Between; }
        }
    }

    // A player in a box of their own, and every offer for the player in it, each with its own answers
    private static void Block(Bx to, Recruiting f, Batch b, (float X, float W)[] c, float x, float y, float iw)
    {
        var p = b.P; int n = b.Offers.Count; float h = High(b); bool gone = b.Offers.TrueForAll(d => Where(d).Over);
        var r = to.Add(new Bx { X = x, Y = y, W = iw, H = h, Edge = Olr.Rule, Round = 6, Do = "offer:" + b.Key, Pick = "offer:" + b.Key, Lit = true });
        const float a = 17, s = 40; float px = 8 + c[0].X, pw = c[0].W;
        r.Add(new Bx { X = px, Y = 8, W = 40, H = 40, Face = p.P });
        Who(r, px + 48, a - 1, pw - 48, p.P, 0, 14, true, gone ? Soft : White, Facts(p, f.Purse.Sign));
        var spot = Posn.Of(p.Mask); float sx = px + 48;
        if (spot != null) { Pos(r, sx, s - 1, spot); sx += 64; }
        if (!double.IsNaN(p.Age)) T(r, sx, s - 10.5f, px + pw - sx, $"{N(p.Age)} years old", 13, Soft);
        T(r, 8 + c[1].X, a - 10.5f, c[1].W, Or(p.ValueText), 13, gone ? Soft : Txt);
        if (n > 1) T(r, 8 + c[1].X, s - 10.5f, c[1].W, $"{n} offers", 13, Accented, true);
        else if (p.Suitors > 0) T(r, 8 + c[1].X, s - 10.5f, c[1].W, p.Suitors == 1 ? "1 club interested" : $"{p.Suitors} interested", 13, Soft);
        float at = 0;
        foreach (var d in b.Offers)
        {
            if (at > 0) r.Add(new Bx { X = 8 + c[2].X - 6, Y = at, W = iw - 2 - 8 - c[2].X, H = 1, Fill = Olr.Rule });
            float rh = n == 1 ? RowH - 2 : NextH;
            Offer(r, f, d, c, at + rh / 2 - 11.5f, at + rh / 2 + 11.5f, at + (rh - 32) / 2);
            at += NextH;
        }
    }

    // One offer: a and b are the middles of its two lines, by the top of its buttons
    private const float Bw = 84;
    private static void Offer(Bx r, Recruiting f, Dealing d, (float X, float W)[] c, float a, float b, float by)
    {
        var k = Where(d, f.Purse.Window); bool gone = k.Over;
        ClubAt(r, 8 + c[2].X, a, c[2].W, d.Club, gone ? Soft : Olr.Second);
        string kind = Kind(d); var (word, tone) = Fee(d); float kw = Wide(kind, 13) + 2;
        T(r, 8 + c[2].X, b - 9.5f, Math.Min(kw, c[2].W), kind, 13, Soft);
        if (!gone && tone != DealRule.Tone.None && kw + 10 + Wide(word, 13) < c[2].W) T(r, 8 + c[2].X + kw + 10, b - 9.5f, c[2].W - kw - 10, word, 13, Ink(tone));
        // the sum with everything in it only where there is room for both; the offer itself has it too
        T(r, 8 + c[3].X, a - 10, c[3].W, Or(Wide(d.Fee, 14, true) * 0.94f > c[3].W ? Parted(d.Fee).Now : d.Fee), 14, gone ? Soft : White, true, 1);
        T(r, 8 + c[3].X, b - 9.5f, c[3].W, d.FeeMore, 13, Soft, false, 1);
        // how far, and whose turn it is: more room where there is less to answer
        float lx = 8 + c[4].X, bx = 8 + c[5].X, sw = (gone ? bx + (Bw + 6) * 3 : Asked(d) ? bx : bx + Bw + 6) - 14 - lx; bool ask = Waits(d);
        for (int i = 0; i < 4; i++) r.Add(new Bx { X = lx + i * 29, Y = a - 2.5f, W = 26, H = 5, Fill = gone ? Olr.Edge : i < k.Step ? Accented : i == k.Step ? ask ? Amber : White : Olr.Edge, Round = 2 });
        string stage = gone ? "Over" : Stages[k.Step];
        if (Wide(stage, 13) <= sw - 126) T(r, lx + 126, a - 9.5f, sw - 126, stage, 13, Soft);
        string says = Wide(k.Says, 13.5f, ask) <= sw ? k.Says : k.Brief;
        T(r, lx, b - 10, sw, says, 13.5f, gone ? Soft : ask ? Amber : Txt, ask);
        // each answer in the same place on every row
        if (gone) { if (d.In) Fm(r, bx + (Bw + 6) * 3, by, Bw, Do.Offer, d.P.Tag, "Try Again", false, 32); else if (d.Left) Given(r, bx + (Bw + 6) * 3, by, Bw, Word(d.Reply, d.In), 32); return; }
        foreach (var (cell, text, main, at) in Answers(d)) One(r, bx + (Bw + 6) * at, by, Bw, cell, d, text, main, 32);
    }

    // What can be done with an offer, and the place of it in a row of four. Which of them can be pressed is FM's to say
    private static List<(string Cell, string Text, bool Main, int At)> Answers(Dealing d)
    {
        var l = new List<(string, string, bool, int)>();
        bool asked = Asked(d);
        if (asked) l.Add((Cell.Accept, "Accept", true, 0));
        l.Add((Cell.Open, "Negotiate", false, asked ? 1 : 2));
        if (asked) l.Add((Cell.Stall, "Stall", false, 2));
        l.Add((Cell.End, asked ? "Reject" : d.In ? "Withdraw" : "Call Off", false, 3));
        return l;
    }
    // One of them: FM's button, or what was answered with it
    private static void One(Bx p, float x, float y, float w, string cell, Dealing d, string text, bool main, float h = 34)
    {
        if (d.Reply != Reply.None && ReplyBy(cell, d) == d.Reply) Given(p, x, y, w, Word(d.Reply, d.In), h); else Fm(p, x, y, w, cell, d, text, main, h);
    }
    private static string Kind(Dealing d) => d.Loan ? d.Length != "" ? $"Loan, {d.Length}" : "Loan" : "Transfer";

    // ---- the chosen one ------------------------------------------------------------------------------------------------------------------------

    private static void One(Bx page, Recruiting f, Dealing d, float x, float y, float w, float h)
    {
        var t = Panel(page, "offer", x, y, w, h, null);
        var k = Where(d, f.Purse.Window); var p = d.P; string sign = f.Purse.Sign;
        const float px = Pad; float iw = w - 2 - px * 2, foot = h - 2 - 12 - 34;

        // who, and from where to where
        const float move = 280;
        Person(t, p, sign, px, iw - move - 12);
        float side = px + iw - move, half = (move - 34) / 2;
        void Side(Named c, float sx)
        {
            t.Add(new Bx { X = sx + half / 2 - 19, Y = 13, W = 38, H = 38, Badge = c });
            bool two = Wide(c.Name, 13) > half;
            t.Add(new Bx { X = sx, Y = two ? 53 : 55, W = half, H = two ? 34 : 19, Text = c.Name, Size = two ? 12.5f : 13, Wrap = two, Align = 0, Link = c.Raw == "" ? null : c });
        }
        Side(d.In ? d.Club : f.Us, side); Side(d.In ? f.Us : d.Club, side + half + 34);
        t.Add(new Bx { X = side + half, Y = 22, W = 34, H = 20, Sig = "to", Draw = q => { q.Line(5, 10, 27, 10, Accented, 1, 2); q.Path(new[] { 21f, 4, 28, 10, 21, 16 }, Accented, 1, 2); } });

        // the fee, on the player's value
        float at = 88;
        var b = t.Add(new Bx { X = px, Y = at, W = iw, H = 86, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 });
        T(b, 16, 9, 200, d.Loan ? "Loan" : d.In ? "You offer" : "They offer", 13, Soft);
        T(b, 16, 27, 206, Or(Parted(d.Fee).Now), 24, White, true);
        T(b, 16, 60, 206, d.Loan && d.Length != "" ? d.Length : More(d), 13, Soft);
        Value(b, d, sign, 236, iw - 2 - 236 - 18);
        at += 86 + 14;

        // what is happening
        Head3(t, px, at, iw, "Status"); at += 26;
        float seg = (iw - 18) / 4;
        for (int i = 0; i < 4; i++)
        {
            bool now = i == k.Step, done = i < k.Step;
            uint ink = k.Over ? Olr.Edge : done ? Accented : now ? Waits(d) ? Amber : White : Olr.Edge;
            t.Add(new Bx { X = px + i * (seg + 6), Y = at, W = seg, H = 6, Fill = ink, Round = 4 });
            T(t, px + i * (seg + 6), at + 10, seg, Stages[i], 13, now && !k.Over ? White : done && !k.Over ? Txt : Mute, now && !k.Over);
        }
        at += 38;
        T(t, px, at, iw, k.Says, 15, k.Over ? Soft : Waits(d) ? Amber : White, true); at += 23;
        T(t, px, at, iw, k.Next != "" ? k.Next : k.Over && d.In ? "You can make another offer" : "", 13.5f, Soft); at += 32;

        // who else is after the player
        var watch = p.Clubs.Where(c => c.Is && c.Name != d.Club.Name).ToList();
        float oh = watch.Count == 0 && p.Suitors < 0 ? 0 : 26 + 34 + 12, end = foot - 14 - oh;

        // what is in it, and what it does
        float lw = (float)Math.Floor((iw - 24) * 0.46f), rx = px + lw + 24, rw = iw - lw - 24;
        t.Add(new Bx { X = px + lw + 12, Y = at, W = 1, H = end - at, Fill = Edge });
        var man = Man(f, p, Wage(d));
        float low = 14 + 24 + man.Count * LineH, high = Math.Min(24 + Said(d).Sum(q => Clause(q.What, q.Much, lw).H), end - at - low);
        Terms(t, d, px, at, lw, high);
        float ty = at + high + 14;
        Head3(t, px, ty, lw, "The player"); ty += 24;
        foreach (var (label, fact) in man) { Line(t, px, ty, lw, 90, label, "", fact); ty += LineH; }
        Does_(t, f, d, rx, at, rw, end);

        if (oh > 0)
        {
            float oy = foot - 14 - oh + 6;
            Head3(t, px, oy, iw, d.In ? "Other interested clubs" : "Other clubs"); oy += 24;
            if (watch.Count > 0) Crests(t, watch, px, oy + 16.5f, iw, "Interested: ");
            else T(t, px, oy + 7, iw, p.Suitors > 0 ? p.Suitors == 1 ? "1 other club interested" : $"{p.Suitors} other clubs interested" : "No other known interest", 13.5f, Soft);
        }

        // what can be done
        var acts = k.Over ? new() : Answers(d);
        bool again = k.Over && d.In && p.Tag != null; int n = acts.Count + (again ? 1 : 0) + (p.Tag != null ? 1 : 0);
        if (n == 0) return;
        float bw = (float)Math.Floor((iw - 8 * (n - 1)) / n), bx = px;
        foreach (var (cell, text, main, _) in acts) { One(t, bx, foot, bw, cell, d, text, main || !Asked(d) && cell == Cell.Open); bx += bw + 8; }
        if (again) { Fm(t, bx, foot, bw, Do.Offer, p.Tag, "Make Offer", true); bx += bw + 8; }
        if (p.Tag != null) Fm(t, bx, foot, px + iw - bx, 0, p.Tag, "Actions");
    }

    // ---- several for one player, side by side ------------------------------------------------------------------------------------------------

    private static void Several(Bx page, Recruiting f, Batch b, float x, float y, float w, float h)
    {
        var t = Panel(page, "offer", x, y, w, h, null);
        var p = b.P; var purse = f.Purse; const float px = Pad, most = 4; float iw = w - 2 - px * 2;
        var l = b.Offers.Take((int)most).ToList(); int n = l.Count, more = b.Offers.Count - n;
        Person(t, p, purse.Sign, px, iw - 170);
        T(t, px + iw - 160, 13, 160, $"{b.Offers.Count} offers", 18, White, true, 1);
        T(t, px + iw - 160, 45, 160, more > 0 ? $"{more} more in the list" : Or(p.ValueText, ""), 13.5f, Soft, false, 1);

        // a column an offer, a line a thing
        float lab = n < 4 ? 164 : 138, gap = 8, cw = (float)Math.Floor((iw - lab - gap * (n - 1)) / n), top = 88, foot = h - 2 - 12;
        float Cx(int i) => px + lab + i * (cw + gap);
        bool two = cw >= Bw * 2 + 6 + 16; float bh = two ? 70 : 4 * 38 - 6;
        var others = p.Clubs.Where(c => c.Is && !b.Offers.Any(o => o.Club.Name == c.Name)).ToList();
        var labels = l.SelectMany(d => d.Terms.Select(q => q.What)).Where(s => s != "Fee").Distinct().ToList();
        string Now(Dealing d) { var k = Where(d, purse.Window); return Waits(d) && !k.Over ? d.In ? "New terms" : "Made an offer" : k.Brief; }
        float widest = l.Max(d => Wide(d.Club.Name, 13.5f, true)), nameH = widest > (cw - 18) * 1.7f ? 56 : widest > cw - 18 ? 38 : 20, saysH = l.Exists(d => Wide(Now(d), 13, Waits(d)) > cw - 18) ? 36 : 20;
        float headH = 42 + nameH + 12 + saysH + 6;
        string Much(Dealing d, string s) => d.Terms.Find(q => q.What == s) is { Much: { Length: > 0 } m } ? m : "-";
        int Tall(string s) => Math.Max(Rows(s, lab - 8), l.Max(d => Rows(Much(d, s), cw - 12)));
        float High(string s) => Tall(s) is > 1 and var k ? 2 + 18 * k : LineH;
        // every fee and clause comes before what stands under the columns
        float colH = Math.Min(headH + 4 * LineH + labels.Sum(High) + 12 + bh + 9, foot - top - (others.Count > 0 ? 40 : 0));
        for (int i = 0; i < n; i++)
        {
            var d = l[i]; var k = Where(d, purse.Window);
            var c = t.Add(new Bx { X = Cx(i), Y = top, W = cw, H = colH, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 });
            c.Add(new Bx { X = cw / 2 - 1 - 14, Y = 9, W = 28, H = 28, Badge = d.Club });
            c.Add(new Bx { X = 8, Y = 42, W = cw - 18, H = nameH, Text = d.Club.Name, Size = 13.5f, Ink = k.Over ? Soft : White, Bold = true, Wrap = nameH > 20, Align = 0, Link = d.Club.Raw == "" ? null : d.Club });
            float seg = (cw - 22 - 9) / 4, sy = 42 + nameH + 4;
            for (int j = 0; j < 4; j++) c.Add(new Bx { X = 10 + j * (seg + 3), Y = sy, W = seg, H = 4, Fill = k.Over ? Olr.Edge : j < k.Step ? Accented : j == k.Step ? Waits(d) ? Amber : White : Olr.Edge, Round = 2 });
            c.Add(new Bx { X = 8, Y = sy + 8, W = cw - 18, H = saysH, Text = Now(d), Size = 13, Ink = k.Over ? Soft : Waits(d) ? Amber : Txt, Bold = Waits(d) && !k.Over, Wrap = saysH > 20, Align = 0 });
        }
        float at = top + headH;
        void Line_(string what, Func<Dealing, (string Text, uint Ink, bool Bold)> of, float size = 13.5f)
        {
            float lh = High(what); int rows = Rows(what, lab - 8);
            if (rows > 1) t.Add(new Bx { X = px, Y = at + (lh - 18 * rows) / 2, W = lab - 8, H = 18 * rows, Text = what, Size = 13, Ink = Soft, Wrap = true }); else T(t, px, at + (lh - 1 - 18) / 2, lab - 8, what, 13, Soft);
            for (int i = 0; i < n; i++)
            {
                var (s, ink, bold) = of(l[i]); int k = lh > LineH ? Rows(s, cw - 12, bold) : 1;
                if (k > 1) t.Add(new Bx { X = Cx(i) + 6, Y = at + (lh - 18 * k) / 2, W = cw - 12, H = 18 * k, Text = s, Size = 13, Ink = ink, Bold = bold, Wrap = true, Align = 0 });
                else T(t, Cx(i) + 6, at + (lh - size * 1.4f) / 2, cw - 12, s, size, ink, bold, 0);
            }
            t.Add(new Bx { X = px, Y = at + lh - 1, W = iw, H = 1, Fill = Olr.Rule });
            at += lh;
        }
        string M(double v) => double.IsNaN(v) ? "-" : RecruitRule.Money(v, purse.Sign);
        Line_("Fee", d => (Or(d.Fee), Where(d).Over ? Soft : White, true), 15);
        Line_("Against value", d => { var (word, tone) = Fee(d); return (d.Loan ? "Loan" : word == "" ? "-" : tone == DealRule.Tone.None ? "In line" : word.Split(' ')[0], tone == DealRule.Tone.None ? Txt : Ink(tone), false); });
        float end = top + colH - bh - 9 - 12;
        int left = labels.Count;
        foreach (string s in labels)
        {
            if (at + High(s) + LineH * (left > 1 ? 3 : 2) > end + 0.5f) break;
            left--;
            Line_(s, d => (Much(d, s), Txt, false));
        }
        if (left > 0) Line_($"{left} more", d => (labels.Skip(labels.Count - left).Count(s => d.Terms.Exists(q => q.What == s)) is > 0 and var c ? $"{c} more" : "-", Soft, false));
        Line_("Budget after", d => (M(purse.Transfer + Does(d, purse).Budget), Txt, false));
        Line_("Wages after", d => (M(purse.Wages + Does(d, purse).Wages), Txt, false));
        for (int i = 0; i < n; i++)
        {
            var d = l[i]; if (Where(d).Over) continue;
            float bx = Cx(i) + 9, bw = two ? (cw - 18 - 6) / 2 : cw - 18, by = top + colH - bh - 9; int j = 0;
            foreach (var (cell, text, main, _) in Answers(d)) { One(t, bx + (two ? j % 2 * (bw + 6) : 0), by + (two ? j / 2 : j) * 38, bw, cell, d, text, main, 32); j++; }
        }

        // under them: who else is after the player, and what there is at the position
        float ly = top + colH + 14;
        if (others.Count > 0) { Crests(t, others, px, ly + 8, iw, "Also interested: "); ly += 32; }
        float half = (float)Math.Floor((iw - 24) / 2);
        Squad_(t, f, b.In, p, px, ly, iw - half - 24 + 60, foot);
        float mx = px + iw - half + 60, my = ly;
        if (my + 24 + LineH * 2 > foot) return;
        Head3(t, mx, my, half - 60, "The player"); my += 24;
        foreach (var (label, fact) in Man(f, p)) if (my + LineH <= foot) { Line(t, mx, my, half - 60, 70, label, "", fact); my += LineH; }
    }

    // A player at the top of the panel; returns where the words begin
    private static void Person(Bx t, Prospect p, string sign, float px, float w)
    {
        float nx = px + 72, nw = w - 72;
        t.Add(new Bx { X = px, Y = 14, W = 60, H = 60, Face = p.P });
        t.Add(new Bx { X = nx, Y = 15, W = FaceIcon, H = 22, Icon = p.P, Tip = Facts(p, sign) });
        string name = Fit(p.P.Name, nw - 21, 18, true);
        T(t, nx + 21, 13, nw - 21, name, 18, White, true, -1, As(p.P, name));
        if (Posn.Of(p.Mask) is { } spot) Pos(t, nx, 55, spot);
        T(t, nx + 64, 45, nw - 64, double.IsNaN(p.Age) ? "" : $"{N(p.Age)} years old", 13.5f, Soft);
    }

    // The fee as a mark on what the player is worth
    private static void Value(Bx b, Dealing d, string sign, float x, float w)
    {
        double lo = d.P.Lo, hi = double.IsNaN(d.P.Hi) ? lo : d.P.Hi; if (double.IsNaN(lo)) lo = hi;
        var (word, tone) = Fee(d);
        T(b, x, 9, 160, "Worth", 13, Soft);
        T(b, x + w - 170, 8, 170, word, 14, tone == DealRule.Tone.None ? Txt : Ink(tone), true, 1);
        if (double.IsNaN(lo)) { T(b, x, 32, w, RecruitRule.Unpriced(d.P), 14, Txt); return; }
        T(b, x + 52, 9, 200, Or(d.P.ValueText, RecruitRule.Money(lo, sign)), 13.5f, Txt, true);
        double fee = d.Loan ? double.NaN : d.Sum, most = Math.Max(hi, double.IsNaN(fee) ? 0 : fee) * 1.18, least = Math.Min(lo, double.IsNaN(fee) ? lo : fee) * 0.72;
        float At(double v) => (float)((v - least) / Math.Max(1, most - least) * w);
        b.Add(new Bx { X = x, Y = 46, W = w, H = 8, Fill = Deep, Round = 4 });
        b.Add(new Bx { X = x + At(lo), Y = 46, W = Math.Max(6, At(hi) - At(lo)), H = 8, Fill = Olr.Dim, Round = 4 });
        if (double.IsNaN(fee)) return;
        float m = At(fee); string s = RecruitRule.Money(fee, sign); float sw = Wide(s, 13, true) + 2;
        b.Add(new Bx { X = x + m - 7, Y = 43, W = 14, H = 14, Sig = "mark", Draw = q => { q.Disc(7, 7, 7, Olr.Bar, 1); q.Disc(7, 7, 5.5f, White, 1); } });
        T(b, x + Math.Clamp(m - sw / 2, 0, w - sw), 60, sw, s, 13, White, true, 0);
    }

    private const float LineH = 30;
    // A label, a fact beside it, a word at the right
    private static void Line(Bx t, float x, float y, float w, float label, string what, string fact, string word, uint ink = Txt, List<(string, string)> tip = null)
    {
        var r = t.Add(new Bx { X = x, Y = y, W = w, H = LineH, Tip = tip, TipTitle = tip == null ? null : what });
        float ww = word == "" ? 0 : Real(word, true) + 2, lw = Math.Max(label, Real(what) + 8);
        T(r, 0, 5.5f, lw, what, 13.5f, Soft);
        if (fact != "") T(r, lw, 5.5f, w - lw - ww - 4, fact, 13.5f, Txt);
        if (ww > 0) T(r, w - ww, 5.5f, ww, word, 13.5f, ink, true, 1);
        r.Add(new Bx { Y = LineH - 1, W = w, H = 1, Fill = Thin });
    }

    // FM's fee, "\u00a35M (\u00a322.5M)": what is paid now, and in brackets the sum with every instalment and add-on
    private static (string Now, string All) Parted(string fee)
    {
        int a = fee.IndexOf('('), b = fee.IndexOf(')');
        return a > 0 && b > a + 1 ? (fee.Substring(0, a).Trim(), fee.Substring(a + 1, b - a - 1).Trim()) : (fee, "");
    }
    // FM's second line under the fee is the wage once that is agreed on ("\u00a330K p/w"): it is one of the terms here
    private static bool Wage(Dealing d) => d.FeeMore != "" && ContractPlan.PerYear(ContractPlan.ParseMoney(d.FeeMore).Unit) > 0;
    // Under the fee: the sum with everything in it, or what else FM says there
    internal static string More(Dealing d) => Parted(d.Fee).All is { Length: > 0 } all ? $"Up to {all} in all" : d.FeeMore != "" && !Wage(d) ? d.FeeMore : d.Terms.Count > 1 ? "" : "No add-ons";

    // Everything that is in the offer, as FM lists it, each clause once (OfferRule.Clause)
    private static void Terms(Bx t, Dealing d, float x, float y, float w, float h)
    {
        Head3(t, x, y, w, "The offer"); y += 24; h -= 24;
        var l = Said(d); var to = t; float at = y, ax = x;
        if (l.Sum(q => Clause(q.What, q.Much, w).H) > h + 0.5f) { to = t.Add(new Bx { X = x, Y = y, W = w + 8, H = h, Scrolls = true }); at = 0; ax = 0; }
        foreach (var (what, much) in l)
        {
            var c = Clause(what, much, w);
            var r = to.Add(new Bx { X = ax, Y = at, W = w, H = c.H });
            r.Add(new Bx { Y = 5.5f, W = c.Name, H = c.Lines * TextH, Text = what, Size = 13.5f, Ink = Soft, Wrap = c.Lines > 1 });
            r.Add(new Bx { X = w - c.Sum, Y = c.Under ? 5.5f + c.Lines * TextH : (c.H - 1 - TextH) / 2, W = c.Sum, H = c.SumLines * TextH, Text = much, Size = 13.5f, Ink = Txt, Bold = true, Wrap = c.SumLines > 1, Align = (sbyte)(c.Under ? -1 : 1) });
            r.Add(new Bx { Y = c.H - 1, W = w, H = 1, Fill = Thin });
            at += c.H;
        }
    }
    internal static List<(string What, string Much)> Said(Dealing d)
    {
        var l = d.Terms.Select(q => q.What == "Fee" ? (q.What, Parted(q.Much).Now) : q).ToList();
        if (l.Count == 0) l.Add(("Fee", Or(Parted(d.Fee).Now)));
        if (Wage(d)) l.Insert(1, ("Wage on offer", d.FeeMore));          // before the clauses: a long list scrolls
        return l;
    }

    private const float TextH = 19;
    // FM's face is narrower than Wide says: 0.84 of it on the owner's pictures of 28 Dec, so there is room to spare here
    private static float Real(string s, bool bold = false) => Wide(s, 13.5f, bold) * 0.94f;
    private static int Rows(string s, float w, bool bold = false) => Wide(s, 13.5f, bold) <= w ? 1 : (int)Math.Ceiling(Real(s, bold) * 1.12f / w);     // a line ends with a word
    // A clause in w: beside each other, the name in as many lines as it takes. Where the value alone takes more than half, it stands under the name
    internal static (float H, float Name, int Lines, float Sum, int SumLines, bool Under) Clause(string what, string much, float w)
    {
        float sum = Real(much, true) + 2; bool under = sum > w * 0.55f && Real(what) > w - sum - 8;
        if (under) sum = w;
        float name = under ? w : w - sum - 8; int lines = Rows(what, name), more = under ? Rows(much, w, true) : 1;
        return (LineH + (lines - 1 + (under ? more : 0)) * TextH, name, lines, sum, more, under);
    }

    private static List<(string, string)> Man(Recruiting f, Prospect p, bool offered = false)
    {
        var l = new List<(string, string)>();
        if (!double.IsNaN(p.Wage)) l.Add((offered ? "Current wage" : "Wage", $"{OfferFigures.Short(p.Wage, f.Purse.Sign)} {f.Purse.Per}".Trim()));
        if (p.End.Year > 0) l.Add(("Contract", $"To {MonthYear(p.End)}"));
        if (!double.IsNaN(p.Mins)) l.Add(("Minutes", $"{N(p.Mins)} this season"));
        if (p.Grade != "") l.Add(("Scouts\u2019 grade", p.Grade + (p.Days < 0 ? "" : $", {Ago(p.Days).ToLowerInvariant()}")));
        return l;
    }

    // The money and the squad once this one is done
    private static void Does_(Bx t, Recruiting f, Dealing d, float x, float y, float w, float end)
    {
        var purse = f.Purse; var p = d.P; bool over = Where(d).Over;
        if (!over) { Head3(t, x, y, w, "If completed"); y += 24; }
        void Say(string what, string fact, string word, uint ink = Txt, List<(string, string)> tip = null) { if (y + LineH <= end) { Line(t, x, y, w, 117, what, fact, word, ink, tip); y += LineH; } }
        uint Tint(double v) => v < 0 ? Ink(DealRule.Tone.Bad) : Txt;
        string M(double v) => RecruitRule.Money(v, purse.Sign);
        var (cost, pay) = over ? (double.NaN, double.NaN) : Does(d, purse);
        if (!double.IsNaN(cost) && !double.IsNaN(purse.Transfer)) Say("Transfer budget", $"{M(purse.Transfer)} now", $"{M(purse.Transfer + cost)} after", Tint(purse.Transfer + cost), d.In ? null : new() { ("You keep", $"{purse.KeepsPercent:0}% of the fee") });
        if (!double.IsNaN(pay) && !double.IsNaN(purse.Wages)) Say("Wages left", $"{M(purse.Wages)} now", $"{M(purse.Wages + pay)} after", Tint(purse.Wages + pay), double.IsNaN(d.Wage) ? new() { ("Counted at", d.In ? "Current wage, until a contract is agreed" : "The player's current wage") } : null);
        var n = Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words));
        if (n == null) return;
        var here = Here(n); bool ours = here.Any(o => Same(o, p)); int now = here.Count, after = d.In ? ours ? now : now + 1 : ours ? now - 1 : now;
        if (!over) { Say(Upper(n.At.Many), $"{now} now", $"{after} after", after < n.Places ? Ink(DealRule.Tone.Bad) : Txt); y += 14; }

        Squad_(t, f, d.In, p, x, y, w, end);
    }

    // Everyone at the position with the player among them, best first
    private static void Squad_(Bx t, Recruiting f, bool into, Prospect p, float x, float y, float w, float end)
    {
        var n = Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words));
        if (n == null) return;
        var here = Here(n);
        var me = into ? p : n.Own.Find(o => Same(o, p)) ?? p;
        var all = here.Where(o => !Same(o, p)).Append(me).ToList();
        bool data = me.HasData && all.Count(o => o.HasData) > 1;
        all = (data ? all.OrderByDescending(o => o.Score) : all.OrderByDescending(o => double.IsNaN(o.Now.Value) ? -1 : o.Now.Value)).ToList();
        int fit = (int)((end - y - 24) / LineH);
        if (fit < 2) return;
        Head3(t, x, y, w, into ? $"Compared with your {n.At.Many}" : $"Your current {n.At.Many}"); y += 24;
        int mine = all.IndexOf(me), from = Math.Clamp(mine - fit + 1, 0, Math.Max(0, all.Count - fit));
        for (int i = from; i < all.Count && i < from + fit; i++)
        {
            var o = all[i]; bool me_ = ReferenceEquals(o, me);
            var r = t.Add(new Bx { X = x, Y = y, W = w, H = LineH, Fill = me_ ? Picked : null });
            T(r, 6, 5.5f, 24, (i + 1).ToString(Inv), 13, me_ ? White : Soft);
            Who(r, 30, (LineH - 1) / 2, w - 30 - (data ? 164 : 120), o.P, 0, 13.5f, me_, me_ ? White : Txt, Facts(o, f.Purse.Sign));
            if (data) T(r, w - 40, 5.5f, 34, o.HasData ? o.Score.ToString(Inv) : "-", 14, o.HasData ? Scale.Band(o.Score) : Mute, true, 1);
            if (o.Now.Known || !data) Stars(r, w - (data ? 124 : 80), (LineH - 1) / 2, o.Now, o.Could, "", 72);
            r.Add(new Bx { Y = LineH - 1, W = w, H = 1, Fill = Thin });
            y += LineH;
        }
    }

    private static void Crests(Bx t, List<Named> l, float x, float mid, float w, string lead)
    {
        float lead_ = lead == "" ? 0 : Wide(lead, 13) + 8; if (lead_ > 0) T(t, x, mid - 9.5f, lead_, lead, 13, Soft);
        float at = x + lead_; int i = 0;
        for (; i < l.Count; i++)
        {
            float cw = 26 + Wide(l[i].Name, 13) + 4;
            if (at + cw > x + w - (i < l.Count - 1 ? 60 : 0)) break;
            ClubAt(t, at, mid, cw, l[i], Txt); at += cw + 18;
        }
        if (i < l.Count) T(t, at, mid - 9.5f, 60, $"+{l.Count - i}", 13, Soft);
    }

    // ---- nothing is out: where one could begin --------------------------------------------------------------------------------------------

    private static void Start(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "offer", x, y, w, h, "Transfer Targets");
        const float px = Pad, rh = 58; float iw = w - 2 - px * 2, at = 72;
        T(t, px, 44, iw, "The best target for each position you need, most urgent first", 13, Soft);
        var l = f.Needs.Where(n => n.Targets.Count > 0).Select(n => (N: n, P: n.Targets[0])).ToList();
        if (l.Count == 0) { T(t, px, at, iw, f.FoundIn ? "No targets yet. They come from scouting, data and your shortlist." : Wait(f, "Reading your targets\u2026"), 14, f.FoundIn ? Txt : Mute); return; }
        l = l.Take((int)((h - 2 - at - 10) / rh)).ToList();
        // the room between the face and the button, to each column what its longest asks for: a name is not cut while a club's has room to spare
        string Pay(Prospect p) => double.IsNaN(p.Wage) ? "" : $"{OfferFigures.Short(p.Wage, f.Purse.Sign)} {f.Purse.Per}".Trim();
        float vw = l.Max(q => Math.Max(Wide(Or(q.P.ValueText), 13), Wide(Pay(q.P), 13))) + 12, room = iw - 48 - 100 - vw - 16;
        float need = Math.Max(158, l.Max(q => Wide(Fit(q.P.P.Name, 158 - FaceIcon - 5, 14, true) is var s && s.EndsWith('\u2026') ? q.P.Last : s, 14, true)) + FaceIcon + 7), clubs = l.Max(q => Wide(q.P.Club.Name, 13.5f)) + 30;
        float nw = need + clubs <= room ? need + (room - need - clubs) / 2 : Math.Max(158, Math.Min(need, room - clubs)), cx = 48 + nw + 8, cw = room - nw;
        foreach (var (n, p) in l)
        {
            var r = t.Add(new Bx { X = px, Y = at, W = iw, H = rh });
            r.Add(new Bx { X = 0, Y = 9, W = 40, H = 40, Face = p.P });
            Who(r, 48, 17, nw, p.P, 0, 14, true, White, Facts(p, f.Purse.Sign));
            Pos(r, 48, 40, n.At); if (!double.IsNaN(p.Age)) T(r, 112, 30.5f, nw - 64, $"{N(p.Age)} years old", 13, Soft);
            ClubAt(r, cx, 17, cw, p.Club);
            T(r, cx, 30.5f, cw, p.HasData ? $"Data score {p.Score}" : p.Grade != "" ? $"Scout grade {p.Grade}" : "", 13, Soft);
            T(r, iw - 100 - vw, 7.5f, vw, Or(p.ValueText), 13, Txt, false, 1);
            T(r, iw - 100 - vw, 30.5f, vw, Pay(p), 13, Soft, false, 1);
            Fm(r, iw - 92, (rh - 1 - 32) / 2, 92, Do.Offer, p.Tag, "Make Offer", false, 32);
            r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin });
            at += rh;
        }
    }

    // ---- who else could sell or buy ------------------------------------------------------------------------------------------------------------

    private static void Rows_<Q>(Bx t, List<Q> l, float px, float top, float iw, float room, float rh, Action<Bx, Q> row)
    {
        var to = t; float at = top, ax = px;
        if (l.Count * rh > room) { to = t.Add(new Bx { X = px, Y = top, W = iw + 10, H = room, Scrolls = true }); at = 0; ax = 0; }
        foreach (var q in l) { var r = to.Add(new Bx { X = ax, Y = at, W = iw, H = rh }); row(r, q); r.Add(new Bx { Y = rh - 1, W = iw, H = 1, Fill = Thin }); at += rh; }
    }

    private static void Followed(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var l = f.Own.Where(p => p.Suitors > 0).OrderByDescending(p => p.Suitors).ThenByDescending(p => double.IsNaN(p.Value) ? 0 : p.Value).ToList();
        bool known = f.Own.Any(p => p.Suitors >= 0);
        var t = Panel(page, "followed", x, y, w, h, "Interest in Your Players", null, known ? l.Count : -1);
        const float px = 14; float iw = w - 2 - px * 2, mid = (LowRow - 1) / 2;
        if (l.Count == 0) { T(t, px, 56, iw, known ? "No interest in your players" : Wait(f, "Reading your squad\u2026"), 13.5f, known ? Soft : Mute); return; }
        var c = Columns(iw, 12, -1, 56, 112, 104, 106);
        string[] heads = { "Player", "", "Value", "Clubs", "" };
        for (int i = 0; i < 5; i++) Label(t, px + c[i].X, 50, c[i].W, heads[i], (sbyte)(i == 2 ? 1 : -1));
        t.Add(new Bx { X = px, Y = LowTop - 1, W = iw, H = 1, Fill = Olr.Edge });
        Rows_(t, l, px, LowTop, iw, h - 2 - LowTop - 8, LowRow, (r, p) =>
        {
            Who(r, c[0].X, mid, c[0].W, p.P, 24, 13.5f, true, facts: Facts(p, f.Purse.Sign));
            Pos(r, c[1].X, mid, Posn.Of(p.Mask));
            T(r, c[2].X, mid - 9.5f, c[2].W, Or(p.ValueText), 13, Txt, false, 1);
            // whose they are; a number where FM names none
            float at = c[3].X; int shown = 0;
            foreach (var q in p.Clubs.Where(q => q.Is).Take(3)) { r.Add(new Bx { X = at, Y = mid - 10, W = 20, H = 20, Badge = q, TipTitle = q.Name, Tip = new() }); at += 25; shown++; }
            if (p.Suitors > shown) T(r, at, mid - 9.5f, c[3].X + c[3].W - at, shown > 0 ? $"+{p.Suitors - shown}" : p.Suitors.ToString(Inv), 13, shown > 0 ? Soft : Txt);
            Fm(r, c[4].X, mid - 13, c[4].W, Do.ToClubs, p.Tag, "Offer Around", false, 26);
        });
    }

    private static void Looking(Bx page, Recruiting f, float x, float y, float w, float h)
    {
        var t = Panel(page, "looking", x, y, w, h, "Clubs With Matching Requirements", null, f.WantedIn && f.Wanted.Count > 0 ? f.Wanted.Count : -1);
        const float px = 14; float iw = w - 2 - px * 2, mid = (LowRow - 1) / 2;
        if (f.Wanted.Count == 0) { T(t, px, 56, iw, f.WantedIn ? "None at the moment" : Wait(f, "Asking TransferRoom\u2026"), 13.5f, f.WantedIn ? Soft : Mute); return; }
        var c = Columns(iw, 12, -1, 56, 128, 124);
        Label(t, px + c[0].X, 50, c[0].W, "Club"); Label(t, px + c[1].X, 50, c[1].W, "Wants"); Label(t, px + c[2].X, 50, c[2].W, "To be a"); Label(t, px + c[3].X, 50, c[3].W, "Matching players", 1);
        t.Add(new Bx { X = px, Y = LowTop - 1, W = iw, H = 1, Fill = Olr.Edge });
        Rows_(t, f.Wanted.OrderByDescending(q => q.Count).ToList(), px, LowTop, iw, h - 2 - LowTop - 8, LowRow, (r, q) =>
        {
            ClubAt(r, c[0].X, mid, c[0].W, q.Club, Txt);
            if (Posn.Of(q.Mask) is { } s) Pos(r, c[1].X, mid, s); else T(r, c[1].X, mid - 9.5f, c[1].W, q.Words, 13, Soft);
            T(r, c[2].X, mid - 9.5f, c[2].W, q.Loan ? "On loan" : q.As, 13, Soft);
            T(r, c[3].X, mid - 9.5f, c[3].W, q.Fits != "" ? q.Fits : q.Count < 0 ? "" : q.Count == 0 ? "None" : q.Count == 1 ? "1 player" : $"{q.Count} players", 13, Txt, false, 1);
        });
    }
}
