using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.9.0: Insight's graphs in the game (Data Hub tiles through Projection, Key Findings' panels, Expand's opened tile).
//
// Mount puts a graph into an element of Outlier's and keeps it right: FM answers names a moment after the figures, and
// the clubs' other figures (ClubFigures) and the league's players (League) come from elsewhere, so the graph waits up to
// Wait seconds for what it needs, shows once, and is laid out again in place when more comes or its size changes.
// On a tile, FM's verdict and sentence judge the scatter Outlier no longer shows: the same two texts carry the graph's own
// (Chrome), FM's two axis names step aside (the graph names its own) and the graph takes their room. Release gives all of
// it back. Nothing here is on during a match (Projection isn't either). Logged as "insight:".
internal static class InsightPlot
{
    private const float Wait = 1.2f, Quiet = 0.2f, LookEvery = 0.25f;
    internal const string View = "DataHubGraphs";

    internal sealed class Source
    {
        public string Title = "", XLabel = "", YLabel = "", Scope = "";
        public bool Team;
        public bool One;     // about one player (ManPage)
        public bool Opened;  // opened large: the 25% and 75% lines too
        public bool Named;   // the panel round the graph has the graph's name as its own heading
        public Func<List<Insight.Pt>> Read;   // the figures and the names known by now
        public Func<ClubTint.Tint> Tint = () => ClubTint.Ours;   // 0.9.4: the colour of what is marked as ours
    }

    private sealed class G
    {
        public VisualElement Host, Inner, Lit;
        public Source Src;
        public Chrome Ch;
        public Insight.Plan Plan;
        public InsightScene.Scene Scene;
        public float From = -1f, LookAt;
        public int LookTo;                                      // until which frame its size is looked at in each
        public bool Shown, Complete, Seen;
        public readonly Still Still = new();
        public long Sig = long.MinValue, Data;
        public float W, H;
        public int Hot = -1, HotFrame;
        public readonly List<object> Keep = new();
        public VisualElement Scope;   // FM's tile
        public readonly List<(Rect At, VisualElement Icon)> Icons = new();   // where the player hover icons are: over them FM's card shows, not the graph's tip
    }

    private static readonly List<G> Graphs = new();
    private static int _errNotes, _limitNotes;
    private static readonly HashSet<string> Noted = new();

    internal static bool On => Settings.On(View);

    // ---- the figures -----------------------------------------------------------------------------------------------

    internal static Source FromScatter(KeyFindings.Scatter sc, string title, string scope, bool team) => new()
    {
        Title = title ?? "", XLabel = sc.XLabel, YLabel = sc.YLabel, Scope = scope ?? "", Team = team, One = sc.One, Tint = () => KeyFindings.TintOf(sc),
        Read = () => sc.Points.Select(p => Named(new Insight.Pt { X = p.V.x, Y = p.V.y, Own = p.Own, Name = !team ? p.Name : string.IsNullOrEmpty(p.Player) ? p.Team : null }, p.Team, team)).ToList(),
    };

    // A player's 90s from the league read, when that name is the league's and at the same club.
    internal static Insight.Pt Named(Insight.Pt p, string club, bool team)
    {
        if (team || string.IsNullOrEmpty(p.Name) || !League.ByName.TryGetValue(p.Name.ToLowerInvariant(), out var k)) return p;
        if (!string.IsNullOrEmpty(club) && !string.IsNullOrEmpty(k.Team) && League.TeamKey(club) != League.TeamKey(k.Team)) return p;
        float min = k.Values != null && k.Values.Length > League.Measures.Length + 1 ? k.Values[League.Measures.Length + 1] : float.NaN;   // (the last one was the average rating from 0.10.7 to 0.12)
        if (Insight.Ok(min) && min > 0) p.Played = min / 90f;
        return p;
    }

    // The points with everything other tiles know about their clubs. Complete: nothing more is expected.
    private static List<Insight.Pt> Points(Source s, out bool complete)
    {
        var pts = s.Read();
        string need = Insight.Needs(s.Title, s.XLabel, s.YLabel, s.Team);
        int named = pts.Count(p => !string.IsNullOrEmpty(p.Name));
        bool ours = pts.All(p => !p.Own || !string.IsNullOrEmpty(p.Name));
        if (s.Team && named > 0 && s.Scope != "")
        {
            var by = pts.Where(p => !string.IsNullOrEmpty(p.Name)).ToList();
            ClubFigures.Feed(s.Scope, s.XLabel, by.Select(p => (p.Name, p.X)));
            ClubFigures.Feed(s.Scope, s.YLabel, by.Select(p => (p.Name, p.Y)));
            foreach (var p in by)
            {
                p.Played = ClubFigures.Games(s.Scope, p.Name);
                if (need != null) p.Joined = ClubFigures.Get(s.Scope, need, p.Name);
            }
        }
        int joined = need == null ? pts.Count : pts.Count(p => Insight.Ok(p.Joined)), played = pts.Count(p => Insight.Ok(p.Played));
        complete = ours && named >= pts.Count * 9 / 10 && joined >= pts.Count * 9 / 10 && (played >= pts.Count * 7 / 10 || !Insight.IsRate(s.XLabel) && !Insight.IsRate(s.YLabel));
        return pts;
    }

    // The plan from what is known now (null: the plain scatter).
    internal static Insight.Plan PlanNow(Source s) => On ? Insight.Choose(s.Title, s.XLabel, s.YLabel, s.Team, Points(s, out _), s.One) : null;

    // ---- mounting --------------------------------------------------------------------------------------------------

    // False: no Insight graph for these figures (the caller draws the plain scatter). host: Outlier's own element.
    internal static bool Mount(VisualElement host, Source src, VisualElement tipScope, Chrome chrome = null)
    {
        if (!On) return false;
        var plan = Insight.Choose(src.Title, src.XLabel, src.YLabel, src.Team, Points(src, out _), src.One);
        if (plan == null) return false;
        var g = new G { Host = host, Scope = tipScope, Src = src, Ch = chrome, Plan = plan };
        g.Inner = Layer(host);
        g.Lit = Layer(host);
        g.Inner.style.opacity = 0f;
        KeyFindings.Paint(g.Inner, (p, r) => Draw(p, r, g.Scene), g.Keep);
        KeyFindings.Paint(g.Lit, (p, r) => DrawLit(p, r, g), g.Keep);
        Tip.Add(host, tipScope, (lp, r) => Hover(g, lp, r));
        Graphs.Add(g);
        chrome?.Room();
        chrome?.Hush();
        return true;
    }

    private static VisualElement Layer(VisualElement host)
    {
        var e = new VisualElement();
        e.style.position = Position.Absolute;
        e.style.left = 0; e.style.top = 0; e.style.right = 0; e.style.bottom = 0;
        e.pickingMode = PickingMode.Ignore;
        host.Add(e);
        return e;
    }

    // The graph in this element goes (its tile's texts are given back by Projection, which keeps the tile's Chrome: new
    // figures on the same tile put a new graph under the same texts).
    internal static void Release(VisualElement host)
    {
        if (host == null) return;
        for (int i = Graphs.Count - 1; i >= 0; i--)
            if (Graphs[i].Host.Pointer == host.Pointer) Graphs.RemoveAt(i);
    }

    // The graph in this element is there to be seen, or it is none of these
    internal static bool Stands(VisualElement host)
    {
        foreach (var g in Graphs) if (g.Host.Pointer == host.Pointer) return g.Shown;
        return true;
    }

    internal static Insight.Plan PlanOf(VisualElement chart)
    {
        if (chart == null) return null;
        foreach (var g in Graphs) if (g.Ch != null && g.Ch.Chart.Pointer == chart.Pointer) return g.Plan;
        return null;
    }

    internal static Color ChipColour(Insight.Plan p) => float.IsNaN(p.Score) ? Charts.BandMid : Charts.Band(p.Score);

    // ---- each frame ------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        if (Graphs.Count == 0) return;
        int worked = 0, most = TileRows.Hidden ? 4 : 1;   // a graph a frame, but for a page that isn't seen before all of them are there (0.19)
        for (int i = Graphs.Count - 1; i >= 0; i--)
        {
            var g = Graphs[i];
            try
            {
                if (g.Hot >= 0 && Beat.Count - g.HotFrame > 1 && !Tip.Showing(g.Host)) { g.Hot = -1; g.Lit.MarkDirtyRepaint(); }
                if (now < g.LookAt) continue;
                if (g.Host.panel == null)
                {
                    // a tile taken off the screen may come back whole (Projection releases it when it lets go of the chart)
                    if (g.Ch == null && g.Seen) Graphs.RemoveAt(i);
                    else g.LookAt = now + 1f;
                    continue;
                }
                g.Seen = true;
                if (worked >= most) continue;
                g.LookAt = now + (g.Shown ? LookEvery : 0.05f);
                if (g.Shown) g.Ch?.Keep(g.Plan);
                if (Refresh(g, now)) worked++;
                else if (g.Shown && Beat.Count <= g.LookTo) g.LookAt = 0f;
            }
            catch (Exception e)
            {
                if (_errNotes++ < 8) Out.Line($"insight: '{g.Src.Title}': {Settings.FirstLine(e.Message)}");
                g.LookAt = now + 5f;
                if (!g.Shown) { g.Shown = true; g.Inner.style.opacity = StyleKeyword.Null; g.Ch?.Restore(); }
            }
        }
    }

    // 0.17: tiles have another size: every graph looks at its own at once (one is laid out a frame, as ever).
    // 0.23.1: and in each of the next frames, since the new sizes are there only once this one is laid out.
    internal static void Resized() { foreach (var g in Graphs) if (g.Shown) { g.LookAt = 0f; g.LookTo = Beat.Count + 4; } }

    // Moves when anything a graph may be waiting for has come: other tiles' figures, the league's players, club colours.
    private static long Now() => unchecked((ClubFigures.Version * 1_000_003L + League.Reads) * 1_009L + ClubTint.Version + 7_919L * Scale.Version);

    // True when it did real work (a layout), not only looked.
    private static bool Refresh(G g, float now)
    {
        var r = g.Host.contentRect;
        float w = r.width, h = r.height;
        if (float.IsNaN(w) || w < 60 || h < 40) return false;   // not laid out yet
        if (g.From < 0f) g.From = now;
        bool sized = Math.Abs(w - g.W) > 1f || Math.Abs(h - g.H) > 1f;
        // more may have come: names, the other tiles' figures, the league's players
        long sig = Now();
        if (g.Complete && g.Sig == sig && !sized && g.Shown) return false;
        var tint = g.Src.Tint();
        var pts = Points(g.Src, out bool complete);
        complete &= tint.Settled;
        long full = unchecked(sig * 31 + pts.Count(p => !string.IsNullOrEmpty(p.Name)));
        // 0.10.15: what isn't on its way is not waited for (1.2 s a graph in his 0.10.14 log)
        bool ready = complete || g.Still.Look(full, now, Quiet) || now - g.From > Wait;
        if (!ready) return false;
        if (g.Shown && !sized && g.Sig == (complete ? sig : full)) return false;
        g.Complete = complete;
        // the feeds above may have moved the version on: the sig is taken after them
        sig = Now();
        g.Sig = complete ? sig : unchecked(sig * 31 + pts.Count(p => !string.IsNullOrEmpty(p.Name)));
        // the same names, games and other figures as drawn: another tile's figures moved the version on, nothing to redo
        long data = 17 + tint.MarkRgb + 1_000_003L * Scale.Version;
        foreach (var p in pts) data = unchecked(((data * 31 + (p.Name ?? "").GetHashCode()) * 31 + p.Played.GetHashCode()) * 31 + p.Joined.GetHashCode());
        if (g.Shown && !sized && data == g.Data) return false;
        g.Data = data;
        g.W = w; g.H = h;
        var plan = (g.Shown ? Insight.Stay(g.Plan.Head, g.Src.Title, g.Src.XLabel, g.Src.YLabel, g.Src.Team, pts, g.Src.One) : Insight.Choose(g.Src.Title, g.Src.XLabel, g.Src.YLabel, g.Src.Team, pts, g.Src.One)) ?? g.Plan;
        plan.Mark = tint.MarkRgb; plan.Ink = tint.InkRgb;
        foreach (var p in pts) if (p.Own) { plan.Games = p.Played; break; }
        var scene = InsightScene.Build(plan, w, h, g.Src.Named, g.Src.Opened);
        if (scene == null) return false;
        g.Plan = plan;
        g.Scene = scene;
        g.Hot = -1;
        g.Inner.Clear();
        g.Icons.Clear();
        foreach (var t in scene.Texts) { Text(g.Inner, t, w); if (t.Who != null) Icon(g, t); }
        g.Inner.MarkDirtyRepaint();
        g.Lit.MarkDirtyRepaint();
        g.Ch?.Keep(plan, true);
        if (!g.Shown)
        {
            g.Shown = true;
            g.Inner.style.opacity = StyleKeyword.Null;
            Fade.In(g.Inner, 0.15f);
            if (Noted.Count < 150 && Noted.Add($"{g.Src.Title}|{g.Src.XLabel}|{w:0}"))   // each tile once a size, so a page seen again hides none
                Out.Line($"insight: '{g.Src.Title}' ({g.Src.YLabel} / {g.Src.XLabel}, {(g.Src.Team ? "clubs" : "players")} {pts.Count}, ours {pts.Count(p => p.Own)}): {plan.Kind}{(plan.Kind == Insight.Kind.Funnel ? plan.Limits ? " with limits" : " without limits" : "")}, {w:0}x{h:0}, {(now - g.From) * 1000f:0} ms{(complete ? "" : " (not everything came)")}; played known {pts.Count(p => Insight.Ok(p.Played))}, joined {pts.Count(p => Insight.Ok(p.Joined))}");
            if (g.Src.Team && _limitNotes < 3 && pts.Any(p => Insight.Ok(p.Played)))
            {
                _limitNotes++;
                Out.Line($"insight: games played worked out from the per-game figures ('{g.Src.Scope}'): " + string.Join(", ", pts.Where(p => Insight.Ok(p.Played)).GroupBy(p => (int)p.Played).OrderBy(q => q.Key).Select(q => $"{q.Key} games: {q.Count()} clubs")) +
                    $"; not known for {pts.Count(p => !Insight.Ok(p.Played))}{(ClubFigures.Odd == "" ? "" : "; left aside: " + ClubFigures.Odd)}");
            }
        }
        return true;
    }

    // ---- drawing ---------------------------------------------------------------------------------------------------

    // The player hover icon (in a row of ours, the player's picture before it) left of a name of ours, on the graph's own plate where the name has one.
    private static void Icon(G g, InsightScene.Txt t)
    {
        string who = t.Who;
        float th = t.Size * InsightScene.LineH;
        var box = new VisualElement();
        var s = box.style;
        s.position = Position.Absolute;
        float room = InsightScene.IconW + FaceSize.Room(t.Face);
        s.left = t.X - room; s.top = t.Y; s.width = room; s.height = th;
        s.flexDirection = FlexDirection.Row;
        s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        box.pickingMode = PickingMode.Ignore;
        if (t.Plate) s.backgroundColor = KeyFindings.Hex(InsightScene.CBack, 0.82f);
        g.Inner.Add(box);
        var icon = PlayerIcon.ForName(box, () => who, true, g.Scope, t.Face);
        if (icon == null) return;
        icon.style.marginRight = 0;
        icon.style.height = th;   // rows on a tile are 15.5 apart: no icon reaches into the next row
        g.Icons.Add((new Rect(t.X - InsightScene.IconW, t.Y, InsightScene.IconW, th), icon));
    }

    private static void Text(VisualElement host, InsightScene.Txt t, float w)
    {
        var l = KeyFindings.Lbl(host, t.S, t.Size, KeyFindings.Hex(t.Rgb), t.Bold);
        var s = l.style;
        s.position = Position.Absolute;
        s.top = t.Y;
        s.height = t.Size * InsightScene.LineH;
        s.whiteSpace = WhiteSpace.NoWrap;
        bool cut = !t.Plate && t.Max < InsightScene.WidthOf(t.S, t.Size, t.Bold) - 0.5f;
        if (t.Align < 0) { s.left = t.X; s.unityTextAlign = TextAnchor.MiddleLeft; if (cut) s.width = t.Max; }
        else if (t.Align > 0) { s.right = w - t.X; s.unityTextAlign = TextAnchor.MiddleRight; if (cut) s.width = t.Max; }
        else if (t.Plate) { s.left = t.X - t.Max / 2; s.width = t.Max; s.unityTextAlign = TextAnchor.MiddleCenter; }
        else { s.left = t.X - 150f; s.width = 300f; s.unityTextAlign = TextAnchor.MiddleCenter; }
        if (t.Plate)
        {
            s.backgroundColor = KeyFindings.Hex(InsightScene.CBack, 0.82f);
            s.paddingLeft = 2; s.paddingRight = 2;
            s.borderTopLeftRadius = 2; s.borderTopRightRadius = 2; s.borderBottomLeftRadius = 2; s.borderBottomRightRadius = 2;
        }
        if (cut) KeyFindings.Clip(l);
    }

    private static void Draw(Painter2D p, Rect r, InsightScene.Scene s)
    {
        if (s == null) return;
        for (int k = 0; k < s.Shapes.Count; k++)
        {
            var q = s.Shapes[k];
            var c = KeyFindings.Hex(Scale.Live(q.Rgb), q.A);
            if (q.Op == InsightScene.Op.Circle)
            {
                // a crowd of dots alike in a few fills
                int to = k + 1;
                while (to < s.Shapes.Count && s.Shapes[to] is { Op: InsightScene.Op.Circle } n && n.Rgb == q.Rgb && n.A == q.A && n.W == q.W) to++;
                if (to - k > 20)
                {
                    var at = new List<Vector2>(to - k);
                    for (; k < to; k++) at.Add(new Vector2(s.Shapes[k].X, s.Shapes[k].Y));
                    KeyFindings.Crowd(p, at, q.W, c);
                    k--;
                    continue;
                }
            }
            switch (q.Op)
            {
                case InsightScene.Op.Rect:
                    p.fillColor = c;
                    Box(p, q.X, q.Y, q.W, q.H);
                    p.Fill();
                    break;
                case InsightScene.Op.Circle:
                    p.fillColor = c;
                    p.BeginPath(); p.Arc(new Vector2(q.X, q.Y), q.W, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                    break;
                case InsightScene.Op.Ring:
                    p.strokeColor = c; p.lineWidth = q.Width;
                    p.BeginPath(); p.Arc(new Vector2(q.X, q.Y), q.W, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
                    break;
                case InsightScene.Op.Dots:
                    KeyFindings.Dotted(p, new Vector2(q.X, q.Y), new Vector2(q.W, q.H), c, q.Width);
                    break;
                case InsightScene.Op.Area:
                case InsightScene.Op.Line:
                    p.BeginPath();
                    if (q.Pts != null)
                    {
                        p.MoveTo(new Vector2(q.Pts[0], q.Pts[1]));
                        for (int i = 2; i < q.Pts.Length; i += 2) p.LineTo(new Vector2(q.Pts[i], q.Pts[i + 1]));
                    }
                    else { p.MoveTo(new Vector2(q.X, q.Y)); p.LineTo(new Vector2(q.W, q.H)); }
                    if (q.Op == InsightScene.Op.Area) { p.ClosePath(); p.fillColor = c; p.Fill(); }
                    else { p.strokeColor = c; p.lineWidth = q.Width; p.Stroke(); }
                    break;
            }
        }
    }

    private static void Box(Painter2D p, float x, float y, float w, float h)
    {
        p.BeginPath();
        p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h));
        p.ClosePath();
    }

    // What the mouse is on: a ring round a dot, a light wash over a column or a row. On its own layer, so the graph itself is
    // not drawn again as the mouse moves.
    private static void DrawLit(Painter2D p, Rect r, G g)
    {
        if (g.Scene == null || g.Hot < 0 || g.Hot >= g.Scene.Hits.Count) return;
        var t = g.Scene.Hits[g.Hot];
        if (t.R > 0)
        {
            p.strokeColor = Color.white; p.lineWidth = 1.5f;
            p.BeginPath(); p.Arc(new Vector2(t.X, t.Y), t.Own ? 8.5f : 7f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        }
        else { p.fillColor = new Color(1f, 1f, 1f, 0.09f); Box(p, t.X, t.Y, t.W, t.H); p.Fill(); }
    }

    private static Tip.Info Hover(G g, Vector2 lp, Rect r)
    {
        g.HotFrame = Beat.Count;
        int hit = -1;
        var at = new Vector2(lp.x - r.x, lp.y - r.y);
        bool icon = false;
        foreach (var q in g.Icons) if (q.At.Contains(at)) { icon = true; PlayerIcon.Over(q.Icon); break; }
        if (g.Scene != null && g.Shown && !icon) hit = InsightScene.At(g.Scene, lp.x - r.x, lp.y - r.y);
        if (hit != g.Hot) { g.Hot = hit; g.Lit.MarkDirtyRepaint(); }
        if (hit < 0) return null;
        var t = g.Scene.Hits[hit];
        var info = new Tip.Info { Title = t.Title, Accent = t.Own ? KeyFindings.Hex(g.Plan.Mark) : KeyFindings.Dot, Note = t.Note == "" ? null : t.Note };
        foreach (var (l, v) in t.Rows) info.Row(l, v);
        return info;
    }

    // ---- the tile's own texts --------------------------------------------------------------------------------------

    // FM's verdict, sentence and axis names on a scatter tile, while Outlier's graph is on it. FM may set its texts again (new
    // figures on the same tile): what it sets is kept as FM's and Outlier's goes back over it.
    internal sealed class Chrome
    {
        public readonly VisualElement Chart;
        private readonly VisualElement _panel;                 // #scatter_chart: its height is the skin's, taller while the axis names are away
        private readonly List<VisualElement> _axes = new();
        private readonly TextElement _chip, _take;
        private readonly VisualElement _chipBox, _chipRow, _thumb;
        private readonly bool _notes;                          // Set Piece Analysis: words of their own under the graph (SetPieceNotes)
        private string _fmChip, _fmTake, _ourChip, _ourTake;
        private uint _ver;
        private bool _roomy, _hushed;
        private float _tall = -1f;
        private const float Gap = 6f;
        private bool _thumbHid;
        private StyleKeyword _thumbKw;   // kept in parts, as Projection keeps the chart's visibility
        private DisplayStyle _thumbVal;

        private Chrome(VisualElement chart, VisualElement panel, List<VisualElement> axes, TextElement chip, VisualElement chipRow, VisualElement thumb, TextElement take, bool notes = true)
        {
            Chart = chart; _panel = panel; _axes = axes; _chip = chip; _thumb = thumb; _take = take; _chipBox = chip?.hierarchy.parent; _chipRow = chipRow;
            _notes = notes && SetPieceNotes.On && SetPieceNotes.Page(chart);
        }

        // Null when the tile is not laid out as the skin's scatter tile (then only the graph is drawn).
        internal static Chrome Of(VisualElement chart, VisualElement tile)
        {
            VisualElement panel = null;
            for (var a = chart.hierarchy.parent; a != null && a.Pointer != tile?.Pointer; a = a.hierarchy.parent) if (a.name == "scatter_chart") { panel = a; break; }
            var col = panel?.hierarchy.parent;
            if (col == null) return null;
            var axes = new List<VisualElement>();
            TextElement chip = null, take = null;
            VisualElement thumb = null, row = null;
            for (int i = 0; i < col.hierarchy.childCount; i++)
            {
                var c = col.hierarchy[i];
                if (c.Pointer == panel.Pointer) continue;
                if (c.ClassListContains("olr-scatter-axis")) axes.Add(c);
                else if (c.name == "text") take ??= c.TryCast<TextElement>();
                else if (chip == null)
                {
                    var hv = c.name == "HasPerformanceValue" ? c : c.Q("HasPerformanceValue", (string)null);
                    chip = hv?.Q("Label", (string)null)?.TryCast<TextElement>();
                    thumb = hv?.Q("ThumbsUp", (string)null);
                    if (chip != null) row = c;
                }
            }
            return new Chrome(chart, panel, axes, chip, row, thumb, take);
        }

        // The same of a tile with a pizza: only its verdict and its sentence
        internal static Chrome OfPizza(VisualElement chart, VisualElement tile)
        {
            if (tile == null) return null;
            var hv = tile.Q("HasPerformanceValue", (string)null); var chip = hv?.Q("Label", (string)null)?.TryCast<TextElement>();
            TextElement take = null;
            var texts = UQueryExtensions.Query(tile, "text", (string)null).ToList();
            for (int i = 0; i < texts.Count && take == null; i++)
            {
                bool empty = false;
                for (var a = texts[i].hierarchy.parent; a != null && a.Pointer != tile.Pointer; a = a.hierarchy.parent) if (a.name == "empty-content") { empty = true; break; }
                if (!empty) take = texts[i].TryCast<TextElement>();
            }
            return chip == null && take == null ? null : new Chrome(chart, null, new List<VisualElement>(), chip, null, hv?.Q("ThumbsUp", (string)null), take, false);
        }

        internal void Room()
        {
            if (_roomy || _axes.Count != 2) return;
            if (_tall < 0f)   // measured once, before Outlier changes anything (a layout read later may be Outlier's own)
            {
                float extra = 0f, was = _panel.layout.height;
                foreach (var a in _axes) { float h = a.layout.height; extra += float.IsNaN(h) || h < 1f ? 18f : h; }
                _tall = (float.IsNaN(was) || was < 60f ? 132f : was) + extra;
            }
            foreach (var a in _axes) a.style.display = DisplayStyle.None;
            // 0.17: in a tile Outlier places the graph grows into all its tile has (ultrawide.uss, .olr-dh-card)
            if (!TileRows.Room(_panel, out _, out _)) { _panel.style.maxHeight = _tall - Gap; _panel.style.height = _tall - Gap; }
            _panel.style.marginBottom = Gap;   // 0.9.2: the verdict chip stood against the graph's edge
            _roomy = true;
        }

        // FM's verdict and sentence out of sight (their room kept) until the graph's own are ready
        internal void Hush()
        {
            _hushed = true;
            if (_notes) Own(true);
            if (_chipBox != null) { _chipBox.style.visibility = Visibility.Hidden; _chip.style.visibility = Visibility.Hidden; }
            if (_take != null) _take.style.visibility = Visibility.Hidden;
        }

        // FM's verdict and sentence away, where words of Outlier's stand under the graph
        private void Own(bool on)
        {
            StyleEnum<DisplayStyle> d = on ? DisplayStyle.None : StyleKeyword.Null;
            if (_chipRow != null) _chipRow.style.display = d;
            if (_take != null) _take.style.display = d;
        }

        private void Unhush()
        {
            if (!_hushed) return;
            _hushed = false;
            if (_chipBox != null) { _chipBox.style.visibility = StyleKeyword.Null; _chip.style.visibility = StyleKeyword.Null; }
            if (_take != null) _take.style.visibility = StyleKeyword.Null;
        }

        internal void Keep(Insight.Plan p, bool force = false)
        {
            uint v = Ui.Ver(Chart);
            if (!force && v != 0 && v == _ver) return;
            Put(_chip, p.Chip, ref _fmChip, ref _ourChip);
            Put(_take, p.Take, ref _fmTake, ref _ourTake);
            if (force && _chipBox != null)
            {
                var c = ChipColour(p);
                // 0.9.5: words in their band's colour, no box round them (owner 21 Dec 21:09: less "tile-y")
                _chipBox.style.backgroundColor = Color.clear;
                _chip.style.color = c;
            }
            if (_thumb != null)
            {
                var d = _thumb.style.display;
                if (d.keyword != StyleKeyword.Undefined || d.value != DisplayStyle.None) { _thumbKw = d.keyword; _thumbVal = d.value; _thumbHid = true; _thumb.style.display = DisplayStyle.None; if (_chip != null) _chip.style.marginLeft = 0f; }   // the words start where the sentence under them does
            }
            if (force && _notes) Own(SetPieceNotes.Put(_panel.hierarchy.parent, SetPieceText.Of(p, p.Games)));
            if (force) Unhush();
            _ver = Ui.Ver(Chart);
        }

        private static void Put(TextElement e, string ours, ref string fm, ref string last)
        {
            if (e == null || string.IsNullOrEmpty(ours)) return;
            string shown = e.text ?? "";
            if (shown == ours) { last = ours; return; }
            if (shown != last) fm = shown;   // FM's own (the first time, or set again since)
            e.text = ours;
            last = ours;
        }

        internal void Restore()
        {
            try
            {
                Unhush();
                if (_notes) { SetPieceNotes.Put(_panel.hierarchy.parent, null); Own(false); }
                if (_chip != null && _fmChip != null && _chip.text == _ourChip) _chip.text = _fmChip;
                if (_take != null && _fmTake != null && _take.text == _ourTake) _take.text = _fmTake;
                if (_chipBox != null)
                {
                    _chipBox.style.backgroundColor = StyleKeyword.Null;
                    _chip.style.color = StyleKeyword.Null;
                }
                if (_thumbHid) { _thumbHid = false; if (_chip != null) _chip.style.marginLeft = StyleKeyword.Null; _thumb.style.display = _thumbKw == StyleKeyword.Undefined ? new StyleEnum<DisplayStyle>(_thumbVal) : new StyleEnum<DisplayStyle>(_thumbKw); }
                if (_roomy)
                {
                    foreach (var a in _axes) a.style.display = StyleKeyword.Null;
                    _panel.style.marginBottom = StyleKeyword.Null;
                    _panel.style.maxHeight = StyleKeyword.Null; _panel.style.height = StyleKeyword.Null;
                    _roomy = false;
                }
            }
            catch (Exception e) { if (_errNotes++ < 8) Out.Line("insight: could not give the tile's texts back: " + Settings.FirstLine(e.Message)); }
        }
    }
}
