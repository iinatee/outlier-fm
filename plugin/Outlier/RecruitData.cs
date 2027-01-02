using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.RecruitPlan;
using Column = Outlier.RecruitPlan.Column;

namespace Outlier;

// Recruitment > Player Database, Data (owner 22 Dec 2026: yes to an Outlier version of a recruitment data list, drawn first,
// then "Build it as drawn"): every player of the ticked leagues with 300 minutes, with a data score and the per-90 figures of
// their position, coloured by their percentile among the position's players in their own league. Beside the list the player
// clicked: pizza, best and weakest, players alike, and a comparison with another.
//
// A switch beside FM's Quick Filters and Edit Search turns between FM's page and this one; FM's page is only hidden, and stays bound, so its
// filters work on this list too: while one is set, the players here are the ones in both (RecruitSearch).
// Figures and facts are read ahead (RecruitStore). Only the rows on screen are made. The buttons that act on a player are
// FM's own Actions menu for them; Outlier itself only reads.
//
// On a fault FM's page is shown and the switch goes. [Views] RecruitmentData; [Recruitment] Opens keeps the last choice.
internal static partial class RecruitData
{
    // The page is FM's PersonSearchMainContentBlock (PlayerDatabaseMainContent, which 0.10.16 looked for, is the console's: the
    // switch never showed). It serves players, staff and shortlists; its two switches between the player table and a shortlist's
    // (club, national team) tell which.
    private const string Main = "main-container", Filters = "search-top-section-visible", Shortlist = "shortlist-top-section-visible";
    private const string Table = "playertable";
    private static readonly string[] Tables = { "BindableSwitchElement-ClubTeam-IsShortlist", "BindableSwitchElement-NationalTeam-IsShortlist" };
    private const float Head = 28f, TitleH = 36f, Pad = 12f, RowPad = 6f, SideW = 522f, Gap = 14f, FieldH = 33f, FontSize = 15f;

    private static Color Ink => Hex(Olr.White); private static Color Quiet => Hex(Olr.Soft); private static Color Dim => Hex(Olr.Mute); private static Color None_ => Hex(Olr.Dim);
    private static Color Panel_ => Hex(Olr.Tile); private static Color SideC => Hex(Olr.Bar); private static Color Edge => Hex(Olr.EdgeStrong);
    private static Color Hair => Hex(Olr.Text, 0.07f); private static Color Rule => Hex(Olr.Text, 0.16f); private static Color Hover_ => Hex(Olr.Lifted);
    private static Color SelC => Hex(Olr.Picked); private static Color Sel2C => Hex(Olr.Lifted); private static Color On => Hex(Olr.EdgeStrong);
    private static Color OnEdge => Hex(Olr.MainEdge); private static Color Field => Hex(Olr.Tile); private static Color FieldEdge => Hex(Olr.Edge);
    private static Color Trough => Hex(Olr.Well); private static Color Heading => Hex(Olr.Accent); private static Color Mark => Hex(Olr.Accent);
    private const uint NameInk = Olr.White, ClubInk = Olr.Second;
    private static readonly Color Clear = new(0, 0, 0, 0);

    // chosen, for the session (Open is kept in outlier.cfg)
    internal static bool Open;
    internal static Action<string> Store;
    // The list is kept as what the page opens on only once it has stood on the screen: were FM to close on it, the next start
    // opens FM's own page and says so (0.10.22 closed FM at every visit, as "data" was kept at the click).
    internal const string Trying = "trying";
    private const float Stands = 2f;
    private static bool _stood;                   // it has, since FM started
    private static float _upAt = -1f;             // since when it is up whole, not yet kept
    private static void Kept(string what) { try { Store?.Invoke(what); } catch { } }
    private static readonly Filter F = new();
    private static League.Template _as;           // "Score as": another position's or a role's weights; null: the player's own
    private static (Col Col, int At, bool Down) _by = (Col.Score, 0, true);
    private static Who _me, _other;               // the player beside the list; the one compared with
    private static bool _comparing, _rests;

    // FM's page
    private static VisualElement _root, _frame, _head, _own, _left;
    private static readonly List<VisualElement> Hidden = new();       // FM's parts the list stands in for
    private static readonly List<StreamedListView> Lists = new();
    private static IntPtr _list;                  // FM's rows when last looked at
    private static int _listN = -1;
    private static bool _listKnown;
    private static float _mountedAt, _goneAt = -1f, _look;
    private static bool _said, _bySight;
    private static float _playersAt;               // since when the page shows the players and waits for its place; -1 = not

    // Outlier's
    private static VisualElement _bar, _page, _side, _title, _heads, _menu, _catcher;
    private static ScrollView _view;
    private static Label _none;
    private static List<Column> _cols = new();
    private static List<Who> _rows = new();
    private static readonly Dictionary<Who, Line> Made = new();
    private static readonly List<Who> OnScreen = new(), Alikes = new();
    private static readonly List<object> Keep = new(), BarKeep = new(), SideKeep = new(), HeadKeep = new(), MenuKeep = new();
    private static readonly List<IBindingRoot> SideRoots = new();
    private static float _w, _h, _lastW, _lastH, _sortAt;
    private static int _version = -1, _facts = -1, _sideVer;
    private static bool _dirty, _broken, _sideDirty, _shownOnce;
    private static int _notes, _madeRows;

    private sealed class Line
    {
        public VisualElement El, Icon;
        public int At = -1, Ver = -1, Next = -1, Lit = -1; public string Said = "";     // Said: what FM said under the chosen columns; Ver: the facts it was made with; Next: those it will be
        public readonly List<object> Keep = new();
    }

    private static void Note(string s) { if (_notes++ < 20) Out.Line("recruitdata: " + s); }

    // ---- FM opens the page -----------------------------------------------------------------------------------------------

    public static bool Wants(string nm) => nm == Table || nm == Tables[0] || nm == Tables[1];     // the table too: more than one way to find the page

    // Asked for every switch FM turns while it fills a page
    public static void Turned(VisualElement turner)
    {
        if (_broken || MatchMode.Live || !Settings.On("RecruitmentData")) return;
        if (Wants(turner.name)) Notice(turner);
    }

    public static void Notice(VisualElement turner)
    {
        if (_broken || RecruitStore.Broken) return;
        VisualElement root = null;
        var a = turner.hierarchy.parent;
        for (int up = 0; up < 16 && a != null; up++, a = a.hierarchy.parent) if (a.name == Main) { root = a; break; }
        if (root != null && turner.name == Table && root.Q(Filters, (string)null) == null) return;     // another of FM's player tables
        if (root == null || _left != null && _left.Pointer == root.Pointer) return;
        if (_root == null || _root.Pointer != root.Pointer)
        {
            Drop();
            _root = root; _mountedAt = Time.realtimeSinceStartup; _goneAt = -1f; _look = 0f; _playersAt = -1f; _said = _bySight = false;
        }
        if (_bar != null) return;
        try { if (Players()) Mount(); }
        catch (Exception e) { Fail(e); }
    }

    // The page as it stands shows the players' table: not staff, and not a shortlist. FM makes a side of a switch only when it
    // is first shown, so a side's place among the children says nothing (0.10.17 to 0.10.20 went by it, took the players for
    // staff, and the switch never showed): it goes by what the switches show, and failing that by the table itself on screen.
    private static bool Players()
    {
        string club = States(Tables[0]), nation = States(Tables[1]);
        if (club is "0/0/1/" or "0/0/" || nation is "0/1/1/" or "0/1/") return Lit(_root.Q(club is "0/0/1/" or "0/0/" ? Tables[0] : Tables[1], (string)null));
        // seen once: it stays until another table is there in its place (the list itself hides FM's)
        if (_bySight) return _bySight = !Seen("nonplayertable") && !Seen("playertableshortlist");
        return _bySight = Seen(Table);
    }

    // Which sides each switch above a table shows, from the inside out: shortlist?/national team?/players? (the last not at FM's
    // smallest size, where #playertablevisible tells)
    private static string States(string nm)
    {
        var e = _root.Q(nm, (string)null);
        if (e == null) return "none";
        string s = "";
        for (; e != null && e.Pointer != _root.Pointer; e = e.hierarchy.parent)
            if (e.TryCast<BindableSwitchElement>() is { } sw) s += (sw.IsVisible(0) ? "0" : "") + (sw.IsVisible(1) ? "1" : "") + "/";
        return s;
    }

    // Nothing of FM's between it and the page is off (Outlier's own hiding aside)
    private static bool Lit(VisualElement e)
    {
        for (; e != null && e.Pointer != _root.Pointer; e = e.hierarchy.parent)
            if (e.TryCast<SIVisible>() is { } part && !part.Value) return false;
        return true;
    }

    // A table of FM's laid out at a table's size (the players', a shortlist's and the staff's have names of their own)
    private static bool Seen(string name)
    {
        var found = _root.Query<VisualElement>(name, (string)null).ToList();
        for (int i = 0; i < found.Count; i++)
        {
            var r = found[i].worldBound;
            if (!(r.width > 300 && r.height > 100)) continue;
            bool on = true;
            for (var e = found[i]; on && e != null && e.Pointer != _root.Pointer; e = e.hierarchy.parent) on = e.resolvedStyle.display != DisplayStyle.None;
            if (on) return true;
        }
        return false;
    }

    private static void Mount()
    {
        if (_bar != null) return;
        var filters = _root.Q(Filters, (string)null);
        _clear = filters?.Q("clear-filter-enabled", (string)null)?.TryCast<SIEnabled>();
        _frame = filters?.Q("clear-filter-enabled", (string)null)?.hierarchy.parent?.hierarchy.parent;     // "Filters" at the left, FM's three buttons at the right
        if (_frame == null)
        {
            if (_playersAt < 0 || Time.realtimeSinceStartup - _playersAt < 1.5f) return;      // not made yet: looked for again (Tick)
            // not FM's row as known: a row of its own above the page
            _frame = _own = new VisualElement { name = "olr-recruit-row" };
            _own.style.flexDirection = FlexDirection.Row; _own.style.flexShrink = 0; _own.style.marginBottom = 10;
            _root.hierarchy.Insert(0, _own);
        }
        _head = _own == null && _frame.hierarchy.childCount > 1 ? _frame.hierarchy[0] : null;
        if (_head != null) _head.style.display = DisplayStyle.None;       // the switch stands where its one word did
        _bar = new VisualElement();
        _bar.style.flexDirection = FlexDirection.Row;
        _bar.name = "olr-recruit-bar";
        _bar.style.alignItems = Align.Center; _bar.style.flexShrink = 1; _bar.style.minWidth = 0; _bar.style.marginRight = 12;
        _frame.hierarchy.Insert(0, _bar);
        Show();
        Note($"Player Database found ({(_bySight ? "by its table" : States(Tables[0]) + ", " + States(Tables[1]))}), the switch is {(_own == null ? "in FM's row" : "in a row of its own")}{(Open ? ", the data list shown" : "")}");
    }

    // The same page turned to staff or a shortlist: FM's as it was; the switch comes back with the players
    private static void Unmount()
    {
        var root = _root;
        Drop();
        _root = root; _goneAt = -1f; _mountedAt = Time.realtimeSinceStartup;
    }

    // FM's page or Outlier's in its place
    private static void Show()
    {
        BlackBox.Made("recruitdata");
        CloseMenu(); ColsClose(); Extra.End();
        foreach (var e in Hidden) try { e.style.display = StyleKeyword.Null; } catch { }
        Hidden.Clear();
        _page?.RemoveFromHierarchy();
        ClearPage();
        if (!Open) Stop();
        if (Open)
        {
            if (!_stood && _upAt < 0) Kept(Trying);
            bool after = _root.Q(Filters, (string)null) == null;
            for (int i = 0; i < _root.hierarchy.childCount; i++)
            {
                var c = _root.hierarchy[i];
                if (c.name == Filters) after = true; else if (c.name == "olr-recruit-row") continue; else if (after && c.name != Shortlist) Hidden.Add(c);     // the table, and the tiles under it
            }
            foreach (var e in Hidden) e.style.display = DisplayStyle.None;
            _page = new VisualElement { name = "olr-recruit" };
            _page.style.flexDirection = FlexDirection.Row; _page.style.flexGrow = 1; _page.style.flexBasis = 0; _page.style.minHeight = 0;
            _root.hierarchy.Add(_page);
            // as it was on the last visit; put right at once if the window changed
            FiltersNow(Time.realtimeSinceStartup);
            if (_lastW > 0) { _w = _lastW; _h = _lastH; Build(); Draw(Time.realtimeSinceStartup, true); }
        }
        Bar();
        _look = 0f;
    }

    private static void ClearPage()
    {
        _page = null;
        ClearTable();
        SideGone();
        _w = _h = 0;
    }

    private static void ClearTable()
    {
        _view = null; _title = _heads = null; _none = null;
        Made.Clear(); OnScreen.Clear(); Keep.Clear(); HeadKeep.Clear();
        RecruitStore.First = null;
    }

    private static void SideGone()
    {
        foreach (var r in SideRoots) try { r?.Unbind(true); } catch { }
        SideRoots.Clear(); SideKeep.Clear(); Alikes.Clear();
        _side = null;
    }

    private static void Drop()
    {
        CloseMenu(); ColsClose(); Extra.End();
        foreach (var e in Hidden) try { e.style.display = StyleKeyword.Null; } catch { }
        Hidden.Clear();
        if (_head != null) try { _head.style.display = StyleKeyword.Null; } catch { }
        foreach (var e in new[] { _bar, _page, _own }) try { e?.RemoveFromHierarchy(); } catch { }
        ClearPage();
        BarKeep.Clear();
        Stop(); Fms.Opened(); _clear = null;
        Lists.Clear(); _list = IntPtr.Zero; _listN = -1; _listKnown = false;
        _root = _frame = _head = _own = _bar = null; _ruler = _rulerB = null; _rulerN = null;
        RecruitStore.ScopeGone();
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try { Drop(); } catch { }
        Out.Line("recruitdata: off for this session, FM's page shown: " + Hover.FirstLine(e.Message));
    }

    public static void NewSave()
    {
        Drop(); ColsNewSave();
        _me = _other = null; _comparing = false; _left = null;
        Fms.Reset(); F.Only = null;
        RecruitStore.NewSave();
    }

    // ---- each frame ------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            bool here = _root != null && _root.panel != null;
            // after 0.53.0: the page stands beside the screen until it is opened again (PageKeep). It stays as it is, and nothing is read or drawn for it meanwhile
            bool rests = here && PageKeep.Beside(_root);
            if (_upAt >= 0 && now - _upAt > Stands) { _upAt = -1f; _stood = true; if (Open) Kept("data"); }
            RecruitStore.Tick(now, here && !rests && Open && _page != null);
            if (_root == null) return;
            if (rests) { if (!_rests) { CloseMenu(); Stop(); } _rests = true; return; }
            _rests = false;
            if (!here)
            {
                // off the screen: FM may bring the same page back, so it is kept for a while as it is
                if (_goneAt < 0) { _goneAt = now; CloseMenu(); ColsClose(); Extra.End(); Stop(); }
                else if (now - _goneAt > 20f) Drop();
                return;
            }
            _goneAt = -1f;
            if (_bar == null)
            {
                if (now < _look) return;
                _look = now + 0.1f;
                if (!Players())
                {
                    if (!_said && now - _mountedAt > 4f) { _said = true; Note("FM's search page is open without the players' table (staff or a shortlist): left as it is; " + string.Join(", ", Tables.Select(States))); }
                    _playersAt = -1f;
                    return;
                }
                if (_playersAt < 0) _playersAt = now;
                Mount();
                return;
            }
            if (RecruitStore.Broken) { _left = _root; Drop(); return; }
            Reading(now);
            if (now >= _look) { _look = now + 0.25f; Look(now); }
            if (_page != null) Draw(now, false);
        }
        catch (Exception e) { Fail(e); }
    }

    // Four times a second: FM's own list, FM's parts still out of sight, the page's size
    private static void Look(float now)
    {
        if (!Players()) { Unmount(); return; }
        if (Lists.Count == 0)
            foreach (var nm in new[] { Table })
            {
                var found = _root.Query<VisualElement>(nm, (string)null).ToList();
                for (int i = 0; i < found.Count; i++) if (found[i].TryCast<StreamedListView>() is { } l) { Lists.Add(l); RecruitStore.ScopeOf(l); }
            }
        var (_, rows, n) = FmList();
        if (rows != null && (rows.Pointer != _list || n != _listN) && !Fms.Busy)
        {
            _list = rows.Pointer; _listN = n;
            if (!_listKnown) { _listKnown = true; Note($"FM's search list read: {n} players ({Page()}, Clear {(_clear == null ? "not found" : _clear.Value ? "lit" : "grey")})"); }
            RecruitStore.Places(rows);
        }
        if (!Open) return;
        Filters_(rows, n, now);
        // shortlisted or scouted from the button: seen a moment later
        if (_me != null && now - _againAt > 4f) { _againAt = now; RecruitStore.Again(_me); }
        foreach (var e in Hidden) if (e.style.display.keyword == StyleKeyword.Null || e.style.display.value != DisplayStyle.None) e.style.display = DisplayStyle.None;
        float w = _page.layout.width, h = _page.layout.height;
        if (float.IsNaN(w) || w < 500 || h < 200) return;
        if (Math.Abs(w - _w) <= 2 && Math.Abs(h - _h) <= 2) return;
        _w = _lastW = w; _h = _lastH = h;
        Build();
    }

    // ---- the bar ---------------------------------------------------------------------------------------------------------

    private static readonly string[] Groups = { "", "GK", "CB", "FB", "DM", "CM", "W", "AM", "ST" };
    private static readonly int[] Minutes = { 300, 600, 900, 1350, 1800 };

    private static void Bar()
    {
        if (_bar == null) return;
        // the three rulers stay, first: they measure only once FM has laid them out
        if (_ruler?.parent == null || _ruler.parent.Pointer != _bar.Pointer) { _bar.Clear(); Rulers(_bar); }
        while (_bar.childCount > 3) _bar.RemoveAt(3);
        Lent.Over(BarKeep);
        bool tight = _frame != null && _frame.layout.width < 1900;      // 16:9: smaller buttons, so the menus keep their words
        var sw = Row(_bar);
        sw.style.height = FieldH; sw.style.marginRight = tight ? 10 : 16; sw.style.flexShrink = 0; sw.style.overflow = Overflow.Hidden;
        Border(sw, 1, Hex(Olr.EdgeStrong)); Radius(sw, 4);
        Half(sw, "Player Database", !Open, false);
        Half(sw, "Data", Open, true);
        if (!Open) return;

        foreach (var g in Groups)
        {
            var c = Box(_bar, g == "" ? "All" : g, g == "" ? F.Pos.Count == 0 : F.Pos.Contains(g), tight ? 36 : 44, () => { if (g == "" && F.Pos.Count == 0) return; Toggle(F, g, Groups.Length - 1); Order(); Bar(); Again(); });
            c.style.marginRight = tight ? 3 : 4;
            if (tight) c.style.paddingLeft = c.style.paddingRight = 6;
        }
        var gap = new VisualElement();
        gap.style.width = tight ? 8 : 20; gap.style.flexShrink = 1;
        _bar.Add(gap);
        var picked = RecruitStore.Picked;
        // as wide as what it says, within what the row has; a name with a number after it that doesn't fit is a number alone
        float about = tight ? 36f : 42f + Wide("Leagues", FontSize, false), widest = tight ? 190f : 300f;
        string which = LeaguePick.Closed(picked, s => about + Wide(s, FontSize, false) <= widest);
        _leagues = Drop_(_bar, tight ? "" : "Leagues", which, Mathf.Clamp(about + Wide(which, FontSize, false), tight ? 152 : 206, widest), LeagueMenu);
        Drop_(_bar, tight ? "" : "Shortlist", F.Listed switch { 1 => tight ? "On a shortlist" : "On one", 2 => tight ? "Not on a list" : "Not on one", _ => tight ? "Any shortlist" : "Any" }, tight ? 136 : 158, f => Menu(f, 190, "Shortlist", new[] { ("Any player", 0), ("On a shortlist", 1), ("Not on a shortlist", 2) }
            .Select(x => new Choice(x.Item1, "", F.Listed == x.Item2, true, () => { F.Listed = x.Item2; if (x.Item2 != 0) foreach (var w in RecruitStore.Listed()) RecruitStore.Again(w); Changed(); })).ToList(), null));
        Drop_(_bar, tight ? "" : "Minutes", F.MinMins + (tight ? "+ min" : "+"), tight ? 112 : 150, f => Menu(f, 190, "Minutes this season", Minutes.Select(m => new Choice(m.ToString(System.Globalization.CultureInfo.InvariantCulture) + "+", m == 300 ? "the least for a percentile" : "", F.MinMins == m, true, () => { F.MinMins = m; Changed(); })).ToList(), null, 290));
        Drop_(_bar, tight ? "" : "Score as", tight ? "As " + (_as == null ? "own position" : _as.Short) : _as == null ? "Own position" : _as.Short, tight ? 158 : 212, AsMenu);
    }

    private static void Changed() { CloseMenu(); Bar(); Again(); }

    // the list again, from its top
    private static void Again() { _dirty = true; if (_view != null) _view.scrollOffset = Vector2.zero; }

    // The order when the position changes: by score, unless it was by something every position has
    private static void Order() { if (_by.Col == Col.Measure || _by.Col is Col.Best or Col.Weak) _by = (Col.Score, 0, true); }

    private static void Half(VisualElement into, string text, bool on, bool data)
    {
        var b = new VisualElement();
        b.style.paddingLeft = 16; b.style.paddingRight = 16; b.style.justifyContent = Justify.Center;
        b.style.backgroundColor = on ? On : Raised;
        var l = Lbl(b, text, 15.5f, on ? Color.white : Quiet);
        l.style.whiteSpace = WhiteSpace.NoWrap;
        into.Add(b);
        if (on) return;
        Tip.Hot(b, Raised, Hex(Olr.Rule), Clear, Clear);
        Slots.Click(b, () => { Open = data; if (!data) { _upAt = -1f; Kept("database"); } else if (_stood) Kept("data"); Show(); }, BarKeep);
    }

    private static VisualElement Box(VisualElement into, string text, bool on, float min, Action click, List<object> keep = null, bool main = false)
    {
        var b = new VisualElement();
        b.style.height = FieldH; b.style.minWidth = min; b.style.paddingLeft = 10; b.style.paddingRight = 10; b.style.flexShrink = 0;
        b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
        Color bg = on ? On : main ? Hex(Olr.Main) : Field, bd = on || main ? OnEdge : FieldEdge;
        b.style.backgroundColor = bg;
        Border(b, 1, bd); Radius(b, 4);
        Lbl(b, text, FontSize, on || main ? Color.white : Quiet).style.whiteSpace = WhiteSpace.NoWrap;
        into.Add(b);
        Tip.Hot(b, bg, on ? Hex(Olr.Main) : main ? Hex(0x4A76AA) : Hex(Olr.Lifted), bd, on || main ? Hex(Olr.Accent) : Hex(Olr.ActionEdge));
        if (click != null) Slots.Click(b, click, keep ?? BarKeep);
        return b;
    }

    // A closed drop-down: what it is about, what is chosen, an arrow
    private static VisualElement Drop_(VisualElement into, string about, string chosen, float width, Action<VisualElement> open)
    {
        var b = Row(into);
        b.style.height = FieldH; b.style.width = width; b.style.alignItems = Align.Center; b.style.paddingLeft = 11; b.style.paddingRight = 9; b.style.marginRight = 8; b.style.flexShrink = 1; b.style.minWidth = 90;
        b.style.backgroundColor = Hex(Olr.Bar);
        Border(b, 1, Hex(Olr.EdgeStrong)); Radius(b, 4);
        if (about != "") Lbl(b, about, FontSize, Quiet).style.whiteSpace = WhiteSpace.NoWrap;
        var v = Fill(Lbl(b, chosen, FontSize, Color.white));
        if (about != "") v.style.marginLeft = 6;
        Arrow(b, true, Hex(Olr.Second), BarKeep);
        Tip.Hot(b, Hex(Olr.Bar), Hex(Olr.Rule), Hex(Olr.EdgeStrong), Hex(Olr.MainEdge));
        Slots.Click(b, () => { bool same = _menu != null && _menuFor?.Pointer == b.Pointer; CloseMenu(); if (!same) open(b); }, BarKeep);
        return b;
    }

    private static void Arrow(VisualElement into, bool down, Color c, List<object> keep)
    {
        var a = new VisualElement();
        a.pickingMode = PickingMode.Ignore;
        a.style.width = 9; a.style.height = 6; a.style.marginLeft = 6; a.style.flexShrink = 0;
        into.Add(a);
        Paint(a, (g, r) =>
        {
            g.fillColor = c;
            float y0 = down ? r.yMin : r.yMax, y1 = down ? r.yMax : r.yMin;
            g.BeginPath(); g.MoveTo(new Vector2(r.xMin, y0)); g.LineTo(new Vector2(r.xMax, y0)); g.LineTo(new Vector2(r.center.x, y1)); g.ClosePath(); g.Fill();
        }, keep);
    }

    // ---- menus: as Outlier's others (no box a row, lit across, an edge on the left) ----------------------------------------

    private sealed record Choice(string Text, string Fact, bool On, bool Able, Action Do);
    private static VisualElement _menuFor;
    private static Rect _menuPlace;                // its button's, on the page

    // Escape: a menu of this page is put away. False: none was open
    internal static bool Away() { if (_menu?.panel == null) return false; CloseMenu(); return true; }
    private static void CloseMenu()
    {
        foreach (var e in new[] { _menu, _catcher }) try { e?.RemoveFromHierarchy(); } catch { }
        _menu = _catcher = _menuFor = null; LeaguesGone();
        Lent.Over(MenuKeep);
    }

    // An empty menu under its button: top: how far down the page it starts. A click anywhere else puts it away.
    // was: where the button stood, for a menu drawn anew while its button is new too and has no place yet.
    private static VisualElement Floating(VisualElement under, float width, out float top, Rect? was = null)
    {
        _menuFor = under;
        _catcher = new VisualElement { name = "olr-recruit-away" };
        _catcher.style.position = Position.Absolute;
        _catcher.style.left = -400; _catcher.style.right = -400; _catcher.style.top = -400; _catcher.style.bottom = -400;
        _root.hierarchy.Add(_catcher);
        Slots.Click(_catcher, CloseMenu, MenuKeep);
        _catcher.RemoveFromClassList("HasSIClickable");      // it only puts the menu away: no hand over the whole page

        var at = _menuPlace = was ?? _root.WorldToLocal(under.worldBound);
        width = Math.Max(width, at.width);
        top = at.yMax + 4;
        _menu = new VisualElement { name = "olr-recruit-menu" };
        var s = _menu.style;
        s.position = Position.Absolute; s.top = top; s.width = width;
        s.left = Math.Max(0, Math.Min(at.x, _root.layout.width - width - 4));
        s.backgroundColor = Hex(Olr.Lifted);
        Border(_menu, 1, Hex(Olr.ActionEdge)); Radius(_menu, 6);
        _root.hierarchy.Add(_menu);
        return _menu;
    }

    private static void Menu(VisualElement under, float width, string title, List<Choice> choices, string foot, float wide = 0)
    {
        Floating(under, Math.Max(width, wide), out float top);
        _menu.style.paddingTop = 8; _menu.style.paddingBottom = 8;
        var t = HeadLbl(_menu, title.ToUpperInvariant());
        t.style.marginLeft = 14; t.style.marginBottom = 4;
        VisualElement into = _menu;
        float room = _root.layout.height - top - 86;
        if (choices.Count * 32f > room)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.height = room;
            SlimScroll(sv);
            _menu.Add(sv);
            into = sv.contentContainer;
        }
        foreach (var c in choices)
        {
            var r = Row(into);
            r.style.height = 32; r.style.alignItems = Align.Center; r.style.paddingLeft = 11; r.style.paddingRight = 14; r.style.flexShrink = 0;
            r.style.borderLeftWidth = 3; r.style.borderLeftColor = c.On ? Mark : Clear;
            var l = Fill(Lbl(r, c.Text, FontSize, c.Able ? Ink : None_, c.On));
            l.style.marginRight = 10;
            if (c.Fact != "") Lbl(r, c.Fact, 13.5f, c.Able ? Dim : None_).style.whiteSpace = WhiteSpace.NoWrap;
            if (!c.Able) continue;
            Tip.Hot(r, Clear, Hex(Olr.Picked), c.On ? Mark : Clear, Mark);
            Slots.Click(r, c.Do, MenuKeep);
        }
        if (foot == null) return;
        var f = Lbl(_menu, foot, 13, Dim);
        f.style.whiteSpace = WhiteSpace.Normal; f.style.marginTop = 6; f.style.paddingTop = 8; f.style.paddingLeft = 14; f.style.paddingRight = 14;
        f.style.borderTopWidth = 1; f.style.borderTopColor = Hex(Olr.Edge);
    }

    private static void Tick_(VisualElement into, bool on, bool able)
    {
        var b = new VisualElement();
        b.pickingMode = PickingMode.Ignore;
        b.style.width = 16; b.style.height = 16; b.style.marginRight = 10; b.style.flexShrink = 0;
        b.style.backgroundColor = on ? Hex(0x5D8CC2) : Clear;
        Border(b, 1.5f, on ? Hex(Olr.Accent) : able ? Hex(Olr.Mute) : None_); Radius(b, 4);
        into.Add(b);
        if (!on) return;
        Paint(b, (g, r) =>
        {
            g.strokeColor = Color.white; g.lineWidth = 2f; g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            g.BeginPath(); g.MoveTo(new Vector2(r.xMin + 2.5f, r.center.y)); g.LineTo(new Vector2(r.xMin + 5.2f, r.yMax - 3f)); g.LineTo(new Vector2(r.xMax - 2.5f, r.yMin + 3f)); g.Stroke();
        }, MenuKeep);
    }

    private static void AsMenu(VisualElement under)
    {
        var l = new List<Choice> { new("Own position", "", _as == null, true, () => As(null)) };
        foreach (var t in League.Templates) l.Add(new(t.Name, t.Short, _as == t, true, () => As(t)));
        foreach (var t in League.Roles) l.Add(new(t.Name, "role", _as == t, true, () => As(t)));
        Menu(under, 280, "Score the players as", l, "What the data score is made of, and how much each part counts. Everyone stays ranked among their own position.");
    }

    private static void As(League.Template t)
    {
        _as = t;
        Order();
        Scores();
        _sideDirty = true;
        Changed();
    }

    private static int[] Weights(Who w) => _as?.W ?? w.W;
    // the best measures as far as the row has columns for them
    private static List<int> Said_(int[] p, int[] w) => Best(p, w, _cols.Count(c => c.Col == Col.Best));
    private static string Set(Who w) => _as?.Short ?? w.Short;
    private static void Scores() { foreach (var w in RecruitStore.Listed()) Rate(w, Set(w)); }
    // The positions picked, in the buttons' order
    private static List<string> Picked => Groups.Where(g => g != "" && F.Pos.Contains(g)).ToList();

    // ---- the page ---------------------------------------------------------------------------------------------------------

    private static float Side => _w >= 1900 ? SideW : Math.Max(400, _w * 0.27f);
    private static float TableW => Alone ? _w : _w - Side - Gap;
    // The measures in the columns: those that weigh most for the positions picked, or for what the players are scored as
    private static int[] Shown => _as != null ? Top(_as.W, 6) : RecruitPlan.Shown(League.Templates.Where(t => F.Pos.Contains(t.Short)).Select(t => t.W).ToList(), F.Pos.Contains("GK"), 6);

    private static void Build()
    {
        BlackBox.Made("recruitdata");
        ColsEnd(); _page.Clear();
        ClearTable(); SideGone();
        Bar();           // its buttons' sizes go by the width
        var t = new VisualElement { name = "olr-recruit-table" };
        t.style.width = TableW; t.style.height = _h; t.style.flexShrink = 0; t.style.marginRight = Gap;
        t.style.backgroundColor = Panel_; t.style.paddingLeft = Pad; t.style.paddingRight = Pad; t.style.paddingTop = 6; t.style.overflow = Overflow.Hidden;
        Border(t, 1, Edge); Radius(t, 8);
        _page.Add(t);
        _title = Row(t);
        _title.style.height = TitleH; _title.style.alignItems = Align.Center; _title.style.flexShrink = 0;
        _heads = Row(t);
        _heads.style.height = Head; _heads.style.flexShrink = 0; _heads.style.alignItems = Align.Center; _heads.style.paddingLeft = RowPad;
        _heads.style.borderBottomWidth = 1; _heads.style.borderBottomColor = Rule;
        _view = new ScrollView(ScrollViewMode.Vertical);
        _view.style.flexGrow = 1; _view.style.flexBasis = 0; _view.style.minHeight = 0;
        SlimScroll(_view);
        t.Add(_view);
        // why the list is empty, where its first rows would be
        _none = Lbl(t, "", FontSize, Quiet);
        _none.style.position = Position.Absolute; _none.style.left = Pad; _none.style.right = Pad; _none.style.top = TitleH + Head + 3 * RowH;
        _none.style.unityTextAlign = TextAnchor.MiddleCenter; _none.pickingMode = PickingMode.Ignore;
        var body = _view.contentContainer;
        // one catch for all the rows: which one is under the mouse goes by its place
        Action<PointerDownEvent> down = e => { try { if (e.button == 0) Clicked(RowAt(_view.WorldToLocal((Vector2)e.position).y, _view.scrollOffset.y, _rows.Count)); } catch (Exception ex) { Note("click: " + Hover.FirstLine(ex.Message)); } };
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
        Keep.Add(down); Keep.Add(d);
        body.RegisterCallback(d, TrickleDown.TrickleDown);
        body.AddToClassList("HasSIClickable");
        Tip.Add(_view, (at, _) => Under(at));
        HearRight(t);

        _side = new VisualElement { name = "olr-recruit-side" };
        _side.style.width = Side; _side.style.height = _h; _side.style.flexShrink = 0; _side.style.overflow = Overflow.Hidden;
        _side.style.backgroundColor = SideC; _side.style.paddingLeft = 16; _side.style.paddingRight = 16; _side.style.paddingTop = 14; _side.style.paddingBottom = 10;
        Border(_side, 1, Edge); Radius(_side, 8);
        _page.Add(_side); if (Alone) _side.style.display = DisplayStyle.None;
        _dirty = _sideDirty = true;
    }

    private static void Draw(float now, bool opening)
    {
        if (_view == null) return;
        if (_version != RecruitStore.Version) { _version = RecruitStore.Version; Scores(); _dirty = true; if (!opening) Bar(); }
        // facts that came may move players in an order by them, or in and out of a filter: twice a second at most
        bool byFact = _by.Col is not (Col.Score or Col.Measure or Col.Mins) || F.Listed != 0;
        if (_facts != RecruitStore.FactsVersion && now - _sortAt > 0.5f) { _facts = RecruitStore.FactsVersion; if (byFact) _dirty = true; }
        if (_dirty) { _dirty = false; _sortAt = now; Fill_(); }
        Rows(now, opening);
        ColsTick(now);
        LeaguesTick(now);
        int ver = (_me?.Ver ?? 0) + (_comparing ? _other?.Ver ?? 0 : 0);
        foreach (var w in Alikes) ver += w.Ver;
        if (_sideDirty || (ver != _sideVer || _bindAgain) && now - _sideAt > 0.15f) { _bindAgain = false; _sideDirty = false; _sideVer = ver; _sideAt = now; Beside(); }
        if (!_shownOnce && _rows.Count > 0) { _shownOnce = true; Note($"list shown {(now - _mountedAt) * 1000:0} ms after the page was found: {_rows.Count} players, {_cols.Count} columns, {_w:0} x {_h:0}"); }
    }
    private static float _sideAt, _againAt;

    // Which players, in which order
    private static void Fill_()
    {
        // none of our players has a number of FM's: nothing to go by
        if (Fms.Now != null && RecruitStore.Listed().Any() && !RecruitStore.Listed().Any(w => w.No >= 0)) { Log("our own players have no numbers: FM's filters can't count"); Fms.Unread(_readMark); }
        F.Only = Fms.Now;
        var cols = Chosen();
        if (ColumnStore.Book.Own(DataCols.OfData) && !cols.Exists(c => c.Col == _by.Col && (c.Col != Col.Measure || c.At == _by.At))) _by = (Col.Score, 0, true);      // its column was put away
        bool same = cols.Count == _cols.Count && cols.Zip(_cols, (a, b) => a.Col == b.Col && a.At == b.At && a.Of?.Key == b.Of?.Key && a.X == b.X && a.W == b.W).All(x => x);
        _cols = cols;
        if (!same) { foreach (var l in Made.Values) l.El.RemoveFromHierarchy(); Made.Clear(); }
        _rows = Sorted(RecruitStore.Listed().Where(w => Shows(w, F)), _by.Col, _by.At, _by.Down);
        _view.contentContainer.style.height = Math.Max(_rows.Count * RowH, 1);
        foreach (var l in Made.Values) l.At = -1;
        if (_me != null && !_rows.Contains(_me))
        {
            // the league was read anew: the same player's new row. Else the filters left them out: the first on the list
            var same_ = _rows.FirstOrDefault(w => w.Id != "" && w.Id == _me.Id);
            if (same_ != null) _me = same_;
            else { _me = null; _comparing = false; _other = null; }
            _sideDirty = true;
        }
        if (_other != null && RecruitStore.Listed().FirstOrDefault(w => w.Id != "" && w.Id == _other.Id) is { } o) _other = o;
        if (_me == null && _rows.Count > 0) { _me = _rows[0]; _sideDirty = true; }
        if (_me == null) _sideDirty = true;
        Titles();
    }

    private static void Titles()
    {
        _title.Clear(); Lent.Over(HeadKeep);
        var pos = Picked;
        string who = Who_(pos, _rows.Count);
        Lbl(_title, $"{_rows.Count} {who}", 18, Color.white, true).style.whiteSpace = WhiteSpace.NoWrap;
        var picked = RecruitStore.Picked;
        string say = picked.Count == 0 ? "tick a league above" : RecruitStore.Waiting ? LeaguePick.Reading(picked.Where(p => RecruitStore.Of(p) == RecruitStore.State.Reading).ToList())
            : !_cols.Exists(c => c.Col == Col.Measure) ? "score and percentiles are against the player's own position in their own league"
            : pos.Count != 1 ? "figures per 90 this season \u00b7 colour and bar: percentile among the player's own position in their own league"
            : $"figures per 90 this season \u00b7 colour and bar: percentile among {Guards.Group(pos[0])} in the player's own league";
        // FM's filters above: how far they count here, and a button to turn them off for this list
        string press = Fms.Button, line = Fms.State == FmSearch.Is.Off && !_saidBusy ? "" : Fms.Line;
        // the button at the right (Box: its words and the room beside them) and the count at the left take the rest of the line
        float left = TableW - 2 - 2 * Pad - Sheet.Wide($"{_rows.Count} {who}", 18, true) - 12 - (press == "" ? 8 : Sheet.Wide(press, FontSize) + 34) - Sheet.Wide("Columns", FontSize) - 34 - (ColumnStore.Book.Own(DataCols.OfData) ? Sheet.Wide("Reset", FontSize) + 34 : 0);
        if (line != "") say = line;
        else if (Sheet.Wide(say, 13.5f) > left && _cols.Exists(c => c.Col == Col.Measure)) say = pos.Count == 1 ? "per 90 \u00b7 percentile among their position in their league" : "per 90 \u00b7 percentile in own position and league";
        var n = Fill(Lbl(_title, say, line != "" ? 14.5f : 13.5f, line == "" ? Dim : Fms.State is FmSearch.Is.TooMany or FmSearch.Is.Unread ? Hex(RecruitDraw.Amber) : Quiet));
        n.style.marginLeft = 12;
        if (line != "") { n.pickingMode = PickingMode.Position; Tip.Add(n, (_, __) => FilterTip()); }
        if (press != "")
        {
            var b = Box(_title, press, !Fms.Paused, 60, () => { Fms.Turn(); Again(); }, HeadKeep);
            b.style.height = 25;
            Tip.Add(b, (_, __) => FilterTip());
        }
        ColsButton();
        if (_none != null) _none.text = _rows.Count > 0 || RecruitStore.Waiting ? "" : Fms.Empty;

        _heads.Clear(); HeadActs.Clear();
        foreach (var c in _cols)
        {
            var cell = Cell(_heads, c);
            cell.style.justifyContent = Justify.Center; cell.style.paddingLeft = c.Col == Col.Measure ? HeadPad / 2 : 0; if (c.Col == Col.Measure) cell.style.paddingRight = HeadPad / 2;     // room for the longest name
            string s = c.Col switch
            {
                Col.Measure => League.Measures[c.At].Label, Col.Best => c.At == 0 || _cols[_cols.IndexOf(c) - 1].Col != Col.Best ? "Strength" : "", Col.Weak => "Weakness", Col.Pos => "Position", Col.Extra => c.Of.Heading, _ => c.Col.ToString(),
            };
            if (c.Col == Col.Pos && c.W < 80) s = "Pos";
            bool by = _by.Col == c.Col && _by.At == c.At;
            float size = 13.5f;
            if (c.Col == Col.Measure) (s, size) = Heading_(s, League.Measures[c.At].Short, c.W - HeadPad - 2, by);
            if (c.Col == Col.Extra)
            {
                if (Sheet.Wide(s, size) > c.W - DataCols.ExtraPad) size = 12.5f;
            }
            var l = Lbl(cell, s, size, by ? Color.white : Quiet, by);
            l.style.whiteSpace = WhiteSpace.NoWrap;
            string key = DataCols.Key(c); bool sorts = Sorts(c.Col); if (DataCols.OfData.Of(key) is { } told && !(c.Col == Col.Player && !sorts)) { ColumnDrag.Ground(cell, by); Tip.Add(cell, (_, __) => ColumnHost.Told(told, c.Col == Col.Player, Mark, sorts)); }
            if (!sorts) continue;
            if (by) Arrow(cell, _by.Down, Mark, HeadKeep);
            HeadActs[key] = () => { _by = (c.Col, c.At, by ? !_by.Down : DownFirst(c.Col)); Again(); };
        }
    }

    // ---- the rows --------------------------------------------------------------------------------------------------------

    private static VisualElement Cell(VisualElement row, Column c)
    {
        var e = Row(row);
        e.style.width = c.W; e.style.flexShrink = 0; e.style.alignItems = Align.Center; e.style.overflow = Overflow.Hidden;
        e.style.justifyContent = c.Col == Col.Scouts || RecruitPlan.Right(c.Col) || c.Of is { Align: 1 } ? Justify.Center : Justify.FlexStart;
        if (c.Col is Col.Measure or Col.Best or Col.Weak) e.style.paddingLeft = c.Col == Col.Measure ? FigPad : SaidPad;
        if (c.Of is { Align: not 1 } || c.Col == Col.Club && ColumnStore.Book.Own(DataCols.OfData)) e.style.paddingLeft = DataCols.ExtraPad;
        e.pickingMode = PickingMode.Ignore;
        return e;
    }

    private static void Rows(float now, bool all)
    {
        float h = _view.contentViewport.layout.height;
        if (float.IsNaN(h) || h < 10) h = _h - 6 - TitleH - Head;
        var (a, b) = Window(_view.scrollOffset.y, h, _rows.Count);
        // unchanged: a look at the players on screen for facts that came
        long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * (all ? 0.020 : 0.004));
        bool moved = OnScreen.Count != b - a;
        for (int i = a; !moved && i < b; i++) moved = !ReferenceEquals(OnScreen[i - a], _rows[i]);
        if (moved)
        {
            var stay = new HashSet<Who>();
            for (int i = a; i < b; i++) stay.Add(_rows[i]);
            foreach (var w in OnScreen) if (!stay.Contains(w) && Made.TryGetValue(w, out var l)) { l.El.style.display = DisplayStyle.None; l.At = -1; }
            OnScreen.Clear();
            for (int i = a; i < b; i++) OnScreen.Add(_rows[i]);
            RecruitStore.First = OnScreen.Concat(Alikes);      // Alikes: beside the list, asked for as early
            if (Made.Count > 240)
                foreach (var w in Made.Keys.Where(w => !stay.Contains(w)).Take(Made.Count - 160).ToList()) { Made[w].El.RemoveFromHierarchy(); Made.Remove(w); }
        }
        for (int i = 0; i < OnScreen.Count; i++)
        {
            var w = OnScreen[i];
            bool made = Made.TryGetValue(w, out var l), anew = false;
            // a player's facts come one after another: the row is made again once they stand still for a frame
            if (made && l.Ver != w.Ver) { anew = l.Next == w.Ver && Stopwatch.GetTimestamp() < until; l.Next = w.Ver; }
            if (!made || anew)
            {
                if (made) l.El.RemoveFromHierarchy();
                else if (Stopwatch.GetTimestamp() >= until) continue;   // next frame
                Made[w] = l = Make(w);
                _view.contentContainer.Add(l.El);
            }
            if (l.At != a + i) { l.At = a + i; l.El.style.top = l.At * RowH; l.El.style.display = DisplayStyle.Flex; }
            int lit = ReferenceEquals(w, _me) ? 1 : _comparing && ReferenceEquals(w, _other) ? 2 : 0;
            if (l.Lit != lit)
            {
                l.Lit = lit;
                l.El.style.backgroundColor = lit == 1 ? SelC : lit == 2 ? Sel2C : Clear;
                l.El.style.borderLeftColor = lit == 1 ? Mark : lit == 2 ? Hex(0x5D7FA8) : Clear;
            }
        }
    }

    private static Line Make(Who w)
    {
        _madeRows++;
        var l = new Line { Ver = w.Ver, Said = SaysMore(w) };
        var m = (RecruitStore.Man)w.Tag;
        try { m.Person ??= m.Src.Get(); } catch { }
        var e = l.El = new VisualElement();
        e.style.flexDirection = FlexDirection.Row;
        e.style.position = Position.Absolute; e.style.left = 0; e.style.right = Gutter; e.style.height = RowH; e.style.alignItems = Align.Center;
        e.style.borderLeftWidth = 3; e.style.borderLeftColor = Clear; e.style.paddingLeft = RowPad - 3;
        e.style.borderBottomWidth = 1; e.style.borderBottomColor = Hair;
        var bars = new List<(float X, float W, int P)>();
        var w_ = Weights(w);
        var best = Said_(w.P, w_);
        foreach (var c in _cols)
        {
            var cell = Cell(e, c);
            void Text(string s, Color col, float size = FontSize, bool bold = false) { var t = Lbl(cell, s == "" ? "-" : s, size, s is "" or "-" ? None_ : col, bold); t.style.whiteSpace = WhiteSpace.NoWrap; }
            void Said(int i) { if (i < 0) return; var p = Lbl(cell, w.P[i].ToString(), FontSize, Band(w.P[i]), true); p.style.width = SaidNum; var n = Lbl(cell, League.Measures[i].Label, FontSize, Quiet); n.style.whiteSpace = WhiteSpace.NoWrap; }
            switch (c.Col)
            {
                case Col.Player:
                    cell.pickingMode = PickingMode.Position;
                    l.Icon = PlayerIcon.For(cell, m.Person, () => new Tip.Info { Title = w.Name, Accent = Mark }.Row("Club", w.Club), FaceSize.Row, w.Raw == "" ? null : w.Id);
                    Fill(NameLink(cell, w.Raw, w.Name, Sized(w.Name, c.W - 72, name: true), Ink, false, NameInk)).style.marginRight = 10;
                    break;
                case Col.Club:
                    cell.pickingMode = PickingMode.Position;
                    if (w.Club == "") { Text("", Quiet); break; }
                    if (m.Team != null) Faces.Crest(cell, FaceSize.Small, w.ClubRaw, w.Club, () => m.Team);
                    Fill(NameLink(cell, w.ClubRaw, w.Club, Sized(w.Club, c.W - 27 - (ColumnStore.Book.Own(DataCols.OfData) ? DataCols.ExtraPad : 0), name: true), Hex(ClubInk), false, ClubInk));
                    break;
                case Col.Age: Text(Whole(w.Age), Ink); break;
                case Col.Mins: Text(Whole(w.Mins), Quiet); break;
                case Col.Pos: Text(w.Pos, Quiet, 14.5f); break;
                case Col.Score: Text(w.Score < 0 ? "-" : w.Score.ToString(), Band(Math.Max(0, w.Score)), 18, true); break;
                case Col.Measure:
                    int p_ = PctOf(w, c.At);
                    var v = Lbl(cell, Figure(League.Measures[c.At].Key, w.V[c.At]), FontSize, p_ >= 0 ? Band(p_) : float.IsNaN(w.V[c.At]) || float.IsInfinity(w.V[c.At]) || !ColumnStore.Book.Own(DataCols.OfData) ? None_ : Ink, p_ >= 0);
                    v.style.width = FigW; v.style.unityTextAlign = TextAnchor.MiddleRight; v.style.whiteSpace = WhiteSpace.NoWrap;
                    if (p_ >= 0) bars.Add((c.X + FigPad + FigW + 8, c.W - FigPad - FigW - 8, p_));
                    break;
                case Col.Best: Said(c.At < best.Count ? best[c.At] : -1); break;
                case Col.Weak: Said(Weak(w.P, w_, best)); break;
                case Col.Scouts: Text(w.Grade, Ink); break;
                case Col.Value: Text(w.Value.Any(char.IsDigit) ? w.Value : "", Ink); break;
                case Col.Wage: Text(Sum(w.Wage), Ink); break;
                case Col.Extra: More(cell, w, c); break;
                case Col.Ends: Text(w.End.Year > 0 ? w.End.Year.ToString() : "", Quiet); break;
            }
        }
        if (bars.Count > 0)
            Paint(e, (g, r) =>
            {
                float y = r.center.y - 2f;
                foreach (var (x, bw, p) in bars)
                {
                    float at = r.xMin + x;
                    Rounded(g, at, y, bw, Trough);
                    Rounded(g, at, y, Math.Max(3f, bw * p / 100f), Band(p));
                }
            }, l.Keep);
        e.RegisterCallback(Enter); e.RegisterCallback(Leave);
        return l;
    }

    private static void Rounded(Painter2D g, float x, float y, float w, Color c)
    {
        g.strokeColor = c; g.lineWidth = 4f; g.lineCap = LineCap.Round;
        g.BeginPath(); g.MoveTo(new Vector2(x + 2, y + 2)); g.LineTo(new Vector2(Math.Max(x + 2.1f, x + w - 2), y + 2)); g.Stroke();
    }

    private static EventCallback<PointerEnterEvent> _enter;
    private static EventCallback<PointerLeaveEvent> _leave;
    private static readonly List<object> KeepRows = new();
    private static EventCallback<PointerEnterEvent> Enter => _enter ??= Kept<PointerEnterEvent>(e => Light(e.currentTarget, true));
    private static EventCallback<PointerLeaveEvent> Leave => _leave ??= Kept<PointerLeaveEvent>(e => Light(e.currentTarget, false));
    private static EventCallback<T> Kept<T>(Action<T> a) where T : UnityEngine.UIElements.EventBase
    {
        var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(a);
        KeepRows.Add(a); KeepRows.Add(d);
        return d;
    }
    private static void Light(IEventHandler row, bool on)
    {
        try
        {
            var e = row.TryCast<VisualElement>();
            foreach (var l in Made.Values) if (l.El.Pointer == e.Pointer) { if (l.Lit == 0) e.style.backgroundColor = on ? Hover_ : Clear; return; }
        }
        catch { }
    }

    private static void Clicked(int i)
    {
        if (i < 0) return;
        var w = _rows[i];
        if (_comparing) { if (!ReferenceEquals(w, _me)) _other = w; } else _me = w;
        RecruitStore.Again(w);
        _sideDirty = true;
    }

    // What is under the mouse: the figure in full, who it is against
    private static Tip.Info Under(Vector2 at)
    {
        int i = RowAt(at.y, _view.scrollOffset.y, _rows.Count);
        if (i < 0) return null;
        var w = _rows[i];
        float x = at.x - RowPad;
        foreach (var c in _cols)
        {
            if (x < c.X || x >= c.X + c.W) continue;
            switch (c.Col)
            {
                case Col.Measure: return Measure(w, c.At);
                case Col.Best: { var b = Best(w.P, Weights(w), 3); return c.At < b.Count ? Measure(w, b[c.At]) : null; }
                case Col.Weak: { int k = Weak(w.P, Weights(w), Said_(w.P, Weights(w))); return k < 0 ? null : Measure(w, k); }
                case Col.Score:
                    return w.Score < 0 ? null : ScoreOf(w);
                case Col.Extra when MoreOf(w, c.Of) is { Any: true } v && v.Text != "": return new Tip.Info { Title = c.Of.Name, Accent = Mark }.Row(w.Name, v.Text);
                case Col.Ends when w.End.Year > 0: return new Tip.Info { Title = "Contract", Accent = Mark }.Row("Ends", w.Ends);
                case Col.Wage when w.Wage.Contains(' '): return new Tip.Info { Title = "Wage", Accent = Mark }.Row("Now", w.Wage);
            }
            return null;
        }
        return null;
    }

    private static Tip.Info ScoreOf(Who w) => ScoreTip.Of(w.Name, w.Short, w.Fig, double.IsNaN(w.Mins) ? float.NaN : (float)w.Mins, _as ?? League.Templates.First(q => q.Short == w.Short), w.Pool);
    private static string Peers(Who w) => Guards.PeerPhrase(w.Peers, w.Short, w.League, w.Ours, League.MinMinutes);
    private static Tip.Info Measure(Who w, int m)
    {
        int p = PctOf(w, m);
        var i = new Tip.Info { Title = League.Measures[m].Label + (League.Measures[m].Field.EndsWith("Per90", StringComparison.Ordinal) ? " per 90" : ""), Accent = p < 0 ? Dim : Band(p) };
        i.Row(w.Name, Figure(League.Measures[m].Key, w.V[m]));
        i.Row("Percentile", p < 0 ? "-" : Tip.Ord(p), p < 0 ? Dim : Band(p));
        if (w.Pool?.Middle(w.Short, m) is { } mid) i.Row("Median", Figure(League.Measures[m].Key, (float)mid.Mid)).Row("Mean", Figure(League.Measures[m].Key, (float)mid.Mean));
        i.Note = "Against " + Peers(w);
        return i;
    }

    // ---- beside the list ---------------------------------------------------------------------------------------------------

    private static void Beside()
    {
        if (_side == null) return;
        foreach (var r in SideRoots) try { r?.Unbind(true); } catch { }
        SideRoots.Clear(); Lent.Over(SideKeep);
        _side.Clear();
        if (_me == null)
        {
            var t = Lbl(_side, RecruitStore.Waiting ? "The league's players are being read." : "No player fits these filters.", FontSize, Dim);
            t.style.unityTextAlign = TextAnchor.MiddleCenter; t.style.flexGrow = 1;
            return;
        }
        if (_comparing && _other != null) Versus(_me, _other); else One(_me);
        if (!_stood && _upAt < 0 && !_bindAgain) _upAt = Time.realtimeSinceStartup;      // FM's own parts beside it are in too
    }

    private static float InnerW => Side - 34;

    private static void One(Who w)
    {
        var m = (RecruitStore.Man)w.Tag;
        var h = Row(_side);
        h.style.alignItems = Align.Center; h.style.height = 72; h.style.flexShrink = 0;
        Portrait(h, m, 64);
        var mid = new VisualElement();
        mid.style.flexGrow = 1; mid.style.flexBasis = 0; mid.style.marginLeft = 14; mid.style.marginRight = 8; mid.style.overflow = Overflow.Hidden;
        h.Add(mid);
        string score = w.Score < 0 ? "-" : w.Score.ToString(), of = _as == null ? "Data score" : "Score as " + _as.Short;
        float room = InnerW - 64 - 14 - 8 - Mathf.Max(Wide(score, 38, true), Wide(of, 13, false));
        Clip(NameLink(mid, w.Raw, w.Name, Sized(w.Name, room, 23, true, 14, true), Color.white, true, Olr.White));
        Clip(Lbl(mid, w.Pos + (double.IsNaN(w.Age) ? "" : $" \u00b7 {Whole(w.Age)} years old") + (w.Listed ? " \u00b7 on a shortlist" : ""), FontSize, Quiet));
        var c = Row(mid);
        c.style.alignItems = Align.Center; c.style.height = 22;
        if (w.Club != "")
        {
            if (m.Team != null) Faces.Crest(c, FaceSize.Small, w.ClubRaw, w.Club, () => m.Team);
            Fill(NameLink(c, w.ClubRaw, w.Club, Sized(w.Club, room - 27, name: true), Hex(ClubInk), false, ClubInk));
        }
        var s = new VisualElement();
        s.style.alignItems = Align.FlexEnd; s.style.flexShrink = 0;
        h.Add(s);
        Lbl(s, score, 38, w.Score < 0 ? None_ : Band(w.Score), true);
        Lbl(s, of, 13, Dim);
        if (w.Score >= 0) Tip.Add(s, (_, __) => ScoreOf(w));

        var f = Row(_side);
        f.style.marginTop = 10; f.style.paddingTop = 7; f.style.paddingBottom = 7; f.style.borderTopWidth = 1; f.style.borderBottomWidth = 1; f.style.borderTopColor = f.style.borderBottomColor = Rule; f.style.flexShrink = 0;
        void Fact(string what, string v, float grow)
        {
            var b = new VisualElement();
            b.style.flexGrow = grow; b.style.flexBasis = 0; b.style.overflow = Overflow.Hidden;
            f.Add(b);
            Lbl(b, what, 13, Dim);
            Clip(Lbl(b, v == "" ? "-" : v, FontSize, v == "" ? None_ : Color.white));
        }
        Fact("Value", w.Value, 1.5f); Fact("Wage", w.Wage, 1f); Fact("Contract", w.Ends, 1f); Fact("Scouts", w.Grade == "" ? "No grade" : w.Grade, 0.8f);

        string group = Guards.Group(w.Short, w.Peers - 1), said = $"{Whole(w.Mins)} min \u00b7 against {w.Peers - 1} other {group} in {(w.Ours ? "your" : "their")} league ({w.League})";
        if (Wide(said, 13, false) > InnerW) said = $"{Whole(w.Mins)} min \u00b7 against {w.Peers - 1} {group} \u00b7 {w.League}";
        var cap = Clip_(Lbl(_side, said, Sized(said, InnerW, 13.5f, false, 11.5f), Quiet));
        cap.style.marginTop = 9; cap.style.flexShrink = 0;

        // what the rest leaves is the pizza's
        var alike = Similar(w, RecruitStore.Listed(), Weights(w), _h >= 690 ? 4 : 3);
        Alikes.Clear(); Alikes.AddRange(alike.Select(a => a.Who));
        float below = 26 + FieldH + 14 + 24 + 24 + 31 * Math.Max(1, alike.Count);
        float ph = Math.Max(170, Math.Min(306, _h - 2 - 24 - 72 - 10 - 51 - 27 - 10 - below));
        Pizza(w, InnerW, ph);

        var ws = Weights(w);
        var bw = Row(_side);
        bw.style.justifyContent = Justify.SpaceBetween; bw.style.height = 20; bw.style.marginBottom = 6; bw.style.flexShrink = 0;
        var best = Best(w.P, ws, 1);
        int weak = Weak(w.P, ws, best);
        void Say(string what, int i)
        {
            var r = Row(bw);
            if (i < 0) return;
            Lbl(r, what, 14.5f, Dim);
            Lbl(r, $"{League.Measures[i].Label} {w.P[i]}", 14.5f, Band(w.P[i]), true).style.marginLeft = 6;
        }
        Say("Best", best.Count > 0 ? best[0] : -1);
        Say("Weakest", best.Count > 0 && weak == best[0] ? -1 : weak);

        var bt = Row(_side);
        bt.style.flexShrink = 0;
        var cmp = Box(bt, "Compare", false, 80, () => { _comparing = true; _other = alike.Count > 0 ? alike[0].Who : _rows.FirstOrDefault(x => !ReferenceEquals(x, _me)); _sideDirty = true; }, SideKeep, true);
        cmp.style.flexGrow = 1; cmp.style.flexBasis = 0;
        Actions(bt, m, "Shortlist, scout and more");

        var t = Row(_side);
        t.style.marginTop = 12; t.style.height = 24; t.style.alignItems = Align.Center; t.style.flexShrink = 0;
        HeadLbl(t, "SIMILAR PLAYERS", Olr.HeadSize);
        Lbl(t, "most similar on these measures", 13, Dim).style.marginLeft = 10;
        if (alike.Count == 0) { Lbl(_side, "None in the leagues listed.", FontSize, Dim).style.marginTop = 6; return; }
        bool badge = InnerW < 460;      // 16:9: the club by its badge, so the names stay whole
        float clubW = badge ? 44 : 140;
        const float ageW = 30, scoreW = 44, alikeW = 48;
        if (!badge)
        {
            // a long club takes what the names leave free, both are set smaller where that is not enough, and below 12 it is the badge alone
            float club = alike.Max(x => Wide(x.Item1.Club, FontSize, false, true)), name = alike.Max(x => Wide(x.Item1.Name, FontSize, false, true));
            float free = InnerW - ageW - scoreW - alikeW - 28 - 52, part = Mathf.Min(1f, free / (club + name));
            if (part * FontSize < 12f) { badge = true; clubW = 44; }
            else clubW = Mathf.Max(Mathf.Min(140, free + 28 - name * part), club * part + 28);
        }
        float n = InnerW - clubW - ageW - scoreW - alikeW;
        var hd = Row(_side);
        hd.style.height = 22; hd.style.flexShrink = 0; hd.style.alignItems = Align.Center;
        foreach (var (what, cw, right) in new[] { ("Player", n, false), ("Club", clubW, false), ("Age", ageW, true), ("Score", scoreW, true), ("Alike", alikeW, true) })
        {
            var l = Lbl(hd, what, 13, Quiet);
            l.style.width = cw; l.style.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        }
        foreach (var (o, k) in alike)
        {
            var om = (RecruitStore.Man)o.Tag;
            var r = Row(_side);
            r.style.height = 31; r.style.alignItems = Align.Center; r.style.flexShrink = 0; r.style.borderBottomWidth = 1; r.style.borderBottomColor = Hair;
            Tip.Hot(r, Clear, Hover_, Hair, Hair);
            var a = Row(r);
            a.style.width = n; a.style.alignItems = Align.Center; a.style.overflow = Overflow.Hidden;
            PlayerIcon.For(a, om.Person, () => new Tip.Info { Title = o.Name, Accent = Mark }.Row("Club", o.Club), FaceSize.Small, o.Raw == "" ? null : o.Id);
            Fill(NameLink(a, o.Raw, o.Name, Sized(o.Name, n - 51, name: true), Ink, false, NameInk)).style.marginRight = 6;
            var b = Row(r);
            b.style.width = clubW; b.style.alignItems = Align.Center; b.style.overflow = Overflow.Hidden;
            if (om.Team != null) Faces.Crest(b, FaceSize.Small, o.ClubRaw, o.Club, () => om.Team);
            if (!badge || om.Team == null) Fill(NameLink(b, o.ClubRaw, o.Club, Sized(o.Club, clubW - 27, name: true), Hex(ClubInk), false, ClubInk));
            void Num(string v, float cw, Color col, bool bold = false) { var l = Lbl(r, v, FontSize, col, bold); l.style.width = cw; l.style.unityTextAlign = TextAnchor.MiddleRight; }
            Num(Whole(o.Age), ageW, Quiet); Num(o.Score < 0 ? "-" : o.Score.ToString(), scoreW, Band(Math.Max(0, o.Score)), true); Num(k + "%", alikeW, Ink);
            Slots.Click(r, () => { _comparing = true; _other = o; _sideDirty = true; }, SideKeep);
        }
    }

    private static T Clip_<T>(T l) where T : TextElement { Clip(l); return l; }

    private static void Pizza(Who w, float width, float height)
    {
        var ws = Weights(w);
        var ms = Enumerable.Range(0, ws.Length).Where(i => ws[i] > 0).ToList();
        var cv = new VisualElement();
        cv.style.width = width; cv.style.height = height; cv.style.marginTop = 4; cv.style.marginBottom = 6; cv.style.flexShrink = 0;
        _side.Add(cv);
        // A name with no room beside the pizza ran under its slices ("Interceptions 97"): the pizza is a little smaller for it, and
        // where that is not enough the name is the short one. By the widest number, so that a position's players have one size.
        float r = height / 2 - 34, least = r * 0.86f;
        string Num_(int i) => w.P[i] < 0 ? "-" : w.P[i].ToString();
        float Room(string s) => Sheet.Wide(s, 14f);       // on the wide side, which leaves room for the bold number; not measured, as that differs on a page's first frame
        var names = new List<string>();
        for (int at = 0; at < ms.Count; at++)
        {
            var m = League.Measures[ms[at]];
            float cos = Mathf.Abs(Mathf.Cos((-90 + (at + 0.5f) * 360f / ms.Count) * Mathf.Deg2Rad)), fits = cos <= 0.3f ? r : (width / 2 - Room(m.Label + " 100")) / cos - 8;
            names.Add(fits < least ? m.Short : m.Label);
            if (fits >= least) r = Mathf.Min(r, fits);
        }
        var slices = ms.Select((i, at) => ($"{names[at]} {Num_(i)}", w.P[i] < 0 ? (int?)null : w.P[i])).ToList();
        Hover.Pizza(cv, slices, new Vector2(width / 2, height / 2), r, SideKeep, 14f, i => Measure(w, ms[i]), 0f, Room, mid: ms.Select(i => w.Pool?.MedianAt(w.Short, i) ?? float.NaN).ToArray());
        // the percentile in its colour; the label keeps the width its plain words have
        for (int i = 0; i < ms.Count && i < cv.hierarchy.childCount; i++)
            if (cv.hierarchy[i].TryCast<Label>() is { } l && w.P[ms[i]] >= 0)
            {
                var c = Band(w.P[ms[i]]);
                l.enableRichText = true;
                l.text = $"{names[i]} <b><color=#{ColorUtility.ToHtmlStringRGB(c)}>{w.P[ms[i]]}</color></b>";
            }
    }

    private static void Versus(Who a, Who b)
    {
        var ma = (RecruitStore.Man)a.Tag; var mb = (RecruitStore.Man)b.Tag;
        var t = Row(_side);
        t.style.height = 24; t.style.alignItems = Align.Center; t.style.flexShrink = 0;
        HeadLbl(t, "COMPARE", Olr.HeadSize);
        Fill(Lbl(t, "click another row to swap the second player", 13, Dim)).style.marginLeft = 10;

        var hs = Row(_side);
        hs.style.marginTop = 6; hs.style.marginBottom = 8; hs.style.alignItems = Align.Center; hs.style.flexShrink = 0;
        void One_(Who w, RecruitStore.Man m)
        {
            var c = new VisualElement();
            c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.alignItems = Align.Center; c.style.overflow = Overflow.Hidden;
            hs.Add(c);
            Portrait(c, m, 52);
            var n = NameLink(c, w.Raw, w.Name, Sized(w.Name, (InnerW - 12) / 2 - 4, w.Name.Length > 22 ? 15 : 18, true, name: true), Color.white, true, Olr.White);
            n.style.marginTop = 4; n.style.whiteSpace = WhiteSpace.NoWrap; n.style.unityTextAlign = TextAnchor.MiddleCenter;
            Lbl(c, w.Pos + (double.IsNaN(w.Age) ? "" : $" \u00b7 {Whole(w.Age)}"), FontSize, Quiet);
            Lbl(c, w.Score < 0 ? "-" : w.Score.ToString(), 28, w.Score < 0 ? None_ : Band(w.Score), true);
        }
        One_(a, ma);
        Lbl(hs, "v", FontSize, Dim);
        One_(b, mb);

        var ws = Weights(a);
        var ms = Enumerable.Range(0, ws.Length).Where(i => ws[i] > 0).ToList();
        float left = _h - 2 - 24 - 24 - 6 - 8 - 146 - 4 * 25 - 32 - FieldH - 12;
        float rh = Math.Max(18, Math.Min(29, left / Math.Max(1, ms.Count)));
        void Pair(string what, string x, string y)
        {
            var r = Row(_side);
            r.style.height = 25; r.style.alignItems = Align.Center; r.style.flexShrink = 0; r.style.borderTopWidth = 1; r.style.borderTopColor = Hair;
            foreach (var (s, grow, col, size) in new[] { (x, 1f, Color.white, FontSize), (what, 0f, Dim, 13.5f), (y, 1f, Color.white, FontSize) })
            {
                var l = Lbl(r, s == "" ? "-" : s, size, col);
                if (grow > 0) { l.style.flexGrow = 1; l.style.flexBasis = 0; } else l.style.width = 110;
                l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
            }
        }
        Pair("Value", a.Value, b.Value); Pair("Wage", a.Wage, b.Wage); Pair("Contract ends", a.Ends, b.Ends); Pair("Minutes", Whole(a.Mins), Whole(b.Mins));
        string group = a.Short == b.Short ? Guards.Group(a.Short) : "their own position";
        string said = $"Percentile against {group} in each player's own league";
        var cap = Clip_(Lbl(_side, said, Sized(said, InnerW, 13.5f), Quiet));
        cap.style.marginTop = 8; cap.style.height = 20; cap.style.marginBottom = 4; cap.style.flexShrink = 0;
        float bar = (InnerW - 2 * 44 - 2 * 34 - 112 - 24) / 2;
        foreach (var i in ms)
        {
            var r = Row(_side);
            r.style.height = rh; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            void Fig(Who w, TextAnchor ta) { var l = Lbl(r, Figure(League.Measures[i].Key, w.V[i]), FontSize, Ink); l.style.width = 44; l.style.unityTextAlign = ta; }
            void Chip(Who w)
            {
                var c = new VisualElement();
                c.style.width = 34; c.style.height = Math.Min(20, rh - 3); c.style.marginLeft = 4; c.style.marginRight = 4; c.style.justifyContent = Justify.Center; c.style.flexShrink = 0;
                Radius(c, 4);
                if (w.P[i] >= 0) c.style.backgroundColor = Band(w.P[i]);
                r.Add(c);
                Lbl(c, w.P[i] < 0 ? "-" : w.P[i].ToString(), 14, w.P[i] < 0 ? Dim : Hex(Olr.Well), true).style.unityTextAlign = TextAnchor.MiddleCenter;
            }
            void Bar_(Who w, bool mirrored)
            {
                var c = new VisualElement();
                c.style.width = bar; c.style.height = 5; c.style.flexShrink = 0; c.style.backgroundColor = Trough; c.style.flexDirection = mirrored ? FlexDirection.RowReverse : FlexDirection.Row;
                Radius(c, 2);
                r.Add(c);
                if (w.P[i] < 0) return;
                var f = new VisualElement();
                f.style.width = Math.Max(3, bar * w.P[i] / 100f); f.style.height = 5; f.style.backgroundColor = Band(w.P[i]);
                Radius(f, 2);
                c.Add(f);
            }
            Fig(a, TextAnchor.MiddleRight); Chip(a); Bar_(a, false);
            var n = Lbl(r, League.Measures[i].Label, 14.5f, Quiet);
            n.style.width = 112; n.style.unityTextAlign = TextAnchor.MiddleCenter; n.style.whiteSpace = WhiteSpace.NoWrap;
            Bar_(b, true); Chip(b); Fig(b, TextAnchor.MiddleLeft);
        }
        var bt = Row(_side);
        bt.style.marginTop = 10; bt.style.flexShrink = 0;
        string last = a.Name.Contains(' ') ? a.Name.Substring(a.Name.LastIndexOf(' ') + 1) : a.Name;
        var back = Box(bt, "Back to " + last, false, 80, () => { _comparing = false; _other = null; _sideDirty = true; }, SideKeep, true);
        back.style.flexGrow = 1; back.style.flexBasis = 0; back.style.overflow = Overflow.Hidden;
        Actions(bt, mb, "Actions for " + (b.Name.Contains(' ') ? b.Name.Substring(b.Name.LastIndexOf(' ') + 1) : b.Name));
    }

    // ---- FM's own parts, for one player -----------------------------------------------------------------------------------

    // Bound under the page FM has open, with the player under the name the part takes it by
    private static bool Bound(VisualElement part, VisualElement into, RecruitStore.Man m)
    {
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(part);
        var el = wrapped.Item1 ?? part;
        into.Add(el);
        Bindings.Key view = default;
        try { view = BindingUtils.GetViewKey(_root); } catch { }
        if (!view.IsValid()) { el.RemoveFromHierarchy(); if (_unbound++ < 40) _bindAgain = true; return false; }   // FM is still making the page
        var key = Fm.Child(view, "olrrecruit");
        var name = Fm.Span("person");
        Fm.B.Set(ref key, ref name, m.Src);
        wrapped.Item2?.Bind(ref key);
        SideRoots.Add(wrapped.Item2);
        return true;
    }

    private static bool _bindAgain;
    private static int _unbound;
    private static int _portraits, _actions;
    private static bool _noPortrait, _noActions;

    // FM's picture at the size it is shown at (the rows' own pictures are made for the rows)
    private static void Portrait(VisualElement into, RecruitStore.Man m, float size)
    {
        var box = new VisualElement();
        box.pickingMode = PickingMode.Ignore;
        box.style.width = size; box.style.height = size; box.style.flexShrink = 0; box.style.overflow = Overflow.Hidden; box.style.backgroundColor = new Color(1, 1, 1, 0.12f);
        Radius(box, size / 2);
        into.Add(box);
        if (_noPortrait || !Settings.On("PlayerPictures")) return;
        try
        {
            var tree = Faces.Template()?.Instantiate();
            if (tree == null) return;
            tree.pickingMode = PickingMode.Ignore;
            tree.style.width = size; tree.style.height = size;
            if (Bound(tree, box, m) && _portraits++ == 0) Note("FM's picture beside the list");
        }
        catch (Exception e) { _noPortrait = true; Note("no picture beside the list: " + Hover.FirstLine(e.Message)); }
    }

    // A button that opens FM's own menu for the player (shortlists, scouting, offers, FM's comparison), as its Actions button
    private static void Actions(VisualElement into, RecruitStore.Man m, string text)
    {
        if (_noActions) return;
        VisualElement b = null;
        try
        {
            b = Box(into, text, false, 80, null, SideKeep);
            b.style.flexGrow = 1.4f; b.style.flexBasis = 0; b.style.marginLeft = 8; b.style.overflow = Overflow.Hidden;
            var menu = FmButton.Menu();
            var holder = new VisualElement();
            holder.style.position = Position.Absolute; holder.style.left = 0; holder.style.right = 0; holder.style.top = 0; holder.style.bottom = 0;
            b.Add(holder);
            if (!Bound(menu, holder, m)) { b.RemoveFromHierarchy(); return; }
            // the wrapper FM may put round it covers the button too
            var w = holder.hierarchy.childCount > 0 ? holder.hierarchy[0] : null;
            if (w != null && w.Pointer != menu.Pointer) { w.style.position = Position.Absolute; w.style.left = 0; w.style.right = 0; w.style.top = 0; w.style.bottom = 0; }
            if (_actions++ == 0) Note("FM's Actions menu on the button");
        }
        catch (Exception e)
        {
            _noActions = true;
            try { b?.RemoveFromHierarchy(); } catch { }
            Note("no actions button: " + Hover.FirstLine(e.Message));
        }
    }
}
