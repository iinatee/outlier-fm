using System;
using System.Collections.Generic;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-D09 part 2 (attempt 2). Verdict chips ("Performing much better than average") in narrow tiles cut their
// text. The datahub-look.uss wrap rule (0.7.38) did not take on the Portal DATA HUB tile (B10/09), so the chip
// label is wrapped inline here, and its chip may grow in height. The first chip seen is dumped (d09-chip) so the
// USS rule can be put right. Verdict chips are Data's (ownership.md); nothing else is touched. Logged as "chip:".
internal static class ChipWrap
{
    private static readonly HashSet<IntPtr> Done = new();
    private static int _notes;

    public static bool Wants(VisualElement e) => e.name == "Label" && e.parent != null && e.parent.ClassListContains("data_display-string-thematic-accent");

    public static void Notice(VisualElement label)
    {
        if (Done.Contains(label.Pointer)) return;
        var te = label as TextElement ?? label.TryCast<TextElement>();
        if (te == null) return;
        string txt = Fm.Text(te.text ?? "");
        if (!txt.StartsWith("Performing", StringComparison.OrdinalIgnoreCase)) return;
        if (Done.Count > 300) Done.Clear();
        Done.Add(label.Pointer);
        var chip = label.parent;
        var rs = te.resolvedStyle;
        if (_notes++ < 6)
            Out.Line($"chip: '{txt}' label {te.layout.width:0}x{te.layout.height:0} ws {rs.whiteSpace} overflow {te.resolvedStyle.textOverflow}, chip {chip.layout.width:0}x{chip.layout.height:0} in #{chip.parent?.name}");
        if (_notes == 1) Dump.Now("d09-chip", chip.parent?.parent ?? chip);
        te.style.whiteSpace = WhiteSpace.Normal;
        te.style.textOverflow = TextOverflow.Clip;
        te.style.flexShrink = 1;
        chip.style.height = StyleKeyword.Auto;
        chip.style.minHeight = 24;
        chip.style.flexShrink = 1;
        chip.style.paddingTop = 3; chip.style.paddingBottom = 3;
    }
}
