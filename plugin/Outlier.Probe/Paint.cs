using System;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier.Probe;

// Draws a small 8-slice test pizza with Painter2D in the bottom-left corner.
// If it appears and the log says "drew", custom drawing works in FM.
internal static class Paint
{
    private static VisualElement _el;
    private static int _draws;
    private static float _removeAt;

    private static readonly float[] Radii = { 0.95f, 0.7f, 0.45f, 0.85f, 0.3f, 0.6f, 1.0f, 0.5f };

    public static bool TryAttach()
    {
        VisualElement root = FindRoot(out string where);
        if (root == null) { Out.Line("paint: no UI panel found yet"); return false; }

        _el = new VisualElement { name = "outlier-probe-chart", pickingMode = PickingMode.Ignore };
        var s = _el.style;
        s.position = Position.Absolute;
        s.left = 24;
        s.bottom = 24;
        s.width = 140;
        s.height = 160;
        s.backgroundColor = new Color(0.086f, 0.118f, 0.157f, 0.92f);

        var label = new Label("Outlier probe") { pickingMode = PickingMode.Ignore };
        label.style.color = new Color(0.89f, 0.91f, 0.93f);
        label.style.fontSize = 11;
        label.style.position = Position.Absolute;
        label.style.left = 6;
        label.style.top = 2;
        _el.Add(label);

        _el.generateVisualContent = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(new Action<MeshGenerationContext>(Draw));
        root.Add(_el);
        _el.BringToFront();
        _removeAt = Time.realtimeSinceStartup + 600;
        Out.Line($"paint: test chart attached to {where}");
        return true;
    }

    public static void Tick(float t)
    {
        if (_el != null && t > _removeAt)
        {
            try { _el.RemoveFromHierarchy(); } catch { }
            _el = null;
            Out.Line("paint: test chart removed after 10 minutes");
        }
    }

    private static VisualElement FindRoot(out string where)
    {
        where = null;
        try
        {
            var docs = Resources.FindObjectsOfTypeAll(Il2CppType.Of<UIDocument>());
            Out.Line($"paint: {docs.Length} UIDocument(s)");
            VisualElement best = null;
            foreach (var o in docs)
            {
                var d = o.TryCast<UIDocument>();
                var r = d?.rootVisualElement;
                if (r == null || r.panel == null) continue;
                Out.Line($"paint:   {d.name} sort={d.sortingOrder} children={r.childCount}");
                if (best == null || r.childCount > best.childCount) { best = r; where = d.name; }
            }
            return best;
        }
        catch (Exception e)
        {
            Out.Line("paint: UIDocument search failed: " + e.Message);
            return null;
        }
    }

    private static void Draw(MeshGenerationContext ctx)
    {
        try
        {
            var p = ctx.painter2D;
            var c = new Vector2(70, 88);
            float rMax = 60;
            var blue = new Color(0.231f, 0.608f, 0.910f);
            var orange = new Color(0.878f, 0.482f, 0.224f);

            // track ring
            p.lineWidth = 1;
            p.strokeColor = new Color(1, 1, 1, 0.15f);
            p.BeginPath();
            p.Arc(c, rMax, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();

            for (int i = 0; i < 8; i++)
            {
                float a0 = -90 + i * 45 + 1.5f, a1 = -90 + (i + 1) * 45 - 1.5f;
                float r = 12 + (rMax - 12) * Radii[i];
                p.fillColor = Radii[i] >= 0.5f ? blue : orange;
                p.BeginPath();
                p.Arc(c, 10, Angle.Degrees(a0), Angle.Degrees(a1));
                p.Arc(c, r, Angle.Degrees(a1), Angle.Degrees(a0), ArcDirection.CounterClockwise);
                p.ClosePath();
                p.Fill();
            }

            // the average ring
            p.strokeColor = new Color(1, 1, 1, 0.55f);
            p.BeginPath();
            p.Arc(c, 12 + (rMax - 12) * 0.5f, Angle.Degrees(0), Angle.Degrees(360));
            p.Stroke();

            if (_draws++ < 3) Out.Line("paint: drew test pizza with Painter2D (arcs, fill, stroke)");
        }
        catch (Exception e)
        {
            if (_draws++ < 3) Out.Line("paint: Painter2D FAILED: " + e.Message);
        }
    }
}
