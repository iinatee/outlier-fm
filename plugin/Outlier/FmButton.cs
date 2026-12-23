using System;
using System.Collections.Generic;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.AddressableAssets;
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
//
// 0.13: ours is there with the rest of the page (it came up to 0.7 s later, once FM's was bound: Nathan 23 Dec 04:50 "Deals is also really
// slow to load"), as able as FM last said, and changes only where FM turns out to say otherwise. And the answers to a transfer offer
// (FmAct.Cell): FM has no action by number for those, but a cell of its Transfer Activity table for each, with one button in it that sends
// the answer to the offer. Such a cell has templates in it, which only FM's own way of making one finds (VisualTreeAssetExtensions.
// Instantiate; Unity's writes "Unknown Template": the club page's news, 0.10.17).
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
    private readonly bool _menu;
    private bool _shut;                                     // the offers are being read again: not to be pressed for a moment
    private bool _bound, _told, _instead;                   // _told: FM has said whether it can be pressed; _menu: FM's whole menu for the player lies there
    private bool? _able;
    private static int _made, _none, _notes, _other;
    private static readonly Dictionary<string, bool> Said = new();      // what FM said last of the same button, for the next time it is made
    private readonly string _key;

    private static void Note(string s) { if (_notes++ < 10) Out.Line("fmbutton: " + s); }

    internal FmButton(VisualElement box, FmAct act, float w, float h, List<object> keep, Action<string> act_)
    {
        _box = box; _act = act; _w = w; _h = h; _keep = keep; _do = act_; _menu = act.Id == 0 && act.Cell == "";
        _key = Key(act);
        _bg = Hex(act.Main ? RecruitDraw.Main : 0x202B38u); _hot = Hex(act.Main ? 0x4A76AAu : 0x2B394Au); _edge = Hex(act.Main ? 0x7EA3CCu : 0x56697Fu);
        _holder = Fill(new VisualElement());
        if (!_menu) _holder.style.opacity = 0;              // for good: FM's button is pressed, never seen (its menu has nothing to see)
        if (act.Cell != "") Once();
        box.Add(_holder);
        Draw();
        Able(_act.Can ?? (_key == "" || !Said.TryGetValue(_key, out bool was) || was));
    }

    // Which button this is: the action, and FM's number for whom or what it is for
    private static string Key(FmAct act)
    {
        if (act.Cell != "") return act.Key == "" ? "" : act.Cell + " " + act.Key;
        try { return act.Id != 0 && act.On is Il2CppSystem.Object on && Fm.AsTyped(on) is { } v && ClubAsk.Record(v) is { Kind: >= 0 } r ? $"{act.Id} {r.Kind} {r.No}" : ""; } catch { return ""; }
    }

    // FM's cells with an answer to an offer in them
    private static string Template(string cell) => cell switch
    {
        RecruitDraw.Cell.Open => "aaae2ee74355005489e7c5239b05bab9", RecruitDraw.Cell.Accept => "425216d0211481a4ebe0ff2c60d49c19",
        RecruitDraw.Cell.Stall => "d5111d10d0291714798143ea6940694c", RecruitDraw.Cell.End => "0f6e32f9298e5e74db36a65e10f1b131", _ => null,
    };
    private static readonly string[] Offer = { "binding" };

    private static VisualElement Fill(VisualElement e) { var s = e.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0; return e; }

    // The names FM's pages have such a thing under
    private static readonly string[] Player = { "person", "player" };
    private string[] Names => _act.Cell != "" ? Offer : _act.Id is RecruitDraw.Do.Budgets or RecruitDraw.Do.ScoutBudget ? new[] { "club" } : _act.Id is RecruitDraw.Do.Focus or RecruitDraw.Do.Range ? new[] { "team" } : Player;

    // FM's button sends its answer at every release of the mouse. Heard before FM's button hears it, and passed on; the next is not, for
    // all the answers on the page (AnswerLock). The holder being hidden stops the mouse from a frame later; this, within the frame
    private void Once()
    {
        Action<PointerDownEvent> down = e => { try { if (e.button == 0 && !RecruitOffers.Lock.Down(Time.realtimeSinceStartup, RecruitOffers.Unsure)) e.StopImmediatePropagation(); } catch { } };
        Action<ClickEvent> click = e => { try { RecruitOffers.Pressed(Time.realtimeSinceStartup, $"{_act.Text} pressed ({_act.Key}{(_able == true ? "" : ", which FM doesn't allow")})"); } catch { } };
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
        var c = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
        _keep.Add(down); _keep.Add(click); _keep.Add(d); _keep.Add(c);
        _holder.RegisterCallback<PointerDownEvent>(d, TrickleDown.TrickleDown);
        _holder.RegisterCallback<ClickEvent>(c, TrickleDown.TrickleDown);
    }

    // FM's part, bound under the page it stands on, with what it is for under FM's name for it. False: FM is still making the page
    private bool Bind()
    {
        if (_act.On is not Il2CppSystem.Object on || Fm.AsTyped(on) is not { } what) return false;
        var view = BindingUtils.GetViewKey(_holder);
        if (!view.IsValid()) return false;
        VisualElement part = _menu ? Menu() : _act.Cell != "" ? SI.Core.VisualTreeAssetExtensions.Instantiate(new AssetReferenceT<VisualTreeAsset>(Template(_act.Cell))) : new FMActionButton
        {
            ActionId = (FM.GamePlugin.ActionID)_act.Id, StyleAsPrimaryButton = _act.Main, ShowOnlyFirstButton = true, GrowToWidth = true, RecordsBinding = new BindingPath(Names[0]),
        };
        if (_act.Cell != "" && part.Q((string)null, "si-error") != null && _none++ < 4) Note($"{_act.Text}: FM's cell for it did not load");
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
        if (_holder.panel == null) return false;
        if (_act.Cell != "" && _shut != RecruitOffers.Lock.Shut(now, RecruitOffers.Unsure)) { _shut = !_shut; _holder.style.visibility = _shut ? Visibility.Hidden : Visibility.Visible; }
        if (now < _next) return false;
        if (_at < 0) _at = now;
        try
        {
            if (!_bound) _bound = Bind();
            if (_bound && _menu) { Able(true); _next = now + Again; return false; }
            if (_bound && (_fm == null || _fm.panel == null || !Shown(_fm)))
            {
                _fm = Press(_holder, 0);
                if (_fm != null) { Fit(_fm); if (_made++ == 0) Note($"the first of FM's is there after {(now - _at) * 1000:0} ms"); }
            }
            if ((_fm == null || !_told && !_fm.enabledInHierarchy) && now - _at < Wait) return false;      // FM's can't be pressed until all of it is bound
            _next = now + Again;
            if (_fm == null && !_told) Without(_bound ? "FM makes no button for it now" : "FM's page can't be asked from");
            bool can = _fm != null ? _fm.enabledInHierarchy : _instead || _menu && _bound;
            if (!_told && _able != can && _other++ < 8) Note($"{_act.Text}{(_act.Cell != "" ? " (an offer)" : "")}: {(can ? "can" : "can't")} be pressed, {(now - _at) * 1000:0} ms after it was drawn otherwise");
            _told = true;
            Able(can);
            if (_key != "") { if (Said.Count > 2000) Said.Clear(); Said[_key] = can; }
            return false;
        }
        catch (Exception e)
        {
            if (_none++ < 4) Note($"{_act.Text}: {Hover.FirstLine(e.Message)}");
            try { Clear(); Able(false); } catch { }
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

    // FM makes none now. A focus and the scouting range have a page of FM's to go to; the rest is dimmed (Actions beside it has all that FM
    // offers for a player)
    private void Without(string why)
    {
        if (_none++ < 4) Note($"{_act.Text}: {why}");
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
