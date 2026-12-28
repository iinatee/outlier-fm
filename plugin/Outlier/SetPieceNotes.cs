using System;
using System.Collections.Generic;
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
            Called(column, note?.Name ?? "");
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
            Part(box, n.Shows, 13f, Olr.Mute);
            Part(box, n.Says, 14f, Olr.Text);
            if (_notes++ < 8) Out.Line("setpieces: " + n.Says);
            return true;
        }
        catch (Exception e) { Fault(e); return false; }
    }

    // What it shows, dimmer, and under it what it says about the club
    private static bool Same(VisualElement box, SetPieceText.Note n)
    {
        int at = 0;
        foreach (var s in new[] { n.Shows, n.Says })
        {
            if (s == "") continue;
            if (at >= box.childCount || box[at++].TryCast<Label>()?.text != s) return false;
        }
        return at == box.childCount;
    }

    private static void Part(VisualElement box, string text, float size, uint ink)
    {
        if (string.IsNullOrEmpty(text)) return;
        var l = KeyFindings.Lbl(box, text, size, KeyFindings.Hex(ink));
        if (box.childCount > 1) l.style.marginTop = 5f;
        l.style.whiteSpace = WhiteSpace.Normal;
        l.style.unityTextAlign = TextAnchor.UpperLeft;                       // FM's column centres its texts
    }

    // In the title's row, not in FM's own text's place, which is only as wide as FM's name (0.19.0: "Chances we give aw"). The figure stands
    // in the graph's own head.
    // The graph's name as drawn, over FM's own, which stays (what the graph is, is read from it)
    internal static void Called(VisualElement inTile, string words)
    {
        VisualElement tile = inTile;
        for (int i = 0; tile != null && tile.name != "layout-tile-base-container" && i < 30; i++) tile = tile.hierarchy.parent;
        var fm = tile?.Q("title-text", (string)null); var up = fm?.hierarchy.parent;
        if (up == null) return;
        var frame = tile.Q("title area frame", (string)null);
        if (frame == null) return;
        Label ours = null;
        for (int i = 0; i < frame.hierarchy.childCount && ours == null; i++) if (frame.hierarchy[i].name == Titled) ours = frame.hierarchy[i].TryCast<Label>();
        if (words == "") { ours?.RemoveFromHierarchy(); fm.style.opacity = StyleKeyword.Null; return; }
        if (ours == null)
        {
            ours = KeyFindings.Lbl(frame, "", 14f, KeyFindings.Hex(Olr.Accent), true); ours.name = Titled;
            var s = ours.style; s.position = Position.Absolute; s.top = 0f; s.bottom = 0f; s.unityTextAlign = TextAnchor.MiddleLeft; s.whiteSpace = WhiteSpace.NoWrap; s.letterSpacing = 0.3f;
        }
        fm.style.opacity = 0f;
        if (ours.text != words) ours.text = words;
    }

    private const string Titled = "olr-sp-name";
    private static readonly List<(VisualElement Pitch, float[] Won)> Drawn = new();

    // The analyst's sentences have been read (again): what stands under the boxes is read against them
    internal static void Again()
    {
        Drawn.RemoveAll(d => d.Pitch.panel == null);
        foreach (var (pitch, won) in Drawn.ToArray()) Under(pitch, won);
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
            if (!Drawn.Exists(d => d.Pitch.Pointer == pitch.Pointer && ReferenceEquals(d.Won, won))) { Drawn.RemoveAll(d => d.Pitch.Pointer == pitch.Pointer); Drawn.Add((pitch, won)); }
            var note = SetPieceText.Contacts(own, won);
            if (own == false && SetPieceKinds.Contacts(won, SetPiecePage.Now) is { } says) note = note with { Says = says };
            state.style.display = Put(column, note) ? DisplayStyle.None : StyleKeyword.Null;
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 3) Out.Line("setpieces: " + Settings.FirstLine(e.Message));
    }
}
