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
// - "Pick" at the end of a row takes one press. FM's way is two: the row, then "Confirm" in the purple panel of its assistant beside the card.
//   The press goes on to the row, FM selects the player, and once its panel speaks of him its own Confirm is pressed. No other thing changes
//   the tactic, and it is never pressed for another player than the one whose Pick it was (PickRule.Next).
// - the panel goes out of sight (it stays alive: its button is what is pressed), and its words stand in one line at the foot.
// If that panel holds no Confirm that can be found, it comes back and the pop-up works as FM's own.
internal static class PickPlayer
{
    internal const string Card = "PlayerSelectionCard";
    private const string Part = "pickplayer";
    private const float Lost = 2.5f;                       // how long somebody may stand selected without a Confirm before FM's panel comes back

    private static VisualElement _card, _main, _cancel, _advice, _said, _speak;
    private static EventCallback<PointerDownEvent> _down;
    private static readonly List<object> Keep = new();
    private static bool _met, _back;
    private static float _from, _next, _without;
    private static string _words, _shown; private static List<(SIButton B, string Text)> _acts = new();
    private static int _errors, _lines, _metLines;

    private sealed class Want { public TypedValue Who; public string Name, Words; public float At, Still; public string Seen; }
    private static Want _want;
    private static float _sent = -1f;                      // when Confirm was pressed

    // from Fade, each time FM shows the card
    internal static void Opened(VisualElement card)
    {
        if (_errors > 3 || !Settings.On("PickPlayer")) return;
        if (_card != null && _card.Pointer == card.Pointer) return;
        Drop(); _card = card; _from = Time.realtimeSinceStartup; _next = 0; PickData.Opened(card);
    }

    internal static bool Ready() => _errors > 3 || _card == null || _met && PickData.Ready;

    internal static void NewSave() => Drop();

    private static void Drop()
    {
        try { if (_down != null) _card?.UnregisterCallback(_down, TrickleDown.TrickleDown); } catch { }
        PickData.Close(); Keep.Clear(); _acts = new();
        _down = null; _card = _main = _cancel = _advice = _said = _speak = null; _met = _back = false; _words = _shown = null; _want = null; _sent = -1f; _without = 0;
    }

    internal static void Tick(float now)
    {
        if (_card == null) return;
        PickData.Tick(now);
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
        // FM's panel has to come back where nothing here can stand for it
        if (at < 0 && _card.Q("OlrPickName", (string)null) != null) { if (_without == 0) _without = now; if (now - _without > Lost && _sent < 0) { Return($"no Confirm among [{string.Join(", ", _acts.Select(a => a.Text))}]"); return; } }
        else _without = 0;

        if (_sent >= 0)
        {
            switch (PickRule.Then(_acts.Count, now - _sent))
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
            case PickRule.Do.Leave: Say($"Pick: not confirmed (selected {chosen}, words {_words != _want.Words}, Confirm {at >= 0})"); _want = null; break;
        }
    }

    private static bool Meet()
    {
        var body = _card.Q("OlrPickBody", (string)null); if (body == null) return false;
        _speak = _card.Q("SpeakToContainer", (string)null); _main = body.Q("OlrPickMain", (string)null); _cancel = body.Q("OlrPickCancel", (string)null);
        _advice = body.Q("OlrPickAdvice", (string)null); _said = body.Q("OlrPickSaid", (string)null);
        if (_speak == null || _main == null || _advice == null || _said == null) return false;
        Action<PointerDownEvent> down = e => { try { Down(e); } catch (Exception x) { Fault(x); } };
        _down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); Keep.Add(down);
        _card.RegisterCallback(_down, TrickleDown.TrickleDown);
        var s = _speak.style; s.position = Position.Absolute; s.left = -6000; s.top = 0; s.bottom = 0;      // laid out, so FM keeps filling it, but out of sight
        int crosses = CardCancel.Cross(_card, 0);
        _met = true;
        if (_metLines++ < 3) Say($"the page is there after {(Time.realtimeSinceStartup - _from) * 1000:0} ms; {crosses} of FM's crosses hidden");
        return true;
    }

    // FM's panel as it was, for this card
    private static void Return(string why)
    {
        Say(why + ": FM's own panel is back"); _back = true; _want = null; _sent = -1f;
        try { var s = _speak.style; s.position = StyleKeyword.Null; s.left = StyleKeyword.Null; s.top = StyleKeyword.Null; s.bottom = StyleKeyword.Null; _main.style.visibility = Visibility.Hidden; _advice.style.visibility = Visibility.Hidden; } catch { }
    }

    // ---- what FM's panel says and offers
    private static void Read()
    {
        _acts.Clear(); string words = null;
        void Go(VisualElement e, int deep)
        {
            if (deep > 60 || e.resolvedStyle.display == DisplayStyle.None) return;
            if (e.name == "action-button" && e.TryCast<SIButton>() is { } b) { string t = Text(b); if (t != "" && b.enabledInHierarchy) _acts.Add((b, t)); return; }
            if (e.name == "NPCBubbleFrame") { string t = Text(e); if (t != "") words = t; return; }        // the last one said
            for (int i = 0; i < e.hierarchy.childCount; i++) Go(e.hierarchy[i], deep + 1);
        }
        Go(_speak, 0); _words = words ?? "";
    }

    private static string Text(VisualElement e)
    {
        if (e.resolvedStyle.display == DisplayStyle.None) return "";
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return OppReport.Plain(t.text).Trim();
        for (int i = 0; i < e.hierarchy.childCount; i++) if (Text(e.hierarchy[i]) is { Length: > 0 } s) return s;
        return "";
    }

    private static void Show(int at)
    {
        string now = $"{at}|{_words}|{string.Join("|", _acts.Select(a => a.Text))}";
        if (now == _shown) return;
        _shown = now;
        _main.style.visibility = Visibility.Visible; _main.style.opacity = at >= 0 ? 1f : 0.45f;
        _said.Clear();
        _advice.style.visibility = _words == "" ? Visibility.Hidden : Visibility.Visible;
        var l = KeyFindings.Lbl(_said, _words, 14f, KeyFindings.Text); l.style.flexShrink = 1; l.style.whiteSpace = WhiteSpace.Normal;
        for (int i = 0; i < _acts.Count; i++)
        {
            if (i == at) continue;
            var b = new VisualElement { name = "olr-pick-act" + i }; var s = b.style;      // anything more FM offers here
            s.height = 26; s.flexShrink = 0; s.justifyContent = Justify.Center; s.marginLeft = 10; s.paddingLeft = s.paddingRight = 12; s.backgroundColor = KeyFindings.Raised;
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
        _want = null;                                      // whatever is pressed now, the last wish is off
        if (e.button != 0) return;
        VisualElement pick = null;
        for (var a = at; a != null && a.Pointer != _card.Pointer; a = a.hierarchy.parent)
        {
            if (a.Pointer == _main.Pointer)
            {
                e.StopImmediatePropagation(); Read(); int i = PickRule.Confirm(_acts.Select(x => x.Text).ToList());
                if (i >= 0) { Say("the blue button"); Confirm(i); }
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
