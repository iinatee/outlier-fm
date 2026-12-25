using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Staff > Responsibilities (Nathan 25 Dec 15:58, on 0.32: "overview is AWFUL and so unclear"; 16:03 "Build it as drawn":
// Fm Skin/screens/staff-responsibilities/v1). staffduties.py sets out FM's parts; this draws the Overview (StaffDutiesPlan) over FM's own, and in
// Delegation how each area is split and the groups in two columns without gaps.
//  * What is shown is what FM says of its own list of responsibilities, asked once for a page and again only when FM says it anew.
//  * Nothing is written to FM. Change opens FM's own list of who can take it, in FM's own row under the page; Undo to Confirm are FM's.
//  * Where FM doesn't say it in time its own page shows, until it is known. A row of FM's that isn't found (Change) only costs that Change:
//    until 0.35 FM's page came in place of ours for it, which read as "doesn't hold when a staff member is selected" (Nathan 25 Dec 22:25).
//  * [Views] StaffDuties. Log: "staffduties:".
internal static class StaffDuties
{
    private const string Part = "staffduties", ListName = "StaffResponsibilitiesRadioGroup";       // FM's name for its list at the left, in both tabs
    private const float Every = 0.1f, Cap = 5f, Quiet = 0.6f;
    private const double PageMs = 2.0;

    private sealed class Overview { public VisualElement Room, Host, Fm, Foot; public ClubView View; public string Key = ""; public bool Busy, Fms; public float From, Away, Partial; public Dictionary<string, (Duty Duty, StaffDutiesPlan.Spot At)> Changes = new(); public Choice Open; }
    private sealed class Delegation { public VisualElement Right, Page; public float From, Away; public string Key = ""; public readonly List<(ClubView View, string Key)> Tabs = new(); public IntPtr First; public bool Chose; }
    private sealed class Choice { public Duty Duty; public StaffDutiesPlan.Spot At; public string Who; public SIDropdown Menu; public VisualElement Row; public int Moved = -1, Look = -1; public float Looked; public bool Open; public float From; public string How = ""; public readonly List<string> Seen = new(); }

    private static readonly List<Overview> Overs = new();
    private static readonly List<Delegation> Sides = new();
    private static ClubAsk _ask;
    private static List<DutyArea> _areas = new(); private static List<DutyPerson> _staff = new();
    private static readonly Dictionary<object, List<TypedValue>> Lists = new();      // the lists as they came, to know the same one when FM says it again
    private static readonly HashSet<string> Lost = new();                            // whose row of FM's wasn't found: "See Delegation" in place of Change
    private static ClubAsk.Place _team;                                              // FM gives a job only beside a team and who is looking
    private static string _chosen = StaffDutiesPlan.Everyone;
    private static bool _changed, _own;
    private static int _version, _faults, _lines;
    private static float _tick, _pageAt, _askedAt, _said;

    private static bool On => _faults < 4 && !MatchMode.Live && Settings.On("StaffDuties") && !Settings.PartOff(Part);
    private static void Say(string s) { if (_lines++ < 40) Out.Line($"{Part}: {s}"); }
    internal static void NewSave() { End(); _faults = 0; Lost.Clear(); }

    // ---- where it is -------------------------------------------------------------------------------------------------------------------------

    // from Fade's hook on FM turning a switch: the one beside Undo to Confirm, which both tabs have
    internal static void Turned(BindableSwitchElement turner)
    {
        if (turner.name != "OlrDutyChanges" || !On) return;
        try
        {
            BlackBox.Made("staffduties");       // FM is filling the page from here on
            var foot = turner.hierarchy.parent; var frame = foot?.hierarchy.parent; if (frame == null) return;
            if (_ask != null && !Overs.Any(o => o.Room.panel != null) && !Sides.Any(s => s.Right.panel != null)) Leave();
            if (frame.name == "OlrDutyRight") { if (!Sides.Any(s => s.Right.Pointer == frame.Pointer)) Sides.Add(new Delegation { Right = frame, Page = frame.hierarchy.parent }); }
            else if (frame.Q("OlrDutyRoom", (string)null) is { } room && !Overs.Any(o => o.Room.Pointer == room.Pointer) && room.Q("OlrDutyPage", (string)null) is { } host && room.Q("OlrDutyFm", (string)null) is { } fm)
            {
                var o = new Overview { Room = room, Host = host, Fm = fm, Foot = foot }; Overs.Add(o);
                // FM's parts are out of sight from the start: seen for a moment and then replaced, they would flicker
                fm.style.opacity = 0f; host.style.width = host.style.height = new StyleLength(new Length(100, LengthUnit.Percent));
            }
            _tick = 0f;
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e) { Out.Line($"{Part}: {Hover.FirstLine(e.Message)}"); if (++_faults >= 4) End(); }

    private static void Fms(Overview o)
    {
        o.Fms = true; o.Open = null; o.View?.Dispose(); o.View = null;
        try { o.Fm.style.opacity = StyleKeyword.Null; o.Fm.style.translate = StyleKeyword.Null; o.Host.style.width = o.Host.style.height = 0f; o.Foot.style.display = StyleKeyword.Null; } catch { }
    }

    // FM said it all after its page was put up: ours again
    private static void Back(Overview o)
    {
        o.Fms = false; o.Key = ""; o.From = o.Partial = 0f; o.Fm.style.opacity = 0f; o.Host.style.width = o.Host.style.height = new StyleLength(new Length(100, LengthUnit.Percent));
    }

    private static void End()
    {
        foreach (var o in Overs) Fms(o);
        foreach (var s in Sides) { foreach (var (v, _) in s.Tabs) try { v?.Dispose(); } catch { } try { Unstack(s); } catch { } }
        Overs.Clear(); Sides.Clear(); Leave();
    }

    // The lists are let go of. A page of ours that is brought back keeps what it shows until they are whole again, FM's comes after Cap (Show)
    private static void Leave()
    {
        foreach (var o in Overs) { o.From = o.Partial = 0f; if (o.Open != null) Closed(o); }
        _said = 0f; _ask?.End(); _ask = null; _team = null; _areas = new(); _staff = new(); Lists.Clear(); _chosen = StaffDutiesPlan.Everyone; _changed = _own = false; _pageAt = 0f; _version++;
    }

    private static bool Here(float now)
    {
        bool any = false;
        bool Old(VisualElement e, ref float away) { if (e.panel != null) { away = 0f; any = true; return false; } if (away == 0f) away = now; return now - away > 10f; }
        for (int i = Overs.Count - 1; i >= 0; i--) if (Old(Overs[i].Room, ref Overs[i].Away)) { Fms(Overs[i]); Overs.RemoveAt(i); }          // FM's page in its place, should FM bring it back
        for (int i = Sides.Count - 1; i >= 0; i--) if (Old(Sides[i].Right, ref Sides[i].Away)) { foreach (var (v, _) in Sides[i].Tabs) v?.Dispose(); try { Unstack(Sides[i]); } catch { } Sides.RemoveAt(i); }
        return any;
    }

    internal static void Tick(float now)
    {
        if (Overs.Count + Sides.Count == 0 || now < _tick) return;
        try { if (On) Look(now); else End(); }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now)
    {
        _tick = now + Every;
        if (!Here(now)) { if (_pageAt != 0f && now - _pageAt > 3f) Leave(); return; }
        _pageAt = now; bool busy = false;
        Read(Overs.Select(o => o.Room).Concat(Sides.Select(s => s.Right)).First(e => e.panel != null), now);
        if (_ask is { Empty: false }) { _ask.Pump(Idle.ForPage()); busy = true; }
        foreach (var s in Sides) if (s.Right.panel != null) busy |= Split(s, now);
        foreach (var o in Overs) if (o.Room.panel != null) { if (o.Fms && Whole()) Back(o); if (!o.Fms) busy |= Show(o, now); }
        if (busy) _tick = now;
    }

    // ---- what is asked -----------------------------------------------------------------------------------------------------------------------

    // The same list said again: nothing to read anew
    private static bool Again(object whose, List<TypedValue> rows)
    {
        if (Lists.TryGetValue(whose, out var was) && was.Count == rows.Count) { bool same = true; for (int i = 0; i < rows.Count && same; i++) try { same = was[i].Equals(rows[i]); } catch { same = false; } if (same) return true; }
        Lists[whose] = rows; return false;
    }

    private static readonly object Tabs = new(), People = new();
    private static void Read(VisualElement at, float now)
    {
        if (_ask is { Count: > 12000 }) { Say("read afresh"); _ask.End(); _ask = null; Lists.Clear(); }      // FM has said its lists many times over
        if (_ask != null) return;
        var session = Fm.Rewrap(Fm.Context(at, "teamsettings", out _, true)); if (session == null) return;
        if (!ClubOurs.Who(now)) return;
        _team = ClubOurs.Team == null ? null : ClubAsk.PlaceOf(null, ClubOurs.Team, null);
        _askedAt = now; _said = 0f; var a = _ask = new ClubAsk(Part) { Stays = true }; a.At = ClubAsk.PlaceIn(at);
        a.Ask(session, "CanRevert", v => { bool yes = ClubAsk.Yes(v); if (yes != _changed) { _changed = yes; _version++; } }, false);
        a.List(session, "responsibilitytablist", rows =>
        {
            if (Again(Tabs, rows)) return; var areas = new List<DutyArea>();
            foreach (var row in rows)
            {
                var area = new DutyArea(); areas.Add(area); a.Words(row, "ResponsibilityName", s => { area.Name = s; _version++; });
                a.List(row, "ResponsibilityGroupList", groups =>
                {
                    if (Again(area, groups)) return; var all = new List<DutyGroup>();
                    foreach (var g in groups)
                    {
                        var into = new DutyGroup(); all.Add(into); a.Words(g, "ResponsibilityName", s => { into.Name = s; _version++; });
                        a.List(g, "ResponsibilityList", duties => { if (Again(into, duties)) return; into.All = duties.Select(d => One(a, d)).ToList(); _version++; }, most: 80);
                    }
                    area.Groups = all; _version++;
                }, most: 40);
            }
            _areas = areas; _own = false; _version++;
        }, most: 30);
        a.List(session, "responsibilitiesbystaff", rows =>
        {
            if (Again(People, rows)) return; var staff = new List<DutyPerson>();
            foreach (var row in rows)
            {
                var p = new DutyPerson { Tag = row }; staff.Add(p); a.Named(row, "StaffMemberInCharge", p.P, also: v => { p.No = StaffDutiesPlan.IdOf(ClubAsk.Record(v)); p.You = ClubOurs.IsYou(v); _version++; });
                a.Text(row, "StaffMemberInCharge.JobString", s => { if (p.Job != s) { p.Job = s; _version++; } }, false, _team); a.Num(row, "ResponsibilitiesAssignedToStaffCount", n => { p.Count = (int)n; _version++; });
            }
            _staff = staff; _version++;
        }, most: 80);
    }

    private static Duty One(ClubAsk a, TypedValue v)
    {
        var d = new Duty { Tag = v };
        // the club's name is a link inside these words, and Text would give the link's alone ("Roda JC Kerkrade" for seven of them, 0.35)
        a.Words(v, "ResponsibilityName", s => { d.Name = s; _version++; }); a.Words(v, "ResponsibilityDescription", s => { d.About = s; _version++; }, false);
        a.Ask(v, "StaffMemberInCharge.Name", n => { string raw = n.AsString() ?? ""; d.Who = new Named { Raw = raw, Name = ClubRead.Said(Fm.Text(raw)), Ref = d.Who.Ref }; _version++; });
        a.Ask(v, "StaffMemberInCharge", n => { d.Who = new Named { Raw = d.Who.Raw, Name = d.Who.Name, Ref = n.Get() }; d.No = StaffDutiesPlan.IdOf(ClubAsk.Record(n)); _version++; });
        a.Ask(v, "IsUserInControl", n => { d.You = ClubAsk.Yes(n); _version++; });
        a.Ask(v, "CanHumanChange", n => { d.Can = ClubAsk.Yes(n); _version++; });
        return d;
    }

    // What one of the staff has, in the order of FM's own list of it: where in it a row is that Change is pressed for
    private static void Rows(DutyPerson p)
    {
        if (p.Rows != null || p.Tag is not TypedValue row || _ask is not { } a) return; p.Rows = new();
        a.List(row, "ResponsibilityList", duties => p.Rows = duties.Select(v => { var d = new Duty(); a.Words(v, "ResponsibilityName", s => d.Name = s, false); a.Words(v, "ResponsibilityDescription", s => d.About = s, false); return d; }).ToList(), false, most: 200);
    }

    // FM gives an area's responsibilities only while it is the one chosen: then what each of the staff has, without the areas
    private static void ByPerson()
    {
        _own = true; Say("no responsibilities by area: asked by person"); var a = _ask; var one = new DutyArea { Name = "Responsibilities" };
        foreach (var p in _staff) if (p.Tag is TypedValue row)
        {
            var g = new DutyGroup(); one.Groups.Add(g); a.List(row, "ResponsibilityList", duties => { if (Again(g, duties)) return; g.All = duties.Select(d => One(a, d)).ToList(); _version++; }, most: 200);
        }
        _areas = new() { one };
    }

    private static bool Whole() => _staff.Count > 0 && _staff.All(p => p.P.Is && p.P.Ref != null) && _areas.Any(x => x.All.Any()) && _areas.All(x => x.Name != "" && x.All.All(d => d.Name != "" && d.Can != null && (d.Who.Name == "" || d.Who.Ref != null)));

    // ---- Overview ----------------------------------------------------------------------------------------------------------------------------

    private static bool Show(Overview o, float now)
    {
        if (o.Open != null) { Choosing(o, now); if (o.Fms) return false; }
        var size = o.Host.layout; float w = size.width, h = size.height; if (!(w > 900f) || !(h > 300f)) return true;
        if (o.From == 0f) o.From = now;
        bool one = _chosen != StaffDutiesPlan.Everyone; var foot = one || _changed || _own ? DisplayStyle.Flex : DisplayStyle.None; if (o.Foot.style.display != foot) { o.Foot.style.display = foot; return true; }
        string key = $"{_version} {_chosen} {w:0} {h:0} {Theme.Version}";
        if (key == o.Key) { if (o.Busy) o.Busy = !o.View.Pump(PageMs); return o.Busy || o.Open != null; }
        if (!Whole())
        {
            if (_ask is { Empty: true } && !_own && _staff.Count > 0 && _staff.All(p => p.P.Is) && !_areas.Any(x => x.All.Any()) && now - _askedAt > 1f) { ByPerson(); return true; }
            if (o.View == null || _said == 0f) { if (now - Math.Max(o.From, _askedAt) > Cap) { Say($"{_areas.Count} areas, {_areas.Sum(x => x.All.Count())} responsibilities, {_staff.Count} staff after {Cap:0} s, not all said" + (_ask == null ? "; no session" : $"; not answered: {_ask.Missing}") + ": FM's page"); Fms(o); } return true; }
            // FM says something of it anew: what is shown stays until it is whole again
            if (o.Partial == 0f) o.Partial = now; if (now - o.Partial < Quiet) return true;
        }
        o.Partial = 0f;
        if (_said == 0f) { _said = now; Say($"{_areas.Count} areas, {_areas.Sum(x => x.All.Count())} responsibilities (you {_areas.Sum(x => x.All.Count(d => d.You))}), {_staff.Count} staff with {_staff.Sum(p => p.Count)}, known after {(now - _askedAt) * 1000:0} ms"); }
        o.Key = key; o.Changes = new();
        if (o.View == null) { o.View = new ClubView("olr-duties", Part, act => Pressed(o, act)); o.Host.Add(o.View.Root); }
        StaffDutiesPlan.Tell(_areas, _staff);
        // you are told by FM with each responsibility; the list of staff doesn't say
        var you = _areas.SelectMany(x => x.All).FirstOrDefault(d => d.You)?.Key; foreach (var p in _staff) if (p.Key == you) p.You = true;
        o.View.Show(StaffDutiesPlan.Page(new() { Areas = _areas, Staff = _staff, Chosen = _own && _chosen == StaffDutiesPlan.Everyone ? you ?? "" : _chosen, Lost = Lost }, w, h, o.Changes));
        o.Busy = !o.View.Pump(PageMs); return o.Busy;
    }

    private static void Pressed(Overview o, string act)
    {
        if (act.StartsWith("sel:")) { _chosen = act.Substring(4); _tick = 0f; if (_staff.FirstOrDefault(p => p.Key == _chosen) is { } p) Rows(p); return; }
        if (o.Open != null || _said == 0f || !o.Changes.TryGetValue(act, out var c)) return;
        o.Open = new Choice { Duty = c.Duty, At = c.At, Who = c.Duty.Key, From = Time.realtimeSinceStartup, Moved = -1 }; _tick = 0f;
    }

    private static void Closed(Overview o) { o.Open = null; try { o.Fm.style.translate = StyleKeyword.Null; } catch { } }

    // Change: FM's own page under ours is turned to who has it, its row found, and the list in that row opened under our button
    private static void Choosing(Overview o, float now)
    {
        var c = o.Open;
        if (c.Open) { if (now - c.From > 0.3f && (c.Menu.panel == null || !c.Menu.IsOpen)) Closed(o); return; }
        if (c.Moved >= 0) { if (c.Menu.panel == null) { Closed(o); return; } if (FmMenu.Free(ref c.Moved)) { if (!Is(c.Row, c.Duty)) { c.Moved = -1; c.Menu = null; return; } c.Menu.ShowDropdown(); c.Open = true; c.From = now; Say($"FM's list for \"{c.Duty.Name}\""); } return; }
        if (now - c.From > 3f)
        {
            Say($"no row of FM's for \"{c.Duty.Name}\", {c.How}; its last ones say: {string.Join(" | ", c.Seen)}"); Lost.Add(c.Duty.Name); _version++; Closed(o); return;
        }
        int at = _staff.FindIndex(p => p.Key == c.Who); var group = o.Fm.Q(ListName, (string)null)?.TryCast<SIRadioGroup>(); var made = group?.m_radioButtons; if (at < 0 || made == null || made.Count != _staff.Count) { c.How = $"person {at} of {_staff.Count}, {made?.Count ?? -1} in FM's list"; return; }
        if (made[at].TryCast<SIRadioButton>() is not { } who) return; if (!who.value) { c.How = "the person not turned to"; who.value = true; return; }
        var list = o.Fm.Q("OlrDutyRows", (string)null)?.TryCast<StreamedObjectList>(); if (list?.ListElement is not { } rows) { c.How = "no list of FM's"; return; }
        c.How = $"looked at from {c.Look} of {_staff[at].Count}"; Rows(_staff[at]); if (Row(rows, _staff[at], c, now) is not { } row) return; c.Row = row;
        c.Menu = Find<SIDropdown>(row, e => e.TryCast<SIDropdown>()); if (c.Menu == null || !(c.Menu.worldBound.height > 1f)) { c.How = "its row is there, no list in it"; c.Menu = null; return; }
        // FM opens a list under the lower left corner of what it belongs to: its right edge under our button's
        var home = o.Host.worldBound; var b = c.Menu.worldBound; float down = 0f; if (Scroller(o.View.Root, home.x + StaffDutiesPlan.Left + StaffDutiesPlan.Gap) is { } s) down = s.scrollOffset.y;
        float right = home.x + StaffDutiesPlan.Left + StaffDutiesPlan.Gap + c.At.X + c.At.W, foot = home.y + StaffDutiesPlan.HeadH + StaffDutiesPlan.Gap + c.At.Y + c.At.H - down;
        o.Fm.style.translate = new StyleTranslate(new Translate(right - b.xMax, foot - b.yMax)); c.Moved = Beat.Count;
    }

    // The row of FM's list that is about it, by its words: one that reads like another has no Change (StaffDutiesPlan.Alike)
    private static VisualElement Row(SI.UI.VirtualisedList rows, DutyPerson of, Choice c, float now)
    {
        int seen = rows.GetVisibleCount(), last = -1; c.Seen.Clear();
        for (int k = 0; k < seen; k++)
        {
            if (rows.GetVisibleItem(k) is not { } e || e.Content == null) continue; last = Math.Max(last, e.Index);
            if (Is(e.Content, c.Duty)) return e.Content; if (c.Seen.Count < 4) { string name = Words(e.Content, "text"); c.Seen.Add(name.Length > 60 ? name.Substring(0, 60) : name); }
        }
        // to its place in FM's list; where that isn't known or holds another, a view at a time, round again. Each view has a moment for FM to fill in its rows
        if (now - c.Looked < 0.15f) return null; int n = of.Count; if (n <= 0) return null; bool first = c.Looked == 0f; c.Looked = now;
        int known = first && of.Rows != null ? of.Rows.FindIndex(d => d.Name == c.Duty.Name && (c.Duty.About == "" || d.About == c.Duty.About)) : -1;
        c.Look = known >= 0 ? known : last + 1 >= n ? 0 : Math.Min(n - 1, last + Math.Max(1, seen - 2)); rows.EnsureRowVisible(c.Look); return null;
    }
    private static bool Is(VisualElement row, Duty d) => StaffDutiesPlan.Same(Words(row, "text"), d.Name) && (d.About == "" || StaffDutiesPlan.Same(Words(row, "text-1"), d.About));
    private static string Words(VisualElement row, string name) => NowRule.Plain(row.Q(name, (string)null)?.TryCast<TextElement>()?.text ?? "");

    private static T Find<T>(VisualElement e, Func<VisualElement, T> of, int deep = 0) where T : class
    {
        if (e == null || deep > 24) return null; if (of(e) is { } hit) return hit;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Find(e.hierarchy[i], of, deep + 1) is { } o) return o; return null;
    }
    private static ScrollView Scroller(VisualElement root, float x) => Find<ScrollView>(root, e => e.TryCast<ScrollView>() is { } s && Math.Abs(s.worldBound.x - x) < 3f ? s : null);

    // ---- Delegation --------------------------------------------------------------------------------------------------------------------------

    private static bool Split(Delegation s, float now)
    {
        if (s.From == 0f) s.From = now;
        var tabs = s.Page?.Q(ListName, (string)null)?.TryCast<SIRadioGroup>(); var made = tabs?.m_radioButtons; int n = made?.Count ?? 0; if (n == 0) return now - s.From < Cap;
        // FM opens the tab with no area chosen and the page empty: the first one is pressed, as it would be by hand
        if (!s.Chose && now - s.From > 0.4f)
        {
            s.Chose = true; bool any = false; for (int i = 0; i < n; i++) any |= made[i].TryCast<SIRadioButton>()?.value == true;
            if (!any && s.Right.Q("NotSelected", (string)null) is { } none && none.areAncestorsAndSelfDisplayed && made[0].TryCast<SIRadioButton>() is { } first) { first.value = true; Say("no area was chosen: the first"); }
        }
        if (made[0].Pointer != s.First) { s.First = made[0].Pointer; foreach (var (v, _) in s.Tabs) v?.Dispose(); s.Tabs.Clear(); }
        bool busy = false;
        if (!_own && _areas.Count == n && Whole())
            for (int i = 0; i < n; i++)
            {
                if (made[i].Q("OlrDutySplit", (string)null) is not { } host || !(host.layout.width > 100f)) { busy = true; if (s.Tabs.Count <= i) break; continue; }
                if (s.Tabs.Count <= i) { var v = new ClubView("olr-duty-split", Part, _ => { }); host.Add(v.Root); s.Tabs.Add((v, "")); }
                var (you, staff) = StaffDutiesPlan.Split(_areas[i]); string key = $"{you} {staff} {host.layout.width:0} {Theme.Version}"; if (you + staff == 0) continue;
                if (s.Tabs[i].Key != key) { s.Tabs[i].View.Show(StaffDutiesPlan.Tab(_areas[i], host.layout.width)); s.Tabs[i] = (s.Tabs[i].View, key); }
                if (s.Tabs[i].View.Busy) busy |= !s.Tabs[i].View.Pump(PageMs);
            }
        return busy | Stack(s);
    }

    // The groups of the area in two columns, each under the one above it. FM lays each out; only its place is set
    private static bool Stack(Delegation s)
    {
        var group = s.Right.Q("OlrDutyGroups", (string)null)?.TryCast<SIRadioGroup>(); var made = group?.m_radioButtons; int n = made?.Count ?? 0; if (n == 0 || !(group.layout.width > 700f)) return false;
        float w = group.layout.width - 14f, cw = Mathf.Floor((w - StaffDutiesPlan.Gap) / 2); var highs = new float[n]; bool all = true;
        for (int i = 0; i < n; i++) { highs[i] = made[i].layout.height; all &= highs[i] > 30f; }
        string key = $"{made[0].Pointer} {w:0} " + string.Join(" ", highs.Select(h => h.ToString("0"))); if (!all) return true; if (key == s.Key) return false; s.Key = key;
        var (x, y, high) = StaffDutiesPlan.Stack(highs, 2, cw);
        for (int i = 0; i < n; i++) { var st = made[i].style; st.position = Position.Absolute; st.left = x[i]; st.top = y[i]; st.width = cw; st.marginRight = 0f; st.marginBottom = 0f; }
        if (made[0].hierarchy.parent is { } hold) hold.style.height = high; return true;
    }

    private static void Unstack(Delegation s)
    {
        var made = s.Right.Q("OlrDutyGroups", (string)null)?.TryCast<SIRadioGroup>()?.m_radioButtons; if (made == null) return;
        for (int i = 0; i < made.Count; i++) { var st = made[i].style; st.position = StyleKeyword.Null; st.left = st.top = st.width = st.marginRight = st.marginBottom = StyleKeyword.Null; if (i == 0 && made[i].hierarchy.parent is { } hold) hold.style.height = StyleKeyword.Null; }
    }
}
