using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A player hover icon beside names in Outlier's tables (Nathan 13 Dec 22:13 / 22:48: "I want a player hover
// pop up in the data hub key findings. The same icon found on the tactics and squad page").
//
// In game, 0.7.10 and 0.7.13 cloned FM's icon template (PlayerReportPreviewTooltip) but its inner
// template (the card itself) never came with it: "no Tooltip in the clone", so no icon was ever shown.
// Now:
//  * the icon is drawn here (a person glyph like FM's, hand cursor, brighter on hover);
//  * FM's card template itself, PlayerReportPreviewTooltipContent (BindingExpect > Tooltip > the player
//    report grids, no inner templates), is cloned beside it, wrapped FM's way
//    (BindingUtils.GetOrWrapInBindingRoot) and bound to a unique child of the view's key whose "binding"
//    node holds the player (0.7.13 log: view key found, wrapper made);
//  * hovering the icon asks FM's tooltip frame to show that Tooltip for the icon
//    (Tooltip.s_visuals.Show(icon, tooltip)), and leaving it hides it as FM does (DelayedHide), so FM's
//    own player card appears, with Outlier's data strip from Hover.cs.
// A second after the first icons are on screen, the binding is checked; icons whose card can't see its
// player are hidden, and the log says why.
internal static class PlayerIcon
{
    private const string ContentGuid = "550f4490628bfed4b9c63f1928ef099a";   // PlayerReportPreviewTooltipContent
    private static VisualTreeAsset _vta;
    private static bool _failed, _checked;
    private static float _checkAt;
    private static int _seq, _made, _shows;
    private static readonly List<object> Keep = new();

    private sealed class Icon
    {
        public VisualElement Holder, Glyph, Card;
        public IBindingRoot Root;
        public Il2CppSystem.Object Player;
        public Tooltip Tip;
        public bool Bound, Hot, Targeted, Empty;
        public Func<Tip.Info> Fallback;
        public float ShownAt;
        public float BoundAt, EnterAt;
    }

    private static readonly Dictionary<IntPtr, Icon> Icons = new();
    private static readonly List<Icon> Pending = new();

    private static readonly Color Idle = KeyFindings.Hex(0x8A95A5), HotC = KeyFindings.Hex(0xE3E8EE);

    public static VisualElement For(VisualElement parent, Il2CppSystem.Object player, Func<Tip.Info> fallback = null)
    {
        if (_failed || player == null || parent == null) return null;
        try
        {
            if (Icons.TryGetValue(player.Pointer, out var have) && have?.Holder != null)
            {
                have.Holder.RemoveFromHierarchy();
                parent.Add(have.Holder);
                return have.Holder;
            }
            if (_vta == null && !Load()) return null;

            var ic = new Icon { Player = player, Fallback = fallback };
            var holder = new VisualElement { name = "olr-player-icon" };
            var s = holder.style;
            s.width = 22; s.height = 22; s.flexShrink = 0; s.marginRight = 8;
            holder.AddToClassList("HasSIClickable");
            ic.Holder = holder;

            // The glyph: head and shoulders in a soft ring, like FM's preview icon.
            var glyph = new VisualElement();
            glyph.pickingMode = PickingMode.Ignore;
            glyph.style.position = Position.Absolute;
            glyph.style.left = 0; glyph.style.top = 0; glyph.style.right = 0; glyph.style.bottom = 0;
            holder.Add(glyph);
            ic.Glyph = glyph;
            KeyFindings.Paint(glyph, (p, r) =>
            {
                var col = ic.Hot ? HotC : Idle;
                var c = r.center;
                float R = Mathf.Min(r.width, r.height) / 2f - 1f;
                p.strokeColor = new Color(col.r, col.g, col.b, 0.55f);
                p.lineWidth = 1.2f;
                p.BeginPath(); p.Arc(c, R, 0f, 360f); p.Stroke();
                p.fillColor = col;
                p.BeginPath(); p.Arc(new Vector2(c.x, c.y - R * 0.28f), R * 0.3f, 0f, 360f); p.Fill();
                p.BeginPath();
                p.Arc(new Vector2(c.x, c.y + R * 0.62f), R * 0.52f, 180f, 360f);
                p.ClosePath();
                p.Fill();
            }, Keep);

            // FM's card, cloned beside the glyph (it shows in FM's floating frame, not here).
            var tree = _vta.Instantiate();
            var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
            var card = wrapped.Item1 ?? tree;
            ic.Root = wrapped.Item2;
            ic.Card = card;
            card.pickingMode = PickingMode.Ignore;
            // Not in the row (23:19: a dark box covered the name's first letter): it goes to an off-screen
            // stash once the icon is on a panel, and FM's tooltip is pointed at the icon instead.

            Action<PointerEnterEvent> enter = e => { try { Enter(ic); } catch (Exception ex) { if (_shows++ < 5) Out.Line("playericon: show: " + ex.Message); } };
            Action<PointerLeaveEvent> leave = e => { try { Leave(ic); } catch { } };
            var ed = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(enter);
            var ld = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(leave);
            Keep.Add(enter); Keep.Add(leave); Keep.Add(ed); Keep.Add(ld);
            holder.RegisterCallback(ed);
            holder.RegisterCallback(ld);

            parent.Add(holder);
            // If FM's card comes up empty (Nathan 00:39, third time), the frame is hidden and Outlier's own
            // tip shows the player's data instead: never an empty box.
            if (fallback != null) Tip.Add(holder, (_, __) => ic.Empty ? ic.Fallback() : null);
            Icons[player.Pointer] = ic;
            Keep.Add(player);
            Pending.Add(ic);   // bound from Tick once it is in the panel (its view key exists then)
            if (!_checked && _checkAt <= 0) _checkAt = Time.realtimeSinceStartup + 1.5f;
            return holder;
        }
        catch (Exception e)
        {
            _failed = true;
            Out.Line("playericon: " + e.GetType().Name + ": " + e.Message);
            return null;
        }
    }

    private static bool Load()
    {
        // By reflection: the extension class's other overloads name Addressables types, which this build
        // doesn't reference (the game has them at run time).
        System.Reflection.MethodInfo load = null;
        foreach (var m in typeof(SI.Core.VisualTreeAssetExtensions).GetMethods())
        {
            if (m.Name != "LoadVisualTreeAsset") continue;
            var ps = m.GetParameters();
            if (ps.Length == 2 && ps[0].ParameterType == typeof(string)) { load = m; break; }
        }
        if (load == null) { _failed = true; Out.Line("playericon: no LoadVisualTreeAsset(string, out handle)"); return false; }
        var args = new object[] { ContentGuid, null };
        _vta = load.Invoke(null, args) as VisualTreeAsset;
        Keep.Add(args[1]);
        if (_vta == null) { _failed = true; Out.Line("playericon: FM's player card template did not load"); return false; }
        Out.Line("playericon: FM's player card template loaded");
        return true;
    }

    // FM's own manipulator (now on the icon) shows the card; if it hasn't after a moment, ask the frame directly.
    private static void Enter(Icon ic)
    {
        ic.Hot = true;
        ic.EnterAt = Time.realtimeSinceStartup;
        ic.Glyph.MarkDirtyRepaint();
    }

    private static void CheckHover(float now)
    {
        foreach (var ic in Icons.Values)
        {
            if (ic.Empty && ic.Hot)
            {
                // FM's own manipulator may still raise the (empty) frame: keep it down.
                try { var v = Tooltip.s_visuals; if (v != null && v.IsVisible && ic.Tip != null && v.ActiveTooltip != null && v.ActiveTooltip.Pointer == ic.Tip.Pointer) v.Hide(); } catch { }
                continue;
            }
            if (!ic.Hot || ic.EnterAt <= 0 || now - ic.EnterAt < 0.9f) continue;
            ic.EnterAt = 0;
            var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
            var vis = Tooltip.s_visuals;
            bool showing = false;
            try { showing = vis != null && vis.IsVisible && vis.ActiveTooltip != null && tip != null && vis.ActiveTooltip.Pointer == tip.Pointer; } catch { }
            if (showing) { ic.ShownAt = now; if (_shows++ < 3) Out.Line("playericon: FM showed the card on hover"); continue; }
            if (tip == null || vis == null) { if (_shows++ < 6) Out.Line($"playericon: hover: no {(tip == null ? "tooltip" : "tooltip frame")}"); continue; }
            if (ic.Empty) continue;
            try { vis.Show(ic.Holder, tip); ic.ShownAt = now; if (_shows++ < 6) Out.Line("playericon: card shown by the fallback"); }
            catch (Exception e) { if (_shows++ < 6) Out.Line("playericon: hover show: " + e.Message); }
        }
    }

    // 0.3 s after FM shows the card: what is actually in its frame (coordinator 00:40: "log exactly what
    // happens on hover"). An empty frame is hidden and the icon switches to Outlier's data tip.
    private static int _diags;
    private static void CheckShown(float now)
    {
        foreach (var ic in Icons.Values)
        {
            if (ic.ShownAt <= 0 || now - ic.ShownAt < 0.3f) continue;
            ic.ShownAt = 0;
            var vis = Tooltip.s_visuals;
            var tip = ic.Tip;
            if (vis == null || tip == null) continue;
            VisualElement cc = null;
            try { cc = vis.m_contentContainer; } catch { }
            int ccKids = cc?.hierarchy.childCount ?? -1, tipKids = tip.hierarchy.childCount;
            var cb = cc?.worldBound ?? default;
            var tb = tip.worldBound;
            // The card's grid: where is it, how big, how many tiles.
            VisualElement grid = null; int gridKids = 0; Rect gb = default;
            foreach (var root in new[] { cc, (VisualElement)tip })
            {
                if (root == null) continue;
                foreach (var e in Walk(root, 0)) if (e.GetType().Name.Contains("ScalableBindableGridLayoutElement") || Fm.Cls(e).Contains("ScalableBindableGridLayoutElement"))
                    { if (e.resolvedStyle.display == DisplayStyle.None) continue; grid = e; break; }
                if (grid != null) break;
            }
            if (grid != null) { gb = grid.worldBound; gridKids = grid.hierarchy.childCount; }
            bool inFrame = grid != null && cc != null && IsUnder(grid, cc);
            bool empty = grid == null || float.IsNaN(gb.height) || gb.height < 40 || gb.width < 40;
            if (_diags++ < 4)
                Out.Line($"playericon: hover diag: frame visible {vis.IsVisible}, active is ours {(vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == tip.Pointer)}; " +
                         $"frame content {ccKids} children at {cb.x:0},{cb.y:0} {cb.width:0}x{cb.height:0}; tooltip {tipKids} children at {tb.x:0},{tb.y:0} {tb.width:0}x{tb.height:0} (parent #{tip.hierarchy.parent?.name}); " +
                         $"card grid {(grid == null ? "NOT FOUND" : $"{(inFrame ? "in the frame" : "outside the frame")} {gb.width:0}x{gb.height:0} with {gridKids} children")} -> {(empty ? "EMPTY" : "has content")}");
            if (!empty) continue;
            try { vis.Hide(); } catch { }
            if (ic.Fallback != null && !ic.Empty)
            {
                foreach (var o in Icons.Values) o.Empty = true;   // same cause for every icon: switch them all
                Out.Line("playericon: FM's card came up empty; frame hidden, icons now show Outlier's player tip");
            }
        }
    }

    private static bool IsUnder(VisualElement e, VisualElement root)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == root.Pointer) return true;
        return false;
    }

    private static VisualElement Stash(IPanel panel)
    {
        var root = panel.visualTree;
        for (int i = 0; i < root.hierarchy.childCount; i++) if (root.hierarchy[i]?.name == "olr-icon-stash") return root.hierarchy[i];
        var st = new VisualElement { name = "olr-icon-stash" };
        st.pickingMode = PickingMode.Ignore;
        st.style.position = Position.Absolute;
        st.style.left = -30000; st.style.top = 0; st.style.width = 1400; st.style.height = 900;   // room for the card to lay out
        root.hierarchy.Add(st);
        return st;
    }

    private static void Target(Icon ic)
    {
        var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
        if (tip == null) return;
        try
        {
            var man = tip.m_manipulator;
            if (man != null) man.target = ic.Holder;
            else { var nm = new Tooltip.TooltipManipulator(tip); nm.target = ic.Holder; Keep.Add(nm); }
            ic.Targeted = true;
            if (_made++ < 4) Out.Line($"playericon: FM's tooltip now listens on the icon ({(man != null ? "its own manipulator moved" : "new manipulator")})");
        }
        catch (Exception e) { ic.Targeted = true; if (_made++ < 6) Out.Line("playericon: target: " + e.Message); }
    }

    private static void Leave(Icon ic)
    {
        ic.Hot = false;
        ic.EnterAt = 0;
        ic.Glyph.MarkDirtyRepaint();
        var vis = Tooltip.s_visuals;
        if (vis == null || ic.Tip == null) return;
        try { if (vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == ic.Tip.Pointer) vis.DelayedHide(); } catch { }
    }

    private static Tooltip FindTip(VisualElement root)
    {
        foreach (var e in Walk(root)) { var t = e.TryCast<Tooltip>(); if (t != null) return t; }
        return null;
    }

    private static void BindPending()
    {
        for (int i = Pending.Count - 1; i >= 0; i--)
        {
            var ic = Pending[i];
            if (ic.Holder.panel == null) continue;
            Pending.RemoveAt(i);
            try
            {
                if (ic.Card.panel == null) Stash(ic.Holder.panel).Add(ic.Card);
                Bindings.Key view = default;
                try { view = BindingUtils.GetViewKey(ic.Holder.hierarchy.parent ?? ic.Holder); } catch { }
                Bindings.Key key;
                if (view.IsValid()) key = BindingUtils.CreateUniqueChild(Fm.B, view, Fm.Span("olrplayericon"));
                else { var span = Fm.Span("olrplayericon" + (++_seq)); key = Fm.B.Create(ref span); }
                var bspan = Fm.Span("binding");
                Fm.B.Set(ref key, ref bspan, Fm.AsTyped(ic.Player));
                if (ic.Root != null) ic.Root.Bind(ref key);
                ic.BoundAt = Time.realtimeSinceStartup;
                if (_made++ < 1) Out.Line($"playericon: first card bound: view key {(view.IsValid() ? "found" : "none (top-level node)")}, wrapper {(ic.Root != null ? "yes" : "none")}, tooltip {(FindTip(ic.Card) != null ? "present" : "MISSING")}");
            }
            catch (Exception e) { if (_made++ < 3) Out.Line("playericon: bind: " + e.Message); }
        }
    }

    public static void Tick(float now)
    {
        if (Pending.Count > 0) BindPending();
        foreach (var ic in Icons.Values) if (!ic.Targeted && ic.BoundAt > 0 && now - ic.BoundAt > 0.3f && ic.Card?.panel != null) Target(ic);
        CheckHover(now);
        CheckShown(now);
        if (_checked || _checkAt <= 0 || now < _checkAt || Icons.Count == 0) return;
        int shown = 0, bound = 0;
        string sample = null, why = null;
        foreach (var ic in Icons.Values)
        {
            if (ic.Holder?.panel == null || ic.BoundAt <= 0 || now - ic.BoundAt < 0.5f) continue;   // FM settles bindings over a few frames
            shown++;
            var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
            if (tip == null) { why ??= "no Tooltip in the clone"; continue; }
            try
            {
                var k = tip.Key;
                if (!k.IsValid()) { why ??= "tooltip key not valid"; continue; }
                var span = Fm.Span("binding");
                var nk = Fm.B.FindNodeWithName(ref k, ref span);
                if (!nk.IsValid()) { why ??= "no 'binding' node from the tooltip's key"; continue; }
                var v = Fm.B.Get(ref nk);
                if (v == null || v.Get() == null) { why ??= "'binding' node empty"; continue; }
                ic.Bound = true;
                bound++;
                sample ??= Fm.Cls(v.Get());
            }
            catch (Exception e) { why ??= e.Message; }
        }
        if (shown == 0) return;   // not on screen yet: look again when it is
        _checked = true;
        Out.Line($"playericon: {bound} of {shown} cards bound to their player ({sample}){(why != null ? "; first miss: " + why : "")}");
        // Nothing bound at all: FM's card can't be reached this way; hide every icon rather than show dead ones.
        // Some bound: keep them all (a late one binds the same way as its neighbours).
        if (bound == 0)
        {
            _failed = true;
            foreach (var ic in Icons.Values) try { ic.Holder.style.display = DisplayStyle.None; } catch { }
            Out.Line("playericon: no card bound, so no icons are shown");
        }
        else foreach (var ic in Icons.Values) ic.Bound = true;
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 12) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }
}
