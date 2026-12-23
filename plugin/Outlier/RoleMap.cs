using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI.Bodymovin;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.RolePathRule;
using Position = UnityEngine.UIElements.Position;

namespace Outlier;

// What a role does, on the roles pop-up (Nathan 23 Dec 14:32: "change the role map for our own animation, something between the two" - FM's
// pitch full of moving men and a still arrow; 14:42 "Build it as shown"). The movement is FM's own for that role, read from the picture FM
// loads for it; drawn is the one player: where the role takes him, as a band, a broken line and an arrow that stay, and his run along it,
// with the team mates and the ball small behind him. On the side of the pitch he plays on. Opponents are left out.
// The still part is drawn once a role. What moves are elements that are only shifted, and the short line behind the player; nothing runs
// when the pop-up is closed. FM's pitch stays under it, unseen, and shows if there is nothing to draw (tactics.py, role_details).
internal static class RoleMap
{
    private const float Step = 1f / 30f, Man = 6.8f, Ball = 6.2f, Me = 20f, Band = 27f;

    private sealed class Map
    {
        public VisualElement Host, Box, Still, Trail, Disc, BallAt;
        public FMBodymovinWidget Fm;
        public bool With, Placed;
        public IntPtr Of;
        public int Side, Drawn = -9;
        public TypedValue Spot;
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
        public readonly List<VisualElement> Mates = new();
        public readonly List<object> Keep = new();
        public (float X, float Y)[] My, BallWay; public List<(float X, float Y)[]> Men = new();
        public List<(float X, float Y)> Way;
        public float Seconds, From, Run = -1, Show = -1;
    }

    private static readonly List<Map> Maps = new();
    private static VisualElement _card;
    private static float _from, _next, _look;
    private static int _errors, _lines;
    private static bool _told;

    // from Fade, each time FM shows the card
    public static void Opened(VisualElement card)
    {
        if (_errors > 5 || !Settings.On("RoleAnimation") || _card != null && _card.Pointer == card.Pointer) return;
        Drop(); _told = false; _card = card; _from = Time.realtimeSinceStartup; _next = _look = 0;
    }

    // drawn, or not coming soon: the card may be shown
    public static bool Ready() => _card == null || Maps.Count > 1 && Maps.All(m => m.Box != null && m.Placed) || Time.realtimeSinceStartup - _from > 0.3f;

    public static void NewSave() => Drop();

    private static void Drop()
    {
        foreach (var m in Maps) { try { m.Box?.RemoveFromHierarchy(); m.Fm.style.visibility = StyleKeyword.Null; } catch { } Fm.Release(m.Handles); m.Keep.Clear(); }
        Maps.Clear(); _card = null;
    }

    public static void Tick(float now)
    {
        if (_card == null || now < _next) return;
        _next = now + Step;
        try
        {
            if (_card.panel == null) { if (now - _from > 1f) Drop(); return; }
            if (now >= _look) { _look = now + 0.1f; Look(now); }
            foreach (var m in Maps) if (m.Box != null) Move(m, now);
        }
        catch (Exception e) { if (_errors++ < 4) Out.Line("rolemap: " + Settings.FirstLine(e.Message)); Drop(); }
    }

    private static void Look(float now)
    {
        if (Maps.Count < 2 && now - _from < 5f) Find(_card, false);
        else if (Maps.Count < 2 && !_told) { _told = true; if (_lines++ < 8) Out.Line($"rolemap: {Maps.Count} of 2 pitches found on the roles in 5 s"); }
        foreach (var m in Maps)
        {
            Where(m);
            var data = m.Fm.m_data;
            var p = data == null ? IntPtr.Zero : data.Pointer;
            if (p == IntPtr.Zero || p == m.Of && m.Side == m.Drawn) continue;
            bool same = p == m.Of;
            m.Of = p; m.Drawn = m.Side;
            if (!same && !Read(m, data)) { Leave(m); continue; }
            if (m.My == null) continue;
            Draw(m, now);
        }
    }

    private static void Find(VisualElement e, bool without)
    {
        for (int i = 0, n = e.hierarchy.childCount; i < n; i++)
        {
            var k = e.hierarchy[i];
            string name = k.name ?? "";
            if (name == "OlrRoleMap")
            {
                if (Maps.Any(m => m.Host.Pointer == k.Pointer)) continue;
                var w = k.Q("widget", (string)null)?.TryCast<FMBodymovinWidget>();
                if (w != null) Maps.Add(new Map { Host = k, Fm = w, With = !without });
                continue;
            }
            if (name is "OlrRoleList" or "OlrPlayerHead") continue;
            Find(k, without || k.ClassListContains("olr-out"));
        }
    }

    // which side of the pitch: the place in the formation, which FM's list in the bar changes in place
    private static void Where(Map m)
    {
        var spot = Fm.Rewrap(Fm.Context(m.Host, "position", out _, true, _card.hierarchy.parent));
        if (spot == null) return;
        bool same; try { same = m.Spot != null && (m.Spot.Pointer == spot.Pointer || m.Spot.Equals(spot)); } catch { same = false; }
        if (same) return;
        Fm.Release(m.Handles); m.Spot = spot;
        m.Handles.Add(Fm.Request(spot, "Position", v =>
        {
            double n = ClubAsk.Number(v); int mask = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n;
            int side = Spots.Line(mask).Side;
            m.Side = side != 0 ? side : (mask & Spots.LeftOf) != 0 ? -1 : (mask & Spots.RightOf) != 0 ? 1 : 0;
            m.Placed = true; _look = 0;
        }));
    }

    // FM's picture of the role: a layer for each man, "Outfield Focus" for the one whose role it is
    private static bool Read(Map m, AnimationData d)
    {
        float wide = d.Width, high = d.Height, end = (float)d.OutPoint, rate = d.FrameRate;
        var layers = d.Layers;
        m.My = m.BallWay = null; m.Men.Clear();
        if (layers == null || !(wide > 0 && high > 0 && end > 1 && rate > 0)) return false;
        m.Seconds = end / rate;
        int n = Mathf.Clamp(Mathf.RoundToInt(end / 2f), 8, 120);
        for (int i = 0; i < layers.Count; i++)
        {
            var l = layers[i];
            string name = l?.Name ?? "";
            if (l?.Transform == null || name.Contains("Opposition")) continue;
            bool me = name.Contains("Focus"), ball = name.Contains("Ball");
            if (!me && !ball && !name.Contains("Outfield") && !name.Contains("Keeper")) continue;
            var legs = Legs(l.Transform);
            if (legs.Count == 0) continue;
            var way = Way(legs, end, n, wide, high);
            if (me) m.My = way; else if (ball) m.BallWay = way; else m.Men.Add(way);
        }
        if (_lines++ < 8) Out.Line($"rolemap: {m.Fm.m_lastLoadedAnimation}: {layers.Count} layers, {(m.My == null ? "no player" : "player")}, {m.Men.Count} mates, {(m.BallWay == null ? "no ball" : "ball")}, {m.Seconds:0.0} s, side {m.Side}");
        return m.My != null;
    }

    private static List<Leg> Legs(FM.UI.Bodymovin.Transform t)
    {
        var o = new List<Leg>();
        var keys = t.PositionsByFrames?.Value;
        if (keys == null || keys.Count == 0)
        {
            var v = t.field_Public_FloatArrayValueKeyFramed_0?.Value;
            if (v != null && v.Length > 1) o.Add(new Leg(0, (v[0], v[1]), default, false, default, default, default, default));
            return o;
        }
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            var from = Two(k.StartValue); if (from == null) { if (o.Count == 0) continue; from = o[^1].To; }
            var to = Two(k.EndValue);
            o.Add(new Leg((float)k.StartFrame, from.Value, to ?? from.Value, to != null, Of(k.OutCurvePoint), Of(k.InCurvePoint), Two(k.OutTangent) ?? default, Two(k.InTangent) ?? default));
        }
        return o;
    }

    private static (float X, float Y)? Two(Il2CppSystem.Collections.Generic.List<float> v) => v != null && v.Count > 1 ? (v[0], v[1]) : null;
    private static (float X, float Y) Of(FM.UI.Bodymovin.Position p) => p == null ? (0.5f, 0.5f) : (p.X, p.Y);

    // nothing to draw for this role: FM's own pitch
    private static void Leave(Map m)
    {
        m.Box?.RemoveFromHierarchy(); m.Box = null; m.Keep.Clear(); m.Mates.Clear();
        m.Fm.style.visibility = StyleKeyword.Null;
    }

    private static readonly Color Grass = Hex(0x1D4D3F), Line = Hex(0x74998B), White = Color.white, Ink = Hex(0x0C1219);
    private static Color Hex(uint c, float a = 1f) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
    private static Vector2 V((float X, float Y) p) => new(p.X, p.Y);

    private static void Draw(Map m, float now)
    {
        BlackBox.Made("rolemap");
        Leave(m);
        float w = m.Host.contentRect.width, h = m.Host.contentRect.height;
        if (!(w > 20 && h > 20)) { m.Drawn = -9; return; }           // not laid out yet
        if (Turned(m.My, m.Side)) { Turn(m.My); if (m.BallWay != null) Turn(m.BallWay); foreach (var x in m.Men) Turn(x); }
        m.Way = Thinned(m.My, w, h, 2f);
        var side = m.With ? Hex(0x22625F) : Hex(0x77533A);
        var soft = Color.Lerp(Grass, m.With ? Hex(0x9BD8D0) : Hex(0xF0C9A4), 0.22f);       // a colour of its own, not see-through: where the band crosses itself nothing shows
        m.Box = Part(m.Host, 0, 0, w, h); m.Box.style.overflow = Overflow.Hidden; m.Box.style.backgroundColor = Grass;
        Round(m.Box, 5f);
        m.Still = Part(m.Box, 0, 0, w, h);
        var dashes = Dashes(m.Way, 4f, 4f); var points = Points(m.Way);
        Paint(m, m.Still, g =>
        {
            g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            g.strokeColor = soft; g.fillColor = soft; g.lineWidth = Band;
            foreach (var p in new[] { m.Way[0], m.Way[^1] }) { g.BeginPath(); g.Arc(V(p), Band / 2f, Angle.Degrees(0), Angle.Degrees(360)); g.Fill(); }
            if (m.Way.Count > 1) { Path(g, m.Way); g.Stroke(); }
            g.lineCap = LineCap.Butt; g.strokeColor = Line; g.lineWidth = 1.3128f;
            void Rect(float x, float y, float a, float b) { g.BeginPath(); g.MoveTo(new Vector2(x, y)); g.LineTo(new Vector2(x + a, y)); g.LineTo(new Vector2(x + a, y + b)); g.LineTo(new Vector2(x, y + b)); g.ClosePath(); g.Stroke(); }
            Rect(.66f, .66f, w - 1.32f, h - 1.32f); Rect(w * .21f, .66f, w * .58f, h * .15f); Rect(w * .21f, h * .85f - .66f, w * .58f, h * .15f);
            g.BeginPath(); g.MoveTo(new Vector2(0, h / 2)); g.LineTo(new Vector2(w, h / 2)); g.Stroke();
            g.BeginPath(); g.Arc(new Vector2(w / 2, h / 2), w * .13f, Angle.Degrees(0), Angle.Degrees(360)); g.Stroke();
            g.strokeColor = Color.Lerp(soft, White, 0.6f); g.lineWidth = 1.8f;
            foreach (var (a, b) in dashes) { g.BeginPath(); g.MoveTo(V(a)); g.LineTo(V(b)); g.Stroke(); }
            if (points is not { } an) return;
            Vector2 on = new(Mathf.Cos(an), Mathf.Sin(an)), up = new(-on.y, on.x), at = V(m.Way[^1]) + on * 17f;
            g.fillColor = White; g.BeginPath(); g.MoveTo(at + on * 5f); g.LineTo(at - on * 4f - up * 5f); g.LineTo(at - on * 4f + up * 5f); g.ClosePath(); g.Fill();
        });
        foreach (var _ in m.Men) m.Mates.Add(Dot(m.Box, Man, Hex(0xCFE3DA, 0.55f)));
        m.Trail = Part(m.Box, 0, 0, w, h);
        Paint(m, m.Trail, g =>
        {
            float n = Mathf.Max(0, m.Run) * (m.My.Length - 1);
            g.strokeColor = White; g.lineWidth = 3f; g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            var way = new List<(float X, float Y)>(); var last = Along(m.My, Mathf.Max(0, m.Run)); var end = (X: last.X * w, Y: last.Y * h);
            for (int i = 0; i <= (int)n; i++)
            {
                var q = (X: m.My[i].X * w, Y: m.My[i].Y * h);
                if (way.Count == 0 || Mathf.Abs(q.X - way[^1].X) + Mathf.Abs(q.Y - way[^1].Y) > 3f) way.Add(q);
            }
            if (Mathf.Abs(end.X - way[^1].X) + Mathf.Abs(end.Y - way[^1].Y) < 0.5f && way.Count < 2) return;      // he hasn't left yet
            way.Add(end); Path(g, way); g.Stroke();
        });
        m.Disc = Dot(m.Box, Me, side); Ring(m.Disc, White, 2f);
        m.BallAt = null;
        if (m.BallWay != null) { m.BallAt = Dot(m.Box, Ball, White); Ring(m.BallAt, Ink, 1f); }
        m.Fm.style.visibility = Visibility.Hidden;                    // it keeps its place and its picture; Unity draws nothing of it
        m.From = now; m.Run = m.Show = -1;
        Move(m, now);
    }

    private static void Turn((float X, float Y)[] way) { for (int i = 0; i < way.Length; i++) way[i].X = 1 - way[i].X; }

    private static void Move(Map m, float now)
    {
        var (run, show) = Clock(now - m.From, m.Seconds);
        if (show != m.Show)
        {
            m.Show = show;
            m.Disc.style.opacity = show; m.Trail.style.opacity = show; if (m.BallAt != null) m.BallAt.style.opacity = show;
            foreach (var d in m.Mates) d.style.opacity = show;
        }
        if (run == m.Run) return;                                    // the moment at the end
        m.Run = run;
        float w = m.Box.style.width.value.value, h = m.Box.style.height.value.value;
        void To(VisualElement e, (float X, float Y)[] way, float size) { var p = Along(way, run); e.style.translate = new StyleTranslate(new Translate(new Length(p.X * w - size / 2f), new Length(p.Y * h - size / 2f))); }
        for (int i = 0; i < m.Mates.Count; i++) To(m.Mates[i], m.Men[i], Man);
        To(m.Disc, m.My, Me);
        if (m.BallAt != null) To(m.BallAt, m.BallWay, Ball);
        m.Trail.MarkDirtyRepaint();
    }

    private static void Path(Painter2D g, List<(float X, float Y)> way)
    {
        g.BeginPath(); g.MoveTo(V(way[0]));
        for (int i = 1; i < way.Count; i++) g.LineTo(V(way[i]));
    }

    private static void Paint(Map m, VisualElement e, Action<Painter2D> what)
    {
        Action<MeshGenerationContext> draw = c => { try { what(c.painter2D); } catch (Exception x) { if (_errors++ < 4) Out.Line("rolemap: drawing: " + Settings.FirstLine(x.Message)); } };
        var d = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(draw);
        m.Keep.Add(draw); m.Keep.Add(d);
        e.generateVisualContent = d; e.MarkDirtyRepaint();
    }

    private static VisualElement Part(VisualElement parent, float x, float y, float w, float h, bool moves = false)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        if (moves) e.usageHints = UsageHints.DynamicTransform;       // before it is on a panel: Unity refuses it after
        var s = e.style; s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h;
        parent.Add(e);
        return e;
    }

    private static VisualElement Dot(VisualElement parent, float size, Color c)
    {
        var e = Part(parent, 0, 0, size, size, true); var s = e.style;
        s.backgroundColor = c;
        Round(e, size / 2f);
        return e;
    }

    private static void Round(VisualElement e, float by) { var s = e.style; s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = by; }

    private static void Ring(VisualElement e, Color c, float wide)
    {
        var s = e.style;
        s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = c;
        s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = wide;
    }
}
