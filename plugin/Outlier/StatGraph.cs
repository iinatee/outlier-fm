using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A statistic of the squad by area, opened large (StatGraphPlan). It stands over Key Findings' page, which stays as it is under it: Back is at the same player and the same place at once. The
// list under it may be read again meanwhile (a day, the league's next reading): what is up stays up, with the figures it was opened with. Log: "statgraph:", without a name.
internal static class StatGraph
{
    private const string Part = "statgraph";
    private static VisualElement _root, _in; private static ClubView _view; private static GraphFacts _f; private static Vector2 _size; private static bool _more; private static int _notes;
    internal static bool Up => _f != null;

    internal static void Open(VisualElement over, AreaFacts of, AreaMan man, int fig)
    {
        var steps = StatGraphPlan.Steps(man); int at = StatGraphPlan.For(steps, fig); if (over == null || at < 0) { if (_notes++ < 8) Out.Line($"{Part}: no graph for this figure, {steps.Count} there are"); return; }
        long t = System.Diagnostics.Stopwatch.GetTimestamp(); Close(); _f = new GraphFacts { Of = of, Man = man, Steps = steps, At = at, League = League.Competition, Turn = 1, Dots = Dots(of, man) };
        if (_root == null || _in == null || _in.Pointer != over.Pointer)
        {
            _view?.Dispose(); _root?.RemoveFromHierarchy(); _in = over; _root = new VisualElement { name = "olr-stat-graph" }; var s = _root.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; s.backgroundColor = KeyFindings.Ground; s.overflow = Overflow.Hidden;
            ClubStage.Dress(_root); var box = new VisualElement { pickingMode = PickingMode.Ignore }; var b = box.style; b.position = Position.Absolute; b.left = 10; b.right = 10; b.top = 2; b.bottom = 0; _root.Add(box); _view = new ClubView("olr-stat-graph-page", Part, Clicked); box.Add(_view.Root); over.Add(_root);
        }
        _root.style.display = DisplayStyle.Flex; _root.BringToFront(); _size = default; Look(); Fade.Reveal(_root, 0.16f);
        if (_notes++ < 12) Out.Line($"{Part}: {at + 1} of {steps.Count} graphs, {_f.Dots.Count} players, {_f.Dots.Count(d => d.P.Is)} named, {(System.Diagnostics.Stopwatch.GetTimestamp() - t) * 1000.0 / System.Diagnostics.Stopwatch.Frequency:0.0} ms");
    }

    // Everybody of the league's same part of the team, and ours as the squad has them: one who is compared in another part now isn't here, one who came into this one is
    private static List<GraphDot> Dots(AreaFacts of, AreaMan man)
    {
        var l = new List<GraphDot>(); var who = new Dictionary<float[], League.Known>(); foreach (var team in League.ByTeam.Values) foreach (var k in team) who[k.Values] = k; var ours = of.Men.Where(m => m.Part == man.Part && m.Areas != null && m.Row != null).ToList(); var mine = new HashSet<string>(ours.Select(m => m.P.Name));
        foreach (var row in of.Pool?.Rows(man.Part) ?? Array.Empty<float[]>())
        {
            who.TryGetValue(row, out var k); if (k != null && mine.Contains(k.Name) && Squad.Players.Exists(p => p.Name == k.Name && Math.Abs(p.Minutes - row[^1]) < 1)) continue;
            var d = new GraphDot { Row = row, Club = k?.Team ?? "" }; if (k != null) { d.P.Name = k.Name; var src = k.Src; d.Ref = () => src?.Get(); } l.Add(d);
        }
        foreach (var m in ours) l.Add(new GraphDot { P = m.P, Row = m.Row, Ours = true, Him = ReferenceEquals(m, man) }); return l;
    }

    private static void Clicked(string what)
    {
        if (_f == null) return;
        switch (what)
        {
            case "graph:back": Close(); return;
            case "graph:-1": if (_f.At > 0) _f.At--; else return; break;
            case "graph:1": if (_f.At < _f.Steps.Count - 1) _f.At++; else return; break;
            case "graph:x": case "graph:y": _f.ByX = what == "graph:x"; break;
            default: if (what.StartsWith("graph:go:", StringComparison.Ordinal) && int.TryParse(what[9..], out int at) && at >= 0 && at < _f.Steps.Count) { _f.At = at; break; } return;
        }
        _f.Turn++; Show();
    }
    private static void Show() { _view.Show(StatGraphPlan.Page(_f, _size.x, _size.y)); _more = true; }
    private static void Look()
    {
        var at = _in.layout; if (!(at.width > 300) || !(at.height > 200)) return; var size = new Vector2((float)Math.Floor(at.width - 20), (float)Math.Floor(at.height - 2)); if (size == _size) return; _size = size; Show();
    }

    internal static void Tick()
    {
        if (_f == null) return; if (_root.panel == null || _in.resolvedStyle.display == DisplayStyle.None) { Close(); return; }
        Look(); if (_more) _more = !_view.Pump(4);
    }
    internal static void Close()
    {
        if (_f == null) return; _f = null; _more = false; try { Fade.Cancel(_root); _root.style.display = DisplayStyle.None; _view.Show(new Bx()); } catch { }
    }
    // The page under it has gone
    internal static void End() { Close(); try { _view?.Dispose(); _root?.RemoveFromHierarchy(); } catch { } _view = null; _root = _in = null; }
}
