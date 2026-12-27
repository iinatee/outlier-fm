using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.42 (Nathan 27 Dec 2026, on 0.42.0: "Clicking the fixture listed should take you to that fixture under fixture schedule."): a match pressed on Home opens FM's
// Fixture Schedule with that match chosen in its list, so its card, report and earlier meetings stand beside it, as after a click on its row.
//  * The row is found by the day: a team plays once a day. FM's list is of the season; a match of another one isn't in it, and the page stays as FM opens it.
//  * FM chooses the next match itself once it knows which that is, and may do so after us: ours is put back until the page has stood for a moment.
//  * The page isn't covered with its picture this time, which would show the match chosen before: what was on the screen stays until the row is chosen (PagePicture.Kept, Next).
internal static class FixtureOpen
{
    internal const string Name = "CalendarToolFixturesTab";
    private const float ToOpen = 3f, ToFind = 2.5f, Covered = 1f, Stand = 0.6f, Fills = 0.12f; private const int Above = 3;      // FM shows the next match under three others

    private static int _day; private static float _from, _openedAt, _choseAt, _look; private static int _notes, _puts, _view = -1, _asked;
    private static VisualElement _page; private static ClubAsk _a; private static string[] _days;

    private static void Note(string s) { if (_notes++ < 30) Out.Line("fixtureopen: " + s); }

    // day: ClubRead.DayNumber. Said before the page is asked for
    internal static bool Go(int day)
    {
        End(); if (day > 0) { _day = day; _from = Time.realtimeSinceStartup; }
        bool went = Rail.Press("OlrFixturesButton"); if (!went) End();
        return went;
    }
    // Its picture would be of another match
    internal static bool Afresh => _day > 0 && _choseAt <= 0f;
    // The page that is left stays for so long
    internal static bool Waits(VisualElement page, float now) => _day > 0 && _page != null && page?.name == Name && now - _openedAt < Covered && (_choseAt <= 0f || now - _choseAt < Fills);

    // Fade, for every page FM opens
    internal static void Opened(VisualElement page)
    {
        if (_day == 0 || _page != null || page?.name != Name) return;
        _page = page; _openedAt = Time.realtimeSinceStartup;
    }

    internal static void NewSave() => End();
    private static void End() { _a?.End(); _a = null; _page = null; _days = null; _day = _puts = _asked = 0; _view = -1; _openedAt = _choseAt = _look = 0f; }

    internal static void Tick(float now)
    {
        if (_day == 0) return;
        try
        {
            if (_page == null) { if (now - _from > ToOpen) { Note("the Fixture Schedule didn't open"); End(); } return; }
            if (_page.panel == null) { End(); return; }
            _a?.Pump(Idle.ForPage());
            // whatever is pressed or scrolled from here on is what is wanted
            if (_choseAt > 0f && UnityEngine.InputSystem.Mouse.current is { } m && (m.leftButton.wasPressedThisFrame || m.scroll.ReadValue().y != 0f)) { End(); return; }
            if (_choseAt <= 0f && now - _openedAt > ToFind) { Note($"no match on {_day} in FM's list ({_asked} rows, {_days?.Count(d => d != null) ?? 0} with a day)"); End(); return; }
            if (now < _look) return; _look = now + 0.03f;
            if (_page.Q("FixturesTable", (string)null)?.TryCast<StreamedTable>() is not { } t || t.ListElement is not { } list) return;
            if (_view < 0 || t.ViewIndexOfSourceIndex(_at) != _view) { _view = -1; if (!Find(t)) return; }
            if (list.SelectionInternal is not { } chosen) return;
            if (!(chosen.Count == 1 && chosen.Contains(_view)))
            {
                list.SetSelection(_view); list.ScrollTo(Math.Max(0, _view - Above)); _puts++;
                if (_choseAt <= 0f) _choseAt = now;
            }
            else if (_choseAt <= 0f) { _choseAt = now; list.ScrollTo(Math.Max(0, _view - Above)); }
            if (now - _choseAt < Stand && _puts < 12) return;
            list.EnsureRowVisible(_view);
            Note($"the match on {_day} is row {_view + 1} of {_asked}, chosen {(_choseAt - _openedAt) * 1000:0} ms after the page opened{(_puts > 1 ? $", {_puts} times: FM chose another after it" : _puts == 0 ? ": FM had it already" : "")}");
            End();
        }
        catch (Exception e) { Note("left as FM has it: " + Hover.FirstLine(e.Message)); End(); }
    }

    private static int _at;
    private static bool Find(StreamedTable t)
    {
        if (t.SourceData?.TryCast<Il2CppSystem.Collections.IList>() is not { } from) return false;
        int n = Fm.N(from); if (n == 0) return false;
        if (_days == null || _asked != n)
        {
            // each row by what FM gives of it. The list may come a second time
            _a?.End(); _a = new ClubAsk("fixtureopen") { At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null) }; _asked = n; var days = _days = new string[n];
            for (int i = 0; i < n; i++) { int k = i; if (Fm.AsTyped(from[k]) is { } row) _a.Ask(row, "Fixture.FixtureDate", v => { if (ClubRead.Day(ClubAsk.Str(v)) is { Length: > 0 } d) days[k] = d; }); }
            _a.Pump(Idle.ForPage()); return false;
        }
        int at = HomePlan.RowOn(_days, _day); if (at < 0) return false;
        int view = t.ViewIndexOfSourceIndex(at); if (view < 0) return false;
        _at = at; _view = view; return true;
    }
}
