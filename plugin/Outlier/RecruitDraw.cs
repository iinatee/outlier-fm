using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static Outlier.Sheet;

namespace Outlier;

// What the recruitment pages are drawn with (RecruitFacts.cs says where they come from): the strip of money on top, boxes with
// a heading, position pills, stars, a player's place among ours, FM's buttons. Boxes only, no elements (ClubScene.cs).
internal static class RecruitDraw
{
    internal const float MinW = 1980, MinH = 800, Left = 14, Top = 12, Space = 12, StripH = 58, Pad = 14;
    internal const uint Chosen = Olr.Accent, Thin = Olr.Lifted, Picked = Olr.Picked, Chip = Olr.Action, Main = Olr.Main, Frame = Olr.Edge, Amber = Olr.Amber, Accented = Olr.Accent;

    internal static bool Fits(float w, float h) => w >= MinW && h >= MinH;

    // FM.GamePlugin.ActionID
    internal static class Do
    {
        internal const uint Offer = 1933656696, Scout = 1467054661, StopScout = 1198281291, Shortlist = 1097488485, OffShortlist = 1500280650, ToClubs = 1164992875,
            Focus = 1215775555, Range = 1750360880, Budgets = 894198379, ScoutBudget = 1332374646, Plan = 2002351944,
            ChangeContract = 2000111204, WithdrawContract = 1633109825;      // of a contract offered to one of the staff
    }

    // FM's own cells of a transfer offer (its Transfer Activity page): each holds one button, with FM's rules on when it can be pressed
    internal static class Cell
    {
        internal const string Open = "TransferActivityOfferStatusAndFeeCell", Accept = "TransferOfferResponseAcceptCell", Stall = "TransferOfferResponseStallCell", End = "TransferOfferResponseCancelRejectCell";
    }

    internal static uint Ink(DealRule.Tone t) => t switch
    {
        DealRule.Tone.Bad => Scale.Band(5), DealRule.Tone.Weak => Scale.Band(35), DealRule.Tone.Fair => Scale.Band(65), DealRule.Tone.Good => Scale.Band(80), DealRule.Tone.Great => Scale.Band(93), _ => Mute,
    };
    internal static uint GradeInk(string g) => TransferPlan.GradeAt(g) is > 0 and var n ? Scale.Band(n * 100 / 13) : Mute;

    // ---- boxes -----------------------------------------------------------------------------------------------------------------------

    // A tile with its heading in the bar every page's have
    internal static Bx Panel(Bx page, string key, float x, float y, float w, float h, string title, string sub = null, int count = -1)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 });
        if (title == null) return t;
        float at = Pad + Headed(t, w, title);
        if (count >= 0) at = Badge(t, at + 4, HeadH / 2 - 0.5f, count.ToString(Inv));
        if (sub != null) T(t, at + 8, 9, w - at - 24, sub, 13, Soft);
        return t;
    }
    // The bar and the heading in it; returns the heading's width
    internal static float Headed(Bx t, float w, string title) { Band(t, w - 2, HeadH); return Head2(t, Pad, 7.5f, title); }
    // A heading; returns its width
    internal static float Head2(Bx p, float x, float y, string s)
    {
        s = s.ToUpperInvariant();
        float w = Wide(s, 16, true) * 0.86f + 6;                 // FM's condensed face at this size: 0.74 to 0.81 of the other in the game (the owner's pictures, 23 Dec: at 0.76, "What to Sort O…")
        p.Add(new Bx { X = x, Y = y, W = w, H = 23, Text = s, Size = Olr.HeadSize, Ink = Head, Bold = true, Narrow = true });
        return w;
    }
    internal static void Head3(Bx p, float x, float y, float w, string s) => p.Add(new Bx { X = x, Y = y, W = w, H = 20, Text = s.ToUpperInvariant(), Size = Olr.SubSize, Ink = Head, Bold = true, Narrow = true });
    // A number in a round end box; returns its right edge
    internal static float Badge(Bx p, float x, float mid, string s)
    {
        float w = Wide(s, 12) + 16;
        var b = p.Add(new Bx { X = x, Y = mid - 9, W = w, H = 18, Fill = Olr.Rule, Round = 9 });
        b.Add(new Bx { W = w, H = 18, Text = s, Size = 12, Ink = Olr.Text, Align = 0 });
        return x + w;
    }
    internal static void Label(Bx p, float x, float y, float w, string s, sbyte align = -1) => p.Add(new Bx { X = x, Y = y, W = w, H = 18, Text = s, Size = Olr.ColSize, Ink = Mute, Align = align });

    internal static void Pos(Bx p, float x, float mid, Posn.Spot s, float w = 56)
    {
        if (s == null) return;
        var b = p.Add(new Bx { X = x, Y = mid - 10, W = w, H = 20, Fill = s.Ink, Round = 4 });
        b.Add(new Bx { W = w, H = 20, Text = s.Pill, Size = 12, Ink = White, Bold = true, Narrow = true, Align = 0 });
    }

    internal static void Stars(Bx p, float x, float mid, DealRule.Stars now, DealRule.Stars could = default, string none = "Not scouted", float w = 92)
    {
        if (now.Known) p.Add(new Bx { X = x, Y = mid - 8, W = 72, H = 16, Stars = Both(now, could) });
        else T(p, x, mid - 9, w, none, 12.5f, Mute);
    }
    // FM's two-tone stars: what a player is worth now, and in the second tone what the player may become
    internal static DealRule.Stars Both(DealRule.Stars now, DealRule.Stars could)
    {
        if (!could.Known || could.Value <= now.Value) return DealRule.Stars.Halves(Half(now.Value), Half(now.Value));
        return DealRule.Stars.Halves(Half(now.Value), Half(could.Value));
        static double Half(double v) => Math.Round(v * 2);
    }

    internal static void Grade(Bx p, float x, float mid, string g)
    {
        if (g == "") { T(p, x, mid - 9, 28, "-", 13, Mute, false, 0); return; }
        uint c = GradeInk(g);
        var b = p.Add(new Bx { X = x, Y = mid - 13, W = 27, H = 27, Edge = c, Round = 13.5f });
        b.Add(new Bx { W = 25, H = 25, Text = g, Size = 11.5f, Ink = c, Bold = true, Align = 0 });
    }

    // A place among ours, on one line: ours in the club's colour, the player in white
    internal static void Strip(Bx p, float x, float mid, float w, RecruitRule.Standing s)
    {
        if (s == null) return;
        var sb = new System.Text.StringBuilder().Append(UsMark).Append(' ').Append(s.At);
        foreach (float o in s.Ours) sb.Append(' ').Append(o);
        p.Add(new Bx
        {
            X = x, Y = mid - 8, W = w, H = 16, Sig = sb.ToString(),
            Draw = d =>
            {
                d.Rect(0, 7, w, 2, Olr.Edge, 1);
                foreach (float o in s.Ours) d.Rect(Math.Clamp(o * w - 1, 0, w - 2), 2, 2, 12, UsMark, 1);
                d.Disc(Math.Clamp(s.At * w, 5, w - 5), 8, 5, White, 1);
            },
        });
    }

    // What a part says while it is read, and once it is clear that FM won't answer: never that there is none
    internal static string Wait(Recruiting f, string reading) => f.Done ? "FM gave no answer here" : reading;

    // ---- names ------------------------------------------------------------------------------------------------------------------------

    // A name as it fits: whole, or "J. F. van der Laan" for a long one
    internal static string Fit(string name, float w, float size, bool bold = false)
    {
        if (string.IsNullOrEmpty(name) || Wide(name, size, bold) <= w) return name ?? "";
        string last = RecruitRule.Last(name), first = name.Length > last.Length ? name.Substring(0, name.Length - last.Length).Trim() : "";
        if (first == "") return name;
        string s = string.Join(" ", first.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => x.Substring(0, 1) + ".")) + " " + last;
        return Wide(s, size, bold) <= w ? s : last;
    }
    // Words as they fit: all of them, or their first sentence
    internal static string Brief(string s, float w, float size, bool bold = false)
    {
        int at = Wide(s, size, bold) <= w ? -1 : s.IndexOf(". ", StringComparison.Ordinal);
        return at > 0 ? s.Substring(0, at) : s;
    }
    // The same someone under other words: FM's link holds the words it shows ("\x01<link>\x02<words>\x01")
    internal static Named As(Named n, string words)
    {
        if (words == n.Name) return n;
        int a = (n.Raw ?? "").IndexOf('\x02'), b = a < 0 ? -1 : n.Raw.IndexOf('\x01', a + 1);
        return new Named { Raw = b > a ? n.Raw.Substring(0, a + 1) + words + n.Raw.Substring(b) : words, Name = words, Ref = n.Ref, Kind = n.Kind };
    }
    // Who a player is, for the hint on the icon where FM's card doesn't come: what is known, and no more
    internal static List<(string, string)> Facts(Prospect p, string sign)
    {
        var l = new List<(string, string)>();
        void Say(string what, string s) { if (!string.IsNullOrEmpty(s) && s != "-") l.Add((what, s)); }
        Say("Club", p.Club.Name);
        Say("Position", p.Words);
        Say("Age", double.IsNaN(p.Age) ? "" : N(p.Age));
        Say("Value", p.ValueText);
        Say("Wage", p.WageText != "" ? p.WageText : double.IsNaN(p.Wage) ? "" : OfferFigures.Short(p.Wage, sign));
        Say("Contract", RecruitRule.MonthYear(p.End));
        Say("Scouts\u2019 grade", p.Grade == "" || p.Days < 0 ? p.Grade : $"{p.Grade}, {RecruitRule.Ago(p.Days).ToLowerInvariant()}");
        Say("Data score", p.HasData ? p.Score.ToString(Inv) : "");
        return l.Count == 0 ? null : l;
    }

    internal static void Who(Bx row, float x, float mid, float w, Named p, float face, float size, bool bold = false, uint ink = Txt, List<(string, string)> facts = null)
    {
        if (!p.Is) { Player(row, x, mid, w, p, face, size); return; }
        if (face > 0) { row.Add(new Bx { X = x, Y = mid - face / 2, W = face, H = face, Face = p }); x += face + 7; w -= face + 7; }
        row.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, Icon = p, Tip = facts });
        x += FaceIcon + 5; w -= FaceIcon + 5;
        string s = Fit(p.Name, w, size, bold);
        T(row, x, mid - (float)Math.Ceiling(size * 1.4f) / 2, w, s, size, ink, bold, -1, As(p, s));
    }

    internal static string Place(RecruitRule.Standing s) => $"{OfferFigures.Nth(s.Place)} of {s.Of}";

    // Outlier's own button
    internal static Bx Button(Bx p, float x, float y, float w, string text, string act, bool main = false, uint? ink = null, float h = 34, float size = 13)
    {
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = main ? Main : Olr.Bar, Edge = ink ?? (main ? Olr.MainEdge : Olr.ActionEdge), Round = 4, Do = act, Lit = true });
        b.Add(new Bx { W = w - 2, H = h - 2, Text = text, Size = size, Ink = ink ?? (main ? White : Txt), Align = 0 });
        return b;
    }
    // One of FM's; nothing where there is no one to do it to
    // along: what the page does of its own once FM has been told
    internal static void Fm(Bx p, float x, float y, float w, uint id, object on, string text, bool main = false, float h = 34, string along = "", float size = 13)
    {
        if (on == null) return;
        p.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Id = id, On = on, Text = text, Main = main, Along = along, Sent = along != "", Size = size } });
    }
    // Which answer a button of FM's gives
    internal static Reply ReplyBy(string cell, Dealing d) => cell switch
    {
        Cell.Accept => Reply.Accepted, Cell.Stall => Reply.Stalled, Cell.End => RecruitRule.Asked(d) ? Reply.Rejected : Reply.Ended, _ => Reply.None,
    };
    // An answer to an offer
    internal static void Fm(Bx p, float x, float y, float w, string cell, Dealing d, string text, bool main = false, float h = 34)
    {
        if (d.Tag == null) return;
        bool? can = cell switch { Cell.Accept => d.CanAccept, Cell.Stall => d.CanStall, Cell.End => d.CanEnd, _ => d.CanTalk };
        p.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Cell = cell, On = d.Tag, Key = $"{d.Id} {d.Ref}".Trim(), Offer = d.Id, After = RecruitRule.Word(ReplyBy(cell, d), d.In), Can = can, Text = text, Main = main } });
    }
    // The answer that was given, where its button was (a little into the gaps beside it: bold, "Withdrawn" is nearly as wide as a button)
    internal static void Given(Bx p, float x, float y, float w, string text, float h = 34) => p.Add(new Bx { X = x - 4, Y = y, W = w + 8, H = h, Text = text, Size = 13, Ink = Accented, Bold = true, Align = 0 });
    // Words that do something; returns the left edge
    internal static float Words(Bx p, float right, float y, string s, string act, float size = 13)
    {
        float w = Wide(s, size) + 6;
        p.Add(new Bx { X = right - w, Y = y, W = w, H = 20, Text = s, Size = size, Ink = Accented, Align = 1, Do = act, Lit = true });
        return right - w;
    }

    internal static float Choice(Bx p, float x, float y, string s, bool on, string act, bool can = true, float h = 28)
    {
        float w = Wide(s, 12.5f) + 22;
        var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = on ? Chip : Tile, Edge = on ? Olr.ActionEdge : Frame, EdgeA = can ? 1 : 0.4f, Round = 4, Do = on || !can ? null : act, Lit = !on && can });
        b.Add(new Bx { W = w - 2, H = h - 2, Text = s, Size = 12.5f, Ink = on ? White : can ? Soft : Olr.EdgeStrong, Align = 0 });
        return x + w + 5;
    }

    internal static void Meter(Bx p, float x, float mid, float w, double part, uint c, double from = 0)
    {
        p.Add(new Bx { X = x, Y = mid - 4, W = w, H = 8, Fill = Deep, Round = 4 });
        double a = Math.Clamp(from, 0, 1), b = Math.Clamp(part, 0, 1);
        float l = (float)(a * w), r = (float)(b * w);
        if (r - l > 0.5f) p.Add(new Bx { X = x + l, Y = mid - 4, W = Math.Max(6, r - l), H = 8, Fill = c, Round = 4 });
    }

    // A label and a figure at the right
    internal static void Pair(Bx p, float x, float y, float w, string label, string value, uint ink = Txt, float h = 30, float left = 0.5f)
    {
        T(p, x, y + (h - 19) / 2, w * left, label, 13.5f, Soft);
        T(p, x + w * left, y + (h - 19) / 2, w * (1 - left), value, 13.5f, ink, true, 1);
        p.Add(new Bx { X = x, Y = y + h - 1, W = w, H = 1, Fill = Thin });
    }

    // A club: badge, name
    internal static void ClubAt(Bx row, float x, float mid, float w, Named c, uint ink = Olr.Second)
    {
        if (!c.Is) { T(row, x, mid - 9.5f, w, "-", 13, Mute); return; }
        row.Add(new Bx { X = x, Y = mid - 9.5f, W = 19, H = 19, Badge = c });
        T(row, x + 26, mid - 9.5f, w - 26, c.Name, 13, ink, false, -1, c);
    }

    // The room a set of columns gets: fixed ones, and one or more that share what is left by weight. Gap between each.
    internal static (float X, float W)[] Columns(float width, float gap, params float[] w)
    {
        float set = w.Where(v => v > 0).Sum(), share = w.Where(v => v < 0).Sum(v => -v), free = Math.Max(0, width - set - gap * (w.Length - 1));
        var r = new (float, float)[w.Length]; float at = 0;
        for (int i = 0; i < w.Length; i++) { float mine = w[i] > 0 ? w[i] : (float)Math.Floor(free * -w[i] / share); r[i] = (at, mine); at += mine + gap; }
        return r;
    }

    // ---- the strip of money, on every page ------------------------------------------------------------------------------------------

    // fm: what FM's own page here is called ("Scout Reports"): a way to it
    internal static void Money(Bx page, Recruiting f, float w, string fm, bool offers = false)
    {
        var p = f.Purse;
        var t = page.Add(new Bx { Key = "money", X = Left, Y = Top, W = w - Left * 2, H = StripH, Fill = Tile, Edge = Edge, Round = 8 });
        float x = 16;
        void Say(string label, string value, string more = "", uint ink = Txt, uint moreInk = Soft)
        {
            if (value == "") return;
            float vw = Wide(value, 16, true) + 4, mw = more == "" ? 0 : Wide(more, 13) + 4;
            T(t, x, 8, Math.Max(Wide(label, 12.5f) + 4, vw + mw + 8), label, 12.5f, Soft);
            T(t, x, 27, vw, value, 16, ink, true);
            if (more != "") T(t, x + vw + 6, 29, mw, more, 13, moreInk);
            x += Math.Max(Wide(label, 12.5f) + 4, vw + (mw > 0 ? mw + 8 : 0)) + 42;
        }
        string M(double v) => double.IsNaN(v) ? "" : RecruitRule.Money(v, p.Sign);
        // on Deals also what is left of each with every offer done
        var (then, paid) = offers ? RecruitRule.Through(f) : (double.NaN, double.NaN);
        string through = offers ? RecruitRule.AllThrough(RecruitRule.Alive(f).Count).ToLowerInvariant() : "";
        string After(double now, double later) => double.IsNaN(later) || Math.Abs(now - later) < 1 ? "" : $"{M(later)} {through}";
        Say("Transfer budget", M(p.Transfer), After(p.Transfer, then), p.Transfer < 0 ? Ink(DealRule.Tone.Bad) : Txt, then < 0 ? Ink(DealRule.Tone.Bad) : Soft);
        Say("Wages left", M(p.Wages) is { Length: > 0 } a ? $"{a} {p.Per}".Trim() : "", After(p.Wages, paid), p.Wages < 0 ? Ink(DealRule.Tone.Bad) : Txt, paid < 0 ? Ink(DealRule.Tone.Bad) : Soft);
        if (!offers) Say("Scouting left", M(p.Scouting));
        Say("Transfer window", p.Window, double.IsNaN(p.WindowDays) || p.WindowDays <= 0 ? "" : p.WindowDays == 1 ? "1 day" : $"{p.WindowDays:0} days");
        int ask = f.Deals.Count(RecruitRule.Waits), open = RecruitRule.Alive(f).Count;
        if (f.DealsIn) Say("Deals in progress", open == 0 ? "None" : open.ToString(Inv), ask == 0 ? "" : ask == 1 ? "1 needs your answer" : $"{ask} need your answer", Txt, Amber);
        if (x < 20) T(t, 16, 19, 300, "Reading your club\u2026", 13, Mute);
        float right = t.W - 2 - 14;
        if (f.ClubRef != null) { Fm(t, right - 170, 11, 170, Do.Budgets, f.ClubRef, "Adjust Budgets"); right -= 194; }
        if (fm != null && x < right - 180) Words(t, right, 18, fm, "fm");
    }

    // ---- the pizza ----------------------------------------------------------------------------------------------------------------------

    // The measures of the position as slices: how far one reaches is the percentile, and so is its colour. The white line is one of
    // ours on the same measures. Names around it, the figure after each.
    internal static void Pizza(Bx into, float x, float y, float w, float h, string[] names, Prospect p, Prospect ours)
    {
        var at = Enumerable.Range(0, Math.Min(p.W.Length, p.Pct.Length)).Where(i => p.W[i] > 0 && i < names.Length).ToArray();
        if (at.Length < 3) return;
        int n = at.Length; const float size = 12.5f; float step = 360f / n;
        var words = at.Select(i => (Name: names[i], Fig: p.Pct[i] < 0 ? "-" : p.Pct[i].ToString(Inv))).ToArray();
        var mids = at.Select((_, i) => (-90 + step * (i + 0.5f)) * MathF.PI / 180).ToArray();
        var sizes = words.Select(l => new Vector2(Wide(l.Name, size) + 7 + Wide(l.Fig, size, true) + 2, 18)).ToArray();
        var c = new Vector2(w / 2, h / 2);
        float r = Math.Min(h / 2 - 22, PizzaLabels.FitR(c, h / 2 - 22, 60, 10, mids, sizes, new Rect(0, 0, w, h), out _, out _));
        var spots = PizzaLabels.Place(c, r, 10, mids, sizes, new Rect(0, 0, w, h), 6);
        const float hub = 10;
        float Reach(int v) => hub + (r - hub) * Math.Max(0, v) / 100f;
        string lit = "pizza " + p.P.Name;
        bool line = ours != null && ours.Pct.Length == p.Pct.Length && at.Any(i => ours.Pct[i] >= 0);
        into.Add(new Bx
        {
            X = x, Y = y, W = w, H = h, Sig = string.Join(",", at.Select(i => $"{i}:{p.Pct[i]}/{(line ? ours.Pct[i] : -1)}")) + Scale.Band(20) + Scale.Band(90), Glow = lit,
            Pie = new Pie { X = c.x, Y = c.y, Core = hub, R = r, Keys = at.Select(i => names[i]).ToArray(), Ink = at.Select(i => Scale.Band(Math.Max(0, p.Pct[i]))).ToArray(), Reach = at.Select(i => p.Pct[i] < 0 ? 0 : Reach(p.Pct[i])).ToArray() },
            Draw = d =>
            {
                WheelGround.Draw(d, c.x, c.y, r, n, 0f, hub);
                for (int i = 0; i < n; i++)
                {
                    float a = -90 + step * i, b = a + step;
                    int v = p.Pct[at[i]];
                    if (v >= 0) d.Area(Slice(c.x, c.y, Reach(v), a, b), Scale.Band(v), 1);
                }
                for (int i = 0; i < n; i++) { float a = (-90 + step * i) * MathF.PI / 180; d.Line(c.x, c.y, c.x + r * MathF.Cos(a), c.y + r * MathF.Sin(a), WheelGround.Split, 1, 1.5f); }
                if (line) for (int i = 0; i < n; i++) if (ours.Pct[at[i]] >= 0) d.Path(Arc(c.x, c.y, Reach(ours.Pct[at[i]]), -90 + step * i + 1, -90 + step * (i + 1) - 1), White, 1, 2.2f);
                d.Disc(c.x, c.y, 7, Deep, 1);
            },
        });
        for (int i = 0; i < n; i++)
        {
            var s = spots[i]; int v = p.Pct[at[i]];
            float nw = Wide(words[i].Name, size) + 7;
            T(into, x + s.x, y + s.y, nw, words[i].Name, size, Soft).About(lit, names[at[i]]);
            T(into, x + s.x + nw, y + s.y, s.width - nw, words[i].Fig, size, v < 0 ? Mute : Scale.Band(v), true);
        }
    }

    internal static float[] Arc(float x, float y, float r, float from, float to)
    {
        int n = Math.Max(2, (int)Math.Ceiling((to - from) / 5)); var v = new float[(n + 1) * 2];
        for (int i = 0; i <= n; i++) { float a = (from + (to - from) * i / n) * MathF.PI / 180; v[i * 2] = x + r * MathF.Cos(a); v[i * 2 + 1] = y + r * MathF.Sin(a); }
        return v;
    }
    private static float[] Slice(float x, float y, float r, float from, float to)
    {
        var a = Arc(x, y, r, from, to); var v = new float[a.Length + 2];
        v[0] = x; v[1] = y; Array.Copy(a, 0, v, 2, a.Length);
        return v;
    }
}
