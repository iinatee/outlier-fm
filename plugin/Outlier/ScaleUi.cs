using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.0 (Nathan 21 Dec 21:48: "I also want the ability to customise these in game. The key should also be more present."):
// the colour key in FM's header, on every screen, and the panel a click on it opens: a preset for the whole scale, a
// swatch for any one step, and back to the preset. The choice is kept in outlier.cfg ([Colours] Scale).
//
// A choice reaches everything at once:
//  * FM's own numbers and Outlier's skin rules read the scale's USS variables; classes on the panels' roots set them (Scale.Classes);
//  * what the plugin has drawn is walked once, a few milliseconds a frame, and every colour of the scale's is swapped for
//    the step's new one (Scale.Live knows the step of every colour shown in this session); drawings are painted again.
internal static class ScaleUi
{
    private static readonly Color Ink = Hex(0x0B1016), Panel = Hex(0x1D2632), Edge = Hex(0x4A5A6E), Quiet = Hex(0x141B24);
    internal static Action<string> Store;   // Settings: writes the line to outlier.cfg

    // ---- the classes -----------------------------------------------------------------------------------------------

    private static readonly List<VisualElement> _roots = new();
    private static readonly List<string> _on = new();     // the classes the roots have now
    private static readonly HashSet<string> _told = new();
    private static float _rootsAt;
    private static int _notes, _version = 1, _colourNotes;
    private static bool _changed;                         // the colours were changed in this session (not only read at start)

    private static void Roots(float now)
    {
        if (now < _rootsAt) return;
        _rootsAt = now + 2f;
        var panels = UIElementsRuntimeUtility.GetSortedPlayerPanels();
        int n = panels.Count;
        for (int i = 0; i < n; i++)
        {
            var r = panels[i]?.visualTree;
            if (r == null || _roots.Exists(x => x.Pointer == r.Pointer)) continue;
            if (_roots.Count >= 16) _roots.RemoveAll(x => x.panel == null);
            _roots.Add(r);
        }
        // Looked at again each time: FM can put an element with sheets of its own under a root after the root was found, and
        // that element would show the skin's own colours. Nothing to do with the first preset unchanged (no classes).
        if (_on.Count == 0) return;
        foreach (var r in _roots) if (r.panel != null) foreach (string c in _on) Class(r, c, true);
    }

    // On the panel's root, and on the first elements under it that bring sheets of their own: the skin's variables are set
    // where its sheet is, and a class above that element would lose to them.
    private static void Class(VisualElement root, string c, bool on)
    {
        int sheets = 0, seen = 0;
        void Down(VisualElement e, int d)
        {
            if (++seen > 500) return;
            bool own = false;
            try { own = e.styleSheets.count > 0; } catch { }
            if (own) sheets++;
            if (d == 0 || own) { if (on) e.AddToClassList(c); else e.RemoveFromClassList(c); }
            if (d >= 4) return;
            var h = e.hierarchy;
            int n = Math.Min(h.childCount, 40);
            for (int i = 0; i < n; i++) Down(h[i], d + 1);
        }
        try { Down(root, 0); }
        catch (Exception e) { Note("scale: class " + c + ": " + Settings.FirstLine(e.Message)); }
        if (on && _colourNotes < 6 && _told.Add(root.name + " " + c + " " + sheets)) { _colourNotes++; Note($"scale: {c} on #{root.name} ({sheets} elements with sheets among the first {seen})"); }
    }

    private static void Classes()
    {
        var want = Scale.Classes();
        foreach (var r in _roots)
        {
            if (r.panel == null) continue;
            foreach (string c in _on) if (!want.Contains(c)) Class(r, c, false);
            foreach (string c in want) if (!_on.Contains(c)) Class(r, c, true);
        }
        _on.Clear();
        _on.AddRange(want);
    }

    // ---- each frame ------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        Roots(now);
        if (_version != Scale.Version)
        {
            bool first = _version == 1 && !_changed;
            _version = Scale.Version;
            Classes();
            if (!first || _pop != null) { _changed = true; Repaint(); }
        }
        if (_walk != null) Walk();
        else if (_changed && !MatchMode.Live && now >= _againAt) Again(now);
        TickKey(now);
        TickPop();
    }

    // ---- what is already drawn -------------------------------------------------------------------------------------

    private static Stack<VisualElement> _walk;
    private static bool _paint;
    private static float _againAt;
    private static uint _hv;
    private static int _walked, _swapped, _walkNotes;
    private static double _walkMs;

    private static void Repaint()
    {
        Charts.Recolour();
        Begin(true);
    }

    private static void Begin(bool paint)
    {
        _walk = new Stack<VisualElement>();
        _paint = paint;
        _walked = _swapped = 0; _walkMs = 0;
        foreach (var r in _roots) if (r.panel != null) _walk.Push(r);
    }

    // Screens Outlier keeps while they are out of sight come back in the colours they had: looked through again when FM has
    // changed the screen (only in a session where the colours were changed).
    private static void Again(float now)
    {
        _againAt = now + 1f;
        uint hv = 0;
        foreach (var r in _roots) hv = unchecked(hv * 31 + Ui.HierVer(r));
        if (hv != 0 && hv == _hv) return;
        _hv = hv;
        Begin(false);
    }

    private static void Walk()
    {
        long t0 = Stopwatch.GetTimestamp(), cap = Stopwatch.Frequency / (_paint ? 200 : 2000);   // 5 ms a frame just after a change, else 0.5
        while (_walk.Count > 0)
        {
            var e = _walk.Pop();
            if (_pop != null && e.Pointer == _pop.Pointer) continue;   // the panel shows every preset's colours as they are
            _walked++;
            try
            {
                Swap(e);
                var h = e.hierarchy;
                for (int i = h.childCount - 1; i >= 0; i--) _walk.Push(h[i]);
            }
            catch { }   // FM took the element away meanwhile
            if ((_walked & 7) == 0 && Stopwatch.GetTimestamp() - t0 > cap) break;
        }
        _walkMs += (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        if (_walk.Count > 0) return;
        _walk = null;
        if (_walkNotes++ < 6) Out.Line($"scale: {(_paint ? "recoloured" : "looked through again")}: {_walked} elements, {_swapped} colours swapped, {_walkMs:0} ms");
    }

    private static void Swap(VisualElement e)
    {
        var s = e.style;
        if (New(s.color, out var c)) s.color = c;
        if (New(s.backgroundColor, out c)) s.backgroundColor = c;
        if (New(s.unityBackgroundImageTintColor, out c)) s.unityBackgroundImageTintColor = c;
        if (New(s.borderLeftColor, out c)) s.borderLeftColor = c;
        if (New(s.borderRightColor, out c)) s.borderRightColor = c;
        if (New(s.borderTopColor, out c)) s.borderTopColor = c;
        if (New(s.borderBottomColor, out c)) s.borderBottomColor = c;
        if (_paint && e.generateVisualContent != null) e.MarkDirtyRepaint();
    }

    private static bool New(StyleColor was, out Color now)
    {
        now = default;
        if (was.keyword != StyleKeyword.Undefined) return false;
        var v = was.value;
        if (v.a <= 0f) return false;
        uint rgb = (uint)((int)(v.r * 255f + 0.5f) << 16 | (int)(v.g * 255f + 0.5f) << 8 | (int)(v.b * 255f + 0.5f));
        uint live = Scale.Live(rgb);
        if (live == rgb) return false;
        now = Hex(live, v.a);
        _swapped++;
        return true;
    }

    // ---- the key in the header -------------------------------------------------------------------------------------

    private static VisualElement _bar, _key;    // FM's right-hand group, and the key as its first child
    private static readonly List<object> KeyKeep = new(), PopKeep = new();
    private static int _keyWide = -1;
    private static float _keyAt;
    private const float FullFrom = 2000f, StripFrom = 1500f;   // the bar's width in UI units: figures, colours only, less

    internal static bool Wants(string nm) => nm == "RightAlignedContainer";
    internal static void Notice(VisualElement e)   // from the census
    {
        if (e.hierarchy.parent?.name != "MainNavigationBar" || _bar != null && _bar.Pointer == e.Pointer) return;
        if (_bar != null && _bar.panel != null && _bar.areAncestorsAndSelfDisplayed) return;   // one key, on the bar in use
        _bar = e; _keyWide = -1; _keyAt = 0f;
    }

    private static void TickKey(float now)
    {
        if (_bar == null || now < _keyAt) return;
        _keyAt = now + 1f;
        if (_bar.panel == null) { _key?.RemoveFromHierarchy(); _bar = _key = null; Close(); return; }
        float w = _bar.panel.visualTree.layout.width;
        if (float.IsNaN(w) || w < 100f) return;
        int wide = w >= FullFrom ? 2 : w >= StripFrom ? 1 : 0;
        if (wide == _keyWide && _key?.hierarchy.parent != null && _key.hierarchy.parent.Pointer == _bar.Pointer) return;
        _keyWide = wide;
        _key?.RemoveFromHierarchy();
        KeyKeep.Clear();
        _key = MakeKey(wide);
        _bar.hierarchy.Insert(0, _key);
        Note($"scale: colour key in the header ({(wide == 2 ? "with figures" : wide == 1 ? "colours only" : "small")}, bar {w:0} wide)");
    }

    private static VisualElement MakeKey(int wide)
    {
        var k = new VisualElement { name = "olr-key" };
        var s = k.style;
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.flexShrink = 0;
        s.height = 28; s.paddingLeft = 9; s.paddingRight = 9; s.marginRight = 14;
        s.backgroundColor = Quiet;
        Border(k, 1, Hex(0x3A4757)); Radius(k, 5);
        Tip.Hot(k, Quiet, Hex(0x223040), Hex(0x3A4757), Hex(0x7A92B4));
        var cap = Lbl(k, "KEY", 11, Soft, true);
        cap.style.letterSpacing = 1f; cap.style.marginRight = 8;
        for (int i = 0; i < Scale.Steps; i++)
        {
            var b = Block(k, i, wide == 2 ? 0 : wide == 1 ? 13 : 7, wide == 2 ? 18 : 14, wide == 2 ? Scale.Names[i] : null, 11f);
            Ends(b, i, Scale.Steps);
        }
        Slots.Click(k, () => { if (_pop == null) _open = true; else Close(); }, KeyKeep);
        Tip.Add(k, (_, __) => _pop != null ? null : KeyTip());
        return k;
    }

    private static Tip.Info KeyTip()
    {
        var i = new Tip.Info { Title = "Colour key", Accent = Hex(Scale.Good), Note = "Click to change the colours." };
        for (int k = Scale.Steps - 1; k >= 0; k--) i.Row(Words(k), Scale.Names[k], Hex(Scale.At(k)));
        return i;
    }

    private static string Words(int step) => step switch { 7 => "Elite", 6 => "Excellent", 5 => "Very good", 4 => "Good", 3 => "Average", 2 => "Below average", 1 => "Weak", _ => "Poor" };

    // One step as a block of its colour, its figures in dark on it.
    private static VisualElement Block(VisualElement parent, int step, float w, float h, string text, float size)
    {
        var b = new VisualElement();
        var s = b.style;
        if (w > 0f) s.width = w; else { s.paddingLeft = 6; s.paddingRight = 6; s.minWidth = 28; }
        s.height = h; s.flexShrink = 0; s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        s.backgroundColor = Hex(Scale.At(step));
        b.pickingMode = PickingMode.Ignore;
        parent.Add(b);
        if (text != null) { var l = Lbl(b, text, size, Ink, true); l.style.whiteSpace = WhiteSpace.NoWrap; }
        return b;
    }

    // a row of blocks reads as one bar: a hairline between them, round at its two ends
    private static void Ends(VisualElement b, int i, int n)
    {
        var s = b.style;
        if (i > 0) s.marginLeft = 1;
        if (i == 0) { s.borderTopLeftRadius = 3; s.borderBottomLeftRadius = 3; }
        if (i == n - 1) { s.borderTopRightRadius = 3; s.borderBottomRightRadius = 3; }
    }

    // The percentile bands as one bar, for the head of a table or graph (Key Findings, squad data, tile views).
    internal static VisualElement BandKey(VisualElement parent, float left = 12f)
    {
        var r = Row(parent);
        r.style.flexShrink = 0; r.style.marginLeft = left; r.style.alignItems = Align.Center;
        for (int i = 0; i < 4; i++) Ends(Block(r, Scale.BandStep(i), 0, 18, Scale.BandNames[i], 11.5f), i, 4);
        return r;
    }

    // ---- the panel -------------------------------------------------------------------------------------------------

    private static VisualElement _cover, _pop, _body;
    private static bool _open, _again, _shut;
    private static int _step = -1;
    private const float PopW = 500f, Pad = 16f, Inner = PopW - 2 * Pad - 2f;

    private static void TickPop()
    {
        if (_shut) { _shut = false; Close(); }
        if (_open) { _open = false; Open(); }
        if (_pop == null) return;
        if (_key?.panel == null || _pop.panel == null || MatchMode.Live) { Close(); return; }
        if (_again) { _again = false; Fill(); }
    }

    internal static void Close()
    {
        _pop?.RemoveFromHierarchy(); _cover?.RemoveFromHierarchy();
        _pop = _cover = _body = null; _step = -1; _again = false;
    }

    private static void Open()
    {
        Close();
        var root = _key?.panel?.visualTree;
        if (root == null) return;
        PopKeep.Clear();
        _cover = new VisualElement { name = "olr-key-cover" };   // a click anywhere else closes the panel
        var cs = _cover.style;
        cs.position = Position.Absolute; cs.left = 0; cs.top = 0; cs.right = 0; cs.bottom = 0;
        Slots.Click(_cover, () => _shut = true, PopKeep);
        _cover.RemoveFromClassList("HasSIClickable");
        root.Add(_cover);
        _pop = new VisualElement { name = "olr-key-panel" };
        var s = _pop.style;
        s.position = Position.Absolute; s.width = PopW;
        s.paddingLeft = Pad; s.paddingRight = Pad; s.paddingTop = 14; s.paddingBottom = Pad;
        s.backgroundColor = Panel;
        Border(_pop, 1, Edge); Radius(_pop, 8);
        Tip.Font(_key, _pop);   // the panel's root has no theme, so no font
        var at = root.WorldToLocal(new Vector2(_key.worldBound.xMax, _key.worldBound.yMax));
        float w = root.layout.width;
        s.left = Mathf.Max(8f, Mathf.Min(at.x - PopW, w - PopW - 8f)); s.top = at.y + 8f;
        root.Add(_pop);
        Fill();
        Fade.Reveal(_pop, 0.12f);
    }

    private static void Fill()
    {
        _body?.RemoveFromHierarchy();
        _body = new VisualElement();
        _pop.Add(_body);
        var head = Row(_body);
        head.style.alignItems = Align.Center; head.style.justifyContent = Justify.SpaceBetween;
        Lbl(head, "COLOUR KEY", 15, Text, true);
        ChipButton(head, "Close", false, () => _shut = true, PopKeep);

        Cap("ATTRIBUTES  \u00b7  CLICK ONE TO CHANGE IT", 12);
        var strip = Row(_body);
        const float gap = 4f, bw = (Inner - 7 * gap) / 8f;
        for (int i = 0; i < Scale.Steps; i++)
        {
            int step = i;
            var b = Swatch(strip, Hex(Scale.At(i)), bw, 30, _step == i, () => { _step = _step == step ? -1 : step; _again = true; });
            if (i > 0) b.style.marginLeft = gap;
            var l = Lbl(b, Scale.Names[i], 13, Ink, true); l.style.whiteSpace = WhiteSpace.NoWrap;
        }

        if (_step >= 0)
        {
            var row = Row(_body);
            row.style.alignItems = Align.Center; row.style.marginTop = 12;
            Lbl(row, $"New colour for {Scale.Names[_step]}", 13, Text).style.flexGrow = 1;
            if (Scale.Own(_step) >= 0) ChipButton(row, $"Back to {Scale.Base.Name}", false, () => Pick(() => Scale.Set(_step, -1)), PopKeep);
            const float g2 = 5f, sw = (Inner - 11 * g2) / 12f;
            for (int r = 0; r < 2; r++)
            {
                var line = Row(_body);
                line.style.marginTop = r == 0 ? 8 : g2;
                for (int c = 0; c < 12; c++)
                {
                    int k = r * 12 + c;
                    var b = Swatch(line, Hex(Scale.Swatches[k]), sw, 26, Scale.Own(_step) == k, () => Pick(() => Scale.Set(_step, k)));
                    if (c > 0) b.style.marginLeft = g2;
                }
            }
        }

        Cap("PERCENTILES AND SCORES", 16);
        var bands = Row(_body);
        for (int i = 0; i < 4; i++)
        {
            var b = Block(bands, Scale.BandStep(i), (Inner - 3 * gap) / 4f, 24, Scale.BandNames[i], 13);
            Radius(b, 4);
            if (i > 0) b.style.marginLeft = gap;
        }

        Cap("LOOK", 16);
        foreach (var p in Scale.Presets)
        {
            var preset = p;
            bool on = Scale.Base == p;
            var line = Row(_body);
            line.style.alignItems = Align.Center; line.style.height = 32; line.style.marginBottom = 4;
            line.style.paddingLeft = 10; line.style.paddingRight = 10;
            Color bg = on ? Hex(0x33475E) : Quiet, bd = on ? Hex(0x9DB9DA) : Hex(0x2F3B4A);
            line.style.backgroundColor = bg;
            Border(line, 1, bd); Radius(line, 5);
            Slots.Click(line, () => Pick(() => Scale.Choose(preset.Key)), PopKeep);
            Tip.Hot(line, bg, on ? Hex(0x3E5672) : Hex(0x223040), bd, Hex(0x9DB9DA));
            var n = Lbl(line, p.Name + (on && Scale.Edited ? "  (changed)" : ""), 13.5f, on ? Text : Soft, on);
            n.style.flexGrow = 1;
            for (int i = 0; i < Scale.Steps; i++)
            {
                var b = new VisualElement();
                b.style.width = 20; b.style.height = 12; b.style.backgroundColor = Hex(p.Rgb[i]);
                b.pickingMode = PickingMode.Ignore;
                line.Add(b);
                Ends(b, i, Scale.Steps);
            }
        }
        var foot = Lbl(_body, Scale.Edited ? $"Click {Scale.Base.Name} to undo every change to it. Your colours are saved as you pick them." : "Your choice is saved as you pick it.", 12, Muted);
        foot.style.marginTop = 6; foot.style.whiteSpace = WhiteSpace.Normal;
    }

    private static void Cap(string text, float top)
    {
        var l = Lbl(_body, text, 11, Muted, true);
        l.style.letterSpacing = 1f; l.style.marginTop = top; l.style.marginBottom = 7;
    }

    private static VisualElement Swatch(VisualElement parent, Color c, float w, float h, bool on, Action click)
    {
        var b = new VisualElement();
        var s = b.style;
        s.width = w; s.height = h; s.flexShrink = 0; s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        s.backgroundColor = c;
        Radius(b, 4);
        parent.Add(b);
        Slots.Click(b, click, PopKeep);
        Tip.Hot(b, c, c, on ? Color.white : Panel, Color.white);
        Border(b, on ? 2 : 1, on ? Color.white : Panel);
        return b;
    }

    private static void Pick(Action a)
    {
        a();
        try { Store?.Invoke(Scale.Save()); } catch (Exception e) { Note("scale: not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
        _again = true;
    }

    private static void Note(string s) { if (_notes++ < 30) Out.Line(s); }
}
