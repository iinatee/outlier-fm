using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// After 0.55 (owner 1 Jan 2027, on Targets and Scouting: "data scores seem bugged still - some just aren't showing"). A player the
// scouts, a focus or the shortlist found had a score only if his or her league was one the Player Database list had read in this
// session, or once he or she was clicked: 35 of the 51 found in the owner's career stood there with a dash. Now every one of them
// is read, before the page is opened where there is time for it:
//
//  1. each one's position, minutes and league (5 asks). Under 300 minutes there is no score on any of Outlier's screens, and the
//     page says so at once (RecruitRule.ScoreCell);
//  2. then league by league (RecruitRule.NextLeague: the one chosen first) the players' figures and, from OtherLeagues, whom they
//     are ranked against. One league at a time: OtherLeagues keeps only so many that are in no list.
//
// In quiet moments a millisecond a frame; while Targets or Scouting is on the screen as much as a hover card's own read.
// A score is kept for the save and stays on the page until a newer one is there: it is read anew once our league was.
internal static class RecruitScores
{
    private const float Answers = 4f, LeagueWait = 1.5f, Cap = 15f, CapQuiet = 60f, Look = 0.1f;

    // What was found for a player, as it is put on every new reading of the pages
    private sealed class Fig
    {
        public int Read, Score, Peers; public int[] Pct, W; public float[] Vals; public string League = "", Group = "", No = ""; public double Mins;
        public void To(Prospect p)
        {
            p.NoData = No; p.Mins = Mins;
            if (Score < 0) return;
            p.Score = Score; p.Peers = Peers; p.Pct = Pct; p.W = W; p.Vals = Vals; p.League = League; p.Group = Group;
        }
    }

    private sealed class Man
    {
        public Prospect P; public TypedValue Src; public float[] Row; public OtherLeagues.Whose Whose; public League.Template T;
        public float At = -1f, FigAt = -1f, Spent;             // asked; its figures asked; seconds it was waited for since
        public bool Over;
        public string League_;                                 // null: FM has yet to name it
    }

    private static readonly Dictionary<string, Fig> Kept = new();
    private static readonly List<Man> Men = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Leagues = new();
    private static ClubAsk _a;
    private static object _of;                                 // the reading they are of
    private static int _read = -1, _notes, _scored, _few, _none;
    private static string _league;                             // the one being read; null: none
    private static float _next, _last, _from;
    private static bool _news;

    internal static void End() { _a?.End(); _a = null; Fm.Release(Leagues); Men.Clear(); _of = null; _league = null; _news = false; }
    internal static void NewSave() { End(); Kept.Clear(); }

    // What is known already, onto a new reading
    internal static bool Fill(Recruiting f)
    {
        bool some = false;
        foreach (var p in f.Found)
            if (p.HasData) continue;
            else if (Kept.TryGetValue(p.Id, out var k)) { k.To(p); some |= p.HasData; }
            else p.NoData = RecruitRule.Reading;
        return some;
    }

    // Each frame. shown: Targets or Scouting is on the screen. True: there is something new to draw
    internal static bool Step(Recruiting f, float now, bool shown, string sel, string pos)
    {
        float dt = Math.Min(now - _last, 0.1f); _last = now;
        if (f == null || !f.Done || !League.Ready || MatchMode.Live) return false;
        if (!ReferenceEquals(_of, f) || _read != OtherLeagues.Reads) Begin(f, now);
        if (Men.Count == 0) return Told();
        long until = 0;
        if (shown) until = Idle.ForPage(2);
        else if (!Calm.MayRead("recruit scores") || !Idle.Take(now, out until)) return Told();
        if (!_a.Empty) { _a.Pump(until); return Told(); }
        foreach (var m in Men) if (m.FigAt >= 0) m.Spent += dt;
        if (now < _next) return Told();
        _next = now + Look;
        foreach (var m in Men) if (!m.Over && m.FigAt < 0) Known(m, now);
        if (_league == null)
        {
            _league = RecruitRule.NextLeague(f, sel, pos, p => Men.Find(m => ReferenceEquals(m.P, p)) is { Over: false } m ? m.League_ : null);
            if (_league != null) foreach (var m in Men.Where(m => !m.Over && m.League_ == _league)) Ask(m, now);
        }
        else
        {
            bool all = true;
            foreach (var m in Men) if (!m.Over && m.FigAt >= 0) all &= Score(m, now, shown);
            if (all) _league = null;
        }
        if (Men.TrueForAll(m => m.Over)) Done(f, now);
        return Told();
    }

    // The news of a league at once, not a page made again for every player in it
    private static bool Told() { if (!_news || _league != null) return false; _news = false; return true; }

    private static void Begin(Recruiting f, float now)
    {
        End();
        _of = f; _read = OtherLeagues.Reads; _from = now; _scored = _few = _none = 0;
        var at = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true);
        _a = new ClubAsk("recruit scores") { At = at };
        int nm = League.Measures.Length;
        foreach (var p in f.Found)
        {
            bool old = Kept.TryGetValue(p.Id, out var k);
            if (old && k.Read == _read || p.HasData && !(old && ReferenceEquals(p.Pct, k.Pct))) continue;       // the data list has read those
            if (p.Id == "" || p.P.Ref is not Il2CppSystem.Object o || Fm.AsTyped(o) is not { } src) { if (!old) p.NoData = ""; continue; }
            var m = new Man { P = p, Src = src, Row = new float[League.Fields.Length] };
            Array.Fill(m.Row, float.NaN);
            Men.Add(m);
            Number(m, League.PositionField, nm); Number(m, League.MinutesField, nm + 1);
        }
    }

    private static void Number(Man m, string what, int at)
    {
        _a.Ask(m.Src, what, v =>
        {
            float x = (float)ClubAsk.Number(v);
            m.Row[at] = float.IsNaN(x) ? float.NegativeInfinity : x;
        }, false);
    }

    // The position and the minutes are in: is there a score to come, and of which league is the player
    private static void Known(Man m, float now)
    {
        int nm = League.Measures.Length;
        if (m.At < 0) m.At = now;
        float pos = m.Row[nm], mins = m.Row[nm + 1];
        if ((float.IsNaN(pos) || float.IsNaN(mins)) && now - m.At < Answers) return;
        if (!float.IsNaN(mins) && !float.IsInfinity(mins)) m.P.Mins = mins;
        m.T = Hover.Template(m.Row);
        if (m.T == null || !(mins >= League.MinMinutes)) { None(m, "", !float.IsNaN(mins)); if (mins >= 0 && mins < League.MinMinutes) _few++; else _none++; return; }
        if (m.Whose == null) { m.Whose = OtherLeagues.Ask(m.Src, Leagues); return; }
        string s = OtherLeagues.Named(m.Whose);
        if (s != null || now - m.Whose.At > LeagueWait) m.League_ = s ?? "";
    }

    private static void Ask(Man m, float now)
    {
        m.FigAt = now; m.Spent = 0f;
        int nm = League.Measures.Length, pos = (int)m.Row[nm];
        for (int i = 0; i < nm; i++)
            if (!ScoreRule.Asked(i, pos) || League.Silent(i)) m.Row[i] = float.NegativeInfinity;
            else Number(m, League.Fields[i], i);
    }

    // True: nothing more to wait for
    private static bool Score(Man m, float now, bool shown)
    {
        var pool = OtherLeagues.For(m.Whose, m.T, shown);                     // asked for with every look: several positions of a league are read together
        if (!ScoreRule.Had(m.Row) && m.Spent < Answers) return false;
        if (pool == null) { if (m.Spent < (shown ? Cap : CapQuiet)) return false; None(m, RecruitRule.NoLeague, false); _none++; return true; }
        int nm = League.Measures.Length;
        var v = League.Trusted(m.Row);
        if (League.Score(m.T, v, null, pool) is not { } s) { None(m, RecruitRule.NoLeague); _none++; return true; }
        Keep(m, new Fig
        {
            Score = s.score, Peers = pool.Count(m.T.Short), W = m.T.W, Vals = v, League = pool.League, Group = m.T.Short, Mins = v[nm + 1],
            Pct = Enumerable.Range(0, nm).Select(i => League.Pct(m.T, i, v[i], pool) ?? -1).ToArray(),
        });
        _scored++;
        return true;
    }

    // keep: false for what may be there at the next reading
    private static void None(Man m, string why, bool keep = true)
    {
        if (Kept.TryGetValue(m.P.Id, out var was) && was.Score >= 0 && !keep) { m.Over = true; return; }       // the score it has stays
        var g = new Fig { Score = -1, No = why, Mins = m.P.Mins };
        if (keep) { m.P.Score = -1; Keep(m, g); return; }
        g.To(m.P); m.Over = _news = true;
    }

    private static void Keep(Man m, Fig g) { g.Read = _read; Kept[m.P.Id] = g; g.To(m.P); m.Over = _news = true; }

    private static void Done(Recruiting f, float now)
    {
        if (_notes++ < 12) Out.Line($"recruit: data scores of {Men.Count} more of the {f.Found.Count} found in {now - _from:0.0} s: {_scored} read, {_few} under {League.MinMinutes} minutes, {_none} without figures; {f.Found.Count(p => p.HasData)} of all have one");
        _a?.End(); Fm.Release(Leagues); Men.Clear(); _league = null;
    }
}
