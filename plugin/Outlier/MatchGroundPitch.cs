using System;
using System.Collections.Generic;
using FM.Graphics.StadiumBuilder;
using FM.Match.Camera;
using FM.Match.Stadium;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Part of the test in MatchGroundTrial.cs and nothing else: why is there no grass before the kick-off, and what brings it back? FM's pitch is a renderer that is off until its
// material has been read (DynamicPitch), under a root of its own; what lies around it is under a second root (Stadium). Nothing in FM's code was found that hides either before a match.
internal static partial class MatchGround
{
    private static readonly HashSet<string> _pages = new(); private static VisualElement _panel; private static bool _begun; private static int _kicks, _states, _way, _wayBeat; private static float _bare = -1, _lookAt; private static string _state = ""; private static StadiumAPI _api;
    private const int Kicks = 4;

    private static Stadium Built() { if (_api == null) _api = UnityEngine.Object.FindFirstObjectByType<StadiumAPI>(); return _api == null || _api.m_stadiumBuilder == null ? null : _api.m_stadiumBuilder.m_stadium; }
    private static Camera Main()
    {
        foreach (var d in UnityEngine.Object.FindObjectsByType<CameraDirectorComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (d.m_mainMatchCamera != null) return d.m_mainMatchCamera;
        return null;
    }

    // What FM has done with its pitch, in the file whenever it is another than before
    private static void Watch(float now)
    {
        if (!Trying || _states >= 40 || now < _lookAt) return; _lookAt = now + 0.5f; string is_; try { is_ = Pitch(); } catch (Exception e) { _states = 1000; Step("the pitch can't be read: " + Hover.FirstLine(e.Message)); return; }
        if (is_ == _state) return; _state = is_; _states++; Step("pitch: " + is_);
    }
    private static string Pitch()
    {
        if (Built() is not { } s || s == null) return "no stadium"; var d = s.m_dynamicPitch; var r = d == null ? null : d.m_pitchRenderer; string grass = "no renderer";
        if (r != null) { var b = r.bounds; grass = $"{(r.enabled ? "on" : "OFF")}, its object {(r.gameObject.activeInHierarchy ? "active" : "NOT active")}, layer {r.gameObject.layer}, {(r.forceRenderingOff ? "FORCED OFF, " : "")}being made {d.m_building}, material {(r.sharedMaterial == null ? "NONE" : r.sharedMaterial.name)}, {b.size.x:0} x {b.size.z:0} at {b.center.x:0},{b.center.y:0.00},{b.center.z:0}"; }
        return $"grass {grass}; its root {Root(s.m_pitchRoot)}; around it {Root(s.m_surroundsRoot)}";
    }
    private static string Root(GameObject g)
    {
        if (g == null) return "none"; int on = 0, all = 0; string large = ""; int named = 0;
        foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) { all++; bool lit = r.enabled && r.gameObject.activeInHierarchy; if (lit) on++; var b = r.bounds.size; if (b.x > 60 && b.z > 60 && named++ < 4) large += $" [{r.name} {(lit ? "on" : "OFF")} layer {r.gameObject.layer} y {r.bounds.center.y:0.00}]"; }
        return $"{(g.activeInHierarchy ? "active" : g.activeSelf ? "NOT active, by what holds it" : "NOT active")}, {on} of {all} drawn{large}";
    }

    // FM's own view before the kick-off, with nothing of ours over it: from the tunnel, a second after it came and a few times more
    private static void Before(float now)
    {
        if (!Trying || _begun || _pages.Count == 0 || _kicks >= Kicks || !MatchMode.Live || _panel?.panel == null) { _bare = -1; return; }
        if (_bare < 0) { _bare = now; return; } if (now - _bare < 1) return; _bare = now + 1;
        var cam = Main(); if (cam == null || !cam.isActiveAndEnabled) return; _kicks++; _cam = cam; try { Step($"FM's own view, {_kicks}: {State(cam)}"); One(_panel, "kickoff" + _kicks, "near", From(1)); } finally { _cam = null; }
    }

    private static MatchGroundPlan.Sight? From(float behind) { if (_api == null) Built(); if (_api == null) return null; var b = _api.FieldBounds; Vector3 c = b.center, z = b.size; return MatchGroundPlan.Mouth((c.x, c.y, c.z), (z.x, z.y, z.z), behind); }
    private static float One(VisualElement root, string when, string name, MatchGroundPlan.Sight? from)
    {
        if (from is not { } s) { Step($"{when}, {name}: no field"); return 0; } Step($"{when}, {name}: from {s.X:0.0},{s.Y:0.0},{s.Z:0.0} to {s.ToX:0.0},{s.ToY:0.0},{s.ToZ:0.0}"); var pic = Draw(root, out string how, s); return Kept(pic, when, name, how);
    }
    // Written down and given back; with grass in it, it is the one for the tunnel
    private static float Kept(RenderTexture pic, string when, string name, string how)
    {
        try { float light = Light(pic), grass = Grass(pic); Step($"{when}, {name}: {how}, {light:0.00} bright, {grass * 100:0}% of its lower part green"); if (name != "above" && name != "other" && name != "deep" && when != "highlight" && light > 0.02f && grass > 0.3f) MatchTunnel.Take(pic, ""); Write(pic, $"{DateTime.Now:MMdd-HHmmss}-{when}-{name}.png"); return grass; } finally { Free(pic); }
    }
    private static float Grass(RenderTexture of)
    {
        var small = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try { Graphics.Blit(of, small); RenderTexture.active = small; t = new Texture2D(16, 16, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); t.Apply(); int n = 0; for (int x = 0; x < 16; x++) for (int y = 0; y < 5; y++) { var c = t.GetPixel(x, y); if (c.g > c.r * 1.08f && c.g > c.b * 1.08f) n++; } return n / 80f; }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }

    // One picture as it is, then, on the first page, one for each thing that may be in the way, some frames apart. False: all done
    private static bool Ways(VisualElement root, bool all)
    {
        if (_way > 0 && Beat.Count < _wayBeat) return true; _wayBeat = Beat.Count + 6; string when = "before" + _pages.Count;
        switch (_way++)
        {
            case 0: return One(root, when, "near", From(1)) < 0.3f && all;
            case 1: One(root, when, "above", Stand(out _)); return true;
            case 2: { if (From(1) is { } s) Free(Draw(root, out _, s)); One(root, when, "twice", From(1)); return true; }
            case 3: { int was = _cam.cullingMask; try { _cam.cullingMask = -1; One(root, when, "everylayer", From(1)); } finally { _cam.cullingMask = was; } return true; }
            case 4:
            {
                var was = _cam.cullingMatrix; if (Same(was, _cam.projectionMatrix * _cam.worldToCameraMatrix)) { Step($"{when}, culling: FM's camera leaves out nothing of its own"); return true; }
                try { _cam.ResetCullingMatrix(); One(root, when, "culling", From(1)); } finally { _cam.cullingMatrix = was; } return true;
            }
            case 5: Lit(root, when, false); return true;
            default: Lit(root, when, true); return false;
        }
    }
    private static bool Same(Matrix4x4 a, Matrix4x4 b) { for (int i = 0; i < 16; i++) if (Math.Abs(a[i] - b[i]) > 0.01f) return false; return true; }
    // What is switched off of the pitch and of what lies around it, on for one picture; roots: what isn't active too
    private static void Lit(VisualElement root, string when, bool roots)
    {
        string name = roots ? "active" : "renderers"; var on = new List<Renderer>(); var up = new List<GameObject>(); var s = Built(); if (s == null) { Step($"{when}, {name}: no stadium"); return; }
        try
        {
            foreach (var g in new[] { s.m_pitchRoot, s.m_surroundsRoot })
            {
                if (g == null) continue; if (roots) for (var t = g.transform; t != null; t = t.parent) if (!t.gameObject.activeSelf) { Step($"{when}, {name}: {t.name} is made active"); up.Add(t.gameObject); t.gameObject.SetActive(true); }
                foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true)) if (!r.enabled && r.sharedMaterial != null) { on.Add(r); r.enabled = true; }
            }
            if (roots ? up.Count == 0 : on.Count == 0) { Step($"{when}, {name}: nothing is off there"); return; }
            Step($"{when}, {name}: {on.Count} renderers on for it"); One(root, when, name, From(1));
        }
        finally { foreach (var r in on) if (r != null) r.enabled = false; for (int i = up.Count - 1; i >= 0; i--) if (up[i] != null) up[i].SetActive(false); }
    }
}
