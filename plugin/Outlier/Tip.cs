using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Hover a slice (or a dot) and see its value (owner 13 Dec 20:05: "I want to be able to hover over
// slices on the graphs and have it show me the value").
//
// One small Outlier tooltip per panel, on top of everything in that panel. Charts register an element
// and a hit test; every frame the mouse position UI Toolkit already keeps (PointerDeviceState) is
// checked against the registered elements. Only the element actually under the mouse counts (the
// panel's own pick), so a chart covered by a popup never shows a tip through it. No event callbacks,
// nothing changes on FM's elements.
internal static class Tip
{
    internal sealed class Info
    {
        public string Title = "";
        public Color Accent = KeyFindings.Muted;
        public readonly List<(string Label, string Value)> Rows = new();
        public string Note;
        // 0.13, for a data score: the score itself at the right of the title, a line under it, and rows of a share, a bar and a
        // score out of 100 (-1: none)
        public string Big, Lead;
        public readonly List<(string Label, int Share, int Score)> Bars = new();
        public readonly Dictionary<int, Color> Colours = new();   // row index -> value colour
        // 0.14: a card of the page list's (RailCards.cs), in place of all of the above; Beside: the list's right edge and the middle of its row
        public RailCard Card;
        public Vector2 Beside;
        // what the tip leaves free to be read, and on which side of it it stands (TipRule); without one it goes with the mouse.
        // Along: as high as Free, but at this one's sides
        public TipRule.Side Side;
        public VisualElement Free, Along;
        public Rect? Below;         // 0.15: stands under this place on the screen, not beside the pointer (it covered what one was reading)
        // after 0.17 (owner 23 Dec 18:27: "Pros and cons need to be less flashy when the mouse runs across them, same with form"):
        // which of an element's small things the mouse is on. With it the tip comes once the mouse has stayed on that one, and fades
        // in; a mouse passing over them shows none
        public string Rest;
        // for 0.19 (owner 23 Dec 19:49, on 0.18: "Pop ups need work"): a card drawn as boxes (Bx.Card) in place of all of the above, on the page
        // Into, under what it is about or over it, not beside the mouse. The rows are then only what it depends on. Part: whose page (BlackBox)
        public Func<Bx> Drawn; public bool Failed; public float? Aside; public VisualElement Into; public string Part = "";
        // 25 Dec 2026: what lights up while the mouse is on it (Glow), and which of it. Quiet: only that, no tip: what it would say stands there
        public Glow Glow; public string Key; public bool Quiet;
        // where it stands, in the page's units (TipRule), of one width; asked each time with the height it needs. null, or none found: beside the mouse
        public Func<VisualElement, float, TipRule.Spot?> Place;
        public Info Row(string label, string value) { Rows.Add((label, value)); return this; }
        public Info Row(string label, string value, Color c) { Colours[Rows.Count] = c; Rows.Add((label, value)); return this; }
    }

    // hit: the mouse position in the element's local coordinates (and its content rect) -> what to show, or null.
    private sealed class Target
    {
        public VisualElement El;
        public Func<Vector2, Rect, Info> Hit;
        public VisualElement Scope;
        public bool Kept;            // on a page FM puts away and brings back: its maker lets it go (Gone), not the sweep
    }

    private static readonly Dictionary<IntPtr, Target> Targets = new();
    // 0.7.81: what the last full look saw (the mouse, its panel and that panel's version after the look, and the targets'
    // and buttons' count of changes); a frame that would see the same is skipped
    private static Vector2 _lastPos;
    private static IntPtr _lastPanel;
    private static uint _lastVer;
    private static int _gen, _lastGen = -1;
    private static float _lookAt = -1f;
    private static VisualElement _box, _title, _rows, _note, _bar;
    private static IntPtr _boxPanel, _shownFor;
    private static bool _boxShown;   // 0.7.81: the tip's display as last set here (reading it back made two wrappers a frame)
    private static int _shownKey = int.MinValue;
    private static float _sweepAt;
    private const float Stay = 0.3f, Come = 0.12f;
    private static readonly RailRest Rested = new(Stay);
    private static double _comeAt = -1;          // when the tip that is fading in began to (Beat.Clock); below 0: none is
    private static bool _broken;
    private static int _notes;

    public static void Add(VisualElement el, Func<Vector2, Rect, Info> hit) => Add(el, null, hit);

    // scope: an ancestor whose own layers may sit over the element (FM's tile button): the mouse over any of them counts.
    // kept: its maker says when it goes (Gone).
    public static void Add(VisualElement el, VisualElement scope, Func<Vector2, Rect, Info> hit, bool kept = false)
    {
        if (el == null || hit == null) return;
        Targets[el.Pointer] = new Target { El = el, Hit = hit, Scope = scope, Kept = kept };
        _gen++;
    }
    internal static void Gone(VisualElement el) { if (el != null && Targets.Remove(el.Pointer)) _gen++; }
    // what a tip says has changed without the mouse moving
    internal static void Again() => _gen++;
    // and what is up is gone in this frame, not at the next look
    internal static void Drop() { _gen++; try { if (Up) Hide(); } catch { } }

    // Pizza geometry shared by every Outlier pizza: slice i spans start + i*step .. start + (i+1)*step degrees,
    // clockwise from the right in UI space (y down), between radii r0 and R.
    public static int PizzaSlice(Vector2 local, Vector2 c, float r0, float R, int n, float startDeg = -90f)
    {
        if (n <= 0) return -1;
        var d = local - c;
        float dist = d.magnitude;
        if (dist < r0 * 0.5f || dist > R + 6f) return -1;
        float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg - startDeg;
        a = ((a % 360f) + 360f) % 360f;
        int i = (int)(a / (360f / n));
        return i >= 0 && i < n ? i : -1;
    }

    // ---- hover state for Outlier's buttons (owner 13 Dec 20:33: clickable things must look clickable) ----
    // FM's hand cursor comes from its .HasSIClickable class; the hover colours are set here, because our
    // inline colours would beat any :hover rule.
    private sealed class HotEl { public VisualElement El; public Color Bg, BgHot, Bd, BdHot; public bool On; }
    private static readonly Dictionary<IntPtr, HotEl> Hots = new();

    public static void Hot(VisualElement el, Color bg, Color bgHot, Color bd, Color bdHot)
    {
        if (el == null) return;
        el.AddToClassList("HasSIClickable");
        Hots[el.Pointer] = new HotEl { El = el, Bg = bg, BgHot = bgHot, Bd = bd, BdHot = bdHot };
        _gen++;
    }

    internal static bool IsHot(VisualElement el) => Hots.ContainsKey(el.Pointer);

    public static void NotHot(VisualElement el)
    {
        if (el == null) return;
        el.RemoveFromClassList("HasSIClickable");
        Hots.Remove(el.Pointer);
        _gen++;
    }

    private static void TickHots(Vector2 pos, IntPtr ptrPanel)
    {
        if (Hots.Count == 0) return;
        List<IntPtr> dead = null;
        foreach (var kv in Hots)
        {
            var h = kv.Value;
            IPanel panel;
            try { panel = h.El.panel; } catch { panel = null; }
            if (panel == null) { (dead ??= new()).Add(kv.Key); continue; }
            bool over = (ptrPanel == IntPtr.Zero || panel.Pointer == ptrPanel) && h.El.worldBound.Contains(pos) && Picked(panel, h.El, pos);
            if (over == h.On) continue;
            h.On = over;
            h.El.style.backgroundColor = KeyFindings.Live(over ? h.BgHot : h.Bg);
            KeyFindings.Border(h.El, 1, KeyFindings.Live(over ? h.BdHot : h.Bd));
        }
        if (dead != null) { foreach (var k in dead) Hots.Remove(k); _gen++; }
    }

    private static bool Picked(IPanel panel, VisualElement el, Vector2 pos)
    {
        try
        {
            var p = panel.Pick(pos);
            for (var a = p; a != null; a = a.hierarchy.parent) if (a.Pointer == el.Pointer) return true;
            return p == null;
        }
        catch { return true; }
    }

    public static void Tick(float now)
    {
        if (_broken) return;
        if (now >= _sweepAt)
        {
            _sweepAt = now + 2f;
            List<IntPtr> dead = null;
            foreach (var kv in Targets) { try { if (!kv.Value.Kept && kv.Value.El.panel == null) (dead ??= new()).Add(kv.Key); } catch { (dead ??= new()).Add(kv.Key); } }
            if (dead != null) { foreach (var k in dead) Targets.Remove(k); _gen++; }
        }
        if (Targets.Count == 0 && Hots.Count == 0) { Hide(); return; }
        // A page is on its way: no look. Asking a panel what is under the mouse makes it lay out the new page first, 15 to 34 ms of FM's work in 0.39.1's log, done again
        // as FM fills in the rest. A tip of the list stays up meanwhile
        if (PageStay.Moving || HomeTurn.Holds || PagePicture.Covers) { if (!Rail.MouseIn) Hide(); return; }

        Vector2 pos;
        IntPtr ptrPanel = IntPtr.Zero;
        IPanel pp = null;
        try
        {
            var p3 = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
            pos = new Vector2(p3.x, p3.y);
            pp = PointerDeviceState.GetPanel(0, ContextType.Player);
            if (pp != null) ptrPanel = pp.Pointer;
        }
        catch (Exception e)
        {
            _broken = true;
            Out.Line("tip: can't read the mouse position, hover values are off: " + e.Message);
            return;
        }
        if (float.IsNaN(pos.x) || float.IsInfinity(pos.x)) { Hide(); return; }
        if (Rested.Due(now)) _gen++;             // the mouse has stayed: a look, though nothing moved
        if (_comeAt >= 0) Coming();
        // 0.7.81 (0.7.80 run: 99-120 ms a minute on a still Data Hub page, hit-testing its 32 graphs every frame): the mouse
        // where it was, over the same panel, nothing at all changed on that panel since the last look (its version counts
        // every style, layout, text, picking and hierarchy change, the tip's own included) and no target or button added
        // or let go: this look would find what that one did (the tip it showed, or none), so it is skipped. Twice a second
        // it looks anyway, so a tip whose numbers came in meanwhile (a league read finishing) shows them.
        // the panel under the mouse is held (as the census holds the ones it walks) so its version reads make no wrapper
        if (ptrPanel != IntPtr.Zero && ptrPanel != _lastPanel) Ui.Hold(pp);
        uint ver = ptrPanel == IntPtr.Zero ? 0u : Ui.Ver(pp);
        if (ver != 0 && ver == _lastVer && ptrPanel == _lastPanel && _gen == _lastGen && pos.x == _lastPos.x && pos.y == _lastPos.y && now - _lookAt < 0.5f) return;
        Look(pos, ptrPanel);
        // after the look's own changes (the tip moved, filled, shown or hidden; a button's hover colours)
        _lastVer = ptrPanel == IntPtr.Zero ? 0u : Ui.Ver(pp);
        _lastPanel = ptrPanel; _lastGen = _gen; _lastPos = pos; _lookAt = now;
    }

    private static void Look(Vector2 pos, IntPtr ptrPanel)
    {
        TickHots(pos, ptrPanel);
        bool waits = false;
        if (Stays(pos, ptrPanel)) return;

        foreach (var t in Targets.Values)
        {
            var el = t.El;
            IPanel panel;
            try { panel = el.panel; } catch { continue; }
            if (panel == null) continue;
            if (ptrPanel != IntPtr.Zero && panel.Pointer != ptrPanel) continue;
            Rect wb = el.worldBound;
            if (float.IsNaN(wb.x) || !wb.Contains(pos)) continue;
            if (!OnTop(panel, el, pos, t.Scope)) continue;
            var local = el.WorldToLocal(pos);
            Info info;
            try { info = t.Hit(local, el.contentRect); }
            catch (Exception e) { if (_notes++ < 10) Out.Line("tip: hit test failed: " + e.Message); continue; }
            if (info == null) continue;
            if (info.Quiet) { Rested.On("", 0f); Hide(info); return; }
            if (info.Rest != null) { waits = true; if (!Rested.On(el.Pointer + info.Rest, Time.realtimeSinceStartup)) break; }
            _ownerEl = el;
            Show(panel, info, pos, el.Pointer);
            Light(info);
            if (!waits) Rested.On("", 0f);
            return;
        }
        if (!waits) Rested.On("", 0f);
        Hide();
    }

    // The element under the mouse must be this one or inside it (a popup or card on top wins).
    private static bool OnTop(IPanel panel, VisualElement el, Vector2 pos, VisualElement scope = null)
    {
        VisualElement picked;
        try { picked = panel.Pick(pos); }
        catch { return true; }
        if (picked == null) return true; // nothing pickable there: trust the bounds
        // The chart itself or something inside it.
        for (var a = picked; a != null; a = a.hierarchy.parent)
            if (a.Pointer == el.Pointer || (_box != null && a.Pointer == _box.Pointer)) return true;
        if (scope != null)
            for (var a = picked; a != null; a = a.hierarchy.parent)
                if (a.Pointer == scope.Pointer) return true;
        // Or one of the chart's own containers (the chart lets the mouse through to its tile).
        for (var a = el.hierarchy.parent; a != null; a = a.hierarchy.parent)
            if (a.Pointer == picked.Pointer) return true;
        // Something else is on top (a card, a popup, an overlay): no tip. Logged a few times for the next round.
        if (_blocked++ < 6) Out.Line($"tip: #{el.name} covered by #{picked.name} ({picked.GetType().Name})");
        return false;
    }

    private static int _blocked;
    private static VisualElement _ownerEl;

    // Copy the font an FM element resolves to (inherited from FM's theme) onto an element of ours that
    // sits outside that theme.
    // False: FM hasn't given it a font yet (it was made this frame). Nothing is written then: none, written on ours, would take away what ours
    // inherits, and a text without a font can't be measured.
    internal static bool Font(VisualElement from, VisualElement to)
    {
        if (from == null || to == null) return false;
        try
        {
            if (!HasFont(from)) return false;
            var rs = from.resolvedStyle;
            to.style.unityFontDefinition = new StyleFontDefinition(rs.unityFontDefinition);
            var f = rs.unityFont;
            if (f != null) to.style.unityFont = new StyleFont(f);
            return true;
        }
        catch (Exception e) { if (_notes++ < 10) Out.Line("tip: font: " + e.Message); }
        return false;
    }
    internal static bool HasFont(VisualElement e)
    {
        try { var rs = e.resolvedStyle; var d = rs.unityFontDefinition; return d.fontAsset != null || d.font != null || rs.unityFont != null; } catch { return false; }
    }

    private static void Show(IPanel panel, Info info, Vector2 pos, IntPtr owner)
    {
        var root = panel.visualTree;
        if (root == null) return;
        if (info.Card != null) { HideDrawn(); ShowCard(root, info, owner); return; }
        HideCard();
        if (info.Drawn != null) { ShowDrawn(info, owner); return; }
        HideDrawn();
        if (_box == null || _boxPanel != panel.Pointer || _box.panel == null)
        {
            _box?.RemoveFromHierarchy();
            Make();
            root.Add(_box);
            _boxPanel = panel.Pointer;
            // The panel's root has no theme, so no font: take the chart's own (0.7.0 showed an empty box).
            Font(owner == IntPtr.Zero ? null : _ownerEl, _box);
        }
        if (_box.hierarchy.parent == null) root.Add(_box);
        if (root.hierarchy.IndexOf(_box) != root.hierarchy.childCount - 1) _box.BringToFront();

        int key = Key(info);
        bool fresh = key != _shownKey || owner != _shownFor;
        if (fresh)
        {
            _shownKey = key;
            _shownFor = owner;
            Fill(info);
        }
        if (!_boxShown || fresh)
        {
            bool soft = info.Rest != null && Fade.Enabled;
            _comeAt = soft ? Beat.Clock : -1;
            _box.style.opacity = soft ? 0f : 1f;
        }
        _box.style.display = DisplayStyle.Flex;
        _boxShown = true;

        var box = _box.style;
        if (info.Side != TipRule.Side.Mouse && info.Free != null)
        {
            var free = root.WorldToLocal(info.Free.worldBound);
            var along = info.Along == null ? free : root.WorldToLocal(info.Along.worldBound);
            var on = root.WorldToLocal(_ownerEl.worldBound);
            var at = TipRule.Beside(info.Side, along.x, free.y, along.xMax, free.yMax, on.y, on.yMax, root.layout.width, root.layout.height);
            box.left = At(at.Left); box.right = At(at.Right); box.top = At(at.Top); box.bottom = At(at.Bottom);
            return;
        }
        // while a match is loaded FM's screen has more units, each smaller (MatchDay.Measure): the box keeps its size on the monitor
        float k = MatchMode.Live ? root.layout.height / 945f : 1f; k = k > 1.02f && k < 3f ? k : 1f;
        if (k != _zoom) { _zoom = k; box.transformOrigin = new StyleTransformOrigin(new TransformOrigin(0, 0, 0)); box.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1))); }
        if (k == 1f && info.Place?.Invoke(root, Needs(info, fresh)) is { } on_)
        {
            box.left = At(on_.Left); box.right = At(on_.Right); box.top = At(on_.Top); box.bottom = At(on_.Bottom);
            return;
        }
        box.right = StyleKeyword.Auto; box.bottom = StyleKeyword.Auto;

        // Beside the pointer, flipped to stay inside the panel.
        var rb = root.worldBound;
        var size = _box.layout.size;
        if (float.IsNaN(size.x) || size.x < 10) size = new Vector2(240, 90);
        size *= k;
        float x = pos.x + 18, y = pos.y + 14;
        if (x + size.x > rb.xMax - 8) x = pos.x - 18 - size.x;
        if (y + size.y > rb.yMax - 8) y = pos.y - 14 - size.y;
        if (info.Below is Rect b)
        {
            x = Mathf.Min(b.xMin, rb.xMax - 8 - size.x);
            y = b.yMax + 6 + size.y > rb.yMax - 8 ? b.yMin - 6 - size.y : b.yMax + 6;
        }
        x = Mathf.Max(rb.x + 4, x);
        y = Mathf.Max(rb.y + 4, y);
        var lp = root.WorldToLocal(new Vector2(x, y));
        _box.style.left = lp.x;
        _box.style.top = lp.y;
    }

    // The tip's height: worked out from what it says, or as laid out where that came out more
    private static float Needs(Info info, bool fresh)
    {
        float h = TipRule.High(info.Title, info.Rows, info.Note), is_ = fresh ? 0f : _box.layout.height;
        return float.IsNaN(is_) ? h : Mathf.Max(h, is_);
    }

    private static StyleLength At(float? v) => v is { } x ? new StyleLength(x) : new StyleLength(StyleKeyword.Auto);

    private static VisualElement _card;
    private static bool _cardShown;

    private static void ShowCard(VisualElement root, Info info, IntPtr owner)
    {
        if (_box != null && _boxShown) { _box.style.display = DisplayStyle.None; _boxShown = false; }
        if (_card == null || _card.panel == null || _card.hierarchy.parent?.Pointer != root.Pointer)
        {
            _card?.RemoveFromHierarchy();
            _card = RailTip.Make(); _cardShown = false; _shownKey = int.MinValue;
            root.Add(_card);
            Font(_ownerEl, _card);
        }
        if (root.hierarchy.IndexOf(_card) != root.hierarchy.childCount - 1) _card.BringToFront();
        int key = RailTip.Key(info.Card);
        bool fresh = key != _shownKey || owner != _shownFor;
        if (fresh) { _shownKey = key; _shownFor = owner; RailTip.Fill(_card, info.Card); }
        float laid = _card.layout.height;
        var at = root.WorldToLocal(info.Beside);
        var (y, fromBottom) = RailTip.Place(at.y, fresh || !_cardShown || float.IsNaN(laid) || laid < 20f ? RailTip.High(info.Card) : laid, root.layout.height);
        var s = _card.style;
        s.left = at.x + RailTip.Gap;
        s.top = fromBottom ? StyleKeyword.Auto : y; s.bottom = fromBottom ? y : StyleKeyword.Auto;
        if (!_cardShown) { s.display = DisplayStyle.Flex; _cardShown = true; }
    }

    // A card with something to press in it (StaffCard, 1 Jan 2027) stays while the mouse is on it, and for a moment on its way there. What is under it, or
    // beside its way, has no tip meanwhile
    private const float OnTheWay = 1f;
    private static Info _press;                  // the card that is up, where it can be pressed
    private static Rect _from;                   // what it was opened from: that may be made again while the card is up
    private static float _leftAt, _cardX, _cardY;
    private static bool _again;
    internal static bool Renewing { get; private set; }          // the same card is asked for again, and not opened anew
    private static bool Stays(Vector2 pos, IntPtr ptrPanel)
    {
        if (_press == null || !_drawnUp) return false;
        if (_drawnIn.panel is not { } panel || ptrPanel != IntPtr.Zero && panel.Pointer != ptrPanel || _drawn.Where("card") is not { } c) return false;
        int at = TipRule.Reach(pos.x, pos.y, (_from.xMin, _from.yMin, _from.xMax, _from.yMax), (c.xMin, c.yMin, c.xMax, c.yMax));
        bool on = _from.Contains(pos) || at == 2; if (on) _leftAt = Time.realtimeSinceStartup;
        if (at == 0 || !on && Time.realtimeSinceStartup - _leftAt > OnTheWay) return false;
        if (_again) { Renewing = true; try { ShowDrawn(_press, _shownFor); } finally { Renewing = _again = false; } } else if (_drawn.Busy) _drawn.Pump(2);
        return true;
    }
    // What stands on the card that is up has changed
    internal static void Renew() { if (_press != null) { _again = true; _gen++; } }

    private static ClubView _drawn;
    private static VisualElement _drawnIn;
    private static bool _drawnUp;

    // A card that can't be drawn is left out, and only that one: in 0.39.1 one without a name failed in every frame, and after twenty the whole of this part was
    // stopped, with every tip and card of Outlier's for the rest of the session
    private static int _failed;
    private static void ShowDrawn(Info info, IntPtr owner)
    {
        if (info.Failed) { HideDrawn(); return; }
        try { Drawn(info, owner); }
        catch (Exception e)
        {
            info.Failed = true; if (_failed++ < 10) Out.Line($"tip: a card of {info.Part} could not be drawn and is left out: {e.GetType().Name}: {Hover.FirstLine(e.Message)}{Where(e)}");
            try { _drawn?.Dispose(); } catch { } _drawn = null; _drawnIn = null; _drawnUp = false; _comeAt = -1; _shownKey = int.MinValue; _shownFor = IntPtr.Zero;
        }
    }
    private static string Where(Exception e) => e.StackTrace is { } s ? " (" + string.Join(" < ", s.Split('\n').Take(4).Select(l => l.Trim())) + ")" : "";

    private static void Drawn(Info info, IntPtr owner)
    {
        if (_box != null && _boxShown) { _box.style.display = DisplayStyle.None; _boxShown = false; }
        if (_drawnIn == null || _drawnIn.Pointer != info.Into.Pointer)
        {
            _drawn?.Dispose();
            _drawnIn = info.Into; _drawnUp = false;
            _drawn = new ClubView("olr-tip-drawn", info.Part, StaffCard.Pressed);
            _drawnIn.Add(_drawn.Root);
        }
        int key = Key(info);
        if (key == _shownKey && owner == _shownFor && _drawnUp && !Renewing) { if (_drawn.Busy) _drawn.Pump(2); return; }
        var card = info.Drawn(); if (card == null) { HideDrawn(); return; }      // not known yet: whoever asked for it says when (Again)
        card.Key ??= "card";
        if (Renewing) { (card.X, card.Y, card.Solid) = (_cardX, _cardY, true); _drawn.Show(new Bx { Kids = new() { card } }); _drawn.Pump(30); return; }
        _press = card.Any(b => b.Do != null) ? info : null; card.Solid = _press != null; _from = _ownerEl.worldBound; _leftAt = Time.realtimeSinceStartup; _again = false;
        var on = _drawnIn.WorldToLocal(_ownerEl.worldBound);
        (card.X, card.Y) = TipRule.Under(on.x, on.y, on.width, on.height, card.W, card.H, _drawnIn.layout.width, _drawnIn.layout.height, info.Aside); (_cardX, _cardY) = (card.X, card.Y);
        _drawn.Show(new Bx { Kids = new() { card } });
        _drawn.Pump(30);
        // a tile of the page made again since stands after it
        if (_drawnIn.hierarchy.IndexOf(_drawn.Root) != _drawnIn.hierarchy.childCount - 1) _drawn.Root.BringToFront();
        _comeAt = Fade.Enabled ? Beat.Clock : -1;
        _drawn.Root.style.opacity = Fade.Enabled ? 0f : 1f;
        _drawn.Root.style.display = DisplayStyle.Flex;
        _drawnUp = true; _shownKey = key; _shownFor = owner;
    }
    private static void HideDrawn() { _press = null; if (_drawnUp) { _drawn.Root.style.display = DisplayStyle.None; _drawnUp = false; _shownKey = int.MinValue; } }

    private static void HideCard() { if (_cardShown) { _card.style.display = DisplayStyle.None; _cardShown = false; _shownKey = int.MinValue; } }

    // 0.7.81 (code review): the tip is showing for this element now. A highlight its hit function keeps on by being
    // asked every frame (Finance's chart marker and donut slice, Key Findings' scatter dot) is kept while this is true:
    // Tick skips the hit test while nothing moves, so a frame stamp alone would blink it off every few frames.
    internal static bool Showing(VisualElement el)
    {
        if (el == null || !_boxShown) return false;
        try { return _shownFor == el.Pointer; } catch { return false; }
    }

    internal static bool Showing(IntPtr el) => el != IntPtr.Zero && _boxShown && _shownFor == el;

    // 0.7.81: the tip's box (Show keeps it last in its panel's root; Finance's marker sits just under it)
    internal static IntPtr BoxPtr { get { try { return _box == null ? IntPtr.Zero : _box.Pointer; } catch { return IntPtr.Zero; } } }

    internal static bool Moving => _comeAt >= 0;
    internal static bool Up => _boxShown || _cardShown || _drawnUp;
    internal static void Between() => Coming();
    private static void Coming()
    {
        float t = Mathf.Clamp01((float)((Beat.Clock - _comeAt) / Come));
        if (t >= 1f || !_boxShown && !_drawnUp) _comeAt = -1;
        if (_boxShown) _box.style.opacity = t;
        if (_drawnUp) _drawn.Root.style.opacity = t;
    }

    private static Glow _glow;
    private static void Light(Info info)
    {
        if (_glow != null && !ReferenceEquals(_glow, info?.Glow)) _glow.Set(null);
        _glow = info?.Glow;
        _glow?.Set(info.Key);
    }

    // lit: what stays lit without a tip
    private static void Hide(Info lit = null)
    {
        Light(lit);
        if (_box != null && _boxShown) { _box.style.display = DisplayStyle.None; _boxShown = false; }
        HideCard();
        HideDrawn();
        _shownKey = int.MinValue;
        _shownFor = IntPtr.Zero;
    }

    private static int Key(Info i)
    {
        var h = new HashCode();
        h.Add(i.Title); h.Add(i.Note); h.Add(i.Big); h.Add(i.Lead);
        foreach (var b in i.Bars) { h.Add(b.Label); h.Add(b.Score); }
        foreach (var r in i.Rows) { h.Add(r.Label); h.Add(r.Value); }
        return h.ToHashCode();
    }

    private static float _zoom = 1f;
    private static void Make()
    {
        _box = new VisualElement { name = "olr-tip" }; _zoom = 1f;
        var s = _box.style;
        s.display = DisplayStyle.None;   // 0.7.81: shown by Show once filled (so _boxShown is always the truth)
        _boxShown = false;
        s.position = Position.Absolute;
        s.minWidth = 200;
        s.maxWidth = 360;
        s.backgroundColor = KeyFindings.Hex(Olr.Well, 0.97f);
        KeyFindings.Border(_box, 1, KeyFindings.LineStrong);
        KeyFindings.Radius(_box, 6);
        s.paddingLeft = 0; s.paddingRight = 12; s.paddingTop = 9; s.paddingBottom = 10;
        s.flexDirection = FlexDirection.Row;
        _box.pickingMode = PickingMode.Ignore;
        _bar = new VisualElement();
        _bar.style.width = 3; _bar.style.marginLeft = 9; _bar.style.marginRight = 10; _bar.style.alignSelf = Align.Stretch;
        KeyFindings.Radius(_bar, 2);
        _bar.pickingMode = PickingMode.Ignore;
        _box.Add(_bar);
        var col = new VisualElement();
        col.style.flexGrow = 1;
        col.pickingMode = PickingMode.Ignore;
        _box.Add(col);
        _title = new VisualElement();
        _title.pickingMode = PickingMode.Ignore;
        col.Add(_title);
        _rows = new VisualElement();
        _rows.pickingMode = PickingMode.Ignore;
        _rows.style.marginTop = 6;
        col.Add(_rows);
        _note = new VisualElement();
        _note.pickingMode = PickingMode.Ignore;
        col.Add(_note);
    }

    private static void Fill(Info info)
    {
        _bar.style.backgroundColor = info.Accent;
        _title.Clear(); _rows.Clear(); _note.Clear();
        // a tip with bars has one width whatever they say; the others are as wide as their words
        _box.style.minWidth = info.Bars.Count > 0 ? 392 : info.Place != null ? TipRule.Slim : 200;
        _box.style.maxWidth = info.Bars.Count > 0 ? 392 : info.Place != null ? TipRule.Slim : 360;
        var top = info.Big == null ? _title : KeyFindings.Row(_title);
        if (info.Big != null) { top.pickingMode = PickingMode.Ignore; top.style.justifyContent = Justify.SpaceBetween; top.style.alignItems = Align.Center; }
        var t = KeyFindings.Lbl(top, info.Title, 13.5f, KeyFindings.Text, true);
        t.style.whiteSpace = WhiteSpace.Normal;
        if (info.Big != null)
        {
            t.style.flexShrink = 1; t.style.minWidth = 0; t.style.marginRight = 12;
            KeyFindings.Lbl(top, info.Big, 20f, info.Accent, true).style.flexShrink = 0;
        }
        if (!string.IsNullOrEmpty(info.Lead))
        {
            var lead = KeyFindings.Lbl(_title, info.Lead, 12f, KeyFindings.Soft);
            lead.style.whiteSpace = WhiteSpace.Normal; lead.style.marginTop = 2;
        }
        foreach (var (label, share, score) in info.Bars)
        {
            var r = KeyFindings.Row(_rows);
            r.pickingMode = PickingMode.Ignore;
            r.style.alignItems = Align.Center; r.style.height = 21; r.style.borderTopWidth = 1; r.style.borderTopColor = KeyFindings.Hex(Olr.Lifted);
            var name = KeyFindings.Lbl(r, label, 12, KeyFindings.Text);
            name.style.width = 140; name.style.flexShrink = 0; name.style.whiteSpace = WhiteSpace.NoWrap;
            var part = KeyFindings.Lbl(r, share + "%", 11.5f, KeyFindings.Muted);
            part.style.width = 34; part.style.flexShrink = 0;
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            var ts = track.style; ts.flexGrow = 1; ts.height = 5; ts.backgroundColor = KeyFindings.Hex(Olr.Bar); ts.overflow = Overflow.Hidden;
            KeyFindings.Radius(track, 2);
            r.Add(track);
            if (score >= 0)
            {
                var full = new VisualElement { pickingMode = PickingMode.Ignore };
                full.style.width = Length.Percent(score); full.style.height = 5; full.style.backgroundColor = ScoreTip.Colour(score);
                track.Add(full);
            }
            var v = KeyFindings.Lbl(r, score < 0 ? "-" : score.ToString(), 12.5f, score < 0 ? KeyFindings.Muted : ScoreTip.Colour(score), true);
            v.style.width = 32; v.style.flexShrink = 0; v.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        for (int ri = 0; ri < info.Rows.Count; ri++)
        {
            var (label, value) = info.Rows[ri];
            if (TipRule.Alone(label))
            {
                var say = KeyFindings.Lbl(_rows, value, 12.5f, info.Colours.TryGetValue(ri, out var own) ? own : KeyFindings.Text);
                say.style.marginTop = 2; say.style.whiteSpace = WhiteSpace.Normal; continue;
            }
            var r = KeyFindings.Row(_rows);
            r.pickingMode = PickingMode.Ignore;
            r.style.justifyContent = Justify.SpaceBetween;
            r.style.marginTop = 2;
            var l = KeyFindings.Lbl(r, label, 12, KeyFindings.Soft);
            l.style.marginRight = 16;
            // 0.7.83: a short value stays on one line ("98th percentile" wrapped in game, 19 Dec) and a long label wraps
            // instead; a long value (a tile's name) may still wrap, within 60% of the row
            l.style.flexShrink = 1; l.style.minWidth = 0; l.style.whiteSpace = WhiteSpace.Normal;
            var v = KeyFindings.Lbl(r, value, 12.5f, info.Colours.TryGetValue(ri, out var vc) ? vc : KeyFindings.Text, true);
            v.style.unityTextAlign = TextAnchor.MiddleRight;
            if ((value?.Length ?? 0) <= 24) { v.style.whiteSpace = WhiteSpace.NoWrap; v.style.flexShrink = 0; }
            else { v.style.whiteSpace = WhiteSpace.Normal; v.style.maxWidth = Length.Percent(60); }
        }
        if (!string.IsNullOrEmpty(info.Note))
        {
            var n = KeyFindings.Lbl(_note, info.Note, 11.5f, KeyFindings.Muted);
            n.style.marginTop = 6;
            n.style.whiteSpace = WhiteSpace.Normal;
        }
    }

    internal static string Ord(int p) => p + (p % 100 is 11 or 12 or 13 ? "th" : (p % 10) switch { 1 => "st", 2 => "nd", 3 => "rd", _ => "th" });
}
