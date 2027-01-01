using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The columns menu (ColumnMenu) over a list that isn't drawn from boxes: it hears the right click, holds the menu in a layer over the page, and keeps the choice. The page tells what the list
// can hold (Room) and is told when the choice is another (changed: it draws on its next look, not inside the press). FM's own menu on a player stays: at gives null over a name.
internal sealed class ColumnHost
{
    private readonly ColList _list; private readonly string _part; private readonly Func<float> _room; private readonly Action _changed; private readonly ColPick _pick = new();
    private VisualElement _over, _host; private ClubView _view; private readonly List<object> _keep = new(); private static int _notes;
    internal ColumnHost(ColList list, string part, Func<float> room, Action changed) { _list = list; _part = part; _room = room; _changed = changed; }
    private void Note(string s) { if (_notes++ < 12) Out.Line($"columns: {_part}: {s}"); }

    internal bool Own => ColumnStore.Book.Own(_list);
    internal List<ListCol> Shown => ColumnStore.Book.Shown(_list);
    internal bool Open => _pick.Open;
    // The element the menu lies over: as large as the page's part, and taken as it is at that moment
    internal void Over(VisualElement over) { if (_over != null && over != null && _over.Pointer == over.Pointer) return; End(); _keep.Clear(); _over = over; }

    // at: the key of the column at a place on the screen, "" for none, null where the press isn't the list's
    internal void Hear(VisualElement t, Func<Vector2, string> at, List<object> keep = null)
    {
        bool mine = false; keep ??= _keep;
        void On<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = q => { try { what(q); } catch (Exception e) { Note("right click: " + Hover.FirstLine(e.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); keep.Add(safe); keep.Add(d); t.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        On<PointerDownEvent>(q =>
        {
            mine = false; if (q.button != 1 || _over == null) return; var p = (Vector2)q.position; if (at(p) is not { } col) return;
            mine = true; q.StopPropagation(); var o = _over.WorldToLocal(p); Pressed($"cols:open:{o.x.ToString("0", Sheet.Inv)}:{o.y.ToString("0", Sheet.Inv)}", col);
        });
        On<PointerUpEvent>(q => { if (q.button == 1 && mine) { mine = false; q.StopPropagation(); } });
    }

    internal void Button(VisualElement row, List<object> keep)
    {
        VisualElement b = null; b = ChipButton(row, "Columns", false, () => { if (_over == null || b == null) return; var r = _over.WorldToLocal(b.worldBound); Pressed($"cols:button:{r.x.ToString("0", Sheet.Inv)}:{r.yMax.ToString("0", Sheet.Inv)}", ""); }, keep);
        b.style.flexShrink = 0; Tip.Add(b, (_, __) => new Tip.Info { Title = "Columns", Note = "Add, remove or move them. A right click on the list does the same.", Accent = Hex(Olr.Accent) });
    }

    private void Pressed(string what, string col)
    {
        try
        {
            if (!what.StartsWith("cols:", StringComparison.Ordinal) || _over == null) return; var book = ColumnStore.Book; int was = book.Version;
            if (!ColumnMenu.Press(what.Substring(5), book, _list, _pick, _ => col)) return;
            if (book.Version != was) { ColumnStore.Save(_list); _changed(); }
            Menu();
        }
        catch (Exception e) { Note(Hover.FirstLine(e.Message)); Close(); }
    }

    private void Menu()
    {
        float w = _over?.layout.width ?? float.NaN, h = _over?.layout.height ?? float.NaN; if (!_pick.Open || !(w > 200) || !(h > 120)) { Close(); return; }
        if (_host?.panel == null || _host.hierarchy.parent != _over)
        {
            End(); _host = new VisualElement { name = "olr-list-cols", pickingMode = PickingMode.Ignore }; var s = _host.style; s.position = Position.Absolute; s.left = 0; s.top = 0;
            _view = new ClubView("olr-list-cols-view", _part, a => Pressed(a, "")); _host.Add(_view.Root); ClubStage.Dress(_host); _over.hierarchy.Add(_host);
        }
        _host.style.width = w; _host.style.height = h; _host.BringToFront(); var page = new Bx { W = w, H = h }; if (ColumnMenu.Draw(w, h, ColumnStore.Book, _list, _pick, _room(), 0) is { } m) page.Add(m); _view.Show(page); _view.Pump(8);
    }

    // Each frame: the menu made to its end, and made again where the page was made anew under it
    internal void Tick()
    {
        if (_view is { Busy: true }) _view.Pump(4); try { if (_host?.panel != null && _over.hierarchy.IndexOf(_host) != _over.hierarchy.childCount - 1) _host.BringToFront(); } catch { }
        if (_pick.Open && (_host == null || _host.panel == null) && _over?.panel != null) Menu();
    }
    internal void Close() { _pick.Open = false; End(); }
    private void End() { try { _view?.Dispose(); } catch { } try { _host?.RemoveFromHierarchy(); } catch { } _view = null; _host = null; }

    // What FM said, in a cell: as large as the list's own letters, smaller where it needs to be
    internal static void Value(VisualElement cell, ColVal v, bool known, float room, float size, Color ink, Color none)
    {
        if (v is not { Any: true }) { if (known) Lbl(cell, "-", size, none); return; }
        if (v.Stars.Known) { DealView.Stars(cell, v.Stars); return; }
        float s = size; while (s > 11 && Sheet.Wide(v.Text, s) > room) s -= 0.5f; Lbl(cell, TrainingPlan.Fitted(v.Text, room, s), s, v.Ink is { } i ? Hex(i) : ink).style.whiteSpace = WhiteSpace.NoWrap;
    }
    internal static string Says(ColumnRead read, string id, IEnumerable<ColAt> cols) { string s = ""; foreach (var c in cols) if (OwnCols.Asked(c.C)) s += (read.Of(id, c.C.Key)?.Key ?? "") + (read.Known(id, c.C.Key) ? ".|" : "|"); return s; }
}
