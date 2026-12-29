using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.50.0: the mark of the open page in the list on the left, in the bar along the top and among the bookmarks (owner 29 Dec 2026, on 0.50: "Highlights need to follow the
// screen more fluidly throughout the game.", of the menus).
//
// FM lights a row or a tab once its page is ready: a pressed tab 0.1 to 0.25 s after the press, a row as long after Back, a link or Continue, and all at once somewhere else. And
// the picture of the page that is left (PagePicture) had the bar's tabs in it, with the old one lit, until the next page was whole.
//  * The mark is an element of its own that lies under the rows' and the tabs' words: the fill and the line FM's lit one had (navigation.uss, .olr-glides takes those off). It
//    goes from one to the next in 0.16 s; only its place on the screen is changed, nothing is laid out for it.
//  * It goes as the page is asked for, however that is: a row, a tab, a link, a bookmark, a shortcut, Back, Continue (PagePicture hears of all of them). Which row a page belongs to is
//    what FM goes by itself (its map of main pages and their tabs) where the page is ours or about nobody, and what FM lit for it the last time for every other. A page nothing is
//    known of: when FM says so. Which tab: the one under the mouse in a press, else the one with the page's number, where only one has it. FM's word counts in the end (GlideAim).
//  * A page with the same tabs keeps the bar as it is: no picture of it is put up (Stays), so its mark can go. For another set of tabs the mark waits with the picture,
//    and goes as the new tabs are there.
// After 0.51.0 (owner 29 Dec, on 0.51: "Menu highlights when transitioning to FM screens still stutter. The game handles loading to those screens poorly."). FM makes a page in single
// frames of 40 to 217 ms, the first of them 80 to 150 ms after the press: in the middle of the mark's way. Nothing of the screen can move in such a frame, so the two are kept apart:
//  * A row or a bookmark that is pressed: the mark goes quickly (GlideRule.Swift, 0.07 to 0.12 s) and FM is asked for the page as it is there (Then). A page that stands open is
//    there without FM's work and isn't waited with.
//  * A tab: FM opens it as the mouse comes up, 35 to 50 ms after it went down. The mark goes as it goes down.
//  * Back: FM waits 0.2 s for more presses by itself, and the mark is there by then.
//  * A page nothing in the menus was pressed for (a link, a shortcut, Continue): FM begins in the same frame. The mark is there with the page's picture, or goes once the page is there.
// [Views] MenuGlide. Log: "glide:".
internal static class Glide
{
    private const float Quick = 1.2f, Slow = 0.1f, Wide = 100f;
    private const string RowLit = "navigation-tab-portal-default-active-true", RowDark = "navigation-tab-portal-default-active-false", TabLit = "navigation-secondary-text-portal-default-active-true";

    // One mark on the screen
    internal sealed class Mark
    {
        public readonly GlideRule Rule = new(); public VisualElement El; private float _h = -1f, _w = -1f; private readonly bool _wide;
        // wide: its width goes with what it stands at. That is done by its scale: another width would have the whole bar laid out again in each frame
        public Mark(string look, bool wide) { _look = look; _wide = wide; }
        private readonly string _look;
        public void Into(VisualElement parent)
        {
            if (El == null)
            {
                El = new VisualElement { name = _look, pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform }; El.AddToClassList(_look);
                var s = El.style; s.position = Position.Absolute; s.left = 0f; s.top = 0f; s.opacity = 0f; s.transformOrigin = new StyleTransformOrigin(new TransformOrigin(0, 0, 0)); if (_wide) s.width = Wide;
            }
            if (El.hierarchy.parent?.Pointer == parent.Pointer) return;
            El.RemoveFromHierarchy(); parent.hierarchy.Add(El); El.SendToBack();      // under the words
        }
        public void Off() { El?.RemoveFromHierarchy(); El = null; _h = _w = -1f; Rule.Forget(); }
        public void Draw()
        {
            if (El == null) return; var a = Rule.At; var s = El.style; var own = El.layout; float x = a.X - (float.IsNaN(own.x) ? 0f : own.x), y = a.Y - (float.IsNaN(own.y) ? 0f : own.y);
            if (Math.Abs(_h - a.H) > 0.1f && a.H > 1f) { _h = a.H; s.height = a.H; }
            if (_wide) { if (a.W > 0f) s.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(a.W / Wide, 1f, 1f))); }
            else if (Math.Abs(_w - a.W) > 0.1f && a.W > 1f) { _w = a.W; s.width = a.W; }
            s.translate = new StyleTranslate(new Translate(x, y)); s.opacity = Rule.Alpha;
        }
        public void Step(float dt) { if (!Rule.Moving) return; Rule.Step(dt, Display.Pace); Draw(); }
    }

    private sealed class Row { public string Button; public VisualElement Setter, Frame; }
    private static readonly List<Row> Rows = new();
    private static readonly Mark List = new("olr-glide-row", false), Tabs = new("olr-glide-tab", true);
    internal static readonly Mark Book = new("olr-glide-mark", false);                     // among the bookmarks: Marks says where
    private static readonly GlideAim RowAim = new(), TabAim = new();
    private static readonly Dictionary<uint, string> Main = new();                          // a page's number and the row FM's map has it under
    private static readonly Dictionary<(uint, bool), string> Learned = new();              // what FM lit for a page the last time. True: it was ours
    private static readonly HashSet<uint> Silent = new();                                   // pages FM leaves the bar and the list as they are for
    private static readonly HashSet<uint> Strays = new();                                   // pages that changed the bar though it had a tab for them
    private static VisualElement _bar, _rail, _place, _tabs, _lit; private static IntPtr _map;
    private static float _look, _quick; private static int _notes, _faults; private static bool _off, _fresh, _stays;
    private static (uint Uid, bool Ours, bool Known, float At) _asked; private static string _title = "", _row; private static bool _told; private static float _pressed = -100f, _up = -100f;
    private static Action _then; private static float _thenAt, _waited, _tabAt = -1f, _withAt = -100f; private static bool _later, _snap;
    private static EventCallback<PointerDownEvent> _down; private static object _downKept;

    private static void Note(string s) { if (_notes++ < 40) Out.Line("glide: " + s); }
    private static float Now => Time.realtimeSinceStartup;
    internal static bool On => _bar != null && !_off && Rows.Count > 0;
    internal static bool Moving => _then != null || On && (List.Rule.Moving || Tabs.Rule.Moving || Book.Rule.Moving);
    // All of them are where they belong, as far as can be seen: what FM does now stops none of them
    internal static bool There => !On || List.Rule.There && Tabs.Rule.There && Book.Rule.There;
    // Marks: the open page is another one, and its mark waits as these do; and it came with the page's picture
    internal static bool Later => On && _later;
    internal static bool Pictured => Now - _withAt < 0.3f;
    // The page asked for last has the tabs that are in the bar: they stay in sight as they are
    internal static bool Stays => On && _stays && Now - _asked.At < 2f;

    private static void Fault(Exception e)
    {
        if (_faults++ < 4) Out.Line("glide: " + Settings.FirstLine(e.Message));
        if (_faults < 4) return;
        _off = true; try { Drop(); } catch { }
        Out.Line("glide: off for this session, FM lights its rows and tabs itself");
    }

    // ---- the bar and the list (Rail) -----------------------------------------------------------------------------------------------------------

    internal static void Take(VisualElement bar, VisualElement rail)
    {
        try
        {
            Drop(); _finds = 0; if (_off || !Settings.On("MenuGlide") || Settings.PartOff("glide")) return;
            _bar = bar; _rail = rail; Rows.Clear(); _fresh = true; _quick = Now + Quick;
            Find(now: Now);
            if (_down == null)
            {
                Action<PointerDownEvent> down = e => { try { Down(e); } catch (Exception x) { Fault(x); } };
                _down = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down); _downKept = down;
            }
            _bar.RegisterCallback(_down, TrickleDown.TrickleDown);
        }
        catch (Exception e) { Fault(e); }
    }

    internal static void Drop()
    {
        Lit(null); List.Off(); Tabs.Off(); Book.Off(); RowAim.Forget(); TabAim.Forget(); Rows.Clear();
        try { _bar?.RemoveFromClassList("olr-glides"); if (_down != null) _bar?.UnregisterCallback(_down, TrickleDown.TrickleDown); } catch { }
        _bar = _rail = _place = _tabs = null; _stays = _later = false; _tabAt = -1f;
    }

    internal static void NewSave() { Main.Clear(); Learned.Clear(); Strays.Clear(); Silent.Clear(); _map = IntPtr.Zero; RowAim.Forget(); TabAim.Forget(); _stays = _later = false; _then = null; }

    // Every row of the list, those of another job too. After a match FM has its bar up before the rows are in it: looked for again until all of them are known. Until there is one, FM's own
    // lit row is left as it is
    private static float _findAt; private static int _finds;
    private static void Find(float now)
    {
        _findAt = now + 0.25f; _finds++; Rows.Clear(); int all = 0;
        _rail.Query(null, "olr-nav-main").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(frame =>
        {
            all++; VisualElement setter = null; string button = ""; int up = 0;
            for (var e = frame; e != null && e.Pointer != _rail.Pointer && up < 9 && (setter == null || button == ""); e = e.hierarchy.parent, up++)
            {
                if (setter == null && (e.ClassListContains(RowLit) || e.ClassListContains(RowDark))) setter = e;
                if (button == "" && e.name is { } n && n.EndsWith("Button", StringComparison.Ordinal)) button = n;
            }
            if (setter != null && button != "") Rows.Add(new Row { Button = button, Setter = setter, Frame = frame });
        }));
        if (Rows.Count == all && all > 0 || _finds > 120) { _findAt = -1f; if (Rows.Count == 0) Note("no rows were found in the list: FM lights its own"); }
        if (Rows.Count == 0 || List.El != null) return;
        List.Into(_rail); _bar.AddToClassList("olr-glides");
    }

    // ---- a page is asked for --------------------------------------------------------------------------------------------------------------------

    // The page FM has named the bar and the list for, by its number
    internal static uint Named => Open;
    private static uint Open { get { try { return Marks.Module?.m_currentOpenPanel?.m_value?.ID ?? 0; } catch { return 0; } } }

    // Rail: the mouse goes down on a row. swift: FM waits for the mark
    internal static void Pressed(string button, bool swift)
    {
        if (!On) return;
        try { float now = _pressed = Now; _row = button; _stays = _later = false; RowAim.Aim(button, 0, 0, now); _quick = now + Quick; Look(now, swift); } catch (Exception e) { Fault(e); }
    }

    // Marks: a bookmark is pressed. Its page's row, where it is known, goes with it
    internal static void Ahead(uint uid, bool ours)
    {
        if (!On || uid == 0) return;
        try
        {
            string row = Learned.TryGetValue((uid, ours), out string was) ? was : ours && Map().TryGetValue(uid, out string of) ? of : null;
            if (row != null) Pressed(row, true); else { _row = null; _later = false; }
        }
        catch (Exception e) { Fault(e); }
    }

    // The mouse goes down on a tab
    private static void Down(PointerDownEvent e)
    {
        if (!On || e.button != 0 || e.pointerId != PointerId.mousePointerId || BarTabs.On || TabLists.Stale || !Rail.Beside || PagePicture.BarCovered != 0 || !Bar() || _tabs.style.visibility == Visibility.Hidden) return;
        var at = e.position; var p = new Vector2(at.x, at.y); float now = Now;
        foreach (var f in Frames())
        {
            if (!f.enabledInHierarchy || !f.worldBound.Contains(p) || Of(f) is not { Length: > 0 } tab) continue;
            if (Tabs.Rule.Of == Rail.PageName + "|" + tab) return;                                  // it is open
            _tabAt = _up = now; _later = false; TabAim.Aim(tab, 0, 0, now); _quick = now + Quick; Look(now, true); return;
        }
    }

    // What is to open once the mark is there: FM stops everything as it begins on it. Another press takes its place
    internal static void Then(Action open)
    {
        _then = null; _waited = 0f;
        if (There || Settings.PartOff("glide") || Settings.PartOff("glideopen")) { open(); return; }
        _then = open; _thenAt = Now; Beat.Wake();
    }
    internal static void Stop() => _then = null;
    internal static bool Due => _then != null && (There || Now - _thenAt >= GlideRule.Wait);
    // Probe, in every frame, behind the mark's step
    internal static void Go(float _) { var open = _then; _then = null; if (open == null) return; float now = Now; if (_frames > 0) _waited = now - _thenAt; _pressed = now; open(); }
    // It can't be opened any more: the mark goes back to where FM has it
    internal static void Not() { RowAim.Leave(); _quick = Now + Quick; }

    // PagePicture: the page asked for is there at once, as a picture of it. The mark comes with it
    internal static void With()
    {
        if (!On || !_later) return;
        try { _later = false; float now = _withAt = Now; _snap = true; Look(now); } catch (Exception e) { Fault(e); } finally { _snap = false; }
    }

    // PagePicture: FM is asked for that page, or goes back to it. key: what tells it from every other (MarkPages.Asks), null: not known; from: the same of the page that is open
    // waits: FM hasn't begun on it yet, and won't for 0.2 s; or it is only shown
    internal static void Asked(uint uid, string key, string from, bool waits = false)
    {
        if (!On || uid == 0) return;
        try
        {
            float now = Now; uint open = Open; bool ours = GlideWhose.Ours(key, MarkPages.Own); var main = Map();
            bool there = waits || uid == _asked.Uid && now - _asked.At < 0.6f && !_later || _tabAt >= 0f && now - _tabAt < 2f, listed = now - _pressed < 0.3f && _row != null;      // the mark is on its way or there
            _asked = (uid, ours, key != null, now); _told = false; _quick = now + Quick; _title = Rail.PageName;
            string row = listed ? _row : key == null || Silent.Contains(uid) ? null : Learned.TryGetValue((uid, ours), out string was) ? was : ours && main.TryGetValue(uid, out string of) ? of : null;
            if (row != null) RowAim.Aim(row, uid, open, now); else RowAim.Leave();
            string tab = Tab(uid, key, from); _stays = tab != "" && !Strays.Contains(uid);
            if (tab != "") TabAim.Aim(tab, uid, open, now); else TabAim.Leave();
            // after 0.51.0: FM begins now. A row's press has only the tab still to go, where the page has another one in the same bar
            bool goes = !there && (!listed || tab != "" && Tabs.Rule.Of != _title + "|" + tab), shows = PagePicture.Shows;
            _later = goes && !shows; _snap = goes && shows; Look(now); Beat.Wake();
        }
        catch (Exception e) { Fault(e); }
        finally { _snap = false; }
    }

    // Rail: FM has begun on a page. One it wasn't asked for as all others are (a talk that goes on in Messages): by its number, where that says all
    internal static void Begins(uint uid, bool whole)
    {
        if (!On || uid == 0 || uid == _asked.Uid || uid == Open) return;
        Asked(uid, whole ? uid.ToString() : null, null);
    }

    // FM's own map, of a club's manager: a main page's place in it is its row's in the list. Another job has other rows: what FM lit before then
    private static Dictionary<uint, string> Map()
    {
        var map = Marks.Module?.m_mainNavigationMap; if (map == null || map.Pointer == _map) return Main;
        _map = map.Pointer; Main.Clear(); Learned.Clear(); var all = map.m_map; if (all == null) return Main;
        int shown = 0; for (int i = 0; i < all.Length; i++) if (all[i] is { HideFromNavBar: false }) shown++;
        if (shown != RailCards.Pages.Length || Rows.FindIndex(r => r.Button == RailCards.Pages[^1].Button) < 0) { Note($"FM's map has {shown} main pages, the list {Rows.Count} of {RailCards.Pages.Length}: what FM lights is learned"); return Main; }
        int at = 0;
        for (int i = 0; i < all.Length; i++)
        {
            if (all[i] is not { HideFromNavBar: false } m) continue;
            string button = RailCards.Pages[at++].Button;
            if (m.PanelID is { } own) Main.TryAdd(own.ID, button);
            if (m.PanelSubTabsList?.m_submenus is not { } tabs) continue;
            for (int k = 0; k < tabs.Count; k++)
            {
                if (tabs[k] is not { } t) continue;
                if (t.PropertyValue is { } p && p.PanelUID != 0) Main.TryAdd(p.PanelUID, button);
                for (int c = 0; t.ChildList != null && c < t.ChildList.Count; c++) if (t.ChildList[c]?.PropertyValue is { } q && q.PanelUID != 0) Main.TryAdd(q.PanelUID, button);
            }
        }
        Note($"{Main.Count} pages under {at} rows in FM's map");
        return Main;
    }

    // The tab in the bar for that page, "": none, or not known
    private static string Tab(uint uid, string key, string from)
    {
        if (BarTabs.On || TabLists.Stale || !Bar() || _tabs.style.visibility == Visibility.Hidden) return "";
        if (UnityEngine.InputSystem.Mouse.current is { } mouse && (mouse.leftButton.isPressed || mouse.leftButton.wasReleasedThisFrame || Now - _up < 0.12f))
        {
            var at = PointerDeviceState.GetPointerPosition(0, ContextType.Player); var p = new Vector2(at.x, at.y);
            if (Rail.Strip.Contains(p)) foreach (var f in Frames()) if (f.worldBound.Contains(p) && Of(f) != "") return Of(f);
        }
        if (key == null || !GlideWhose.Same(key, from, MarkPages.Own) || Marks.Module?.m_currentSubtabsList is not { m_builtSubmenus: { } tabs }) return "";
        string name = ""; int of = 0;
        for (int i = 0; i < tabs.Count; i++)
        {
            if (tabs[i] is not { PropertyValue: { } t } tab) continue;
            bool has = t.PanelUID == uid; for (int c = 0; !has && tab.ChildList != null && c < tab.ChildList.Count; c++) has = tab.ChildList[c]?.PropertyValue?.PanelUID == uid;
            if (has) { of++; name = t.TranslationString ?? ""; }
        }
        if (of != 1 || name == "") return "";
        foreach (var f in Frames()) if (Of(f) is { Length: > 0 } s && !TabRule.Other(s, name)) return s;
        return "";
    }

    // ---- where they are -------------------------------------------------------------------------------------------------------------------------

    private static bool Bar()
    {
        if (_tabs?.panel == null) _tabs = _bar.Q("SecondaryTabsList", (string)null);
        if (_place?.panel == null) _place = _bar.Q("SecondaryNavigationTabs", (string)null)?.hierarchy.parent;      // where BarTabs puts its own too
        if (_tabs == null || _place == null) return false;
        Tabs.Into(_place); return true;
    }

    private static List<VisualElement> Frames()
    {
        var o = new List<VisualElement>();
        _tabs.Query(null, "olr-nav-sub").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e => { if (Shows(e)) o.Add(e); }));
        return o;
    }
    // Of the kinds of tab FM has in each place one shows, and of the places it keeps only those in use
    private static bool Shows(VisualElement e)
    {
        for (; e != null && e.Pointer != _tabs.Pointer; e = e.hierarchy.parent) if (e.style.display == DisplayStyle.None) return false;
        return true;
    }
    private static string Of(VisualElement frame) => frame.Q(null, "secondary-navigation-tab-text")?.TryCast<TextElement>()?.text ?? "";

    // The tab FM shows as the open one, or the one of a page that has its own in the bar
    private static VisualElement LitTab()
    {
        if (BarTabs.On) return BarTabs.LitFrame;
        VisualElement hit = null;
        _tabs.Query(null, TabLit).ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(e =>
        {
            if (hit != null || !Shows(e)) return;
            e.Query(null, "olr-nav-sub").ForEach((Il2CppSystem.Action<VisualElement>)(Action<VisualElement>)(f => { if (hit == null && Shows(f)) hit = f; }));
        }));
        return hit;
    }

    private static GlideRule.Box Place(VisualElement at, VisualElement within)
    {
        var a = at.worldBound; var p = within.WorldToLocal(new Vector2(a.xMin, a.yMin)); var q = within.WorldToLocal(new Vector2(a.xMax, a.yMax));
        return new GlideRule.Box(p.x, p.y, q.x - p.x, q.y - p.y);
    }

    // In each beat while something may change, else ten times a second
    internal static void Tick(float now)
    {
        if (_bar == null || _off) return;
        try
        {
            if (_findAt >= 0f && now >= _findAt) Find(now);
            if (!On) return;
            if (UnityEngine.InputSystem.Mouse.current is { } m && (m.leftButton.isPressed || m.leftButton.wasReleasedThisFrame)) { _up = now; _quick = Math.Max(_quick, now + 0.3f); }
            // let go of beside the tab, or FM keeps its page: back to the open one
            if (_tabAt >= 0f && now - _up > 0.3f) { bool came = _asked.At >= _tabAt; _tabAt = -1f; if (!came) { TabAim.Leave(); _quick = Math.Max(_quick, now + 0.3f); } }
            if (now < _quick || _later || now >= _look) Look(now);
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Look(float now, bool swift = false)
    {
        _look = now + Slow; if (_rail?.panel == null) return;
        if (!Rail.Beside) { _fresh = true; _later = false; return; }       // a match, a page that fills the screen: it is where it belongs when the list is back
        // FM is making the page, or it isn't in sight yet. But the mark doesn't stay behind under the words of another set of tabs
        if (_later && GlideRule.Holds(now - _asked.At, PagePicture.Moving || PageStay.Moving || Fade.Waits) && (PagePicture.BarCovered != 0 || _title == "" || Rail.PageName is "" or null || Rail.PageName == _title)) return;
        _later = false;
        uint open = Open;
        // the list
        Row lit = null; foreach (var r in Rows) if (r.Setter.ClassListContains(RowLit) && Rail.Up(r.Frame)) { lit = r; break; }
        bool was = RowAim.On; string row = RowAim.Look(lit?.Button, open, now);
        if (was && !RowAim.On && open != _asked.Uid && now - _asked.At >= GlideAim.Late && RowAim.What != row) Silent.Add(_asked.Uid);
        if (was && !RowAim.On) Tell(lit?.Button ?? "", now); else if (!was && !_told && open == _asked.Uid && now - _asked.At > GlideAim.Same) Tell(lit?.Button ?? "", now);
        Row to = null; if (row != "") foreach (var r in Rows) if (r.Button == row && Rail.Up(r.Frame)) { to = r; break; }      // FM has a row for Home in each job's list
        if (to != null) List.Rule.To(row, Place(to.Frame, _rail), _fresh || _snap, swift); else List.Rule.None();
        Lit(to?.Frame);
        // the bar. While a picture of it is up: with the old tabs the mark stays with them, with the new ones it is there already
        int covered = PagePicture.BarCovered;
        if (covered != 1 && Bar())
        {
            if (!BarTabs.On && (_tabs.style.visibility == Visibility.Hidden || !Rail.Up(_tabs))) { TabAim.Forget(); Tabs.Rule.Forget(); }      // the page has no tabs: nothing stays behind in the empty bar
            else
            {
                var fm = LitTab(); string name = fm == null ? "" : Of(fm), title = Rail.PageName;
                string tab = BarTabs.On ? name : TabAim.Look(name, open, now); VisualElement at = tab == name ? fm : null;
                if (at == null && tab != "") foreach (var f in Frames()) if (Of(f) == tab) { at = f; break; }
                if (_stays && _title != "" && title != "" && title != _title && now - _asked.At < Quick) { _stays = false; if (Strays.Add(_asked.Uid)) Note($"{_asked.Uid} has a tab in \"{_title}\" and is in \"{title}\""); }
                if (at != null) Tabs.Rule.To(title + "|" + tab, Place(at, _place), _fresh || _snap || covered == 2, swift); else Tabs.Rule.None();
            }
        }
        _fresh = false;
        List.Draw(); Tabs.Draw();
    }

    // FM has said which row the page asked for last is in
    private static void Tell(string fm, float now)
    {
        if (_told || _asked.Uid == 0) return; _told = true;
        if (!_asked.Known || now - _asked.At > GlideAim.Late || Open != _asked.Uid) return;      // nothing came of it, or another page did
        var of = (_asked.Uid, _asked.Ours); bool known = Learned.TryGetValue(of, out string was);
        if (!known || was != fm) Note($"{_asked.Uid}{(_asked.Ours ? "" : " of another")} is in {(fm == "" ? "no row" : fm)}{(RowAim.What == fm ? ", as thought" : known ? $", not in {(was == "" ? "none" : was)}" : "")}");
        Learned[of] = fm;
    }

    // Its picture is as bright as its words
    private static void Lit(VisualElement frame)
    {
        if (_lit?.Pointer == frame?.Pointer) return;
        try { _lit?.RemoveFromClassList("olr-lit"); frame?.AddToClassList("olr-lit"); } catch { }
        _lit = frame;
    }

    // In every frame while one of them moves
    internal static void Between(float _)
    {
        try { if (!On) return; float dt = Beat.Step; bool moves = List.Rule.Moving || Tabs.Rule.Moving || Book.Rule.Moving; List.Step(dt); Tabs.Step(dt); Book.Step(dt); Went(moves); } catch (Exception e) { Fault(e); }
    }

    // For the log: how evenly it went. A frame's length is known in the next one
    private static int _frames, _ways; private static float _took, _longest;
    private static void Went(bool moves)
    {
        if (!moves) return;
        if (_frames++ > 0) { float dt = Time.unscaledDeltaTime; _took += dt; _longest = Math.Max(_longest, dt); }
        if (List.Rule.Moving || Tabs.Rule.Moving || Book.Rule.Moving) return;
        if (_then != null) _waited = Now - _thenAt;
        if (_ways++ < 60) Out.Line($"glide: there after {_frames} frames in {_took * 1000:0} ms, the longest {_longest * 1000:0} ms{(_waited > 0f ? $"; FM waited {_waited * 1000:0} ms for it" : "")}");
        _frames = 0; _took = _longest = _waited = 0f;
    }
}
