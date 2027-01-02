using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The columns of a squad status's players by a right click (OwnCols.OfWages), one choice for all of them, and their order by a press on a heading. Without a choice the name has what the others leave
internal static partial class FinanceWages
{
    private static readonly ColumnHost Cols = new(OwnCols.OfWages, "financewages", () => LeftW, () => _redraw = true);
    private static readonly ColumnRead Extra = new(); private static readonly List<object> ColKeep = new();
    private static object _extraOf = new(); private static ClubAsk.Place _extraAt; private static int _extraSeen = -1; private static string _sort = ""; private static bool _back; private static float _drawnW;
    private static List<ColAt> _people; private static List<PP> _men; private static VisualElement _holder, _heads; private static Action<PP> _make;
    private static float LeftW => _left?.layout.width ?? float.NaN;

    private static List<ColAt> PlacedPeople(bool adv)
    {
        ColumnSets.Lacks[OwnCols.OfWages.Id] = k => k == "advised" && !adv;
        ColumnStore.Book.Comes(OwnCols.OfWages, OwnCols.OfWages.Standard.Where(k => adv || k != "advised").ToList()); _drawnW = LeftW;
        if (Cols.Own && _drawnW > 300) return OwnCols.Placed(Cols.Shown, _drawnW); float x = 0; var o = new List<ColAt>();
        foreach (var c in Cols.Shown) { float w = c.Key == "name" ? 0 : c.Want; o.Add(new(c, x, w)); x += w; } return o;
    }

    private static void PeopleHead(VisualElement head)
    {
        Cols.Button(head, Keep); var h = _heads = Row(_left); h.style.height = HeadH; h.style.alignItems = Align.FlexEnd; h.style.flexShrink = 0; h.style.borderBottomWidth = 1; h.style.borderBottomColor = Line;
        foreach (var (c, _, w) in _people)
        {
            const bool right = true; var cell = Cell(h, w, right); cell.style.justifyContent = Justify.Center; cell.style.alignItems = Align.FlexEnd; cell.style.paddingBottom = 6; cell.pickingMode = PickingMode.Position;
            var l = ColLbl(cell, c.Key == "wage" && !OwnCols.Asked(c) && Per != "" ? "Basic " + Per : c.Heading); l.style.unityTextAlign = TextAnchor.LowerCenter; string key = c.Key;
            if (_sort == key) { l.style.color = White; l.style.unityFontStyleAndWeight = FontStyle.Bold; }
            ColumnDrag.Ground(cell, _sort == key); Cols.Acts[key] = () => { if (_sort != key) { _sort = key; _back = false; } else if (_back) { _sort = ""; _back = false; } else _back = true; _redraw = true; };
            { var of = c; Tip.Add(cell, (_, __) => ColumnHost.Told(of, of.Key == "name", Calm)); }
        }
    }

    private static ColVal Val(PP p, string key, double total)
    {
        ColVal N(double v) => double.IsNaN(v) ? new() : new() { Num = v, Text = "." }; ColVal S(string s) => new() { Text = s }; var d = p.Pay;
        return key switch
        {
            "name" => S(d.Name), "position" => S(PosOf(p)), "age" => N(p.Age), "playing" => S(d.Type), "wage" or "part" => N(d.Wage), "advised" => N(WageTable.OfAdvised(d.Wage, AdvisedFor(d.Type))),
            "expires" or "left" => WageTable.Day(p.Ends) is { Year: > 0 } e ? N(e.Year * 372 + e.Month * 31 + e.Day) : new(), _ => Extra.Of(p.No, key),
        };
    }
    private static List<PP> InOrder(List<PP> list, double total)
    {
        if (_sort == "" || _people.Find(c => c.C.Key == _sort) is not { C: not null } by) return list;
        return OwnCols.Sorted(list, p => Val(p, _sort, total), _sort is "age" or "expires" or "left" || by.C.Low, _back);
    }
    private static string SaysOf(PP p) => _people == null ? "" : ColumnHost.Says(Extra, p.No, _people);

    private static string At(Vector2 p)
    {
        if (_sel < 0 || _people == null || _heads?.panel == null || _leftView == null || !_leftView.worldBound.Contains(p)) return null;
        bool head = _heads.worldBound.Contains(p); if (!head && !(_holder?.panel != null && _holder.worldBound.Contains(p))) return null;
        float x = _heads.WorldToLocal(p).x; string key = ""; for (int i = 0; i < _heads.childCount && i < _people.Count; i++) { var b = _heads[i].layout; if (x >= b.xMin && x < b.xMax) key = _people[i].C.Key; }
        return !head && key == "name" ? null : key;
    }

    private static void PeopleCols(float now)
    {
        if (_body == null) return; if (_sel < 0 && Cols.Open) Cols.Close(); Cols.Tick(); if (_people == null || _men == null || _sel < 0) { if (Extra.Busy) Extra.End(); return; }
        if (Cols.Own && !(Math.Abs(LeftW - _drawnW) <= 2) && LeftW > 300) { _redraw = true; return; }
        var cols = _people.Where(c => OwnCols.Asked(c.C)).Select(c => c.C).ToList(); if (cols.Count == 0) { if (Extra.Busy) Extra.End(); return; }
        Extra.Want(_men.Select(p => (p.No, p.Pay.Name, p.Src)).ToList(), _extraOf, cols, _extraAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
        if (ToDraw.Count > 0 || _extraSeen == Extra.Version) return; if (_people.Exists(c => c.C.Key == _sort && OwnCols.Asked(c.C))) { _extraSeen = Extra.Version; _redraw = true; return; }
        long until = Idle.ForPage(3);
        foreach (var p in _men)
        {
            if (p.El?.panel == null || p.Said == SaysOf(p)) continue; if (System.Diagnostics.Stopwatch.GetTimestamp() > until) return;
            int at = _holder.IndexOf(p.El); if (at < 0) continue; p.El.RemoveFromHierarchy(); _make(p); p.El.RemoveFromHierarchy(); _holder.Insert(at, p.El);
        }
        _extraSeen = Extra.Version;
    }
    private static void ColsDrop() { Cols.Close(); Cols.Over(null); ColKeep.Clear(); Extra.End(); _people = null; _men = null; _holder = _heads = null; _make = null; _extraSeen = -1; }
}
