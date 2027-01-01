using System;
using System.Collections.Generic;
using FM.UI;
using UnityEngine;
using UnityEngine.UIElements;
using R = Outlier.PitchFrameRule;

namespace Outlier;

// The frame of the players' pictures on the tactics pitches: round as the template has it, or upright (owner 1 Jan 2027: "an option to change it to a
// rectangle to fit this commonly used style"; Preferences > Outlier > Display > Player pictures). While it is round nothing is done here.
//
// The upright frame is OlrPerson, which stands round FM's picture and has no look of its own; the picture in it stays square, as FM's template needs it.
// Going back writes the template's values out: an inline value that is only taken away comes back as the sheets have it, not as the template does.
internal static class PitchFrame
{
    private const int Most = 160;

    private static readonly List<(VisualElement Face, bool[] Upright)> All = new();
    private static readonly HashSet<IntPtr> Known = new();
    private static bool _now;
    private static int _errors, _lines;

    internal static bool Upright => Display.Frame.Is("rectangle");

    public static void NewSave() { All.Clear(); Known.Clear(); }

    // from PitchNames: a place on a pitch has got a player
    public static void Met(VisualElement inside)
    {
        if (_errors > 2) return;
        try
        {
            VisualElement e = inside;
            for (int i = 0; e != null && i < 40; i++, e = e.parent) if (e.TryCast<FMPitchIndicator>() != null) break;
            var face = e?.Q("OlrFace", (string)null);
            if (face == null || !Known.Add(face.Pointer)) return;
            if (All.Count >= Most) Thin();
            var one = (face, new bool[1]); All.Add(one); Put(one);
        }
        catch (Exception x) { Fault(x); }
    }

    // the choice was changed, taken back, or read from a saved one
    public static void Tick()
    {
        if (_now == Upright || _errors > 2) return;
        _now = Upright;
        try { foreach (var one in All) Put(one); }
        catch (Exception x) { Fault(x); }
    }

    private static void Put((VisualElement Face, bool[] Upright) one)
    {
        bool up = Upright; if (one.Upright[0] == up) return;
        var frame = one.Face.Q("OlrPerson", (string)null); var pic = frame?.Q("PersonPicture", (string)null); if (pic == null) return;
        one.Upright[0] = up;
        var f = one.Face.style; f.width = up ? R.Wide : R.Face; f.height = up ? R.High : R.Face;

        var s = frame.style; s.overflow = up ? Overflow.Hidden : Overflow.Visible;
        if (up) { s.width = R.Wide; s.height = R.High; s.backgroundColor = Ground; Edge(frame); }
        else { s.width = StyleKeyword.Auto; s.height = StyleKeyword.Auto; s.backgroundColor = Color.clear; }
        Lines(s, up ? R.Edge : 0, up); Corners(s, up ? R.Round : 0, up);

        s = pic.style; float side = up ? R.Side : R.Face;
        s.width = side; s.height = side; s.maxWidth = side; s.maxHeight = side; s.left = up ? R.Left : 0; s.top = up ? R.Top : 0;
        s.backgroundColor = up ? Color.clear : Ground; Lines(s, up ? 0 : R.Edge, false); Corners(s, up ? 0 : R.Face / 2, false);

        // FM's button over the picture has the ring under the mouse; the pencil stands on the picture's edge, as high as before
        if (one.Face.Q("shirt-player-instruction-button", (string)null) is { } button) Corners(button.style, up ? R.Round : R.Face / 2, up);
        if (one.Face.Q("OlrPencil", (string)null) is { } pencil) { pencil.style.right = up ? R.PencilBeside : R.Pencil; pencil.style.bottom = up ? R.PencilOver : R.PencilUp; }
        if (up && _lines++ == 0) Out.Line("pitchframe: player pictures on the pitch stand upright");
    }

    // what has the ring round a player's picture (MatchShapeHurt colours it), and its own colour again
    internal static VisualElement Ring(VisualElement face) => face.Q(Upright ? "OlrPerson" : "PersonPicture", (string)null);
    internal static void Edge(VisualElement ring) => Edge(ring, KeyFindings.Plain(Olr.FaceRing, R.RingInk));
    internal static void Edge(VisualElement ring, Color c) { var s = ring.style; s.borderTopColor = c; s.borderRightColor = c; s.borderBottomColor = c; s.borderLeftColor = c; }

    private static Color Ground => KeyFindings.Plain(Olr.FaceGround);
    // open: nothing at the foot, which is behind the box under it
    private static void Lines(IStyle s, float w, bool open) { s.borderTopWidth = w; s.borderRightWidth = w; s.borderLeftWidth = w; s.borderBottomWidth = open ? 0 : w; }
    private static void Corners(IStyle s, float r, bool open) { s.borderTopLeftRadius = r; s.borderTopRightRadius = r; s.borderBottomLeftRadius = open ? 0 : r; s.borderBottomRightRadius = open ? 0 : r; }

    // the ones whose page is gone, oldest first
    private static void Thin()
    {
        for (int i = 0; i < All.Count && All.Count > Most / 2; )
            if (All[i].Face.panel == null) { Known.Remove(All[i].Face.Pointer); All.RemoveAt(i); } else i++;
        if (All.Count >= Most) { Known.Remove(All[0].Face.Pointer); All.RemoveAt(0); }
    }

    private static void Fault(Exception e) { if (_errors++ < 3) Out.Line("pitchframe: " + Settings.FirstLine(e.Message)); }
}
