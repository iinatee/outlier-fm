using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// For the build after 0.18 (owner 23 Dec 18:43 and 19:10, MatchDayFacts.cs): Team News, Team Talk, the tunnel interview, the line-up and
// league table cards before kick-off and the box "Proceed to match?" as pages of Outlier's. MatchDayPlan and MatchCardsPlan say what goes
// where; here is what FM is asked, what is pressed, and FM's own page behind it.
//
//  * FM opens each as a panel of its own (seen in the click trail of 0.17's session, 23 Dec 18:41): TeamSelectionInfoDialog, then with the
//    match loaded TeamNewsPanel, TeamTalkPanel, TunnelInterviewPanel, TeamLineupPanel twice, PreMatchLeagueTablePanel, OverviewHeader.
//    The two cards stand for 6 s each, by FM's clock.
//  * FM's own part of the panel is not taken away but made invisible: its lists stay laid out, for every choice is made by pressing FM's
//    own button. What FM did is read back; where a button isn't found or nothing comes of it, FM's page is shown at once.
//    Whether FM took a press is told by FM's page itself (Echo): it lives on behind ours. 0.19.0 went by its own asks alone, made on
//    Team News for a talk FM makes anew as the page opens: the talk was given, nothing of it was heard, and the page left after 2.5 s
//    (owner 23 Dec 22:34: "Team talk is unreactive then disappears").
//  * Ours lies over all of FM's page, never under it: FM's elements that hold the page are seen and take the mouse even where all in them
//    is hidden, so nothing on Team News and the interview could be pressed or pointed at in 0.19.0.
//  * One reading serves them all: begun with the first of them, let go a few seconds after the last, or as the match begins. While the
//    match is on nothing of this runs.
//  * Too little room, a fault, no answers: FM's page. A competition with a broadcast look of its own in FM keeps that on both cards.
//  * The team talk and the interviews (MatchGridTalk.cs; the owner 24 Dec 18:44: "need to flow smoother, and feel nicer to interact with"): their panels stand from the
//    first frame on, with all that is known by then; an answer lights in the frame it is pressed in, on the elements that are there, whatever is being read just
//    then; FM's page is looked at every 0.03 s after a press, not every 0.1 s, and only what says something else is drawn again. In 0.23.0 a press showed after 0.18
//    to 0.4 s, and then all of the page changed from one frame to the next.
//  * A press conference is an interview with a room round it: the same session of FM's, read, pressed and followed the same way. What only it has: MatchDayRoom.cs.
//  * A talk with a player, his agent or the team is one too: MatchDayMeet.cs. How these and a press conference come onto the screen: MatchDayOpen.cs.
// [Views] MatchDayPages, MatchDayCards, PressConference, PlayerTalks, TeamMeetings, AgentWindow. Log: "matchday:".
internal static partial class MatchDay
{
    private const string Part = "matchday";
    private const string Post = "PostMatchTunnelInterviewPanel";               // after the match: FM has closed it by then, what is known of it was kept (MatchBreak.Kept)
    private const int News = MatchDayPlan.News, Talk = MatchDayPlan.Talk, Interview = MatchDayPlan.Interview, LineUp = 3, Table = 4, Box = 5, Instant = 6, Gaps = 7;
    private const float FirstAt = 0.35f, CardAt = 0.25f, GiveUp = 2.5f, RoomBy = 1.5f, Cap = 1.5f, Pause = 0.1f, Quick = 0.034f, Rest = 8f, FadeIn = 0.13f, Look = 0.25f;
    private static readonly Dictionary<string, int> Panels = new(StringComparer.Ordinal)
    {
        ["TeamNewsPanel"] = News, ["TeamTalkPanel"] = Talk, ["TunnelInterviewPanel"] = Interview, [Post] = Interview, ["TeamLineupPanel"] = LineUp, ["PreMatchLeagueTablePanel"] = Table, ["TeamSelectionInfoDialog"] = Box, ["InstantResultPanel"] = Instant,
        ["PressConferenceDynamicCard"] = Interview, ["PressConferenceSingleQuestionDynamicCard"] = Interview, ["PressConferenceCard"] = Interview,
        ["PlayerAndAgentMeetingDynamicCard"] = Interview, ["TeamSpeakToDynamicCard"] = Interview, ["AgentChatCard"] = Interview, ["QuickChatDynamicCard"] = Interview,
    };
    private static readonly string[] Called = { "Team News", "Team Talk", "Tunnel Interview", "line-up card", "league table card", "box before the match", "Instant Result", "Team Selection" };

    // A list of FM's that is given again as things change: what was asked about the old one is let go
    private sealed class Nest
    {
        public ClubAsk A; private int _before;
        public int Version => _before + (A?.Version ?? 0);
        public ClubAsk New(ClubAsk.Place at) { _before = Version + 1; A?.End(); return A = new ClubAsk(Part) { At = at }; }
        public void End() { A?.End(); }
    }

    private sealed class SideOf
    {
        public TypedValue Team, Tactic; public ClubAsk.Place At, Subs;
        public string Place = "", Scorer = "", Goals = "", Best = "", Mark = "";
        public readonly List<Game> Games = new();
        public readonly List<(string Text, string Hint)> Notes = new();
        public readonly List<(Named P, string Short)> Hurt = new();
        public readonly List<DayMan> Eleven = new(), Bench = new();
        public bool ElevenIn, BenchIn;
    }
    private sealed class Told { public Named Who = new(); public string Head = "", Words = ""; public bool Can; public string Said => Words != "" ? Words : Head; }
    private sealed class Foe { public Named P = new(); public readonly string[] Said = { "", "", "", "" }; public readonly int[] Set = { -1, -1, -1, -1 }; public bool Any => Said.Any(s => s != ""); }
    // a man as FM lists him for the talk
    private sealed class Heard { public DayMan M; public bool Off, Hurt; public double Mark = double.NaN, On = double.NaN, Went = double.NaN; public string Took = ""; public int Level = -1; }

    // What FM has to say at one time: who asks and what, and all that can be answered
    private sealed class Spoken
    {
        public readonly Named Asker = new(); public string Paper = "", Took = "", Question = "", MoreName = ""; public (string Said, bool You)[] Lines = Array.Empty<(string, bool)>(); public int Level = -1, Asked, Of; public bool Done, Finished; public bool? ByAgent;
        public List<Say> Opts = new(), Reqs = new(), Exits = new(), Mores = new();
        public IEnumerable<Say> All => Opts.Concat(Reqs).Concat(Mores).Concat(Exits);
        public string Count => $"{Opts.Count}+{Reqs.Count}+{Exits.Count}+{Mores.Count} to say";
    }

    private sealed class Reading
    {
        public readonly DayFacts F = new();
        public RoomFacts Room; public MeetRead Meet; public readonly RoomRead Around = new();      // a press conference: what stands round it (MatchDayRoom.cs)
        public readonly ClubAsk A = new(Part);
        public readonly Nest Advised = new(), Orders = new(), Foes = new(), Theirs = new(), Men = new(), Chosen = new(), Opt = new(), Req = new(), Exit = new(), More = new(), Bubbles = new(), To = new(), Crowd = new(), Wanted = new();
        public Nest[] Nests => new[] { Advised, Orders, Foes, Theirs, Men, Chosen, Opt, Req, Exit, More, Bubbles, To, Crowd, Wanted };
        public TypedValue Match, Ours, Comp;
        public readonly SideOf[] Side = { new(), new() };       // home, away
        public bool? OursHome;
        public bool Sides, Final, Over, Boxed;
        public bool After; public readonly Named Host = new(), Guest = new();      // the interview after the match, and whose match FM says it was
        public float From;
        public readonly List<Game> Met = new();
        public readonly List<Told> Events = new();
        // what is set against them, once by the match's tactic and once by the team's; Coming: read once more, shown when all of it is in
        public readonly List<Foe>[] Against = { new(), new() }, Coming = new List<Foe>[2]; public float OrdersAt = -1f, OrdersEnd, OrdersFrom; public bool OrdersNext;
        // the box: ours, the other side, and whether the eleven and the bench have come
        public readonly DaySide Own = new(), Opp = new(); public bool PickedIn;
        public bool Early = true, Late, Timed; public readonly double[] Goals = { double.NaN, double.NaN }; public double Minute;   // the talk: before the match, after it, or neither (at a break; Timed: FM has said which), and the goals so far
        // what is said: for whom it is read, and FM's lists of it
        public int Speaks = -1;
        public readonly List<Heard> Heard = new(); public List<string> Picked = new(); public bool MenIn;
        public bool Filled;                                     // a page has been drawn with all of it: the next one starts from there
        public string Chose = ""; public List<Say> Kept;        // what you said, and what there was to say then
        public float Again = -1f;                               // since when what is said is being read once more: the page keeps what it shows until that is in
        public Spoken Now = new(), Was = new();                 // Was: what stood there until then
        public int Version => A.Version + Nests.Sum(n => n.Version);
        public bool Empty => A.Empty && Nests.All(n => n.A == null || n.A.Empty);
        public bool AllIn => new[] { Men, Opt, Req, Bubbles, To }.All(n => n.A == null || n.A.AllIn);
        public bool Settled(float now, bool enough) { bool all = A.Settled(now, enough, Cap); foreach (var n in Nests) if (n.A != null) all &= n.A.Settled(now, enough, Cap); return all; }
        public void Pump() { foreach (var a in Nests.Select(n => n.A).Prepend(A)) if (a is { Empty: false }) a.Pump(Idle.ForPage()); }
        public void End() { if (Over) return; Over = true; A.End(); foreach (var n in Nests) n.End(); }
        public string Missing => string.Join(" ", Nests.Select(n => n.A?.Missing).Prepend(A.Missing).Where(s => !string.IsNullOrEmpty(s) && s != "none"));
    }

    private sealed class Press { public string Path = "", Text = "", Parent = "", Before = ""; public int Item = -1, Tries, Turns; public bool Sent, Opened; public float From, Next; }

    private sealed class Page
    {
        public VisualElement Panel, Host, Bar, Behind; public readonly List<VisualElement> Fm = new();
        public ClubView View; public int Which; public bool Home = true, Shown, Known, After, Room, Framed, Light;      // Framed: its panels stand; Light: what was pressed is to be seen at once
        public float From, W, H, Top, K = 1, NextLook, DrawnAt, Up = -1f, GroupTill, TurnTill; public double FadeFrom = -1; public int Built = -1, Asked;
        public Press Do; public TextElement Title; public float TitleAt;
        public readonly List<TextElement> Texts = new(); public int Said, Turns, Reads; public float EchoAt, BusyTill, WalkAt, TurnedAt = -1f; public bool Own;      // what FM's page behind says (Echo)
        public bool Card => Which is LineUp or Table;
        public bool Speaks => Which is Talk or Interview;
        public MeetKind? Meet; public bool Window => Meet is MeetKind.Agent or MeetKind.Chat; public Vector2 At = new(float.MinValue, 0); public bool Shutting; public bool Held; public VisualElement Root; public float ShownAt, PressedAt = -10, StandAt, StoodAt = -1, LeaveAt = -1; public int LeaveStep; public bool Under; public bool Took, Loose, ComesIn, Inked, Soon, Away;        // a talk with players (MatchDayMeet.cs); Window: over what was open, and where it stands
        public bool Boxed => Which is Box or Instant;                          // our side and the next fixture's, before there is a match
        public TeamGaps Gaps; public BarRead Bared; public string Plan = ""; public int MenuAt = -1; public bool MenuOpen; public float MenuFrom; public SIDropdown Menu;
    }

    private static Page _p;
    private static Reading _r, _box;
    private static readonly HashSet<string> Did = new();      // the staff's advice taken for this match
    private static VisualElement _over;                       // FM's opposition instructions, open over ours
    private static VisualElement _left;                        // a panel left to FM
    private static (List<DayMan> Eleven, List<DayMan> Bench)? _heard;                     // those of yours who heard the talk after the match, for the interview that follows it
    private static bool _broken; private static int _faults, _notes, _cards;
    private static float _goneAt, _lastPress = -10; private static bool _brisk;          // _brisk: he answers one after the other (QuickRule)

    private static void Note(string s) { if (_notes++ < 400) Out.Line($"{Part}: {s}"); }

    // A page of Outlier's is up: what serves pictures, hover icons and tooltips runs then in a match too (Probe)
    internal static bool Up => _p != null;
    internal static bool Talks => _p is { Which: Talk, Host: not null };
    private static string Name(Page p) => p.Meet is { } kind ? Titled(kind) : p.Room ? "Press Conference" : Called[p.Which];
    private static bool Wanted(int which) => !_broken && !Settings.PartOff(Part) && Settings.On(which is LineUp or Table ? "MatchDayCards" : "MatchDayPages");

    // Fade's hook for every panel FM opens. True: its opening is seen to here.
    public static bool Opened(VisualElement panel)
    {
        string name = panel?.name;
        if (name == null) return false;
        if (name == "OverviewHeader") { Kickoff(); return false; }
        if (Wanted(Gaps)) TeamGaps.Opened(name, Time.realtimeSinceStartup);
        if (_p is { Which: News } && name.Contains("OppositionInstructions")) { _over = panel; return false; }
        if (!Panels.TryGetValue(name, out int which) || !(Meets.TryGetValue(name, out var kind) ? MeetWanted(kind) || kind == MeetKind.Chat && MeetWanted(MeetKind.Agent) : name.StartsWith("PressConference") ? RoomWanted : Wanted(which))) return false;
        bool meets = Meets.ContainsKey(name), room = meets || name.StartsWith("PressConference"); if (room && _p is { Room: true, Host: { panel: not null }, Away: false } on && on.Panel.Pointer == panel.Pointer) return true;      // FM only says again that it is there
        Close(); if (_shut is { } gone && gone.Panel.Pointer == panel.Pointer) Shown();
        if (which == News || name == Post || room || _r is { Room: not null }) { _r?.End(); _r = null; _cards = 0; }        // another match, or the same one again after a change: read anew
        if (which == News) { MatchBreak.Drop(); _heard = null; }
        _left = null;
        var p = _p = new Page { Panel = panel, Which = which, After = name == Post, Room = room, Meet = meets ? kind : null, From = Time.realtimeSinceStartup };
        // out of sight before its first layout
        Hide(p); if (which == Box) TeamGaps.Again(p.From);
        if (room) Covered(p);
        return p.Held || p.Fm.Count > 0;
    }

    // The match is on: nothing is asked from here on
    private static void Kickoff() { Close(); _r?.End(); _box?.End(); _r = _box = null; _heard = null; Did.Clear(); MatchBreak.Drop(); TeamGaps.Forget(); }
    public static void NewSave() { MatchRooms.NewSave(); Kickoff(); Gone(); Left(); Shown(); _left = null; }

    // FM's own part of the panel: everything beside its top bar
    private static void Hide(Page p)
    {
        try
        {
            if (p.Window) { for (int i = 0; i < p.Panel.hierarchy.childCount; i++) if (p.Panel.hierarchy[i] is { } e && e.name is not ("olr-match-day" or "olr-match-day-behind")) p.Fm.Add(e); }
            else if (p.Room) Bare(p);
            else if (p.Boxed) { if (p.Panel.Q("notifications-modal-dialog-quit-without-saving", (string)null) is { } d) p.Fm.Add(d); }
            else if (p.Which == Talk) { if (p.Panel.Q("BindingRoot_TeamTalkPanel", (string)null) is { } b) p.Fm.Add(b); }
            else if (p.Panel.Q("SIVisible_NotShowPhonePanels", (string)null) is { } bar && bar.hierarchy.parent is { } all)
            {
                p.Bar = bar;
                for (int i = 0; i < all.hierarchy.childCount; i++) if (all.hierarchy[i] is { } e && e.Pointer != bar.Pointer) p.Fm.Add(e);
            }
        }
        catch { }
        foreach (var e in p.Fm) e.style.visibility = Visibility.Hidden;
    }

    private static void Close()
    {
        if (_p is not { } p) return; p.ComesIn = false;
        if (p is { Which: Talk, Shown: true } && _r is { Late: true } r) _heard = (r.F.Us.Eleven.ToList(), r.F.Us.Bench.ToList());
        Carry(p); bool stays = Stays(p); _windowed = p.Window; _p = null; _over = null; _goneAt = Time.realtimeSinceStartup;
        if (!stays) { try { p.View?.Dispose(); } catch { } try { p.Behind?.RemoveFromHierarchy(); p.Host?.RemoveFromHierarchy(); } catch { } }
        foreach (var e in p.Fm) try { e.style.visibility = StyleKeyword.Null; if (p.Boxed) e.style.translate = StyleKeyword.Null; } catch { }
        if (p.Room) Barred(p);
        p.Gaps?.End(); if (p.Boxed || p.Which == Gaps) { _box?.End(); _box = null; }
    }

    private static void Leave(string why)
    {
        string name = _p == null ? Called[0] : Name(_p); _left = _p?.Panel; if (_p is { Window: true, Held: true } own) Fade.Paced(own.Panel, OpeningRule.FadeIn);      // FM's own comes in as it did
        Close();
        Note($"{name}: {why}: FM's own shown");
    }

    public static void Tick(float now)
    {
        MatchBreak.Ground(now); TeamGaps.Reading(now); Gives(now); Away(now);
        if (_p is { Room: false, Meet: null, Which: News or Talk or Interview } w && _r is { } t) MatchTunnel.Want(t.F.Home.H, t.F.Ground, t.F.Time, w.After, now); MatchTunnel.Tick(now);
        if (_p is { } hall && Hall(hall) && _r is { } of) MatchRooms.Want(hall.Meet != null, of.F.Us.H, now); MatchRooms.Tick(now);
        MatchGround.FromTunnel(_p is { Shown: true, After: false, Room: false, Meet: null, Host: not null, FadeFrom: < 0, Which: News or Talk or Interview } o && _r is { Over: false } ? o.Panel.panel?.visualTree : null, now);
        if (_p == null && _r == null) return;
        try
        {
            if (_p == null) { if (now - _goneAt > Rest) { if (_r.After && _r.Room == null) MatchBreak.Drop(); _r.End(); _r = null; } return; }
            Live(_p, now);
        }
        catch (Exception e)
        {
            // a fault costs the page it came on; the third in a row, all of them for the session
            _broken = ++_faults >= ClubStage.MaxFaults;
            try { Leave($"{(_broken ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); } catch { }
            _r?.End(); _r = null;
        }
    }

    internal static bool Moving => _going != null || _p is { FadeFrom: >= 0 } && Fade.Enabled;
    // A talk in a window is on the screen or on its way off it: nothing that can wait is done now (PageKeep)
    internal static bool InTalk => _going is { Window: true } || _staying != null || _p is { Window: true } || Time.realtimeSinceStartup - _goneAt < 0.6f && _windowed;
    private static bool _windowed;
    internal static void Between() { Goes(); if (_p is { FadeFrom: >= 0, Host: not null } p && Fade.Enabled) Seen(p, Mathf.Clamp01((float)((Beat.Clock - p.FadeFrom) / (p.ComesIn ? OpeningRule.Comes : FadeIn)))); }      // its end is for the next beat

    private static void Live(Page p, float now)
    {
        if (p.Panel.panel == null) { if (now - p.From > 0.6f || p.Shown) Close(); return; }
        if (p.Away) return;
        if (p.Room && p.Fm.Count == 0) { Hide(p); if (p.Fm.Count == 0) { if (now - p.From > RoomBy) Leave("FM's part of it was not found"); return; } }        // FM makes it a moment after the panel
        if (p.View == null && !Mount(p, now)) return;
        if (p.Room) Named(p, now); if (p.Window) Centred(p);
        if (now >= p.NextLook)
        {
            p.NextLook = now + (p.Shown ? Look : 0.05f);
            if (!Room(p)) return;
            if (p.Card && !Plain(p, now)) return;
            if (p.Which == Talk && _r is { Over: false }) Groups(p, _r);
            if (p.Which == Talk) Titled(p, now);
            // FM opens its opposition instructions a little below its bar: ours would show above them. Back from there they may be others
            if (p.Which == News && _over != null)
            {
                bool there = _over.panel != null && _over.areAncestorsAndSelfDisplayed; p.Host.style.visibility = there ? Visibility.Hidden : StyleKeyword.Null;
                if (!there) { _over = null; if (_r is { Over: false, Sides: true } q) { q.OrdersAt = now; q.OrdersEnd = 0; } }
            }
        }
        if (p.Which == Gaps) { Gap(p, now); return; }
        if (p.Which == Instant) Planned(p, now);
        var r = p.Boxed ? _box : _r;
        if (r == null || r.Over) { Begin(p, now); if (_p == p && p.Speaks) Framed(p, null); return; }
        r.Pump();
        if (p.Which == News && r.Sides) Ordered(r, now);
        Follow(p, r, now);
        if (_p != p) return;
        if (p.Which is Talk or Interview && r.Speaks == p.Which) Echo(p, r, now);
        if (p.Do != null) { Pressed(p, r, now); if (_p != p) return; }
        if (p.Which == Interview) { Ends(p, r, now); if (_p != p) return; }
        Paint(p, r, now);
    }

    // FM gives every page round a match its name but the team talk's (its bar is a panel of its own, which asks for one and gets none)
    private static void Titled(Page p, float now)
    {
        if (p.Title?.panel == null) { if (now < p.TitleAt) return; p.TitleAt = now + 0.5f; p.Title = p.Panel.panel?.visualTree.Q("BindingRoot_TeamTalkHeaderPanel", (string)null)?.Q("PanelTitleText", (string)null)?.TryCast<TextElement>(); }
        if (p.Title != null && string.IsNullOrEmpty(p.Title.text)) p.Title.text = "Team Talk";
    }

    // ---- the page over FM's ---------------------------------------------------------------------------------------------------------------------------

    // FM's scale changes as the match loads, unless MatchMode keeps it ([Views] MatchScale): its whole screen, 945 units high in the menus,
    // is 1355 then. The pages are laid out for the menus' units (w and h: how many of those there are) and drawn k times as large.
    private const float Units = 945;
    private static bool Measure(Page p, out float w, out float h, out float top, out float k)
    {
        if (p.Window) { top = 0; return Windowed(p, out w, out h, out k); }
        bool good = Measure(p, out w, out h, out top); k = 1;
        if (!good) return false;
        if (p.Speaks) { if (p.Up < 0 && !Lift(p)) return false; top += p.Which == Talk ? -p.Up : 4; }
        float all = p.Panel.panel?.visualTree is { } root ? root.layout.height : 0;
        if (all > 400 && Math.Abs(all / Units - 1) > 0.02f) k = Math.Clamp(all / Units, 0.5f, 3);
        h -= top; w /= k; h /= k;
        return true;
    }
    // The talk, the interview and the reports at the breaks begin at one height, a little under FM's bar. FM's panel of the talk begins lower: ours goes up to there
    // (as MatchTool.Room does for the reports). False: FM hasn't laid its bar out yet
    private static bool Lift(Page p)
    {
        if (p.Which != Talk) { p.Up = 0; return true; }
        float up = MatchLift.Above(p.Panel, p.Panel.panel?.visualTree.Q("BindingRoot_TeamTalkHeaderPanel", (string)null), out string why);
        if (float.IsNaN(up)) { if (Time.realtimeSinceStartup - p.From < 0.15f) return false; up = 0; }
        p.Up = Math.Max(0, up); if (_notes < 300) Note($"Team Talk: {why}: ours begins {p.Up:0} over FM's page"); return true;
    }
    private static bool Measure(Page p, out float w, out float h, out float top)
    {
        top = 0;
        if (!ClubStage.Size(p.Panel, out w, out h)) return false;
        var all = p.Panel.worldBound;
        if (p.Bar != null && all.height > 1)
        {
            // FM's bar on top: Header alone has its height, the element round it may have none
            var bar = (p.Room ? null : p.Bar.Q("Header", (string)null))?.worldBound ?? p.Bar.worldBound;
            if (!(bar.height > 4)) return false;
            top = (float)Math.Round((bar.yMax - all.yMin) * h / all.height);
            if (top < 0 || top > h * 0.2f) return false;
        }
        return true;
    }
    private static bool Fits(Page p, float w, float h) => p.Window ? w >= MatchGrid.MeetW : p.Which == Gaps ? w >= TeamGapsPlan.BoxW + 40 && h >= 480 : p.Boxed ? w >= MatchCardsPlan.BoxW + 40 && h >= 480 : p.Card ? w >= MatchCardsPlan.LineW + 20 && h >= MatchCardsPlan.CardH + 10 : p.Speaks ? w >= MatchGrid.SpeakW && h >= MatchGrid.SpeakH : MatchDayPlan.Fits(w, h);

    // The interview before and after a match is in the tunnel; press conferences and other talks aren't
    private static bool Tunnel(Page p) => p is { Which: Interview, Room: false, Meet: null };
    // A press conference and a team meeting are in rooms of their own
    private static bool Hall(Page p) => p is { Room: true, Meet: null or MeetKind.Team };

    private static bool Mount(Page p, float now)
    {
        if (!Measure(p, out float w, out float h, out float top, out float k)) { if (now - p.From > RoomBy) Leave("the page is not made as expected"); return false; }
        if (!Fits(p, w, h)) { if (now - p.From > 0.15f) Leave($"{w:0} x {h:0} is too little room"); return false; }
        if (p.Fm.Count == 0) { Leave("FM's part of it was not found"); return false; }
        BlackBox.Made(Part); p.Root = p.Panel.panel.visualTree; if (Takes(p, k)) return true;
        p.W = w; p.H = h; p.Top = top; p.K = k;
        p.Host = new VisualElement { name = "olr-match-day" };
        var s = p.Host.style;
        s.position = Position.Absolute; s.left = 0; s.top = top; s.width = w * k; s.height = h * k; if (!p.Speaks) s.opacity = 0;
        s.overflow = Overflow.Hidden;
        if (p.Card || p.Boxed) p.Host.pickingMode = p.Card ? PickingMode.Ignore : PickingMode.Position;
        else if (p.Window) { s.backgroundColor = Hex(Olr.Well); s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = Olr.Panel * k; Border(p.Host, 1, Hex(Olr.EdgeStrong)); }
        else s.backgroundColor = Hex(p.Speaks && !p.Room ? MatchGrid.Shade : Olr.Deep);
        // (a view can go on in the window that follows: what is pressed in it is for the page it is in by then)
        ClubView view = null; view = p.View = new ClubView("olr-match-day-view", Part, what => { if (_p is { } on && on.View == view) Clicked(on, what); }) { Zoom = k };
        p.Host.Add(p.View.Root);
        ClubStage.Dress(p.Host);
        // over FM's page; it begins under FM's bar, whose Continue button is pressed. The two cards are only looked at.
        if (p.Card) p.Panel.hierarchy.Insert(0, p.Host); else { if (p.Window) Loosed(p); else p.Panel.hierarchy.Add(p.Host); }
        if (Hall(p)) MatchRooms.Stand(p.Host, p.Meet != null, w * k, h * k); else if (Tunnel(p)) MatchTunnel.Stand(p.Host, _r is { Over: false } q ? q.F.Home.H.Team.Name : "", w * k, h * k); else if (p.Speaks && !p.Room && MatchGround.Holds) MatchGround.Lend(p.Host, p.Panel.worldBound.position + new Vector2(0, top));        // at a break and after the match: the ground stays
        return true;
    }

    private static bool Room(Page p)
    {
        if (p.Took && _r?.Meet is not { Sure: true }) return true;       // (how high it is goes by whose it is)
        if (p.Host == null || !Measure(p, out float w, out float h, out float top, out float k)) return true;
        if (Math.Abs(w - p.W) <= 0.5f && Math.Abs(h - p.H) <= 0.5f && Math.Abs(top - p.Top) <= 0.5f && Math.Abs(k - p.K) < 0.002f) return true;
        if (!Fits(p, w, h)) { Leave($"the page became {w:0} x {h:0}"); return false; }
        p.W = w; p.H = h; p.Top = top; p.K = p.View.Zoom = k; p.Built = -1; p.At = new(float.MinValue, 0); p.Framed = false;
        var s = p.Host.style; s.top = top; s.width = w * k; s.height = h * k; if (p.Took || p.Loose) Centred(p); if (Hall(p)) MatchRooms.Fits(p.Host, w * k, h * k);
        return true;
    }

    // A card of FM's own look, or a competition's broadcast graphics? FM makes it a moment after the panel. False: left to FM.
    private static bool Plain(Page p, float now)
    {
        if (p.Known) return true;
        if (p.Panel.Q((string)null, p.Which == LineUp ? "team-lineup-sitv-contents" : "league-table-default-fitter") is { } e)
        {
            p.Known = true;
            if (p.Which == LineUp)
            {
                // whose it is: FM's own word for it, else the home side's comes first
                bool? home = null;
                try { if (Fm.Context(e, "ishometeam", out _, true, p.Panel.hierarchy.parent) is { } v && v.Get() != null) home = ClubAsk.Yes(v); } catch { }
                p.Home = home ?? _cards % 2 == 0;
                if (_cards < 2) Note($"line-up card {_cards + 1}: the {(p.Home ? "home" : "away")} side's ({(home == null ? "by order" : "FM says so")})");
                _cards++;
            }
            return true;
        }
        if (p.Panel.Q("Background", (string)null) != null || now - p.From > 0.9f) { Leave("the competition's own look"); return false; }
        return true;
    }

    // ---- what FM is asked --------------------------------------------------------------------------------------------------------------------------------

    private static void Begin(Page p, float now)
    {
        bool who = ClubOurs.Who(now);
        if (p.Boxed) { if (who && ClubOurs.Team != null) _box = Boxes(now); else if (now - p.From > GiveUp) Leave("no club to read"); return; }
        if (!who) { if (now - p.From > GiveUp) Leave("no manager to read for"); return; }
        if (p.Room) { _r = p.Meet != null ? Met(p, now) : Roomed(now); return; }
        var inner = p.Fm.Count > 0 ? p.Fm[0] : p.Panel;
        TypedValue match = null; string what = p.After ? "fixture" : "match";
        try { match = Fm.Context(Deep(inner, 4), what, out _, true); } catch { }
        if (match?.Get() != null) { _r = p.After ? Ended(Fm.Rewrap(match), now) : Start(Fm.Rewrap(match), now); return; }
        if (p.After && MatchBreak.Kept != null && now - p.From > 0.3f) { _r = Ended(null, now); return; }
        // as FM's own parts of the page find it
        if (p.Asked++ == 0)
        {
            var me = p;
            void Got(TypedValue v) { if (v?.Get() == null || _p != me || _r is { Over: false }) return; var m = Fm.Rewrap(v); if (m != null) _r = me.After ? Ended(m, Time.realtimeSinceStartup) : Start(m, Time.realtimeSinceStartup); }
            try { Fm.Release(Hold); Hold.Add(Fm.Within(Fm.Scope(inner, out _), what, Got)); } catch { }
            try { Fm.Once(what, Got); } catch { }
        }
        if (now - p.From > GiveUp) Leave("no match behind the page");
    }
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Hold = new();
    private static VisualElement Deep(VisualElement e, int by) { while (by-- > 0 && e.hierarchy.childCount > 0) e = e.hierarchy[0]; return e; }

    private static TypedValue V(bool b) => TypedValue.Create(b);
    private static TypedValue V(int n) => TypedValue.Create(n);

    private static Reading Start(TypedValue match, float now)
    {
        Fm.Release(Hold);
        var r = new Reading { Match = match, From = now, Ours = ClubOurs.Team }; var a = r.A; var f = r.F;
        a.At = ClubAsk.PlaceOf(ClubOurs.Club, r.Ours, null, true, null, ("match", match));
        a.Ask(match, "IsHomeTeamHuman", v => r.OursHome ??= ClubAsk.Yes(v));
        a.Ask(match, "HomeTeam", v => { if (v.Get() != null) r.Side[0].Team ??= Fm.Rewrap(v); });
        a.Ask(match, "AwayTeam", v => { if (v.Get() != null) r.Side[1].Team ??= Fm.Rewrap(v); });
        if (ClubOurs.Human is { } you) a.Named(you, "", f.You, 0, false);
        a.Named(match, "Competition", f.League, 2, also: v => r.Comp ??= v);
        a.Text(match, "KickoffTime", s => f.Time = s, false);
        a.Ask(match, "FixtureDate", v => f.Day = DayRule.When(ClubRead.Day(ClubAsk.Str(v))), false);
        a.Text(match, "Stadium.Name", s => f.Ground = s, false);
        a.Text(match, "Weather.WeatherDescriptionString", s => f.Sky = s, false);
        a.Num(match, "Odds.HomePercentage", n => f.Win = n, false); a.Num(match, "Odds.DrawPercentage", n => f.Draw = n, false); a.Num(match, "Odds.AwayPercentage", n => f.Lose = n, false);
        return r;
    }

    // After the match: the page is about what was kept of it. Without that (the report was left to FM) both sides and the score, as far as FM still says them
    private static Reading Ended(TypedValue fixture, float now)
    {
        Fm.Release(Hold);
        var r = new Reading { Match = fixture, From = now, Ours = ClubOurs.Team, After = true, Sides = true, Early = false, Late = true }; var a = r.A; var f = r.F; var k = MatchBreak.Kept;
        a.At = r.Side[0].At = r.Side[1].At = ClubAsk.PlaceOf(ClubOurs.Club, r.Ours, null, true, null, ("fixture", fixture)); f.Over = true; f.Stage = "Full time"; f.Known = true;
        if (k != null) { MatchStage.Stood(k.Stage); f.Report = k; f.OursHome = k.Now.OursHome; f.Home.H = k.Stage.Home; f.Away.H = k.Stage.Away; f.League = k.Stage.League; f.Ground = k.Ground; f.Score = k.Score; r.Filled = true; }
        Note($"the interview after the match: {(k != null ? "what was known at full time is there" : "nothing kept")}, {(fixture != null ? "FM names the match" : "FM doesn't name the match")}");
        if (_heard is { } men) { f.Us.Eleven.AddRange(men.Eleven); f.Us.Bench.AddRange(men.Bench); } else if (k != null) MatchGrid.Played(f, k);
        if (ClubOurs.Human is { } you) a.Named(you, "", f.You, 0, false);
        if (fixture == null) return r;
        a.Named(fixture, "HomeTeam", r.Host); a.Named(fixture, "AwayTeam", r.Guest);
        if (k == null) Plainly(r);
        return r;
    }
    private static void Plainly(Reading r)
    {
        var a = r.A; var f = r.F; var m = r.Match; f.Report = null; f.Bare = true; f.Score = ""; f.Ground = ""; f.League = new() { Kind = 2 }; f.Us.Eleven.Clear(); f.Us.Bench.Clear();
        for (int i = 0; i < 2; i++)
        {
            string side = i == 0 ? "HomeTeam" : "AwayTeam"; var h = i == 0 ? (f.Home = new DaySide()).H : (f.Away = new DaySide()).H; bool home = i == 0;
            a.Named(m, side, h.Team, also: v => { if (home) f.OursHome = Same(v, r.Ours); }); a.Text(m, side + ".ShortName", x => h.Team.Brief = x, false);
            a.Ask(m, side + ".KitHome.BackgroundColour", v => h.One = ClubAsk.Colour(v), false); a.Ask(m, side + ".KitHome.ForegroundColour", v => h.Two = ClubAsk.Colour(v), false);
        }
        a.Named(m, "Competition", f.League, 2, false); a.Text(m, "Stadium.Name", x => f.Ground = x, false);
        void Goals(int i, double n) { r.Goals[i] = n; if (BreakRule.Score(r.Goals[0], r.Goals[1]) is { Length: > 0 } s) f.Score = s; }
        a.Num(m, "HomeScore", n => Goals(0, n), false); a.Num(m, "AwayScore", n => Goals(1, n), false);
    }

    // Both teams known: the rest
    private static void Teams(Reading r)
    {
        r.Sides = true;
        var f = r.F; var a = r.A; var m = r.Match;
        // your own team by itself where it can be told, else FM's word
        try { if (r.Ours != null) { if (r.Ours.Equals(r.Side[0].Team)) r.OursHome = true; else if (r.Ours.Equals(r.Side[1].Team)) r.OursHome = false; } } catch { }
        f.OursHome = r.OursHome ?? true; f.Known = true;
        r.Ours = r.Side[f.OursHome ? 0 : 1].Team;
        for (int i = 0; i < 2; i++)
        {
            var s = r.Side[i]; var other = r.Side[1 - i].Team; bool home = i == 0;
            (string, TypedValue)[] Names(bool subs) => new[] { ("ishometeam", V(home)), ("showingsubs", V(subs)), ("oppoteam", other), ("competition", r.Comp), ("teamrequestingreport", r.Ours), ("match", m), ("previousamount", V(6)), ("futureamount", V(0)), ("boolean", V(true)) };
            s.At = ClubAsk.PlaceOf(null, s.Team, null, true, null, Names(false)); s.Subs = ClubAsk.PlaceOf(null, s.Team, null, true, null, Names(true));
            Side(r, home, s, other);
        }
        var ours = r.Side[f.OursHome ? 0 : 1]; var them = r.Side[f.OursHome ? 1 : 0];
        a.Named(m, "MatchReferee", f.Ref, 0, false, ours.At);
        a.Num(m, "MatchReferee.YellowCardsGiven", n => f.Yellows = n.ToString("0", Sheet.Inv), false, ours.At); a.Num(m, "MatchReferee.RedCardsGiven", n => f.Reds = n.ToString("0", Sheet.Inv), false, ours.At);
        a.List(them.Team, "PreviousMeetings.PreviousMeetingsTeamFixtureList", rows => { r.Met.Clear(); foreach (var row in rows) r.Met.Add(HomeSite.Row(a, row)); }, true, ClubAsk.PlaceOf(null, them.Team, null, true, null, ("ishometeam", V(!f.OursHome)), ("oppoteam", r.Ours), ("competition", r.Comp), ("teamrequestingreport", r.Ours), ("match", m), ("previousamount", V(12)), ("futureamount", V(0))), 12);
        a.List(m, "MatchDugoutTimelineEvents", rows => Advise(r, ours.At, rows), true, ours.At, 12);
        Orders(r);
        if (r.Comp == null) return;
        a.List(r.Comp, "CurrentStage.LeagueTable", rows => { f.Table.Clear(); foreach (var row in rows) f.Table.Add(CompSite.Row(a, row)); }, true, ours.At, 40);
        a.List(r.Comp, "CurrentStage.LeagueTableColorGroups", rows =>
        {
            f.Zones.Clear();
            foreach (var row in rows) { var z = new CompZone(); f.Zones.Add(z); a.Num(row, "LeagueTableColorGroupId", v => z.Id = (int)v, false); a.Text(row, "ShortName", x => z.Name = x, false); }
        }, false, ours.At, 12);
        a.Ask(r.Comp, "PrimaryColor", v => f.LeagueOne = ClubAsk.Colour(v), false); a.Ask(r.Comp, "SecondaryColor", v => f.LeagueTwo = ClubAsk.Colour(v), false);
    }

    private static void Side(Reading r, bool home, SideOf s, TypedValue other)
    {
        var f = r.F; var a = r.A; var d = home ? f.Home : f.Away; var t = s.Team; var at = s.At; bool ours = home == f.OursHome;
        a.Named(t, "", d.H.Team); a.Text(t, "ShortName", x => d.H.Team.Brief = x, false, at);
        a.Ask(t, "KitHome.BackgroundColour", v => d.H.One = ClubAsk.Colour(v), true, at); a.Ask(t, "KitHome.ForegroundColour", v => d.H.Two = ClubAsk.Colour(v), true, at);
        a.Ask(r.Match, "KitShirtStyle", v =>
        {
            if (v.Get() == null) return;
            var k = ClubAsk.PlaceOf(null, t, null, true, null, ("kittype", Fm.Rewrap(v)), ("oppoteam", other));
            a.Ask(t, "KitForMatch.TextBackgroundColour", x => d.Back = ClubAsk.Colour(x), true, k); a.Ask(t, "KitForMatch.ForegroundColour", x => d.Fore = ClubAsk.Colour(x), true, k);
        }, true, at);
        a.Text(t, "LeaguePositionString", x => s.Place = x, true, at);
        a.Text(t, "FirstTeamManager.Name", x => d.Boss = x, true, at);
        a.Text(t, "TopGoalscorerPlayer.Player.Name", x => s.Scorer = x, true, at); a.Num(t, "TopGoalscorerPlayer.StatValue", n => s.Goals = n > 0 ? n.ToString("0", Sheet.Inv) : "", true, at);
        a.Text(t, "HighestAverageRatingPlayer.Player.Name", x => s.Best = x, true, at); a.Num(t, "HighestAverageRatingPlayer.StatValue", n => s.Mark = n > 0 ? n.ToString("0.00", Sheet.Inv) : "", true, at);
        a.List(r.Match, "TeamNews", rows =>
        {
            s.Notes.Clear();
            foreach (var row in rows)
            {
                int i = s.Notes.Count; s.Notes.Add(("", ""));
                a.Words(row, "Text", x => { if (i < s.Notes.Count) s.Notes[i] = (x, s.Notes[i].Hint); }, true, at); a.Words(row, "Hint", x => { if (i < s.Notes.Count) s.Notes[i] = (s.Notes[i].Text, x); }, false, at);
            }
        }, true, at, 20);
        a.List(t, "CurrentInjuryList", rows =>
        {
            s.Hurt.Clear();
            foreach (var row in rows) { int i = s.Hurt.Count; var n = new Named(); s.Hurt.Add((n, "")); a.Injured(row, n, x => { if (i < s.Hurt.Count) s.Hurt[i] = (n, x); }, null, at); }
        }, false, at, 14);
        a.List(t, "FixtureList", rows => { s.Games.Clear(); foreach (var row in rows) s.Games.Add(ours ? HomeSite.Row(a, row) : HomeSite.Result(a, row, at)); }, true, at, 10);
        a.Ask(r.Match, "Tactic", v =>
        {
            if (v.Get() == null || s.Tactic != null) return;
            var tac = s.Tactic = Fm.Rewrap(v);
            a.Text(tac, "FormationName", x => d.Shape = x, true, at);
            a.List(tac, "TacticalPositionsMatchInformation", rows =>
            {
                if (s.ElevenIn && r.Final) return;
                s.ElevenIn = true; s.Eleven.Clear();
                foreach (var row in rows)
                {
                    var q = new DayMan(); s.Eleven.Add(q);
                    a.Ask(row, "Position", x => q.Pos = Spot(x), true, at);
                    a.Named(row, "MatchPlayer.Person", q.P, 0, true, at);
                    a.Text(row, "MatchPlayer.Person.ShirtName", x => q.Shirt = x, true, at);
                    a.Num(row, "MatchPlayer.SquadNumber", n => q.No = (int)n, true, at);
                    a.Ask(row, "MatchPlayer.IsCaptain", x => q.Captain = ClubAsk.Yes(x), true, at);
                    Figures(a, q, row, "MatchPlayer.Player.", ours, at);
                }
            }, true, at, 11);
        }, true, at);
        a.List(r.Match, home ? "MatchHomePrematchLineup" : "MatchAwayPrematchLineup", rows =>
        {
            if (s.BenchIn && r.Final) return;
            s.BenchIn = true; s.Bench.Clear();
            foreach (var row in rows)
            {
                var q = new DayMan(); s.Bench.Add(q);
                a.Named(row, "Player", q.P, 0, true, at); a.Text(row, "Player.ShirtName", x => q.Shirt = x, false, at);
                a.Num(row, "SquadNumber", n => q.No = (int)n, true, at);
                Figures(a, q, row, "Player.", ours, at);
            }
        }, true, s.Subs, 26);
    }

    private static int Spot(TypedValue v) { double n = ClubAsk.Number(v); return double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n; }

    private static void Figures(ClubAsk a, DayMan q, TypedValue row, string pre, bool ours, ClubAsk.Place at)
    {
        a.Num(row, pre + "AverageRating", n => q.Rating = n > 0 ? n : double.NaN, true, at);
        a.Ask(row, pre + "IsInjured", v => { if (!ClubAsk.Yes(v) || q.Hurt) return; q.Hurt = true; a.Text(row, pre + "CurrentInjury.InjuryDescription", x => q.Injury = x, false, at); }, true, at);
        if (!ours) return;
        a.Text(row, pre + "PositionCombinedString", x => q.Plays = x, false, at);
        a.Num(row, pre + "HierarchyInfluenceCategory", n => q.Weight = Math.Clamp((int)n, 0, 3), false, at); a.Text(row, pre + "HierarchyInfluenceCategoryString", x => q.Standing = x, false, at);
        a.Num(row, pre + "PlayingTimeHappinessLevel", n => q.Mood = n, false, at);
        a.List(row, pre + "LastFiveMatchesForm.LastFiveMatchesList", games =>
        {
            var l = new double[games.Count];
            for (int i = 0; i < l.Length; i++) { int k = i; a.Num(games[k], "MatchRating", n => { l[k] = n > 0 ? n : 0; q.Last.Clear(); q.Last.AddRange(l); }, false, at); }
        }, false, at, 5);
    }

    private static void Advise(Reading r, ClubAsk.Place at, List<TypedValue> rows)
    {
        var a = r.Advised.New(at); r.Events.Clear();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i]; var t = new Told(); r.Events.Add(t);
            a.Words(row, "Text", s => t.Head = s); a.Words(row, "Description", s => t.Words = s);
            a.Named(row, "PropertyValue.AnalysisFeedbackReportingPerson", t.Who);
            var here = ClubAsk.PlaceOf(null, r.Ours, null, null, null, ("index", V(i)), ("match", r.Match));
            a.Ask(r.Match, "MatchDugoutIsEventActionable", v => t.Can = ClubAsk.Yes(v), true, here);
        }
    }

    // What is set against theirs. FM keeps it twice: the match's tactic, which "Do it" and the match's own page change, and the team's
    // (its tile in the game's menus). Of an instruction only the number tells whether there is one, in every language.
    private static readonly string[] Set = { "OppositionPlayerMarking", "OppositionPlayerPressingTrigger", "OppositionPlayerTackling", "OppositionPlayerShowOnToFoot" };
    private static void Orders(Reading r)
    {
        var at = r.Side[r.F.OursHome ? 0 : 1].At; var a = r.Orders.New(at);
        a.Ask(r.Match, "Tactic", v => { if (v.Get() != null) a.List(Fm.Rewrap(v), "NextOppositionInstructions.OppositionPredictedLineupInstructions", rows => Oppose(r, r.Foes, 0, at, rows), true, at, 14); }, true, at);
        a.List(r.Ours, "Tactic.NextOppositionInstructionsSummary", rows => Oppose(r, r.Theirs, 1, at, rows), false, at, 14);
    }
    private static bool? Follows(Reading r, string said) => OppoRule.Follows(said, r.Against[0].Select(o => (o.P.Name, o.Set)));
    private static void Oppose(Reading r, Nest nest, int which, ClubAsk.Place at, List<TypedValue> rows)
    {
        var a = nest.New(at); var l = r.Coming[which] = new List<Foe>();
        foreach (var row in rows)
        {
            var o = new Foe(); l.Add(o);
            a.Named(row, "Player", o.P);
            for (int i = 0; i < Set.Length; i++) { int k = i; a.Num(row, Set[k], n => { o.Set[k] = (int)n; if (n > 0 && k == 3) a.Text(row, Set[k] + "String", s => o.Said[k] = DayRule.Order(k, (int)n, s)); else o.Said[k] = DayRule.Order(k, (int)n, ""); }); }
        }
    }
    // Read once more, after a press: what is shown stays until all of the new is in
    private static void Ordered(Reading r, float now)
    {
        // (FM works a figure out afresh only where nobody has it open: let go in one frame, asked in the next)
        if (r.OrdersNext) { r.OrdersNext = false; r.OrdersFrom = now; Orders(r); return; }
        if (r.OrdersAt >= 0 && now >= r.OrdersAt)
        {
            r.OrdersAt = now + 1.2f <= r.OrdersEnd ? now + 1.2f : -1f; r.OrdersNext = true; r.Coming[0] = r.Coming[1] = null;
            foreach (var n in new[] { r.Orders, r.Foes, r.Theirs }) n.New(null).End();
            return;
        }
        for (int i = 0; i < 2; i++)
        {
            if (r.Coming[i] is not { } l || (i == 0 ? r.Foes : r.Theirs).A is { AllIn: false } && now - Math.Max(r.From, r.OrdersFrom) < Cap) continue;
            int was = r.Against[i].Count(o => o.Any), n = l.Count(o => o.Any); r.Against[i] = l; r.Coming[i] = null; r.A.Version++;
            // it was pressed, FM has had its time, and what it asks for isn't set: not done, whatever the button said
            if (i == 0 && r.OrdersEnd > 0 && r.OrdersAt < 0) foreach (string words in Did.Where(x => Follows(r, x) == false).ToList()) { Did.Remove(words); Note("staff advice: pressed, and FM has not set it"); }
            if (r.OrdersEnd > 0) Note($"staff advice: instructions set in the {(i == 0 ? "match's" : "team's")} tactic: {was} before, {n} now");
        }
    }

    // ---- what is said, and to whom

    // again: once more, as FM's page has moved on; what is on screen stays until the new answers are in (Settle)
    private static void Speaking(Page p, Reading r, bool talk, bool again = false)
    {
        r.Speaks = talk ? Talk : Interview; var f = r.F;
        if (again) { if (r.Again < 0) r.Was = r.Now; r.Again = Time.realtimeSinceStartup; }
        else
        {
            r.Chose = f.Said = f.Open = f.Question = f.Paper = f.AskerSaid = ""; r.Kept = null; r.Again = -1f; r.Was = new(); f.Asker = new(); f.Asked = f.Of = 0; f.Done = false; f.Says.Clear(); f.More.Clear(); f.Out = null; f.Past.Clear();
            if (!talk) { f.Groups = Array.Empty<string>(); f.Closed = Array.Empty<bool>(); f.Group = -1; f.GroupKey = ""; f.Alone = false; foreach (var m in f.Us.Eleven.Concat(f.Us.Bench)) m.Picked = false; }
        }
        var w = r.Now = new Spoken();
        foreach (var n in new[] { r.Opt, r.Req, r.Exit, r.More, r.Bubbles, r.Men, r.Chosen }) n.New(null).End();
        var ours = r.Side[r.F.OursHome ? 0 : 1];
        var a = r.To.New(ours.At);
        // on its own page: from where FM's own parts ask, and of the very talk they show
        var inner = p.Which == r.Speaks && p.Fm.Count > 0 ? p.Panel.Q("SpeakToContainerExpect", (string)null) ?? Deep(p.Fm[0], 6) : null;
        if (talk)
        {
            var from = inner == null ? null : ClubAsk.PlaceIn(inner);
            TypedValue own = null;
            if (inner != null) try { own = Fm.Context(inner, "teamtalk", out _, true); } catch { }
            void Given(TypedValue v)
            {
                if (v?.Get() == null) return;
                var t = Fm.Rewrap(v);
                a.List(t, "Players", rows => Listeners(r, ours, rows), most: 40);
                a.List(t, "SelectedPlayers", rows => { var b = r.Chosen.New(ours.At); var l = r.Picked = new(); foreach (var row in rows) b.Text(row, "Player.Person.Name", s => { if (s != "" && !l.Contains(s)) l.Add(s); }); }, false, most: 40);
                a.Ask(t, "IsPreMatchTalk", x => { r.Early = ClubAsk.Yes(x); r.Timed = true; }); a.Ask(t, "IsPostMatchTalk", x => r.Late = ClubAsk.Yes(x));
                a.Num(r.Match, "MatchHomeScore", n => r.Goals[0] = n, false); a.Num(r.Match, "MatchAwayScore", n => r.Goals[1] = n, false); a.Num(r.Match, "MatchTimeInMinutes", n => r.Minute = n, false);
                a.Ask(t, "IsCompleted", x => w.Done = ClubAsk.Yes(x), false); a.Ask(t, "IsTeamTalkFinished", x => w.Finished = ClubAsk.Yes(x), false);
                a.Ask(t, "SpeakTo", x => { if (x.Get() != null) Words(r, w, a, Fm.Rewrap(x), from ?? ours.At); }, true, from);
            }
            if (own?.Get() != null) Given(own); else a.Ask(r.Match, "Tactic.TeamTalk", Given, true, from);
            if (again && p.Reads == 0) Note($"Team Talk: FM's own talk {(own?.Get() != null ? "found on its page" : "not found on its page, asked for")}");
            return;
        }
        if (r.Meet != null) { Talking(p, r, w, a); return; }
        // where FM's own page finds the interview (it is one of several press conferences, told apart by names on the page)
        var here = ClubAsk.PlaceIn(inner) ?? ours.At;
        void Session(TypedValue v)
        {
            if (v?.Get() == null || r.Speaks != Interview) return;
            var t = Fm.Rewrap(v);
            a.Num(t, "NumberOfQuestionsAsked", n => w.Asked = (int)n, false); a.Num(t, "TotalNumberOfQuestions", n => w.Of = (int)n, false);
            a.Ask(t, "HasPressConferenceFinished", x => w.Done = ClubAsk.Yes(x), false);
            a.Ask(t, "SpeakTo", x => { if (x.Get() != null) Words(r, w, a, Fm.Rewrap(x), here); }, true, here);
            if (r.Room != null) Crowd(r, t, here);
        }
        TypedValue known = null;
        try { known = Fm.Context(p.Panel.Q("SpeakToContainerExpect", (string)null) ?? p.Fm[0], "pressconference", out _, true); } catch { }
        if (known?.Get() != null) Session(known);
        else a.Ask(ClubOurs.Human, "PressConferenceEditSession", Session, true, here);
    }

    private static void Listeners(Reading r, SideOf ours, List<TypedValue> rows)
    {
        var a = r.Men.New(ours.At); r.Heard.Clear(); r.MenIn = true;
        foreach (var row in rows)
        {
            var h = new Heard { M = new DayMan() }; r.Heard.Add(h);
            // FM's row has the match's player, who has no name of his own: his person has
            a.Named(row, "Player.Person", h.M.P);
            a.Num(row, "Player.CameOnMinute", n => h.On = n, false); a.Num(row, "Player.CameOffMinute", n => h.Went = n, false); a.Num(row, "Player.MatchInjuryType", n => h.Hurt = n > 0, false);
            a.Ask(row, "Disabled", v => h.Off = ClubAsk.Yes(v), false);
            a.Num(row, "MatchRating", n => h.Mark = n, false);
            a.Text(row, "Reaction.InteractionBodyLanguageString", s => h.Took = s, false); a.Num(row, "Reaction.InteractionBodyLanguageLevel", n => h.Level = (int)n, false);
        }
    }

    // FM's lists of what can be said, and what was
    private static void Words(Reading r, Spoken w, ClubAsk a, TypedValue to, ClubAsk.Place at)
    {
        const string npc = "Actions.PrimaryNpcWithActions.";
        a.Named(to, npc + "NPC", w.Asker, 0, false, at); a.Text(to, npc + "NPC.NewsMediaSource.Name", s => w.Paper = s, false, at);
        a.Text(to, npc + "NpcBodyLanguage.InteractionBodyLanguageString", s => w.Took = s, false, at); a.Num(to, npc + "NpcBodyLanguage.InteractionBodyLanguageLevel", n => w.Level = (int)n, false, at);
        a.List(to, npc + "SpeechBubbleHistory", rows =>
        {
            var b = r.Bubbles.New(at); var all = w.Lines = new (string Said, bool You)[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                int k = i; void Tell() { for (int j = all.Length - 1; j >= 0; j--) if (all[j].Said != "" && all[j].Said != null && !all[j].You) { w.Question = all[j].Said; return; } }
                b.Words(rows[k], "DisplayString", s => { all[k].Said = s; Tell(); }); b.Ask(rows[k], "IsHuman", v => { all[k].You = ClubAsk.Yes(v); Tell(); });
            }
        }, r.Speaks == Interview, at, 40);
        a.List(to, npc + "Actions.OptionalActions", rows => w.Opts = Acts(r.Opt.New(at), rows, "opt"), true, at, 60);
        a.List(to, npc + "Actions.RequiredActions", rows => w.Reqs = Acts(r.Req.New(at), rows, "req"), false, at, 60);
        a.List(to, npc + "Actions.ExitActions", rows => w.Exits = Acts(r.Exit.New(at), rows, "exit"), false, at, 12);
        a.List(to, "AdditionalActions", rows => w.Mores = Acts(r.More.New(at), rows, "more"), false, at, 20);
        a.Text(to, "AdditionalActionsString", s => w.MoreName = s, false, at);
    }

    private static List<Say> Acts(ClubAsk a, List<TypedValue> rows, string kind, bool deep = true)
    {
        var l = new List<Say>();
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i]; var s = new Say { Path = (kind.Contains(':') ? kind + "/" : kind + ":") + i }; l.Add(s);
            a.Words(row, "ActionTitle", x => s.Text = x); a.Words(row, "ActionSubTitle", x => s.Sub = x, false); a.Words(row, "Hint", x => s.Hint = x, false);
            a.Ask(row, "Recommended", v => s.Best = ClubAsk.Yes(v), false); a.Ask(row, "IsDisabled", v => s.Off = ClubAsk.Yes(v), false); a.Ask(row, "Ticked", v => s.Ticked = ClubAsk.Yes(v), false);
            if (!deep) continue;
            a.Ask(row, "IsHeader", v => s.Head = ClubAsk.Yes(v)); a.Ask(row, "IsPopupButton", v => s.Menu = ClubAsk.Yes(v));
            a.List(row, "SubmenuActionsList", all => { s.In.Clear(); s.In.AddRange(Acts(a, all, s.Path, false)); }, false, most: 40);
        }
        return l;
    }

    // ---- the box: before the match there is no match to ask yet, only the next fixture

    private static Reading Boxes(float now)
    {
        var r = new Reading { From = now, Ours = ClubOurs.Team, Boxed = true }; var a = r.A; var f = r.F; var t = r.Ours;
        a.At = ClubAsk.PlaceOf(ClubOurs.Club, t, null, true, null, ("teamrequestingreport", t));
        const string fix = "NextFixture.";
        // Ours is known; the other side by FM's own word for it, as on Home and in the Continue card. (By the fixture's home and away side both came
        // out with one badge, and with FM's answers in another order ours stood at home where it plays away.)
        var own = r.Own; a.Named(t, "", own.H.Team); a.Text(t, "ShortName", s => own.H.Team.Brief = s, false); Kit(t, own);
        a.Ask(t, fix + "TeamOpponent", v =>
        {
            if (v.Get() == null || r.Side[1].Team != null) return;
            var o = r.Side[1].Team = Fm.Rewrap(v); a.Named(o, "", r.Opp.H.Team); Kit(o, r.Opp);
        });
        a.Ask(t, fix + "HomeTeam", v => { if (v.Get() != null) r.Side[0].Team ??= Fm.Rewrap(v); });
        a.Named(t, fix + "Competition", f.League, 2); a.Text(t, fix + "KickoffTime", s => f.Time = s);
        void Kit(TypedValue of, DaySide d) { a.Ask(of, "KitHome.BackgroundColour", v => d.H.One = ClubAsk.Colour(v)); a.Ask(of, "KitHome.ForegroundColour", v => d.H.Two = ClubAsk.Colour(v)); }
        // (which of a team's tactics is meant, and which of its two shapes, FM looks for by name: without them it never answers)
        var at = ClubAsk.PlaceOf(ClubOurs.Club, t, null, true, null, ("teamrequestingreport", t), ("boolean", V(true)), ("inpossession", V(true)));
        a.Text(t, "Tactic.FormationName", s => r.Side[0].Place = s, true, at);
        void Men(string path, List<DayMan> l, bool first) => a.List(t, path, rows =>
        {
            l.Clear(); r.PickedIn |= first;
            foreach (var row in rows)
            {
                var q = new DayMan(); l.Add(q);
                a.Named(row, "Player", q.P, 0, true, at); a.Text(row, "Player.ShirtName", s => q.Shirt = s, false, at); a.Ask(row, "Player.IsInjured", v => q.Hurt = ClubAsk.Yes(v), true, at);
            }
        }, true, at, 30);
        Men("Tactic.TacticalPositionsCombined", r.Side[0].Eleven, true); Men("Tactic.FilteredSubs", r.Side[0].Bench, false);
        return r;
    }

    // ---- from the answers to what the page says ----------------------------------------------------------------------------------------------------------

    private static void Follow(Page p, Reading r, float now)
    {
        if (r.Boxed)
        {
            if (!r.Final && r.Settled(now, r.Own.H.Team.Is && r.Opp.H.Team.Is && r.Side[0].Team != null && r.PickedIn)) { r.Final = r.F.Settled = true; r.A.Version++; }
            return;
        }
        if (r.After)
        {
            // another match than the one that was kept: what is shown is only ever the one they ask about
            if (r.F.Report != null && r.Host.Is && r.Guest.Is && (r.Host.Name != r.F.Home.H.Team.Name || r.Guest.Name != r.F.Away.H.Team.Name)) { Note("what was kept is of another match: left out"); MatchBreak.Drop(); Plainly(r); r.A.Version++; }
            if (r.Speaks != Interview) { p.Own = true; Speaking(p, r, false); r.Final = r.F.Settled = false; }
            if (!r.Final && r.Settled(now, r.Room != null ? Some(r) : r.F.Home.H.Team.Is && r.F.Away.H.Team.Is)) { r.Final = r.F.Settled = true; r.A.Version++; if (r.Meet != null) Kept(r); else if (r.Room != null) Listed(p, r, now); }
            if (r.Meet != null) { Sought(p, r, now); if (!Sure(p, r, now)) return; r.Meet.Good = Demanded(p, r, now); if (_p != p) return; Taken(r); Counted(p, r, now); }
            return;
        }
        if (!r.Sides)
        {
            if (r.Side[0].Team != null && r.Side[1].Team != null && (r.OursHome != null || now - r.From > 0.3f)) Teams(r);
            else if (now - r.From > GiveUp) Leave($"FM said nothing about the match (not answered: {r.Missing})");
            return;
        }
        if (p.Which is Talk or Interview && r.Speaks != p.Which) { p.Own = true; Speaking(p, r, p.Which == Talk); r.Final = r.F.Settled = false; r.From = Math.Max(r.From, p.From); }
        // the talk comes next: read ahead, once Team News is in
        else if (p.Which == News && r.Final && r.Speaks < 0 && p.Shown) { Speaking(p, r, true); return; }
        if (r.Final || !r.Settled(now, r.F.Home.H.Team.Is && r.F.Away.H.Team.Is)) return;
        r.Final = r.F.Settled = true; r.A.Version++;
        if (_notes < 300) Note($"{Name(p)}: all in after {(now - p.From) * 1000:0} ms ({r.A.Count + r.Nests.Sum(n => n.A?.Count ?? 0)} asks; elevens {r.Side[0].Eleven.Count} and {r.Side[1].Eleven.Count}, benches {r.Side[0].Bench.Count} and {r.Side[1].Bench.Count}, table {r.F.Table.Count}, {r.Met.Count} meetings, {r.Events.Count} advice, {r.Heard.Count} to speak to, {r.Now.Count}; not answered: {r.Missing})");
    }

    private static bool Same(TypedValue a, TypedValue b) { try { if (a.Equals(b)) return true; } catch { } return ClubAsk.Record(a) is { Kind: >= 0 } x && ClubAsk.Record(b) == x; }

    private static List<int> Form(IEnumerable<Game> games) => games.Where(g => g.Over && g.Result != 2).OrderBy(g => ClubRead.DayNumber(g.Day)).Select(g => g.Result).TakeLast(5).ToList();

    private static void Whole(Page p, Reading r)
    {
        var f = r.F;
        if (r.Boxed)
        {
            var home = r.Side[0].Team; f.OursHome = home != null && Same(home, r.Ours); f.Known = home != null;
            f.Home = f.OursHome ? r.Own : r.Opp; f.Away = f.OursHome ? r.Opp : r.Own; f.Picked = r.PickedIn;
            r.Own.Shape = r.Side[0].Place; r.Own.Eleven.Clear(); r.Own.Bench.Clear();
            r.Own.Eleven.AddRange(r.Side[0].Eleven.Where(q => q.P.Is)); r.Own.Bench.AddRange(r.Side[0].Bench.Where(q => q.P.Is));
            return;
        }
        if (r.After) { Said(p, r); if (r.Meet != null) Meeting(p, r); else if (r.Room != null) Round(r); return; }
        if (!r.Sides) return;
        string ours = f.Us.H.Team.Name;
        foreach (var row in f.Table) row.Ours = row.Team.Name == ours && ours != "";
        f.Table.Sort((x, y) => (x.Pos == 0 ? 999 : x.Pos).CompareTo(y.Pos == 0 ? 999 : y.Pos));
        for (int i = 0; i < 2; i++)
        {
            var s = r.Side[i]; var d = i == 0 ? f.Home : f.Away; string name = d.H.Team.Name;
            foreach (var g in s.Games) g.Side(n => n == name);
            d.H.Form = Form(s.Games.Where(g => g.Opp.Is));
            d.H.Place = s.Place != "" && f.Table.FirstOrDefault(q => q.Team.Name == name) is { Points: not "" } q ? $"{s.Place}, {q.Points} points" : s.Place;
            d.Scorer = s.Scorer != "" && s.Goals != "" ? $"{s.Scorer}, {s.Goals}" : ""; d.Best = s.Best != "" && s.Mark != "" ? $"{s.Best}, {s.Mark}" : "";
            d.H.Out = s.Notes.Select(n => ReportPlan.Read(n.Text, n.Hint)).Where(x => x != null).ToList();
            if (d.H.Out.Count == 0) d.H.Out = s.Hurt.Where(x => x.P.Is).Select(x => new Absent { Name = x.P.Name, Why = x.Short == "" ? "Injured" : $"Out {x.Short}", State = 1 }).ToList();
            d.Eleven.Clear(); d.Eleven.AddRange(s.Eleven.Where(m => m.P.Is).OrderBy(m => Spots.Order(m.Pos)));
            d.Bench.Clear(); d.Bench.AddRange(s.Bench.Where(m => m.P.Is && !d.Eleven.Any(e => e.P.Name == m.P.Name)));
            d.Captain = d.Eleven.FirstOrDefault(m => m.Captain)?.P.Name ?? "";
        }
        f.Meetings.Clear(); f.Last.Clear(); f.Theirs.Clear(); f.Report = AtBreak(p, r);
        foreach (var g in r.Met) g.Side(n => n == ours);
        f.Meetings.AddRange(r.Met.Where(g => g.Over && g.Opp.Is && g.Score != "").OrderByDescending(g => ClubRead.DayNumber(g.Day)));
        IEnumerable<Game> Lately(int side) => r.Side[side].Games.Where(g => g.Over && g.Opp.Is && g.Score != "").OrderByDescending(g => ClubRead.DayNumber(g.Day)).Take(5);
        f.Last.AddRange(Lately(f.OursHome ? 0 : 1)); f.Theirs.AddRange(Lately(f.OursHome ? 1 : 0));
        f.Advice.Clear();
        for (int i = 0; i < r.Events.Count; i++) { var t = r.Events[i]; string words = t.Said; if (words == "") continue; bool did = Did.Contains(words); bool? so = Follows(r, words); f.Advice.Add(new Advice { Who = t.Who, Text = words, Can = t.Can, Done = did || so == true, Said = so == true ? did ? "Applied" : "Already set" : did && so == false ? "Instruction given" : "", Row = i.ToString(Sheet.Inv) }); }
        f.ForMatch = r.Against[0].Any(o => o.Any);
        f.AdviceAt = Math.Clamp(f.AdviceAt, 0, Math.Max(0, f.Advice.Count - 1));
        f.Against.Clear();
        foreach (var o in r.Against[0].Any(o => o.Any) ? r.Against[0] : r.Against[1]) { string said = o.P.Is ? DayRule.Orders(o.Said) : ""; if (said != "") f.Against.Add(new Against { P = o.P, Said = said, Set = true }); }
        // none set: who of theirs is worth one
        if (f.Against.Count == 0)
        {
            var t = r.Side[f.OursHome ? 1 : 0]; var men = f.Them.Eleven.Concat(f.Them.Bench).ToList();
            if (t.Goals != "" && men.FirstOrDefault(m => m.P.Name == t.Scorer) is { } a) f.Against.Add(new Against { P = a.P, Said = t.Goals == "1" ? "Top scorer, 1 goal" : $"Top scorer, {t.Goals} goals" });
            if (t.Mark != "" && t.Best != t.Scorer && men.FirstOrDefault(m => m.P.Name == t.Best) is { } b) f.Against.Add(new Against { P = b.P, Said = $"Best rated, {t.Mark}" });
        }
        if (p.Which is Talk or Interview && r.Speaks == p.Which) Said(p, r);
    }

    private static void Said(Page p, Reading r)
    {
        var f = r.F; bool talk = p.Which == Talk;
        if (!r.After) { f.Score = talk && !r.Early && r.Goals.All(n => n >= 0) ? $"{r.Goals[0]:0} - {r.Goals[1]:0}" : ""; f.Stage = r.Late ? "Full-time" : r.Minute >= 90 ? "Before extra time" : "Half-time"; f.Over = r.Late; }
        var w = r.Now; f.Question = w.Question; f.Done = DayRule.Over(talk, w.Done, w.Finished); f.Turning = r.Meet is { Good: false };
        // (who asked stays when nothing more is asked)
        if (w.Asker.Is || !w.Done) { f.Asker = w.Asker; f.Paper = w.Paper; f.AskerSaid = w.Took; f.AskerLevel = w.Level; f.Asked = w.Asked; f.Of = w.Of; }
        // popups and what ends it stand in the menu; the answers in their groups, or for the talk one under the other
        var says = new List<Say>(); f.More.Clear(); f.Out = null; string name = w.MoreName;
        var menus = w.Opts.Concat(w.Reqs).Concat(w.Mores).Where(s => s.Menu && s.In.Any(q => q.Text != "")).ToList();
        foreach (var s in w.Opts.Concat(w.Reqs))
        {
            if (s.Menu) continue;
            if (!s.Head) { if (s.Text != "" && !says.Any(q => q.Text == s.Text)) says.Add(s); }
            else if (talk) says.AddRange(s.In.Where(q => q.Text != ""));
            else if (s.In.Any(q => q.Text != "")) says.Add(s);
        }
        foreach (var m in menus) f.More.AddRange(menus.Count == 1 ? m.In.Where(q => q.Text != "") : m.In.Where(q => q.Text != "").Select(q => new Say { Text = $"{m.Text}: {q.Text}", Hint = q.Hint, Off = q.Off || m.Off, Path = q.Path }));
        f.More.AddRange(w.Mores.Where(s => !s.Menu && s.Text != "")); f.More.AddRange(w.Exits.Where(s => s.Text != ""));
        f.MoreName = menus.Count == 1 && f.More.Count == menus[0].In.Count(q => q.Text != "") ? menus[0].Text : name != "" ? name : f.More.Count == 1 ? f.More[0].Text : "More";
        if (f.More.Count == 0 && f.Open is not (MatchGrid.FactsOpen or MatchGrid.SaidOpen)) f.Open = "";
        // what you said stays lit among what there was to say, for as long as FM offers nothing else
        if (talk && r.Chose != "" && r.Kept != null && (says.Count == 0 || says.Any(s => s.Text == r.Chose)))
            says = r.Kept.Select(k => says.FirstOrDefault(s => s.Text == k.Text) ?? new Say { Text = k.Text, Sub = k.Sub, Path = k.Path, Off = true }).ToList();
        else if (talk && r.Chose != "" && says.Count > 0) { r.Chose = ""; r.Kept = null; }
        f.Said = r.Chose;
        f.Says.Clear(); f.Says.AddRange(says);
        if (!talk || !r.MenIn) return;
        // those FM lists are spoken to: of the eleven in its order, the others after them
        var all = r.Heard.Where(h => h.M.P.Is).ToList(); if (all.Count == 0) return;
        var known = f.Us.Eleven.Concat(f.Us.Bench).GroupBy(m => m.P.Name).ToDictionary(g => g.Key, g => g.First());
        var eleven = f.Us.Eleven.Select(m => m.P.Name).ToHashSet();
        var first = new List<DayMan>(); var rest = new List<DayMan>();
        for (int i = 0; i < r.Heard.Count; i++)
        {
            var h = r.Heard[i]; if (!h.M.P.Is) continue;
            var m = known.TryGetValue(h.M.P.Name, out var k) ? k : h.M;
            // at a break his mark is this match's, and who has gone off sits with the others
            if (f.Score != "") { m.Rating = h.Mark > 0 ? h.Mark : double.NaN; m.Live = true; m.Hurt |= h.Hurt; if (h.Went > 0) eleven.Remove(m.P.Name); else if (h.On > 0) eleven.Add(m.P.Name); }
            m.Row = i; m.Off = h.Off; m.Took = h.Took; m.TookLevel = h.Level; m.Picked = f.Alone && r.Picked.Contains(m.P.Name);
            (eleven.Contains(m.P.Name) ? first : rest).Add(m);
        }
        // (who came on stands after those who began)
        var order = f.Us.Eleven.Select(m => m.P.Name).ToList(); int Place(DayMan m) => order.IndexOf(m.P.Name) is >= 0 and var at ? at : 99;
        first = first.OrderBy(Place).ToList();
        f.Us.Eleven.Clear(); f.Us.Eleven.AddRange(first); f.Us.Bench.Clear(); f.Us.Bench.AddRange(rest);
    }

    // Who is spoken to: FM's own row of buttons says which there are, which can be pressed and which is on
    private static readonly string[] GroupNames = { "Squad", "Defenders", "Midfielders", "Attackers", "Individuals" };
    private static readonly List<SIButton> GroupButtons = new(); private static readonly List<string> GroupKeys = new();
    private static void Groups(Page p, Reading r)
    {
        var names = new List<string>(); var shut = new List<bool>(); int on = -1; bool alone = false; GroupButtons.Clear(); GroupKeys.Clear();
        foreach (string g in GroupNames)
        {
            if (p.Panel.Q(g, (string)null) is not { } e || !ClubStage.Showing(e) || First<SIButton>(e, 0) is not { } b) continue;
            string said = First<TextElement>(b, 0) is { } t ? Fm.Text(t.text ?? "").Trim() : "";
            if (b.ClassListContains("buttongroup__button--active")) { on = names.Count; alone = g == "Individuals"; }
            names.Add(said == "" ? g : said); shut.Add(!b.enabledInHierarchy); GroupButtons.Add(b); GroupKeys.Add(g);
        }
        on = DayRule.Listening(GroupKeys, shut, on);
        var f = r.F; if (Time.realtimeSinceStartup < p.GroupTill && on != f.Group && names.Count == f.Groups.Length) return;       // pressed just now: FM's own button isn't lit yet
        if (names.SequenceEqual(f.Groups) && shut.SequenceEqual(f.Closed) && on == f.Group && alone == f.Alone) return;
        // another group than the one that was spoken to: what was said belongs to that one (none on: the squad has been spoken to and FM waits for a group to be chosen)
        if (r.Chose != "" && on >= 0 && GroupKeys[on] != f.GroupKey && f.GroupKey != "") { r.Chose = f.Said = ""; r.Kept = null; }
        f.Groups = names.ToArray(); f.Closed = shut.ToArray(); f.Group = on; f.GroupKey = on >= 0 ? GroupKeys[on] : ""; f.Alone = alone; r.A.Version++;
    }
    private static T First<T>(VisualElement e, int depth) where T : VisualElement
    {
        if (e == null || depth > 14) return null;
        if (e.TryCast<T>() is { } hit) return hit;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (First<T>(e.hierarchy[i], depth + 1) is { } h) return h;
        return null;
    }
    private static void Every<T>(VisualElement e, List<T> into, int depth = 0) where T : VisualElement
    {
        if (e == null || depth > 60) return;
        if (e.TryCast<T>() is { } hit) into.Add(hit);
        for (int i = 0; i < e.hierarchy.childCount; i++) Every(e.hierarchy[i], into, depth + 1);
    }

    // ---- what is pressed -----------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Page p, string what)
    {
        try
        {
            // the window that follows an answer is on the screen before FM's own panel is let onto it: it can be pressed from the moment its answers stand
            if (_p != p || Coming && !p.Loose || p.Loose && !p.Shown && what != "close") return;
            if (p.Which == Gaps) { Chosen(p, what); return; }
            var r = p.Boxed ? _box : _r; if (r == null) return;
            var f = r.F; int at = what.IndexOf(':'); string head = at < 0 ? what : what.Substring(0, at), arg = at < 0 ? "" : what.Substring(at + 1);
            if (f.Open != "" && head is not "menu") { f.Open = ""; p.Light = true; }
            switch (head)
            {
                case "yes": case "no": if (Answer(p, head == "yes") is { } b) b.SimulateButtonClick(false); else Leave("FM's button not found"); return;
                case "plan": p.MenuAt = Beat.Count; p.MenuFrom = Time.realtimeSinceStartup; return;
                case "adv": f.AdviceAt = Math.Clamp(f.AdviceAt + (arg == "+" ? 1 : -1), 0, Math.Max(0, f.Advice.Count - 1)); r.A.Version++; return;
                case "do": case "sort": Advice(p, r, arg, head == "do"); return;
                case "go": if (Way(p) is { } way) way.SimulateButtonClick(false); else { Note("FM's way to the opposition instructions was not found"); } return;
                case "close": p.Shutting = true; Shut(p); return;
                case "leave": if (f.Done && p.Do == null && p.LeaveAt < 0 && Meant(p)) { p.Shutting = true; LeaveBy(p, r); } return;
                case "menu": f.Open = arg; p.Light = true; return;
                case "grp":
                    if (!int.TryParse(arg, out int g) || g < 0 || g >= GroupButtons.Count) return;
                    r.Chose = f.Said = ""; r.Kept = null; Turn(p, r); Watch(p); GroupButtons[g].SimulateButtonClick(false);
                    if (g < f.Groups.Length) { f.Group = g; f.GroupKey = GroupKeys[g]; f.Alone = GroupKeys[g] == GroupNames[^1]; p.GroupTill = Time.realtimeSinceStartup + 0.35f; p.Light = true; } p.NextLook = 0; return;
                case "pick": if (int.TryParse(arg, out int row)) Pick(p, r, row); return;
                case "say":
                    if (r.Meet is { Good: false } || p.Do != null || p.Meet == MeetKind.Agent && !QuickRule.Meant(Time.realtimeSinceStartup - p.StandAt) || Find(r, arg) is not { } s) return;
                    p.Do = new Press { Path = arg, Text = s.Say.Text, Parent = s.Parent, Item = s.Item, From = Time.realtimeSinceStartup };
                    // seen at once, before FM has said anything to it
                    if (s.Item < 0 && (arg.StartsWith("opt") || arg.StartsWith("req"))) { r.Chose = s.Say.Text; if (r.Room != null) { r.Room.Turn++; if (f.Says.Sum(q => q.Head ? q.In.Count : 1) < 2) r.Room.Acts.Add(r.Chose); } r.Kept = f.Says.ToList(); f.Said = r.Chose; p.Light = true; p.PressedAt = Time.realtimeSinceStartup; _brisk = QuickRule.Brisk(p.PressedAt - _lastPress); _lastPress = p.PressedAt; if (r.Meet != null) r.Meet.Owed = r.Chose; }
                    return;
            }
        }
        catch (Exception e) { Leave($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // FM's answers: the box before the match has one pair of them, Instant Result one for a match that is on and one for before it
    private static SIButton Answer(Page p, bool yes)
    {
        SIButton Of(VisualElement e, int depth)
        {
            if (depth > 40 || e.resolvedStyle.display == DisplayStyle.None) return null;
            if (e.name is { } n && n.StartsWith(yes ? "button-primary-label-" : "button-secondary-label-")) return First<SIButton>(e, 0);
            for (int i = 0; i < e.hierarchy.childCount; i++) if (Of(e.hierarchy[i], depth + 1) is { } hit) return hit;
            return null;
        }
        return p.Fm.Count > 0 && ClubStage.Showing(p.Fm[0]) ? Of(p.Fm[0], 0) : null;
    }
    private static SIButton Ok(Page p) => Lone(p, "Ok");
    private static SIButton Lone(Page p, string name) => p.Panel.Q(name, (string)null) is { } e && ClubStage.Showing(e) ? First<SIButton>(e, 0) : null;
    private static string Reads(VisualElement e) => e != null && First<TextElement>(e, 0) is { } t ? Fm.Text(t.text ?? "").Trim() : "";

    // ---- somebody picked can't play (TeamGaps.cs) -----------------------------------------------------------------------------------------------------------

    private static void Gap(Page p, float now)
    {
        var g = p.Gaps; g.Tick(now); if (g.Lost != null) { Leave(g.Lost); return; }
        if (!g.Ready) { if (now - p.From > 2 * GiveUp) Leave("the players were not read in time"); return; }
        if (p.Built != g.Version && !p.View.Busy) { p.Built = g.Version; p.View.Show(TeamGapsPlan.Page(g.F, p.W, p.H).Zoom(p.K)); }
        bool done = p.View.Pump(p.Shown ? 3 : 12); Faded(p, now);
        if (!done || p.Shown || p.Built < 0) return;
        p.Shown = true; p.FadeFrom = Beat.Clock; _faults = 0; Note($"{Called[Gaps]}: shown {(now - p.From) * 1000:0} ms after FM's, {p.View.Made} elements");
    }
    private static void Chosen(Page p, string what)
    {
        if (what != "ok") { p.Gaps.Clicked(what); return; }
        // everybody replaced, FM asks in the same box whether to go on to the match: ours for that comes in its place
        if (Answer(p, true) != null) { p.Gaps.End(); p.Gaps = null; p.Which = Box; p.Shown = false; p.Built = -1; p.From = Time.realtimeSinceStartup; return; }
        if (Ok(p) is { } b) b.SimulateButtonClick(false); else Leave("FM's button not found");
    }

    // ---- Instant Result: FM's list of match plans -----------------------------------------------------------------------------------------------------------

    // What it says, and once ours was pressed: FM's own list, moved under ours out of sight and then opened (as MatchShape.Choosing)
    private static void Planned(Page p, float now)
    {
        if (p.Menu?.panel == null) p.Menu = p.Panel.Q("MatchPlanPresetDropdown", (string)null)?.TryCast<SIDropdown>();
        string says = p.Menu != null && ClubStage.Showing(p.Menu) && p.Menu.layout.height > 4 ? Reads(p.Menu) : "";
        if (_box is { } r && says != p.Plan) { p.Plan = r.F.Plan = says; r.A.Version++; }
        if (p.MenuAt < 0 && !p.MenuOpen) return; var fm = p.Fm[0];
        void Over() { p.MenuAt = -1; p.MenuOpen = false; fm.style.translate = StyleKeyword.Null; }
        if (p.Menu?.panel == null) { Over(); return; }
        if (p.MenuOpen) { if (now - p.MenuFrom > 0.3f && !p.Menu.IsOpen) Over(); return; }
        if (now - p.MenuFrom > 2f) { Note("the list of match plans did not open"); Over(); return; }
        if (!FmMenu.Free(ref p.MenuAt)) return;
        var at = MatchCardsPlan.PlanAt(_box.F, p.W, p.H); var o = p.Host.worldBound; var c = p.Menu.worldBound; var t = new Vector2(o.x + at.X * p.K, o.y + (at.Y + at.H) * p.K);
        if (Math.Abs(c.x - t.x) < 1 && Math.Abs(c.yMax - t.y) < 1) { p.Menu.ShowDropdown(); p.MenuOpen = true; p.MenuFrom = now; return; }
        var was = fm.resolvedStyle.translate; fm.style.translate = new StyleTranslate(new Translate(was.x + t.x - c.x, was.y + t.y - c.yMax));
    }

    // Staff advice: FM's row that says the same
    private static void Advice(Page p, Reading r, string row, bool doIt)
    {
        if (!int.TryParse(row, out int i) || i >= r.Events.Count) return;
        var t = r.Events[i]; string words = t.Said;
        if (doIt && Did.Contains(words)) return;
        var all = new List<VisualElement>(); Rows(p.Fm[0], all, 0);
        var hit = all.FirstOrDefault(e => OppReport.Says(e, words, 0)) ?? (i < all.Count ? all[i] : null);
        if (hit?.Q(doIt ? "DoItDugoutEvent" : "tactic", (string)null)?.TryCast<SIButton>() is { } b)
        {
            b.SimulateButtonClick(false);
            if (!doIt) return;
            // FM takes it without a word and leaves the advice standing: said here, and what is set against theirs read again
            Did.Add(words); r.A.Version++; float now = Time.realtimeSinceStartup; r.OrdersAt = now + 0.3f; r.OrdersEnd = now + 3f;
        }
        else Leave("FM's button for the advice not found");
        static void Rows(VisualElement e, List<VisualElement> into, int depth)
        {
            if (e.name == "BindingExpect_MatchDugoutEvent_PreMatchAdvice") { into.Add(e); return; }
            for (int k = 0; depth < 60 && k < e.hierarchy.childCount; k++) Rows(e.hierarchy[k], into, depth + 1);
        }
    }

    // FM's tile of the opposition instructions opens them
    private static SIButton Way(Page p)
    {
        VisualElement Tile(VisualElement e, int depth)
        {
            if ((e.name ?? "").Contains("OppositionInstructions")) return e;
            for (int k = 0; depth < 14 && k < e.hierarchy.childCount; k++) if (Tile(e.hierarchy[k], depth + 1) is { } h) return h;
            return null;
        }
        var t = Tile(p.Fm[0], 0);
        return t == null ? null : t.Q("title-link-button", (string)null)?.TryCast<SIButton>() ?? First<SIButton>(t, 0);
    }

    // The innermost button with that text, of those FM shows (a row holds a simple button, a drop-down and a heading, two of them out of use)
    private static SIButton Said(VisualElement e, string text, int depth)
    {
        if (e == null || depth > 70 || e.resolvedStyle.display == DisplayStyle.None) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Said(e.hierarchy[i], text, depth + 1) is { } hit) return hit;
        return e.TryCast<SIButton>() is { } b && b.enabledInHierarchy && OppReport.Says(b, text, 0) ? b : null;
    }

    private static (Say Say, string Parent, int Item)? Find(Reading r, string path)
    {
        foreach (var s in r.Again >= 0 ? r.Was.All : r.Now.All)
        {
            if (s.Path == path) return (s, "", -1);
            for (int j = 0; j < s.In.Count; j++) if (s.In[j].Path == path) return (s.In[j], s.Menu ? s.Text : "", s.Menu ? j : -1);
        }
        return null;
    }

    // What there is to say and how it was taken: other after a press that FM took
    private static string Sign(Reading r) => $"{r.Now.Done}{r.Now.Finished}{r.Now.Asked}{r.Now.Question}|{string.Join("|", r.Now.Opts.Concat(r.Now.Reqs).Select(s => s.Text + s.In.Count + s.Off + s.In.Count(q => q.Off)))}|{string.Join(",", r.Heard.Select(h => h.Took + h.Level))}";

    // A press is made on FM's own button. Its lists make only the rows in view, so they are scrolled through until it is there.
    private static void Pressed(Page p, Reading r, float now)
    {
        var d = p.Do;
        if (d.Sent)
        {
            bool heard = r.Again < 0 && Sign(r) != d.Before;
            if (heard || p.Turns != d.Turns)
            {
                if (_notes < 300) Note($"{Name(p)}: said{(p.Which == Talk && r.F.GroupKey != "" ? $" to {r.F.GroupKey}" : "")}, {(heard ? "FM answered" : "FM's page changed")} after {(now - d.From) * 1000:0} ms");
                p.Do = null; r.A.Version++;
            }
            else if (now - d.From > 4f) { p.Do = null; Leave("nothing came of the press"); }
            return;
        }
        if (r.Again >= 0) return;       // (what it is held against has to be whole; some tenths of a second at most)
        if (now < d.Next || p.Window && !p.Took && now - p.From < OpeningRule.Cap && !Rests(p)) return;      // (FM's own window is still opening: it is pressed once it stands)
        var root = p.Panel.Q("SpeakToContainerExpect", (string)null) ?? p.Fm[0];
        if (d.Item >= 0)
        {
            var lists = new List<SIDropdown>(); Every(root, lists);
            var hit = lists.FirstOrDefault(l => OppReport.Says(l, d.Parent, 0));
            if (hit != null && d.Item < hit.ChoicesCount) { Send(); hit.TriggerSelectionEvent(d.Item); return; }
        }
        else if (Said(root, d.Text, 0) is { } b) { Send(); b.SimulateButtonClick(false); return; }
        void Send() { Watch(p); d.Before = Sign(r); d.Turns = p.Turns; d.Sent = true; d.From = now; Times(p, "after the answer"); }
        d.Next = now + 0.034f;
        if (d.Path.StartsWith("more") && !d.Opened)
        {
            // FM's additional actions stand behind a heading that opens them
            d.Opened = true;
            var c = new List<SICheckBox>(); Every(root, c);
            if (c.Count > 0) { c[^1].Value = true; d.Next = now + 0.1f; return; }
        }
        if (d.Tries++ > 24 || now - d.From > 1.6f) { p.Do = null; Leave($"FM's button for \"{(d.Text.Length > 40 ? d.Text.Substring(0, 40) : d.Text)}\" not found"); return; }
        var scrolls = new List<ScrollView>(); Every(root, scrolls);
        foreach (var s in scrolls) try { float most = s.verticalScroller?.highValue ?? 0; if (most > 1) s.scrollOffset = new Vector2(0, most * (d.Tries % 9) / 8f); } catch { }
    }

    // Others are to be spoken to: the lines on the screen are still those for the ones before, and can't be pressed until FM's new ones are in (or, where they are the
    // same and nothing comes, a moment later)
    private static void Turn(Page p, Reading r) { r.F.Turning = true; p.TurnTill = Time.realtimeSinceStartup + 0.7f; }

    // One player more or less to speak to: in FM's own table, whose choice FM goes by
    private static void Pick(Page p, Reading r, int row)
    {
        StreamedTable t = null;
        foreach (string n in new[] { "PreMatchTable", "InMatchTableFM" }) if (p.Panel.Q(n, (string)null) is { } e && ClubStage.Showing(e) && e.TryCast<StreamedTable>() is { } x) { t = x; break; }
        int at = t == null ? -1 : t.ViewIndexOfSourceIndex(row);
        if (at < 0 || t.ListElement?.SelectionInternal is not { } sel) { Leave("FM's list of players can't be chosen from here"); return; }
        r.Chose = r.F.Said = ""; r.Kept = null; Turn(p, r); Watch(p);
        sel.Toggle(at);      // (tells FM of it too: Selection.Toggle, unlike ToggleWithoutNotify)
        // ticked at once; FM's own word on it comes with the next reading
        if (r.F.Us.Eleven.Concat(r.F.Us.Bench).FirstOrDefault(m => m.Row == row) is not { } man) return;
        man.Picked = !man.Picked; if (!r.Picked.Remove(man.P.Name)) r.Picked.Add(man.P.Name); p.Light = true;
    }

    // ---- what FM's page behind says --------------------------------------------------------------------------------------------------------------------------

    private const float HoldFor = 0.7f, Still = 0.05f; private const int MostReads = 240;

    // FM's page as it stands, taken before something is pressed on it: what differs from here on came of that
    private static void Watch(Page p) { p.Said = FmSays(p, true); p.TurnedAt = -1f; p.EchoAt = 0; p.BusyTill = Time.realtimeSinceStartup + 6f; }

    private static bool _walked;
    // One number for all the words on it. anew: its elements are looked for once more (its lists make rows as they fill)
    private static int FmSays(Page p, bool anew)
    {
        if (anew || p.Texts.Count == 0)
        {
            // going through the whole page costs far more than reading the words found: the next time so much later that it stays a small part
            long from = System.Diagnostics.Stopwatch.GetTimestamp();
            p.Texts.Clear(); foreach (var e in p.Fm) Every(e, p.Texts, -20);
            float took = (System.Diagnostics.Stopwatch.GetTimestamp() - from) / (float)System.Diagnostics.Stopwatch.Frequency;
            p.WalkAt = Time.realtimeSinceStartup + Mathf.Clamp(took * 40f, 0.1f, 0.6f);
            if (!_walked) { _walked = true; Note($"FM's page behind has {p.Texts.Count} texts, gone through in {took * 1000:0.0} ms"); }
        }
        var h = new HashCode(); bool gone = false;
        foreach (var t in p.Texts) try { if (t.panel != null) h.Add(t.text ?? ""); else gone = true; } catch { }
        // words that have left the page: FM has made a part of it again
        return gone && !anew && Time.realtimeSinceStartup >= p.WalkAt - 0.1f ? FmSays(p, true) : h.ToHashCode();
    }

    // FM's page moves on: with a press, or as those spoken to answer one after the other. As soon as it stands still for a moment, all that is
    // said is read anew from the very talk or interview it shows. Thirty looks a second after a press, else two.
    private static void Echo(Page p, Reading r, float now)
    {
        if (r.Again >= 0) Settle(p, r, now); else if (r.F.Turning && now > p.TurnTill) { r.F.Turning = false; p.Light = true; }
        if (!p.Shown || now < p.EchoAt) return;
        bool busy = now < p.BusyTill || p.TurnedAt >= 0;
        bool asked = p.Do is { Sent: true } && p.Which == Interview && p.Meet != MeetKind.Agent;      // (an agent's window goes, and another comes)
        p.EchoAt = asked && now - p.Do.From < 0.4f ? now : now + (busy ? Quick : 0.5f);
        // a talk read ahead on Team News was asked of what FM had then
        if (!p.Own && now - p.From > 0.25f) { p.Own = true; p.Said = FmSays(p, true); Speaking(p, r, p.Which == Talk, true); return; }
        int said = FmSays(p, busy && now >= p.WalkAt);
        if (p.Said == 0) { p.Said = said; return; }
        if (said != p.Said)
        {
            p.Said = said; p.Turns++;
            // FM has gone on after an answer: read in this very frame. Should more of its page change after that, it is read once more
            if (asked && r.Again < 0 && p.Reads < MostReads) { p.TurnedAt = -1f; p.Reads++; p.Soon = true; Speaking(p, r, false, true); return; }
            p.TurnedAt = now; p.EchoAt = now + Quick; return;
        }
        if (p.TurnedAt < 0 || now - p.TurnedAt < Still || r.Again >= 0 || p.Reads >= MostReads) return;
        p.TurnedAt = -1f; p.Reads++; p.Soon = false;
        Speaking(p, r, p.Which == Talk, true);
    }

    // What was read once more is in: the page may show it
    private static void Settle(Page p, Reading r, float now)
    {
        bool talk = p.Which == Talk, all = r.To.A is { Empty: true } && r.AllIn && (talk ? r.Heard.Count > 0 : r.Now.Question != "" || r.Now.Done || r.Meet != null && Some(r));
        bool other = !talk && QuickRule.Other(r.Was.Question, r.Now.Question, Offered(r.Was), Offered(r.Now), r.Now.Done);
        if (!QuickRule.In(all, other, p.Soon, now - r.Again, HoldFor)) return;
        int took = 0, table = 0; var w = r.Now;
        if (talk)
        {
            took = r.Heard.Count(h => h.Took != "");
            if (r.Chose != "" && took == 0) table = FromTable(p, r);
        }
        else
        {
            // nothing more is asked: over, unless FM's page still offers what it did
            if (r.Meet != null) Kept(r); else if (w.Question == "" && !w.Done) w.Done = !r.Was.All.SelectMany(s => s.Head ? s.In : new List<Say> { s }).Any(s => s.Text != "" && Said(p.Fm[0], s.Text, 0) != null);
            if (r.Chose != "" && r.Was.Question != "" && (w.Done || w.Question != r.Was.Question)) { r.F.Past.Add((r.Was.Question, r.Chose)); r.Room?.Past.Add((r.Was.Asker, r.Was.Question, r.Chose)); }
            if (p.Do == null) { r.Chose = ""; r.Kept = null; }
        }
        if (p.Reads < 40) Note($"{Name(p)}: read again in {(now - r.Again) * 1000:0} ms{(all ? "" : " (not all came)")}: {w.Count}{(talk ? $", {(r.F.GroupKey == "" ? "no group chosen" : r.F.GroupKey)}, {r.Heard.Count} to speak to{(r.F.Alone ? $", {r.Picked.Count} chosen" : "")}, {took} reactions{(table > 0 ? $" and {table} from FM's table" : "")}, squad talk {(w.Done ? "given" : "to come")}{(w.Finished ? ", all over" : "")}" : $", question {w.Asked} of {w.Of}{(w.Done ? ", done" : "")}")}");
        r.Again = -1f; r.Was = new(); r.A.Version++; p.Soon = false; p.StandAt = now;
    }
    // All there is to answer, in words
    private static List<string> Offered(Spoken w) => w.Opts.Concat(w.Reqs).SelectMany(s => s.Head ? s.In : new List<Say> { s }).Select(s => s.Text).ToList();

    // How they took it as FM's own table on the page behind has it, where FM doesn't say it when asked: of the rows it has made
    private static int FromTable(Page p, Reading r)
    {
        int n = 0;
        foreach (string name in new[] { "PreMatchTable", "InMatchTableFM" })
        {
            if (p.Panel.Q(name, (string)null) is not { } t || !ClubStage.Showing(t)) continue;
            var cells = new List<VisualElement>(); Cells(t, cells, 0); var words = new List<TextElement>(); Every(t, words);
            foreach (var h in r.Heard)
            {
                if (!h.M.P.Is || h.Took != "" || words.FirstOrDefault(w => OppReport.Plain(w.text) == h.M.P.Name) is not { } who) continue;
                float y = who.worldBound.center.y;
                if (cells.FirstOrDefault(c => Math.Abs(c.worldBound.center.y - y) < 8) is { } cell && First<TextElement>(cell, 0) is { } s && OppReport.Plain(s.text) is { Length: > 1 } took) { h.Took = took; n++; }
            }
        }
        return n;
        static void Cells(VisualElement e, List<VisualElement> into, int depth)
        {
            if (e.name == "TextColourSetter") { into.Add(e); return; }
            for (int i = 0; depth < 60 && i < e.hierarchy.childCount; i++) Cells(e.hierarchy[i], into, depth + 1);
        }
    }

    // ---- on screen --------------------------------------------------------------------------------------------------------------------------------------------

    // At a break: the match as the report just before had it. FM says with the talk whether it is one before the match, at half-time or after it
    private static BreakFacts AtBreak(Page p, Reading r) => p.Which == Talk && MatchBreak.Seen is { } s && (r is not { Final: true, Timed: true } || !r.Early && s.Over == r.Late) ? s : null;

    private static void Show(Page p, DayFacts f, bool still = false)
    {
        p.Light = false; float now = p.DrawnAt = Time.realtimeSinceStartup; f.Brisk = _brisk && QuickRule.Brisk(now - _lastPress); f.Fresh = f.Said != "" && QuickRule.Fresh(now - p.PressedAt);
        p.View.Show((p.Which switch
        {
            LineUp => MatchCardsPlan.LineUp(f, p.Home, p.W, p.H), Table => MatchCardsPlan.League(f, p.W, p.H), Box => MatchCardsPlan.Box(f, p.W, p.H), Instant => MatchCardsPlan.Instant(f, p.W, p.H), News => MatchDayPlan.Build(f, p.W, p.H), _ => p.Meet is { } kind ? Drawn(p, kind, f, still) : p.Room ? MatchGrid.PressRoom(_r?.Room is { } q && q.Day == f ? q : new RoomFacts { Day = f }, p.W, p.H, still) : MatchGrid.Speak(f, p.Which == Talk, p.W, p.H, still),
        }).Zoom(p.K));
    }

    // The panels of a talk or an interview stand in their places from the first moment on, with all that is known by then; what is said comes into them
    private static void Framed(Page p, Reading r)
    {
        if (p.Took) { p.View.Pump(6); return; }       // the window before is on the screen, and stays as it is until all of this one is known
        if (p.Meet is MeetKind.Chat or MeetKind.Agent && !p.Shown && r?.Meet?.Sure != true) return;       // (one with somebody else stays FM's)
        if (!p.Framed && !p.View.Busy)
        {
            p.Framed = true; DayFacts f;
            // the page just before had all but what is said here
            if (r is { Filled: true } or { Final: true, Sides: true }) { Whole(p, r); f = r.F; f.Says.Clear(); }
            else
            {
                f = new DayFacts { Ready = false, Room = p.Room };
                if (!p.Room && (p.After ? MatchBreak.Kept : AtBreak(p, r)) is { } k) { f.Report = k; f.OursHome = k.Now.OursHome; f.Home.H = k.Stage.Home; f.Away.H = k.Stage.Away; f.League = k.Stage.League; f.Score = k.Score; f.Over = k.Over; f.Stage = k.Called; }
            }
            bool all = f.Settled; f.Settled = false; Show(p, f, true); f.Settled = all;
        }
        p.View.Pump(12);
    }

    private static void Paint(Page p, Reading r, float now)
    {
        float since = now - p.From;
        if (!p.Shown)
        {
            bool some = (r.Room != null || (r.Boxed ? r.Own.H.Team.Is && r.Opp.H.Team.Is : r.F.Home.H.Team.Is && r.F.Away.H.Team.Is)) && (p.Which switch
            {
                LineUp => r.Side[p.Home ? 0 : 1].ElevenIn && p.Known, Table => r.F.Table.Count > 0 && p.Known, Talk => r.MenIn && r.F.Groups.Length > 0, Interview => r.Room != null ? Some(r) : r.Now.Question != "", _ => true,
            });
            if (p.Boxed && DayRule.Box(Answer(p, true) != null, p.Which == Box && p.W >= TeamGapsPlan.BoxW + 40 && Ok(p) != null, p.Which == Box && Lone(p, "OpenWizard") != null, since, TeamGaps.Expected) is var asks && asks != DayRule.Asks.Goes)
            {
                // somebody picked can't play: the same box of FM's with one button, and then ours with the players
                if (asks == DayRule.Asks.Gaps) { _box?.End(); _box = null; p.Which = Gaps; p.From = now; Words(p, r.F); p.Gaps = TeamGaps.Of(p.Panel, r.F.Title, Reads(Ok(p)), now); }
                else if (asks == DayRule.Asks.Pieces) Leave("the set pieces are to be set up first");
                else if (asks == DayRule.Asks.Else) Leave("FM asks something else here");
                return;
            }
            // from inside a match there is no next fixture to head it with
            if (p.Which == Instant && MatchMode.Live) { Leave("asked in a match"); return; }
            if (r.Meet != null) { if (r.Meet.Quick && !r.Meet.Sure || !r.Meet.Good) some = false; }
            if (!some && since > GiveUp) { Leave($"not enough came (not answered: {r.Missing})"); return; }
            if (p.ComesIn && !p.Inked) p.Inked = Tip.Font(p.Panel, p.Host);
            if (!some || !r.Final && since < (p.Card || p.Boxed ? CardAt : FirstAt)) { if (p.Speaks) Framed(p, r); return; }
        }
        int v = r.Version;
        if (r.Again < 0 && p.Built != v && !p.View.Busy && (p.Built < 0 || now - p.DrawnAt >= (p.Speaks ? Quick : Pause)))
        {
            p.Built = v;
            Whole(p, r); r.Filled |= p.Speaks && r.Final;
            if (p.Boxed) Words(p, r.F);
            Show(p, r.F, !p.Framed); p.Framed = true;
        }
        // (the other answers step back only when FM takes its time)
        else if (r.F.Fresh && !QuickRule.Fresh(now - p.PressedAt) && !p.View.Busy) Show(p, r.F);
        // what was pressed shows at once, while FM's answer to it is still to come or being read: nothing but that is new
        else if (p.Light && p.Built >= 0 && !p.View.Busy) Show(p, r.F);
        bool done = p.View.Pump(!p.Shown ? 12 : p.Speaks ? now - p.PressedAt < 1 ? 6 : 3 : 1.5);
        Faded(p, now);
        if (!done || p.Shown || p.Built < 0) return;
        p.Shown = true; p.ShownAt = p.StandAt = now; if (!p.Speaks) p.FadeFrom = Beat.Clock; _faults = 0;
        if (_notes < 300) Note($"{Name(p)}: shown {since * 1000:0} ms after FM's, {p.W:0} x {p.H:0} times {p.K:0.00}, {p.View.Made} elements{(p.Took ? " in the window before" : "")}{(r.Final ? "" : " (still open: " + r.Missing + ")")}");
    }

    private static void Faded(Page p, float now)
    {
        if (p.ComesIn && !p.Inked) p.Inked = Tip.Font(p.Panel, p.Host);      // FM's screen as a whole has no font, and its panel has one from its first layout on
        if (p.ComesIn && p.Shown && p.FadeFrom < 0 && (p.Inked || !p.Loose) && OpeningRule.May(Faces.All(p.Host), now - p.ShownAt)) { p.FadeFrom = Beat.Clock; if (_notes < 300) Note($"{Name(p)}: on the screen {(now - p.From) * 1000:0} ms after FM's, {(now - p.ShownAt) * 1000:0} ms after its words, before FM's own stands"); }
        if (p.FadeFrom < 0) return;
        float k = Fade.Enabled ? Mathf.Clamp01((float)((Beat.Clock - p.FadeFrom) / (p.ComesIn ? OpeningRule.Comes : FadeIn))) : 1;
        Seen(p, k); if (k >= 1) { p.FadeFrom = -1; p.ComesIn = false; }
    }

    // FM's own words in the box
    private static void Words(Page p, DayFacts f)
    {
        string Of(string name) => p.Panel.Q(name, (string)null)?.TryCast<TextElement>() is { } t ? Fm.Text(t.text ?? "").Trim() : "";
        f.Title = Of("dialog-description");
        f.Heading = Of("dialog-title"); f.Yes = Reads(Answer(p, true)); f.No = Reads(Answer(p, false));
    }
}
