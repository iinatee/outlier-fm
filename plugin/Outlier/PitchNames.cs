using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.23 (owner 23 Dec 00:32: "names should never appear cut off"): a player's name on the Tactics pitch stands on one line
// beside the hover icon. Nearly every name fits at its full size; one that doesn't gets smaller letters until all of it shows.
//
// The name bar is FM's switch between a player and an empty place, which pitch.py names OlrName. FM turns it when a place gets a
// player (Fade's hook), and that is where a name is met; nothing is searched for. The names met are looked at a few times a
// second (a swap changes the text in place), each measured once per name.
internal static class PitchNames
{
    private const string Bar = "OlrName", Name = "PlayerNameText";
    private const int Most = 160;            // three pitches with all their places, and then some
    private const float Every = 0.12f;

    private sealed class One
    {
        public TextElement Te;
        public string Text;                  // the name its size was worked out for
        public float Full;                   // FM's size for it
        public bool Small, Again;            // Small: we set its size. Again: look once more, at the size it was given
    }

    private static readonly List<One> All = new();
    private static readonly HashSet<IntPtr> Met = new();
    private static bool _fresh;
    private static float _next;
    private static int _errors, _lines, _done, _small, _waited;
    private static float _least;

    public static void NewSave() { All.Clear(); Met.Clear(); _fresh = false; }

    // from Fade's hook on FM turning a switch
    public static void Turned(BindableSwitchElement turner)
    {
        if (_errors > 5 || turner.name != Bar) return;
        var te = turner.Q(Name, (string)null)?.TryCast<TextElement>();
        if (te == null) return;              // the empty place's side
        _fresh = true; _waited = 0;
        PitchStill.Met(turner); PitchFaces.Met(turner); PitchFrame.Met(turner); TacticStars.Marker(turner);
        if (!Met.Add(te.Pointer)) return;
        if (All.Count >= Most) Thin();
        All.Add(new One { Te = te });
    }

    public static void Tick(float now)
    {
        if (All.Count == 0 || _errors > 5 || (!_fresh && now < _next)) return;
        _next = now + Every;
        try { Look(); }
        catch (Exception e) { _fresh = false; if (_errors++ < 3) Out.Line("pitchnames: " + Settings.FirstLine(e.Message)); }
    }

    private static void Look()
    {
        bool waiting = false;
        for (int i = 0; i < All.Count; i++)
        {
            var o = All[i]; var te = o.Te;
            if (te.panel == null) continue;  // FM keeps a page it left, and brings it back
            string s = te.text;
            if (s == o.Text && !o.Again) continue;
            if (string.IsNullOrEmpty(s)) { o.Text = s; continue; }
            float at = te.resolvedStyle.fontSize;
            if (!(te.layout.width > 0f) || !(at > 0f)) { if (te.areAncestorsAndSelfDisplayed) waiting = true; continue; }   // not laid out yet
            if (!o.Small && !o.Again) o.Full = at;
            float need = te.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
            float size = PitchFit.Size(o.Full, at, need);
            bool small = size < o.Full - 0.01f;
            if (small && Mathf.Abs(size - at) > 0.2f) { te.style.fontSize = size; o.Again = !o.Again; }
            else
            {
                if (!small && o.Small) te.style.fontSize = new StyleLength(StyleKeyword.Null);
                o.Again = false;
            }
            if (s != o.Text) { _done++; if (small) { _small++; _least = _least > 0f ? Mathf.Min(_least, size) : size; } }
            o.Small = small; o.Text = s;
        }
        _fresh = waiting && ++_waited < 60;  // every frame only while a page is opening
        if (!waiting && _done >= 11 && _lines < 12)
        {
            _lines++; Out.Line($"pitchnames: {_done} names fitted, {_small} with smaller letters" + (_small > 0 ? $" (the smallest {_least:0.##})" : ""));
            _done = _small = 0; _least = 0f;
        }
    }

    // the ones whose page is gone, oldest first
    private static void Thin()
    {
        for (int i = 0; i < All.Count && All.Count > Most / 2; )
            if (All[i].Te.panel == null) { Met.Remove(All[i].Te.Pointer); All.RemoveAt(i); } else i++;
        if (All.Count >= Most) { Met.Remove(All[0].Te.Pointer); All.RemoveAt(0); }
    }
}
