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
    private sealed class Going { public VisualElement Host, Behind; public ClubView View; public bool Window; public float At; public int Frames; public double From = -1; }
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
            if (Coming && !p.Took) return;
            bool whole = p.Room && !p.Window; if (whole && !PagePicture.Parts(p.Meet == null)) return;
            Note($"{Name(p)}: leaves, {(whole ? "as a picture until the page under it is there" : p.Window ? "over the page under it" : "once the next page is there")}");
            if (!whole) Lift(p, now); p.Away = true;
            _shut = (p.Panel, now); if (p.Room) p.Panel.style.visibility = Visibility.Hidden; if (whole) p.Panel.style.opacity = 0f;
            if (!whole) p.Host = p.Behind = null;
            SI.Bindable.PanelManager.UnblockAllInput(fm);      // FM keeps every click back until it is off (as PageStay.Free)
            Beat.Wake();
        }
        catch (Exception e) { Note("leaving: " + Hover.FirstLine(e.Message)); Shown(); }
    }

    // It is over: the button in the middle that leaves comes once what came of it can have been read. After a press on it FM goes, or its next way out is taken
    private static void Ends(Page p, Reading r, float now)
    {
        var f = r.F; if (!f.Done) { if (f.Question != "") p.DoneAt = -1; } else if (p.DoneAt < 0 && p.Shown) p.DoneAt = now;
        bool leave = f.Done && p.DoneAt >= 0 && now - p.DoneAt >= AwayRule.Reads; if (leave != f.Leave) { f.Leave = leave; if (leave || !f.Done) p.Light = true; }
        if (p.LeaveAt >= 0 && now - p.LeaveAt > AwayRule.Tries && p.Do == null) LeaveBy(p, r);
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
        Left(); if (p.Behind is { } b) { b.RemoveFromHierarchy(); Behind(b, 0, 0, root); root.hierarchy.Add(b); }
        Raise(p.Host, root, at.x - all.x, at.y - all.y, at.width, at.height); _going = new Going { Host = p.Host, Behind = p.Behind, View = p.View, Window = p.Window, At = now }; p.View = null; Through(p.Host);
    }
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
        try { _going = new Going { Host = w.Host, Behind = w.Behind, View = w.View, Window = true, At = Time.realtimeSinceStartup }; Through(w.Host); Beat.Wake(); } catch { Left(); }
    }

    // Once a beat: FM's panel is as FM had it once it is off, or where FM leaves it on the screen after all
    private static void Away(float now)
    {
        if (_shut is { } s && (s.Panel.panel == null || now - s.At > AwayRule.Late)) { if (s.Panel.panel != null) { Note("FM left its panel where it was: shown again"); if (_p is { } p && p.Panel.Pointer == s.Panel.Pointer && p.Away) { Shown(); Leave("not closed"); } } Shown(); }
        if (_going is { From: >= 0 } g && AwayRule.Seen(Beat.Clock - g.From, Display.Pace) <= 0) Left();
    }
    private static void Shown()
    {
        if (_shut is not { } s) return; _shut = null; try { s.Panel.style.visibility = StyleKeyword.Null; if (s.Panel.style.opacity is { keyword: StyleKeyword.Undefined, value: 0f }) s.Panel.style.opacity = StyleKeyword.Null; } catch { }
    }
    private static void Left()
    {
        if (_going is not { } g) return; _going = null;
        try { g.View?.Dispose(); } catch { }
        try { g.Behind?.RemoveFromHierarchy(); g.Host.RemoveFromHierarchy(); } catch { }
    }

    // In every frame
    private static void Goes()
    {
        if (_going is not { } g) return; g.Frames++;
        if (g.From < 0) { if (!AwayRule.Goes(g.Window, Fade.Waits, g.Frames, Time.realtimeSinceStartup - g.At)) return; g.From = Beat.Clock; if (!Fade.Enabled) { Left(); return; } }
        float a = AwayRule.Seen(Beat.Clock - g.From, Display.Pace); g.Host.style.opacity = a; if (g.Behind != null) g.Behind.style.opacity = a;
    }
}
