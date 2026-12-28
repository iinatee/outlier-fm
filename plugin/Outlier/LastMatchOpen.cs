using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Last Match's graphs when opened ("Build it as drawn", the owner 24 Dec 2026 18:54): heat map, match story, shots (LastMatchCard.cs draws them). FM opens and
// closes its own pop-up; what FM has in it is put away and Outlier's page stands in its place. The pop-ups are known by FM's names for them (his 0.23.0 log),
// and only while Last Match is the page behind. The match's players, shots and scorers are asked for as soon as that page stands, so that they are there at
// the click; one player's maps with and without the ball while the pop-up is open. The pop-up is held out of sight until ours is made (Fade.Await). What goes
// wrong gives FM's own back, three times and it stays FM's. The Pass Map pop-up isn't one of them (LastMatch.cs). Logged as "lastmatchopen:".
internal static class LastMatchOpen
{
    // The panel FM opens, what is shown in it, whose
    private static readonly Dictionary<string, (string Kind, bool Theirs, string Title)> Cards = new()
    {
        ["HeatMapsCard"] = ("heat", false, "Heat map"), ["ActionZonesMapCard"] = ("heat", true, "Heat map"), ["OnThePitchxGGraphCard"] = ("story", false, "xG and momentum"),
        ["MatchMomentumDH"] = ("story", false, "xG and momentum"), ["OnThePitchShotMapGraphCard"] = ("shots", false, "Shots"),
    };
    private const string HostName = "olr-lm-open", Part = "lastmatchopen";
    private const float Cap = 1.2f, Wait = 0.5f;                              // for FM's content; for the first figures, then without what is missing

    // What is known of one match beside its graphs
    private sealed class Known
    {
        public TeamHeat.Match M; public ClubAsk A; public string Comp = "", Day = ""; public readonly string[] Short = { "", "" };       // home, away
        public readonly List<OpenedMan>[] Men = { new(), new() }; public bool Listed; public readonly OpenedShots[] Shots = { new(), new() };
        public readonly Dictionary<string, string> Says = new(); public readonly HashSet<string> Asked = new();
    }
    private static readonly List<Known> All = new();
    private static readonly List<(string Key, OpenedMap Map)> Maps = new();   // the last few, the newest at the end
    private static Task<OpenedMap> _making; private static string _makes = "";

    private static VisualElement _panel, _tile, _host; private static ClubView _view; private static readonly List<VisualElement> Fms = new();
    private static string _kind = "", _title = "", _man = "", _shown = "", _line = ""; private static bool _theirs, _stands; private static int _phase, _faults, _notes;
    private static float _openedAt, _chosenAt, _goneAt, _nextAt, _lookAt, _pad = 8f;
    private static LastMatch.Shown _of;

    public static void NewSave() { Close(); foreach (var k in All) k.A.End(); All.Clear(); Maps.Clear(); }

    // Fade's hook for all that FM opens
    public static void Opened(VisualElement panel)
    {
        if (panel?.name is not { } name || _faults >= 3 || !Cards.TryGetValue(name, out var c) || LastMatch.Now() is not { } of) return;
        Close();
        _panel = panel; _of = of; (_kind, _theirs, _title) = c; _phase = 0; _man = ""; _openedAt = _chosenAt = Time.realtimeSinceStartup; _nextAt = 0f; _goneAt = -1f;
        Fade.Await(panel, () => _panel?.Pointer != panel.Pointer || _stands);
    }

    private static void Close()
    {
        try { _view?.Dispose(); } catch { }
        try { _host?.RemoveFromHierarchy(); } catch { }
        try { if (_tile != null) _tile.style.minHeight = StyleKeyword.Null; } catch { }
        foreach (var e in Fms) try { e.style.display = StyleKeyword.Null; } catch { }
        Fms.Clear(); _panel = _tile = _host = null; _view = null; _shown = _line = ""; _stands = false; _of = null;
    }

    public static void Tick(float now)
    {
        if (_faults >= 3) return;
        try
        {
            if (now >= _lookAt) { _lookAt = now + 0.25f; if (LastMatch.Now() is { } b) Ahead(b); }
            foreach (var k in All) if (!k.A.Empty) { k.A.Pump(Stopwatch.GetTimestamp() + Stopwatch.Frequency / 1500); break; }
            if (_panel != null) Live(now);
        }
        catch (Exception x)
        {
            _faults++; Out.Line($"lastmatchopen: {Settings.FirstLine(x.Message)}{(_faults >= 3 ? "; FM's own pop-ups for this session" : "")}"); Close();
        }
    }

    // ---- what is asked for before the click ----
    private static Known Ahead(LastMatch.Shown b)
    {
        var k = All.Find(q => q.M == b.Match);
        if (k == null)
        {
            if (ClubOurs.Human == null || !(b.Match.Given || b.Match.Home.Done && b.Match.Away.Done)) return null;      // the page's own maps first
            while (All.Count >= 3) { All[0].A.End(); All.RemoveAt(0); }
            All.Add(k = new Known { M = b.Match, A = new ClubAsk(Part) { Stays = true } }); var v = b.Match.Fixture;
            k.A.At = ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", v), ("match", v));
            k.A.Text(v, "Competition.Name", s => k.Comp = s); k.A.Ask(v, "FixtureDate", d => k.Day = Day(ClubAsk.Str(d)));
            for (int i = 0; i < 2; i++)
            {
                int n = i; string w = i == 0 ? "Home" : "Away", map = w + "ShotMap."; var s = k.Shots[i]; k.A.Text(v, w + "Team.ShortName", x => k.Short[n] = x);
                k.A.Num(v, map + "Goals", x => s.Goals = x); k.A.Num(v, map + "ShotAttempts", x => s.All = x); k.A.Num(v, map + "ExpectedGoals", x => s.Total = x);
                k.A.Num(v, map + "ShotsSaved", x => s.Saved = x); k.A.Num(v, map + "ShotsBlocked", x => s.Blocked = x); k.A.Num(v, map + "ShotsMissed", x => s.Missed = x);
                k.A.Num(v, map + "WithFeetShotType", x => s.Feet = x); k.A.Num(v, map + "WithHeadShotType", x => s.Head = x); k.A.Num(v, map + "SetPieceShotType", x => s.Direct = x);
                k.A.Sentence(v, map + "PerformanceSummaryExtended", x => s.Says = LastMatchPlan.Sentence(x, 230));
                for (int q = 0; q < LastMatchPlan.Cells.Length; q++) { int at = q; string cell = map + "ShotLocationPitch." + NowRule.Cell(at) + "."; k.A.Num(v, cell + "SubjectStatValue", x => s.N[at] = x); k.A.Num(v, cell + "XgValue", x => s.Xg[at] = x); }
            }
        }
        if (k.Listed || k.M.Given || k.M.Home.Men == null || k.M.Away.Men == null) return k;
        k.Listed = true;
        for (int i = 0; i < 2; i++)
            foreach (var row in k.M.Of(i == 0).Men)
            {
                var m = new OpenedMan { Id = k.Men[i].Count.ToString(CultureInfo.InvariantCulture) }; k.Men[i].Add(m);
                k.A.Named(row, "Player", m.P); k.A.Num(row, "SquadNumber", x => m.No = (int)x); k.A.Ask(row, "IsSub", x => m.Sub = ClubAsk.Yes(x));
            }
        return k;
    }

    private static string Day(string s)
    {
        var (y, m, d) = TransferPlan.DateOf(s);
        return y > 0 && m is > 0 and < 13 && d is > 0 and < 32 ? $"{d} {CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(m)} {y}" : "";
    }

    // ---- the pop-up that is open ----
    private static void Live(float now)
    {
        if (_panel.panel == null)                                             // FM may announce it a moment before it is on
        {
            if (_goneAt < 0f) _goneAt = now;
            if (now - _goneAt > (_host == null ? Cap : 0.3f)) Close();
            return;
        }
        _goneAt = -1f;
        if (_host == null && !Mount())
        {
            if (now - _openedAt > Cap) { if (_notes++ < 6) Out.Line($"lastmatchopen: #{_panel.name}: nothing to stand in; FM's own stays"); Close(); }
            return;
        }
        Hide();
        var k = Ahead(_of); float w = _tile.layout.width, h = _tile.layout.height;
        if (!(w > 300f) || !(h > 300f)) return;
        if (now >= _nextAt || !_stands) Look(k, now, w, h);
        bool all = _view.Pump(3.0);
        if (!_stands && all && _shown != "")
        {
            _stands = true;
            if (_notes++ < 12) Out.Line($"lastmatchopen: {_title} in #{_panel.name}, {w:0}x{h:0}, {(now - _openedAt) * 1000f:0} ms after FM opened it{(k == null || !k.A.AllIn ? "; still asking for " + (k?.A.Missing ?? "the match") : "")}");
        }
    }

    // The tile FM's grid has in the pop-up: ours goes over the whole of it. Its size is the grid's, not that of what is in it
    private static bool Mount()
    {
        var grid = _panel.Q("GridLayoutElementContent", (string)null); if (grid == null || grid.hierarchy.childCount == 0) return false;
        var tile = grid.hierarchy[0]; if (!(tile.layout.width > 300f) || !(tile.layout.height > 300f)) return false;
        _tile = tile; _host = new VisualElement { name = HostName, pickingMode = PickingMode.Position };      // no press gets to FM's under it
        var s = _host.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; s.minHeight = 0;
        _view = new ClubView(HostName + "-view", Part, Clicked); _host.Add(_view.Root); ClubStage.Into(tile, _host);
        tile.style.minHeight = tile.layout.height;
        return true;
    }

    private static void Hide()
    {
        for (int i = 0; i < _tile.hierarchy.childCount; i++)
        {
            var e = _tile.hierarchy[i]; if (e.Pointer == _host.Pointer || Fms.Exists(q => q.Pointer == e.Pointer)) continue;
            e.style.display = DisplayStyle.None; Fms.Add(e);
        }
    }

    private static void Clicked(string what)
    {
        int at = what.IndexOf(':'); string a = at < 0 ? what : what[..at], b = at < 0 ? "" : what[(at + 1)..];
        switch (a)
        {
            case "side": _theirs = b == "them"; _man = ""; break;
            case "phase": _phase = b == "1" ? 1 : b == "2" ? 2 : 0; break;
            case "man": _man = b; break;
            default: return;
        }
        _chosenAt = Time.realtimeSinceStartup; _nextAt = 0f;
    }

    private static void Look(Known k, float now, float w, float h)
    {
        _nextAt = now + 0.1f; bool home = _theirs != _of.OursHome; var m = _of.Match;
        if (!_stands && (k == null || !k.A.AllIn) && now - _openedAt < Wait) return;      // once, with its figures
        var f = new OpenedFacts { Kind = _kind, Theirs = _theirs, Phase = _phase, Man = _man };
        uint ours = ClubTint.Ours.MarkRgb;
        foreach (var (s, isHome) in new[] { (f.Us, _of.OursHome), (f.Them, !_of.OursHome) })
        {
            s.Name = isHome ? _of.Home : _of.Away; s.Ink = s == f.Us ? ours : LastMatchPlan.Other(ours); if (k == null) continue;
            int i = isHome ? 0 : 1; s.Short = k.Short[i]; s.Shots = k.Shots[i]; var p = m.Of(isHome).Phases[0];
            for (int n = 0; n < k.Men[i].Count; n++) if (k.Men[i][n] is var q && q.P.Name != "" && !(q.Sub && (p.Grids == null || n >= p.Grids.Length || p.Grids[n] == null || Array.TrueForAll(p.Grids[n], c => c == 0)))) s.Men.Add(q);      // on the bench all match: not in the list
        }
        string state = "";
        if (_kind == "heat")
        {
            var map = Map(m, home, now, f.Side.Ink, out bool coming);
            if (coming) { _nextAt = 0.001f; if (now - _chosenAt < (_stands ? 0.35f : Wait)) return; }      // what is up stays until the next one is there
            if (map != null) { f.Pic = map.Pic; f.Thirds = map.Thirds; f.Says = map.Says; state = map.Pic?.Key ?? "none"; }
            if (map?.Pic == null) f.Empty = coming ? "" : m.Given ? "No map available for this match" : "No map available";
            if (_man != "" && k != null) f.Says = Said(k, m, home, now);
        }
        if (_kind == "story") f.Story = LastMatch.StoryOf(_of);
        if (_tile != null && Bar() is { } x && x > 0f) _pad = x; f.Pad = _pad;
        string stamp = $"{_theirs}/{_phase}/{_man}/{w:0}x{h:0}/{_pad:0}/{ours}/{k?.A.Version}/{m.Goals.Version}/{f.Story.Goals.Count}/{f.Story.Says.Length}/{f.Story.Bars.Length}/{state}/{f.Empty}/{f.Says}";
        if (stamp == _shown) return;
        _shown = stamp; _view.Show(LastMatchCard.Build(f, w, h));
        string line = $"{_of.Home} {(_of.Result == "" ? "v" : _of.Result)} {_of.Away}"; foreach (string part in new[] { k?.Comp, k?.Day }) if (!string.IsNullOrEmpty(part)) line += " \u00B7 " + part;
        if (line == _line) return;
        _line = line; if (!LastMatch.Title(_host, null, _title, line) && _notes++ < 6) Out.Line("lastmatchopen: no bar for its title");
    }

    // Where the title in FM's bar begins, seen from our page: the page's own edge
    private static float? Bar()
    {
        VisualElement up = _tile; for (int i = 0; up != null && up.name != "CardController" && i < 40; i++) up = up.hierarchy.parent;
        if (up?.Q("TitleHeader", (string)null) is not { } bar) return null;
        float x = bar.worldBound.x + 20f - _tile.worldBound.x; return float.IsNaN(x) ? null : Mathf.Clamp(Mathf.Round(x), 4f, 28f);
    }

    // ---- the maps ----
    private static OpenedMap Map(TeamHeat.Match m, bool home, float now, uint rgb, out bool coming)
    {
        coming = false; if (m.Given) return null;
        // the one that is looked at first, then the rest, one player a frame
        bool there = TeamHeat.Ask(m, home, _phase, now); bool more = !there;
        if (there && _stands) for (int i = 0; i < 4 && !more; i++) more = !TeamHeat.Ask(m, i < 2 ? home : !home, 1 + i % 2, now);
        if (more) _nextAt = 0.001f;                                           // looked at in the next frame again
        var side = m.Of(home); int only = _man == "" ? -1 : int.Parse(_man, CultureInfo.InvariantCulture); var grids = side.Phases[_phase].Grids;
        if (!there) { coming = true; return null; }
        if (grids == null) return null;
        string key = $"{m.Key}/{home}/{_phase}/{only}/{rgb}"; int had = Maps.FindIndex(q => q.Key == key); if (had >= 0) return Maps[had].Map;
        coming = true;
        if (_making != null)
        {
            if (!_making.IsCompleted) return null;
            var made = _making.IsFaulted ? new OpenedMap(null, null, "") : _making.Result; Maps.Add((_makes, made)); if (Maps.Count > 8) Maps.RemoveAt(0); _making = null;
            if (_makes == key) { coming = false; return made; }
        }
        int across = side.Plan.Across, along = side.Plan.Along; bool turned = side.Plan.Turned, ours = home == _of.OursHome; var copy = (byte[][])grids.Clone(); var whole = (byte[][])side.Phases[0].Grids?.Clone(); _makes = key;
        _making = Task.Run(() => LastMatchCard.MapOf(copy, only, across, along, turned, rgb, ours, key, whole == null ? null : TeamHeatPlan.Keepers(whole, along, turned)));
        return null;
    }

    // FM's words on one player's map, asked for when he is chosen
    private static string Said(Known k, TeamHeat.Match m, bool home, float now)
    {
        string key = $"{home}/{_man}/{_phase}"; int i = int.Parse(_man, CultureInfo.InvariantCulture); var men = m.Of(home).Men;
        if (men != null && i < men.Count && k.Asked.Add(key))
            k.A.Sentence(m.Fixture, (home ? "HomeHeatMap" : "AwayHeatMap") + ".TeamMatchVisualisationData.PerformanceSummary", s => k.Says[key] = LastMatchPlan.Sentence(s, 230), false,
                ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, ("fixture", m.Fixture), ("person", men[i]), ("possessionmode", TypedValue.Create(_phase))));
        return k.Says.TryGetValue(key, out string said) ? said : "";
    }
}
