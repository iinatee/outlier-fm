using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;
using static Outlier.MatchStage;

namespace Outlier;

// Where everything beside the pitch stands on Tactics in a match, as drawn (Fm Skin/screens/matchday-overhaul/v3, drawing 7): who is on, who sits on the bench,
// and at the right whom to change, what is at work and who stands out on the other side. In the menus' units. The row over it with the tactic and the page's two
// tabs, the pitch and the bar under it are FM's own, in the same tiles (MatchShape): they are what FM drags players and changes a formation in.
internal static class MatchShapePlan
{
    internal const float SideW = 420, MinW = 1000, NeedH = 640; private const float Head = 25, WorthH = 72;
    internal static readonly string[] Parts = { "eleven", "bench", "worth", "work", "them" };

    internal static bool Fits(float w, float h) => w >= MinW && h >= NeedH;
    internal static bool Wide(float w) => w >= 1560;
    internal static float Main(float w) => Wide(w) ? w - SideW - Gap : w;

    // How high a row of either list is: as drawn while there is room, closer with a bench of a friendly's length. The bench stands in two columns
    internal static (float Eleven, float Bench, int Down) Rows(ShapeFacts f, float h)
    {
        int a = Math.Max(11, ShapeRule.Eleven(f).Count), b = Math.Max(5, (ShapeRule.Bench(f).Count + 1) / 2); float room = h - Gap - 2 * (HeadH + 2) - Head - 12, top = Math.Min(33.5f, room / (a + b * 0.95f));
        return (top, Math.Min(38, (room - top * a) / b), b);
    }
    private static float ElevenH(ShapeFacts f, float h) => HeadH + 2 + Head + Math.Max(11, ShapeRule.Eleven(f).Count) * Rows(f, h).Eleven + 6;

    internal static Bx Build(ShapeFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h }; foreach (string k in Parts) if (Part(f, k, w, h) is { } t) page.Add(t); return page;
    }
    internal static Bx Part(ShapeFacts f, string key, float w, float h) => key switch { "eleven" => Eleven(f, w, h), "bench" => Bench(f, w, h), _ when !Wide(w) => null, "worth" => Worth(f, w, h), "work" => Work(f, w, h), _ => Them(f, w, h) };
    // a tile by itself, to be put into the page or changed in it
    private static Bx Tile(string key, float x, float y, float w, float h, string title) { var page = new Bx { Kids = new() }; return TileAt(page, key, x, y, w, h, title); }

    // ---- the two lists ------------------------------------------------------------------------------------------------------------------------------------------

    private const float RoleX = 84, RoleW = 76, FaceX = 260, NameX = 296, CondX = 505, MarkX = 655, BodyX = 730;

    // Where the field of a man's role stands on the page: FM's own list of roles is opened there
    internal static (float X, float Y, float W, float H)? RoleAt(ShapeFacts f, int no, bool with, float w, float h)
    {
        int i = ShapeRule.Eleven(f).FindIndex(m => m.No == no); if (i < 0) return null;
        var (rh, _, _) = Rows(f, h); float high = Math.Min(28, rh - 4); return (1 + RoleX + (with ? 0 : RoleW + 6), 1 + HeadH + Head + i * rh + rh / 2 - high / 2, RoleW, high);
    }
    // Whose row is at a place on the page: one on the pitch (Bench false) or on the bench
    internal static (ShapeMan Man, bool Bench)? RowAt(ShapeFacts f, float x, float y, float w, float h)
    {
        float main = Main(w); if (x < 0 || x > main) return null;
        var (rh, bh, down) = Rows(f, h); var l = ShapeRule.Eleven(f); float top = 1 + HeadH + Head; int i = (int)MathF.Floor((y - top) / rh); if (y >= top && i < l.Count) return (l[i], false);
        var b = ShapeRule.Bench(f); top = ElevenH(f, h) + Gap + 1 + HeadH + 3; i = (int)MathF.Floor((y - top) / bh); if (y < top || i >= down) return null; if (x > main / 2) i += down;
        return i < b.Count ? (b[i], true) : null;
    }

    // Whom he changes with, as long as there is room for the name
    private static string Swapped(string how, ShapeMan with, string alone, float room) => with == null ? alone : new[] { how + with.M.Says, how + Brief(with.M.Says) }.FirstOrDefault(s => Sheet.Wide(s, 11.5f, true) <= room) ?? alone;

    private static Bx Eleven(ShapeFacts f, float w, float h)
    {
        w = Main(w); var (rh, _, _) = Rows(f, h); var l = ShapeRule.Eleven(f); const string title = "On the pitch"; var t = Tile("eleven", 0, 0, w, ElevenH(f, h), title); float iw = w - 2, SaysX = iw > 1150 ? 985 : 860; var picked = f.Picked >= 0 ? f.Of(f.Picked) : null; bool choose = picked is { On: false };
        HomePlan.Aside(t, w, title, l.Count == 0 ? "" : choose ? $"Press who goes off for {picked.M.Says}" : picked != null ? $"{picked.M.Says} goes off" : "Press a player for the match behind the rating"); if (l.Count == 0) { T(t, 16, HeadH + 10, 300, f.Known ? "" : "Reading the team", 14, Mute); return t; }
        foreach (var (x, hw, s) in new[] { (16f, 60f, "Position"), (RoleX, 90f, "Roles"), (FaceX, 100f, "Player"), (CondX, 90f, "Condition"), (MarkX, 60f, "Rating"), (BodyX, 110f, "Body language"), (SaysX, 200f, "What stands out") }) T(t, x, HeadH + 5, Math.Min(hw, iw - x - 6), s, 12.5f, Mute);
        var all = ShapeRule.All(f); var swaps = ShapeRule.Changes(f); float md = rh / 2;
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var q = m.M; var sw = swaps.FirstOrDefault(s => s.Off == m); bool off = sw.Off != null, fits = choose && ShapeRule.Fits(picked, m); string id = m.No.ToString(Inv);
            var r = Row(t, HeadH + Head + i * rh, iw, rh, i, off || picked == m ? 0xF0686Bu : fits ? 0x2FBF71u : null, choose ? $"swap:{m.No}:{picked.No}" : "man:" + q.Id); Pill(r, 14, md, 58, Math.Min(23, rh - 5), Pos(q), Spots.Colour(q.Pos), 12.5f);
            // with one phase on FM's pitch its table can change only that one's roles
            float high = Math.Min(28, rh - 4); if (m.With != "") Picker(r, RoleX, md, RoleW, high, m.With, f.RolesWith ? "role:1:" + id : null, f.RolesWith); if (m.Without != "") Picker(r, RoleX + RoleW + 6, md, RoleW, high, m.Without, f.RolesWithout ? "role:0:" + id : null, f.RolesWithout);
            float face = Math.Min(28, rh - 3); r.Add(new Bx { X = FaceX, Y = md - face / 2, W = face, H = face, Face = q.P }); r.Add(new Bx { X = NameX, Y = md - 11, W = FaceIcon, H = 22, Icon = q.P });
            var marks = MatchNowPlan.Marks(q); float room = CondX - NameX - 21 - 10 - marks.Sum(k => k.W + 4), z = 14.5f; string name = q.Says; if (Sheet.Wide(name, 10.5f, true) > room) name = Brief(name); while (z > 9 && Sheet.Wide(name, z, true) > room) z -= 0.5f; float nw = Math.Min(room, Sheet.Wide(name, z, true));
            T(r, NameX + 21, md - z * 0.72f, nw + 3, name, z, White, true); float nx = NameX + 27 + nw; foreach (var k in marks) { k.X = nx; k.Y = md - k.H / 2; r.Add(k); nx += k.W + 4; }
            Fitness(r, CondX, md, q.Fit, id + "f"); T(r, MarkX, md - 11, 44, q.Rating > 0 ? q.Rating.ToString("0.0", Inv) : "-", 15.5f, q.Rating > 0 ? RatingInk(q.Rating) : Mute, true, 0).Live = id + "r"; Mood(r, BodyX, rh, SaysX - BodyX - 10, 14, q);
            var (st, bad) = ShapeRule.Stands(q, all); if (st == "") st = ShapeRule.Fms(m, f); if (off) { st = Swapped("Off for ", sw.On, "Goes off", iw - SaysX - 14); bad = true; } float sr = iw - SaysX - 14; st = ShapeRule.Within(st, sr, 12); ReportPlan.Fit(r, SaysX, md - 10, sr, st == "" ? "-" : st, 14, off ? 0xFF9A9Du : bad ? Amber : st == "" ? Mute : Txt);
        }
        return t;
    }

    private static Bx Bench(ShapeFacts f, float w, float h)
    {
        w = Main(w); var (_, br, down) = Rows(f, h); float y = ElevenH(f, h) + Gap, iw = w - 2, cw = iw / 2, md = br / 2; var bench = ShapeRule.Bench(f); const string title = "On the bench"; var t = Tile("bench", 0, y, w, h - y, title); var picked = f.Picked >= 0 ? f.Of(f.Picked) : null; bool choose = picked is { On: true };
        string left = f.Subs < 0 ? "" : f.Subs == 0 ? "No changes left" : $"{f.Subs} {(f.Subs == 1 ? "change" : "changes")}{(f.Stops < 0 ? "" : $" and {f.Stops} {(f.Stops == 1 ? "stoppage" : "stoppages")}")} left"; if (bench.Count == 0) { HomePlan.Aside(t, w, title, left); return t; }
        HomePlan.Aside(t, w, title, choose ? $"Press who comes on for {picked.M.Says}" : picked != null ? $"{picked.M.Says} comes on" : f.Subs == 0 ? left : "Drag one onto a player to bring them on" + (left == "" ? "" : ". " + left));
        var swaps = ShapeRule.Changes(f);
        for (int i = 0; i < bench.Count && i < 2 * down; i++)
        {
            var m = bench[i]; var q = m.M; var sw = swaps.FirstOrDefault(s => s.On == m); bool on = sw.On != null, fits = choose && !m.Out && ShapeRule.Fits(m, picked); string id = m.No.ToString(Inv); var r = t.Add(new Bx { X = i / down * cw, Y = HeadH + 3 + i % down * br, W = cw, H = br, Do = choose ? $"swap:{picked.No}:{id}" : "man:" + q.Id, Lit = true });
            if (on || fits || picked == m) { r.Fill = 0x2FBF71; r.FillA = 0.2f; } else if (i % down % 2 == 0) { r.Fill = White; r.FillA = 0.022f; } if (i >= down) r.Add(new Bx { W = 1, H = br, Fill = Line, FillA = 0.1f });
            float fd = Math.Min(28, br - 3); r.Add(new Bx { X = 14, Y = md - fd / 2, W = fd, H = fd, Face = q.P }); float nr = q.Hurt ? 128 : 146; Name(r, 50, md - 10, nr, q, 14); if (q.Hurt) ReportPlan.Cross(r, 180, md - 7, 14, Amber); Fitness(r, 200, md, q.Fit, id + "f");
            bool rated = m.Season > 0; T(r, 338, md - 10, 44, rated ? m.Season.ToString("0.00", Inv) : "-", 14, rated ? RatingInk(m.Season) : Mute, true, 1); var (st, bad) = on ? (Swapped("On for ", sw.Off, "Comes on", cw - 408), false) : m.Out ? ("Can't play", true) : q.Hurt ? ("Carries a knock", true) : (m.Plays, false);
            ReportPlan.Fit(r, 398, md - 9.5f, cw - 408, ShapeRule.Within(st, cw - 408, 11), 13.5f, on ? 0x6FE0A2u : bad ? Amber : Soft, on);
        }
        return t;
    }

    // ---- at the right: whom to change, what is at work, how they are --------------------------------------------------------------------------------------------

    private static int Changes(ShapeFacts f, float h) => Math.Clamp(ShapeRule.Worth(f, h < 690 ? 2 : 3).Count, 1, 3);
    private static float WorthTile(ShapeFacts f, float h) => HeadH + Changes(f, h) * WorthH + 2;
    private const float WorkH = HeadH + 3 * 36 + 6;

    private static Bx Worth(ShapeFacts f, float w, float h)
    {
        float iw = SideW - 2; var l = ShapeRule.Worth(f, h < 690 ? 2 : 3); var t = Tile("worth", w - SideW, 0, SideW, WorthTile(f, h), "Worth a change"); if (l.Count == 0) { T(t, 16, HeadH + WorthH / 2 - 10, iw - 32, !f.Known ? "" : f.Subs == 0 ? "No changes left" : f.Men.Find(m => m.On && m.M.Hurt) is { } hurt ? $"{hurt.M.Says} is hurt, and nobody on the bench can come on" : "Nobody asks to come off", 14, Soft); return t; }
        for (int i = 0; i < l.Count; i++)
        {
            var q = l[i]; var r = t.Add(new Bx { Y = HeadH + i * WorthH, W = iw, H = WorthH }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); HomePlan.Ringed(r, 12, 15, 42, q.Off.M.P, 0xF0686B, 2); Name(r, 60, 16, 106, q.Off.M, 14); ReportPlan.Fit(r, 60, 37, 106, ShapeRule.Within(ShapeRule.Why(q.Off), 106, 11), 12.5f, Soft);
            r.Add(new Bx { X = 168, Y = WorthH / 2 - 6, W = 16, H = 12, Sig = ">", Draw = z => { z.Line(0, 6, 14, 6, Soft, 1, 1.6f); z.Path(new[] { 9f, 1.5f, 14f, 6f, 9f, 10.5f }, Soft, 1, 1.6f); } });
            HomePlan.Ringed(r, 187, 15, 42, q.On.M.P, 0x2FBF71, 2); Name(r, 235, 16, 105, q.On.M, 14); ReportPlan.Fit(r, 235, 37, 105, ShapeRule.Offer(q.On, q.Off), 12.5f, Soft); if (q.Waits) T(r, iw - 74, WorthH / 2 - 9.5f, 62, "Waiting", 13.5f, 0x6FE0A2, true, 0); else MatchDayPlan.Press(r, iw - 76, WorthH / 2 - 16, 62, 32, "Swap", $"swap:{q.Off.No}:{q.On.No}", true);
        }
        return t;
    }

    private static Bx Work(ShapeFacts f, float w, float h)
    {
        var t = Tile("work", w - SideW, WorthTile(f, h) + Gap, SideW, WorkH, "At work now"); if (!f.Known) return t; const float at = 120; float iw = SideW - 2, room = iw - at - 16; int i = 0; var (tweaks, more) = Listed(f.Tweaks, room, 12); if (more > 0) tweaks += $", {more} more"; if (tweaks == "") tweaks = f.TweakN > 0 ? $"{f.TweakN} at work" : "None";
        foreach (var (what, v) in new[] { ("Mentality", f.Mentality + (f.Bolder > 0 ? ", bolder than at kick-off" : f.Bolder < 0 ? ", calmer than at kick-off" : "")), ("Tweaks", tweaks), ("Last shout", f.Shout == "" ? "None" : f.Shout) })
        { if (i > 0) Hair(t, 14, HeadH + 2 + i * 36, iw - 28, 0.09f); T(t, 16, HeadH + 10 + i * 36, 100, what, 14, Soft); ReportPlan.Fit(t, at, HeadH + 9.5f + i++ * 36, room, ShapeRule.Within(v, room, 11), 14.5f, White, true); }
        return t;
    }

    private static Bx Them(ShapeFacts f, float w, float h)
    {
        float y = WorthTile(f, h) + WorkH + 2 * Gap, iw = SideW - 2, high = h - y; var side = f.Match?.Of(!f.Home); string title = side?.Short is { Length: > 0 } s ? s + " now" : "The other side now"; var t = Tile("them", w - SideW, y, SideW, high, title); HomePlan.Aside(t, SideW, title, side?.Shape ?? ""); var l = ShapeRule.Theirs(f); var all = ShapeRule.All(f); float rh = Math.Min(58, (high - 2 - HeadH - 50) / Math.Max(1, l.Count)), md = rh / 2;
        for (int i = 0; i < l.Count; i++)
        {
            var m = l[i]; var r = t.Add(new Bx { Y = HeadH + i * rh, W = iw, H = rh, Do = "man:" + m.Id, Lit = true }); if (i > 0) Hair(r, 0, 0, iw, 0.09f); float d = Math.Min(30, rh - 4); r.Add(new Bx { X = 14, Y = md - d / 2, W = d, H = d, Face = m.P }); Name(r, 54, md - 10, 140, m, 14); string st = ShapeRule.Within(ShapeRule.Stands(m, all).Text, iw - 254, 11);
            ReportPlan.Fit(r, 196, md - 9.5f, iw - 254, st == "" ? Pos(m) : st, 13.5f, Soft, false, 1); T(r, iw - 52, md - 11, 40, m.Rating.ToString("0.0", Inv), 15.5f, RatingInk(m.Rating), true, 1).Live = m.Id + "r";
        }
        MatchDayPlan.Press(t, 14, high - 45, iw - 28, 32, "Opposition instructions", "opp", false); return t;
    }

    // ---- colours --------------------------------------------------------------------------------------------------------------------------------------------------

    internal static uint FitInk(double v) => double.IsNaN(v) ? Mute : v >= 90 ? 0x17CF7Au : v >= 80 ? 0x46B84Bu : v >= 71 ? 0x93C23Au : v >= 64 ? 0xE8C22Eu : v >= 55 ? 0xF19A2Bu : 0xE8564Eu;
    // How he looks, in a row as high as that: on one line, else whole on two ("Struggling to meet personal expectations")
    internal static void Mood(Bx r, float x, float high, float w, float size, NowMan q)
    {
        string s = q.Mood == "" ? "-" : q.Mood; uint ink = q.Mood == "" ? Mute : MoodInk(q.MoodLevel); float md = high / 2; float fit = w / 1.05f; bool One(float least) => Sheet.Wide(s, least, false) <= fit;      // a long line comes out a little wider than reckoned
        float z = size - 1.5f; while (z > 8.5f && (ReportPlan.Lines(s, z, w) > 2 || ReportPlan.High(2, z) > high)) z -= 0.5f;
        // two lines in a low row are too small to read: rather one, a little smaller than the rest ("Seemed calm coming onto the pitch"), and where that has no room its word alone
        // (0.22.0: "Looks motivated and wants to make a difference" in letters of 10 among those of 14)
        if (z < 11 && !One(11.5f)) { s = Brief(s); z = 0; }
        if (One(size - 2) || z < 11 && One(Math.Max(z + 0.5f, 10)) || z < 9) { float o = size; while (o > 9 && !One(o)) o -= 0.25f; T(r, x, md - size * 0.72f + (size - o) * 0.7f, w, s, o, ink); return; }
        float h = ReportPlan.High(ReportPlan.Lines(s, z, w), z);
        r.Add(new Bx { X = x, Y = md - h / 2, W = w, H = h, Text = s, Size = z, Ink = ink, Wrap = true, Mid = true });
    }
    // The word that says it: "Calm" of "Seemed calm coming onto the pitch", "Struggling" of "Struggling to meet personal expectations"
    internal static string Brief(string s)
    {
        var l = s.Split(' ', StringSplitOptions.RemoveEmptyEntries); if (l.Length < 3) return s; int i = l[0] is "Seemed" or "Seems" or "Looks" or "Looking" or "Is" or "Appears" ? 1 : 0; if (l[i] is "very" or "a" && i + 2 < l.Length) i++;
        return char.ToUpperInvariant(l[i][0]) + l[i][1..].TrimEnd(',', '.');
    }
    // FM's words for how he looks, in its colours: from good to bad its numbers go down (matchdata.py; 12 and 13 are Normal and Calm)
    internal static uint MoodInk(int level) => level < 0 || level is 12 or 13 ? MatchNowPlan.Soft : level > 13 ? 0x2FC47Au : level >= 8 ? 0xF0A03Au : 0xE8664Fu;

    // The names that have the room at a size to be read, and how many are left over
    internal static (string Text, int More) Listed(IReadOnlyList<string> l, float w, float size)
    {
        for (int n = l.Count; n > 0; n--) { string s = string.Join(", ", l.Take(n)); if (n == 1 || Sheet.Wide(s, size, true) * 1.03f <= w - (n < l.Count ? 78 : 0)) return (s, l.Count - n); }
        return ("", 0);
    }
}
