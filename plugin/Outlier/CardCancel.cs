using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Cancel on the roles and a player's instructions (Nathan 23 Dec 14:19: "if there is a separate "x" and "Done" they should have different
// function - Done and cancel", and "I usually click the screen behind to exit"). FM has only one way out of its cards: each choice is in
// the tactic the moment it is pressed. So this writes down what is set before the first press on the card, and Cancel sets it again,
// each by the way a press takes in FM itself: SIRadioButton.value (OnClickedOrSubmitted is that and nothing else), SIButton.
// SimulateButtonClick, SIDropdown.TriggerSelectionEvent (FM's own next and previous call it on a closed one). Then it presses Done.
// Another player chosen in the card's own list of positions starts afresh: Cancel is about the player on show.
// Every way out by the mouse fades the whole card, its shade too, before FM is told to close it (Nathan 23 Dec 18:27: "the close could be
// smoother"): FM takes a frame of 80 to 160 ms to close one (0.17's log), and with the card in view that frame was the jerk.
// The Instructions pop-up of a match (matchinstructions.py) is a third such card: all 27 instructions of the team, some of them FM's
// buttons for places on the pitch (Pair, with as many as there are), and what was changed is said on it (MatchChanges.cs).
// tactics.py (ways_out) leaves the button in the bar, unseen; it shows once this is at work, and FM's cross goes.
internal static class CardCancel
{
    private const string Part = "cardcancel";
    private const float Long = 4f;                         // the most it may take. When the next step may follow: CancelRule.May
    private const int Rounds = 8;

    private sealed class One
    {
        public VisualElement Card, Button, Done, Frame; public BaseCardTemplateImpl Fms;
        public bool Roles, Match, Ready; public string What => Match ? "a match's instructions" : Roles ? "the roles" : "the instructions";
        public float From;
        public readonly CancelRule Rule = new();
        public readonly List<(CancelRule.Step Step, SIRadioGroup Radio, SIDropdown List, SIButton[] Pair)> Lists = new();
        public string Where = "";                          // where each list stands on the card, to know them again when FM has made them anew
        public bool Lost;                                  // FM made other lists: what was written down can't be matched to them
        public readonly List<MatchChanges.Part> Parts = new(); public string Seen = "";      // of a match's: as Lists, and what was set when it was last looked at
        public SIDropdown Who; public int Whose = -1;
        public EventCallback<PointerDownEvent> Down;
        public readonly List<object> Keep = new();
        // putting back
        public bool Back, Told; public int Round, Looks; public float Since, Quiet, Shut; public string Last; public Label Word;
        public List<CancelRule.Choice> Asked = new();
        // on its way out: how much of the fade is done, below 0 when it isn't going
        public float Going = -1f; public bool Undo; public string Way;
    }

    private static readonly List<One> Cards = new();
    private static int _errors, _lines, _met, _shut;
    private static float _next;

    // from Fade, each time FM shows a card
    public static void Opened(VisualElement card, bool roles, bool match = false)
    {
        if (_errors > 5 || !Settings.On("CardCancel") || Cards.Any(c => c.Card.Pointer == card.Pointer)) return;
        Cards.Add(new One { Card = card, Roles = roles, Match = match, From = Time.realtimeSinceStartup });
        _next = 0;
    }

    public static void NewSave() { foreach (var c in Cards) Drop(c); Cards.Clear(); }

    public static void Tick(float now)
    {
        if (Cards.Count == 0 || now < _next) return;
        _next = Cards.Any(c => c.Back || c.Going >= 0 || c.Shut > 0) ? 0 : now + 0.2f;      // at work: every frame
        for (int i = Cards.Count - 1; i >= 0; i--)
        {
            var c = Cards[i];
            try
            {
                if (c.Card.panel == null) { if (now - c.From > 1f) { if (c.Shut > 0 && _shut++ < 4) Say($"{c.Way}: faded out, then FM closed it in {(now - c.Shut) * 1000:0} ms"); Drop(c); Cards.RemoveAt(i); } continue; }      // closed; not up yet
                if (!c.Ready) { if (Meet(c)) c.Ready = true; else if (now - c.From > 5f) { Say($"no Cancel found on {c.What} in 5 s"); Cards.RemoveAt(i); } }
                else if (c.Going >= 0) Go(c, now);
                else if (c.Back) PutBack(c, now);
                else if (c.Shut > 0) { if (now - c.Shut > 1f) { c.Shut = 0; Hide(c, false); } }      // FM didn't close it
                else if (c.Match && c.Rule.Known) Changed(c);
            }
            catch (Exception e) { Fault(e); Drop(c); Cards.RemoveAt(i); }
        }
    }

    private static bool Meet(One c)
    {
        c.Button = c.Card.Q("OlrCancel", (string)null);
        if (c.Button == null) return false;
        c.Done = c.Card.Q("OlrDone", (string)null);
        for (var a = c.Button; a != null && a.Pointer != c.Card.Pointer; a = a.hierarchy.parent) if (a.ClassListContains("card-template-inner-frame")) { c.Frame = a; break; }
        c.Fms = c.Card.Q("CardController", (string)null)?.TryCast<BaseCardTemplateImpl>();
        Action<PointerDownEvent> down = e => { try { Down(c, e); } catch (Exception x) { Fault(x); } };
        c.Down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); c.Keep.Add(down);
        c.Card.RegisterCallback(c.Down, TrickleDown.TrickleDown);                    // on its way down: before any part of the card hears of it
        c.Button.style.visibility = Visibility.Visible;
        int crosses = Cross(c.Card, 0);
        if (_met++ < 4) Say($"on {c.What}; {crosses} of FM's crosses hidden");
        return true;
    }

    // Two buttons, two meanings, no cross; the bar keeps its height. FM's card has a bar for each kind of it (a card, the whole screen, a phone), each with a cross
    internal static int Cross(VisualElement e, int deep)
    {
        int n = 0;
        for (int i = 0; deep < 40 && i < e.hierarchy.childCount; i++)
        {
            var k = e.hierarchy[i]; string name = k.name ?? "";
            if (name == "close-button") { k.style.visibility = Visibility.Hidden; n++; }
            else if (name is not ("OlrPlayer" or "OlrRoles" or "OlrInstructions" or "OlrPickBody")) n += Cross(k, deep + 1);
        }
        return n;
    }

    // Cancel is one of FM's buttons, and FM's own handler on it (Clickable.ProcessDownEvent) ends with StopImmediatePropagation: one of
    // ours on the button itself would never be called. So the card hears the press first. While the choices are put back, no press counts
    private static void Down(One c, PointerDownEvent e)
    {
        if (c.Back || c.Shut > 0 || c.Going >= 0) { e.StopImmediatePropagation(); return; }
        if (e.target?.TryCast<VisualElement>() is not { } at) { Press(c); return; }
        bool cancel = Inside(at, c.Button), done = !cancel && c.Done != null && (Inside(at, c.Done) || Behind(c, at));
        if (!cancel && !done) { Press(c); return; }
        if (e.button != 0 && !cancel) return;                                        // FM's to answer
        e.StopImmediatePropagation();
        if (e.button != 0) return;
        c.Undo = cancel && !c.Told; c.Way = cancel ? "Cancel" : Inside(at, c.Done) ? "Done" : "the screen behind"; c.Going = 0; _next = 0;
        try { Fade.Cancel(c.Card); } catch { }
    }

    // The screen behind the card: FM's shade is the card's own outermost part, as large as the screen, and a click on it closes the card
    // (BaseCardTemplateImpl.m_clickableBackground), unless FM says it doesn't
    private static bool Behind(One c, VisualElement at) =>
        c.Frame != null && c.Fms != null && at.Pointer != c.Frame.Pointer && Inside(at, c.Fms) && Inside(c.Frame, at)
        && !(c.Fms.m_content is { } own && Inside(at, own)) && !c.Fms.DisallowClickToClose;

    internal static bool Moving { get { foreach (var c in Cards) if (c.Going >= 0) return true; return false; } }
    // The fade in a frame between two beats; what was pressed is done at a beat
    internal static void Between()
    {
        if (!Fade.Enabled) return;
        float step = PageReveal.Step(Time.unscaledDeltaTime) / CancelRule.FadeOut;
        foreach (var c in Cards)
            if (c.Going >= 0 && c.Card.panel != null) { c.Going += step; try { c.Card.style.opacity = c.Going < 1f ? CancelRule.Seen(c.Going) : 0f; } catch { } }
    }

    // The fade, by frames (one long frame is not the whole of it); then what was pressed
    private static void Go(One c, float now)
    {
        c.Going += Fade.Enabled ? PageReveal.Step(Time.unscaledDeltaTime) / CancelRule.FadeOut : 1f;
        if (c.Going < 1f) { c.Card.style.opacity = CancelRule.Seen(c.Going); return; }
        c.Going = -1f; Hide(c, true);
        if (!c.Undo) { Close(c); return; }
        c.Back = true; c.Round = c.Looks = 0; c.Last = null; c.Asked.Clear(); c.Quiet = c.Since = now;
    }

    // Out of sight before anything is put back: that needs no watching (Nathan 23 Dec 17:12: "Cancel is good, but slow"). It comes back if
    // something is left to say
    private static void Hide(One c, bool yes) { try { c.Card.style.opacity = yes ? 0f : StyleKeyword.Null; } catch { } }

    private static bool Inside(VisualElement e, VisualElement of)
    {
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.Pointer == of.Pointer) return true;
        return false;
    }

    private static void Drop(One c)
    {
        try { if (c.Down != null) c.Card.UnregisterCallback(c.Down, TrickleDown.TrickleDown); } catch { }
        try { c.Word?.RemoveFromHierarchy(); } catch { }
        if (c.Back || c.Shut > 0 || c.Going >= 0) Hide(c, false);
        c.Down = null; c.Word = null; c.Keep.Clear(); c.Lists.Clear(); c.Parts.Clear();
    }

    // Before a press does anything: what is set. The lists are looked for once, at the first press
    private static void Press(One c)
    {
        Again(c);
        int who = c.Who?.SelectedIndex ?? -1;
        if (who != c.Whose) { c.Rule.Clear(); c.Lost = false; c.Whose = who; }
        bool first = !c.Rule.Known;
        var now = Read(c);
        if (c.Match) for (int i = 0; i < now.Count; i++) if (!c.Rule.Has(now[i].Key)) MatchChanges.Before(c.Parts[i], now[i].At);
        c.Rule.Look(now);
        if (first && _lines < 6) Say($"{c.What}: {now.Count} lists, {string.Join(' ', now.Select(x => $"{x.Key}:{x.At}/{x.Of}{(x.Free ? "" : "x")}"))}");
    }

    // The lists, looked for when there are none yet or FM has made one anew. The same lists in the same places keep what was written down
    private static bool Again(One c)
    {
        if (c.Lists.Count > 0 && c.Lists.All(l => At(l).panel != null)) return false;
        c.Lists.Clear(); c.Parts.Clear(); c.Who = null; c.Seen = "";
        if (c.Match) Instructions(c, c.Card, 0); else Find(c, c.Card, false);
        string where = string.Join(';', c.Lists.Select(l => Path(At(l), c.Card)));
        if (where != c.Where && c.Rule.Known) { c.Lost = true; Say($"the card's lists changed: {c.Lists.Count} now"); }
        c.Where = where;
        return true;
    }

    private static VisualElement At((CancelRule.Step Step, SIRadioGroup Radio, SIDropdown List, SIButton[] Pair) l) => (VisualElement)l.Radio ?? (VisualElement)l.List ?? l.Pair[0];

    private static string Path(VisualElement e, VisualElement top)
    {
        var all = new List<string>();
        for (var a = e; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent) if (!string.IsNullOrEmpty(a.name)) all.Add(a.name);
        return string.Join('/', all);
    }

    // place: inside the part of the card that says who plays there, where a list of positions is not a choice
    private static void Find(One c, VisualElement e, bool place)
    {
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var k = e.hierarchy[i];
            string name = k.name ?? "";
            if (name == "OlrPlayerData" || name == "OlrRoleMap" || name == "KeyAttributesList" || name == "OlrUndo" || name == "OlrHead") continue;
            if (name == "OlrChoices" || name == "options-list")
            {
                if (k.TryCast<SIRadioGroup>() is { } r) c.Lists.Add((name == "OlrChoices" ? CancelRule.Step.Instruction : CancelRule.Step.Role, r, null, null));
                continue;
            }
            if (name == "TabButtons")
            {
                var a = k.Q("PositionButton", (string)null)?.TryCast<SIButton>(); var b = k.Q("PersonalisedButton", (string)null)?.TryCast<SIButton>();
                if (a != null && b != null) c.Lists.Add((CancelRule.Step.Whose, null, null, new[] { a, b }));
                continue;
            }
            if (name.StartsWith("dropdown-base") && k.TryCast<SIDropdown>() is { } d)
            {
                if (place) c.Who ??= d;
                else c.Lists.Add((Within(d, "OlrRole", c.Card) ? CancelRule.Step.Role : CancelRule.Step.Instruction, null, d, null));
                continue;
            }
            Find(c, k, place || name == "OlrWho" || name == "OlrPlayerHead");
        }
    }

    // The team's instructions: each a part of its own with FM's list in it, or FM's buttons for places on the pitch, in one row or two
    private static void Instructions(One c, VisualElement e, int deep)
    {
        for (int i = 0; deep < 40 && i < e.hierarchy.childCount; i++)
        {
            var k = e.hierarchy[i];
            if (k.name != "OlrPart") { Instructions(c, k, deep + 1); continue; }
            var radio = k.Q("OlrChoices", (string)null)?.TryCast<SIRadioGroup>(); var places = new List<SIButton>();
            if (radio == null) Buttons(k, false, places, 0);
            if (radio == null && places.Count == 0) continue;
            c.Lists.Add((CancelRule.Step.Instruction, radio, null, radio == null ? places.ToArray() : null));
            c.Parts.Add(MatchChanges.Of(k, radio, radio == null ? places.ToArray() : null));
        }
    }

    private static void Buttons(VisualElement e, bool places, List<SIButton> into, int deep)
    {
        for (int i = 0; deep < 20 && i < e.hierarchy.childCount; i++)
        {
            var k = e.hierarchy[i];
            if (places && k.TryCast<SIButton>() is { } b) into.Add(b); else Buttons(k, places || k.name == "OlrPlaces", into, deep + 1);
        }
    }

    private static void Changed(One c)
    {
        if (Again(c) || c.Lost) return;
        var now = Read(c); string s = string.Join(' ', now.Select(x => x.At));
        if (s == c.Seen) return;
        c.Seen = s;
        var was = c.Rule.Left(now).ToDictionary(x => x.Key, x => x.At);
        MatchChanges.Show(c.Card, c.Parts, now.Select(x => was.TryGetValue(x.Key, out int w) ? w : -1).ToList(), now.Select(x => x.At).ToList());
    }

    private static bool Within(VisualElement e, string name, VisualElement top)
    {
        for (var a = e; a != null && a.Pointer != top.Pointer; a = a.hierarchy.parent) if (a.name == name) return true;
        return false;
    }

    private static List<CancelRule.Choice> Read(One c)
    {
        var all = new List<CancelRule.Choice>();
        for (int i = 0; i < c.Lists.Count; i++)
        {
            var (step, radio, list, pair) = c.Lists[i];
            string key = step.ToString()[0].ToString() + i;
            if (radio != null)
            {
                int at = radio.m_selectionIndex, of = radio.m_items?.Count ?? 0;
                var one = at >= 0 && radio.m_radioButtons is { } b && at < b.Count ? b[at] : radio.m_radioButtons is { Count: > 0 } any ? any[0] : null;
                all.Add(new(key, step, at, of, one != null && one.enabledInHierarchy));
            }
            else if (list != null) all.Add(new(key, step, list.SelectedIndex, list.ChoicesCount, list.enabledInHierarchy));
            else if (c.Match) all.Add(new(key, step, Lit(pair), pair.Length, pair.Any(b => b.enabledInHierarchy)));
            else all.Add(new(key, step, pair[0].ClassListContains(On) ? 0 : pair[1].ClassListContains(On) ? 1 : -1, 2, pair[0].enabledInHierarchy && pair[1].enabledInHierarchy));
        }
        return all;
    }

    private const string On = "buttongroup__button--active";       // what FM's group puts on the button that is chosen (ButtonGroup.Select)

    private const string Placed = "tactics-multiple-choice-option-button-selected";      // FM's style setter round a button for a place puts it on

    private static int Lit(SIButton[] all)
    {
        for (int i = 0; i < all.Length; i++) if (all[i].ClassListContains(Placed) || all[i].hierarchy.parent is { } p && p.ClassListContains(Placed)) return i;
        return -1;
    }

    private static void Set(One c, CancelRule.Choice to)
    {
        var (_, radio, list, pair) = c.Lists[int.Parse(to.Key.Substring(1))];
        if (radio != null) { if (radio.m_radioButtons is { } b && to.At < b.Count && b[to.At].TryCast<SIRadioButton>() is { } one) one.value = true; }
        else if (list != null) list.TriggerSelectionEvent(to.At);
        else pair[to.At].SimulateButtonClick(false);
    }

    private static void PutBack(One c, float now)
    {
        if (!c.Rule.Known) { Say("cancel: nothing was pressed"); c.Back = false; Close(c); return; }
        // made anew: read once it stands, and is filled
        if (Again(c)) { c.Quiet = now; c.Last = ""; c.Looks = 0; if (now - c.Since < Long) return; }
        var is_ = Read(c);
        string s = string.Join(' ', is_.Select(x => x.At));
        if (s != c.Last) c.Quiet = now;
        c.Last = s; c.Looks++;
        bool time = now - c.Since < Long;
        if (time && (!CancelRule.May(c.Asked, is_, now - c.Quiet, c.Looks) || c.Rule.Empty(is_) && now - c.Quiet < CancelRule.Rest)) return;     // FM is still at it
        var todo = c.Lost ? new List<CancelRule.Choice>() : c.Rule.Next(is_);
        var left = c.Rule.Left(is_);
        if (todo.Count == 0 && (c.Lost || left.Count > 0))
        {
            if (time && now - c.Quiet < CancelRule.Rest) return;                          // it may still come by itself: a role brings its own
            Tell(c, left); return;
        }
        if (todo.Count == 0)
        {
            Say($"cancel: all as it was after {c.Round} steps, {(now - c.Since) * 1000:0} ms");
            c.Back = false; Close(c); return;
        }
        if (c.Round++ >= Rounds || !time) { Tell(c, todo); return; }
        c.Quiet = now; c.Looks = 0; c.Asked = todo;
        foreach (var t in todo) Set(c, t);
    }

    // said on the card, which stays; the next press on Cancel closes it
    private static void Tell(One c, List<CancelRule.Choice> left)
    {
        Say($"cancel: {string.Join(' ', left.Select(x => x.Key + ":" + x.At))} not as it was{(c.Lost ? ", the lists are others now" : "")}, after {c.Round} steps");
        c.Back = false; c.Told = true; Hide(c, false);
        c.Word = KeyFindings.Lbl(c.Button.hierarchy.parent, "Some choices could not be put back", 13f, KeyFindings.Hex(Olr.Amber));
        c.Word.PlaceBehind(c.Button); c.Word.style.whiteSpace = WhiteSpace.NoWrap; c.Word.style.flexShrink = 0;
    }

    // by FM's own button for it
    private static void Close(One c)
    {
        var b = c.Done?.TryCast<SIButton>();
        if (b == null) { Say("no Done button"); Hide(c, false); return; }
        c.Shut = Time.realtimeSinceStartup;
        b.SimulateButtonClick(false);
    }

    private static void Say(string s) { if (_lines++ < 20) Out.Line($"{Part}: {s}"); }

    private static void Fault(Exception e) { if (_errors++ < 4) Out.Line($"{Part}: {Settings.FirstLine(e.Message)}"); }
}
