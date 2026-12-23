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
// against the player's own league and position (Nathan 22 Dec). Then a few facts a player: name, age, club, value, wage,
// contract, scouts' grade, on a shortlist or not: the ones FM's own pages show of any player, by the same paths. They are
// asked for in quiet moments (Idle, Calm), those on screen first.
//
// Which leagues there are FM does not say (it never answered a list of them): they are taken from the players in FM's own
// search list, as each names their division.
internal static class RecruitStore
{
    internal sealed class Man          // Who.Tag: FM's side of a player
    {
        public TypedValue Src;
        public Il2CppSystem.Object Person, Team;
        public List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles;
        public int Got, Asked;
        public float At;
        public bool Queued, GradeOnly;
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
        public bool Failed;
    }

    private const float GiveUp = 3f;        // some facts are never answered
    private static readonly Dictionary<string, Lg> Lgs = new(StringComparer.OrdinalIgnoreCase);
    private static readonly List<string> Picked_ = new();        // other leagues than ours, in the order ticked
    private static bool _ours = true;                            // ours is listed
    private static readonly Dictionary<string, (TypedValue From, int Count)> Known_ = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<Who> ToAsk = new();
    private static readonly List<Who> Open = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> DivHandles = new();
    private static readonly Queue<TypedValue> ToPlace = new();
    private static int _homeReads = -1, _notes, _asked, _answered;
    private static float _sweep, _began = -1f, _divAt;
    private static bool _broken;

    internal static int Version { get; private set; }            // players came or went
    internal static int FactsVersion { get; private set; }       // a fact arrived
    internal static IEnumerable<Who> First;                             // the players on screen: their facts before the others'

    private static void Note(string s) { if (_notes++ < 16) Out.Line("recruitdata: " + s); }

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
        if (PeerPool.Same(name, Home)) return Lgs.TryGetValue(name, out var h) && h.All.Count > 0 ? State.Ready : State.Reading;
        if (Lgs.TryGetValue(name, out var l))
        {
            if (l.All.Count > 0) return State.Ready;
            if (l.Failed || l.Seen != null) return State.None;
        }
        return Picked_.Contains(name) ? State.Reading : State.Unread;
    }

    // Our league first, then those most of FM's list plays in
    internal static List<string> Choices(int most)
    {
        var l = new List<string>();
        if (Home != "") l.Add(Home);
        l.AddRange(Picked_);
        foreach (var name in OtherLeagues.Met.Keys)          // a player of theirs was looked at
            if (l.Count < most && !l.Exists(x => PeerPool.Same(x, name))) l.Add(name);
        foreach (var kv in Known_.OrderByDescending(k => k.Value.Count).ThenBy(k => k.Key, StringComparer.Ordinal))
            if (l.Count < most && !l.Exists(x => PeerPool.Same(x, kv.Key))) l.Add(kv.Key);
        return l;
    }

    private static TypedValue From(string name) => Known_.TryGetValue(name, out var k) ? k.From : OtherLeagues.Met.TryGetValue(name, out var m) ? m : null;

    internal static void Pick(string name)
    {
        if (PeerPool.Same(name, Home)) _ours = !_ours;
        else if (Picked_.Remove(name)) OtherLeagues.NoLonger(name);
        else
        {
            if (Picked.Count >= MostLeagues || From(name) == null) return;
            Picked_.Add(name);
        }
        Version++;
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

    private static void Step(float now, bool open)
    {
        OtherLeagues.Awaited = open && Waiting;
        if (_homeReads != League.Reads)
        {
            _homeReads = League.Reads; Ours();
            // one FM had nothing of may be ticked again: by now its players can have the minutes
            foreach (var k in Lgs.Values.Where(l => !l.Ours && l.Next == null && l.All.Count == 0 && !Picked_.Contains(l.Name)).Select(l => l.Name).ToList()) Lgs.Remove(k);
        }
        List<Lg> empty = null;
        foreach (var name in Picked_)
        {
            if (!Lgs.TryGetValue(name, out var l)) Lgs[name] = l = new Lg { Name = name };
            if (l.Next != null) continue;
            var got = OtherLeagues.Of(name, out bool failed);
            if (got == null)
            {
                if (failed) (empty ??= new()).Add(l);
                if (!failed && now >= _sweep) OtherLeagues.ReadWhole(name, From(name));   // once more when ours was read anew
                continue;
            }
            l.Failed = false;
            if (ReferenceEquals(l.Seen, got.Value.Pool)) continue;
            Begin(l, got.Value.Pool, got.Value.Players.Select(p => ("", "", p.Row, p.P)).ToList());
        }
        // FM has nothing of it: no longer ticked, so that it takes no other league's place
        if (empty != null) foreach (var l in empty) { l.Failed = true; Picked_.Remove(l.Name); OtherLeagues.NoLonger(l.Name); Version++; }
        if (now >= _sweep) { _sweep = now + 0.25f; Sweep(now); }

        // at most one kind of work a frame, within what the frame has left
        long until;
        if (open) until = Idle.ForPage(3.0);
        else if (!Calm.MayRead("the recruitment list", 3f) || !Idle.Take(now, out until)) return;
        foreach (var l in Lgs.Values) if (l.Next != null) { Make(l, until); return; }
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
            if (m.Asked == 0) Ask(w, now);
        }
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
        l.Pool = pool; l.From = from; l.Next = new List<Who>(); l.Cursor = 0;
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
            var t = League.For((int)row[nm]);
            if (t == null || !l.Pool.Has(t.Short)) continue;
            var v = League.Trusted(row);
            var p = new int[nm];
            bool any = false;
            for (int i = 0; i < nm; i++) { p[i] = l.Pool.Pct(t.Short, i, v[i], League.Measures[i].LowerIsBetter) ?? -1; any |= p[i] >= 0; }
            if (!any) continue;     // a league FM keeps no match figures for
            l.Next.Add(new Who
            {
                Name = name, Club = team, League = l.Name, Ours = l.Ours, Short = t.Short, Pos = League.PosName((int)row[nm]), Mins = row[nm + 1],
                Peers = l.Pool.Count(t.Short), V = v, P = p, W = t.W, Score = Score(p, t.W), Id = Faces.Id("", name) ?? "", Tag = new Man { Src = src },
            });
        }
        while (System.Diagnostics.Stopwatch.GetTimestamp() < until);
    }

    private static void Made(Lg l)
    {
        // the facts known of a player before stand until FM answers again
        var was = new Dictionary<string, Who>();
        foreach (var w in l.All) if (w.Raw != "") was[w.Name + "|" + w.Short] = w;
        foreach (var w in l.Next)
        {
            if (w.Name != "" && was.TryGetValue(w.Name + "|" + w.Short, out var o))
            {
                w.Name = o.Name; w.Raw = o.Raw; w.Id = o.Id; w.Club = o.Club; w.ClubRaw = o.ClubRaw; w.Age = o.Age; w.Pos = o.Pos; w.Value = o.Value; w.ValueNum = o.ValueNum;
                w.Wage = o.Wage; w.WageNum = o.WageNum; w.Ends = o.Ends; w.End = o.End; w.Grade = o.Grade; w.GradeNum = o.GradeNum; w.Listed = o.Listed;
                ((Man)w.Tag).Person = ((Man)o.Tag).Person; ((Man)w.Tag).Team = ((Man)o.Tag).Team;
            }
        }
        foreach (var w in l.All) Release(w);
        l.Seen = l.Pool;
        l.All = l.Next; l.Next = null; l.From = null;
        foreach (var w in l.All) { ((Man)w.Tag).Queued = true; ToAsk.Enqueue(w); }
        Version++;
        Note($"{(l.Ours ? "our league" : "another league")}: {l.All.Count} players listed" + (l.All.Count == 0 ? " (no match figures)" : $", {l.All.Count(w => w.Score >= 0)} with a score"));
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

    private static void Release(Who w)
    {
        var m = (Man)w.Tag;
        if (m.Handles != null) { Fm.Release(m.Handles); m.Handles = null; }
    }

    internal static void NewSave()
    {
        foreach (var w in Open) Release(w);
        Fm.Release(DivHandles); DivHandles.Clear();
        Open.Clear(); ToAsk.Clear(); ToPlace.Clear(); Lgs.Clear(); Picked_.Clear(); Known_.Clear();
        ScopeGone(); OtherLeagues.Met.Clear();
        First = null; _ours = true; _homeReads = -1; _began = -1;
        OtherLeagues.Awaited = false;
        Version++;
    }
}
