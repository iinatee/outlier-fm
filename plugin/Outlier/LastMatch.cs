using System;
using System.Collections.Generic;
using System.Text;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SI.Bindable;
using SI.Bindable.Charts;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Data Hub > Last Match as the owner chose it ("Build it as drawn", 23 Dec 2026 22:55, Fm Skin/datahub/last-match-0200). lastmatch.py lays
// the page out and names FM's six graphs; this draws them, from the figures FM's own elements hold:
// - Outlier's drawing lies under FM's element, which is out of sight but still answers to the mouse (FM's tooltips on goals and
//   players). 0.21: the pass maps too. FM's own pitch is upright inside its element and lay over the lines (the owner's picture of 0.20);
// - in place of one player's heat map and of the action zones: where our whole team played and where theirs did (TeamHeat), with each
//   team's play by thirds, the action zones' figures, under it. Where FM has no maps of a match, those two stay as they were in 0.19.
// A graph is drawn again only when its figures, its size or the club's colour have changed: looked at a few times a second, by the
// bytes FM keeps them in, one graph a frame. What can't be read keeps FM's graph. Logged as "lastmatch:".
internal static class LastMatch
{
    private const string Prefix = "olr-lm-", PlotName = "olr-lm-plot", SayName = "olr-lm-say", CapName = "olr-lm-cap";
    private const float Unsettled = 2f, Patient = 1.2f, Quick = 0.06f, Slow = 0.4f, Gone = 120f;

    private static Color Ground => Hex(Olr.Tile); private static Color Line => Hex(Olr.EdgeStrong); private static Color Rule => Hex(Olr.Lifted); private static Color Soft => Hex(Olr.Mute);
    private static Color Text => Hex(Olr.Second); private static Color Strong => Hex(Olr.Text); private static Color Dot => Hex(Olr.White); private static Color Ring => Hex(Olr.Well);

    private sealed class G
    {
        public string Kind;
        public VisualElement E, Plot, Foot, Tile, Room;
        public Label Say, Cap;
        public TextElement Fm, Home, Away;
        public float Born, At, AwaySince = -1f, W, H;
        public ulong Mark; public int Tint = -1;
        public string Words = "";
        public bool Drawn, Hid;
        public Action<Painter2D> Draw;
        public readonly List<object> Keep = new();
        public List<float> Scored = new();               // xg: the goals' places on FM's chart, and its end
        public float End;
        public List<int> When;                           // the clock's minutes for them; null: not known
        public List<(float At, int Minute, bool Home)> Goals;      // for the momentum graph beside it
        public int Looks;
        public VisualElement[] Cells;
        public TeamHeat.Match Match; public ulong Base; public int Asked; public readonly List<object> Around = new();       // heat, zones
        public readonly string[] Shirts = new string[11]; public ClubAsk Ask; public (IntPtr At, Named Who)[] Who;        // pass: the players
        public StreamedTable Table; public int Faces; public string Line;      // the pass map's pop-up; Line: xg, what the log has of its goals
    }

    private static readonly Dictionary<IntPtr, G> All = new();
    private static readonly List<IntPtr> Dead = new();
    private static int _faults, _notes, _goalNotes;
    private static bool _on;

    internal static bool On => _on && _faults < 6;
    private static Color Hex(uint c) => KeyFindings.Hex(c);

    public static void Install(Harmony h)
    {
        void After(Type t, string m, string mine) => h.Patch(AccessTools.Method(t, m), postfix: new HarmonyMethod(typeof(LastMatch), mine));
        After(typeof(FMPassMapPanel), nameof(FMPassMapPanel.BindToDataInternal), nameof(PassBound));
        After(typeof(FMHeatMap), nameof(FMHeatMap.BindToDataInternal), nameof(HeatBound));
        After(typeof(FMActionZonesPanel), nameof(FMActionZonesPanel.BindToDataInternal), nameof(ZonesBound));
        After(typeof(SITwoTeamMatchChart), nameof(SITwoTeamMatchChart.BindToDataInternal), nameof(ChartBound));
        After(typeof(PitchDrawing), nameof(PitchDrawing.OnCustomStyleApplied), nameof(Styled));
        h.Patch(AccessTools.Method(typeof(FMPassMapPanel), nameof(FMPassMapPanel.OnGenerateVisualContent)), prefix: new HarmonyMethod(typeof(LastMatch), nameof(PassLines)));
        _on = true;
        Out.Line("lastmatch: Last Match's six graphs are Outlier's, on FM's figures");
    }

    private static void PassBound(FMPassMapPanel __instance) => See(__instance);
    private static void HeatBound(FMHeatMap __instance) => See(__instance);
    private static void ZonesBound(FMActionZonesPanel __instance) => See(__instance);
    private static void ChartBound(SITwoTeamMatchChart __instance) => See(__instance);

    // FM binds one of the named graphs: known from now on, FM's drawing out of sight before its first frame where ours replaces it
    private static void See(VisualElement e)
    {
        if (!On || e == null) return;
        try
        {
            string n = e.name;
            if (n == null || !n.StartsWith(Prefix, StringComparison.Ordinal)) return;
            float now = Time.realtimeSinceStartup;
            if (All.TryGetValue(e.Pointer, out var g)) { g.Born = now; g.At = now; g.AwaySince = -1f; g.Line = null; g.Looks = 0; return; }
            g = new G { Kind = n.Substring(Prefix.Length), E = e, Born = now, At = now };
            All[e.Pointer] = g;
            Hide(g);
            if (e.TryCast<PitchDrawing>() is { } p) Straight(g, p);
        }
        catch (Exception x) { Fault("bind", x); }
    }

    private static void Hide(G g) { g.Hid = true; g.E.style.opacity = 0f; }

    private static void Styled(PitchDrawing __instance)
    {
        if (!On || All.Count == 0) return;
        try { if (All.TryGetValue(__instance.Pointer, out var g)) Straight(g, __instance); }
        catch (Exception x) { Fault("pitch", x); }
    }

    // FM works out where players stand on a pitch on its side, and then turns the layer they are in by a quarter as well. The turn is taken
    // off, so that FM's unseen players, which answer to the mouse, lie where ours are drawn.
    private static void Straight(G g, PitchDrawing p)
    {
        if (g.Kind is "pass" or "passpop" && p.m_pitch != null) p.m_pitch.style.rotate = new StyleRotate(new Rotate(new Angle(0f, AngleUnit.Degree)));
    }

    // FM's own lines are out of sight: not worked out
    private static bool PassLines(FMPassMapPanel __instance) => !On || All.Count == 0 || !All.ContainsKey(__instance.Pointer);

    internal static IReadOnlyList<(int, float)> PassesOf(FMPassMapPanel.PlayerDataPoint d)
    {
        var list = d.Passes; var to = new List<(int, float)>();
        if (list == null) return to;
        var a = list._items; int n = list._size;
        for (int i = 0; a != null && i < n && i < a.Length; i++) { var q = a[i]; float f = q.ArrowScale; to.Add((q.ReceiverIndex, f > 0f ? f : q.ColourScale)); }
        return to;
    }

    // ---- each frame ----
    public static void Tick(float now)
    {
        TeamHeat.Tick(now);
        if (Titles.Count > 0 && now >= _titlesAt) { _titlesAt = now + 0.15f; TitlesGo(); }
        if (All.Count == 0) return;
        int left = TileRows.Hidden ? 7 : 1;                                  // all at once where the page isn't seen before it is ready
        foreach (var kv in All)
        {
            var g = kv.Value;
            if (now < g.At) continue;
            g.At = now + (now - g.Born < Unsettled ? Quick : Slow);
            try
            {
                if (g.E.panel == null)
                {
                    if (g.AwaySince < 0f) g.AwaySince = now;
                    else if (now - g.AwaySince > Gone) { Dead.Add(kv.Key); g.Ask?.End(); }
                    continue;
                }
                g.AwaySince = -1f;
                if (left <= 0) { g.At = now; continue; }
                if (Look(g, now)) left--;
            }
            catch (Exception x) { Fault(g.Kind, x); if (!On) { AllBack(); return; } g.At = now + 1f; }
        }
        foreach (var k in Dead) All.Remove(k);
        Dead.Clear();
        if (_add != null) { All[_add.E.Pointer] = _add; _add = null; }
    }

    private static G _add;                                                   // the shot map found beside another graph (not while All is walked)

    private static bool Look(G g, float now)
    {
        var box = g.E.layout; float w = box.width, h = box.height;
        if (g.Kind == "shot") { var r = g.Room.layout; w = r.width; h = r.height; }
        if (float.IsNaN(w) || w < 40f || h < 40f) return false;               // its tab isn't up
        if (g.Tile == null) Around(g);
        if (g.Kind == "passpop") PopParts(g);
        if (g.Looks++ % 8 == 0 && g.Kind == "pass") FindShots(g, now);
        if (g.Kind is "pass" or "passpop") Players(g);
        bool sized = MathF.Abs(w - g.W) > 0.5f || MathF.Abs(h - g.H) > 0.5f, tint = g.Tint != ClubTint.Version;
        ulong mark = MarkOf(g);
        string words = Words(g, w);
        if (words != g.Words || g.Say == null) { g.Words = words; Say(g, words); }
        if (g.Drawn && !sized && !tint && mark == g.Mark) return false;
        g.W = w; g.H = h; g.Tint = ClubTint.Version;
        bool done = g.Kind switch
        {
            "xg" => Story(g), "mom" => Momentum(g), "zones" => Team(g) || !Early(g, now) && Zones(g), "shot" => Shots(g),
            "heat" => Team(g) || !Early(g, now) && NoHeat(g), "passpop" => PassPop(g), _ => Passes(g),
        };
        if (!done)                                                           // no figures (yet): looked at again
        {
            if (g.Drawn) { g.Plot?.RemoveFromHierarchy(); g.Plot = null; g.Drawn = false; }      // the last match's drawing doesn't stand for this one
            if (g.Hid && now - g.Born > Unsettled) { g.Hid = false; g.E.style.opacity = StyleKeyword.Null; }      // FM's own says what it has
            return true;
        }
        if (!g.Hid) Hide(g);
        g.Mark = mark;
        if (!g.Drawn && _notes++ < 14) Out.Line($"lastmatch: {g.Kind} drawn, {w:0}x{h:0}, {(now - g.Born) * 1000f:0} ms after FM bound it");
        g.Drawn = true;
        return true;
    }

    // just bound: the match may still come, and one drawing isn't put up to be taken away for another
    private static bool Early(G g, float now) => g.Match == null && now - g.Born < Unsettled;

    // ---- a match FM has no maps of any more ----
    private static bool NoHeat(G g)
    {
        var plot = Plot(g, p => { float k = MathF.Min(g.W / 105f, g.H / 68f), w = 105f * k, h = 68f * k; Lying(p, (g.W - w) / 2f, (g.H - h) / 2f, w, h); });
        Put(plot, "No map available for this match", g.W / 2f, g.H / 2f - 40f, g.W, 20f, 14f, Text, TextAnchor.MiddleCenter);
        Named(g, "HEAT MAP"); Head(g); Under(g);
        return true;
    }

    // The tile's heading in our words, FM's back with ""
    private static void Named(G g, string words) { if (g.Tile != null) SetPieceNotes.Called(g.Tile, words); }

    // The line right under a pitch (lastmatch.py), emptied
    private static VisualElement Under(G g)
    {
        var row = g.Tile?.Q(Prefix + "lines", (string)null);
        if (row == null) return null;
        row.Clear(); g.Around.Clear(); row.style.paddingLeft = 0f; row.style.paddingRight = 0f; row.style.flexDirection = FlexDirection.Row; row.style.alignItems = Align.Center;
        return row;
    }

    private const string Attack = "Direction of attack  \u2192";

    // ---- where a whole team played: ours in the heat map's tile, theirs in the action zones' ----
    private static bool Team(G g)
    {
        var m = g.Match;
        if (m == null || m.Given) return false;                               // which match isn't known yet, or FM has no maps of it
        bool ours = g.Kind == "heat"; var side = m.Of(ours == m.OursHome);
        if (side.Done && !side.Any) return false;
        G zones = null; foreach (var o in All.Values) if (o.Kind == "zones" && o.E.panel != null) zones = o;
        float k = MathF.Min(g.W / 105f, g.H / 68f), w = 105f * k, h = 68f * k, x = (g.W - w) / 2f, y = (g.H - h) / 2f;
        var colour = ours ? ClubTint.Ours.MarkRgb : LastMatchPlan.Other(ClubTint.Ours.MarkRgb);
        var row = Under(g); var plot = Plot(g, p => Fill(p, x, y, w, h, Ground));
        VisualElement Layer(VisualElement on) { var e = new VisualElement { pickingMode = PickingMode.Ignore }; var s = e.style; s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h; on.Add(e); return e; }
        var picture = side.Picture(colour, m);
        if (picture != null)
        {
            var warm = Layer(plot);
            warm.style.backgroundImage = new StyleBackground(Background.FromTexture2D(picture));
            warm.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(Length.Percent(100f), Length.Percent(100f)));
        }
        KeyFindings.Paint(Layer(plot), (p, r) => Lines(p, 0f, 0f, w, h, picture == null ? Line : Over), g.Around);      // the pitch's lines over it
        Named(g, ours ? "HEAT MAP" : LastMatchPlan.WherePlayed(zones == null ? "" : Name(zones, !AtHome(zones)), RailFold.On ? g.W - 170f : MathF.Max(g.W - 170f, 230f)));
        Steps(g, colour);
        if (row == null || !side.Done || side.Plan.Thirds() is not { } share) return true;
        row.style.paddingLeft = x; row.style.paddingRight = x;
        bool all = w >= 420f;                                                 // a figure with its words is 110 wide
        for (int i = 0; i < 3; i++)
        {
            var third = new VisualElement { pickingMode = PickingMode.Ignore }; var s = third.style;
            s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.Center; s.flexGrow = 1f; s.flexBasis = 0f;
            row.Add(third);
            KeyFindings.Lbl(third, share[i] + "%", all ? 17f : 15f, Strong, true);
            KeyFindings.Lbl(third, i == 1 ? "middle" : (i == 0 == ours ? "our" : "their") + (all ? " third" : ""), 12.5f, Soft).style.marginLeft = all ? 7f : 4f;
        }
        return true;
    }

    // The five steps of a team's map at the right end of its title, from less to more
    private static void Steps(G g, uint rgb)
    {
        var row = Head(g); if (row == null) return;
        KeyFindings.Lbl(row, "less", 12.5f, Soft).style.marginRight = 7f;
        for (int i = 1; i < TeamHeatPlan.Alphas.Length; i++)
        {
            var step = new VisualElement { pickingMode = PickingMode.Ignore }; var s = step.style;
            var c = Hex(i == TeamHeatPlan.Alphas.Length - 1 ? TeamHeatPlan.Top(rgb) : rgb); c.a = TeamHeatPlan.Alphas[i];
            s.width = 18f; s.height = 9f; s.marginRight = 2f; s.flexShrink = 0f; s.backgroundColor = c;
            row.Add(step);
        }
        KeyFindings.Lbl(row, "more", 12.5f, Soft).style.marginLeft = 5f;
    }

    private static readonly Color Over = new(0x9A / 255f, 0xA7 / 255f, 0xB6 / 255f, 0.55f);

    // ---- how we passed: who passed to whom, at their average places ----
    private static bool Passes(G g)
    {
        if (!Net(g, 12f)) return false;
        Named(g, "PASSING NETWORK"); Caption(g, Attack);
        var row = Under(g);
        if (row == null) return true;
        for (int i = 2; i <= 4; i++)
        {
            int level = i; var line = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = line.style; s.width = 26f; s.height = 12f; s.marginRight = 7f; s.flexShrink = 0f;
            row.Add(line);
            KeyFindings.Paint(line, (p, r) =>
            {
                var c = ClubTint.Ours.Mark; c.a = LastMatchPlan.Strong(level); p.strokeColor = c; p.lineWidth = LastMatchPlan.Thick(level, 12f); p.lineCap = LineCap.Round;
                Ln(p, 4f, 6f, 22f, 6f); p.lineCap = LineCap.Butt;
            }, g.Around);
            KeyFindings.Lbl(row, i == 2 ? "some" : i == 3 ? "many" : "most passes", 12.5f, Soft).style.marginRight = 14f;
        }
        if (g.W >= 400f) KeyFindings.Lbl(row, "Average positions", 12.5f, Soft).style.marginLeft = StyleKeyword.Auto;
        return true;
    }

    // The number FM writes on a player of its map
    private static string Shirt(VisualElement e, int deep = 0)
    {
        if (e == null || deep > 12) return "";
        if (e.TryCast<TextElement>() is { } t && Dump.Plain(t.text ?? "").Trim() is { Length: 1 or 2 } no && int.TryParse(no, out _)) return no;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Shirt(e.hierarchy[i], deep + 1) is { Length: > 0 } s) return s;
        return "";
    }

    // The pitch, a line for each pair, the players over them, their names beside them. FM places its own players in a pitch as large as fits
    // its element, as ours is; one who is switched off in the pop-up is faint, without a name.
    private static bool Net(G g, float radius)
    {
        var e = g.E.TryCast<FMPassMapPanel>(); var pts = e?.m_playerDataPoints; if (pts == null) return false;
        int n = Math.Min(pts.Length, 11), there = 0; var from = new IReadOnlyList<(int, float)>[n]; var at = new Vector2[n]; var seen = new bool[n];
        var box = g.E.layout; float bx = box.x, by = box.y;
        for (int i = 0; i < n; i++)
        {
            var d = pts[i]; if (d == null || d.DataRef == null || d.VisualElement == null) continue;
            var q = d.VisualElement.GetPosition(); if (float.IsNaN(q.x + q.y)) continue;
            at[i] = new Vector2(bx + q.x, by + q.y); seen[i] = d.Visible; from[i] = PassesOf(d); there++;
        }
        if (there == 0) return false;
        for (int i = 1; i < n; i++) if (from[i] != null && from[0] != null && (at[i] - at[0]).sqrMagnitude > 1f) { there = -1; break; }
        if (there > 1) return false;                                          // FM hasn't placed them yet: all in one spot
        float k = MathF.Min(g.W / 105f, g.H / 68f), w = 105f * k, h = 68f * k;
        Apart(at, from, radius, bx + (g.W - w) / 2f, by + (g.H - h) / 2f, w, h);
        var links = LastMatchPlan.Merge(from, g.Kind == "pass" || e.HideRareConnections); var ours = ClubTint.Ours.Mark; var ink = ClubInk.Contrast(ClubTint.Ours.MarkRgb, Olr.Well) >= 4.5 ? Ring : Dot;
        var plot = Plot(g, p =>
        {
            Lying(p, bx + (g.W - w) / 2f, by + (g.H - h) / 2f, w, h);
            p.lineCap = LineCap.Round;
            foreach (var l in links)
            {
                var c = ours; c.a = LastMatchPlan.Strong(l.Level) * (seen[l.A] && seen[l.B] ? 1f : 0.18f);
                p.strokeColor = c; p.lineWidth = LastMatchPlan.Thick(l.Level, radius);
                p.BeginPath(); p.MoveTo(at[l.A]); p.LineTo(at[l.B]); p.Stroke();
            }
            p.lineCap = LineCap.Butt;
            for (int i = 0; i < n; i++)
            {
                if (from[i] == null) continue;
                var c = ours; c.a = seen[i] ? 1f : 0.18f; p.fillColor = c; p.strokeColor = Ground; p.lineWidth = 2f;
                p.BeginPath(); p.Arc(at[i], radius, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Fill(); p.Stroke();
            }
        });
        for (int i = 0; i < n; i++)
        {
            string no = from[i] == null ? "" : g.Shirts[i] ?? "";
            if (no != "") { var l = Put(plot, no, at[i].x, at[i].y, 2f * radius + 10f, 18f, radius + 0.5f, ink, TextAnchor.MiddleCenter, true); if (!seen[i]) l.style.opacity = 0.5f; }
        }
        Names(g, plot, at, seen, links, radius);
        return true;
    }

    private static void Apart(Vector2[] at, IReadOnlyList<(int, float)>[] from, float radius, float l, float t, float w, float h)
    {
        int n = at.Length; float[] x = new float[n], y = new float[n]; var on = new bool[n];
        for (int i = 0; i < n; i++) { x[i] = at[i].x; y[i] = at[i].y; on[i] = from[i] != null; }
        LastMatchPlan.Spread(x, y, on, 2f * radius + 2f, l + radius, t + radius, l + w - radius, t + h - radius);
        for (int i = 0; i < n; i++) if (on[i]) at[i] = new Vector2(x[i], y[i]);
    }

    private static int _nobody;

    // The person in one of FM's records of a player on a map. They are one record further in on a pass map (PlayerMatchData), in the
    // record itself on others (0.20 looked for "Player" in the pass map's own, which hasn't got it, and showed no name)
    internal static TypedValue PersonOf(DynamicReference d, int deep = 0)
    {
        if (d == null || deep > 2) return null;
        var further = new List<DynamicReference>();
        foreach (var kv in d.Cast<Record>())
        {
            var o = kv.Value?.Get(); if (o == null) continue;
            if (o.TryCast<PersonReference>() != null) return Fm.Rewrap(kv.Value);
            if (o.TryCast<DynamicReference>() is { } r) further.Add(r);
        }
        foreach (var r in further) if (PersonOf(r, deep + 1) is { } v) return v;
        return null;
    }

    private static string Said(DynamicReference d) { var s = new List<string>(); foreach (var kv in d.Cast<Record>()) s.Add(Fm.PropName(kv.Key)); return string.Join(" ", s); }

    // Who the players on the map are: asked once for each of FM's records of them
    private static void Players(G g)
    {
        if (g.Who == null && g.E.TryCast<FMPassMapPanel>()?.m_playerDataPoints == null) return;
        g.Ask?.Pump(System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 4000);
        var pts = g.E.TryCast<FMPassMapPanel>()?.m_playerDataPoints; if (pts == null) return;
        int n = Math.Min(pts.Length, 11); bool same = g.Who != null && g.Who.Length == n;
        for (int i = 0; same && i < n; i++) same = g.Who[i].At == (pts[i]?.DataRef?.Pointer ?? IntPtr.Zero);
        if (same) return;
        g.Ask?.End(); g.Ask = new ClubAsk("lastmatch") { Stays = true }; g.Who = new (IntPtr, Named)[n];
        for (int i = 0; i < n; i++)
        {
            var who = new Named(); var d = pts[i]?.DataRef; g.Who[i] = (d?.Pointer ?? IntPtr.Zero, who);
            if (d == null) continue;
            var v = PersonOf(d);
            if (v != null) g.Ask.Named(v, "", who);
            else if (_nobody++ < 2) Out.Line("lastmatch: whose place on the pass map this is can't be told: " + Said(d));
        }
    }

    // Beside each player where it lies over no other and over no name, and across no line if there is such a place (NameSpots; the first
    // test version of 0.21 looked at no lines: "Rodić" lay across a pass). Where a line can't be helped it stops behind the name; in a crowd one may be left out: FM's tooltip has it
    private static void Names(G g, VisualElement plot, Vector2[] at, bool[] seen, List<LastMatchPlan.Link> links, float radius)
    {
        if (g.Who == null) return;
        float mark = 2f * radius + 4f; var lines = new List<NameSpots.Line>();
        foreach (var l in links) if (seen[l.A] && seen[l.B]) lines.Add(new(at[l.A].x, at[l.A].y, at[l.B].x, at[l.B].y, LastMatchPlan.Thick(l.Level, radius)));
        int n = Math.Min(at.Length, g.Who.Length); float[] x = new float[n], y = new float[n], w = new float[n], h = new float[n]; var said = new string[n];
        for (int i = 0; i < n; i++)
        {
            said[i] = seen[i] ? OfferFigures.Surname(g.Who[i].Who?.Name ?? "") : "";
            x[i] = at[i] == default ? -1000f : at[i].x - mark / 2f; y[i] = at[i].y - mark / 2f;
            w[i] = said[i] == "" ? 0f : LastMatchPlan.Wide(said[i], NameSize) + 4f; h[i] = 16f;
        }
        var side = NameSpots.Place(x, y, w, h, g.W, g.E.layout.y + g.H, lines, mark);
        for (int i = 0; i < n; i++)
        {
            if (said[i] == "" || side[i] == NameSpots.None) continue;
            var o = NameSpots.At(side[i], w[i], h[i], mark); float mid = x[i] + o.X + w[i] / 2f, high = y[i] + o.Y + h[i] / 2f;
            var align = side[i] is NameSpots.Right or 4 or 5 or 8 or 9 ? TextAnchor.MiddleLeft : side[i] is NameSpots.Left or 6 or 7 or 10 or 11 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            var l = Put(plot, said[i], align == TextAnchor.MiddleLeft ? x[i] + o.X + 2f : align == TextAnchor.MiddleRight ? x[i] + o.X + w[i] - 2f : mid, high, w[i] + 40f, 18f, NameSize, Strong, align, true);
            l.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = 3f, color = Ground };
            if (NameSpots.Across(x[i] + o.X, y[i] + o.Y, w[i], h[i], lines) <= 0f) continue;
            var plate = l.style; plate.left = x[i] + o.X; plate.width = w[i]; plate.top = y[i] + o.Y; plate.height = h[i]; plate.unityTextAlign = TextAnchor.MiddleCenter; plate.backgroundColor = Behind;
        }
    }

    private const float NameSize = 12.5f;
    private static readonly Color Behind = new(0x17 / 255f, 0x21 / 255f, 0x2C / 255f, 0.88f);      // the pitch's own, over a line

    // ---- what is round a graph: its tile, the room for its sentence, the clubs' names ----
    private static void Around(G g)
    {
        VisualElement up = g.E.hierarchy.parent;
        g.Room ??= up;
        for (int i = 0; up != null && i < 30; up = up.hierarchy.parent, i++)
        {
            if (up.name != "layout-tile-base-container" && up.name != "pass-maps-main-frame") continue;
            g.Tile = up; break;
        }
        if (g.Tile == null) return;
        g.Foot = g.Tile.Q(Prefix + "foot", (string)null);
        g.Fm = g.Tile.Q(Prefix + "says", (string)null)?.TryCast<TextElement>();
        g.Home = g.Tile.Q(Prefix + "home", (string)null)?.TryCast<TextElement>();
        g.Away = g.Tile.Q(Prefix + "away", (string)null)?.TryCast<TextElement>();
        var edge = g.Tile.Q("Border_TIle", (string)null);
        if (edge != null) edge.style.visibility = Visibility.Hidden;
    }

    // FM's shot map is a template of texts with no event of its own: it is looked for on the page of the others
    private static void FindShots(G by, float now)
    {
        foreach (var o in All.Values) if (o.Kind == "shot" && o.E.panel != null) return;
        VisualElement page = by.Tile;
        for (int i = 0; page != null && page.name != "GridLayoutElementContent" && i < 20; i++) page = page.hierarchy.parent;
        var room = page?.Q(Prefix + "shot", (string)null);
        if (room == null || room.hierarchy.childCount == 0) return;
        VisualElement fm = null;
        for (int i = 0; i < room.hierarchy.childCount; i++) if (room.hierarchy[i].name != PlotName) fm = room.hierarchy[i];
        if (fm == null) return;
        var g = new G { Kind = "shot", E = fm, Room = room, Born = now, At = now };
        Hide(g); _add = g;
    }

    // ---- have the figures changed? the bytes FM holds them in, no call for each figure ----
    private static ulong MarkOf(G g)
    {
        ulong m = 1469598103934665603UL;
        switch (g.Kind)
        {
            case "xg": { var c = g.E.TryCast<FMXGMatchStoryChart>(); Bytes(ref m, c.HomeChartData); Bytes(ref m, c.AwayChartData); Mix(ref m, c.m_maxYAxisValue); Mix(ref m, c.m_maxXAxisValue); Mix(ref m, c.ChartSize.x);
                if (g.Match == null || m != g.Base || ++g.Asked >= 6) { g.Asked = 0; g.Base = m; g.Match = TeamHeat.Find(g.E); }
                g.Match?.Goals.Tick(g.Match.Fixture, Time.realtimeSinceStartup);
                if (g.Match?.Goals.Minutes(g.Scored, Name(g, true), Name(g, false)) is { } when) foreach (int n in when) Mix(ref m, (ulong)n);
                break;
            }
            case "mom": { var c = g.E.TryCast<FMMatchMomentumChart>(); Bytes(ref m, c.m_matchMomentumData); foreach (var o in All.Values) if (o.Kind == "xg" && o.E.panel != null) Mix(ref m, o.Drawn ? o.Mark : 0UL); break; }
            case "zones": case "heat":
            {
                foreach (var o in All.Values)
                    if (o.Kind == "zones" && o.E.panel != null && o.E.TryCast<FMActionZonesPanel>() is { } c) { Mix(ref m, (ulong)(c.m_homeDataRef?.Pointer ?? IntPtr.Zero)); Mix(ref m, (ulong)(c.m_awayDataRef?.Pointer ?? IntPtr.Zero)); }
                if (g.Kind == "heat") Mix(ref m, (ulong)(g.E.TryCast<FMHeatMap>()?.m_gridData?.Pointer ?? IntPtr.Zero));      // another match on the page
                // another match, or none yet: which one it is, looked at now and then as well
                if (g.Match == null || m != g.Base || ++g.Asked >= 6) { g.Asked = 0; g.Base = m; g.Match = TeamHeat.Find(g.E); }
                bool atHome = OursHome(); if (g.Match != null) g.Match.OursHome = atHome;       // the names may come after the match
                Mix(ref m, atHome ? 1UL : 0UL); foreach (var o in All.Values) if (o.Kind == "zones" && o.E.panel != null) { Mix(ref m, o.Home?.text); Mix(ref m, o.Away?.text); }
                Mix(ref m, (ulong)(g.Match?.Key ?? 0)); Mix(ref m, (ulong)(g.Match?.Version ?? 0));
                break;
            }
            case "shot": foreach (var t in CellTexts(g)) Mix(ref m, t); break;
            // FM moves the players into place after its own drawing, and doesn't draw again: the lines ended where the players had stood
            case "pass": case "passpop":
            {
                var pts = g.E.TryCast<FMPassMapPanel>()?.m_playerDataPoints;
                for (int i = 0; pts != null && i < pts.Length && i < 11; i++)
                {
                    var d = pts[i]; if (d == null || d.VisualElement == null) continue;
                    var at = d.VisualElement.GetPosition(); Mix(ref m, at.x); Mix(ref m, at.y); Mix(ref m, d.Visible ? 1UL : 0UL); Mix(ref m, (ulong)(d.Passes?.Pointer ?? IntPtr.Zero));
                    if (g.Who != null && i < g.Who.Length) Mix(ref m, g.Who[i].Who.Name);
                    if (g.Looks < 24 || g.Looks % 8 == 1) g.Shirts[i] = Shirt(d.VisualElement.m_element);      // written a little after the players come
                    Mix(ref m, g.Shirts[i]);
                }
                return m;
            }
            default: return m;                                               // FM draws these again by itself
        }
        if (g.Home != null) Mix(ref m, g.Home.text);
        if (g.Away != null) Mix(ref m, g.Away.text);
        return m;
    }

    private static void Mix(ref ulong m, ulong v) { m = (m ^ v) * 1099511628211UL; }
    private static void Mix(ref ulong m, float v) => Mix(ref m, (ulong)BitConverter.SingleToUInt32Bits(v));
    private static void Mix(ref ulong m, string s) { if (s != null) foreach (char c in s) Mix(ref m, (ulong)c); Mix(ref m, 7UL); }

    private static unsafe void Bytes<T>(ref ulong m, Il2CppSystem.Collections.Generic.List<T> list) where T : Il2CppSystem.ValueType
    {
        if (list == null) { Mix(ref m, 3UL); return; }
        var a = list._items; int n = list._size;
        Mix(ref m, (ulong)n);
        if (a == null || n <= 0 || n > a.Length) return;
        uint align = 0; int size = IL2CPP.il2cpp_class_value_size(Il2CppClassPointerStore<T>.NativeClassPtr, ref align);
        byte* at = (byte*)a.Pointer + 4 * IntPtr.Size;                        // past the array's own head
        for (int i = 0, all = n * size; i + 4 <= all; i += 4) Mix(ref m, (ulong)*(uint*)(at + i));
        GC.KeepAlive(a);
    }

    // ---- the words under a graph ----
    private static string Words(G g, float w)
    {
        if (g.Foot == null) return "";
        if (g.Kind == "passpop") return LastMatchPlan.Eleven(Dump.Plain(g.Fm?.text ?? ""));
        if (g.Kind is "zones" or "heat" && g.Match is { Given: false } team && team.Of(g.Kind == "heat" == team.OursHome) is var side && !(side.Done && !side.Any))
            return side.Done ? side.Plan.Says() : "";
        if (g.Kind == "zones") return "Share of play in each third";
        if (g.Kind == "heat") return "";
        string all = g.Fm == null ? "" : Dump.Plain(g.Fm.text ?? "");
        return LastMatchPlan.Sentence(all, w > 600f ? 170 : (int)(w * (g.Foot.layout.height > 50f ? 3f : 2f) / (RailFold.On && g.Foot.layout.height > 50f ? 8.7f : 7.4f)), g.Kind == "pass" ? 2 : 0);
    }

    private static void Say(G g, string words)
    {
        if (g.Foot == null) return;
        if (g.Say == null)
        {
            g.Say = KeyFindings.Lbl(g.Foot, "", 13.5f, Text);
            g.Say.name = SayName;
            var s = g.Say.style; s.whiteSpace = WhiteSpace.Normal; s.unityTextAlign = TextAnchor.UpperLeft; s.position = Position.Absolute; s.left = 0f; s.right = 0f; s.top = 0f;
            if (g.Fm != null) g.Fm.style.opacity = 0f;                        // FM's whole text is what ours is taken from
        }
        g.Say.text = words;
    }

    // At the right end of the tile's title, where the graph under it ends
    private static VisualElement Head(G g)
    {
        var frame = g.Tile?.Q("title area frame", (string)null);
        if (frame == null) return null;
        frame.Q(CapName, (string)null)?.RemoveFromHierarchy();
        var row = new VisualElement { name = CapName, pickingMode = PickingMode.Ignore };
        var s = row.style; s.position = Position.Absolute; s.right = 14f; s.top = 0f; s.bottom = 0f; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
        frame.hierarchy.Add(row);
        return row;
    }

    private static void Caption(G g, string words) { var row = Head(g); if (row != null) KeyFindings.Lbl(row, words, 12.5f, Soft); }

    private static void Key(G g, bool home)
    {
        var row = Head(g); if (row == null) return;
        for (int i = 0; i < 2; i++)
        {
            var dot = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = dot.style; s.width = 10f; s.height = 10f; s.marginRight = 6f; s.marginLeft = i == 0 ? 0f : 16f; s.backgroundColor = i == 0 ? Ours : Theirs; s.flexShrink = 0f;
            KeyFindings.Radius(dot, 6);
            row.Add(dot);
            KeyFindings.Lbl(row, Name(g, i == 0 == home), 12.5f, Soft);
        }
    }

    private static Color Ours => ClubTint.Ours.Mark;
    private static Color Theirs => Hex(LastMatchPlan.Other(ClubTint.Ours.MarkRgb));
    // of the match on the page, by the names in the action zones' tile
    private static bool OursHome() { foreach (var o in All.Values) if (o.Kind == "zones" && o.E.panel != null) return AtHome(o); return true; }
    private static string Name(G g, bool home) => Dump.Plain((home ? g.Home : g.Away)?.text ?? "");
    private static bool AtHome(G g) => LastMatchPlan.AtHome(Name(g, true), Name(g, false), KeyFindings.Team);

    // ---- Outlier's drawing under FM's element ----
    private static VisualElement Plot(G g, Action<Painter2D> draw)
    {
        g.Draw = draw;
        if (g.Plot == null || g.Plot.hierarchy.parent == null)
        {
            for (int i = g.Room.hierarchy.childCount - 1; i >= 0; i--) if (g.Room.hierarchy[i].name == PlotName) g.Room.hierarchy[i].RemoveFromHierarchy();
            var plot = new VisualElement { name = PlotName, pickingMode = PickingMode.Ignore };
            var s = plot.style; s.position = Position.Absolute; s.left = 0f; s.top = 0f; s.right = 0f; s.bottom = 0f; s.overflow = Overflow.Hidden;
            g.Room.hierarchy.Insert(0, plot);
            g.Plot = plot; g.Keep.Clear();
            KeyFindings.Paint(plot, (p, r) => g.Draw?.Invoke(p), g.Keep);
        }
        else g.Plot.Clear();
        g.Plot.MarkDirtyRepaint();
        return g.Plot;
    }

    private static Label Put(VisualElement on, string s, float x, float y, float w, float h, float size, Color c, TextAnchor align, bool bold = false)
    {
        var l = KeyFindings.Lbl(on, s, size, c, bold);
        var t = l.style; t.position = Position.Absolute; t.left = align is TextAnchor.MiddleRight ? x - w : align is TextAnchor.MiddleCenter ? x - w / 2f : x;
        t.top = y - h / 2f; t.width = w; t.height = h; t.unityTextAlign = align; t.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    private static void Ln(Painter2D p, float x0, float y0, float x1, float y1) { p.BeginPath(); p.MoveTo(new Vector2(x0, y0)); p.LineTo(new Vector2(x1, y1)); p.Stroke(); }

    private static void Fill(Painter2D p, float x, float y, float w, float h, Color c)
    {
        if (w <= 0f || h <= 0f) return;
        p.fillColor = c; p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h)); p.ClosePath(); p.Fill();
    }

    private static void Edge(Painter2D p, float x, float y, float w, float h)
    {
        p.BeginPath(); p.MoveTo(new Vector2(x, y)); p.LineTo(new Vector2(x + w, y)); p.LineTo(new Vector2(x + w, y + h)); p.LineTo(new Vector2(x, y + h)); p.ClosePath(); p.Stroke();
    }

    private static void GoalDot(Painter2D p, float x, float y, Color ring)
    {
        p.fillColor = Dot; p.strokeColor = ring; p.lineWidth = 3f;
        p.BeginPath(); p.Arc(new Vector2(x, y), 5.5f, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Fill(); p.Stroke();
    }

    // ---- xG story ----
    internal static List<(float X, float Y, bool Goal)> Series(Il2CppSystem.Collections.Generic.List<FMXGMatchStoryChart.DataPoint> list)
    {
        var to = new List<(float, float, bool)>();
        var a = list?._items; int n = list?._size ?? 0;
        for (int i = 0; a != null && i < n && i < a.Length; i++) { var d = a[i]; to.Add((d.XPosition, d.YPosition, d.ScoreChanged)); }
        return to;
    }

    private static bool Story(G g)
    {
        var c = g.E.TryCast<FMXGMatchStoryChart>(); if (c == null) return false;
        var h = Series(c.HomeChartData); var a = Series(c.AwayChartData);
        float maxX = c.m_maxXAxisValue, maxY = c.m_maxYAxisValue; var o = c.Origin; var size = c.ChartSize;
        if (h.Count == 0 && a.Count == 0 || !(maxX > 1f) || !(maxY > 0f) || !(size.x > 50f) || !(size.y > 30f)) return false;
        bool home = AtHome(g); var us = home ? h : a; var them = home ? a : h; Color ours = Ours, theirs = Theirs;
        // the goals' minutes from FM's list; the line and all its steps go with them
        var at = new List<float>(); foreach (var s in new[] { h, a }) foreach (var d in s) if (d.Goal) at.Add(d.X * maxX);
        at.Sort(); g.Scored = at; g.End = maxX;
        var when = g.Match?.Goals.Minutes(at, Name(g, true), Name(g, false)); g.When = when;
        if (when == null && at.Count > 0 && Time.realtimeSinceStartup - g.Born < Patient) return false;
        float end = maxX;
        g.Goals = new(); foreach (var (s, homes) in new[] { (h, true), (a, false) }) foreach (var d in s) if (d.Goal) g.Goals.Add((d.X * end, when == null ? -1 : when[Math.Max(0, at.IndexOf(d.X * end))], homes));
        if (when != null && at.Count > 0)
        {
            maxX = MathF.Max(90f, LastMatchPlan.Clock(end, at, when));
            foreach (var s in new[] { h, a }) for (int i = 0; i < s.Count; i++) s[i] = (LastMatchPlan.Clock(s[i].X * end, at, when) / maxX, s[i].Y, s[i].Goal);
        }
        float till = when != null && at.Count > 0 ? LastMatchPlan.Clock(end, at, when) / maxX : 1f;      // both lines to the whistle, not to a side's last shot
        foreach (var s in new[] { h, a }) if (s.Count > 0 && s[^1].X < till) s.Add((till, s[^1].Y, false));
        if (at.Count > 0)
        {
            string line = $"lastmatch: goals at {string.Join(", ", at.ConvertAll(q => q.ToString("0")))} of {end:0} on FM's xG chart, minutes {(when == null ? "not known" : string.Join(", ", when))} ({g.Match?.Goals.From ?? "no match"})";
            if (line != g.Line && _goalNotes++ < 24) Out.Line(line);
            g.Line = line;
        }
        float x0 = o.x, y0 = o.y, w = size.x, high = size.y; float X(float f) => x0 + f * w; float Y(float f) => y0 - f * high;
        var goals = new List<LastMatchPlan.Goal>();
        foreach (var (s, mine) in new[] { (us, true), (them, false) })
            foreach (var d in s) if (d.Goal) { goals.Add(new(X(d.X), Y(d.Y), when == null ? -1 : (int)MathF.Round(d.X * maxX), mine)); }
        goals.Sort((p, q) => p.X.CompareTo(q.X));
        float step = LastMatchPlan.Step(maxY); var rules = new List<float>();
        for (float v = 0f; v <= maxY + 0.001f; v += step) rules.Add(v);
        float half = X(MathF.Min(1f, 45f / maxX)), top = y0 - high;
        var plot = Plot(g, p =>
        {
            p.lineWidth = 1f;
            foreach (float v in rules) { p.strokeColor = v == 0f ? Line : Rule; Ln(p, x0, Y(v / maxY), x0 + w, Y(v / maxY)); }
            p.strokeColor = Line; KeyFindings.Dashed(p, new Vector2(half, top), new Vector2(half, y0));
            var wash = ours; wash.a = 0.10f;
            Steps(p, us, X, Y, y0, wash, true);
            p.strokeColor = theirs; p.lineWidth = 2f; Steps(p, them, X, Y, y0, default, false);
            p.strokeColor = ours; p.lineWidth = 2.6f; Steps(p, us, X, Y, y0, default, false);
            foreach (var q in goals) GoalDot(p, q.X, q.Y, q.Ours ? ours : theirs);
        });
        foreach (float v in rules) Put(plot, v.ToString(step < 0.5f ? "0.00" : "0.0", System.Globalization.CultureInfo.InvariantCulture), x0 - 8f, Y(v / maxY), 34f, 16f, 12f, Soft, TextAnchor.MiddleRight);
        foreach (int m in LastMatchPlan.Minutes(maxX)) Put(plot, m == 45 ? "Half time" : m + "'", m == 45 ? half : X(m / maxX), y0 + 14f, 80f, 16f, 12f, Soft, TextAnchor.MiddleCenter);
        var lines = new List<(float L, float T, float R, float B)>();        // a goal's name lies over neither line
        foreach (var s in new[] { us, them }) for (int i = 1; i < s.Count; i++)
        {
            float a0 = X(s[i - 1].X), a1 = X(s[i].X), b0 = Y(s[i - 1].Y), b1 = Y(s[i].Y);
            lines.Add((a0, b0 - 2f, a1, b0 + 2f)); lines.Add((a1 - 2f, MathF.Min(b0, b1), a1 + 2f, MathF.Max(b0, b1)));
        }
        foreach (var t in LastMatchPlan.Tags(goals, x0, x0 + w, top - 8f, y0, lines)) Put(plot, t.Text, t.X, t.Y + LastMatchPlan.TagH / 2f, 60f, LastMatchPlan.TagH, 12f, Strong, t.Ends ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true);
        float la = us.Count > 0 ? us[^1].Y : 0f, lb = them.Count > 0 ? them[^1].Y : 0f;
        var (ya, yb) = LastMatchPlan.Apart(Y(la), Y(lb), 34f, 17f, g.H - 17f);
        End(plot, x0 + w + 12f, ya, la * maxY, Name(g, home), ours); End(plot, x0 + w + 12f, yb, lb * maxY, Name(g, !home), theirs);
        Named(g, "EXPECTED GOALS (XG)"); Caption(g, "Cumulative xG by minute");
        Divide(g);
        return true;
    }

    // One soft line across the page between its two rows, hung from the first tile's place
    private static void Divide(G g)
    {
        const string name = "olr-lm-divide";
        VisualElement at = g.Tile;
        for (int i = 0; at != null && at.hierarchy.parent?.name != "GridLayoutElementContent" && i < 20; i++) at = at.hierarchy.parent;
        var page = at?.hierarchy.parent; if (page == null) return;
        float w = page.layout.width; if (!(w > 100f)) return;
        VisualElement line = null;
        for (int i = 0; i < at.hierarchy.childCount; i++) if (at.hierarchy[i].name == name) line = at.hierarchy[i];
        if (line == null)
        {
            line = new VisualElement { name = name, pickingMode = PickingMode.Ignore };
            var s = line.style; s.position = Position.Absolute; s.left = 0f; s.bottom = -8f; s.height = 1f; s.backgroundColor = Hex(Olr.Rule);
            at.hierarchy.Add(line);
        }
        line.style.width = w;
    }

    private static void End(VisualElement plot, float x, float y, float xg, string who, Color c)
    {
        Put(plot, xg.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture), x, y, 52f, 26f, 20f, c, TextAnchor.MiddleLeft, true);
        var l = Put(plot, who, x + 58f, y, MathF.Max(104f, plot.parent.layout.width - x - 58f), 34f, 13f, Strong, TextAnchor.MiddleLeft); l.style.whiteSpace = WhiteSpace.Normal;
    }

    private static void Steps(Painter2D p, List<(float X, float Y, bool Goal)> s, Func<float, float> x, Func<float, float> y, float zero, Color wash, bool fill)
    {
        if (s.Count == 0) return;
        p.BeginPath();
        if (fill) { p.MoveTo(new Vector2(x(s[0].X), zero)); p.LineTo(new Vector2(x(s[0].X), y(s[0].Y))); } else p.MoveTo(new Vector2(x(s[0].X), y(s[0].Y)));
        for (int i = 1; i < s.Count; i++) { p.LineTo(new Vector2(x(s[i].X), y(s[i - 1].Y))); p.LineTo(new Vector2(x(s[i].X), y(s[i].Y))); }
        if (!fill) { p.Stroke(); return; }
        p.LineTo(new Vector2(x(s[^1].X), zero)); p.ClosePath(); p.fillColor = wash; p.Fill();
    }

    // ---- momentum ----
    private static bool Momentum(G g)
    {
        var c = g.E.TryCast<FMMatchMomentumChart>(); if (c == null) return false;
        var list = c.m_matchMomentumData; var a = list?._items; int n = list?._size ?? 0;
        if (a == null || n == 0) return false;
        bool home = AtHome(g); int all = Math.Max(18, n); var v = new float[all]; var scored = new List<(int Bar, bool Mine)>();
        for (int i = 0; i < n && i < a.Length; i++)
        {
            var d = a[i]; v[i] = home ? d.MomentumValue : -d.MomentumValue;
            if (d._HomeGoals_k__BackingField > 0) scored.Add((i, home)); if (d._AwayGoals_k__BackingField > 0) scored.Add((i, !home));
        }
        float w = g.W, h = g.H; Color ours = Ours, theirs = Theirs; float length = LastMatchPlan.Length(all);
        List<(float At, int Minute, bool Home)> known = null; G story = null;
        foreach (var o in All.Values) if (o.Kind == "xg" && o.E.panel != null)
        {
            if (!o.Drawn && scored.Count > 0 && Time.realtimeSinceStartup - g.Born < Patient + 0.2f) return false;      // drawn once, with them
            if (o.Goals != null && o.Drawn && o.End > 60f) { known = o.Goals; length = o.End; story = o; }
        }
        // each goal at its own minute, ours over the bars and theirs under them; without the xG story's minutes, over its bar
        var goals = new List<(float X, bool Mine, string Text)>();
        if (known != null) foreach (var k in known) goals.Add((MathF.Min(w * k.At / length, w - 8f), k.Home == home, k.Minute < 0 ? "Goal" : "Goal " + k.Minute + "'"));
        else foreach (var (bar, mine) in scored) goals.Add((w * (bar + 0.5f) / all, mine, "Goal"));
        var (bars, zero, dots) = LastMatchPlan.Momentum(v, goals, w, h);
        float half = w * LastMatchPlan.Half(all, length);
        var plot = Plot(g, p =>
        {
            p.strokeColor = Line; p.lineWidth = 1f; Ln(p, 0f, zero, w, zero);
            foreach (var b in bars) Round(p, b, b.Ours ? ours : theirs);
            p.strokeColor = Line; p.lineWidth = 1f; KeyFindings.Dashed(p, new Vector2(half, 4f), new Vector2(half, h - LastMatchPlan.Foot));
            foreach (var d in dots) GoalDot(p, d.X, d.Y, d.Ours ? ours : theirs);
        });
        for (int m = 0; m <= length; m += 15)
        {
            float to = story == null ? m : LastMatchPlan.Chart(m, story.Scored, story.When); if (to > length + 0.5f) break;      // the clock's minutes on FM's bars
            bool end = w * to / length > w - 14f;
            Put(plot, m == 45 ? "Half time" : m + "'", m == 0 ? 2f : end ? w : m == 45 ? half : w * to / length, h - 9f, 80f, 16f, 12f, Soft, m == 0 ? TextAnchor.MiddleLeft : end ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
        }
        foreach (var d in dots)
        {
            Put(plot, d.Text, d.Ends ? d.X - 11f : d.X + 11f, d.Y, 110f, 16f, 12f, Strong, d.Ends ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, true);
        }
        Named(g, "MOMENTUM"); Key(g, home);
        return true;
    }

    private static void Round(Painter2D p, LastMatchPlan.Bar b, Color c)
    {
        if (b.H <= 0f || b.W <= 0f) return;
        float r = MathF.Min(2f, b.H / 2f), x1 = b.X + b.W, y1 = b.Y + b.H;
        p.fillColor = c; p.BeginPath();
        if (b.Ours) { p.MoveTo(new Vector2(b.X, y1)); p.LineTo(new Vector2(b.X, b.Y + r)); p.LineTo(new Vector2(b.X + r, b.Y)); p.LineTo(new Vector2(x1 - r, b.Y)); p.LineTo(new Vector2(x1, b.Y + r)); p.LineTo(new Vector2(x1, y1)); }
        else { p.MoveTo(new Vector2(b.X, b.Y)); p.LineTo(new Vector2(x1, b.Y)); p.LineTo(new Vector2(x1, y1 - r)); p.LineTo(new Vector2(x1 - r, y1)); p.LineTo(new Vector2(b.X + r, y1)); p.LineTo(new Vector2(b.X, y1 - r)); }
        p.ClosePath(); p.Fill();
    }

    // ---- action zones ----
    private static readonly uint[] ThirdIds = { 0x74546B37, 0x45535149, 0x31373249 };   // a side's own third, the middle, its last third

    internal static int[] ThirdsOf(DynamicReference d)
    {
        if (d == null) return null;
        var got = new int[3]; int n = 0;
        foreach (var kv in d.Cast<Record>()) for (int i = 0; i < 3; i++) if (kv.Key == ThirdIds[i] && Fm.Num(kv.Value) is { } v) { got[i] = (int)Math.Round(v); n++; }
        return n == 3 ? got : null;
    }

    private static bool Zones(G g)
    {
        var c = g.E.TryCast<FMActionZonesPanel>(); if (c == null) return false;
        var h = ThirdsOf(c.m_homeDataRef); var a = ThirdsOf(c.m_awayDataRef);
        if (h == null || a == null) return false;
        bool home = AtHome(g); var t = LastMatchPlan.Thirds(home ? h : a, home ? a : h);
        // the pitch in its own shape, in the middle of the room, as the maps beside it
        float k = MathF.Min(g.W / 105f, g.H / 68f), w = 105f * k, high = 68f * k, x0 = (g.W - w) / 2f, y0 = (g.H - high) / 2f, u = w / 3f;
        int most = 1; foreach (var z in t) most = Math.Max(most, Math.Max(z.Ours, z.Theirs));
        float m = (high - 62f) / most, bar = MathF.Min(34f, u * 0.3f); Color ours = Ours, theirs = Theirs; theirs.a = 0.75f; ours.a = 0.92f;
        var plot = Plot(g, p =>
        {
            Lying(p, x0, y0, w, high);
            p.strokeColor = Hex(Olr.Mute); p.lineWidth = 1f;
            for (int i = 1; i < 3; i++) KeyFindings.Dashed(p, new Vector2(x0 + i * u, y0), new Vector2(x0 + i * u, y0 + high));
            for (int i = 0; i < 3; i++)
            {
                float mid = x0 + i * u + u / 2f, foot = y0 + high;
                Fill(p, mid - 5f - bar, foot - t[i].Ours * m, bar, t[i].Ours * m, ours); Fill(p, mid + 5f, foot - t[i].Theirs * m, bar, t[i].Theirs * m, theirs);
            }
        });
        for (int i = 0; i < 3; i++)
        {
            float mid = x0 + i * u + u / 2f, foot = y0 + high;
            Put(plot, t[i].Name, mid, y0 + 16f, u, 18f, 12f, Text, TextAnchor.MiddleCenter);
            Put(plot, t[i].Ours + "%", mid - 5f - bar / 2f, foot - t[i].Ours * m - 11f, 50f, 18f, 14f, Strong, TextAnchor.MiddleCenter, true);
            Put(plot, t[i].Theirs + "%", mid + 5f + bar / 2f, foot - t[i].Theirs * m - 11f, 50f, 18f, 14f, Strong, TextAnchor.MiddleCenter, true);
        }
        Named(g, ""); Under(g); Key(g, home);
        return true;
    }

    // A pitch lying down
    private static void Lying(Painter2D p, float x, float y, float w, float h) { Fill(p, x, y, w, h, Ground); Lines(p, x, y, w, h, Line); }

    private static void Lines(Painter2D p, float x, float y, float w, float h, Color c0)
    {
        p.strokeColor = c0; p.lineWidth = 1.2f;
        float k = w / 105f, v = h / 68f, c = y + h / 2f;
        Edge(p, x + 0.6f, y + 0.6f, w - 1.2f, h - 1.2f); Ln(p, x + w / 2f, y, x + w / 2f, y + h);
        p.BeginPath(); p.Arc(new Vector2(x + w / 2f, c), 9.15f * k, Angle.Degrees(0), Angle.Degrees(360)); p.ClosePath(); p.Stroke();
        float turn = MathF.Acos(5.5f / 9.15f) * 180f / MathF.PI;
        for (int s = 0; s < 2; s++)
        {
            bool r = s == 1; float bx = r ? x + w - 16.5f * k : x, ex = r ? x + w - 5.5f * k : x;
            Edge(p, bx, c - 20.16f * v, 16.5f * k, 40.32f * v); Edge(p, ex, c - 9.16f * v, 5.5f * k, 18.32f * v);
            p.BeginPath(); p.Arc(new Vector2(r ? x + w - 11f * k : x + 11f * k, c), 9.15f * k, Angle.Degrees(r ? 180f - turn : -turn), Angle.Degrees(r ? 180f + turn : turn)); p.Stroke();
        }
    }

    // ---- shot map ----
    private static IEnumerable<string> CellTexts(G g)
    {
        g.Cells ??= Find(g);
        foreach (var e in g.Cells) yield return e == null ? "" : e.TryCast<TextElement>()?.text ?? "";
    }

    // FM's thirteen zones, two texts each: shots, xG
    private static VisualElement[] Find(G g)
    {
        var to = new VisualElement[26];
        for (int i = 0; i < 13; i++)
        {
            var z = g.E.Q("data_display-graph-shotmap-data-" + i, (string)null); if (z == null) continue;
            to[i * 2] = z.Q("SubjectStatValue", (string)null); to[i * 2 + 1] = z.Q("XgValue", (string)null);
        }
        return to;
    }

    private static bool Shots(G g)
    {
        var texts = new List<string>(CellTexts(g)); var shots = new float?[13]; var xg = new float?[13]; int any = 0, read = 0; float most = 0f;
        for (int i = 0; i < 13; i++)
        {
            string s = Dump.Plain(texts[i * 2]); if (s != "") read++;
            shots[i] = LastMatchPlan.Number(s); xg[i] = LastMatchPlan.Number(Dump.Plain(texts[i * 2 + 1]));
            if (shots[i] is > 0f) { any++; most = MathF.Max(most, xg[i] ?? 0f); }
        }
        if (read == 0) { g.Cells = null; return false; }                      // FM's texts aren't written yet
        // as high as the pitches beside it, which keep a pitch's shape
        float h = MathF.Min(g.H, g.W / 105f * 68f), y0 = (g.H - h) / 2f, k = g.W / LastMatchPlan.Across, v = h / LastMatchPlan.Deep, c = g.W / 2f, w = g.W; var ours = Ours;
        var plot = Plot(g, p =>
        {
            Fill(p, 0f, y0, w, h, Ground);
            for (int i = 0; i < 13; i++)
            {
                if (!(shots[i] > 0f)) continue;
                var z = LastMatchPlan.Cells[i]; ours.a = LastMatchPlan.Tint(xg[i] ?? 0f, most); Fill(p, z.X * k + 1f, y0 + z.Y * v + 1f, z.W * k - 2f, z.H * v - 2f, ours);
            }
            p.strokeColor = Line; p.lineWidth = 1.2f;
            Edge(p, 0.6f, y0 + 0.6f, w - 1.2f, h - 1.2f); Edge(p, c - 20.16f * k, y0 + 0.6f, 40.32f * k, 16.5f * v); Edge(p, c - 9.16f * k, y0 + 0.6f, 18.32f * k, 5.5f * v);
            p.strokeColor = Hex(Olr.Text); p.lineWidth = 3f; Ln(p, c - 3.66f * k, y0 + 1.5f, c + 3.66f * k, y0 + 1.5f);
        });
        for (int i = 0; i < 13; i++)
        {
            if (!(shots[i] > 0f)) continue;
            var z = LastMatchPlan.Cells[i]; float x = (z.X + z.W / 2f) * k, y = y0 + (z.Y + z.H / 2f) * v, tall = z.H * v; bool one = tall < 48f;       // the goal line's areas: one line, two touched the goal
            string n = shots[i].Value.ToString("0"), q = xg[i] is { } f ? f.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " xG" : "";
            if (one) { Put(plot, LastMatchPlan.InCell(i == 12 ? "Long range: " : "", n, q, RailFold.On ? z.W * k - 6f : 0f), x, y + 1f, z.W * k, 18f, 12f, Strong, TextAnchor.MiddleCenter, true); continue; }
            Put(plot, n, x, y - 8f, z.W * k, 24f, 19f, Dot, TextAnchor.MiddleCenter, true);
            Put(plot, q, x, y + 11f, z.W * k, 16f, 12f, Strong, TextAnchor.MiddleCenter);
        }
        if (any == 0) Put(plot, "No shots", c, h / 2f, w, 20f, 14f, Soft, TextAnchor.MiddleCenter);
        Named(g, "SHOT MAP"); Caption(g, "Their goal at the top");
        var under = Under(g); if (under != null && most > 0f) KeyFindings.Lbl(under, "Shots by area. Brighter: higher xG", 12.5f, Soft);
        return true;
    }

    // ---- the Pass Map pop-up: FM's pitch, table and buttons, the rest round them ----
    private static bool PassPop(G g)
    {
        if (g.Foot == null || !Net(g, 15f)) return false;
        g.Around.Clear();
        var old = g.Foot.Q(KeyName, (string)null); old?.RemoveFromHierarchy();
        var row = new VisualElement { name = KeyName, pickingMode = PickingMode.Ignore };
        var s = row.style; s.position = Position.Absolute; s.right = 0f; s.top = 0f; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
        g.Foot.hierarchy.Add(row);
        KeyFindings.Lbl(row, "Passes: few", 12.5f, Soft);
        var lines = new VisualElement { pickingMode = PickingMode.Ignore };
        var l = lines.style; l.width = 130f; l.height = 12f; l.marginLeft = 8f; l.marginRight = 8f; l.flexShrink = 0f;
        row.Add(lines);
        KeyFindings.Paint(lines, (p, r) =>
        {
            var c = ClubTint.Ours.Mark; p.lineCap = LineCap.Round;
            for (int i = 0; i < 4; i++) { c.a = LastMatchPlan.Strong(i + 1); p.strokeColor = c; p.lineWidth = LastMatchPlan.Thick(i + 1, 15f); Ln(p, 6f + i * 33f, 6f, 24f + i * 33f, 6f); }
            p.lineCap = LineCap.Butt;
        }, g.Around);
        KeyFindings.Lbl(row, "many", 12.5f, Soft);
        return true;
    }

    private const string KeyName = "olr-lm-key", TitleName = "olr-lm-title", ShownName = "olr-lm-shown";

    // The title and the match in the pop-up's own bar; the table without its heads and faces; the buttons as words. FM fills the
    // table and the match after the pitch: looked at with the graph, and nothing is done twice
    private static void PopParts(G g)
    {
        if (g.Tile == null) return;
        var bar = g.Tile.Q(Prefix + "bar", (string)null); var list = g.Tile.Q(Prefix + "list", (string)null);
        string line = bar == null ? "" : Dump.Plain(Last(bar)?.text ?? "");
        if (bar != null && (g.Line == null || line != g.Line)) { g.Line = line; Title(g.Tile, bar, "Pass map", WithScore(line)); }
        if (g.Faces == 0) SetPiecePage.Wrap(g.Tile.Q("AnalystRemapper", (string)null));
        if (list == null) return;
        if (list.Q(ShownName, (string)null) == null)
        {
            var head = KeyFindings.Lbl(list, "Players shown", 14f, Strong, true); head.name = ShownName; head.style.height = 26f; head.style.flexShrink = 0f;
            head.RemoveFromHierarchy(); list.hierarchy.Insert(0, head);
            var both = list.Q(Prefix + "both", (string)null);
            for (int i = 0; both != null && i < both.hierarchy.childCount; i++) Plainly(both.hierarchy[i].Q("button-secondary", (string)null) ?? both.hierarchy[i], i == 0);
        }
        var table = g.Table ??= Table(list);
        if (table?.m_headerArea != null && table.m_headerArea.resolvedStyle.display != DisplayStyle.None) table.m_headerArea.style.display = DisplayStyle.None;
        if (g.Faces >= 11) return;
        g.Faces = 0;
        var pics = UQueryExtensions.Query(list, "PersonPicture", (string)null).ToList();
        for (int i = 0; i < pics.Count; i++)
        {
            // with the round plate FM puts behind a face, which stayed as a grey circle (0.21's first test version), and its place
            VisualElement all = pics[i];
            for (int k = 0; k < 2 && all.hierarchy.parent is { } up && up.hierarchy.childCount == 1 && up.name is null or ""; k++) all = up;
            all.style.display = DisplayStyle.None; g.Faces++;
        }
    }

    private static StreamedTable Table(VisualElement list)
    {
        var holder = list.Q("PlayerTable", (string)null);
        for (int i = 0; holder != null && i < holder.hierarchy.childCount; i++) if (holder.hierarchy[i].TryCast<StreamedTable>() is { } t) return t;
        return null;
    }

    private static void Plainly(VisualElement button, bool first)
    {
        var s = button.style; s.backgroundColor = new Color(0f, 0f, 0f, 0f); s.paddingLeft = 0f; s.paddingRight = 12f; s.paddingTop = 0f; s.paddingBottom = 0f; s.minWidth = 0f; s.height = 22f;
        s.borderTopWidth = 0f; s.borderBottomWidth = 0f; s.borderLeftWidth = 0f; s.borderRightWidth = 0f;
        var colour = first ? Hex(Olr.Accent) : Soft; s.color = colour;
        var t = Last(button); if (t != null) t.style.color = colour;
    }

    // the last text under an element
    internal static TextElement Last(VisualElement e)
    {
        for (int i = e.hierarchy.childCount - 1; i >= 0; i--)
        {
            var c = e.hierarchy[i]; var t = Last(c) ?? c.TryCast<TextElement>();
            if (t != null) return t;
        }
        return null;
    }

    // In the bar FM leaves empty over the pop-up; without that bar FM's own lines stay where they are
    internal static bool Title(VisualElement inside, VisualElement fm, string title, string rest)
    {
        VisualElement up = inside;
        for (int i = 0; up != null && up.name != "CardController" && i < 40; i++) up = up.hierarchy.parent;
        var bar = up?.name == "CardController" ? up.Q("TitleHeader", (string)null) : null;
        if (bar == null) return false;
        var row = bar.Q(TitleName, (string)null);
        if (row == null)
        {
            row = new VisualElement { name = TitleName, pickingMode = PickingMode.Ignore };
            var s = row.style; s.position = Position.Absolute; s.left = 20f; s.top = 0f; s.bottom = 0f; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center;
            bar.hierarchy.Add(row);
            KeyFindings.Lbl(row, title, 20f, Strong, true);
            var r = KeyFindings.Lbl(row, rest, 14f, Soft); r.style.marginLeft = 14f; r.style.marginTop = 3f;
        }
        else if (row.hierarchy[0].TryCast<Label>() is { } first && first.text != title) first.text = title;
        row.style.display = DisplayStyle.Flex; Lower(row, true);
        Titles.RemoveAll(t => t.Row.Pointer == row.Pointer); Titles.Add((row, inside));
        var second = row.hierarchy[1].TryCast<Label>();
        if (second != null && second.text != rest) second.text = rest;
        if (fm != null) fm.style.display = DisplayStyle.None;
        return true;
    }

    // FM's bar, with the button that closes, lies against the pop-up's edge: a little lower while a title of ours is in it
    private static void Lower(VisualElement row, bool on)
    {
        if (row.hierarchy.parent is { } bar) bar.style.translate = on ? new StyleTranslate(new Translate(new Length(0f), new Length(5f))) : new StyleTranslate(StyleKeyword.Null);
    }

    // The bar can be FM's one bar for all its pop-ups: a title goes with the pop-up it was written for
    private static readonly List<(VisualElement Row, VisualElement Inside)> Titles = new();
    private static float _titlesAt;

    private static void TitlesGo()
    {
        for (int i = Titles.Count - 1; i >= 0; i--)
        {
            var (row, inside) = Titles[i];
            try
            {
                if (inside.panel == null || row.panel == null) { Lower(row, false); row.RemoveFromHierarchy(); Titles.RemoveAt(i); continue; }
                bool up = true; var e = inside;
                for (int k = 0; up && e != null && e.name != "CardController" && k < 40; k++) { up = e.resolvedStyle.display != DisplayStyle.None; e = e.hierarchy.parent; }
                var want = up ? DisplayStyle.Flex : DisplayStyle.None;
                if (row.resolvedStyle.display != want) { row.style.display = want; Lower(row, up); }
            }
            catch (Exception x) { Titles.RemoveAt(i); Fault("title", x); }
        }
    }

    // ---- for the graphs when opened (LastMatchOpen.cs): the match of the page behind and what its graphs hold ----
    internal sealed class Shown { public TeamHeat.Match Match; public string Home = "", Away = "", Result = ""; public bool OursHome; }

    // null: Last Match isn't up, or its match can't be told
    internal static Shown Now()
    {
        if (!On) return null;
        foreach (var o in All.Values)
            if (o.Kind == "zones" && o.Home != null && ClubStage.Showing(o.E) && (o.Match ?? TeamHeat.Find(o.E)) is { } m)
                return new Shown { Match = m, Home = Name(o, true), Away = Name(o, false), OursHome = AtHome(o), Result = Dump.Plain(Result(o)?.text ?? "") };
        return null;
    }

    // xG and momentum on the numbers of FM's own axis, as its two graphs have them
    internal static OpenedStory StoryOf(Shown b)
    {
        G xg = null, mom = null; foreach (var o in All.Values) if (o.E.panel != null) { if (o.Kind == "xg") xg = o; else if (o.Kind == "mom") mom = o; }
        var s = new OpenedStory { OursHome = b.OursHome }; string A(G g) => g?.Fm == null ? "" : LastMatchPlan.Sentence(Dump.Plain(g.Fm.text ?? ""), 125);
        s.Says = (A(xg) + " " + A(mom)).Trim();
        if (xg?.E.TryCast<FMXGMatchStoryChart>() is { } c && c.m_maxXAxisValue > 1f && c.m_maxYAxisValue > 0f)
        {
            s.Length = c.m_maxXAxisValue; s.Most = c.m_maxYAxisValue; var goals = new List<(float At, float Xg, bool Home)>();
            foreach (var (list, home) in new[] { (Series(c.HomeChartData), true), (Series(c.AwayChartData), false) })
            {
                var to = home == b.OursHome ? s.Ours : s.Theirs;
                foreach (var d in list) { to.Add((d.X * s.Length, d.Y * s.Most)); if (d.Goal) goals.Add((d.X * s.Length, d.Y * s.Most, home)); }
                if (to.Count > 0 && to[^1].At < s.Length) to.Add((s.Length, to[^1].Xg));      // to the whistle, not to the last shot
            }
            goals.Sort((p, q) => p.At.CompareTo(q.At)); foreach (var g in goals) s.Scored.Add(g.At);
            s.When = xg.Match?.Goals.Minutes(s.Scored, b.Home, b.Away); var by = new List<(int, bool)>(); for (int i = 0; i < goals.Count; i++) by.Add((s.When == null ? -1 : s.When[i], goals[i].Home));
            var who = xg.Match?.Goals.Scorers(by);
            for (int i = 0; i < goals.Count; i++) s.Goals.Add(new OpenedGoal(goals[i].At, goals[i].Xg, by[i].Item1, goals[i].Home == b.OursHome, who == null ? "" : who[i]));
        }
        var data = mom?.E.TryCast<FMMatchMomentumChart>()?.m_matchMomentumData; var a = data?._items; int n = data?._size ?? 0; if (a == null || n == 0) return s;
        s.Bars = new float[Math.Max(18, n)]; for (int i = 0; i < n && i < a.Length; i++) s.Bars[i] = b.OursHome ? a[i].MomentumValue : -a[i].MomentumValue;
        if (!(s.Length > 1f)) s.Length = LastMatchPlan.Length(s.Bars.Length);
        return s;
    }

    // Last Match's page, whichever of its two tabs is up: what holds both the six graphs and the result over them. FM makes a tab's content only when it is opened
    // (SwitchElement), so neither tab can be asked about the other (0.56.0: Player Statistics never started)
    internal static VisualElement Page()
    {
        if (!On) return null;
        foreach (var o in All.Values)
        {
            if (o.Kind != "zones" || o.E.panel == null) continue;
            VisualElement up = o.E; for (int i = 0; i < 40 && up != null && up.Q(Prefix + "result", (string)null) == null; i++) up = up.hierarchy.parent;
            if (up != null && ClubStage.Showing(up)) return up;
        }
        return null;
    }
    internal const string MenTab = Prefix + "men";      // lastmatch.py

    private static TextElement Result(G o)
    {
        VisualElement up = o.Tile;
        for (int i = 0; up != null && up.name != "GridLayoutElementContent" && i < 40; i++) up = up.hierarchy.parent;
        for (int k = 0; up != null && k < 24; k++) { up = up.hierarchy.parent; if (up?.Q(Prefix + "result", (string)null)?.TryCast<TextElement>() is { } r) return r; }
        return null;
    }

    // "A v B - League - date": with the result in place of the v, when it is the match on the page behind
    private static string WithScore(string line)
    {
        string home = "", away = ""; TextElement result = null;
        foreach (var o in All.Values)
            if (o.Kind == "zones" && o.Home != null && o.E.panel != null)
            {
                home = Dump.Plain(o.Home.text ?? ""); away = Dump.Plain(o.Away?.text ?? ""); result = Result(o);
            }
        return LastMatchPlan.Match(line, home, away, Dump.Plain(result?.text ?? ""));
    }

    // ---- a fault: the graph stays FM's; after a few, the whole page ----
    private static void Fault(string where, Exception x)
    {
        if (_faults++ < 6) Out.Line($"lastmatch: {where}: {Settings.FirstLine(x.Message)}");
        if (_faults == 6) Out.Line("lastmatch: left to FM for this session");
    }

    private static void AllBack()
    {
        foreach (var g in All.Values)
            try
            {
                if (g.Hid) g.E.style.opacity = StyleKeyword.Null;
                g.Plot?.RemoveFromHierarchy();
                g.Say?.RemoveFromHierarchy(); Named(g, ""); Under(g);
                if (g.Fm != null) g.Fm.style.opacity = StyleKeyword.Null;
            }
            catch { }
        All.Clear();
    }
}
