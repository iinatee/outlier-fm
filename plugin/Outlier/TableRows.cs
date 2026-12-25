using System;
using System.Collections.Generic;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The height of the rows in FM's tables (Preferences > Outlier; Display.RowOf says how high). Every page's own table, not the small ones in
// tiles, whose rows are made to fit their tile. FM has two kinds:
// - One number for all rows (FixedElementSize, and one for a controller), which it can be given again at any time; it lays the rows out anew.
// - No number (DynamicElements: Squad, the youth teams, about 260 more, all missed until 0.35): each row is as high as what is in it, and FM
//   follows the height it turns out to have. There the rows' holder gets a class of ours with the most or the least height of a row, so that it
//   holds for the rows FM makes later too. How high a row is by itself is read off the rows, once for each table and set of columns.
// A table is seen as FM fills it, which is before its page is shown (Fade). Normal: nothing is touched.
internal static class TableRows
{
    private sealed class T
    {
        public StreamedListView L; public float At, Next, Fm, FmPad, Seen; public bool Asked, Changed;
        public VisualElement View; public string Class, Key;       // the second kind: the rows' holder, the class on it, and for which columns
    }
    private const float MinW = 600, MinH = 280, Wait = 2;
    private static readonly List<T> All = new();
    private static readonly Dictionary<string, float> Own = new();     // the height of a row by itself, by table and columns
    private static int _version = 1, _notes, _errors, _skipped;
    private static float _look;
    private static string _now = "normal";

    // Every table FM fills (Calm's hook). Kept with Normal too, so that a change reaches the page behind Preferences.
    internal static void Bound(StreamedListView l)
    {
        if (l == null || _errors > 5 || MatchMode.Live) return;
        foreach (var t in All) if (t.L.Pointer == l.Pointer) { t.At = Time.realtimeSinceStartup; t.Asked = false; t.Next = 0; return; }
        if (l.TryCast<StreamedTable>() == null) return;
        // room for it: those not on screen go first; one that goes has FM's height again, which is read anew if it is ever filled again
        if (All.Count >= 60) All.RemoveAll(t => { try { if (t.L.panel != null) return false; Back(t); } catch { } return true; });
        if (All.Count >= 60) { try { Back(All[0]); } catch { } All.RemoveAt(0); }
        All.Add(new T { L = l, At = Time.realtimeSinceStartup });
    }

    internal static void Tick(float now)
    {
        if (_version != Display.Version) { _version = Display.Version; if (_now != Display.Rows.Now) { _now = Display.Rows.Now; foreach (var t in All) { t.Asked = false; t.At = now; t.Next = 0; } } }
        bool look = now >= _look; if (look) _look = now + 0.5f;
        for (int i = All.Count - 1; i >= 0; i--)
        {
            var t = All[i];
            if (t.Asked && !(look && t.Key != null && _now != "normal")) continue;
            try
            {
                if (t.Asked) { if (t.L.panel == null || Columns(t) == t.Key) continue; t.Asked = false; t.At = now; t.Next = 0; }      // other columns: other rows
                if (now < t.Next) continue;
                // a page FM keeps out of sight waits until it is back
                if (t.L.panel == null) t.At = now;
                bool own = t.Class != null || t.L.DynamicElements;
                t.Asked = own ? Follow(t, now) : Fit(t);
                // not found out yet: at once at first, then now and then (a page out of sight has no size, a table may stay empty for long)
                if (!t.Asked && now - t.At > Wait) t.Next = Math.Max(t.Next, now + 0.25f);
            }
            catch (Exception e) { All.RemoveAt(i); try { Back(t); } catch { } if (_errors++ < 3) Out.Line("tablerows: " + Settings.FirstLine(e.Message)); }
        }
    }

    private static void Back(T t)
    {
        Off(t);
        if (!t.Changed) return;
        t.L.FixedElementSize = t.Fm; t.L.FixedElementSizeControllerOrTouch = t.FmPad; t.L.ApplyResolvedElementSize(true); t.Changed = false;
    }

    private static void Off(T t) { if (t.Class != null) t.View?.RemoveFromClassList(t.Class); t.Class = null; }

    // 1: large enough, 0: a tile's, -1: not laid out yet
    private static int Large(T t)
    {
        var b = t.L.layout;
        if (float.IsNaN(b.width) || b.width < 1 || b.height < 1) return -1;
        if (b.width >= MinW && b.height >= MinH) return 1;
        if (_skipped++ < 12) Out.Line($"tablerows: {t.L.name} {b.width:0} x {b.height:0}: a small table, rows left as they are");
        return 0;
    }

    // A table with one number for its rows. True: decided
    private static bool Fit(T t)
    {
        if (!t.Changed && _now == "normal") return true;
        if (t.L.panel == null) return false;
        if (!t.Changed)
        {
            int large = Large(t); if (large < 1) return large == 0;
            t.Fm = t.L.m_fixedElementSize; t.FmPad = t.L.m_fixedElementSizeControllerOrTouch;
        }
        float to = Display.RowOf(t.Fm), pad = Display.RowOf(t.FmPad);
        if (to == t.L.m_fixedElementSize && pad == t.L.m_fixedElementSizeControllerOrTouch) return true;
        t.Changed = true;
        t.L.FixedElementSize = to; t.L.FixedElementSizeControllerOrTouch = pad;
        t.L.ApplyResolvedElementSize(true);
        Note(t, t.Fm, to.ToString("0"));
        return true;
    }

    private static void Note(T t, float fm, string to) { if (_notes++ < 20) { var b = t.L.layout; Out.Line($"tablerows: {t.L.name} {b.width:0} x {b.height:0}: rows of {fm:0} now {to} ({_now})"); } }

    // A table whose rows are as high as what is in them. True: decided
    private static bool Follow(T t, float now)
    {
        if (_now == "normal") { Off(t); return true; }
        if (t.L.panel == null) return false;
        string key = Columns(t);
        if (t.Class != null && t.Key != key) { Off(t); t.Seen = 0; t.Next = now + 0.3f; return false; }      // read again without ours, once the new columns stand
        if (t.Class == null) { int large = Large(t); if (large < 1) return large == 0; }
        t.Key = key; t.View ??= t.L.Q(null, "virtualised-list__view");
        if (t.View == null) return false;
        if (!Own.TryGetValue(key, out float fm))
        {
            if (t.Class != null) { Off(t); t.Next = now + 0.1f; return false; }
            fm = Row(t.View);
            // with words in them and the same twice: what is in the rows comes a little after them
            var fill = new TableFill(t.L); if (!fill.Count(TableFill.Budget(1)) || fill.WithText == 0) fm = 0;
            if (fm <= 0 || Math.Abs(fm - t.Seen) > 0.5f) { t.Seen = fm; t.Next = now + 0.1f; return false; }
            if (Own.Count > 300) Own.Clear();
            Own[key] = fm;
        }
        string cls = Display.RowClass(fm);
        if (cls == t.Class) return true;
        Off(t);
        if (cls != null) { t.View.AddToClassList(cls); t.Class = cls; }
        Note(t, fm, cls == null ? "the same" : cls.Substring(cls.LastIndexOf('-') + 1));
        return true;
    }

    // The table, its rows' template, the size of its words (Text Scaling) and its columns: what decides how high its rows are
    private static string Columns(T t)
    {
        var ids = t.L.TryCast<StreamedTable>()?.m_columnIDs; int n = ids?.Count ?? 0;
        var s = new System.Text.StringBuilder(t.L.name); var up = t.L.hierarchy.parent;      // FM calls many tables the same or nothing: where it stands tells them apart
        for (int i = 0; up != null && i < 5; i++, up = up.hierarchy.parent) s.Append('<').Append(up.name);
        try { s.Append('>').Append(t.L.TryCast<StreamedTable>()?.RowElementAsset?.AssetGUID); } catch { }
        s.Append('/').Append(t.L.Q<TextElement>()?.resolvedStyle.fontSize ?? 0);
        for (int i = 0; i < n; i++) s.Append('|').Append(ids[i]);
        return s.ToString();
    }

    // Most rows' height: a dividing line or a row still empty is no measure
    private static float Row(VisualElement view)
    {
        var h = view.hierarchy; var all = new List<float>();
        for (int i = 0; i < h.childCount && all.Count < 12; i++)
        {
            var r = h[i]; float up = r.layout.height;
            if (up >= 1 && r.ClassListContains("virtualised-list__item") && r.resolvedStyle.display != DisplayStyle.None) all.Add((float)Math.Round(up));
        }
        return Display.Usual(all);
    }
}
