using System;
using System.Collections.Generic;
using System.Text;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// After 0.57.0 (owner 1 Jan 2027, on 0.57.0: "Really glitchy when selecting conditions. Should feel smoother."): what is set on Edit Search changes in one step.
//
// FM brings both of its lists anew with every change of any rule, and with each list fills every row again: each part of a row (its name, how it is
// compared, its box) is shown by an answer of FM's, so it goes and comes back a few frames later. One condition added did that to all rows of both
// halves, twice, as the lists come back without the attributes and in the order of the groups (EditSearchOwn, EditSearchGroups).
// So in the frame a list comes the rows are covered with a picture of themselves as they were in the frame before, and it goes once the new ones are
// whole (StillRule): mostly 3 to 10 frames. The title, which counts them, and the line under the attributes go with them. The picture is copied out of
// FM's own of its screens, as the pages' pictures are (PageShot), and only where those are proven in this session.
//  * A menu of FM's or Add Condition may still lie over the rows in that frame: then it is the picture from the press that opened it.
//  * The mouse acts on the rows under it. Not where there are more or fewer of them or another order now: a second press on a bin would take the next
//    condition away.
//  * While a + is held FM can send list after list, and the rows are never whole: after 2.5 s they are seen as FM fills them, and there is no new
//    picture before they were whole once, or it would be one of empty rows.
//  * The list stands where it stood, or shows the condition that was just added, where FM's begins at its top.
// Without pictures, or off, the rows change as FM fills them. [Views] SteadyConditions. Log: "editsearch: still:".
internal static class EditSearchStill
{
    private const string Row = "olr-es-row", Name = "condition-name-text";

    private sealed class Piece { public VisualElement Of, Pane; public RenderTexture Pic; public (int X, int Y, int W, int H) At; public bool Ready; }

    private sealed class Half
    {
        public string Name; public VisualElement Of; public StreamedListView List; public Func<VisualElement>[] Parts;
        public readonly List<Piece> Pieces = new(); public readonly StillRule Rule = new();
        public IntPtr Ptr; public int Many = -1, Seen; public string Order = ""; public Rect At;      // Seen: for so many frames it has stood there
        public bool Stood, Covered, Blocks, Swallow, Added; public float From, Stands; public string Why = "";
        public EventCallback<PointerDownEvent> Down; public EventCallback<PointerUpEvent> Lifted; public EventCallback<ClickEvent> Click;
    }

    private static readonly List<Half> Halves = new();
    private static readonly List<object> Kept = new();
    private static VisualElement _root;
    private static int _clear;                                  // frames since a menu last lay over the rows
    private static int _lines, _faults; private static bool _off;

    private static void Log(string s) { if (_lines++ < 16) EditSearch.Tell("still: " + s); }

    // Rows are being filled: what is ours in them is put right in each frame now, so that it is there when they are seen
    internal static bool Settling { get { foreach (var h in Halves) if (h.Rule.Up) return true; return false; } }

    // Where a list stood before the change that is under way
    internal static float? Stands(StreamedListView list) { foreach (var h in Halves) if (h.List.Pointer == list.Pointer && h.Stood) return h.Stands; return null; }

    internal static void Begin(VisualElement page, StreamedListView conditions, StreamedListView attributes)
    {
        Drop();
        _off = !Settings.On("SteadyConditions"); _root = page.panel?.visualTree; _lines = _faults = 0; _clear = 9;
        Add("conditions", page.Q("OlrConditions", (string)null), conditions);
        Add("attributes", page.Q("OlrAttributes", (string)null), attributes);
    }

    private static void Add(string name, VisualElement of, StreamedListView list)
    {
        if (of == null || list == null) return;
        var h = new Half { Name = name, Of = of, List = list, From = Time.realtimeSinceStartup };
        var title = EditSearch.Title(of, 0);
        h.Parts = new Func<VisualElement>[] { () => list, () => title, () => of.Q("olr-es-words", (string)null) };
        for (int i = 0; i < h.Parts.Length; i++) h.Pieces.Add(new Piece());
        // a press on rows that aren't there any more: all of it, or FM's button takes the mouse going up for a press
        Action<PointerDownEvent> down = e => { h.Swallow = h.Covered && h.Blocks; if (h.Swallow) e.StopImmediatePropagation(); };
        Action<PointerUpEvent> up = e => { if (h.Swallow) e.StopImmediatePropagation(); };
        Action<ClickEvent> click = e => { if (!h.Swallow) return; h.Swallow = false; e.StopImmediatePropagation(); };
        h.Down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); h.Lifted = DelegateSupport.ConvertDelegate<EventCallback<PointerUpEvent>>(up); h.Click = DelegateSupport.ConvertDelegate<EventCallback<ClickEvent>>(click);
        Kept.Add(down); Kept.Add(up); Kept.Add(click);
        list.RegisterCallback(h.Down, TrickleDown.TrickleDown); list.RegisterCallback(h.Lifted, TrickleDown.TrickleDown); list.RegisterCallback(h.Click, TrickleDown.TrickleDown);
        Halves.Add(h);
    }

    internal static void Drop()
    {
        foreach (var h in Halves)
        {
            try { h.List.UnregisterCallback(h.Down, TrickleDown.TrickleDown); h.List.UnregisterCallback(h.Lifted, TrickleDown.TrickleDown); h.List.UnregisterCallback(h.Click, TrickleDown.TrickleDown); } catch { }
            foreach (var p in h.Pieces) { try { p.Pane?.RemoveFromHierarchy(); } catch { } try { if (p.Pic != null) { p.Pic.Release(); UnityEngine.Object.Destroy(p.Pic); } } catch { } p.Pic = null; }
        }
        Halves.Clear(); Kept.Clear(); _root = null;
    }

    private static void Fault(Exception e)
    {
        foreach (var h in Halves) { h.Rule.Ends(); try { Lift(h); } catch { } }
        if (_faults++ == 0) EditSearch.Tell("still: the rows change as FM fills them from now on: " + Settings.FirstLine(e.Message));
        _off = true;
    }

    // ---- a list comes ----

    // At the end of a round of FM's bindings, after ours are given (Flow): FM has put its own in by now, and nothing of it is drawn yet
    internal static void Round()
    {
        if (Halves.Count == 0 || _faults > 2) return;
        try { float now = Time.realtimeSinceStartup; foreach (var h in Halves) Came(h, now); }
        catch (Exception e) { Fault(e); }
    }

    private static void Came(Half h, float now)
    {
        if (h.List.panel == null) return;
        var list = h.List.SourceData; var ptr = list?.Pointer ?? IntPtr.Zero; int n = list == null ? 0 : Fm.N(list);
        if (ptr == h.Ptr && n == h.Many) return;
        int had = h.Many; h.Ptr = ptr; h.Many = n;
        bool begins = h.Rule.Comes(now);
        if (begins) { h.Blocks = h.Added = false; h.Why = ""; }
        string order = Order(h), was = h.Order; h.Order = order;
        if (!h.Stood || h.Seen < 5) return;                      // the page is only coming, or FM moves it: the picture would be of something else
        if (n != had || order != was) h.Blocks = true;
        if (n == had + 1 && had > 0 && h.Name == "conditions") h.Added = true;
        if (!begins || _off) return;
        if (Over(h)) { if (!Fresh(h)) h.Why = "a menu lay over them"; } else if (_clear > 1 || !Fresh(h)) Snap(h);
        Cover(h);
    }

    // Changes when the same rows stand in another order: an arrow was pressed, or an attribute went to another group
    private static string Order(Half h) => h.Name == "conditions" ? EditSearchOwn.Moved : EditSearchGroups.Order;

    // A menu, or a list of ours, over the rows. A tooltip stays where it is: that can be in the picture
    private static bool Over(Half h) => EditSearchPanel.Lies || EditSearchGroups.Asks || Fade.MenuOver(h.List.worldBound);

    private static bool Fresh(Half h) => h.Pieces[0].Ready;

    // ---- the picture ----

    private static void Snap(Half h)
    {
        foreach (var p in h.Pieces) p.Ready = false;
        if (!PageShot.Proven || PageShot.Off != null) { h.Why = "no pictures in this session"; return; }
        if (_root == null || PageShot.Screen(_root) is not { } screen) { h.Why = "FM's picture of its screens isn't there"; return; }
        float dots = PageShot.Dots(_root);
        for (int i = 0; i < h.Pieces.Count; i++)
        {
            var p = h.Pieces[i]; p.Of = h.Parts[i]();
            if (p.Of?.panel == null || p.Of.resolvedStyle.visibility == Visibility.Hidden && i > 0) continue;
            var a = p.Of.worldBound; var d = PagePictureRule.Dots(a.x, a.y, a.width, a.height, dots, screen.width, screen.height);
            if (d.W == 0) continue;
            if (p.Pic != null && (p.At.W != d.W || p.At.H != d.H || !p.Pic.IsCreated())) { p.Pic.Release(); UnityEngine.Object.Destroy(p.Pic); p.Pic = null; }
            p.Pic ??= PageShot.Make(_root, screen, d.W, d.H);
            PageShot.Also(screen, d, p.Pic); p.At = d; p.Ready = true;
        }
        if (!h.Pieces[0].Ready) h.Why = "they are out of sight";
    }

    private static void Cover(Half h)
    {
        if (!h.Pieces[0].Ready) return;
        float k = PageShot.Dots(_root); var o = h.Of.worldBound; var in_ = h.Of.resolvedStyle;
        foreach (var p in h.Pieces)
        {
            if (!p.Ready) continue;
            if (p.Pane == null)
            {
                p.Pane = new VisualElement { name = "olr-es-still", pickingMode = PickingMode.Ignore }; var z = p.Pane.style;
                z.position = Position.Absolute; z.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); z.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
                z.backgroundColor = KeyFindings.Hex(Olr.Tile);
            }
            // whole dots, as it was cut out; counted from inside the edge of the half
            var s = p.Pane.style;
            s.left = p.At.X / k - o.x - in_.borderLeftWidth; s.top = p.At.Y / k - o.y - in_.borderTopWidth; s.width = p.At.W / k; s.height = p.At.H / k;
            s.backgroundImage = new StyleBackground(Background.FromRenderTexture(p.Pic)); s.display = DisplayStyle.Flex;
            h.Of.hierarchy.Add(p.Pane);                          // last, so over what is beside it
        }
        h.Covered = true; Beat.Wake();
    }

    private static void Lift(Half h)
    {
        h.Covered = false;
        foreach (var p in h.Pieces) { p.Ready = false; if (p.Pane != null) p.Pane.style.display = DisplayStyle.None; }
    }

    // ---- each frame ----

    // A press anywhere on the page: how the rows stand now, for a menu that opens over them
    internal static void Pressed()
    {
        if (_off) return;
        try { foreach (var h in Halves) if (h.Stood && !h.Rule.Up && _clear > 1 && !Over(h)) Snap(h); }
        catch (Exception e) { Fault(e); }
    }

    internal static void Tick(float now)
    {
        if (Halves.Count == 0 || _faults > 2) return;
        try
        {
            Round();
            bool over = false;
            foreach (var h in Halves)
            {
                if (h.List.panel == null) { if (h.Rule.Up) { h.Rule.Ends(); Lift(h); } continue; }
                over |= Over(h);
                if (!h.Rule.Up)
                {
                    var at = h.List.worldBound; h.Seen = at == h.At ? h.Seen + 1 : 0; h.At = at;
                    h.Stands = Scroll(h)?.scrollOffset.y ?? 0f; h.Stood |= now - h.From > 1f;
                    continue;
                }
                Back(h);
                var (says, named) = Says(h);
                bool over_ = h.Rule.Goes(now, says, named), covered = h.Covered;
                if (covered && !h.Rule.Still && !over_) { Lift(h); h.Why = "after 2.5 s: one list came after the other"; }
                if (!over_) continue;
                Lift(h);
                if (!h.Stood) continue;
                Log($"{h.Name}: {h.Many} rows {(covered ? "stood still" : "were seen as they were filled" + (h.Why == "" ? "" : $" ({h.Why})"))} for {h.Rule.Took} frames, {h.Rule.Lists} lists, {(h.Rule.Whole ? "whole" : "not whole by then")}");
            }
            _clear = over ? 0 : _clear + 1;
        }
        catch (Exception e) { Fault(e); }
    }

    private static ScrollView Scroll(Half h) { try { return h.List.m_scrollView; } catch { return null; } }

    private static void Back(Half h)
    {
        if (!h.Stood || h.Name == "attributes" && EditSearchGroups.On || h.Stands <= 1f && !h.Added || Scroll(h) is not { } s) return;
        if (StillRule.Place(h.Stands, h.Added, s.contentContainer.layout.height - s.layout.height, s.scrollOffset.y) is { } to) s.scrollOffset = new Vector2(0, to);
    }

    // All that is seen in the rows, and where they stand. Nothing of that before each has its name: it is the first of what FM says of a rule
    private static (string Says, bool Named) Says(Half h)
    {
        if (h.Many == 0) return ("", true);
        var rows = h.List.Query<VisualElement>((string)null, Row).ToList(); int n = rows.Count; var seen = new bool[n]; bool any = false;
        for (int i = 0; i < n; i++)
        {
            if (!(seen[i] = rows[i].areAncestorsAndSelfDisplayed)) continue;          // not where a heading stands in its place
            any = true;
            if (string.IsNullOrWhiteSpace(rows[i].Q(Name, (string)null)?.TryCast<TextElement>()?.text)) return (null, false);
        }
        if (!any) return (null, false);
        var s = new StringBuilder();
        for (int i = 0; i < n; i++)
        {
            if (!seen[i]) { s.Append('|'); continue; }
            s.Append((int)rows[i].worldBound.y).Append(':');
            var words = rows[i].Query<VisualElement>((string)null, "unity-text-element").ToList();
            for (int k = 0; k < words.Count; k++) s.Append(words[k].areAncestorsAndSelfDisplayed ? words[k].TryCast<TextElement>()?.text : "-").Append('/');
        }
        return (s.ToString(), true);
    }
}
