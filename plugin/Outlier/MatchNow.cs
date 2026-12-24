using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The match page (Nathan 23 Dec 2026 22:34 and 23:09, MatchNowFacts.cs): MatchNowPlan says what goes where, NowBook keeps what FM has said, here
// is what FM is asked, what is read off FM's own elements, and what is pressed.
//
//  * The page lies in FM's OverviewPrototype, beside what FM hides and shows and not in it (Nathan: "The menu keeps flashing when playing the
//    match"). It stands while FM's own part of the screen is there; gone for less than Hold, and nothing of it is seen. Its parts are never
//    emptied: each is changed where another figure has come, at most once a second (ClubView.Renew, Bx.Live).
//  * Under it FM's template holds what only FM can draw or work out (matchdata.py, #OlrNow): the live pitch, seen through a hole in our page; and
//    out of sight the two passing maps, the momentum and the dugout. What those say is read off them; the dugout's buttons are pressed there.
//  * A list FM gives again is asked about anew beside the old one, which goes once the new one is in (Feed).
//  * Heat maps: one player at a time (TeamHeat.cs), when the match is paused or ten minutes have gone by.
//  * A fault, too little room, the setting off: the page of 0.19 in the same place (#OlrNowOr).
// [Views] MatchPage. Log: "matchnow:".
internal static class MatchNow
{
    private const string Part = "matchnow";
    private const float Hold = 0.12f, Patient = 20f, Slow = 0.6f, Settle = 1.2f, Again = 2f, Stale = 9f, HeatEvery = 10, HeatPaused = 3;

    // One of FM's lists and what is asked of each thing in it
    internal sealed class Feed<T>
    {
        private readonly Func<ClubAsk, TypedValue, T> _ask; private readonly Func<ClubAsk.Place> _at;
        private ClubAsk _new; private List<T> _coming; private List<TypedValue> _next, _is;
        private float _sentAt = -100, _heardAt; private int _heard, _minute;
        public ClubAsk A; public List<T> Rows = new(); public int Version, Times;
        public Feed(Func<ClubAsk.Place> at, Func<ClubAsk, TypedValue, T> ask) { _at = at; _ask = ask; }

        public void Come(List<TypedValue> l)
        {
            if (l.Count == 0 && _is != null) return;                          // empty for a moment: FM fills it again
            if (!Same(l, _next ?? _is)) _next = l;
        }
        public void Tick(float now, long until, int minute, bool playing)
        {
            if (_new == null && _next != null && now - _sentAt > Again)
            {
                _is = _next; _next = null; _sentAt = now; Times++;
                _new = new ClubAsk(Part) { At = _at(), Stays = true }; _coming = new List<T>();
                foreach (var v in _is) _coming.Add(_ask(_new, v));
            }
            if (_new != null)
            {
                _new.Pump(until);
                if (!_new.AllIn && now - _sentAt < Settle || !_new.Empty) return;
                A?.End(); A = _new; Rows = _coming; _new = null; _coming = null; Version++; _heard = A.Version; _heardAt = now; _minute = minute;
                return;
            }
            if (A == null) return;
            if (A.Version != _heard) { _heard = A.Version; _heardAt = now; _minute = minute; Version++; }
            // FM works some figures out when they are first asked for and not again: nothing new for two minutes of play, and they are asked for afresh
            else if (playing && _next == null && now - _heardAt > Stale && minute >= _minute + 2) { A.End(); A = null; _next = _is; _sentAt = now - Again + 0.05f; }
        }
        public void End() { A?.End(); _new?.End(); A = _new = null; _next = _is = null; }
    }

    internal static bool Same(List<TypedValue> a, List<TypedValue> b)
    {
        if (b == null || a.Count != b.Count) return false;
        for (int i = 0; i < a.Count; i++) { try { if (!a[i].Equals(b[i])) return false; } catch { return false; } }
        return true;
    }

    internal sealed class HeatRead
    {
        public List<TypedValue> Men; public readonly Dictionary<int, int> No = new();      // by its place in FM's list: the shirt number
        public TeamHeatPlan Plan; public ClubAsk One, Who; public double Most; public int Next = -1, Came, Way, Rounds; public float SentAt; public int DoneAt = -100; public bool Got;
        public Dictionary<int, float[]> Grids = new();
    }

    internal sealed class SideOf
    {
        public TypedValue Team; public ClubAsk.Place At; public Feed<NowSaid> Pitch, Squad; public readonly HeatRead Heat = new();
        public List<NowEvent> Told = new(); public ClubAsk Incidents;
        public ulong NetSum; public float NetAt = -100;
    }

    // One match: what is known of it stays while its page comes and goes
    internal sealed class Match
    {
        public TypedValue V; public readonly NowFacts F = new(); public NowBook Book; public readonly ClubAsk A = new(Part) { Stays = true };
        public readonly SideOf[] S = { new(), new() }; public Feed<NowRow> Table; public ClubAsk.Place At; public TypedValue Ours;
        public bool Sides, Playing = true; public float From; public readonly Dictionary<string, float> Due = new(); public readonly HashSet<string> New = new();
        public readonly int[] Seen = new int[5]; public int Tips, TipAt = -1, TipMin = -1;
        public int First = -1;                                               // how bold you began: FM's step of the mentality at kick-off, where it was seen
        public ClubAsk More; public (string, object, object, object, object, int) MoreOf; public float MoreAt; public int MoreHeard;      // a player's own page
        public SideOf Of(bool home) => S[home ? 0 : 1];
        public void Mark(params string[] parts) { foreach (string p in parts) New.Add(p); }
        public void End()
        {
            A.End(); Table?.End(); More?.End();
            foreach (var s in S) { s.Pitch?.End(); s.Squad?.End(); s.Heat.One?.End(); s.Heat.Who?.End(); s.Incidents?.End(); }
        }
    }

    // FM's page and ours in it
    private sealed class Page
    {
        public VisualElement Panel, Root, Tiles, Fm, Pitch, Dug, Under, Host, PopHost; public readonly FMPassMapPanel[] Net = new FMPassMapPanel[2]; public FMMatchMomentumChart Mom;
        public ClubView View, Pop; public float X, Y, W, H, K = 1, From, NextFind, NextRoom, GoneAt = -1, OpenAt = -1, NextRead; public float OutAt = -1; public bool Shown, Built, OldSeen; public string Open = ""; public int PopSeen; public float PopAt;
    }

    private static Page _p; private static Match _m; private static bool _broken, _old; private static int _faults, _notes, _blinks; private static float _wait = -1;
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Ask = new();

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    // Ours is on the screen: pictures, hover icons and tooltips are served in a match too then (Probe)
    internal static bool Up => _p is { Shown: true };
    private static bool Wanted => !_broken && !Settings.PartOff(Part) && Settings.On("MatchPage");

    public static void Opened(VisualElement panel)
    {
        if (panel?.name != "OverviewPrototype") return;
        Leave(); _m?.End(); _m = null; _old = false; _blinks = 0;
        _p = new Page { Panel = panel, From = Time.realtimeSinceStartup };
    }
    public static void NewSave() { Leave(); _m?.End(); _m = null; }
    // The match has been over for a while: nothing of FM's comes back to it
    internal static bool Past(float now) => !MatchMode.Live && now - MatchMode.EndedAt > 30f;

    private static void Leave()
    {
        if (_p is not { } p) return;
        _p = null; Take(p);
    }
    private static void Take(Page p)
    {
        try { p.View?.Dispose(); p.Pop?.Dispose(); } catch { }
        foreach (var e in new[] { p.Under, p.Host, p.PopHost }) try { e?.RemoveFromHierarchy(); } catch { }
        p.View = p.Pop = null; p.Under = p.Host = p.PopHost = null; p.Shown = p.Built = false; p.Open = "";
    }

    public static void Tick(float now)
    {
        if (_p is not { } p) { if (_m != null && Past(now)) { _m.End(); _m = null; } return; }         // Serve began it, without a page of ours to end it with
        try
        {
            // FM says once that it opened this page: ours must not leave it for good over a moment out of the tree, or a match that starts slowly
            bool gone = p.Panel.panel == null;
            if (MatchMode.Live || !MatchMode.Hooked) p.OutAt = -1;
            else if (p.OutAt < 0) p.OutAt = now;
            else if (now - p.OutAt > (gone ? 2f : 30f)) { Leave(); _m?.End(); _m = null; return; }
            if (gone) return;
            if (!Wanted || _old) { Old(p, now); return; }
            if (_m == null) { Begin(p, now); if (_m == null) return; }
            Read(p, _m, now);
            Stand(p, now);
            if (p.Host == null) return;
            // Tactics and the pages like it, over this one, ask for the same and more: it isn't ended under them
            if (Time.frameCount - _others > 2 && More(_m, p.Open, false, now)) _m.New.Add("pop");
            Paint(p, _m, now); Saying(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            Take(p); _old = _broken;
        }
    }

    // ---- where it stands ----------------------------------------------------------------------------------------------------------------------------------

    // The page of 0.19 in our place
    private static void Old(Page p, float now)
    {
        if (p.Host != null) Take(p);
        if (now < p.NextFind) return;
        p.NextFind = now + (p.OldSeen ? 2f : 0.3f);
        var or = p.Panel.Q("OlrNowOr", (string)null)?.TryCast<BindableSwitchElement>();
        if (or == null) return;
        p.OldSeen = true; if (!or.IsVisible(1)) { or.SetVisible(1); Note("the page of 0.19 is shown"); }
    }

    private static void Find(Page p)
    {
        if (p.Root == null)
        {
            var at = p.Panel.Q("BindableSwitchElement_IsInOverview", (string)null);
            p.Root = at?.hierarchy.parent;
        }
        if (p.Tiles?.panel == null) { p.Tiles = p.Panel.Q("OverviewTiles", (string)null); }
        if (p.Tiles != null && p.Fm?.panel == null)
        {
            p.Fm = p.Tiles.Q("OlrNow", (string)null); if (p.Fm == null) return;
            p.Pitch = p.Fm.Q("OlrNowPitch", (string)null); p.Dug = p.Fm.Q("OlrNowDugout", (string)null);
            for (int i = 0; i < 2; i++) p.Net[i] = p.Fm.Q($"OlrNowPass{i}", (string)null)?.TryCast<FMPassMapPanel>();
            p.Mom = p.Fm.Q("OlrNowMomentum", (string)null)?.TryCast<FMMatchMomentumChart>();
            p.W = 0;                                                          // FM made it anew: the pitch goes to its place again
            Note($"FM's part is there after {(Time.realtimeSinceStartup - p.From) * 1000:0} ms (pitch {(p.Pitch != null ? "yes" : "no")}, passing {(p.Net[0] != null && p.Net[1] != null ? "yes" : "no")}, momentum {(p.Mom != null ? "yes" : "no")}, dugout {(p.Dug != null ? "yes" : "no")})");
        }
    }

    private static void Stand(Page p, float now)
    {
        bool lost = p.Tiles?.panel == null || p.Fm?.panel == null;
        if (lost && now >= p.NextFind) { p.NextFind = now + (p.Shown ? 0.02f : 0.15f); Find(p); }
        // FM's page is open and has none of ours in it: a screen it wasn't laid out for (16:9), or templates of another version
        if (p.Host == null && p.Fm == null && p.Tiles?.panel != null && p.Tiles.areAncestorsAndSelfDisplayed)
        {
            if (p.OpenAt < 0) p.OpenAt = now;
            else if (now - p.OpenAt > 5f) { Note("FM's page has no place for ours: left as it is"); Leave(); _m?.End(); _m = null; return; }
        }
        bool there = p.Tiles?.panel != null && p.Fm?.panel != null && p.Tiles.areAncestorsAndSelfDisplayed;
        if (there && (now >= p.NextRoom || p.W == 0)) { p.NextRoom = now + 0.5f; Room(p, now); if (_p != p || _old) return; }
        if (p.Host == null) return;
        if (there && p.Built)
        {
            if (p.GoneAt >= 0) { if (p.Shown && _blinks++ < 5) Note($"FM's page was away for {(now - p.GoneAt) * 1000:0} ms: ours stayed"); p.GoneAt = -1; }
            if (!p.Shown) { p.Shown = true; See(p, true); }
        }
        else if (p.Shown && !there)
        {
            if (p.GoneAt < 0) p.GoneAt = now;
            if (now - p.GoneAt > Hold) { p.Shown = false; p.GoneAt = -1; See(p, false); Close(p); }
        }
    }
    private static void See(Page p, bool on) { foreach (var e in new[] { p.Under, p.Host }) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

    private static void Room(Page p, float now)
    {
        var all = p.Root.worldBound; var at = p.Tiles.worldBound;
        float w = at.width, h = at.height, x = at.x - all.x, y = at.y - all.y;
        if (!(w > 100) || !(h > 100) || float.IsNaN(x + y)) { if (now - p.From > Patient && p.Host == null) { Note("no room given"); _old = true; } return; }
        if (Math.Abs(w - p.W) < 0.5f && Math.Abs(h - p.H) < 0.5f && Math.Abs(x - p.X) < 0.5f && Math.Abs(y - p.Y) < 0.5f && p.Host != null) return;
        float k = Math.Min(w / MatchNowPlan.MinW, h / MatchNowPlan.NeedH);
        if (k < 0.7f || !MatchNowPlan.Fits(w / k, h / k)) { Note($"{w:0} x {h:0} is too little room"); _old = true; Take(p); return; }
        p.X = x; p.Y = y; p.W = w; p.H = h; p.K = k;
        if (p.Host == null) Mount(p);
        foreach (var e in new[] { p.Under, p.Host, p.PopHost }) { var s = e.style; s.left = x; s.top = y; s.width = w; s.height = h; }
        p.View.Zoom = p.Pop.Zoom = k;
        var (px, py, pw, ph) = MatchNowPlan.Pitch(w / k);
        if (p.Pitch != null) { var o = p.Fm.worldBound; var s = p.Pitch.style; s.left = px * k + at.x - o.x; s.top = py * k + at.y - o.y; s.width = pw * k; s.height = ph * k; }
        var g = p.Under.hierarchy[0].style; g.left = px * k; g.top = py * k; g.width = pw * k; g.height = ph * k;
        p.Built = false; p.View.Show(MatchNowPlan.Build(_m.F, w / k, h / k).Zoom(k)); _m.New.Clear();
        Close(p);
        Note($"{w:0} x {h:0} at {x:0},{y:0}: drawn {k:0.000} times as large");
    }

    private static void Mount(Page p)
    {
        BlackBox.Made(Part);
        VisualElement Layer(string name, bool takes)
        {
            var e = new VisualElement { name = name, pickingMode = takes ? PickingMode.Position : PickingMode.Ignore };
            e.style.position = Position.Absolute; e.style.overflow = Overflow.Hidden; e.style.display = DisplayStyle.None; ClubStage.Dress(e);
            return e;
        }
        p.Under = Layer("olr-match-now-under", false); p.Host = Layer("olr-match-now", false); p.PopHost = Layer("olr-match-now-pop", true);
        // what is seen through the hole while FM has no pitch there
        var grass = new VisualElement { pickingMode = PickingMode.Ignore }; grass.style.position = Position.Absolute; grass.style.backgroundColor = Hex(0x0C5236); p.Under.Add(grass);
        p.View = new ClubView("olr-match-now-view", Part, what => Clicked(p, what)); p.Host.Add(p.View.Root);
        p.Pop = new ClubView("olr-match-now-pop-view", Part, what => Clicked(p, what)); p.PopHost.Add(p.Pop.Root);
        // ours over FM's page and under FM's foot: the commentary and the squad bar
        var foot = p.Root.Q("FooterContainer", (string)null); int n = p.Root.hierarchy.childCount, to = n;
        for (int i = 0; i < n; i++) if (foot != null && p.Root.hierarchy[i].Pointer == foot.Pointer) to = i;
        p.Root.hierarchy.Insert(to, p.PopHost); p.Root.hierarchy.Insert(to, p.Host); p.Root.hierarchy.Insert(0, p.Under);
    }

    // ---- what FM is asked ---------------------------------------------------------------------------------------------------------------------------------------

    private static TypedValue V(bool b) => TypedValue.Create(b);
    private static TypedValue V(int n) => TypedValue.Create(n);

    private static void Begin(Page p, float now)
    {
        Find(p);
        if (p.Root == null) { if (now - p.From > Patient) { Note("FM's page is made in another way"); _old = true; } return; }
        if (!ClubOurs.Who(now)) return;
        TypedValue match = null;
        try { match = Fm.Context(p.Root, "match", out _, true); } catch { }
        if (match?.Get() != null) { Start(Fm.Rewrap(match), now); return; }
        if (now < _wait) return;
        _wait = now + 2f;
        void Got(TypedValue v) { if (v?.Get() != null && _m == null && _p == p) Start(Fm.Rewrap(v), Time.realtimeSinceStartup); }
        try { Fm.Release(Ask); Ask.Add(Fm.Within(Fm.Scope(p.Root, out _), "match", Got)); } catch { }
        if (now - p.From > Patient) { Note("no match behind the page"); _old = true; }
    }

    private static void Start(TypedValue match, float now)
    {
        if (match == null) return;
        Fm.Release(Ask); _wait = -1;
        var m = _m = new Match { V = match, From = now, Ours = ClubOurs.Team }; m.Book = new NowBook(m.F); var a = m.A; var f = m.F;
        a.At = m.At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", match));
        a.Ask(match, "IsHomeTeamHuman", v => f.OursHome = ClubAsk.Yes(v), false);
        a.Ask(match, "HomeTeam", v => { if (v.Get() != null) m.S[0].Team ??= Fm.Rewrap(v); }); a.Ask(match, "AwayTeam", v => { if (v.Get() != null) m.S[1].Team ??= Fm.Rewrap(v); });
        a.Num(match, "MatchTimeInMinutes", n => Minute(m, (int)n), false); a.Text(match, "MatchTime", s => { if (f.Minute < 0 || NowRule.Minute(s) > f.Minute) Minute(m, NowRule.Minute(s)); }, false);
        a.Ask(match, "IsInExtraTime", v => { f.Extra = ClubAsk.Yes(v); m.Mark("mom"); }, false);
        a.Ask(match, "IsPlaying", v => { bool on = ClubAsk.Yes(v); if (on == m.Playing) return; m.Playing = on; if (!on) { m.Due.Clear(); m.Of(true).NetAt = m.Of(false).NetAt = -100; } }, false);
        a.Num(match, "Tactic.Mentality", n => { if (m.First < 0 && f.Minute is >= 0 and <= 1) m.First = (int)n; }, false);
        a.Ask(match, "MatchHasLiveLeagueTable", v => { bool none = !ClubAsk.Yes(v); if (none == f.NoTable) return; f.NoTable = none; m.Mark("table"); }, false);
    }

    private static void Minute(Match m, int n)
    {
        if (n < 0 || n == m.F.Minute || n > 200) return;
        m.F.Minute = n; m.Mark("mom");
    }

    // Both teams known: the rest
    private static void Teams(Match m)
    {
        m.Sides = true; var f = m.F; var a = m.A; var v = m.V;
        // your own team by itself where it can be told, else FM's word
        try { if (m.Ours != null) { if (m.Ours.Equals(m.S[0].Team)) f.OursHome = true; else if (m.Ours.Equals(m.S[1].Team)) f.OursHome = false; } } catch { }
        foreach (bool home in new[] { true, false })
        {
            var s = m.Of(home); var d = f.Of(home); var other = m.Of(!home).Team; int i = home ? 0 : 1; string which = home ? "Home" : "Away";
            var at = s.At = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("ishometeam", V(home)), ("oppoteam", other), ("match", v), ("fixture", v));
            void All(params string[] parts) => m.Mark(parts);
            a.Named(s.Team, "", d.Team, 0, true, at); a.Text(s.Team, "ShortName", x => { d.Team.Brief = x; All("team" + i, "heat" + i, "mom", "pass" + i, "table"); }, false, at); a.Text(s.Team, "Name", _ => All(MatchNowPlan.Parts), false, at);
            TypedValue kitted = null;
            a.Ask(v, "KitShirtStyle", k =>
            {
                if (k.Get() == null) return;
                try { if (kitted != null && kitted.Equals(k)) return; } catch { }
                kitted = Fm.Rewrap(k);
                var kit = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("kittype", Fm.Rewrap(k)), ("oppoteam", other), ("match", v));
                a.Ask(s.Team, "KitForMatch.TextBackgroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.One) { d.One = c; Coloured(m, home); All(MatchNowPlan.Parts); } }, false, kit);
                a.Ask(s.Team, "KitForMatch.ForegroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.Two) { d.Two = c; All("pass" + i); } }, false, kit);
            }, false, at);
            s.Pitch = new(() => s.At, (q, row) => Man(q, row, m, home)); s.Squad = new(() => s.At, (q, row) => Mate(q, row));
            a.List(v, "PlayerMatchStatsOnPitch", l => s.Pitch.Come(l), false, at, 11);
            a.List(v, $"Match{which}TeamPlayers", l => s.Squad.Come(l), false, at, 40);
            a.List(v, $"HeatMap{which}TeamPlayerList", l => { if (l.Count > 0) Listed(m, s, l); }, false, at, 40);
            a.List(v, $"Incidents{which}Team", l => Told(m, s, home, l), false, at, 60);
            for (int n = 0; n < NowRule.Stats.Length; n++) { int k = n; a.Num(v, "Stats." + NowRule.Stats[k].Path, x => { if (d.S[k] == x) return; d.S[k] = x; m.Mark("stats"); }, false, at); }
            a.Num(v, "MatchLastFiveMinutesPossession", x => { if (d.Five == x) return; d.Five = x; m.Mark("now"); }, false, at);
            for (int n = 0; n < LastMatchPlan.Cells.Length; n++)
            {
                int k = n; string cell = $"{which}ShotMap.ShotLocationPitch.{NowRule.Cell(k)}.";
                a.Num(v, cell + "SubjectStatValue", x => { d.Shots[k] = ((int)x, d.Shots[k].Xg); m.Mark("shots" + i); }, false, at); a.Num(v, cell + "XgValue", x => { d.Shots[k] = (d.Shots[k].N, x); m.Mark("shots" + i); }, false, at);
            }
        }
        m.Table = new(() => m.At, (q, row) => Club(q, row, m)); a.List(v, "MatchLiveLeagueTable", l => m.Table.Come(l), false, m.At, 30);
        a.Num(v, "MatchDugoutEventCount", n => { m.Tips = (int)n; m.Mark("dug"); }, false, m.At); a.Num(v, "MatchDugoutSelectedEventIndex", n => { m.TipAt = (int)n; m.Mark("dug"); }, false, m.At);
        a.Num(v, "MatchDugoutSelectedEvent.AnalysisFeedbackMinute", n => { m.TipMin = (int)n; m.Mark("dug"); }, false, m.At);
    }

    // One on the pitch: PlayerMatchStatsReference
    private static NowSaid Man(ClubAsk a, TypedValue row, Match m, bool home)
    {
        var q = new NowSaid { Row = row };
        a.Named(row, "Player", q.P, 0, true, null, v => q.Rec = ClubAsk.Record(v).No); a.Text(row, "Player.ShirtName", x => q.Shirt = x); a.Num(row, "SquadNumber", n => q.No = (int)n);
        a.Ask(row, "Position", v => { double n = ClubAsk.Number(v); q.Pos = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; });
        for (int i = 0; i < NowRule.Row; i++) { int k = i; a.Num(row, NowRule.Paths[k], n => q.V[k] = n); }
        a.Num(row, "Goals", n => q.Goals = n); a.Num(row, "Assists", n => q.Assists = n);
        a.Ask(row, "YellowCardedInMatch", v => q.Yellow = ClubAsk.Yes(v)); a.Ask(row, "RedCardedInMatch", v => q.Red = ClubAsk.Yes(v));
        a.Num(row, "IncidentType", n => q.Hurt = n is 5 or 7, false); a.Num(row, "TotalRating", n => q.Rating = n, false);
        return q;
    }
    // One of the squad: MatchPlayerReference
    private static NowSaid Mate(ClubAsk a, TypedValue row)
    {
        var q = new NowSaid { Row = row };
        a.Num(row, "SquadNumber", n => q.No = (int)n); a.Num(row, "MatchRating", n => q.Rating = n); a.Num(row, "CameOnMinute", n => q.On = n); a.Num(row, "CameOffMinute", n => q.Off = n);
        a.Named(row, "Person", q.P); a.Text(row, "Person.ShirtName", x => q.Shirt = x);
        return q;
    }
    private static NowRow Club(ClubAsk a, TypedValue row, Match m)
    {
        var q = new NowRow();
        a.Named(row, "Team", q.Team, 0, true, null, v => { try { q.Ours = m.Ours != null && m.Ours.Equals(v); } catch { } }); a.Text(row, "Team.ShortName", x => q.Team.Brief = x, false);
        a.Num(row, "TablePosition", n => q.Place = (int)n); a.Num(row, "LeagueGoalDifference", n => q.Diff = n); a.Num(row, "LeaguePoints", n => q.Points = n);
        a.Ask(row, "IsRisingUpTable", v => { if (ClubAsk.Yes(v)) q.Move = 1; else if (q.Move > 0) q.Move = 0; }, false); a.Ask(row, "IsFallingDownTable", v => { if (ClubAsk.Yes(v)) q.Move = -1; else if (q.Move < 0) q.Move = 0; }, false);
        a.Num(row, "StageQualificationPlaceColorGroupId", n => q.Zone = CompSitePlan.ZoneInk((int)n), false);
        return q;
    }

    private static void Told(Match m, SideOf s, bool home, List<TypedValue> rows)
    {
        if (rows.Count == 0 && s.Told.Count > 0) return;
        s.Incidents?.End(); var a = s.Incidents = new ClubAsk(Part) { At = s.At, Stays = true }; var l = new List<NowEvent>(); s.Told = l;
        foreach (var row in rows)
        {
            var e = new NowEvent { Home = home, Minute = -1 }; bool shown = false;
            a.Num(row, "IncidentType", n => { shown = NowRule.Kind((int)n) is { } k; if (shown) { e.Kind = NowRule.Kind((int)n).Value; if (!l.Contains(e)) l.Add(e); } }); a.Text(row, "TimeString", x => e.Minute = NowRule.Minute(x));
            a.Text(row, "Player.ShirtName", x => e.Who = x);
        }
    }

    // ---- every frame ----------------------------------------------------------------------------------------------------------------------------------------------

    // Tactics lies over this page, which goes on knowing (MatchShape). Where Outlier doesn't draw it, what is known of the match comes from here all the same
    internal static Match Serve(VisualElement at, float now)
    {
        if (_m == null)
        {
            if (!ClubOurs.Who(now)) return null;
            TypedValue match = null; try { match = Fm.Context(at, "match", out _, true); } catch { }
            if (match?.Get() == null) return null;
            Start(Fm.Rewrap(match), now); if (_m == null) return null;
        }
        if (_knew != Time.frameCount) Know(_m, now, Idle.ForPage(2));
        return _m;
    }
    private static int _knew, _others = -100;

    private static void Read(Page p, Match m, float now)
    {
        if (!Know(m, now, Idle.ForPage(p.Shown ? 1.5 : 3)) || now < p.NextRead) return;
        p.NextRead = now + 0.35f;
        if (p.Fm?.panel == null) return;
        Momentum(p, m); for (int i = 0; i < 2; i++) Passing(p, m, i, now); Dugout(p, m); Heat(p, m, now);
    }

    // What FM has been asked for, put into the book. False: the two teams aren't known yet
    private static bool Know(Match m, float now, long until)
    {
        _knew = Time.frameCount; m.A.Pump(until);
        if (!m.Sides) { if (m.S[0].Team != null && m.S[1].Team != null) Teams(m); return false; }
        var f = m.F;
        for (int i = 0; i < 2; i++)
        {
            var s = m.S[i]; bool home = i == 0; s.Incidents?.Pump(until); s.Heat.Who?.Pump(until); s.Pitch.Tick(now, until, f.Minute, m.Playing); s.Squad.Tick(now, until, f.Minute, m.Playing);
            if (s.Pitch.Version == m.Seen[i] && s.Squad.Version == m.Seen[2 + i]) continue;
            m.Mark("book" + i);
        }
        int table = m.Table.Version; m.Table.Tick(now, until, f.Minute, m.Playing); if (m.Table.Version != table) m.Mark("table");
        for (int i = 0; i < 2; i++)
        {
            if (!m.New.Contains("book" + i) || now < m.Due.GetValueOrDefault("book" + i)) continue;
            var s = m.S[i]; bool home = i == 0; m.New.Remove("book" + i); m.Due["book" + i] = now + 0.8f; m.Seen[i] = s.Pitch.Version; m.Seen[2 + i] = s.Squad.Version;
            m.Book.Squad(home, s.Squad.Rows); m.Book.Pitch(home, s.Pitch.Rows); m.Book.Told(home, s.Told); m.Book.Events(); m.Mark("team" + i, "pass" + i, "mom");
            f.Known |= f.Of(home).Men.Count > 0;
        }
        return true;
    }

    // The part that has waited longest for its turn is drawn again, one a frame
    private static void Paint(Page p, Match m, float now)
    {
        bool done = p.View.Pump(p.Shown ? 1.5 : 4);
        if (!p.Built) { if (done) { p.Built = true; Note($"drawn {(now - p.From) * 1000:0} ms after FM opened its page ({p.View.Made} elements)"); } return; }
        if (done && p.Shown)
            foreach (string k in MatchNowPlan.Parts)
            {
                if (!m.New.Contains(k) || now < m.Due.GetValueOrDefault(k)) continue;
                m.New.Remove(k); m.New.Add("pop"); m.Due[k] = now + (k is "dug" or "now" ? 0.3f : k == "ground" ? 0 : 1f);
                if (k == "table") Rows(m);
                p.View.Renew(MatchNowPlan.Part(m.F, k, p.W / p.K, p.H / p.K).Zoom(p.K));
                break;
            }
        Popped(p, m, now);
    }

    private static void Rows(Match m)
    {
        var l = m.Table.Rows.Where(r => r.Team.Is && r.Place > 0).OrderBy(r => r.Place).ToList();
        if (l.Count < m.Table.Rows.Count || l.Count == 0) return;             // not all of them are in
        m.F.Table.Clear(); m.F.Table.AddRange(l);
    }

    // ---- what is read off FM's own elements ------------------------------------------------------------------------------------------------------------------------

    private static void Momentum(Page p, Match m)
    {
        var list = p.Mom?.m_matchMomentumData; var a = list?._items; int n = list?._size ?? 0;
        if (a == null || n == 0) return;
        var f = m.F; int most = f.Minute < 0 ? n : Math.Min(n, f.Minute / 5 + 1); bool other = f.Momentum.Count != most;
        for (int i = 0; i < most && i < a.Length && !other; i++) other = Math.Abs(a[i].MomentumValue - f.Momentum[i]) > 0.004f;
        if (!other) return;
        f.Momentum.Clear(); for (int i = 0; i < most && i < a.Length; i++) { float v = a[i].MomentumValue; f.Momentum.Add(float.IsNaN(v) ? 0 : v); }
        m.Mark("mom");
    }

    private static uint _player; private static int _said;

    // Where each stood and to whom he passed. FM moves them all the time: drawn anew when something is really another, at most every 20 s, and as play is stopped
    private static void Passing(Page p, Match m, int i, float now)
    {
        var e = p.Net[i]; var pts = e?.m_playerDataPoints; var s = m.S[i]; var d = m.F.Of(i == 0);
        if (pts == null || d.Men.Count == 0 || now - s.NetAt < (d.Net == null ? 1f : m.Playing ? 20f : 2f)) return;
        s.NetAt = now;
        int n = Math.Min(pts.Length, 11); var o = e.m_outline; if (o.width < 10 || o.height < 10 || float.IsNaN(o.width)) return;
        var net = new NowNet(); var at = new int[n]; var from = new List<IReadOnlyList<(int To, float Scale)>>(); ulong sum = 17;
        for (int k = 0; k < n; k++)
        {
            at[k] = -1; var q = pts[k]; if (q?.DataRef == null || q.VisualElement == null) continue;
            var pos = q.VisualElement.GetPosition(); float x = (pos.x - o.x) / o.width, y = (pos.y - o.y) / o.height; if (float.IsNaN(x + y)) continue;
            var man = Whose(q.DataRef, d); if (man == null) continue;
            at[k] = net.Men.Count; net.Men.Add(new NowNode { No = man.No, P = man.P, Name = man.Says, X = Math.Clamp(x, 0, 1), Y = Math.Clamp(y, 0, 1) });
        }
        // attack to the right, whichever way FM drew it: the goalkeeper stands at the left
        NowRule.Lie(net.Men, net.Men.FindIndex(q => d.Men.Find(x => x.No == q.No) is { } g && Spots.Line(g.Pos).Row == 0), e.m_orientation == FM.UI.PitchDrawing.PitchOrientation.Vertical);
        foreach (var q in net.Men) { sum = sum * 31 + (ulong)q.No; sum = sum * 31 + (ulong)(q.X * 60); sum = sum * 31 + (ulong)(q.Y * 60); }
        if (_said++ < 2 && pts.Length > 0 && pts[0]?.VisualElement != null) Note($"passing map: {net.Men.Count} of {n} players known, outline {o.x:0},{o.y:0} {o.width:0}x{o.height:0}, {e.m_orientation}, the first at {pts[0].VisualElement.GetPosition()} (FM: {pts[0].Position})");
        if (net.Men.Count < 5) return;
        for (int k = 0; k < n; k++)
        {
            if (at[k] < 0) continue;
            var to = new List<(int, float)>(); foreach (var (r, scale) in LastMatch.PassesOf(pts[k])) if (r >= 0 && r < n && at[r] >= 0) { to.Add((at[r], scale)); sum = sum * 31 + (ulong)(at[r] * 8 + LastMatchPlan.Level(scale)); }
            from.Add(to);
        }
        if (sum == s.NetSum && d.Net != null) return;
        s.NetSum = sum; net.From = from; net.Links = LastMatchPlan.Merge(from, true); net.Most = NowRule.Most(from);
        double all = d.Men.Max(x => x.V[NowRule.PassOf]); foreach (var q in net.Men) if (all > 0 && d.Men.Find(x => x.No == q.No) is { } man && man.V[NowRule.PassOf] >= 0) q.Big = 0.88f + 0.4f * (float)(man.V[NowRule.PassOf] / all);
        d.Net = net; m.Mark("pass" + i);
    }

    private static NowMan Whose(Record r, NowSide d)
    {
        foreach (var kv in r)
        {
            if (_player == 0 && Fm.PropName(kv.Key) == "Player") _player = kv.Key;
            if (_player == 0 || kv.Key != _player) continue;
            int rec = ClubAsk.Record(kv.Value).No;
            return rec < 0 ? null : d.Men.Find(x => x.Rec == rec) ?? d.Rest.Find(x => x.Rec == rec);
        }
        return null;
    }

    private static void Dugout(Page p, Match m)
    {
        if (p.Dug == null) return;
        var f = m.F; string tip = ""; bool has = On(p.Dug, "RemoveDugoutEvent"), can = has && On(p.Dug, "DoItDugoutEvent"), back = On(p.Dug, "PreviousDugoutEvent"), on = On(p.Dug, "NextDugoutEvent");
        if (has) { var item = First(p.Dug, e => e.TryCast<DynamicItem>() != null); if (item != null) tip = Words(item); }
        if (has && tip == "") return;                                         // FM is changing it
        string at = m.TipMin >= 0 && has ? m.TipMin + "'" : ""; if (has && m.Tips > 1 && m.TipAt >= 0 && m.TipAt < m.Tips) at += $"{(at == "" ? "" : ", ")}{m.TipAt + 1} of {m.Tips}";
        if (tip == f.Tip && at == f.TipAt && has == f.TipHas && can == f.TipCan && back == f.TipBack && on == f.TipOn) return;
        (f.Tip, f.TipAt, f.TipHas, f.TipCan, f.TipBack, f.TipOn) = (tip, at, has, can, back, on); m.Mark("dug");
    }
    private static VisualElement First(VisualElement e, Func<VisualElement, bool> of, int deep = 0)
    {
        if (e == null || deep > 24) return null;
        if (of(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], of, deep + 1) is { } hit) return hit;
        return null;
    }
    private static SIButton Button(VisualElement dug, string name) => First(dug?.Q(name, (string)null), e => e.TryCast<SIButton>() != null)?.TryCast<SIButton>();
    private static bool On(VisualElement dug, string name) => Button(dug, name) is { } b && b.enabledInHierarchy && Displayed(b, dug);
    private static bool Displayed(VisualElement e, VisualElement top) { for (var x = e; x != null && x.Pointer != top.Pointer; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None) return false; return true; }

    // All the words FM shows there, the longest text first: advice may come with a name or a score beside it
    private static string Words(VisualElement item)
    {
        var l = new List<string>();
        void Walk(VisualElement e, int deep)
        {
            if (deep > 24 || e.resolvedStyle.display == DisplayStyle.None) return;
            if (e.TryCast<TextElement>() is { } t) { string s = NowRule.Plain(t.text); if (s.Length > 1 && !l.Contains(s)) l.Add(s); }
            for (int i = 0; i < e.hierarchy.childCount; i++) Walk(e.hierarchy[i], deep + 1);
        }
        Walk(item, 0);
        return NowRule.Advice(l);
    }

    // ---- heat maps -----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Listed(Match m, SideOf s, List<TypedValue> l)
    {
        if (Same(l, s.Heat.Men)) return;                                      // FM says it again as the match goes on
        s.Heat.Men = l; s.Heat.No.Clear(); s.Heat.Who?.End(); var a = s.Heat.Who = new ClubAsk(Part) { Stays = true };
        for (int i = 0; i < l.Count; i++) { int k = i; a.Ask(l[i], "Player", v => s.Heat.No[k] = ClubAsk.Record(Fm.Rewrap(v)).No, false, s.At); }
    }

    private static void Heat(Page p, Match m, float now)
    {
        int minute = m.F.Minute; if (minute < 2 || !p.Shown) return;
        for (int i = 0; i < 2; i++)
        {
            var s = m.S[i]; var h = s.Heat; if (h.Men == null) continue;
            if (h.Next < 0)
            {
                if (h.Way > 2 || minute - h.DoneAt < (m.Playing ? HeatEvery : HeatPaused)) continue;
                h.Plan = new TeamHeatPlan(); h.Next = h.Came = 0; h.Got = true; h.Grids = new();
            }
            if (!h.Got && now - h.SentAt < Slow) return;                      // on its way: one at a time, the other side after this one
            h.One?.End(); h.One = null;
            if (h.Next >= h.Men.Count || h.Came == 0 && h.Next >= 4) { Heated(m, i); continue; }
            Send(m, s, i == 0, h.Next++, now); return;
        }
    }

    private static void Send(Match m, SideOf s, bool home, int k, float now)
    {
        var h = s.Heat; h.Got = false; h.SentAt = now; var a = h.One = new ClubAsk(Part) { Stays = true };
        void Of(TypedValue who)
        {
            var at = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("match", m.V), ("fixture", m.V), ("ishometeam", V(home)), ("person", who), ("possessionmode", V(0)));
            a.Ask(m.V, (home ? "HomeHeatMap" : "AwayHeatMap") + ".SubjectTeamPlayerData", v =>
            {
                if (h.Got) return;
                long from = Stopwatch.GetTimestamp();
                var grid = TeamHeat.Read(v, out int across, out int along); if (grid == null) return;
                h.Got = true; h.Came++; h.Plan.Add(grid, across, along); if (h.No.TryGetValue(k, out int rec) && rec >= 0) h.Grids[rec] = grid;
                h.Most = Math.Max(h.Most, (Stopwatch.GetTimestamp() - from) * 1000.0 / Stopwatch.Frequency);
            }, false, at);
        }
        // as FM's own list of players for its heat map gives them; should nothing come of that, the player himself
        if (h.Way == 0) Of(h.Men[k]); else a.Ask(h.Men[k], h.Way == 1 ? "Player" : "Player.Person", v => Of(Fm.Rewrap(v)), false, s.At);
        a.Pump(Stopwatch.GetTimestamp()); a.Pump(Stopwatch.GetTimestamp());
    }

    private static void Heated(Match m, int i)
    {
        var h = m.S[i].Heat; var d = m.F.Of(i == 0); h.Next = -1; h.Rounds++;
        if (h.Came == 0)
        {
            h.Way++; h.DoneAt = m.F.Minute - (int)HeatEvery;
            if (h.Way <= 2) return;
            Note($"heat maps: FM has none for the {(i == 0 ? "home" : "away")} side in the {m.F.Minute}th minute"); if (d.Heat.Pic == null) { d.Heat.None = true; m.Mark("heat" + i); }
            return;
        }
        h.DoneAt = m.F.Minute; if (h.Rounds <= 2) Note($"heat maps: {h.Came} of {h.Men.Count} of the {(i == 0 ? "home" : "away")} side's ({h.Plan.Across}x{h.Plan.Along}{(h.Plan.Turned ? ", turned round" : "")}, asked by {(h.Way == 0 ? "the list" : h.Way == 1 ? "player" : "person")}, at most {h.Most:0.0} ms for one)");
        Coloured(m, i == 0);
    }

    // The maps in the club's colour; also when that has come later
    private static void Coloured(Match m, bool home)
    {
        var h = m.Of(home).Heat; var d = m.F.Of(home); if (h.Plan == null || h.Next >= 0 || h.Came == 0 || h.Plan.Strength() is not { } all) return;
        uint c = MatchNowPlan.Mark(m.F, home); d.Heat.None = false; d.Heat.Thirds = NowRule.Thirds(h.Plan); d.Heat.Pic = MatchNowPlan.Picture(all, h.Plan.Across, h.Plan.Along, c, home, $"heat{(home ? 0 : 1)}-{h.Rounds}-{c:X6}");
        d.Heat.Grids.Clear(); d.Heat.Across = h.Plan.Across; d.Heat.Along = h.Plan.Along; d.Heat.Turned = h.Plan.Turned; d.Heat.Round = h.Rounds;
        foreach (var (rec, g) in h.Grids) if ((d.Men.Find(x => x.Rec == rec) ?? d.Rest.Find(x => x.Rec == rec)) is { } man) d.Heat.Grids[man.No] = g;
        m.Mark("heat" + (home ? 0 : 1));
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        if (_m == null || _p != p) return;
        switch (what)
        {
            case "tip:do": Press(p, "DoItDugoutEvent"); break; case "tip:off": Press(p, "RemoveDugoutEvent"); break;
            case "tip:back": Press(p, "PreviousDugoutEvent"); break; case "tip:next": Press(p, "NextDugoutEvent"); break;
            case "close": Close(p); break; case "card": break;
            default: if (what.StartsWith("say:", StringComparison.Ordinal)) Say(p, what); else { p.Open = what; p.PopSeen = -1; } break;
        }
    }

    // FM's own button of the dugout, out of sight under ours
    private static void Press(Page p, string name)
    {
        if (p.Dug == null || !On(p.Dug, name) || Button(p.Dug, name) is not { } b) { Note($"{name} can't be pressed now"); return; }
        b.SimulateButtonClick(false); p.NextRead = Time.realtimeSinceStartup + 0.1f; _m.Due.Remove("dug");
    }

    private static void Close(Page p) { if (p.Open == "") return; p.Open = ""; p.PopHost.style.display = DisplayStyle.None; p.Pop.Show(new Bx { Kids = new() }); p.Pop.Pump(5); }

    // What lies over the page: the whole table; a player's own match. It is lived on like the page: once a second where something is another
    private static void Popped(Page p, Match m, float now)
    {
        if (p.Open == "") return;
        if (p.PopSeen >= 0 && m.New.Contains("pop") && now > p.PopAt + 1) p.PopSeen = -1;
        if (p.PopSeen < 0)
        {
            m.New.Remove("pop"); p.PopAt = now;
            if (MatchNowCard.Build(m.F, p.Open, p.W / p.K, p.H / p.K) is not { } page) { Close(p); return; }
            p.PopSeen = 0; p.Pop.Show(page.Zoom(p.K));
        }
        if (p.Pop.Pump(6) && p.PopHost.style.display != DisplayStyle.Flex) p.PopHost.style.display = DisplayStyle.Flex;
    }

    // What only a player's page shows: the rest of everybody's figures, to set his against, and how he is. Asked for while it is open; all: whoever's
    // page is open, or none (Tactics). True: something new has come
    internal static bool More(Match m, string open, bool all, float now)
    {
        var man = open.StartsWith("man:", StringComparison.Ordinal) ? m.F.Man(open[4..]) : null;
        if (all) _others = Time.frameCount;
        if (man == null && !all) { m.More?.End(); m.More = null; return false; }
        var of = (man?.Id ?? "", (object)m.S[0].Pitch?.Rows, (object)m.S[1].Pitch?.Rows, (object)m.S[0].Squad?.Rows, (object)m.S[1].Squad?.Rows, m.F.Minute / 2);
        if (m.More == null || of != m.MoreOf && now > m.MoreAt + 2)
        {
            m.More?.End(); m.MoreOf = of; m.MoreAt = now; m.MoreHeard = 0; var a = m.More = new ClubAsk(Part) { At = m.At, Stays = true };
            if (man != null && m.Of(man.Home).Squad?.Rows.Find(q => q.No == man.No)?.Row is TypedValue his)
            {
                a.Num(his, "Condition", n => man.Fit = n, false); a.Text(his, "Performance", x => { if (x.Length is > 1 and < 40) man.Doing = NowRule.Plain(x); }, false);
                a.Text(his, "BodyLanguage.InteractionBodyLanguageString", x => man.Mood = NowRule.Plain(x), false); a.Num(his, "BodyLanguage.InteractionBodyLanguageLevel", n => man.MoodLevel = (int)n, false);
            }
            foreach (bool home in man == null || man.Home ? new[] { true, false } : new[] { false, true })
                foreach (var q in m.Of(home).Pitch?.Rows ?? new())
                    if (q.No > 0 && q.Row is TypedValue row && m.F.Of(home).Men.Find(x => x.No == q.No) is { } one)
                        for (int i = NowRule.Row; i < NowRule.Count; i++) { int k = i; a.Num(row, NowRule.Paths[k], n => one.V[k] = n, false, m.Of(home).At); }
        }
        m.More.Pump(Idle.ForPage(3));
        if (m.More.Version == m.MoreHeard) return false;
        m.MoreHeard = m.More.Version; return true;
    }

    // ---- what one of yours can be told: FM's own menu of him, in the squad bar -------------------------------------------------------------------------------------

    private sealed class Telling { public SIDropdown Menu; public string Word = ""; public float From; public ClubAsk A = new(Part); public string[] Names; public bool Opens, Asked; }
    private static Telling _tell;

    // "say:shout:12": the menu of number 12 opens at its Touchline Shouts
    private static void Say(Page p, string what)
    {
        var q = what.Split(':'); if (q.Length < 3 || !int.TryParse(q[2], out int no)) return;
        var foot = p.Root.Q("FooterContainer", (string)null); if (foot == null) { Note("no squad bar"); return; }
        _tell?.A.End(); var t = _tell = new Telling { From = Time.realtimeSinceStartup, Word = q[1] switch { "inst" => "Instruction", "shout" => "Shout", "tweak" => "Tweak", _ => "Substitut" }, Opens = q[1] != "inst" };
        int seen = 0;
        void Look(VisualElement e, int depth)
        {
            if (depth > 60 || seen > 60) return;
            if (e.TryCast<SIDropdown>() is { } menu)
            {
                seen++; TypedValue who = null; try { who = Fm.Context(menu, "playerinfo", out _, true); } catch { }
                if (who?.Get() != null && menu.areAncestorsAndSelfDisplayed) t.A.Num(Fm.Rewrap(who), "SquadNumber", n => { if ((int)n == no) t.Menu ??= menu; });
                return;
            }
            for (int i = 0; i < e.hierarchy.childCount; i++) Look(e.hierarchy[i], depth + 1);
        }
        Look(foot, 0); if (seen == 0) Note("no menus in the squad bar");
        Close(p);
    }

    private static void Saying(float now)
    {
        if (_tell is not { } t) return;
        void Done(string s) { if (s != "") Note($"\"{t.Word}\": {s}"); t.A.End(); _tell = null; }
        t.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 500);
        if (now - t.From > 1.5f) { Done(t.Menu == null ? "no menu of that player" : t.Names == null ? "FM's menu came without choices" : $"no such line in {string.Join(" | ", t.Names)}"); return; }
        if (t.Menu == null) return;
        if (t.Menu.panel == null) { Done("the menu is gone"); return; }
        if (t.Names == null)
        {
            if (!t.Asked) { t.Asked = true; if (t.Menu.ChoicesCount == 0) t.Menu.LazyBindChoices(); if (t.Opens) t.Menu.ShowDropdown(); }
            if (t.Menu.ChoicesPending || t.Menu.ChoicesCount == 0) return;
            int n = t.Menu.ChoicesCount; t.Names = Enumerable.Repeat("", n).ToArray();
            for (int i = 0; i < n; i++) { int k = i; t.A.Text(t.Menu.m_choices[i], "DisplayValue", x => t.Names[k] = NowRule.Plain(x)); }
            return;
        }
        int at = Array.FindLastIndex(t.Names, x => x.Contains(t.Word, StringComparison.OrdinalIgnoreCase)); if (at < 0) return;
        if (!t.Opens) { t.Menu.TriggerSelectionEvent(at); Done("pressed in FM's menu"); return; }
        var kids = t.Menu.m_childrenDropdowns; if (kids == null) return;
        for (int i = 0; i < kids.Count; i++) if (kids[i] is { } kid && kid.m_childIndex == at) { kid.ShowDropdown(); Done("FM's menu opened there"); return; }
    }
}
