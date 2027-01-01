using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.TransferPlan;

namespace Outlier;

// Recruitment > Transfers > Transfer History (owner 22 Dec 2026: "Completely overhaul the transfer history screen"; he
// picked the lists side by side, then "Both need to be tidier", then "That's better. Add goals + assists columns").
//
// FM's page is two lists one above the other, most of the second out of sight under loans. Outlier shows three in its place:
// the arrivals over the players sold and released on the left, every loan on the right (without loans the sold take the
// right side). One figure a deal, the fee; colour on the ratings only; what else FM knows of a deal is in the row's tip. A
// heading sorts its list. Beside the season's menu: received less spent, and the profit on the players sold.
//
// FM's header (club, season, filter) stays as it is, and FM's two lists stay in the page, out of sight: they follow the club,
// season and filter chosen, so Outlier reads its rows from them (StreamedTable.SourceData) and the count and sum from FM's
// own headings. The page is taken over as FM first fills it (Turned), before it is drawn, and fades in once, complete; for
// another season the old lists stay until the new ones are ready.
//
// 0.10.15 (owner 22 Dec 18:51: "takes a second to load - these screens should all be instant"): his log had FM's lists in
// after 10 ms and the page 0.98 s later, waiting for a goal count and a rating FM never sent. Three things now:
//  * the page is built once FM has stopped answering (Answers), not after a fixed wait;
//  * goals, ratings and the other season figures are asked for in FM's own scope (Page.Scope), where it finds the club and
//    the season it needs for them;
//  * what was read is kept (Past), and our club's season is read once the career has loaded and again after a Continue
//    (Ahead): a page whose rows are known is drawn from that as it opens. FM is asked again behind it all the same.
//
// Read only. Where FM's lists don't come, or on a fault, FM's own page is shown. [Views] TransferHistory.
internal static partial class TransferHistory
{
    private const string InSwitch = "BindableSwitchElement_HasTransfersInList", OutSwitch = "BindableSwitchElement_HasTransferOutList";
    private const float HoldCap = 1.5f, AnswerCap = 0.9f, LateGap = 0.25f, FadeAfter = 0.2f, FontSize = 14f;

    private static Color Name => Hex(Olr.White); private static Color ClubC => Hex(Olr.Second); private static Color Quiet => Hex(Olr.Mute); private static Color None_ => Hex(Olr.Dim);
    private static Color Hair => Hex(Olr.Text, 0.05f); private static Color Rule => Hex(Olr.Text, 0.16f); private static Color Split => Hex(Olr.Text, 0.10f);
    private static Color Hover_ => Hex(Olr.Lifted);
    private const uint ClubInk = Olr.Second, NameInk = Olr.White;

    private sealed class R
    {
        public TypedValue Src;
        public Il2CppSystem.Object Person, Team;
        public string Raw = "", ClubRaw = "", Worth = "", Board = "";
        public double Best = double.NaN, Yellow = double.NaN, Red = double.NaN;
        public bool Asked, More;       // More: what only the tip shows
        public readonly Deal D = new();
        public VisualElement El, Icon;
        public TypedValue Man; public string No = "", Said = "";      // the player, for the columns added; its place in the reading; what those said when the row was made (TransferHistoryCols)
    }

    // One season of one club, from FM's rows to the lists on screen.
    private sealed class Page
    {
        public string Sign = "";
        public object[] From;          // FM's lists, held: another season's never gets the address of one in use
        public readonly List<R> Rows = new();
        public readonly Queue<R> ToAsk = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
        public readonly List<object> Keep = new();
        public readonly Queue<Action> ToDraw = new(), Later = new();   // Later: rows below the part of a list in view
        public string InText = "", OutText = "", Sym = "\u00a3";
        public double Factor = 1;
        public bool Stats = true, Built, Complete, Told, Drawn, Sums;   // Drawn: every row made, laid out next; Sums: a profit came since they were shown
        public float StartedAt, BuiltAt;
        public int Version, BuiltVersion;
        public readonly Answers In = new("transferhistory");
        public Bindings.Key Scope;    // where FM finds the club and the season its players' figures are for
        public string Facts = "";      // what is drawn
        public bool Known, Ahead;      // the facts of an earlier reading; of the one ahead of the page
        public bool MoreAsked;         // what only the tips show
        public int Arrivals;
        public VisualElement El, Old;     // Old: the same page's lists before, on screen until the new ones are ready
        public readonly Dictionary<Part, float> Widths = new();
        public readonly Dictionary<Part, Vector2> At = new();   // where they were scrolled to
        public readonly Dictionary<Part, List<R>> Order = new();   // each list's rows as they stand
        public readonly Dictionary<Part, (VisualElement Head, VisualElement List, ScrollView View, List<(Col Col, float Width, ListCol Of)> Cols)> Lists = new();
    }

    private static VisualElement _root, _in, _out, _body, _figures, _left;   // _left: a page left to FM
    private static readonly List<VisualElement> Hidden = new(), InHead = new(), OutHead = new();
    private static readonly StreamedListView[] InTables = new StreamedListView[2], OutTables = new StreamedListView[2];
    private static Page _page, _next;
    private static bool _broken, _dirty;
    private static float _mountedAt, _rowsAt, _goneAt = -1f, _look, _width, _height;
    private static int _notes, _pages, _scopes;

    // What was read before, newest last: another page with the same rows starts from it
    private sealed class Past { public int Arrivals; public List<R> Rows; public bool Ahead, Stale; }
    private static readonly List<Past> Before = new();
    // the order chosen for each list, for the session
    private static readonly Dictionary<Part, (Col Col, bool Down)> Order = new()
    {
        [Part.In] = (Col.Date, false), [Part.Sold] = (Col.Date, false), [Part.Loan] = (Col.Date, false),
    };

    private static void Note(string s) { if (_notes++ < 24) Out.Line("transferhistory: " + s); }

    public static void Install(Harmony h) =>
        h.Patch(AccessTools.Method(typeof(StreamedListView), nameof(StreamedListView.SetList)),
            postfix: new HarmonyMethod(typeof(TransferHistory), nameof(ListPostfix)));

    // FM gave one of its lists new rows (it does so whether or not the list is on screen)
    private static void ListPostfix(StreamedListView __instance)
    {
        if (_root == null || __instance == null) return;
        try
        {
            var p = __instance.Pointer;
            for (int i = 0; i < 2; i++) if (InTables[i]?.Pointer == p || OutTables[i]?.Pointer == p) { _dirty = true; _rowsAt = Time.realtimeSinceStartup; return; }
        }
        catch { }
    }

    // ---- FM opens the page -----------------------------------------------------------------------------------------------

    // Asked for every switch FM turns, while it fills a page: a name is all it costs.
    public static void Turned(VisualElement turner)
    {
        if (_broken || MatchMode.Live || !Settings.On("TransferHistory")) return;
        string nm = turner.name;
        if (nm == InSwitch || nm == OutSwitch) Notice(turner, true);
    }

    // The census: a page missed as it opened. Left alone while another one is on screen.
    public static bool Wants(string nm) => nm is InSwitch or OutSwitch;

    public static void Notice(VisualElement turner, bool opening = false)
    {
        if (_broken) return;
        VisualElement root = null;
        var a = turner.hierarchy.parent;
        for (int up = 0; up < 3 && a != null && root == null; up++, a = a.hierarchy.parent) if (a.name is "top-half" or "bottom-half") root = a.hierarchy.parent;
        if (root == null) return;
        if (_root != null && _root.Pointer == root.Pointer) { _dirty = true; return; }
        if (_left != null && _left.Pointer == root.Pointer) return;
        if (!opening && _root != null && _root.panel != null && _root.areAncestorsAndSelfDisplayed) return;
        Drop();
        try { Mount(root); }
        catch (Exception e) { Fail(e); }
    }

    // FM's block: header, line, the arrivals' heading and list, line, the departures' heading and list, footnote. All from the
    // arrivals' heading on goes out of sight, for Outlier's part in the same place.
    private static void Mount(VisualElement root)
    {
        BlackBox.Made("transferhistory");
        int t = -1, b = -1, n = root.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            string nm = root.hierarchy[i].name;
            if (nm == "top-half") t = i; else if (nm == "bottom-half") b = i;
        }
        if (t < 2 || b < t + 2) { Note($"FM's page is not the one this was made for ({n} parts, lists at {t} and {b}): left as it is"); _left = root; return; }
        _root = root;
        _in = root.hierarchy[t]; _out = root.hierarchy[b];
        Texts(root.hierarchy[t - 1], InHead); Texts(root.hierarchy[b - 1], OutHead);
        for (int i = t - 1; i < n; i++) Hidden.Add(root.hierarchy[i]);
        foreach (var e in Hidden) e.style.display = DisplayStyle.None;
        FindTables();
        _body = new VisualElement { name = "olr-transfers" };
        _body.style.flexGrow = 1; _body.style.flexShrink = 1; _body.style.flexBasis = 0; _body.style.minHeight = 0;
        _body.style.alignSelf = Align.Stretch;
        root.hierarchy.Add(_body);
        MountFigures(root.hierarchy[0]);
        _mountedAt = _rowsAt = Time.realtimeSinceStartup;
        _dirty = true; _look = 0; _goneAt = -1f;
        Fade.Await(root, () => _root == null || _root.Pointer != root.Pointer || _page is { Complete: true });   // 0.10.17: FM's screen comes with it
        if (_pages == 0) Note("Transfer History found, FM's lists out of sight");
    }

    private static void Texts(VisualElement row, List<VisualElement> into)
    {
        for (int i = 0; i < row.hierarchy.childCount; i++)
        {
            var c = row.hierarchy[i];
            if (c.TryCast<TextElement>() != null) into.Add(c); else Texts(c, into);
        }
    }

    // The sums, left of the season's menu
    private static void MountFigures(VisualElement header)
    {
        if (header.hierarchy.childCount < 2) return;
        _figures = Flat(null);
        _figures.name = "olr-transfer-sums";
        _figures.style.alignItems = Align.Center; _figures.style.marginRight = 36; _figures.style.flexShrink = 0;
        header.hierarchy[header.hierarchy.childCount - 1].hierarchy.Insert(0, _figures);
    }

    private static VisualElement Flat(VisualElement parent)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        parent?.Add(r);
        return r;
    }

    private static void FindTables()
    {
        foreach (var (half, tables) in new[] { (_in, InTables), (_out, OutTables) })
        {
            tables[0] ??= half.Q("table", (string)null)?.TryCast<StreamedListView>();
            tables[1] ??= half.Q("table-EndOfSeason", (string)null)?.TryCast<StreamedListView>();
        }
    }

    private static void Drop()
    {
        ColsDrop();
        foreach (var p in new[] { _page, _next }) Release(p);
        _page = _next = null;
        foreach (var e in Hidden) try { e.style.display = StyleKeyword.Null; } catch { }
        foreach (var e in new[] { _body, _figures }) try { e?.RemoveFromHierarchy(); } catch { }
        Hidden.Clear(); InHead.Clear(); OutHead.Clear();
        InTables[0] = InTables[1] = OutTables[0] = OutTables[1] = null;
        _root = _in = _out = _body = _figures = null;
        _width = _height = 0;
    }

    private static void Release(Page p)
    {
        if (p == null) return;
        Fm.Release(p.Handles);
        foreach (var r in p.Rows) r.El = r.Icon = null;   // the rows' facts may be kept (Before), what was drawn is not
        p.ToAsk.Clear(); p.ToDraw.Clear(); p.Later.Clear();
        foreach (var e in new[] { p.El, p.Old }) try { e?.RemoveFromHierarchy(); } catch { }
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try { Drop(); } catch { }
        Out.Line("transferhistory: off for this session, FM's page shown: " + Hover.FirstLine(e.Message));
    }

    // Another career: nothing read before is of use.
    public static void NewSave()
    {
        Drop(); ColsNewSave();
        Release(_aheadPage);
        Before.Clear();
        _aheadPage = null; _aheadTeam = _aheadYear = null; _aheadScope = default; if (_ahead != Off) _ahead = 0; _aheadStale = false;
    }

    // A Continue: deals, appearances and ratings may be others now.
    public static void Stale()
    {
        _aheadStale = true;
        foreach (var b in Before) b.Stale = true;
    }

    // ---- each frame ------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (_root == null)
            {
                // a fault here costs the reading ahead, not the page
                try { if (_ahead != Off) Ahead(now); }
                catch (Exception e) { AheadDone("off for this session: " + Hover.FirstLine(e.Message)); _ahead = Off; }
                return;
            }
            if (_root.panel == null)
            {
                // off the screen: FM may bring the same page back, so it is kept for a while as it is
                if (_goneAt < 0) _goneAt = now;
                else if (now - _goneAt > 20f) Drop();
                return;
            }
            if (_goneAt >= 0) { _goneAt = -1f; _dirty = true; }
            var p = _next ?? _page;
            if (p != null)
            {
                // while the page is out of sight, or another season is awaited, more than a background read may take
                bool waited = !p.Complete;
                if (p.ToAsk.Count > 0 && (!p.Known || p.Complete)) Asks(p, now, waited);
                Draw(p, waited);
            }
            ColsTick(now);
            if (!_dirty && now < _look) return;
            _look = _page is not { Complete: true } || _next != null ? now : now + 0.1f;   // every frame until the page is there
            _dirty = false;
            Look(now);
            // built in this look: its rows too, and on screen, in the same frame where they fit
            if ((_next ?? _page) is { Built: true, Complete: false, Old: null } b && b.ToDraw.Count > 0)
            {
                Draw(b, true);
                if (b.ToDraw.Count == 0) Look(now);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    private static void Draw(Page p, bool waited)
    {
        if (p.ToDraw.Count == 0) return;
        long until = Until(waited ? 12 : 1.5);
        do p.ToDraw.Dequeue()(); while (p.ToDraw.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until);
    }

    // The rows still to be asked for: at once where the page waits for them, else within Idle's budget.
    private static void Asks(Page p, float now, bool waited)
    {
        long until = 0;
        if (!waited && !Idle.Take(now, out until)) return;
        if (waited) until = Idle.ForPage();
        do Ask(p, p.ToAsk.Dequeue()); while (p.ToAsk.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until);
    }

    private static long Until(double ms) => System.Diagnostics.Stopwatch.GetTimestamp() + (long)(System.Diagnostics.Stopwatch.Frequency * ms / 1000.0);

    private static string Shown(List<VisualElement> head, int i)
    {
        if (i >= head.Count) return "";
        try { return Fm.Text(head[i].TryCast<TextElement>()?.text ?? ""); } catch { return ""; }
    }

    // The list FM has for one side: of its two tables (the season on, or over) the one with as many rows as the heading says.
    private static Il2CppSystem.Collections.IList Source(StreamedListView[] tables, int count, out StreamedListView from)
    {
        from = null;
        Il2CppSystem.Collections.IList first = null;
        foreach (var t in tables)
        {
            Il2CppSystem.Collections.IList l = null;
            try { l = t?.SourceData; } catch { }
            if (l == null) continue;
            if (Fm.N(l) == count) { from = t; return l; }
            if (first == null) { first = l; from = t; }
        }
        return first;
    }

    private static void Look(float now)
    {
        if (InTables[0] == null || OutTables[0] == null) FindTables();
        string inHead = Shown(InHead, 0), outHead = Shown(OutHead, 0);
        int ni = Count(inHead), no = Count(outHead);
        var a = Source(InTables, ni, out var inTable);
        var b = Source(OutTables, no, out var outTable);
        // a list FM leaves empty has no rows to hand over; the headings say so
        bool ready = ni >= 0 && no >= 0 && (ni == 0 || Fm.N(a) == ni) && (no == 0 || Fm.N(b) == no);
        // FM counts otherwise than its lists: taken as they are once they stand still
        if (!ready && ni >= 0 && no >= 0 && (ni == 0 || a != null) && (no == 0 || b != null) && now - _rowsAt > 0.6f) ready = true;
        if (!ready)
        {
            if (_page == null && _next == null && now - _mountedAt > 4f)
            {
                Note($"FM's lists did not come in 4 s (headings '{ni}' and '{no}', rows {Fm.N(a)} and {Fm.N(b)}): FM's page shown");
                _left = _root;
                Drop();
            }
            return;
        }
        string inText = Shown(InHead, 1), outText = Shown(OutHead, 1);
        bool stats = HasStats(inTable) ?? HasStats(outTable) ?? true;
        string sign = $"{(ni == 0 ? 0 : a.Pointer.ToInt64())}/{ni}/{inText}/{(no == 0 ? 0 : b.Pointer.ToInt64())}/{no}/{outText}/{stats}";
        if ((_next ?? _page)?.Sign != sign)
        {
            Release(_next);
            _next = new Page { Sign = sign, InText = inText, OutText = outText, StartedAt = now, From = new object[] { a, b }, Stats = stats };
            Take(_next, ni == 0 ? null : a, true);
            Take(_next, no == 0 ? null : b, false);
            _next.Arrivals = _next.Rows.Count(r => r.D.In);
            _next.Known = Recall(_next);
            _next.Scope = ScopeOf(_next.Arrivals > 0 ? _in : _out);
            _dirty = true;
            if (!_next.Known) return;
        }
        var p = _next ?? _page;
        if (!p.Built)
        {
            bool answered = p.Known || p.ToAsk.Count == 0 && p.In.Settled(now, p.Rows.All(r => r.D.Name != ""), AnswerCap);
            float w = _body.layout.width, h = _body.layout.height;
            if (!answered || float.IsNaN(w) || w < 300 || h < 150) return;
            _width = w; _height = h;
            Build(p);
            return;
        }
        if (!p.Complete)
        {
            if (p.ToDraw.Count > 0) return;
            if (p.Old != null)
            {
                if (!p.Drawn) { p.Drawn = true; return; }   // the new rows have their heights from the next look on
                foreach (var (part, at) in p.At) if (p.Lists.TryGetValue(part, out var l)) l.View.scrollOffset = at;
                p.El.style.visibility = StyleKeyword.Null;
            }
            p.Complete = true;
            while (p.Later.Count > 0) p.ToDraw.Enqueue(p.Later.Dequeue());
            p.Old?.RemoveFromHierarchy(); p.Old = null;
            if (_page != p) Release(_page);
            _page = p; _next = null;
            Figures(p);
            Told(p, now);
            Keep(p, false);
            return;
        }
        if (!p.MoreAsked && p.ToAsk.Count == 0)
        {
            p.MoreAsked = true;
            foreach (var r in p.Rows) if (!r.More) p.ToAsk.Enqueue(r);
        }
        if (p.Sums) Figures(p);
        // the window's size changed, or an answer came late: the lists again
        bool sized = Math.Abs(_body.layout.width - _width) > 2 || Math.Abs(_body.layout.height - _height) > 2;
        if (!sized)
        {
            if (p.Version == p.BuiltVersion || now - p.BuiltAt < LateGap || p.ToAsk.Count > 0 && p.Known) return;
            p.BuiltVersion = p.Version; p.BuiltAt = now;
            if (FactsOf(p) == p.Facts) return;   // FM said the same again
        }
        p.Old = p.El;
        p.At.Clear();
        foreach (var (part, l) in p.Lists) p.At[part] = l.View.scrollOffset;
        p.Built = p.Complete = p.Drawn = false;
        p.Lists.Clear(); p.ToDraw.Clear(); p.Later.Clear();
        _dirty = true;
    }

    // For a season whose player figures it no longer has, FM gives its table a view without them. The figures it would answer
    // with are then this season's, so they are left out here too. null: the table has no view yet.
    private static bool? HasStats(StreamedListView t)
    {
        try
        {
            string view = t?.TryCast<StreamedTable>() is { } st ? TableHeads.View(st) : "";
            return view.Contains("NoSeasonStats") ? false : view.Contains("TransferHistory") ? true : null;
        }
        catch { return null; }
    }

    private static void Take(Page p, Il2CppSystem.Collections.IList list, bool arrivals)
    {
        for (int i = 0, n = Fm.N(list); i < n; i++)
        {
            var row = Fm.AsTyped(list[i]);
            if (row == null) continue;
            var r = new R { Src = row };
            r.D.In = arrivals; r.D.Order = i; r.D.Tag = r; r.No = (arrivals ? "i" : "o") + i;
            p.Rows.Add(r);
            p.ToAsk.Enqueue(r);
        }
    }

    // ---- what was read before, and ahead of the page --------------------------------------------------------------------------

    // The facts of the same rows, read before: the page can be drawn from them. False when they are others, or older than
    // the last Continue.
    private static bool Recall(Page p)
    {
        for (int b = Before.Count - 1; b >= 0; b--)
        {
            var past = Before[b];
            if (past.Stale || past.Arrivals != p.Arrivals || past.Rows.Count != p.Rows.Count || p.Rows.Count == 0) continue;
            bool same = true;
            for (int i = 0; i < p.Rows.Count && same; i++) same = past.Rows[i].Src.Equals(p.Rows[i].Src);
            if (!same) continue;
            for (int i = 0; i < p.Rows.Count; i++) Copy(past.Rows[i], p.Rows[i]);
            p.Ahead = past.Ahead;
            return true;
        }
        return false;
    }

    private static void Copy(R a, R b)
    {
        b.Person = a.Person; b.Man = a.Man; b.Team = a.Team;
        b.Raw = a.Raw; b.ClubRaw = a.ClubRaw; b.Worth = a.Worth; b.Board = a.Board;
        b.Best = a.Best; b.Yellow = a.Yellow; b.Red = a.Red;
        Deal x = a.D, y = b.D;
        y.Loan = x.Loan; y.Date = x.Date; y.DateText = x.DateText; y.Name = x.Name; y.Pos = x.Pos; y.Club = x.Club;
        y.Age = x.Age; y.Apps = x.Apps; y.Subs = x.Subs; y.Goals = x.Goals; y.Assists = x.Assists; y.Rating = x.Rating;
        y.Fee = x.Fee; y.Potential = x.Potential; y.Profit = x.Profit;
    }

    private static void Keep(Page p, bool ahead)
    {
        if (p.Rows.Count == 0 || p.Rows.Any(r => r.D.Name == "")) return;
        foreach (var b in Before) if (ReferenceEquals(b.Rows, p.Rows)) return;
        for (int i = Before.Count - 1; i >= 0; i--)
        {
            var b = Before[i];
            if (b.Stale || b.Arrivals == p.Arrivals && b.Rows.Count == p.Rows.Count && b.Rows[0].Src.Equals(p.Rows[0].Src)) Before.RemoveAt(i);
        }
        if (Before.Count >= 6) Before.RemoveAt(0);
        Before.Add(new Past { Arrivals = p.Arrivals, Rows = p.Rows, Ahead = ahead });
    }

    // Everything a row shows
    private static string FactsOf(Page p)
    {
        var sb = new System.Text.StringBuilder(p.Rows.Count * 80);
        foreach (var r in p.Rows)
        {
            var d = r.D;
            sb.Append(d.Loan).Append('|').Append(d.Date).Append('|').Append(d.DateText).Append('|').Append(d.Name).Append('|').Append(d.Pos).Append('|').Append(d.Club)
              .Append('|').Append(d.Age).Append('|').Append(d.Apps).Append('|').Append(d.Subs).Append('|').Append(d.Goals).Append('|').Append(d.Assists).Append('|').Append(d.Rating)
              .Append('|').Append(d.Fee).Append('|').Append(r.Person != null).Append(r.Team != null).Append(';');
        }
        return sb.ToString();
    }

    private static Bindings.Key ScopeOf(VisualElement at)
    {
        var scope = Fm.Scope(at, out string found, "team", "year");
        if (_scopes++ < 4) Note($"the players' figures are asked for in FM's scope: {found}");
        return scope;
    }

    // Our club's season, read once the career has loaded and again after a Continue, in quiet moments. FM's own tile for it
    // (TransferHistoryInCell) sets the same two: the club, and its division's current year.
    private const int Off = 5;
    private static int _ahead;                     // 0 not read, 1 the club and year asked, 2 the lists, 3 their rows, 4 done
    private static bool _aheadStale;
    private static float _aheadAt, _aheadNext;
    private static int _aheadNotes;
    private static TypedValue _aheadTeam, _aheadYear, _all;
    private static Bindings.Key _aheadScope;
    private static Il2CppSystem.Collections.IList _aheadIn, _aheadOut;
    private static bool _gotIn, _gotOut;
    private static Page _aheadPage;
    private const string OurTeam = "game.GameCurrentManagerClubTeam", Season_ = "Club.DomesticDivision.SeasonTransferInfo.";

    private static void Ahead(float now)
    {
        if (_ahead == 4)
        {
            if (!_aheadStale) return;
            _ahead = 0;
        }
        if (now < _aheadNext || !Settings.On("TransferHistory")) return;
        if (_ahead == 0)
        {
            _aheadNext = now + 0.25f;
            if (League.BeforeCareer || !League.Ready || MatchMode.Live || !Calm.MayRead("transfers", 5f)) return;
            _ahead = 1; _aheadAt = now; _aheadStale = false;
            _aheadIn = _aheadOut = null; _gotIn = _gotOut = false;
            TypedValue team = null;
            Fm.Once(OurTeam, v => team = Fm.Rewrap(v));
            Fm.Once(OurTeam + ".Club.DomesticDivision.CurrentYear.PropertyValue", v =>
            {
                if (_ahead != 1 || team?.Get() == null || v?.Get() == null) return;
                var year = Fm.Rewrap(v);
                // 0.10.17: and the filter, 0 for every deal, as FM's own small tile sets it (his log: without it FM gave no list)
                _all ??= TypedValue.Create(0);
                // made anew each time: FM may have cleared one nothing is asked from any more
                _aheadScope = Fm.Place(null, ("team", team), ("year", year), ("transfertype", _all));
                _aheadTeam = team; _aheadYear = year;   // held for as long as the scope is
                _ahead = 2;
            });
            return;
        }
        if (_ahead < 3 && now - _aheadAt > 6f)
        {
            AheadDone($"FM gave no {(_ahead == 1 ? "club and season" : $"list ({(_gotIn ? "arrivals only" : _gotOut ? "departures only" : "neither")})")}");
            return;
        }
        if (_ahead == 1 || !Calm.MayRead("transfers")) return;
        if (_ahead == 2)
        {
            if (_aheadPage == null)
            {
                _aheadPage = new Page { Scope = _aheadScope };
                void List(string which, Action<Il2CppSystem.Collections.IList> sink) =>
                    _aheadPage.Handles.Add(Fm.Request(_aheadTeam, Season_ + which, v => { if (Fm.AsList(v) is { } l) sink(l); }, _aheadScope));
                List("SeasonTransfersInPlayers", l => { _aheadIn = l; _gotIn = true; });
                List("SeasonTransfersOutPlayers", l => { _aheadOut = l; _gotOut = true; });
                return;
            }
            if (!_gotIn || !_gotOut) return;
            _aheadPage.StartedAt = now;
            Take(_aheadPage, _aheadIn, true);
            _aheadPage.Arrivals = _aheadPage.Rows.Count;
            Take(_aheadPage, _aheadOut, false);
            _ahead = 3;
            return;
        }
        var p = _aheadPage;
        if (p.ToAsk.Count > 0) { Asks(p, now, false); return; }
        if (!p.In.Settled(now, p.Rows.All(r => r.D.Name != ""), 3f)) return;
        Keep(p, true);
        foreach (var r in p.Rows)
        {
            Faces.Fetch(r.Raw, r.D.Name, () => r.Person, false);
            Faces.Fetch(r.ClubRaw, r.D.Club, () => r.Team, true);
        }
        AheadDone($"{p.Arrivals} in and {p.Rows.Count - p.Arrivals} out in {(now - p.StartedAt) * 1000:0} ms; not answered: {p.In.Missing()}");
    }

    private static void AheadDone(string said)
    {
        if (_aheadNotes++ < 4) Note("read ahead: " + said);
        Release(_aheadPage);
        _aheadPage = null; _aheadIn = _aheadOut = null;
        _ahead = 4;
    }

    // ---- a deal's facts: the paths of FM's own columns (RecruitmentFeedbackTableFactory) -------------------------------------

    private static void Req(Page p, R r, string path, Action<TypedValue> sink, bool counts = true)
    {
        bool asked = false;
        if (counts) p.In.Sent(path);
        void Came(TypedValue v)
        {
            if (!asked && counts) { asked = true; p.In.In(path); }
            if (v == null) return;   // FM may answer nothing first, and again when the season in its scope changes
            if (counts) p.Version++;
            try { sink(v); } catch { }
        }
        try { p.Handles.Add(Fm.Request(r.Src, path, Came, p.Scope)); }
        catch (Exception e) when (p.Scope.IsValid())
        {
            Note($"{path} could not be asked for in FM's scope, asked without: {Hover.FirstLine(e.Message)}");
            p.Scope = default;
            p.Handles.Add(Fm.Request(r.Src, path, Came));
        }
    }

    private static string Str(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }
    private static double Num(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value; }
    private static bool Yes(TypedValue v) { var x = Fm.Num(v); return x != null && !double.IsNaN(x.Value) ? x.Value != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase); }

    private static void Ask(Page p, R r)
    {
        var d = r.D;
        if (r.Asked) { if (!r.More) AskMore(p, r); return; }
        r.Asked = true;
        string team = d.In ? "SellingTeam" : "BuyingTeam";
        Req(p, r, "Date", v => { var s = Str(v); d.Date = DateOf(s); if (d.Date.Year == 0 && !s.Contains("{")) d.DateText = s; });
        Req(p, r, "IsOnLoan", v => d.Loan = Yes(v));
        Req(p, r, "Fee", v => d.Fee = Num(v));
        Req(p, r, "Player", v => { try { r.Person = v.Get(); r.Man = Fm.Rewrap(v) ?? v; } catch { } });
        Req(p, r, "Player.Name", v => { r.Raw = v.AsString() ?? ""; d.Name = Fm.Text(r.Raw); if (d.Name != "") Out.AddPrivate(new[] { d.Name }); });
        Req(p, r, "Player.Age", v => d.Age = Num(v));
        Req(p, r, "Player.BestPositionShortString", v => d.Pos = Str(v));
        Req(p, r, team, v => { try { r.Team = v.Get(); } catch { } });
        Req(p, r, team + ".Name", v => { r.ClubRaw = v.AsString() ?? ""; d.Club = Fm.Text(r.ClubRaw); });
        Req(p, r, "Player.OverallAppearances.PropertyValue", v => d.Apps = Num(v));
        Req(p, r, "Player.OverallAppearances.Count", v => d.Subs = Num(v));
        Req(p, r, "Player.Goals", v => d.Goals = Num(v));
        Req(p, r, "Player.OverallAssists.PropertyValue", v => d.Assists = Num(v));
        Req(p, r, "Player.AverageRating", v => d.Rating = Num(v));
        Req(p, r, "Profit", v => { d.Profit = Num(v); p.Sums = true; });
    }

    private static void AskMore(Page p, R r)
    {
        r.More = true;
        var d = r.D;
        void More(string path, Action<TypedValue> sink) => Req(p, r, path, sink, false);
        More("PotentialFee", v => d.Potential = Num(v));
        More("Player.TransferValueRange.TransferValueRangeString", v => r.Worth = Str(v));
        More("BoardTransferConfidenceFeedback.Grade", v => r.Board = Grade(Str(v)));
        if (!p.Stats) return;
        More("Player.ManOfMatch.PropertyValue", v => r.Best = Num(v));
        More("Player.YellowCards.PropertyValue", v => r.Yellow = Num(v));
        More("Player.RedCards.PropertyValue", v => r.Red = Num(v));
    }

    // ---- the lists -------------------------------------------------------------------------------------------------------

    private static List<Deal> Of(Page p, Part part) => p.Rows.Select(r => r.D).Where(d => d.Part == part).ToList();

    private static void Build(Page p)
    {
        BlackBox.Made("transferhistory");
        p.Built = true; p.BuiltVersion = p.Version; p.BuiltAt = Time.realtimeSinceStartup; p.Facts = FactsOf(p);
        var all = p.Rows.Select(r => r.D).ToList();
        (p.Factor, p.Sym, _) = Scale(all, p.InText, p.OutText);

        var el = p.El = Row(_body);
        el.name = "olr-transfer-lists";
        el.style.position = Position.Absolute;
        el.style.left = 0; el.style.right = 0; el.style.top = 0; el.style.bottom = 0;
        if (p.Old != null) el.style.visibility = Visibility.Hidden; else Fade.Hold(el, () => p.Complete, HoldCap, p.BuiltAt - p.StartedAt < FadeAfter ? 0.001f : 0.14f);

        const float line = 51;
        var arrivals = Of(p, Part.In); var sold = Of(p, Part.Sold); var loans = Of(p, Part.Loan);
        var (lw, rw) = Sides(_width, line, loans.Count > 0);
        var left = Column(el, lw);
        var rule = new VisualElement();
        rule.style.width = 1; rule.style.marginLeft = 24; rule.style.marginRight = 26; rule.style.marginTop = 10; rule.style.marginBottom = 6; rule.style.flexShrink = 0;
        rule.style.backgroundColor = Split;
        el.Add(rule);
        var right = Column(el, rw);
        float h = _height - 10;   // the lists' own space from FM's line
        if (loans.Count > 0)
        {
            var (top, bottom) = Heights(h, arrivals.Count, sold.Count);
            List(p, left, Part.In, arrivals, "Transfers In", p.InText, lw, top);
            var gap = new VisualElement();
            gap.style.height = Gap / 2; gap.style.marginBottom = Gap / 2; gap.style.marginLeft = PadL; gap.style.flexShrink = 0;
            gap.style.borderBottomWidth = 1; gap.style.borderBottomColor = Split;
            left.Add(gap);
            List(p, left, Part.Sold, sold, "Sold and Released", p.OutText, lw, bottom);
            List(p, right, Part.Loan, loans, "Out on Loan", "", rw, Height(h, loans.Count));
        }
        else
        {
            List(p, left, Part.In, arrivals, "Transfers In", p.InText, lw, Height(h, arrivals.Count));
            List(p, right, Part.Sold, sold, "Sold and Released", p.OutText, rw, Height(h, sold.Count));
        }
    }

    private static VisualElement Column(VisualElement parent, float width)
    {
        var c = new VisualElement();
        c.style.width = width; c.style.flexShrink = 0; c.style.paddingTop = 10;
        parent.Add(c);
        return c;
    }

    private static void List(Page p, VisualElement into, Part part, List<Deal> deals, string title, string sum, float width, float height)
    {
        var t = Row(into);
        t.style.height = TitleH; t.style.alignItems = Align.Center; t.style.paddingLeft = PadL; t.style.paddingRight = PadR; t.style.flexShrink = 0;
        Lbl(t, title, 17, Name, true);
        Lbl(t, deals.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), 16, Quiet).style.marginLeft = 10;
        var gap = new VisualElement(); gap.style.width = 12; gap.style.flexShrink = 0; t.Add(gap); Cols[part].Button(t, p.Keep);
        if (sum != "")
        {
            var s = Lbl(t, sum, 17, Name, true);
            s.style.marginLeft = StyleKeyword.Auto;
            s.pickingMode = PickingMode.Position;
            Tip.Add(s, (_, __) => AddOns(p, title, deals));
        }

        var cols = Placed(p, part, width);
        var head = Row(into);
        head.style.height = HeadH; head.style.alignItems = Align.Center; head.style.flexShrink = 0;
        head.style.paddingLeft = PadL; head.style.paddingRight = PadR;
        head.style.borderBottomWidth = 1; head.style.borderBottomColor = Rule;

        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.height = height; sv.style.flexShrink = 0;
        SlimScroll(sv);
        into.Add(sv);
        p.Lists[part] = (head, sv.contentContainer, sv, cols); p.Widths[part] = width;
        Cols[part].Hear(head, at_ => ColumnAt(p, part, at_), p.Keep); Cols[part].Hear(sv, at_ => ColumnAt(p, part, at_), p.Keep);
        Head(p, part);
        foreach (var d in deals) ((R)d.Tag).El = null;
        if (deals.Count == 0)
        {
            var none = Lbl(sv.contentContainer, "None this season", FontSize, Quiet);
            none.style.marginLeft = PadL; none.style.height = RowH; none.style.unityTextAlign = TextAnchor.MiddleLeft;
            return;
        }
        int seen = (int)(height / RowH) + 1, at = 0;
        var rows = p.Order[part] = InOrder(p, part, deals);
        foreach (var r in rows)
            (at++ < seen || p.Old != null ? p.ToDraw : p.Later).Enqueue(() => { if (r.El == null) sv.contentContainer.Add(r.El = Line_(p, r, part, cols)); });
        Tip.Add(sv, (at_, _) => Under(p, part, sv, at_));
    }

    private static string Title(Col c, Part part, ListCol of) => c switch { Col.More => of.Heading, Col.Club => part == Part.In ? "From" : "To", _ => c.ToString() };
    private static bool Right(Col c, ListCol of) => c == Col.More ? of.Align > 0 : c is not (Col.Date or Col.Player or Col.Position or Col.Club);

    // The headings of a list; a click sorts by one, another turns the order round. The arrow is drawn: FM's font has none.
    private static void Head(Page p, Part part)
    {
        var (head, _, _, cols) = p.Lists[part];
        head.Clear();
        var (by, down) = Order[part];
        foreach (var (c, w, of) in cols)
        {
            var cell = Cell(head, c, w, of);
            cell.style.height = HeadH; cell.style.justifyContent = Justify.Center; cell.style.paddingLeft = 0;
            bool on = c == by && (c != Col.More || of.Key == By.GetValueOrDefault(part));
            var l = Lbl(cell, Title(c, part, of), 12, on ? ClubC : Quiet); l.style.whiteSpace = WhiteSpace.NoWrap;
            string key = of?.Key ?? OwnCols.Key(c); var tells = of ?? OwnCols.Of(part).Of(key); Tip.Add(cell, (_, __) => ColumnHost.Told(tells, false, Hex(Olr.Accent)));
            if (on)
            {
                var arrow = new VisualElement();
                arrow.pickingMode = PickingMode.Ignore;
                arrow.style.width = 8; arrow.style.height = 6; arrow.style.marginLeft = c == Col.More ? 2 : 5; arrow.style.flexShrink = 0;
                Paint(arrow, (g, r) =>
                {
                    g.fillColor = Hex(Olr.Accent);
                    g.BeginPath();
                    float y0 = down ? r.yMin : r.yMax, y1 = down ? r.yMax : r.yMin;
                    g.MoveTo(new Vector2(r.xMin, y0)); g.LineTo(new Vector2(r.xMax, y0)); g.LineTo(new Vector2(r.center.x, y1));
                    g.ClosePath(); g.Fill();
                }, p.Keep);
                cell.Add(arrow);
            }
            ColumnDrag.Ground(cell, on); Cols[part].Acts[key] = () => Sort(p, part, c, of);
        }
    }

    private static void Sort(Page p, Part part, Col c, ListCol of = null)
    {
        if (!p.Complete) return;
        var (by, down) = Order[part];
        bool again = c == by && (c != Col.More || of?.Key == By.GetValueOrDefault(part)); if (c == Col.More) By[part] = of.Key;
        Order[part] = (c, again ? !down : c == Col.More ? !of.Low : DownFirst(c));
        Head(p, part);
        var (_, list, view, cols) = p.Lists[part];
        list.Clear();
        var rows = p.Order[part] = InOrder(p, part, Of(p, part));
        foreach (var r in rows) list.Add(r.El ??= Line_(p, r, part, cols));
        view.scrollOffset = Vector2.zero;
    }

    private static VisualElement Cell(VisualElement row, Col c, float w, ListCol of)
    {
        var e = Row(row);
        e.style.width = w; e.style.flexShrink = 0; e.style.alignItems = Align.Center;
        e.style.justifyContent = Right(c, of) ? Justify.Center : Justify.FlexStart;
        if (c == Col.Position) e.style.paddingLeft = 18;   // clear of the age's right edge
        else if (of != null && !Right(c, of) && c != Col.Player) e.style.paddingLeft = OwnCols.Pad;      // what stands before it may be at its right edge
        e.style.overflow = Overflow.Hidden;
        e.pickingMode = PickingMode.Ignore;
        return e;
    }

    private static VisualElement Line_(Page p, R r, Part part, List<(Col Col, float Width, ListCol Of)> cols)
    {
        var d = r.D;
        var e = Flat(null);
        e.style.height = RowH; e.style.alignItems = Align.Center; e.style.flexShrink = 0;
        e.style.paddingLeft = PadL; e.style.paddingRight = PadR - Gutter;   // the list has the rest beside it
        e.style.borderBottomWidth = 1; e.style.borderBottomColor = Hair;
        e.pickingMode = PickingMode.Position;
        VisualElement icon = null;
        r.Said = SaysOf(p, r, part, cols);
        foreach (var (c, w, of) in cols)
        {
            var cell = Cell(e, c, w, of);
            void Text(string s, Color col) => Lbl(cell, s, FontSize, s == "-" ? None_ : col);
            switch (c)
            {
                case Col.Date: Text(DateText(d), Quiet); break;
                case Col.Player:
                    cell.pickingMode = PickingMode.Position;
                    if (r.Person != null) icon = PlayerIcon.For(cell, r.Person, () => Facts(p, r), FaceSize.Row, Faces.Id(r.Raw, d.Name));
                    Fill(NameLink(cell, r.Raw, d.Name, FontSize, Name, false, NameInk)).style.marginRight = 10;
                    break;
                case Col.Age: Text(Whole(d.Age), Quiet); break;
                case Col.Position: Text(d.Pos == "" ? "-" : d.Pos, Quiet); break;
                case Col.Club:
                    cell.pickingMode = PickingMode.Position;
                    if (d.Club == "") { Text(d.In ? "Free agent" : "Released", Quiet); break; }
                    if (r.Team != null) Faces.Crest(cell, FaceSize.Small, r.ClubRaw, d.Club, () => r.Team);
                    Fill(NameLink(cell, r.ClubRaw, d.Club, FontSize, ClubC, false, ClubInk));
                    break;
                case Col.Apps: Text(TransferPlan.Apps(d), Name); break;
                case Col.Goals: Text(Whole(d.Goals), Name); break;
                case Col.Assists: Text(Whole(d.Assists), Name); break;
                case Col.Rating: Text(RatingText(d.Rating), RatingCol((float)d.Rating)); break;
                case Col.Fee: Text(TransferPlan.Fee(d, p.Factor, p.Sym), d.Loan ? Quiet : Name); break;
                case Col.More: ColumnHost.Value(cell, Val(p, r, part, of), Known(p, r, part, of), w - (Right(c, of) ? 4 : OwnCols.Pad + 2), FontSize, Name, None_); break;
            }
        }
        e.RegisterCallback(Enter); e.RegisterCallback(Leave);
        r.Icon = icon;
        return e;
    }

    // The row under the mouse, by its place in the list: one check a list, not one a row. Over the row's icon: FM's card.
    private static Tip.Info Under(Page p, Part part, ScrollView view, Vector2 at)
    {
        if (!p.Order.TryGetValue(part, out var rows)) return null;
        int i = TransferPlan.RowAt(at.y, view.scrollOffset.y, rows.Count);
        if (i < 0) return null;
        var r = rows[i];
        if (r.Icon != null && r.Icon.worldBound.Contains(view.LocalToWorld(at))) return null;
        var f = Facts(p, r);
        return f.Rows.Count > 0 ? f : null;
    }

    // One pair for every row: the row under the mouse is lit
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
        try { var e = row?.TryCast<VisualElement>(); if (e != null) e.style.backgroundColor = on ? Hover_ : new Color(0, 0, 0, 0); } catch { }
    }

    // What the row leaves out
    private static Tip.Info Facts(Page p, R r)
    {
        var d = r.D;
        var i = new Tip.Info { Title = d.Name, Accent = Hex(Olr.Accent) };
        if (!d.Loan)
        {
            if (d.Potential > d.Fee && d.Fee >= 0) i.Row("Fee with every add-on", Money(d.Potential * p.Factor, p.Sym));
            if (!d.In && !double.IsNaN(d.Profit) && d.Profit != 0) i.Row("Profit", Signed(d.Profit * p.Factor, p.Sym));
        }
        if (r.Worth != "" && r.Worth.Any(char.IsDigit)) i.Row("Current value", r.Worth);
        if (r.Board != "") i.Row("Board verdict", r.Board);
        if (p.Stats)
        {
            if (r.Best > 0) i.Row("Player of the match", Whole(r.Best));
            if (r.Yellow > 0) i.Row("Yellow cards", Whole(r.Yellow));
            if (r.Red > 0) i.Row("Red cards", Whole(r.Red));
        }
        return i;
    }

    // A list's sum: what it can still grow to
    private static Tip.Info AddOns(Page p, string title, List<Deal> deals)
    {
        double more = deals.Where(d => !d.Loan && d.Fee >= 0 && d.Potential > d.Fee).Sum(d => d.Potential - d.Fee) * p.Factor;
        return more > 0 ? new Tip.Info { Title = title, Accent = Hex(Olr.Accent) }.Row("Maximum add-ons outstanding", Money(more, p.Sym)) : null;
    }

    private static void Figures(Page p)
    {
        p.Sums = false;
        if (_figures == null) return;
        _figures.Clear();
        foreach (var (what, v) in new[] { ("Balance", Balance(p.InText, p.OutText, p.Sym)), ("Profit On Sales", Profit(p.Rows.Select(r => r.D), p.Factor, p.Sym)) })
        {
            if (v == "") continue;
            var f = new VisualElement();
            f.style.marginLeft = 34;
            Lbl(f, what, 12, Quiet);
            Lbl(f, v, 17, Name, true);
            _figures.Add(f);
        }
    }

    // What came, once for each of the first pages: the facts not seen in the game before are counted
    private static void Told(Page p, float now)
    {
        if (p.Told || _pages++ >= 6) return;
        p.Told = true;
        var d = p.Rows.Select(r => r.D).ToList();
        int N(Func<Deal, bool> f) => d.Count(f);
        var (_, _, ok) = Scale(d, p.InText, p.OutText);
        Note($"{N(x => x.In)} in, {N(x => x.Part == Part.Sold)} sold, {N(x => x.Part == Part.Loan)} on loan in {(now - p.StartedAt) * 1000:0} ms ({(now - _mountedAt) * 1000:0} ms after the page was found); " +
             $"{(p.Known ? p.Ahead ? "read ahead" : "read before" : $"not answered: {p.In.Missing()}")}; dates {N(x => x.Date.Year > 0)}, names {N(x => x.Name != "")}, clubs {N(x => x.Club != "")}, positions {N(x => x.Pos != "")} (e.g. '{d.FirstOrDefault(x => x.Pos != "")?.Pos}'), " +
             $"apps {N(x => x.Apps > 0)}, goals {N(x => !double.IsNaN(x.Goals))}, ratings {N(x => x.Rating > 0)}, fees {N(x => x.Fee >= 0)}, profits {N(x => !double.IsNaN(x.Profit) && x.Profit != 0)} (lowest {d.Where(x => !double.IsNaN(x.Profit)).Select(x => x.Profit).DefaultIfEmpty(0).Min():0}); factor {p.Factor} ({(ok ? "FM's sums agree" : "not checked")}); figures {(p.Stats ? "shown" : "left out as FM does")}; {_width:0} x {_height:0}");
    }
}
