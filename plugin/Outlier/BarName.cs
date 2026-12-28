using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.33: the name of a player, club, competition or nation in the top bar has a panel of one width, so that FM's arrows stay where
// they are (navigation.py one_name_panel, .olr-nav-who). A name longer than its place there ("Saint Vincent and The Grenadines")
// gets smaller letters until all of it shows (Nathan 23 Dec 00:32: "names should never appear cut off").
//
// Rail asks: every frame for the half second after a page has begun, and at its four looks a second. A name is measured once.
internal static class BarName
{
    private sealed class One
    {
        public TextElement Te;
        public string Text;                  // the name its size was worked out for
        public float Full;                   // FM's size for it
        public bool Small;                   // its size is ours
    }

    private static readonly Dictionary<IntPtr, One> Rows = new();       // by the row of its kind; FM makes a row when it first shows it
    private static VisualElement _switch;
    private static int _errors, _lines;

    // FM has made another title bar, or closed the one there was
    internal static void NewBar() { Rows.Clear(); _switch = null; }

    internal static void Look(VisualElement bar)
    {
        if (_errors > 5 || bar == null) return;
        try
        {
            _switch ??= bar.Q("ViewedEntityTypeSwitch", (string)null);
            for (int i = 0, n = _switch?.hierarchy.childCount ?? 0; i < n; i++)
            {
                var row = _switch.hierarchy[i];
                if (row.style.display == DisplayStyle.None || !row.ClassListContains("olr-nav-who")) continue;
                if (!Rows.TryGetValue(row.Pointer, out var o))
                {
                    if (row.Q(null, "thematic-xs")?.TryCast<TextElement>() is not { } te) return;       // not filled yet
                    Rows[row.Pointer] = o = new One { Te = te };
                }
                Fit(o); return;              // one kind shows at a time
            }
        }
        catch (Exception e) { if (_errors++ < 3) Out.Line("barname: " + Settings.FirstLine(e.Message)); }
    }

    private static void Fit(One o)
    {
        var te = o.Te; string s = te.text;
        if (s == o.Text) return;
        if (string.IsNullOrEmpty(s)) { o.Text = s; return; }
        float room = te.layout.width, at = te.resolvedStyle.fontSize;    // the room is what the row leaves, whatever the name
        if (!(room > 0f) || !(at > 0f)) return;                          // not laid out yet: at the next look
        if (o.Full == 0f) o.Full = at;
        float need = te.MeasureTextSize(s, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
        float size = PitchFit.Size(o.Full, at, need, room - 1f);
        bool small = size < o.Full - 0.01f;
        if (small) te.style.fontSize = size; else if (o.Small) te.style.fontSize = new StyleLength(StyleKeyword.Null);
        if (small && _lines++ < 12) Out.Line($"barname: \"{s}\" needs {need * o.Full / at:0} of {room:0}: at {size:0.##} for {o.Full:0.##}");
        o.Small = small; o.Text = s;
    }
}
