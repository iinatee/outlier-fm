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
// 0.13: ours is there with the rest of the page (it came up to 0.7 s later, once FM's was bound: The owner 23 Dec 04:50 "Deals is also really
// slow to load"), as able as FM last said, and changes only where FM turns out to say otherwise. And the answers to a transfer offer
// (FmAct.Cell): FM has no action by number for those, but a cell of its Transfer Activity table for each, with one button in it that sends
// the answer to the offer. Such a cell has templates in it, which only FM's own way of making one finds (VisualTreeAssetExtensions.
// Instantiate; Unity's writes "Unknown Template": the club page's news, 0.10.17).
//
// After 0.47.2 (owner 28 Dec 2026 04:20 "Accepting offers here is clunky. If I press the button, it should be accepted"; on Reject, Withdraw
// and Call Off, which ask for a second press: "As long as they're smoother."): Accept goes to FM on the first press, and says "Accepted" in
// the same frame (Replies: until FM shows what came of it). The others say "Confirm" in the frame of the press, go on
// saying so when their tile is made again, and take the second press sooner. FM's buttons are made a few a frame, and nothing on the page is
// made again while an answer is on its way (Going). A press that can't go to FM yet says so at once and is passed on (HeldPress).
internal sealed class FmButton
{
    private const float Wait = 0.7f, Long = 1.2f, Again = 0.25f;      // Long: where giving up means going another way
    private readonly VisualElement _box, _holder;
    private FmAct _act;                                     // the way that is tried now (FmAct.Else)
    private float _w, _h; private readonly float _letters;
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
    private static int _asks, _made, _none, _notes, _other, _ways;
    private static readonly Dictionary<string, bool> Said = new();      // what FM said last of the same button, for the next time it is made
    internal static void NewSave() { Said.Clear(); _wish.Off(); if (_going != null) { _going._then = false; _going = null; } }
    private readonly string _key;
    private readonly bool _twice;                           // asked for twice: our "Confirm" comes before FM hears of it
    private readonly bool _answers;                         // it sends an answer: never two for one double click
    private readonly AnswerDesk _desk;                      // whose offers they are: Transfer Offers', or the page's own
    private readonly string _kind;                          // which answer
    private readonly string _who;                           // its name for that: the tile and the offer, the same when it is made again
    private bool _confirm;                                  // it says "Confirm" now
    private Label _words;

    private static int _presses;
    private static void Note(string s) { if (_notes++ < 10) Out.Line("fmbutton: " + s); }

    internal FmButton(VisualElement box, FmAct act, float w, float h, List<object> keep, Action<string> act_, float small = 1, string tile = "")
    {
        while (act.Else != null && Dead.Contains(Way(act))) act = act.Else;
        _letters = small >= 1 ? act.Size : Math.Max(PageScale.Read, (float)Math.Floor(act.Size * small));
        _box = box; _act = act; _w = w; _h = h; _keep = keep; _do = act_; _menu = act.Id == 0 && act.Cell == "" && act.Own == "";
        _key = Key(act);
        if (act.Bare) { _bg = new Color(0, 0, 0, 0); _hot = new Color(1, 1, 1, 0.12f); _edge = _bg; } else {
        _bg = Hex(act.Main ? RecruitDraw.Main : Olr.Bar); _hot = Hex(act.Main ? 0x4A76AAu : Olr.Rule); _edge = Hex(act.Main ? Olr.MainEdge : Olr.ActionEdge); }
        _holder = Fill(new VisualElement());
        if (!_menu) _holder.style.opacity = 0;              // for good: FM's button is pressed, never seen (its menu has nothing to see)
        _twice = act.Cell == RecruitDraw.Cell.End && Settings.On("ConfirmAnswers"); _answers = act.Cell != "" || act.Desk != null; _desk = act.Desk as AnswerDesk ?? RecruitOffers.Desk; _kind = act.Kind; _who = $"{tile}|{act.Offer}";
        if (_twice) { _shut = true; _holder.style.visibility = Visibility.Hidden; }
        if (_answers) Once(); else if (act.Own != "" || act.Told != "") Opens(); if (act.Along != "") { if (act.Id != 0) Then(); else Along(); }
        box.Add(_holder);
        Draw();
        Able(_act.Can ?? (_key == "" || !Said.TryGetValue(_key, out bool was) || was));
        if (!_answers) return;
        float at = Time.realtimeSinceStartup;
        if (_desk.Lock.Settling(at)) Dim(true);
        if (_desk.Held.Is(act.Offer, _kind, at)) Waits(true); else if (_twice && _desk.Lock.Asked(_who, at)) Confirm(true);
    }

    // Which button this is: the action, and FM's number for whom or what it is for
    private static string Key(FmAct act)
    {
        if (act.Cell != "") return act.Key == "" ? "" : act.Cell + " " + act.Key;
        if (act.Own != "") return act.Key == "" ? "" : act.Own + " " + act.Key;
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
    private string[] Names => _act.Cell != "" ? Offer : _act.For != "" ? new[] { _act.For } : _act.Id is RecruitDraw.Do.Budgets or RecruitDraw.Do.ScoutBudget ? new[] { "club" } : _act.Id is RecruitDraw.Do.Focus or RecruitDraw.Do.Range or TrainingPlan.Act.Tactic or TrainingPlan.Act.Groups or TrainingPlan.Act.Levels ? new[] { "team" } : Player;

    // Whether a press may reach FM's button
    private bool Passes(float now) => !_desk.Lock.Shut(_act.Offer, now, _desk.Unsure) && (!_twice || _desk.Lock.Confirms(_who, now));

    // FM's button sends its answer at every release of the mouse. A press is heard here first, on its way down to FM's button, and goes no
    // further where it isn't to reach FM: one that is to be confirmed, and the second of a double click on the same offer (AnswerLock).
    // While FM's button isn't to be pressed it is hidden from the mouse as well; the press then lands on the box, and is held there until it
    // can go (HeldPress). Asking for the second press sends nothing, so it waits for nothing
    private void Once()
    {
        _box.pickingMode = PickingMode.Position;
        Action<PointerDownEvent> down = e =>
        {
            if (e.button != 0) return;
            bool on = false;
            try
            {
                float now = Time.realtimeSinceStartup; var l = _desk.Lock;
                bool may = _able == true && !_waits && !_sent;
                if (_twice && !l.Confirms(_who, now))
                {
                    if (may && !l.Settling(now)) { l.Ask(_who, now); if (!_confirm) Confirm(true); if (_asks++ < 20) Out.Line($"fmbutton: {_act.Text} asks for a second press ({_act.Key})"); }
                }
                else if (may && l.Down(_act.Offer, _kind, now))
                {
                    _held = now;
                    on = !_shut && _fm != null && _fm.enabledInHierarchy && !l.Shut(_act.Offer, now, _desk.Unsure);       // _shut: FM's isn't under the mouse until the next frame
                    if (on) _desk.Held.Off(); else _desk.Held.Down(_act.Offer, _kind);      // one or the other: never twice
                }
            }
            catch (Exception x) { if (_none++ < 4) Note("a press: " + Hover.FirstLine(x.Message)); }
            if (!on) e.StopImmediatePropagation();
        };
        Action<ClickEvent> click = e => { try { Pressed(Time.realtimeSinceStartup); } catch (Exception x) { if (_none++ < 4) Note("an answer: " + Hover.FirstLine(x.Message)); } };
        Action<PointerUpEvent> up = e =>
        {
            try
            {
                if (e.button != 0 || !_desk.Held.Up(_act.Offer, _kind, _desk.Says(_act), Time.realtimeSinceStartup)) return;
                _held = -100f;
                _desk.Lock.Forget(_who); _desk.Heard(_act); Waits(true);
            }
            catch (Exception x) { if (_none++ < 4) Note("a press: " + Hover.FirstLine(x.Message)); }
        };
        Action<PointerLeaveEvent> off = e => _desk.Held.Off();
        _box.RegisterCallback(Lent.Ear(up, _keep), TrickleDown.TrickleDown);
        _box.RegisterCallback(Lent.Ear(off, _keep));
        _box.RegisterCallback(Lent.Ear(down, _keep), TrickleDown.TrickleDown);
        _holder.RegisterCallback(Lent.Ear(click, _keep), TrickleDown.TrickleDown);
    }

    // FM's button has been pressed, by the mouse or for a press that was held
    private void Pressed(float now, int held = -1)
    {
        _held = -100f;
        bool going = InLine();
        if (going) { _going = this; _goingAt = now; }
        if (_desk.Pressed(now, _act, _able == true, going, held)) Sent();
        if (_presses++ < 60) Out.Line($"fmbutton: {_act.Text} is pressed{(going ? "" : ", and FM's button doesn't say it is sending it")}{(_able == true ? "" : ", though FM has it off")}");
    }
    // One that was held goes to FM as FM's own keyboard and gamepad press a button: the same line, the same answer
    private void Release(float now)
    {
        if (_desk.Lock.Shut(_act.Offer, now, _desk.Unsure) || !_desk.Current(_act)) return;
        if (_fm?.TryCast<SIButton>() is not { } b || b.panel == null || !b.enabledInHierarchy) return;
        int ms = _desk.Held.Go(_act.Offer, _kind, now);
        if (ms < 0) return;
        b.Submit();
        Pressed(now, ms);
    }

    // An answer is on its way to FM: the mouse is down on one, or FM has it in line. FM puts what a button does in a line (UIEventQueue) and
    // sends it off a frame or more later, with what the button is bound to; without the button by then the answer isn't sent, and all of
    // FM's own that comes after it in the line waits behind it. So the page is left as it is until then
    private static FmButton _going;
    private static float _goingAt, _held = -100f;
    internal static bool Going(float now)
    {
        if (_wish.Waits(now, static b => b._holder.panel != null && b._able != false, b => b.Look(now, long.MaxValue), static b => b.Lost())) return true;
        if (now - _held is >= 0 and < 0.6f) return true;
        if (_going == null) return false;
        if (now - _goingAt < 5f && (_going._then && now - _goingAt < 0.05f || _going.InLine())) return true;
        if (now - _goingAt > 0.5f) Note($"{_going._act.Text}: FM took {(now - _goingAt) * 1000:0} ms to send it");
        var g = _going; _going = null; if (!g._then) return false;
        g._then = false; try { g._do?.Invoke(g._act.Along); } catch (Exception x) { if (_none++ < 4) Note($"after {g._act.Text}: {Hover.FirstLine(x.Message)}"); }
        return false;
    }
    internal bool Its => ReferenceEquals(_going, this) || _wish.Is(this);

    // One of FM's drop-downs is open, or what was chosen in it is on its way. Its list hangs on the drop-down: made again in between, the list stands there for nothing
    // and the choice never gets to FM (a player's focus, 28 Dec 2026: the press on his row asked for his details, and with those in all the rows were made again)
    private static FmButton _choosing;
    private static float _choseAt;
    internal bool Chooses => ReferenceEquals(_choosing, this);
    private void Opens()
    {
        Action<PointerDownEvent> down = e => { if (e.button == 0) { _choosing = this; _choseAt = Time.realtimeSinceStartup; _listed = _counted = false; _said = Says(); } };
        _box.RegisterCallback(Lent.Ear(down, _keep), TrickleDown.TrickleDown);
    }
    // FM's button keeps the press to itself, so what lies round it never hears of it: told on the press's way down, which goes on to FM's
    private void Along()
    {
        Action<PointerDownEvent> down = e => { try { if (e.button == 0) _do?.Invoke(_act.Along); } catch (Exception x) { if (_none++ < 4) Note("a press: " + Hover.FirstLine(x.Message)); } };
        _box.RegisterCallback(Lent.Ear(down, _keep), TrickleDown.TrickleDown);
    }
    // Of one of FM's actions by number, what the page does of its own comes once FM has sent it on: FM's button hears the release of the mouse and puts what it does in a line, and a page that is
    // made anew at the press itself has taken the button away by then (Scout Reports: the next report comes at once). Nothing on the page is made again until then (Going), and Going does the page's
    // part. A press while FM is still making its button is kept for a moment, and goes to FM as its own keyboard would send it. For a moment after a decision no press counts (Decided): a double click
    // would decide on the next one too
    private const float Twice = 0.35f;
    private bool _then;
    private static readonly PressWish<FmButton> _wish = new();
    internal static float Decided = -100f;
    internal static bool TooSoon(float now) => now - Decided is >= 0 and < Twice;
    private void Then()
    {
        _box.pickingMode = PickingMode.Position;
        Action<PointerDownEvent> down = e =>
        {
            if (e.button != 0) return; float now = Time.realtimeSinceStartup;
            if (TooSoon(now) || _going != null || _wish.Any || _able == false) { e.StopImmediatePropagation(); if (_able == false && !TooSoon(now)) Alone(); return; }
            _held = now; if (_fm == null && !_told) _wish.Make(this, now);
        };
        Action<ClickEvent> click = e => { _held = -100f; if (!_wish.Any && !_then && _fm is { enabledInHierarchy: true }) Goes(Time.realtimeSinceStartup); };
        _box.RegisterCallback(Lent.Ear(down, _keep), TrickleDown.TrickleDown);
        _holder.RegisterCallback(Lent.Ear(click, _keep), TrickleDown.TrickleDown);
    }
    private void Goes(float now) { _going = this; _goingAt = now; _then = true; }
    // The one that was pressed too early, now that FM's button is there
    private void Wished(float now)
    {
        if (!_wish.Is(this) || _fm?.TryCast<SIButton>() is not { } b || b.panel == null || !b.enabledInHierarchy) return;
        _wish.Off(); _held = -100f; Goes(now); b.Submit();
    }
    // FM's button can't be pressed, or never came: the page's own part all the same where it has nothing to do with FM's (the row is chosen), but no decision
    private void Alone() { if (_act.Sent) return; try { _do?.Invoke(_act.Along); } catch (Exception x) { if (_none++ < 4) Note($"{_act.Text}: {Hover.FirstLine(x.Message)}"); } }
    private void Lost() { _held = -100f; if (_none++ < 4) Note($"{_act.Text}: pressed before FM's button was there, and it didn't come"); Alone(); }
    // What FM's drop-down says now: its own words for what is chosen in it, which it has at once
    private static bool _listed, _counted; private static string _said = "";
    internal static int Choices; internal static (string Own, string Key, string Words) Chosen;
    private string Name => _act.Told != "" ? _act.Told : _act.Own;
    private string Says()
    {
        try
        {
            if (_fm?.TryCast<SIDropdown>() is not { } m) return "";
            for (int i = 0; i < m.hierarchy.childCount; i++) if (m.hierarchy[i] is { name: "SelectionField" } field) return Words(field, 0);
        }
        catch { }
        return "";
        static string Words(VisualElement e, int d)
        {
            if (e.resolvedStyle.display == DisplayStyle.None) return "";
            if (e.TryCast<TextElement>()?.text is { Length: > 1 } t) return (Fm.Text(t) ?? "").Trim();
            for (int i = 0; d < 10 && i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], d + 1) is { Length: > 0 } s) return s;
            return "";
        }
    }
    internal static bool Choosing(float now)
    {
        if (_choosing == null) return false;
        try
        {
            if (_choosing._fm?.TryCast<SIDropdown>() is { } m && m.panel != null)
            {
                bool open = m.IsOpen; if (open || m.SelectionEvents?.Status == SI.Bindable.Events.EventContextBase.EventStatus.Sending) _choseAt = now;
                if (_listed && !open && _choosing.Says() is { Length: > 0 } s && s != _said) { _said = s; _counted = true; Chosen = (_choosing.Name, _choosing._act.Key, s); Choices++; }
                _listed |= open;
            }
        }
        catch { }
        if (now - _choseAt is >= 0 and < 0.6f) return true;
        // its list was open and the words on it are the same: perhaps nothing was chosen, perhaps they come late
        if ((_listed || _choosing._act.Told != "") && !_counted) { Chosen = (_choosing.Name, _choosing._act.Key, ""); Choices++; }
        _choosing = null; return false;
    }
    private bool InLine() { try { return _fm?.TryCast<SIButton>()?.Events?.Status == SI.Bindable.Events.EventContextBase.EventStatus.Sending; } catch { return false; } }

    // FM's part, bound under the page it stands on, with what it is for under FM's name for it. False: FM is still making the page
    private bool Bind()
    {
        if (_act.On is not Il2CppSystem.Object on || Fm.AsTyped(on) is not { } what) return false;
        var view = BindingUtils.GetViewKey(_holder);
        if (!view.IsValid()) return false;
        VisualElement part = _menu ? Menu(_act.Groups, _act.More?.Length ?? 0) : _act.Cell != "" ? SI.Core.VisualTreeAssetExtensions.Instantiate(new AssetReferenceT<VisualTreeAsset>(Template(_act.Cell))) : _act.Own != "" ? SI.Core.VisualTreeAssetExtensions.Instantiate(new AssetReferenceT<VisualTreeAsset>(_act.Own)) : new FMActionButton
        {
            ActionId = (FM.GamePlugin.ActionID)_act.Id, StyleAsPrimaryButton = _act.Main, ShowOnlyFirstButton = true, GrowToWidth = true,
        };
        if (part.TryCast<FMActionButton>() is { } act) Fm.SetValue(act, nameof(FMActionButton.RecordsBinding), new BindingPath(Names[0]));
        if ((_act.Cell != "" || _act.Own != "") && part.Q((string)null, "si-error") != null && _none++ < 4) Note($"{_act.Text}: FM's cell for it did not load");
        var wrapped = BindingUtils.GetOrWrapInBindingRoot(part);
        var el = wrapped.Item1 ?? part;
        _holder.Add(el);
        if (el.Pointer != part.Pointer) Fill(el);
        var key = Fm.Child(view, "olract");
        foreach (string n in Names) { var name = Fm.Span(n); Fm.B.Set(ref key, ref name, what); }
        if (_act.With != null) foreach (var (n, value) in _act.With) if (value is Il2CppSystem.Object o && Fm.AsTyped(o) is { } also) { var name = Fm.Span(n); Fm.B.Set(ref key, ref name, also); }
        for (int i = 0; i < (_act.More?.Length ?? 0); i++) if (_act.More[i] is Il2CppSystem.Object o && Fm.AsTyped(o) is { } one) { var name = Fm.Span(More + i); Fm.B.Set(ref key, ref name, one); }
        wrapped.Item2?.Bind(ref key);
        _roots.Add(wrapped.Item2);
        return true;
    }

    // Once a frame while the page is up: every frame until FM's button is there, then four times a second for whether it can be pressed.
    // True: nothing more to look at. until: FM's part is not made after that, but in the next frame
    internal bool Look(float now, long until)
    {
        if (_holder.panel == null) return false;
        if (_answers && _shut == Passes(now)) { _shut = !_shut; _holder.style.visibility = _shut ? Visibility.Hidden : Visibility.Visible; }
        if (_answers && !_sent)
        {
            if (_waits != _desk.Held.Is(_act.Offer, _kind, now)) Waits(!_waits);
            if (_waits) try { Release(now); } catch (Exception e) { if (_none++ < 4) Note($"{_act.Text}, held: {Hover.FirstLine(e.Message)}"); }
            if (_dim != _desk.Lock.Settling(now)) Dim(!_dim);
        }
        if (_twice && !_sent && !_waits && _confirm != _desk.Lock.Asked(_who, now)) Confirm(!_confirm);
        if (_act.Along != "" && _act.Id != 0) Wished(now);
        if (now < _next) return false;
        if (_at < 0) _at = now;
        try
        {
            if (!_bound) { if (System.Diagnostics.Stopwatch.GetTimestamp() > until) { _at = now; return false; } _bound = Bind(); }
            if (_bound && _menu) { Able(true); _next = now + Again; return false; }
            if (_bound && (_fm == null || _fm.panel == null || !Shown(_fm)))
            {
                _fm = _act.In.StartsWith(Not) || _act.In == "" ? Press(_holder, 0) : Part(_holder, _act.In, 0) is { } in_ ? Press(in_, 0) : null;
                if (_fm != null) { Fit(_fm); if (_made++ == 0) Note($"the first of FM's is there after {(now - _at) * 1000:0} ms"); }
            }
            if ((_fm == null || !_told && !_fm.enabledInHierarchy) && now - _at < (_act.Else != null || _act.Instead != "" ? Long : Wait)) return false;      // FM's can't be pressed until all of it is bound
            if (!_told && _act.Else is { } other && _fm?.enabledInHierarchy != true)
            {
                if (_ways++ < 12) Out.Line($"fmbutton: {_act.Text}: {(_fm == null ? "FM makes no button" : "FM's button can't be pressed")} by {Way(_act)}: tried by {Way(other)}");
                (_failed ??= new()).Add(Way(_act)); Clear(); _act = other; _fm = null; _bound = false; _at = now; return false;
            }
            _next = now + Again;
            if (_leads && _fm?.enabledInHierarchy == true) { _leads = _instead = false; _holder.style.display = StyleKeyword.Null; }      // it came after all
            if (_act.Instead != "" && !_told && _fm?.enabledInHierarchy != true) Instead();
            else if (_fm == null && !_told) Without(_bound ? "FM makes no button for it now" : "FM's page can't be asked from");
            bool can = _fm != null && !_leads ? _fm.enabledInHierarchy : _instead || _menu && _bound;
            if (!_told && _able != can && _other++ < 8) Note($"{_act.Text}{(_act.Cell != "" ? " (an offer)" : "")}: {(can ? "can" : "can't")} be pressed, {(now - _at) * 1000:0} ms after it was drawn otherwise");
            _told = true;
            Able(can); Hears(); if (can && !_leads && _failed != null) { Dead.UnionWith(_failed); _failed = null; }
            if (_key != "") { if (Said.Count > 2000) Said.Clear(); Said[_key] = can; }
            return false;
        }
        catch (Exception e)
        {
            if (_none++ < 4) Note($"{_act.Text}: {Hover.FirstLine(e.Message)}");
            try
            {
                Clear(); _fm = null; if (_act.Else is { } other) { _act = other; _bound = false; _at = now; return false; }
                if (_act.Instead != "" && !_leads) { Instead(); _told = true; Able(true); } else if (!_leads) Able(false);
            }
            catch { }
            return true;
        }
    }

    // FM's button, or its drop-down where there is more than one thing to choose
    private const string Not = "!", More = "olrmore";      // Not: all but the part of that name
    private VisualElement Press(VisualElement e, int d)
    {
        if (_act.In.StartsWith(Not) && e.name is { Length: > 0 } n && n.StartsWith(_act.In.Substring(1), StringComparison.Ordinal)) return null;
        if (e.TryCast<SIButton>() is { } b) return Shown(b) ? b : null;
        if (e.TryCast<SIDropdown>() is { } m) return Shown(m) ? m : null;
        for (int i = 0; d < 24 && i < e.hierarchy.childCount; i++) if (Press(e.hierarchy[i], d + 1) is { } x) return x;
        return null;
    }
    // The part of FM's template that is on show and begins with this name (it has one for each size of screen)
    private VisualElement Part(VisualElement e, string name, int d)
    {
        if (e.name?.StartsWith(name, StringComparison.Ordinal) == true && Shown(e)) return e;
        for (int i = 0; d < 24 && i < e.hierarchy.childCount; i++) if (Part(e.hierarchy[i], name, d + 1) is { } x) return x;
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
    internal static PluginContextMenuBindings Menu(string groups = "", int more = 0)
    {
        var menu = new PluginContextMenuBindings();
        if (groups != "") menu.CustomActionGroupings = new AssetReferenceT<ActionGroupings>(groups);
        var paths = new Il2CppSystem.Collections.Generic.List<BindingPath>();
        Fm.AddValue(paths, new BindingPath(Player[0]));
        for (int i = 0; i < more; i++) Fm.AddValue(paths, new BindingPath(More + i));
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
        var l = _words = Lbl(_box, _menu ? "Actions" : _act.Bare ? "" : _act.Text, _letters, _act.Main ? Color.white : Hex(Sheet.Txt));
        Fill(l);
        l.pickingMode = PickingMode.Ignore; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
        l.SendToBack();
    }
    private void Plain() => _box.style.backgroundColor = _bg;

    // The first press on an answer that can't be taken back: what it says and its colour, until the second or until it has waited
    private void Confirm(bool on)
    {
        _confirm = on;
        _words.text = on ? "Confirm" : _act.Text;
        _words.style.color = on ? Hex(Olr.Well) : _act.Main ? Color.white : Hex(Sheet.Txt);
        _box.style.backgroundColor = on ? Hex(RecruitDraw.Amber) : _bg; Border(_box, 1, on ? Hex(RecruitDraw.Amber) : _edge);
        if (_able == true) Light();
    }
    // It was pressed and waits to go to FM: that it was heard. Off: as it was
    private bool _waits;
    private void Waits(bool on)
    {
        _waits = on; _confirm = false;
        _words.text = on ? _act.Cell == RecruitDraw.Cell.Open ? "Opening\u2026" : "Sending\u2026" : _act.Text;
        _words.style.color = on ? Hex(Sheet.Soft) : _act.Main ? Color.white : Hex(Sheet.Txt);
        _box.style.backgroundColor = on ? new Color(0, 0, 0, 0) : _bg; Border(_box, 1, _edge);
        if (on) Tip.NotHot(_box); else if (_able == true && !_dim) Light();
    }
    // The offers have just changed places: not to be pressed for a moment, and it looks so
    private bool _dim;
    private void Dim(bool on)
    {
        _dim = on;
        if (_able != true) return;
        _box.style.opacity = on ? 0.4f : 1f;
        if (on) Tip.NotHot(_box); else if (!_waits) Light();
    }

    // The answer is on its way: what the page is about to say in its place, without waiting for the page
    private bool _sent;
    private void Sent()
    {
        _sent = true; _confirm = _waits = false;
        Tip.NotHot(_box);
        _words.text = _act.After; _words.style.color = Hex(RecruitDraw.Accented); _words.style.unityFontStyleAndWeight = FontStyle.Bold;
        _box.style.backgroundColor = new Color(0, 0, 0, 0); Border(_box, 1, new Color(0, 0, 0, 0)); _box.style.opacity = 1f;
    }
    // Lights up under the mouse
    private void Light()
    {
        if (_confirm) Tip.Hot(_box, Hex(RecruitDraw.Amber), Hex(0xFFC95Cu), Hex(RecruitDraw.Amber), Hex(0xFFE2A8u));
        else Tip.Hot(_box, _bg, _hot, _edge, _edge);
    }

    private void Able(bool on)
    {
        if (_sent) return;
        if (on && !_waits && !_dim && !Tip.IsHot(_box)) Light();      // forgotten while the page was away
        if (_able == on) return;
        _able = on;
        if (_act.Bare) _box.style.backgroundColor = on ? _bg : Hex(Olr.Tile, 0.55f); else _box.style.opacity = on && !_dim ? 1f : 0.4f;      // bare: what lies under it is dimmed
        if (on) return;
        // (while the offers are read this may be the button of one that is about to be drawn anew: the press waits for that)
        if (_answers && !_desk.Unsure && _desk.Current(_act)) { _desk.Held.Forget(_act.Offer, _kind); if (_waits) Waits(false); }
        if (_twice) { _desk.Lock.Forget(_who); if (_confirm) Confirm(false); }
        Tip.NotHot(_box); if (!_act.Bare) Plain();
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

    // No way has one that can be pressed: the page's own, which leads to where FM has it
    private void Instead()
    {
        if (_ways++ < 12) Out.Line($"fmbutton: {_act.Text}: {(_fm == null ? "FM makes no button" : "FM's button can't be pressed")} by {Way(_act)} either: a press goes to FM's page"); if (_do == null) return;
        _instead = _leads = true; _holder.style.display = DisplayStyle.None; string to = _act.Instead; Slots.Click(_box, () => { if (_leads) _do(to); }, _keep);
    }
    private bool _leads; private List<string> _failed; private static readonly HashSet<string> Dead = new();      // Dead: ways that gave nothing where the next one did, not tried again each time the tile is made
    private static string Way(FmAct a) => a.Own != "" ? $"{a.For} in {a.Own.Substring(0, 8)}" : $"action {a.Id} for {a.For}";

    // What FM's button says, told to the page once there is a number in it ("Items (33)")
    private int _heard;
    private void Hears()
    {
        if (_act.Heard is not { } tell || _fm == null || _heard > 12) return; _heard++;
        string s = All(_holder, 0); if (BoardRule.Counted(s) < 0) return; _heard = 99; tell(s);
        static string All(VisualElement e, int d)
        {
            if (e.resolvedStyle.display == DisplayStyle.None) return ""; string o = e.TryCast<TextElement>()?.text is { Length: > 1 } t ? (Fm.Text(t) ?? "").Trim() + " " : "";
            for (int i = 0; d < 24 && i < e.hierarchy.childCount; i++) o += All(e.hierarchy[i], d + 1); return o;
        }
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

    // Its place is another size now (a list with other columns): FM's button is the same one
    internal bool Is(VisualElement box) => ReferenceEquals(_box, box);
    internal void Size(float w, float h) { _w = w; _h = h; if (_fm != null) Fit(_fm); }
    internal void Drop() { Unbind(); Tip.NotHot(_box); }      // one that waits for its second press does so in the one made in its place
}
