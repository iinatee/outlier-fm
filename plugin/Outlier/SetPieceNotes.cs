using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.18: the words under each graph of Data Hub > Set Piece Analysis (SetPieceText), in place of FM's one sentence and Outlier's short
// verdict. They are put into the tile's own column, under the graph, once the graph is drawn (InsightPlot.Chrome, ZoneMaps), and again
// only when they say something else. The room for them is the skin's (setpieces.py, ultrawide.uss): FM's own page has none, and gets none.
// The mouse goes through them: a click opens the graph as anywhere in its tile.
internal static class SetPieceNotes
{
    private const string Row = "olr-fullrow", Name = "olr-note";
    private static int _faults, _notes;

    internal static bool On => _faults < 3 && Settings.On("SetPieceNotes");

    // Is this graph one of that page's row?
    internal static bool Page(VisualElement e)
    {
        for (int i = 0; e != null && i < 60; e = e.hierarchy.parent, i++) if (e.ClassListContains(Row)) return true;
        return false;
    }

    // The words under the graph in this column, null: none. True: they stand there.
    internal static bool Put(VisualElement column, SetPieceText.Note? note)
    {
        if (column == null) return false;
        try
        {
            VisualElement box = null;
            for (int i = column.hierarchy.childCount - 1; i >= 0 && box == null; i--) if (column.hierarchy[i].name == Name) box = column.hierarchy[i];
            if (note is not { } n) { box?.RemoveFromHierarchy(); return false; }
            if (box != null && Same(box, n)) return true;
            if (box == null)
            {
                box = new VisualElement { name = Name, pickingMode = PickingMode.Ignore };
                box.style.flexShrink = 0f;
                box.style.alignSelf = Align.Stretch;
                column.hierarchy.Add(box);
            }
            box.Clear();
            Part(box, "What it shows", n.Shows, 0xA9B3C0);
            Part(box, "What it says about you", n.Says, 0xE3E8EE);
            Part(box, "Worth trying", n.Try, 0xE3E8EE);
            if (_notes++ < 8) Out.Line("setpieces: " + n.Says + (n.Try == "" ? "" : " | " + n.Try));
            return true;
        }
        catch (Exception e) { Fault(e); return false; }
    }

    // A heading and its text for each part that has one
    private static bool Same(VisualElement box, SetPieceText.Note n)
    {
        int at = 1;
        foreach (var s in new[] { n.Shows, n.Says, n.Try })
        {
            if (s == "") continue;
            if (at >= box.childCount || box[at].TryCast<Label>()?.text != s) return false;
            at += 2;
        }
        return at == box.childCount + 1;
    }

    private static void Part(VisualElement box, string head, string text, uint ink)
    {
        if (string.IsNullOrEmpty(text)) return;
        var h = KeyFindings.Lbl(box, head, 12f, KeyFindings.Hex(0x8792A0), true);
        if (box.childCount > 1) h.style.marginTop = 9f;
        var l = KeyFindings.Lbl(box, text, 14f, KeyFindings.Hex(ink));
        l.style.marginTop = 1f;
        l.style.whiteSpace = WhiteSpace.Normal;
        h.style.unityTextAlign = l.style.unityTextAlign = TextAnchor.UpperLeft;      // FM's column centres its texts
    }

    // The box maps: FM's sentence stands in #State beside the map's holder, in #Frame
    private static VisualElement Frame(VisualElement pitch, out VisualElement state)
    {
        state = null;
        for (var a = pitch?.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            if (a.name == "layout-tile-base-container") return null;
            if (a.name != "Frame") continue;
            for (int i = 0; i < a.hierarchy.childCount; i++) if (a.hierarchy[i].name == "State") { state = a.hierarchy[i]; return a; }
        }
        return null;
    }

    // FM's sentence out of the way before the first frame; back when FM gets its map back
    internal static void Quiet(VisualElement pitch, bool on)
    {
        try
        {
            if (on && (!On || !Page(pitch))) return;
            var column = Frame(pitch, out var state);
            if (column == null) return;
            if (on) { state.style.display = DisplayStyle.None; return; }
            Put(column, null);
            state.style.display = StyleKeyword.Null;
        }
        catch (Exception e) { Fault(e); }
    }

    internal static void Under(VisualElement pitch, float[] won)
    {
        try
        {
            if (!On || !Page(pitch)) return;
            var column = Frame(pitch, out var state);
            if (column == null) return;
            VisualElement tile = column;
            while (tile != null && tile.name != "layout-tile-base-container") tile = tile.hierarchy.parent;
            string title = Projection.TitleOf(tile).ToUpperInvariant();
            bool? own = title.Contains("OWN BOX") ? true : title.Contains("OPPOSITION") ? false : null;
            state.style.display = Put(column, SetPieceText.Contacts(own, won)) ? DisplayStyle.None : StyleKeyword.Null;
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("setpieces: " + Settings.FirstLine(e.Message));
    }
}
