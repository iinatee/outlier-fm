using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;

namespace Outlier;

// Find Players, the list of the best for a position and the case for one of them (FindPlan.cs). Each row says why: two or three reasons
// for, one against, how much of the player isn't known, and who found them. The columns are the player's own (ColumnMenu).
internal static partial class FindPlan
{
    private static ListCol C(string key, string name, string head, float want, float least, sbyte align, string group, float grows = 0, bool low = false, string tells = "", float most = 0) =>
        new() { Key = key, Name = name, Head = head, Group = group, Want = want, Least = least, Align = align, Grows = grows, Low = low, Tells = tells, Most = most };
    internal static readonly ColList OfFind = new("find", new[] { "name", "age", "ability", "role", "score", "price" }, new[]
    {
        C("name", "Player", "", 290, 250, -1, PlayerCols.Player, 1, most: 460), C("age", "Age", "", 40, 32, 1, PlayerCols.Player, low: true), C("ability", "Ability now and in time", "Ability", 104, 84, -1, PlayerCols.Ability, tells: "What your scouts and coaches say, and in outline what they may become"),
        C("role", "Role average", "Role", 76, 62, 1, PlayerCols.Ability, tells: "The attributes the role needs, as an average out of 20"), C("score", "Data score", "Statistics", 84, 72, 1, PlayerCols.Ability, tells: "The data score, out of 100, in the player\u2019s own league"), C("price", "Value, wage", "", 148, 136, 1, PlayerCols.Contract, low: true),
    }.Concat(RecruitCols.Own.Where(c => c.Key is not ("found" or "value")).Select(c => c.Key == "club" ? c.As_(150, 120) : c)).Concat(PlayerCols.Right));

    private const float HeadY = 118, RowsY = HeadY + 24;         // in the panel: the headings, the rows
    private const float GoneH = 42;                               // a row of those left out
    private static float Room(float w) => MidW(w) - 2 - Pad * 2 - RowPad * 2 - RingW - ColGap;
    private static List<ColAt> Placed(RecruitView v, float w) => ColumnRule.Fit(v.Cols.Shown(OfFind), Room(w), ColGap, !v.Cols.Own(OfFind));
    private const float ColsX = Pad + RowPad + RingW + ColGap;      // where the columns begin in the panel
    internal static string ColumnAt(RecruitView v, float w, float x) => ColumnRule.At(Placed(v, w), x - MidX(w) - 1 - ColsX);
    // A right click for the columns: the headings, and the rows but for the name, where FM's own menu on a player opens
    private static Func<float, float, bool> Where(RecruitView v, float w, float body) { var p = Placed(v, w); var n = p.Find(c => c.C.Key == "name"); float lw = MidW(w); return (x, y) => x > 0 && x < lw && y >= HeadY && y < body && (y < RowsY || x < ColsX + n.X || x > ColsX + n.X + n.W); }

    // What a row says under a column, as the list is put in order by it
    private static ColVal Of(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, ListCol col)
    {
        static ColVal N_(double x, string t) => double.IsNaN(x) ? new() : new() { Num = x, Text = t };
        return col.Key switch { "role" => N_(c.Role, c.Role.ToString("0.0", Inv)), "price" => N_(FindRule.Fee(c.P), Worth(c.P)), _ => RecruitCols.Of(f, v, s.N, c.P, col) };
    }

    private static void List(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, List<FindRule.Case> list, float w, float x, float y, float mw, float body)
    {
        var q = v.Find; var n = s.N; var t = Panel(page, "list", x, y, mw, body, null); float iw = mw - 2, inner = iw - 2 * Pad;
        int remain = Math.Max(list.Count, s.Remain), seen = Math.Max(list.Count, s.Checked); string best = !f.FoundIn && list.Count == 0 ? "" : remain > list.Count ? $"Best {list.Count} of {remain:#,0}" : list.Count == 1 ? "1 player" : $"{list.Count} players", much = seen == 0 ? "" : n.Read || f.Done ? $"{seen:#,0} checked" : $"Checking {seen:#,0}"; float rw = Math.Max(Wide(best, 16, true), Wide(much, 14)) + 4;
        T(t, Pad, 11, inner - rw - 20, n.At.Title, 22, White, true); string why = Need(n); T(t, Pad, 43, inner - rw - 20, RecruitDraw.Brief(why, inner - rw - 20, 14), 14, n.State >= 2 ? Olr.Gold : Soft);
        T(t, iw - Pad - rw, 15, rw, best, 16, White, true, 1); T(t, iw - Pad - rw, 43, rw, much, 14, Soft, false, 1);
        // what counts, and how much
        float cx = Pad; { const string s1 = "What counts"; float ww = Wide(s1, 14) + 4; T(t, cx, 80, ww, s1, 14, Soft); cx += ww + 12; }
        for (int k = 0; k < FindRule.Kinds.Length; k++)
        {
            var (name, tells) = FindRule.Kinds[k]; int much_ = q.W[k]; float nw = Wide(name, 14) + 3, bw = 14 + nw + 9 + 25 + 13; var b = t.Add(new Bx { X = cx, Y = 74, W = bw, H = 32, Edge = much_ > 0 ? Olr.ActionEdge : Olr.Rule, Fill = much_ > 0 ? Olr.Bar : null, Round = 16, Do = "weigh:" + k, Lit = true, TipTitle = name, Tip = new() { ("", tells), ("", much_ == 0 ? "Doesn\u2019t count. Click to count it" : $"Counts {much_} of 3. Click to change") } });
            T(b, 13, 5, nw, name, 14, much_ > 0 ? White : Mute); for (int i = 0; i < 3; i++) b.Add(new Bx { X = 13 + nw + 8 + i * 9, Y = 8.5f, W = 7, H = 14, Fill = i < much_ ? Olr.Accent : Olr.Lifted, Round = 1.5f }); cx += bw + 8;
        }
        bool own = !q.W.SequenceEqual(FindRule.Weights(q.Want)); float right = ColumnMenu.Buttons(t, v.Cols, OfFind, iw - Pad, 75, x, y, 30);
        if (own && right - cx > 74) { var b = Button(t, cx + 4, 76, 60, "Reset", "weigh:", h: 28); b.TipTitle = "What counts"; b.Tip = new() { ("", $"Back to what counts for \u201c{FindRule.Wants[(int)q.Want].Name}\u201d") }; }
        // the headings
        var cols = Placed(v, w); t.Alt = "cols:open"; var where = Where(v, w, body); t.AltAt = where;
        var o = ColumnMenu.Ground(t, Overall, Pad + RowPad - 4, HeadY - 1, RingW + 8, "sort:", true, true, q.Sort == ""); o.Add(new Bx { X = 4, Y = 1, W = RingW, H = 18, Text = "Overall", Size = 13, Align = 0, Ink = q.Sort == "" ? White : Txt, Bold = q.Sort == "" });
        foreach (var c in cols) ColumnMenu.Heading(t, c, ColsX + c.X, HeadY, c.C.Key, q.Sort, 13, c.C.Key == OfFind.First);
        t.Add(new Bx { X = Pad, Y = RowsY - 1, W = inner, H = 1, Fill = Olr.Edge });

        float room = body - 2 - RowsY - 8;
        if (list.Count > 0)
        {
            // the rows: made only near what is in view, and those that stay as they are aren't made again
            float lh = list.Count < 4 ? Math.Min(room, list.Count * RowH) : room; var l = page.Add(new Bx { Key = "rows", X = x + 1 + Pad, Y = y + 1 + RowsY, W = inner + 8, H = lh, Mends = true });      // what stands under a short list is to be reached
            var says = list.Select(c => c.P.Id + "|" + Said(f, v, s, c, cols)).ToList();
            l.Add(new Bx { W = inner + 8, H = lh, Scrolls = true, Sig = "find " + n.At.Key, Rows = list.Count, RowH = RowH, Holds = TrainingPeople.Said(says), Row = i => Row(f, v, s, list[i], cols, i * RowH, inner) });
        }
        float under = list.Count * RowH; if (list.Count >= 4 || under + 92 > room) return;
        if (!f.FoundIn && list.Count == 0) { T(t, Pad, RowsY + room / 2 - 20, inner, Wait(f, "Reading what your scouts and the leagues have found\u2026"), 14, Soft, false, 0); return; }
        var g = t.Add(new Bx { X = Pad, Y = RowsY + under + 12, W = inner, H = 78, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); int free = f.ScoutsIn ? FindRule.Free(f) : 0; bool leagues = q.Leagues.Count > 0; float gr = inner - 2 - 16;
        if (f.TeamRef != null) { Fm(g, gr - 136, 21, 136, Do.Focus, f.TeamRef, "Send a Scout", true); gr -= 144; } if (leagues) { Button(g, gr - 126, 21, 126, "More Leagues", "open:leagues"); gr -= 134; }
        string one = n.At.One, more = leagues ? ", or look in more leagues" : "", send = free <= 0 ? leagues ? "Look in more leagues, or leave fewer players out." : "Leave fewer players out, or set a focus for your scouts." : $"{FindRule.Spare(free)}. Send {(free == 1 ? "them" : "one")} to look for {RecruitRule.Aone(one)}{more}.";
        T(g, 16, 15, gr - 16, list.Count == 0 ? "Nobody to show yet" : $"Only {list.Count} {(list.Count == 1 ? "player" : "players")} left", 15, White, true); T(g, 16, 40, gr - 16, Wide(send, 14) > gr - 16 ? send.Replace(more, "") : send, 14, Soft);
        // who was left out, and why: the best of them, where there is room
        float lo = under + 12 + 78 + 18; var gone = s.In.Where(c => (c.Out & q.Cuts) != 0).OrderByDescending(c => c.Total).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).Take((int)((room - lo - 30) / GoneH)).ToList(); if (gone.Count == 0) return;
        Head3(t, Pad, RowsY + lo, inner, "Left Out"); lo += 26; var words = FindRule.Cuts(f.Told, q.Way).ToList();
        foreach (var c in gone)
        {
            var b = t.Add(new Bx { X = Pad, Y = RowsY + lo, W = inner, H = GoneH }); const float m = GoneH / 2 - 1; T(b, RowPad, m - 11, RingW - 8, c.Total.ToString(Inv), 15.5f, Scale.Band(c.Total), true); float bx = RowPad + RingW + ColGap; b.Add(new Bx { X = bx, Y = m - 15, W = 30, H = 30, Face = c.P.P }); Name(b, bx + 58, m, 270, c.P, 14.5f, f);
            if (c.P.Now.Known) Stars(b, bx + 340, m, c.P.Now, c.P.Could); string why2 = string.Join(", ", words.Where(x => (c.Out & q.Cuts & x.Of) != 0).Select((x, i) => i == 0 ? x.Name : x.Name.ToLowerInvariant())); if (c.Out == Cut.Price && q.Way != DealWay.Loan) why2 = $"{FindRule.Cash(FindRule.Fee(c.P) - Math.Max(0, f.Purse.Transfer), f.Purse.Sign)} over your transfer budget";
            T(b, bx + 440, m - 10, inner - RowPad - bx - 440, Brief2(why2, inner - RowPad - bx - 440, 14), 14, Soft, false, 1); b.Add(new Bx { Y = GoneH - 1, W = inner, H = 1, Fill = Olr.Lifted }); lo += GoneH;
        }
    }
    private static readonly ListCol Overall = new() { Key = "overall", Name = "Overall", Tells = "All that counts, as set above. What isn\u2019t known counts as average" };
    internal static string Need(Need n) => n.Why != "" ? n.Why : n.State switch { 3 => "Needed most", 2 => "Needed", 1 => "Could be stronger", _ => "Well covered" };
    // Everything a row says, to know when it is another
    private static string Said(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, List<ColAt> cols)
    {
        var p = c.P; var (good, bad) = FindRule.Brief(c);
        return string.Join("|", p.P.Name, p.Club.Name, c.Total, p.Now.Key, p.Could.Key, c.Role.ToString("0.0", Inv), p.Score, p.ValueText, p.Wage, p.Free, Dear(p, f, v.Find), Math.Round(c.Known), string.Join(",", good), string.Join(",", bad), FindRule.FoundBy(p), string.Join(",", v.Find.W)) + "|" + string.Join("|", cols.Select(q => q.C.As == ColAs.Page ? q.C.Key : q.C.Key + Of(f, v, s, c, q.C)?.Text));
    }

    private static Bx Row(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, List<ColAt> cols, float y, float w)
    {
        const float m = 33; var p = c.P; var r = new Bx { Y = y, W = w, H = RowH, Do = "sel:" + p.Id, Pick = "sel:" + p.Id, Lit = true }; float x0 = RowPad + RingW + ColGap;
        Ring(r, RowPad, 10, 46, c.Total, 17, Made(s, c));
        foreach (var q in cols)
        {
            float x = x0 + q.X, cw = q.W;
            switch (q.C.Key)
            {
                case "name": r.Add(new Bx { X = x, Y = 10, W = 46, H = 46, Face = p.P }); Name(r, x + 58, 22, cw - 58, p, 15.5f, f); ClubOf(r, x + 58, 45, cw - 58, p); break;
                case "ability": if (p.Now.Known) Stars(r, x + Math.Max(0, (cw - 72) / 2), m, p.Now, p.Could); else Unknown(r, x, m, cw, 0); break;
                case "role": if (double.IsNaN(c.Role)) Unknown(r, x - 4, m, cw + 8, 0); else T(r, x, m - 11, cw, c.Role.ToString("0.0", Inv), 15.5f, RoleInk(c.Role), true, 0); break;
                case "score": Score(r, x, m, cw, p, 0); break;
                case "price":
                    string worth = Worth(p); if (worth == "") Unknown(r, x, m - 10, cw, 0); else { float z = 14.5f; while (z > 12 && Wide(worth, z, true) * 0.9f > cw) z -= 0.5f; T(r, x, m - 21, cw, worth, z, Dear(p, f, v.Find) ? Olr.BadText : White, true, 0); }
                    if (Pay(p, f) is { Length: > 0 } pay) T(r, x, m + 2, cw, $"{pay} {f.Purse.Per}".Trim(), 13, Soft, false, 0); break;
                default: RecruitCols.Cells(r, f, v, s.N, p, new List<ColAt> { new(q.C, x, cw) }, m); break;
            }
        }
        // why, and who found the player
        var (good, bad) = FindRule.Brief(c); const float ly = 62; float at = x0 + 58, end = w - RowPad; string by = FindRule.FoundBy(p); int comma = by.IndexOf(','); float bw = Wide(by, 13) + 3; if (comma > 0 && bw > (end - at) * 0.3f) { by = by.Substring(0, comma); bw = Wide(by, 13) + 3; }
        if (by != "") T(r, end - bw, ly, bw, by, 13, Soft, false, 1);
        Line(r, at, ly, end - bw - 20 - at, good.Select(x => ('+', x)).Concat(bad.Select(x => ('-', x))).Concat(c.Dim ? new[] { ('?', $"Only {c.Known:0}% known") } : Array.Empty<(char, string)>()));
        r.Add(new Bx { Y = RowH - 1, W = w, H = 1, Fill = Olr.Lifted });
        return r;
    }
    // The data score, or why there is none
    private static void Score(Bx r, float x, float m, float w, Prospect p, sbyte align)
    {
        if (p.HasData) { T(r, x, m - 11, w, p.Score.ToString(Inv), 15.5f, Scale.Band(p.Score), true, align); return; }
        var (s, why) = RecruitRule.ScoreCell(p); float z = 13; while (z > 11.5f && Wide(s, z) > w - 1) z -= 0.5f; var t = T(r, x, m - 9.5f, w, s, z, Mute, false, align); t.TipTitle = "No data score yet"; t.Tip = new() { ("", why) };
    }

    // ---- one of them -------------------------------------------------------------------------------------------------------------------------

    private static void Case(Bx page, Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c, float x, float y, float w, float h)
    {
        if (c == null) { Yours(page, f, s, x, y, w, h); return; }
        var p = c.P; var o = s.Best; var t = Panel(page, "case", x, y, w, h, null); const float px = 16, headH = 116; float iw = w - 2, inner = iw - 2 * px;
        Band(t, iw, headH); t.Add(new Bx { X = px, Y = 20, W = 76, H = 76, Face = p.P }); float nx = px + 76 + 14, nw = iw - px - 62 - 12 - nx;
        Name(t, nx, 26, nw, p, 19, f); ClubOf(t, nx, 50, nw, p);
        string age = double.IsNaN(p.Age) ? "" : $"{p.Age:0} years old", line = string.Join(", ", new[] { p.Free ? "" : p.League, age }.Where(q => q != "")); if (Wide(line, 13) > nw) line = age;
        T(t, nx, 62, nw, line, 13, Soft); string by = FindRule.FoundBy(p); int comma = by.IndexOf(','); if (comma > 0 && Wide(by, 13) > nw) by = by.Substring(0, comma); T(t, nx, 82, nw, by, 13, Soft);
        Ring(t, iw - px - 62, 27, 62, c.Total, 21, Made(s, c));

        // what is at the foot, and what is left for the reasons
        const float btn = 34; float foot = h - 2 - 14 - btn * 2 - 9 - 13; var rows = Beside(f, v, s, c); bool tall = h > 900; float rh = tall ? 31 : h < 760 ? 26 : 28, table = 27 + rows.Count * rh, box = 78, at = headH + 12, colw = (inner - 16) / 2;
        float room = foot - 10 - table - 10 - box - 12 - (at + 24);
        Bx H3(float hx, string q, uint ink) => t.Add(new Bx { X = hx, Y = at, W = colw, H = 20, Text = q.ToUpperInvariant(), Size = Olr.SubSize, Ink = ink, Bold = true, Narrow = true });
        H3(px, "For", Olr.GoodText); H3(px + colw + 16, "Against", Olr.BadText); at += 24; float most = 0;
        void Say(float bx, char sign, List<string> l, int max, string none)
        {
            float ry = 0; foreach (string q in l.Take(max)) { float rn = Needs(q, colw); if (ry + rn > room + 7) break; ry += Reason(t, bx, at + ry, colw, sign, q); }
            if (ry == 0) { T(t, bx, at, colw, none, 14, Soft); ry = 26; } most = Math.Max(most, ry);
        }
        Say(px, '+', c.For, 7, c.Read ? "Nothing yet" : "Being read"); Say(px + colw + 16, '-', c.Against, 6, !c.Read ? "Being read" : c.Dim ? "Too little known to say" : "Nothing found"); at += most + 6;

        // how much is known
        var k = t.Add(new Bx { X = px, Y = at, W = inner, H = box, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); bool known = !double.IsNaN(c.Known); bool send = known && c.Known < FindRule.Enough && p.Tag != null && !p.Ours; float kw = inner - 2 - 28 - (send ? 146 : 0);
        T(k, 14, 8, kw, known ? $"{c.Known:0}% known" : "Asking FM about this player", 14.5f, White, true); if (known) Known(k, 14, 34, kw, c.Known);
        string what = !known ? "" : c.Unknown.Count > 0 ? "Not known: " + string.Join(", ", c.Unknown) : p.Scouted ? "A scout is watching this player" : "Your scouts have answered everything that counts"; while (Wide(what, 13) > kw && what.LastIndexOf(", ", StringComparison.Ordinal) is > 0 and var cut) what = what.Substring(0, cut); if (Wide(what, 13) > kw) what = "Everything that counts is known";
        T(k, 14, 49, kw, what, 13, Soft); if (send) Fm(k, inner - 2 - 14 - 132, 21, 132, p.Scouted ? Do.StopScout : Do.Scout, p.Tag, p.Scouted ? "Stop Scouting" : "Send a Scout", !p.Scouted && c.Known < 60); at += box + 10;

        // beside our own first choice
        float mid = 112, side = (inner - mid) / 2; if (o != null) { T(t, px, at + 3, side - 8, p.Last, 13.5f, Soft, false, 1); T(t, px + side + mid + 8, at + 3, side - 8, o.Last, 13.5f, Soft); } at += 27;
        foreach (var r in rows) { var b = t.Add(new Bx { X = px, Y = at, W = inner, H = rh }); b.Add(new Bx { W = inner, H = 1, Fill = Olr.Lifted }); r.Left(b, 0, rh / 2, side - 8, 1); T(b, side, rh / 2 - 9.5f, mid, r.What, 13, Soft, false, 0); r.Right?.Invoke(b, side + mid + 8, rh / 2, side - 8, -1); at += rh; }

        // the attributes the role needs, where there is room for them
        if (foot - 10 - at > 74 && (p.More.In || p.Ours) && s.Keys.Length > 0) Keys(t, s, p, px, at + 12, inner, foot - 10 - at - 12);

        t.Add(new Bx { X = 0, Y = foot, W = iw, H = 1, Fill = Olr.Rule }); float bw = (inner - 9) / 2, by1 = foot + 13, by2 = by1 + btn + 9; bool no = v.Find.No(p.Id), with = v.Find.With.Contains(p.Id), full = v.Find.With.Count >= FindRule.MostWith;
        Fm(t, px, by1, bw, Do.Offer, p.Tag, "Make Offer", true); if (with || !full) Button(t, px + bw + 9, by1, bw, with ? "Remove from Compare" : "Add to Compare", "with:" + p.Id); else Button(t, px + bw + 9, by1, bw, "Compare Is Full", "tab:compare");
        Fm(t, px, by2, bw, p.Listed ? Do.OffShortlist : Do.Shortlist, p.Tag, p.Listed ? "Remove from Shortlist" : "Shortlist"); Button(t, px + bw + 9, by2, bw, no ? "Look Again" : "Not Interested", "no:" + p.Id);
    }

    private sealed class Duel { public string What = ""; public Action<Bx, float, float, float, sbyte> Left, Right; }
    private static List<Duel> Beside(Recruiting f, RecruitView v, FindRule.Seek s, FindRule.Case c)
    {
        var l = new List<Duel>(); var p = c.P; var o = s.Best;
        void Both(string what, Func<Prospect, bool, Action<Bx, float, float, float, sbyte>> of) => l.Add(new Duel { What = what, Left = of(p, false), Right = o == null ? null : of(o, true) });
        Action<Bx, float, float, float, sbyte> Text(string q, uint ink = Txt, bool bold = false, float size = 14) => (b, x, m, w, a) => { if (q == "") Unknown(b, x, m, w, a); else T(b, x, m - 10, w, q, size, ink, bold, a); };
        Both("Ability", (q, _) => (b, x, m, w, a) => { if (q.Now.Known) Stars(b, a > 0 ? x + w - 72 : x, m, q.Now, q.Could); else Unknown(b, x, m, w, a); });
        double mine = s.BestRole; Both("Role", (q, ours) => (ours ? mine : c.Role) is var r && double.IsNaN(r) ? Text("") : Text(r.ToString("0.0", Inv), RoleInk(r), true, 15));
        Both("Statistics", (q, _) => (b, x, m, w, a) => Score(b, x, m, w, q, a));
        Both("Value", (q, ours) => Text(Worth(q), !ours && Dear(q, f, v.Find) ? Olr.BadText : Txt)); Both("Wage", (q, _) => Text(Pay(q, f)));
        Both("Contract to", (q, _) => Text(q.Free ? "No contract" : q.End.Year > 0 ? q.End.Year.ToString(Inv) : ""));
        if ((f.Told & Told.Missed) != 0) Both("Missed injured", (q, _) => Text(double.IsNaN(q.More.Missed) ? "" : $"{q.More.Missed:0}%", q.More.Missed >= 20 ? Olr.BadText : Txt));
        return l;
    }
    // In two columns, each with the figure of our first choice after it
    private static void Keys(Bx t, FindRule.Seek s, Prospect p, float x, float y, float w, float h)
    {
        Head3(t, x, y, w, FindRule.Roles(s.N, s.V).With is { Name.Length: > 0 } r ? r.Name : "What the Position Needs"); const float rh = 24; float cw = (w - 24) / 2; int most = (int)((h - 24) / rh) * 2; var keys = s.Keys.Take(Math.Max(0, most)).ToArray(); int each = (keys.Length + 1) / 2;
        for (int i = 0; i < keys.Length; i++)
        {
            float cx = x + i / each * (cw + 24), cy = y + 26 + i % each * rh, m = rh / 2; bool sure = FindRule.Sure(p.More, keys[i], out double a), ours = s.Best != null && FindRule.Sure(s.Best.More, keys[i], out _); double b = double.NaN; if (ours) FindRule.Sure(s.Best.More, keys[i], out b);
            T(t, cx, cy + m - 10, cw - 66, keys[i], 13.5f, Olr.Second); T(t, cx + cw - 62, cy + m - 10.5f, 28, sure ? a.ToString("0", Inv) : "?", 14.5f, sure ? RoleInk(a) : Mute, true, 1); if (ours) T(t, cx + cw - 28, cy + m - 10, 28, b.ToString("0", Inv), 13.5f, Soft, false, 1);
        }
    }

    // Nobody chosen: our own there
    private static void Yours(Bx page, Recruiting f, FindRule.Seek s, float x, float y, float w, float h)
    {
        var t = Panel(page, "case", x, y, w, h, "Your Players"); float at = HeadH + 8, iw = w - 2 - 32; var l = RecruitRule.Here(s.N); if (l.Count == 0) { T(t, 16, at + 8, iw, "You have nobody in this position", 14, Soft); return; }
        for (int i = 0; i < l.Count && at + 46 < h - 8; i++, at += 46)
        {
            var b = t.Add(new Bx { X = 16, Y = at, W = iw, H = 46 }); T(b, 0, 13, 22, (i + 1).ToString(Inv), 14, Soft); b.Add(new Bx { X = 24, Y = 8, W = 30, H = 30, Face = l[i].P }); Name(b, 64, 23, iw - 64 - 90, l[i], 14.5f, f); Stars(b, iw - 72, 23, l[i].Now, l[i].Could, "Not known", 72); b.Add(new Bx { Y = 45, W = iw, H = 1, Fill = Olr.Lifted });
        }
    }
}
