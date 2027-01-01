using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The timeline's columns by a right click (OwnCols.OfContracts), and its order by a press on a heading. Without a choice of its own the five seasons share the room as before
internal static partial class Contracts
{
    private static readonly ColumnHost Cols = new(OwnCols.OfContracts, "contracts", () => RowW, () => _again = true);
    private static readonly ColumnRead Extra = new();
    private static object _extraOf = new(); private static ClubAsk.Place _extraAt; private static int _extraSeen = -1; private static bool _again; private static string _sort = ""; private static bool _back; private static float _drawnW;
    private static List<ColAt> _at = new();
    private static float RowW => (_list?.layout.width ?? float.NaN) - 16;
    private static bool Ready => !Cols.Own || RowW > 300;

    // Widths of 0: the seasons, which share what the others leave (Cell)
    private static List<ColAt> Placed()
    {
        _drawnW = RowW; if (Cols.Own) return OwnCols.Placed(Cols.Shown, RowW); float x = 0; var o = new List<ColAt>();
        foreach (var c in Cols.Shown) { float w = c.Key switch { "name" => NameW, "age" => AgeW, "expires" => EndsW, "share" => ShareW, _ => 0 }; o.Add(new(c, x, w)); x += w; } return o;
    }

    private static string Id(P p) => p.No;
    private static ColVal Val(P p, string key)
    {
        var d = p.D; ColVal N(double v) => double.IsNaN(v) ? new() : new() { Num = v, Text = "." };
        switch (key)
        {
            case "name": return new() { Text = d.Name }; case "age": return N(d.Age); case "seasons": case "share": return N(d.Shown[0]); case "expires": return N(d.EndYear > 0 ? WageDay(d.Ends) : double.NaN);
            default: return Extra.Of(Id(p), key);
        }
    }
    private static double WageDay(string s) { var (y, m, d) = WageTable.Day(s); return y > 0 ? y * 372 + m * 31 + d : double.NaN; }
    private static void Order_()
    {
        if (_sort == "" || !_at.Exists(c => c.C.Key == _sort)) { _sort = ""; return; }
        bool low = _sort is "age" or "expires" || _at.Find(c => c.C.Key == _sort).C.Low; _order = OwnCols.Sorted(_order, p => Val(p, _sort), low, _back);
    }
    private static void Sort(string key) { if (_sort == key) { if (_back) { _sort = ""; _back = false; } else _back = true; } else { _sort = key; _back = false; } _again = true; }

    private static string At(Vector2 p)
    {
        if (_list == null || _view == null || _res == null) return null; var h = _head.worldBound; var v = _view.worldBound; bool head = h.Contains(p); if (!head && !v.Contains(p)) return null;
        float x = (head ? _head.WorldToLocal(p).x : _list.WorldToLocal(p).x) - 8, y = _list.WorldToLocal(p).y; if (!head && y >= RowH * (_order?.Count ?? 0)) return null;
        string key; if (Cols.Own) key = OwnCols.At(_at, x); else { float ends = NameW + AgeW + EndsW, room = RowW; key = x < NameW ? "name" : x < NameW + AgeW ? "age" : x < ends ? "expires" : x >= room - ShareW ? "share" : "seasons"; }
        return !head && key == "name" ? null : key;
    }

    private static void ColsTick(float now, bool look)
    {
        Cols.Tick(); if (_res == null || _order == null) return;
        var cols = Cols.Own ? _at.Where(c => OwnCols.Asked(c.C)).Select(c => c.C).ToList() : null; if (cols == null || cols.Count == 0) { if (Extra.Busy) Extra.End(); }
        else if (look || Extra.Busy) Extra.Want(Rows.Where(p => p.D.Name != "").Select(p => (Id(p), p.D.Name, p.Src)).ToList(), _extraOf, cols, _extraAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
        if (ToBuild.Count > 0 || _again || _extraSeen == Extra.Version) return;
        if (_at.Exists(c => c.C.Key == _sort && OwnCols.Asked(c.C))) { _extraSeen = Extra.Version; _again = true; return; }
        long until = Idle.ForPage(3);
        foreach (var p in _order)
        {
            if (p.El == null || p.Said == ColumnHost.Says(Extra, Id(p), _at)) continue; if (System.Diagnostics.Stopwatch.GetTimestamp() > until) return;      // the rest on the next frame
            int at = _list.IndexOf(p.El); if (at < 0) continue; p.El.RemoveFromHierarchy(); DrawRow(p); p.El.RemoveFromHierarchy(); _list.Insert(at, p.El);
        }
        _extraSeen = Extra.Version;
    }
}
