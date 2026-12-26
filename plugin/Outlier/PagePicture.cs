using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.39.1 (Nathan 26 Dec 2026, on 0.39.1: "Have every screen react how Messages>Home feels. Have it feel like home>messages if that's not possible." and
// of the side list: "Better, but it's still not smooth when FM menus are opened."): a page of the side list is there at once.
//
// Messages to Home is at once because Home never went away. FM makes every other page anew at each visit: 0.09 to 0.2 s until it has it and one frame of 0.05 to 0.27 s in
// which it fills it, so 0.17 s for Messages and 0.3 to 0.55 s for Squad, Tactics, Fixtures and Competitions (his log). That can't be made shorter from outside, and
// a page FM has closed can't be kept (its own navigation, the news and Continue let go of it then). So what is kept is a picture of it, as it was last seen: it comes
// in as the mouse goes down on the row, FM makes the page under it, and once that is there whole the picture fades away over it.
//  * The picture is what Unity draws: the panel of FM's screens is drawn once more, into a picture instead of onto the screen (UIElementsRuntimeUtility.RenderPanel
//    with a target, as Unity does it itself for a panel that has one). Nothing is laid out or worked out for that. It stays on the graphics card.
//  * Taken when nothing moves: a moment after a page was opened from the list, and again as the mouse comes back to the list, with what was changed on the page meanwhile.
//    Never in the frame of a press.
//  * Only for pages opened from the list: those are always your own club's. The first visit goes as before (PageStay).
//  * Home, Tactics, Training and Recruitment that stand open under another page need none (HomeTurn).
//  * The last Most pages visited. All of them go when a match begins, another save is loaded, or the colours or the size of the screen change.
// While it is up no click reaches the page under it. Whatever fails, the pages come as without this. [Views] PagePictures. Log: "pagepicture:".
internal static class PagePicture
{
    private const string Part = "pagepicture", Home = "PortalScreen", HomeRow = "PortalButton", MessagesRow = "OlrMessagesButton";
    private const int Most = 8;
    private const float LookEvery = 0.1f, Inner = 0.4f;     // Inner: parts of the page that still come on by themselves are waited for this long
    // what lies over the pages, by FM's names of its layers
    internal static readonly string[] Over = { "Menu", "Card", "CardBody", "ModalDialog", "LoadingScreen", "ProcessingCard", "ProfanityLoadingScreen" };

    private sealed class Pic { public string Row, Name; public RenderTexture Of; public (int X, int Y, int W, int H) At; public int ScreenW, ScreenH, Colours; public float Taken, Used; }

    private static readonly List<Pic> Pics = new();
    private static readonly PagePictureRule Rule = new();
    private static readonly VisualElement[] Panes = new VisualElement[2];       // the one that is up, and one it came over
    private static readonly Dictionary<IntPtr, (string Row, string Name)> Rows = new();     // the pages opened from the list, by where they are
    private static VisualElement _root; private static VisualElement[] _layers = Array.Empty<VisualElement>();
    private static Pic _up;
    private static bool _broken, _looked, _in, _comes;      // _comes: the mouse has come to the list, and nothing was taken for that yet
    private static string _row = "", _unlike = ""; private static float _pressed = -100f, _openedAt = -200f, _there, _look, _still, _fresh = -1f, _long, _by;
    private static IntPtr _top; private static int _frames, _notes, _takes;

    private static void Note(string s) { if (_notes++ < 200) Out.Line($"{Part}: {s}"); }
    private static bool On => !_broken && Settings.On("PagePictures") && !Settings.PartOff(Part);
    private static bool Resting => Closing.Gone || MatchMode.Live || League.BeforeCareer || ContinueCard.On || !Fade.HoldsPages;

    // A page FM shows now needn't fade in: it lies under its picture
    internal static bool Covers => _up != null && Rule.Shields;
    internal static bool Moving => _up != null;
    // On its way out, for the log: that is to go evenly
    internal static bool Even => _up != null && Rule.At == PagePictureRule.Is.Leaves;

    // ---- a press on a row of the list ------------------------------------------------------------------------------------------------------------

    // Rail, before FM hears of it
    internal static void Press(string row)
    {
        if (_broken) return;
        try
        {
            _row = row; _pressed = Time.realtimeSinceStartup;
            Pic was = _up;
            if (was == null && Layers() && Top() is { } open && Rows.TryGetValue(open.Pointer, out var o) && o.Row == row && o.Name == open.name) { _pressed = -100f; return; }      // it is open: nothing comes of it
            if (was != null && was.Row == row) return;                    // pressed again: it is on its way
            var pic = On && !Resting && row != MessagesRow && Layers() ? Pics.Find(p => p.Row == row) : null;
            if (pic != null && !Fits(pic)) { Free(pic); pic = null; }
            var top = pic == null ? null : Top();
            if (pic == null || top == null || top.name == pic.Name && was == null || HomeTurn.Stands(row) || Windows()) { if (was != null) Rule.Go("another row was pressed"); return; }
            Show(pic);
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Show(Pic pic)
    {
        if (Panes[0] == null || _root.Pointer != Panes[0].hierarchy.parent?.Pointer)
            for (int i = 0; i < 2; i++) { Panes[i]?.RemoveFromHierarchy(); Panes[i] = Pane(); }
        // over the pages, under FM's cards and windows
        int at = 0; foreach (var l in _layers) at = Math.Max(at, _root.hierarchy.IndexOf(l) + 1);
        if (_up != null) { (Panes[0], Panes[1]) = (Panes[1], Panes[0]); if (Panes[1].style.opacity.value < 1f) Panes[1].style.opacity = Rule.Alpha; } else Hide(Panes[1]);
        var e = Panes[0]; e.RemoveFromHierarchy(); Panes[1].RemoveFromHierarchy();
        at = Math.Min(at, _root.hierarchy.childCount);
        _root.hierarchy.Insert(at, Panes[1]); _root.hierarchy.Insert(at + 1, e);
        float k = Dots(); var r = _root.worldBound; var s = e.style;
        s.left = pic.At.X / k - r.x; s.top = pic.At.Y / k - r.y; s.width = pic.At.W / k; s.height = pic.At.H / k;
        s.backgroundImage = new StyleBackground(Background.FromRenderTexture(pic.Of)); s.opacity = 0f; s.display = DisplayStyle.Flex; e.pickingMode = PickingMode.Position;
        _up = pic; pic.Used = _pressed; _there = 0f; _by = 0f; _long = 0f; _frames = 0;
        Rule.Begin();
        Beat.Wake();
    }

    private static VisualElement Pane()
    {
        var e = new VisualElement { name = "olr-page-picture", pickingMode = PickingMode.Ignore }; var s = e.style;
        s.position = Position.Absolute; s.display = DisplayStyle.None; s.opacity = 0f;
        s.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100)); s.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
        _root.hierarchy.Add(e);
        return e;
    }
    private static void Hide(VisualElement e)
    {
        if (e == null) return;
        e.style.display = DisplayStyle.None; e.style.opacity = 0f; e.style.backgroundImage = new StyleBackground(StyleKeyword.None); e.pickingMode = PickingMode.Ignore;
    }

    // Fade, for every page FM announces. One that comes after a press on a row, by the name that row's page has, was opened from the list; every other one was opened by
    // something else and may be about another club or player. (FM uses the place of a page that is gone again.)
    internal static void Opened(VisualElement element)
    {
        if (_broken || element == null) return;
        try
        {
            if (Pics.Count > 0 && element.name?.Contains("Preferences") == true) { Clear("Preferences was opened"); return; }
            int up = 0; VisualElement page = null;
            for (var a = element; a != null && up < 6; page = a, a = a.hierarchy.parent, up++)
            {
                if (a.name is not ("MenuBody" or "ReportBody" or "Report")) continue;
                if (page == null) return;
                float now = Time.realtimeSinceStartup; string row = PagePictureRule.RowOf(page.name);
                if (now - _pressed < 2f && _openedAt < _pressed)
                {
                    if (row == "" || row == _row) _openedAt = now;       // the row's own, or what FM opened in its place
                    if (row != _row) Unlike($"{_row} opened #{page.name}");
                }
                else if (now - _openedAt > 0.25f) row = "";              // not from the list
                if (row == "") { Rows.Remove(page.Pointer); return; }
                if (Rows.Count > 60) Rows.Clear();
                Rows[page.Pointer] = (row, page.name);
                return;
            }
        }
        catch (Exception x) { Fail(x); }
    }

    // ---- in every frame while one is up ----------------------------------------------------------------------------------------------------------

    public static void Between()
    {
        if (_up == null) return;
        try
        {
            float dt = Time.unscaledDeltaTime, now = Time.realtimeSinceStartup;
            _frames++; if (_frames > 1 && dt > _long) { _long = dt; _by = now; }
            if (_root?.panel == null || ContinueCard.On || MatchMode.Live) Rule.Go("the game went on");
            var (whole, other) = Whole(now);
            if (whole && _there <= 0f) _there = now;
            Rule.Look(dt, _openedAt > _pressed, other, whole, Display.Pace);
            if (Rule.At == PagePictureRule.Is.Off) { Told(now); Down(); return; }
            Panes[0].style.opacity = Rule.Alpha;
            if (Rule.At != PagePictureRule.Is.Comes && Panes[1].style.display.value != DisplayStyle.None) Hide(Panes[1]);
            if (!Rule.Shields && Panes[0].pickingMode != PickingMode.Ignore) Panes[0].pickingMode = PickingMode.Ignore;
        }
        catch (Exception x) { Fail(x); }
    }

    // Is the page FM was asked for there, all of it? Or another one in its place
    private static float _seen;
    private static (bool Whole, bool Other) Whole(float now)
    {
        if (_openedAt < _pressed || Top() is not { } top || Fade.Seen(top) < 1f) { _seen = 0f; return default; }
        if (top.name != _up.Name) { _seen = 0f; return (false, now - _openedAt >= PagePictureRule.Else); }      // for a while it is the page that is left
        if (top.name == Home && !HomeSite.There) { _seen = 0f; return default; }
        if (_seen <= 0f) _seen = now;
        return (now - _seen >= Inner || !PageStay.Moving && !HomeTurn.Holds && !Fade.Under(top), false);
    }

    private static void Told(float now)
    {
        string Ms(float at) => at <= 0f ? "never" : $"{(at - _pressed) * 1000:0} ms";
        Note($"{_up.Row}: up at the press, #{_up.Name} whole under it after {Ms(_there)}, gone after {(now - _pressed) * 1000:0} ms and {_frames} frames; longest frame {_long * 1000:0} ms, ended at {Ms(_by)}{(Rule.Why == "" ? "" : $" ({Rule.Why})")}");
    }

    private static void Down() { _up = null; Rule.End(); Hide(Panes[0]); Hide(Panes[1]); _still = Time.realtimeSinceStartup; }

    // ---- taking one ------------------------------------------------------------------------------------------------------------------------------

    // Once a beat, and what it looks at ten times a second
    public static void Tick(float now)
    {
        if (_broken || _up != null || now < _look) return;
        _look = now + LookEvery;
        try
        {
            if (MatchMode.Live) { Clear("a match"); return; }
            bool list = Rail.MouseIn;
            if (list && !_in) _comes = true; else if (!list) _comes = false;
            _in = list;
            if (!On || Resting || !Rail.Beside || !Layers() || PageStay.Moving || HomeTurn.Holds || Fade.Busy || Probe.Fading) { _still = now; return; }
            var top = Top();
            if (top == null) { _still = now; return; }
            if (top.Pointer != _top) { _top = top.Pointer; _still = now; _fresh = -1f; _comes = false; return; }
            string row = top.name == Home ? HomeRow : Rows.TryGetValue(top.Pointer, out var r) && r.Name == top.name ? r.Row : null;
            if (row == null || row == MessagesRow || !PagePictureRule.Due(now - _still, _fresh < 0f ? -1f : now - _fresh, _comes) || Covered()) return;
            _comes = false; _fresh = now;
            var kept = Pics.Find(p => p.Row == row);
            if (kept == null || !Scrolled(top)) Take(row, top, kept, now);
        }
        catch (Exception x) { Fail(x); }
    }

    private static void Take(string row, VisualElement page, Pic pic, float now)
    {
        var panel = _root.panel?.TryCast<BaseRuntimePanel>();
        string why = panel == null ? "FM's screens are not drawn as expected" : panel.drawsInCameras ? "a camera draws FM's screens" : panel.targetTexture != null ? "FM's screens are drawn into a picture already"
            : panel.panelRenderer?.forceGammaRendering == true ? "FM's screens are drawn in other colours" : null;
        if (why != null) { _broken = true; Note("off: " + why); return; }
        int w = Screen.width, h = Screen.height; float k = Dots(); var a = Rail.Pages;
        var d = PagePictureRule.Dots(a.x, a.y, a.width, a.height, k, w, h);
        if (d.W == 0) { Unlike($"the pages have no size: {a.width:0} x {a.height:0}"); return; }
        if (pic != null && !Fits(pic)) { Free(pic); pic = null; }
        if (pic == null)
        {
            while (Pics.Count >= Most) Free(Pics.OrderBy(p => Math.Max(p.Used, p.Taken)).First());
            pic = new Pic { Row = row, At = d, ScreenW = w, ScreenH = h, Colours = Theme.Version };
            pic.Of = new RenderTexture(d.W, d.H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "olr-page-picture", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            Pics.Add(pic);
        }
        BlackBox.Made("pagepicture");
        float began = Time.realtimeSinceStartup;
        var before = RenderTexture.active; var all = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        try
        {
            RenderTexture.active = all;
            GL.Clear(true, true, Color.black);                    // what is behind FM's screens
            try { panel.targetTexture = all; UIElementsRuntimeUtility.RenderPanel(panel, true); } finally { panel.targetTexture = null; }
            var p = PagePictureRule.Part(d, w, h);
            Graphics.Blit(all, pic.Of, new Vector2(p.ScaleX, p.ScaleY), new Vector2(p.X, p.Y));
        }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(all); }
        pic.Name = page.name; pic.Taken = now;
        if (_takes++ < 12) Note($"{row}: a picture of #{page.name}, {d.W} x {d.H}, in {(Time.realtimeSinceStartup - began) * 1000:0.0} ms; {Pics.Count} kept");
        if (!_looked)
        {
            _looked = true; float light = Light(pic.Of);          // once: is there anything in it?
            if (light < 0.01f) { _broken = true; Clear("nothing in it"); Note($"off for this session: the first picture is empty ({light:0.000})"); }
        }
    }

    // How bright it is, from a few dots of it
    private static float Light(RenderTexture of)
    {
        var small = RenderTexture.GetTemporary(16, 16, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try
        {
            Graphics.Blit(of, small); RenderTexture.active = small;
            t = new Texture2D(16, 16, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, 16, 16), 0, 0); t.Apply();
            float most = 0f; for (int x = 0; x < 16; x++) for (int y = 0; y < 16; y++) most = Math.Max(most, t.GetPixel(x, y).maxColorComponent);
            return most;
        }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }

    // ---- what is on the screen -------------------------------------------------------------------------------------------------------------------

    private static bool Layers()
    {
        var root = Rail.Holder; if (root == null) return false;
        if (_root != null && _root.Pointer == root.Pointer && _layers.Length > 0 && _layers[0].panel != null) return true;
        if (_up != null) Down();
        _root = root; Rows.Clear(); _top = IntPtr.Zero;
        _layers = new[] { "MenuBody", "ReportBody", "Report" }.Select(n => root.Q(n, (string)null)).Where(e => e != null && e.hierarchy.parent?.Pointer == root.Pointer).ToArray();
        if (_layers.Length == 0) Unlike("FM's layers were not found");
        return _layers.Length > 0;
    }

    // The uppermost page
    private static VisualElement Top()
    {
        for (int l = _layers.Length - 1; l >= 0; l--)
            for (int i = _layers[l].hierarchy.childCount - 1; i >= 0; i--)
                if (_layers[l].hierarchy[i] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return e;
        return null;
    }

    // Something lies over the pages: a tooltip, a menu, a card, a window. It would be in the picture
    private static bool Covered()
    {
        return Tip.Up || Fade.Floats || Hover.Moving || Windows();
    }
    private static bool Windows()
    {
        for (int i = _root.hierarchy.childCount - 1; i >= 0; i--)
        {
            if (_root.hierarchy[i] is not { } l || Array.IndexOf(Over, l.name) < 0) continue;
            for (int n = l.hierarchy.childCount - 1; n >= 0; n--) if (l.hierarchy[n] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return true;
        }
        return false;
    }

    // One of the page's lists isn't at its top
    private static bool Scrolled(VisualElement page)
    {
        bool any = false;
        page.Query(null, "unity-scroller--vertical").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (!any && e.TryCast<Scroller>() is { } s && s.value > s.lowValue + 1f && ClubStage.Showing(e)) any = true;
        }));
        return any;
    }

    private static float Dots() { float k = _root.panel?.TryCast<BaseVisualElementPanel>()?.scaledPixelsPerPoint ?? 0f; return k > 0f ? k : 1f; }
    private static bool Fits(Pic p)
    {
        if (p.Of == null || !p.Of.IsCreated() || p.Colours != Theme.Version || p.ScreenW != Screen.width || p.ScreenH != Screen.height) return false;
        var a = Rail.Pages; return PagePictureRule.Dots(a.x, a.y, a.width, a.height, Dots(), p.ScreenW, p.ScreenH) == p.At;
    }

    private static void Unlike(string s) { if (_unlike != s) { _unlike = s; Note(s); } }
    private static void Free(Pic p) { Pics.Remove(p); if (p.Of != null) { p.Of.Release(); UnityEngine.Object.Destroy(p.Of); p.Of = null; } }
    // Their rows in Preferences may have changed how every page looks
    internal static void Clear(string why)
    {
        if (_up != null) Down();
        if (Pics.Count == 0) return;
        Note($"{Pics.Count} let go: {why}");
        while (Pics.Count > 0) Free(Pics[^1]);
    }

    public static void NewSave() { try { Clear("another save"); } catch { } Rows.Clear(); _pressed = -100f; _top = IntPtr.Zero; _fresh = -1f; }

    // Whatever failed, nothing of it stays on the screen
    private static void Fail(Exception x)
    {
        _broken = true;
        try { Down(); } catch { }
        try { Clear("a fault"); } catch { }
        foreach (var p in Panes) try { p?.RemoveFromHierarchy(); } catch { }
        Out.Line($"{Part}: off for this session: {Hover.FirstLine(x.Message)}");
    }
}
