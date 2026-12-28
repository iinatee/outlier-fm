using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Picking a player for a position on Tactics, as one page (Nathan 25 Dec 2026 15:50, on 0.32: "player selection screen needs work"; drawing
// screens/tactics/player-v3). playerselect.py lays the page out; this does what a template can't:
// - "Pick" at the start of a row takes one press. FM's way is two: the row, then "Confirm" in the purple panel of its assistant beside the card.
//   The press goes on to the row, FM selects the player, and once its panel speaks of him its own Confirm is pressed. No other thing changes
//   the tactic, and it is never pressed for another player than the one whose Pick it was (PickRule.Next).
// - the panel goes: "Get rid of the assistant manager pop up that shifts the menu" (Nathan 25 Dec 20:13, on 0.34). It stays alive, as its button is
//   what is pressed, but takes no room and lies unseen under the card. In 0.34 it came back at every card, 2.5 s in: its buttons were looked
//   for under one name of three. Now every button in FM's lists of answers counts, those it keeps folded away too.
// It is shown again only where a player was to be picked and there was no Confirm to press, beside the card and without moving it.
internal static class PickPlayer
{
    internal const string Card = "PlayerSelectionCard";
    private const string Part = "pickplayer";
    private const float Lost = 2.5f;                     // how long somebody may stand selected without a Confirm before the log says what there is instead

    private static VisualElement _card, _main, _cancel, _said, _speak;
    private static EventCallback<PointerDownEvent> _down;
    private static readonly List<object> Keep = new();
    private static bool _met, _back;
    private static float _from, _next, _without;
    private static string _words, _shown; private static List<(SIButton B, string Text)> _acts = new();
    private static int _errors, _lines, _metLines, _told, _bare;

    private sealed class Want { public TypedValue Who; public string Name, Words; public float At, Still; public string Seen; }
    private static Want _want;
    private static float _sent = -1f;                      // when Confirm was pressed

    // from Fade, each time FM shows the card
    internal static void Opened(VisualElement card)
    {
        if (_errors > 3 || !Settings.On("PickPlayer")) return;
        if (_card != null && _card.Pointer == card.Pointer) return;
        Drop(); _card = card; _from = Time.realtimeSinceStartup; _next = 0; PickData.Opened(card); PickList.Opened(card);
    }

    internal static bool Ready() => _errors > 3 || _card == null || _met && PickData.Ready;

    internal static void NewSave() => Drop();

    private static void Drop()
    {
        try { if (_down != null) _card?.UnregisterCallback(_down, TrickleDown.TrickleDown); } catch { }
        PickData.Close(); PickList.Close(); PickMen.Clear(); Keep.Clear(); _acts = new();
        _down = null; _card = _main = _cancel = _said = _speak = null; _met = _back = false; _words = _shown = null; _want = null; _sent = -1f; _without = 0;
    }

    internal static void Tick(float now)
    {
        if (_card == null) return;
        PickData.Tick(now); PickList.Tick(now);
        if (now < _next) return;
        _next = !_met || _want != null || _sent >= 0 ? 0 : now + 0.1f;
        try { Look(now); }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now)
    {
        if (_card.panel == null) { if (now - _from > 1f) { if (_sent >= 0) Say($"closed {(now - _sent) * 1000:0} ms after Confirm"); Drop(); } return; }
        if (!_met) { if (!Meet() && now - _from > 5f) { Say("the page wasn't found in 5 s"); Drop(); } return; }
        if (_back) return;
        Read();
        int at = PickRule.Confirm(_acts.Select(a => a.Text).ToList());
        Show(at);
        if (at < 0 && _card.Q("OlrPickName", (string)null) != null) { if (_without == 0) _without = now; if (now - _without > Lost && _sent < 0 && _bare++ < 2) Say(None()); }
        else _without = 0;

        if (_sent >= 0)
        {
            switch (PickRule.Then(_acts.Count(a => !PickRule.Clears(a.Text)), now - _sent))
            {
                case PickRule.After.Close: Say("Confirm is done, the card is closed"); _sent = -1f; _cancel?.TryCast<SIButton>()?.SimulateButtonClick(false); break;
                case PickRule.After.Stay: Say($"after Confirm FM still asks: [{string.Join(", ", _acts.Select(a => a.Text))}]"); _sent = -1f; break;
            }
            return;
        }
        if (_want == null) return;
        string seen = _words + "|" + at; if (seen != _want.Seen) { _want.Seen = seen; _want.Still = now; }
        string name = Name(_card);
        bool same = Same(Selected(), _want.Who), chosen = same || now - _want.At > 0.3f && name != "" && name == _want.Name;
        switch (PickRule.Next(chosen, _words != _want.Words || PickRule.Names(_words, _want.Name), at >= 0, now - _want.At, now - _want.Still))
        {
            case PickRule.Do.Confirm: Say($"Pick: selected and confirmed in {(now - _want.At) * 1000:0} ms{(same ? "" : ", known by name")}"); _want = null; Confirm(at); break;
            case PickRule.Do.Leave: Say($"Pick: not confirmed (selected {chosen}, words {_words != _want.Words}, Confirm {at >= 0})"); _want = null; if (_acts.Count == 0) Return(None()); break;
        }
    }

    private static bool Meet()
    {
        var body = _card.Q("OlrPickBody", (string)null); if (body == null) return false;
        _speak = _card.Q("SpeakToContainer", (string)null); _main = body.Q("OlrPickMain", (string)null); _cancel = body.Q("OlrPickCancel", (string)null);
        _said = body.Q("OlrPickSaid", (string)null);
        if (_speak == null || _main == null || _said == null) return false;
        Action<PointerDownEvent> down = e => { try { Down(e); } catch (Exception x) { Fault(x); } };
        _down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); Keep.Add(down);
        _card.RegisterCallback(_down, TrickleDown.TrickleDown);
        // where it is on the screen, so FM keeps filling it, but under the card and unseen. Laid out at its full height, and cut off well inside the
        // card: what stood out above and below it would take the click beside the card that closes it, or be FM's Confirm, unseen, under the mouse
        var s = _speak.style; s.position = Position.Absolute; s.left = Length.Percent(40); s.maxWidth = Length.Percent(25); s.top = Length.Percent(30); s.bottom = Length.Percent(30); s.overflow = Overflow.Hidden; s.opacity = 0f;
        if (_speak.hierarchy.childCount > 0) { var full = _speak.hierarchy[0].style; full.height = Length.Percent(250); full.flexShrink = 0; }
        int crosses = CardCancel.Cross(_card, 0);
        _met = true;
        if (_metLines++ < 3) Say($"the page is there after {(Time.realtimeSinceStartup - _from) * 1000:0} ms; {crosses} of FM's crosses hidden");
        return true;
    }

    // FM's panel to be seen, for this card; it still takes no room, so the card stays where it is
    private static void Return(string why)
    {
        Say(why + ": FM's own panel is shown"); _back = true; _want = null; _sent = -1f;
        try { var s = _speak.style; s.left = 12; s.maxWidth = StyleKeyword.Null; s.top = 0; s.bottom = 0; s.overflow = StyleKeyword.Null; s.opacity = 1f; if (_speak.hierarchy.childCount > 0) { var full = _speak.hierarchy[0].style; full.height = StyleKeyword.Null; full.flexShrink = StyleKeyword.Null; } _main.style.visibility = Visibility.Hidden; _said.Clear(); } catch { }
    }

    // ---- what FM's panel says and offers
    private static void Read()
    {
        _acts.Clear(); var words = new List<string>(); var folded = new List<(SIButton, string)>(); string last = "";
        void Go(VisualElement e, int deep, bool seen, bool answers)
        {
            if (deep > 140) return;
            seen &= e.resolvedStyle.display != DisplayStyle.None;
            if (seen && e.name == "NPCBubbleFrame") { string t = Text(e); if (t != "") last = t; return; }        // the last one said is about whoever is selected
            answers |= PickRule.Answers(e.name);
            // the whole panel stands in a button of its own, and its sender is one too: only those in FM's lists of answers count
            if (answers && e.TryCast<SIButton>() is { } b)
            {
                string t = Text(b); if (t == "" || !b.enabledInHierarchy) return;
                if (seen) _acts.Add((b, t)); else folded.Add((b, t));
                return;
            }
            if (seen && e.TryCast<TextElement>() is { } l && !string.IsNullOrWhiteSpace(l.text)) words.Add(OppReport.Plain(l.text).Trim());
            for (int i = 0; i < e.hierarchy.childCount; i++) Go(e.hierarchy[i], deep + 1, seen, answers);
        }
        Go(_speak, 0, true, false); _words = last != "" ? last : string.Join(" ", words);
        if (PickRule.Confirm(_acts.Select(a => a.Text).ToList()) < 0 && folded.FindIndex(a => PickRule.Confirm(new[] { a.Item2 }) == 0) is var f && f >= 0) _acts.Add(folded[f]);
        if (_acts.Count > 0 && _told++ < 2) Say($"FM offers [{string.Join(", ", _acts.Select(a => $"{a.Text} ({a.B.name})"))}] of {folded.Count} more folded away");
    }

    private static string Text(VisualElement e, int deep = 0)
    {
        if (deep > 40) return "";
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return OppReport.Plain(t.text).Trim();
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i], deep + 1) is { Length: > 0 } s) return s;
        return "";
    }

    private static string None() => $"no Confirm among [{string.Join(", ", _acts.Select(a => a.Text))}] ({Inside()})";

    // what stands in the panel, for the log: the next look at it should not need another round
    private static string Inside()
    {
        var all = new List<string>();
        void Go(VisualElement e, int deep) { if (deep > 140 || all.Count > 24) return; if (e.TryCast<SIButton>() != null || e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) all.Add($"{deep}:{(e.TryCast<SIButton>() != null ? "button " : "")}{e.name}"); for (int i = 0; i < e.hierarchy.childCount; i++) Go(e.hierarchy[i], deep + 1); }
        Go(_speak, 0); var b = _speak.worldBound; return $"{b.width:0} x {b.height:0}, " + string.Join(" ", all);
    }

    private static void Show(int at)
    {
        string now = $"{at}|{_words}|{string.Join("|", _acts.Select(a => a.Text))}";
        if (now == _shown) return;
        _shown = now;
        _main.style.visibility = Visibility.Visible; _main.style.opacity = at >= 0 ? 1f : 0.45f;
        _said.Clear();
        for (int i = 0; i < _acts.Count; i++)
        {
            if (i == at) continue;
            var b = new VisualElement { name = "olr-pick-act" + i }; var s = b.style;      // anything more FM offers here
            s.height = 26; s.flexShrink = 0; s.justifyContent = Justify.Center; s.marginLeft = 0; s.marginRight = 10; s.paddingLeft = s.paddingRight = 12; s.backgroundColor = KeyFindings.Raised;
            s.borderTopWidth = s.borderRightWidth = s.borderBottomWidth = s.borderLeftWidth = 1; s.borderTopColor = s.borderRightColor = s.borderBottomColor = s.borderLeftColor = KeyFindings.LineStrong;
            s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = 4;
            KeyFindings.Lbl(b, _acts[i].Text, 13f, KeyFindings.Text); _said.Add(b);
        }
    }

    // ---- the presses. FM's own handler on a button ends with StopImmediatePropagation, so the card hears them first (CardCancel)
    private static void Down(PointerDownEvent e)
    {
        if (_back || e.target?.TryCast<VisualElement>() is not { } at) return;
        if (_sent >= 0) { e.StopImmediatePropagation(); return; }
        PickData.Soon(Time.realtimeSinceStartup);
        _want = null;                                      // whatever is pressed now, the last wish is off
        if (e.button != 0) return;
        VisualElement pick = null;
        for (var a = at; a != null && a.Pointer != _card.Pointer; a = a.hierarchy.parent)
        {
            if (a.Pointer == _main.Pointer)
            {
                e.StopImmediatePropagation(); Read(); int i = PickRule.Confirm(_acts.Select(x => x.Text).ToList());
                if (i >= 0) { Say("the blue button"); Confirm(i); } else if (_acts.Count == 0 && _without > 0 && Time.realtimeSinceStartup - _without > 1f) Return(None());
                return;
            }
            string n = a.name ?? "";
            if (n.StartsWith("olr-pick-act") && int.TryParse(n.Substring(12), out int o)) { e.StopImmediatePropagation(); if (o < _acts.Count) _acts[o].B.SimulateButtonClick(false); return; }
            if (n == "OlrPickThis") pick = a;
            else if (pick != null && a.Q("OlrPickPlayer", (string)null) is { } man)
            {
                // the press goes on to the row: FM selects him
                float t = Time.realtimeSinceStartup; Read();
                var who = Fm.Rewrap(Fm.Context(pick, "person", out _, true, a.hierarchy.parent));
                _want = new Want { Who = who, Name = First(man), Words = _words, At = t, Still = t }; _next = 0;
                return;
            }
        }
    }

    private static void Confirm(int at) { _sent = Time.realtimeSinceStartup; _next = 0; _acts[at].B.SimulateButtonClick(false); }

    private static TypedValue Selected() => _card.Q("OlrPickName", (string)null) is { } e ? Fm.Rewrap(Fm.Context(e, "person", out _, true, _card.hierarchy.parent)) : null;
    private static string Name(VisualElement card) => card.Q("OlrPickNamed", (string)null) is { } e ? First(e) : "";
    private static string First(VisualElement e) => Text(e);

    internal static bool Same(TypedValue a, TypedValue b)
    {
        if (a == null || b == null) return false;
        try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; }
    }

    private static void Say(string s) { if (_lines++ < 40) Out.Line($"{Part}: {s}"); }

    private static void Fault(Exception e)
    {
        if (_errors++ < 4) Out.Line($"{Part}: {Settings.FirstLine(e.Message)}");
        if (_met && !_back) Return("a fault");
    }
}
