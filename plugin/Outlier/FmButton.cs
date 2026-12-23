using System;
using System.Collections.Generic;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// One of FM's own action buttons (Make Offer, Scout, Create a Focus, Adjust Budgets) at a place of Outlier's choosing. What is seen is
// Outlier's: one look and one height for all of them, the same as the Actions button. What is pressed is FM's: its own button lies
// unseen over the whole place, with FM's rules on when it can be pressed and FM's dialogue behind it. (FM looks for what is under the
// mouse by place, not by how much it shows: Panel.PerformPick reads display, visibility and picking, never opacity.)
// Until 0.10.23 FM's button was shown with its picture taken out, but FM makes that picture a moment after the words (SIVisible makes
// what is in it when first shown), so it came back and lay over them.
// It is given its player, club or team by name, as FM's pages give theirs. Where FM makes no button, or one that can't be pressed, ours
// is dimmed, and comes to life if FM's does.
internal sealed class FmButton
{
    private const float Wait = 0.7f, Again = 0.25f;
    private readonly VisualElement _box, _holder;
    private readonly FmAct _act;
    private readonly float _w, _h;
    private readonly List<object> _keep;
    private readonly Action<string> _do;
    private readonly List<IBindingRoot> _roots = new();
    private readonly Color _bg, _hot, _edge;
    private VisualElement _fm;                              // what of FM's is pressed
    private float _at = -1f, _next;                         // when it could first be made: a page FM has put away waits
    private bool _bound, _drawn, _instead, _menu;           // _menu: FM's whole menu for the player lies there
    private bool? _able;
    private static int _made, _none, _notes;

    private static void Note(string s) { if (_notes++ < 10) Out.Line("fmbutton: " + s); }

    internal FmButton(VisualElement box, FmAct act, float w, float h, List<object> keep, Action<string> act_)
    {
        _box = box; _act = act; _w = w; _h = h; _keep = keep; _do = act_; _menu = act.Id == 0;
        _bg = Hex(act.Main ? RecruitDraw.Main : 0x202B38u); _hot = Hex(act.Main ? 0x4A76AAu : 0x2B394Au); _edge = Hex(act.Main ? 0x7EA3CCu : 0x56697Fu);
        _holder = Fill(new VisualElement());
        if (!_menu) _holder.style.opacity = 0;              // for good: FM's button is pressed, never seen (its menu has nothing to see)
        box.Add(_holder);
    }

    private static VisualElement Fill(VisualElement e) { var s = e.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; return e; }

    // The names FM's pages have such a thing under
    private static readonly string[] Player = { "person", "player" };
    private string[] Names => _act.Id is RecruitDraw.Do.Budgets or RecruitDraw.Do.ScoutBudget ? new[] { "club" } : _act.Id is RecruitDraw.Do.Focus or RecruitDraw.Do.Range ? new[] { "team" } : Player;

    // FM's part, bound under the page it stands on, with what it is for under FM's name for it. False: FM is still making the page
    private bool Bind()
    {
        if (_act.On is not Il2CppSystem.Object on || Fm.AsTyped(on) is not { } what) return false;
        var view = BindingUtils.GetViewKey(_holder);
        if (!view.IsValid()) return false;
        VisualElement part = _menu ? Menu() : new FMActionButton
        {
            ActionId = (FM.GamePlugin.ActionID)_act.Id, StyleAsPrimaryButton = _act.Main, ShowOnlyFirstButton = true, GrowToWidth = true, RecordsBinding = new BindingPath(Names[0]),
        };
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(part);
        var el = wrapped.Item1 ?? part;
        _holder.Add(el);
        if (el.Pointer != part.Pointer) Fill(el);
        var key = BindingUtils.CreateUniqueChild(Fm.B, view, Fm.Span("olract"));
        foreach (string n in Names) { var name = Fm.Span(n); Fm.B.Set(ref key, ref name, what); }
        wrapped.Item2?.Bind(ref key);
        _roots.Add(wrapped.Item2);
        return true;
    }

    // Once a frame while the page is up: every frame until FM's button is there, then four times a second for whether it can be pressed.
    // True: nothing more to look at
    internal bool Look(float now)
    {
        if (_holder.panel == null || now < _next) return false;
        if (_at < 0) _at = now;
        try
        {
            if (!_bound) _bound = Bind();
            if (_bound && _menu) { Draw(); Able(true); _next = now + Again; return false; }
            if (_bound && (_fm == null || _fm.panel == null || !Shown(_fm)))
            {
                _fm = Press(_holder, 0);
                if (_fm != null) { Fit(_fm); if (_made++ == 0) Note($"the first of FM's is there after {(now - _at) * 1000:0} ms"); }
            }
            if ((_fm == null || !_drawn && !_fm.enabledInHierarchy) && now - _at < Wait) return false;      // FM's can't be pressed until all of it is bound
            _next = now + Again;
            if (_fm == null && !_drawn) Without(_bound ? "FM makes no button for it now" : "FM's page can't be asked from");
            Draw();
            Able(_fm != null ? _fm.enabledInHierarchy : _instead || _menu && _bound);
            return false;
        }
        catch (Exception e)
        {
            if (_none++ < 4) Note($"{_act.Text}: {Hover.FirstLine(e.Message)}");
            try { Clear(); Draw(); Able(false); } catch { }
            return true;
        }
    }

    // FM's button, or its drop-down where there is more than one thing to choose
    private VisualElement Press(VisualElement e, int d)
    {
        if (e.TryCast<SIButton>() is { } b) return Shown(b) ? b : null;
        if (e.TryCast<SIDropdown>() is { } m) return Shown(m) ? m : null;
        for (int i = 0; d < 24 && i < e.hierarchy.childCount; i++) if (Press(e.hierarchy[i], d + 1) is { } x) return x;
        return null;
    }
    private bool Shown(VisualElement e)
    {
        for (var a = e; a != null && a.Pointer != _holder.Pointer; a = a.hierarchy.parent) if (a.resolvedStyle.display == DisplayStyle.None) return false;
        return true;
    }

    // As large as its place: FM's own wrappers put margins round it and let it be as wide as its words
    private void Fit(VisualElement b)
    {
        for (var a = b; a != null && a.Pointer != _holder.Pointer; a = a.hierarchy.parent)
        {
            var s = a.style;
            s.width = _w; s.height = _h; s.minWidth = 0; s.minHeight = 0; s.maxWidth = _w; s.maxHeight = _h;
            s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0; s.flexGrow = 0; s.flexShrink = 0;
            s.paddingLeft = 0; s.paddingRight = 0; s.paddingTop = 0; s.paddingBottom = 0;      // FM's style for a button also lands on what holds it, and moved it to the side
        }
        Over(b);
        // A drop-down is pressed on the field inside it (SIDropdown gives its click to "SelectionField"), which FM makes as wide as its words
        if (b.TryCast<SIDropdown>() != null)
            for (int i = 0; i < b.hierarchy.childCount; i++)
                if (b.hierarchy[i] is { name: "SelectionField" } field)
                {
                    var s = field.style;
                    s.minWidth = 0; s.minHeight = 0; s.maxWidth = StyleKeyword.None; s.maxHeight = StyleKeyword.None;
                    s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0;
                    Over(field);
                }
        static void Over(VisualElement e) { Fill(e); e.style.width = StyleKeyword.Auto; e.style.height = StyleKeyword.Auto; }
    }

    // FM's menu for the player, as its Actions button opens it
    internal static PluginContextMenuBindings Menu()
    {
        var menu = new PluginContextMenuBindings();
        var paths = new Il2CppSystem.Collections.Generic.List<BindingPath>();
        Fm.AddValue(paths, new BindingPath(Player[0]));
        menu.BindingPaths = paths;
        menu.MouseButton = MouseButton.LeftMouse;
        Fill(menu);
        menu.AddToClassList("HasSIClickable");
        return menu;
    }

    // What is seen. On the box itself, under FM's part, so that the mouse over FM's part is over this too
    private void Draw()
    {
        if (_drawn) return;
        _drawn = true;
        Plain();
        Border(_box, 1, _edge); Radius(_box, 4);
        var l = Fill(Lbl(_box, _menu ? "Actions" : _act.Text, 13, _act.Main ? Color.white : Hex(Sheet.Txt)));
        l.pickingMode = PickingMode.Ignore; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
        l.SendToBack();
    }
    private void Plain() => _box.style.backgroundColor = _bg;

    private void Able(bool on)
    {
        if (on && !Tip.IsHot(_box)) Tip.Hot(_box, _bg, _hot, _edge, _edge);      // forgotten while the page was away
        if (_able == on) return;
        _able = on;
        _box.style.opacity = on ? 1f : 0.4f;
        if (!on) { Tip.NotHot(_box); Plain(); }
    }

    // FM makes none now. A focus and the scouting range have a page of FM's to go to, and a deal has FM's menu for the player; the rest is
    // dimmed (on Targets, Actions beside it has all that FM offers)
    private void Without(string why)
    {
        if (_none++ < 4) Note($"{_act.Text}: {why}");
        if (_act.Id == RecruitDraw.Do.Deals)
        {
            Clear();
            _menu = true; _holder.style.opacity = 1;
            _bound = Bind();
            return;
        }
        if (_do == null || _act.Id is not (RecruitDraw.Do.Focus or RecruitDraw.Do.Range)) return;
        _instead = true;
        string id = "act:" + _act.Id;
        Slots.Click(_box, () => { if (_fm == null) _do(id); }, _keep);
    }

    private void Unbind()
    {
        foreach (var r in _roots) try { r?.Unbind(true); } catch { }
        _roots.Clear();
    }
    private void Clear()
    {
        Unbind();
        for (int i = _holder.childCount - 1; i >= 0; i--) _holder[i].RemoveFromHierarchy();
    }

    internal void Drop() { Unbind(); Tip.NotHot(_box); }
}
