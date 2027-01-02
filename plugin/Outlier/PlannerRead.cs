using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;
using UnityEngine;

namespace Outlier;

// What the Squad Planner's page knows of FM's plan (PlannerPages shows it, PlannerWrite changes it). Everything is asked for in parts, and each part is let go as soon as it has been answered: while
// the page stands there nothing of it is open with FM, and nothing at all once it is left (coordinator 1 Jan 2027: Continue became slower in 0.57.0 while many asks were open). Read anew after a
// Continue, on coming back and after every change; until then what was read stays. Log: "planner page:".
//
// FM's: Team.Manager.SquadPlanner, CurrentFullSquadPositionPlans for a season (SquadPlanType 0, 1, 2), a tactic and a judge: every position with its players in order. It names the first
// three of each. All of them come from CurrentPlan, for one place alone. TRAP: FM takes the season, tactic and position of a change from the first ask for CurrentPlan that is open. So those here are
// gone, with their places, before anything is sent, and none is made while something is (PlannerWrite, PlannerAim).
internal static class PlannerRead
{
    internal static PlanFacts F = new(); internal static int Version, Asks; internal static List<string>[][] Said = PlannerRule.None(0);      // Said: FM's plans as read last, which the page may be ahead of
    internal static TypedValue Planner, Judge; internal static int Came;       // Came: how often the plans have been read
    private static void Note(string s) { if (_notes++ < 40) Out.Line("planner page: " + s); } private static int _notes;

    // ---- a part that is asked for, and let go once it is in ------------------------------------------------------------------------------------------------------------------------

    private sealed class Part { public string Key = ""; public ClubAsk A; public float At, Cap = 4f; public Action Done, Over; }
    private static readonly List<Part> Open = new(); private static readonly Dictionary<string, float> In = new(); private static readonly HashSet<string> Old = new();
    internal static bool Has(string key) => In.ContainsKey(key); internal static bool Reading(string key) => Open.Exists(p => p.Key == key); internal static bool Busy => Open.Count > 0;
    internal static void Again(string key) => Old.Add(key); internal static float When(string key) => In.TryGetValue(key, out float t) ? t : -100f;
    private static ClubAsk Part_(string key, float cap, ClubAsk.Place at, Action done) { var a = new ClubAsk("squad planner " + key.Split(':')[0]) { Stays = true, At = at }; Open.Add(new Part { Key = key, A = a, At = Time.realtimeSinceStartup, Cap = cap, Done = done }); return a; }
    internal static int OpenNow => Open.Sum(p => p.A.Count);
    private static bool Due(string key) => !Reading(key) && (!Has(key) || Old.Contains(key));
    internal static ClubAsk.Place At(params (string, TypedValue)[] more) => ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true, null, more.Append(("judge", Judge)).ToArray());

    internal static void Step(float now, long until)
    {
        for (int i = 0; i < Open.Count; i++)
        {
            var p = Open[i]; if (!p.A.Empty) p.A.Pump(until); if (!p.A.Settled(now, now - p.At > p.Cap * 0.6f, p.Cap)) continue;
            Open.RemoveAt(i--); In[p.Key] = now; try { p.Done(); } finally { Asks += p.A.Count; p.A.End(); p.Over?.Invoke(); } Version++; if (_told++ < 24) Note($"{p.Key}: {p.A.Count} asks in {(now - p.At) * 1000:0} ms{(p.A.AllIn ? "" : ", not answered: " + p.A.Missing)}");
        }
    }
    private static int _told;
    // Nothing of it stays open: how many were. What is half read is read again the next time
    internal static int End() { int n = Open.Sum(p => p.A.Count); foreach (var p in Open) { Old.Add(p.Key); p.A.End(); p.Over?.Invoke(); } Open.Clear(); _wants.Clear(); _seen = -1; _asked.ExceptWith(_asking); _asking.Clear(); return n; }
    internal static void Stale() { foreach (string k in In.Keys) Old.Add(k); _asked.Clear(); _places.Clear(); }
    internal static void NewSave() { End(); In.Clear(); Old.Clear(); F = new(); Said = PlannerRule.None(0); Planner = Judge = null; Numbers.Clear(); _asked.Clear(); _places.Clear(); PlannerRule.Said.Clear(); _plan = null; Kept = Searching = false; _bare.Clear(); Came = 0; _told = 0; _seen = -1; Version++; }

    // ---- what the page wants ------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<int, TypedValue> Numbers = new(); internal static TypedValue Tactic(int no) => Numbers.TryGetValue(no, out var v) ? v : TypedValue.Create(no);      // a tactic's number as FM gives it
    internal static string Id(TypedValue v) { var (kind, no) = ClubAsk.Record(v); return no < 0 ? "" : $"{kind}:{no}"; }

    // page: the tactic FM's own page looks at (-1: not known)
    private static int _seen = -1;
    // Kept: the tactic is the one looked at here, chosen or seen, and not FM's page's to change. Searching: for the first one with somebody in its plan
    internal static bool Kept, Searching; private static readonly List<int> _bare = new(); private static string Named => F.Tactics.Find(t => t.No == F.Tactic).Name ?? "";
    internal static void Keep(int tactic) { F.Tactic = tactic; Kept = true; Searching = false; _asked.Clear(); _bare.Clear(); Old.Add("plans"); }
    private static bool Elsewhere(List<string>[][] plans, int tactic)
    {
        if (Kept || Came > 0 && !Searching || F.Tactics.Count < 2) return false; bool any = plans.Any(s => s.Any(l => l.Count > 0)); if (any) { if (Searching) { Kept = true; Note($"the tactic FM's page is at has an empty plan: {tactic} has one"); } Searching = false; return false; }
        if (!_bare.Contains(tactic)) _bare.Add(tactic); int next = PlannerRule.Next(F.Tactics.Select(t => t.No), _bare); Searching = next >= 0; if (next < 0) { Came = Math.Max(Came, 1); if (tactic == _bare[0]) return false; next = _bare[0]; } F.Tactic = next; _asked.Clear(); Old.Add("plans"); return true;
    }
    internal static void Want(PlannerView v, float now, int page, int stamp)
    {
        if (Due("base")) Base(); if (Planner == null || Judge == null || F.Tactics.Count == 0) return; if (page >= 0 && !Searching && F.Tactics.Exists(t => t.No == page) && page != F.Tactic || F.Tactic < 0) { F.Tactic = page >= 0 ? page : F.Tactics[0].No; Old.Add("plans"); _asked.Clear(); }
        if (Due("plans") && !PlannerWrite.Sending) Plans(); if (Due("men")) Men(); if (Due("eleven")) Eleven(); if (v.From == "short" && v.Mode == "pitch" && Due("short")) Short(); if (v.From == "ask" && v.Mode == "pitch" && Due("asks")) Suggests(v.Season); if (v.Mode == "list" && PlannerPlan.Formed(v) && Has("eleven") && Due("form")) Form();
        if (!Has("plans") || F.Lists.Count == 0) return; stamp = HashCode.Combine(stamp, Version, PlannerWrite.Version); if (stamp == _seen) { Stars(now); return; } _seen = stamp;      // looked through only when something is another
        // the stars: those in the plan, the one who is carried in every place, and those who could be added where one is looked at
        for (int s = 0; s < PlannerRule.Seasons; s++) for (int l = 0; l < F.Lists.Count; l++) foreach (string id in F.Plans[s][l]) Star(id, s, l); if (v.Drag != "") for (int s = 0; s < PlannerRule.Seasons; s++) if (v.Mode == "all" || s == v.DragSeason) for (int l = 0; l < F.Lists.Count; l++) Star(v.Drag, s, l);
        if (v.Mode == "pitch" && v.From != "ask" && v.Seat >= 0 && v.Seat < F.Seats.Count && Has("men")) foreach (var m in PlannerRule.Others(F, v.Season, F.Seats[v.Seat], v.From == "squad", v.Filter).Take(70)) Star(m.Id, v.Season, F.Seats[v.Seat].List);
        Stars(now);
    }

    private static void Base()
    {
        var tactics = new List<(string Name, int No, object Row)>(); TypedValue planner = null, judge = null; (int, int, int) day = default; var a = Part_("base", 3f, ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), () =>
        {
            tactics.RemoveAll(t => t.Name == "" || t.No < 0); if (planner != null) Planner = planner; if (judge != null) Judge = judge; if (tactics.Count > 0) { int was = F.Tactic, still = was < 0 ? -1 : PlannerRule.Still(Named, was, tactics); F.Tactics.Clear(); F.Tactics.AddRange(tactics); if (still != was) { F.Tactic = still; if (still < 0) Kept = false; Old.Add("plans"); _asked.Clear(); PlannerWrite.Others(); } } if (day.Item1 > 0) F.Today = day; F.Team = ClubOurs.Team; Old.Remove("base");
            if (Planner == null || F.Tactics.Count == 0) Note($"FM gave no planner to read ({Planner != null}, {F.Tactics.Count} tactics, a judge {Judge != null})");
        });
        a.List(ClubOurs.Team, "SquadPlannerTacticDropdown", rows => { tactics.Clear(); for (int i = 0; i < rows.Count; i++) { int at = i; tactics.Add(("", -1, rows[i])); a.Ask(rows[i], "PropertyValue", x => { double n = ClubAsk.Number(x); if (!double.IsNaN(n) && at < tactics.Count) { tactics[at] = tactics[at] with { No = (int)n }; Numbers[(int)n] = TypedValue.CreateCopyFrom(x); } }); a.Text(rows[i], "DisplayValue", x => { if (at < tactics.Count) tactics[at] = tactics[at] with { Name = x }; }); } }, most: 12);
        a.Ask(ClubOurs.Team, "Manager.SquadPlanner", x => { if (x.Get() != null) planner = Fm.Rewrap(x); }); a.Ask(ClubOurs.Team, "AssistantManagerOrBestCoach", x => { if (x.Get() != null) judge = Fm.Rewrap(x); });
        Fm.Once("game.CurrentGameDate", x => { var d = ContractPlan.GameDate(x?.AsString() ?? ""); if (d.Year > 0) { day = F.Today = (d.Year, d.Month, d.Day); Version++; } });
    }

    // ---- the plans -----------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Row { public int Mask; public double Role = double.NaN; public TypedValue MaskOf, RoleOf; public List<TypedValue> Men = new(); public bool In, Asked, Cut; }
    private static List<Row>[] _plan; private static readonly List<ClubAsk.Place> _only = new(); private static int _mute; internal static readonly HashSet<(int Season, int List)> Cut = new();
    // To ask the plan of one place from. Whoever makes one takes it away again (Fm.Drop)
    internal static ClubAsk.Place Plan(int season, int tactic, TypedValue mask) { var p = At(("squadplantype", TypedValue.Create(season)), ("tacticindex", Tactic(tactic)), ("positionindex", mask), ("showallpositions", TypedValue.Create(false))); p.Ours = false; return p; }
    private static void Plans()
    {
        Old.Remove("plans"); int tactic = F.Tactic; var got = _plan = new List<Row>[PlannerRule.Seasons]; var a = Part_("plans", 4f, null, () => Take(got, tactic)); Open[^1].Over = () => { foreach (var p in _only) Fm.Drop(p.Key, new()); _only.Clear(); };
        for (int i = 0; i < PlannerRule.Seasons; i++)
        {
            int s = i; var at = At(("squadplantype", TypedValue.Create(s)), ("tacticindex", Tactic(tactic)));
            a.List(Planner, "CurrentFullSquadPositionPlans", rows =>
            {
                var l = got[s] = new(); foreach (var r in rows)
                {
                    var o = new Row(); l.Add(o);
                    // the rest of a list that may go on
                    void Rest()
                    {
                        if (!o.In || o.MaskOf == null || o.Asked || o.Men.Count < PlannerRule.First) return; o.Asked = o.Cut = true; if (_mute >= 2) return; var only = Plan(s, tactic, o.MaskOf); _only.Add(only);
                        a.List(Planner, "CurrentPlan.Players", m => { if (!m.Take(o.Men.Count).Select(Id).SequenceEqual(o.Men.Select(Id))) return; o.Men = m; o.Cut = false; }, true, only, PlannerRule.Most);
                    }
                    a.Ask(r, "Position", x => { double n = ClubAsk.Number(x); o.Mask = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(x)) : (int)n; o.MaskOf = TypedValue.CreateCopyFrom(x); Rest(); }, true, at); a.Ask(r, "Role", x => { o.Role = ClubAsk.Number(x); o.RoleOf = TypedValue.CreateCopyFrom(x); }, true, at);
                    a.List(r, "Players", m => { if (o.Asked) return; o.Men = m; o.In = true; Rest(); }, true, at, PlannerRule.Most);
                }
            }, true, at, 40);
        }
    }
    private static void Take(List<Row>[] got, int tactic)
    {
        if (!ReferenceEquals(got, _plan) || tactic != F.Tactic) { Old.Add("plans"); return; } foreach (var l in got) l?.RemoveAll(r => r.Mask == 0 || Posn.Of(RecruitRule.Base(r.Mask)) == null);
        var first = got.FirstOrDefault(l => l is { Count: > 0 }); if (first == null) { if (Elsewhere(PlannerRule.None(0), tactic)) return; Note("FM gave no plan for this tactic"); if (F.Lists.Count == 0) F.PlansIn = Came > 0; Came++; return; }
        // a place whose players FM hasn't named isn't one without players: what was known of it stays, and it is read again
        int dumb = got.Sum(l => l?.Count(r => !r.In) ?? 1); if (dumb > 0 && _dumb++ < 3) { Old.Add("plans"); Note($"{dumb} positions without an answer: read again"); if (F.PlansIn) return; } if (dumb == 0) _dumb = 0;
        int asked = got.Sum(l => l?.Count(r => r.Asked) ?? 0), cut = got.Sum(l => l?.Count(r => r.Cut) ?? 0); if (asked > 0) _mute = cut == asked ? _mute + 1 : 0; if (cut > 0 && _cuts++ < 4) Note($"{cut} of {asked} places of three or more named no more than their first three"); var cuts = new HashSet<(int, int)>();
        // the lists, as the first season has them. Alike twice: the first of one season is the first of another
        var lists = first.Select(r => new PlanList { Mask = r.Mask, Role = r.Role, MaskOf = r.MaskOf, RoleOf = r.RoleOf }).ToList(); var plans = PlannerRule.None(lists.Count);
        for (int s = 0; s < got.Length; s++)
        {
            var left = got[s]?.ToList() ?? new(); for (int i = 0; i < lists.Count; i++) { int at = left.FindIndex(r => r.Mask == lists[i].Mask && r.Role.Equals(lists[i].Role)); if (at < 0) at = left.FindIndex(r => r.Mask == lists[i].Mask); if (at < 0) continue; foreach (var m in left[at].Men) { string id = Id(m); if (id == "") continue; Meet(m, id); if (!plans[s][i].Contains(id)) plans[s][i].Add(id); } if (left[at].Cut) cuts.Add((s, i)); left.RemoveAt(at); }
        }
        // Two rows of one position hold the same players where FM keeps one list for both: then it is one list
        for (int i = lists.Count - 1; i > 0; i--) { int j = lists.FindIndex(0, i, l => l.Mask == lists[i].Mask); if (j < 0 || !plans.All(p => p[i].SequenceEqual(p[j]))) continue; if (_twice++ == 0) Note($"FM lists {Posn.Of(RecruitRule.Base(lists[i].Mask))?.Pill} twice with the same players: one list for both"); lists.RemoveAt(i); plans = plans.Select(p => p.Where((_, q) => q != i).ToArray()).ToArray(); cuts = cuts.Where(c => c.Item2 != i).Select(c => (c.Item1, c.Item2 > i ? c.Item2 - 1 : c.Item2)).ToHashSet(); }
        if (Elsewhere(plans, tactic)) return;
        bool other = F.Lists.Count != lists.Count || F.Lists.Zip(lists).Any(q => q.First.Mask != q.Second.Mask || !q.First.Role.Equals(q.Second.Role)); if (other) { F.Stars.Clear(); _asked.Clear(); _places.Clear(); PlannerWrite.Others(); }
        F.Lists.Clear(); F.Lists.AddRange(lists); Cut.Clear(); Cut.UnionWith(cuts); Said = plans; Came++; if (!PlannerWrite.Ahead || other) F.Plans = PlannerRule.Copy(plans); PlannerRule.Seat(F); F.PlansIn = true;
        if (Came < 4) Note($"{first.Count} positions of FM's, {lists.Count} lists, {F.Seats.Count} places; players {string.Join(", ", plans.Select(p => p.Sum(l => l.Count)))}; positions {string.Join(" ", lists.Select(l => $"{l.Mask}/{l.Role:0}"))}");
    }
    private static int _dumb, _twice, _cuts;

    // ---- the players --------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, TypedValue> _met = new();
    private static PlanMan Meet(TypedValue v, string id, bool fresh = false)
    {
        if (!F.Men.TryGetValue(id, out var m)) { m = F.Men[id] = new PlanMan { Id = id }; m.P.Ref = v.Get(); m.P.Raw = ""; if (!fresh) _met[id] = v; } m.Src = v; return m;
    }
    private static void Men()
    {
        Old.Remove("men"); var ours = new HashSet<string>(); int lists = 0; var a = Part_("men", 6f, At(), () =>
        {
            if (lists > 0 && ours.Count > 0) { foreach (var m in F.Men.Values) if (m.Own && !ours.Contains(m.Id)) m.Own = false; F.MenIn = true; } else Note("FM named none of our players"); Names(); foreach (string id in ours) _met.Remove(id);
        });
        void Ours(List<TypedValue> l, bool lent) { lists++; foreach (var r in l) { string id = Id(r); if (id == "" || !ours.Add(id) && !lent) continue; var m = Meet(r, id, true); m.Own = true; m.Out = lent; Ask(a, r, m); } }
        a.List(ClubOurs.Team, "Players", l => Ours(l, false), most: 80); a.List(ClubOurs.Club, "PlayersOutOnLoan", l => Ours(l, true), most: 80);
    }
    // Those in a plan who are neither ours nor on the shortlist
    private static void Met() { if (_met.Count == 0 || Reading("met") || !F.MenIn && !Has("men")) return; var all = _met.ToList(); _met.Clear(); var a = Part_("met", 4f, At(), Names); foreach (var (id, v) in all) if (F.Man(id) is { Own: false } m) Ask(a, v, m); }
    private static void Short()
    {
        Old.Remove("short"); bool listed = false; var a = Part_("short", 6f, At(), () => { F.ShortIn = true; Names(); });
        a.Ask(ClubOurs.Human, "HumanShortlistSearchType", v =>
        {
            var at = At(("isplayerrecruitment", TypedValue.Create(true)), ("type", v)); a.List(ClubOurs.Human, "HumanPersonSearch.PersonList", l =>
            {
                if (listed) return; listed = true; foreach (var m in F.Men.Values) m.Listed = false; foreach (var r in l) { string id = Id(r); if (id == "") continue; var m = Meet(r, id, true); m.Listed = true; if (!m.Own) Ask(a, r, m); _met.Remove(id); }
            }, true, at, 120);
        });
    }
    private static void Names() => Out.AddPrivate(F.Men.Values.Where(m => m.P.Name != "").Select(m => m.P.Name).ToList());

    private static void Ask(ClubAsk a, TypedValue r, PlanMan m)
    {
        a.Named(r, "", m.P); a.Num(r, "Age", n => m.Age = n); a.Num(r, "BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); if (b != 0) { m.Best = b; m.Masks |= b; } }); a.Words(r, "PositionCombinedString", s => { if (s == "") return; m.Words = s; m.Masks = Posn.Parse(s) | m.Best; });
        void Stars(string by)
        {
            var v = new[] { double.NaN, double.NaN, double.NaN, double.NaN }; void One(int i, string path) => a.Num(r, by + path, n => { v[i] = n; var x = RecruitRule.Sure(v[0], v[1]); var y = RecruitRule.Sure(v[2], v[3]); if (x.Known && (by != "" || m.Own || !m.Now.Known)) m.Now = x; if (y.Known && (by != "" || m.Own || !m.Could.Known)) m.Could = y; });
            One(0, "CurrentAbilityStarRange.MinValue"); One(1, "CurrentAbilityStarRange.MaxValue"); One(2, "PotentialAbilityStarRange.MinValue"); One(3, "PotentialAbilityStarRange.MaxValue");
        }
        Stars(""); a.Ask(r, "IsInjured", v => m.Injured = ClubAsk.Yes(v)); if (!m.Own) { Stars("Scout"); a.Text(r, "TransferValueRange.TransferValueRangeString", s => { if (!s.Contains('{')) m.Value = s == "Not for Sale" ? "Not for sale" : s.Replace(" - ", " \u2013 "); }); return; }
        a.Text(r, "FullContract.Wage.DisplayValue", s => { if (!double.IsNaN(ContractPlan.ParseMoney(s).Value)) m.WageText = s; }); a.Text(r, "FullContract.EndDateShortText", s => { if (TransferPlan.DateOf(s) is { Year: > 0 } d) m.End = (d.Year, d.Month, d.Day); }); a.Ask(r, "IsLoanIn", v => m.In = ClubAsk.Yes(v)); a.Ask(r, "FullContract.HasAgreedRenewal", v => m.Renewed = ClubAsk.Yes(v)); a.Ask(r, "FullContract.WillLeaveAtEndOfContract", v => m.Leaving = ClubAsk.Yes(v)); a.Text(r, "FullContract.AgreedPlayingTime.DisplayValue", s => m.Playing = s, false);
    }

    // ---- who is picked now, and how they do --------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Eleven()
    {
        Old.Remove("eleven"); var rows_ = new List<(int Mask, double Role, TypedValue Who, int No)>(); var a = Part_("eleven", 3f, At(("boolean", TypedValue.Create(true)), ("teamrequestingreport", ClubOurs.Team)), () =>
        {
            if (rows_.Count(r => r.Mask != 0) < 11) { Note($"the tactic in use gave {rows_.Count} places"); return; } F.Eleven.Clear(); F.Slots.Clear(); foreach (var m in F.Men.Values) m.Pkd = ""; foreach (var (mask, role, who, no) in rows_) { string id = who == null ? "" : Id(who); F.Eleven.Add((mask, role, id)); F.Slots.Add(no); if (id != "") Meet(who, id).Pkd = Posn.Of(RecruitRule.Base(mask))?.Pill ?? ""; } if (F.PlansIn) PlannerRule.Seat(F);
        });
        TypedValue tactic = null; a.Ask(ClubOurs.Team, "Tactic", v =>
        {
            if (tactic != null || v.Get() == null) return; tactic = Fm.Rewrap(v); var at = At(("boolean", TypedValue.Create(true)), ("teamrequestingreport", ClubOurs.Team), ("tactic", tactic));
            a.List(tactic, "TacticalPositionsCombined", l =>
            {
                rows_.Clear(); for (int i = 0; i < l.Count; i++)
                {
                    int n = i; rows_.Add((0, 0, null, -1)); void Set(Func<(int Mask, double Role, TypedValue Who, int No), (int, double, TypedValue, int)> f) { if (n < rows_.Count) rows_[n] = f(rows_[n]); } double role = double.NaN; string said = ""; void Learn() { if (said != "" && !double.IsNaN(role)) PlannerRule.Said[role] = said; }
                    a.Num(l[i], "TeamSelectionIndex", x => Set(q => (q.Mask, q.Role, q.Who, (int)x)), true, at); a.Ask(l[i], "Player", x => { if (x.Get() != null) { var w = Fm.Rewrap(x); Set(q => (q.Mask, q.Role, w, q.No)); } }, true, at); a.Ask(l[i], "IPPosition", x => { double k = ClubAsk.Number(x); int mask = double.IsNaN(k) ? Spots.Mask(ClubAsk.Str(x)) : (int)k; Set(q => (mask, q.Role, q.Who, q.No)); }, true, at);
                    a.Ask(l[i], "IPRole", x => { role = ClubAsk.Number(x); Set(q => (q.Mask, role, q.Who, q.No)); Learn(); }, true, at); a.Text(l[i], "IPRole.TacticsRoleName", x => { if (x != "") { said = x; Learn(); } }, false, at); a.Text(l[i], "IPRole.Name", x => { if (said == "" && x != "") { said = x; Learn(); } }, false, at);
                }
            }, true, at, 11);
        });
    }
    private static void Form()
    {
        Old.Remove("form"); var a = Part_("form", 4f, At(("boolean", TypedValue.Create(true))), () => { }); foreach (var (_, _, id) in F.Eleven)
        {
            if (F.Man(id) is not { Src: TypedValue v } m) continue; double lo = double.NaN, hi = double.NaN; void Oop() { var s = RecruitRule.Sure(lo, hi); if (s.Known) m.Oop = s; } a.Num(v, "CurrentOutOfPossessionRoleStarRange.MinValue", n => { lo = n; Oop(); }); a.Num(v, "CurrentOutOfPossessionRoleStarRange.MaxValue", n => { hi = n; Oop(); });
            a.List(v, "LastFiveMatchesForm.LastFiveMatchesList", l => { var g = new double[l.Count]; for (int i = 0; i < l.Count; i++) { int n = i; a.Num(l[i], "MatchRating", x => { g[n] = x; if (g.All(q => q > 0)) F.Last[m.Id] = g; }); } }, most: 5);
            double e0 = double.NaN, e1 = double.NaN; var at = At(("person", v)); void Eff() { double x = double.IsNaN(e0) ? e1 : double.IsNaN(e1) ? e0 : (e0 + e1) / 2; if (!double.IsNaN(x)) F.Effect[m.Id] = x <= 10 ? x * 10 : x; } a.Num(ClubOurs.Team, "TacticalEffectivenessForPlayer.OverallEffectiveness.MinValue", n => { e0 = n; Eff(); }, true, at); a.Num(ClubOurs.Team, "TacticalEffectivenessForPlayer.OverallEffectiveness.MaxValue", n => { e1 = n; Eff(); }, true, at);
        }
    }
    private static void Suggests(int season)
    {
        Old.Remove("asks"); var l = new List<(string Name, object Row)>(); var a = Part_("asks", 3f, At(("squadplantype", TypedValue.Create(season)), ("tacticindex", Tactic(F.Tactic))), () => { F.Asks = l.Where(q => q.Name != "" && q.Row != null).ToList(); F.AsksIn = true; });
        a.List(Planner, "AskAssistantDropdown", rows => { l.Clear(); for (int i = 0; i < rows.Count; i++) { int n = i; l.Add(("", null)); a.Ask(rows[i], "PropertyValue", v => { if (n < l.Count && !double.IsNaN(ClubAsk.Number(v))) l[n] = (l[n].Name, TypedValue.CreateCopyFrom(v)); }); a.Text(rows[i], "DisplayValue", s => { if (n < l.Count) l[n] = (s, l[n].Row); }); } }, most: 6);
    }

    // ---- how good somebody is at a place, in a season -------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly HashSet<(string, int, int)> _asked = new(), _wants = new(), _asking = new(); private static readonly Dictionary<(int, int), ClubAsk.Place> _places = new();
    private static void Star(string id, int season, int list) { if (!_asked.Contains((id, season, list)) && F.Man(id)?.Src is TypedValue) _wants.Add((id, season, list)); }
    private static void Stars(float now)
    {
        Met(); if (_wants.Count == 0 || Reading("stars")) return; var go = _wants.Take(160).ToList(); _wants.Clear(); var a = Part_("stars", 3f, null, () => _asking.Clear());
        foreach (var k in go)
        {
            var (id, s, l) = k; _asked.Add(k); _asking.Add(k); if (!_places.TryGetValue((s, l), out var at)) at = _places[(s, l)] = At(("squadplantype", TypedValue.Create(s)), ("positionmask", F.Lists[l].MaskOf as TypedValue), ("rolemask", F.Lists[l].RoleOf as TypedValue));
            double lo = double.NaN, hi = double.NaN; var f = F; void Set() { var x = RecruitRule.Sure(lo, hi); if (x.Known && ReferenceEquals(f, F)) F.Stars[k] = x; } var v = (TypedValue)F.Man(id).Src; a.Num(v, "InPossessionRoleStarRangeForSquadPlannerSeason.MinValue", n => { lo = n; Set(); }, true, at); a.Num(v, "InPossessionRoleStarRangeForSquadPlannerSeason.MaxValue", n => { hi = n; Set(); }, true, at);
        }
    }
}
