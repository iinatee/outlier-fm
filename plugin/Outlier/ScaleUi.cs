using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.0 (Nathan 21 Dec 21:48: "I also want the ability to customise these in game. The key should also be more present."):
// the colour key beside the Data Hub's tabs (0.10.3) and the panel its Colours button opens: for the percentiles and for the
// attributes, each a preset for the whole scale, a swatch for any one step, and back to the preset. The choices are kept in
// outlier.cfg ([Colours] Attributes, Percentiles).
//
// A choice reaches everything at once:
//  * FM's own numbers and Outlier's skin rules read the scale's USS variables; classes on the panels' roots set them (Scale.Classes);
//  * what the plugin has drawn is walked once, a few milliseconds a frame, and every colour of the scale's is swapped for
//    the step's new one (Scale.Live knows the step of every colour shown in this session); drawings are painted again.
internal static class ScaleUi
{
    private static Color Ink => Hex(Olr.Deep); private static Color Panel => Hex(Olr.Bar); private static Color Edge => Hex(Olr.EdgeStrong); private static Color Quiet => Hex(Olr.Well);
    internal static Action<bool, string> Store;   // Settings: writes the line to outlier.cfg (true: the percentiles' scale)

    // ---- the classes -----------------------------------------------------------------------------------------------

    private static readonly List<VisualElement> _roots = new();
    internal static List<VisualElement> Roots_ => _roots;
    private static readonly List<string> _on = new();     // the classes the roots have now
    private static readonly HashSet<string> _told = new();
    private static float _rootsAt;
    private static int _notes, _version = 1, _colourNotes;
    private static int _theme = 1;                        // Theme.Version the screens are in
    private static bool _bar;
    private static int _display = 1;                      // Display.Version, and how attributes are shown
    private static string _numbers = "number";
    private static int[] _from = (int[])Scale.Attributes.From.Clone();     // the attributes' limits as last drawn
    private static readonly List<int[]> _was = new();     // while numbers are put right after a move: the limits since they were last all right
    private static bool _begun;                           // the first look is over: what comes now is a choice of the player's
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
        foreach (var r in _roots) if (r.panel != null) Class(r, _on, null);
    }

    // On the panel's root, and on the first elements under it that bring sheets of their own: the skin's variables are set
    // where its sheet is, and a class above that element would lose to them.
    private static void Class(VisualElement root, List<string> on, List<string> off)
    {
        int sheets = 0, seen = 0;
        void Down(VisualElement e, int d)
        {
            if (++seen > 500) return;
            bool own = false;
            try { own = e.styleSheets.count > 0; } catch { }
            if (own) sheets++;
            if (d == 0 || own)
            {
                if (off != null) foreach (string c in off) e.RemoveFromClassList(c);
                foreach (string c in on) e.AddToClassList(c);
            }
            if (d >= 4) return;
            var h = e.hierarchy;
            int n = Math.Min(h.childCount, 40);
            for (int i = 0; i < n; i++) Down(h[i], d + 1);
        }
        try { Down(root, 0); }
        catch (Exception e) { Note("scale: classes: " + Settings.FirstLine(e.Message)); }
        foreach (string c in on) if (_colourNotes < 6 && _told.Add(root.name + " " + c + " " + sheets)) { _colourNotes++; Note($"scale: {c} on #{root.name} ({sheets} elements with sheets among the first {seen})"); }
    }

    private static void Classes()
    {
        var want = Scale.Classes();
        ThemeUi.Classes(want);
        var gone = _on.FindAll(c => !want.Contains(c));
        foreach (var r in _roots)
        {
            if (r.panel != null) Class(r, want, gone);
        }
        _on.Clear();
        _on.AddRange(want);
    }

    // ---- each frame ------------------------------------------------------------------------------------------------

    internal static void Tick(float now)
    {
        Roots(now);
        if (_version != Scale.Version || _theme != Theme.Version || _bar != ThemeUi.BarClub || _display != Display.Version)
        {
            bool first = !_begun, colours = _version != Scale.Version || _theme != Theme.Version || _numbers != Display.Numbers.Now;
            if (!first && _numbers != Display.Numbers.Now) NumLook.Turned();
            _version = Scale.Version; _theme = Theme.Version; _bar = ThemeUi.BarClub; _display = Display.Version; _numbers = Display.Numbers.Now;
            Classes();
            for (int i = 0; i < Bars.Count; i++) Bars[i].style.backgroundColor = Hex(Percent.At(i));
            if (colours && !first) { _changed = true; Repaint(); }
        }
        _begun = true;
        if (_walk != null) Walk();
        else if (_changed && !MatchMode.Live && now >= _againAt) Again(now);
        TickKey(now);
        TickPop();
    }

    // ---- what is already drawn -------------------------------------------------------------------------------------

    private static Stack<VisualElement> _walk;
    private static bool _paint, _limits;     // _limits: a limit was moved in this session, so a page FM kept out of sight may come back with the old steps
    private static float _againAt, _lookedAt;
    private static int _idle;              // looks in a row that found no old colour
    private static uint _hv;
    private static int _walked, _swapped, _walkNotes;
    private static double _walkMs;

    private static void Repaint()
    {
        Charts.Recolour();
        _idle = 0;
        if (!_from.AsSpan().SequenceEqual(Scale.Attributes.From)) { _was.Add(_from); _limits = true; _from = (int[])Scale.Attributes.From.Clone(); }
        Begin(true);
    }

    // What comes back on screen is looked through from now on, as after a change
    internal static void Look() { _changed = true; _idle = 0; }

    private static void Begin(bool paint)
    {
        _walk = new Stack<VisualElement>();
        _paint = paint;
        _walked = _swapped = 0; _walkMs = 0;
        foreach (var r in _roots) if (r.panel != null) _walk.Push(r);
    }

    // Screens Outlier keeps while they are out of sight come back in the colours they had: looked through again when FM has
    // changed the screen (only in a session where the colours were changed). 0.10.7: once two looks have found nothing, only
    // after a click, or every 15 s: each look reads some 15,000 elements, and the .NET memory that takes had to be collected
    // (0.10.3 run: 61 MB in a minute).
    private static void Again(float now)
    {
        _againAt = now + 1f;
        uint hv = 0;
        foreach (var r in _roots) hv = unchecked(hv * 31 + Ui.HierVer(r));
        if (hv != 0 && hv == _hv) return;
        if (_idle >= 2 && now - _lookedAt < 15f && (now - Expand.LastClickAt > 4f || now - _lookedAt < 3f)) return;
        _hv = hv;
        _lookedAt = now;
        Begin(false);
    }

    private static void Walk()
    {
        long t0 = Stopwatch.GetTimestamp(), cap = Stopwatch.Frequency / (_paint ? 200 : 2000);   // 5 ms a frame just after a change, else 0.5
        while (_walk.Count > 0)
        {
            var e = _walk.Pop();
            if (PrefPage.Host is { } own && e.Pointer == own.Pointer) continue;     // so does the tab in Preferences, which is made again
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
        _walk = null; _was.Clear();
        if (!_paint) _idle = _swapped == 0 ? _idle + 1 : 0;
        if (_walkNotes++ < 6) Out.Line($"scale: {(_paint ? "recoloured" : "looked through again")}: {_walked} elements, {_swapped} colours swapped, {_walkMs:0} ms");
    }

    private static void Swap(VisualElement e)
    {
        var s = e.style;
        if (_was.Count > 0) Limits(e, s); else if (_limits || NumLook.On && NumLook.Shown(e)) AttrInk.Put(e);
        if (New(s.color, out var c)) s.color = c;
        if (New(s.backgroundColor, out c)) s.backgroundColor = c;
        if (New(s.unityBackgroundImageTintColor, out c)) s.unityBackgroundImageTintColor = c;
        if (New(s.borderLeftColor, out c)) s.borderLeftColor = c;
        if (New(s.borderRightColor, out c)) s.borderRightColor = c;
        if (New(s.borderTopColor, out c)) s.borderTopColor = c;
        if (New(s.borderBottomColor, out c)) s.borderBottomColor = c;
        if (_paint && e.generateVisualContent != null) e.MarkDirtyRepaint();
    }

    // A limit of the attributes was moved: FM's numbers by their class, the plugin's by their text where it had the colour of that number
    private static void Limits(VisualElement e, IStyle s)
    {
        AttrInk.Put(e);
        var c = s.color;
        if (c.keyword != StyleKeyword.Undefined) return;
        int had = Scale.AttrOf(Rgb(c.value));
        if (had < 0) return;
        if (e.TryCast<TextElement>()?.text is not { Length: 1 or 2 } t || !int.TryParse(t, out int n) || n is < 1 or > 20) return;
        foreach (var from in _was)
        {
            int was = 0; while (was < Scale.Steps - 1 && n >= from[was + 1]) was++;
            if (was == had) { s.color = Hex(Scale.Attr(n)); return; }
        }
    }

    private static bool New(StyleColor was, out Color now)
    {
        now = default;
        if (was.keyword != StyleKeyword.Undefined) return false;
        var v = was.value;
        if (v.a <= 0f) return false;
        uint rgb = (uint)((int)(v.r * 255f + 0.5f) << 16 | (int)(v.g * 255f + 0.5f) << 8 | (int)(v.b * 255f + 0.5f));
        uint live = Theme.Live(Scale.Live(rgb));
        if (live == rgb) return false;
        now = Plain(live, v.a);
        _swapped++;
        return true;
    }

    // ---- the key beside the Data Hub's tabs ------------------------------------------------------------------------
    // 0.10.3 (Nathan 21 Dec 22:19: "The key does not belong on the top like that"; 22:20: "I only wanted the key shown in data
    // hub settings - where it's relevant"): the header's strip on every screen is gone. The percentiles' scale and the Colours button
    // stand at the end of the Data Hub's row of tabs, on the pages that judge figures by them, in one place for all of them
    // (the keys Key Findings, the squad table and opened tiles each had are gone too).

    private static VisualElement _host, _key;             // #GridSafeArea, which holds the page's header and its content; the key
    private static List<VisualElement> _tabs;
    private static readonly List<object> KeyKeep = new(), PopKeep = new();
    private static readonly List<VisualElement> Bars = new();
    private static float _keyAt;
    private static int _keyWide = -1;
    private static Vector2 _keyPos = new(-1f, -1f);
    private static bool _keyOn;

    // Last Match, Formation Analysis and Goal Analysis have nothing by score
    private static readonly string[] Without = { "_LastMatch", "_FormationAnalysis", "_GoalAnalysis" };

    private static void TickKey(float now)
    {
        if (now < _keyAt) return;
        _keyAt = now + 0.15f;
        if (!Settings.On("ColourKey")) return;
        VisualElement sw = Expand.DataHubSwitch, content = null, host = null;
        try
        {
            if (sw != null && sw.panel != null && !MatchMode.Live && sw.areAncestorsAndSelfDisplayed) { content = sw.hierarchy.parent; host = content?.hierarchy.parent; }
            if (host != null)
                for (int i = 0; i < sw.hierarchy.childCount; i++)
                {
                    var page = sw.hierarchy[i];
                    if (page.resolvedStyle.display == DisplayStyle.None || HubKeep.Away(page)) continue;
                    foreach (string no in Without) if (page.name != null && page.name.EndsWith(no, StringComparison.Ordinal)) { host = null; break; }
                    if (host == null) break;
                }
        }
        catch { host = null; }
        VisualElement man = null; _manEnd = 0f;
        if (!MatchMode.Live) try { man = Picker.ManLine(out _manEnd); } catch { }     // a player's own Player Analytics: at the end of the line beside its title
        if (man != null) content = host = man;
        if (host == null) { ShowKey(false); return; }
        if (_host == null || _host.Pointer != host.Pointer || _key?.panel == null)
        {
            Close();
            _key?.RemoveFromHierarchy();
            _host = host; _key = null; _tabs = null; _keyWide = -1; _keyOn = false; _keyPos = new(-1f, -1f);
        }
        if (man != null) Stand(man, _manEnd, man.layout.height / 2f, 0f);
        else Place(content);
    }
    private static float _manEnd;

    // Right of the last tab, on the tabs' middle line. Without room for all of it: no caption, then only the colours and the
    // button, then only the button.
    private static void Place(VisualElement content)
    {
        if (HubHeader.Slim) { Stand(content, _host.layout.width - HubHeader.KeyRoom, HubHeader.Middle); return; }   // 0.17: on the head's line, the tabs are in the bar
        bool stale = _tabs == null || _tabs.Count == 0;
        if (!stale) foreach (var t in _tabs) if (t.panel == null) { stale = true; break; }
        if (stale) _tabs = Picker.HubTabs(content);
        float right = float.NaN, top = 0f, bottom = 0f;
        foreach (var t in _tabs)
        {
            var r = t.worldBound;
            if (float.IsNaN(r.xMax) || r.width < 4f || r.height < 4f) continue;
            if (float.IsNaN(right) || r.xMax > right) { right = r.xMax; top = r.yMin; bottom = r.yMax; }
        }
        if (float.IsNaN(right)) { ShowKey(false); return; }   // FM has not laid the tabs out yet
        var a = _host.WorldToLocal(new Vector2(right, (top + bottom) / 2f));
        Stand(content, a.x, a.y);
    }

    // x: where what is left of it ends; y: its middle
    private static void Stand(VisualElement content, float x, float y, float edge = KeyEdge)
    {
        float room = _host.layout.width - x - KeyGap - edge;
        int wide = room >= Widths[3] ? 3 : room >= Widths[2] ? 2 : room >= Widths[1] ? 1 : room >= Widths[0] ? 0 : -1;
        if (wide < 0) { ShowKey(false); if (_keyWide != -2) { _keyWide = -2; Note($"scale: no room for the colour key beside the tabs ({room:0} units)"); } return; }
        if (wide != _keyWide || _key == null)
        {
            Close();
            _key?.RemoveFromHierarchy();
            KeyKeep.Clear();
            _keyWide = wide; _keyOn = false;
            _key = MakeKey(wide);
            _host.hierarchy.Add(_key);
            Tip.Font(content, _key);
            Note($"scale: colour key beside the Data Hub's tabs (form {wide} of 3, {room:0} units of room, middle at {y:0})");
        }
        var at = new Vector2(edge, y - KeyH / 2f);
        if ((at - _keyPos).sqrMagnitude > 0.25f) { _keyPos = at; _key.style.right = at.x; _key.style.top = at.y; }
        ShowKey(true);
    }

    private const float KeyH = 34f, KeyGap = 28f, KeyEdge = 20f, Caption = 58f, Point = 2.5f, Small = 1.3f, Button = 74f;
    // the last step is 100 alone (0.10.7): no length on the ruler, so a block of its own a little apart from it
    private const float BestGap = 5f, Best = 24f, BestSmall = 12f;
    // the width each form needs: the button; colours and button; with the figures; with the caption
    private static readonly float[] Widths = { Button, 100 * Small + BestGap + BestSmall + 18 + Button, 100 * Point + BestGap + Best + 18 + Button, Caption + 100 * Point + BestGap + Best + 18 + Button };

    private static void ShowKey(bool on)
    {
        if (_key == null || on == _keyOn) return;
        _keyOn = on;
        if (!on) Close();
        _key.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
        if (on) Fade.Reveal(_key, 0.14f); else Fade.Cancel(_key);
    }

    private static VisualElement MakeKey(int wide)
    {
        Bars.Clear();
        var k = new VisualElement { name = "olr-key" };
        var s = k.style;
        s.position = Position.Absolute; s.height = KeyH; s.width = Widths[wide];
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.FlexEnd;
        s.display = DisplayStyle.None;
        k.pickingMode = PickingMode.Ignore;
        if (wide == 3)
        {
            var cap = Lbl(k, "Score", 11, Soft, true);
            cap.style.width = 58; cap.style.flexShrink = 0;
        }
        if (wide >= 1)
        {
            // a ruler from 0 to 99: each step as long as the points it covers, the figure where it starts under its edge; then 100
            float pt = wide == 1 ? Small : Point;
            var r = Percent;
            var ruler = new VisualElement();
            float best = wide == 1 ? BestSmall : Best;
            ruler.style.width = 100 * pt + BestGap + best; ruler.style.height = wide == 1 ? 8 : 26; ruler.style.flexShrink = 0;
            ruler.pickingMode = PickingMode.Ignore;
            k.Add(ruler);
            for (int i = 0; i < Scale.Steps; i++)
            {
                bool alone = i == Scale.Steps - 1;
                float x = r.From[i] * pt + (alone ? BestGap : 0f), to = alone ? x + best : r.From[i + 1] * pt;
                var bar = new VisualElement();
                var bs = bar.style;
                bs.position = Position.Absolute; bs.left = x; bs.top = 0; bs.height = 8;
                bs.width = to - x - (i < Scale.Steps - 2 ? 1f : 0f);
                bs.backgroundColor = Hex(r.At(i));
                bar.pickingMode = PickingMode.Ignore;
                if (alone) Ends(bar, 0, 1); else Ends(bar, i, Scale.Steps - 1);
                bs.marginLeft = 0;
                ruler.Add(bar); Bars.Add(bar);
                if (wide < 2 || i == 0) continue;
                var l = Lbl(ruler, r.From[i].ToString(), 11.5f, Soft);
                var ls = l.style;
                ls.position = Position.Absolute; ls.left = (alone ? x + best / 2f : x) - 13f; ls.width = 26; ls.top = 11; ls.height = 15;
                ls.unityTextAlign = TextAnchor.MiddleCenter; ls.whiteSpace = WhiteSpace.NoWrap;
                ls.marginLeft = 0; ls.marginRight = 0; ls.paddingLeft = 0; ls.paddingRight = 0;
            }
        }
        var b = ChipButton(k, "Colours", false, () => { if (_pop == null) _open = true; else _shut = true; }, KeyKeep);
        b.style.width = Button; b.style.height = 26; b.style.fontSize = 12f; b.style.marginLeft = wide >= 1 ? 18 : 0; b.style.flexShrink = 0;
        return k;
    }

    private static Scale.Ramp Percent => Scale.Percentiles;

    // a row of blocks reads as one bar: a hairline between them, round at its two ends
    private static void Ends(VisualElement b, int i, int n)
    {
        var s = b.style;
        if (i > 0) s.marginLeft = 1;
        if (i == 0) { s.borderTopLeftRadius = 3; s.borderBottomLeftRadius = 3; }
        if (i == n - 1) { s.borderTopRightRadius = 3; s.borderBottomRightRadius = 3; }
    }

    // ---- the panel -------------------------------------------------------------------------------------------------

    private static VisualElement _cover, _pop, _body;
    private static bool _open, _again, _shut;
    private static int _step = -1;
    private static Scale.Ramp _ramp = Scale.Percentiles;   // the scale being looked at: the Data Hub's own first
    private const float PopW = 520f, Pad = 18f, Inner = PopW - 2 * Pad - 2f;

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
        _pop = _cover = _body = null; _step = -1; _again = false; _ramp = Scale.Percentiles;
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
        s.paddingLeft = Pad; s.paddingRight = Pad; s.paddingTop = 16; s.paddingBottom = 16;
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
        bool pct = _ramp == Scale.Percentiles;
        var head = Row(_body);
        head.style.alignItems = Align.Center;
        HeadLbl(head, "COLOURS", Olr.HeadSize).style.flexGrow = 1;
        Tab(head, "Data Hub", Scale.Percentiles);
        Tab(head, "Attributes", Scale.Attributes);
        ChipButton(head, "Close", false, () => _shut = true, PopKeep).style.marginLeft = 16;
        Line(14);

        Cap(pct ? "PERCENTILES AND SCORES" : "ATTRIBUTES", _step >= 0 ? "" : "Click a colour to change it", 14);
        var strip = Row(_body);
        const float gap = 3f, bw = (Inner - 7 * gap) / 8f;
        for (int i = 0; i < Scale.Steps; i++)
        {
            int step = i;
            var b = Swatch(strip, Hex(_ramp.At(i)), bw, 34, _step == i, () => { _step = _step == step ? -1 : step; _again = true; });
            if (i > 0) b.style.marginLeft = gap;
            var l = Lbl(b, _ramp.Names[i], 13, Ink, true); l.style.whiteSpace = WhiteSpace.NoWrap;
        }

        if (_step >= 0)
        {
            var box = new VisualElement();
            var bs = box.style;
            bs.marginTop = 10; bs.paddingLeft = 12; bs.paddingRight = 12; bs.paddingTop = 10; bs.paddingBottom = 12; bs.backgroundColor = Quiet;
            Border(box, 1, Thin); Radius(box, 6);
            _body.Add(box);
            var row = Row(box);
            row.style.alignItems = Align.Center; row.style.height = 24;
            Lbl(row, $"Colour for {_ramp.Names[_step]}", 13, Text).style.flexGrow = 1;
            if (_ramp.Own(_step) >= 0) ChipButton(row, $"Back to {_ramp.Base.Name}", false, () => Pick(() => _ramp.Set(_step, -1)), PopKeep);
            const float g2 = 5f, sw = (Inner - 26f - 11 * g2) / 12f;
            for (int r = 0; r < 2; r++)
            {
                var line = Row(box);
                line.style.marginTop = r == 0 ? 8 : g2;
                for (int c = 0; c < 12; c++)
                {
                    int k = r * 12 + c;
                    var b = Swatch(line, Hex(Scale.Swatches[k]), sw, 24, _ramp.Own(_step) == k, () => Pick(() => _ramp.Set(_step, k)));
                    if (c > 0) b.style.marginLeft = g2;
                }
            }
        }

        Cap("LOOK", _ramp.Edited ? $"Changed from {_ramp.Base.Name}" : "For attributes and percentiles", 16);
        const float cg = 8f, cw = (Inner - cg) / 2f;
        VisualElement pair = null;
        for (int n = 0; n < Scale.Presets.Length; n++)
        {
            var preset = Scale.Presets[n];
            bool on = _ramp.Base == preset && !_ramp.Edited;
            if (n % 2 == 0) { pair = Row(_body); if (n > 0) pair.style.marginTop = cg; }
            var card = new VisualElement();
            var cs = card.style;
            cs.width = cw; cs.flexShrink = 0; cs.paddingLeft = 12; cs.paddingRight = 12; cs.paddingTop = 9; cs.paddingBottom = 12;
            if (n % 2 == 1) cs.marginLeft = cg;
            Color bg = on ? Hex(Olr.Rule) : Quiet, bd = on ? Hex(Olr.Accent) : Thin;
            cs.backgroundColor = bg;
            Border(card, 1, bd); Radius(card, 6);
            pair.Add(card);
            Slots.Click(card, () => { Scale.ChooseSet(preset.Key); Save(Scale.Attributes); Save(Scale.Percentiles); _again = true; }, PopKeep);
            Tip.Hot(card, bg, on ? Hex(Olr.Action) : Hex(Olr.Bar), bd, Hex(Olr.Accent));
            var name = Row(card);
            name.style.alignItems = Align.Center; name.style.height = 20;
            var nl = Lbl(name, preset.Name, 13.5f, on ? Text : Soft, on); nl.style.flexGrow = 1; nl.style.whiteSpace = WhiteSpace.NoWrap;
            if (on) Lbl(name, "In use", 11.5f, Hex(Olr.Accent)).style.whiteSpace = WhiteSpace.NoWrap;
            var bar = Row(card);
            bar.style.marginTop = 7;
            for (int i = 0; i < Scale.Steps; i++)
            {
                var b = new VisualElement();
                b.style.flexGrow = 1; b.style.height = 8; b.style.backgroundColor = Hex(preset.Rgb[i]);
                b.pickingMode = PickingMode.Ignore;
                bar.Add(b);
                Ends(b, i, Scale.Steps);
            }
        }
    }

    private static Color Thin => Hex(Olr.Rule);

    // Data Hub or Attributes: which of the two scales the panel shows
    private static void Tab(VisualElement head, string text, Scale.Ramp ramp)
    {
        var b = ChipButton(head, text, _ramp == ramp, () => { _ramp = ramp; _step = -1; _again = true; }, PopKeep);
        b.style.height = 26; b.style.fontSize = 12f; b.style.paddingLeft = 12; b.style.paddingRight = 12;
    }

    private static void Line(float top)
    {
        var l = new VisualElement();
        l.style.height = 1; l.style.marginTop = top; l.style.backgroundColor = Thin;
        l.style.marginLeft = -Pad; l.style.marginRight = -Pad;
        l.pickingMode = PickingMode.Ignore;
        _body.Add(l);
    }

    private static void Cap(string text, string hint, float top)
    {
        var row = Row(_body);
        row.style.alignItems = Align.Center; row.style.marginTop = top; row.style.marginBottom = 8; row.style.height = 16;
        var l = HeadLbl(row, text); l.style.flexGrow = 1;
        if (hint != "") Lbl(row, hint, 12, Muted).style.whiteSpace = WhiteSpace.NoWrap;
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

    // A scale as it is now, written to outlier.cfg (its colours, and the attributes' limits)
    // made: the player has just coloured a step, which makes it a set of their own (a saved look that is loaded is not one)
    internal static void Save(Scale.Ramp r, bool made = true)
    {
        if (made) r.Keep();
        try { Store?.Invoke(r == Scale.Percentiles, r.Save()); } catch (Exception e) { Note("scale: not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
    }

    private static void Pick(Action a)
    {
        a();
        Save(_ramp);
        _again = true;
    }

    private static void Note(string s) { if (_notes++ < 30) Out.Line(s); }
}
