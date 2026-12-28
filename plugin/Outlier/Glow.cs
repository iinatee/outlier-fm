using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What lights up together: a pizza's slice, its name and the row of the table beside it that says the same measure (Nathan 25 Dec 2026
// 16:10: "Highlighting the hovered stat throughout would be a nice touch, too"). Tip says which one the mouse is on, from the slice or from the
// row, and puts it out when the mouse leaves. A change is one small drawing over the pizza and a colour: the pizza itself isn't drawn again.
internal sealed class Glow
{
    private readonly List<(object Of, Action<string> Set)> _parts = new();
    private string _on;
    private const string Over = "olr-pie-lit";

    // of: whose part it is, for Gone
    internal void Part(Action<string> set, object of = null) { _parts.Add((of, set)); if (_on != null) Try(set, _on); }
    internal void Gone(object of) => _parts.RemoveAll(p => ReferenceEquals(p.Of, of));
    internal void Set(string key)
    {
        if (key == _on) return;
        _on = key;
        foreach (var (_, set) in _parts) Try(set, key);
    }
    // a part whose element has gone meanwhile
    private static void Try(Action<string> set, string key) { try { set(key); } catch { } }

    private static void Clean(VisualElement host) { for (int i = host.hierarchy.childCount - 1; i >= 0; i--) if (host.hierarchy[i].name == Over) host.hierarchy.RemoveAt(i); }
    // for good: nothing lit, and nothing of it left on host
    internal void Out(VisualElement host) { Set(null); _parts.Clear(); Clean(host); }

    // the lit slice, drawn over host; its element is made when it is first needed. Never to be
    // called while Unity draws: host's children can't be changed then
    internal void Slices(VisualElement host, Func<Pie> pie, List<object> keep, object of = null)
    {
        VisualElement over = null; int at = -1;
        Clean(host);            // drawn again in the same place
        Part(key =>
        {
            var p = pie();
            int i = key == null || p == null ? -1 : Array.IndexOf(p.Keys, key);
            if (i == at && i < 0) return;
            at = i;
            if (over == null || over.hierarchy.parent == null)
            {
                if (i < 0) return;
                over = new VisualElement { name = Over, pickingMode = PickingMode.Ignore };
                var s = over.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; s.visibility = Visibility.Visible;
                host.hierarchy.Add(over);
                KeyFindings.Paint(over, (d, _) => { var pen = new ClubView.Pen(d); pie()?.Light(pen, at); pen.End(); }, keep);
            }
            over.MarkDirtyRepaint();
        }, of);
    }

    internal void Words(string key, VisualElement words, Color rest, Color lit, object of = null)
    {
        bool on = false;
        Part(k => { if (on == (k == key)) return; on = !on; words.style.color = KeyFindings.Live(on ? lit : rest); }, of);
    }

    // a row's own ground comes back afterwards
    internal void Ground(string key, VisualElement row, object of = null)
    {
        bool on = false; StyleColor rest = default;
        Part(k =>
        {
            if (on == (k == key)) return;
            on = !on;
            if (on) { rest = row.style.backgroundColor; row.style.backgroundColor = Lit; }
            else if (rest.keyword == StyleKeyword.Undefined) row.style.backgroundColor = KeyFindings.Live(rest.value); else row.style.backgroundColor = StyleKeyword.Null;
        }, of);
    }
    internal static Color Lit => KeyFindings.Hex(Olr.White, 0.1f);

    // a row of a table beside the pizza: lit with its slice, and the other way round, with the slice's tip
    internal void Row(string key, VisualElement row, Func<Tip.Info> tip)
    {
        Ground(key, row);
        row.pickingMode = PickingMode.Position;
        Tip.Add(row, (_, __) => Of(tip(), key));
    }
    // where a tip about any of it stands: clear of the panel the pizza and its table are in
    internal static Func<VisualElement, float, TipRule.Spot?> Clear(VisualElement panel, VisualElement on) => (root, need) =>
    {
        var free = root.WorldToLocal(panel.worldBound); var at = root.WorldToLocal(on.worldBound);
        return float.IsNaN(free.x) ? null : TipRule.Clear(free.x, free.y, free.xMax, free.yMax, at.center.x, at.center.y, root.layout.width, root.layout.height, need);
    };
    // of a graph with tables at both sides: in the empty room under one of them (over), where it hides nothing; else clear of the panel, else at the top
    // other: the table at the other side, for where the first leaves too little
    internal static Func<VisualElement, float, TipRule.Spot?> Spare(Func<VisualElement> over, VisualElement panel, VisualElement on, bool top = false, Func<VisualElement> other = null) => (root, need) =>
    {
        foreach (var table in new[] { over, other })
        {
            if (table?.Invoke() is not { panel: not null } t) continue;
            var b = root.WorldToLocal(t.worldBound);
            if (!float.IsNaN(b.x) && TipRule.Spare(b.x, b.yMax, root.layout.width, root.layout.height, need) is { } at) return at;
        }
        var c = root.WorldToLocal(panel.worldBound); if (float.IsNaN(c.x)) return null;
        float h = root.layout.height;
        return !top || c.y - TipRule.Edge - need >= TipRule.Edge || c.yMax + TipRule.Edge + need <= h - TipRule.Edge ? Clear(panel, on)(root, need) : TipRule.Top(c.center.x, root.layout.width);
    };
    // or, where a pizza stands by itself, clear of the pizza
    internal static Func<VisualElement, float, TipRule.Spot?> Beside(VisualElement canvas, Func<Pie> pie) => (root, need) =>
    {
        var p = pie(); if (p == null) return null;
        var c = root.WorldToLocal(canvas.LocalToWorld(new Vector2(p.X, p.Y))); float r = root.WorldToLocal(canvas.LocalToWorld(new Vector2(p.X + p.R, p.Y))).x - c.x;
        return TipRule.Beside(c.x, c.y, r, root.layout.width, root.layout.height, need);
    };

    internal Tip.Info Of(Tip.Info info, string key) { if (info != null) { info.Glow = this; info.Key = key; } return info; }
}
