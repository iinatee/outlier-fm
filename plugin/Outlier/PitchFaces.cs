using System;
using System.Collections.Generic;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The players' pictures on the tactics pitches, sharper (owner 28 Dec 2026, of a player's box on Tactics: "can you make the player sharper").
//
// A picture there is 47 dots of the screen wide at 3440 and FM already shows one point of it on each dot: it makes a copy of just that
// size, filtered and sharpened (SI.UI.UIShaderMaterialEditor.Resample). How much depends on the size: most up to 32 dots, none from 96 on.
// So at 47 a face comes out softer than in a list. There is no room for a larger picture (FM's rows stand 77 units apart and a marker is 75
// high). FM's function takes an amount too: its own copy goes through it once more at the size it has, with the most FM gives any picture,
// and what comes out is put into the copy FM shows. The copy stays FM's: it is kept, shared and let go as before, and nothing is hooked.
//
// Never another texture than such a copy: FM names them "UI: <picture> <wide>x<high>", and they are at most 128 a side.
internal static class PitchFaces
{
    private const int Most = 160, AtOnce = 3;            // markers remembered; pictures in one look
    private const float Every = 0.12f, Again = 0.6f;     // between two looks; before a marker without a picture is searched again

    private sealed class One { public VisualElement Face; public UnityEngine.UIElements.Image Img; public int Done; public float At; }

    private static readonly List<One> All = new();
    private static readonly HashSet<IntPtr> Known = new();
    private static float _next;
    private static int _errors, _lines, _done;
    private static double _ms;
    private static bool? _can;

    public static void NewSave() { All.Clear(); Known.Clear(); }

    // from PitchNames: a place on a pitch has got a player
    public static void Met(VisualElement inside)
    {
        if (_errors > 2 || !Settings.On("SharpFaces")) return;
        try
        {
            VisualElement e = inside;
            for (int i = 0; e != null && i < 40; i++, e = e.parent) if (e.TryCast<FMPitchIndicator>() != null) break;
            var face = e?.Q("OlrFace", (string)null);
            if (face == null || !Known.Add(face.Pointer)) return;
            if (All.Count >= Most) Thin();
            All.Add(new One { Face = face });
        }
        catch (Exception x) { Fault(x); }
    }

    public static void Tick(float now)
    {
        if (All.Count == 0 || _errors > 2 || now < _next) return;
        _next = now + Every;
        try { Look(now); }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now)
    {
        int n = 0;
        for (int i = 0; i < All.Count && n < AtOnce; i++)
        {
            var o = All[i];
            if (o.Face.panel == null) continue;          // FM keeps a page it left, and brings it back
            var tex = o.Img != null && o.Img.panel != null ? o.Img.image : null;
            if (tex == null || !o.Img.areAncestorsAndSelfDisplayed)
            {
                if (now < o.At) continue;
                o.At = now + Again; o.Img = o.Face.areAncestorsAndSelfDisplayed ? Picture(o.Face, 0) : null;
                tex = o.Img?.image; if (tex == null) continue;
            }
            int id = tex.GetInstanceID();
            if (id == o.Done) continue;
            o.Done = id;
            string name = tex.name;
            if (!FaceSharp.Ours(name, tex.width, tex.height)) continue;
            n++; Sharpen(tex.TryCast<Texture2D>(), name);
        }
        if (n < AtOnce && _done >= 11 && _lines < 8)
        {
            _lines++; Out.Line($"pitchfaces: {_done} pictures sharpened, {_ms / _done:0.00} ms each"); _done = 0; _ms = 0;
        }
    }

    private static void Sharpen(Texture2D copy, string name)
    {
        if (copy == null || !(_can ??= UIShaderMaterialEditor.IsResampleSupported)) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        // FM's "no colours to swap": an empty one of its own kind, all zero
        IntPtr kind = Il2CppClassPointerStore<Il2CppSystem.Nullable<RecolourColours>>.NativeClassPtr;
        if (kind == IntPtr.Zero) { _can = false; Out.Line("pitchfaces: FM's colours are not as they were; pictures stay as FM makes them"); return; }
        var none = new Il2CppSystem.Nullable<RecolourColours>(IL2CPP.il2cpp_object_new(kind));
        int w = copy.width, h = copy.height;
        var sharp = UIShaderMaterialEditor.Resample(copy, new Rect(0f, 0f, 1f, 1f), new Vector2Int(w, h), none, new Il2CppSystem.Nullable<float>(FaceSharp.Amount));
        if (sharp == null) return;
        try
        {
            if (sharp.width != w || sharp.height != h || sharp.graphicsFormat != copy.graphicsFormat || sharp.mipmapCount != copy.mipmapCount) return;
            Graphics.CopyTexture(sharp, copy);
            copy.name = name + FaceSharp.Mark;           // the pitches share a copy: once is enough
            _done++;
        }
        finally { UnityEngine.Object.Destroy(sharp); }
        _ms += (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
    }

    // the picture that shows: FM's template has one place for a real photo and others for faces it draws
    private static UnityEngine.UIElements.Image Picture(VisualElement e, int deep)
    {
        if (e == null || deep > 24 || e.resolvedStyle.display == DisplayStyle.None) return null;
        var img = e.TryCast<UnityEngine.UIElements.Image>();
        if (img != null && img.image != null) return img;
        for (int i = 0, n = e.hierarchy.childCount; i < n; i++) if (Picture(e.hierarchy[i], deep + 1) is { } hit) return hit;
        return null;
    }

    // the ones whose page is gone, oldest first
    private static void Thin()
    {
        for (int i = 0; i < All.Count && All.Count > Most / 2; )
            if (All[i].Face.panel == null) { Known.Remove(All[i].Face.Pointer); All.RemoveAt(i); } else i++;
        if (All.Count >= Most) { Known.Remove(All[0].Face.Pointer); All.RemoveAt(0); }
    }

    private static void Fault(Exception e) { if (_errors++ < 3) Out.Line("pitchfaces: " + Settings.FirstLine(e.Message)); }
}
