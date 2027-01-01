using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using SI.Core;

namespace Outlier;

// What Find Players knows beyond the lists (RecruitRead), asked of FM for those near the top of a position's list only: an ask costs
// little, several thousand of them don't. After the reading of the lists, in this order:
//
//  1. the roles of the tactic's positions and the attributes they need (FM's own key attributes), once a session for each role;
//  2. the position on the page: the one chosen, ours there, then the list from the top, with more players of the picked leagues than
//     the lists brought; then the scouts' reports;
//  3. the first of every other position, so that a press on the pitch has its answer at once.
//
// In quiet moments a millisecond a frame, more while the page is on the screen. What came stays until a newer answer is whole: nothing
// on the page is taken away while it is read again. Which questions FM answers isn't known of all of them: what it doesn't answer isn't
// on the page (Recruiting.Told), and the log says which did. Read only. Log: "find:".
internal static class FindRead
{
    private const int Ahead = 12, Best = 24, Others = 8, AtOnce = 24, AtOnceSeen = 50;
    private const float GiveUp = 1.6f, Look = 0.25f, Tell = 0.35f, RolesAgain = 30f;

    private sealed class Man
    {
        public Prospect P; public TypedValue Src; public ClubAsk A; public readonly Depth D = new();
        public string[] Keys = Array.Empty<string>();
        public RecruitPlan.Who Who;                                // of the picked leagues, not in the lists yet
        public bool Part, Words;                                   // Part: only the attributes another role needs; Words: only what the scouts wrote
    }

    private static Recruiting _of;
    private static Told _told;
    private static readonly List<Man> Open = new();
    private static readonly Queue<Man> Todo = new();
    private static readonly Dictionary<Prospect, HashSet<string>> Asked = new(ReferenceEqualityComparer.Instance);        // and which attributes of each
    private static readonly HashSet<Prospect> Worded = new(ReferenceEqualityComparer.Instance);
    private static readonly Dictionary<string, Depth> Kept = new();      // as it was read last, by player
    private static readonly List<Prospect> More = new();                 // brought here from the picked leagues
    private static readonly HashSet<string> Met = new();                 // who of them was asked about in this reading
    private static readonly HashSet<string> Interest = new(), Permits = new();      // FM's words, for the log
    private static ClubAsk.Place _at;
    private static float _look, _toldAt, _from;
    private static bool _news, _shown, _whole;
    private static int _notes, _asks, _men, _plan = -1, _errors;
    private static string _lookedFor = "";
    private static readonly Dictionary<string, int> Topped = new();      // what the best of the leagues were taken by, per position
    private static object _crowdOf; private static int _crowdAt = -1, _crowdWas; private static float _crowdNext;
    private static readonly Dictionary<string, List<(RecruitPlan.Who Who, int Score, double Price, double Age)>> Crowd = new();

    private static void Note(string s) { if (_notes++ < 30) Out.Line("find: " + s); }

    internal static void End()
    {
        foreach (var m in Open) m.A?.End();
        Open.Clear(); Todo.Clear(); Asked.Clear(); Worded.Clear(); Met.Clear(); Topped.Clear(); _lookedFor = ""; _r?.End(); _r = null; _offering.Clear(); _of = null; _at = null; _plan = -1; _whole = false; _crowdOf = null; _crowdAt = -1;
    }
    // A day is about to pass: who was being asked about is asked again after it, with the new day's reading
    internal static void DayGoes()
    {
        foreach (var m in Open) m.A?.End();
        Open.Clear(); Todo.Clear(); Asked.Clear(); Worded.Clear(); Met.Clear(); Topped.Clear(); _plan = -1; _whole = false;
        if (_r != null) { _r.End(); _r = null; _offering.Clear(); _roleAt = -100f; }
    }
    internal static void NewSave() { End(); Kept.Clear(); More.Clear(); Crowd.Clear(); Roles.Clear(); _seats.Clear(); _told = Told.None; _roleAt = -100f; _career = ""; _shown = false; }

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
            var c = f.Crowds[n.At.Key]; c.All++; if (!double.IsNaN(f.Purse.Transfer) && w.ValueNum > Math.Max(0, f.Purse.Transfer)) c.Over++;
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
        bool some = false; var still = new HashSet<string>(RecruitStore.Broken ? Array.Empty<string>() : RecruitStore.Listed().Select(w => w.Id));
        foreach (var p in More.ToList()) if (still.Contains(p.Id) && ReferenceEquals(RecruitRule.Join(f, p), p)) some = true; else More.Remove(p);      // of a league still picked
        foreach (var p in f.Found.Concat(f.Own))
        {
            if (p.Id == "" || !Kept.TryGetValue(p.Id, out var d)) continue;
            p.More = d;
            // the lists are read several times a day, and what is asked here doesn't change within one
            if (f.Today.Year > 0 && d.Day == f.Today) Asked[p] = new HashSet<string>(d.For);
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
        bool came = shown && !_shown; _shown = shown;
        if (shown && _career == "" || came) Turned(v.Find);
        long until;
        if (shown) until = Idle.ForPage(2.5);
        else if (!Calm.MayRead("find players") || !Idle.Take(now, out until)) return Said(now);
        try
        {
            if ((came || _seats.Count == 0) && _r == null && now - _roleAt > RolesAgain) AskRoles(f, v.Find, now);
            StepRoles(f, now, until);
            for (int i = 0; i < Open.Count; i++) if (!Open[i].A.Empty && System.Diagnostics.Stopwatch.GetTimestamp() < until) Open[i].A.Pump(until);
            while (Todo.Count > 0 && Open.Count < (shown ? AtOnceSeen : AtOnce) && System.Diagnostics.Stopwatch.GetTimestamp() < until) Begin(f, Todo.Dequeue(), now, until);
            for (int i = Open.Count - 1; i >= 0; i--)
            {
                var m = Open[i]; if (!m.A.Settled(now, false, GiveUp)) continue;
                Open.RemoveAt(i); _asks += m.A.Count; m.A.End(); Came(f, m);
            }
            if (now >= _look && Todo.Count == 0 && (_r == null || _seats.Count > 0 || Roles.Count > 0 || now - _roleAt > 3f))
            {
                _look = now + Look;
                if (now >= _crowdNext) { _crowdNext = now + 3f; _crowdWas = RecruitStore.FactsVersion; }
                int plan = HashCode.Combine(stamp, _men, RecruitStore.Version, _crowdWas);
                if (plan != _plan || !_whole && Open.Count == 0) { _plan = plan; Plan(f, v, now); }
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

    private static void Plan(Recruiting f, RecruitView v, float now)
    {
        var here = f.Of(v.Pos) ?? f.Needs[0]; var all = Everybody(f); int had = Todo.Count;
        For(f, v, here, all, FindRule.MostShown, true);
        bool done = Todo.Count == had && !Open.Exists(m => m.Who != null || here.Targets.Contains(m.P) || here.Own.Contains(m.P));
        // something else is looked for, and some of it has to be asked first: the list is put in order once more when that is in
        string of = $"{here.At.Key}|{string.Join(",", v.Find.W)}|{v.Find.From}|{v.Find.Cuts}|{v.Find.Way}|{string.Join(",", FindRule.Keys(here, v.Find))}";
        if (of != _lookedFor) { _lookedFor = of; if (!done && here.Read) { here.Read = false; _news = true; } }
        if (done && !here.Read) { here.Read = true; _news = true; }
        // what the scouts wrote, of the one beside the list and those compared
        foreach (var p in new[] { FindPlan.Chosen(f, v).Sel?.P }.Concat(FindPlan.With(f, v.Find))) if (p != null && !p.Ours && Worded.Add(p)) Todo.Enqueue(new Man { P = p, Words = true });
        if (Todo.Count > had) return;                               // the rest once these are in
        foreach (var (n, p) in FindRule.News(f, v.Find).Take(24).Concat(FindRule.Watched(f).Take(24))) Want(p, FindRule.Keys(n, v.Find));
        foreach (var n in f.Needs)
        {
            if (n == here || n.Read) continue;
            int was = Todo.Count; For(f, v, n, all, Ahead, false);
            if (Todo.Count == was && Open.Count == 0) n.Read = true;
            if (Todo.Count >= AtOnce) return;
        }
        if (_whole || Todo.Count > had || Open.Count > 0) return;
        _whole = true;
        var told = f.Found.Where(p => p.More.In).ToList(); int With(Func<Depth, bool> q) => told.Count(p => q(p.More));
        Note($"{_men} players asked about in {now - _from:0.0} s, {_asks} asks; of {told.Count}: attributes {With(d => d.At.Count > 0)}, how well known {With(d => !double.IsNaN(d.Known))}, matches missed {With(d => !double.IsNaN(d.Missed))}, work permit {With(d => d.Permit != "" || d.Allowed != 0)} "
            + $"({string.Join(", ", Permits.Take(8))}), interest {With(d => d.Joins != null)} ({string.Join(", ", Interest.Take(12))}), personality {With(d => d.Person != "")}, status {With(d => d.Status != "")}, listed {With(d => d.ForSale)} and for loan {With(d => d.ForLoan)}, injured {With(d => d.Back >= 0)}; without a club {f.Found.Count(p => p.Free)}; "
            + $"{More.Count} more from the leagues, {f.Crowds.Values.Sum(c => c.All)} in them");
    }

    // One position: ours there, the list from the top, and the best of the picked leagues who aren't in it yet
    private static void For(Recruiting f, RecruitView v, Need n, IReadOnlyDictionary<string, List<(RecruitPlan.Who Who, int Score, double Price, double Age)>> all, int most, bool here)
    {
        var keys = FindRule.Keys(n, v.Find); var s = new FindRule.Seek(f, n, v.Find);
        if (here && v.Sel != "" && n.Targets.Find(p => p.Id == v.Sel) is { } sel) Want(sel, keys);
        foreach (var p in RecruitRule.Here(n).Take(here ? 8 : 1)) Want(p, keys);
        foreach (var p in FindPlan.With(f, v.Find)) if (here) Want(p, keys);
        foreach (var c in s.Left.OrderByDescending(c => c.Total).ThenBy(c => c.P.P.Name, StringComparer.Ordinal).Take(most)) Want(c.P, keys);
        if (!all.TryGetValue(n.At.Key, out var crowd) || (v.Find.From & Src.Leagues) == 0) return;
        bool dear = (v.Find.Cuts & Cut.Price) == 0 || v.Find.Way == DealWay.Loan; int by = HashCode.Combine(_crowdAt, string.Join(",", v.Find.W), dear, here);
        if (Topped.TryGetValue(n.At.Key, out int was) && was == by) return; Topped[n.At.Key] = by;
        HashSet<string> ids = null;
        foreach (var w in FindRule.Top(crowd, v.Find.W, f.Purse, dear, here ? Best : Ahead / 2, here ? Others : 2))
        {
            if (w.Id == "" || !Met.Add(w.Id)) continue;
            ids ??= new HashSet<string>(f.Found.Select(p => p.Id)); if (ids.Contains(w.Id) || (w.Tag as RecruitStore.Man)?.Src is not { } src) continue;
            var p = new Prospect { By = By.Data, Id = w.Id }; p.P.Name = w.Name; p.P.Raw = w.Raw; p.Tag = p.P.Ref = src.Get();
            Todo.Enqueue(new Man { P = p, Src = src, Keys = keys, Who = w });
        }
    }

    private static void Want(Prospect p, string[] keys)
    {
        if (!Asked.TryGetValue(p, out var had)) { Asked[p] = new HashSet<string>(keys); Todo.Enqueue(new Man { P = p, Keys = keys }); return; }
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
        if (m.Words) { Written(a, src, d); a.Pump(until); return; }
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
        a.Text(src, "InjuriesPercentageMissedString", s => { double n = OwnRule.Figure(s); if (n is >= 0 and <= 100) { d.Missed = n; f.Told |= Told.Missed; } });
        bool hurt = false; a.Ask(src, "IsInjured", x => { if (!ClubAsk.Yes(x) || hurt) return; hurt = true; Hurt(a, src, d, f); });
        if (p.Ours) { a.Pump(until); return; }
        double is_ = double.NaN, of = double.NaN;
        void Known() { if (is_ >= 0 && of > 0) { d.Known = Math.Clamp(is_ / of * 100, 0, 100); f.Told |= Told.Known; } }
        a.Num(src, "ScoutingKnowledgeLevel.ActualValue", n => { is_ = n; Known(); }); a.Num(src, "ScoutingKnowledgeLevel.MaxValue", n => { of = n; Known(); });
        bool? needed = null; string chance = "";
        void Permit() { d.Allowed = FindRule.Allowed(needed, chance); d.Permit = needed == false ? "Not needed" : chance; if (needed != null || d.Allowed != 0) f.Told |= Told.Permit; }
        a.Ask(src, "RequiresPlayingWorkPermit", x => { string s = ClubAsk.Str(x); if (double.IsNaN(ClubAsk.Number(x)) && !s.Equals("true", StringComparison.OrdinalIgnoreCase) && !s.Equals("false", StringComparison.OrdinalIgnoreCase)) return; needed = ClubAsk.Yes(x); Permit(); });
        a.Text(src, "WorkPermitChance", s => { if (s == "") return; if (Permits.Count < 20) Permits.Add(s); if (s.Any(char.IsLetter) || s.Contains('%')) { chance = s; Permit(); } });
        void Interested(string s) { if (s == "") return; if (Interest.Count < 20) Interest.Add(s); if (FindRule.Joins(s) is { } j) { d.Joins = j; f.Told |= Told.Joins; } }
        const string report = "PlayerReportForContextTeam.ScoutedTransferInfo.ExpectedTransferInterest.";
        a.Text(src, report + "ShortString", Interested); a.Text(src, report + "LongString", s => { if (d.Joins == null) Interested(s); }, false);
        a.Text(src, "Personality", s => { if (s == "") return; d.Person = s; f.Told |= Told.Person; });
        string status = "", loan = "";
        void Listed() { (d.ForSale, d.ForLoan) = FindRule.Offered(status, loan); }
        a.Text(src, "TransferStatusDetails.TransferStatusDescription", s => { if (s == "") return; status = s; d.Status = s; f.Told |= Told.Status; Listed(); });
        a.Text(src, "LoanStatusDetails.TransferStatusDescription", s => { loan = s; Listed(); }, false);
        a.Pump(until);
    }
    private static void Hurt(ClubAsk a, TypedValue src, Depth d, Recruiting f)
    {
        void Days(double n, bool left) { if (n is < 0 or > 2000 || !left && d.Back >= 0) return; d.Back = (int)n; f.Told |= Told.Back; }
        a.Num(src, "CurrentInjury.InjuryReturnDays", n => Days(n, true)); a.Num(src, "CurrentInjury.InjuryDurationDays", n => Days(n, false), false);
        a.Text(src, "CurrentInjury.InjuryDescription", s => d.Hurt = s);
    }
    private static void Written(ClubAsk a, TypedValue src, Depth d)
    {
        const string of = "PlayerReportForContextTeam.ScoutedProConsList.";
        foreach (var (list, into) in new[] { ("ProsList", d.Pros), ("ConsList", d.Cons) })
            a.List(src, of + list, rows => { into.Clear(); for (int i = 0; i < rows.Count; i++) { int k = i; into.Add(""); a.Text(rows[i], "ProConsShortString", s => { if (k < into.Count) into[k] = s; }); } }, true, null, 8);
    }

    // FM has had its time for a player: what came stands in the place of what was known before
    private static void Came(Recruiting f, Man m)
    {
        var p = m.P; var d = m.D; _news = true; _told |= f.Told;
        if (m.Words) { p.More.Pros.Clear(); p.More.Pros.AddRange(d.Pros.Where(s => s != "")); p.More.Cons.Clear(); p.More.Cons.AddRange(d.Cons.Where(s => s != "")); if (p.More.Pros.Count > 0) _told = f.Told |= Told.Pros; return; }
        if (m.Part) { foreach (var (k, v) in d.At) p.More.At[k] = v; p.More.For.UnionWith(m.Keys); return; }
        foreach (var (k, v) in p.More.At) if (!m.Keys.Contains(k)) d.At.TryAdd(k, v);      // of another role, read before
        d.Pros.AddRange(p.More.Pros); d.Cons.AddRange(p.More.Cons);
        d.For.UnionWith(p.More.For); d.For.UnionWith(m.Keys); d.Day = f.Today;
        d.In = d.Asked = true; p.More = d; if (p.Id != "") { Kept[p.Id] = d; if (Kept.Count > 3000) Kept.Clear(); }
        if (m.Who == null) return;
        RecruitRead.Figures(p, m.Who); Asked[p] = new HashSet<string>(m.Keys);
        if (!p.Known || !ReferenceEquals(RecruitRule.Join(f, p), p)) return;
        More.Add(p); Out.AddPrivate(new List<string> { p.P.Name });
        Posn.Nearest(f.Needs, p.Mask, Posn.Parse(p.Words))?.Targets.Add(p);
    }

    // ---- the roles -----------------------------------------------------------------------------------------------------------------------------------

    private sealed class Seat { public TypedValue Row, Who; public int Slot = -1; public readonly int[] Where = new int[2]; public readonly double[] No = { double.NaN, double.NaN }; public readonly TypedValue[] Role = new TypedValue[2]; public readonly string[] Name = { "", "" }; }
    private sealed class Job { public bool With; public double No = double.NaN; public string Name = ""; public TypedValue Value; public List<string> Keys = new(); public bool Asked; }
    private static ClubAsk _r;
    private static TypedValue _tactic;
    private static readonly List<Seat> _seats = new();
    private static List<Seat> _next;
    private static readonly Dictionary<(int Slot, bool With), List<Job>> _offers = new();
    private static readonly List<Job> Roles = new();                     // every role met, with what it needs: the same for everybody
    private static float _roleAt = -100f, _roleStage;
    private static int _stage, _way = 1;
    private static readonly Queue<Action> _offering = new();
    private static readonly List<string> _private = new();

    private static ClubAsk.Place Names(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, null, null, more.Append(("teamrequestingreport", ClubOurs.Team)).ToArray());

    private static void AskRoles(Recruiting f, FindView q, float now)
    {
        _roleAt = _roleStage = now; _stage = 1; _next = new(); _tactic = null; var a = _r = new ClubAsk("find roles");
        a.At = Names(("inpossession", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)));
        // FM's own list of those you aren't interested in, which its player menu puts them on
        _refused = null; _refusedOf = q;
        a.List(ClubOurs.Human, "NotInterestedList", rows => { var l = _refused = new HashSet<string>(); foreach (var r in rows) a.Ask(r, "Name", x => { string raw = x.AsString() ?? "", s = ClubRead.Said(Fm.Text(raw)), id = Faces.Id(raw, s) ?? ""; if (id == "") return; _private.Add(s); l.Add(id); }, false); }, false, null, 120);
        a.Ask(ClubOurs.Team, "Tactic", v =>
        {
            if (_tactic != null || v.Get() == null) return;
            _tactic = Fm.Rewrap(v); var at = Names(("inpossession", TypedValue.Create(true)), ("boolean", TypedValue.Create(true)), ("tactic", _tactic));
            a.List(_tactic, "TacticalPositionsCombined", rows =>
            {
                if (_stage != 1) return; _next.Clear();
                foreach (var row in rows)
                {
                    var s = new Seat { Row = row }; _next.Add(s);
                    a.Num(row, "TeamSelectionIndex", n => s.Slot = (int)n, true, at); a.Ask(row, "Player", x => s.Who = x.Get() == null ? null : Fm.Rewrap(x), false, at);
                    for (int i = 0; i < 2; i++)
                    {
                        int side = i; string of = side == 0 ? "IP" : "OOP";
                        a.Ask(row, of + "Position", x => { double n = ClubAsk.Number(x); s.Where[side] = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(x)) : (int)n; }, true, at);
                        a.Ask(row, of + "Role", x => { s.Role[side] = TypedValue.CreateCopyFrom(x); s.No[side] = ClubAsk.Number(x); }, true, at);
                        a.Text(row, of + "Role.TacticsRoleName", x => { if (x != "") s.Name[side] = x; }, false, at); a.Text(row, of + "Role.Name", x => { if (x != "" && s.Name[side] == "") s.Name[side] = x; }, false, at);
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
        _roleStage = now;
        switch (_stage)
        {
            case 1:
                _asks += _r.Count; _r.End(); _r = null; Refused(); if (_private.Count > 0) { Out.AddPrivate(_private.Distinct().ToList()); _private.Clear(); }
                if (_next.Count(s => s.Slot >= 0 && s.Where[0] + s.Where[1] != 0) < 8) { if (_seats.Count == 0) { Note($"the tactic's places didn't come ({_next.Count}): roles by position only"); _seats.Add(new Seat()); } return; }      // those read before stay
                _seats.Clear(); _seats.AddRange(_next); _stage = 2; _r = new ClubAsk("find roles") { At = Names() };
                // what else can be played in each of our positions: asked of the first place in it
                _offers.Clear(); var at = FindRule.Stand(f.Needs, _seats.Select(s => (s.Where[0], s.Where[1])).ToList());
                foreach (int n in at.Where(i => i >= 0).Distinct()) { var s = _seats[Array.IndexOf(at, n)]; _offering.Enqueue(() => Offer(s, true)); _offering.Enqueue(() => Offer(s, false)); }
                return;
            case 2:
                foreach (var l in _offers.Values) foreach (var j in l.ToList()) { var r = Role(j.With, j.No, j.Name, j.Value); if (r == null) l.Remove(j); else l[l.IndexOf(j)] = r; }
                foreach (var s in _seats) for (int i = 0; i < 2; i++) if (s.Role[i] != null) Role(i == 0, s.No[i], s.Name[i], s.Role[i]);
                Hand(f); _news = true; _stage = 3; _asks += _r.Count; _r.End(); _r = new ClubAsk("find roles") { At = Names() }; Needs(f); return;
            case 3:
                Hand(f); _news = true; _asks += _r.Count; _r.End(); _r = null; int with = Roles.Count(j => j.Keys.Count >= 4);
                // FM names no key attributes: as its training page marks them for a role, which is known to answer
                if (with == 0 && _way == 1 && Roles.Count > 0) { _way = 2; foreach (var j in Roles) j.Asked = false; _r = new ClubAsk("find roles") { At = Names() }; Needs(f); return; }
                Say(f, with); return;
        }
    }
    // FM's list as it is now: who was taken off it there is looked at again here
    private static HashSet<string> _refused; private static FindView _refusedOf;
    private static void Refused()
    {
        if (_refused == null || _refusedOf == null) return;
        var q = _refusedOf; q.Back.IntersectWith(_refused); _refused.ExceptWith(q.Back);
        if (!q.Fms.SetEquals(_refused)) { q.Fms.Clear(); q.Fms.UnionWith(_refused); _news = true; }
        _refused = null;
    }

    private static string _said = "";
    private static void Say(Recruiting f, int with)
    {
        string s = $"{_seats.Count} places, {Roles.Count} roles ({Roles.Count(j => j.Name != "")} named), what they need known of {with} (way {_way}); positions with roles {f.Needs.Count(n => n.With.Count > 0)} of {f.Needs.Count}";
        if (s != _said) Note(_said = s);
    }

    private static void Offer(Seat s, bool side)
    {
        {
            var at = Names(("inpossession", TypedValue.Create(side)), ("teamselectionindex", TypedValue.Create(s.Slot)), ("tactic", _tactic)); var l = _offers[(s.Slot, side)] = new List<Job>();
            _r.List(_tactic, "AvailableRolesOnlyDropdown", rows =>
            {
                l.Clear();
                foreach (var r in rows)
                {
                    var j = new Job { With = side }; l.Add(j);
                    void Value(TypedValue v) { double n = ClubAsk.Number(v); if (j.Value == null || double.IsNaN(j.No) && !double.IsNaN(n)) { j.Value = double.IsNaN(n) ? Fm.Rewrap(v) : TypedValue.CreateCopyFrom(v); j.No = n; } }
                    _r.Ask(r, "PropertyValue", Value, true, at); _r.Ask(r, "Role", Value, false, at); _r.Ask(r, "PropertyValue.Role", Value, false, at);
                    void Name(string x) { if (x != "" && j.Name == "") j.Name = x; }
                    _r.Text(r, "PropertyValue.TacticsRoleName", Name, true, at); _r.Text(r, "TacticsRoleName", Name, false, at); _r.Text(r, "Name", Name, false, at);
                }
            }, true, at, 24);
        }
    }

    // One entry a role, whoever named it; null: neither its number nor its name is known
    private static Job Role(bool with, double no, string name, TypedValue value)
    {
        if (no == 0 || double.IsNaN(no) && name == "" || value == null) return null;
        var j = Roles.Find(r => r.With == with && (!double.IsNaN(no) && !double.IsNaN(r.No) ? r.No == no : r.Name != "" && string.Equals(r.Name, name, StringComparison.OrdinalIgnoreCase)));
        if (j == null) Roles.Add(j = new Job { With = with, No = no, Value = value });
        if (double.IsNaN(j.No) && !double.IsNaN(no)) { j.No = no; j.Value = value; }
        if (j.Name == "") j.Name = name;
        return j;
    }
    private static string Called(Job j) => j.Name != "" ? j.Name : FindRule.Plain(RoleNames.Of(j.With, j.No));

    // What each role needs, in FM's words for the attributes
    private static readonly string[] Groups = { "Technical", "Mental", "Physical", "Goalkeeping" };
    private static void Needs(Recruiting f)
    {
        var who = _seats.Select(s => s.Who).FirstOrDefault(w => w != null) ?? (f.Own.Select(p => p.P.Ref as Il2CppSystem.Object).FirstOrDefault(o => o != null) is { } o ? Fm.AsTyped(o) : null);
        if (who == null || _tactic == null) return;
        foreach (var j in Roles)
        {
            if (j.Asked || j.Value == null) continue;
            j.Asked = true; j.Keys.Clear(); var job = j; _offering.Enqueue(() => Needs(job, who));
        }
    }
    private static void Needs(Job j, TypedValue who)
    {
        var at = Names(("inpossession", TypedValue.Create(j.With)), ("rolemask", j.Value), ("role", j.Value), ("person", who), ("player", who), ("tactic", _tactic));
        void Add(string s) { if (PlayerCols.Like(s) is { } k && !j.Keys.Contains(k)) j.Keys.Add(k); }
        if (_way == 1) { _r.List(_tactic, "KeyAttributesForRole", rows => { foreach (var r in rows) { _r.Text(r, "AttributeTypeInfo.Name", Add, true, at); _r.Text(r, "Name", Add, false, at); } }, true, at, 24); return; }
        foreach (string g in Groups)
            _r.List(who, "Attributes" + g, rows => { foreach (var r in rows) { string n = ""; double mark = double.NaN; void Set() { if (n != "" && mark == 3) Add(n); } _r.Text(r, "AttributeTypeInfo.Name", s => { n = s; Set(); }, true, at); _r.Num(r, "AttributeTypeInfo.AttributeHighlightCategory", x => { mark = x; Set(); }, false, at); } }, true, at, 24);
    }

    // The roles to the positions: those the eleven play there first
    private static void Hand(Recruiting f)
    {
        if (_seats.Count < 2 || Roles.Count == 0) return;
        var at = FindRule.Stand(f.Needs, _seats.Select(s => (s.Where[0], s.Where[1])).ToList());
        for (int k = 0; k < f.Needs.Count; k++)
        {
            var n = f.Needs[k]; n.With.Clear(); n.Without.Clear();
            for (int side = 0; side < 2; side++)
            {
                bool with = side == 0; var to = with ? n.With : n.Without;
                void Put(Job j, bool own) { if (j == null || Called(j) == "") return; long mask = Mark(j); if (!to.Exists(r => r.Mask == mask)) to.Add(new TacticRole { Mask = mask, With = with, Name = Called(j), Keys = j.Keys.ToArray(), Own = own }); }
                var here = Enumerable.Range(0, _seats.Count).Where(i => at[i] == k).Select(i => _seats[i]).ToList();
                foreach (var s in here) if (s.Role[side] != null) Put(Role(with, s.No[side], s.Name[side], s.Role[side]), true);
                foreach (var s in here) if (_offers.TryGetValue((s.Slot, with), out var l)) foreach (var j in l) Put(j, false);
            }
        }
    }
    // FM's number of the role, or one made of its name
    private static long Mark(Job j)
    {
        if (!double.IsNaN(j.No)) return (long)j.No;
        ulong h = 1469598103934665603; foreach (char c in j.Name.ToLowerInvariant()) h = (h ^ c) * 1099511628211; return (long)(h >> 2) | 1;
    }

    // ---- who was turned down -------------------------------------------------------------------------------------------------------------------------

    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-find.txt");
    private static TurnedBook _book; private static string _career = "";

    // Those of this career, once it is known which it is
    private static void Turned(FindView q)
    {
        if (_career == "")
        {
            if (MarkPages.Career == "") return;
            _career = MarkPages.Career.Replace('\t', ' ').Replace('\n', ' ');
            if (_book == null) { string s = ""; try { if (File.Exists(FilePath)) s = File.ReadAllText(FilePath); } catch (Exception e) { Note("who was turned down could not be read: " + Hover.FirstLine(e.Message)); } _book = TurnedBook.Read(s); }
            foreach (string id in _book.Of(_career)) if (q.Turned.Add(id)) _news = true;
        }
    }
    internal static void Keep(FindView q)
    {
        if (_career == "" || _book == null) return;
        _book.Put(_career, q.Turned);
        try { File.WriteAllText(FilePath + ".new", "# Players turned down on Find Players, by career\n" + _book.Write()); File.Move(FilePath + ".new", FilePath, true); }
        catch (Exception e) { Note("who was turned down could not be kept: " + Hover.FirstLine(e.Message)); }
    }
}
