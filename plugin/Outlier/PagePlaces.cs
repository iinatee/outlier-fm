using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.55.0 (owner 1 Jan 2027, of Back from a player's page to Individual Training: "Works, but it should bring you back to the same place in the list - outlier screens should do this
// throughout."): every list of a page that comes again stands where it was left, Outlier's own and FM's, by Back, by the list on the left, by a tab or by a link.
//
// To 0.55.0 that was done only where there was a picture of the page, and with what the picture had: from before the last scrolling, where a tooltip lay over the page as its row was pressed; not
// for a page of which it can't be told what it is about; and once, so that a list that was made again as more of it was read stood at its beginning after all.
//  * How a page is left is noted as FM is asked for the next one, whatever lies over it: under FM's number for that visit, which Back keeps, and under what the page is about.
//    Where nobody is asked, for a name on a page is a link and FM opens what it leads to itself, as FM begins on the next one (PagePicture.Begins, after 0.56.0).
//  * The page that comes is put back before it is seen (PagePicture waits for it, 0.6 s at most) and looked after for some seconds, until somebody scrolls or presses something (PagePlacesRule).
//  * A page that is opened for something in it, a player or a match, goes there (Elsewhere).
// A list of Outlier's has to be a ScrollView with a name that is the same at each visit; then nothing else is needed. [Views] ListPlaces. Log: "places:".
internal static class PagePlaces
{
    private const string Part = "places"; private const int Most = 200;
    private sealed class Left { public PageLeft Of; public int Day; public string Page; }
    private sealed class Visit { public VisualElement Page; public Left Was; public PagePlacesRule Rule; public bool Tabs, Said; public float From, Look; }

    private static readonly Dictionary<uint, Left> ByNumber = new(); private static readonly Dictionary<string, Left> ByKey = new();
    private static Visit _v; private static bool _touched; private static string _else = ""; private static float _elseAt = -100f; private static int _notes, _faults;

    internal static bool On => _faults < 4 && Settings.On("ListPlaces") && !Settings.PartOff(Part);
    private static void Note(string s) { if (_notes++ < 160) Out.Line($"{Part}: {s}"); }

    // PagePicture: FM is asked for another page while this one is on the screen
    internal static PageLeft Leaves(VisualElement page, string key, uint number)
    {
        if (!On || page == null || key == null && number == 0) return null;
        try
        {
            // one that is only just coming says nothing yet
            if (_v is { } v && v.Page.Pointer == page.Pointer && !v.Rule.Through) return null;
            var l = new Left { Of = PageLeft.Of(page), Day = PagePicture.Day, Page = page.name ?? "" };
            if (ByNumber.Count > Most) ByNumber.Clear(); if (ByKey.Count > Most) ByKey.Clear();
            if (number != 0) ByNumber[number] = l; if (key != null) ByKey[key] = l;
            if (l.Of.Scrolled) Note($"#{l.Page} is left: {l.Of.Said}");
            return l.Of;
        }
        catch (Exception x) { Fail(x); return null; }
    }

    // And FM has made one. key: what it is about, null: that can't be told; the lists are Back's alone then, and its tab stays FM's
    internal static void Came(VisualElement page, string key, uint number)
    {
        _v = null; _touched = false;
        if (!On || page == null) return;
        float now = Time.realtimeSinceStartup; string name = page.name ?? "";
        if (now - _elseAt < 3f && _else == name || name == FixtureOpen.Name && FixtureOpen.Afresh) return;
        // (the Data Hub's tab has to be asked for before the page is made: PagePicture does, or Back)
        if (Of(key, number, out bool back) is { Of.Any: true } was && (back || !was.Of.OnHub || PagePicture.Shows)) _v = new Visit { Page = page, Was = was, Rule = new PagePlacesRule(now), Tabs = key != null, From = now };
    }

    private static Left Of(string key, uint number, out bool back)
    {
        back = number != 0 && ByNumber.TryGetValue(number, out _);
        var l = back ? ByNumber[number] : key != null && ByKey.TryGetValue(key, out var k) ? k : null;
        return l != null && PagePlacesRule.Holds(l.Page, l.Day, PagePicture.Day, back) ? l : null;
    }

    // For a page of Outlier's that would go to the one who is chosen otherwise: is it known how this page was left? back: FM goes back to that very visit
    internal static bool Knows(VisualElement page, out bool back)
    {
        back = false; if (!On || page == null) return false;
        try { var (key, number) = PagePicture.About(page); return Of(key, number, out back) != null; } catch (Exception x) { Fail(x); return false; }
    }

    // ClubView: how far this list of the page that is coming is to be scrolled, so that its rows are made as far as that from the start
    internal static float Ahead(string list) => _v is { } v && !v.Rule.Through && On ? v.Was.Of.At(list) : 0f;

    // The lists of the page on the screen are still looked after, and nobody has scrolled yet: whoever else moves one waits
    internal static bool Minds => _v != null && !_touched;

    // This page goes to something in it
    internal static void Elsewhere(VisualElement page) { _else = page?.name ?? ""; _elseAt = Time.realtimeSinceStartup; if (_v != null && _v.Page.name == _else) _v = null; }

    // PagePicture: may this page be seen, as far as its lists go?
    internal static bool Through(VisualElement page) => _v is not { } v || page == null || v.Page.Pointer != page.Pointer || v.Rule.Through;

    // It stands as it was left, for the log
    internal static bool Put(VisualElement page) => _v is not { } v || page == null || v.Page.Pointer != page.Pointer || v.Rule.All;

    // In every frame: whoever scrolls or presses something has the page
    internal static void Frame()
    {
        if (_v is not { Rule.Through: true } || _touched) return;
        try
        {
            var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current;
            _touched = m != null && (m.scroll.ReadValue().y != 0f || m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed) || k != null && k.anyKey.isPressed;
        }
        catch { _touched = true; }
    }

    public static void Tick(float now)
    {
        if (_v is not { } v) return;
        try
        {
            if (v.Page.panel == null && now - v.From > 1f || MatchMode.Live) { _v = null; return; }
            if (v.Page.panel == null || now < v.Look) return;
            v.Look = now + (v.Rule.Through ? 0.1f : 0.02f);
            v.Rule.Look(now, Fade.There(v.Page), _touched, () => v.Tabs && v.Was.Of.PutTab(v.Page), () => v.Was.Of.TabThere && v.Was.Of.PutLists(v.Page, v.Rule.Through));
            if (v.Rule.Through && !v.Said) { v.Said = true; Note($"#{v.Was.Page}: {v.Was.Of.Said}, {(v.Rule.All ? "put back" : "not all of it there yet")} {(now - v.From) * 1000:0} ms after FM opened it"); }
            if (v.Rule.Over) _v = null;
        }
        catch (Exception x) { Fail(x); }
    }

    public static void NewSave() { ByNumber.Clear(); ByKey.Clear(); _v = null; _else = ""; _elseAt = -100f; }

    private static void Fail(Exception x) { _v = null; if (_faults++ < 4) Out.Line($"{Part}: {(_faults > 3 ? "off for this session" : "a fault")}: {Hover.FirstLine(x.Message)}"); }
}
