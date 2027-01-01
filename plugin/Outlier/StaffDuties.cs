using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Staff > Responsibilities (owner 25 Dec 15:58, on 0.32: "overview is AWFUL and so unclear"; 16:03 "Build it as drawn":
// Fm Skin/screens/staff-responsibilities/v1). staffduties.py sets out FM's parts; this draws the Overview (StaffDutiesPlan) over FM's own, and in
// Delegation how each area is split and the groups in two columns without gaps.
//  * What is shown is what FM says of its own list of responsibilities. FM doesn't say to an ask left open that somebody else has one now (0.36: "Changes don't take
//    immediate affect", 43 in FM's header and 44 in ours), so after every click that can have changed something all of it is let go of and asked again (Refresh).
//    What was shown stays until the new answers are whole, and only what is different is drawn anew.
//  * The two tabs are kept as they are left (TabKeep), and the groups of an area come into sight once they stand in their places: "jumpy between windows" (0.36).
//  * Nothing is written to FM. Change opens FM's own list of who can take it, in FM's own row under the page; Undo to Confirm are FM's.
//  * Where FM doesn't say it in time its own page shows, until it is known. A row of FM's that isn't found (Change) only costs that Change:
//    until 0.35 FM's page came in place of ours for it, which read as "doesn't hold when a staff member is selected" (owner 25 Dec 22:25).
//  * [Views] StaffDuties. Log: "staffduties:".
internal static class StaffDuties
{
    private const string Part = "staffduties", ListName = "StaffResponsibilitiesRadioGroup";       // FM's name for its list at the left, in both tabs
    private const float Every = 0.1f, Cap = 5f, Quiet = 0.6f, Above = 16f;
    private const double PageMs = 2.0;

    private sealed class Overview { public VisualElement Room, Host, Fm; public ClubView View; public string Key = ""; public bool Busy, Fms; public float From, Away, Partial; public Dictionary<string, (Duty Duty, StaffDutiesPlan.Spot At)> Changes = new(); public Choice Open; }
    private sealed class Delegation { public VisualElement Right, Page, Scroll; public SIRadioGroup Areas, Groups; public float From, Away, Since; public string Key = ""; public int Area = -1, Count, Still; public IntPtr Head; public bool Dim; public readonly List<(ClubView View, string Key)> Tabs = new(); public IntPtr First; public bool Chose; }
    private sealed class Choice { public Duty Duty; public StaffDutiesPlan.Spot At; public string Who; public SIDropdown Menu; public VisualElement Row; public int Moved = -1, Look = -1; public float Looked; public bool Open; public float From; public (int Kind, int No) Was; public string How = ""; public readonly List<string> Seen = new(); }

    private static readonly List<Overview> Overs = new();
    private static readonly List<Delegation> Sides = new();
    // All that FM said at one time
    private sealed class Book
    {
        public ClubAsk Ask; public List<DutyArea> Areas = new(); public List<DutyPerson> Staff = new(); public bool Own; public bool? Waits; public float At;       // Waits: FM has changes that were not confirmed
        public readonly Dictionary<object, List<TypedValue>> Lists = new();      // the lists as they came, to know the same one when FM says it again
        public ClubAsk.Place Team;                                               // FM gives a job only beside a team and who is looking
        public bool Whole => Staff.Count > 0 && Staff.All(p => p.P.Is && p.P.Ref != null) && Areas.Any(x => x.All.Any()) && Areas.All(x => x.Name != "" && x.All.All(d => d.Name != "" && d.Can != null && (d.Who.Name == "" || d.Who.Ref != null)));
        public void End() { Ask?.End(); Ask = null; }
    }
    private static StaffDutiesPlan.Kept _kept = new();                              // what the page showed since it was opened
    private static Book _b, _n;                                                     // what is shown; what is being read to take its place
    private static List<DutyArea> _areas => _b?.Areas ?? None; private static List<DutyPerson> _staff => _b?.Staff ?? Nobody;
    private static readonly List<DutyArea> None = new(); private static readonly List<DutyPerson> Nobody = new();
    private static readonly HashSet<string> Lost = new();                            // whose row of FM's wasn't found: "See Delegation" in place of Change
    private static string _chosen = StaffDutiesPlan.Everyone;
    private static bool _own => _b?.Own == true;
    private static bool _held, _here, _released, _letGo;                            // the tabs are kept; the page is on screen; the mouse button came up; the answers are let go of, to be asked again
    private static int _version, _faults, _lines, _beat;
    private static (string Slot, string No, float At) _guess;                       // what was chosen in FM's list and is shown before FM says it
    private static float _tick, _pageAt, _said, _due, _twice, _thrice, _wait, _picked;                      // _picked: when a press only chose a person
    private static readonly Dictionary<(string, bool), float> Wide = new(); private static Label _ruler, _bold;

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
            // more room above the tabs and the counts, inside the page's own ground: above it, the ground under the page showed as a black strip (0.37)
            for (var a = frame; a != null; a = a.hierarchy.parent) if (a.name == "Card-frame") { for (int i = 0; i < a.hierarchy.childCount; i++) if (a.hierarchy[i].name == "Header") a.hierarchy[i].style.marginTop = Above; break; }
            if (_b != null && !Overs.Any(o => o.Room.panel != null) && !Sides.Any(s => s.Right.panel != null)) Leave();
            if (frame.name == "OlrDutyRight") { if (!Sides.Any(s => s.Right.Pointer == frame.Pointer)) { var s = new Delegation { Right = frame, Page = frame.hierarchy.parent, Scroll = frame.Q("OlrDutyScroll", (string)null) }; Sides.Add(s); Dimmed(s, true); if (frame.Q("NotSelected", (string)null) is { } none) none.style.opacity = 0f; } }
            else if (frame.Q("OlrDutyRoom", (string)null) is { } room && !Overs.Any(o => o.Room.Pointer == room.Pointer) && room.Q("OlrDutyPage", (string)null) is { } host && room.Q("OlrDutyFm", (string)null) is { } fm)
            {
                var o = new Overview { Room = room, Host = host, Fm = fm }; Overs.Add(o); Rulers(room);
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
        try { o.Fm.style.opacity = StyleKeyword.Null; o.Fm.style.translate = StyleKeyword.Null; o.Host.style.width = o.Host.style.height = 0f; } catch { }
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
        Free(); Overs.Clear(); Sides.Clear(); Leave();
    }

    // The lists are let go of. A page of ours that is brought back keeps what it shows until they are whole again, FM's comes after Cap (Show)
    private static void Leave()
    {
        if (_b?.Waits == true) Say("left with changes that were not confirmed");
        foreach (var o in Overs) { o.From = o.Partial = 0f; if (o.Open != null) Closed(o); }
        _said = _due = _twice = _thrice = _wait = _picked = 0f; _guess = default; _letGo = _released = false; _b?.End(); _n?.End(); _b = _n = null; _kept = new(); _chosen = StaffDutiesPlan.Everyone; StaffCard.Leave(); _pageAt = 0f; _version++;
        foreach (var l in new[] { _ruler, _bold }) try { l?.RemoveFromHierarchy(); } catch { }
        _ruler = _bold = null;
    }

    // The tabs are FM's again
    private static void Free() { if (!_held) return; _held = false; TabKeep.Release(); }

    private static bool Here(float now)
    {
        bool any = false;
        bool Old(VisualElement e, ref float away) { if (e.panel != null) { away = 0f; any = true; return false; } if (away == 0f) away = now; return now - away > 10f; }
        for (int i = Overs.Count - 1; i >= 0; i--) if (Old(Overs[i].Room, ref Overs[i].Away)) { Fms(Overs[i]); Overs.RemoveAt(i); }          // FM's page in its place, should FM bring it back
        for (int i = Sides.Count - 1; i >= 0; i--) if (Old(Sides[i].Right, ref Sides[i].Away)) { foreach (var (v, _) in Sides[i].Tabs) v?.Dispose(); try { Unstack(Sides[i]); } catch { } Sides.RemoveAt(i); }
        return any;
    }

    // Unity tells of a button that comes up in one frame only, and above 60 fps most frames are no beat: heard in those too (Probe.Between), used at the next beat
    internal static bool Listens => _here && !_released;
    internal static void Listen() { if (UnityEngine.InputSystem.Mouse.current is { } m && m.leftButton.wasReleasedThisFrame) _released = true; }

    internal static void Tick(float now)
    {
        if (Overs.Count + Sides.Count == 0) { _here = false; return; }
        try
        {
            _here = Overs.Any(o => o.Room.panel != null) || Sides.Any(s => s.Right.panel != null);
            if (!_here) { Free(); _released = false; }              // at once: FM may bring the page back at any moment, and a tab still beside the screen would stay there
            else { Listen(); if (_released) { _released = false; if (_b != null && now - _picked > 1f) Refresh(now); _picked = 0f; } }
            foreach (var s in Sides) if (s.Right.panel != null) Watch(s, now);
        }
        catch (Exception e) { Fault(e); }
        if (now < _tick) return;
        try { if (On) Look(now); else End(); }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now)
    {
        _tick = now + Every;
        if (!Here(now)) { if (_pageAt != 0f && now - _pageAt > 3f) Leave(); return; }
        _pageAt = now; bool busy = false;
        if (!_held) { _held = true; TabKeep.Hold(Overs.Select(o => o.Room).Concat(Sides.Select(s => s.Right)).First(e => e.panel != null), null); }
        busy |= Read(Overs.Select(o => o.Room).Concat(Sides.Select(s => s.Right)).First(e => e.panel != null), now);
        if ((_n ?? _b)?.Ask is { Empty: false } ask) { ask.Pump(Idle.ForPage()); busy = true; }
        foreach (var s in Sides) if (s.Right.panel != null) busy |= Split(s, now);
        foreach (var o in Overs) if (o.Room.panel != null) { if (o.Fms && _b?.Whole == true) Back(o); if (!o.Fms) busy |= Show(o, now); }
        busy |= StaffCard.Pump(no => _staff.FirstOrDefault(p => p.No == no)?.Job ?? "", now); if (busy) _tick = now;
    }

    // ---- what is asked -----------------------------------------------------------------------------------------------------------------------

    // The same list said again: nothing to read anew
    private static bool Again(Book b, object whose, List<TypedValue> rows)
    {
        if (b.Lists.TryGetValue(whose, out var was) && was.Count == rows.Count) { bool same = true; for (int i = 0; i < rows.Count && same; i++) try { same = was[i].Equals(rows[i]); } catch { same = false; } if (same) return true; }
        b.Lists[whose] = rows; return false;
    }

    private static readonly object Tabs = new(), People = new();
    // Something may be another's now: all of it is asked again, in a moment, when FM has taken the click in
    // The first time soon: where FM hadn't done it yet, the next ones find it
    private static void Refresh(float now) { _due = now + 0.04f; _twice = now + 0.3f; _thrice = now + 0.8f; }

    // The owner 26 Dec, on 0.38: "Change works but takes a split second to update - should be instant": who was chosen in FM's list has it on the page at once. FM is
    // asked as after any click, and what it says stands in the end (Take)
    private static void Guess(Duty d, TypedValue who, float now)
    {
        // the page isn't drawn again where FM says the same once more, so its button may be about the one of an earlier answer
        if (_b?.Ask is not { } a) return; Settle(_b); if (StaffDutiesPlan.Now(_areas, d) is not { } it) { Say($"\"{d.Name}\" is no longer among them: shown once FM says it"); return; } d = it;
        string no = StaffDutiesPlan.IdOf(ClubAsk.Record(who)); if (no == "" || no == d.No) return; var b = _b;
        void Now(DutyPerson p)
        {
            _wait = 0f; if (_b != b || d.No == no) return; StaffDutiesPlan.Give(d, p, b.Staff); _guess = (d.Slot, no, now); Lost.Clear(); _version++; _tick = 0f; Say($"\"{d.Name}\" shown as changed {(Time.realtimeSinceStartup - now) * 1000:0} ms after the choice");
        }
        if (_staff.FirstOrDefault(p => p.No == no) is { } one) { Now(one); return; }
        // one who had none: FM's list of the staff doesn't have them yet
        _wait = now + 0.3f; var made = new DutyPerson { No = no }; a.Named(who, "", made.P); a.Text(who, "JobString", j => made.Job = j, false, b.Team); a.Words(who, "Name", _ => { if (made.P.Is && made.P.Ref != null) Now(made); });
    }

    // True while something is on its way
    private static bool Read(VisualElement at, float now)
    {
        if (_b == null) { _b = Asked(at, now); return _b != null; }
        if (_b.Ask is { Count: > 12000 } && _due == 0f) _due = now;      // FM has said its lists many times over
        if (_n == null && !_letGo && _due != 0f && now >= _due && now >= _wait && _b.Whole && !Overs.Any(o => o.Open != null))
        {
            // FM works an answer out as an ask is opened, and not again while anybody has it open: let go of first, asked for two frames later
            _due = 0f; _b.End(); _letGo = true; _beat = Beat.Count + 2; return true;
        }
        if (_letGo) { if (Beat.Count < _beat) return true; if ((_n = Asked(at, now)) == null) return false; _letGo = false; return true; }
        if (_n == null) return false;
        bool cap = now - _n.At > 1f; if (cap && !_n.Own && _b.Own && _n.Ask.Empty && _n.Staff.Count > 0 && !_n.Areas.Any(x => x.All.Any())) { ByPerson(_n); return true; }
        if (_n.Whole && (_n.Ask.AllIn || cap))
        {
            // FM still says what was before the choice: asked again, and the choice stays on the page
            if (_guess.Slot != null) { Settle(_n); if (now - _guess.At < 1.2f && _n.Areas.SelectMany(x => x.All).FirstOrDefault(d => d.Slot == _guess.Slot) is { } g && g.No != _guess.No) { _n.End(); _n = null; _letGo = true; _beat = Beat.Count + 8; return true; } _guess = default; }
            Take(now); return true;
        }
        if (now - _n.At > 3f) { Say($"asked again, not all said in 3 s: {_n.Ask.Missing}"); _n.End(); _n = null; _letGo = true; _beat = Beat.Count + 60; }
        return _n != null;
    }

    // The new answers in the place of the old. Drawn again only if they say something else
    private static void Take(float now)
    {
        Settle(_b); Settle(_n); if (_b.Waits != _n.Waits) Say(_n.Waits == true ? "FM waits for Confirm" : "nothing waits for Confirm any more: confirmed, or undone"); string was = Says(_b), says = Says(_n); int you = You(_b), took = (int)((now - _n.At) * 1000);
        _b.End(); _b = _n; _n = null; if (_staff.FirstOrDefault(p => p.Key == _chosen) is { } p) Rows(p);
        if (was == says) { if (_twice != 0f) { _due = Math.Max(now, _twice); _twice = _thrice; _thrice = 0f; } return; }
        // FM may do it one by one (all of a group): until it says the same twice
        _twice = _thrice = 0f; _due = now + 0.4f; Lost.Clear(); _version++; Say($"changed: you had {you}, now {You(_b)} of {_areas.Sum(x => x.All.Count())}, known {took} ms after asking");
    }
    private static int You(Book b) => b.Areas.Sum(x => x.All.Count(d => d.You));
    private static string Says(Book b) => StaffDutiesPlan.Says(b.Areas, b.Staff);

    private static void Settle(Book b)
    {
        _kept.Take(b.Areas, b.Staff);
        // you are told by FM with each responsibility; the list of staff doesn't say
        var you = b.Areas.SelectMany(x => x.All).FirstOrDefault(d => d.You)?.Key; if (you != null) foreach (var p in b.Staff) if (p.Key == you) p.You = true;
    }

    private static Book Asked(VisualElement at, float now)
    {
        var session = Fm.Rewrap(Fm.Context(at, "teamsettings", out _, true)); if (session == null || !ClubOurs.Who(now)) return null;
        var b = new Book { At = now, Team = ClubOurs.Team == null ? null : ClubAsk.PlaceOf(null, ClubOurs.Team, null) };
        var a = b.Ask = new ClubAsk(Part) { Stays = true }; a.At = ClubAsk.PlaceIn(at); void New() { if (_b == b) _version++; }
        a.Ask(session, "CanRevert", v => b.Waits = ClubAsk.Yes(v), false);
        a.List(session, "responsibilitytablist", rows =>
        {
            if (Again(b, Tabs, rows)) return; var areas = new List<DutyArea>();
            foreach (var row in rows)
            {
                var area = new DutyArea(); areas.Add(area); a.Words(row, "ResponsibilityName", s => { area.Name = s; New(); });
                a.List(row, "ResponsibilityGroupList", groups =>
                {
                    if (Again(b, area, groups)) return; var all = new List<DutyGroup>();
                    foreach (var g in groups)
                    {
                        var into = new DutyGroup(); all.Add(into); a.Words(g, "ResponsibilityName", s => { into.Name = s; New(); });
                        a.List(g, "ResponsibilityList", duties => { if (Again(b, into, duties)) return; into.All = duties.Select(d => One(a, d, New)).ToList(); New(); }, most: 80);
                    }
                    area.Groups = all; New();
                }, most: 40);
            }
            b.Areas = areas; b.Own = false; New();
        }, most: 30);
        a.List(session, "responsibilitiesbystaff", rows =>
        {
            if (Again(b, People, rows)) return; var staff = new List<DutyPerson>();
            foreach (var row in rows)
            {
                var p = new DutyPerson { Tag = row }; staff.Add(p); a.Named(row, "StaffMemberInCharge", p.P, also: v => { p.No = StaffDutiesPlan.IdOf(ClubAsk.Record(v)); p.You = ClubOurs.IsYou(v); New(); });
                a.Text(row, "StaffMemberInCharge.JobString", s => { if (p.Job != s) { p.Job = s; New(); } }, false, b.Team); a.Num(row, "ResponsibilitiesAssignedToStaffCount", n => { p.Count = (int)n; New(); });
            }
            b.Staff = staff; New();
        }, most: 80);
        return b;
    }

    private static Duty One(ClubAsk a, TypedValue v, Action New)
    {
        var d = new Duty { Tag = v };
        // the club's name is a link inside these words, and Text would give the link's alone ("Roda JC Kerkrade" for seven of them, 0.35)
        a.Words(v, "ResponsibilityName", s => { d.Name = s; New(); }); a.Words(v, "ResponsibilityDescription", s => { d.About = s; New(); }, false);
        a.Ask(v, "StaffMemberInCharge.Name", n => { string raw = n.AsString() ?? ""; d.Who = new Named { Raw = raw, Name = ClubRead.Said(Fm.Text(raw)), Ref = d.Who.Ref }; New(); });
        a.Ask(v, "StaffMemberInCharge", n => { d.Who = new Named { Raw = d.Who.Raw, Name = d.Who.Name, Ref = n.Get() }; d.No = StaffDutiesPlan.IdOf(ClubAsk.Record(n)); New(); });
        a.Ask(v, "IsUserInControl", n => { d.You = ClubAsk.Yes(n); New(); });
        a.Ask(v, "CanHumanChange", n => { d.Can = ClubAsk.Yes(n); New(); });
        return d;
    }

    // What one of the staff has, in the order of FM's own list of it: where in it a row is that Change is pressed for
    private static void Rows(DutyPerson p)
    {
        if (p.Rows != null || p.Tag is not TypedValue row || _b?.Ask is not { } a) return; p.Rows = new();
        a.List(row, "ResponsibilityList", duties => p.Rows = duties.Select(v => { var d = new Duty(); a.Words(v, "ResponsibilityName", s => d.Name = s, false); a.Words(v, "ResponsibilityDescription", s => d.About = s, false); return d; }).ToList(), false, most: 200);
    }

    // FM gives an area's responsibilities only while it is the one chosen: then what each of the staff has, without the areas
    private static void ByPerson(Book b)
    {
        void New() { if (_b == b) _version++; } b.Own = true; Say("no responsibilities by area: asked by person"); var a = b.Ask; var one = new DutyArea { Name = "Responsibilities" };
        foreach (var p in b.Staff) if (p.Tag is TypedValue row)
        {
            var g = new DutyGroup(); one.Groups.Add(g); a.List(row, "ResponsibilityList", duties => { if (Again(b, g, duties)) return; g.All = duties.Select(d => One(a, d, New)).ToList(); New(); }, most: 200);
        }
        b.Areas = new() { one };
    }

    // ---- Overview ----------------------------------------------------------------------------------------------------------------------------

    private static bool Show(Overview o, float now)
    {
        if (o.Open != null) { Choosing(o, now); if (o.Fms) return false; }
        var size = o.Host.layout; float w = size.width, h = size.height; if (!(w > 900f) || !(h > 300f)) return true;
        if (o.From == 0f) o.From = now;
        string key = $"{_version} {_chosen} {w:0} {h:0} {Theme.Version}";
        if (key == o.Key) { if (o.Busy) o.Busy = !o.View.Pump(PageMs); return o.Busy || o.Open != null; }
        if (_b?.Whole != true)
        {
            if (_b?.Ask is { Empty: true } && !_own && _staff.Count > 0 && _staff.All(p => p.P.Is) && !_areas.Any(x => x.All.Any()) && now - _b.At > 1f) { ByPerson(_b); return true; }
            if (o.View == null || _said == 0f) { if (now - Math.Max(o.From, _b?.At ?? 0f) > Cap) { Say($"{_areas.Count} areas, {_areas.Sum(x => x.All.Count())} responsibilities, {_staff.Count} staff after {Cap:0} s, not all said" + (_b?.Ask == null ? "; no session" : $"; not answered: {_b.Ask.Missing}") + ": FM's page"); Fms(o); } return true; }
            // FM says something of it anew: what is shown stays until it is whole again
            if (o.Partial == 0f) o.Partial = now; if (now - o.Partial < Quiet) return true;
        }
        o.Partial = 0f;
        if (_said == 0f) { _said = now; Say($"{_areas.Count} areas, {_areas.Sum(x => x.All.Count())} responsibilities (you {_areas.Sum(x => x.All.Count(d => d.You))}), {_staff.Count} staff with {_staff.Sum(p => p.Count)}, known after {(now - _b.At) * 1000:0} ms{(_b.Waits == true ? "; changes of an earlier visit wait for Confirm" : "")}"); Say($"you have of {StaffDutiesPlan.Mine(_areas, 4)}"); }
        o.Key = key; o.Changes = new();
        if (o.View == null) { o.View = new ClubView("olr-duties", Part, act => Pressed(o, act)); o.Host.Add(o.View.Root); }
        Rulers(o.Room); Settle(_b); var you = _areas.SelectMany(x => x.All).FirstOrDefault(d => d.You)?.Key;
        o.View.Show(StaffDutiesPlan.Page(new() { Areas = _areas, Staff = _staff, Chosen = _own && _chosen == StaffDutiesPlan.Everyone ? you ?? "" : _chosen, Lost = Lost, Measured = Measured, Kept = _kept, Card = p => { var c = StaffCard.Of(p, _areas, Time.realtimeSinceStartup); if (c == null) _tick = 0f; return c; }, Bare = p => StaffCard.Bare(p.No) }, w, h, o.Changes));
        o.Busy = !o.View.Pump(PageMs); return o.Busy;
    }

    // How wide FM draws the words, all in one line at size 14: a name counted as two lines that is one leaves a hole under it (0.36). Two labels out of sight, in the
    // page from the start: one has FM's letters only a frame after it was put there
    private static void Rulers(VisualElement at)
    {
        if (_ruler?.panel != null) return; Wide.Clear();
        Label Made(bool bold) { var l = KeyFindings.Lbl(at, "", 14, Color.clear, bold); l.name = "olr-duty-ruler"; l.pickingMode = PickingMode.Ignore; var st = l.style; st.position = Position.Absolute; st.visibility = Visibility.Hidden; st.whiteSpace = WhiteSpace.NoWrap; return l; }
        _ruler = Made(false); _bold = Made(true);
    }

    private static float Measured(string words, bool bold)
    {
        if (Wide.TryGetValue((words, bold), out float w)) return w; if (_ruler?.panel == null || !(_ruler.layout.width >= 0f)) return float.NaN;
        try { w = (bold ? _bold : _ruler).MeasureTextSize(words, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; } catch { w = float.NaN; }
        return Wide[(words, bold)] = w;
    }

    private static void Pressed(Overview o, string act)
    {
        if (act.StartsWith("sel:")) { _picked = Time.realtimeSinceStartup; _chosen = act.Substring(4); _tick = 0f; if (_staff.FirstOrDefault(p => p.Key == _chosen) is { } p) Rows(p); return; }
        if (o.Open != null || _said == 0f || !o.Changes.TryGetValue(act, out var c)) return;
        o.Open = new Choice { Duty = c.Duty, At = c.At, Who = c.Duty.Key, From = Time.realtimeSinceStartup, Moved = -1 }; _tick = 0f;
    }

    private static void Closed(Overview o) { if (o.Open != null) Refresh(Time.realtimeSinceStartup); o.Open = null; try { o.Fm.style.translate = StyleKeyword.Null; } catch { } }

    // Change: FM's own page under ours is turned to who has it, its row found, and the list in that row opened under our button
    private static void Choosing(Overview o, float now)
    {
        var c = o.Open;
        if (c.Open)
        {
            // the row is still about it: FM may fill it with another as soon as this one has gone to somebody else
            if (c.Menu.panel != null && c.Menu.SelectedValue is { } to && ClubAsk.Record(to) is { Kind: >= 0 } it && it != c.Was && Is(c.Row, c.Duty)) { c.Was = it; Guess(c.Duty, to, now); }
            if (now - c.From > 0.3f && (c.Menu.panel == null || !c.Menu.IsOpen)) Closed(o); return;
        }
        if (c.Moved >= 0) { if (c.Menu.panel == null) { Closed(o); return; } if (FmMenu.Free(ref c.Moved)) { if (!Is(c.Row, c.Duty)) { c.Moved = -1; c.Menu = null; return; } c.Was = ClubAsk.Record(c.Menu.SelectedValue); c.Menu.ShowDropdown(); c.Open = true; c.From = now; Say($"FM's list for \"{c.Duty.Name}\""); } return; }
        if (now - c.From > 3f)
        {
            Say($"no row of FM's for \"{c.Duty.Name}\", {c.How}; its last ones say: {string.Join(" | ", c.Seen)}"); Lost.Add(c.Duty.Name); _version++; Closed(o); return;
        }
        int at = _staff.FindIndex(p => p.Key == c.Who), fms = _staff.Count(p => p.Tag != null); var group = o.Fm.Q(ListName, (string)null)?.TryCast<SIRadioGroup>(); var made = group?.m_radioButtons; if (at < 0 || made == null || at >= fms || made.Count != fms) { c.How = $"person {at} of {fms}, {made?.Count ?? -1} in FM's list"; return; }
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
        var tabs = s.Areas; var made = tabs?.m_radioButtons; int n = made?.Count ?? 0; if (n == 0) return now - s.From < Cap;
        // FM opens the tab with no area chosen and the page empty: the first one is pressed, as it would be by hand
        if (!s.Chose && now - s.From > 0.4f)
        {
            s.Chose = true; bool any = false; for (int i = 0; i < n; i++) any |= made[i].TryCast<SIRadioButton>()?.value == true;
            if (!any && s.Right.Q("NotSelected", (string)null) is { } none && none.areAncestorsAndSelfDisplayed && made[0].TryCast<SIRadioButton>() is { } first) { first.value = true; Say("no area was chosen: the first"); }
            if (s.Right.Q("NotSelected", (string)null) is { } note) note.style.opacity = StyleKeyword.Null;
        }
        if (made[0].Pointer != s.First) { s.First = made[0].Pointer; foreach (var (v, _) in s.Tabs) v?.Dispose(); s.Tabs.Clear(); }
        bool busy = false;
        if (!_own && _areas.Count == n && _b?.Whole == true)
            for (int i = 0; i < n; i++)
            {
                if (made[i].Q("OlrDutySplit", (string)null) is not { } host || !(host.layout.width > 100f)) { busy = true; if (s.Tabs.Count <= i) break; continue; }
                if (s.Tabs.Count <= i) { var v = new ClubView("olr-duty-split", Part, _ => { }); host.Add(v.Root); s.Tabs.Add((v, "")); }
                if (i == 1 && n == 9) Staffed(made[i], true);
                var (you, staff) = StaffDutiesPlan.Split(_areas[i]); string key = $"{you} {staff} {host.layout.width:0} {Theme.Version}"; if (you + staff == 0) continue;
                if (s.Tabs[i].Key != key) { s.Tabs[i].View.Show(StaffDutiesPlan.Tab(_areas[i], host.layout.width)); s.Tabs[i] = (s.Tabs[i].View, key); }
                if (s.Tabs[i].View.Busy) busy |= !s.Tabs[i].View.Pump(PageMs);
            }
        return busy | Stack(s);
    }

    // The area Staff has the person of FM's hover icons for its icon: FM's icon for staff in its place, as in Overview. FM's stays, unseen, for FM goes on setting it
    private static readonly List<object> _paints = new();
    private static void Staffed(VisualElement tab, bool yes)
    {
        if (tab?.Q("TabIcon", (string)null) is not { } icon || icon.hierarchy.parent is not { } row) return; var ours = row.Q("olr-duty-staff", (string)null);
        if (!yes) { ours?.RemoveFromHierarchy(); icon.style.display = StyleKeyword.Null; return; }
        float w = icon.layout.width, h = icon.layout.height; if (ours != null || !(w > 4f) || !(h > 4f)) return;
        ours = new VisualElement { name = "olr-duty-staff", pickingMode = PickingMode.Ignore }; KeyFindings.Paint(ours, (p, box) => { var pen = new ClubView.Pen(p); StaffDutiesPlan.People(pen, box.width); pen.End(); }, _paints); var st = ours.style; st.width = w; st.height = h; st.marginRight = 10f; st.flexShrink = 0f;
        row.Insert(row.IndexOf(icon), ours); icon.style.display = DisplayStyle.None;
    }

    // Every beat: another area, or its groups made anew. They are out of sight until each stands in its place with its words in
    private static void Watch(Delegation s, float now)
    {
        if (s.Areas?.panel == null) s.Areas = s.Page?.Q(ListName, (string)null)?.TryCast<SIRadioGroup>();
        if (s.Groups?.panel == null) s.Groups = s.Right.Q("OlrDutyGroups", (string)null)?.TryCast<SIRadioGroup>();
        var areas = s.Areas?.m_radioButtons; var made = s.Groups?.m_radioButtons; int n = made?.Count ?? 0, area = -1; var head = n > 0 ? made[0].Pointer : IntPtr.Zero;
        for (int i = 0; areas != null && i < areas.Count && area < 0; i++) if (areas[i].TryCast<SIRadioButton>()?.value == true) area = i;
        if (area != s.Area || head != s.Head || n != s.Count)
        {
            if (area != s.Area && s.Scroll?.TryCast<ScrollView>() is { } view) view.scrollOffset = Vector2.zero;
            s.Area = area; s.Head = head; s.Count = n; s.Since = now; s.Still = 0; Dimmed(s, true);
        }
        if (!s.Dim || n == 0 && now - s.Since > 2f) return; _tick = 0f;
        s.Still = !Stack(s) && s.Key != "" && Filled(s) ? s.Still + 1 : 0; if (s.Still >= 2 || n > 0 && now - s.Since > 0.8f) Dimmed(s, false);
    }

    private static void Dimmed(Delegation s, bool yes) { s.Dim = yes; if (s.Scroll != null) s.Scroll.style.opacity = yes ? 0f : StyleKeyword.Null; }

    // The groups on the page are those of the area chosen, and the rows that are made have their words
    private static bool Filled(Delegation s)
    {
        var made = s.Groups.m_radioButtons; var of = !_own && s.Area >= 0 && s.Area < _areas.Count && s.Areas.m_radioButtons.Count == _areas.Count ? _areas[s.Area].Groups : null; if (of != null && of.Count != made.Count) return false;
        for (int i = 0; i < made.Count; i++)
        {
            string name = Words(made[i], "ResponsibilityGroupName"); if (name == "" || of != null && !StaffDutiesPlan.Same(name, of[i].Name)) return false;
            if (i < 2 && made[i].Q("RespNameText", (string)null) is var row && string.IsNullOrEmpty(row?.TryCast<TextElement>()?.text)) return false;       // (at the head of each column)
        }
        return made.Count > 0;
    }

    // The groups of the area in two columns, each under the one above it. FM lays each out; only its place is set
    private static bool Stack(Delegation s)
    {
        var group = s.Groups; var made = group?.m_radioButtons; int n = made?.Count ?? 0; if (n == 0 || !(group.layout.width > 700f)) return false;
        float w = group.layout.width - 14f, cw = Mathf.Floor((w - StaffDutiesPlan.Gap) / 2); var highs = new float[n]; bool all = true;
        for (int i = 0; i < n; i++) { highs[i] = made[i].layout.height; all &= highs[i] > 30f; }
        string key = $"{made[0].Pointer} {w:0} " + string.Join(" ", highs.Select(h => h.ToString("0"))); if (!all) return true; if (key == s.Key) return false; s.Key = key;
        var (x, y, high) = StaffDutiesPlan.Stack(highs, 2, cw);
        for (int i = 0; i < n; i++) { var st = made[i].style; st.position = Position.Absolute; st.left = x[i]; st.top = y[i]; st.width = cw; st.marginRight = 0f; st.marginBottom = 0f; }
        if (made[0].hierarchy.parent is { } hold) hold.style.height = high; return true;
    }

    private static void Unstack(Delegation s)
    {
        if (s.Areas?.m_radioButtons is { Count: 9 } tabs) Staffed(tabs[1], false);
        Dimmed(s, false); if (s.Right.Q("NotSelected", (string)null) is { } note) note.style.opacity = StyleKeyword.Null;
        var made = s.Right.Q("OlrDutyGroups", (string)null)?.TryCast<SIRadioGroup>()?.m_radioButtons; if (made == null) return;
        for (int i = 0; i < made.Count; i++) { var st = made[i].style; st.position = StyleKeyword.Null; st.left = st.top = st.width = st.marginRight = st.marginBottom = StyleKeyword.Null; if (i == 0 && made[i].hierarchy.parent is { } hold) hold.style.height = StyleKeyword.Null; }
    }
}
