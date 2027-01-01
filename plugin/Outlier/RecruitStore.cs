using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using static Outlier.RecruitPlan;

namespace Outlier;

// The players of the recruitment data list (RecruitData draws it), read ahead and kept, so that the list is there at once.
//
// Figures: our league's are those Outlier reads after a load for every percentile (League); another league's are read whole
// when it is ticked (OtherLeagues, about 2 ms a frame), and again by themselves when ours are read anew. Every percentile is
// against the player's own league and position (owner 22 Dec). Then a few facts a player: name, age, club, value, wage,
// contract, scouts' grade, on a shortlist or not: the ones FM's own pages show of any player, by the same paths. They are
// asked for in quiet moments (Idle, Calm), those on screen first.
//
// Which leagues there are is FM's own list of those the save runs (LeagueBook), or, were it not to answer, the divisions of the
// players in FM's search list. Up to twenty are listed at once; which ones is kept in outlier.cfg ([Recruitment] Leagues).
internal static class RecruitStore
{
    internal sealed class Man          // Who.Tag: FM's side of a player
    {
        public TypedValue Src;
        public Il2CppSystem.Object Person, Team;
        public List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles;
        public int Got, Asked;
        public float At;
        public bool Queued, GradeOnly, Gone;     // Gone: the league was read anew, another stands for the player
    }

    private sealed class Lg
    {
        public string Name = "";
        public bool Ours;
        public List<Who> All = new();       // on show
        public List<Who> Next;              // being made
        public int Cursor;
        public List<(string Name, string Team, float[] V, TypedValue Src)> From;
        public PeerPool Pool;
        public object Seen;                 // what All was made from
        public int Enough;                  // players with the minutes for a percentile, with figures or not
    }

    private const float GiveUp = 3f;        // some facts are never answered
    private static readonly Dictionary<string, Lg> Lgs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> Picked_ = new();        // other leagues than ours, in the order ticked
    private static bool _ours = true;                            // ours is listed
    private static readonly Dictionary<string, (TypedValue From, int Count)> Known_ = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<Who> ToAsk = new(), ToRenew = new();      // ToRenew: their facts are known from the read before
    private static readonly List<Who> Open = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> DivHandles = new();
    private static readonly Queue<TypedValue> ToPlace = new();
    private static int _homeReads = -1, _notes, _asked, _answered;
    private static float _sweep, _began = -1f, _divAt;
    private static bool _broken;

    internal static int Version { get; private set; }            // players came or went
    internal static int FactsVersion { get; private set; }       // a fact arrived
    internal static IEnumerable<Who> First;                             // the players on screen: their facts before the others'

    private static void Note(string s) { if (_notes++ < 60) Out.Line("recruitdata: " + s); }

    // ---- leagues ---------------------------------------------------------------------------------------------------------

    internal static string Home => League.Home.League;
    internal static List<string> Picked
    {
        get
        {
            var l = new List<string>();
            if (_ours && Home != "") l.Add(Home);
            l.AddRange(Picked_);
            return l;
        }
    }

    internal enum State { Ready, Reading, Unread, None }

    internal static State Of(string name)
    {
        if (None.Contains(name)) return State.None;
        // read, be it that nobody has the minutes yet (the first weeks of a season)
        if (Lgs.TryGetValue(name, out var l) && l.Seen != null) return State.Ready;
        return PeerPool.Same(name, Home) || Picked_.Contains(name) ? State.Reading : State.Unread;
    }

    // The players listed of a league
    internal static int Count(string name) => Lgs.TryGetValue(name, out var l) ? l.All.Count : 0;

    // The leagues to choose from: ours always, and none that FM turned out to have no match data of
    private static readonly HashSet<string> None = new(StringComparer.OrdinalIgnoreCase);
    internal static List<LeaguePick.Entry> Choices()
    {
        var l = LeagueBook.All.Where(e => e.Ours || !None.Contains(e.Key)).ToList();
        if (Home != "" && !l.Exists(e => PeerPool.Same(e.Key, Home))) l.Insert(0, new LeaguePick.Entry { Key = Home, Name = Home, Ours = true });
        return l;
    }

    // Where a league's teams are asked from
    private static LeagueBook.Source From(string key) => LeagueBook.Find(key)?.Tag as LeagueBook.Source;

    internal static bool Can(string key) => PeerPool.Same(key, Home) || From(key) != null && !None.Contains(key);
    // Whether a click can tick it
    internal static bool Able(string key) => Picked.Count < LeaguePick.Most && Can(key);

    internal static void Pick(string key)
    {
        var l = Picked;
        if (l.RemoveAll(p => PeerPool.Same(p, key)) == 0) { if (!Able(key)) return; l.Add(key); }
        Pick(l, false);
    }

    // The leagues listed from now on, in this order. whole: the choice made before is over with, what wasn't found of it too
    internal static void Pick(List<string> keys, bool whole)
    {
        keys = keys.Where(Can).Take(LeaguePick.Most).ToList();
        foreach (var old in Picked_) if (!keys.Exists(k => PeerPool.Same(k, old))) OtherLeagues.NoLonger(old);
        _ours = keys.RemoveAll(k => PeerPool.Same(k, Home)) > 0;
        Picked_.Clear(); Picked_.AddRange(keys);
        if (whole) Wanted.Clear();
        Choice = LeaguePick.Keep(Picked.Concat(Wanted), Home);
        try { Keep?.Invoke(Choice); } catch { }
        Version++;
    }

    // ---- the choice, kept between sessions -------------------------------------------------------------------------------

    internal static string Choice = "";                          // as outlier.cfg has it
    internal static Action<string> Keep;
    private static readonly List<string> Wanted = new();         // chosen in an earlier session, not found in this save yet
    private static bool _chosen;
    private static int _book = -1;                               // the list of leagues gone by last

    private static void Chosen()
    {
        if (!_chosen)
        {
            _chosen = true;
            Wanted.Clear(); Wanted.AddRange(LeaguePick.Kept(Choice, out _ours));
            if (Wanted.Count > 0) Note($"{Wanted.Count} other leagues chosen in an earlier session{(_ours ? "" : ", ours not")}");
            Version++;
        }
        if (_book == LeagueBook.Version || LeagueBook.All.Count == 0) return;
        _book = LeagueBook.Version;
        // another season: one that isn't run any more goes
        int n = LeagueBook.Whole ? Picked_.RemoveAll(p => LeagueBook.Find(p) == null) : 0;
        foreach (var k in Wanted.ToList())
        {
            if (LeagueBook.Find(k) is not { } e) continue;
            Wanted.Remove(k);
            if (!e.Ours && Picked.Count < LeaguePick.Most && !Picked_.Exists(p => PeerPool.Same(p, e.Key))) { Picked_.Add(e.Key); n++; }
        }
        if (LeagueBook.Whole && Wanted.Count > 0) { Note($"{Wanted.Count} of the leagues chosen before aren't run in this save"); Wanted.Clear(); }
        if (n > 0) Version++;
    }

    internal static IEnumerable<Who> Listed()
    {
        foreach (var n in Picked) if (Lgs.TryGetValue(n, out var l)) foreach (var w in l.All) yield return w;
    }

    internal static bool Waiting => Picked.Exists(n => Of(n) == State.Reading);

    // FM's own list: which leagues its players are in, from up to 1,500 of them spread over the list
    internal static void Places(Il2CppSystem.Collections.IList list)
    {
        int n = Fm.N(list);
        if (n == 0 || ToPlace.Count > 0) return;
        for (int i = 0, step = Math.Max(1, n / 1500); i < n; i += step) { var p = Fm.AsTyped(list[i]); if (p != null) ToPlace.Enqueue(p); }
        foreach (var k in Known_.Keys.ToList()) Known_[k] = (Known_[k].From, 0);
    }

    // ---- each frame ------------------------------------------------------------------------------------------------------

    // open: the list is on screen
    internal static void Tick(float now, bool open)
    {
        if (_broken || !League.Ready || MatchMode.Live) return;
        try { Step(now, open); }
        catch (Exception e) { _broken = true; NewSave(); Note("off for this session: " + Hover.FirstLine(e.Message)); }
    }

    internal static bool Broken => _broken;
    private static int _usedAt = -1;            // which read of our league was the last when the list was on screen

    private static void Step(float now, bool open)
    {
        // Find Players looks through the same leagues (after 0.55): read ahead for it as for the list, at a page's pace while it is open
        bool find = RecruitPages.FindUp;
        open |= find && Waiting;
        OtherLeagues.Awaited = open && Waiting;
        if (open || find) _usedAt = League.Reads;
        if (_homeReads != League.Reads)
        {
            if (_homeReads >= 0) LeagueBook.Stale();
            _homeReads = League.Reads; Ours();
            None.Clear();     // one FM had nothing of may be ticked again
        }
        // Somebody who keeps to FM's own list pays nothing for this one: the other leagues are read once its page is open, and
        // ahead of it for those it opens on. Again beside ours (every half hour) only when it was looked at since the last time.
        bool used = open || find || RecruitData.Open || RecruitPages.Leagues;
        if (used) Chosen();
        List<Lg> empty = null;
        foreach (var name in Picked_)
        {
            if (!Lgs.TryGetValue(name, out var l)) Lgs[name] = l = new Lg { Name = name };
            if (l.Next != null) continue;
            var got = OtherLeagues.Of(name, out bool failed);
            if (got == null)
            {
                if (failed) (empty ??= new()).Add(l);
                if (!failed && now >= _sweep && used && (open || l.All.Count == 0 || _usedAt >= League.Reads - 1) && From(name) is { } f)
                    OtherLeagues.ReadWhole(name, f.From, f.Path, LeagueBook.Find(name)?.Name ?? name);
                continue;
            }
            if (ReferenceEquals(l.Seen, got.Value.Pool)) continue;
            Begin(l, got.Value.Pool, got.Value.Players.Select(p => ("", "", p.Row, p.P)).ToList());
        }
        if (empty != null) foreach (var l in empty) Nothing(l);
        if (now >= _sweep) { _sweep = now + 0.25f; Sweep(now); }

        // at most one kind of work a frame, within what the frame has left
        long until;
        if (open) until = Idle.ForPage(3.0);
        else if (!Calm.MayRead("the recruitment list", 3f) || !Idle.Take(now, out until)) return;
        foreach (var l in Lgs.Values) if (l.Next != null) { Make(l, until); return; }
        if (used) LeagueBook.Tick(now, until, () => Known_.Select(k => (k.Key, k.Value.From)).Concat(OtherLeagues.Met.Where(m => !Known_.ContainsKey(m.Key)).Select(m => (m.Key, m.Value))));
        if (First != null)
            foreach (var w in First)
            {
                if (((Man)w.Tag).Asked > 0) continue;
                Ask(w, now);
                if (System.Diagnostics.Stopwatch.GetTimestamp() >= until) return;
            }
        while (ToPlace.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until) Place(ToPlace.Dequeue());
        // never more than FM answers in good time: a page's own asks stand in the same queue
        while (ToAsk.Count > 0 && Open.Count < 100 && System.Diagnostics.Stopwatch.GetTimestamp() < until)
        {
            var w = ToAsk.Dequeue();
            var m = (Man)w.Tag;
            m.Queued = false;
            if (m.Asked == 0 && !m.Gone) Ask(w, now);
        }
        // known from the read before: what may have changed since, while somebody looks
        while (open && ToAsk.Count == 0 && ToRenew.Count > 0 && Open.Count < 100 && System.Diagnostics.Stopwatch.GetTimestamp() < until)
        {
            var w = ToRenew.Dequeue();
            var m = (Man)w.Tag;
            m.Queued = false;
            if (m.Asked == 0 && !m.Gone) Ask(w, now);
        }
    }

    // FM has nothing of a league: no longer ticked, so that it takes no other's place, and not offered again for now
    private static void Nothing(Lg l)
    {
        None.Add(l.Name); Lgs.Remove(l.Name); Picked_.Remove(l.Name);
        OtherLeagues.NoLonger(l.Name);
        Version++;
    }

    private static void Place(TypedValue p)
    {
        _divAt = Time.realtimeSinceStartup;
        DivHandles.Add(Fm.Request(p, "Division.Name", v =>
        {
            string s = Fm.Text(v?.AsString() ?? "").Trim();
            if (s == "" || s.StartsWith("FM.")) return;
            Known_[s] = (p, Known_.TryGetValue(s, out var k) ? k.Count + 1 : 1);      // the one met last: an earlier one may have moved
        }));
    }

    private static void Ours()
    {
        if (Home == "") return;
        foreach (var k in Lgs.Values.Where(l => l.Ours && !PeerPool.Same(l.Name, Home)).Select(l => l.Name).ToList()) Lgs.Remove(k);
        if (!Lgs.TryGetValue(Home, out var h)) Lgs[Home] = h = new Lg { Name = Home, Ours = true };
        h.Ours = true;
        Picked_.RemoveAll(n => PeerPool.Same(n, Home));
        Begin(h, League.Home, League.ByTeam.Values.SelectMany(t => t).Select(k => (k.Name, k.Team ?? "", k.Values, k.Src)).ToList());
    }

    private static void Begin(Lg l, PeerPool pool, List<(string, string, float[], TypedValue)> from)
    {
        l.Pool = pool; l.From = from; l.Next = new List<Who>(); l.Cursor = 0; l.Enough = 0;
        if (_began < 0) _began = Time.realtimeSinceStartup;
    }

    // A league's players with their percentiles, some a frame; the ones on show stay until all are made
    private static void Make(Lg l, long until)
    {
        int nm = League.Measures.Length;
        do
        {
            if (l.Cursor >= l.From.Count) { Made(l); return; }
            var (name, team, row, src) = l.From[l.Cursor++];
            if (src == null || row == null || row.Length < nm + 2 || float.IsNaN(row[nm]) || float.IsInfinity(row[nm]) || !(row[nm + 1] >= League.MinMinutes)) continue;
            l.Enough++;
            var t = League.For((int)row[nm]);
            if (t == null || !l.Pool.Has(t.Short)) continue;
            var v = League.Trusted(row);
            var p = new int[nm];
            bool any = false;
            // the newer figures only where a keeper's columns show them: the score ranks its own (Fig)
            for (int i = 0; i < nm; i++) { p[i] = i >= ScoreRule.Shown && t.W[i] == 0 ? -1 : l.Pool.Pct(t.Short, i, v[i], League.Measures[i].LowerIsBetter) ?? -1; any |= p[i] >= 0; }
            if (!any) continue;     // a league FM keeps no match figures for
            var made = new Who
            {
                Name = name, Club = team, League = l.Name, Ours = l.Ours, Short = t.Short, Pos = League.PosName((int)row[nm]), Mins = row[nm + 1],
                Peers = l.Pool.Count(t.Short), V = v, P = p, W = t.W, Pool = l.Pool, Fig = l.Pool.ForScore(t.Short, v), Id = Faces.Id("", name) ?? "", No = RecruitData.NoOf(src), Tag = new Man { Src = src },
            };
            Rate(made, t.Short);
            l.Next.Add(made);
        }
        while (System.Diagnostics.Stopwatch.GetTimestamp() < until);
    }

    private static void Made(Lg l)
    {
        // the facts known of a player before stand until FM answers again
        static string Who_(Who w) => w.No is >= 0 and var no ? "#" + no : w.Name == "" ? "" : w.Name + "|" + w.Short;
        var was = new Dictionary<string, Who>();
        foreach (var w in l.All) if (w.Raw != "") was[Who_(w)] = w;
        foreach (var w in l.Next)
        {
            if (was.TryGetValue(Who_(w), out var o))
            {
                w.Name = o.Name; w.Raw = o.Raw; w.Id = o.Id; w.Club = o.Club; w.ClubRaw = o.ClubRaw; w.Age = o.Age; w.Pos = o.Pos; w.Value = o.Value; w.ValueNum = o.ValueNum;
                w.Wage = o.Wage; w.WageNum = o.WageNum; w.Ends = o.Ends; w.End = o.End; w.Grade = o.Grade; w.GradeNum = o.GradeNum; w.Listed = o.Listed;
                ((Man)w.Tag).Person = ((Man)o.Tag).Person; ((Man)w.Tag).Team = ((Man)o.Tag).Team;
            }
        }
        foreach (var w in l.All) { Release(w); ((Man)w.Tag).Gone = true; }
        l.Seen = l.Pool;
        l.All = l.Next; l.Next = null; l.From = null;
        foreach (var w in l.All.OrderByDescending(w => w.Score < 0 ? -1 : w.Exact)) { ((Man)w.Tag).Queued = true; (w.Raw == "" || l.Ours ? ToAsk : ToRenew).Enqueue(w); }
        if (l.All.Count == 0 && l.Enough >= 20 && !l.Ours) Nothing(l);      // they play, and FM has no figures of it
        Version++;
        Note($"{(l.Ours ? "our league" : l.Name)}: {l.All.Count} players listed" + (l.All.Count == 0 ? " (no match figures)" : $", {l.All.Count(w => w.Score >= 0)} with a score"));
    }

    // ---- a player's facts ------------------------------------------------------------------------------------------------

    private static string Str(TypedValue v) { try { return Fm.Text(v?.AsString() ?? "").Trim(); } catch { return ""; } }
    private static bool Yes(TypedValue v) { var x = Fm.Num(v); return x != null && !double.IsNaN(x.Value) ? x.Value != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase); }

    private static Bindings.Key _scope;
    private static int _grades;

    // FM's table is there: the grades of everyone listed, in its scope
    internal static void ScopeOf(UnityEngine.UIElements.VisualElement table)
    {
        if (_scope.IsValid()) return;
        _scope = Fm.Scope(table, out string found, "human", "team");
        Note($"scouts' grades asked for in FM's scope: {found}");
        if (!_scope.IsValid()) return;
        foreach (var w in Lgs.Values.SelectMany(l => l.All))
        {
            var m = (Man)w.Tag;
            if (m.Asked == 0 || m.Queued || m.Handles != null) continue;     // still to be asked everything
            m.GradeOnly = true;
            Again(w);
        }
        if (_began < 0) _began = Time.realtimeSinceStartup;
    }
    internal static void ScopeGone() { _scope = default; _grades = 0; }

    private static void Req(Who w, string path, Action<TypedValue> sink, Bindings.Key scope = default)
    {
        var m = (Man)w.Tag;
        bool first = true;
        m.Asked++; _asked++;
        m.Handles.Add(Fm.Request(m.Src, path, v =>
        {
            m.At = Time.realtimeSinceStartup;
            if (first) { first = false; m.Got++; _answered++; }
            if (v == null) return;     // FM may answer nothing first
            var was = (w.Raw, w.Club, w.Pos, w.Value, w.Wage, w.Ends, w.Grade, w.Listed, w.Age, m.Team == null);
            try { sink(v); } catch { }
            if (!was.Equals((w.Raw, w.Club, w.Pos, w.Value, w.Wage, w.Ends, w.Grade, w.Listed, w.Age, m.Team == null))) { w.Ver++; FactsVersion++; }
        }, scope));
    }

    private static void Ask(Who w, float now)
    {
        var m = (Man)w.Tag;
        m.Handles = new(); m.Asked = m.Got = 0; m.At = now;
        try { m.Person ??= m.Src.Get(); } catch { }
        // FM never answers it without our team in its scope (reference-contexts.txt), so it is asked where the page gives one
        if (_scope.IsValid()) Req(w, "ScoutRecommendationGrade", v => { _grades++; w.Grade = TransferPlan.Grade(Str(v)); w.GradeNum = TransferPlan.GradeAt(w.Grade); }, _scope);
        bool only = m.GradeOnly && _scope.IsValid();
        m.GradeOnly = false;
        if (only) { Open.Add(w); return; }
        Req(w, "Name", v =>
        {
            string raw = v.AsString() ?? "", name = Fm.Text(raw);
            if (name == "") return;
            w.Raw = raw; w.Name = name; w.Id = Faces.Id(raw, name) ?? "";
            Private.Add(name);
        });
        Req(w, "Age", v => w.Age = Fm.Num(v) ?? double.NaN);
        Req(w, "BestPositionShortString", v => { var s = Str(v); if (s != "") w.Pos = s; });
        Req(w, "Team", v => m.Team = v.Get());
        Req(w, "Team.Name", v => { string raw = v.AsString() ?? "", s = Fm.Text(raw); if (s != "") { w.ClubRaw = raw; w.Club = s; } });
        Req(w, "TransferValueRange.TransferValueRangeString", v => { w.Value = Str(v).Replace(" - ", " \u2013 "); w.ValueNum = Money(w.Value); });
        Req(w, "FullContract.Wage.DisplayValue", v => { w.Wage = Str(v); w.WageNum = ContractPlan.ParseMoney(w.Wage).Value; });
        Req(w, "FullContract.EndDateShortText", v => { w.Ends = Str(v); w.End = TransferPlan.DateOf(w.Ends); });
        Req(w, "IsShortlisted", v => w.Listed = Yes(v));
        Open.Add(w);
    }

    // Asked for again: what may have changed since (the player was shortlisted or scouted from the list)
    internal static void Again(Who w)
    {
        var m = (Man)w.Tag;
        if (m.Handles != null || m.Queued) return;
        m.Asked = 0; m.Queued = true;
        ToAsk.Enqueue(w);
    }

    // names stay out of the log; added some at a time, as each adding goes through all of them
    private static readonly List<string> Private = new();

    private const int FirstFaces = 24;      // a screen of rows

    private static void Sweep(float now)
    {
        if (Private.Count > 0 && (Private.Count > 200 || Open.Count == 0)) { Out.AddPrivate(Private); Private.Clear(); }
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            var m = (Man)Open[i].Tag;
            if (now - m.At < (m.Got >= m.Asked ? 0.3f : m.Got > 0 ? 0.8f : GiveUp)) continue;
            Release(Open[i]);
            Open.RemoveAt(i);
        }
        if (DivHandles.Count > 0 && ToPlace.Count == 0 && now - _divAt > GiveUp)
        {
            Fm.Release(DivHandles); DivHandles.Clear();
            Note($"FM's search list has players of {Known_.Count(k => k.Value.Count > 0)} leagues");
        }
        if (ToAsk.Count == 0 && Open.Count == 0 && _began >= 0 && Lgs.Values.All(l => l.Next == null))
        {
            var all = Lgs.Values.SelectMany(l => l.All).ToList();
            if (all.Count > 0)
                Note($"facts of {all.Count} players in {now - _began:0.0} s, {_answered}/{_asked} answered: names {all.Count(w => w.Raw != "")}, clubs {all.Count(w => w.ClubRaw != "")}, values {all.Count(w => !double.IsNaN(w.ValueNum))}, "
                    + $"wages {all.Count(w => !double.IsNaN(w.WageNum))}, contracts {all.Count(w => w.End.Year > 0)}, grades {all.Count(w => w.GradeNum > 0)} ({_grades} answered), shortlisted {all.Count(w => w.Listed)}");
            // the list opens on the best scores: their pictures, and every club's badge, are there before it
            foreach (var w in all.Where(w => w.ClubRaw != "" && ((Man)w.Tag).Team != null).GroupBy(w => w.ClubRaw).Select(g => g.First()))
                Faces.Fetch(w.ClubRaw, w.Club, () => ((Man)w.Tag).Team, true);
            foreach (var w in all.Where(w => w.Raw != "").OrderByDescending(w => w.Score).Take(FirstFaces))
                Faces.Fetch(w.Raw, w.Name, () => ((Man)w.Tag).Person, false);
            _began = -1; _asked = _answered = 0;
        }
    }

    // A day is about to pass: nothing stays open with FM for this list, and who was asked about is asked again after it
    internal static void DayGoes()
    {
        foreach (var w in Open) { var m = (Man)w.Tag; Release(w); if (m.Gone || m.Got >= m.Asked) continue; m.Asked = 0; m.Queued = true; ToAsk.Enqueue(w); }
        Open.Clear();
        if (DivHandles.Count > 0) Fm.Release(DivHandles);
    }

    private static void Release(Who w)
    {
        var m = (Man)w.Tag;
        if (m.Handles != null) { Fm.Release(m.Handles); m.Handles = null; }
    }

    internal static void NewSave()
    {
        foreach (var w in Open) Release(w);
        Fm.Release(DivHandles); DivHandles.Clear();
        Open.Clear(); ToAsk.Clear(); ToRenew.Clear(); ToPlace.Clear(); Lgs.Clear(); Picked_.Clear(); Known_.Clear();
        ScopeGone(); OtherLeagues.Met.Clear(); LeagueBook.NewSave(); None.Clear(); Wanted.Clear(); _chosen = false; _usedAt = _book = -1;
        First = null; _ours = true; _homeReads = -1; _began = -1;
        OtherLeagues.Awaited = false;
        Version++;
    }
}
