using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Squad > Youth Setup > Overview (0.7.85, from the 0.7.82 and 0.7.84 runs: First Team Candidates held one player and
// about 510 of the panel's 573 units stood empty). FM's list is the staff's recommendations, short at most clubs; Nathan
// (14 Dec 15:22): sparse screens still need fixing, with layouts that work full or sparse. Under a short list the room
// left now shows the club's youth teams this season: each team's size, age and average rating, then its players ranked
// on average rating (YouthRank: three games or more). FM's list keeps the height its rows need (header and rows as laid
// out); with a long list, or too little room for three rows, the panel stays FM's own. The youth teams are FM's own
// (the club's YouthTeams, as FM's youth tabs list them), read once a visit (again after two minutes); every figure is
// FM's: the players' average rating and appearances this season, all competitions (the paths Loans reads).
internal static class Youth
{
    private sealed class TeamRead { public string Name = ""; public int Players; }
    private sealed class Read
    {
        public YouthRank.P P = new();
        public TeamRead T;
        public bool Named, Aged;
        public readonly float[] Rating = { float.NaN, float.NaN, float.NaN }, Apps = { float.NaN, float.NaN, float.NaN };
        public readonly string[] AppsText = { null, null, null };
        public readonly bool[] GotApps = new bool[3];
    }

    // all competitions this season first (FM's combined row), as Loans asks them
    private static readonly string[] RatingPaths = { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" };
    private static readonly string[] AppsPaths = { "SeasonStatsCombinedRow.Appearances", "SeasonStatsSelectedCompetitionsData.Appearances", "SeasonStats.Appearances" };
    private const string ClubTeam = "game.GameCurrentManagerClubTeam";
    private const float Gap = 14f, Refresh = 120f;

    private static VisualElement _host, _inner, _sw, _box, _has, _none, _sv, _cc;
    private static StreamedListView _list;
    private static bool _restored = true;
    private static float _next, _attachedAt;

    private static readonly List<TeamRead> Teams = new();
    private static readonly List<Read> Reads = new();
    private static readonly Queue<(Read R, TypedValue X)> ToAsk = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static List<YouthRank.P> _ranked = new();
    private static string _club = "", _source = "";
    private static int _teamsWanted = -1, _teamsDone, _ver, _builtVer = -1, _notes, _min = YouthRank.MinApps;
    private static bool _reading, _done, _fallbackAsked;
    private static float _startedAt = -999f, _lastAns, _readAt = -999f;
    private static Vector2 _builtSize;

    private static void Note(string s) { if (_notes++ < 40) Out.Line("youth: " + s); }

    public static void NewSave() { Drop(); _readAt = -999f; }

    // Slots finds FM's #recommendationsOverview (the First Team Candidates part of the youth block) as a screen opens.
    public static void Slot(VisualElement ro)
    {
        if (ro == null || (_host != null && _host.Pointer == ro.Pointer)) return;
        Detach();
        _host = ro;
        _attachedAt = Time.realtimeSinceStartup;
        _inner = ro.hierarchy.childCount > 0 ? ro.hierarchy[0] : null;
        _next = 0;
        if (Time.realtimeSinceStartup - _readAt > Refresh && !_reading) Start(Time.realtimeSinceStartup);
        Note($"candidates panel found ({(_done ? $"{_ranked.Count} players read {Time.realtimeSinceStartup - _readAt:0} s ago" : "reading the youth teams")})");
    }

    public static void Tick(float now)
    {
        if (_reading) Pump(now);
        if (_host == null || now < _next) return;
        _next = now + 0.25f;
        if (_host.panel == null) { Detach(); return; }
        try { Layout(now); }
        catch (Exception e) { Note("layout: " + Hover.FirstLine(e.Message)); Restore(); _host = null; }
    }

    // ---------------------------------------------------------------- reading FM's youth teams

    private static void Drop()
    {
        Fm.Release(Handles);
        ToAsk.Clear(); Reads.Clear(); Teams.Clear();
        _reading = false; _done = false; _fallbackAsked = false;
        _teamsWanted = -1; _teamsDone = 0;
    }

    private static void Start(float now)
    {
        Drop();
        _reading = true; _startedAt = now; _lastAns = now; _source = "";
        Fm.Once(ClubTeam + ".Name", v => { var s = Fm.Text(v?.AsString() ?? ""); if (s.Length > 0 && !s.StartsWith("FM.")) _club = s; });
        Fm.Once(ClubTeam + ".Club.YouthTeams", v => GotTeams(v, "YouthTeams"));
    }

    private static void GotTeams(TypedValue v, string src)
    {
        if (!_reading || _teamsWanted >= 0) return;
        var l = Fm.AsList(v);
        int n = Math.Min(Fm.N(l), 8);
        if (n == 0) { Note($"{src}: no teams ({Fm.Cls(v?.Get())})"); return; }
        _source = src;
        _teamsWanted = n;
        _lastAns = Time.realtimeSinceStartup;
        for (int i = 0; i < n; i++)
        {
            var t = Fm.AsTyped(l[i]);
            if (t == null) { _teamsDone++; continue; }
            var tr = new TeamRead();
            Teams.Add(tr);
            bool gotName = false, gotPlayers = false;
            Handles.Add(Fm.Request(t, "Name", nv =>
            {
                if (gotName) return;
                var s = Fm.Text(nv?.AsString() ?? "");
                if (s.Length == 0 || s.StartsWith("FM.")) return;
                gotName = true; tr.Name = s;
            }));
            Handles.Add(Fm.Request(t, "Players", pv =>
            {
                if (gotPlayers || !_reading) return;   // a team's list counted once (FM may answer again)
                gotPlayers = true;
                var pl = Fm.AsList(pv);
                int np = Math.Min(Fm.N(pl), 60);
                for (int j = 0; j < np; j++)
                {
                    var x = Fm.AsTyped(pl[j]);
                    if (x == null) continue;
                    var r = new Read { T = tr };
                    Reads.Add(r);
                    ToAsk.Enqueue((r, x));   // asked from Pump, a few a frame
                }
                tr.Players = np;
                _teamsDone++;
                _lastAns = Time.realtimeSinceStartup;
            }));
        }
    }

    private static void Pump(float now)
    {
        // ".Club.Teams" (every team of the club) where YouthTeams gives nothing; the first team is left out by name
        if (_teamsWanted < 0 && !_fallbackAsked && now - _startedAt > 2f)
        {
            _fallbackAsked = true;
            Fm.Once(ClubTeam + ".Club.Teams", v => GotTeams(v, "Teams"));
        }
        for (int k = 0; k < 12 && ToAsk.Count > 0; k++) { var (r, x) = ToAsk.Dequeue(); Ask(r, x); }
        bool listed = _teamsWanted >= 0 && _teamsDone >= _teamsWanted && ToAsk.Count == 0;
        bool answered = listed && Reads.All(r => r.Named && r.GotApps.Any(g => g));
        if (answered && now - _lastAns > 0.3f || listed && now - _lastAns > 1.5f || now - _startedAt > 12f) Finish(now);
    }

    private static void Ask(Read r, TypedValue x)
    {
        Handles.Add(Fm.Request(x, "Name", v =>
        {
            if (r.Named) return;
            var s = Fm.Text(v?.AsString() ?? "");
            if (s.Length == 0 || s.StartsWith("FM.")) return;
            r.Named = true; r.P.Name = s; _lastAns = Time.realtimeSinceStartup;
        }));
        Handles.Add(Fm.Request(x, "Age", v =>
        {
            if (r.Aged) return;
            var a = Fm.Num(v);
            if (a == null || double.IsNaN(a.Value)) return;
            r.Aged = true; r.P.Age = (float)a.Value;
        }));
        for (int i = 0; i < RatingPaths.Length; i++)
        {
            int k = i;
            Handles.Add(Fm.Request(x, RatingPaths[k], v =>
            {
                if (v == null || !float.IsNaN(r.Rating[k])) return;
                var n = Fm.Num(v);
                float f = n != null && !double.IsNaN(n.Value) ? (n.Value > 0 ? (float)n.Value : float.NaN) : YouthRank.Rating(TextOf(v));
                if (!float.IsNaN(f)) r.Rating[k] = f;
            }));
            Handles.Add(Fm.Request(x, AppsPaths[k], v =>
            {
                if (v == null || r.GotApps[k]) return;
                var n = Fm.Num(v);
                string s = TextOf(v);
                float f = n != null && !double.IsNaN(n.Value) ? (float)n.Value : YouthRank.Apps(s);
                if (float.IsNaN(f)) return;
                r.GotApps[k] = true; r.Apps[k] = f; r.AppsText[k] = n != null && !double.IsNaN(n.Value) ? f.ToString("0", CultureInfo.InvariantCulture) : s;
                _lastAns = Time.realtimeSinceStartup;
            }));
        }
    }

    private static string TextOf(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }

    private static void Finish(float now)
    {
        _reading = false; _done = true; _readAt = now;
        Fm.Release(Handles);
        ToAsk.Clear();
        // the first source (combined row first) that gave a player's appearances gives their rating too
        var all = new List<YouthRank.P>();
        foreach (var r in Reads)
        {
            int k = Array.IndexOf(r.GotApps, true);
            if (k < 0 || !r.Named) continue;
            r.P.Apps = r.Apps[k]; r.P.AppsText = r.AppsText[k] ?? ""; r.P.Rating = r.Rating[k];
            r.P.Team = r.T.Name;
            all.Add(r.P);
        }
        // a first team listed with the rest (".Club.Teams") is left out: its name is the club's
        if (_source == "Teams" && _club.Length > 0) all.RemoveAll(p => p.Team == _club);
        _min = YouthRank.MinGames(all);
        _ranked = YouthRank.Rank(all);
        _all = all;
        _ver++;
        var teams = all.GroupBy(p => p.Team).Select(g => $"'{g.Key}' {g.Count()}");
        Note($"read {Reads.Count} players of {Teams.Count} teams from {_source} in {now - _startedAt:0.0} s: {all.Count} with figures ({string.Join(", ", teams)}), " +
             $"{_ranked.Count} ranked ({_min}+ games){(_ranked.Count > 0 ? $", first {_ranked[0].Name} {_ranked[0].Rating:0.00} ({_ranked[0].AppsText}, {_ranked[0].Team})" : "")}");
    }
    private static List<YouthRank.P> _all = new();

    // ---------------------------------------------------------------- the panel

    private static void Detach()
    {
        if (_host != null && _host.panel != null) Restore();
        _host = _inner = _sw = _box = _has = _none = _sv = _cc = null;
        _list = null; _restored = true; _builtVer = -1;
    }

    private static void Restore()
    {
        try { if (_sw != null) { _sw.style.height = StyleKeyword.Null; _sw.style.flexShrink = StyleKeyword.Null; } } catch { }
        try { if (_box != null) _box.style.display = DisplayStyle.None; } catch { }
        _restored = true;
    }

    private static bool Shown(VisualElement e) => e != null && e.resolvedStyle.display == DisplayStyle.Flex;

    private static void Layout(float now)
    {
        if (_inner == null) { _inner = _host.hierarchy.childCount > 0 ? _host.hierarchy[0] : null; if (_inner == null) return; }
        if (_sw == null)
        {
            for (int i = 0; i < _inner.hierarchy.childCount && _sw == null; i++)
            {
                var c = _inner.hierarchy[i];
                if (c.Q("HasCandidates", (string)null) != null || c.Q("NoCandidates", (string)null) != null) _sw = c;
            }
            if (_sw == null) return;
            _has = _sw.Q("HasCandidates", (string)null);
            _none = _sw.Q("NoCandidates", (string)null);
            _list = _has?.TryCast<StreamedListView>();
        }
        // the room is the host's (FM's grid sizes it): the part under the heading follows what is put in it, so measuring
        // that part would shrink the room each time the list is given less
        float innerH = _host.layout.height - _inner.layout.y, top = _sw.layout.y, width = _inner.layout.width;
        if (float.IsNaN(innerH) || innerH <= 0f || float.IsNaN(width) || !Shown(_host)) { if (!_restored) Restore(); return; }
        // the height FM's list needs: its header and rows as laid out, or the no-recommendations line
        float needed;
        if (Shown(_has))
        {
            if (_sv == null) { _sv = _has.Q(null, "unity-scroll-view"); _cc = _sv?.Q("unity-content-container", (string)null); }
            if (_sv == null || _cc == null) return;
            int rows = 0;
            try { rows = Fm.N(_list?.SourceData); } catch { }
            float content = _cc.layout.height;
            if (float.IsNaN(content) || rows > 0 && content < 10f) return;   // rows not laid out yet
            needed = (_sv.worldBound.y - _has.worldBound.y) + content + 4f;
        }
        else if (Shown(_none)) needed = _none.layout.height + 10f;
        else return;
        float room = innerH - top - needed - Gap;
        bool fits = room >= YouthRank.MinHeight;
        bool worth = !_done || _all.Count > 0;
        if (!fits || !worth || now - _attachedAt > 15f && !_done)
        {
            if (!_restored) { Restore(); Note($"panel left out: {(fits ? "no youth players read" : $"{room:0} units under the list")}"); }
            return;
        }
        if (_box == null)
        {
            _box = new VisualElement { name = "OlrYouthTeams", pickingMode = PickingMode.Ignore };
            _box.style.flexShrink = 0;
            _inner.Add(_box);
        }
        _sw.style.flexShrink = 0;
        if (Mathf.Abs(_sw.layout.height - needed) > 0.5f) _sw.style.height = needed;
        _box.style.marginTop = Gap;
        _box.style.height = room;
        _box.style.display = DisplayStyle.Flex;
        if (_restored) Note($"panel under the list: {room:0} x {width:0} units (list {needed:0})");
        _restored = false;
        var size = new Vector2(width, room);
        if (_builtVer == _ver && Mathf.Abs(size.x - _builtSize.x) < 2f && Mathf.Abs(size.y - _builtSize.y) < 2f) return;
        _builtVer = _ver; _builtSize = size;
        Build(width, room);
    }

    private static void Build(float width, float height)
    {
        _box.Clear();
        _box.style.paddingTop = 8; _box.style.paddingLeft = 2; _box.style.paddingRight = 2;
        _box.style.borderTopWidth = 1; _box.style.borderTopColor = new Color(1f, 1f, 1f, 0.1f);
        float inner = height - 9f;   // its top border and padding
        var title = Row(_box);
        title.style.alignItems = Align.Center; title.style.height = YouthRank.TitleH; title.style.flexShrink = 0;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 12; acc.style.marginRight = 8; acc.style.backgroundColor = Hex(0x9DB9DA);
        title.Add(acc);
        var cap = Lbl(title, "YOUTH TEAMS THIS SEASON", 11.5f, Muted);
        cap.style.letterSpacing = 1f; cap.style.flexShrink = 0;
        if (!_done)
        {
            Lbl(title, "Reading the youth teams…", 12, Muted).style.marginLeft = 10;
            return;
        }
        string what = _ranked.Count == 0 ? "no youth team games yet this season"
            : $"players ranked on average rating, {(_min >= YouthRank.MinApps ? $"{_min} games or more" : "every player with a game")}, all competitions";
        var sub = Lbl(title, what, 12, Muted);
        sub.style.marginLeft = 10; sub.style.flexShrink = 1;
        sub.style.overflow = Overflow.Hidden; sub.style.whiteSpace = WhiteSpace.NoWrap; sub.style.textOverflow = TextOverflow.Ellipsis;
        // each team: players, average age, average rating of those who played
        var line = Row(_box);
        line.style.height = YouthRank.TeamsH; line.style.alignItems = Align.Center; line.style.flexShrink = 0;
        foreach (var g in _all.GroupBy(p => p.Team))
        {
            var ages = g.Where(p => !float.IsNaN(p.Age)).Select(p => p.Age).ToList();
            var rated = g.Where(p => !float.IsNaN(p.Rating) && p.Rating > 0f && p.Apps >= 1f).Select(p => p.Rating).ToList();
            var t = Lbl(line, YouthRank.TeamLine(YouthRank.Tag(g.Key, _club), g.Count(), ages.Count > 0 ? ages.Average() : float.NaN,
                                                 rated.Count > 0 ? rated.Average() : float.NaN), 12.5f, Soft);
            t.style.marginRight = 28; t.style.flexShrink = 1;
            t.style.overflow = Overflow.Hidden; t.style.whiteSpace = WhiteSpace.NoWrap; t.style.textOverflow = TextOverflow.Ellipsis;
        }
        var fit = YouthRank.Fit(width - 4f, inner, _ranked.Count);
        if (fit.Cols == 0) return;
        var grid = Row(_box);
        grid.style.marginTop = YouthRank.Pad; grid.style.flexGrow = 1;
        int n = _ranked.Count;
        for (int c = 0; c < fit.Cols; c++)
        {
            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.flexShrink = 1;
            col.style.marginLeft = c == 0 ? 0 : YouthRank.ColGap;
            grid.Add(col);
            Head(col);
            for (int s = 0; s < fit.Per; s++)
            {
                int i = c * fit.Per + s;
                if (i >= fit.Shown) break;
                Entry(col, _ranked[i], i + 1, n, fit.RowH);
            }
        }
    }

    private static readonly (string Text, float W, bool Right)[] Cols =
        { ("#", 26f, true), ("Player", 0f, false), ("Team", 90f, false), ("Age", 40f, true), ("Apps", 60f, true), ("Av Rat", 56f, true) };

    private static void Head(VisualElement col)
    {
        var h = Row(col);
        h.style.height = YouthRank.HeadH; h.style.alignItems = Align.Center; h.style.flexShrink = 0;
        h.style.paddingLeft = 4; h.style.paddingRight = 4;
        foreach (var (text, w, right) in Cols) Cell(h, text, w, right, 11f, Muted, false);
    }

    private static void Entry(VisualElement col, YouthRank.P p, int place, int n, float rowH)
    {
        var e = Row(col);
        e.style.height = rowH; e.style.flexShrink = 0; e.style.alignItems = Align.Center;
        e.style.paddingLeft = 4; e.style.paddingRight = 4;
        if (place % 2 == 0) { e.style.backgroundColor = new Color(1f, 1f, 1f, 0.03f); Radius(e, 3); }
        Color band = Charts.Band(n <= 1 ? 0.5f : 1f - (place - 1f) / (n - 1f));
        Cell(e, place.ToString(CultureInfo.InvariantCulture), Cols[0].W, true, 12f, Muted, false);
        Cell(e, p.Name, 0f, false, 12.5f, Text, false);
        Cell(e, YouthRank.Tag(p.Team, _club), Cols[2].W, false, 12f, Soft, false);
        Cell(e, float.IsNaN(p.Age) ? "-" : p.Age.ToString("0", CultureInfo.InvariantCulture), Cols[3].W, true, 12f, Soft, false);
        Cell(e, p.AppsText.Length > 0 ? p.AppsText : p.Apps.ToString("0", CultureInfo.InvariantCulture), Cols[4].W, true, 12f, Soft, false);
        Cell(e, p.Rating.ToString("0.00", CultureInfo.InvariantCulture), Cols[5].W, true, 12.5f, band, true);
    }

    private static void Cell(VisualElement row, string text, float w, bool right, float size, Color col, bool bold)
    {
        var l = Lbl(row, text, size, col, bold);
        if (w > 0f) { l.style.width = w; l.style.flexShrink = 0; }
        else { l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.minWidth = 80; l.style.marginLeft = 10; }
        if (right) l.style.unityTextAlign = TextAnchor.MiddleRight;
        else if (w > 0f) l.style.marginLeft = 12;
        l.style.overflow = Overflow.Hidden; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.textOverflow = TextOverflow.Ellipsis;
    }
}
