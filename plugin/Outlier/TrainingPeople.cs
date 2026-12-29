using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// Training > Individual Training and Training > Development (owner 28 Dec 2026: 14:52 "Individual training needs to keep an easy way of praising/criticising the player's training",
// 14:56 "a proper development section would be nice"; drawing v2). FM's own buttons and drop-downs lie over what is drawn here (FmButton, Bare): FM's rules, choices and answers
internal static class TrainingPeople
{
    internal const float Left = 14, Top = 12, Gap = 12, RowH = 56, HeadsH = 26;

    // FM's own drop-downs, by the number of their templates
    internal static class Drop
    {
        internal const string Focus = "f1df2eefcd5970242b864a86179c4529", Role = "546f250eb26e3844592e110afeea6db5", Oop = "24bfa5ae0b69b714e814b375c7ed3a90", Intensity = "61a2f46c946446a4e831f8b0268f4dde";
    }

    // What is heard of a press on the rest of FM's own (FmButton.Chosen); FM's list of actions that its own Individual Training has behind "Actions"
    internal static class Tells { internal const string Trait = "a trait", Foot = "the weaker foot", Actions = "Actions"; }
    private const string Actions_ = "545340c490dfbbd4bbfad3331e116039";

    // ---- shared with the other pages ------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Rating(Bx p, float x, float mid, double r)
    {
        if (double.IsNaN(r) || r <= 0) { T(p, x, mid - 9.5f, 50, "-", 13.5f, Mute, false, 0); return; }
        uint c = Ratings.TrainingInk((float)r) ?? Soft; Pill(p, x, mid, 50, 22, r.ToString("0.00", Inv), c, 13, MatchDayPlan.Ink(c, Olr.OnFill));
    }

    private static readonly float[] Hand = { 4.6f, 8, 8, 1.8f, 9.1f, 2.2f, 9.7f, 3.2f, 9.6f, 4.4f, 9.2f, 6.6f, 13.5f, 6.6f, 14.5f, 7.1f, 14.8f, 8.3f, 13.6f, 13.6f, 13, 14.6f, 11.9f, 15, 4.6f, 15 }, Cuff = { 2, 8, 4.6f, 8, 4.6f, 15, 2, 15 };
    private static void Thumb(IPen d, bool up, uint ink) { float[] Of(float[] xy) { if (up) return xy; var o = (float[])xy.Clone(); for (int i = 1; i < o.Length; i += 2) o[i] = 17 - o[i]; return o; } d.Path(Of(Cuff), ink, 1, 1.5f, true); d.Path(Of(Hand), ink, 1, 1.5f, true); }

    // Praise or criticise a player's training: FM's own button, under ours
    internal static void Judge(Bx p, float x, float y, TrainMan m, bool praise, string words = null)
    {
        float w = words == null ? 32 : Wide(words, 13) + 44, h = 30; var b = p.Add(new Bx { X = x, Y = y, W = w, H = h, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4, TipTitle = praise ? "Praise training" : "Criticise training", Tip = new() { ("Player", m.P.Name) } });
        b.Add(new Bx { X = words == null ? 6.5f : 10, Y = praise ? 5 : 6, W = 17, H = 17, Sig = praise ? "up" : "down", Draw = d => Thumb(d, praise, Txt) }); if (words != null) T(b, 34, 4.5f, w - 38, words, 13);
        if (m.Src != null) b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Id = praise ? TrainingPlan.Act.Praise : TrainingPlan.Act.Warn, On = m.Src, Text = praise ? "Praise" : "Criticise", Bare = true } });
    }

    // One of FM's drop-downs: what is chosen, as FM says it
    private static readonly string NoWork = TrainingRule.Level(0);
    internal static void Choose(Bx p, float x, float y, float w, TrainMan m, string drop, string s, TrainFacts f, float h = 30)
    {
        string said = s; if (s == NoWork && Wide(s, 12) > w - 32) s = "No pitch or gym";
        var b = TrainingPlan.Field(p, x, y, w, h, s == "" ? "-" : s, null, false, s is "" or "None" ? Soft : Txt, Wide(s, 13) <= w - 34 ? 13 : 12); if (m.Src == null) return;
        b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Own = drop, On = m.Src, Text = said, Key = $"{m.Id} {said}", Bare = true, With = new[] { ("team", f.Team), ("human", ClubHuman), ("judge", ClubJudge) } } });
    }
    // One of FM's actions with choices of its own, under a field that says how it stands
    private static void Choose(Bx p, float x, float y, float w, TrainMan m, uint act, string told, string s, bool on, float h = 30)
    {
        var b = TrainingPlan.Field(p, x, y, w, h, s, null, false, on ? Txt : Soft, Wide(s, 13) <= w - 34 ? 13 : 12);
        if (m.Src != null) b.Add(new Bx { X = -1, Y = -1, W = w, H = h, Act = new FmAct { Id = act, On = m.Src, Text = told, Key = $"{m.Id} {s}", Told = told, Bare = true, With = new[] { ("human", ClubHuman), ("judge", ClubJudge) } } });
    }
    internal static object ClubHuman, ClubJudge;           // FM's values of the manager and of who judges the players: set by TrainingPages

    internal static void Move(Bx p, float x, float mid, bool up) => p.Add(new Bx { X = x, Y = mid - 4, W = 9, H = 8, Sig = up ? "up" : "down", Draw = d => d.Area(up ? new[] { 4.5f, 0, 9, 7.5f, 0, 7.5f } : new[] { 0, 0.5f, 9, 0.5f, 4.5f, 8 }, up ? Olr.Good : Olr.Bad, 1) });
    // Changes one after the other, as many as there is room for; the rest as a number, all of them under the mouse
    internal static void Changes(Bx p, float x, float mid, float w, List<TrainChange> all, bool known)
    {
        if (all.Count == 0) { T(p, x, mid - 9.5f, w, known ? "No change" : "", 13, Mute); return; }
        float at = 0; for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; float nw = Wide(c.Name, 13) + 4, more = i < all.Count - 1 ? 34 : 0; if (at + 14 + nw + more > w && i > 0) { T(p, x + at, mid - 9.5f, 40, $"+{all.Count - i}", 13, Soft); break; }
            Move(p, x + at, mid, c.Up); T(p, x + at + 14, mid - 9.5f, Math.Min(nw, w - at - 14), c.Name, 13); at += 14 + nw + 12;
        }
        p.Add(new Bx { X = x, Y = mid - 14, W = w, H = 28, TipTitle = "Attribute changes", Tip = all.Select(c => (c.Name, (c.Up ? "Up" : "Down") + (double.IsNaN(c.Value) ? "" : $", now {c.Value:0}"))).ToList() });
    }

    // flag: his country's, between FM's mark of a player and the name (owner 29 Dec 2026 19:04: "Can we add nationality flags here too, next to the player's name"); its place is kept for
    // one that isn't known, so the names stay in one line
    internal static void Who(Bx r, TrainMan m, float x, float w, float h, float face = 38, bool flag = false)
    {
        float mid = m.Status == "" ? h / 2 : h / 2 - 8, by = flag ? FlagW : 0; Player(r, x, mid, w, m.P, 0, 13.5f, true, lead: by);
        if (flag && m.Nation.Is) r.Add(new Bx { X = x + FaceIcon + 5, Y = mid - 9, W = 18, H = 18, Badge = m.Nation, TipTitle = m.Nation.Name, Tip = new() { ("", "Nationality") } });
        x += by; w -= by; if (m.Status != "") T(r, x + FaceIcon + 5, h / 2 + 3, w - FaceIcon - 6, m.Status, SizeFor(m.Status, w - FaceIcon - 10) is var ss && ss > 12 ? 12 : ss, Soft);
    }
    private const float FlagW = 24;
    private static void Faced(Bx r, TrainMan m, float w, float h) { r.Add(new Bx { X = 10, Y = h / 2 - 19, W = 38, H = 38, Face = m.P }); Who(r, m, 56, w - 56, h, flag: true); }
    // Where he plays: one size in every row, and on two lines where one hasn't the room (three positions)
    internal static void Place(Bx r, float x, float mid, float w, string s)
    {
        if (Wide(s, 13) <= w) { T(r, x, mid - 9.5f, w, s, 13, Txt); return; }
        var (one, two) = TrainingRule.Two(s.Replace(" (", "\u00A0("), q => Wide(q.Replace('\u00A0', ' '), 13) <= w); one = one.Replace('\u00A0', ' '); two = two.Replace('\u00A0', ' ');
        T(r, x, mid - 18.5f, w, one, SizeFor(one, w), Txt); T(r, x, mid - 0.5f, w, two, SizeFor(two, w), Txt);
    }

    // What the rows of a list say, as one number: only then are they made again
    internal static ulong Said(IEnumerable<string> all) { ulong n = 14695981039346656037; foreach (string s in all) foreach (char c in s + "\n") n = (n ^ c) * 1099511628211; return n; }
    private static string Row(TrainMan m) => string.Join("|", m.Id, m.Src != null, m.P.Name, m.Status, m.Position, m.Nation.Name, m.Rating.ToString("0.00", Inv), Ratings.TrainingInk((float)m.Rating), m.Focus, m.Role, m.Intensity, string.Join(",", m.Recent.Select(c => c.Name + c.Up)), m.RecentIn, m.Age, m.Now.Key, m.Then.Key, string.Join(",", m.Changes.Select(c => c.Name + c.Up + c.Value)), m.Line.Count, m.ReportIn, m.Report, TrainingRule.Working(m), m.Happiness, m.Injury, m.LevelNo, m.Auto, m.Words, m.Condition, m.Choices.Count);

    internal static List<TrainMan> Men(TrainFacts f, TrainLook l) => TrainingRule.Sorted(f.Men.Where(m => TrainingRule.In(m, l.Filter)), l.Sort);
    internal static TrainMan Chosen(List<TrainMan> men, string id) => men.Find(m => m.Id == id) ?? men.FirstOrDefault();

    // What the rows of Individual Training say of it: a player's details come with the press on his row, and his row hasn't changed for that
    private static string Brief(TrainMan m) => string.Join("|", m.Id, m.Src != null, m.P.Name, m.Status, m.Position, m.Nation.Name, m.Rating.ToString("0.00", Inv), Ratings.TrainingInk((float)m.Rating), m.Focus, m.Role, m.Intensity, string.Join(",", m.Recent.Select(c => c.Name + c.Up + c.Value)), m.RecentIn);

    internal static void Rows(Bx t, string key, float y, float w, float h, float rh, List<TrainMan> men, Func<TrainMan, Bx, bool> fill, bool pick, Func<TrainMan, string> says = null, int turn = 0, TrainMan to = null)
    {
        t.Add(new Bx
        {
            X = 0, Y = y, W = w, H = h, Scrolls = true, Sig = key, Rows = men.Count, RowH = rh, Holds = Said(men.Select(says ?? Row)), Turn = turn, To = to == null ? 0 : TrainingRule.Into(men.IndexOf(to), men.Count, rh, h),
            Row = i => { var m = men[i]; var r = new Bx { X = 0, Y = i * rh, W = w - 8, H = rh, Pick = pick ? "man:" + m.Id : null, Do = pick ? "man:" + m.Id : null }; Hair(r, 0, rh - 1, w - 8); fill(m, r); return r; },
        });
    }

    // A column's name; a press sorts by it
    private static void Name(Bx t, float x, float y, float w, string s, string sort, TrainLook l)
    {
        bool on = sort != null && l.Sort == sort; t.Add(new Bx { X = x, Y = y, W = w, H = 18, Text = s, Size = 12, Ink = on ? White : Mute, Bold = on, Do = sort == null ? null : "sort:" + (on ? "" : sort), Lit = sort != null });
    }
    private static float Filters(Bx t, float right, TrainFacts f, TrainLook l)
    {
        string s = TrainingRule.Lines.First(z => z.Key == l.Filter).Name; TrainingPlan.Field(t, right - 140, 5, 140, 27, s, "filter", l.Menu == "filter"); return right - 148;
    }
    private static Bx Menu(TrainFacts f, TrainLook l, float w, float h, float right) =>
        l.Menu == "filter" ? MatchGrid.Lists(w, h, right - 140, Top + 35, 160, TrainingRule.Lines.Select(z => z.Name).ToList(), Array.FindIndex(TrainingRule.Lines, z => z.Key == l.Filter), "filter:") : null;

    // ---- Individual Training ---------------------------------------------------------------------------------------------------------------------------------------------------

    internal static Bx Individual(TrainFacts f, TrainLook l, float w, float h)
    {
        const float side = 646; float lw = w - 2 * Left - Gap - side, ph = h - 2 * Top; var page = new Bx { W = w, H = h }; var men = Men(f, l); var on = Chosen(men, l.Man); page.Pick = on == null ? "" : "man:" + on.Id;
        var t = page.Add(new Bx { Key = "people", X = Left, Y = Top, W = lw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Individual Training");
        float right = Filters(t, lw - 2 - 12, f, l); if (l.Said != "") T(t, 230, 9, right - 470, TrainingPlan.Fitted(l.Said, right - 474), 13, Olr.Amber); RecruitDraw.Button(t, right - 206, 5, 206, "Ask Assistant to assign all", "assign", h: 27);
        // name, position, rating, recent change, praise, focus, role, intensity ("Normal Intensity" was cut at 116)
        var c = RecruitDraw.Columns(lw - 2 - 8 - 14, 10, -1, 138, 58, 132, 76, 186, 214, 148); float hy = HeadH + 5;
        foreach (var (i, s, sort) in new[] { (0, "Player", "name"), (1, "Position", (string)null), (2, "Rating", "rating"), (3, "Recent Change", null), (4, "Praise", null), (5, "Individual Focus", null), (6, "IP Role", null), (7, "Intensity", null) }) Name(t, i == 0 ? 12 : c[i].X, hy, c[i].W, s, sort, l);
        if (men.Count == 0) { T(t, 16, HeadH + HeadsH + 16, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute); }
        else Rows(t, "individual " + l.Filter + l.Sort, HeadH + HeadsH, lw - 2, ph - 2 - HeadH - HeadsH, RowH, men, (m, r) =>
        {
            Faced(r, m, c[0].W, RowH); Place(r, c[1].X, RowH / 2, c[1].W, m.Position); Rating(r, c[2].X, RowH / 2, m.Rating); Changes(r, c[3].X, RowH / 2, c[3].W, m.Recent, m.RecentIn);
            Judge(r, c[4].X, 13, m, true); Judge(r, c[4].X + 38, 13, m, false); Choose(r, c[5].X, 13, c[5].W, m, Drop.Focus, m.Focus, f); Choose(r, c[6].X, 13, c[6].W, m, Drop.Role, m.Role, f); Choose(r, c[7].X, 13, c[7].W, m, Drop.Intensity, m.Intensity, f); return true;
        }, true, Brief, l.Turn, on);
        if (on != null) Detail(page, f, l, on, w - Left - side, side, ph);
        if (Menu(f, l, w, h, Left + lw - 2 - 12) is { } menu) page.Add(menu); return page;
    }
    private static float SizeFor(string s, float w) => Wide(s, 13) <= w ? 13 : Wide(s, 12) <= w ? 12 : Wide(s, 11) <= w ? 11 : 10;

    private static float Top_(Bx t, TrainMan m, float side, string sub, bool both)
    {
        t.Add(new Bx { W = side - 2, H = 92, Fill = Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = side - 2, H = 80, Fill = Bar }); t.Add(new Bx { X = 18, Y = 15, W = 62, H = 62, Face = m.P }); float right = side - 2 - 16;
        if (both) { float cw = Wide("Criticise", 13) + 44; Judge(t, right - cw, 31, m, false, "Criticise"); right -= cw + 8; } float pw = Wide("Praise", 13) + 44; Judge(t, right - pw, 31, m, true, "Praise"); right -= pw + 12;
        Player(t, 94, 36, right - 94, m.P, 0, 19, true, White); T(t, 94 + FaceIcon + 5, 52, right - 116, TrainingPlan.Fitted(sub, right - 120), 13, Soft); return 92;
    }
    private static float Fact(Bx t, float x, float y, string name, string s, uint ink = Txt) { float w = Math.Max(Wide(name, 12), Wide(s, 13.5f, true)) + 6; T(t, x, y, w, name, 12, Soft); T(t, x, y + 19, w, s, 13.5f, ink, true); return x + w + 22; }

    private static void Detail(Bx page, TrainFacts f, TrainLook l, TrainMan m, float x, float side, float ph)
    {
        var t = page.Add(new Bx { Key = "one", X = x, Y = Top, W = side, H = ph, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); string age = double.IsNaN(m.Age) ? "" : $"{m.Age:0} years old, "; float y = Top_(t, m, side, m.Tells != "" ? m.Tells : age + m.Position, true) + 12;
        float cw = (side - 2 - 32 - 16) / 2, dy = y; int k = 0; foreach (var (name, drop, s) in new[] { ("Individual Focus", Drop.Focus, m.Focus), ("IP Role", Drop.Role, m.Role), ("OOP Role", Drop.Oop, m.Oop), ("Intensity", Drop.Intensity, m.Intensity) }) { float cx = 16 + k % 2 * (cw + 16); y = dy + k++ / 2 * 58; T(t, cx, y, cw, name, 12, Soft); Choose(t, cx, y + 20, cw, m, drop, s, f); }
        // FM's own page had these behind "Actions" (after 0.49.0, owner 28 Dec 2026 22:02: "There's also nowhere to select trait training."). The caption says whether it is learned or unlearned
        y = dy + k / 2 * 58; string learns = TrainingRule.Learns(m); const float aw = 104; float fw = cw - aw - 10;
        T(t, 16, y, cw, learns == "" ? "Trait Training" : "Trait Training: " + learns, 12, Soft); Choose(t, 16, y + 20, cw, m, TrainingPlan.Act.Trait, Tells.Trait, m.Trait != "" ? m.Trait : m.DetailIn ? "None" : "-", m.Trait != "");
        T(t, 32 + cw, y, fw, "Weaker Foot", 12, Soft); Choose(t, 32 + cw, y + 20, fw, m, TrainingPlan.Act.Foot, Tells.Foot, m.Foot ? "In training" : m.DetailIn ? "Not trained" : "-", m.Foot);
        if (m.Src != null) t.Add(new Bx { X = 32 + cw + fw + 10, Y = y + 20, W = aw, H = 30, Act = new FmAct { On = m.Src, Text = "Actions", Key = m.Id + " ", Told = Tells.Actions, Groups = Actions_ } });
        y += 64; Hair(t, 16, y, side - 34); y += 10; T(t, 16, y, 104, "Training Rating", 12, Soft); Rating(t, 16, y + 30, m.Rating); float fx = 134;
        foreach (var (name, s) in new[] { ("Current Ability", m.Now), ("Potential Ability", m.Then) }) { T(t, fx, y, 104, name, 12, Soft); if (s.Known) t.Add(new Bx { X = fx, Y = y + 22, W = 72, H = 16, Stars = s }); else T(t, fx, y + 19, 90, "-", 13, Mute); fx += 114; }
        if (m.Happiness != "") fx = Fact(t, fx, y, "Happiness", TrainingPlan.Fitted(m.Happiness, side - fx - 120, 13)); if (!double.IsNaN(m.Condition) && fx < side - 100) Fact(t, fx, y, "Condition", $"{m.Condition:0}%", Scale.Band((int)m.Condition));
        y += 50; Hair(t, 16, y, side - 34); y += 10; bool report = l.Tab == "report", traits = l.Tab == "traits"; float tx = 16;
        foreach (var (name, key) in new[] { ("Attributes", ""), ("Coach Report", "report"), ("Traits", "traits") }) tx = RecruitDraw.Choice(t, tx, y, name, l.Tab == key, "tab:" + key);
        if (!report && !traits && m.Trained.Count > 0) { const string s = "Trained by the individual focus"; float sw = Wide(s, 12) + 6; t.Add(new Bx { X = side - 18 - sw - 11, Y = y + 7, W = 3, H = 14, Fill = Olr.Accent }); T(t, side - 18 - sw, y + 6, sw, s, 12, Soft); }
        y += 38; if (report) Report(t, m, y, side, ph); else if (traits) Traits(t, m, y, side, ph); else Attributes(t, m, y, side, ph);
    }

    // The traits the player has, and the one being learned or unlearned
    private static void Traits(Bx t, TrainMan m, float y, float side, float ph)
    {
        if (m.Traits.Count == 0 && m.Trait == "") { T(t, 16, y + 6, side - 40, m.DetailIn ? "No traits yet" : "Reading\u2026", 13, Mute); return; }
        string learns = TrainingRule.Learns(m); foreach (string s in learns == "Learning" ? m.Traits.Prepend(m.Trait) : m.Traits)
        {
            if (y + 31 > ph - 6) return; bool on = s == m.Trait; if (on) t.Add(new Bx { X = 16, Y = y, W = 3, H = 30, Fill = Olr.Accent }); T(t, 26, y + 5.5f, side - 160, s, 13.5f, Txt, on);
            if (on) T(t, side - 18 - 100, y + 6, 100, learns, 13, Soft, false, 1); y += 31; Hair(t, 16, y - 1, side - 34);
        }
    }

    private static void Report(Bx t, TrainMan m, float y, float side, float ph)
    {
        if (m.Pros.Count + m.Cons.Count == 0) { T(t, 16, y + 6, side - 40, m.DetailIn ? "No coach report yet" : "Reading\u2026", 13, Mute); return; }
        foreach (var (name, all, good) in new[] { ("Pros", m.Pros, true), ("Cons", m.Cons, false) })
        {
            if (all.Count == 0) continue; T(t, 16, y, 200, name, Olr.SubSize, good ? Olr.GoodText : Olr.BadText, true); y += 25;
            foreach (string s in all) { float th = TrainingPlan.Lines(s, side - 66, 13) * 18.5f + 2; if (y + th > ph - 10) return; t.Add(new Bx { X = 18, Y = y + 6, W = 6, H = 6, Fill = good ? Olr.Good : Olr.Bad, Round = 3 }); t.Add(new Bx { X = 34, Y = y, W = side - 66, H = th, Text = s, Size = 13, Ink = Txt, Wrap = true }); y += th + 7; }
            y += 8;
        }
    }

    private static void Attributes(Bx t, TrainMan m, float y, float side, float ph)
    {
        if (m.Attrs.All(a => a.All.Count == 0)) { T(t, 16, y + 6, side - 40, m.DetailIn ? "FM gave no attributes" : "Reading\u2026", 13, Mute); return; }
        // three columns; a further group goes under the shortest
        float cw = (side - 2 - 32 - 32) / 3; var at = new[] { y, y, y }; int longest = Math.Max(1, m.Attrs.Max(a => a.All.Count)); float rh = Math.Clamp((float)Math.Floor((ph - y - 12 - 26) / longest), 19, 27); int put = 0;
        foreach (var g in m.Attrs.Where(a => a.All.Count > 0))
        {
            int c = put < 3 ? put : Array.IndexOf(at, at.Min()); put++; float x = 16 + c * (cw + 16); float yy = at[c] + (at[c] > y ? 10 : 0); if (yy + 26 + g.All.Count * rh > ph) { int best = Array.IndexOf(at, at.Min()); if (at[best] + 36 + g.All.Count * rh > ph) rh = 19; }
            T(t, x, yy, cw, g.Name, Olr.SubSize, Head, true); yy += 25;
            foreach (var a in g.All)
            {
                if (yy + rh > ph - 2) break; bool on = m.Trained.Contains(a.Name); if (on) { t.Add(new Bx { X = x - 4, Y = yy, W = cw + 6, H = rh - 1, Fill = Olr.Picked, Round = 2 }); t.Add(new Bx { X = x - 4, Y = yy, W = 3, H = rh - 1, Fill = Olr.Accent }); }
                bool moved = a.Move != 0 && !double.IsNaN(a.Move); float nw = cw - (moved ? 48 : 34); T(t, x + 5, yy + (rh - 19) / 2, nw, a.Name, SizeFor(a.Name, nw - 6), Txt); if (moved) Move(t, x + cw - 40, yy + rh / 2, a.Move > 0);
                T(t, x + cw - 28, yy + (rh - 19) / 2, 26, double.IsNaN(a.Value) ? "-" : a.Value.ToString("0", Inv), 13.5f, double.IsNaN(a.Value) ? Mute : Scale.Attr((float)a.Value), true, 1); yy += rh;
            }
            at[c] = yy;
        }
    }

    // ---- Development -----------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static uint LineInk(TrainMan m) { if (m.Line.Count < 2) return Olr.Mute; double d = m.Line[^1].Y - m.Line[0].Y; return Math.Abs(d) < 1e-6 ? Olr.Mute : d > 0 ? Olr.Good : Olr.Bad; }
    private static void Line(Bx p, float x, float y, float w, float h, TrainMan m, bool large)
    {
        if (m.Line.Count < 2) { T(p, x, y + h / 2 - 9.5f, w, m.ReportIn ? large ? "FM has no line for this player yet" : "-" : "", 13, Mute); return; }
        double x0 = m.Line.Min(q => q.X), x1 = m.Line.Max(q => q.X), y0 = m.Line.Min(q => q.Y), y1 = m.Line.Max(q => q.Y); float pad = large ? 12 : 5; bool flat = y1 - y0 < 1e-6; var xy = new float[m.Line.Count * 2];
        for (int i = 0; i < m.Line.Count; i++) { xy[2 * i] = pad + (float)((m.Line[i].X - x0) / Math.Max(1e-6, x1 - x0)) * (w - 2 * pad); xy[2 * i + 1] = flat ? h / 2 : h - pad - (float)((m.Line[i].Y - y0) / (y1 - y0)) * (h - 2 * pad); }
        uint ink = LineInk(m); p.Add(new Bx { X = x, Y = y, W = w, H = h, Sig = "line " + string.Join(",", xy.Select(v => v.ToString("0", Inv))) + ink, Draw = d =>
        {
            if (large) { for (int i = 0; i < 5; i++) d.Rect(0, i * (h - 1) / 4, w, 1, Line_, 0.07f); var under = new List<float>(xy) { xy[^2], h, xy[0], h }; d.Area(under.ToArray(), ink, 0.14f); }
            d.Path(xy, ink, 1, large ? 3 : 2); if (large) for (int i = 0; i < xy.Length; i += 2) d.Disc(xy[i], xy[i + 1], 3.5f, White, 1); else d.Disc(xy[^2], xy[^1], 2.6f, White, 1);
        } });
    }
    private const uint Line_ = Olr.Text;

    internal static Bx Development(TrainFacts f, TrainLook l, float w, float h)
    {
        const float side = 596; float lw = w - 2 * Left - Gap - side, ph = h - 2 * Top; var page = new Bx { W = w, H = h }; var men = Men(f, l); var on = Chosen(men, l.Man); page.Pick = on == null ? "" : "man:" + on.Id;
        var t = page.Add(new Bx { Key = "people", X = Left, Y = Top, W = lw, H = ph, Fill = Tile, Edge = Edge, Round = 8 }); Band(t, lw - 2, HeadH); RecruitDraw.Head2(t, 16, 7.5f, "Development"); float right = Filters(t, lw - 2 - 12, f, l) - 14;
        if (men.Count > 0 && men.All(m => m.ReportIn))
        {
            int up = men.Count(m => TrainingRule.Way(m) > 0), down = men.Count(m => TrainingRule.Way(m) < 0);
            foreach (var (n, s, way) in new[] { (down, "declined", -1), (men.Count - up - down, "no change", 0), (up, "improved", 1) }) { string q = $"{n} {s}"; float qw = Wide(q, 13) + 4; T(t, right - qw, 9, qw, q, 13, Txt); right -= qw; if (way != 0) { Move(t, right - 13, 19, way > 0); right -= 13; } right -= 18; }
        }
        // name, age, position, stars, stars, line, changes, focus, whether it works
        var c = RecruitDraw.Columns(lw - 2 - 8 - 14, 12, -1, 34, 138, 80, 80, 150, -0.95f, 152, 108); float hy = HeadH + 5;
        foreach (var (i, s, sort) in new[] { (0, "Player", "name"), (1, "Age", "age"), (2, "Position", (string)null), (3, "Current", null), (4, "Potential", null), (5, "Ability", null), (6, "Attribute Changes", "change"), (7, "Individual Focus", null), (8, "Focus Attributes", null) }) Name(t, i == 0 ? 12 : c[i].X, hy, c[i].W, s, sort, l);
        // our reading and not a verdict of FM's: said where it is pointed at
        t.Add(new Bx { X = c[8].X, Y = HeadH, W = c[8].W, H = HeadsH, TipTitle = "Focus Attributes", Tip = new() { ("Outlier's reading", "Not FM's"), ("Improving", "One the focus trains has gone up"), ("Declining", "One the focus trains has gone down"), ("No change yet", "None of them has changed") } });
        if (men.Count == 0) T(t, 16, HeadH + HeadsH + 16, 500, f.MenIn ? "No players here" : "Reading your players\u2026", 14, Mute);
        else Rows(t, "development " + l.Filter + l.Sort, HeadH + HeadsH, lw - 2, ph - 2 - HeadH - HeadsH, RowH, men, (m, r) =>
        {
            const float mid = RowH / 2; Faced(r, m, c[0].W, RowH); T(r, c[1].X, mid - 9.5f, c[1].W, double.IsNaN(m.Age) ? "-" : m.Age.ToString("0", Inv), 13); Place(r, c[2].X, mid, c[2].W, m.Position);
            foreach (var (i, s) in new[] { (3, m.Now), (4, m.Then) }) if (s.Known) r.Add(new Bx { X = c[i].X, Y = mid - 8, W = 72, H = 16, Stars = s }); else T(r, c[i].X, mid - 9.5f, 40, "-", 13, Mute);
            Line(r, c[5].X, 7, c[5].W, RowH - 14, m, false); Changes(r, c[6].X, mid, c[6].W, m.Changes, m.ReportIn); T(r, c[7].X, mid - 9.5f, c[7].W, m.Focus == "" ? "-" : m.Focus, SizeFor(m.Focus, c[7].W), m.Focus is "" or "None" ? Soft : Txt);
            string work = TrainingRule.Working(m); T(r, c[8].X, mid - 9.5f, c[8].W, work == "" ? "-" : work, 13, TrainingRule.WorkInk(work)); return true;
        }, true);
        if (on != null) Progress(page, f, l, on, w - Left - side, side, ph);
        if (Menu(f, l, w, h, Left + lw - 2 - 12) is { } menu) page.Add(menu); return page;
    }

    private static void Progress(Bx page, TrainFacts f, TrainLook l, TrainMan m, float x, float side, float ph)
    {
        var t = page.Add(new Bx { Key = "one", X = x, Y = Top, W = side, H = ph, Fill = Tile, Edge = Edge, Round = 8, Clip = true }); float iw = side - 2 - 32, y = Top_(t, m, side, (double.IsNaN(m.Age) ? "" : $"{m.Age:0} years old, ") + m.Position, false);
        void Title(string s) { t.Add(new Bx { Y = y, W = side - 2, H = 34, Fill = Bar }); Hair(t, 0, y, side - 2, 0.12f); RecruitDraw.Head2(t, 16, y + 5.5f, s); }
        Title("Ability"); float sx = side - 2 - 16; foreach (var (s, name) in new[] { (m.Then, "potential"), (m.Now, "now") }) if (s.Known) { float nw = Wide(name, 12.5f) + 4; T(t, sx - nw, y + 8, nw, name, 12.5f, Soft); t.Add(new Bx { X = sx - nw - 78, Y = y + 9, W = 72, H = 16, Stars = s }); sx -= nw + 96; }
        y += 34 + 12; float gh = Math.Clamp(ph - 560, 130, 230); Line(t, 16, y, iw, gh, m, true); y += gh + 12;
        Title("Attribute Changes"); y += 34; int most = Math.Max(2, (int)((ph - y - 34 - 4 * 32 - 60) / 31));
        if (m.Changes.Count == 0) { T(t, 16, y + 8, iw, m.ReportIn ? "No change" : "Reading\u2026", 13, Mute); y += 36; }
        foreach (var c in m.Changes.Take(most))
        {
            T(t, 16, y + 6, 170, c.Name, 13.5f); Move(t, 196, y + 15.5f, c.Up); if (m.Trained.Contains(c.Name)) T(t, 214, y + 6, iw - 250, "Trained by the individual focus", 13, Soft);
            T(t, 16 + iw - 40, y + 6, 40, double.IsNaN(c.Value) ? "" : c.Value.ToString("0", Inv), 14, double.IsNaN(c.Value) ? Txt : Scale.Attr((float)c.Value), true, 1); y += 31; Hair(t, 16, y - 1, iw);
        }
        y += 6; Title("Training"); y += 34 + 2; string work = TrainingRule.Working(m);
        foreach (var (name, s, more) in new[] { ("Individual Focus", m.Focus == "" ? "-" : m.Focus, work), ("Role", m.Role == "" ? "-" : m.Role, ""), ("Mentoring", m.Mentor == "" ? "No group" : m.Mentor, "") })
        { T(t, 16, y + 6, 170, name, 13.5f, Soft); float vw = Wide(s, 13.5f) + 4; T(t, 196, y + 6, vw, s, 13.5f); if (more != "") T(t, 196 + vw + 10, y + 6, 160, more, 13.5f, TrainingRule.WorkInk(more)); y += 31; Hair(t, 16, y - 1, iw); }
        T(t, 16, y + 6, 170, "Training Rating", 13.5f, Soft); Rating(t, 196, y + 15.5f, m.Rating); y += 40; RecruitDraw.Button(t, 16, y, 150, "Change Focus", "focus:" + m.Id, h: 31); if (m.Src != null) RecruitDraw.Button(t, 176, y, 190, "Full Progress Report", "report:" + m.Id, h: 31);
    }
}
