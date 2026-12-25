using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What was changed on the Instructions pop-up of a match (matchinstructions.py): at the foot in words, beside each instruction "Was ..."
// with a light edge round the choice it had. CardCancel.cs, which writes down what is set before the first press, says what differs
// from that and calls this only when something on the card has changed. FM puts changes in at the next break in play, so what was
// chosen a moment ago can still be seen and taken back.
internal static class MatchChanges
{
    // an instruction on the card and its choices: Radio, or Places (FM's buttons for places on the pitch)
    internal sealed class Part
    {
        public VisualElement Root, Edged; public SIRadioGroup Radio; public SIButton[] Places; public Label Badge; public string Was = "";
    }

    private static Color Edge => KeyFindings.Hex(0x8FB4E0); private static Color Fill => KeyFindings.Hex(0x3F6699);

    internal static Part Of(VisualElement root, SIRadioGroup radio, SIButton[] places) => new() { Root = root, Radio = radio, Places = places };

    // before the first press: FM's words for what is set
    internal static void Before(Part p, int at) => p.Was = Words(p, at);

    // was: for each part the choice it had, -1 where it has that still
    internal static void Show(VisualElement card, IReadOnlyList<Part> parts, IReadOnlyList<int> was, IReadOnlyList<int> now)
    {
        var all = new List<ChangesRule.Change>();
        for (int i = 0; i < parts.Count; i++)
        {
            var p = parts[i]; bool other = was[i] >= 0;
            if (other) all.Add(new(Name(p), p.Was, Words(p, now[i])));
            Mark(p, other ? Choice(p, was[i]) : null, other ? ChangesRule.Was(p.Was) : "");
        }
        Foot(card, all);
    }

    private static void Mark(Part p, VisualElement edged, string words)
    {
        if (p.Edged != null && p.Edged.Pointer != edged?.Pointer) Round(p.Edged, null);
        if (edged != null) Round(edged, Edge);
        p.Edged = edged;
        if (words == "") { if (p.Badge != null) p.Badge.style.display = DisplayStyle.None; return; }
        if (p.Badge == null || p.Badge.panel == null)
        {
            if (p.Root.Q("OlrPartHead", (string)null) is not { } head) return;            // the full-backs' runs have their name beside the choices: no room
            p.Badge = KeyFindings.Lbl(head, "", 12f, Color.white, true);
            var s = p.Badge.style; s.backgroundColor = Fill; s.marginLeft = 9; s.paddingLeft = 8; s.paddingRight = 8; s.height = 19; s.flexShrink = 0;
            s.unityTextAlign = TextAnchor.MiddleCenter; s.whiteSpace = WhiteSpace.NoWrap; KeyFindings.Radius(p.Badge, 9.5f);
        }
        p.Badge.text = words; p.Badge.style.display = DisplayStyle.Flex;
    }

    private static void Round(VisualElement e, Color? c)
    {
        StyleColor to = c is { } x ? new StyleColor(x) : new StyleColor(StyleKeyword.Null);
        e.style.borderTopColor = to; e.style.borderRightColor = to; e.style.borderBottomColor = to; e.style.borderLeftColor = to;
    }

    private static void Foot(VisualElement card, List<ChangesRule.Change> all)
    {
        if (card.Q("OlrChanges", (string)null) is not { } still || still.hierarchy.parent is not { } foot) return;
        var count = foot.Q("OlrChangeCount", (string)null)?.TryCast<Label>(); var list = foot.Q("OlrChangeList", (string)null)?.TryCast<Label>();
        if (count == null || list == null)
        {
            count = KeyFindings.Lbl(foot, "", 14f, Color.white, true); count.name = "OlrChangeCount"; list = KeyFindings.Lbl(foot, "", 14f, KeyFindings.Hex(Olr.Soft)); list.name = "OlrChangeList";
            count.style.marginRight = 12; count.style.flexShrink = 0; count.style.whiteSpace = WhiteSpace.NoWrap; list.style.whiteSpace = WhiteSpace.NoWrap;
            list.PlaceBehind(still); count.PlaceBehind(list);
        }
        bool any = all.Count > 0;
        still.style.display = any ? DisplayStyle.None : DisplayStyle.Flex;
        count.style.display = list.style.display = any ? DisplayStyle.Flex : DisplayStyle.None;
        count.text = ChangesRule.Count(all.Count); list.text = ChangesRule.List(all);
    }

    private static VisualElement Choice(Part p, int at) =>
        p.Places != null ? at < p.Places.Length ? p.Places[at] : null : p.Radio?.m_radioButtons is { } b && at < b.Count ? b[at] : null;

    private static string Name(Part p) => Text(p.Root.Q("OlrOpen", (string)null), 0);

    // steps have no words of their own: FM's word for the one that is set stands beside the name
    private static string Words(Part p, int at)
    {
        if (at < 0) return "";
        string s = Text(Choice(p, at), 0);
        return s != "" ? s : p.Root.Q("OlrValue", (string)null)?.TryCast<TextElement>()?.text ?? "";
    }

    private static string Text(VisualElement e, int deep)
    {
        if (e == null || deep > 8) return "";
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return t.text.Trim();
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], deep + 1) is { Length: > 0 } s) return s;
        return "";
    }
}
