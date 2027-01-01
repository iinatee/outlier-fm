using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.CompStatsRule;

namespace Outlier;

// 0.18, Competition Analytics (CompStatsRule has the why): one page in two places. In the Data Hub it is a tab of its own, after Player Analytics
// (HubHeader), with the competitions the club is in to choose from; and it stands in the place of any competition's own Stats, of that one alone.
//
//  * A competition is read in two goes: its table, FM's five lists of players and its list of teams by goals; then the names of those who will be seen, and,
//    where FM's lists of teams count the same games as the table, their expected goals, clean sheets and cards. A cup's count its qualifying rounds too, so
//    there only the table speaks for the teams. Only numbers of figures seen in FM's own lists are asked for.
//  * What the Data Hub's graphs say of every club (ClubFigures) makes the tabs Attack, Passing and Defence. They are read as the graphs are drawn; when the
//    page is opened before that, FM is asked for its graphs' figures. Kept over a Continue for as long as the table has the same games.
//  * Read ahead a moment after the Data Hub is open, then kept (four competitions) until a Continue; then what is known is shown and read again behind it.
//  * FM's part of the Data Hub stays where it is, out of sight; its tab switch is never told of ours.
// Read only. [Views] CompetitionStats. Log: "compstats:".
internal static class CompStats
{
    private const string Part = "compstats", TeamPart = "frame-states-stats_team", ManPart = "frame-states-stats_player", Switch = "HasStartedSwitch";
    private const float HoldCap = 1.2f, FirstAt = 0.7f, Quiet = 0.3f, Cap = 6f, Gone = 20f, Every = 0.3f, Turn = 0.35f, AheadAt = 1.5f;
    private const int Kept = 4, MostMen = 1600, MostTeams = 160;
    // The Data Hub's tab: after FM's seven (0 to 6)
    internal const int HubTab = 7;

    private static readonly (int Type, string Key)[] ManTypes = { (2, "goals"), (5, "assists"), (27, "rat"), (12, "pom"), (20, "cs") }, TeamTypes = { (54, "xg"), (55, "xga"), (41, "cs"), (24, "yel"), (25, "red"), (28, "poss") };
    private const int TeamGoals = 15;

    private sealed class Man_ { public CsPlayer P = new(); public TypedValue Src; public CsTeam Team; public bool Asked; }

    // One competition, as FM answers
    private sealed class Reading
    {
        public readonly CsFacts F = new(); public ClubAsk A = new(Part); public TypedValue Comp; public ClubAsk.Place At;
        public float From, StillAt; public int Was = -1, Go, Bump, Graphs = -1, Season = -1; public bool Old, Begun = true;
        public readonly List<CompRow> Table = new(), Other = new();              // Other: of a stage that is not the present one
        public readonly Dictionary<(int, int), CsTeam> Teams = new(); public readonly Dictionary<(int, int), Man_> Men = new();
        public readonly Dictionary<CsPlayer, Man_> By = new(); public readonly Dictionary<string, int> Rows = new();
        public bool Any => F.Teams.Count > 0 || F.Players.Count > 0;
    }

    // A place the page is shown in
    private sealed class Site
    {
        public bool Hub, Shown, Asked; public readonly CsPick Pick = new(); public Reading R, Next; public ClubView View; public float W, H, K = 1, OpenedAt, DrawnAt, Look; public int Built = -1, Tint = -1, Pages; public bool Pressed;
    }
    private static readonly Site Own = new(), Hub = new() { Hub = true };
    private static readonly ClubWatch Watch = new("BindingRoot", "comp", Switch, s => Frame(s) != null);
    private static readonly ClubStage Stage = new("olr-stats", "compstats", s => Clicked(Own, s)) { Home = true };
    private static readonly List<Reading> Seen = new();
    private static VisualElement _found, _left;
    private static bool _broken, _held, _ours;
    private static float _goneAt = -1f;
    private static int _faults, _notes;

    private static void Note(string s) { if (_notes++ < 40) Out.Line($"{Part}: {s}"); }
    private static bool Wanted => !_broken && Settings.On("CompetitionStats") && !Settings.PartOff(Part) && !MatchMode.Live;
    internal static bool Wants(string name) => name is TeamPart or ManPart;

    public static void NewSave()
    {
        Drop(); HubGone(); Watch.Drop(); foreach (var r in Seen) r.A.End(); Seen.Clear(); _left = null; Own.R = Hub.R = null;
        _compsA?.End(); _compsA = null; Comps.Clear(); _compsAt = -1f; _chosen = null; _ahead?.A.End(); _ahead = null; _graphs?.End(); _graphs = null; _graphsAsked = false; Known.Clear();
        foreach (var b in Books) b.A.End(); Books.Clear();
    }
    public static void Stale() { foreach (var r in Seen) r.Old = true; if (Own.R != null) Own.R.Old = true; if (Hub.R != null) Hub.R.Old = true; if (_ahead != null) _ahead.Old = true; _compsOld = true; _graphsAsked = false; }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { _ours = true; Notice(Frame(p)); }
            if (_found != null) Page(now);
            else if (Stage.On) Live(now);
            HubTick(now);
            if (Books.Count > 0 && Idle.Take(now, out long until)) Listen(now, until);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults;
            Note($"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            foreach (var s in new[] { Own, Hub }) if (s.R != null) { s.R.A.End(); Seen.Remove(s.R); s.R = null; }
            try { HubGone(); } catch { }
            try { if (_found != null || Stage.On) LeaveToFm("FM's page shown"); } catch { }
        }
    }

    // ---- a competition's own Stats --------------------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement Frame(VisualElement s) => s.Q(TeamPart, (string)null) ?? s.Q(ManPart, (string)null);

    public static bool Opened(VisualElement element)
    {
        if (element == null || !Wanted) return false;
        _held = _ours = false;
        if (Watch.Opened(element, el => { Own.Shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }) is { } p) { _ours = true; Notice(Frame(p)); }
        return _held;
    }
    private static bool Ready() => _broken || Own.Shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting);

    public static void Notice(VisualElement frame)
    {
        if (frame == null || !Wanted || ClubStage.CardOf(frame) == null) return;
        if (_left != null && _left.Pointer == frame.Pointer && _left.panel != null) return;
        if (Stage.On && Stage.Found.Pointer == frame.Pointer || _found != null && _found.Pointer == frame.Pointer) return;
        Drop();
        _found = frame; _left = null; Own.OpenedAt = Time.realtimeSinceStartup;
    }

    private static void Drop()
    {
        Stage.Leave();
        Rest(Own); Own.View = null; Own.R = null;
        _found = null; _goneAt = -1f; Own.Built = -1; Own.Shown = false; Own.Pick.List = "";
    }
    // The page is not looked at: what was being read again is given up
    private static void Rest(Site s) { if (s.Next != null) { if (!Used(s.Next, s)) s.Next.A.End(); s.Next = null; } if (s.R is { } r && !r.F.Settled && !Used(r, s)) { r.A.End(); Seen.Remove(r); s.R = null; } }
    private static bool Used(Reading r, Site but) => (but == Own ? Hub : Own) is var o && (o.R == r || o.Next == r) || _ahead == r;

    private static void LeaveToFm(string why)
    {
        var f = _found ?? Stage.Found;
        Drop();
        _left = f;
        Note(why);
    }

    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - Own.OpenedAt > 2f) Drop(); return; }
        var card = ClubStage.CardOf(_found);
        if (card == null) { Drop(); return; }
        if (!ClubStage.Room(card, CompStatsPlan.MinW, CompStatsPlan.MinH, out float w, out float h, out float k)) { if (now - Own.OpenedAt > 3f) LeaveToFm("FM's page has no size: left as it is"); return; }
        if (!CompStatsPlan.Fits(w, h)) { if (now - Own.OpenedAt > 0.1f) LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {CompStatsPlan.MinW:0} x {CompStatsPlan.MinH:0}: FM's shown"); return; }
        var comp = Fm.Context(_found, "comp", out _, true);
        if (comp?.Get() == null) { if (now - Own.OpenedAt > 1f) LeaveToFm("no competition behind the page: FM's shown"); return; }
        if (!ClubOurs.Who(now)) return;
        if (!Stage.Mount(_found, card, w, h, k)) { LeaveToFm("FM's page is not made as expected: left as it is"); return; }
        _found = null; Own.View = Stage.View; Own.W = w; Own.H = h; Own.K = k;
        Begin(Own, Fm.Rewrap(comp), now);
        Live(now);
    }

    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone) Drop();
            return;
        }
        if (Stage.Found.panel == null) { Drop(); return; }
        if (_goneAt >= 0) { _goneAt = -1f; Own.Look = 0; Own.OpenedAt = now; }
        if (now >= Own.Look)
        {
            Own.Look = now + Every;
            var comp = Fm.Context(Stage.Found, "comp", out _, true);
            if (comp?.Get() != null && Own.R != null && !Same(comp, Own.R.Comp)) { Own.OpenedAt = now; Begin(Own, Fm.Rewrap(comp), now); }
            if (!Sized(Own, Stage.Card)) { LeaveToFm("the page became too small: FM's shown"); return; }
            if (ClubStage.Showing(Stage.Card)) Again(Own, now);
        }
        if (Own.R == null) return;
        Read(Own, now, Idle.ForPage(4));
        if (Own.R is { F: { Settled: true, None: false } } r && !r.Any && !Own.Shown) { Seen.Remove(r); LeaveToFm($"{r.F.Comp.Name}: FM gave no figures: its page shown"); return; }
        Paint(Own, now);
    }

    // The Data Hub's own padding is under the page too, as it is under the head
    private static bool Room(Site s, VisualElement of, out float w, out float h, out float k)
    {
        if (!s.Hub) return ClubStage.Room(of, CompStatsPlan.MinW, CompStatsPlan.MinH, out w, out h, out k);
        k = 1; w = of.layout.width; h = of.layout.height;
        if (!(w > 100 && h > 100)) return false;
        PageScale.Fit(w, h, CompStatsPlan.MinW, CompStatsPlan.MinH, out w, out h, out k); return true;
    }
    private static bool Sized(Site s, VisualElement of)
    {
        if (!Room(s, of, out float w, out float h, out float k) || Math.Abs(w - s.W) <= 0.5f && Math.Abs(h - s.H) <= 0.5f && Math.Abs(k - s.K) <= 0.002f) return true;
        if (!CompStatsPlan.Fits(w, h)) return false;
        s.W = w; s.H = h; s.K = k; s.Built = -1;
        if (s.Hub) { if (s.View != null) s.View.Small = k; } else Stage.K = k;
        return true;
    }

    // ---- the Data Hub's tab ----------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement _over, _under, _hubHost;      // ours, FM's part under the head, and what holds both
    private static bool _want, _lying;                        // the tab is the open one; ours is on the screen and FM's part is not
    private static float _leaveAt = -1f, _hubSeen = -1f;
    private static TypedValue _chosen;                        // the competition chosen last
    private static Reading _ahead;

    internal static bool HubCan => Wanted;
    // Each club's share of the ball in our league, where that has been read since the last Continue: FM's graphs don't have it (SeasonKeep)
    internal static Dictionary<string, double> Shares()
    {
        var r = Seen.LastOrDefault(q => q.F.Settled && !q.Old && Same(q.Comp, ClubOurs.Comp)); if (r == null) return null; var o = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase); foreach (var t in r.F.Teams) if (t.Who.Is && t.V.TryGetValue("poss", out double v) && v > 0) o[t.Who.Name] = v; return o.Count >= 4 ? o : null;
    }
    internal static bool HubOn => _want;
    internal static bool HubLies => _lying;

    internal static void HubShow()
    {
        if (!Wanted) { HubHeader.Again(); return; }
        _leaveAt = -1f;
        if (_want) { HubHeader.Mine(); return; }
        // the newest reading there is, one made ahead among them
        _want = true; Hub.OpenedAt = Time.realtimeSinceStartup; Hub.Shown = false; Hub.Built = -1; Hub.R = null; Hub.Pick.List = "";
        HubHeader.Mine();
    }
    // One of FM's tabs was pressed: ours stays until FM has turned to it, so nothing else is seen between
    internal static void HubLeave(bool turns) { if (!_want) return; if (turns) _leaveAt = Time.realtimeSinceStartup; else HubHide(); }
    internal static void HubTurned() { if (_want && _leaveAt >= 0f) HubHide(); }

    private static void HubHide()
    {
        _want = false; _leaveAt = -1f; Lie(false); Rest(Hub);
        HubHeader.Again();
    }
    private static void Lie(bool on)
    {
        if (_lying == on) return;
        _lying = on;
        try { if (on || _under?.panel != null && !OverTime.HubLies) _under.style.display = on ? DisplayStyle.None : StyleKeyword.Null; } catch { }
        if (on) OverTime.HubTurned();      // it stood until this one was there
        try { _over.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; if (on) Fade.In(_over, 0.12f); } catch { }
    }
    // The Data Hub has gone, or its head was made anew
    internal static void HubGone()
    {
        // asked for a moment ago on the Data Hub that comes in the place of this one (BackTo): it still is
        bool was = _want, keep = _want && _over == null && Time.realtimeSinceStartup - Hub.OpenedAt < 0.5f;
        if (_over != null) Lie(false);
        _want = keep; _leaveAt = -1f; _hubSeen = -1f;
        try { Hub.View?.Dispose(); } catch { }
        try { _over?.RemoveFromHierarchy(); } catch { }
        _over = _under = _hubHost = null; Hub.View = null; Hub.Built = -1; Hub.Shown = false;
        Rest(Hub);
        if (was && !keep) HubHeader.Again();
    }

    private static bool HubMount(VisualElement host, VisualElement under)
    {
        if (_over != null && _hubHost.Pointer == host.Pointer && _over.panel != null) return true;
        if (!Room(Hub, host, out float w, out float h, out float k) || !CompStatsPlan.Fits(w, h)) return false;
        BlackBox.Made("compstats");
        _hubHost = host; _under = under; Hub.W = w; Hub.H = h; Hub.K = k; Hub.Built = -1;
        _over = new VisualElement { name = "olr-comp-analytics" };
        var s = _over.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = w * k; s.height = h * k; s.backgroundColor = KeyFindings.Ground; s.display = DisplayStyle.None;
        Hub.View = new ClubView("olr-comp-analytics-view", Part, what => Clicked(Hub, what)) { Small = k };
        _over.Add(Hub.View.Root);       // no backdrop of the page's: the Data Hub has one plain ground
        ClubStage.Into(host, _over);
        Tip.Font(under, _over);
        return true;
    }

    private static void HubTick(float now)
    {
        if (_want && _leaveAt >= 0f && now - _leaveAt > Turn) HubHide();
        bool there = HubHeader.Place(HubTab, out var host, out var under);
        if (!there) { _hubSeen = -1f; if (_want && _over == null && now - Hub.OpenedAt > 3f) HubHide(); }
        if (!Wanted) { if (_want) HubHide(); return; }
        if (there && !_want) { Ahead(now); return; }
        if (!_want || !there) return;
        if (!HubMount(host, under)) { if (now - Hub.OpenedAt > 1.5f) { Note("the Data Hub has no room for the page"); HubHide(); } return; }
        if (!ClubOurs.Who(now) || !CompsIn(now)) { if (now - Hub.OpenedAt > 4f) { Note("FM names no club or competition: the tab is left"); HubHide(); } return; }
        if (now >= Hub.Look)
        {
            Hub.Look = now + Every;
            if (!Sized(Hub, host)) { HubHide(); return; }
            _over.style.width = Hub.W * Hub.K; _over.style.height = Hub.H * Hub.K;
            if (host.hierarchy.childCount > 0 && host.hierarchy[host.hierarchy.childCount - 1].Pointer != _over.Pointer) _over.BringToFront();
        }
        if (Hub.R == null || _chosen != null && !Same(_chosen, Hub.R.Comp)) Begin(Hub, _chosen ?? Comps[0].Comp, now);
        Again(Hub, now);
        Read(Hub, now, Idle.ForPage(4));
        Graphs(Hub.R, now);
        Paint(Hub, now);
        if (Hub.Shown) Lie(true);
    }

    // The Data Hub is open and nobody has asked for the page yet: its first competition is read little by little
    private static void Ahead(float now)
    {
        if (_hubSeen < 0f) _hubSeen = now;
        if (now - _hubSeen < AheadAt || !ClubOurs.Who(now) || !Calm.MayRead(Part) || !CompsIn(now)) return;
        var comp = _chosen ?? Comps[0].Comp;
        if (_ahead == null)
        {
            if (Seen.Any(r => Same(r.Comp, comp) && !r.Old)) return;
            _ahead = Start(comp, now);
        }
        if (!Idle.Take(now, out long until)) return;
        Follow(_ahead, null, now, until);
        if (_ahead.F.Settled) { Keep(_ahead); _ahead = null; }
    }

    // The competitions the club is in, its league first
    private sealed class In_ { public TypedValue Comp; public Named Who = new() { Kind = 2 }; public bool Begun = true; }
    private static readonly List<In_> Comps = new();
    private static List<In_> _compsNext = new();
    private static ClubAsk _compsA; private static float _compsAt = -1f; private static bool _compsOld; private static int _compsVersion;

    private static bool CompsIn(float now)
    {
        if (ClubOurs.Team == null) return false;
        if (_compsA == null && (Comps.Count == 0 && now - _compsAt > 2f || _compsOld))
        {
            _compsOld = false; _compsAt = now; _compsNext = new();
            var a = _compsA = new ClubAsk(Part) { At = ClubAsk.PlaceOf(null, ClubOurs.Team, null) };
            void One(TypedValue c)
            {
                if (_compsNext.Any(q => Same(q.Comp, c))) return;
                var q = new In_ { Comp = c }; _compsNext.Add(q);
                a.Named(c, "", q.Who, 2); a.Ask(c, "HasStarted", v => q.Begun = ClubAsk.Yes(v));
            }
            if (ClubOurs.Comp != null) One(ClubOurs.Comp);
            a.List(ClubOurs.Team, "CurrentComps", rows => { foreach (var c in rows) One(Fm.Rewrap(c)); }, most: 12);
        }
        if (_compsA != null)
        {
            _compsA.Pump(Idle.ForPage(2));
            if (_compsA.Empty && (_compsA.AllIn || now - _compsAt > 0.6f))
            {
                // one that has not begun has nothing to compare; the league stays, and says so
                var l = _compsNext.Where((q, i) => q.Who.Is && (q.Begun || i == 0)).ToList();
                if (l.Count > 0) { if (Comps.Count == 0) Note($"competitions: {string.Join(", ", l.Select(q => q.Who.Name))}{(_compsA.AllIn ? "" : "; not answered: " + _compsA.Missing)}"); Comps.Clear(); Comps.AddRange(l); _compsVersion++; }
                _compsA.End(); _compsA = null;
            }
        }
        return Comps.Count > 0;
    }

    // ---- what is asked of a competition -----------------------------------------------------------------------------------------------------------------------------------------------------

    private static bool Same(TypedValue a, TypedValue b)
    {
        if (a == null || b == null) return false;
        var (kind, no) = ClubAsk.Record(a);
        if (kind >= 0 && ClubAsk.Record(b) is { Kind: >= 0 } other) return other == (kind, no);
        try { return a.Equals(b); } catch { return false; }
    }

    private static void Begin(Site s, TypedValue comp, float now)
    {
        Rest(s);
        s.Built = -1; s.Asked = false;
        s.R = Seen.LastOrDefault(q => Same(q.Comp, comp));
        if (s.R == null && _ahead != null && Same(_ahead.Comp, comp)) { s.R = _ahead; _ahead = null; }
        s.R ??= Start(comp, now);
    }
    // A Continue went by since it was read: what is known stays on show until the new is whole
    private static void Again(Site s, float now) { if (s.R is { Old: true, F.Settled: true } && s.Next == null) s.Next = Start(s.R.Comp, now); }

    private static void Keep(Reading r)
    {
        foreach (var x in Seen.Where(x => x != r && Same(x.Comp, r.Comp)).ToList()) { if (x != Own.R && x != Hub.R) x.A.End(); Seen.Remove(x); }
        Seen.Remove(r); Seen.Add(r);
        while (Seen.Count > Kept) { var o = Seen.FirstOrDefault(x => x != Own.R && x != Hub.R); if (o == null) break; o.A.End(); Seen.Remove(o); }
    }

    private static void Read(Site s, float now, long until)
    {
        if (!s.R.F.Settled) { Follow(s.R, s.Pick, now, until); if (s.R.F.Settled) Keep(s.R); return; }
        if (s.Pick.List != "" && !s.Asked) { s.Asked = true; Names(s.R, s.Pick); }       // everybody in the list shown whole
        if (!s.R.A.Empty) s.R.A.Pump(until);
        if (s.R.A.Version != s.R.Was) { s.R.Was = s.R.A.Version; s.R.Bump++; }
        if (s.Next == null || !s.Shown) return;
        Follow(s.Next, s.Pick, now, until);
        if (!s.Next.F.Settled) return;
        if (s.Next.Any || !s.R.Any) { if (!Used(s.R, s)) s.R.A.End(); s.R = s.Next; Keep(s.R); s.Built = -1; s.Asked = false; } else { s.Next.A.End(); s.R.Old = false; }     // no answers this time: what is drawn stays
        s.Next = null;
    }

    // ---- which figures FM has -----------------------------------------------------------------------------------------------------------------------------------------------------
    //
    // FM lists its figures of a competition by number, a group at a time, and says each one's name. Once a session, for the log only: what further
    // columns and lists the page can have (owner 23 Dec 19:49: "Do we not want more stats?"). 0.17 stopped at the first answer and had none.
    private sealed class Book { public ClubAsk A = new(Part); public string Side = ""; public float From, StillAt; public int Was = -1; public readonly HashSet<int> Types = new(); public readonly SortedDictionary<int, string> Names = new(); public readonly List<string> Groups = new(); }
    private static readonly List<Book> Books = new();
    private static bool _listed;

    private static void Learn(TypedValue comp, float now)
    {
        _listed = true;
        foreach (string side in new[] { "PlayerStats", "TeamStats" })
        {
            var b = new Book { Side = side, From = now, StillAt = now }; Books.Add(b); var a = b.A; a.At = PlaceOf(comp);
            void One(double n)
            {
                int type = (int)n;
                if (double.IsNaN(n) || type < 0 || type > 2000 || b.Types.Count >= 200 || !b.Types.Add(type)) return;
                a.Text(comp, (side == "TeamStats" ? "TopTeamStat" : "PlayerTopStats") + ".ShortString", s => { if (s != "") b.Names[type] = s; }, false, PlaceOf(comp, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(-1))));
            }
            void Group(TypedValue group) => a.List(comp, side + "Type", rows =>
            {
                foreach (var row in rows) { double n = ClubAsk.Number(row); if (!double.IsNaN(n)) One(n); else a.Num(row, "PropertyValue", One, false); }
            }, false, PlaceOf(comp, ("statcategory", group)));
            a.List(comp, side + "DropdownCategories", rows =>
            {
                foreach (var row in rows)
                {
                    double n = ClubAsk.Number(row);
                    Group(Fm.Rewrap(row));
                    if (!double.IsNaN(n)) { Group(TypedValue.Create((int)n)); continue; }
                    a.Text(row, "DisplayValue", s => { if (s != "" && !b.Groups.Contains(s)) b.Groups.Add(s); }, false);
                    a.Num(row, "PropertyValue", v => Group(TypedValue.Create((int)v)), false);
                }
            }, false, most: 20);
        }
    }

    private static void Listen(float now, long until)
    {
        for (int i = Books.Count - 1; i >= 0; i--)
        {
            var b = Books[i];
            b.A.Pump(until);
            int v = b.A.Version + b.A.Count;
            if (v != b.Was) { b.Was = v; b.StillAt = now; }
            if (!b.A.Empty || now - b.From < 2f || (now - b.StillAt < 1f && now - b.From < 15f)) continue;       // most ways of asking are never answered: quiet for a second is all there is
            Books.RemoveAt(i);
            Out.Line($"{Part}: FM's list of {b.Side}: {b.Types.Count} numbers, {b.Names.Count} named; groups: {(b.Groups.Count == 0 ? "not named" : string.Join(", ", b.Groups))}");
            foreach (var part in b.Names.Select(q => q.Key + " " + q.Value).Chunk(30)) Out.Line($"{Part}: {b.Side}: {string.Join("; ", part)}");
            b.A.End();
        }
    }

    private static ClubAsk.Place PlaceOf(TypedValue comp, params (string, TypedValue)[] more) =>
        ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, more.Append(("comp", comp)).Append(("competition", comp)).ToArray());
    private static ClubAsk.Place Figure(Reading r, int type) => PlaceOf(r.Comp, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(-1)));

    private static Reading Start(TypedValue comp, float now)
    {
        var r = new Reading { Comp = comp, From = now, StillAt = now };
        var a = r.A; var f = r.F;
        a.At = r.At = PlaceOf(comp);
        a.Named(comp, "", f.Comp, 2);
        a.Ask(comp, "HasStarted", v => r.Begun = ClubAsk.Yes(v));
        bool once = false;
        a.Ask(comp, "CurrentStageAllowGroupStage", v =>
        {
            if (once || v.Get() == null) return;
            once = true;
            var stage = Fm.Rewrap(v);
            a.Num(stage, "StageType", n =>
            {
                if ((int)n == 2) { Rows(a, stage, r.Table, true); return; }
                // a cup in its last rounds: the table of the stage before them
                a.List(comp, "CreatedStagesWithStats", rows => { foreach (var row in rows) a.Num(row, "StageType", t => { if ((int)t == 2) Rows(a, row, r.Other, false); }, false); }, false, most: 40);
            });
        });
        foreach (var (type, key) in ManTypes) Men(r, type, key);
        Teams(r, TeamGoals, "goals");
        return r;
    }
    private static void Rows(ClubAsk a, TypedValue from, List<CompRow> into, bool counts) =>
        a.List(from, "LeagueTable", rows => { if (rows.Count < into.Count) return; into.Clear(); foreach (var row in rows) into.Add(CompSite.Row(a, row)); }, counts, most: 64);

    // What came along with FM's row is taken from it, anything else is asked for
    internal static void Get(ClubAsk a, TypedValue row, string name, Action<TypedValue> sink, ClubAsk.Place at, bool counts = true)
    {
        try { if (row.Get()?.TryCast<Record>() is { } rec && Charts.Id(name) is var id && rec.ContainsKey(id) && rec[id] is { } v && v.Get() != null) { sink(v); return; } }
        catch { }
        a.Ask(row, name, sink, counts, at);
    }

    private static void Men(Reading r, int type, string key)
    {
        var a = r.A; var at = Figure(r, type);
        a.List(r.Comp, "PlayerStats.Players", rows =>
        {
            if (rows.Count <= r.Rows.GetValueOrDefault("man:" + key, -1)) return;       // FM may give an empty list first, or a longer one after it
            r.Rows["man:" + key] = rows.Count;
            foreach (var row in rows)
            {
                Man_ m = null; double v = double.NaN;
                void Both() { if (m != null && !double.IsNaN(v)) m.P.V[key] = v; }
                Get(a, row, "Player", x =>
                {
                    if (m != null) return;
                    var who = Fm.Rewrap(x); var id = ClubAsk.Record(who);
                    if (id.Kind < 0) return;
                    if (!r.Men.TryGetValue(id, out m)) { m = r.Men[id] = new Man_ { Src = who }; r.By[m.P] = m; m.P.Who.Ref = who.Get(); }
                    var of = m;
                    if (of.Team == null) Get(a, row, "Team", t => { if (of.Team == null && Fm.Rewrap(t) is { } team && Team(r, team) is { } k) of.Team = k; }, at);
                    Both();
                }, at);
                a.Num(row, "StatValueFloat", n => { v = n; Both(); }, true, at);
            }
        }, true, at, MostMen);
    }

    private static CsTeam Team(Reading r, TypedValue who)
    {
        var id = ClubAsk.Record(who);
        if (id.Kind < 0) return null;
        if (r.Teams.TryGetValue(id, out var t)) return t;
        t = r.Teams[id] = new CsTeam { Ours = Same(ClubOurs.Team, who) };
        r.A.Named(who, "", t.Who);
        return t;
    }

    private static void Teams(Reading r, int type, string key)
    {
        var a = r.A; var at = Figure(r, type);
        a.List(r.Comp, "TeamStats.Teams", rows =>
        {
            if (rows.Count <= r.Rows.GetValueOrDefault("team:" + key, -1)) return;
            r.Rows["team:" + key] = rows.Count;
            foreach (var row in rows)
            {
                CsTeam t = null; double v = double.NaN;
                void Both() { if (t != null && !double.IsNaN(v)) t.V[key] = v; }
                Get(a, row, "Team", x => { t ??= Team(r, Fm.Rewrap(x)); Both(); }, at);
                a.Text(row, "StatValue.DisplayValue", s => { v = Number(s); Both(); }, true, at);
            }
        }, true, at, MostTeams);
    }

    private static void Names(Reading r, CsPick v)
    {
        void One(CsPlayer p) { if (r.By.TryGetValue(p, out var m) && !m.Asked) { m.Asked = true; r.A.Named(m.Src, "", p.Who); } }
        foreach (var l in Lists) foreach (var q in Top(r.F, l.Key).Take(l.Key == v?.List ? int.MaxValue : CompStatsPlan.MostNamed)) One(q.P);
    }

    private static void Follow(Reading r, CsPick v, float now, long until)
    {
        r.A.Pump(until);
        // over when all is in, or when nothing more comes: never while answers are still coming, half a list would mislead
        int mark = r.A.Version + r.A.Count;
        if (mark != r.Was || !r.A.Empty) { r.Was = mark; r.StillAt = now; }
        if (!r.A.Empty) return;
        bool lists = r.Go > 0 || r.Rows.Count > 0 && r.Rows.Values.Any(n => n > 0) || !r.Begun;
        float still = now - r.StillAt;
        if (!(r.A.AllIn && (lists && still > 0.03f || still > 0.4f)) && still < Quiet + (lists ? 0 : 0.5f) && now - r.From < Cap) return;
        Whole(r);
        if (r.Go++ == 0)
        {
            Names(r, v);
            if (!r.F.Mixed && r.F.Teams.Count > 1 && r.Rows.GetValueOrDefault("team:goals") > 0) foreach (var (type, key) in TeamTypes) Teams(r, type, key);
            r.StillAt = now;
            if (!r.A.AllIn) return;
        }
        var f = r.F;
        f.Settled = true; r.Bump++;
        Note($"{f.Comp.Name}: all in after {(now - r.From) * 1000:0} ms ({r.A.Count} asks): {string.Join(", ", r.Rows.Select(q => q.Key + " " + q.Value))}; {f.Teams.Count} teams in the table, {f.Players.Count} players{(f.Mixed ? $", FM's team figures are of {r.Teams.Values.Count(t => t.V.ContainsKey("goals"))} teams and not used" : "")}; "
            + $"tabs {string.Join(", ", TabsOf(f))}{(r.Begun ? "" : "; not begun")}; not answered: {(r.A.AllIn ? "none" : r.A.Missing)}");
        // nothing is listened to once it is known: hundreds of figures FM would go on telling of
        r.A.End(); r.A = new ClubAsk(Part) { At = r.At }; r.Was = 0;
        if (!_listed && f.Teams.Count > 0) Learn(r.Comp, now);
    }

    // From the answers to what the page says
    private static void Whole(Reading r)
    {
        var f = r.F;
        var table = (r.Table.Count > 0 ? r.Table : r.Other).Where(q => q.Team.Is).OrderBy(q => q.Pos).ToList();
        var byName = r.Teams.Values.Where(t => t.Who.Is).GroupBy(t => t.Who.Name).ToDictionary(g => g.Key, g => g.ToList());
        // a team FM gives in two ways, the table's and its lists', is one
        var one = new Dictionary<CsTeam, CsTeam>();
        f.Teams.Clear();
        foreach (var q in table)
        {
            var t = new CsTeam { Who = q.Team, Pos = q.Pos > 0 ? q.Pos : f.Teams.Count + 1, Points = Number(q.Points), Games = Number(q.Played), For = Number(q.For), Against = Number(q.Against) };
            var same = new List<CsTeam>();
            if (q.Team.Ref is Il2CppSystem.Object o && Fm.AsTyped(o) is { } self)
            {
                t.Ours = Same(ClubOurs.Team, self);
                if (ClubAsk.Record(self) is { Kind: >= 0 } id && r.Teams.TryGetValue(id, out var k)) same.Add(k);
            }
            if (byName.TryGetValue(q.Team.Name, out var l)) same.AddRange(l);
            foreach (var s in same.Distinct()) { one[s] = t; t.Ours |= s.Ours; foreach (var (key, v) in s.V) t.V.TryAdd(key, v); }
            f.Teams.Add(t);
        }
        f.Players.Clear();
        foreach (var m in r.Men.Values) { m.P.Team = m.Team == null ? null : one.GetValueOrDefault(m.Team, m.Team); m.P.Ours = m.P.Team?.Ours == true; f.Players.Add(m.P); }
        var goals = r.Teams.Where(q => q.Value.V.ContainsKey("goals")).Select(q => (one.GetValueOrDefault(q.Value, q.Value).Who.Name, q.Value.V["goals"])).ToList();
        f.Mixed = f.Teams.Count > 0 && goals.Count > 0 && !SameGames(f.Teams, goals); f.Qualifying = goals.Count > f.Teams.Count;
        f.TableIn = f.PlayersIn = true;
        f.None = !r.Begun && f.Players.Count == 0;
        r.Graphs = -1; r.Season = -1;
    }

    // ---- the figures of the Data Hub's graphs -------------------------------------------------------------------------------------------------------------------------------------------------

    private static readonly Dictionary<string, (double Games, double V)> Known = new();       // competition, club and name of a figure: what it was after how many games of all
    private static ClubAsk _graphs; private static bool _graphsAsked; private static float _graphsAt, _graphsStill; private static int _graphsWas;
    private sealed class Graph_ { public string Comp = "", Time = "", X = "", Y = ""; public readonly List<Dot> Dots = new(); }
    private sealed class Dot { public string Team = ""; public double X = double.NaN, Y = double.NaN; }
    private static readonly List<Graph_> Drawn = new();

    private static void Fill(Reading r)
    {
        var f = r.F;
        if (r.Graphs == ClubFigures.Version || f.Mixed || f.Teams.Count == 0) return;
        r.Graphs = ClubFigures.Version; r.Bump++;
        string scope = f.Comp.Name + ", This Season"; double games = f.Teams.Sum(t => double.IsNaN(t.Games) ? 0 : t.Games);
        foreach (var t in f.Teams) foreach (string g in CompStatsRule.Graphs)
        {
            double v = ClubFigures.Get(scope, g, t.Who.Name);
            if (double.IsNaN(v) && t.Who.Brief != "") v = ClubFigures.Get(scope, g, t.Who.Brief);
            string key = f.Comp.Name + "\n" + t.Who.Name + "\n" + g;
            if (!double.IsNaN(v)) Known[key] = (games, v); else if (Known.TryGetValue(key, out var was) && was.Games == games) v = was.V;
            if (double.IsNaN(v)) t.Graph.Remove(g); else t.Graph[g] = v;
        }
    }

    // What Outlier has read of the own league's players for its scores (League): their figures a 90, of all club competitions together, for those with
    // enough minutes to say something. Nothing is asked of FM for it.
    private static void Season(Reading r)
    {
        var f = r.F;
        if (r.Season == League.Reads || f.Mixed || f.Teams.Count < 2 || !League.Ready || !Same(r.Comp, ClubOurs.Comp)) return;
        r.Season = League.Reads; r.Bump++; long began = System.Diagnostics.Stopwatch.GetTimestamp();
        f.Players.RemoveAll(p => p.Extra);
        foreach (var p in f.Players) foreach (string k in League.Measures.Select(m => m.Key)) p.V.Remove(k);
        int nm = League.Measures.Length, all = 0, met = 0;
        foreach (var t in f.Teams)
        {
            if ((League.TeamPlayers(t.Who.Name) ?? (t.Who.Brief != "" ? League.TeamPlayers(t.Who.Brief) : null)) is not { } men) continue;
            foreach (var k in men)
            {
                if (k.Values == null || k.Values.Length <= nm + 1 || !(k.Values[nm + 1] >= League.MinMinutes) || k.Src == null) continue;
                CsPlayer p = null;
                if (ClubAsk.Record(k.Src) is { Kind: >= 0 } id && r.Men.TryGetValue(id, out var m)) { p = m.P; met++; }
                if (p == null) { p = new CsPlayer { Extra = true, Team = t, Ours = t.Ours }; try { p.Who.Ref = k.Src.Get(); } catch { } f.Players.Add(p); }
                if (!p.Who.Is) p.Who.Raw = p.Who.Name = k.Name;
                for (int i = 0; i < nm; i++) if (!float.IsNaN(k.Values[i]) && !float.IsInfinity(k.Values[i])) p.V[League.Measures[i].Key] = k.Values[i];
                all++;
            }
        }
        Note($"{f.Comp.Name}: {all} players with {League.MinMinutes} minutes or more from the league's read, {met} of them in FM's lists, in {(System.Diagnostics.Stopwatch.GetTimestamp() - began) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms; tabs {string.Join(", ", MenTabsOf(f))}");
    }

    // The page was opened before Team Analytics was: FM is asked for the graphs it has there, once until the next Continue
    private static void Graphs(Reading r, float now)
    {
        if (r is not { F: { Settled: true, Mixed: false } } || !Hub.Shown) return;
        if (_graphs == null)
        {
            if (_graphsAsked || !Same(r.Comp, ClubOurs.Comp) || now - Hub.DrawnAt < 0.3f) return;
            _graphsAsked = true;
            if (TabsOf(r.F).Count == Tabs.Length) return;
            _graphsAt = _graphsStill = now; _graphsWas = -1; Drawn.Clear();
            var a = _graphs = new ClubAsk(Part) { At = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("boolean", TypedValue.Create(true)), ("isteamvisuals", TypedValue.Create(true)), ("teamrequestingreport", ClubOurs.Team)) };
            a.List(ClubOurs.Team, "TeamAnalytics", rows =>
            {
                Drawn.Clear();
                foreach (var row in rows) a.Ask(row, "ObservationData", x =>
                {
                    if (x.Get() == null) return;
                    var g = new Graph_(); Drawn.Add(g); var of = Fm.Rewrap(x);
                    a.Text(of, "Competition.Name", s => g.Comp = s); a.Text(of, "TimeFrame", s => g.Time = s); a.Text(of, "XaxisData.StatNameLabel", s => g.X = s); a.Text(of, "YaxisData.StatNameLabel", s => g.Y = s);
                    a.List(of, "CombinedRecordList", dots =>
                    {
                        g.Dots.Clear();
                        foreach (var d in dots) { var k = new Dot(); g.Dots.Add(k); a.Text(d, "Team.Name", s => k.Team = s); a.Num(d, "ScatterChartData.GraphPointX", n => k.X = n); a.Num(d, "ScatterChartData.GraphPointY", n => k.Y = n); }
                    }, most: 40);
                });
            }, most: 24);
        }
        _graphs.Pump(Idle.ForPage(1.5));
        int mark = _graphs.Version + _graphs.Count;
        if (mark != _graphsWas || !_graphs.Empty) { _graphsWas = mark; _graphsStill = now; }
        if (!_graphs.Empty || !(_graphs.AllIn && now - _graphsStill > 0.05f) && now - _graphsStill < 0.6f && now - _graphsAt < Cap) return;
        int fed = 0;
        foreach (var g in Drawn)
        {
            var named = g.Dots.Where(d => d.Team != "").ToList();
            // only of a graph that came whole: half of it would make the wrong teams the best
            if (g.Comp == "" || g.Time == "" || named.Count < r.F.Teams.Count) continue;
            if (g.X != "" && named.All(d => !double.IsNaN(d.X))) { ClubFigures.Feed(g.Comp + ", " + g.Time, g.X, named.Select(d => (d.Team, (float)d.X))); fed++; }
            if (g.Y != "" && named.All(d => !double.IsNaN(d.Y))) { ClubFigures.Feed(g.Comp + ", " + g.Time, g.Y, named.Select(d => (d.Team, (float)d.Y))); fed++; }
        }
        Fill(r);
        Season(r);
        Note($"the graphs' figures asked of FM: {Drawn.Count} graphs, {fed} figures of every club after {(now - _graphsAt) * 1000:0} ms ({_graphs.Count} asks); tabs {string.Join(", ", TabsOf(r.F))}; not answered: {(_graphs.AllIn ? "none" : _graphs.Missing)}");
        _graphs.End(); _graphs = null; Drawn.Clear();
    }

    // ---- on screen ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(Site s, string what)
    {
        if (s.R == null || s.View == null) return;
        try
        {
            if (what.StartsWith("comp:"))
            {
                if (!int.TryParse(what.Substring(5), out int i) || i < 0 || i >= Comps.Count) return;
                _chosen = Comps[i].Comp; s.Pick.List = ""; s.Pick.Sort = ""; s.Pick.Back = s.Pick.Menu.Open = false; s.Pressed = true;
                // what is on show stays until the other one is in
                s.OpenedAt = Time.realtimeSinceStartup;
                Begin(s, _chosen, s.OpenedAt);
                return;
            }
            if (what.StartsWith("cols:", StringComparison.Ordinal))
            {
                var list = ListOfTab(CompStatsPlan.TabOf(s.R.F, s.Pick)); var book = s.Pick.Cols = ColumnStore.Book; int was = book.Version; if (Halves(s.R.F) || !ColumnMenu.Press(what.Substring(5), book, list, s.Pick.Menu, x => CompStatsPlan.ColumnAt(s.R.F, s.Pick, s.W, x))) return;
                if (book.Version != was) ColumnStore.Save(list); s.Built = -1; s.Pressed = true; return;
            }
            if (!CompStatsPlan.Press(s.R.F, s.Pick, what)) return; s.Pick.Menu.Open = false;
            if (what.StartsWith("list:")) s.Asked = false;
            s.Built = -1; s.Pressed = true;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    private static void Paint(Site s, float now)
    {
        var r = s.R; var f = r.F;
        // drawn once it is whole, or when it is time to say that it is being read
        if (!f.Settled && now - s.OpenedAt < FirstAt) return;
        Fill(r);
        Season(r);
        int tint = ClubTint.Version * 1000 + (s.Hub ? _compsVersion : 0);
        if (tint != s.Tint) { s.Tint = tint; s.Built = -1; }
        if (s.Built < 0 || s.Built != r.Bump && now - s.DrawnAt >= 0.05f && !s.View.Busy)
        {
            s.Built = r.Bump; s.DrawnAt = now;
            f.Tint = ClubTint.Ours.Any ? ClubTint.Ours.MarkRgb : Olr.EdgeStrong;
            f.Comps.Clear(); f.At = -1;
            if (s.Hub) { f.Comps.AddRange(Comps.Select(q => q.Who)); f.At = Comps.FindIndex(q => Same(q.Comp, r.Comp)); }
            s.Pick.Cols = ColumnStore.Book; s.View.Show(CompStatsPlan.Build(f, s.Pick, s.W, s.H));
        }
        if (!s.View.Pump(!s.Shown ? 6 : s.Pressed ? 5 : 2)) return;
        if (f.Settled) s.Pressed = false;
        if (s.Shown) return;
        s.Shown = true; _faults = 0;
        if (s.Pages++ < 7) Note($"{f.Comp.Name}: shown {(now - s.OpenedAt) * 1000:0} ms after {(s.Hub ? "the press on its tab" : "FM's page")}, {s.W:0} x {s.H:0}, {s.View.Made} elements ({(f.Settled ? "all in" : "still reading")})");
    }
}
