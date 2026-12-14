using System;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D09 part 2 (attempt 4, Reviewer 14 Dec 04:1x). FM's verdict chip in a narrow tile (Portal > DATA HUB) cut
// "Performing much better than average" to "Performing much bett...". A wrapped label never grows its row chip
// (UI Toolkit does not re-measure a shrunk text), and growing would push the description out of the tile anyway.
// So the chip stays ONE line and, only where the full text does not fit, drops the "Performing " FM repeats
// elsewhere: "Much better than average". Wide chips keep FM's text. Runs every census pass (FM may rebind the
// text); a no-op once the text fits. Verdict chips are Data's (ownership.md). Logged as "chip:".
internal static class ChipWrap
{
    private static int _notes;
    private static bool _dumped;

    public static bool Wants(VisualElement e) => e.name == "Label" && e.parent != null && e.parent.ClassListContains("data_display-string-thematic-accent");

    public static void Notice(VisualElement label)
    {
        var te = label.TryCast<TextElement>();
        if (te == null) return;
        string txt = te.text ?? "";
        if (!txt.StartsWith("Performing ", StringComparison.OrdinalIgnoreCase)) return;
        float room = te.layout.width;
        if (float.IsNaN(room) || room < 20) return;   // not laid out yet: next census pass
        var need = te.MeasureTextSize(txt, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined);
        if (need.x <= room + 0.5f) return;            // fits: FM's full text stays
        string rest = txt.Substring(11).Trim();
        if (rest.Length == 0) return;
        string shortTxt = char.ToUpperInvariant(rest[0]) + rest.Substring(1);
        te.style.whiteSpace = WhiteSpace.NoWrap;      // one line; FM's ellipsis stays as the safety net
        te.text = shortTxt;
        if (_notes < 6 || !_dumped)
        {
            var chip = label.parent;
            label.schedule.Execute(new Action(() =>
            {
                try
                {
                    if (_notes++ < 6)
                        Out.Line($"chip: '{txt}' ({need.x:0} px) did not fit {room:0} px -> '{te.text}' ({te.MeasureTextSize(te.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x:0} px); label {te.layout.width:0}x{te.layout.height:0}, chip {chip.layout.width:0}x{chip.layout.height:0}");
                    if (!_dumped) { _dumped = true; Dump.Now("d09-chip-3", chip.parent?.parent ?? chip); }
                }
                catch { }
            }));
        }
    }
}
