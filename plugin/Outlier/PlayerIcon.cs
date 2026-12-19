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
        public Tooltip.TooltipManipulator Man;   // FM's manipulator pointed at the holder (taken off when the card is made again)
        public bool Bound, Hot, Targeted, Empty;
        public bool Held;   // FM's frame taken down for this card (no player yet): kept down until its player is there
        public Func<Tip.Info> Fallback;
        public float ShownAt;
        public float BoundAt, EnterAt;
        public int Renewals;   // made again since its player was last seen bound (more than 3: Outlier's tip for it)
        public string Why;     // why it is waiting to be made again (for the log)
    }

    private static readonly Dictionary<IntPtr, Icon> Icons = new();
    private static readonly List<Icon> Pending = new();
    // 0.7.69 (Nathan 21:08: "Player hover on the key findings screen is broken"; Nathan's crop: an empty dark box over the
    // icon). A card's player sits in a binding node made under the view of the screen the icon was first shown on
    // (FM's route, the only one that bound in game). Leaving the Data Hub destroys that view, and the player node
    // with it; the icons were kept for the next visit with their cards still bound to the dead node, so FM's frame
    // came up with an empty card (18 x 18 at the icon; 0.7.68 log: "could not read the card's player: key '0'").
    // B60 worked because every hover was on the first visit. Now a card whose player has gone is made again, FM's
    // way, under the view it is in now: a few a frame once Key Findings is back, at once on hover, and FM's frame is
    // never let up for a card without its player.
    private static readonly List<Icon> Stale = new();
    private static readonly List<Icon> Batch = new();
    // the tooltips of cards made again: never shown (only while off screen: an address can be reused by a new element)
    private static readonly HashSet<IntPtr> DeadTips = new();
    private static int _renewNotes, _guardNotes, _renewedInBatch;
    private static string _batchWhy;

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
                // Key Findings back on screen: a card whose player went with FM's last view is made again
                if (!have.Empty && Settled(have, Time.realtimeSinceStartup) && !Stale.Contains(have) && !Alive(have)) { have.Why = null; Stale.Add(have); }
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

    // 0.7.74: FM's card template for MatchCard (loaded once)
    internal static VisualTreeAsset Template() => _vta != null || (!_failed && Load()) ? _vta : null;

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
        float now = Time.realtimeSinceStartup;
        ic.Hot = true;
        ic.EnterAt = now;
        ic.Glyph.MarkDirtyRepaint();
        // its player gone (FM's screen changed since it was bound): made again on the next frame (first in line), shown
        // once bound (CheckHover)
        if (!ic.Empty && Settled(ic, now) && !Alive(ic)) Soon(ic, "hover");
    }

    private static void CheckHover(float now)
    {
        foreach (var ic in Icons.Values)
        {
            if (ic.Held && !ic.Empty && Alive(ic)) ic.Held = false;   // its player is there now: FM's frame may show it
            if ((ic.Empty || ic.Held) && ic.Hot)
            {
                // FM's own manipulator may still raise the (empty) frame: keep it down.
                try { var v = Tooltip.s_visuals; if (v != null && v.IsVisible && ic.Tip != null && v.ActiveTooltip != null && v.ActiveTooltip.Pointer == ic.Tip.Pointer) v.Hide(); } catch { }
                if (ic.Empty) continue;
            }
            if (!ic.Hot || ic.EnterAt <= 0 || now - ic.EnterAt < 0.9f) continue;
            var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
            var vis = Tooltip.s_visuals;
            bool showing = false;
            try { showing = vis != null && vis.IsVisible && vis.ActiveTooltip != null && tip != null && vis.ActiveTooltip.Pointer == tip.Pointer; } catch { }
            if (showing) { ic.EnterAt = 0; ic.ShownAt = now; if (_shows++ < 3) Out.Line("playericon: FM showed the card on hover"); continue; }
            if (tip == null || vis == null) { ic.EnterAt = 0; if (_shows++ < 6) Out.Line($"playericon: hover: no {(tip == null ? "tooltip" : "tooltip frame")}"); continue; }
            if (ic.Empty) { ic.EnterAt = 0; continue; }
            // a card made again on this hover: shown the frame its player is there (looked at every frame, 3 s at most)
            if (!Alive(ic)) { if (now - ic.EnterAt > 3f) ic.EnterAt = 0; continue; }
            ic.EnterAt = 0;
            ic.Renewals = 0;
            try { vis.Show(ic.Holder, tip); ic.ShownAt = now; if (_shows++ < 6) Out.Line("playericon: card shown by the fallback"); }
            catch (Exception e) { if (_shows++ < 6) Out.Line("playericon: hover show: " + e.Message); }
        }
    }

    // The card's player, read FM's way (the tooltip's "binding" node): false when the node has gone (FM destroyed the
    // view it was made under) or is empty.
    private static bool Alive(Icon ic)
    {
        try
        {
            var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
            if (tip == null) return false;
            var k = tip.Key;
            if (!k.IsValid()) return false;
            var span = Fm.Span("binding");
            var nk = Fm.B.FindNodeWithName(ref k, ref span);
            if (!nk.IsValid()) return false;
            var v = Fm.B.Get(ref nk);
            return v != null && v.Get() != null;
        }
        catch { return false; }
    }

    // Bound long enough for FM to have settled the card's bindings (they take a few frames), and not waiting to be.
    private static bool Settled(Icon ic, float now) => ic.BoundAt > 0 && now - ic.BoundAt >= 0.5f && !Pending.Contains(ic);

    // The card made again from FM's template, as when the icon was first made: the old card's manipulator off the icon
    // and the old card out of the stash; the new one is bound under the view the icon is in now (BindPending) and
    // FM's manipulator pointed at the icon 0.3 s later (Tick).
    private static void Renew(Icon ic, string why)
    {
        if (++ic.Renewals > 3)
        {
            ic.Empty = true;
            if (_renewNotes++ < 4) Out.Line("playericon: a card made again 3 times still had no player; that icon shows Outlier's player tip");
            return;
        }
        try
        {
            var vis = Tooltip.s_visuals;
            try { if (vis != null && ic.Tip != null && vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == ic.Tip.Pointer) vis.Hide(); } catch { }
            // FM's show already scheduled by the old manipulator (a hover just begun) is stopped before it lets go of the icon
            try { ic.Man?.m_scheduledMouseOver?.Pause(); } catch { }
            try { if (ic.Man != null) ic.Man.target = null; } catch { }
            if (ic.Tip != null) { if (DeadTips.Count > 2000) DeadTips.Clear(); DeadTips.Add(ic.Tip.Pointer); }
            try { ic.Card?.RemoveFromHierarchy(); } catch { }
            var tree = _vta.Instantiate();
            var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
            var card = wrapped.Item1 ?? tree;
            card.pickingMode = PickingMode.Ignore;
            ic.Card = card;
            ic.Root = wrapped.Item2;
            ic.Tip = null; ic.Man = null;
            ic.Targeted = false; ic.BoundAt = 0; ic.ShownAt = 0;
            if (!Pending.Contains(ic)) Pending.Add(ic);
            if (Batch.Count == 0) _batchAt = Time.realtimeSinceStartup;
            if (!Batch.Contains(ic)) Batch.Add(ic);
            _batchWhy ??= why;
            _renewedInBatch++;
            if (ic.Holder.panel != null) BindPending();   // bound in this frame when the icon is on screen
        }
        catch (Exception e)
        {
            // FM's card can't be made again: Outlier's own player tip for this icon, never an empty frame
            ic.Empty = true;
            if (_renewNotes++ < 4) Out.Line("playericon: card could not be made again (" + e.GetType().Name + "); this icon shows Outlier's player tip");
        }
    }

    // A card to be made again from the next Tick, ahead of the rest (never inside FM's call or a pointer event).
    private static void Soon(Icon ic, string why)
    {
        Stale.Remove(ic);
        Stale.Insert(0, ic);
        ic.Why = why;
    }

    // Key Findings back on screen: the cards whose player has gone are made again, a few a frame (0.5 ms).
    private static readonly System.Diagnostics.Stopwatch Sw = new();
    private static void RenewSome()
    {
        Sw.Restart();
        while (Stale.Count > 0 && Sw.Elapsed.TotalMilliseconds < 0.5)
        {
            var ic = Stale[0];
            Stale.RemoveAt(0);
            string why = ic.Why ?? "Key Findings shown again";
            ic.Why = null;
            if (ic.Holder?.panel == null || ic.Empty) continue;   // not on screen now: made again on its next visit or hover
            Renew(ic, why);
        }
    }

    // The proof in the log: once every card made again in a batch has settled (5 s at most), how many have their player.
    private static float _batchAt;
    private static void CheckBatch(float now)
    {
        if (Batch.Count == 0 || Stale.Count > 0) return;
        bool waiting = false;
        foreach (var ic in Batch) if (!ic.Empty && ic.Holder?.panel != null && (ic.BoundAt <= 0 || now - ic.BoundAt < 0.5f)) waiting = true;
        if (waiting && now - _batchAt < 5f) return;
        int ok = 0, n = 0;
        foreach (var ic in Batch) { if (ic.BoundAt <= 0) continue; n++; if (Alive(ic)) { ok++; ic.Renewals = 0; } }
        if (_renewNotes++ < 4)
            Out.Line($"playericon: {_renewedInBatch} cards made again ({_batchWhy}: their player had gone with the view FM closed); {ok} of {n} bound to their player 0.5 s later");
        Batch.Clear();
        _renewedInBatch = 0;
        _batchWhy = null;
    }

    // From Hover's postfix on FM's Tooltip.Visuals.Show, before the frame is drawn: an icon's card without its player
    // (gone, or still binding), or one switched to Outlier's tip, has FM's frame taken down in the same call, so the
    // empty box is never on screen. True when it was.
    public static bool Guard(Tooltip tooltip)
    {
        if (tooltip == null || Icons.Count == 0) return false;
        if (DeadTips.Count > 0 && DeadTips.Contains(tooltip.Pointer))
        {
            bool off = true;
            try { off = tooltip.panel == null; } catch { }
            if (off)
            {
                try { Tooltip.s_visuals?.Hide(); } catch { }
                if (_guardNotes++ < 3) Out.Line("playericon: FM's frame kept down for a card already made again (no empty box)");
                return true;
            }
        }
        Icon ic = null;
        foreach (var o in Icons.Values) if (o.Tip != null && o.Tip.Pointer == tooltip.Pointer) { ic = o; break; }
        if (ic == null) return false;
        float now = Time.realtimeSinceStartup;
        if (!ic.Empty && Alive(ic)) { ic.Renewals = 0; ic.Held = false; return false; }
        try { Tooltip.s_visuals?.Hide(); } catch { }
        if (!ic.Empty) ic.Held = true;
        string what = ic.Empty ? "switched to Outlier's tip" : !Settled(ic, now) ? "still binding" : "its player gone";
        if (!ic.Empty && Settled(ic, now)) Soon(ic, "FM showed it");
        if (_guardNotes++ < 3) Out.Line($"playericon: FM's frame kept down for a card {what} (no empty box)");
        return true;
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
            bool alive = Alive(ic);
            if (_diags++ < 4)
                Out.Line($"playericon: hover diag: frame visible {vis.IsVisible}, active is ours {(vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == tip.Pointer)}; " +
                         $"frame content {ccKids} children at {cb.x:0},{cb.y:0} {cb.width:0}x{cb.height:0}; tooltip {tipKids} children at {tb.x:0},{tb.y:0} {tb.width:0}x{tb.height:0} (parent #{tip.hierarchy.parent?.name}); " +
                         $"card grid {(grid == null ? "NOT FOUND" : $"{(inFrame ? "in the frame" : "outside the frame")} {gb.width:0}x{gb.height:0} with {gridKids} children")}; player bound {(alive ? "yes" : "NO")} -> {(empty ? "EMPTY" : "has content")}");
            if (!empty) continue;
            // 0.7.73 (Nathan 22:59: "The player hover switches to this pop up after 2 loaded player pop ups", Data Hub
            // and Squad). Nathan's 0.7.72 log: the second diag read "frame visible False, active is ours False; frame content
            // 0 children ... card grid NOT FOUND" - the pointer had left the icon within 0.3 s and FM had closed its
            // frame, which was read as FM's card being empty, and every icon was switched to Outlier's tip for good.
            // A card is judged only while FM's frame is up and showing it.
            bool ours = false;
            try { ours = vis.IsVisible && vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == tip.Pointer; } catch { }
            if (!ours) continue;
            try { vis.Hide(); } catch { }
            // its player gone (the 0.7.68 case): the card is made again; only a card empty WITH its player switches the
            // icons to Outlier's tip
            if (!alive) { if (!ic.Empty && Settled(ic, now)) Soon(ic, "FM's card came up without its player"); continue; }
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

    internal static VisualElement Stash(IPanel panel)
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
            if (man != null) { man.target = ic.Holder; ic.Man = man; }
            else { var nm = new Tooltip.TooltipManipulator(tip); nm.target = ic.Holder; Keep.Add(nm); ic.Man = nm; }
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

    internal static Tooltip FindTip(VisualElement root)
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
        if (Stale.Count > 0) RenewSome();
        if (Pending.Count > 0) BindPending();
        foreach (var ic in Icons.Values) if (!ic.Targeted && ic.BoundAt > 0 && now - ic.BoundAt > 0.3f && ic.Card?.panel != null) Target(ic);
        CheckBatch(now);
        CheckHover(now);
        CheckShown(now);
        if (_checked || _checkAt <= 0 || now < _checkAt || Icons.Count == 0) return;
        int shown = 0, bound = 0;
        string sample = null, why = null;
        foreach (var ic in Icons.Values)
        {
            if (ic.Holder?.panel == null || ic.BoundAt <= 0 || now - ic.BoundAt < 0.5f) continue;   // FM settles bindings over a few frames
            // 0.7.78 (code sweep 18 Dec): a card waiting to be made again (its view went) or showing Outlier's tip is no
            // test of the binding; counted, a return visit before the check could hide every icon for the session.
            if (ic.Empty || Stale.Contains(ic)) continue;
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
        if (shown == 0) { _checkAt = now + 0.5f; return; }   // not on screen yet: look again when it is (0.7.78: twice a second, not every frame)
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

    internal static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 12) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }
}
