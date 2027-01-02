using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.RecruitPlan;
using Column = Outlier.RecruitPlan.Column;

namespace Outlier;

// The data list's columns by a right click (DataCols says which there are): the menu over the page, and what FM is asked for besides
internal static partial class RecruitData
{
    private static readonly ColPick Pick = new();
    private static readonly ColumnRead Extra = new();
    private static VisualElement _colHost; private static ClubView _colView; private static readonly List<object> ColKeep = new();
    private static object _extraOf = new(); private static ClubAsk.Place _extraAt; private static int _extraOfVer = -1, _extraSeen = -1; private static float _restAt; private static Who _firstRow;

    private static bool Alone => ColumnStore.Book.Alone(DataCols.OfData);
    private static float ListW => TableW - 2 - 2 * Pad - RowPad - Gutter;
    private static List<Column> Chosen()
    {
        var book = ColumnStore.Book; if (book.Own(DataCols.OfData)) return DataCols.Columns(book.Shown(DataCols.OfData), ListW);
        var l = Columns(ListW, Shown); book.Comes(DataCols.OfData, l.Select(DataCols.Key).ToList()); return l;
    }

    // A right press on the headings or on a row, but for the name (FM's own menu on a player opens there)
    private static void HearRight(VisualElement t)
    {
        bool mine = false;
        void Hear<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = q => { try { what(q); } catch (Exception e) { Note("right click: " + Hover.FirstLine(e.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); Keep.Add(safe); Keep.Add(d); t.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        Hear<PointerDownEvent>(q =>
        {
            mine = false; if (q.button != 1 || _view == null || _page == null) return; var at = _view.WorldToLocal((Vector2)q.position); float x = at.x - RowPad;
            if (at.y < -Head || at.y >= 0 && (RowAt(at.y, _view.scrollOffset.y, _rows.Count) < 0 || DataCols.At(_cols, x) is "name" or "")) return;
            mine = true; q.StopPropagation(); CloseMenu(); var p = _page.WorldToLocal((Vector2)q.position); ColsPressed($"cols:open:{p.x.ToString("0", Sheet.Inv)}:{p.y.ToString("0", Sheet.Inv)}", DataCols.Meant(DataCols.At(_cols, x), ColumnStore.Book.Shown(DataCols.OfData)));
        });
        Hear<PointerUpEvent>(q => { if (q.button == 1 && mine) { mine = false; q.StopPropagation(); } });
    }

    // A column moved by its heading (ColumnDrag), on the whole of the list
    private static ColumnDrag _colDrag; private static IntPtr _dragOn; private static readonly Dictionary<string, Action> HeadActs = new();
    private static void Draggable()
    {
        if (_page == null || _page.Pointer == _dragOn) return; _dragOn = _page.Pointer;
        _colDrag = new ColumnDrag(_page, "recruitdata", at =>
        {
            if (Pick.Open || _heads?.panel == null || _view == null) return null; var o = _heads.worldBound; if (at.y < o.y || at.y >= o.yMax || at.x < o.x || at.x >= o.xMax) return null; var shown = ColumnStore.Book.Shown(DataCols.OfData);
            var l = new List<Grip>(); for (int i = 0; i < _cols.Count && i < _heads.childCount; i++) { string key = DataCols.Key(_cols[i]), meant = DataCols.Meant(key, shown); l.Add(new(meant, DataCols.OfData.Of(meant)?.Name ?? "", _heads[i].layout.x, _heads[i].layout.width, HeadActs.ContainsKey(key) ? "sort:" + key : null, key == "name")); }
            return new() { Grips = l, X = o.x, Top = o.y, Bottom = o.yMax, Foot = _view.worldBound.yMax };
        }, what => { CloseMenu(); if (!what.StartsWith("sort:", StringComparison.Ordinal)) ColsPressed(what, ""); else if (HeadActs.TryGetValue(what.Substring(5), out var a)) a(); });
    }

    private static void ColsButton()
    {
        Draggable(); if (ColumnStore.Book.Own(DataCols.OfData)) { var q = Box(_title, "Reset", false, 52, null, HeadKeep); q.style.height = 25; q.style.marginLeft = 8; Slots.Click(q, () => { CloseMenu(); ColsPressed("cols:reset", ""); }, HeadKeep); Tip.Add(q, (_, __) => new Tip.Info { Title = "Reset columns", Note = "Back to the columns the list comes with.", Accent = Mark }); }
        var b = Box(_title, "Columns", false, 60, null, HeadKeep); b.style.height = 25; b.style.marginLeft = 8;
        Slots.Click(b, () => { CloseMenu(); var r = _page.WorldToLocal(b.worldBound); ColsPressed($"cols:button:{r.x.ToString("0", Sheet.Inv)}:{r.yMax.ToString("0", Sheet.Inv)}", ""); }, HeadKeep);
        Tip.Add(b, (_, __) => new Tip.Info { Title = "Columns", Note = "Add, remove or move them, or take a ready-made set. A right click on the list does the same.", Accent = Mark });
    }

    private static void ColsPressed(string what, string col)
    {
        try
        {
            if (!what.StartsWith("cols:", StringComparison.Ordinal) || _page == null) return; var book = ColumnStore.Book; int was = book.Version; bool alone = Alone;
            if (!ColumnMenu.Press(what.Substring(5), book, DataCols.OfData, Pick, _ => col)) return;
            if (book.Version != was) { ColumnStore.Save(DataCols.OfData); if (Alone != alone) Build(); else Changed_(); }
            ColsMenu();
        }
        catch (Exception e) { Note("columns: " + Hover.FirstLine(e.Message)); ColsClose(); }
    }
    // Other columns, the same players: the place in the list stays
    private static void Changed_() { _dirty = true; }

    private static void ColsMenu()
    {
        if (!Pick.Open || _page == null) { ColsClose(); return; }
        if (_colHost?.panel == null || _colHost.hierarchy.parent != _page)
        {
            ColsEnd(); _colHost = new VisualElement { name = "olr-recruit-cols", pickingMode = PickingMode.Ignore }; var s = _colHost.style; s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = _w; s.height = _h;
            _colView = new ClubView("olr-recruit-cols-view", "recruitdata", w => ColsPressed(w, "")); _colHost.Add(_colView.Root); ClubStage.Dress(_colHost); _page.hierarchy.Add(_colHost);
        }
        ColumnSets.Places[DataCols.OfData.Id] = Picked; _colHost.BringToFront(); var page = new Bx { W = _w, H = _h }; if (ColumnMenu.Draw(_w, _h, ColumnStore.Book, DataCols.OfData, Pick, ListW, 0, "player details") is { } m) page.Add(m); _colView.Show(page); _colView.Pump(8);
    }
    private static void ColsClose() { Pick.Open = false; ColsEnd(); }
    private static void ColsEnd() { try { _colView?.Dispose(); } catch { } try { _colHost?.RemoveFromHierarchy(); } catch { } _colView = null; _colHost = null; }

    // Each frame the list is up: the menu is made to its end, and FM is asked about the players on the screen once the list rests
    private static void ColsTick(float now)
    {
        if (_colView is { Busy: true }) _colView.Pump(4);
        if (Pick.Open && _colHost == null) ColsMenu();      // the page was made anew under it
        var cols = ColumnStore.Book.Own(DataCols.OfData) ? _cols.Where(c => c.Of != null && DataCols.Asked(c.Of)).Select(c => c.Of).ToList() : null; if (cols == null || cols.Count == 0) { if (Extra.Busy) Extra.End(); return; }
        if (_extraOfVer != RecruitStore.Version) { _extraOfVer = RecruitStore.Version; _extraOf = new(); _extraAt = null; }
        var first = OnScreen.Count > 0 ? OnScreen[0] : null; if (!ReferenceEquals(first, _firstRow)) { _firstRow = first; _restAt = now + 0.15f; }
        if (now >= _restAt || Extra.Busy)
            Extra.Want((now >= _restAt ? OnScreen : new List<Who>()).Select(w => (IdOf(w), w.Name, (w.Tag as RecruitStore.Man)?.Src)).ToList(), _extraOf, cols, _extraAt ??= ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null, true), now, Idle.ForPage(3));
        if (_extraSeen == Extra.Version) return; _extraSeen = Extra.Version; foreach (var w in OnScreen) if (Made.TryGetValue(w, out var l) && l.Said != SaysMore(w)) l.Ver = -1;      // made again as soon as there is time
    }
    // The percentile of a figure the list only shows when it is chosen isn't worked out with the league's (RecruitStore)
    private static int PctOf(Who w, int m) => w.P[m] >= 0 || m < ScoreRule.Shown || float.IsNaN(w.V[m]) || float.IsInfinity(w.V[m]) ? w.P[m] : w.Pool?.Pct(w.Short, m, w.V[m], League.Measures[m].LowerIsBetter) ?? -1;
    private static string IdOf(Who w) => w.Id != "" ? w.Id : w.Name + "|" + w.ClubRaw;
    private static ColVal MoreOf(Who w, ListCol c) => c.As == ColAs.Sum ? DataCols.Sum(c, w) : Extra.Of(IdOf(w), c.Key);
    private static bool MoreKnown(Who w, ListCol c) => c.As == ColAs.Sum || Extra.Known(IdOf(w), c.Key);
    private static string SaysMore(Who w) { string s = ""; foreach (var c in _cols) if (c.Of != null) s += (MoreOf(w, c.Of)?.Key ?? "") + (MoreKnown(w, c.Of) ? ".|" : "|"); return s; }

    private static void More(VisualElement cell, Who w, Column c)
    {
        var v = MoreOf(w, c.Of); float room = c.W - DataCols.ExtraPad - 2;
        if (v is not { Any: true }) { if (MoreKnown(w, c.Of)) Lbl(cell, "-", FontSize, None_); return; }
        if (v.Stars.Known) { DealView.Stars(cell, v.Stars); return; }
        float size = FontSize; while (size > 12 && Sheet.Wide(v.Text, size) > room) size -= 0.5f; string s = TrainingPlan.Fitted(v.Text, room, size); Lbl(cell, s, size, v.Ink is { } ink ? Hex(ink) : Ink).style.whiteSpace = WhiteSpace.NoWrap;
    }

    private static void ColsNewSave() { ColsClose(); Extra.NewSave(); _extraAt = null; _extraOfVer = -1; _firstRow = null; }
}
