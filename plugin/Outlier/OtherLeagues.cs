using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Core;
using UnityEngine;

namespace Outlier;

// 0.10.14 (owner 22 Dec 01:26, asked who players outside our league should be compared with: "Their own league"). Until
// then everybody was ranked against the managed club's league: a Liverpool centre-back against the Eredivisie's.
// A player of another league is ranked against that league's players in their position with 300+ minutes. They are read when
// such a player is first looked at (hover card, profile, comparison, talks, a club's page): the league's teams and their
// players' positions and minutes, then the figures of the position's players only, about 2,000 asks where a whole league
// takes 10,000. At most FrameMs a frame, so a second or two; kept for the position until our own league is read again.
// Our own league's players, a player without a league, a league FM gives too few figures for, and any player looked at for
// the first time during a match are ranked against our league, and the panel's caption says which it is.
internal static class OtherLeagues
{
    // Where FM may keep a player's league, best first (Player.Division is what FM's own scout report ranks them in)
    private static readonly string[] Paths = { "Division", "Team.Division", "Club.Division" };
    private const double FrameMs = 2.0;         // performance.md: no frame more than 2 ms slower
    private const float Patience = 4f;          // for FM's first answer about a league
    private const int MinPlayers = 20, MostLeagues = LeaguePick.Most + 8, MostWanted = 16;

    // A player on screen and the league FM names for them
    internal sealed class Whose
    {
        public TypedValue Player;
        public float At;
        public readonly string[] Names = new string[Paths.Length];
    }

    private sealed class Other
    {
        public string Name, Path;               // Path: from From to the league; "": it is the league itself
        public string Called;                   // FM's name of it: Name has the country with it where two leagues share one
        public TypedValue From;                 // the player it was first met with, or the league
        public string Way(string what) => Path == "" ? what : Path + "." + what;
        public PeerPool Pool;
        public bool Indexed;
        public float FailedAt = -1000f;
        public bool Waits;                      // something on the screen waits for it: not only in quiet moments
        public readonly List<(TypedValue P, float[] Row)> Players = new();   // the row holds position and minutes until the figures are read
    }

    private static readonly Dictionary<string, Other> Leagues = new(StringComparer.OrdinalIgnoreCase);
    // Reads of a league that came to nothing. FM names divisions it runs no matches for (the owner's 0.11 session: Northeast (PPP)
    // Division, no teams): such a one was asked for again every minute for as long as it was ticked. Now three times in all,
    // until our league is read again.
    private static readonly Dictionary<string, int> Fails = new(StringComparer.OrdinalIgnoreCase);
    private static int FailsOf(string name) => Fails.TryGetValue(name, out int n) ? n : 0;
    private static bool GivenUp(string name) => FailsOf(name) >= RecruitPlan.MostTries;
    private static readonly List<(Other L, League.Template T)> Wanted = new();   // newest first
    private static int _notes, _best;            // _best: the place that answered last time
    private static void Note(string s) { if (_notes++ < 60) Out.Line("otherleagues: " + s); }

    // Asks FM which league the player is in. handles: released by whoever owns the player's other asks.
    internal static Whose Ask(TypedValue player, List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> handles)
    {
        var w = new Whose { Player = player, At = Time.realtimeSinceStartup };
        for (int i = 0; i < Paths.Length; i++)
        {
            int pi = i;
            try
            {
                handles.Add(Fm.Request(player, Paths[i] + ".Name", v =>
                {
                    string s = Fm.Text(v?.AsString() ?? "");
                    if (!string.IsNullOrWhiteSpace(s) && !s.StartsWith("FM.")) w.Names[pi] = s.Trim();
                }));
            }
            catch { }
        }
        return w;
    }

    internal static int Reads;      // our league was read (again): what was worked out from the others before is of the last one

    // The league FM names for the player, the best place's answer; null: none yet
    internal static string Named(Whose w)
    {
        int at = Array.FindIndex(w.Names, n => n != null);
        return at < 0 || at != _best && Time.realtimeSinceStartup - w.At < 0.3f ? null : w.Names[at];
    }

    // Who the player is ranked against. Null: their league is being read, ask again in a moment.
    // seen: false for a player who isn't on the screen (RecruitScores): read in quiet moments only, and never our league for want of room or time
    internal static PeerPool For(Whose w, League.Template t, bool seen = true)
    {
        if (w == null || t == null || string.IsNullOrEmpty(League.Home.League)) return League.Home;
        float now = Time.realtimeSinceStartup;
        int at = Array.FindIndex(w.Names, n => n != null);
        if (at != _best && now - w.At < 0.3f) return null;   // FM's best answer may still come
        if (at >= 0) _best = at;
        if (at < 0 || PeerPool.Same(w.Names[at], League.Home.League) || GivenUp(w.Names[at])) return League.Home;
        if (!Leagues.TryGetValue(w.Names[at], out var l))
        {
            if (MatchMode.Live) return seen ? League.Home : null;
            if (!Room()) return seen ? League.Home : null;
            Met[w.Names[at]] = w.Player;
            Leagues[w.Names[at]] = l = new Other { Name = w.Names[at], Called = w.Names[at], Path = Paths[at], From = w.Player, Pool = new PeerPool(w.Names[at], false) };
        }
        if (l.Pool.Has(t.Short)) return l.Pool.Count(t.Short) >= Guards.TooFewPeers ? l.Pool : League.Home;
        if (MatchMode.Live && !seen) return null;
        if (MatchMode.Live || now - l.FailedAt < 60f) return League.Home;
        l.Waits |= seen;
        if (_job != l || !_jobTs.Contains(t))
        {
            Wanted.RemoveAll(x => x.L == l && x.T == t);
            Wanted.Insert(0, (l, t));
            if (Wanted.Count > MostWanted) Wanted.RemoveAt(Wanted.Count - 1);
        }
        return null;
    }

    // What a panel says while its player's league is read
    internal static string Reading(Whose w, League.Template t)
    {
        string n = w == null ? null : Array.Find(w.Names, x => x != null);
        return $"Reading the {Guards.Group(t?.Short)} in {Guards.InLeague(n, false)}\u2026";
    }

    // 0.10.15: a whole league, every position, for the recruitment data list (RecruitStore). Read after whatever a page is
    // waiting for, the same way; a league partly read already has only the rest asked for. from: FM's league itself (path ""), or a
    // player in it (path "Division"); called: FM's name for it.
    private static readonly List<Other> Whole = new();
    // every league a player was met from, with that player; kept when the figures are let go
    internal static readonly Dictionary<string, TypedValue> Met = new(StringComparer.OrdinalIgnoreCase);
    internal static bool Awaited;   // the list is on screen and waits for one: not held back while FM is busy

    internal static void ReadWhole(string name, TypedValue from, string path, string called)
    {
        if (string.IsNullOrEmpty(name) || from == null || GivenUp(name)) return;
        if (!Leagues.TryGetValue(name, out var l))
        {
            if (!Room()) return;
            Leagues[name] = l = new Other { Name = name, Called = called, Path = path, From = from, Pool = new PeerPool(name, false) };
        }
        if (!Whole.Contains(l)) Whole.Add(l);
    }

    // A place for one more: the first of those that are neither being read nor listed makes it. (A player looked at used to empty
    // the lot when it was full, the listed leagues with it.)
    private static bool Room()
    {
        if (Leagues.Count < MostLeagues) return true;
        string old = Leagues.Keys.FirstOrDefault(k => Leagues[k] != _job && !Whole.Contains(Leagues[k]));
        if (old == null) return false;
        Wanted.RemoveAll(x => x.L == Leagues[old]);
        Leagues.Remove(old);
        return true;
    }

    internal static void NoLonger(string name) => Whole.RemoveAll(l => PeerPool.Same(l.Name, name));

    private static bool All(Other l) => League.Templates.All(t => l.Pool.Has(t.Short));

    // Players and their figures once every position is read; failed: FM has too little of it, and isn't asked again
    internal static (List<(TypedValue P, float[] Row)> Players, PeerPool Pool)? Of(string name, out bool failed)
    {
        failed = GivenUp(name);
        return !failed && Leagues.TryGetValue(name, out var l) && All(l) ? (l.Players, l.Pool) : null;
    }

    // Our league was read again, or another save loaded: read anew when next looked at.
    internal static void Stale()
    {
        End();
        Reads++;
        Whole.Clear();
        Leagues.Clear();
        Fails.Clear();
        Wanted.Clear();
    }

    // ---- the read, one league at a time, for the positions wanted --------------------------------------------------

    private static Other _job;
    private static readonly List<League.Template> _jobTs = new();
    private static readonly Queue<Action> Asks = new();
    // What is asked and not answered yet: an answer is taken once, and its ask given back with the next frame. (A league's 8,000 to 20,000
    // asks used to stay open until the last of them had answered. FM works every open one out again as a day passes: 0.57.0 had 9,301 open
    // at a Continue while the Championship was read, and FM took 130 ms longer for it than with 1,600)
    private static readonly Dictionary<int, (SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Queue<int> Done = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Back = new();
    private static int _no;
    private static void GiveBack(bool all)
    {
        if (all) { Back.AddRange(Handles.Values); Handles.Clear(); Done.Clear(); }
        while (Done.Count > 0) if (Handles.Remove(Done.Dequeue(), out var h)) Back.Add(h);
        if (Back.Count > 0) Fm.Release(Back);
    }

    // A day is about to pass: what is under way is given back and begun again after it, with the figures that are in kept
    internal static void DayGoes()
    {
        if (_job == null) return;
        var l = _job; var ts = _jobTs.ToList(); bool waits = l.Waits;
        End();
        l.Waits = waits;
        if (!Whole.Contains(l)) foreach (var t in ts) if (!Wanted.Exists(x => x.L == l && x.T == t)) Wanted.Add((l, t));
    }

    private static int _gen, _issued, _answered, _seen, _teams;
    private static float _last, _began;
    private static bool _figures, _moved;       // _moved: the player it was met with is in another league by now

    private static void End()
    {
        _gen++;   // answers still on their way are dropped
        if (_job != null) _job.Waits = false;
        Asks.Clear();
        GiveBack(true);
        _job = null; _jobTs.Clear();
    }

    public static void Tick(float now)
    {
        try { Step(now); }
        catch (Exception e)
        {
            Note($"{_job?.Name}: {Hover.FirstLine(e.Message)}: our league stands in for a minute");
            if (_job != null) Fail(now);
        }
    }

    private static void Fail(float now)
    {
        var l = _job;
        l.FailedAt = now;
        Fails[l.Name] = FailsOf(l.Name) + 1;
        if (GivenUp(l.Name)) { Note($"{l.Name}: not asked for again, {RecruitPlan.MostTries} reads came to nothing"); Whole.Remove(l); }
        Wanted.RemoveAll(x => x.L == l);
        End();
    }

    private static void Step(float now)
    {
        GiveBack(false);
        if (_job == null)
        {
            _job = Wanted.Count > 0 ? (Wanted.Find(x => x.L.Waits).L ?? Wanted[0].L) : Whole.Count == 0 ? null : Whole.Find(l => !All(l) && RecruitPlan.TryAgain(FailsOf(l.Name), now - l.FailedAt));
            if (_job == null || !_job.Waits && (MatchMode.Live || !Awaited && !Calm.MayRead("whole leagues"))) { _job = null; return; }
            _began = _last = now; _issued = _answered = _seen = 0;
            if (_job.Indexed) Figures(); else Index();
        }
        long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * FrameMs / 1000.0);
        // read ahead, nobody waiting: in quiet moments, out of the background reads' own millisecond (twenty leagues take a while)
        if (!_job.Waits && !Awaited && !Wanted.Exists(x => x.L.Waits) && Asks.Count > 0 && (MatchMode.Live || !Calm.MayRead("whole leagues") || !Idle.Take(now, out until))) { _last = now; return; }
        while (Asks.Count > 0 && Stopwatch.GetTimestamp() < until) Asks.Dequeue()();
        if (Asks.Count > 0) { _last = now; return; }
        if (_answered != _seen) { _seen = _answered; _last = now; }
        // some fields never answer for some players
        float quiet = now - _last;
        if (_answered < _issued && quiet < (_job.Players.Count == 0 ? Patience : _answered >= _issued * 0.95f ? 0.4f : 1.5f)) return;
        if (_figures) Finish(now); else Indexed(now);
    }

    // sink: false when this isn't the answer yet (FM may give an empty list first)
    private static void Request(TypedValue from, string path, Func<TypedValue, bool> sink)
    {
        int gen = _gen, no = ++_no;
        bool done = false;
        _issued++;
        try { Handles[no] = Fm.Request(from, path, v => { if (!done && gen == _gen && sink(v)) { done = true; _answered++; Done.Enqueue(no); } }); }
        catch { _answered++; }
    }

    private static void Number(TypedValue from, string path, float[] row, int i) =>
        Request(from, path, v => { float x = (float)(Fm.Num(v) ?? double.NaN); row[i] = float.IsInfinity(x) ? float.NaN : x; return true; });

    // The league's teams, their players, and each player's position and minutes
    private static void Index()
    {
        var l = _job;
        _figures = _moved = false; _teams = 0;
        l.Players.Clear();
        int nm = League.Measures.Length;
        Request(l.From, l.Way("Name"), v => { _moved = !PeerPool.Same(Fm.Text(v?.AsString() ?? "").Trim(), l.Called); return !_moved; });
        Request(l.From, l.Way("TeamList"), v =>
        {
            var teams = Fm.AsList(v);
            _teams = Math.Min(Fm.N(teams), 40);
            if (_teams == 0) return false;
            for (int i = 0; i < _teams; i++)
            {
                var team = Fm.AsTyped(teams[i]);
                if (team == null) continue;
                Request(team, "Players", pv =>
                {
                    var list = Fm.AsList(pv);
                    int n = Math.Min(Fm.N(list), 60);
                    for (int j = 0; j < n; j++)
                    {
                        var p = Fm.AsTyped(list[j]);
                        if (p == null) continue;
                        var row = new float[nm + 2];
                        Array.Fill(row, float.NaN);
                        l.Players.Add((p, row));
                        Asks.Enqueue(() => { Number(p, League.PositionField, row, nm); Number(p, League.MinutesField, row, nm + 1); });
                    }
                    return n > 0;
                });
            }
            return true;
        });
    }

    private static void Indexed(float now)
    {
        int nm = League.Measures.Length;
        int placed = _job.Players.Count(p => !float.IsNaN(p.Row[nm]));
        if (placed < MinPlayers || _moved)
        {
            Note($"{_job.Name}: read failed ({(_moved ? "its player answered for another league, " : "")}{_teams} teams, {_job.Players.Count} players, {placed} with a position, {_answered}/{_issued} answers in {now - _began:0.0} s): our league stands in");
            Fail(now);
            return;
        }
        GiveBack(true);
        _gen++;
        _job.Indexed = true;
        Fails.Remove(_job.Name);
        Figures();
    }

    private static bool Counts(float[] row, League.Template t)
    {
        int nm = League.Measures.Length;
        return !float.IsNaN(row[nm]) && ((int)row[nm] & t.Mask) != 0 && row[nm + 1] >= League.MinMinutes;
    }

    // The figures of the wanted positions' players with enough minutes
    private static void Figures()
    {
        int nm = League.Measures.Length;
        _figures = true;
        _issued = _answered = _seen = 0;
        foreach (var x in Wanted) if (x.L == _job && !_job.Pool.Has(x.T.Short)) _jobTs.Add(x.T);
        Wanted.RemoveAll(x => x.L == _job);
        if (Whole.Contains(_job)) foreach (var t in League.Templates) if (!_job.Pool.Has(t.Short) && !_jobTs.Contains(t)) _jobTs.Add(t);
        foreach (var (p, row) in _job.Players)
        {
            if (!_jobTs.Exists(t => Counts(row, t))) continue;
            int pos = (int)row[nm];
            Asks.Enqueue(() => { for (int i = 0; i < nm; i++) if (ScoreRule.Asked(i, pos) && !League.Silent(i) && float.IsNaN(row[i])) Number(p, League.Fields[i], row, i); });
        }
    }

    private static void Finish(float now)
    {
        var l = _job;
        foreach (var t in _jobTs) l.Pool.Set(t.Short, l.Players.Where(x => Counts(x.Row, t)).Select(x => League.Trusted(x.Row)).ToList(), League.Measures.Length);
        Note($"{l.Name}, by {(l.Path == "" ? "itself" : l.Path)}: {string.Join(", ", _jobTs.Select(t => $"{l.Pool.Count(t.Short)} {t.Short}"))} with {League.MinMinutes}+ minutes, of {l.Players.Count} players; {_answered}/{_issued} answers, {now - _began:0.0} s (under {Guards.TooFewPeers}: our league stands in)");
        End();
    }
}
