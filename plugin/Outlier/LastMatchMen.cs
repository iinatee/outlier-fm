using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Last Match > Player Statistics as Outlier's page (LastMatchMenPlan; the owner, 1 Jan 2027 16:05: "Build both as drawn"). It lies over what FM's tabs show (#TabsContent) and is up
// while the players' tab is (#olr-lm-men, lastmatch.py). FM makes that tab only when it is opened (0.56.0: the page waited for it and never started), so ours hangs on the page itself
// and is made while Key Findings is looked at: it is there at the press. FM's tables keep their place under it, out of sight.
// Both teams' players are asked of the match once, as its report asks for them (MatchNowPast); what is usual for a player and for their part of the team comes from Outlier's own
// season figures (League, GroupPeers). FM's tables come back where the match has no players' figures, where there is no room, and after a fault. [Views] LastMatchPlayers. Log: "lastmatchmen:".
internal static class LastMatchMen
{
    private const string Part = "lastmatchmen", HostName = "olr-lm-men-page";
    private const float Patient = 1.4f, GiveUp = 4f;             // for everything; for anybody at all

    private sealed class Read
    {
        public int Key; public TypedValue Fixture; public ClubAsk A; public float From; public bool Sides, OursHome, Said; public readonly TypedValue[] Team = new TypedValue[2]; public readonly string[] Name = { "", "" };      // home, away
        public readonly List<PastMan>[] Men = { null, null }; public readonly List<PastPlace>[] Places = { new(), new() }; public string Man = ""; public bool Theirs;
    }
    private static readonly List<Read> All = new();                    // the last few matches, the newest at the end
    private static VisualElement _page, _tabs, _men, _host; private static ClubView _view; private static Read _of; private static MenFacts _f;
    private static string _shown = ""; private static float _lookAt, _builtAt, _tall, _wide, _root, _noneFrom; private static int _faults, _notes; private static bool _stands, _left, _hid, _told;
    private static void Note(string s) { if (_notes++ < 40) Out.Line("lastmatchmen: " + s); }
    private static bool Wanted => _faults < 3 && Settings.On("LastMatchPlayers") && !Settings.PartOff(Part);

    public static void NewSave() { Close(); foreach (var r in All) r.A.End(); All.Clear(); }

    public static void Tick(float now)
    {
        if (_page == null && now < _lookAt) return;
        try
        {
            if (now >= _lookAt)
            {
                _lookAt = now + 0.25f; if (_page != null && (_page.panel == null || !ClubStage.Showing(_page) && LastMatch.Page() is { } other && other.Pointer != _page.Pointer)) Close();
                if (!Wanted) { if (_page != null) Close(); return; }
                if (_page == null && LastMatch.Page() is { } at)
                {
                    _page = at; _tabs = at.Q("TabsContent", (string)null); _left = _told = false; _noneFrom = now;      // the outer one comes first
                    if (_tabs == null) ToFm("the page has no tabs as they are known");
                }
                if (_page != null && _tabs != null) Whose(now);
            }
            if (_page == null || _tabs == null) return;
            bool about = ClubStage.Showing(_page), up = about && Opened();
            if (_of != null)
            {
                _of.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / (up ? 400 : 2000));
                if (!_of.Sides && _of.Team[0] != null && _of.Team[1] != null) Sides(_of);
                if (!_left) Look(now, about, up);
            }
            Show(up, now);
        }
        catch (Exception x) { _faults++; Out.Line($"lastmatchmen: {Settings.FirstLine(x.Message)} {ClubPage.Where(x)}{(_faults >= 3 ? "; FM's own table for this session" : "")}"); Close(); _lookAt = now + 2f; }
    }

    // Is FM's tab of the players the one that is up? It is made when it is first opened, and may be made again
    private static bool Opened()
    {
        if (_men == null || _men.panel == null)
        {
            _men = null; for (int i = 0; i < _tabs.hierarchy.childCount && _men == null; i++) if (_tabs.hierarchy[i].name == LastMatch.MenTab) _men = _tabs.hierarchy[i];
            if (_men == null) return false;
        }
        return ClubStage.Showing(_men);
    }

    // Ours with the tab. What FM's tabs show is out of sight from before the press, so that its table isn't seen first; under Key Findings there is nothing in it
    private static bool _shows;
    private static void Show(bool up, float now)
    {
        bool ours = up && _stands && !_left; if (_host != null && ours != _shows) { _shows = ours; _host.style.display = ours ? DisplayStyle.Flex : DisplayStyle.None; }
        if (up && !_told) { _told = true; Note(ours ? "opened, there at once" : $"opened before it was ready: match {(_of == null ? "not known" : $"read for {(now - _of.From) * 1000:0} ms")}{(_left ? ", left to FM" : "")}"); }
        if (!up) _told = false;
        if (_of == null && up && !_left && now - _noneFrom > Patient) ToFm("the picked match can't be told");
        if (_hid == !_left) return; _hid = !_left; if (_hid) _tabs.style.opacity = 0f; else _tabs.style.opacity = StyleKeyword.Null;
    }

    private static void Close()
    {
        try { _host?.RemoveFromHierarchy(); } catch { } try { _view?.Dispose(); } catch { } try { if (_tabs != null) _tabs.style.opacity = StyleKeyword.Null; } catch { }
        _page = _tabs = _men = _host = null; _view = null; _of = null; _f = null; _shown = ""; _stands = _hid = _left = _shows = false; _tall = _wide = 0;
    }
    private static void ToFm(string why) { Note(why + "; FM's own table stays"); _left = true; _stands = false; }

    // The match that is picked above: another one and ours goes until its players are there. Only the grid of Key Findings has it as "fixture", the page as "selectedfixture"
    private static void Whose(float now)
    {
        var v = Fm.Rewrap(Fm.Context(_page, "selectedfixture", out _, true)); var id = v?.Get()?.TryCast<InteropReference>(); if (id == null || ClubOurs.Team == null) return;
        int key = id.GetHashCode(); if (_of?.Key == key) return;
        var r = All.Find(q => q.Key == key);
        if (r == null)
        {
            while (All.Count >= 4) { All[0].A.End(); All.RemoveAt(0); }
            r = new Read { Key = key, Fixture = v, A = new ClubAsk(Part) { Stays = true }, From = now }; All.Add(r);
            r.A.At = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", v));
            for (int i = 0; i < 2; i++) { int n = i; string side = i == 0 ? "HomeTeam" : "AwayTeam"; r.A.Ask(v, side, x => { if (x.Get() != null) r.Team[n] ??= Fm.Rewrap(x); }); r.A.Text(v, side + ".Name", x => r.Name[n] = x); }
        }
        _of = r; _left = _stands = false; _shown = ""; _builtAt = 0f;
    }

    private static void Sides(Read r)
    {
        r.Sides = true; try { r.OursHome = !ClubOurs.Team.Equals(r.Team[1]) && !(ClubAsk.Record(r.Team[1]) is { Kind: >= 0 } a && a == ClubAsk.Record(ClubOurs.Team)); } catch { r.OursHome = true; }
        var v = r.Fixture; var a_ = r.A;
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

    private static void Look(float now, bool about, bool up)
    {
        var r = _of; bool some = r.Men[0] is { Count: > 0 } && r.Men[1] is { Count: > 0 }, all = some && r.A.AllIn; float age = now - r.From;
        if (!some) { if (about && r.A.Empty && age > GiveUp) ToFm("no players' figures of this match"); return; }
        if (!all && age < Patient || r.Team[0] == null) return;
        if (now >= _builtAt)
        {
            _builtAt = now + (_stands ? 0.25f : 0.05f); bool league = League.Want(); if (about) Measure();
            if (_wide > 0 && _tall > 0)
            {
                if (_wide < LastMatchMenPlan.MinW || _tall < LastMatchMenPlan.MinH) { ToFm($"{_wide:0} x {_tall:0} is too little room"); return; }
                string stamp = $"{r.Key}/{r.Theirs}/{r.Man}/{_wide:0}x{_tall:0}/{r.A.Version}/{league}/{League.Home.GetHashCode()}/{Squad.Version}/{ClubTint.Ours.MarkRgb}";
                if (stamp != _shown) { _shown = stamp; Build(r, league, _wide, _tall); }
            }
        }
        if (_view == null || !_view.Pump(up ? 4.0 : 0.7) || _stands || _shown == "") return;
        _stands = true; Note($"{_f.Us.Men.Count} of ours and {_f.Them.Men.Count} of theirs, {(_f.Them.Ranked ? "both in the league read" : "theirs not in the league read")}; {_view.Made} elements, {_wide:0} x {_tall:0}, {age * 1000:0} ms after the match was picked{(up ? "" : ", before it was opened")}{(all ? "" : "; without " + r.A.Missing)}");
    }

    // From where FM's tabs begin down to the foot of what is in view. The most that was seen counts: one tab may leave the page lower than the other
    private static void Measure()
    {
        var at = _tabs.worldBound; var on = _page.worldBound; if (!(at.width > 200) || !(on.height > 200)) return;
        float foot = float.MaxValue, root = 0; for (var e = _page; e != null; e = e.hierarchy.parent) { var b = e.worldBound; if (b.height > 200) foot = Math.Min(foot, b.yMax); root = b.height; }
        float w = (float)Math.Floor(at.width), tall = (float)Math.Floor(foot - at.y) - 6; if (w != _wide || root != _root) { _wide = w; _root = root; _tall = 0; }
        if (tall > _tall + 2) _tall = tall; if (_host != null) Place();
    }
    private static Rect _put;
    private static void Place()
    {
        var at = _tabs.worldBound; var on = _page.worldBound; var to = new Rect(at.x - on.x, at.y - on.y, _wide, _tall); if (to == _put) return;
        _put = to; var s = _host.style; s.left = to.x; s.top = to.y; s.width = to.width; s.height = to.height;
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
            BlackBox.Made(Part); _host = new VisualElement { name = HostName }; _host.style.position = Position.Absolute; _host.style.display = DisplayStyle.None; _shows = false; _put = default;      // it takes the mouse: FM's table is under it
            _view = new ClubView(HostName + "-view", Part, Clicked); _host.Add(_view.Root); ClubStage.Into(_page, _host); Place();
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
