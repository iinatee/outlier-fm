using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.RecruitDraw;
using static Outlier.Sheet;
using static Outlier.StaffOffersRule;

namespace Outlier;

// Staff > Staff Recruitment > offers (drawing screens/staff-offers/v1, "Build it as drawn", 28 Dec 2026 04:40): FM's three departments side by side, each job
// with its staff, offers and places and what it comes to if all sign, the offers under their job; the chosen person and those who have the job now at the
// right; other clubs' offers for our staff at the foot. Boxes only (StaffOffersTests.cs); StaffOffersRule.cs has what follows from what.
internal static class StaffOffersPlan
{
    internal const float MinW = RecruitDraw.MinW, MinH = RecruitDraw.MinH;
    private const float RightW = 520, JobH = 56, OfferH = 52, LowRow = 46, HeadLine = 44, Labels = 22, FigW = 43, VerdictW = 86, Slim = 12;
    private const int LowRows = 3;

    internal sealed class Look
    {
        public Func<StaffMan, Bx> Card; public Func<StaffMan, bool> Bare;      // the pop-up of one of the staff; that FM knows nothing of them
        public AnswerDesk Desk;                                                // for the answers (FmAct)
    }

    private static uint Ink(Tone t) => t switch { Tone.Many => Olr.Bad, Tone.Few => Olr.Amber, Tone.Enough => Olr.Good, _ => Soft };

    internal static Bx Build(StaffOffersFacts f, Look l, float w, float h)
    {
        l ??= new Look();
        var page = new Bx { W = w, H = h, Pick = "staff:" + f.Chosen };
        Strip(page, f, w);
        float y = Top + StripH + Space, body = h - y - Top, lw = w - Left * 2 - RightW - Space;
        float low = HeadLine + (f.Leaving.Count == 0 ? 40 : 6 + LowRow * Math.Min(LowRows, f.Leaving.Count)) + 4, high = body - low - Space, cw = (float)Math.Floor((lw - Space * 2) / 3);
        for (int i = 0; i < 3; i++) Dept(page, f, l, i < f.Depts.Count ? f.Depts[i] : new StaffDept { Name = Names[i] }, Left + i * (cw + Space), y, i == 2 ? lw - 2 * (cw + Space) : cw, high);
        Leaving(page, f, l, Left, y + high + Space, lw, low);
        var job = f.Jobs.FirstOrDefault(j => j.Offers.Exists(o => o.Key == f.Chosen));
        if (job != null) One(page, l, job, job.Offers.Find(o => o.Key == f.Chosen), Left + lw + Space, y, RightW, body); else None(page, f, Left + lw + Space, y, RightW, body);
        return page;
    }

    private static void Strip(Bx page, StaffOffersFacts f, float w)
    {
        var t = page.Add(new Bx { Key = "money", X = Left, Y = Top, W = w - Left * 2, H = StripH, Fill = Tile, Edge = Edge, Round = 8 }); float x = 16;
        // room: what the words after a value may take at the most
        void Say(string label, string value, string more = "", uint ink = Txt, float room = 1000)
        {
            if (value == "") return;
            if (more != "" && Wide(more, 13) > room) more = "";
            float vw = Wide(value, 16, true) + 4, mw = more == "" ? 0 : Wide(more, 13) + 4, lw = Wide(label, 12.5f) + 4;
            T(t, x, 8, Math.Max(lw, vw + mw + 8), label, 12.5f, Soft); T(t, x, 27, vw, value, 16, ink, true); if (more != "") T(t, x + vw + 6, 29, mw, more, 13, Soft);
            x += Math.Max(lw, vw + (mw > 0 ? mw + 8 : 0)) + 42;
        }
        float right = t.W - 2 - 14;
        if (f.ClubRef != null) { RecruitDraw.Fm(t, right - 150, 11, 150, Do.Budgets, f.ClubRef, "Adjust Budgets"); right -= 158; }
        Button(t, right - 130, 11, 130, "Find Staff", "go:search"); right -= 130;
        if (!f.Read) { T(t, 16, 19, 300, "Reading your offers\u2026", 13, Mute); return; }
        var jobs = f.Jobs.ToList(); int offers = jobs.Sum(j => j.Out), ask = f.Offers.Count(o => o.Answer);
        var many = jobs.Where(j => j.Over > 0).ToList(); var few = jobs.Where(j => j.Over < 0).ToList();
        Say("Offers out", offers == 0 ? "None" : N(offers), Answers(ask));
        Say("Too many", many.Count == 0 ? "None" : N(many.Sum(j => j.Over)), many.Count == 0 ? "" : many.Count == 1 ? many[0].Title : $"in {many.Count} jobs", many.Count > 0 ? Olr.Bad : Txt, 190);
        Say("Short", few.Count == 0 ? "None" : N(few.Sum(j => -j.Over)), few.Count == 0 ? "" : few.Count == 1 ? few[0].Title : $"in {few.Count} jobs", few.Count > 0 ? Olr.Amber : Txt, 190);
        Say("Wages left", f.Wages, f.After == "" || offers == 0 ? "" : $"{f.After} {IfAll(offers)}");
        if (offers > 0) Say("Compensation", f.Cost);
        if (f.Leaving.Count > 0) Say("Offers for your staff", N(f.Leaving.Count(m => !m.Man.Over)), Answers(f.Leaving.Count(m => m.Man.Answer)));
        const string fms = "FM\u2019s staff offers"; if (x < right - 16 - Wide(fms, 13) - 6) Words(t, right - 16, 18, fms, "fm");
    }

    // ---- one department ------------------------------------------------------------------------------------------------------------------------

    private static void Dept(Bx page, StaffOffersFacts f, Look l, StaffDept d, float x, float y, float w, float h)
    {
        var t = Panel(page, d.Name, x, y, w, h, d.Name); float iw = w - 2 - Pad * 2;
        if (d.Jobs.Count == 0) { T(t, Pad, HeadLine + 8, iw, f.Read ? "FM gave no answer here" : "Reading your staff\u2026", 13.5f, Mute); return; }
        var set = d.Jobs.Where(j => j.Known).ToList(); int n = d.Jobs.Sum(j => j.Out);
        if (set.Count > 0) T(t, Pad + iw - 240, 9, 240, $"{set.Sum(j => j.Staff)} of {set.Sum(j => j.Places)} places filled{(n == 0 ? "" : n == 1 ? ", 1 offer" : $", {n} offers")}", 13, Soft, false, 1);
        float top = HeadLine + Labels, room = h - 2 - top - 6, need = d.Jobs.Count * JobH + d.Jobs.Sum(j => j.Offers.Count) * (OfferH + 5);
        bool scrolls = need > room; if (scrolls) iw -= Slim;
        float[] c = { iw - VerdictW + 6 - 3 * FigW, iw - VerdictW + 6 - 2 * FigW, iw - VerdictW + 6 - FigW };
        Label(t, Pad, HeadLine + 1, 100, "Job"); string[] heads = { "Staff", "Offers", "Places" }; for (int i = 0; i < 3; i++) Label(t, Pad + c[i], HeadLine + 1, FigW, heads[i], 0);
        Label(t, Pad + iw - 80, HeadLine + 1, 80, "If all sign", 1);
        var to = t; float at = top, px = Pad;
        if (scrolls) { to = t.Add(new Bx { X = Pad, Y = top, W = iw + Slim, H = room, Scrolls = true, Sig = d.Name }); at = 0; px = 0; }
        float more = scrolls ? 0 : Math.Clamp((room - need) / d.Jobs.Count, 0, 18);
        foreach (var j in d.Jobs)
        {
            to.Add(new Bx { X = px, Y = at, W = iw, H = 1, Fill = Olr.Rule }); at += more / 2;
            Job(to, j, px, at, iw, c); at += JobH;
            foreach (var o in j.Offers) { Offer(to, l, j, o, px, at, iw); at += OfferH + 5; }
            at += more / 2;
        }
    }

    private static void Job(Bx t, StaffJob j, float x, float y, float w, float[] c)
    {
        var (word, tone) = Says(j); bool calm = j.Over == 0 && j.Out == 0;
        float size = Full(j.Title, 14.5f, !calm) <= c[0] - 4 ? 14.5f : 13;
        T(t, x, y + 9, c[0] - 4, Fits(j.Title, c[0] - 4, size, !calm), size, calm ? Txt : White, !calm);
        void Fig(int i, string v, uint k, bool b) => T(t, x + c[i], y + 9, FigW, v, 14.5f, k, b, 0);
        Fig(0, j.Known || j.Count > 0 ? N(j.Staff) : "-", Txt, false); Fig(1, N(j.Out), j.Out > 0 ? Accented : Mute, j.Out > 0); Fig(2, j.Known ? N(j.Places) : "-", j.Known ? Txt : Mute, false);
        T(t, x + w - VerdictW, y + 9, VerdictW, word, 14, Ink(tone), !calm, 1);
        // a mark a place: filled, an offer, empty; past the last place in red
        int all = Math.Max(j.Places, j.Staff + j.Out); if (all == 0) return;
        float gap = all > 40 ? 1 : 4, mw = Math.Min(22, (w - gap * (all - 1)) / all); if (mw < 2) return;
        for (int i = 0; i < all; i++)
        {
            bool there = i < j.Staff, offer = !there && i < j.Staff + j.Out, past = j.Known && i >= j.Places;
            t.Add(new Bx { X = x + i * (mw + gap), Y = y + 36, W = mw, H = 8, Round = 2, Fill = past ? Olr.Bad : there ? Olr.Dim : offer ? Accented : Olr.Well, Edge = there || offer || past ? null : Olr.EdgeStrong });
        }
    }

    private static void Offer(Bx t, Look l, StaffJob j, StaffMan o, float x, float y, float w)
    {
        var r = t.Add(new Bx { X = x, Y = y, W = w, H = OfferH - 2, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6, Do = "staff:" + o.Key, Pick = "staff:" + o.Key, Lit = true });
        const float bw = 74; bool done = o.Over && o.Given == ""; float tx = 54, tw = w - 2 - tx - 10 - (done ? 0 : bw * 2 + 6 + 8);
        r.Add(new Bx { X = 8, Y = 5, W = 38, H = 38, Face = o.P }); Man(r, l, tx, 15, tw, o, 0, 14, true, White);
        string pay = Pay(o.Job == j.Title ? "" : o.Job, o.Wage, tw);
        string said = done || o.Answer ? o.D.Status : pay; if (said == "") said = pay;
        T(r, tx, 25, tw, Fits(said, tw, 13, o.Answer), 13, o.Answer ? Amber : done ? Mute : Soft, o.Answer);
        if (!done) Two(r, l, o, w - 2 - 8 - bw * 2 - 6, 8, bw, 6, 32, "Change", "Withdraw", false);
    }

    // FM's two buttons for a contract offered to one of the staff
    // "Coach, £6K p/w"; where that is too long the wage goes without its "p/w", then the job is cut, never the sum
    internal static string Pay(string job, string wage, float w)
    {
        if (job == "" || wage == "") return job + wage;
        string s = $"{job}, {wage}"; if (Full(s, 13) <= w) return s;
        int gap = wage.IndexOf(' '); if (gap > 0) wage = wage[..gap];
        s = $"{job}, {wage}"; return Full(s, 13) <= w ? s : $"{Fits(job, w - Full($", {wage}", 13), 13)}, {wage}";
    }

    private static void Two(Bx p, Look l, StaffMan o, float x, float y, float w, float gap, float h, string change, string withdraw, bool main)
    {
        if (o.Given != "") { Given(p, x + w + gap, y, w, o.Given, h); return; }
        if (o.Tag == null || o.Over) return;
        p.Add(new Bx { X = x, Y = y, W = w, H = h, Act = new FmAct { Id = Do.ChangeContract, On = o.Tag, Text = change, Main = main } });
        p.Add(new Bx { X = x + w + gap, Y = y, W = w, H = h, Act = new FmAct { Id = Do.WithdrawContract, On = o.Tag, Text = withdraw, Key = $"{o.D.Id} {o.D.Ref}".Trim(), Offer = o.D.Id, Desk = l.Desk } });
    }

    // ---- other clubs' offers for our staff ---------------------------------------------------------------------------------------------------------

    private static void Leaving(Bx page, StaffOffersFacts f, Look l, float x, float y, float w, float h)
    {
        var t = Panel(page, "leaving", x, y, w, h, "Offers for Your Staff", null, f.Leaving.Count == 0 ? -1 : f.Leaving.Count); float iw = w - 2 - Pad * 2, at = HeadLine + 2, px = Pad; var to = t;
        if (f.Leaving.Count == 0) { T(t, Pad, at + 6, iw, f.Read ? "No other club has made an offer for your staff." : "Reading your offers\u2026", 13.5f, f.Read ? Soft : Mute); return; }
        if (f.Leaving.Count > LowRows) { to = t.Add(new Bx { X = Pad, Y = at, W = iw, H = LowRow * LowRows, Scrolls = true, Sig = "leaving" }); iw -= Slim; at = 0; px = 0; }
        foreach (var (m, j) in f.Leaving)
        {
            float mid = at + LowRow / 2, bx = px + iw - 90 * 3 - 12, end = bx - px - 14; var d = m.D;
            // the last column takes what is left
            Man(to, l, px, mid, 212, m, 34, 14, true, White); float js = Full(m.Job, 13.5f) <= 172 ? 13.5f : 12; T(to, px + 218, mid - 9.5f, 172, Fits(m.Job, 172, js), js, Soft); ClubAt(to, px + 396, mid, 150, d.Club);
            T(to, px + 552, mid - 9.5f, 160, d.Fee == "" ? "" : Fits($"Compensation {d.Fee}", 160, 13.5f), 13.5f, Txt);
            var (word, tone) = j == null || m.Over ? ("", Tone.None) : Says(j, 1);
            if (word != "") { float lw = Wide("If they leave: ", 13.5f) + 4; T(to, px + 720, mid - 9.5f, lw, "If they leave:", 13.5f, Soft); T(to, px + 720 + lw, mid - 9.5f, 82, word, 13.5f, Ink(tone), true); }
            T(to, px + 894, mid - 9.5f, end - 894, Fits(d.Status, end - 894, 13.5f, m.Answer), 13.5f, m.Answer ? Amber : m.Over ? Mute : Txt, m.Answer);
            if (!m.Over || m.Given != "")
            {
                void Cell_(int i, string cell, string text, bool main = false)
                {
                    if (d.Tag == null) return;
                    if (d.Reply != Reply.None) { if (ReplyBy(cell, d) == d.Reply) Given(to, bx + i * 96, mid - 16, 90, m.Given, 32); return; }
                    bool? can = cell == Cell.Accept ? d.CanAccept : cell == Cell.End ? d.CanEnd : d.CanTalk;
                    to.Add(new Bx { X = bx + i * 96, Y = mid - 16, W = 90, H = 32, Act = new FmAct { Cell = cell, On = d.Tag, Key = $"{d.Id} {d.Ref}".Trim(), Offer = d.Id, After = RecruitRule.Word(ReplyBy(cell, d), d.In), Can = can, Text = text, Main = main, Desk = l.Desk } });
                }
                Cell_(0, Cell.Accept, "Accept", true); Cell_(1, Cell.Open, "Negotiate"); Cell_(2, Cell.End, "Reject");
            }
            at += LowRow;
        }
    }

    // ---- the chosen one ------------------------------------------------------------------------------------------------------------------------------

    private static void None(Bx page, StaffOffersFacts f, float x, float y, float w, float h)
    {
        var t = Panel(page, "one", x, y, w, h, null); float iw = w - 2 - Pad * 2;
        if (!f.Read) { T(t, Pad, 16, iw, "Reading your offers\u2026", 13.5f, Mute); return; }
        T(t, Pad, 16, iw, "You have no offers out for staff.", 15, White, true);
        var few = f.Jobs.Where(j => j.Over < 0).ToList(); float at = 52; if (few.Count == 0) return;
        Head3(t, Pad, at, iw, "Short"); at += 26;
        foreach (var j in few) { if (at + 30 > h - 14) break; Pair(t, Pad, at, iw, j.Title, Says(j).Text, Olr.Amber, 30, 0.7f); at += 30; }
    }

    private static void One(Bx page, Look l, StaffJob j, StaffMan o, float x, float y, float w, float h)
    {
        var t = Panel(page, "one", x, y, w, h, null); float px = Pad, iw = w - 2 - px * 2, foot = h - 2 - 12 - 34; var d = o.D;
        t.Add(new Bx { X = px, Y = 14, W = 60, H = 60, Face = o.P }); Man(t, l, px + 72, 26, iw - 72, o, 0, 18, true, White);
        // (a club is only said to be none once FM has said the rest of the person)
        string age = o.Age == "" ? "" : $"{o.Age} years old", club = o.Club.Is ? o.Club.Name : o.Age == "" ? "" : "free agent", who = age == "" ? club : club == "" ? age : $"{age}, {club}";
        T(t, px + 72, 45, iw - 72, Fits(who, iw - 72, 13.5f), 13.5f, Soft);
        float at = 86, half = (iw - 24) / 2;
        // as wide as the job is long, so that it stands whole ("Head of Youth Development"); the two beside it are short
        float wide = Math.Clamp(Full(o.Job, 13.5f, true) + 48, half, iw - 24 - 190);
        void Two_(int c, int r, string a, string b)
        {
            float cw = c == 0 ? wide : iw - 24 - wide, part = a == "Job" ? 44 / cw : c == 0 ? 0.45f : 100 / cw; b = b == "" ? "-" : b;
            Pair(t, px + c * (wide + 24), at + r * 30, cw, a, Fits(b, cw * (1 - part), 13.5f, true), b == "-" ? Mute : Txt, 30, part);
        }
        Two_(0, 0, "Job", o.Job); Two_(1, 0, "Reputation", o.Standing); Two_(0, 1, "Wage", o.Wage); Two_(1, 1, "Compensation", d.Fee); at += 74;
        Head3(t, px, at, iw, "Status"); at += 24; T(t, px, at, iw, Fits(d.Status == "" ? "Not known" : d.Status, iw, 15, true), 15, o.Answer ? Amber : o.Over || d.Status == "" ? Mute : White, true); at += 36;
        var (word, tone) = Says(j);
        Head3(t, px, at, iw, Fits(j.Name, iw, 14, true)); at += 26; var b = t.Add(new Bx { X = px, Y = at, W = iw, H = 62, Fill = Olr.Bar, Edge = Olr.Rule, Round = 6 }); float q = (iw - 2) / 4;
        foreach (var (i, what, v, k) in new[] { (0, "Staff", j.Known || j.Count > 0 ? N(j.Staff) : "-", White), (1, "Offers", N(j.Out), Accented), (2, "Places", j.Known ? N(j.Places) : "-", White), (3, "If all sign", word == "" ? "-" : word, Ink(tone)) })
        { T(b, i * q, 8, q, what, 13, Soft, false, 0); T(b, i * q, 27, q, v, 18, k, true, 0); }
        at += 62 + 14;
        Head3(t, px, at, 200, "Current staff"); Label(t, px + iw - 170, at + 2, 80, "Wage", 1); Label(t, px + iw - 80, at + 2, 80, "Contract to", 1); at += 24;
        float room = foot - 12 - at; const float row = 26; var now = j.Now.Where(m => m.Key != o.Key).ToList(); var to = t; float rw = iw;
        if (now.Count == 0) T(t, px, at + 4, iw, j.Known ? "Nobody has this job." : "FM lists no places and no staff for this job.", 13.5f, j.Known ? Soft : Mute);
        float rh = Math.Min(34, room / Math.Max(1, now.Count));
        if (rh < row) { rh = row; to = t.Add(new Bx { X = px, Y = at, W = iw, H = room, Scrolls = true, Sig = j.Name }); rw = iw - Slim; at = 0; px = 0; }
        // everybody's job is the one named above: said once, and the names have the room
        bool jobs = now.Any(m => m.Job != j.Name && m.Job != j.Title);
        foreach (var m in now)
        {
            to.Add(new Bx { X = px, Y = at, W = rw, H = 1, Fill = Olr.Rule }); float mid = at + rh / 2, ex = px + rw;
            Man(to, l, px, mid, rw - (jobs ? 326 : 178), m, 0, 13.5f);
            if (jobs) { float js = Full(m.Job, 13) <= 145 ? 13 : 12; T(to, ex - 316, mid - 9.5f, 145, Fits(m.Job, 145, js), js, Soft); }
            T(to, ex - 170, mid - 9.5f, 80, m.Wage == "" ? "-" : m.Wage, 13, Txt, false, 1); T(to, ex - 80, mid - 9.5f, 80, m.Until == "" ? "-" : m.Until, 13, Txt, false, 1); at += rh;
        }
        Two(t, l, o, Pad, foot, (iw - 8) / 2, 8, 34, "Change Contract Offer", "Withdraw Contract Offer", true);
    }

    // ---- small things ----------------------------------------------------------------------------------------------------------------------------------

    private static string Fits(string s, float w, float size, bool bold = false) => StaffDutiesPlan.Cut(s, w, size, bold);

    // Picture, hover icon, name, as a player's row has them; the icon opens the pop-up of the staff (StaffCard): FM's card for a player knows nothing of them
    private static void Man(Bx row, Look l, float x, float mid, float w, StaffMan m, float face, float size, bool bold = false, uint ink = Txt)
    {
        if (!m.P.Is) { Player(row, x, mid, w, m.P, face, size); return; }
        if (face > 0) { row.Add(new Bx { X = x, Y = mid - face / 2, W = face, H = face, Face = m.P }); x += face + 7; w -= face + 7; }
        if (m.P.Ref != null && l.Bare?.Invoke(m) != true)
        {
            var i = row.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, TipTitle = m.P.Name, Tip = new() { ("Job", m.Job), ("Wage", m.Wage), ("Status", m.D?.Status ?? "") }, Card = () => l.Card?.Invoke(m), Hand = true });
            i.Add(new Bx { X = 2, Y = 5, W = 12, H = 12, Style = StaffDutiesPlan.HoverIcon });
        }
        x += FaceIcon + 5; w -= FaceIcon + 5; string s = RecruitDraw.Fit(m.P.Name, w, size, bold);
        T(row, x, mid - (float)Math.Ceiling(size * 1.4f) / 2, w, s, size, ink, bold, -1, As(m.P, s));
    }
}
