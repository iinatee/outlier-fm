using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.49: Training's pages (owner 28 Dec 2026 15:02: "Build all as redrawn"): Overview, Individual Training, Development, Mentoring, Intensity and Coach Assignments, each in the place
// of one of FM's. TrainingRead reads what they say, the plan files say what goes where, ClubView draws it, ClubStage puts it in FM's page's place, TrainingWrite passes on what is
// pressed. Here: when, and the mouse. Overview is one of FM's standing screens and isn't announced: it is known by the switch in it that FM turns (Turned), or seen (Poll). The other
// five are announced. Development is FM's TrainingDevelopmentReport, which FM's own list has no tab for (builder/navigation.py adds it).
//
//  * A page opened for the first time fills as FM answers, the calendar first; what was read stays, and is read anew after a Continue and after a press.
//  * A session is chosen when the mouse is let go on its slot, so that the same press can carry it to another day.
//  * Where a page doesn't fit, for another team, during a match, or on a fault, FM's own is shown.
//
// [Views] Training.
internal static class TrainingPages
{
    private const float Enough = 1.1f, HoldCap = 1.6f, FindCard = 1.5f, Far = 8f;

    private sealed class Slot
    {
        public string Key = "", Panel = "", Back = "", Card = "Card-frame"; public Func<TrainFacts, TrainLook, float, float, Bx> Build; public bool Keep;
        public ClubStage Stage; public VisualElement Page, On, Left; public float At, GoneAt = -1f, Look, DrawnAt; public bool Seen, Shown, Held, Player;      // Player: opened for a player, from their own page
        public int Built = -1, Spent; public readonly List<object> Kept = new();
    }

    internal static readonly TrainLook L = new() { Cols = ColumnStore.Book };
    private static readonly Slot Overview = New("overview", "TrainingScreen", "Back to Training", TrainingPlan.Build, true, "Overview"), Individual = New("individual", "TeamIndividualTrainingTool", "Back to Individual Training", TrainingPeople.Individual),
        Development = New("development", "TrainingDevelopmentReport", "Back to Development", TrainingPeople.Development), Mentoring = New("mentoring", "MentoringCard", "Back to Mentoring", TrainingGroups.Mentoring),
        Intensity = New("intensity", "TrainingIntensityCard", "Back to Intensity", TrainingGroups.Intensity), Coaches = New("coaches", "TrainingCoachAssignmentsTool", "Back to Coach Assignments", TrainingGroups.Coaches);
    private static readonly Slot[] All = { Overview, Individual, Development, Mentoring, Intensity, Coaches };
    private static Slot New(string key, string panel, string back, Func<TrainFacts, TrainLook, float, float, Bx> build, bool keep = false, string card = "Card-frame")
    { var s = new Slot { Key = key, Panel = panel, Back = back, Build = build, Keep = keep, Card = card }; s.Stage = new ClubStage("olr-training-" + key, "training", w => Clicked(s, w)) { Home = true }; return s; }

    private static bool _broken; private static int _notes, _pages, _faults, _change;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("training: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("Training");

    // ---- FM opens a page ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement _root, _menu, _report;
    internal static bool Opened(VisualElement e) { if (!Wanted || e == null) return false; Root(e); return Named(e) is { } s && Notice(s, e, "announced"); }

    internal static void Turned(VisualElement sw, int index)
    {
        if (!Wanted || Overview.Page != null || Overview.Seen || index < 0 || index >= sw.hierarchy.childCount || sw.name != "ShowSimplifiedTrainingScheduleSwitch") return; int up = 0;
        for (var e = sw.hierarchy.parent; e != null && up < 14; e = e.hierarchy.parent, up++) if (e.name == Overview.Panel) { Root(e); Notice(Overview, e, "filled"); return; }
    }
    private static void Root(VisualElement e) { if (_root?.panel != null) return; for (; e != null; e = e.hierarchy.parent) if (e.name == "MainUIDocument-container") { _root = e; _menu = _report = null; return; } }
    private static Slot Named(VisualElement e) { string n = e.name; if (string.IsNullOrEmpty(n)) return null; foreach (var s in All) if (s.Panel == n) return s; return null; }

    private static bool Notice(Slot s, VisualElement panel, string how)
    {
        if (s.Left != null && s.Left.Pointer == panel.Pointer || s.On != null && s.On.Pointer == panel.Pointer) return false; if (s.Page != null && s.Page.Pointer == panel.Pointer) return s.Held;
        if (s.On != null) Drop(s); s.Page = panel; s.At = Time.realtimeSinceStartup; s.Shown = false; s.Left = null; s.Held = Fade.Hold(panel, () => _broken || s.Shown || s.Page == null && !s.Stage.On, HoldCap, 0.14f);
        if (_pages < 12) Note($"{s.Key}: FM's page {how}{(s.Held ? "" : ", in view")}"); return s.Held;
    }

    private static float _pollAt, _movedUntil = -1f, _litAt = -1f;
    internal static void Moved() => _movedUntil = Time.realtimeSinceStartup + 0.6f;
    private static void Poll(float now)
    {
        if (now < _pollAt && now >= _movedUntil) return; _pollAt = now + 0.1f; if (_tab != "" && (now > _tabUntil || Rail.PressTab(_tab, -1))) _tab = "";
        if (_litAt > 0 && now > _litAt) { _litAt = -1f; Note($"1 s after our press for Individual the bar has \"{Rail.LitTab()}\" lit"); }
        if (_root?.panel == null) return; _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _menu, _report }) for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) { var e = body.hierarchy[i]; if (Named(e) is { } s && s.Page == null && (s.On == null || s.On.Pointer != e.Pointer) && ClubStage.Showing(e)) Notice(s, e, "seen"); }
    }
    private static string _tab = ""; private static float _tabUntil;

    // Fade: this page of FM's lies under one of ours, all of it, and ours is drawn
    internal static bool Fills(VisualElement page) { foreach (var s in All) if (s.Shown && s.On != null && s.On.Pointer == page.Pointer && s.Stage.On && !s.Stage.Away) return true; return false; }

    private static void Drop(Slot s) { if (s == Overview) Lifted(); s.Stage.Leave(); s.Stage.Home = true; s.On = s.Page = null; s.GoneAt = -1f; s.Seen = s.Shown = false; s.Built = -1; s.Spent = 0; s.Kept.Clear(); }
    private static void ToFm(Slot s, string why) { var p = s.Page ?? s.On; Drop(s); s.Left = p; L.Pick.Open = false; L.Menu = ""; Note($"{s.Key}: {why}"); }
    private static void Fail(Slot s, Exception e)
    {
        _broken = ++_faults > ClubStage.MaxFaults; try { if (s != null) ToFm(s, "left to FM"); if (_broken) Off(); else if (s == null) TrainingRead.End(); } catch { }
        Out.Line($"training: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
    }
    private static void Off() { Cols.End(); foreach (var s in All) Drop(s); TrainingRead.End(); }

    internal static void NewSave()
    {
        try { Off(); } catch { } foreach (var s in All) s.Left = null; _root = _menu = _report = null; _wait = null; TrainingRead.NewSave(); TrainingWrite.NewSave(); MentorWrite.NewSave(); TrainingRead.Sel = -1;
        Cols.NewSave(); _rowsOf = null; _rows = new(); _from = null; L.Pick.Open = false; L.Menu = L.Week = L.Copied = L.Man = L.Said = L.Kinds = L.Place = L.Only = ""; L.Month = -1; L.AllAdvice = false; _for = null; _change++;
    }
    internal static void Stale() { TrainingRead.Stale(); TrainingWrite.DayWent(); MentorWrite.DayWent(); L.Place = ""; if (L.Month >= 0) { L.Month = -1; TrainingRead.Sel = -1; } L.Menu = ""; L.Pick.Open = false; _change++; }

    // ---- each frame --------------------------------------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return; Slot at = null;
        try
        {
            if (!Settings.On("Training")) { if (TrainingRead.Busy || All.Any(s => s.On != null)) Off(); return; }
            if (MatchMode.Live) return; Poll(now); bool open = false; foreach (var s in All) open |= Up(s);
            if (open) { Wants(now); TrainingRead.Step(now, Idle.ForPage(All.Any(s => Up(s) && !s.Shown) ? 8 : 4)); TrainingWrite.Ready(now); } else { if (Cols.Busy) Cols.End(); Ahead(now); }
            FmButton.Choosing(now); if (FmButton.Choices != _choices) { _choices = FmButton.Choices; var c = FmButton.Chosen; TrainingRead.Picked(c.Own, c.Key ?? "", c.Words, now); }
            if (open) { VisualElement page = null; foreach (var s in All) if (Up(s)) page = s.Page ?? s.On; if (page != null && page.Pointer != _litPage) { _litPage = page.Pointer; _lit = page.TryCast<SI.Bindable.Panel>(); } if (Up(Individual) && Individual.On != null) TabLists.Back(_lit, _menu, Individual.Player, now); TabLists.Lit(_lit, now); } else if (_lit != null) { _lit = null; _litPage = IntPtr.Zero; TabLists.Lit(null, now); }
            TrainingRead.Later(now); TrainingRead.Watch((Up(Individual) || Up(Development)) && TrainingRead.In("men")); TrainingWrite.Step(now); MentorWrite.Step(now); Import(now);
            foreach (var s in All) { at = s; if (s.Page != null) Place(s, now); if (s.Stage.On) Live(s, now); } at = null;
        }
        catch (Exception e) { Fail(at, e); }
    }
    private static int _choices; private static SI.Bindable.Panel _lit; private static IntPtr _litPage;
    private static bool Up(Slot s) => s.Page != null || s.Seen && !s.Stage.Away;

    // Before any of them is opened: the calendar and the players, a part at a time in quiet frames
    private static void Ahead(float now)
    {
        if (!TrainingRead.Busy)
        {
            if (!ClubOurs.Ready(now, "training") || !League.Ready || Squad.Players.Count == 0) return; var f = TrainingRead.F; TrainingWrite.Ready(now);
            string next = Wanting("months") ? "months" : f.ThisMonth >= 0 && Wanting("month:" + f.ThisMonth) ? "month:" + f.ThisMonth : Wanting("tactic") ? "tactic" : Wanting("kinds") ? "kinds" : Wanting("men") ? "men" : ""; if (next != "") TrainingRead.Want(next, now);
        }
        if ((TrainingRead.Busy || TrainingRead.Hears) && Idle.Take(now, out long until)) TrainingRead.Step(now, until);
    }
    private static bool Wanting(string key) => !TrainingRead.In(key) || TrainingRead.IsOld(key);

    // What the open pages need
    private static void Wants(float now)
    {
        if (!ClubOurs.Now(now) && ClubOurs.Team == null) return; var f = TrainingRead.F; void Want(string k) => TrainingRead.Want(k, now);
        if (Up(Overview) || Up(Intensity))
        {
            Want("months"); int m = Up(Overview) && L.Month >= 0 ? L.Month : f.ThisMonth; TrainingRead.Sel = m;
            if (m >= 0 && TrainingRead.In("months")) { string k = "month:" + m; if (TrainingRead.ShownMonth != m && TrainingRead.In(k) && !TrainingRead.Reading(k)) TrainingRead.Again(k); Want(k); }
        }
        if (Up(Overview))
        {
            Want("tactic"); Want("kinds"); Want("best");
            if (TrainingPlan.Week(f, L) is { When: not null } w) { string k = "advice:" + w.Key; if (TrainingRead.AdviceOf != w.Key && TrainingRead.In(k) && !TrainingRead.Reading(k)) TrainingRead.Again(k); Want(k); }
            if (L.Menu.StartsWith("plan:")) { string of = L.Menu.Substring(5), k = "plans:" + of; if (TrainingRead.PlansOf != of) { if (TrainingRead.In(k) && !TrainingRead.Reading(k)) TrainingRead.Again(k); f.Plans = new(); } Want(k); }
        }
        if (Up(Individual) || Up(Development) || Up(Intensity)) Want("men");
        if (Up(Individual) && !L.Cols.Alone(TrainingPeople.OfIndividual) && TrainingPeople.Chosen(TrainingPeople.Men(f, L, TrainingPeople.OfIndividual), L.Man) is { } one) { Want("detail:" + one.Id); if (L.Tab == "traits" && one.DetailIn) Want("traits:" + one.Id); }
        var shown = Up(Development) ? TrainingPeople.OfDevelopment : Up(Individual) ? TrainingPeople.OfIndividual : Up(Intensity) ? TrainingPeople.OfIntensity : null; Columns(shown, f, now); if (shown != null && L.Cols.Has(shown, "mentor")) Want("groups");
        if (Up(Development) || shown != null && TrainingPeople.Reports(L, shown)) { if (Up(Development)) Want("groups"); int busy = 0; foreach (var m in Front()) { string k = "report:" + m.Id; if (TrainingRead.Reading(k)) busy++; else if (busy < 5 && Wanting(k)) { busy++; Want(k); } } }
        if (Up(Mentoring))
        {
            if (MentorRule.Order(f)) TrainingRead.Version++; L.Place = MentorRule.Follow(f, L.Place, L.Held); L.Open = MentorWrite.Known(L.Open); Want("groups"); Want("men"); if (f.Men.Count > 0 && TrainingRead.In("men")) Want("kin"); var pairs = f.Groups.Where(g => g.Ids.Count(x => x != "") > 1).Select(g => string.Join("\t", g.Ids.OrderBy(x => x, StringComparer.Ordinal))).ToList(); if (pairs.Count > 0 && TrainingRead.In("groups")) Want("pull:" + string.Join("\n", pairs)); var others = MentorRule.Others(f, L.Place); L.Swayed = others.Count == 0;
            if (others.Count > 0 && TrainingRead.In("kin")) { string k = "sway:" + MentorRule.Key(others); Want(k); L.Swayed = TrainingRead.In(k) || !TrainingRead.Reading(k); } else if (others.Count > 0) L.Swayed = TrainingRead.In("sway:" + MentorRule.Key(others));
        } if (Up(Intensity) && f.Men.Count > 0) Want("levels"); if (Up(Coaches)) Want("coaches");
        // the one who is looked at first
        IEnumerable<TrainMan> Front() { var men = shown == TrainingPeople.OfIntensity ? TrainingPeople.InOrder(f, L, shown) : TrainingPeople.Men(f, L, shown); var on = TrainingPeople.Chosen(men, L.Man); return on == null ? men : men.Prepend(on).Concat(f.Men).Distinct(); }
    }

    // What the lists' further columns say (after 0.53: any column there is, by a right click): asked for the list that is open
    private static readonly ColumnRead Cols = new(); private static object _rowsOf; private static List<(string, string, TypedValue)> _rows = new(); private static ClubAsk.Place _from;
    private static void Columns(ColList list, TrainFacts f, float now)
    {
        if (list == null || f.Men.Count == 0) { if (Cols.Busy) Cols.End(); return; } f.Of = Cols.Of; f.Known = Cols.Known; if (!TrainingRead.In("men")) return;      // (as they come in for the first time the players are listed anew with every answer)
        if (!ReferenceEquals(_rowsOf, f.Men)) { _rowsOf = f.Men; _rows = f.Men.Select(m => (m.Id, m.P.Name, m.Src as TypedValue)).ToList(); _from = null; }
        var cols = L.Cols.Shown(list); if (!cols.Exists(c => c.As != ColAs.Page)) { if (Cols.Busy) Cols.End(); return; } Cols.Want(_rows, f.Men, cols, _from ??= TrainingRead.Place(), now, Idle.ForPage(3));
    }

    private static void Place(Slot s, float now)
    {
        float since = now - s.At; if (s.Page.panel == null) { if (since > 2f) Drop(s); return; } var card = s.Page.Q(s.Card, (string)null); if (card == null) { if (since > FindCard) ToFm(s, "FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(card, TrainingPlan.MinW, TrainingPlan.MinH, out float w, out float h, out float k)) { if (since > 3f) Drop(s); return; }
        if (w < TrainingPlan.MinW - 1 || h < TrainingPlan.MinH - 1) { ToFm(s, $"the page is {w:0} x {h:0}, Outlier's needs {TrainingPlan.MinW:0} x {TrainingPlan.MinH:0}: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null) { if (since > Enough) ToFm(s, "you manage no club: FM's shown"); return; }
        var team = Fm.Rewrap(Fm.Context(card, "team", out _)); if (team?.Get() != null && ClubOurs.Team != null && !ClubOurs.IsTeam(team)) { ToFm(s, "another team's: FM's shown"); return; }
        if (s == Individual) { _for = Fm.Rewrap(Fm.Context(card, "selectedplayer", out _)); if (_for?.Get() == null || ClubAsk.Record(_for).Kind < 0) _for = null; s.Player = _for != null; Stands(s.Page, now); }
        var page = s.Page; if (!s.Stage.Mount(page, card, w, h, k)) { ToFm(s, "FM's page is empty: left as it is"); return; }
        s.On = page; s.Page = null; s.Built = -1; s.Seen = false; s.GoneAt = -1f; s.Look = 0f; s.Spent = 0; if (s == Overview) Drags(s);
    }

    // Development > Training on a player's own page opens Individual Training for them (owner 28 Dec 2026 22:02: "needs to take you to that player's individual training row, smoothly"):
    // FM names the player to the page, and the row is chosen and in view before any of it is seen
    private static TypedValue _for; private static int _fors;
    // After 0.55.0 (owner 1 Jan 2027: "it should bring you back to the same place in the list"): up to then the list went to the one who is chosen at every visit. Now it does for a player the page is
    // opened for, and where it isn't known how it was left. Back is to this very visit, whoever it was opened for
    private static float _goes = -100f;                                     // a player on another of these pages was pressed then
    private static void Stands(VisualElement page, float now)
    {
        bool knows = PagePlaces.Knows(page, out bool back); if (back) _for = null; bool goes = _for != null || now - _goes < 3f && !back; _goes = -100f;
        if (goes) PagePlaces.Elsewhere(page);
        L.Turn++; L.Still = knows && !goes ? L.Turn : -1;
    }
    private static void For()
    {
        var f = TrainingRead.F; if (_for == null || !f.MenIn) return; var no = ClubAsk.Record(_for); var man = f.Men.Find(m => m.Src is TypedValue v && ClubAsk.Record(v) == no); if (man == null && TrainingRead.Reading("men")) return;
        _for = null; if (_fors++ < 8) Note(man == null ? "opened for a player who isn't among those in training" : $"opened for a player: row {TrainingPeople.Men(f, L, TrainingPeople.OfIndividual).IndexOf(man) + 1} of {f.Men.Count}"); if (man == null) return;
        L.Man = man.Id; if (!TrainingRule.In(man, L.Filter)) L.Filter = ""; L.Turn++; _change++;
    }

    private static void Live(Slot s, float now)
    {
        if (now >= s.Look || now < _movedUntil)
        {
            s.Look = now + 0.1f; bool seen = ClubStage.Showing(s.Stage.Card);
            if (seen && !s.Seen) { if (s.GoneAt >= 0) { s.At = now; s.GoneAt = -1f; Returned(s, now); } } else if (!seen && s.Seen) { s.GoneAt = now; if (s.Stage.Away) { s.Stage.Return(); if (s == Mentoring) TrainingWrite.Reread("groups", 0f); } if (L.Menu != "" || L.Pick.Open || L.Place != "") { L.Menu = L.Place = ""; L.Pick.Open = false; _change++; } Lifted(); }
            s.Seen = seen; if (!seen && !s.Keep && s.GoneAt >= 0 && now - s.GoneAt > 20f) { Drop(s); return; }
            if (seen && !s.Stage.Away && ClubStage.Room(s.Stage.Card, TrainingPlan.MinW, TrainingPlan.MinH, out float w, out float h, out float k) && s.Stage.Other(w, h, k, 2))
            {
                if (w < TrainingPlan.MinW - 1 || h < TrainingPlan.MinH - 1) { ToFm(s, $"the page became {w:0} x {h:0}: FM's shown"); return; }
                s.Stage.W = w; s.Stage.H = h; s.Stage.K = k; s.Built = -1;
            }
            if (_away == s && !s.Stage.Away && seen) { _away = null; TrainingWrite.Reread(s == Mentoring ? "groups" : "month:" + TrainingRead.ShownMonth, 0f); }      // back from FM's own page
        }
        if (s.Stage.Away || FmButton.Going(now) || !s.Seen) return; if (s == Individual) For();
        int stamp = HashCode.Combine(TrainingRead.Version, Cols.Version, _change, HashCode.Combine(TrainingWrite.Undos, MentorWrite.Undos, L.Swayed), TrainingWrite.Sending, TrainingWrite.Said, Scale.Version, Display.Version); if (!s.Shown && Awaits(s, now - s.At)) return;
        bool pressed = s.Built != -1 && _pressed > s.DrawnAt;
        if (s.Built != stamp && _drag?.Tag == null && (!s.Shown || !s.Stage.View.Busy) && (s.Built == -1 || pressed || !TrainingRead.Busy && !Cols.Busy || now - s.DrawnAt > 0.25f))
        {
            long t0 = Stopwatch.GetTimestamp(); L.Undo = s == Mentoring ? MentorWrite.Undos : TrainingWrite.Undos; L.Sending = TrainingWrite.Sending; L.Said = s == Mentoring && MentorWrite.Said != "" ? MentorWrite.Said : TrainingWrite.Said; L.Refused = MentorWrite.Refused; var f = TrainingRead.F; if (s == Intensity) f.Fixtures = Fixtures(f);
            s.Stage.View.Show(s.Build(f, L, s.Stage.W, s.Stage.H)); s.Built = stamp == -1 ? 0 : stamp; s.DrawnAt = now; s.Spent += Us(t0);
        }
        long t1 = Stopwatch.GetTimestamp(); bool done = s.Stage.View.Pump(!s.Shown || pressed ? 12 : s == Mentoring && now - _pressed < 0.4f ? 8 : 2.5); if (!s.Shown) s.Spent += Us(t1); if (!done || s.Shown) return; s.Shown = true; _faults = 0;
        if (_pages++ < 14) Note($"{s.Key} shown {(now - s.At) * 1000:0} ms after FM's page ({s.Stage.View.Made} elements in {s.Spent / 1000f:0.0} ms, {s.Stage.W:0} x {s.Stage.H:0} at {s.Stage.K:0.00}{(s.Held ? "" : ", in view")})");
        static int Us(long from) => (int)((Stopwatch.GetTimestamp() - from) * 1_000_000 / Stopwatch.Frequency);
    }
    private static float _pressed = -1f; private static Slot _away;

    // Something may have been changed on another page meanwhile (a tactic, a player's focus on his own page)
    private static void Returned(Slot s, float now)
    {
        void Old(string k, float by) { if (TrainingRead.In(k) && !TrainingRead.Reading(k) && now - TrainingRead.When(k) > by) TrainingRead.Again(k); }
        if (s == Overview) { Old("tactic", 5); Old("month:" + TrainingRead.ShownMonth, 20); } else if (s == Mentoring) Old("groups", 10); else if (s == Coaches) Old("coaches", 10); else Old("men", 15);
    }

    private static bool Awaits(Slot s, float since)
    {
        var f = TrainingRead.F; if (since > Enough) return false;
        return s.Key switch { "overview" => !f.WeeksIn || !f.Tactic.In || TrainingPlan.Week(f, L) is not { } w || w.Days.Any(d => !d.In), "mentoring" => !f.GroupsIn || !f.MenIn || TrainingRead.Reading("groups") || since < 0.7f && !TrainingRead.In("kin"), "coaches" => !f.CoachesIn || TrainingRead.Reading("coaches"), "intensity" => !f.MenIn || f.Conditions.Count == 0, "individual" when s.Player && since < 0.8f && f.MenIn && (_for != null || !L.Cols.Alone(TrainingPeople.OfIndividual) && TrainingPeople.Chosen(TrainingPeople.Men(f, L, TrainingPeople.OfIndividual), L.Man) is { DetailIn: false }) => true, _ => !f.MenIn || TrainingRead.Reading("men") && since < 0.7f };
    }

    private static List<(TrainSlot, string)> Fixtures(TrainFacts f) => f.Weeks.SelectMany(w => w.Days).Where(d => !d.Past).SelectMany(d => d.Slots.Where(x => x.Match).Select(x => (x, TrainingRule.When(d)))).Take(10).ToList();

    // ---- presses ------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static string _slot = "";       // the slot the mouse is down on: its list opens as the mouse is let go
    private static void Clicked(Slot s, string what)
    {
        try
        {
            int c = what.IndexOf(':'); string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1); var f = TrainingRead.F; string menu = L.Menu; _pressed = Time.realtimeSinceStartup;
            switch (verb)
            {
                case "slot": _slot = what; return;
                case "menu": if (of == "stay") return; L.Menu = ""; break;
                case "filter": if (c < 0) L.Menu = menu == "filter" ? "" : "filter"; else { L.Menu = ""; if (int.TryParse(of, out int fi) && fi >= 0 && fi < TrainingRule.Lines.Length) L.Filter = TrainingRule.Lines[fi].Key; } break;
                case "month": if (c < 0) L.Menu = menu == "month" ? "" : "month"; else Month(of); break;
                case "week": L.Week = of; L.Menu = ""; break;
                case "plan":
                    L.Menu = menu == what ? "" : what; L.Week = of; L.Kinds = ""; if (L.Menu == "") break; L.Files = TrainingFiles.Count(); L.Came = new(); L.Word = ""; _wait = null;
                    // FM is asked anew each time: a schedule may have been imported or made since. What was there stays until the answer is in
                    { string k0 = "plans:" + of; if (TrainingRead.PlansOf == of && TrainingRead.In(k0) && !TrainingRead.Reading(k0) && _pressed - TrainingRead.When(k0) > 3) TrainingRead.Again(k0); }
                    break;
                case "kinds": L.Kinds = of; break;
                case "use": L.Menu = ""; int p = of.IndexOf(':'); if (Own(s)) break; if (p > 0 && int.TryParse(of.Substring(p + 1), out int k) && TrainingWrite.Use(of.Substring(0, p), Index(f, of.Substring(0, p), k))) { } break;
                case "import":
                {
                    string of0 = menu.StartsWith("plan:") ? menu.Substring(5) : L.Week; bool read = TrainingRead.PlansOf == of0 && f.Plans.Count > 0 && f.Plans.All(g => g.In); L.Menu = ""; Files(of0, read ? f.Plans : null); break;
                }
                case "own":
                    L.Menu = ""; _away = s; if (!TrainingWrite.Own()) { Note("FM gave no schedule of one's own to work on: its page instead"); s.Stage.ToFm(s.Back); break; }
                    MarkPages.Show(CustomUid, "01b00aefea438a944a31b5fb69bbc94c", ("team", ClubOurs.Team)); break;
                case "folder": Note(TrainingFiles.Open()); return;
                case "copy": L.Copied = of; TrainingWrite.Copy(of); break;
                case "paste": if (L.Copied != "" && !Own(s)) TrainingWrite.Paste(L.Copied, of); break;
                case "undo": if (s != Mentoring) TrainingWrite.Undo(); else { L.Place = ""; if (!Own(s)) MentorWrite.Undo(); } break;
                case "set": string slot = menu.StartsWith("slot:") ? menu.Substring(5) : ""; L.Menu = ""; if (slot != "" && int.TryParse(of, out int type)) TrainingWrite.Put(TrainingRule.Put(f.Weeks, slot, type, f.Kinds.SelectMany(q => q.All).FirstOrDefault(q => q.Type == type)?.Name ?? "")); break;
                case "take":
                {
                    int cut = of.LastIndexOf(':'); L.Menu = ""; if (cut > 0 && int.TryParse(of.Substring(cut + 1), out int kind)) TrainingWrite.Put(TrainingRule.Put(f.Weeks, of.Substring(0, cut), kind, f.Kinds.SelectMany(q => q.All).FirstOrDefault(q => q.Type == kind)?.Name ?? "")); break;
                }
                case "advice": L.AllAdvice = !L.AllAdvice; break;
                case "duty": Go("OlrStaffButton", "Responsibilities"); return;
                case "man": if (L.Man == of) return; L.Man = of; break;
                case "sort": L.Sort = of; break;
                case "tab": L.Tab = of; break;
                case "traits": L.Traits = of; break;
                case "trait": case "untrait": case "notrait": TrainingRead.Teach(f.Men.Find(m => m.Id == L.Shown), verb, of, Time.realtimeSinceStartup); break;
                case "lit": L.Oop = of == "oop"; break;
                case "cols":
                {
                    var list = s == Intensity ? TrainingPeople.OfIntensity : TrainingPeople.List(s == Development); int was = L.Cols.Version; if (!ColumnMenu.Press(of, L.Cols, list, L.Pick, x => TrainingPeople.ColumnAt(L, list, s.Stage.W, x))) return; L.Menu = "";
                    if (L.Cols.Version != was) ColumnStore.Save(list); break;
                }
                case "assign": TrainingWrite.Everyone(); break;
                case "editor": L.Place = ""; MentorWrite.Failed = 0; MentorWrite.Refused = false; _away = s; s.Stage.ToFm(s.Back); break;      // (what FM didn't save, in its own editor)
                case "focus": L.Man = of; L.Turn++; _goes = Time.realtimeSinceStartup; if (!Rail.PressTab("Individual", -1)) Note("no Individual tab to go to"); else _litAt = Time.realtimeSinceStartup + 1f; break;
                case "report": if (f.Men.Find(m => m.Id == of)?.Src is TypedValue src) MarkPages.Show(28472320, "d6404305f3d48a2429b8a49e6e42a2ad", ("Player", src), ("team", ClubOurs.Team)); return;
                case "place": L.Place = of == L.Place ? "" : of; L.Held = MentorRule.At(L.Place) is { } to && to.Group < f.Groups.Count ? f.Groups[to.Group].Ids[to.Place] : ""; if (L.Only == "young") L.Only = ""; break;
                // a group's picture; with fewer than two players in it, the next of them is chosen
                case "group":
                    L.Place = L.Held = ""; if (of == L.Open || of == "") L.Open = ""; else if (MentorRule.Open(f, of) >= 0) L.Open = of; else if (f.Groups.FindIndex(g => g.Id == of) is >= 0 and var no0) { L.Open = ""; L.Place = $"{no0}:{f.Groups[no0].Ids.Count(s => s != "")}"; } break;
                case "only": L.Only = of; break;
                case "drop": L.Place = ""; if (!Own(s)) MentorWrite.Want(MentorRule.Drop(MentorWrite.Now(f), of)); break;
                case "into": case "out":
                {
                    L.Place = MentorRule.Follow(f, L.Place, L.Held); if (MentorRule.At(L.Place) is not { } at || Own(s)) break; L.Held = ""; var was = MentorWrite.Now(f); var wants = verb == "out" ? MentorRule.Out(was, at.Group, at.Place) : MentorRule.Put(was, at.Group, at.Place, of, MentorWrite.NewId());
                    // (a group that lost its last player is gone, and the ones after it have moved up)
                    var on = verb == "out" ? null : wants.Find(g => g.Who.Contains(of)); MentorWrite.Want(wants); L.Place = on == null ? "" : MentorRule.Next(wants, wants.IndexOf(on)); if (on != null) L.Open = on.Id; break;
                }
                case "level": { var q = of.Split(':'); if (q.Length == 2 && int.TryParse(q[0], out int no) && int.TryParse(q[1], out int i) && f.Conditions.Find(x => x.No == no) is { } cond) TrainingWrite.Level(cond, i, f.Levels); break; }
                case "to": { int cut = of.LastIndexOf(':'); if (cut > 0 && int.TryParse(of.Substring(cut + 1), out int i) && f.Men.Find(m => m.Id == of.Substring(0, cut)) is { } man) TrainingWrite.Level(man, i); break; }
                case "coaches": TrainingWrite.Coaches(); break;
                case "coach": { var q = of.Split(':'); if (q.Length == 2 && int.TryParse(q[0], out int row) && int.TryParse(q[1], out int area) && row >= 0 && row < f.Coaches.Count && area >= 0 && area < f.Coaches[row].Cells.Length) TrainingWrite.Coach(f.Coaches[row].Cells[area]); break; }
                default: return;
            }
            _change++;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }
    // The schedule at place k of the group that is looked at, counted through all the groups
    private static int Index(TrainFacts f, string week, int k) { var on = TrainingPlan.PlansOn(f, L, f.Weeks.Find(w => w.Key == week)); int n = 0; foreach (var g in f.Plans) { if (g == on) return n + k; n += g.All.Count; } return -1; }

    // Twice in a row FM took no change: its own page then, which always can
    private static bool Own(Slot s) { if (s == Mentoring ? MentorWrite.CanSet : TrainingWrite.CanSet) return false; if (s == Mentoring) MentorWrite.Failed = 0; else TrainingWrite.Failed = 0; _away = s; s.Stage.ToFm(s.Back); return true; }

    private const uint CustomUid = 1744980224;      // FM's page for a custom schedule

    // Import Schedule (owner 29 Dec 2026, 01:30: "You also can't easily import downloaded/installed schedules."; 1 Jan 2027, of 0.55: "Nothing actually imports."). Load in FM's window of
    // schedule files puts the schedule straight among the club's own ones: FM's own code does nothing else with it, and says nothing. Until 0.55 the page for a custom schedule was opened
    // under the window and waited for it in vain. Now the window opens over the calendar, and once it has gone FM is asked for the schedules until there is one more: the week's
    // menu comes back with it at the top
    private const string FileWindow = "9257d99702212e74d94996d98d379173";
    private sealed class Loading { public string Week = ""; public List<TrainPlans> Before; public float At, Gone = -1f, Asked = -1f; public VisualElement Window; public int Asks; }
    private static Loading _wait;
    private static void Files(string week, List<TrainPlans> before)
    {
        _wait = new() { Week = week, Before = before, At = Time.realtimeSinceStartup };
        MarkPages.Show(0, FileWindow, ("type", TypedValue.Create(0)), ("team", ClubOurs.Team), ("addontype", TypedValue.Create("SCHEDULE_TYPE_HANDLER")), ("FileToAppend", TypedValue.Create("")), ("index", TypedValue.Create(0)), ("tacticinfo", TypedValue.Create(0)));
        Note($"FM's window of schedule files asked for ({TrainingFiles.Count()} in the folder, {before?.Sum(g => g.All.Count) ?? -1} schedules before)");
    }
    internal static void FilesOpened(VisualElement e) { if (_wait is { Window: null } w) w.Window = e; }
    private static void Import(float now)
    {
        if (_wait is not { } w) return; if (w.Window == null) { if (now - w.At > 6f) { _wait = null; Note("FM's window of schedule files didn't open"); } return; }
        if (TacticSetup.Shown(w.Window)) return; if (w.Gone < 0) { w.Gone = now; Note($"FM's window of schedule files was closed after {now - w.At:0.0} s"); }
        if (!Up(Overview)) { if (now - w.Gone > 3f) _wait = null; return; }
        string key = "plans:" + w.Week; var f = TrainingRead.F;
        if (L.Menu == "" && w.Asks == 0) { L.Menu = "plan:" + w.Week; L.Week = w.Week; L.Word = "Looking for the new schedule\u2026"; _change++; } else if (L.Menu != "plan:" + w.Week) { _wait = null; return; }
        if (w.Asked < 0) { if (now - w.Gone < 0.25f) return; w.Asked = now; w.Asks++; if (TrainingRead.In(key) && !TrainingRead.Reading(key)) TrainingRead.Again(key); return; }
        if (TrainingRead.Reading(key) || TrainingRead.When(key) < w.Asked || TrainingRead.PlansOf != w.Week) { if (now - w.Gone > 8f) { _wait = null; L.Word = ""; _change++; Note("FM didn't answer for its schedules after the window"); } return; }
        var came = TrainingRule.Came(w.Before, f.Plans);
        if (came.Count == 0 && w.Before != null && now - w.Gone < 3f) { if (now - w.Asked > 0.6f) w.Asked = -1f; return; }
        _wait = null; L.Came = came; if (came.Count > 0) L.Kinds = came[0].Group; else if (w.Before == null && f.Plans.Find(g => g.All.Any(p => p.Own)) is { } own) L.Kinds = own.Name;
        L.Word = w.Before == null ? "" : TrainingRule.CameWords(came); _change++; Note($"{came.Count} new schedules after the window, asked {w.Asks} times");
    }
    private static void Go(string button, string tab) { if (Rail.PressTab(tab, -1)) return; if (!Rail.Press(button)) { Note($"no way to {tab} in the page list"); return; } _tab = tab; _tabUntil = Time.realtimeSinceStartup + 2f; }

    private static void Month(string of)
    {
        var f = TrainingRead.F; L.Menu = ""; int at = f.Months.FindIndex(m => m.No == (L.Month < 0 ? f.ThisMonth : L.Month)), to = of == "-" ? at - 1 : of == "+" ? at + 1 : int.TryParse(of, out int i) ? i : -1; if (to < 0 || to >= f.Months.Count || to == at) return;
        int no = f.Months[to].No; L.Month = no == f.ThisMonth ? -1 : no; L.Week = ""; TrainingRead.Sel = no; f.Weeks = new(); f.WeeksIn = false;
    }

    // ---- a session or a day carried to another place ----------------------------------------------------------------------------------------------------------------------------

    private sealed class Drag { public string From = ""; public Vector2 At; public VisualElement Tag, Aim; public string Over = ""; public List<TrainingRule.Change> Does; public string Words = ""; }
    private static Drag _drag;
    private static void Lifted() { var d = _drag; _drag = null; _slot = ""; if (d == null) return; foreach (var e in new[] { d.Tag, d.Aim }) try { e?.RemoveFromHierarchy(); } catch { } }

    private static void Drags(Slot s)
    {
        var host = s.Stage.Host;
        void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { if (s.Stage.Host == null || s.Stage.Host.Pointer != host.Pointer) return; try { what(e); } catch (Exception x) { Lifted(); Note("drag: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); s.Kept.Add(safe); s.Kept.Add(d); host.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        host.pickingMode = PickingMode.Position;
        Listen<PointerDownEvent>(e => { Lifted(); if (e.button == 0 && L.Menu == "" && !TrainingWrite.Sending && Under(s, e.position) is { } at && Carries(at)) _drag = new Drag { From = at, At = e.position }; });
        Listen<PointerMoveEvent>(e => { if (_drag != null) Carried(s, e.position, e.pressedButtons); });
        Listen<PointerUpEvent>(e =>
        {
            string slot = _slot; var d = _drag; bool moved = d?.Tag != null; var does = d?.Does; Lifted();
            if (moved) { if (does is { Count: > 0 }) { _pressed = Time.realtimeSinceStartup; if (!Own(s)) TrainingWrite.Put(does); } _change++; return; }
            if (slot == "" || L.Menu != "") return; _pressed = Time.realtimeSinceStartup; if (!Own(s)) L.Menu = slot; if (TrainingRule.Slot(TrainingRead.F.Weeks, slot.Substring(5), out _, out var w) != null) L.Week = w.Key; _change++;
        });
    }

    private static TrainingPlan.Geo Geo(Slot s) => new(s.Stage.W, s.Stage.H, TrainingPlan.Weeks(TrainingRead.F, L).Count);
    // "20260824:1" a slot, "20260824" a day's own line; null: neither
    private static string Under(Slot s, Vector3 at)
    {
        var o = s.Stage.Host.worldBound; float k = s.Stage.K; var weeks = TrainingPlan.Weeks(TrainingRead.F, L); if (Geo(s).At((at.x - o.x) / k, (at.y - o.y) / k) is not { } q || q.Week >= weeks.Count || q.Day >= weeks[q.Week].Days.Length) return null;
        string key = weeks[q.Week].Days[q.Day].Key; return q.Slot < 0 ? key : $"{key}:{q.Slot}";
    }
    private static bool Carries(string at) => at.Contains(':') ? TrainingRule.Slot(TrainingRead.F.Weeks, at, out _, out _) is { Match: false } s && TrainingRule.Offered(s.Type) : TrainingRule.Day(TrainingRead.F.Weeks, at) is { In: true } d && d.Slots.Any(x => !x.Match && TrainingRule.Offered(x.Type));

    private static void Carried(Slot s, Vector3 at, int buttons)
    {
        var d = _drag; if ((buttons & 1) == 0) { Lifted(); return; } var host = s.Stage.Host; var o = host.worldBound; float k = s.Stage.K; var weeks = TrainingRead.F.Weeks; bool day = !d.From.Contains(':');
        if (d.Tag == null)
        {
            if (((Vector2)at - d.At).magnitude < Far) return; Tip.Again(); d.Words = day ? TrainingRule.When(TrainingRule.Day(weeks, d.From)) : TrainingRule.Slot(weeks, d.From, out _, out _)?.Name ?? "";
            var a = d.Aim = new VisualElement { name = "olr-training-aim", pickingMode = PickingMode.Ignore }; ClubStage.Dress(a); a.style.position = Position.Absolute; Border(a, 2, Hex(Olr.Accent)); Radius(a, 5); a.style.display = DisplayStyle.None; host.hierarchy.Add(a);
            var t = d.Tag = new VisualElement { name = "olr-training-drag", pickingMode = PickingMode.Ignore }; ClubStage.Dress(t); var q = t.style; q.position = Position.Absolute; q.paddingLeft = q.paddingRight = 10; q.paddingTop = q.paddingBottom = 4; q.backgroundColor = Hex(Olr.Picked); Border(t, 1, Hex(Olr.Accent)); Radius(t, 5); Lbl(t, d.Words, 13f, Color.white, true).style.whiteSpace = WhiteSpace.NoWrap; host.hierarchy.Add(t);
        }
        d.Tag.style.left = at.x - o.x + 12; d.Tag.style.top = at.y - o.y + 10; string over = Under(s, at) ?? ""; if (day) over = over.Split(':')[0]; else if (!over.Contains(':')) over = ""; if (over == d.Over) return;
        d.Over = over; d.Does = over == "" ? null : TrainingRule.Copy(weeks, d.From, over); if (d.Does is not { Count: > 0 }) { d.Aim.style.display = DisplayStyle.None; d.Tag.style.opacity = 0.6f; return; }
        var shown = TrainingPlan.Weeks(TrainingRead.F, L); int w = shown.FindIndex(x => x.Days.Any(y => y.Key == over.Split(':')[0])); int n = w < 0 ? -1 : Array.FindIndex(shown[w].Days, y => y.Key == over.Split(':')[0]); if (n < 0) return; var g = Geo(s);
        var (x0, y0, bw, bh) = day ? g.Day(w, n) : g.Slot(w, n, int.Parse(over.Split(':')[1])); var z = d.Aim.style; z.left = x0 * k; z.top = y0 * k; z.width = bw * k; z.height = bh * k; z.display = DisplayStyle.Flex; d.Tag.style.opacity = 1f;
    }
}
