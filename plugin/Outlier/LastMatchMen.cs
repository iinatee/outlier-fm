using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Last Match > Player Statistics as Outlier's page (LastMatchMenPlan; the owner, 1 Jan 2027 16:05: "Build both as drawn"). FM's own two tables are put away and ours stands
// in their tab (lastmatch.py names it #olr-lm-men). Both teams' players are asked of the match once, as its report asks for them (MatchNowPast), while Key Findings is looked
// at, so that the page is there at the press; what is usual for a player and for their part of the team comes from Outlier's own season figures (League, GroupPeers).
// FM's tables come back where the match has no players' figures, where there is no room, and after a fault. [Views] LastMatchPlayers. Log: "lastmatchmen:".
internal static class LastMatchMen
{
    private const string Part = "lastmatchmen", HostName = "olr-lm-men-page";
    private const float Patient = 1.4f, GiveUp = 4f;             // for everything; for anybody at all

    private sealed class Read
    {
        public TeamHeat.Match M; public ClubAsk A; public float From; public bool Sides, OursHome, Said; public readonly TypedValue[] Team = new TypedValue[2]; public readonly string[] Name = { "", "" };      // home, away
        public readonly List<PastMan>[] Men = { null, null }; public readonly List<PastPlace>[] Places = { new(), new() }; public string Man = ""; public bool Theirs;
    }
    private static readonly List<Read> All = new();                    // the last few matches, the newest at the end
    private static VisualElement _men, _host; private static ClubView _view; private static Read _of; private static MenFacts _f;
    private static readonly List<VisualElement> Fms = new();
    private static string _shown = ""; private static float _lookAt, _builtAt, _tall; private static int _faults, _notes; private static bool _stands, _left;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("lastmatchmen: " + s); }
    private static bool Wanted => _faults < 3 && Settings.On("LastMatchPlayers") && !Settings.PartOff(Part);

    public static void NewSave() { Close(); foreach (var r in All) r.A.End(); All.Clear(); }

    public static void Tick(float now)
    {
        if (_men == null && now < _lookAt) return;
        try
        {
            if (now >= _lookAt)
            {
                _lookAt = now + 0.25f; if (_men != null && _men.panel == null) Close();
                if (!Wanted) { if (_men != null) Close(); return; }
                if (_men == null && LastMatch.Men() is { } at) { _men = at; _left = false; }
                if (_men != null) Whose(now);
            }
            if (_men == null || _of == null) return;
            bool seen = ClubStage.Showing(_men); _of.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / (seen ? 400 : 2000));
            if (!_of.Sides && _of.Team[0] != null && _of.Team[1] != null) Sides(_of);
            if (!_left) Look(now, seen);
        }
        catch (Exception x) { _faults++; Out.Line($"lastmatchmen: {Settings.FirstLine(x.Message)} {ClubPage.Where(x)}{(_faults >= 3 ? "; FM's own table for this session" : "")}"); Close(); _lookAt = now + 2f; }
    }

    private static void Close()
    {
        Back(); try { _host?.RemoveFromHierarchy(); } catch { } try { _view?.Dispose(); } catch { }
        try { if (_men != null) _men.style.height = StyleKeyword.Null; } catch { }
        _men = _host = null; _view = null; _of = null; _f = null; _shown = ""; _stands = false; _tall = 0;
    }
    private static void Back() { foreach (var e in Fms) try { e.style.display = StyleKeyword.Null; } catch { } Fms.Clear(); }
    private static void ToFm(string why) { Note(why + "; FM's own table stays"); _left = true; _stands = false; Back(); if (_host != null) _host.style.display = DisplayStyle.None; if (_men != null) _men.style.height = StyleKeyword.Null; _tall = 0; }

    // The match that is picked above: another one and ours goes until its players are there
    private static void Whose(float now)
    {
        if (TeamHeat.Find(_men) is not { } m || ClubOurs.Team == null) return;
        if (_of?.M == m) return;
        var r = All.Find(q => q.M == m);
        if (r == null)
        {
            while (All.Count >= 4) { All[0].A.End(); All.RemoveAt(0); }
            r = new Read { M = m, A = new ClubAsk(Part) { Stays = true }, From = now }; All.Add(r); var v = m.Fixture;
            r.A.At = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", v));
            for (int i = 0; i < 2; i++) { int n = i; string side = i == 0 ? "HomeTeam" : "AwayTeam"; r.A.Ask(v, side, x => { if (x.Get() != null) r.Team[n] ??= Fm.Rewrap(x); }); r.A.Text(v, side + ".Name", x => r.Name[n] = x); }
        }
        _of = r; _left = _stands = false; _shown = ""; _builtAt = 0f; if (_host != null) _host.style.display = DisplayStyle.None;
    }

    private static void Sides(Read r)
    {
        r.Sides = true; try { r.OursHome = !ClubOurs.Team.Equals(r.Team[1]) && !(ClubAsk.Record(r.Team[1]) is { Kind: >= 0 } a && a == ClubAsk.Record(ClubOurs.Team)); } catch { r.OursHome = true; }
        var v = r.M.Fixture; var a_ = r.A;
        for (int i = 0; i < 2; i++)
        {
            int n = i; var home = TypedValue.Create(i == 0); var at = ClubAsk.PlaceOf(null, r.Team[i], null, null, null, ("ishometeam", home), ("oppoteam", r.Team[1 - i]), ("fixture", v));
            a_.List(v, "PlayerMatchStats", l => Men(r, n, at, l), true, at, 30);
            a_.List(v, "PastMatchPlayerTacticData", l =>
            {
                if (l.Count == 0 || r.Places[n].Count > 0) return;
                foreach (var row in l) { var p = new PastPlace(); r.Places[n].Add(p); a_.Num(row, "SquadNumber", x => p.No = (int)x, true, at); a_.Ask(row, "Position", x => p.Pos = Spot(x), true, at); a_.Num(row, "MatchRating", x => p.Mark = x, false, at); }
            }, true, ClubAsk.PlaceOf(null, r.Team[i], null, true, null, ("ishometeam", home), ("fixture", v)), 30);
        }
    }
    private static int Spot(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }

    private static readonly int[] Asked = LastMatchMenPlan.Outfield.Concat(LastMatchMenPlan.Keeper).SelectMany(q => q.All).Concat(LastMatchMenPlan.Cols).SelectMany(g => new[] { g.V, g.Of }).Where(i => i >= 0).Distinct().ToArray();
    private static void Men(Read r, int side, ClubAsk.Place at, List<TypedValue> rows)
    {
        if (rows.Count == 0 || r.Men[side] != null) return;
        var a = r.A; var men = r.Men[side] = new();
        foreach (var row in rows)
        {
            var m = new PastMan(); var q = m.S; men.Add(m);
            a.Named(row, "Player", q.P, 0, true, at, v => q.Who = v); a.Num(row, "SquadNumber", n => q.No = (int)n, true, at); a.Ask(row, "Position", v => q.Pos = Spot(v), true, at);
            foreach (int i in Asked) { int k = i; a.Num(row, NowRule.Paths[k], n => q.V[k] = n, true, at); }
            a.Num(row, "Goals", n => q.Goals = n, true, at); a.Num(row, "Assists", n => q.Assists = n, true, at); a.Num(row, "TotalRating", n => q.Total = n, true, at);
            a.Num(row, "IncidentType", n => m.What = n, false, at); a.Num(row, "MatchTime", n => m.At = n, false, at);
        }
    }

    // ---- the page ------------------------------------------------------------------------------------------------------------------------------

    private static void Look(float now, bool seen)
    {
        var r = _of; bool some = r.Men[0] is { Count: > 0 } && r.Men[1] is { Count: > 0 }, all = some && r.A.AllIn; float age = now - r.From;
        if (seen && !_stands && Fms.Count == 0) Hide();      // FM's never comes up first and goes again
        if (!some) { if (seen && r.A.Empty && age > GiveUp) ToFm("no players' figures of this match"); return; }
        if (!all && age < Patient || r.Team[0] == null) return;
        if (now >= _builtAt)
        {
            _builtAt = now + (_stands ? 0.25f : 0.05f); bool league = League.Want(); float w = Room(seen, out float h);
            if (w > 0)
            {
                if (w < LastMatchMenPlan.MinW || h < LastMatchMenPlan.MinH) { ToFm($"{w:0} x {h:0} is too little room"); return; }
                string stamp = $"{r.M.Key}/{r.Theirs}/{r.Man}/{w:0}x{h:0}/{r.A.Version}/{league}/{League.Home.GetHashCode()}/{Squad.Version}/{ClubTint.Ours.MarkRgb}";
                if (stamp != _shown) { _shown = stamp; Build(r, league, w, h); }
            }
        }
        if (_view == null || !_view.Pump(seen ? 4.0 : 0.7)) return;
        if (_stands) return;
        _stands = true; Hide(); _host.style.display = DisplayStyle.Flex; Note($"{_f.Us.Men.Count} of ours and {_f.Them.Men.Count} of theirs, {(_f.Them.Ranked ? "both in the league read" : "theirs not in the league read")}; {_view.Made} elements, {age * 1000:0} ms after the match was picked{(seen ? "" : ", before it was looked at")}{(all ? "" : "; without " + r.A.Missing)}");
    }

    // FM's tab is as high as what is in it: ours is given all down to the foot of the page
    private static float Room(bool seen, out float h)
    {
        h = 0; VisualElement box = _men; for (int i = 0; i < 4 && box?.hierarchy.parent != null; i++) box = box.hierarchy.parent;      // lastmatch.py: tab, tabs, head, its two boxes, the page
        if (box?.hierarchy.parent is { } up) box = up; if (box == null) return 0;
        var r = box.worldBound; if (!(r.width > 200) || !(r.height > 200)) return 0;
        if (!seen) { h = _tall > 0 ? _tall : 0; return h > 0 && _men.layout.width > 200 ? _men.layout.width : 0; }
        float w = _men.layout.width, tall = (float)Math.Floor(r.yMax - _men.worldBound.y); if (!(w > 200)) return 0;
        if (tall > 200 && Math.Abs(tall - _tall) > 2) { _tall = tall; _men.style.height = tall; }
        h = _tall; return w;
    }

    private static void Hide()
    {
        for (int i = 0; i < _men.hierarchy.childCount; i++)
        {
            var e = _men.hierarchy[i]; if (_host != null && e.Pointer == _host.Pointer || Fms.Exists(q => q.Pointer == e.Pointer)) continue;
            e.style.display = DisplayStyle.None; Fms.Add(e);
        }
    }

    private static void Build(Read r, bool league, float w, float h)
    {
        var f = _f = new MenFacts { Theirs = r.Theirs, Man = r.Man, Pool = league ? GroupPeers.Pool : null, Reading = !league && !League.Failed }; uint ours = ClubTint.Ours.MarkRgb;
        foreach (var (s, home) in new[] { (f.Us, r.OursHome), (f.Them, !r.OursHome) })
        {
            int i = home ? 0 : 1; s.Name = r.Name[i]; s.Ink = s == f.Us ? ours : LastMatchPlan.Other(ours); var season = league ? League.TeamPlayers(s.Name) : null; s.Ranked = season is { Count: > 0 };
            double last = r.Men.Where(q => q != null).SelectMany(q => q).Where(q => q.At < 200).Select(q => q.At).DefaultIfEmpty(0).Max(); var men = r.Men[i]; var (began, unsaid) = PastRule.Sort(men, r.Places[i]);
            foreach (var m in men.Where(m => m.S.P.Is))
            {
                bool on = m.S.On > 0, from = began.Contains(m.S.No); if (!on && !from && !unsaid.Contains(m.S.No)) { s.Unused.Add(OfferFigures.Surname(m.S.P.Name)); continue; }
                s.Men.Add(LastMatchMenPlan.Man(m, from, last, season?.Find(k => Same(k, m.S))?.Values, League.For(Single(m.S.Pos))?.Short));
            }
        }
        if (_host == null)
        {
            BlackBox.Made(Part); _host = new VisualElement { name = HostName, pickingMode = PickingMode.Ignore }; var s = _host.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 0; s.bottom = 0;
            _view = new ClubView(HostName + "-view", Part, Clicked); _host.Add(_view.Root); ClubStage.Into(_men, _host); _host.style.display = DisplayStyle.None;
        }
        _view.Show(LastMatchMenPlan.Build(f, w, h));
    }
    private static int Single(int mask) => mask & -mask;
    private static bool Same(League.Known k, NowSaid s)
    {
        if (ClubAsk.Record(k.Src) is { Kind: >= 0 } a && s.Who is TypedValue who && ClubAsk.Record(who) is { Kind: >= 0 } b) return a == b;
        return string.Equals(k.Name, s.P.Name, StringComparison.OrdinalIgnoreCase);
    }

    private static void Clicked(string what)
    {
        if (_of == null) return;
        if (what.StartsWith("side:", StringComparison.Ordinal)) { _of.Theirs = what == "side:them"; _of.Man = ""; }
        else if (what.StartsWith("man:", StringComparison.Ordinal)) _of.Man = what[4..];
        _builtAt = 0f;
    }
}
