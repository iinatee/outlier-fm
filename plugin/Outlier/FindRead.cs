using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using SI.Core;

namespace Outlier;

// What Find Players knows beyond the lists (RecruitRead), asked of FM for those near the top of a place's list only: what was asked of FM since
// it was started is what makes a day slow to pass, so little is asked, and nothing while the page is not on the screen. In this order:
//
//  1. the eleven places of the tactic: who is picked, and the role there with the ball and without it; for the roles with the ball the
//     attributes FM marks as the key ones, once a session each (IpRule and OopRule have ours for where FM marks none);
//  2. the place on the page: our own there, then the list from the top, with more players of the picked leagues than the lists brought;
//  3. the first few of every other place, for the numbers on the team. This one also once ahead, in quiet moments, before the page is first seen.
//
// What came stays until a newer answer is whole: nothing on the page is taken away while it is read again. What FM doesn't answer isn't on the
// page (Recruiting.Told), and the log says what it did. Once the page is left everything still open with FM is let go. Read only. Log: "find:".
internal static class FindRead
{
    private const int Ahead = 8, Best = 24, Others = 3, AtOnce = 12, AtOnceSeen = 50, Stale = 7;      // Stale: days after which someone is asked about again for the team's numbers
    private const float GiveUp = 1.6f, Look = 0.25f, Tell = 0.35f, RolesAgain = 60f;

    private sealed class Man
    {
        public Prospect P; public TypedValue Src; public ClubAsk A; public readonly Depth D = new();
        public string[] Keys = Array.Empty<string>();
        public RecruitPlan.Who Who;                                // of the picked leagues, not in the lists yet
        public bool Part, Words;                                   // Part: only the attributes another role needs; Words: only what the page of one player says
    }

    private static Recruiting _of;
    private static Told _told;
    private static readonly List<Man> Open = new();
    private static readonly Queue<Man> Todo = new();
    private static readonly Dictionary<Prospect, HashSet<string>> Asked = new(ReferenceEqualityComparer.Instance);        // and which attributes of each
    private static readonly HashSet<Prospect> Again = new(ReferenceEqualityComparer.Instance);       // those asked about once more
    private static readonly HashSet<Prospect> Worded = new(ReferenceEqualityComparer.Instance);
    private static readonly Dictionary<string, Depth> Kept = new();      // as it was read last, by player
    private static readonly List<Prospect> More = new();                 // brought here from the picked leagues
    private static readonly HashSet<string> Met = new();                 // who of them was asked about in this reading
    private static readonly HashSet<string> Interest = new(), Permits = new();      // FM's words, for the log
    private static ClubAsk.Place _at;
    private static float _look, _toldAt, _from;
    private static bool _news, _shown, _whole, _ahead;            // _ahead: what is read before the page is first seen has been
    private static int _notes, _asks, _men, _plan = -1, _errors;
    private static string _lookedFor = "";
    private static readonly Dictionary<string, int> Topped = new();      // what the best of the leagues were taken by, per position
    private static object _crowdOf; private static int _crowdAt = -1, _crowdWas; private static float _crowdNext;
    private static readonly Dictionary<string, List<(RecruitPlan.Who Who, int Score, double Price, double Age)>> Crowd = new();

    private static void Note(string s) { if (_notes++ < 30) Out.Line("find: " + s); }

    internal static void End() { Clear(); _of = null; _at = null; _crowdOf = null; _crowdAt = -1; _lookedFor = ""; }
    private static void Clear()
    {
        foreach (var m in Open) m.A?.End();
        Open.Clear(); Todo.Clear(); Asked.Clear(); Again.Clear(); Worded.Clear(); Met.Clear(); Topped.Clear(); _plan = -1; _whole = false; Unasked();
    }
    private static void Unasked() { if (_r == null) return; _r.End(); _r = null; _offering.Clear(); _roleAt = -100f; foreach (var j in Roles) if (j.Marked.Count == 0 && !j.Heard) j.Asked = false; }
    // The page is left: nothing of it stays open with FM. Who hadn't answered yet is asked when it is next seen
    private static void Leave()
    {
        int open = Open.Count + (_r != null ? 1 : 0), left = Open.Sum(m => m.A.Count) + (_r?.Count ?? 0);
        foreach (var m in Open.Concat(Todo))
        {
            m.A?.End();
            if (m.Words) Worded.Remove(m.P); else if (m.Who != null) Met.Remove(m.Who.Id); else if (m.Part && Asked.TryGetValue(m.P, out var had)) had.ExceptWith(m.Keys); else { Asked.Remove(m.P); Again.Remove(m.P); }
        }
        Open.Clear(); Todo.Clear(); Topped.Clear(); _plan = -1; _whole = false; _ahead = true; Unasked();
        if (open > 0) Note($"the page is left: {left} questions let go");
    }
    internal static void NewSave() { End(); Kept.Clear(); More.Clear(); Crowd.Clear(); Roles.Clear(); _seats.Clear(); _told = Told.None; _taken.Clear(); _roleAt = -100f; _career = ""; _shown = _ahead = false; }

    // ---- the picked leagues -----------------------------------------------------------------------------------------------------------------

    // Everybody of the leagues read, by our position nearest to theirs. Also counted for the page (Recruiting.Crowds)
    internal static IReadOnlyDictionary<string, List<(RecruitPlan.Who Who, int Score, double Price, double Age)>> Everybody(Recruiting f)
    {
        int at = HashCode.Combine(RecruitStore.Version, _crowdWas, f.Own.Count, f.Needs.Count, f.Purse.Transfer);
        if (ReferenceEquals(_crowdOf, f) && _crowdAt == at) return Crowd;
        _crowdOf = f; _crowdAt = at; Crowd.Clear(); f.Crowds.Clear();
        if (RecruitStore.Broken) return Crowd;
        var spots = new Dictionary<string, Need>(); var raw = new HashSet<string>(f.Own.Select(o => o.P.Raw).Where(s => s != "")); var names = new HashSet<string>(f.Own.Select(o => o.P.Name));
        foreach (var w in RecruitStore.Listed())
        {
            if (w.Score < 0) continue;
            if (!spots.TryGetValue(w.Pos, out var n)) spots[w.Pos] = n = Posn.Nearest(f.Needs, Posn.First(w.Pos));
            if (n == null || (w.Raw != "" ? raw.Contains(w.Raw) : names.Contains(w.Name))) continue;
            if (!Crowd.TryGetValue(n.At.Key, out var l)) { Crowd[n.At.Key] = l = new(); f.Crowds[n.At.Key] = new Crowd(); }
            l.Add((w, w.Score, w.ValueNum, w.Age));
            f.Crowds[n.At.Key].All++;
        }
        return Crowd;
    }

    // ---- a new reading of the lists -----------------------------------------------------------------------------------------------------------

    // What is known from the one before goes on, until it is read again. True: the players have to be shared out again
    internal static bool Fill(Recruiting f)
    {
        End();
        if (f == null) return false;
        _of = f; _from = UnityEngine.Time.realtimeSinceStartup; _asks = _men = 0;
        bool some = Places(f); var still = new HashSet<string>(RecruitStore.Broken ? Array.Empty<string>() : RecruitStore.Listed().Select(w => w.Id));
        foreach (var p in More.ToList()) if (still.Contains(p.Id) && ReferenceEquals(RecruitRule.Join(f, p), p)) some = true; else More.Remove(p);      // of a league still picked
        foreach (var p in f.Found.Concat(f.Own))
        {
            if (p.Id == "" || !Kept.TryGetValue(p.Id, out var d)) continue;
            p.More = d; if (f.Today.Year > 0) Asked[p] = new HashSet<string>(d.For);      // (asked again once it is too old: Want)
        }
        f.Told = _told;
        Hand(f);
        Everybody(f);
        return some;
    }

    // ---- each frame ----------------------------------------------------------------------------------------------------------------------------

    // shown: the page is on the screen; stamp: another one as soon as something else is chosen or has come. True: something new to draw
    internal static bool Step(Recruiting f, RecruitView v, float now, bool shown, int stamp)
    {
        if (f == null || !f.Done || f.Needs.Count == 0 || _errors > 5 || MatchMode.Live) return false;
        if (!ReferenceEquals(_of, f)) { if (Fill(f)) RecruitRule.Share(f); _news = true; }
        bool came = shown && !_shown, gone = !shown && _shown; _shown = shown; if (gone) Leave();
        if (shown && _career == "" || came) Turned(v.Find);
        long until;
        if (shown) until = Idle.ForPage(2.5);
        else if (_ahead || !Calm.MayRead("find players") || !Idle.Take(now, out until)) return Said(now);
        try
        {
            if ((came || _seats.Count == 0) && _r == null && now - _roleAt > RolesAgain) AskRoles(v.Find, now);
            StepRoles(f, now, until);
            for (int i = 0; i < Open.Count; i++) if (!Open[i].A.Empty && System.Diagnostics.Stopwatch.GetTimestamp() < until) Open[i].A.Pump(until);
            while (Todo.Count > 0 && Open.Count < (shown ? AtOnceSeen : AtOnce) && System.Diagnostics.Stopwatch.GetTimestamp() < until) Begin(f, Todo.Dequeue(), now, until);
            for (int i = Open.Count - 1; i >= 0; i--)
            {
                var m = Open[i]; if (!m.A.Settled(now, false, GiveUp)) continue;
                Open.RemoveAt(i); _asks += m.A.Count; m.A.End(); Came(f, m);
            }
            if (now >= _look && Todo.Count == 0 && (_r == null || _seats.Count > 1 || now - _roleAt > 3f))
            {
                _look = now + Look;
                if (now >= _crowdNext) { _crowdNext = now + 3f; _crowdWas = RecruitStore.FactsVersion; }
                int plan = HashCode.Combine(stamp, _men, RecruitStore.Version, _crowdWas, shown);
                if (plan != _plan || !_whole && Open.Count == 0) { _plan = plan; Plan(f, v, now, shown); }
            }
        }
        catch (Exception e) { _errors++; Note($"{Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
        return Said(now);
    }
    // not for every player who comes
    private static bool Said(float now)
    {
        if (!_news || now - _toldAt < Tell && (Open.Count > 0 || Todo.Count > 0)) return false;
        _news = false; _toldAt = now; return true;
    }

    // ---- who is asked about ---------------------------------------------------------------------------------------------------------------------

    private static void Plan(Recruiting f, RecruitView v, float now, bool shown)
    {
        var q = v.Find; var all = Everybody(f); int had = Todo.Count; var with = FindPlan.With(f, q);
        if (shown && q.Front) { Waiting(f, v); if (Todo.Count > had || Open.Count > 0) return; }
        var here = !shown || q.Front ? null : q.Tab == "compare" ? with.Count == 0 ? null : f.NeedOf(with[0], v.Pos != "" ? v.Pos : q.Last) : f.Of(v.Pos);
        if (here != null)
        {
            For(f, v, here, all, FindRule.MostShown, true);
            bool done = Todo.Count == had && !Open.Exists(m => m.Who != null || here.Targets.Contains(m.P) || here.Own.Contains(m.P) || here.Also.Contains(m.P));
            // something else is looked for, and some of it has to be asked first: the list is put in order once more when that is in
            string of = $"{here.Key}|{string.Join(",", q.W)}|{q.From}|{q.Cuts}|{q.Most}|{q.Age}|{string.Join(",", FindRule.Keys(here, q))}";
            if (of != _lookedFor) { _lookedFor = of; if (!done && here.Read) { here.Read = false; _news = true; } }
            if (done && !here.Read) { here.Read = true; _news = true; }
            // what the scouts wrote, of the one beside the list and those compared
            foreach (var p in new[] { q.Tab == "find" && FindPlan.Hidden(v) ? null : FindPlan.Chosen(f, v).Sel?.P }.Concat(with)) Word(p);
            if (Todo.Count > had) return;                           // the rest once these are in
        }
        foreach (var n in f.Needs)
        {
            if (n == here || n.Read) continue;
            int was = Todo.Count; For(f, v, n, all, Ahead, false);
            if (Todo.Count == was && Open.Count == 0) { n.Read = true; _news = true; }
            if (Todo.Count >= AtOnce) return;
        }
        if (_whole || Todo.Count > had || Open.Count > 0) return;
        _whole = _ahead = true;
        var told = f.Found.Where(p => p.More.In).ToList(); int Of(Func<Depth, bool> is_) => told.Count(p => is_(p.More));
        Note($"{_men} players asked about in {now - _from:0.0} s, {_asks} asks{(shown ? "" : ", ahead")}; of {told.Count}: attributes {Of(d => d.At.Count > 0)}, how well known {Of(d => !double.IsNaN(d.Known))}, work permit {Of(d => d.Permit != "")} "
            + $"({string.Join(", ", Permits.Take(8))}), interest {Of(d => d.Joins != null)} ({string.Join(", ", Interest.Take(12))}), personality {Of(d => d.Person != "")}, injured {Of(d => d.Back >= 0)}; without a club {f.Found.Count(p => p.Free)}; "
            + $"reports read whole {Of(d => d.Rep != null)}, with the scout's name {Of(d => d.Rep is { Scout: not "" })}, {(_said2 ? "with" : "without")} the scout's own sentence, with a season {Of(d => d.Rep is { Av: > 0 })}; {More.Count} more from the leagues, {f.Crowds.Values.Sum(c => c.All)} in them");
    }

    private static void Word(Prospect p) { if (p != null && Worded.Add(p)) Todo.Enqueue(new Man { P = p, Words = true }); }
    // Scout Reports: everything of the report that is open and of the one after it, and of ours they are held against; of the others what puts them beside ours
    private const int Queued = 40;
    private static void Waiting(Recruiting f, RecruitView v)
    {
        var (_, left, sel) = FindPlan.Looked(f, v); int at = sel == null ? -1 : left.IndexOf(sel);
        if (!v.Find.Rep.List && at >= 0) foreach (var i in left.Skip(at).Take(2)) { Want(f, i.P, FindPlan.Every(i.S), Stale); Word(i.P); if (i.S.Best != null) { Want(f, i.S.Best, i.S.Keys, Stale); Word(i.S.Best); } }
        if (Todo.Count > 0 || Open.Count > 0) return;               // the rest once these are in
        foreach (var i in left.Skip(Math.Max(0, at - 5)).Concat(left).Take(Queued)) { Want(f, i.P, i.S.Keys, Stale); if (i.S.Best != null) Want(f, i.S.Best, i.S.Keys, Stale); }
    }

    // One place: ours there, the list from the top, and the best of the picked leagues who aren't in it yet. here: the one on the page
    private static void For(Recruiting f, RecruitView v, Need n, IReadOnlyDictionary<string, List<(RecruitPlan.Who Who, int Score, double Price, double Age)>> all, int most, bool here)
    {
        var q = v.Find; var keys = FindRule.Keys(n, q); int old = here ? 0 : Stale;
        if (!here)
        {
            // for the number of better ones on the team no more than that takes
            var near = FindRule.Near(f, n, q, most); foreach (var (p, even) in near) Want(f, p, even ? keys : None, old); if (n.Man != null) Want(f, n.Man, near.Exists(x => x.Even) ? keys : None, old);
        }
        else
        {
            if (v.Sel != "" && n.Targets.Find(p => p.Id == v.Sel) is { } sel) Want(f, sel, keys, old);
            foreach (var p in RecruitRule.Ours(n).Take(q.Tab == "compare" ? 8 : 4).Concat(FindPlan.With(f, q))) Want(f, p, keys, old);
            foreach (var c in new FindRule.Seek(f, n, q).Left.OrderByDescending(c => c.Total).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).Take(most)) Want(f, c.P, keys, old);
        }
        if (!all.TryGetValue(n.At.Key, out var crowd) || (q.From & Src.Leagues) == 0) return;
        double limit = !here ? FindRule.Budget(f.Purse) : (q.Cuts & Cut.Price) == 0 ? double.NaN : FindRule.Limit(q, f.Purse); int by = HashCode.Combine(_crowdAt, string.Join(",", q.W), limit, here ? q.Age : 0, here);
        if (Topped.TryGetValue(n.At.Key, out int was) && was == by) return; Topped[n.At.Key] = by;
        HashSet<string> ids = null;
        foreach (var w in FindRule.Top(crowd, q.W, f.Purse, limit, here ? q.Age : 0, here ? Best : Ahead / 2, here ? Others : 0))
        {
            if (w.Id == "" || !Met.Add(w.Id)) continue;
            ids ??= new HashSet<string>(f.Found.Select(p => p.Id)); if (ids.Contains(w.Id) || (w.Tag as RecruitStore.Man)?.Src is not { } src) continue;
            var p = new Prospect { By = By.Data, Id = w.Id }; p.P.Name = w.Name; p.P.Raw = w.Raw; p.Tag = p.P.Ref = src.Get();
            Todo.Enqueue(new Man { P = p, Src = src, Keys = None, Who = w });      // (the attributes once FM has said that somebody knows the player)
        }
    }

    // old: how many days what is known of someone may be from
    private static readonly string[] None = Array.Empty<string>();
    private static void Want(Recruiting f, Prospect p, string[] keys, int old)
    {
        if (!FindRule.Telling(p)) keys = None;
        bool again = p.More.In && f.Today.Year > 0 && p.More.Day.Year > 0 && MeetRule.Days(f.Today) - MeetRule.Days(p.More.Day) > old && Again.Add(p);
        if (!Asked.TryGetValue(p, out var had) || again) { var l = new HashSet<string>(keys); if (had != null) l.UnionWith(had); Asked[p] = l; Todo.Enqueue(new Man { P = p, Keys = l.ToArray() }); return; }
        var more = keys.Where(had.Add).ToArray();
        if (more.Length > 0) Todo.Enqueue(new Man { P = p, Keys = more, Part = true });
    }

    // ---- a player ---------------------------------------------------------------------------------------------------------------------------------

    private static void Begin(Recruiting f, Man m, float now, long until)
    {
        var p = m.P;
        if (m.Src == null && (p.P.Ref is not Il2CppSystem.Object o || (m.Src = Fm.AsTyped(o)) == null)) { p.More.In = true; _men++; return; }      // (counted: the list is looked at once more, and is whole without this one)
        _at ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true);
        var a = m.A = new ClubAsk("find player") { At = _at }; var d = m.D; var src = m.Src;
        Open.Add(m); _men++;
        if (m.Words) { if (!p.Ours) Written(a, src, d, m.P.P.Name); Page(a, src, d.Rep = new(), m.P.P.Name, p.Ours); a.Pump(until); return; }
        foreach (string k in m.Keys)
        {
            string at = PlayerCols.Fm(k), name = k; double lo = double.NaN, hi = double.NaN;
            void Set() { if (lo > 0 && hi > 0) { d.At[name] = (Math.Min(lo, hi), Math.Max(lo, hi)); f.Told |= Told.Attributes; } }
            a.Num(src, at + ".AttributeMinValue", n => { lo = n; Set(); }); a.Num(src, at + ".AttributeMaxValue", n => { hi = n; Set(); });
        }
        if (m.Part) { a.Pump(until); return; }
        if (m.Who != null)
        {
            a.Text(src, "Name", _ => { });
            RecruitRead.Facts(a, src, p, false, false, _ => { });
        }
        bool hurt = false; a.Ask(src, "IsInjured", x => { if (!ClubAsk.Yes(x) || hurt) return; hurt = true; Hurt(a, src, d, f); });
        if (p.Ours) { a.Pump(until); return; }
        double is_ = double.NaN, of = double.NaN;
        void Known() { if (is_ >= 0 && of > 0) { d.Known = Math.Clamp(is_ / of * 100, 0, 100); f.Told |= Told.Known; } }
        a.Num(src, "ScoutingKnowledgeLevel.ActualValue", n => { is_ = n; Known(); }); a.Num(src, "ScoutingKnowledgeLevel.MaxValue", n => { of = n; Known(); });
        a.Text(src, "WorkPermitChance", s => { if (s == "") return; if (Permits.Count < 20) Permits.Add(s); d.Allowed = FindRule.Allowed(s); d.Permit = s.Equals("N/A", StringComparison.OrdinalIgnoreCase) ? "Not needed" : s; f.Told |= Told.Permit; });
        void Interested(string s) { if (s == "") return; if (Interest.Count < 20) Interest.Add(s); if (FindRule.Joins(s) is { } j) { d.Joins = j; f.Told |= Told.Joins; } }
        const string report = "PlayerReportForContextTeam.ScoutedTransferInfo.ExpectedTransferInterest.";
        a.Text(src, report + "ShortString", Interested); a.Text(src, report + "LongString", s => { if (d.Joins == null) Interested(s); }, false);
        a.Text(src, "Personality", s => { if (s == "") return; d.Person = s; f.Told |= Told.Person; });
        a.Pump(until);
    }
    private static void Hurt(ClubAsk a, TypedValue src, Depth d, Recruiting f)
    {
        void Days(double n, bool left) { if (n is < 0 or > 2000 || !left && d.Back >= 0) return; d.Back = (int)n; f.Told |= Told.Back; }
        a.Num(src, "CurrentInjury.InjuryReturnDays", n => Days(n, true)); a.Num(src, "CurrentInjury.InjuryDurationDays", n => Days(n, false), false);
        a.Text(src, "CurrentInjury.InjuryDescription", s => d.Hurt = s);
    }
    private static void Written(ClubAsk a, TypedValue src, Depth d, string name)
    {
        const string of = "PlayerReportForContextTeam.ScoutedProConsList.";
        foreach (var (list, into) in new[] { ("ProsList", d.Pros), ("ConsList", d.Cons) })
            a.List(src, of + list, rows =>
            {
                into.Clear(); for (int i = 0; i < rows.Count; i++) { int k = i; string whole = "", brief = ""; void Set() { if (k < into.Count) into[k] = FindRule.Wrote(whole, brief, name); } into.Add(""); a.Text(rows[i], "ProConsLongString", s => { whole = s; Set(); }); a.Text(rows[i], "ProConsShortString", s => { brief = s; Set(); }, false); }
            }, true, null, 8);
    }

    // The season so far; and of somebody else's player the country, who wrote the last report and the sentence in it
    private static void Page(ClubAsk a, TypedValue src, PlayerReport r, string name, bool ours)
    {
        const string season = "SeasonStatsCombinedRow."; a.Num(src, season + "AverageRating", n => r.Av = n); if (!ours || r.Apps == "") a.Text(src, season + "Appearances", s => r.Apps = s == "-" ? "0" : s);
        if (ours) return; a.Num(src, season + "Goals", n => r.Goals = n); a.Num(src, season + "Assists", n => r.Assists = n); a.Text(src, "Nation.Name", s => r.Nation = s, false);
        a.Text(src, "PlayerReportForContextTeam.ScoutedReportBasicInfo.ReportProvider.Name", s => { string n = ClubRead.Said(Fm.Text(s)); if (n == "") n = s; if (n == "" || n.Contains('{')) return; r.Scout = n; Out.AddPrivate(new List<string> { n }); }, false);
        a.Text(src, "ScoutRecommendation", s => { string n = Fm.Text(s) ?? ""; if (n.Length > 12 && n.Contains(' ') && !n.Contains('{')) { r.Says = FindRule.Wrote(n, "", name); _said2 |= r.Says != ""; } }, false);
    }
    private static bool _said2;

    // FM has had its time for a player: what came stands in the place of what was known before
    private static void Came(Recruiting f, Man m)
    {
        var p = m.P; var d = m.D; _news = true; _told |= f.Told;
        if (m.Words) { p.More.Rep = d.Rep; p.More.Pros.Clear(); p.More.Pros.AddRange(d.Pros.Where(s => s != "")); p.More.Cons.Clear(); p.More.Cons.AddRange(d.Cons.Where(s => s != "")); if (p.More.Pros.Count > 0) _told = f.Told |= Told.Pros; return; }
        if (m.Part) { foreach (var (k, v) in d.At) p.More.At[k] = v; p.More.For.UnionWith(m.Keys); return; }
        foreach (var (k, v) in p.More.At) if (!m.Keys.Contains(k)) d.At.TryAdd(k, v);      // of another role, read before
        d.Pros.AddRange(p.More.Pros); d.Cons.AddRange(p.More.Cons); d.Rep = p.More.Rep;
        d.For.UnionWith(p.More.For); d.For.UnionWith(m.Keys); d.Day = f.Today;
        d.In = d.Asked = true; p.More = d; if (p.Id != "") { Kept[p.Id] = d; if (Kept.Count > 3000) Kept.Clear(); }
        if (m.Who == null) return;
        RecruitRead.Figures(p, m.Who); Asked[p] = new HashSet<string>(m.Keys);
        if (!p.Known || !ReferenceEquals(RecruitRule.Join(f, p), p)) return;
        More.Add(p); Out.AddPrivate(new List<string> { p.P.Name });
        Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words))?.Targets.Add(p);
    }

    // ---- the places and their roles --------------------------------------------------------------------------------------------------------------

    private sealed class Seat { public readonly TeamPlace P = new(); public TypedValue Who; public readonly double[] No = { double.NaN, double.NaN }; public readonly TypedValue[] Role = new TypedValue[2]; }
    // A role by FM's number, with the attributes FM marks as its key ones: the same for everybody
    private sealed class Job { public bool With; public long No; public TypedValue Value, Who; public readonly List<string> Marked = new(); public bool Asked, Heard; }
    private static ClubAsk _r;
    private static TypedValue _tactic;
    private static readonly List<Seat> _seats = new();
    private static List<Seat> _next;
    private static readonly List<Job> Roles = new();
    private static float _roleAt = -100f, _roleStage;
    private static int _stage;
    private static readonly Queue<Action> _offering = new();
    private static readonly List<string> _private = new();

    // The tactic's eleven places as they were read last; none before they have been
    internal static IReadOnlyList<TeamPlace> Eleven => _seats.Count == 11 ? _seats.Select(s => s.P).ToList() : Array.Empty<TeamPlace>();
    // They stand in the facts. True: they are others than before, and the players have to be shared out again
    private static bool Places(Recruiting f)
    {
        if (_seats.Count != 11 || f.Own.Count == 0 || f.Team == RecruitRule.Signed(Eleven) || !RecruitRule.FromTactic(f, Eleven)) return false;
        RecruitRule.Settle(f); _crowdOf = null; Topped.Clear(); _plan = -1; return true;
    }

    private static ClubAsk.Place Names(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, more.Append(("teamrequestingreport", ClubOurs.Team)).ToArray());

    private static (string Id, string Name) Named(TypedValue x) { string raw = x.AsString() ?? "", s = ClubRead.Said(Fm.Text(raw)); if (s != "") _private.Add(s); return (Faces.Id(raw, s) ?? "", s); }
    // FM's own list of those you aren't interested in, which its player menu and our Not Interested put them on. some: as the names come; all: once there is an answer for each
    internal static void TurnedDown(ClubAsk a, Action<HashSet<string>> some, Action<HashSet<string>> all) => a.List(ClubOurs.Human, "NotInterestedList", rows =>
    {
        var l = new HashSet<string>(); int left = rows.Count; if (left == 0) { all(l); return; }
        foreach (var r in rows) { bool first = true; a.Ask(r, "Name", x => { if (Named(x).Id is { Length: > 0 } id) l.Add(id); if (first) left--; first = false; if (left == 0) all(l); else some(l); }, false); }
    }, false, null, 300);

    private static void AskRoles(FindView q, float now)
    {
        _roleAt = _roleStage = now; _stage = 1; _next = new(); _tactic = null; var a = _r = new ClubAsk("find roles");
        a.At = Names(("inpossession", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)));
        _refused = null; _everyone = false; _refusedOf = q; TurnedDown(a, l => _refused = l, l => { _refused = l; _everyone = true; });
        a.Ask(ClubOurs.Team, "Tactic", v =>
        {
            if (_tactic != null || v.Get() == null) return;
            _tactic = Fm.Rewrap(v); var at = Names(("inpossession", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)), ("tactic", _tactic));
            a.List(_tactic, "TacticalPositionsCombined", rows =>
            {
                if (_stage != 1) return; _next.Clear();
                foreach (var row in rows)
                {
                    var s = new Seat(); _next.Add(s);
                    a.Num(row, "TeamSelectionIndex", n => s.P.Slot = (int)n, true, at);
                    // (a place nobody is picked for has something there too, which FM never answers a name for)
                    a.Ask(row, "Player", x => { s.Who = RecruitRule.Somebody(ClubAsk.Record(x)) ? Fm.Rewrap(x) : null; s.P.Open = s.Who == null && x.Get() != null; if (s.Who == null) s.P.Id = s.P.Name = ""; else a.Ask(s.Who, "Name", y => (s.P.Id, s.P.Name) = Named(y), true, at); }, false, at);
                    for (int i = 0; i < 2; i++)
                    {
                        int side = i; string of = side == 0 ? "IP" : "OOP";
                        a.Ask(row, of + "Position", x => { double n = ClubAsk.Number(x); int mask = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(x)) : (int)n; if (side == 0) s.P.With = mask; else s.P.Without = mask; }, true, at);
                        a.Ask(row, of + "Role", x => { s.Role[side] = TypedValue.CreateCopyFrom(x); s.No[side] = ClubAsk.Number(x); }, true, at);
                    }
                }
            }, true, at, 11);
        });
    }

    private static void StepRoles(Recruiting f, float now, long until)
    {
        if (_r == null) { _offering.Clear(); return; }
        while (_offering.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until) { _offering.Dequeue()(); _roleStage = now; }
        if (!_r.Empty) _r.Pump(until);
        if (_offering.Count > 0 || !_r.Settled(now, false, GiveUp) || now - _roleStage < 0.1f) return;
        _roleStage = now; _asks += _r.Count; _r.End(); _r = null;
        if (_stage == 1)
        {
            Refused(); if (_private.Count > 0) { Out.AddPrivate(_private.Distinct().ToList()); _private.Clear(); }
            if (_next.Count(s => s.P.Slot >= 0 && (s.P.With | s.P.Without) != 0) != 11) { if (_seats.Count == 0) { Note($"the tactic's places didn't come ({_next.Count}): positions as FM's planner or the squad has them"); _seats.Add(new Seat()); } return; }      // those read before stay
            _seats.Clear(); _seats.AddRange(_next); if (Places(f)) { RecruitRule.Share(f); Everybody(f); }
            foreach (var s in _seats) for (int i = 0; i < 2; i++) Known(i == 0, s.No[i], s.Role[i], s.Who);
            Hand(f); _news = true; _stage = 2;
            // FM marks the attributes of a role with the ball only
            foreach (var j in Roles) if (j.With && !j.Asked && j.Who != null && j.Value != null && _tactic != null) { j.Asked = true; var job = j; _offering.Enqueue(() => Marks(job)); }
            if (_offering.Count > 0) { _r = new ClubAsk("find roles") { At = Names() }; return; }
        }
        else foreach (var j in Roles) j.Heard |= j.Asked;
        Hand(f); _news = true; Say(f);
    }
    // FM's list as it is now: who was taken off it there is looked at again here
    private static HashSet<string> _refused; private static FindView _refusedOf; private static bool _everyone; private static readonly Dictionary<string, float> _taken = new();
    private static void Refused()
    {
        if (_refused == null || _refusedOf == null) return; var l = _refused; _refused = null;
        if (ReportRule.OfFms(_refusedOf, l, _everyone, _taken.Where(t => t.Value >= _roleAt).Select(t => t.Key).ToList())) { _news = true; Keep(_refusedOf); }
    }
    // FM has put them on its list: they are turned down for as long as they are there
    internal static bool Taken(FindView q, IEnumerable<string> ids)
    {
        bool any = false; foreach (string id in ids) { _taken[id] = UnityEngine.Time.realtimeSinceStartup; if (!q.Turned.Remove(id)) continue; q.Fms.Add(id); any = true; } if (any) Keep(q); return any;
    }

    private static string _said = "";
    private static void Say(Recruiting f)
    {
        var l = _seats.SelectMany(s => new[] { (true, s.No[0]), (false, s.No[1]) }).Distinct().ToList(); var odd = l.Where(x => RoleNames.Said(x.Item1, x.Item2) == "").ToList();
        string s = $"{_seats.Count} places, {_seats.Count(x => x.Who != null)} with a player, {f.Needs.Count(n => n.Man != null && (n.Man.Id == n.ManId || n.Man.P.Name == n.ManName))} of them found among ours, {_seats.Count(x => x.P.Open)} nobody is picked for; {l.Count} roles{(odd.Count == 0 ? "" : $", no name for {string.Join(" ", odd.Select(x => (x.Item1 ? "with " : "without ") + x.Item2))}")}; "
            + $"what they need: by FM's marks {Roles.Count(j => j.Marked.Count >= Few)}, ours {Roles.Count(j => j.Marked.Count < Few)}";
        if (s != _said) Note(_said = s);
    }

    private static Job Known(bool with, double no, TypedValue value, TypedValue who)
    {
        if (!(no >= 1 && no < 9e18) || value == null) return null;
        var j = Roles.Find(r => r.With == with && r.No == (long)no); if (j == null) Roles.Add(j = new Job { With = with, No = (long)no }); j.Value = value; if (who != null) j.Who = who; return j;
    }

    // The attributes of whoever plays the role, as FM's page of them marks them for it: 2 and 5 are the key ones, 1 and 4 good to have, 3 what the player trains
    private const int Few = 4;
    private static readonly string[] Groups = { "Technical", "Mental", "Physical" }, KeeperGroups = { "Goalkeeping", "TechnicalGoalkeeping", "Mental", "Physical" };
    private static void Marks(Job j)
    {
        var at = Names(("inpossession", TypedValue.Create(true)), ("rolemask", j.Value), ("role", j.Value), ("person", j.Who), ("player", j.Who), ("tactic", _tactic)); j.Marked.Clear();
        foreach (string g in RoleNames.Keeper(j.With, j.No) ? KeeperGroups : Groups)
            _r.List(j.Who, "Attributes" + g, rows =>
            {
                foreach (var r in rows)
                {
                    string n = ""; double mark = double.NaN; void Set() { if (n != "" && mark is 2 or 5 && PlayerCols.Like(n) is { } k && !j.Marked.Contains(k)) j.Marked.Add(k); }
                    _r.Text(r, "AttributeTypeInfo.Name", s => { n = s; Set(); }, true, at); _r.Num(r, "AttributeTypeInfo.AttributeHighlightCategory", x => { mark = x; Set(); }, false, at);
                }
            }, true, at, 24);
    }

    // The roles to the places: the tactic's first, then the others that can be played there
    private static void Hand(Recruiting f)
    {
        if (_seats.Count < 2) return;
        var at = FindRule.Seated(f.Needs, _seats.Select(s => s.P).ToList());
        static long No(double x) => x >= 1 && x < 9e18 ? (long)x : 0;
        IpRule.Put(f, n => at[f.Needs.IndexOf(n)] is >= 0 and var k ? (No(_seats[k].No[0]), No(_seats[k].No[1])) : (0, 0), Marked);
    }
    private static string[] Marked(bool with, long no) => Roles.Find(r => r.With == with && r.No == no) is { } j && j.Marked.Count >= Few ? j.Marked.ToArray() : null;

    // ---- who was turned down -------------------------------------------------------------------------------------------------------------------------

    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-find.txt");
    private static string DonePath => Path.Combine(Paths.ConfigPath, "outlier-reports.txt");      // those whose report was decided on with Keep Watching, and the day of it
    private static TurnedBook _book, _done; private static string _career = "";

    // Those of this career, once it is known which it is
    private static void Turned(FindView q)
    {
        if (_career == "")
        {
            if (MarkPages.Career == "") return;
            _career = MarkPages.Career.Replace('\t', ' ').Replace('\n', ' ');
            if (_book == null) { string s = ""; try { if (File.Exists(FilePath)) s = File.ReadAllText(FilePath); } catch (Exception e) { Note("who was turned down could not be read: " + Hover.FirstLine(e.Message)); } _book = TurnedBook.Read(s); }
            if (_done == null) { string s = ""; try { if (File.Exists(DonePath)) s = File.ReadAllText(DonePath); } catch (Exception e) { Note("the reports decided on could not be read: " + Hover.FirstLine(e.Message)); } _done = TurnedBook.Read(s); }
            ReportRule.Take(q, _done.Of(_career));
            foreach (string id in _book.Of(_career)) if (q.Turned.Add(id)) _news = true;
        }
    }
    internal static void Keep(FindView q)
    {
        if (_career == "" || _book == null) return;
        _book.Put(_career, q.Turned); _done?.Put(_career, ReportRule.Keep(q));
        try { File.WriteAllText(FilePath + ".new", "# Players turned down on Find Players, by career\n" + _book.Write()); File.Move(FilePath + ".new", FilePath, true); }
        catch (Exception e) { Note("who was turned down could not be kept: " + Hover.FirstLine(e.Message)); }
        if (_done == null) return;
        try { File.WriteAllText(DonePath + ".new", "# Reports decided on with Keep Watching on Scout Reports, by career: player and day\n" + _done.Write()); File.Move(DonePath + ".new", DonePath, true); }
        catch (Exception e) { Note("the reports decided on could not be kept: " + Hover.FirstLine(e.Message)); }
    }
}
