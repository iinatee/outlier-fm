using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Portal > Calendar > Fixtures, the match card's line-up (Nathan 14 Dec 00:00: "Add some basic player
// stats"). Each line-up row (FM template CalendarFixtureRatingRow: player cell, #PlayerEvents icons,
// #Background rating pill) gets a compact strip of that player's figures in THAT match, in fixed-width
// columns just before the rating, with one header row above the list.
// FM's row type binds only Player / PlayerEvents / Rating, so the figures are found at run time: the row
// value and the fixture's per-player match lists are asked for every stat-like property FM knows, and
// the names that answer are logged ("fixturestats: ...") and used. Nothing is shown until real figures come back.
internal static class FixtureStats
{
    private const string StripName = "olr-fx-stats", HeadName = "olr-fx-stats-head";
    private const float ColW = 38f;

    private static readonly (string Key, string Label, Regex Exact, Regex Loose, bool Pct)[] Wanted =
    {
        ("min", "Min", new("^(MinutesPlayed|Minutes|MinsPlayed|TimePlayed|MatchMinutes)$"), new("Minute"), false),
        ("gls", "Gls", new("^(Goals|GoalsScored|MatchGoals)$"), new("^Goals?$|GoalsScored"), false),
        ("ast", "Ast", new("^(Assists|MatchAssists)$"), new("^Assist"), false),
        ("sht", "Sht", new("^(Shots|ShotsTotal|TotalShots|ShotsAttempted|ShotsTaken)$"), new("^Shots"), false),
        ("kp", "KP", new("^(KeyPasses|KeyPassesTotal|KeyPassesMade)$"), new("KeyPass(es)?$"), false),
        ("pas", "Pas%", new("^(PassCompletion|PassCompletionPercentage|PassesCompletedPercentage|PassCompletionRatio|PassPercentage)$"), new("Pass.*(Percentage|Ratio)|PassCompletion"), true),
        ("tck", "Tck", new("^(TacklesWon|TacklesCompleted|Tackles|SuccessfulTackles)$"), new("^Tackles"), false),
    };

    private sealed class RowView
    {
        public VisualElement Row, Strip;
        public string Name;
        public float[] Vals;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    private static readonly Dictionary<IntPtr, RowView> Rows = new();
    private static readonly Dictionary<string, float[]> ByPlayer = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> ListHandles = new(), ProbeHandles = new();
    private static readonly Dictionary<string, (float V, string Where)> Answered = new();
    private static string[] _fields;          // chosen property per Wanted column (null = not found)
    private static string _source;            // "row" or a fixture list path
    private static string _fixSig;
    private static bool _probed, _decided;
    private static float _probeAt, _next;
    private static int _notes, _retries;

    private static void Note(string s) { if (_notes++ < 60) Out.Line("fixturestats: " + s); }

    // Census: an element named PlayerEvents whose row also holds the #Background rating pill.
    // 0.7.78 (code sweep 18 Dec): off. In every run its search found no per-match figures (only the rating FM shows
    // already), so it never drew anything, and the search itself sent about 580 asks in one frame (frames of 56-96 ms).
    private const bool Enabled = false;

    public static bool Wants(VisualElement e)
    {
        if (!Enabled) return false;
        if (e.name != "PlayerEvents") return false;
        var row = e.hierarchy.parent;
        if (row == null) return false;
        for (int i = 0; i < row.hierarchy.childCount; i++) if (row.hierarchy[i]?.name == "Background") return true;
        return false;
    }

    public static void Notice(VisualElement events)
    {
        var row = events.hierarchy.parent;
        if (row == null || Rows.ContainsKey(row.Pointer)) return;
        if (Rows.Count > 80) Prune(true);
        Rows[row.Pointer] = new RowView { Row = row };
        _next = 0;
    }

    private static void Prune(bool all)
    {
        foreach (var k in Rows.Where(kv => all || kv.Value.Row.panel == null).Select(kv => kv.Key).ToList())
        {
            try { Fm.Release(Rows[k].Handles); Rows[k].Strip?.RemoveFromHierarchy(); } catch { }
            Rows.Remove(k);
        }
    }

    public static void Tick(float now)
    {
        if (!Enabled || Rows.Count == 0 || now < _next) return;
        _next = now + 0.4f;
        Prune(false);
        if (Rows.Count == 0) return;
        var any = Rows.Values.First().Row;

        // The fixture on the card: a new one resets the per-player figures.
        var fixture = Fm.Context(any, "fixture", out _) ?? Fm.Context(any, "match", out _);
        if (fixture != null)
        {
            string sig = Safe(() => Fm.Describe(fixture)) + "|" + Safe(() => FirstName(any));
            if (sig != _fixSig)
            {
                _fixSig = sig;
                ByPlayer.Clear();
                Fm.Release(ListHandles);
                foreach (var r in Rows.Values) { r.Name = null; }
                // Nothing found on the last card (e.g. a match not played yet): look again on this one.
                if (_decided && _source == null && _retries++ < 6) { _probed = false; _decided = false; Answered.Clear(); }
                if (_decided && _source != "row") ReadList(fixture, _source);
            }
        }
        if (!_probed) { Probe(any, fixture, now); return; }
        if (!_decided)
        {
            if (now - _probeAt < 2.5f) return;
            Decide(fixture);
            if (!_decided) return;
        }
        if (_fields.All(f => f == null)) return;

        foreach (var rv in Rows.Values)
        {
            if (rv.Row.resolvedStyle.display == DisplayStyle.None) continue;
            string name = FirstName(rv.Row);
            if (string.IsNullOrEmpty(name)) continue;
            if (name != rv.Name)
            {
                rv.Name = name;
                rv.Vals = null;
                Fm.Release(rv.Handles);
                if (_source == "row") AskRow(rv);
            }
            if (_source != "row" && rv.Vals == null) rv.Vals = Lookup(name);
            Draw(rv);
        }
        Header();
    }

    // ---- discovery ---------------------------------------------------------------------------------

    private static readonly string[] ListPaths =
    {
        "PlayerMatchStats", "PlayerMatchStatsOnPitch", "PlayerMatchStatsSortedByFinalPosition", "MatchPlayerStats",
        "PlayerMatchData", "ContextTeamPlayerMatchStats", "HomeTeamPlayerMatchStats", "ContextTeamLineup",
        // 0.7.28: the calendar card's 'fixture' never answered PlayerMatchStats (FM's AllPlayerStats tile binds
        // fixture.PlayerMatchStatsSortedByFinalPosition with rows Goals/Assists/TotalRating/MatchTime/player).
        "Match.PlayerMatchStats", "Match.PlayerMatchStatsSortedByFinalPosition", "Fixture.PlayerMatchStats", "MatchDetails.PlayerMatchStats",
    };

    private static void Probe(VisualElement any, TypedValue fixture, float now)
    {
        _probed = true;
        _probeAt = now;
        var names = Candidates();
        var row = Fm.Context(any, "row", out var where);
        Note($"probing {names.Count} names on the line-up row ({(row != null ? "found in " + where + ", " + Fm.Cls(row.Get()) : "no row value")}) and the fixture ({(fixture != null ? Fm.Cls(fixture.Get()) : "none")})");
        if (row != null) Ask(row, "row", names);
        if (fixture == null) return;
        foreach (var path in ListPaths)
        {
            var p = path;
            ProbeHandles.Add(Fm.Request(fixture, p, v =>
            {
                var list = Fm.AsList(v);
                int n = Fm.N(list);
                var first = n > 0 ? Fm.AsTyped(list[0]) : null;
                Note($"fixture.{p} -> {(list != null ? n + " items" : "no list")}{(first != null ? " of " + Fm.Cls(first.Get()) : "")}");
                if (n == 0) return;
                if (first != null) Ask(first, p, names);
            }));
        }
    }

    private static void Ask(TypedValue v, string where, List<string> names)
    {
        foreach (var name in names)
        {
            var nm = name;
            ProbeHandles.Add(Fm.Request(v, nm, x =>
            {
                var d = Fm.Num(x);
                if (d == null || double.IsNaN(d.Value) || double.IsInfinity(d.Value)) return;
                string key = where + ":" + nm;
                if (Answered.ContainsKey(key)) return;
                Answered[key] = ((float)d.Value, where);
            }));
        }
    }

    private static void Decide(TypedValue fixture)
    {
        _decided = true;
        Fm.Release(ProbeHandles);
        foreach (var g in Answered.GroupBy(kv => kv.Value.Where))
            Note($"{g.Key} answers {g.Count()} figures: " + string.Join(", ", g.Take(80).Select(kv => $"{kv.Key.Substring(kv.Key.IndexOf(':') + 1)}={kv.Value.V:0.##}")));
        // The source that answers most of the wanted columns; the row itself wins a tie (no matching needed).
        string best = null; string[] bestF = null; int bestN = 0;
        foreach (var src in new[] { "row" }.Concat(ListPaths))
        {
            var props = Answered.Keys.Where(k => k.StartsWith(src + ":", StringComparison.Ordinal)).Select(k => k.Substring(src.Length + 1)).ToList();
            if (props.Count == 0) continue;
            var f = new string[Wanted.Length];
            int n = 0;
            for (int i = 0; i < Wanted.Length; i++)
            {
                f[i] = props.FirstOrDefault(p => Wanted[i].Exact.IsMatch(p))
                       ?? props.Where(p => Wanted[i].Loose.IsMatch(p) && !Regex.IsMatch(p, "Per90|PerGame|Average|Season|Career|Total[A-Z]|International|Club|League"))
                               .OrderBy(p => p.Length).FirstOrDefault();
                if (f[i] != null) n++;
            }
            if (n > bestN) { bestN = n; best = src; bestF = f; }
        }
        _source = best;
        _fields = bestF ?? new string[Wanted.Length];
        Note(best == null ? "no per-match figures found on the row or the fixture; nothing shown"
            : $"using {best}: " + string.Join(", ", Wanted.Select((w, i) => $"{w.Label}={_fields[i] ?? "-"}")));
        if (best != null && best != "row" && fixture != null) ReadList(fixture, best);
    }

    private static List<string> _cands;
    private static List<string> Candidates()
    {
        if (_cands != null) return _cands;
        _cands = new List<string>();
        var re = new Regex("(Minute|Mins|Goal|Assist|Shot|Pass|Tackle|Rating)");
        try
        {
            var set = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance;
            foreach (var kv in set.m_idToInfo)
            {
                var n = kv.Value?.Name;
                if (string.IsNullOrEmpty(n) || n.Length > 36 || n.StartsWith("Debug") || n.Contains("String") || n.Contains("Tooltip") || n.Contains("List")
                    || n.Contains("Label") || n.Contains("Text") || n.Contains("Season") || n.Contains("Career") || n.Contains("International") || n.Contains("Per90")) continue;
                if (re.IsMatch(n)) _cands.Add(n);
            }
        }
        catch (Exception e) { Note("property names unreadable: " + e.Message); }
        _cands.Sort(StringComparer.Ordinal);
        if (_cands.Count > 600) _cands = _cands.Take(600).ToList();
        return _cands;
    }

    // ---- reading -----------------------------------------------------------------------------------

    private static void ReadList(TypedValue fixture, string path)
    {
        ListHandles.Add(Fm.Request(fixture, path, v =>
        {
            var list = Fm.AsList(v);
            int n = Fm.N(list);
            for (int i = 0; i < n && i < 60; i++)
            {
                var item = Fm.AsTyped(list[i]);
                if (item == null) continue;
                var vals = Enumerable.Repeat(float.NaN, Wanted.Length).ToArray();
                string name = null;
                void Got(string nm) { if (!string.IsNullOrEmpty(nm) && name == null) { name = nm; ByPlayer[Key(nm)] = vals; } }
                ListHandles.Add(Fm.Request(item, "Player.Name", x => Got(Fm.Text(x?.AsString() ?? ""))));
                ListHandles.Add(Fm.Request(item, "Person.Name", x => Got(Fm.Text(x?.AsString() ?? ""))));
                ListHandles.Add(Fm.Request(item, "player.Name", x => Got(Fm.Text(x?.AsString() ?? ""))));
                ListHandles.Add(Fm.Request(item, "player.ShirtName", x => Got(Fm.Text(x?.AsString() ?? ""))));
                for (int f = 0; f < Wanted.Length; f++)
                {
                    if (_fields[f] == null) continue;
                    int fi = f;
                    ListHandles.Add(Fm.Request(item, _fields[f], x => { var d = Fm.Num(x); if (d != null) vals[fi] = (float)d.Value; }));
                }
            }
            if (_notes < 60) Note($"read {n} players' match figures from fixture.{path}");
            foreach (var r in Rows.Values) r.Vals = null;
        }));
    }

    private static void AskRow(RowView rv)
    {
        var row = Fm.Context(rv.Row, "row", out _);
        if (row == null) return;
        var vals = Enumerable.Repeat(float.NaN, Wanted.Length).ToArray();
        rv.Vals = vals;
        for (int f = 0; f < Wanted.Length; f++)
        {
            if (_fields[f] == null) continue;
            int fi = f;
            rv.Handles.Add(Fm.Request(row, _fields[f], x => { var d = Fm.Num(x); if (d != null) vals[fi] = (float)d.Value; }));
        }
    }

    // FM shows "T. Bartlett" on some cards and the full name in its data: match on surname + first initial.
    private static string Key(string name)
    {
        var parts = (name ?? "").Replace(".", " ").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return "";
        return (parts[0].Substring(0, 1) + "|" + parts[parts.Length - 1]).ToLowerInvariant();
    }

    internal static void NewSave() { ByPlayer.Clear(); _fixSig = null; Fm.Release(ListHandles); }
    private static float[] Lookup(string shown) => ByPlayer.TryGetValue(Key(shown), out var v) ? v : null;

    // The player's name as the row shows it: the first text in the row that isn't a number.
    private static string FirstName(VisualElement row)
    {
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((row, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 10 || e.name == StripName || e.name == "PlayerEvents" || e.name == "Background") continue;
            var t = e.TryCast<TextElement>();
            if (t != null)
            {
                var s = Fm.Text(t.text ?? "").Trim();
                if (s.Length > 1 && !char.IsDigit(s[0])) return s;
            }
            for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
        }
        return null;
    }

    // ---- drawing -----------------------------------------------------------------------------------

    private static void Draw(RowView rv)
    {
        var row = rv.Row;
        if (rv.Strip == null || rv.Strip.hierarchy.parent == null || rv.Strip.hierarchy.parent.Pointer != row.Pointer)
        {
            rv.Strip = new VisualElement { name = StripName };
            rv.Strip.style.flexDirection = FlexDirection.Row;
            rv.Strip.style.alignItems = Align.Center;
            rv.Strip.style.flexShrink = 0;
            rv.Strip.style.marginLeft = 6; rv.Strip.style.marginRight = 8;
            rv.Strip.pickingMode = PickingMode.Ignore;
            int at = 0;
            for (int i = 0; i < row.hierarchy.childCount; i++) if (row.hierarchy[i]?.name == "Background") { at = i; break; }
            row.hierarchy.Insert(at, rv.Strip);
            for (int f = 0; f < Wanted.Length; f++)
            {
                if (_fields[f] == null) continue;
                Cell(rv.Strip, "", 12.5f, KeyFindings.Text);
            }
        }
        var v = rv.Vals;
        int c = 0;
        for (int f = 0; f < Wanted.Length; f++)
        {
            if (_fields[f] == null) continue;
            var l = rv.Strip[c++].TryCast<Label>();
            if (l == null) continue;
            float x = v == null ? float.NaN : v[f];
            string s = float.IsNaN(x) ? "-" : Wanted[f].Pct ? (x <= 1.0001f && x > 0 ? x * 100f : x).ToString("0") : x.ToString("0");
            if (l.text != s) l.text = s;
            var col = float.IsNaN(x) || x == 0 ? KeyFindings.Muted : KeyFindings.Text;
            if (l.style.color.value != col) l.style.color = col;
        }
    }

    private static Label Cell(VisualElement parent, string text, float size, Color col)
    {
        var l = new Label(text);
        l.style.width = ColW; l.style.flexShrink = 0;
        l.style.fontSize = size; l.style.color = col;
        l.style.unityTextAlign = TextAnchor.MiddleRight;
        l.style.paddingLeft = 0; l.style.paddingRight = 4; l.style.marginLeft = 0; l.style.marginRight = 0;
        l.pickingMode = PickingMode.Ignore;
        parent.Add(l);
        return l;
    }

    // One header row above the line-up list, its columns over the strips' columns.
    private static VisualElement _head;
    private static void Header()
    {
        var rv = Rows.Values.FirstOrDefault(r => r.Strip != null && r.Strip.panel != null && !float.IsNaN(r.Strip.worldBound.width) && r.Strip.worldBound.width > 1);
        if (rv == null) return;
        // The list: the row's ancestor whose parent holds other things too (FM's StreamedObjectList).
        VisualElement list = rv.Row.hierarchy.parent;
        for (int up = 0; up < 6 && list != null; up++)
        {
            if (list.GetType().Name.Contains("StreamedObjectList") || list.GetIl2CppType().Name.Contains("StreamedObjectList")) break;
            list = list.hierarchy.parent;
        }
        var host = list?.hierarchy.parent;
        if (list == null || host == null) return;
        if (_head == null || _head.hierarchy.parent == null || _head.hierarchy.parent.Pointer != host.Pointer)
        {
            _head?.RemoveFromHierarchy();
            _head = new VisualElement { name = HeadName };
            _head.style.flexDirection = FlexDirection.Row;
            _head.style.justifyContent = Justify.FlexEnd;
            _head.style.height = 20; _head.style.flexShrink = 0;
            _head.style.borderBottomWidth = 1; _head.style.borderBottomColor = KeyFindings.Hex(Olr.Rule);
            _head.pickingMode = PickingMode.Ignore;
            int at = 0;
            for (int i = 0; i < host.hierarchy.childCount; i++) if (host.hierarchy[i].Pointer == list.Pointer) { at = i; break; }
            host.hierarchy.Insert(at, _head);
            for (int f = 0; f < Wanted.Length; f++)
                if (_fields[f] != null) Cell(_head, Wanted[f].Label, Olr.ColSize, KeyFindings.Muted);
            Note($"header over the line-up in #{host.name}; {Rows.Count} rows");
        }
        // Right edge of the header = right edge of the strips (the rating pill sits beyond).
        float k = host.layout.width > 1 ? host.worldBound.width / host.layout.width : 1f;
        float right = (host.worldBound.xMax - rv.Strip.worldBound.xMax) / Mathf.Max(0.01f, k);
        if (Mathf.Abs(_head.style.paddingRight.value.value - right) > 0.5f) _head.style.paddingRight = right;
    }

    private static string Safe(Func<string> f) { try { return f(); } catch { return ""; } }
}
