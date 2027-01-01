using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.Input;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using Item = Outlier.EditSearchRule.Item;

namespace Outlier;

// "Add Condition" on Edit Search as a panel in groups, and the search box beside it (owner 23 Dec 2026, on 0.16: "This can cause to
// scroll off the screen. Can you add a small search box next to add condition. Uber efficient and smooth once again, as standard").
//  * It scrolled because all of it hung in the page, with a layer 400 units larger than the page behind it to catch a press beside it.
//    FM's page of tiles is one scroll view, which counts whatever hangs out of it: the page got room to scroll, and the wheel over the
//    panel used it. Both lists here lie over the page, in no scroll view, and nothing in them scrolls.
//  * One group at a time, in lines that are made once, ahead of the first press: a group that is opened, and every letter that is
//    typed, only puts other words into them. One listener for a whole list, and one light that goes where the mouse is.
//  * The search box: a word or a part of one, Enter or a press adds, up and down choose, Escape or a press elsewhere ends it. While it
//    has the keys FM's own (space is Continue) are held off the way FM's text boxes do it.
internal static class EditSearchPanel
{
    private const float FoundW = 730f, FoundRow = 28f, FoundFoot = 28f, StepMs = 1.0f;
    private const int FoundMost = 10;
    private static Color Clear => new(0, 0, 0, 0); private static Color Mark => Hex(Olr.Accent); private static Color Name_ => Hex(Olr.Second); private static Color Quiet => Hex(Olr.Mute); private static Color Used_ => Hex(Olr.Mute); private static Color Back => Hex(Olr.Lifted); private static Color Edge => Hex(Olr.ActionEdge); private static Color Field => Hex(Olr.EdgeStrong);

    // ---- a list of lines that is made once ----

    private readonly record struct Line(EditSearchRule.Spot At, string Name, string Note, bool Used);

    private sealed class Lines
    {
        internal readonly VisualElement Box = new();
        internal int Hot = -1;                                   // the line under the mouse, or chosen with the arrows
        private readonly int _cols, _rows; private readonly float _w, _h, _text, _noteW, _end; private readonly bool _notes; private readonly Action<int> _hot;
        private readonly List<Label> _names = new(), _said = new();
        private readonly VisualElement[] _ticks;
        private readonly string[] _is, _note; private readonly int[] _tall, _of; private readonly bool[] _used;
        private readonly VisualElement _bar, _on;
        private IReadOnlyList<Line> _lines = Array.Empty<Line>();
        private int _chosen = -1;

        // noteW: the room for a quiet word at a line's right end, 0 without; end: what stays free behind it. hot: the mouse is over another line
        internal Lines(int cols, int rows, float w, float h, float text, Action<int> press, float noteW = 0f, float end = 27f, Action<int> hot = null)
        {
            _cols = cols; _rows = rows; _w = w; _h = h; _text = text; _notes = noteW > 0f; _noteW = noteW; _end = end; _hot = hot;
            int n = cols * rows;
            _ticks = new VisualElement[n]; _is = new string[n]; _note = new string[n]; _tall = new int[n]; _of = new int[n]; _used = new bool[n];
            Array.Fill(_of, -1); Array.Fill(_tall, 1);
            var s = Box.style;
            s.position = Position.Absolute; s.width = cols * w; s.height = rows * h;
            _on = Bar(Hex(Olr.Picked), Mark); _on.pickingMode = PickingMode.Ignore;
            _bar = Bar(Hex(Olr.Picked), Mark); _bar.AddToClassList("HasSIClickable");          // the hand is over a line, not between two
            // one listener each for the whole list, for as long as FM runs
            Listen<PointerMoveEvent>(e => Light(At(e.position)));
            Listen<PointerLeaveEvent>(_ => Light(-1));
            Listen<PointerDownEvent>(e => { if (e.button == 0 && At(e.position) is >= 0 and var i) press(i); });
        }

        private void Listen<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = e => { try { what(e); } catch (Exception x) { Fault(x); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe);
            Kept.Add(safe); Kept.Add(d);
            Box.RegisterCallback(d);
        }

        private VisualElement Bar(Color back, Color edge)
        {
            var b = new VisualElement();
            var s = b.style;
            s.position = Position.Absolute; s.width = _w - 4f; s.height = _h; s.backgroundColor = back; s.borderLeftWidth = 3; s.borderLeftColor = edge; s.visibility = Visibility.Hidden;
            Box.Add(b);
            return b;
        }

        internal bool Made => _names.Count == _is.Length;

        // the next few of its lines
        internal void Make(int some)
        {
            for (; some > 0 && !Made; some--)
            {
                int i = _names.Count, c = i / _rows, r = i % _rows;
                var t = Text(c * _w + 13f, r * _h, _w - 13f - _noteW - _end, TextAnchor.MiddleLeft, Name_);
                t.style.overflow = Overflow.Hidden; t.style.textOverflow = TextOverflow.Ellipsis;
                _names.Add(t);
                if (_notes) _said.Add(Text((c + 1) * _w - _noteW - _end, r * _h, _noteW, TextAnchor.MiddleRight, Quiet));
            }
        }

        private Label Text(float x, float y, float w, TextAnchor at, Color col)
        {
            var t = Lbl(Box, "", _text, col);
            var s = t.style;
            s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = _h; s.unityTextAlign = at; s.whiteSpace = WhiteSpace.NoWrap;
            return t;
        }

        // other words into the lines: only what changes is touched
        internal void Say(IReadOnlyList<Line> lines)
        {
            if (!Made) Make(int.MaxValue);
            _lines = lines;
            Array.Fill(_of, -1);
            for (int k = 0; k < lines.Count; k++)
            {
                var a = lines[k].At;
                for (int r = a.Row; r < a.Row + a.Tall && r < _rows; r++) _of[a.Col * _rows + r] = k;
            }
            for (int i = 0; i < _is.Length; i++)
            {
                int k = _of[i];
                bool first = k >= 0 && lines[k].At.Row == i % _rows;
                Put(i, first ? lines[k].Name : "", first ? lines[k].Note : "", first ? lines[k].At.Tall : 1, first && lines[k].Used);
            }
            Light(-1); Choose(_chosen);
        }

        private void Put(int i, string name, string note, int tall, bool used)
        {
            var t = _names[i];
            if (_tall[i] != tall)
            {
                _tall[i] = tall; t.style.height = tall * _h; t.style.whiteSpace = tall > 1 ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            }
            if (_is[i] != name) { _is[i] = name; t.text = name; }
            if (_notes && _note[i] != note) { _note[i] = note; _said[i].text = note; }
            if (_used[i] == used) return;
            _used[i] = used; t.style.color = used ? Used_ : Name_;
            if (_ticks[i] == null && used) _ticks[i] = Tick((i / _rows + 1) * _w - 22f, i % _rows * _h + _h / 2f - 7f);
            if (_ticks[i] != null) _ticks[i].style.visibility = used ? Visibility.Visible : Visibility.Hidden;
        }

        // the right and bottom edges of a narrow box, turned 45 degrees
        private VisualElement Tick(float x, float y)
        {
            var t = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = t.style;
            s.position = Position.Absolute; s.left = x; s.top = y; s.width = 5; s.height = 9;
            s.borderRightWidth = 2; s.borderBottomWidth = 2; s.borderRightColor = Mark; s.borderBottomColor = Mark;
            s.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
            Box.Add(t);
            return t;
        }

        internal int At(Vector2 mouse)
        {
            var p = Box.WorldToLocal(mouse);
            int c = (int)MathF.Floor(p.x / _w), r = (int)MathF.Floor(p.y / _h);
            return c < 0 || r < 0 || c >= _cols || r >= _rows ? -1 : _of[c * _rows + r];
        }

        internal void Light(int i) { if (i == Hot) return; Hot = i; Show(_bar, i); if (i >= 0) _hot?.Invoke(i); }
        internal void Choose(int i) { _chosen = i; Show(_on, i); }

        private void Show(VisualElement bar, int i)
        {
            var s = bar.style;
            if (i < 0 || i >= _lines.Count) { s.visibility = Visibility.Hidden; return; }
            var a = _lines[i].At;
            s.left = a.Col * _w; s.top = a.Row * _h; s.height = a.Tall * _h; s.visibility = Visibility.Visible;
        }
    }

    // ---- what there is ----

    private static readonly List<object> Kept = new();           // listeners: one for each list and one for the screen, never more
    private static VisualElement _page, _cover, _root;
    private static Label _ruler;
    private static List<EditSearchRule.Block> _blocks;
    private static List<EditSearchRule.Entry> _index;
    private static int _more, _group, _lines, _faults;
    private static readonly HashSet<string> Used = new();
    private static readonly Dictionary<string, float> Widths = new();
    private static readonly Queue<Action> Steps = new();

    private static VisualElement _panel;                         // the groups
    private static Lines _rail, _list;
    private static List<List<EditSearchRule.Spot>> _spots;
    private static EditSearchRule.Shape _shape;
    private static List<EditSearchRule.Block> _panelOf;
    private static (float W, float Y, int More) _where;
    private static bool _open;

    private static VisualElement _box, _found;                   // the search box, and what it finds
    private static Label _ask, _foot, _rest;
    private static TextField _type;
    private static Lines _hits;
    private static List<EditSearchRule.Entry> _hit = new();
    private static string _typed = "";
    private static bool _typing, _keys, _had;
    private static int _wait;
    private static float _from;
    private static EventCallback<KeyDownEvent> _key;
    private static EventCallback<PointerDownEvent> _press;
    private static IntPtr _heard;

    internal static bool IsOpen => _open || _typing;
    internal static bool Lies => _open || _typing && _found != null && _found.style.display.value == DisplayStyle.Flex;      // one of its lists lies over the page
    internal static bool HasBox => _box != null;
    internal static bool IsSet(Item item) => Used.Contains(item.Of);

    private static void Log(string s) { if (_lines++ < 30) Out.Line("editsearch: " + s); }
    private static void Fault(Exception e) { if (_faults++ < 4) Log("Add Condition: " + Settings.FirstLine(e.Message)); try { Shut(); } catch { } }

    // ---- the page comes and goes ----

    // Again for a page whose search box wasn't there yet
    internal static void Find(VisualElement page)
    {
        if (_page != null) { if (_box == null && page.Q("OlrFind", (string)null) is { } late) SearchBox(late); return; }
        _page = page; _root = page.panel.visualTree;
        _ruler = Lbl(page, "", EditSearchRule.Size, Clear);
        _ruler.style.position = Position.Absolute; _ruler.style.visibility = Visibility.Hidden; _ruler.style.whiteSpace = WhiteSpace.NoWrap;
        if (page.Q("OlrFind", (string)null) is { } box) SearchBox(box);
        if (_heard == _root.Pointer) return;
        // a press beside a list puts it away, and does what it does. Heard before anything it is meant for
        _heard = _root.Pointer;
        if (_press == null)
        {
            Action<PointerDownEvent> press = e => { EditSearchStill.Pressed(); try { if (IsOpen && (!Ours(e.target?.TryCast<VisualElement>()) || Blank(e.position))) Shut(); } catch (Exception x) { Fault(x); } };
            _press = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(press);
            Kept.Add(press); Kept.Add(_press);
        }
        _root.RegisterCallback(_press, TrickleDown.TrickleDown);
    }

    internal static void Drop()
    {
        try { Shut(); } catch { }
        foreach (var e in new[] { _panel, _found, _ruler }) try { e?.RemoveFromHierarchy(); } catch { }
        try { _box?.Clear(); } catch { }
        Steps.Clear(); Used.Clear();
        _page = _cover = _root = _box = null; _ruler = null; _ask = null; _type = null; _blocks = null; _index = null; _lines = _faults = 0;
    }

    // FM's own list opens, until the conditions are Ready
    internal static void Off() { Shut(); Steps.Clear(); _blocks = null; _index = null; if (_box != null) _box.style.display = DisplayStyle.None; }

    private static bool Ours(VisualElement at)
    {
        for (var a = at; a != null; a = a.hierarchy.parent)
            foreach (var e in new[] { _panel, _found, _box, _cover }) if (e != null && a.Pointer == e.Pointer) return true;
        return false;
    }

    // Over the whole page there is no "beside it": a press where the panel has no line puts it away
    private static bool Blank(Vector2 at) => _open && _shape.At == EditSearchRule.Stand.Across && _panel.worldBound.Contains(at) && _rail.At(at) < 0 && _list.At(at) < 0;

    // The conditions are read: the lists are made ahead of the first press, a millisecond a frame
    internal static void Ready(List<EditSearchRule.Block> blocks, int more, VisualElement cover)
    {
        _blocks = blocks; _more = more; _cover = cover;
        if (_box != null) _box.style.display = DisplayStyle.Flex;
        Steps.Clear();
        Steps.Enqueue(() => { _index = EditSearchRule.Index(blocks); if (_typing) Look(true); });
        var names = blocks.SelectMany(b => b.Items).Select(i => i.Name).Where(n => !Widths.ContainsKey(n)).ToList();
        for (int i = 0; i < names.Count; i += 12) { int at = i; Steps.Enqueue(() => { foreach (string n in names.Skip(at).Take(12)) Widths[n] = Wide(n); }); }
        Steps.Enqueue(Found);
        Steps.Enqueue(Panel);
    }

    internal static void Tick(float now)
    {
        if (_page == null) return;
        try
        {
            if (Steps.Count > 0)
            {
                long until = Idle.ForPage(StepMs);
                do Steps.Dequeue()(); while (Steps.Count > 0 && Stopwatch.GetTimestamp() < until);
            }
            if (_typing) Typing(now);
        }
        catch (Exception e) { Fault(e); }
    }

    private static void All() { while (Steps.Count > 0) Steps.Dequeue()(); }

    // FM's own letters measured; the guess is for a page without them yet
    private static float Wide(string name)
    {
        float guess = PizzaLabels.TextW(name, EditSearchRule.Size), w = float.NaN;
        try { w = _ruler.MeasureTextSize(name, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x; } catch { }
        return w > guess * 0.4f && w < guess * 2f ? w + 2f : guess;
    }

    private static VisualElement Sheet(string name)
    {
        var e = new VisualElement { name = name };
        var s = e.style;
        s.position = Position.Absolute; s.backgroundColor = Back; s.display = DisplayStyle.None;
        Border(e, 1, Edge); Radius(e, 6);
        return e;
    }

    private static void Put(VisualElement e, float x, float y, float w, float h) { var s = e.style; s.left = x; s.top = y; s.width = w; s.height = h; }

    // ---- the groups ----

    private static void Panel()
    {
        var page = _root.WorldToLocal(_page.worldBound); var b = _root.WorldToLocal(_cover.worldBound);
        if (float.IsNaN(b.width) || b.width < 1f || page.width < 100f) return;          // not laid out: at the press
        var where = (page.width, b.y, _more);                    // not where the button starts: "Conditions (3)" is wider than "Conditions (2)", so it moves with each one
        if (_panel == null || !ReferenceEquals(_panelOf, _blocks) || where != _where)
        {
            try { _panel?.RemoveFromHierarchy(); } catch { }
            _panel = null;
            var wide = _blocks.Select(k => (IReadOnlyList<float>)k.Items.Select(i => Widths.TryGetValue(i.Name, out float w) ? w : Widths[i.Name] = Wide(i.Name)).ToList()).ToList();
            // as far as the frame the button stands in goes down, and up to the top of the frames above it
            float foot = Bound("OlrConditions") is { } low && low.yMax > b.yMax ? low.yMax : page.yMax - 4f, roof = Bound("OlrWho") is { } high && high.yMin < b.yMin ? high.yMin : page.yMin + 4f;
            float below = foot - b.yMax - EditSearchRule.Gap, above = b.yMin - roof - EditSearchRule.Gap;
            var fit = _shape = EditSearchRule.Fit(wide, page.width, below, above, page.height - 8f, Extra);
            if (fit == null) { Log($"no room for the groups: {page.width:0} wide, {below:0} under the button, {above:0} over it"); return; }
            _spots = wide.Select(n => EditSearchRule.Lay(EditSearchRule.Talls(n, fit), fit.Cols, fit.Rows)).ToList();
            _panelOf = _blocks; _where = where; _group = Math.Min(_group, _blocks.Count - 1);
            _panel = Sheet("olr-es-conditions");
            float top = fit.At switch { EditSearchRule.Stand.Under => b.yMax + EditSearchRule.Gap, EditSearchRule.Stand.Over => b.yMin - EditSearchRule.Gap - fit.High, _ => page.y + 4f };
            Put(_panel, page.x, top, fit.Wide, fit.High);
            var line = new VisualElement { pickingMode = PickingMode.Ignore };
            line.style.position = Position.Absolute; line.style.backgroundColor = Hex(Olr.Edge);
            Put(line, EditSearchRule.RailW + 1.5f * EditSearchRule.Pad, 0, 1, fit.High - 2f);
            _panel.Add(line);
            _rail = new Lines(1, _blocks.Count + Extra, EditSearchRule.RailW, EditSearchRule.RailRow, EditSearchRule.Size, Group, 34f, 12f);
            _rail.Box.style.left = EditSearchRule.Pad; _rail.Box.style.top = EditSearchRule.Pad;
            _list = new Lines(fit.Cols, fit.Rows, fit.ColW, fit.RowH, fit.Text, i => Pick(_blocks[_group].Items[i]));
            _list.Box.style.left = EditSearchRule.RailW + 2 * EditSearchRule.Pad; _list.Box.style.top = EditSearchRule.Pad;
            _panel.Add(_rail.Box); _panel.Add(_list.Box);
            _root.Add(_panel); Tip.Font(_ruler, _panel);
            for (int i = 0; i < fit.Cols * fit.Rows; i += 10) Steps.Enqueue(() => _list?.Make(10));
            Log($"Add Condition: {_blocks.Sum(k => k.Items.Count)} conditions in {_blocks.Count} groups, {fit.Cols} columns of {fit.Rows} lines, {fit.Wide:0} x {fit.High:0} {fit.At.ToString().ToLowerInvariant()} the button; the page is {page.width:0} x {page.height:0}");
        }
        else if (_panel.hierarchy.parent == null) _root.Add(_panel);
        _panel.style.left = Math.Clamp(b.x, page.x, Math.Max(page.x, page.xMax - _shape.Wide - 4f));
        Steps.Enqueue(() => { if (_panel != null) Group(_group); });
    }

    private static Rect? Bound(string part) => _page.Q(part, (string)null) is { } e && _root.WorldToLocal(e.worldBound) is var r && r.height > 1f ? r : null;

    private static int Extra => _more > 0 ? 1 : 0;               // a line for those that only FM's own list has

    private static void Group(int g)
    {
        if (g >= _blocks.Count) { Shut(); EditSearch.Fms(); return; }
        _group = g;
        var heads = _blocks.Select((b, i) => new Line(new(0, i, 1), b.Head, b.Items.Count.ToString(), false)).ToList();
        if (_more > 0) heads.Add(new Line(new(0, heads.Count, 1), "In FM's own list", _more.ToString(), false));
        _rail.Say(heads);
        _rail.Choose(g);
        var items = _blocks[g].Items; var at = _spots[g];
        _list.Say(items.Select((it, i) => new Line(at[i], it.Name, "", Used.Contains(it.Of))).ToList());
    }

    internal static void Toggle()
    {
        if (_open) { Shut(); return; }
        if (_blocks == null || _page?.panel == null) return;
        Shut();
        if (EditSearch.Another()) { EditSearch.Fms(); return; }
        long began = Stopwatch.GetTimestamp();
        BlackBox.Made("editsearch");
        bool made = Steps.Count == 0;
        Steps.Enqueue(Panel);                                    // the button may stand elsewhere by now
        All();
        if (_panel == null) { EditSearch.Fms(); return; }
        _open = true;
        _panel.style.display = DisplayStyle.Flex; _panel.BringToFront();
        Log($"Add Condition opened in {(Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency:0.00} ms{(made ? "" : ", not all of it was made yet")}");
    }

    // both lists away, and the keys back to FM
    private static void Shut()
    {
        if (_open) { _open = false; _panel.style.display = DisplayStyle.None; _list.Light(-1); }
        if (_typing) End();
        if (_keys) Give();
    }

    private static void Pick(Item item) { Shut(); EditSearch.Pick(item); }

    // FM has said what is in the list below: quieter, with a tick. It can be added again: "Nationality is ... or Nationality is ..."
    internal static void Set(IEnumerable<string> names)
    {
        var now = new HashSet<string>(names);
        if (now.SetEquals(Used)) return;
        Used.Clear(); Used.UnionWith(now);
        if (_open) Group(_group); else if (_typing) Hits(); else if (_panel != null && _blocks != null) Steps.Enqueue(() => { if (_blocks != null && _panel != null) Group(_group); });
    }

    // ---- the search box ----

    private static void SearchBox(VisualElement box)
    {
        _box = box; box.Clear();
        Border(box, 1, Field); Radius(box, 4);
        var ring = new VisualElement { pickingMode = PickingMode.Ignore }; var s = ring.style;
        s.position = Position.Absolute; s.left = 11; s.top = 8; s.width = 11; s.height = 11;
        Border(ring, 1.6f, Quiet); Radius(ring, 6);
        var stem = new VisualElement { pickingMode = PickingMode.Ignore }; s = stem.style;
        s.position = Position.Absolute; s.left = 19.5f; s.top = 19.5f; s.width = 6; s.height = 1.8f; s.backgroundColor = Quiet;
        s.rotate = new Rotate(new Angle(45f, AngleUnit.Degree));
        box.Add(ring); box.Add(stem);
        _ask = Lbl(box, "Find a condition", 14f, Quiet); s = _ask.style;
        s.position = Position.Absolute; s.left = 33; s.top = 0; s.bottom = 0; s.unityTextAlign = TextAnchor.MiddleLeft; s.whiteSpace = WhiteSpace.NoWrap;
        var t = _type = new TextField { maxLength = 40 }; s = t.style;
        s.position = Position.Absolute; s.left = 30; s.right = 4; s.top = 0; s.bottom = 0; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0; s.paddingLeft = s.paddingRight = 3; s.paddingTop = s.paddingBottom = 0;
        s.backgroundColor = Clear; s.color = Color.white; s.fontSize = 14f; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Stretch; s.display = DisplayStyle.None;
        Border(t, 0, Clear);
        Marks.Plain(t, 14f);
        if (_key == null)
        {
            Action<KeyDownEvent> key = k => { try { Key(k); } catch (Exception x) { Fault(x); } };
            _key = DelegateSupport.ConvertDelegate<EventCallback<KeyDownEvent>>(key);
            Kept.Add(key); Kept.Add(_key);
        }
        t.RegisterCallback(_key, TrickleDown.TrickleDown);
        box.Add(t);
        BoxKeep.Clear();
        Slots.Click(box, Begin, BoxKeep);
        Tip.Hot(box, Clear, new Color(1, 1, 1, 0.05f), Field, Mark);
    }
    private static readonly List<object> BoxKeep = new();

    private static void Begin()
    {
        if (_typing) { _wait = 2; return; }                      // on the glass: the box keeps the keys
        Shut();
        var keys = ManualSingleton<InputManager>.Instance;
        if (keys == null) { Log("no search box: FM's keys can't be held off"); return; }
        keys.OnExclusiveInputBegin(); _keys = true;
        _typing = true; _had = false; _typed = ""; _hit.Clear(); _wait = 2;
        _type.SetValueWithoutNotify("");
        _type.style.display = DisplayStyle.Flex;
    }

    private static void End()
    {
        _typing = false;
        if (_type != null) { _type.SetValueWithoutNotify(""); _type.style.display = DisplayStyle.None; }
        if (_ask != null) _ask.style.visibility = Visibility.Visible;
        if (_found != null) _found.style.display = DisplayStyle.None;
        _hit.Clear(); _typed = "";
    }

    private static void Give()
    {
        _keys = false;
        try { ManualSingleton<InputManager>.Instance?.OnExclusiveInputEnd(); } catch (Exception x) { Log("FM's keys: " + Settings.FirstLine(x.Message)); }
    }

    // every frame while he types
    private static void Typing(float now)
    {
        if (_type.panel == null) { Shut(); return; }
        if (_wait > 0) { if (--_wait == 0) { _type.Focus(); _from = now; _had = false; } return; }
        bool has = _type.panel.focusController?.focusedElement?.TryCast<VisualElement>() is { } f && (f.Pointer == _type.Pointer || _type.Contains(f));
        if (has) _had = true;
        else if (_had) { Shut(); return; }                       // something else took the keys
        else if (now - _from > 1.5f) { Log("the search box didn't get the keys"); Shut(); return; }
        Look(false);
    }

    private static void Look(bool again)
    {
        string s = _type.text ?? "";
        if (s == _typed && !again) return;
        _typed = s;
        _ask.style.visibility = s == "" ? Visibility.Visible : Visibility.Hidden;
        if (EditSearchRule.Plain(s) == "") { _hit.Clear(); if (_found != null) _found.style.display = DisplayStyle.None; return; }
        if (_found == null || _found.hierarchy.parent == null) Found();
        _hit = _index == null ? new() : EditSearchRule.Find(_index, s);
        Hits(); _hits.Choose(_pick = _hit.Count > 0 ? 0 : -1);
        var b = _root.WorldToLocal(_box.worldBound); var page = _root.WorldToLocal(_page.worldBound);
        int n = Math.Min(_hit.Count, FoundMost);
        _foot.text = _index == null ? "Reading FM's conditions" : n == 0 ? $"No condition with \"{s.Trim()}\"" : "Enter adds the marked one";
        _rest.text = _hit.Count > n ? $"{_hit.Count - n} more" : "";
        _foot.style.top = _rest.style.top = n * FoundRow + 6f;
        Put(_found, Math.Clamp(b.x, page.x, Math.Max(page.x, page.xMax - FoundW - 4f)), b.yMax + EditSearchRule.Gap, FoundW, n * FoundRow + FoundFoot + 12f);
        if (_found.style.display.value != DisplayStyle.Flex) { _found.style.display = DisplayStyle.Flex; _found.BringToFront(); }
    }
    private static int _pick;

    private static void Hits() => _hits?.Say(_hit.Take(FoundMost).Select((e, i) => new Line(new(0, i, 1), e.Item.Name, e.Group, Used.Contains(e.Item.Of))).ToList());

    // what is found stands here, under the box
    private static void Found()
    {
        if (_found == null)
        {
            _found = Sheet("olr-es-found");
            _hits = new Lines(1, FoundMost, FoundW - 2f, FoundRow, EditSearchRule.Size, Take, 110f, 34f, i => _hits.Choose(_pick = i));
            _hits.Box.style.left = 0; _hits.Box.style.top = 6;
            _found.Add(_hits.Box);
            foreach (bool left in new[] { true, false })
            {
                var t = Lbl(_found, "", 13f, Quiet); var s = t.style;
                s.position = Position.Absolute; s.height = FoundFoot; s.unityTextAlign = left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight; s.whiteSpace = WhiteSpace.NoWrap;
                if (left) { s.left = 13; _foot = t; } else { s.right = 32; _rest = t; }
            }
            Steps.Enqueue(() => _hits.Make(10));
        }
        if (_found.hierarchy.parent != null) return;
        _root.Add(_found); Tip.Font(_ruler, _found);
    }

    private static void Key(KeyDownEvent k)
    {
        if (!_typing) return;
        int n = Math.Min(_hit.Count, FoundMost);
        switch (k.keyCode)
        {
            case KeyCode.Escape: k.StopPropagation(); Shut(); break;
            case KeyCode.Return or KeyCode.KeypadEnter: k.StopPropagation(); Look(false); if (_pick >= 0) Take(_pick); break;
            case KeyCode.DownArrow or KeyCode.UpArrow:
                k.StopPropagation();
                if (n > 0) _hits.Choose(_pick = (_pick + (k.keyCode == KeyCode.DownArrow ? 1 : n - 1)) % n);
                break;
            case KeyCode.Tab: k.StopPropagation(); break;
        }
    }

    // Added, and the box is ready for the next word
    private static void Take(int i)
    {
        var item = _hit[i].Item;
        _type.SetValueWithoutNotify(""); Look(false);
        _wait = 2;
        EditSearch.Pick(item);
    }
}
