using System;
using SI.Bindable;
using SI.UI;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The buttons of FM's plain questions (messages.py sets the window out). Two of the four stand in templates FM uses all over the game, so they are
// dressed here, each time the window opens: the main one in the page's blue, the others with the line of every button of ours. What they do, and
// their light under the mouse, stays FM's. (Nathan 25 Dec 2026, on 0.35, of Load Game: "Uses FM screen"; screens/fm-windows/v1.) Log: "modal:".
internal static class ModalLook
{
    internal const string Panel = "GenericModalDialog";
    private static int _notes;

    internal static void Opened(VisualElement panel)
    {
        int n = 0;
        foreach (string which in new[] { "primary", "secondary", "tertiary", "quaternary" })
        {
            var at = panel.Q("si-visible-" + which, (string)null); if (at == null || First(at, 0) is not { } b) continue; n++;
            var s = b.style; s.minHeight = 46; s.flexGrow = 1; s.alignSelf = Align.Stretch; s.width = StyleKeyword.Auto; s.height = StyleKeyword.Auto; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0; s.justifyContent = Justify.Center; s.alignItems = Align.Center; s.maxWidth = StyleKeyword.None;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = Olr.Chip; s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = 1;
            if (which == "primary") { b.AddToClassList("olr-yes"); Plain(b); }
            else s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = Hex(Olr.ActionEdge);
            // long words take a second line, they are never cut
            if (b.Q("text", (string)null) is { } t) { t.style.whiteSpace = WhiteSpace.Normal; t.style.unityTextAlign = UnityEngine.TextAnchor.MiddleCenter; t.style.flexShrink = 1; t.style.marginLeft = t.style.marginRight = 8; }
        }
        if (_notes++ < 12) Out.Line($"modal: a question of FM's: \"{(panel.Q("dialog-title", (string)null)?.TryCast<TextElement>()?.text ?? "").Trim()}\", {n} buttons dressed");
    }

    private static SIButton First(VisualElement e, int depth)
    {
        if (e.TryCast<SIButton>() is { } b) return b;
        for (int i = 0; depth < 6 && i < e.hierarchy.childCount; i++) if (First(e.hierarchy[i], depth + 1) is { } hit) return hit;
        return null;
    }
    // without FM's gradient over the blue
    private static void Plain(VisualElement b) { for (int i = 0; i < b.hierarchy.childCount; i++) if (b.hierarchy[i].TryCast<SIGradient>() is { } g) g.style.display = DisplayStyle.None; }
}
