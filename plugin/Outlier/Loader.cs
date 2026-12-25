using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.18: the passing move (LoaderPlan) on Outlier's panels that are still reading and on every loading screen.
//
// What keeps it cheap: the pitch, the players, the ball and the ring are drawn once. After that only transforms and one or
// two opacities change (UsageHints.DynamicTransform: Unity moves what is drawn already, no layout, nothing drawn again),
// at most four values a frame and 60 frames a second, and nothing at all while none is on show.
//
// It is out of sight for Delay, then fades in: a quick load never flashes it. Whoever put it there takes its box away.
internal static class Loader
{
    public static bool On = true;   // [Views] LoadingAnimation
    public const float Delay = 0.25f;
    private const float FadeFor = 0.2f, LookEvery = 0.25f, BallR = 5.4f;
    public const string Slot = "OlrLoader";   // the empty element in FM's loading templates (loading.py)

    private sealed class One
    {
        public VisualElement Box, Moves, Ball, Ring;
        public IStyle SMoves, SBall, SRing, SBox;
        public readonly IStyle[] Lines = new IStyle[LoaderPlan.Passes];
        public readonly float[] Drawn = new float[LoaderPlan.Passes];
        public readonly List<object> Keep = new();
        public float K, Show = -1f, RingAt = -1f, X = float.NaN, Y, In, Look, Off = -1f;
        public bool On;
    }

    private static readonly List<One> All = new();
    private static readonly List<(VisualElement Screen, float Until)> Screens = new();
    private static float _clock, _drawnAt = -1f, _lastOn = -10f;
    private static int _notes;

    // The move, width units wide, as parent's last child. now: a loading screen, no delay.
    public static VisualElement Into(VisualElement parent, float width, bool now = false)
    {
        if (!On) return null;
        float k = width / LoaderPlan.W, t = Time.realtimeSinceStartup;
        var o = new One { K = k };
        var box = o.Box = new VisualElement { name = "olr-loader", pickingMode = PickingMode.Ignore };
        o.SBox = box.style;
        o.SBox.width = width; o.SBox.height = LoaderPlan.H * k; o.SBox.flexShrink = 0;
        // a page that is made again while it waits goes on where it was
        bool goesOn = t - _lastOn < 0.5f;
        if (!goesOn && All.Count == 0) _clock = 0f;
        o.In = goesOn ? t - FadeFor : now ? t : t + Delay;
        o.SBox.opacity = goesOn ? 1f : 0f;

        var pitch = Part(box, 0, 0, width, LoaderPlan.H * k);
        KeyFindings.Paint(pitch, (p, _) => Pitch(p, k), o.Keep);
        o.Moves = Part(box, 0, 0, width, LoaderPlan.H * k);
        o.SMoves = o.Moves.style; o.SMoves.opacity = 0f;
        for (int i = 0; i < LoaderPlan.Passes; i++)
        {
            float h = 1.6f * k;
            var l = Part(o.Moves, LoaderPlan.X[i] * k, LoaderPlan.Y[i] * k - h / 2f, LoaderPlan.Length(i) * k, h, true);
            var s = o.Lines[i] = l.style;
            s.backgroundColor = i == LoaderPlan.Passes - 1 ? new Color(Pop.r, Pop.g, Pop.b, 0.8f) : new Color(White.r, White.g, White.b, 0.8f);
            s.transformOrigin = new StyleTransformOrigin(new TransformOrigin(new Length(0f), new Length(h / 2f)));
            s.rotate = new StyleRotate(new Rotate(new Angle(LoaderPlan.Angle(i), AngleUnit.Degree)));
            s.scale = Sx(0f);
        }
        // the players over the lines, the ball over the players
        var men = Part(box, 0, 0, width, LoaderPlan.H * k);
        KeyFindings.Paint(men, (p, _) => { for (int i = 0; i < 4; i++) Disc(p, LoaderPlan.X[i] * k, LoaderPlan.Y[i] * k, 4f * k, i == 3 ? Pop : Man); }, o.Keep);
        float r = 12f * k, b = BallR * k;
        o.Ring = Part(box, 134f * k - r, 42f * k - r, 2 * r, 2 * r, true);
        o.SRing = o.Ring.style; o.SRing.opacity = 0f;
        KeyFindings.Paint(o.Ring, (p, _) => { p.strokeColor = Pop; p.lineWidth = 1.5f * k; p.BeginPath(); p.Arc(new Vector2(r, r), r - k, Angle.Degrees(0f), Angle.Degrees(360f)); p.Stroke(); }, o.Keep);
        o.Ball = Part(box, 0, 0, 2 * b, 2 * b, true);
        o.SBall = o.Ball.style; o.SBall.opacity = 0f;
        KeyFindings.Paint(o.Ball, (p, _) => Football(p, b), o.Keep);
        parent.Add(box);
        All.Add(o);
        return box;
    }

    // A whole waiting panel: the move with what is being read under it, in the middle of the parent. Absolute: over a panel of
    // a fixed height, without a part in its layout.
    public static (VisualElement Box, Label Text) Wait(VisualElement parent, string text, float width, bool absolute)
    {
        var w = new VisualElement { name = "olr-loader-wait", pickingMode = PickingMode.Ignore };
        var s = w.style;
        s.alignItems = Align.Center; s.justifyContent = Justify.Center; s.flexShrink = 0;
        if (absolute) { s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = 0; s.bottom = 0; }
        else { s.marginTop = 28; s.marginBottom = 28; s.alignSelf = Align.Stretch; s.flexGrow = 1; }
        parent.Add(w);
        Into(w, width);
        var l = KeyFindings.Lbl(w, text, 12, KeyFindings.Muted);
        l.style.marginTop = 14; l.style.unityTextAlign = TextAnchor.MiddleCenter;
        return (w, l);
    }

    // ---- FM's loading screens: the empty element the skin put in them ----
    private static readonly string[] Words = { "Load", "Progress", "Saving", "Sync", "Download" };

    // every screen FM opens (Fade.PanelPostfix)
    public static void Opened(VisualElement screen)
    {
        if (screen == null) return;
        string n = screen.name ?? "";
        BootScreen.Opened(n);
        if (!On) return;
        bool ours = false;
        foreach (var w in Words) if (n.Contains(w)) { ours = true; break; }
        if (!ours) return;
        float now = Time.realtimeSinceStartup;
        if (!Fill(screen)) { if (Screens.Count < 8) Screens.Add((screen, now + 1f)); }   // its template may come a moment later
    }

    private static bool Fill(VisualElement screen)
    {
        var at = new List<VisualElement>();
        Find(screen, at, 0);
        int made = 0;
        foreach (var e in at)
        {
            if (e.hierarchy.childCount > 0) { made++; continue; }
            Into(e, e.ClassListContains("olr-loader-large") ? 245f : e.ClassListContains("olr-loader-small") ? 105f : 180f, true);
            made++;
        }
        if (made > 0 && _notes++ < 12) Out.Line($"loader: {made} on #{screen.name}");
        return made > 0;
    }

    private static void Find(VisualElement e, List<VisualElement> into, int depth)
    {
        if (e.name == Slot) { into.Add(e); return; }
        if (depth > 40) return;
        var h = e.hierarchy;
        for (int i = 0, n = h.childCount; i < n; i++) if (h[i] is { } c) Find(c, into, depth + 1);
    }

    internal static bool Moving => All.Count > 0;
    public static void Tick(float now)
    {
        for (int i = Screens.Count - 1; i >= 0; i--)
            if (now > Screens[i].Until || Screens[i].Screen.panel != null && Fill(Screens[i].Screen)) Screens.RemoveAt(i);
        if (All.Count == 0 || now - _drawnAt < 0.01f) return;
        _clock = LoaderPlan.Step(_clock, now - _drawnAt);
        _drawnAt = now;
        var a = LoaderPlan.Of(_clock);
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var o = All[i];
            if (now >= o.Look)
            {
                o.Look = now + LookEvery;
                if (o.Box.panel == null)
                {
                    // FM keeps some loading screens and opens them again: those fill anew only when they were let go of
                    if (o.Off < 0f) o.Off = now;
                    if (now - o.Off > 1f) { o.Box.RemoveFromHierarchy(); All.RemoveAt(i); }
                    o.On = false;
                    continue;
                }
                o.Off = -1f;
                var b = o.Box.worldBound;
                o.On = b.width > 1f && b.height > 1f;
            }
            if (!o.On) continue;
            _lastOn = now;
            if (now < o.In) continue;
            if (o.Show < 0f || now - o.In < FadeFor + 0.1f) o.SBox.opacity = Mathf.Clamp01((now - o.In) / FadeFor);
            Draw(o, a);
        }
    }

    private static void Draw(One o, LoaderPlan.At a)
    {
        if (a.Show != o.Show) { o.Show = a.Show; o.SMoves.opacity = a.Show; o.SBall.opacity = a.Show; }
        for (int i = 0; i < o.Drawn.Length; i++)
        {
            float to = i < a.Leg ? 1f : i == a.Leg ? a.Along : 0f;
            if (to != o.Drawn[i]) { o.Drawn[i] = to; o.Lines[i].scale = Sx(to); }
        }
        if (a.X != o.X || a.Y != o.Y)
        {
            o.X = a.X; o.Y = a.Y;
            o.SBall.translate = new StyleTranslate(new Translate(new Length((a.X - BallR) * o.K), new Length((a.Y - BallR) * o.K)));
            o.SBall.rotate = new StyleRotate(new Rotate(new Angle(a.Turn % 360f, AngleUnit.Degree)));
        }
        if (a.Ring != o.RingAt)
        {
            o.RingAt = a.Ring;
            o.SRing.opacity = a.Ring > 0f ? 1f - a.Ring : 0f;
            float s = 0.3f + 0.7f * a.Ring;
            o.SRing.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(s, s, 1f)));
        }
    }

    // ---- drawing, once ----
    private static readonly Color Pop = Rgb(0xFF5FAE), Man = Rgb(0x9DB9DA), White = Rgb(0xE3E8EE), Ink = Rgb(0x1D2632), Grass = Rgb(0x1D4A3E), Mown = Rgb(0x235546);
    private static Color Rgb(uint c) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, 1f);
    private static StyleScale Sx(float x) => new(new UnityEngine.UIElements.Scale(new Vector3(x, 1f, 1f)));

    private static VisualElement Part(VisualElement parent, float x, float y, float w, float h, bool moves = false)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        if (moves) e.usageHints = UsageHints.DynamicTransform;   // before it is on a panel: Unity refuses it after
        var s = e.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h;
        parent.Add(e);
        return e;
    }

    // The skin's own pitch green, mown in eight bands, and every line of a pitch at its true size (1.18 units to the metre).
    // The goals alone are larger than life, or they would be lost at the small sizes.
    private static void Pitch(Painter2D p, float k)
    {
        p.fillColor = Grass; Path(p, k, true, 8, 2, 132, 2, 132, 82, 8, 82); p.Fill();
        p.fillColor = Mown;
        for (int i = 1; i < 8; i += 2) { float l = 8 + 15.5f * i; Path(p, k, true, l, 2, l + 15.5f, 2, l + 15.5f, 82, l, 82); p.Fill(); }
        p.strokeColor = new Color(White.r, White.g, White.b, 0.5f); p.lineWidth = Mathf.Max(1f, k);
        Path(p, k, true, 8.5f, 2.5f, 131.5f, 2.5f, 131.5f, 81.5f, 8.5f, 81.5f); p.Stroke();
        Path(p, k, false, 70, 2.5f, 70, 81.5f); p.Stroke();
        p.BeginPath(); p.Arc(new Vector2(70 * k, 42 * k), 10.8f * k, Angle.Degrees(0f), Angle.Degrees(360f)); p.ClosePath(); p.Stroke();
        for (int side = 0; side < 2; side++)
        {
            float X(float x) => side == 0 ? x : LoaderPlan.W - x;
            Path(p, k, false, X(8.5f), 18, X(27.5f), 18, X(27.5f), 66, X(8.5f), 66); p.Stroke();   // the penalty area
            Path(p, k, false, X(8.5f), 31, X(14.5f), 31, X(14.5f), 53, X(8.5f), 53); p.Stroke();   // the goal area
            // the arc before it: 10.8 round the penalty spot at 21, as far as it stands outside the area
            p.BeginPath(); p.Arc(new Vector2(X(21) * k, 42 * k), 10.8f * k, Angle.Degrees(side == 0 ? -53f : 127f), Angle.Degrees(side == 0 ? 53f : 233f)); p.Stroke();
        }
        p.strokeColor = White; p.lineWidth = 1.4f * k;
        Path(p, k, false, 8, 34, 3, 34, 3, 50, 8, 50); p.Stroke();
        Path(p, k, false, 132, 34, 137, 34, 137, 50, 132, 50); p.Stroke();
    }

    private static void Path(Painter2D p, float k, bool close, params float[] xy)
    {
        p.BeginPath();
        p.MoveTo(new Vector2(xy[0] * k, xy[1] * k));
        for (int i = 2; i < xy.Length; i += 2) p.LineTo(new Vector2(xy[i] * k, xy[i + 1] * k));
        if (close) p.ClosePath();
    }

    private static void Disc(Painter2D p, float x, float y, float r, Color c)
    {
        p.fillColor = c;
        p.BeginPath(); p.Arc(new Vector2(x, y), r, Angle.Degrees(0f), Angle.Degrees(360f)); p.ClosePath(); p.Fill();
    }

    // a white ball: the pentagon in the middle, a seam from each corner, a dark patch at the rim behind it
    private static void Football(Painter2D p, float r)
    {
        Disc(p, r, r, r, White);
        Vector2 On(float deg, float at) { float q = deg * Mathf.Deg2Rad; return new Vector2(r + Mathf.Cos(q) * at * r, r + Mathf.Sin(q) * at * r); }
        p.fillColor = Ink; p.strokeColor = Ink; p.lineWidth = r * 0.13f;
        p.BeginPath(); p.MoveTo(On(-90f, 0.4f)); for (int i = 1; i < 5; i++) p.LineTo(On(-90f + 72f * i, 0.4f)); p.ClosePath(); p.Fill();
        for (int i = 0; i < 5; i++)
        {
            float d = -90f + 72f * i;
            p.BeginPath(); p.MoveTo(On(d, 0.4f)); p.LineTo(On(d, 0.74f)); p.Stroke();
            p.BeginPath(); p.MoveTo(On(d - 17f, 0.97f)); p.LineTo(On(d, 0.7f)); p.LineTo(On(d + 17f, 0.97f)); p.ClosePath(); p.Fill();
        }
    }
}
