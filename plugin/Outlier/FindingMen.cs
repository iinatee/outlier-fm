using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;

namespace Outlier;

// Whose pizza each finding of Key Findings is (Nathan 25 Dec 2026: "We should be using our own scale throughout"). In 0.34 all four stayed on FM's range: the
// player was looked for by his figures, but FM's pizza counts the league's games and Outlier's figures of a player are of all competitions, so none was level.
// FM's own page knows: Team.KeyFindingsVisuals.SubjectRecordList is the list of its findings, each with ObservationData, a pizza's figures (DataPointList) and its
// Player (FM's templates "Data Hub" and "OnThePitchSpiderGraphBlock"). Read after the league's clubs in a quiet moment, and by the page if it is opened first; a
// tile is known in it by its figures. In 0.35 that failed too: the list was read, four pizzas of four named players, and no tile was found in it, so FM words the
// figures of the list in another way than those of a tile. So the tile itself is asked first: the templates of every pizza have what it draws by the name
// polygonobservation (DataPointList, Competition, Player), and the list is what is left where a tile doesn't say. Read only. Log: "findingmen:".
internal static class FindingMen
{
    private const string Part = "findingmen";
    private const float Cap = 1f, By = 4f;
    private const int Most = 24;

    private sealed class One { public readonly Named Who = new(); public List<(string Name, double Value)> Figures; }
    private sealed class Tile { public readonly Named Who = new(); public double First; public bool Done; }

    private static ClubAsk _a;                  // a reading under way
    private static List<One> _now, _have;       // _have null: nothing read, or out of date
    private static bool _listed, _again;
    private static ClubAsk _near;               // the tiles' own answers under way
    private static float _nearFrom;
    private static readonly Dictionary<IntPtr, Tile> Tiles = new();     // by FM's chart, for as long as the page is in view
    private static int _missed;
    private static float _from, _wanted = -1f;
    private static int _notes, _faults;

    private static bool On => _faults < 4 && !Settings.PartOff(Part);
    internal static bool Busy => _a != null || _near != null;

    // another save, a Continue or a match: FM makes its findings anew
    internal static void NewSave() { Drop(); _have = null; _again = false; Forget(); }
    private static void Drop() { _a?.End(); _a = null; _now = null; _wanted = -1f; }

    private static void Forget() { _near?.End(); _near = null; Tiles.Clear(); }

    // Whose this pizza is, as the tile itself says; chart: FM's, first: the first of its figures, by which another pizza in the same chart is known. Null: not
    // known yet (Hold is true for as long as it is worth waiting) or the tile doesn't say
    internal static (string Name, string Raw)? Near(UnityEngine.UIElements.VisualElement chart, UnityEngine.UIElements.VisualElement page, double first)
    {
        if (chart == null || !On || MatchMode.Live) return null;
        if (Tiles.TryGetValue(chart.Pointer, out var t) && t.First == first) return t.Who.Name == "" ? null : (t.Who.Name, t.Who.Raw);
        t = Tiles[chart.Pointer] = new Tile { First = first };
        try
        {
            var v = Fm.Context(chart, "polygonobservation", out var where, true, page);
            if (_notes++ < 10) Out.Line($"{Part}: a tile's own pizza {(v == null ? "is not named" : "stands at " + where)}");
            if (v == null || Fm.Rewrap(v) is not { } of) { t.Done = true; return null; }
            if (_near == null) { _near = new ClubAsk(Part); _nearFrom = UnityEngine.Time.realtimeSinceStartup; }
            _near.Named(of, "Player", t.Who, at: ClubAsk.PlaceOf(null, ClubOurs.Team, null, true, null, ("teamrequestingreport", ClubOurs.Team)));
        }
        catch (Exception e) { t.Done = true; _faults++; Out.Line($"{Part}: {Hover.FirstLine(e.Message)}"); }
        return null;
    }
    internal static bool Asking => _near != null;

    // Key Findings is about to be drawn: true while it should wait
    internal static bool Hold(float now)
    {
        if (_near != null && now - _nearFrom < Cap) return true;
        if (!On || MatchMode.Live || League.BeforeCareer || _have != null) return false;
        if (_wanted < 0f) _wanted = now;
        if (_a == null && ClubOurs.Who(now)) Start(now);
        return now - _wanted < Cap;
    }

    // A tile that is not in the list as it was read (FM has made its findings anew since): read once more, before anything is drawn
    internal static bool Again(float now)
    {
        if (!On || _again || _a != null || _have is not { Count: > 0 } || MatchMode.Live || ClubOurs.Team == null) return false;
        _again = true; _have = null;
        return Hold(now);
    }
    internal static void Shown() { _again = false; Forget(); }

    private static void Start(float now)
    {
        _from = now; _listed = false; _now = new List<One>();
        var a = _a = new ClubAsk(Part); var into = _now;
        var at = ClubAsk.PlaceOf(null, ClubOurs.Team, null, true, null, ("teamrequestingreport", ClubOurs.Team));
        a.List(ClubOurs.Team, "KeyFindingsVisuals.SubjectRecordList", rows =>
        {
            if (_listed || rows.Count == 0) return;
            _listed = true;
            foreach (var row in rows)
            {
                var o = new One(); into.Add(o);
                // the observation first, then from it: what it is (a pizza, a scatter, a map) is known only then. Only a pizza has the two asked for
                a.Ask(row, "ObservationData", v =>
                {
                    if (o.Figures != null || v.Get() == null) return;
                    o.Figures = new(); var of = Fm.Rewrap(v);
                    a.Named(of, "Player", o.Who, at: at, counts: false);
                    a.List(of, "DataPointList", points =>
                    {
                        var l = points.ConvertAll(Value);
                        if (l.Count >= 3 && l.TrueForAll(x => x != null)) o.Figures = l.ConvertAll(x => x.Value);
                    }, false, at, Most);
                }, true, at);
            }
        }, true, at, Most);
    }

    private static (string, double)? Value(TypedValue point)
    {
        try { return point?.Get()?.TryCast<Record>() is { } r && Charts.Field(r, null, "SubjectStatValue") is { } v ? (KeyFindings.S(r, "StatNameLabel"), v) : null; } catch { return null; }
    }

    internal static void Tick(float now)
    {
        if (_near != null) TickNear(now);
        if (_a == null && _have != null || !On || League.BeforeCareer || MatchMode.Live) return;
        try
        {
            if (_a == null)
            {
                if (ClubScale.OursIn && ClubOurs.Ready(now, Part) && ClubOurs.Team != null) Start(now);
                return;
            }
            _a.Pump(_wanted >= 0f ? Idle.ForPage(1.5) : System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 1000);
            int pizzas = _now.Count(o => o.Figures is { Count: > 0 }), known = _now.Count(o => o.Figures is { Count: > 0 } && o.Who.Name != "");
            float took = now - _from;
            // all are in; or the list is, and what has not come for a while is not a player's
            bool whole = _listed && _a.AllIn && (pizzas > 0 && known == pizzas && took > 0.1f || took > 0.6f);
            if (!whole && took < By) return;
            if (_notes++ < 10)
                Out.Line($"{Part}: {_now.Count} findings, {pizzas} pizzas, {known} of a named player, in {took * 1000:0} ms, {_a.Count} asks, {(_wanted >= 0f ? "for the page" : "ahead")}{(_listed ? "" : "; NO LIST came")}{(_a.AllIn ? "" : "; not answered: " + _a.Missing)}");
            var got = _now; Drop(); _have = got;
        }
        catch (Exception e) { Out.Line($"{Part}: {Hover.FirstLine(e.Message)}"); Drop(); _have = new(); _faults++; }
    }

    private static void TickNear(float now)
    {
        try
        {
            _near.Pump(Idle.ForPage(1.5));
            float took = now - _nearFrom;
            if (!(_near.AllIn && Tiles.Values.All(t => t.Done || t.Who.Name != "")) && took < Cap) return;
            if (_notes++ < 20) Out.Line($"{Part}: {Tiles.Values.Count(t => t.Who.Name != "")} of {Tiles.Count} pizzas named by their own tiles in {took * 1000:0} ms{(_near.AllIn ? "" : "; not answered: " + _near.Missing)}");
        }
        catch (Exception e) { Out.Line($"{Part}: {Hover.FirstLine(e.Message)}"); _faults++; }
        _near?.End(); _near = null;
        foreach (var t in Tiles.Values) t.Done = true;
    }

    // The player of a pizza with these figures. Name "": it is in the list, but not a player's. Null: it is not in the list
    internal static (string Name, string Raw)? Of(IReadOnlyList<(string Name, double Value)> figures)
    {
        if (_have == null) return null;
        int i = PeerScaleRule.Same(figures, _have.ConvertAll(o => (IReadOnlyList<(string, double)>)o.Figures));
        if (i >= 0) return (_have[i].Who.Name, _have[i].Who.Raw);
        if (_have.Count > 0 && _missed++ < 4)
            Out.Line($"{Part}: not in the list: {Said(figures)}; the list has: {string.Join(" | ", _have.Where(o => o.Figures is { Count: > 0 }).Select(o => Said(o.Figures)))}");
        return null;
        static string Said(IReadOnlyList<(string Name, double Value)> l) => string.Join(", ", l.Select(f => $"{f.Name} {f.Value:0.###}"));
    }
}
