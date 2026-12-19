using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.7.74 (Nathan 23:25, 15 Dec, in a match: "Clicking this pop up should bring up the custom pop up screen"). In a match,
// clicking a player's name (the player menu's top line, or any player link) made FM open its in-match player panel
// (FM.UI EmbeddedDataHandler.PersonReferenceClickedHandler, m_playerInMatchPanelRef: template MatchPlayerReport). Now
// the click shows the player hover card Nathan has been polishing instead: FM's own card template
// (PlayerReportPreviewTooltipContent, Look's skin keys off its Tooltip's olr-tip class) bound to the player the way the
// Key Findings icons bind it, in FM's tooltip frame, so Hover.cs adds the data strip as on every hover. It stays up until a
// click outside it (or another tooltip takes FM's frame). Look agreed the route (23:30); the plugin adds nothing visual.
// Never a dead click: whenever the card can't be shown (no player, no answer, FM's frame refused it, an empty card), FM's
// own panel is opened as before, from a copy of the click.
internal static class MatchCard
{
    private enum St { Idle, Asking, Binding, Showing, Shown }
    private static St _st = St.Idle;
    private static bool _pass;
    private static EmbeddedDataHandler.PersonReferenceClickedHandler _handler;
    private static Record _copy;
    private static Bindings.Key _view;
    private static TypedValue _person;
    private static VisualElement _card, _anchor;
    private static IBindingRoot _root;
    private static Tooltip _tip;
    private static IPanel _panel;
    private static float _at, _clickAt;
    private static int _isPlayer;   // -1 unknown, 0 no, 1 yes
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<object> Keep = new();
    private static int _notes, _routeNotes, _shownNotes;
    private static bool _rootHooked;
    private static IntPtr _hookedRoot;

    public static void Install(Harmony h)
    {
        var t = typeof(EmbeddedDataHandler.PersonReferenceClickedHandler);
        h.Patch(AccessTools.Method(t, nameof(EmbeddedDataHandler.PersonReferenceClickedHandler.HandleClicked)),
            prefix: new HarmonyMethod(typeof(MatchCard), nameof(ClickPrefix)));
        // observe only: FM opening a person panel in a match without the click above (the route was missed)
        try
        {
            h.Patch(AccessTools.Method(t, nameof(EmbeddedDataHandler.PersonReferenceClickedHandler.OpenPersonPanel)),
                postfix: new HarmonyMethod(typeof(MatchCard), nameof(OpenPostfix)));
        }
        catch (Exception e) { Note("matchcard: FM's panel opening not watched: " + FirstLine(e.Message)); }
        Out.Line("matchcard: watching player clicks in matches (the Outlier player card instead of FM's in-match panel)");
    }

    private static void OpenPostfix()
    {
        if (!MatchMode.Live || _pass) return;
        if (_routeNotes++ < 3) Out.Line("matchcard: FM opened a person panel in a match by a route Outlier did not take over");
    }

    private static bool ClickPrefix(EmbeddedDataHandler.PersonReferenceClickedHandler __instance, EmbeddedDataClickedEvent evt)
    {
        if (_pass || !MatchMode.Live) return true;
        try
        {
            var rec = evt?.Record;
            if (rec == null || __instance == null) return true;
            TypedValue person = null;
            var types = new List<string>();
            var copy = new Record();
            foreach (var kv in rec)
            {
                var v = kv.Value;
                copy.Add(kv.Key, v);
                Il2CppSystem.Object o = null;
                try { o = v?.Get(); } catch { }
                string tn = "null";
                try { tn = o == null ? "null" : o.GetIl2CppType().Name; } catch { }
                if (types.Count < 4) types.Add(tn);
                if (person == null && (tn.Contains("Person") || tn.Contains("Player"))) person = v;
            }
            if (person == null) { Note($"matchcard: a click in a match with no person in it ({string.Join(", ", types)}); FM's panel"); return true; }
            if (PlayerIcon.Template() == null) { Note("matchcard: FM's card template not loaded; FM's panel"); return true; }
            IPanel panel = null;
            try { panel = Tooltip.Visuals.s_floatingElement?.m_root?.panel; } catch { }
            if (panel == null || Tooltip.s_visuals == null) { Note("matchcard: FM's tooltip frame not found; FM's panel"); return true; }

            Close(false);   // a card already up (or on its way) for another click
            _handler = __instance;
            _copy = copy;
            _view = evt.ViewKey;
            _person = person;
            _panel = panel;
            _isPlayer = -1;
            _at = _clickAt = Time.realtimeSinceStartup;
            _st = St.Asking;
            Keep.Add(copy); Keep.Add(person);
            try { Handles.Add(Fm.Request(person, "IsPlayer", v => { if (_st == St.Asking) _isPlayer = Yes(v) ? 1 : 0; })); }
            catch { _isPlayer = 1; }
            if (_notes < 12) Note($"matchcard: player click in a match ({types[0]}): Outlier's card instead of FM's panel");
            return false;
        }
        catch (Exception e)
        {
            Note("matchcard: click: " + FirstLine(e.Message) + "; FM's panel");
            _st = St.Idle;
            return true;
        }
    }

    private static bool Yes(TypedValue v)
    {
        try
        {
            var s = v?.AsString() ?? "";
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase)) return true;
            var n = Fm.Num(v);
            return n != null && n.Value != 0;
        }
        catch { return false; }
    }

    public static void Tick(float now)
    {
        if (_st == St.Idle) return;
        try
        {
            switch (_st)
            {
                case St.Asking:
                    if (_isPlayer == 0) { Fallback("not a player"); return; }
                    if (_isPlayer == 1) { Bind(now); return; }
                    if (now - _at > 1.0f) Fallback("FM did not say whether it is a player");
                    return;
                case St.Binding:
                    if (now - _at < 0.3f) return;   // FM settles a card's bindings over a few frames (PlayerIcon's 0.3 s)
                    ShowCard(now);
                    return;
                case St.Showing:
                    Verify(now);
                    return;
                case St.Shown:
                    if (!Ours()) Close(false);
                    return;
            }
        }
        catch (Exception e) { Fallback("error: " + FirstLine(e.Message)); }
    }

    private static void Bind(float now)
    {
        var tree = PlayerIcon.Template().Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        _card = wrapped.Item1 ?? tree;
        _root = wrapped.Item2;
        _card.pickingMode = PickingMode.Ignore;
        PlayerIcon.Stash(_panel).Add(_card);   // laid out off screen; FM's frame takes the Tooltip's content when shown
        Bindings.Key key;
        if (_view.IsValid()) key = BindingUtils.CreateUniqueChild(Fm.B, _view, Fm.Span("olrmatchcard"));
        else { var span = Fm.Span("olrmatchcard" + (++_seq)); key = Fm.B.Create(ref span); }
        var bspan = Fm.Span("binding");
        Fm.B.Set(ref key, ref bspan, Fm.AsTyped(_person.Get()));
        if (_root != null) _root.Bind(ref key);
        _tip = PlayerIcon.FindTip(_card);
        if (_tip == null) { Fallback("no tooltip in FM's card"); return; }
        _at = now;
        _st = St.Binding;
        if (_notes < 12) Note($"matchcard: card bound ({(_view.IsValid() ? "under the match view" : "top-level node")})");
    }
    private static int _seq;

    private static void ShowCard(float now)
    {
        var root = _panel.visualTree;
        var rb = root.layout;
        _anchor = new VisualElement { name = "olr-matchcard-anchor" };
        _anchor.pickingMode = PickingMode.Ignore;
        var s = _anchor.style;
        s.position = Position.Absolute;
        s.width = 2; s.height = 2;
        s.left = float.IsNaN(rb.width) ? 600 : rb.width / 2f - 1f;
        s.top = float.IsNaN(rb.height) ? 80 : rb.height * 0.08f;
        root.hierarchy.Add(_anchor);
        HookRoot(root);
        Tooltip.s_visuals.Show(_anchor, _tip);
        _at = now;
        _st = St.Showing;
    }

    // FM's frame up and showing this card
    private static bool Ours()
    {
        try
        {
            var vis = Tooltip.s_visuals;
            return vis != null && _tip != null && vis.IsVisible && vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == _tip.Pointer;
        }
        catch { return false; }
    }

    private static void Verify(float now)
    {
        bool ours = Ours();
        if (!ours && now - _at > 0.3f) { Fallback("FM's frame did not show the card"); return; }
        if (now - _at < 0.45f) return;
        // the card's grid in FM's frame, laid out (PlayerIcon.CheckShown's test)
        VisualElement cc = null;
        try { cc = Tooltip.s_visuals.m_contentContainer; } catch { }
        VisualElement grid = null, tipEl = null, block = null;
        if (cc != null)
            foreach (var e in PlayerIcon.Walk(cc, 0))
            {
                if (tipEl == null && e.ClassListContains("olr-tip")) tipEl = e;
                if (block == null && e.ClassListContains("grid-element--Block")) block = e;
                if (grid == null && (e.GetIl2CppType().Name.Contains("ScalableBindableGridLayoutElement")) && e.resolvedStyle.display != DisplayStyle.None) grid = e;
            }
        var gb = grid?.worldBound ?? default;
        if (grid == null || float.IsNaN(gb.height) || gb.height < 40 || gb.width < 40) { Fallback("FM's card came up empty"); return; }
        _st = St.Shown;
        Rect fb = default;
        try { fb = Tooltip.Visuals.s_floatingElement.m_root.worldBound; } catch { }
        if (_shownNotes++ < 3)
            Out.Line($"matchcard: card shown {(now - _clickAt) * 1000f:0} ms after the click; frame {fb.x:0},{fb.y:0} {fb.width:0}x{fb.height:0} on a {_panel.visualTree.layout.width:0}x{_panel.visualTree.layout.height:0} panel; " +
                     $"olr-tip {(tipEl != null ? "yes" : "NO")}, grid-element--Block under it {(tipEl != null && block != null && Under(block, tipEl) ? "yes" : "NO")}");
    }

    private static bool Under(VisualElement e, VisualElement root)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == root.Pointer) return true;
        return false;
    }

    // A click outside the card closes it (FM's own tooltip rules never pinned a card open).
    private static void HookRoot(VisualElement root)
    {
        if (_rootHooked && _hookedRoot == root.Pointer) return;
        Action<PointerDownEvent> down = e =>
        {
            try
            {
                if (_st != St.Shown) return;
                Rect fb = default;
                try { fb = Tooltip.Visuals.s_floatingElement.m_root.worldBound; } catch { }
                var p = e.position;
                if (fb.width > 0 && fb.Contains(new Vector2(p.x, p.y))) return;
                Close(true);
            }
            catch { }
        };
        var cb = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
        Keep.Add(down); Keep.Add(cb);
        root.RegisterCallback(cb, TrickleDown.TrickleDown);
        _rootHooked = true;
        _hookedRoot = root.Pointer;
    }

    private static void Close(bool hide)
    {
        if (_st == St.Idle) return;
        if (hide && Ours()) { try { Tooltip.s_visuals.Hide(); } catch { } }
        try { _anchor?.RemoveFromHierarchy(); } catch { }
        try { _card?.RemoveFromHierarchy(); } catch { }
        Fm.Release(Handles);
        _anchor = null; _card = null; _root = null; _tip = null; _person = null;
        _st = St.Idle;
        if (Keep.Count > 200) Keep.RemoveRange(0, 100);
    }

    // FM's own panel, from a copy of the click (the event itself is FM's pooled one, emptied after the click)
    private static void Fallback(string why)
    {
        var handler = _handler;
        var copy = _copy;
        var view = _view;
        if (Ours()) { try { Tooltip.s_visuals.Hide(); } catch { } }
        Close(false);
        Note($"matchcard: {why}; FM's panel opened instead");
        if (handler == null || copy == null) return;
        _pass = true;
        try
        {
            // the event holds only the record and the view key (EmbeddedDataClickedEventContext.FillEvent): FM's own pool
            EmbeddedDataClickedEvent evt = null;
            try { evt = SI.Core.EventBase<EmbeddedDataClickedEvent>.GetPooled(); } catch { }
            evt ??= new EmbeddedDataClickedEvent();
            evt.Record = copy;
            evt.ViewKey = view;
            handler.HandleClicked(evt);
        }
        catch (Exception e) { Note("matchcard: FM's panel could not be opened: " + FirstLine(e.Message)); }
        finally { _pass = false; }
    }

    private static void Note(string s) { if (_notes++ < 12) Out.Line(s); }
    private static string FirstLine(string s) { s ??= ""; int i = s.IndexOf('\n'); return i < 0 ? s : s.Substring(0, i); }
}
