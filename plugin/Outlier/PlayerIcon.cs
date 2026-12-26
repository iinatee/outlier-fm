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
    // One of the staff (Nathan 26 Dec 2026, on 0.37, Responsibilities: "a staff hover next to the member's name where available, such as with the players"): FM's card for
    // them, NonPlayerReportPreviewTooltip, which FM puts beside names in its staff tables. It takes the person under the same name ("binding"). A manager who is
    // a human has none.
    private const string StaffGuid = "435b45f976d924542ba614581a0191d1";
    private static VisualTreeAsset _vta, _staffVta; private static bool _staffFailed;
    private static bool _failed, _checked;
    private static int _seq, _made, _shows;
    private static readonly List<object> Keep = new();

    // 0.10.8 (Nathan 21 Dec 22:59: "I want the small player image shown on the player row, like it is in the squad screen. The
    // hover icon needs to be the same as it is there too"): the icon is FM's own, by FM's style class for it, at the size and
    // spacing of FM's squad table (12 in a 16 hot spot, 2 before the name); a player's row has the player's picture before
    // it (Faces), as there.
    //
    // 0.9.4 (Nathan 21 Dec 21:09: "I don't like how big the player hover icon is, and that isn't present NEARLY enough
    // throughout the data hub"): the icon is a small bare glyph and can stand beside any number of names, the same player's
    // as often as needed. FM's card (a whole template of player report tiles) is made only when an icon is first hovered,
    // the way MatchCard makes its card on a click, and the last MaxCards are kept; before, every icon on screen had its own
    // from the start, and one player could have only one icon (it moved from list to list).
    internal const float Size = 16f, Gap = 2f, Room = Size + Gap;   // what a name cell sets aside for it
    private const float GlyphSize = 12f;
    private const string FmIcon = "ui-concepts-object-preview_small";
    private const int MaxCards = 12;

    private sealed class Icon
    {
        public VisualElement Holder, Glyph, Card;
        public IBindingRoot Root;
        public Il2CppSystem.Object Player;
        public bool Staff;
        public Func<Il2CppSystem.Object> Find;   // the player, looked up on the first hover (a list of 80 names asks for none)
        public float OffAt = -1f;                // when it was last seen off screen (-1: on screen)
        public float MadeAt;
        public EventCallback<PointerEnterEvent> OnEnter;
        public EventCallback<PointerLeaveEvent> OnLeave;
        public readonly List<object> Keep = new();
        public Tooltip Tip;
        public Tooltip.TooltipManipulator Man;   // FM's manipulator pointed at the holder (taken off when the card is made again)
        public bool Hot, Targeted, Empty;
        public bool Held;   // FM's frame taken down for this card (no player yet): kept down until its player is there
        public Func<Tip.Info> Fallback;
        public float ShownAt;
        public float BoundAt, EnterAt;
        public int Renewals;   // made again since its player was last seen bound (more than 3: Outlier's tip for it)
        public string Why;     // why it is waiting to be made again (for the log)
        public bool Kept;      // its maker lets it go (Gone), not the sweep: a page FM puts away and brings back
        public bool Late;      // FM's card hasn't come on this hover: Outlier's tip until it does
        public int Empties;    // hovers its card came up empty on
        public float HotAt;    // when this hover began
        public bool ByTip;     // the mouse was seen on it by the tip's look: it gets no events of its own there
    }

    private static readonly Dictionary<IntPtr, Icon> Icons = new();
    private static readonly List<Icon> Carded = new();   // the icons with one of FM's cards, the last hovered at the end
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

    private static Color Idle => KeyFindings.Hex(Olr.Mute); private static Color HotC => KeyFindings.Hex(Olr.Text);

    // face: the size of the player's picture before the icon (0: none), kept under id (Faces.Id).
    // kept: the page it is on may be put away for long and come back; it goes when its maker says so (Gone).
    public static VisualElement For(VisualElement parent, Il2CppSystem.Object player, Func<Tip.Info> fallback = null, float face = 0f, string id = null, bool kept = false, bool staff = false)
    {
        if (player == null) return null;
        if (face > 0f && id != null) Faces.Add(parent, face, () => id, () => player);
        return Make(parent, player, null, fallback, null, kept, staff);
    }

    // A kept icon's page is made again or closed: let go by the sweep as any other
    internal static void Gone(VisualElement holder)
    {
        if (holder == null) return;
        if (Icons.TryGetValue(holder.Pointer, out var ic)) { ic.Kept = false; ic.OffAt = -1f; }
        Tip.Gone(holder);
    }

    // ---- a name's player -----------------------------------------------------------------------------------------------
    //
    // Data Hub graphs and lists know a player by name and by FM's record of the point (its Player field is the
    // PersonReference FM's own clicks carry). The records are kept by name as the names come in.
    private static readonly Dictionary<string, SI.Bindable.DynamicReference> Records = new();
    internal static void Known(string name, SI.Bindable.DynamicReference rec)
    {
        if (string.IsNullOrEmpty(name) || rec == null) return;
        if (Records.Count > 3000) Records.Clear();
        Records[name] = rec;
    }

    // An icon for a name on the Data Hub. name is asked for at the hover: it may still be on its way when the row is made.
    // scope: as Tip.Add's (FM's tile, whose button lies over the graph the icon is in).
    internal static VisualElement ForName(VisualElement parent, Func<string> name, bool own, VisualElement scope = null, float face = 0f, Func<string> raw = null)
    {
        if (face > 0f) Faces.Add(parent, face, () => Faces.Id(raw?.Invoke(), name(), own), () => Player(name(), own));
        return Make(parent, null, () => Player(name(), own), () => TipFor(name(), own), scope);
    }

    private static Il2CppSystem.Object Player(string name, bool own)
    {
        if (string.IsNullOrEmpty(name)) return null;
        if (own) foreach (var p in Squad.Players) if (p.Obj != null && p.Name == name) return p.Obj;
        if (Records.TryGetValue(name, out var r))
            try
            {
                foreach (var kv in r)
                    if (Fm.PropName(kv.Key) == "Player") { var o = kv.Value?.Get(); if (o != null) return o; break; }
            }
            catch { }   // the record went with its screen
        try { if (League.ByName.TryGetValue(name.ToLowerInvariant(), out var k)) return k.Src?.Get(); } catch { }
        return null;
    }

    private static Tip.Info TipFor(string name, bool own)
    {
        if (own) foreach (var p in Squad.Players) if (p.Name == name) return KeyFindings.PlayerTip(p);
        var i = new Tip.Info { Title = string.IsNullOrEmpty(name) ? "Not named yet" : name, Accent = Idle };
        if (!string.IsNullOrEmpty(name) && League.ByName.TryGetValue(name.ToLowerInvariant(), out var k) && !string.IsNullOrEmpty(k.Team)) i.Row("Club", k.Team);
        i.Note = "FM's player card isn't available here.";
        return i;
    }

    private static VisualElement Make(VisualElement parent, Il2CppSystem.Object player, Func<Il2CppSystem.Object> find, Func<Tip.Info> fallback, VisualElement scope = null, bool kept = false, bool staff = false)
    {
        if (_failed || parent == null) return null;
        try
        {
            var ic = new Icon { Player = player, Find = find, Fallback = fallback, MadeAt = Time.realtimeSinceStartup, Kept = kept, Staff = staff };
            var holder = new VisualElement { name = "olr-player-icon" };
            var s = holder.style;
            s.width = Size; s.height = Size + 6; s.flexShrink = 0; s.marginRight = Gap;   // taller than the icon: easy to hit
            s.alignItems = Align.Center; s.justifyContent = Justify.Center;
            holder.AddToClassList("HasSIClickable");
            ic.Holder = holder;

            // FM's icon by its class: FM's sheets give it the picture, and its quiet look until hovered (Light). Where they
            // don't, a head and shoulders is drawn, as before 0.10.8.
            var glyph = new VisualElement();
            glyph.pickingMode = PickingMode.Ignore;
            glyph.AddToClassList(FmIcon);
            glyph.style.width = GlyphSize; glyph.style.height = GlyphSize; glyph.style.flexShrink = 0;
            holder.Add(glyph);
            ic.Glyph = glyph;
            KeyFindings.Paint(glyph, (p, r) =>
            {
                if (HasPicture(glyph)) return;
                var c = r.center;
                float R = GlyphSize / 2f;
                p.fillColor = HotC;
                p.BeginPath(); p.Arc(new Vector2(c.x, c.y - R * 0.42f), R * 0.46f, 0f, 360f); p.Fill();
                p.BeginPath();
                p.Arc(new Vector2(c.x, c.y + R * 0.95f), R * 0.82f, 180f, 360f);
                p.ClosePath();
                p.Fill();
            }, ic.Keep);

            Action<PointerEnterEvent> enter = e => { try { Enter(ic); } catch (Exception ex) { if (_shows++ < 5) Out.Line("playericon: show: " + ex.Message); } };
            Action<PointerLeaveEvent> leave = e => { try { Leave(ic); } catch { } };
            ic.OnEnter = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(enter);
            ic.OnLeave = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(leave);
            ic.Keep.Add(enter); ic.Keep.Add(leave);
            holder.RegisterCallback(ic.OnEnter);
            holder.RegisterCallback(ic.OnLeave);

            parent.Add(holder);
            // If FM's card comes up empty (Nathan 00:39, third time), the frame is hidden and Outlier's own
            // tip shows the player's data instead: never an empty box.
            // 0.10.23: the same where FM's card hasn't come a second into the hover (Late), and a hover the icon's own events
            // didn't tell of begins here: the tip looks for itself where the mouse is.
            if (fallback != null) Tip.Add(holder, scope, (at, __) =>
            {
                if (!ic.Hot) { if (!InView(holder, at)) return null; ic.ByTip = true; Over(holder); }
                return ic.Empty || ic.Late ? ic.Fallback() : null;
            }, kept);
            Icons[holder.Pointer] = ic;
            return holder;
        }
        catch (Exception e)
        {
            _failed = true;
            Out.Line("playericon: " + e.GetType().Name + ": " + e.Message);
            return null;
        }
    }

    // Not scrolled out of the list it is in
    private static bool InView(VisualElement holder, Vector2 at)
    {
        var pos = holder.LocalToWorld(at);
        for (var a = holder.hierarchy.parent; a != null; a = a.hierarchy.parent)
            if (a.ClassListContains("unity-scroll-view__content-viewport") && !a.worldBound.Contains(pos)) return false;
        return true;
    }

    // FM's icon is at 65% until hovered (its sheet's own values, with its 0.15 s between them).
    private static void Light(Icon ic) { if (ic.Hot) ic.Glyph.style.opacity = 1f; else ic.Glyph.style.opacity = StyleKeyword.Null; }

    private static int _iconNotes;
    private static bool HasPicture(VisualElement glyph)
    {
        bool has = false;
        try { var b = glyph.resolvedStyle.backgroundImage; has = b.texture != null || b.sprite != null || b.vectorImage != null; } catch { }
        if (_iconNotes++ < 1) Out.Line(has ? "playericon: FM's own icon" : "playericon: FM's sheets gave no icon; Outlier's drawn");
        return has;
    }

    // The icon's card from FM's template, on its first hover (or its first since the card was dropped): bound under the
    // view the icon is in (BindPending), shown once it has settled (CheckHover).
    private static void Card(Icon ic)
    {
        if (ic.Card != null || ic.Empty) return;
        if (ic.Player == null)
        {
            try { ic.Player = ic.Find?.Invoke(); } catch { }
            if (ic.Player == null) { ic.Empty = true; if (_found++ < 4) Out.Line("playericon: no FM player for that name; Outlier's tip"); return; }
        }
        if (ic.Staff ? _staffVta == null && !LoadStaff() : _vta == null && !Load()) { ic.Empty = true; return; }
        NewCard(ic);
        Carded.Add(ic);
        for (int i = 0; Carded.Count > MaxCards && i < Carded.Count; )
            if (Carded[i] != ic && !Carded[i].Hot) DropCard(Carded[i]); else i++;
    }
    private static int _found;
    private static Icon _want;   // hovered, its card not made yet

    private static void NewCard(Icon ic)
    {
        var tree = (ic.Staff ? _staffVta : _vta).Instantiate();
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(tree);
        var card = wrapped.Item1 ?? tree;
        card.pickingMode = PickingMode.Ignore;
        ic.Card = card;
        ic.Root = wrapped.Item2;
        ic.Tip = null; ic.Man = null;
        ic.Targeted = false; ic.BoundAt = 0; ic.ShownAt = 0;
        // Not in the row (23:19: a dark box covered the name's first letter): it goes to an off-screen stash, and FM's
        // tooltip is pointed at the icon instead.
        if (!Pending.Contains(ic)) Pending.Add(ic);
        if (ic.Holder.panel != null) BindPending();
    }

    // The card let go: FM's manipulator off the icon first, so FM never shows a card that has gone.
    private static void DropCard(Icon ic)
    {
        Carded.Remove(ic); Pending.Remove(ic); Stale.Remove(ic); Batch.Remove(ic);
        Detach(ic);
        ic.Card = null; ic.Root = null; ic.Tip = null; ic.Man = null;
        ic.Targeted = false; ic.Held = false; ic.BoundAt = 0; ic.ShownAt = 0; ic.Renewals = 0;
    }

    private static void Detach(Icon ic)
    {
        var vis = Tooltip.s_visuals;
        try { if (vis != null && ic.Tip != null && vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == ic.Tip.Pointer) vis.Hide(); } catch { }
        // FM's show already scheduled by the old manipulator (a hover just begun) is stopped before it lets go of the icon
        try { ic.Man?.m_scheduledMouseOver?.Pause(); } catch { }
        try { if (ic.Man != null) ic.Man.target = null; } catch { }
        if (ic.Tip != null) { if (DeadTips.Count > 2000) DeadTips.Clear(); DeadTips.Add(ic.Tip.Pointer); }
        try { ic.Card?.RemoveFromHierarchy(); } catch { }
    }

    // Lists are made again with every sort, lens and visit: an icon off screen for 20 s is let go with its card and its
    // callbacks. A slice a call, so hundreds of icons cost next to nothing.
    private static readonly List<IntPtr> SweepQ = new();
    private static float _sweepAt;
    private static void Sweep(float now)
    {
        if (SweepQ.Count == 0)
        {
            if (now < _sweepAt || Icons.Count == 0) return;
            _sweepAt = now + 5f;
            SweepQ.AddRange(Icons.Keys);
        }
        for (int n = 0; n < 10 && SweepQ.Count > 0; n++)
        {
            var k = SweepQ[^1];
            SweepQ.RemoveAt(SweepQ.Count - 1);
            if (!Icons.TryGetValue(k, out var ic)) continue;
            if (ic.Kept || ic.Holder.panel != null) { ic.OffAt = -1f; continue; }
            if (ic.OffAt < 0f) { ic.OffAt = now; continue; }
            if (now - ic.OffAt < 20f) continue;
            if (ic.Card != null) DropCard(ic);
            try { ic.Holder.UnregisterCallback(ic.OnEnter); ic.Holder.UnregisterCallback(ic.OnLeave); } catch { }
            Icons.Remove(k);
        }
    }

    // 0.7.74: FM's card template for MatchCard (loaded once)
    internal static VisualTreeAsset Template() => _vta != null || (!_failed && Load()) ? _vta : null;

    private static bool LoadStaff()
    {
        if (_staffFailed) return false;
        try { _staffVta = LoadTemplate(StaffGuid, Keep); } catch (Exception e) { Out.Line("playericon: " + Hover.FirstLine(e.Message)); }
        _staffFailed = _staffVta == null; Out.Line(_staffFailed ? "playericon: FM's staff card template did not load" : "playericon: FM's staff card template loaded"); return !_staffFailed;
    }

    private static bool Load()
    {
        _vta = LoadTemplate(ContentGuid, Keep);
        if (_vta == null) { _failed = true; Out.Line("playericon: FM's player card template did not load"); return false; }
        Out.Line("playericon: FM's player card template loaded");
        return true;
    }

    // One of FM's templates by its GUID, with its load handle kept (null: not loaded). By reflection: the extension class's
    // other overloads name Addressables types, which this build doesn't reference (the game has them at run time).
    internal static VisualTreeAsset LoadTemplate(string guid, List<object> keep)
    {
        foreach (var m in typeof(SI.Core.VisualTreeAssetExtensions).GetMethods())
        {
            if (m.Name != "LoadVisualTreeAsset") continue;
            var ps = m.GetParameters();
            if (ps.Length != 2 || ps[0].ParameterType != typeof(string)) continue;
            var args = new object[] { guid, null };
            var vta = m.Invoke(null, args) as VisualTreeAsset;
            keep.Add(args[1]);
            return vta;
        }
        Out.Line("playericon: no LoadVisualTreeAsset(string, out handle)");
        return null;
    }

    // FM's own manipulator (now on the icon) shows the card; if it hasn't after a moment, ask the frame directly.
    private static void Enter(Icon ic)
    {
        float now = Time.realtimeSinceStartup;
        ic.Hot = true;
        ic.EnterAt = ic.HotAt = now;
        ic.Late = false;
        _hot = _on = ic;
        Light(ic);
        // its card came up empty the last time: once more (FM may still have been making its tiles), then Outlier's tip
        if (ic.Empty && ic.Card != null && ic.Empties is 1) { DropCard(ic); ic.Empty = false; }
        if (ic.Empty) return;
        if (ic.Card == null) { _want = ic; return; }   // made from Tick once the pointer has rested on it: sweeping down a list makes none
        if (Carded.Remove(ic)) Carded.Add(ic);   // the last one hovered goes last
        // its player gone (FM's screen changed since it was bound): made again on the next frame (first in line), shown
        // once bound (CheckHover)
        if (Settled(ic, now) && !Alive(ic)) Soon(ic, "hover");
    }

    // 0.10.23 (Nathan 23 Dec 00:17, Scouting: "The hover icons don't load"): nothing in the log told of it, so whatever keeps
    // FM's card away, a hover never ends in nothing. A second in without the card, Outlier's own tip says who it is; FM's still
    // takes its place if it comes. The log has the first hovers of each page, and why there was no card.
    private const float InTime = 1f;
    private static Icon _hot, _on;
    // the mouse is on an icon: what lies under it says nothing meanwhile
    internal static bool Hovered => _on is { Hot: true } && _on.Holder.panel != null;      // a page closed under the mouse tells no one
    private static readonly Dictionary<string, int> Told = new();

    private static void CheckLate(float now)
    {
        var ic = _hot;
        if (ic == null) return;
        if (!ic.Hot) { _hot = null; return; }
        bool up = false;
        try { var v = Tooltip.s_visuals; up = v != null && v.IsVisible && ic.Tip != null && v.ActiveTooltip != null && v.ActiveTooltip.Pointer == ic.Tip.Pointer; } catch { }
        if (up)
        {
            Tell(ic, () => $"FM's card {(now - ic.HotAt) * 1000:0} ms into the hover");
            if (ic.Late) { ic.Late = false; Tip.Again(); }
            _hot = null;
            return;
        }
        if (ic.Empty) { Tell(ic, () => "Outlier's tip: FM has no card for this player here"); _hot = null; return; }
        if (ic.Late) { if (now - ic.HotAt > 4f) _hot = null; return; }
        if (now - ic.HotAt < InTime) return;
        ic.Late = true;
        Tip.Again();
        Tell(ic, () =>
        {
            string why;
            try
            {
                bool view = BindingUtils.GetViewKey(ic.Holder.hierarchy.parent ?? ic.Holder).IsValid();
                why = $"{(ic.Card == null ? "no card made" : ic.BoundAt <= 0 ? "the card not bound" : $"the card bound {(now - ic.BoundAt) * 1000:0} ms ago")}, its tooltip {(ic.Tip == null ? "missing" : ic.Tip.Key.IsValid() ? "bound" : "without a key")}, the player {(Alive(ic) ? "there" : "not there")}, FM's page {(view ? "has" : "has no")} key, FM's frame {(Tooltip.s_visuals == null ? "missing" : "there")}";
            }
            catch (Exception e) { why = Hover.FirstLine(e.Message); }
            return "no card of FM's after a second, Outlier's tip: " + why;
        });
    }

    private static void Tell(Icon ic, Func<string> what)
    {
        string page = "";
        int up = 0;
        for (var a = ic.Holder; a != null && up < 60; a = a.hierarchy.parent, up++)
        {
            string n = a.name;
            if (n is "MenuBody" or "ReportBody" or "MainUIDocument-container") break;
            if (!string.IsNullOrEmpty(n)) page = n;
        }
        Told.TryGetValue(page, out int told);
        if (told >= 3 || Told.Count > 40) return;
        Told[page] = told + 1;
        Out.Line($"playericon: on {page}{(ic.ByTip ? " (no events of its own, seen by the tip)" : "")}: {what()}");
    }

    private static void CheckHover(float now)
    {
        for (int i = 0; i < Carded.Count; i++)
        {
            var ic = Carded[i];
            if (ic.Held && !ic.Empty && Alive(ic)) ic.Held = false;   // its player is there now: FM's frame may show it
            if ((ic.Empty || ic.Held) && ic.Hot)
            {
                // FM's own manipulator may still raise the (empty) frame: keep it down.
                try { var v = Tooltip.s_visuals; if (v != null && v.IsVisible && ic.Tip != null && v.ActiveTooltip != null && v.ActiveTooltip.Pointer == ic.Tip.Pointer) v.Hide(); } catch { }
                if (ic.Empty) continue;
            }
            if (!ic.Hot || ic.EnterAt <= 0) continue;
            // a card made on this hover: FM's manipulator came after the pointer, so FM won't show it; shown here once its
            // bindings have settled (0.3 s, as MatchCard's). Else FM shows it, and this is only the fallback.
            bool fresh = ic.BoundAt > ic.EnterAt - 0.05f;
            if (ic.BoundAt <= 0 || now - ic.BoundAt < 0.35f || (!fresh && now - ic.EnterAt < 0.9f)) { if (now - ic.EnterAt > 3f) ic.EnterAt = 0; continue; }
            var tip = ic.Tip ?? (ic.Tip = FindTip(ic.Card));
            var vis = Tooltip.s_visuals;
            bool showing = false;
            try { showing = vis != null && vis.IsVisible && vis.ActiveTooltip != null && tip != null && vis.ActiveTooltip.Pointer == tip.Pointer; } catch { }
            if (showing) { ic.EnterAt = 0; ic.ShownAt = now; if (_shows++ < 3) Out.Line("playericon: FM showed the card on hover"); continue; }
            if (vis == null && tip != null && !ic.Empty && ic.Man != null && Alive(ic)) vis = MakeFrame(ic);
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

    // 0.19 (Nathan 23 Dec 19:49, Competition Analytics: "Fix the pop up"; "FM's player card isn't available here"): FM makes its one
    // tooltip frame when the first tooltip of a session is shown, and until then there is none to show a card in: whichever icon was
    // hovered before any of FM's own tooltips came to nothing, on every page. FM's manipulator (on the icon since Target) shows it
    // the way FM does, and that makes the frame.
    private static int _frames;
    private static Tooltip.Visuals MakeFrame(Icon ic)
    {
        if (_frames >= 5) return null;
        _frames++;
        try { ic.Man.Show(); }
        catch (Exception e) { Out.Line("playericon: FM's tooltip frame: " + Hover.FirstLine(e.Message)); }
        Tooltip.Visuals v = null;
        try { v = Tooltip.s_visuals; } catch { }
        Out.Line($"playericon: FM had no tooltip frame yet (none of its own tooltips shown so far): {(v != null ? "made by FM on this hover" : "still none")}");
        return v;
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
            Detach(ic);
            NewCard(ic);   // bound in this frame when the icon is on screen
            if (Batch.Count == 0) _batchAt = Time.realtimeSinceStartup;
            if (!Batch.Contains(ic)) Batch.Add(ic);
            _batchWhy ??= why;
            _renewedInBatch++;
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
        foreach (var o in Carded) if (o.Tip != null && o.Tip.Pointer == tooltip.Pointer) { ic = o; break; }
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
    private static int _diags, _emptyNotes;
    private static void CheckShown(float now)
    {
        for (int i = 0; i < Carded.Count; i++)
        {
            var ic = Carded[i];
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
                ic.Empty = true;   // 0.9.4: this icon only (the icons' players now come from more than one place)
                ic.Empties++;
                if (_emptyNotes++ < 4) Out.Line("playericon: FM's card came up empty; frame hidden, that icon shows Outlier's player tip");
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
        ic.Hot = ic.Late = false;
        ic.EnterAt = 0;
        Light(ic);
        var vis = Tooltip.s_visuals;
        if (vis == null || ic.Tip == null) return;
        try { if (vis.ActiveTooltip != null && vis.ActiveTooltip.Pointer == ic.Tip.Pointer) vis.DelayedHide(); } catch { }
    }

    // An icon on a Data Hub tile: FM's tile button lies over the graph, so the icon may get no pointer events of its own.
    // The graph's hover (Tip, which looks through the tile's own layers) says the mouse is on it; Tick sees it leave.
    private static Icon _over;
    internal static void Over(VisualElement holder)
    {
        if (holder == null || !Icons.TryGetValue(holder.Pointer, out var ic) || ic.Hot) return;
        if (_over != null) Leave(_over);
        _over = ic;
        Enter(ic);
    }

    private static void CheckOver()
    {
        if (_over == null) return;
        bool on = false;
        try
        {
            var p = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
            on = _over.Holder.panel != null && _over.Holder.worldBound.Contains(new Vector2(p.x, p.y));
        }
        catch { }
        if (on) return;
        var ic = _over;
        _over = null;
        if (ic.Hot) Leave(ic);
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
                if (view.IsValid()) key = Fm.Child(view, "olrplayericon");
                else { var span = Fm.Span("olrplayericon" + (++_seq)); key = Fm.B.Create(ref span); }
                var bspan = Fm.Span("binding");
                Fm.B.Set(ref key, ref bspan, Fm.AsTyped(ic.Player));
                Faces.Give(key, view, false, "player card");      // 0.10.23: what the card's tiles look for by name, where the page hasn't it (a scout report's page has the team only)
                if (ic.Root != null) ic.Root.Bind(ref key);
                ic.BoundAt = Time.realtimeSinceStartup;
                if (_made++ < 1) Out.Line($"playericon: first card bound: view key {(view.IsValid() ? "found" : "none (top-level node)")}, wrapper {(ic.Root != null ? "yes" : "none")}, tooltip {(FindTip(ic.Card) != null ? "present" : "MISSING")}");
            }
            catch (Exception e) { if (_made++ < 3) Out.Line("playericon: bind: " + e.Message); }
        }
    }

    public static void Tick(float now)
    {
        Sweep(now);
        CheckOver();
        if (_want != null && (!_want.Hot || now - _want.EnterAt > 0.1f))
        {
            var w = _want;
            _want = null;
            if (w.Hot && w.Holder.panel != null) try { Card(w); } catch (Exception e) { w.Empty = true; if (_found++ < 4) Out.Line("playericon: card: " + e.Message); }
        }
        CheckLate(now);
        if (Carded.Count == 0) return;
        if (Stale.Count > 0) RenewSome();
        if (Pending.Count > 0) BindPending();
        foreach (var ic in Carded) if (!ic.Targeted && ic.BoundAt > 0 && now - ic.BoundAt > 0.3f && ic.Card?.panel != null) Target(ic);
        CheckBatch(now);
        CheckHover(now);
        CheckShown(now);
        if (_checked) return;
        // the first card's proof in the log. An unbound card is made again on hover, at most three times, then its icon
        // shows Outlier's tip (Renew), so no icon is ever dead.
        foreach (var ic in Carded)
        {
            if (ic.Empty || !Settled(ic, now)) continue;
            _checked = true;
            Out.Line($"playericon: first card {(Alive(ic) ? "bound to its player" : "NOT bound to its player")} ({Icons.Count} icons on or near the screen, cards made on hover)");
            break;
        }
    }

    internal static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 12) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }
}
