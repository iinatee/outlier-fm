using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Staff > Overview, Coaching, Recruitment and Medical Team, All Staff, in the place of FM's (the owner 1 Jan 2027, on 0.56: "Can this screen also be overhauled to better present
// the given information", "Give me an ability overview rather than contract, and also rebuild the other screens", 18:30 "Build all as drawn"). CrewPlan and CrewTeamPlan draw them,
// CrewRead reads. Here: when, which tab, and what a press does.
//
//  * As with Club Vision (FeedbackPage): FM's row of tabs stays and does the choosing; what stood under it is hidden, and ours takes its place. Each tab has a view of its own,
//    made in quiet moments, and the tab that was open stays until the next one stands.
//  * Who has which job is read ahead and on every visit; how good they are once, for new ones, and again after a Continue; the league once it is looked at, and after a Continue.
//  * What FM's page can be used for is still FM's: its buttons lie over ours (FmButton), its tiles' headings are pressed where they stand, hidden (Go), and "FM's own table" in the
//    list of views shows its page.
//  * Another team's staff, a page narrower than CrewPlan.Fits, nothing said by FM, or a fault: FM's own page.
// [Views] StaffPages. Log: "crew:".
internal static class CrewPages
{
    private const string Panel = "ClubAllStaffTool", Part = "crew";
    private const float HoldCap = 1.8f, FindCard = 1.5f, Enough = 1.2f, GiveUp = 1.6f, Never = 6f, Fresh = 1f;

    private sealed class Tab { public Crew.Tab Of; public ClubView View; public int Built = -1; public bool Shown; public float DrawnAt; }
    private static readonly Tab[] Tabs = Enum.GetValues(typeof(Crew.Tab)).Cast<Crew.Tab>().Select(t => new Tab { Of = t }).ToArray();
    private static readonly CrewLook Look = new() { Card = m => StaffCard.Of("c:" + m.Key, m.P, m.Job, Time.realtimeSinceStartup), Bare = m => StaffCard.Bare("c:" + m.Key) };

    private static VisualElement _root, _menu, _report, _page, _left, _under, _host, _back;
    private static TabGroup _group; private static readonly FeedbackTurn Turns = new(); private static readonly List<string> Parts = new(); private static readonly List<object> Keep = new();
    private static Tab _tab, _to; private static bool _toFm, _fms, _asked, _held, _shown, _seen, _broken;     // _asked: FM's page was chosen in the list of views
    private static float _at, _pollAt, _look, _w, _h, _k = 1, _seenAt, _toAt; private static int _notes, _faults, _pages, _change, _icons, _toFrames, _turns;
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("StaffPages") && !Settings.PartOff(Part);
    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }

    // ---- FM opens it ---------------------------------------------------------------------------------------------------------------------------------------

    // Fade's hook for every screen FM opens. True: held out of sight until ours is there
    internal static bool Opened(VisualElement e)
    {
        if (!Wanted || e == null) return false;
        if (_root?.panel == null) for (var a = e; a != null; a = a.hierarchy.parent) if (a.name == "MainUIDocument-container") { _root = a; _menu = _report = null; break; }
        return e.name == Panel && Notice(e, "announced");
    }

    private static bool Notice(VisualElement panel, string how)
    {
        if (_left != null && _left.Pointer == panel.Pointer) return false; if (_page != null && _page.Pointer == panel.Pointer) return _held && !_shown;
        if (_page != null) Drop(); _page = panel; _at = Time.realtimeSinceStartup; _shown = false; _left = null; Want(_at);
        _held = Fade.Hold(panel, () => _broken || _shown || _page == null, HoldCap, 0.14f); if (_pages < 8) Note($"FM's page {how}{(_held ? "" : ", in view")}"); return _held;
    }

    // A page FM only brings back is announced by nothing
    private static void Poll(float now)
    {
        if (now < _pollAt || _page != null) return; _pollAt = now + 0.1f; if (_root?.panel == null) return;
        _menu ??= _root.Q("MenuBody", (string)null); _report ??= _root.Q("ReportBody", (string)null);
        foreach (var body in new[] { _report, _menu }) for (int i = (body?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) if (body.hierarchy[i] is { } e && e.name == Panel && ClubStage.Showing(e)) { Notice(e, "seen"); return; }
    }

    // FM's page as it was
    private static void Drop()
    {
        foreach (var t in Tabs) { try { t.View?.Dispose(); } catch { } t.View = null; t.Built = -1; t.Shown = false; } Back(false);
        try { _host?.RemoveFromHierarchy(); } catch { } try { if (_under != null) _under.style.display = StyleKeyword.Null; } catch { }
        if (_page != null) StaffCard.Leave(); _page = _under = _host = null; _group = null; _tab = _to = null; _toFm = _fms = _asked = _seen = _shown = false; Look.Menu = ""; Look.About = null; Look.Turn = 0; Turns.Leave();
    }
    private static void ToFm(string why) { var p = _page; Drop(); _left = p; Note(why); }

    private static void EndReads() { _base?.A.End(); _people?.A.End(); _marks?.A.End(); _league?.A.End(); _watch?.End(); _base = null; _people = null; _marks = null; _league = null; _watch = null; }
    // Nothing stays open with FM: the page is left, or the day is about to go (ContinueRun). What was half read is read again when the page is next looked at
    private static void Let() { if (_people != null) _peopleDay = -1; if (_league != null) _leagueAt[_league.Dept] = -1; EndReads(); _again.Clear(); _idle = false; }
    internal static void DayGoes() { if (_base != null || _people != null || _marks != null || _league != null || _watch != null) Let(); }
    internal static void NewSave()
    {
        try { Drop(); EndReads(); } catch { } _own = null; _idle = false; _again.Clear(); _voids = 0; _readAt = -100f; _looked = _ahead = false; Lit.Clear(); Types.Clear(); for (int i = 0; i < 3; i++) _leagueAt[i] = -1; _day = 0; _peopleDay = -1; _root = _menu = _report = _left = null; Turns.Forget();
        Look.Group = Look.Man = Look.Job = Look.Team = Look.Sort = ""; Look.Up = false; Look.Ticked.Clear(); Look.Seg = -1; for (int i = 0; i < 3; i++) Look.Area[i] = -1;
    }
    internal static void Stale() { _day++; _idle = false; _voids = 0; if (_page != null) Want(Time.realtimeSinceStartup); }

    // ---- each frame ----------------------------------------------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Wanted) { if (_page != null || _base != null || _own != null) { Drop(); EndReads(); _own = null; } return; }
            Poll(now); Reads(now); if (_page == null) return; if (_host == null) Place(now); else Live(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults; try { ToFm("left to FM"); EndReads(); } catch { }
            Out.Line($"{Part}: {(_broken ? "off for this session" : "a fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
        }
    }

    private static void Place(float now)
    {
        float since = now - _at; if (_page.panel == null) { if (since > 2f) Drop(); return; }
        var under = _page.Q("TabsContent", (string)null); var group = under?.hierarchy.parent?.TryCast<TabGroup>();
        if (group == null) { if (since > FindCard) ToFm("FM's page is not made as expected: left as it is"); return; }
        if (!ClubStage.Room(under, CrewPlan.MinW, CrewPlan.MinH, out float w, out float h, out float k)) { if (since > 3f) ToFm("FM's page has no room: left as it is"); return; }
        if (!CrewPlan.Fits(w, h)) { ToFm($"the page is {w:0} x {h:0}, Outlier's needs {CrewPlan.MinW:0} x {CrewPlan.MinH:0}: FM's shown"); return; }
        if (!ClubOurs.Now(now) && ClubOurs.Club == null || ClubOurs.Team == null) { if (since > Enough) ToFm("you manage no club: FM's shown"); return; }
        var team = Fm.Rewrap(Fm.Context(under, "team", out _)); if (team?.Get() != null && ClubAsk.Differ(team, ClubOurs.Team)) { ToFm("another team's: FM's shown"); return; }
        _group = group; _under = under; Which(); if (Turns.On == "") { _group = null; _under = null; if (since > FindCard) ToFm("which tab is open could not be told: FM's shown"); return; }

        BlackBox.Made(Part); _w = w; _h = h; _k = k; Range();
        _host = new VisualElement { name = "olr-crew" }; var s = _host.style; s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch; s.backgroundColor = KeyFindings.Hex(Olr.Deep);
        ClubStage.Dress(_host); ThemeUi.Page(_host); group.hierarchy.Insert(group.hierarchy.IndexOf(under) + 1, _host); _seen = true; _seenAt = now; _look = 0f; _under.style.display = DisplayStyle.None; Aim(now);
    }

    // What FM shows now. True: another tab than before
    private static bool Which()
    {
        Parts.Clear(); for (int i = 0; i < _under.hierarchy.childCount; i++) { var e = _under.hierarchy[i]; if (!string.IsNullOrEmpty(e.name) && !(e.style.display.keyword == StyleKeyword.Undefined && e.style.display.value == DisplayStyle.None)) Parts.Add(e.name); }
        int button = -1; try { button = _group.m_buttons?.m_selected ?? -1; } catch { } return Turns.Look(Parts, button);
    }
    private static void Aim(float now)
    {
        if (_to != null && _to != _tab && _to.View != null) Hide(_to); var of = Crew.TabOf(Turns.On); _to = of is { } t ? Tabs[(int)t] : null; _toFm = _to == null; _toAt = now; _toFrames = 0;
        if (_asked) { _asked = false; Back(false); } Look.Menu = ""; if (_to != _tab && _tab != null && (Look.Job != "" || Look.Team != "" || Look.Sort != "" || Look.Ticked.Count > 0)) { _change++; Look.Job = Look.Team = Look.Sort = ""; Look.Up = false; Look.Ticked.Clear(); }
    }
    private static void Hide(Tab t) { t.View.Root.style.display = DisplayStyle.None; t.View.Root.style.opacity = StyleKeyword.Null; }
    private static void Whose(bool fms) { if (fms == _fms) return; _fms = fms; _under.style.display = fms ? StyleKeyword.Null : DisplayStyle.None; _host.style.display = fms ? DisplayStyle.None : DisplayStyle.Flex; }

    // From the tab that is open to the one to be, once that one stands behind it
    private static void Turn(float now)
    {
        if (_toFm) { if (_tab?.View != null) Hide(_tab); _tab = null; _shown = true; Whose(true); return; } if (_to == null || _to == _tab) return;
        View(_to); Draw(_to, now, 12); if (!_to.Shown || (_to.View.Busy || _to.Built != _change) && now - _toAt < Enough) return;
        if (_tab != null && !_fms) { var r = _to.View.Root; if (_toFrames == 0) { r.style.opacity = 0f; r.style.display = DisplayStyle.Flex; r.SendToBack(); } if (_toFrames++ < 2) return; }
        var was = _tab; if (was?.View != null) Hide(was); _tab = _to; _tab.View.Root.style.opacity = StyleKeyword.Null; _tab.View.Root.style.display = DisplayStyle.Flex; Whose(false);
        if (was != null) { if (_turns++ < 12) Note($"{was.Of} to {_tab.Of}, {(now - _toAt) * 1000:0} ms"); return; }
        if (_shown) return; _shown = true; _faults = 0;
        if (_pages++ < 10) Note($"{_tab.Of} shown {(now - _at) * 1000:0} ms after FM's page ({(_own != null ? "read" : "not read yet")}, {_tab.View.Made} elements, {_w:0} x {_h:0}{(_k < 1 ? $", drawn at {_k:0.00}" : "")}{(_held ? "" : ", in view")})");
    }
    private static void View(Tab t)
    {
        if (t.View != null) return; t.View = new ClubView("olr-crew-" + t.Of.ToString().ToLowerInvariant(), Part, Clicked) { Small = _k }; t.View.Root.style.display = DisplayStyle.None; _host.Add(t.View.Root); t.Built = -1; t.Shown = false;
    }

    private static void Live(float now)
    {
        if (now >= _look)
        {
            _look = now + 0.1f; if (_page.panel == null || _host.panel == null) { Drop(); return; } bool seen = ClubStage.Showing(_page);
            if (seen && !_seen && now - _readAt > Fresh) Want(now);                          // back from somebody's page, or from one of FM's windows
            _seen = seen; if (!seen) { if (now - _seenAt > 20f) Drop(); return; } _seenAt = now;
            if (!_fms && _host.resolvedStyle is { } r && !float.IsNaN(r.width) && r.width > 100)
            {
                PageScale.Fit(r.width, r.height, CrewPlan.MinW, CrewPlan.MinH, out float w, out float h, out float k);
                if (Math.Abs(w - _w) > 2 || Math.Abs(h - _h) > 2 || Math.Abs(k - _k) > 0.002f) { if (!CrewPlan.Fits(w, h)) { ToFm($"the page became {w:0} x {h:0}: FM's shown"); return; } _w = w; _h = h; _k = k; _change++; foreach (var t in Tabs) if (t.View != null) t.View.Small = k; }
            }
            if (_own != null && _own.Range == "") Range();
        }
        if (!_seen) return; if (Which()) Aim(now); if (_asked) return; if (_own == null && now - _at > Never) { ToFm($"FM said too little of the staff in {Never:0} s ({_base?.A.Missing ?? "nothing asked"}): its page shown"); return; }
        if (_own == null && now - _at < Enough) return;                                      // held for as long
        Chosen(now); Turn(now); if (_tab == null) return; if (_to == _tab) Draw(_tab, now, now < _rush ? 12 : _tab.Shown ? 2.5 : 12);
        if (StaffCard.Pump(_ => "", now)) _icons = 1; else if (_icons == 1) { _icons = 0; if (_own?.Men.Any(Look.Bare) == true) _change++; }
        if (_to != _tab || _own == null || !_idle || !_tab.Shown || _tab.View.Busy || _tab.Built != _change) return;
        // the others, while nothing else is asked of the frame
        foreach (var t in Tabs) { if (t == _tab || t.Shown && t.Built == _change && !t.View.Busy) continue; if (Idle.Take(now, out _)) { View(t); Draw(t, now, 0.8); } break; }
    }

    private static void Draw(Tab t, float now, double ms)
    {
        if (t.Built != _change && !(t.Shown && t.View.Busy) && !FmButton.Choosing(now) && (now < _rush || t.Built == -1 || now - t.DrawnAt > 0.3f)) { t.View.Show(CrewPlan.Build(_own ?? new CrewFacts(), Look, t.Of, _w, _h)); t.Built = _change; t.DrawnAt = now; }
        if (t.View.Pump(ms)) t.Shown = true;
    }

    // All Staff: what the pop-up says of the one who is chosen
    private static void Chosen(float now)
    {
        if ((_to ?? _tab)?.Of != Crew.Tab.All || _own == null) return; var m = CrewRule.Chosen(_own, Look); var f = m == null ? null : StaffCard.Facts("c:" + m.Key, m.P, m.Job, now); if (ReferenceEquals(f, Look.About)) return; Look.About = f; _change++;
    }

    // ---- the readings --------------------------------------------------------------------------------------------------------------------------------------

    private static CrewFacts _own; private static CrewRead.Base _base; private static CrewRead.People _people; private static CrewRead.Marks _marks; private static CrewRead.League _league; private static ClubAsk _watch;
    private static readonly List<float> _again = new(); private static readonly Dictionary<string, HashSet<int>> Lit = new(); private static readonly Dictionary<string, (TypedValue Who, TypedValue Type)> Types = new();
    private static readonly int[] _leagueAt = { -1, -1, -1 };                                // the day each department of the league was read on
    private static float _readAt = -100f, _filled, _rush; private static int _voids, _day, _peopleDay = -1; private static float _openAt; private static bool _looked, _idle, _ahead;      // _idle: nothing is left to be read; _looked: the pages were opened in this career; _ahead: who is there and how good they are has been read once, before anybody looked. After that FM is asked only while the page is
    private static void Want(float at) { if (!_again.Exists(t => Math.Abs(t - at) < 0.1f)) _again.Add(at); }

    private static void Reads(float now)
    {
        bool open = _page != null && (_host == null || _seen && !_fms); if (open && !_looked) { _looked = true; _idle = false; } bool soon = open && _own == null;
        // (to 0.57.0 three thousand questions after every day, and more than five thousand more for who had looked once, whether the page was opened again or not)
        if (open) _openAt = now; else if (_ahead || _looked) { if (now - _openAt > 0.5f) DayGoes(); return; }
        if (ContinueCard.Pressed) return;                                                                       // the day goes: what was open is let go, and nothing new is asked until it has
        if (open && _own != null && _watch == null && _base == null && _voids == 0 && _again.Count == 0) Want(now);
        if (_own == null && _base == null && _again.Count == 0 && _voids == 0) Want(now); bool due = _base == null && _again.Exists(t => now >= t) && (open || Calm.MayRead(Part)); if (!due && _base == null && (_idle || _own == null) && !(open && _watch is { Empty: false })) return;
        long until; if (soon) until = Idle.ForPage(5); else if (open) until = Idle.ForPage(1.5); else if (!Idle.Take(now, out until)) return;
        if (due && (open ? ClubOurs.Now(now) : ClubOurs.Ready(now, Part)) && ClubOurs.Team != null && ClubOurs.Human != null) { _again.RemoveAll(t => now >= t); _base = new(now); }
        if (open) _watch?.Pump(until);
        if (_base is { } b) { b.A.Pump(until); if (b.A.Settled(now, b.Whole, GiveUp)) Take(b, now); return; }
        if (_own == null || _idle) return;
        if (_people is { } p)
        {
            p.A.Pump(until); if (open && now - _filled > 1f) { _filled = now; _change++; } if (!p.A.Settled(now, false, 4f)) return;
            p.Take(); foreach (var (k, v) in p.Types) Types[k] = v; Note($"{p.Count} people in {(now - p.From) * 1000:0} ms, {p.A.Count} asks; how a job suits goes from {p.Low:0.##} to {p.High:0.##}, known for {_own.Men.Count(m => !double.IsNaN(m.Fit))} of {_own.Men.Count()}{(p.A.AllIn ? "" : "; not answered: " + p.A.Missing)}"); p.A.End(); _people = null; _change++; return;
        }
        var men = _own.Men.Where(m => m.Answers == 0 || _peopleDay != _day).ToList(); if (men.Count > 0) { if (_peopleDay != _day) Types.Clear(); _peopleDay = _day; _filled = now; _people = new(now, men); return; } _peopleDay = _day;
        if (_marks is { } k2)
        {
            k2.A.Pump(until); if (!k2.A.Settled(now, false, 3f)) return; var strange = k2.Into(Lit); foreach (var (job, n) in Lit) _own.Needs[job] = n; foreach (string j in k2.Told.Keys) Lit.TryAdd(j, new());
            Note($"what counts for {k2.Told.Count} jobs in {(now - k2.From) * 1000:0} ms: {string.Join("; ", Lit.Select(n => $"{n.Key}: {string.Join(" ", n.Value.Select(a => Crew.All[a].Short))}"))}{(strange.Count == 0 ? "" : "; names not ours: " + string.Join(", ", strange))}{(k2.A.AllIn ? "" : "; not answered: " + k2.A.Missing)}"); k2.A.End(); _marks = null; _change++; return;
        }
        if (Types.Keys.Any(j => !Lit.ContainsKey(j))) { _marks = new(now, Types, Lit.Keys); return; }
        if (_league is { } g)
        {
            g.A.Pump(until); if (!g.A.Settled(now, false, 6f)) return; var l = g.Take(); bool whole = l.Clubs.Count > 1; if (whole || _own.League[g.Dept] == null) _own.League[g.Dept] = l;
            Note($"the league's {Crew.Depts[g.Dept]}: {l.Clubs.Count} clubs, {g.Staff} staff in {(now - g.From) * 1000:0} ms, ours {(l.Clubs.Any(c => c.Own) ? "found" : "not found")}{(g.A.AllIn ? "" : "; not answered: " + g.A.Missing)}"); g.A.End(); _league = null; _change++; return;
        }
        _ahead = true; if (!_looked) { _idle = true; return; }                                                                // (more than five thousand questions: not for somebody who never looks)
        int want = (_to ?? _tab)?.Of is { } on && Crew.DeptOf(on) is >= 0 and var at && _leagueAt[at] != _day ? at : Array.FindIndex(_leagueAt, d => d != _day); if (want >= 0) { _leagueAt[want] = _day; _league = new(now, want); } else _idle = true;
    }

    private static void Take(CrewRead.Base b, float now)
    {
        _base = null; if (!b.Some || b.F.Depts.Any(d => d.Jobs.Count == 0))
        {
            string missing = b.A.Missing; b.A.End(); if (++_voids <= 4) { Note($"FM said nothing of the staff ({missing}): asked again"); Want(now + 0.5f * _voids); } return;
        }
        _voids = 0; _readAt = now; if (_watch == null && _page != null) _watch = CrewRead.Watch(() => Want(Time.realtimeSinceStartup + 0.2f)); b.Take(_own); foreach (var (job, n) in Lit) b.F.Needs[job] = n; string said = CrewRule.Said(b.F); bool first = _own == null; _idle = false;
        if (!first && said == CrewRule.Said(_own)) { b.A.End(); return; }                                   // the one shown stays, and its buttons with it
        // whoever is asked about now belongs to the facts that go: asked again for the new ones
        if (_people != null) { _people.A.End(); _people = null; _peopleDay = -1; } _own = b.F; CrewRule.Settle(_own, Look); _change++; b.A.End();
        Note($"{_own.Men.Count()} people in {(now - b.From) * 1000:0} ms, {b.A.Count} asks: {string.Join("; ", _own.Depts.Select(d => $"{d.Name} {string.Join(", ", d.Jobs.Select(j => $"{j.Title} {j.Now.Count}/{j.Count}/{j.Limit}"))}"))}{(b.A.AllIn ? "" : "; not answered: " + b.A.Missing)}");
    }

    // FM has no name for its words on how far the staff search reaches: they stand in its tile, which is hidden, not gone
    private static void Range()
    {
        if (_own == null || _under?.Q("StaffSearch", (string)null) is not { } tile) return; string s = "", head = Texts(tile.Q("title-link-button", (string)null)).FirstOrDefault() ?? "";
        tile.Query(null, "heading-md").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e => { if (s == "" && e.TryCast<TextElement>()?.text is { Length: > 1 } t && Dump.Plain(Fm.Text(t) ?? "") is { Length: > 1 } plain && plain != head) s = plain.Trim(); }));
        if (s == "" || s == _own.Range) return; _own.Range = s; _change++;
    }
    private static List<string> Texts(VisualElement e) { var l = new List<string>(); void In(VisualElement x, int d) { if (x == null || d > 12) return; if (x.TryCast<TextElement>()?.text is { Length: > 1 } t) l.Add((Fm.Text(t) ?? "").Trim()); for (int i = 0; i < x.hierarchy.childCount; i++) In(x.hierarchy[i], d + 1); } In(e, 0); return l; }

    // ---- what a press does -----------------------------------------------------------------------------------------------------------------------------------

    // FM's own tile for it, pressed by its heading as it stands under ours; else the way through the tabs above
    private static void Go(string tile, string tab, int at)
    {
        if (_under?.Q(tile, (string)null)?.Q("title-link-button", (string)null)?.TryCast<SIButton>() is { } b && b.enabledInHierarchy) { b.Submit(); return; }
        if (tab == null || !Rail.PressTab(tab, at)) Note($"no way to {tile} found");
    }

    private static void Clicked(string what)
    {
        try
        {
            int c = what.IndexOf(':'); string verb = c < 0 ? what : what.Substring(0, c), of = c < 0 ? "" : what.Substring(c + 1); int n = int.TryParse(of, out int x) ? x : -1; if (_tab is not { } tab || _own == null) return;
            switch (verb)
            {
                case "go":
                    switch (of)
                    {
                        case "find": Go("StaffSearch", "Staff Recruitment", 2); break; case "lists": Go("StaffShortlist", "Staff Recruitment", 2); break; case "coaches": Go("CoachAssignments", null, -1); break;
                        case "duties": Go("Responsibilities", "Responsibilities", 1); break; case "advice": Go("StaffAdviceAndReports", null, -1); break; case "offers": Go("StaffTransferActivity", "Staff Recruitment", 2); break;
                    }
                    return;
                case "tab": Open(n); return;
                case "menu": if (of == "stay") return; Look.Menu = of == Look.Menu ? "" : of; break;
                case "group": Look.Group = of; break;
                case "view":
                    Look.Menu = ""; int views = Crew.Views.Length, v = tab.Of == Crew.Tab.All ? n - 1 : n; if (v >= views) { _change++; FmPage(); return; } Look.View[(int)tab.Of] = v; Look.Sort = ""; Look.Up = false; break;
                case "filter": Look.Menu = ""; var all = CrewPlan.Filters(_own, Look, tab.Of); if (n < 0 || n >= all.Count) return; (_, Look.Job, Look.Team) = all[n]; Look.Turn++; break;
                case "sort": CrewRule.Press(Look, of, tab.Of == Crew.Tab.All); Look.Turn++; break;
                case "seg": Look.Seg = n; Look.Job = Look.Team = ""; Look.Turn++; break;
                case "area": var p = of.Split(':'); if (p.Length == 2 && int.TryParse(p[0], out int dept) && int.TryParse(p[1], out int area) && dept is >= 0 and < 3) Look.Area[dept] = area; break;
                case "man": Look.Man = of; break;
                case "tick": if (of == "") Look.Ticked.Clear(); else if (!Look.Ticked.Remove(of)) Look.Ticked.Add(of); break;
                default: return;
            }
            _change++; _rush = Time.realtimeSinceStartup + 0.5f;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // One of FM's tabs, as its own button opens it
    private static void Open(int n)
    {
        for (int i = 0; i < _under.hierarchy.childCount; i++) if (Crew.TabOf(_under.hierarchy[i].name ?? "") is { } t && (int)t == n) { _group.m_buttons.Select(i); return; } Note($"no tab {n}");
    }

    // FM's own page of this tab, with a way back on it
    private static void FmPage()
    {
        _asked = true; if (_tab?.View != null) Hide(_tab); _tab = null; Whose(true); Back(true);
    }
    private static void Back(bool on)
    {
        try { _back?.RemoveFromHierarchy(); } catch { } _back = null; Keep.Clear(); if (!on || _group == null) return;
        _back = new VisualElement { name = "olr-crew-back" }; var s = _back.style; s.position = Position.Absolute; s.right = 16; s.top = Math.Max(1, _under.layout.y > 30 ? _under.layout.y - 34 : 1); s.height = 26; s.paddingLeft = 16; s.paddingRight = 16; s.justifyContent = Justify.Center;
        s.backgroundColor = KeyFindings.Hex(Olr.Bar); KeyFindings.Border(_back, 1, KeyFindings.Hex(Olr.Edge)); KeyFindings.Radius(_back, 6); KeyFindings.Lbl(_back, "Back to Outlier\u2019s table", 13, KeyFindings.Hex(Olr.Text), true);
        Slots.Click(_back, () => { try { _asked = false; Back(false); _toAt = Time.realtimeSinceStartup; Want(_toAt); } catch { } }, Keep); ClubStage.Dress(_back); _group.hierarchy.Add(_back);
    }
}
