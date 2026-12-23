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

// One of FM's own action buttons (Make Offer, Scout, Create a Focus, Adjust Budgets) at a place of Outlier's choosing: FM's element,
// FM's words, FM's rules on when it can be pressed, FM's dialogue behind it. It is given its player, club or team by name, as FM's
// pages give theirs, and stays out of sight until it is as large as its place. Where FM makes none (what it does isn't possible just
// now), a button of Outlier's opens FM's whole menu for the player instead; for a club or a team it is left to the page.
internal sealed class FmButton
{
    private const float Wait = 0.7f;
    private readonly VisualElement _box, _holder;
    private readonly FmAct _act;
    private readonly float _w, _h;
    private readonly List<object> _keep;
    private readonly Action<string> _do;
    private readonly List<IBindingRoot> _roots = new();
    private float _at = -1f;                                // when it could first be made: a page FM has put away waits
    private bool _bound;
    private static int _made, _none, _notes;
    private static bool _noMenu;

    private static void Note(string s) { if (_notes++ < 10) Out.Line("fmbutton: " + s); }

    internal FmButton(VisualElement box, FmAct act, float w, float h, List<object> keep, Action<string> act_)
    {
        _box = box; _act = act; _w = w; _h = h; _keep = keep; _do = act_;
        _holder = Fill(new VisualElement());
        _holder.style.opacity = 0;
        box.Add(_holder);
    }

    private static VisualElement Fill(VisualElement e) { var s = e.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; return e; }

    // The names FM's pages have such a thing under
    private static readonly string[] Player = { "person", "player" };
    private string[] Names => _act.Id is RecruitDraw.Do.Budgets or RecruitDraw.Do.ScoutBudget ? new[] { "club" } : _act.Id is RecruitDraw.Do.Focus or RecruitDraw.Do.Range ? new[] { "team" } : Player;

    // Bound under the page it stands on, with what it is for under FM's name for it
    private bool Bind(VisualElement part)
    {
        if (_act.On is not Il2CppSystem.Object on || Fm.AsTyped(on) is not { } what) return false;
        var view = BindingUtils.GetViewKey(_holder);
        if (!view.IsValid()) return false;                       // FM is still making the page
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

    // Once a frame while something is still to come. True: done with
    internal bool Look(float now)
    {
        if (_holder.panel == null) return false;
        if (_at < 0) _at = now;
        try
        {
            if (!_bound)
            {
                if (now - _at > Wait) return Instead("FM's page can't be asked from");
                VisualElement part;
                if (_act.Id == 0) part = Menu();
                else
                {
                    var b = new FMActionButton { ActionId = (FM.GamePlugin.ActionID)_act.Id, StyleAsPrimaryButton = _act.Main, ShowOnlyFirstButton = true, GrowToWidth = true };
                    b.RecordsBinding = new BindingPath(Names[0]);
                    part = b;
                }
                _bound = Bind(part);
                if (_bound && _act.Id == 0) { Own(null); return true; }
                return false;
            }
            var made = Press(_holder, 0);
            if (made != null && !Named(made, now)) return false;
            if (made != null) { Fit(made); if (_made++ == 0) Note($"the first of FM's is there after {(now - _at) * 1000:0} ms"); return true; }
            return now - _at > Wait && Instead("FM makes no button for it now");
        }
        catch (Exception e) { return Instead(Hover.FirstLine(e.Message)); }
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
        var f = b.style;
        f.position = Position.Absolute; f.left = 0; f.top = 0; f.right = 0; f.bottom = 0; f.width = StyleKeyword.Auto; f.height = StyleKeyword.Auto;      // inside its holder's border
        f.paddingLeft = 4; f.paddingRight = 4;
        f.justifyContent = Justify.Center; f.alignItems = Align.Center;
        _holder.style.opacity = 1;
    }

    // Its words are there. As drawn: no picture before them; where FM's own don't fit, Outlier's for the same thing.
    private bool Named(VisualElement b, float now)
    {
        TextElement words = null;
        void In(VisualElement e, int d)
        {
            if (e.name is "Icon" or "margin") e.style.display = DisplayStyle.None;
            else if (words == null && e.ClassListContains("action-text")) words = e.TryCast<TextElement>();
            for (int i = 0; d < 14 && i < e.hierarchy.childCount; i++) In(e.hierarchy[i], d + 1);
        }
        In(b, 0);
        if (words == null) return true;
        if (string.IsNullOrEmpty(words.text)) return now - _at > 2 * Wait;
        float wide = words.MeasureTextSize(words.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;
        if (!(wide > 1)) return now - _at > 2 * Wait;                // not given its size yet
        if (wide <= _w - 12) return true;
        Note($"'{words.text}' is {wide:0} wide, its place {_w:0}: '{_act.Text}' instead");
        words.style.display = DisplayStyle.None;
        var l = Fill(Lbl(b, _act.Text, 13, Color.white));
        l.pickingMode = PickingMode.Ignore; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
        return true;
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

    private void Own(Action click)
    {
        var b = Fill(new VisualElement());
        Color bg = Hex(_act.Main ? RecruitDraw.Main : 0x202B38u), edge = Hex(_act.Main ? 0x7EA3CCu : 0x56697Fu);
        b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center; b.style.backgroundColor = bg;
        Border(b, 1, edge); Radius(b, 4);
        Lbl(b, _act.Text, 13, _act.Main ? Color.white : Hex(Sheet.Txt)).style.whiteSpace = WhiteSpace.NoWrap;
        _box.Insert(0, b);
        if (click != null) { Tip.Hot(b, bg, Hex(_act.Main ? 0x4A76AAu : 0x2B394Au), edge, edge); Slots.Click(b, click, _keep); }
        _holder.style.opacity = 1;
    }

    private bool Instead(string why)
    {
        if (_none++ < 4) Note($"{_act.Text}: {why}");
        try
        {
            Drop();
            for (int i = _holder.childCount - 1; i >= 0; i--) _holder[i].RemoveFromHierarchy();
            if (ReferenceEquals(Names, Player) && !_noMenu) { if (Bind(Menu())) Own(null); }
            else if (_do != null && _act.Id is RecruitDraw.Do.Focus or RecruitDraw.Do.Range) { string id = "act:" + _act.Id; Own(() => _do(id)); }
        }
        catch (Exception e) { _noMenu = true; Note("no menu of FM's either: " + Hover.FirstLine(e.Message)); }
        return true;
    }

    internal void Drop()
    {
        foreach (var r in _roots) try { r?.Unbind(true); } catch { }
        _roots.Clear();
    }
}
