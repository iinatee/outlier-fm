using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// One-shot layout diagnostic for the skin thread (13 Dec 19:26): the in-match live table's rows
// (#RowContent in LiveTableRow) are only as wide as their content. For the first list with class
// olr-lt-list on each screen, logs the chain from the list down to the first row's #RowContent:
// type, name, classes, layout width, resolved flex settings, and which of width / minWidth / flexGrow
// are set inline. Read-only. Logged 1 s after the list is found, once per list, at most 1 block (0.7.61: 2, was 8; 0.7.62: 1;
// ~5 KB of the 50 KB session log; layout dumps on request cover the rest).
internal static class LtDiag
{
    private static VisualElement _list;
    private static float _at;
    private static readonly HashSet<IntPtr> Done = new();
    private static int _blocks, _misses;
    // 0.7.79: false once its one block is written (the census stops looking for the list's class)
    public static bool Wanted => _blocks < 1 && _misses < 2;

    public static void Notice(VisualElement e)
    {
        if (_blocks >= 1 || Done.Contains(e.Pointer) || (_list != null && _list.Pointer == e.Pointer)) return;
        _list = e;
        _at = Time.realtimeSinceStartup + 1f;
    }

    public static void Tick(float now)
    {
        if (_list == null || now < _at) return;
        var list = _list;
        _list = null;
        Done.Add(list.Pointer);
        if (list.panel == null) return;
        var path = new List<VisualElement>();
        if (!Find(list, path, 0)) { if (_misses++ < 2) Out.Line($"ltdiag: no #RowContent under the olr-lt-list (list {Describe(list)})"); return; }
        var sb = new StringBuilder();
        sb.Append($"ltdiag: block {++_blocks}, {path.Count} elements from the list to #RowContent");
        foreach (var e in path) sb.Append("\n    ").Append(Describe(e));
        Out.Line(sb.ToString());
    }

    // Depth-first, first child first: the path to the first element named RowContent.
    private static bool Find(VisualElement e, List<VisualElement> path, int depth)
    {
        if (e == null || depth > 30) return false;
        path.Add(e);
        if (e.name == "RowContent") return true;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            if (Find(e.hierarchy[i], path, depth + 1)) return true;
        path.RemoveAt(path.Count - 1);
        return false;
    }

    private static string Describe(VisualElement e)
    {
        string type;
        try { type = e.GetIl2CppType().Name; } catch { type = "?"; }
        var cls = new List<string>();
        try
        {
            var il = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses());
            for (int i = 0; i < il.Count; i++) cls.Add(il[i]);
        }
        catch { }
        var r = e.resolvedStyle;
        string Inline(string n, StyleKeyword k) => k == StyleKeyword.Null ? "" : $" {n}:inline({k})";
        string inl = "";
        try
        {
            inl = Inline("width", e.style.width.keyword) + Inline("minWidth", e.style.minWidth.keyword) + Inline("flexGrow", e.style.flexGrow.keyword)
                + Inline("alignSelf", e.style.alignSelf.keyword) + Inline("maxWidth", e.style.maxWidth.keyword);
        }
        catch { }
        return $"{type} #{e.name} .{string.Join(".", cls)} layoutW {e.layout.width:0.#} | dir {r.flexDirection} alignItems {r.alignItems} alignSelf {r.alignSelf} grow {r.flexGrow} shrink {r.flexShrink} width {r.width:0.#} minW {r.minWidth} maxW {r.maxWidth}{inl}";
    }
}
