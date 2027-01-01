using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// How a press conference, a talk, a meeting, an agent's window and an interview leave the screen (owner 29 Dec 2026, 00:10, on 0.50: "Transitions when leaving
// interviews/interactions needs to bring you back to your same screen fluidly.").
//
// What was seen until then: a window moved off with FM's panel and was gone in one frame, and the page behind it was bright again in the same one. After a press conference FM
// opens Messages anew, under it or a moment after it: Home could be seen between the two, and Messages as it filled.
//  * It begins in the moment FM closes its panel (PageStay's hooks), before that moves. FM's panel is out of sight from then on, and lets clicks through (not around a match).
//  * A window fades away over the page under it, which nothing has touched: same tab, same place, same choice. It can be pressed at once.
//  * A press conference or a meeting has the whole screen: what was on it stays as a picture until the page he comes back to is whole, and then fades (PagePicture.Parts).
//  * An interview or a team talk stays until the page the match goes on with is there. FM's bar over it is left to FM.
// Whatever fails, it goes as before. Log: "matchday: ... leaves", "pagepicture: back on".
internal static partial class MatchDay
{
    private sealed class Going { public VisualElement Host, Behind; public ClubView View; public bool Window; public string Name = ""; public float At; public int Frames; public double From = -1; }
    private static Going _going;
    private static (VisualElement Panel, float At)? _shut;        // FM's panel, out of sight until FM has taken it off

    // FM hasn't taken its panel off yet
    internal static bool Leaving => _shut is { Panel.panel: not null };

    // FM closes a panel. It may say so in several frames
    internal static void Shuts(SI.Bindable.Panel fm)
    {
        if (_p is not { Shown: true, Speaks: true, Away: false } p || p.Panel.Pointer != fm.Pointer || p.Host == null || _shut is { } was && was.Panel.Pointer == fm.Pointer) return;
        try
        {
            float now = Time.realtimeSinceStartup;
            // the next window of the same talk takes its place, and nothing leaves (MatchDayOpen)
            if (_r is { } r && OpeningRule.Stays(p.Window, p.Shown, p.Shutting, r.Now.Done, now - p.PressedAt)) return;
            if (Coming && !p.Loose) return;
            bool whole = p.Room && !p.Window; if (whole && !PagePicture.Parts(p.Meet == null)) return;
            Note($"{Name(p)}: leaves, {(whole ? "as a picture until the page under it is there" : p.Window ? "over the page under it" : "once the next page is there")}");
            if (!whole) Lift(p, now); p.Away = true; if (p.Window) Times(p, "as it leaves");
            _shut = (p.Panel, now); if (p.Room) p.Panel.style.visibility = Visibility.Hidden; if (whole) p.Panel.style.opacity = 0f;
            if (!whole) p.Host = p.Behind = null;
            SI.Bindable.PanelManager.UnblockAllInput(fm);      // FM keeps every click back until it is off (as PageStay.Free)
            Beat.Wake();
        }
        catch (Exception e) { Note("leaving: " + Hover.FirstLine(e.Message)); Shown(); }
    }

    // It is over: since when the button that leaves is there, and whether the mouse stood in its place before it came. After a press on it FM goes, or its next way out is taken
    private static void Ends(Page p, Reading r, float now)
    {
        if (!r.F.Done || p.View.Where("leave") is not { } at) p.StoodAt = -1;
        else
        {
            var mouse = PointerDeviceState.GetPointerPosition(0, ContextType.Player); bool on = at.Contains(new Vector2(mouse.x, mouse.y));
            if (p.StoodAt < 0) { p.StoodAt = now; p.Under = on; if (p.PressedAt > 0) Note($"{Name(p)}: over, the button that leaves is there {(now - p.PressedAt) * 1000:0} ms after the last answer{(on ? ", under the mouse" : "")}"); } else if (!on) p.Under = false;
        }
        if (p.LeaveAt >= 0 && now - p.LeaveAt > AwayRule.Tries && p.Do == null) LeaveBy(p, r);
    }
    // A press that was still meant for an answer doesn't leave
    private static bool Meant(Page p)
    {
        float now = Time.realtimeSinceStartup; if (p.StoodAt >= 0 && AwayRule.Meant(p.Under, now - p.StoodAt, now - p.PressedAt)) return true;
        Note($"{Name(p)}: a press on the button that leaves {(now - p.PressedAt) * 1000:0} ms after the last answer was meant for another"); return false;
    }
    // A whole page has FM's own button for it in its bar ("Leave Meeting", "Leave Press Conference", the match's Continue); a window what FM offers as an answer ("End Chat"), or its cross
    private static void LeaveBy(Page p, Reading r)
    {
        p.LeaveAt = Time.realtimeSinceStartup;
        while (p.LeaveStep < 3) switch (p.LeaveStep++)
        {
            case 0: if (p.Bar?.Q("continue-button", (string)null)?.TryCast<SI.Bindable.SIButton>() is { } b) { Note($"{Name(p)}: left by FM's \"{Reads(b)}\""); b.SimulateButtonClick(false); return; } break;
            case 1: if (r.F.Out is { } end && Find(r, end.Path) is { } s) { Note($"{Name(p)}: left by \"{end.Text}\""); p.Do = new Press { Path = end.Path, Text = s.Say.Text, Parent = s.Parent, Item = s.Item, From = p.LeaveAt }; return; } break;
            case 2: if (p.Window || p.Meet != null) { Note($"{Name(p)}: left by FM's cross"); Shut(p); return; } break;
        }
        p.LeaveAt = -1; p.LeaveStep = 0; p.Shutting = false; Note($"{Name(p)}: FM stays after the press to leave");
    }

    // Ours out of FM's panel, where it stands, over everything
    private static void Lift(Page p, float now)
    {
        var root = p.Panel.panel.visualTree; var at = p.Host.worldBound; var all = root.worldBound; if (!(at.width > 1) || float.IsNaN(at.x + at.y)) throw new InvalidOperationException("it has no place");
        Left(); Kept(p.Host, true); if (p.Behind is { } b) { b.RemoveFromHierarchy(); Behind(b, 0, 0, root); root.hierarchy.Add(b); }
        Raise(p.Host, root, at.x - all.x, at.y - all.y, at.width, at.height); _going = new Going { Host = p.Host, Behind = p.Behind, View = p.View, Window = p.Window, Name = Name(p), At = now }; p.View = null; Through(p.Host);
    }
    // FM's screen as a whole has no font, its panels have: what goes from one onto the other keeps the one it is drawn in, or its words are gone (an overlay of empty boxes, 1 Jan 2027)
    private static void Kept(VisualElement e, bool all)
    {
        try { Tip.Font(e, e); } catch { }
        if (all) for (int i = e.hierarchy.childCount - 1; i >= 0; i--) if (e.hierarchy[i] is { } c) Lettered(c);
    }
    private static void Lettered(VisualElement e) { if (e.TryCast<TextElement>() != null) Tip.Font(e, e); for (int i = e.hierarchy.childCount - 1; i >= 0; i--) Lettered(e.hierarchy[i]); }
    private static void Raise(VisualElement host, VisualElement root, float x, float y, float w, float h)
    {
        host.RemoveFromHierarchy(); var s = host.style; s.position = Position.Absolute; s.right = s.bottom = StyleKeyword.Auto; s.left = x; s.top = y; s.width = w; s.height = h; root.hierarchy.Add(host);
    }
    // Nothing in it is pressed any more: the page under it is his again
    private static void Through(VisualElement e) { e.pickingMode = PickingMode.Ignore; for (int i = e.hierarchy.childCount - 1; i >= 0; i--) Through(e.hierarchy[i]); }

    // The window that stayed for a next one, and none came
    private static void Alone()
    {
        if (_staying is not { } w) return; _staying = null;
        try { _going = new Going { Host = w.Host, Behind = w.Behind, View = w.View, Window = true, Name = "a window no other followed", At = Time.realtimeSinceStartup }; Through(w.Host); Beat.Wake(); } catch { Left(); }
    }

    // Once a beat: FM's panel is as FM had it once it is off, or where FM leaves it on the screen after all
    private static void Away(float now)
    {
        if (_shut is { } s && (s.Panel.panel == null || now - s.At > AwayRule.Late)) { if (s.Panel.panel != null) { Note("FM left its panel where it was: shown again"); if (_p is { } p && p.Panel.Pointer == s.Panel.Pointer && p.Away) { Shown(); Leave("not closed"); } } Shown(); }
        if (_going is not { } g) return;
        float since = now - g.At; bool over = AwayRule.Over(since); if (!over && !(g.From >= 0 && AwayRule.Seen(Beat.Clock - g.From, Display.Pace) <= 0)) return;
        if (over || _notes < 300) Out.Line($"matchday: {g.Name}: gone {since * 1000:0} ms after FM closed it{(over ? ", at the limit" : "")}"); Left();
    }
    private static void Shown()
    {
        if (_shut is not { } s) return; _shut = null; try { s.Panel.style.visibility = StyleKeyword.Null; if (s.Panel.style.opacity is { keyword: StyleKeyword.Undefined, value: 0f }) s.Panel.style.opacity = StyleKeyword.Null; } catch { }
    }
    private static void Left()
    {
        if (_going is not { } g) return; _going = null;
        try { g.View?.Dispose(); } catch { }
        try { g.Behind?.RemoveFromHierarchy(); } catch { }
        try { g.Host.RemoveFromHierarchy(); } catch { }
    }

    // In every frame, a beat or not (Probe.Moves)
    private static void Goes()
    {
        if (_going is not { } g) return; g.Frames++;
        if (g.From < 0) { if (!AwayRule.Goes(g.Window, Fade.Waits, g.Frames, Time.realtimeSinceStartup - g.At)) return; g.From = Beat.Clock; if (!Fade.Enabled) { Left(); return; } }
        float a = AwayRule.Seen(Beat.Clock - g.From, Display.Pace); g.Host.style.opacity = a; if (g.Behind != null) g.Behind.style.opacity = a;
    }
}
