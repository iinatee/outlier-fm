using System;
using FM.Match.Camera;
using FM.Match.Stadium;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's stadium from the mouth of the tunnel, for the interview before and after the match (MatchTunnel.cs). Taken with FM's own camera, which is on from Team News to the kick-off and draws
// by itself (two runs in FM, 2 Jan 2027: no fault, no flash, 3 to 4 ms):
//
//  * While FM shows the teams coming out, after the last page before the match: nobody stands before the tunnel then. This is the one that is kept.
//  * Behind Team News, Team Talk or the interview, and only where there is none of this ground yet, so that the first match at a ground has it before the kick-off too. FM looks straight down
//    without any perspective there (an orthographic camera): in the first two runs that gave a picture from under the grass. Draw gives the camera a perspective for that one picture.
//  * Never in a highlight or a replay: a pitchside monitor stood before the tunnel in one, and the black picture took the place of the good one. What isn't grass in its lower part
//    (TunnelArt.Clear) is never kept, wherever it comes from.
internal static partial class MatchGround
{
    private const float Calm = 1, Soon = 0.3f, Again = 0.5f; private const int Out_ = 8, Behind = 2;
    private static float _mouthOf = -1, _waits = -1; private static int _outs, _behinds; private static bool _begun, _mouthIs, _mouthOff; private static VisualElement _panel; private static StadiumAPI _api;

    // Every beat. whole: everything FM shows, while a page of ours before the match covers it, else null
    internal static void FromTunnel(VisualElement whole, float now)
    {
        if (_mouthOff || !MatchMode.Live || !Settings.On("MatchGround")) return;
        try
        {
            if (_mouthOf < 0 || _mouthOf <= MatchMode.EndedAt) { _mouthOf = now; _waits = -1; _outs = _behinds = 0; _begun = _mouthIs = false; _panel = null; _api = null; }
            if (_begun || _mouthIs) return;
            if (whole != null)
            {
                if (_panel == null) _waits = -1; _panel = whole; if (_behinds >= Behind || !MatchTunnel.Lacks) { _waits = now; return; }
                if (_waits < 0) _waits = now; if (now - _waits < Calm) return; _waits = now; _behinds++; if (Built()) Mouth(true); return;
            }
            // a page went: FM's own view, or the next page in a moment
            if (_panel?.panel == null || _outs >= Out_) return; if (!_bare) { _bare = true; _waits = now; }
            if (now - _waits < (_outs == 0 ? Soon : Again)) return; _waits = now; if (Mouth(false)) _outs++;
        }
        catch (Exception e) { _mouthOff = true; Note($"from the tunnel, off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
        finally { if (whole != null) _bare = false; }
    }
    private static bool _bare;

    private static bool Built()
    {
        if (_api == null) _api = UnityEngine.Object.FindFirstObjectByType<StadiumAPI>(); if (_api == null || !_api.HasInitialised()) return false; var c = _api.m_crowdController; return c == null || !c.m_isBuilding;
    }
    // Whether FM's camera was asked for one
    private static bool Mouth(bool behind)
    {
        if (!Built()) return false; Camera cam = null; foreach (var d in UnityEngine.Object.FindObjectsByType<CameraDirectorComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (d.m_mainMatchCamera != null) cam = d.m_mainMatchCamera;
        // one that is off is never asked for a picture (MatchGround.cs). Between two pages FM still looks straight down: that isn't the teams coming out
        if (cam == null || !cam.isActiveAndEnabled || !behind && cam.orthographic) return false;
        var b = _api.FieldBounds; Vector3 c = b.center, z = b.size; if (MatchGroundPlan.Mouth((c.x, c.y, c.z), (z.x, z.y, z.z), 1) is not { } from) { Note($"from the tunnel: no field, {z.x:0} x {z.z:0}"); return true; }
        RenderTexture pic = null; var was = _cam; _cam = cam;
        try { bool flat = cam.orthographic; pic = Draw(_panel, out string how, from); bool took = MatchTunnel.Take(pic, !behind); _mouthIs = took && !behind; Note($"the stadium from the tunnel, {(behind ? "behind a page" : "as the teams come out")}{(flat ? ", FM's camera without perspective" : "")}, {how}, {Light(pic):0.00} bright{(took ? "" : ": something is before it or the grass is missing, not kept")}"); }
        finally { _cam = was; if (pic != null) Free(pic); }
        return true;
    }
}
