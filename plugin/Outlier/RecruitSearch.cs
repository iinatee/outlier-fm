using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.RecruitPlan;

namespace Outlier;

// The data list and FM's own filters above it (owner 23 Dec 2026, on 0.13: "it handles the built in filters weirdly", "I'm not
// sure they're functional"). FM's page stays bound behind the list: its table holds the players its filters find, and its Clear
// button can be pressed while a filter is set. Both are looked at here; what follows from them is in FmSearch. The players are
// told by FM's number of them, which asks FM nothing (by their names it took 6 seconds for 10,000).
internal static partial class RecruitData
{
    private static readonly FmSearch Fms = new();
    private static SIEnabled _clear;                                    // round FM's Clear button
    private static Il2CppSystem.Collections.IList _reads;               // the list being read, from _next on
    private static int _readN, _readMark, _next;
    private static HashSet<int> _nos;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> SortHandles = new();
    private static float _askedAt, _busyAt = -1f, _pressedAt = -100f;
    private static bool _saidBusy;
    private static double[] _worth;                                     // what twenty players down FM's list are worth, as FM answers
    private static int _worthIn;
    private static float _worthAt;
    private static string _least = "", _dearest = "";                   // what the last of them is worth, once it is by value
    // FM's own number for its column "Transfer Value" (PlayerTableFactory: m_sortBindingPlugin of transfer-value)
    private const uint ByValue = 0x49356956;
    private const float NoAnswer = 8f, ValueWait = 2f, ReadMs = 3f;

    // FM's number of a player, -1 for anything else
    internal static int NoOf(Il2CppSystem.Object item)
    {
        try
        {
            var r = item?.TryCast<FM.UI.DatabaseRecordReference>() ?? item?.TryCast<TypedValue>()?.Get()?.TryCast<FM.UI.DatabaseRecordReference>();
            return r != null && r.Type == FM.UI.DatabaseTableType.Person ? r.Index : -1;
        }
        catch { return -1; }
    }

    private static int MarkOf(Il2CppSystem.Collections.IList l, int n) => FmSearch.Mark(n, i => NoOf(l[i]));

    // FM's table with the most players, and its list
    private static (StreamedListView Table, Il2CppSystem.Collections.IList Rows, int N) FmList()
    {
        StreamedListView table = null;
        Il2CppSystem.Collections.IList rows = null;
        int n = 0;
        foreach (var l in Lists)
        {
            Il2CppSystem.Collections.IList r = null;
            try { r = l.SourceData; if (r != null && SearchGroups.Whole(r) is { } whole && Fm.N(whole) >= FmSearch.Most) r = whole; } catch { }      // what FM cut short stays known as that
            if (r != null && Fm.N(r) >= n) { table = l; rows = r; n = Fm.N(r); }
        }
        return (table, rows, n);
    }

    // The switch is turned to the data list: FM's page has stood for a while, so what it says now holds
    private static void FiltersNow(float now)
    {
        if (!_listKnown) return;
        var (_, rows, n) = FmList();
        Filters_(rows, n, now, true);
    }

    // With the looks at the page, while the data list is up
    private static void Filters_(Il2CppSystem.Collections.IList rows, int n, float now, bool stood = false)
    {
        if (rows == null) return;
        if (Expand.LastClickAt > _pressedAt) { _pressedAt = Expand.LastClickAt; Fms.Pressed(); }
        bool set = false;
        try { set = _clear != null && _clear.Value; } catch { }
        var was = Fms.State;
        int mark = MarkOf(rows, n);
        if (Fms.Look(set, mark, n, now, stood) == FmSearch.Do.Read) Begin(rows, n, mark, now);
        if (Fms.State == FmSearch.Is.Off && was != FmSearch.Is.Off) { Log("FM's filters cleared: every player again"); _dirty = true; }
        if (Fms.Settling) _look = Math.Min(_look, now + 0.1f);
    }

    private static void Begin(Il2CppSystem.Collections.IList rows, int n, int mark, float now)
    {
        _reads = rows; _readN = n; _readMark = mark; _next = 0; _nos = new HashSet<int>();
        if (_busyAt < 0) _busyAt = now;
        Reading(now);           // a short list is there with this frame
    }

    // Each frame: the rest of a list, some milliseconds of it; FM's answer to the order by value; what takes long is said
    private static void Reading(float now)
    {
        if (_worth != null && (_worthIn == _worth.Length || now - _worthAt > ValueWait)) Judged(now);
        if (_reads == null && Fms.Sorting)
        {
            var (_, rows, n) = FmList();
            if (rows != null) Came(rows);
            if (_reads == null && now - _askedAt > NoAnswer) { Fms.Late(); Fm.Release(SortHandles); Said("FM gave no list by value"); }
        }
        if (_reads != null)
        {
            long until = Idle.ForPage(ReadMs);
            while (_next < _readN)
            {
                if (NoOf(_reads[_next++]) is >= 0 and var no) _nos.Add(no);
                if ((_next & 15) == 0 && Stopwatch.GetTimestamp() >= until) break;
            }
            if (_next >= _readN) AllRead(now);
        }
        if (!Fms.Busy) { if (_saidBusy) _dirty = true; _busyAt = -1f; _saidBusy = false; }
        else if (!_saidBusy && _busyAt >= 0 && now - _busyAt > 0.6f) _saidBusy = _dirty = true;
    }

    private static void AllRead(float now)
    {
        var rows = _reads;
        _reads = null;
        // FM wrote over the list as it was read: the one there now is looked at anew
        if (Fm.N(rows) != _readN || MarkOf(rows, _readN) != _readMark) { Fms.Gone(); return; }
        if (_nos.Count < 0.9f * _readN) { Fms.Unread(_readMark); Fm.Release(SortHandles); Said($"only {_nos.Count} of {_readN} rows are players"); return; }
        bool sorting = Fms.Sorting;
        switch (Fms.Took(_readMark, _nos, _readN))
        {
            case FmSearch.Do.Sort: ByValue_(now); return;
            case FmSearch.Do.Check: Worth(rows, _readN, now); return;
        }
        if (!Fms.Sorting) Fm.Release(SortHandles);
        Said($"{_readN} players in FM's list" + (sorting && Fms.State == FmSearch.Is.TooMany ? ", by value the same ones" : ""));
    }

    // FM's own table asks its game for the order by value, as a click on that heading does. The list comes, the table asks for the
    // user's order again by itself (StreamedTable.SetList), and that list comes after it: so each list is looked at as it arrives.
    private static void ByValue_(float now)
    {
        _askedAt = now; _dearest = "";
        var (table, rows, n) = FmList();
        if (table == null) { Fms.Late(); return; }
        var scope = Fm.Scope(table, out string found, "personsearch");
        if (scope.IsValid()) SortHandles.Add(Fm.Within(scope, "personsearch.PersonList", v => { if (Fm.AsList(v) is { } l) Came(l); }));
        bool asked = table.SetSortingBinding(0, ByValue, false);
        if (!asked) { Fms.Already(); Worth(rows, n, now); }
        Said($"{FmSearch.Most} players and more: {(asked ? "asked for" : "is")} by value (scope: {found}; {Page()})");
    }

    private static void Came(Il2CppSystem.Collections.IList l)
    {
        if (_reads != null || !Fms.Sorting) return;
        int n = Fm.N(l);
        if (n == 0) return;
        int mark = MarkOf(l, n);
        if (Fms.Wants(mark)) { _reads = l; _readN = n; _readMark = mark; _next = 0; _nos = new HashSet<int>(); }
    }

    // The list that came for the one by value: what twenty players down it are worth tells whether it is
    private static void Worth(Il2CppSystem.Collections.IList rows, int n, float now)
    {
        Fm.Release(SortHandles);
        var worth = _worth = Enumerable.Repeat(double.NaN, 20).ToArray();
        _worthIn = 0; _worthAt = now; _least = "";
        for (int i = 0; i < worth.Length; i++)
        {
            int at = i;
            bool said = false;
            if (Fm.AsTyped(rows[(int)((long)i * (n - 1) / (worth.Length - 1))]) is not { } p) { _worthIn++; continue; }
            SortHandles.Add(Fm.Request(p, "TransferValueRange.TransferValueRangeString", v =>
            {
                if (said || worth != _worth) return;
                said = true; _worthIn++;
                string s = Fm.Text(v?.AsString() ?? "").Trim();
                worth[at] = Money(s);
                if (at == worth.Length - 1 && !double.IsNaN(worth[at])) _least = s.Replace(" - ", " \u2013 ");
            }));
        }
    }

    private static void Judged(float now)
    {
        var worth = _worth;
        _worth = null;
        Fm.Release(SortHandles);
        bool down = FmSearch.GoesDown(worth);
        Fms.Checked(down);
        if (down) _dearest = _least;
        Said($"FM's list {now - _askedAt:0.0} s after it was asked for by value goes {(down ? "down" : "in another order")}, in millions: {string.Join(" ", worth.Select(w => double.IsNaN(w) ? "?" : (w / 1e6).ToString("0.##", Sheet.Inv)))}");
    }

    private static int _logged;
    private static void Log(string s) { if (_logged++ < 60) Out.Line("recruitdata: " + s); }

    private static void Said(string what)
    {
        _dirty = true;
        F.Only = Fms.Now;
        int all = 0, stay = 0;
        foreach (var w in RecruitStore.Listed()) { all++; if (Fms.Now?.Contains(w.No) != false) stay++; }
        Log($"FM's filters: {what}; {Fms.State}{(Fms.Paused ? ", turned off here" : "")}: {stay} of {all} players stay");
    }

    // What FM's page says of its search, for the log: its count, and what of it the data list hides
    private static string Page()
    {
        string s = "";
        try { s += "FM counts " + (_root.Q("numbers-text", (string)null)?.TryCast<TextElement>()?.text ?? "?"); } catch { }
        try { s += ", interest " + (_root.Q("search-player-interest-button", (string)null)?.Q("secondary-text", (string)null)?.TryCast<TextElement>()?.text ?? "?"); } catch { }
        return s + (ScoutedOnly() ? ", scouted players only" : "");
    }

    // "Scouted players only" above FM's table: out of sight here, and yet it counts
    private static bool ScoutedOnly()
    {
        try { return _root?.Q("scoutedonlyvisible", (string)null)?.Q("inputs-switch-toggle-large-default", (string)null)?.TryCast<SICheckBox>()?.value == true; }
        catch { return false; }
    }

    // The page is left, or FM's table is shown again: what was under way ends, what stood stands
    private static void Stop()
    {
        Fm.Release(SortHandles);
        _reads = null; _worth = null; _busyAt = -1f; _saidBusy = false;
        Fms.Stop();
    }

    private static Tip.Info FilterTip()
    {
        string note = Fms.Tip;
        if (Fms.State == FmSearch.Is.Dearest && _dearest != "") note += $" The cheapest of them is worth {_dearest}.";
        if (Fms.State is FmSearch.Is.On or FmSearch.Is.Dearest && ScoutedOnly()) note += " \u201cScouted players only\u201d is on in FM's Player Database, and it counts here too.";
        return new Tip.Info { Title = "FM's own filters", Accent = Mark, Note = note };
    }
}
