using System;
using System.IO;
using FM.Match.Camera;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A test and nothing else ([Views] TunnelTrial, off unless it is set): can the stadium be had from the mouth of the tunnel, before the match too? The match, the stadium and its people
// are made while FM loads the match, before Team News; only FM's match camera is off until the first highlight. A camera that is off is never asked for a picture (MatchGround.cs), so
// FM's own switch for it is turned on here, FM draws some frames by itself behind a page of ours that covers it, and only then the pictures are taken. Then it is off again.
//
//  * Once in a match. Whatever happens the camera is put back as it was: the page goes, something fails, or FM takes longer than three seconds.
//  * Where FM takes its view up in that moment itself, the camera is FM's again and is left alone.
//  * FM may close over a fault in its own parts of the drawing, which no catch of ours reaches. So every step is in a file before it is done: outlier-probe/tunnel/steps.txt.
//  * In the first highlight the same pictures are taken with the camera FM has on by itself (Take).
internal static partial class MatchGround
{
    private const float Calm = 1.5f, Long = 3; private const int Frames = 8;
    private static float _shownAt = -1, _triedAt = -1000, _onAt; private static int _step, _onFrame, _ownFrames, _lastFrame; private static MatchVisualizationMode _mode; private static Camera _ours; private static bool _byHand, _trialOff;
    private static string TrialDir => Path.Combine(Out.Dir, "tunnel");
    private static bool Trying => !_trialOff && Settings.On("TunnelTrial");

    private static void Step(string s)
    {
        Note("trial: " + s); try { Directory.CreateDirectory(TrialDir); File.AppendAllText(Path.Combine(TrialDir, "steps.txt"), $"[{DateTime.Now:HH:mm:ss.fff}] {s}\n"); } catch { }
    }

    // Every beat. whole: everything FM shows, while a page of ours before the match covers it, else null
    internal static void Trial(VisualElement whole, string page, float now)
    {
        if (_step == 0 && !Trying) return;
        try
        {
            if (_step == 0)
            {
                if (whole == null || _triedAt > MatchMode.EndedAt && _triedAt > 0) { _shownAt = -1; return; }
                if (_shownAt < 0) _shownAt = now; if (now - _shownAt < Calm) return; _triedAt = now; Begin(page, now); return;
            }
            if (whole == null) { Done("the page went"); return; }
            if (_ours == null) { Done("the camera went"); return; }
            if (Beat.Count != _lastFrame) { _lastFrame = Beat.Count; if (_ours.isActiveAndEnabled) _ownFrames++; else _ownFrames = 0; }
            if (_ownFrames >= Frames)
            {
                Step($"FM has drawn {_ownFrames} frames by itself in {(now - _onAt) * 1000:0} ms; now the pictures"); _cam = _ours;
                try { Mouths(whole, "before"); } finally { _cam = null; }
                Done("taken"); return;
            }
            if (now - _onAt <= Long) return;
            if (!_byHand && !_ours.isActiveAndEnabled) { _byHand = true; _onAt = now; Step("FM's switch left it off; now the camera itself is switched on"); _ours.enabled = true; Step($"it is {State(_ours)}"); return; }
            Done($"not drawing after {Long} s, {State(_ours)}");
        }
        catch (Exception e) { _trialOff = true; Step($"fault: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { Done("fault"); } catch { } }
    }

    private static string State(Camera c) => c == null ? "none" : $"{c.name}: {(c.enabled ? "enabled" : "not enabled")}, its object {(c.gameObject.activeInHierarchy ? "active" : "not active")}, {c.pixelWidth} x {c.pixelHeight}, mask {c.cullingMask:x}";

    private static void Begin(string page, float now)
    {
        string stadium = "none"; bool ready = false;
        foreach (var g in UnityEngine.Object.FindObjectsByType<FM.Match.Stadium.StadiumAPI>(FindObjectsSortMode.None))
        {
            var c = g.m_crowdController; bool there = g.HasInitialised(), building = c != null && c.m_isBuilding; ready = there && !building; stadium = $"{(there ? "there" : "not there yet")}, its people {(c == null ? "none" : building ? "are being made" : c.isActiveAndEnabled ? "there" : "switched off")}";
        }
        Camera cam = null; MatchVisualizationMode mode = null;
        foreach (var d in UnityEngine.Object.FindObjectsByType<CameraDirectorComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (d.m_mainMatchCamera != null) cam = d.m_mainMatchCamera; if (d.m_currentMatchVisualizationMode != null) mode = d.m_currentMatchVisualizationMode; }
        Step($"behind {page}: stadium {stadium}; camera {State(cam)}; FM's view {(mode == null ? "none" : $"{mode.name}, {(mode.m_isActive ? "active" : "not active")}")}");
        if (!ready || cam == null) { Step("nothing tried: the stadium or its camera isn't there"); return; }
        _ours = cam; _mode = mode; _onAt = now; _ownFrames = 0; _lastFrame = Beat.Count; _byHand = false; _step = 1;
        if (cam.isActiveAndEnabled) { _mode = null; Step("the camera is on already"); return; }
        if (mode == null) { _byHand = true; Step("FM has no view yet; now the camera itself is switched on"); cam.enabled = true; }
        else { _wasActive = mode.m_isActive; Step("now FM's own switch"); BlackBox.Made(Part); mode.SetEnabledMainMatchCamera(true); _switched = true; }
        Step($"it is {State(cam)}");
    }
    private static bool _switched, _wasActive;

    private static void Done(string why)
    {
        _step = 0; _shownAt = -1; var cam = _ours; var mode = _mode; bool hand = _byHand, by = _switched; _ours = null; _mode = null; _byHand = _switched = false;
        if (hand && mode == null) foreach (var d in UnityEngine.Object.FindObjectsByType<CameraDirectorComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (d.m_currentMatchVisualizationMode is { } came && came != null && came.m_isActive) { Step($"{why}; FM has a view by now, the camera stays as FM has it: {State(cam)}"); return; }
        if (by && mode != null && mode.m_isActive && !_wasActive) { Step($"{why}; FM has taken its view up meanwhile, the camera stays as FM has it: {State(cam)}"); return; }
        Step($"{why}; now the camera is put back"); if (by && mode != null) mode.SetEnabledMainMatchCamera(false); if (hand && cam != null) cam.enabled = false; Step($"over: {State(cam)}");
    }

    // From the mouth on the side of FM's cameras, from further into it, and from the other side
    private static void Mouths(VisualElement root, string when)
    {
        foreach (var (name, behind, other) in new[] { ("near", 1f, false), ("deep", 5f, false), ("other", 1f, true) })
            foreach (var g in UnityEngine.Object.FindObjectsByType<FM.Match.Stadium.StadiumAPI>(FindObjectsSortMode.None))
            {
                var b = g.FieldBounds; Vector3 c = b.center, z = b.size, at = _cam.transform.position;
                if (MatchGroundPlan.Mouth((c.x, c.y, c.z), (z.x, z.y, z.z), (at.x, at.y, at.z), behind, other) is not { } s) { Step($"{when}, {name}: no field, {z.x:0} x {z.z:0}"); continue; }
                Step($"{when}, {name}: from {s.X:0.0},{s.Y:0.0},{s.Z:0.0} to {s.ToX:0.0},{s.ToY:0.0},{s.ToZ:0.0}"); var pic = Draw(root, out string how, s);
                try { Step($"{when}, {name}: {how}, {Light(pic):0.00} bright"); if (when == "before" && name == "near" && Light(pic) > 0.02f) MatchTunnel.Take(pic, ""); Write(pic, $"{DateTime.Now:MMdd-HHmmss}-{when}-{name}.png"); } finally { Free(pic); }
            }
    }
    private static unsafe void Write(RenderTexture pic, string file)
    {
        int w = pic.width, h = pic.height; var before = RenderTexture.active; var t = new Texture2D(w, h, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; var dots = new byte[w * h * 4];
        try { RenderTexture.active = pic; t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false); var raw = t.GetRawTextureData(); if (raw.Length != dots.Length) throw new InvalidOperationException($"{raw.Length} of {dots.Length}"); System.Runtime.InteropServices.Marshal.Copy(raw.Pointer + 4 * IntPtr.Size, dots, 0, dots.Length); }
        finally { RenderTexture.active = before; UnityEngine.Object.Destroy(t); }
        System.Threading.Tasks.Task.Run(() => { try { Directory.CreateDirectory(TrialDir); using (var f = File.Create(Path.Combine(TrialDir, file))) PngOut.Write(f, dots, w, h, false); Note($"trial: {file} is written"); } catch (Exception e) { Note($"trial: {file} not written: {Hover.FirstLine(e.Message)}"); } });
    }
}
