using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.Input;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The archive of messages on FM's Messages page (drawing of 2 Jan 2027, "Build it as drawn"; ArchivePlan draws, MessageKeep has the book).
//  * In the inbox: the switch in the title row of FM's list, and "Archive" in the sender's header. Both float over FM's page in hosts of their own, where FM's own parts stand now, so nothing in FM's
//    page is moved; where one isn't found, or has no room, it isn't shown.
//  * "Archive" reads the message once more, takes a picture of its cards out of the picture FM draws its screens into (PageShot), part by part where they are higher than the page, and only then takes it
//    out of the list. A message that waits for a decision can't be archived: FM keeps asking for it.
//  * The archive lies over FM's list. While FM still has a message it opens its own beside it, with everything in it live (owner 2 Jan 2027, on 0.60.2: "the message can't be interacted with by way of
//    player clicks/hovers"): FM's own row is pressed for it, under the archive, after FM's "All" where another of its tabs is up. Only what was pressed is opened so, nothing by itself: FM takes it as read.
//  * Only what FM no longer has is shown as it was kept, over FM's message. A name in it is a link only where FM's record under it still has that name: a player who has left the game may have given
//    their number to somebody else. Whom it names stands under it too, each with their picture, FM's card for a player, and a way of its own to open them.
//  * The archive goes as soon as FM opens another message by itself, and comes back after a name pressed in it.
// Log: "archive:". Off with [Views] MessageArchive.
internal static class ArchivePage
{
    private const uint Messages = 3199626752;           // PortalMessagesTool
    private static bool _broken; private static int _faults;
    private static bool Wanted => !_broken && MessageKeep.On && !MatchMode.Live && !League.BeforeCareer;
    internal static bool Up { get; private set; }       // Messages is open: what is missing is read without waiting for a quiet moment

    // FM's parts
    private static MessagesStreamedObjectList _list; private static VisualElement _listCard, _head, _tabs, _acts, _msgCard, _base, _time; private static PortalPage.View _view; private static float _find, _findMsg;
    private static TypedValue _item; private static int _uid, _seen; private static bool? _priority, _answered; private static float _askAt, _itemAt, _openAt; private static ClubAsk _ask;

    // what floats
    private sealed class Part_ { public VisualElement Host; public ClubView View; public string Sig = ""; public bool Shown; }
    private static Part_ _switch, _button, _page;

    internal static void NewSave() { try { Leave(); } catch { } _list = null; _listCard = _head = _tabs = _acts = _msgCard = _base = _time = null; _view = null; _uid = 0; _item = null; Up = false; _season = null; _back = null; _named = null; }

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            bool up = Wanted && Rail.OpenPage() == Messages; if (up && !Up) MessageKeep.Came(); Up = up;
            if (!up) { if (_page != null) Away(now); if (_switch != null || _button != null || _page != null || _shot != null || _going != null) Leave(); return; }
            if (!Find(now)) { if (_going != null && now - _going.From < 3f) return; Gone(ref _switch); Gone(ref _button); if (_page != null) Close(); return; }      // FM's other tab is on its way
            Item(now); Shooting(now); Opening(now); if (_back != null) Again(now);
            if (_page != null) { Archive(now); if (_page == null) return; if (_f.Live) Button(now); else Hide(_button); } else { Switch(); Button(now); }
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults; Out.Line($"archive: {(_broken ? "its page is off for this session" : "the page was put away")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { Leave(); } catch { }
        }
    }

    private static void Leave() { Close(); Stop(); Gone(ref _switch); Gone(ref _button); _ask?.End(); _ask = null; _going = null; }
    private static void Hide(Part_ p) { if (p is not { Shown: true }) return; p.Shown = false; p.Host.style.display = DisplayStyle.None; }

    // The page was left with the archive open: a name was pressed in it, most of the time. Coming back soon, it stands as it was
    private sealed class Left_ { public string Key = "", Season = "", Find = "", Day = ""; public bool Mine, Live; public int Kind; public float At; }
    private static Left_ _back;
    private static void Away(float now)
    {
        if (_f is not { } f) return; if (_named != null) { MessageKeep.Note($"a name pressed {_named} opened a page after {(now - _namedAt) * 1000:0} ms"); _named = null; }
        _back = f.Sel == null ? null : new Left_ { Key = f.Sel.Key, Season = f.Season, Find = f.Find, Mine = f.Mine, Kind = f.Kind, Live = f.Live, At = now, Day = DayWatch.Date ?? "" };
    }
    private static void Again(float now)
    {
        var b = _back; if (now - b.At > 120f || _page != null || b.Day != (DayWatch.Date ?? "")) { _back = null; return; } if (MessageKeep.Book?.Of(b.Key) is not { } m) { if (MessageKeep.Book != null) _back = null; return; }
        if (b.Live && MessageKeep.Of(_uid)?.Key != b.Key) { if (_uid != 0 && MessageKeep.Of(_uid) != null) _back = null; return; }
        _back = null; Open(); if (_f is not { } f) return; f.Mine = b.Mine; f.Kind = b.Kind; f.Season = b.Season; f.Find = b.Find; Fresh(); if (!b.Live) Choose(m, false);
    }
    private static void Gone(ref Part_ p) { if (p == null) return; var q = p; p = null; try { q.View.Dispose(); } catch { } try { q.Host.RemoveFromHierarchy(); } catch { } }

    // ---- FM's page ---------------------------------------------------------------------------------------------------------------------------------------------------

    private static bool Find(float now)
    {
        if (_list?.panel == null || _base?.panel == null || !ClubStage.Showing(_list))
        {
            _list = null; if (now < _find) return false; var held = _base; _find = now + 0.15f; if (Rail.Holder?.panel?.visualTree is not { } root) return false;
            // Home stays standing under Messages and has the same tile with the same list (0.60.2: the switch stood where Home has it). Only the list that shares its page's ElementBindingRoot with the message is meant.
            // FM's list stands in the tab that is up (HasMessagesSwitch), some forty elements under the page's own (ElementBindingRoot), and the message beside it (PortalMessagesFlipView) under the same
            var all = root.Query<VisualElement>("HasMessagesSwitch", (string)null).ToList(); _base = _listCard = _head = _tabs = _acts = null; int shown = 0, others = 0; var flips = root.Query<VisualElement>("PortalMessagesFlipView", (string)null).ToList();
            for (int i = 0; i < all.Count && _list == null; i++)
            {
                var e = all[i]; if (!ClubStage.Showing(e)) continue; shown++; if (ListIn(e, 0) is not { } l || !ClubStage.Showing(l) || !Good(l.worldBound)) continue; VisualElement named = null; _listCard = null;
                for (var a = e.hierarchy.parent; a != null && named == null; a = a.hierarchy.parent)
                {
                    if (_listCard == null && a.ClassListContains("messages-tile-background")) _listCard = a;
                    if (a.name is not ("ElementBindingRoot" or "PortalMessagesTool")) continue; for (int j = 0; j < flips.Count && named == null; j++) if (a.Contains(flips[j])) named = a;
                }
                if (named == null) { others++; _listCard = null; continue; } _base = named; _list = l;
            }
            if (_list == null) { if (all.Count > 0) Why($"FM's list isn't up: {shown} of {all.Count} tabs are shown, {others} of them another page's"); return false; }
            if (held == null || held.Pointer != _base.Pointer) { Gone(ref _switch); Gone(ref _button); if (_page != null) Close(); }      // what hung in the page before
            if (_listCard == null) { Why("the card of FM's list wasn't found: no switch"); _listCard = _list; }
            _head = _listCard.Q((string)null, "headingportal_messages"); _tabs = _listCard.Q("TabButtons", (string)null); _acts = _listCard.Q("Actions", (string)null);
            if (!_met) { _met = true; MessageKeep.Note($"FM's list and the message beside it are found; title {(_head != null ? "there" : "not there")}"); }
        }
        if (!PortalPage.Still(_view) || _msgCard?.panel == null)
        {
            if (now < _findMsg) return true; _findMsg = now + 0.1f; _view = PortalPage.Find(_base); _msgCard = _time = null; if (_view == null) { _uid = 0; _item = null; return true; }
            for (var a = _view.Scroll; a != null; a = a.hierarchy.parent) if (a.name == "PortalMessageBindingRoot") { _msgCard = a; break; } _time = _msgCard?.Q((string)null, "messages-header-time-stamp"); _itemAt = 0; if (_msgCard == null || _time == null) Why($"the sender's header wasn't found ({(_msgCard == null ? "the message" : "its time")})");
        }
        return true;
    }
    private static bool _met, _formed; private static readonly HashSet<string> Said = new();
    private static void Why(string s) { if (Said.Count < 20 && Said.Add(s)) MessageKeep.Note(s); }      // what keeps something of ours away, once each
    private static MessagesStreamedObjectList ListIn(VisualElement e, int depth)
    {
        if (e == null || depth > 12) return null; if (e.TryCast<MessagesStreamedObjectList>() is { } l) return l; if (e.name == "PortalMessagesFlipView") return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (ListIn(e.hierarchy[i], depth + 1) is { } x) return x; return null;
    }

    // Which message is open, and whether FM waits for an answer to it
    private static void Item(float now)
    {
        if (_view?.Scroll?.panel == null) return;
        if (now >= _itemAt)
        {
            _itemAt = now + 0.1f; var v = Fm.Context(_view.Scroll, "newsitem", out _); int uid = MessageKeep.Uid(v?.Get());
            if (uid != _uid) { _uid = uid; _openAt = now; _item = v == null ? null : Fm.Rewrap(v); _priority = _answered = null; _askAt = 0; _failed = 0; if (_page != null && _going == null && uid != 0 && uid != _seen && MessageKeep.Of(uid)?.Key != _f.Sel?.Key) Close(); if (uid != 0) _seen = uid; }
        }
        if (_uid == 0) Why("FM doesn't say which message is open"); else if (!_formed) { _formed = true; MessageKeep.Note($"the open message is {MessageKeep.Form(_item)}"); }
        _ask?.Pump(Idle.ForPage(1)); if (_item == null || _uid == 0 || now < _askAt) return;
        _askAt = now + (_priority == true && _answered != true ? 1.5f : 1000f); if (_priority == null || _answered == null) _askAt = now + 1.5f; _ask?.End(); int of = _uid;
        _ask = new ClubAsk(MessageKeep.Part) { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null) };
        _ask.Ask(_item, "NewsItemIsPriority", v => { if (of == _uid) _priority = ClubAsk.Yes(v); }); _ask.Ask(_item, "NewsHasResponded", v => { if (of == _uid) _answered = ClubAsk.Yes(v); });
    }

    private static ArchiveAt State()
    {
        if (_uid != 0 && _item != null && MessageKeep.Book == null && Time.realtimeSinceStartup - _openAt > 4f) Why("the career's own file isn't read yet: no button"); if (_uid == 0 || _item == null || MessageKeep.Book == null) return ArchiveAt.No; if (_shot != null) return ArchiveAt.Working; if (_failed == _uid) return ArchiveAt.Failed;
        if (MessageKeep.Away(_uid)) return ArchiveAt.Done; if (_priority == null || _answered == null) { if (_openAt > 0 && Time.realtimeSinceStartup - _openAt > 4f) Why("FM doesn't say whether a message waits for an answer: no button"); return ArchiveAt.No; } return _priority == true && _answered == false ? ArchiveAt.Must : ArchiveAt.Can;
    }

    // ---- the switch and the button -------------------------------------------------------------------------------------------------------------------------------------

    private static Part_ Made(string name, Action<string> does)
    {
        BlackBox.Made("archive"); var p = new Part_ { Host = new VisualElement { name = name, pickingMode = PickingMode.Ignore } }; p.Host.style.position = Position.Absolute; p.Host.style.display = DisplayStyle.None;
        ClubStage.Dress(p.Host); ThemeUi.Page(p.Host); p.View = new ClubView(name + "-view", MessageKeep.Part, does); p.Host.Add(p.View.Root); _base.hierarchy.Add(p.Host); return p;
    }
    private static void Put(Part_ p, float x, float y, float w, float h)
    {
        var at = _base.WorldToLocal(new Vector2(x, y)); var s = p.Host.style; if (Math.Abs(s.left.value.value - at.x) > 0.4f) s.left = at.x; if (Math.Abs(s.top.value.value - at.y) > 0.4f) s.top = at.y; if (s.width.value.value != w) s.width = w; if (s.height.value.value != h) s.height = h;
    }
    private static void Draw(Part_ p, string sig, Func<Bx> page)
    {
        if (p.Sig != sig && !p.View.Busy) { p.Sig = sig; p.View.Show(page()); } if (!p.View.Pump(4) || p.Shown) return; p.Shown = true; p.Host.style.display = DisplayStyle.Flex;
    }
    private static bool Good(Rect r) => r.width > 1 && r.height > 1 && !float.IsNaN(r.x) && !float.IsNaN(r.y);

    // In the title row of FM's list, at its right end; where FM's list has no title (its small one), between its tabs and its buttons
    private static void Switch()
    {
        if (_listCard?.panel == null || !Good(_listCard.worldBound)) { Gone(ref _switch); return; }
        var c = _listCard.worldBound; float w = ArchivePlan.SwitchW; var title = Row(_head); var tabs = Row(_tabs); var acts = Row(_acts);
        var at = ArchivePlan.SwitchAt((c.x, c.width), Good(title) ? (title.xMax, title.center.y) : null, Good(tabs) ? tabs.xMax : null, Good(acts) ? (acts.xMin, acts.center.y) : null);
        if (at is not { } p) { Gone(ref _switch); Why($"no room for the switch: the list is {c.width:0} wide, its title ends at {title.xMax - c.x:0}, its tabs at {tabs.xMax - c.x:0}, its buttons begin at {acts.xMin - c.x:0}"); return; }
        // the title is the first thing in the card: further down it would be another one's (0.60.2), and the card's own top right corner can't be wrong
        if (Good(title) && (p.Y < c.y || p.Y > c.y + 70)) { Why($"the title row is said to be {p.Y - c.y:0} under the top of its card: the switch goes by the card"); p.Y = c.y + 10 + ArchivePlan.SwitchH / 2; }
        _switch ??= Made("olr-archive-switch", a => { if (a == "archive") Open(); }); Put(_switch, p.X, p.Y - ArchivePlan.SwitchH / 2, w, ArchivePlan.SwitchH); bool was = _switch.Shown; Draw(_switch, "inbox" + Theme.Version, () => ArchivePlan.Switch(false));
        if (!was && _switch.Shown) Why($"the switch is shown, {p.X - c.x:0} from the left and {p.Y - c.y:0} from the top of a list {c.width:0} by {c.height:0}");
    }
    // What is to be seen in a row of FM's: the row itself may go on to the card's edge
    private static Rect Row(VisualElement e)
    {
        if (e?.panel == null || !ClubStage.Showing(e)) return default; Rect all = default;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var k = e.hierarchy[i]; if (k.resolvedStyle.display == DisplayStyle.None || (k.name ?? "").StartsWith("Temporary", StringComparison.Ordinal)) continue; var r = k.worldBound; if (!Good(r)) continue;
            all = !Good(all) ? r : Rect.MinMaxRect(Math.Min(all.xMin, r.xMin), Math.Min(all.yMin, r.yMin), Math.Max(all.xMax, r.xMax), Math.Max(all.yMax, r.yMax));
        }
        return all;
    }

    private static void Button(float now)
    {
        var at = State(); if (at == ArchiveAt.No || _time?.panel == null || _msgCard?.panel == null || !PortalPage.Still(_view) || !Good(_time.worldBound) || !Good(_msgCard.worldBound)) { Hide(_button); return; }
        var t = _time.worldBound; var c = _msgCard.worldBound; float w = ArchivePlan.ButtonW(at), x = t.xMin - 18 - w; if (x < c.center.x || t.xMax > c.xMax + 2) { Why($"no room for the button: the header is {c.width:0} wide, its time begins at {t.xMin - c.x:0}"); return; }
        _button ??= Made("olr-archive-button", _ => Press()); Put(_button, x, t.center.y - ArchivePlan.ButtonH / 2, w, ArchivePlan.ButtonH); Draw(_button, at + "|" + Theme.Version, () => ArchivePlan.Button(at)); if (_button.Shown) Why("the button is shown");
    }

    private static void Press()
    {
        var at = State(); if (at == ArchiveAt.Done) { MessageKeep.Back(MessageKeep.Of(_uid).Key); return; } if (at is not (ArchiveAt.Can or ArchiveAt.Failed) || _shot != null) return;
        _failed = 0; var s = _shot = new Shot { Uid = _uid, Scroll = _view.Scroll.TryCast<ScrollView>(), From = Time.realtimeSinceStartup };
        MessageKeep.Read(_item, _uid, m => { if (_shot != s) return; if (m == null) { Failed("FM didn't say what is in it"); return; } s.M = m; });
    }

    // ---- the picture of its cards ---------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Shot
    {
        public int Uid, At = -1, Wait, W, H; public KeptMessage M; public ScrollView Scroll; public VisualElement Cards; public float Was, From, Wide, K; public bool Moved; public List<(float Scroll, float From, float To)> Parts; public readonly List<(byte[] Rgba, int H)> Got = new(); public RenderTexture Rt; public Texture2D Strip; public byte[] Buf; public int Row, Rows, X, Y; public float Longest; public Task<(string Name, float Part)> Saving;
    }
    private static Shot _shot; private static int _failed;
    private static void Stop() { var s = _shot; _shot = null; if (s != null) Free(s); if (s is { Moved: true }) try { s.Scroll.scrollOffset = new Vector2(0, s.Was); } catch { } }
    private static void Failed(string why) { int uid = _shot?.Uid ?? 0; Stop(); _failed = uid; MessageKeep.Note("not archived: " + why); }

    private static void Shooting(float now)
    {
        if (_shot is not { } s) return; if (s.Uid != _uid && s.Saving == null) { Stop(); MessageKeep.Note("another message was opened first: nothing archived"); return; } if (s.M == null) return;
        if (s.Saving != null)
        {
            if (!s.Saving.IsCompleted) return; _shot = null; var (name, part) = s.Saving.IsFaulted ? ("", 0f) : s.Saving.Result; if (s.Saving.IsFaulted) MessageKeep.Note("its picture could not be kept: " + Hover.FirstLine(s.Saving.Exception?.InnerException?.Message));
            MessageKeep.Archive(s.M.Key, name, s.Wide * part); MessageKeep.Note($"archived by hand{(name == "" ? ", without a picture" : $" with a picture of {s.W} x {s.H} in {s.Got.Count} parts")}, {(now - s.From) * 1000:0} ms, {s.Longest * 1000:0.0} ms at most in one frame"); return;
        }
        // while MessageFrame still makes the message up FM's page is there and can't be seen, and it may begin anew when FM puts more into it: the picture waits for it, and begins anew with it
        if (s.Buf == null && !Seen(s)) { if (s.Parts != null) { if (s.Moved) { s.Scroll.scrollOffset = new Vector2(0, s.Was); s.Moved = false; } s.Parts = null; s.Cards = null; s.Got.Clear(); s.At = -1; s.Wait = s.W = s.H = 0; s.Scroll = _view?.Scroll?.TryCast<ScrollView>(); } if (now - s.From < 4f) return; Kept(s, now); return; }
        if (s.Parts == null) { if (!Cards(s)) { Kept(s, now); return; } s.Was = s.Scroll?.scrollOffset.y ?? 0; }
        // each part: scrolled to, drawn by FM for a few frames, then copied
        if (s.At >= 0 && s.Buf == null && --s.Wait > 0) return;
        if (s.At >= 0) { float t = Time.realtimeSinceStartup; bool well = s.Buf != null || Grab(s), more = well && s.Buf != null && Read(s); s.Longest = Math.Max(s.Longest, Time.realtimeSinceStartup - t); if (!well) { s.Got.Clear(); Kept(s, now); return; } if (more) return; }
        if (++s.At >= s.Parts.Count) { Kept(s, now); return; }
        if (s.Scroll != null) { s.Scroll.scrollOffset = new Vector2(0, s.Parts[s.At].Scroll); s.Moved = true; } s.Wait = 5;
    }

    // The page of Outlier's that stands in place of FM's in this message, once it does
    private static VisualElement Ours()
    {
        var parent = _view?.Scroll?.hierarchy.parent; foreach (string n in new[] { "olr-nxgn", "olr-frame-main" }) if (parent?.Q(n, (string)null) is { } e && ClubStage.Showing(e)) return e; return null;
    }
    private static bool Seen(Shot s)
    {
        if (!PortalPage.Still(_view) || s.Cards != null && !ClubStage.Showing(s.Cards)) return false; if (Ours() is { } o) return s.Cards == null || s.Cards.Pointer == o.Pointer || o.Contains(s.Cards);
        return ClubStage.Showing(_view.Scroll) && _view.Scroll.resolvedStyle.opacity > 0.99f && (s.Cards == null || _view.Scroll.Contains(s.Cards));
    }

    // Not asked for by its class: FM's code has that search for VisualElement (and is only known to have it for that)
    private static ScrollView Scrolls(VisualElement e, int deep)
    {
        if (e.TryCast<ScrollView>() is { } s) return s; if (deep < 8) for (int i = 0; i < e.hierarchy.childCount; i++) if (Scrolls(e.hierarchy[i], deep + 1) is { } q) return q; return null;
    }

    private static bool Cards(Shot s)
    {
        if (Ours() is { } ours)
        {
            var o = ours.worldBound; if (!Good(o)) return false; s.Cards = ours; s.Scroll = null; s.Parts = new() { (0, 0, o.height) }; s.Wide = o.width;
            // a page of ours that goes on below what is seen of it
            if (ours.name == "olr-frame-main" && Scrolls(ours, 0) is { } own && own.contentContainer.worldBound is var all && Good(all) && own.contentViewport.worldBound.height is var view && all.height > view + 2)
            { float most = Math.Max(0, own.verticalScroller?.highValue ?? 0); var l = SliceRule.Of(0, all.height, view, float.IsFinite(most) ? most : 0); if (l.Count > 0) { s.Scroll = own; s.Cards = own.contentContainer; s.Wide = all.width; s.Parts = l; } }
            return true;
        }
        if (s.Scroll == null || s.Scroll.contentContainer.Q("MessagesDynamicRemapper", (string)null) is not { } cards || !ClubStage.Showing(cards)) return false; var c = cards.worldBound; if (!Good(c) || c.height < 24) return false;
        s.Cards = cards; s.Wide = c.width; float end = Math.Max(0, s.Scroll.verticalScroller?.highValue ?? 0); s.Parts = SliceRule.Of(c.yMin - s.Scroll.contentContainer.worldBound.yMin, c.height, s.Scroll.contentViewport.worldBound.height, float.IsFinite(end) ? end : 0); return s.Parts.Count > 0;
    }

    private static bool Grab(Shot s)
    {
        if (PageShot.Screen(_base) is not { } screen) { MessageKeep.Note("no picture: FM doesn't draw its screens into one"); return false; }
        float k = PageShot.Dots(_base); var c = s.Cards.worldBound; var (_, from, to) = s.Parts[s.At]; var d = PagePictureRule.Dots(c.xMin, c.yMin + from, c.width, to - from, k, screen.width, screen.height); if (d.W < 8) return false;
        if (s.Scroll?.contentViewport.worldBound is { } seen && (c.yMin + from < seen.yMin - 1 || c.yMin + to > seen.yMax + 1)) { MessageKeep.Note($"no picture: the cards didn't come into sight (part {s.At + 1} of {s.Parts.Count})"); return false; }
        if (s.W == 0) s.W = d.W; if (d.W != s.W || s.H + d.H > SliceRule.Most) return s.Got.Count > 0;
        // FM's picture is copied within the graphics card at once, as the pictures of pages are (PageShot), and then read a strip a frame: all of it read in one went took 262 ms (0.60.2)
        s.Row = 0; s.Rows = d.H; s.X = d.X; s.Y = screen.height - d.Y - d.H; s.Buf = new byte[s.W * d.H * 4]; BlackBox.Made("archive");
        if (screen.format != RenderTextureFormat.ARGB32 || screen.antiAliasing > 1) { Why("FM's picture of its screens can't be copied as it is: it is read where it stands"); return true; }
        s.Rt = new RenderTexture(s.W, d.H, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear) { name = "olr-archive-shot", hideFlags = HideFlags.HideAndDontSave }; s.Rt.Create(); Graphics.CopyTexture(screen, 0, 0, s.X, s.Y, s.W, d.H, s.Rt, 0, 0, 0, 0); s.X = s.Y = 0; return true;
    }
    private const int StripH = 96;
    // One strip more; false: that was the last of this part
    private static bool Read(Shot s)
    {
        int rows = Math.Min(StripH, s.Rows - s.Row); var from = s.Rt ?? PageShot.Screen(_base); if (from == null) { s.Buf = null; return false; }
        if (s.Strip == null || s.Strip.height != rows || s.Strip.width != s.W) { if (s.Strip != null) UnityEngine.Object.Destroy(s.Strip); s.Strip = new Texture2D(s.W, rows, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave }; }
        var before = RenderTexture.active; try { RenderTexture.active = from; s.Strip.ReadPixels(new Rect(s.X, s.Y + s.Row, s.W, rows), 0, 0, false); } finally { RenderTexture.active = before; }
        StartKeep.Copy(s.Strip, s.Buf, s.Row * s.W * 4); s.Row += rows; if (s.Row < s.Rows) return true;
        s.Got.Add((s.Buf, s.Rows)); s.H += s.Rows; s.Buf = null; Free(s); return false;
    }
    private static void Free(Shot s) { try { if (s.Rt != null) { s.Rt.Release(); UnityEngine.Object.Destroy(s.Rt); } if (s.Strip != null) UnityEngine.Object.Destroy(s.Strip); } catch { } s.Rt = null; s.Strip = null; }

    private static void Kept(Shot s, float now)
    {
        Free(s); if (s.Moved) { s.Scroll.scrollOffset = new Vector2(0, s.Was); s.Moved = false; } string name = s.M.Key.Replace(':', '-') + ".png", file = MessageKeep.PicOf(name); var got = s.Got; int w = s.W;
        s.Saving = got.Count == 0 || file == null ? Task.FromResult(("", 0f)) : Task.Run(() =>
        {
            var all = SliceRule.Join(got, w, out int h); var (cut, cw, ch) = SliceRule.Crop(all, w, h); Directory.CreateDirectory(Path.GetDirectoryName(file)); string made = file + ".new";
            using (var f = File.Create(made)) PngOut.Write(f, cut, cw, ch, false); File.Move(made, file, true); return (name, (float)cw / w);
        });
    }

    // ---- the archive ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static ArchiveFacts _f; private static int _built, _change, _book, _turn; private static Rect _room; private static float _look; private static ClubAsk _names; private static List<(int Part, int Link, string Words)> _links; private static HashSet<(int, int)> _good; private static List<string> _raw; private static float _namesAt; private static bool _namesDone; private static Task<Dots> _pic; private static string _season = null;

    private static void Open()
    {
        if (_page != null || _listCard?.panel == null) return; var f = _f = new ArchiveFacts { Book = MessageKeep.Book }; _built = -1; _change = 0; _book = -1; _look = 0; _room = default;
        var (y, m, d) = TransferPlan.DateOf(DayWatch.Date); string now = MessageRule.Season(y * 10000 + m * 100 + d); f.Season = _season ?? now; if (f.Book != null && !MessageRule.Seasons(f.Book).Exists(s => s.Season == f.Season)) f.Season = "";
        _page = Made("olr-archive", Clicked); try { Why(BindingUtils.GetViewKey(_page.Host).IsValid() ? "its page stands in a view of FM's: names in it can be opened" : "its page stands in no view of FM's: FM won't know where a name was pressed"); } catch (Exception e) { Why("FM doesn't say in which view its page stands: " + Hover.FirstLine(e.Message)); } _top = MessageKeep.TopOf(_list); _moved = false; f.Live = _uid != 0; f.Sel = MessageKeep.Of(_uid); Fresh(); if (!f.Live) Choose(f.Show.Count > 0 ? f.Show[0] : null, false); Gone(ref _switch); Gone(ref _button); MessageKeep.Note($"opened: {f.Show.Count} of {f.Book?.Count ?? 0} shown, {(f.Live ? "FM's open message beside them" : "FM has none open")}");
    }
    private static int _top; private static bool _moved;      // where FM's list stood, and whether it was gone through
    private static void Close() { EndTyping(); _going = null; if (_moved) MessageKeep.Home(_list, _top); _moved = false; MessageKeep.Whole(false); _names?.End(); _names = null; _links = null; _pic = null; _own = null; Gone(ref _page); _f = null; Give(); }

    private static void Fresh() { var f = _f; f.Book = MessageKeep.Book; f.Show = f.Book == null ? new() : MessageRule.Show(f.Book, f.Mine, f.Kind, f.Season, f.Find); _book = MessageKeep.Version; if (f.Sel != null) { f.Sel = f.Book?.Of(f.Sel.Key); f.InFm = Has(f.Sel); } _change++; }
    private static bool? Has(KeptMessage m) => m == null ? false : MessageKeep.UidOf(m.Key) is { } uid ? uid != 0 : null;      // in any of its tabs; where it has gone since, pressing it says so

    private static void Archive(float now)
    {
        if (_listCard?.panel == null) { Close(); return; }
        if (now >= _look)
        {
            _look = now + 0.2f; var l = _listCard.worldBound; var c = _f.Live ? l : _msgCard?.panel != null && Good(_msgCard.worldBound) ? _msgCard.worldBound : new Rect(l.xMax + 14, l.y, Math.Max(0, _base.worldBound.xMax - l.xMax - 28), l.height);
            var r = Rect.MinMaxRect(Math.Min(l.xMin, c.xMin), Math.Min(l.yMin, c.yMin), Math.Max(l.xMax, c.xMax), Math.Max(l.yMax, c.yMax)); var li = (l.x - r.x, l.y - r.y, l.width, l.height); var ca = (c.x - r.x, c.y - r.y, c.width, c.height);
            if (!Good(r) || l.width < ArchivePlan.MinList || !_f.Live && c.width < ArchivePlan.MinCard || r.height < ArchivePlan.MinH) { MessageKeep.Note($"no room for it: {l.width:0} and {c.width:0} x {r.height:0}"); Close(); return; }
            if (Math.Abs(r.x - _room.x) > 1 || Math.Abs(r.y - _room.y) > 1 || Math.Abs(r.width - _room.width) > 1 || Math.Abs(r.height - _room.height) > 1 || Math.Abs(_f.List.W - li.width) > 1) { _room = r; if (_f.List.H == 0 && _f.Sel != null) { _f.List = li; _f.To = ArchivePlan.At(_f.Show, _f.Sel, ArchivePlan.ListHigh(_f)); _f.Turn++; } _f.List = li; _f.Card = ca; Put(_page, r.x, r.y, r.width, r.height); _change++; }
        }
        if (_book != MessageKeep.Version) { bool none = _f.Sel == null; Fresh(); if (_f.Live) _f.Sel ??= MessageKeep.Of(_going?.Uid ?? _uid); else if (_f.Sel == null && _f.Show.Count > 0) Choose(_f.Show[0], false); else if (_f.Sel == null && !none) Choose(null, false); }
        Typing(now); Names(now); Touched(now); if (_pic is { IsCompleted: true } p) { _pic = null; if (p.IsFaulted) _f.NoPic = true; else _f.Pic = p.Result; _change++; }
        if (_built != _change && !_page.View.Busy) { _built = _change; _page.View.Show(ArchivePlan.Build(_f, _room.width, _room.height)); }
        if (!_page.View.Pump(_page.Shown ? 4 : 10) || _page.Shown) return; _page.Shown = true; _page.Host.style.display = DisplayStyle.Flex;
    }

    // pressed: by its row. Then FM opens its own, if it still has it, and until then what stands there stays
    private static void Choose(KeptMessage m, bool pressed)
    {
        var f = _f; f.Said = ""; f.Sure = false; _named = null; _change++; if (m != null && _uid != 0 && MessageKeep.Of(_uid)?.Key == m.Key) { f.Sel = m; Live(true); return; }
        if (m != null && pressed && (MessageKeep.UidOf(m.Key) ?? 0) is var uid && uid != 0) { bool live = f.Live; f.Sel = m; if (!live) Text(m); Go(m, uid); return; }
        _going = null; f.Opening = false; Live(false); Text(m);
    }
    // on: the message on the right is FM's own
    private static void Live(bool on)
    {
        var f = _f; _going = null; f.Opening = false; if (on) { _names?.End(); _names = null; _links = null; _pic = null; f.Pic = null; f.Parts = new(); f.People = new(); f.InFm = true; } if (f.Live != on) { f.Live = on; _look = 0; } _change++;
    }
    // as it was kept
    private static void Text(KeptMessage m)
    {
        var f = _f; f.Sel = m; f.People = new(); _who = new(); f.Sure = f.NoPic = false; f.Pic = null; f.Parts = new(); f.From = new(); _pic = null; _names?.End(); _names = null; _links = null; _change++; if (m == null) return; f.InFm = Has(m);
        _raw = MessageRule.Parts(m.Body); f.Parts = _raw.ConvertAll(r => Paragraph(r, _ => false)); f.From.Name = f.From.Raw = m.From;
        // whose each link is: FM's own text tells, unseen; then who that is now is asked
        _links = new(); _good = new(); _namesDone = false; _names = new ClubAsk(MessageKeep.Part) { Stays = true, At = ClubAsk.PlaceOf(ClubOurs.Club, ClubOurs.Team, null) }; _namesAt = Time.realtimeSinceStartup; for (int i = 0; i < _raw.Count; i++) Whose(_raw[i], i); Whose(m.FromRaw, -1);
        if (MessageKeep.PicOf(m.Pic) is { } file) _pic = Task.Run(() => { var (rgba, w, h) = PngOut.Read(File.ReadAllBytes(file)); return new Dots { Rgba = rgba, W = w, H = h, Key = m.Key }; });
    }
    private static Named Paragraph(string raw, Func<int, bool> keep) { string r = MessageRule.Only(raw, keep); return new Named { Raw = r, Name = ManagerPlan.Prose(r), Many = true }; }

    private static void Whose(string raw, int part)
    {
        var words = MessageRule.Links(raw ?? ""); if (words.Count == 0) return; var t = KeyFindings.NameLink(_page.Host, raw, "", 12, new Color(0, 0, 0, 0)); t.style.display = DisplayStyle.None;
        try
        {
            if (t.TryCast<SIText>()?.EmbeddedData is not { } all || all.Count != words.Count) { if (_odd++ < 4) MessageKeep.Note($"{words.Count} links in a text, FM finds {t.TryCast<SIText>()?.EmbeddedData?.Count ?? -1}: they stay words"); return; }
            for (int i = 0; i < all.Count; i++)
            {
                int link = i; TypedValue of = null; foreach (var kv in all[i]) if (kv.Value is { } v && v.Get()?.TryCast<DatabaseRecordReference>() != null) { of = Fm.Rewrap(v) ?? v; break; } if (of == null) continue;
                var who = of.Get(); if (part >= 0 && who.TryCast<PersonReference>() != null) { var p = new Who_ { Part = part, Link = link, Name = words[link], Ref = who, Raw = MessageRule.One(raw, link) }; _who.Add(p); _names.Ask(of, "IsPlayer", v => p.Player = ClubAsk.Yes(v)); }
                _names.Text(of, "Name", s => { if (MessageRule.Names(words[link], s)) { _good.Add((part, link)); if (part < 0 && _f != null) { _f.From.Ref = of.Get(); _f.From.Raw = raw; } } });
            }
        }
        finally { t.RemoveFromHierarchy(); }
    }
    private sealed class Who_ { public int Part, Link; public string Name, Raw; public Il2CppSystem.Object Ref; public bool Player; }
    private static List<Who_> _who = new(); private static int _odd, _told;
    private static void Names(float now)
    {
        if (_names == null || _namesDone) return; _names.Pump(Idle.ForPage(2)); if (!_names.AllIn && now - _namesAt < 2f) return;
        _namesDone = true; _names.End(); for (int i = 0; i < _raw.Count; i++) { int k = i; _f.Parts[i] = Paragraph(_raw[i], l => _good.Contains((k, l))); } _change++;
        // each once, under the longest name the text has for them
        foreach (var w in _who.Where(w => _good.Contains((w.Part, w.Link))).OrderByDescending(w => w.Name.Length)) if (_f.People.Count < 24 && !_f.People.Exists(p => MessageRule.Names(w.Name, p.Who.Name))) _f.People.Add((new Named { Name = w.Name, Raw = w.Raw, Ref = w.Ref }, w.Player));
        if (_told++ < 8) MessageKeep.Note($"kept text: {_links.Count} links' texts, {_good.Count} still lead to who they name, {_f.People.Count} people, {_f.People.Count(p => p.Player)} of them players; {(now - _namesAt) * 1000:0} ms");
    }

    // ---- a name in a kept text ------------------------------------------------------------------------------------------------------------------------------------------------
    // FM's own text follows the mouse over a link and opens it by itself (SIText), as in every text of Outlier's. Those under the text are opened by our press. What came of either goes to the log, and
    // where nothing did it is said under the message
    private static TextElement _own; private static string _named; private static float _namedAt, _overAt, _overLook; private static int _overs;
    private static void Touched(float now)
    {
        if (_f.Live || _f.Parts.Count == 0) return; var mouse = UnityEngine.InputSystem.Mouse.current;
        if (_named != null && now - _namedAt > 1.5f) { bool text = _named == "in the text"; MessageKeep.Note($"a name was pressed {_named}: FM opened nothing in 1.5 s"); _named = null; _f.Said = text && _f.People.Count > 0 ? "FM didn't open that name. Press it under the text instead." : "FM didn't open that name."; _change++; }
        if (_namesDone && now >= _overLook) { _overLook = now + 0.12f; if (_page.View.Root.Q((string)null, "embeddablehover") != null) { if (now - _overAt > 1f && _overs++ < 6) MessageKeep.Note("the mouse is on a name in the text"); _overAt = now; } }
        if (mouse?.leftButton.wasReleasedThisFrame == true && _overAt > 0 && now - _overAt < 0.25f && _named == null) { _named = "in the text"; _namedAt = now; }
    }
    private static void Who(int i)
    {
        if (_f is not { } f || i < 0 || i >= f.People.Count) return; _named = "under the text"; _namedAt = Time.realtimeSinceStartup; f.Said = ""; _own?.RemoveFromHierarchy(); var t = _own = KeyFindings.NameLink(_page.Host, f.People[i].Who.Raw, "", 10, Color.clear); t.style.position = Position.Absolute; t.style.opacity = 0; t.pickingMode = PickingMode.Ignore;
        if (t.TryCast<SIText>() is { EmbeddedLinkCount: > 0 } own) own.InvokeLink(0); else { MessageKeep.Note("FM finds no link in a name"); _namedAt = 0; }
    }

    private static void Clicked(string act)
    {
        if (_f is not { } f) return; int cut = act.IndexOf(':'); string what = cut < 0 ? act : act[..cut], of = cut < 0 ? "" : act[(cut + 1)..]; if (what != "find") EndTyping(); if (what is not ("gone" or "delete")) f.Sure = false; _change++;
        switch (what)
        {
            case "inbox": Close(); return;
            case "all": f.Mine = false; break;
            case "mine": f.Mine = true; break;
            case "menu": f.Menu = f.Menu == of ? "" : of; return;
            case "shut": f.Menu = ""; return;
            case "kind": f.Kind = int.Parse(of, Sheet.Inv); f.Menu = ""; break;
            case "season": f.Season = _season = of; f.Menu = ""; break;
            case "find": Type(); return;
            case "clear": f.Find = ""; break;
            case "msg": Choose(f.Book?.Of(of), true); return;
            case "who": Who(int.Parse(of, Sheet.Inv)); return;
            case "delete": f.Sure = true; return;
            case "gone": { var m = f.Sel; int at = f.Show.IndexOf(m); MessageKeep.Delete(m.Key); Fresh(); if (f.Live) { f.Sel = null; return; } Choose(f.Show.Count == 0 ? null : f.Show[Math.Clamp(at, 0, f.Show.Count - 1)], false); return; }
            case "open": Choose(f.Sel, true); return;
            default: return;
        }
        Fresh(); if (!f.Live && (f.Sel == null || !f.Show.Contains(f.Sel))) Choose(f.Show.Count > 0 ? f.Show[0] : null, false);
    }

    // ---- what is looked for ------------------------------------------------------------------------------------------------------------------------------------------------

    private static TextField _type; private static int _wait; private static float _typeAt, _typedAt; private static bool _had, _keys; private static string _typed = ""; private static EventCallback<KeyDownEvent> _key; private static readonly List<object> Kept_ = new();
    private static bool Hold() { var keys = ManualSingleton<InputManager>.Instance; if (keys == null) return false; if (!_keys || !keys.IsExclusiveInputActive) keys.OnExclusiveInputBegin(); return _keys = true; }
    private static void Give() { if (!_keys) return; _keys = false; try { ManualSingleton<InputManager>.Instance?.OnExclusiveInputEnd(); } catch (Exception x) { MessageKeep.Note("FM's keys: " + Hover.FirstLine(x.Message)); } }

    private static void Type()
    {
        if (_type != null) return; if (!Hold()) { MessageKeep.Note("no text box: FM's keys can't be held off"); return; }
        var t = _type = new TextField { maxLength = 60 }; t.SetValueWithoutNotify(_typed = _f.Find); var (x, y, w, h) = ArchivePlan.Field(_f); var s = t.style; s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0; s.paddingLeft = s.paddingRight = 3; s.paddingTop = s.paddingBottom = 0;
        s.backgroundColor = new Color(0, 0, 0, 0); s.color = Color.white; s.fontSize = 14; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Stretch; s.borderLeftWidth = s.borderRightWidth = s.borderTopWidth = s.borderBottomWidth = 0; Marks.Plain(t, 14);
        if (_key == null) { Action<KeyDownEvent> key = k => { if (k.keyCode is not (KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape)) return; k.StopPropagation(); if (k.keyCode == KeyCode.Escape && _f != null) _type?.SetValueWithoutNotify(""); _done = true; }; _key = DelegateSupport.ConvertDelegate<EventCallback<KeyDownEvent>>(key); Kept_.Add(key); Kept_.Add(_key); }
        t.RegisterCallback(_key, TrickleDown.TrickleDown); _page.Host.Add(t); _wait = 2; _had = _done = false; _typeAt = Time.realtimeSinceStartup; _f.Typing = true; _change++;
    }
    private static bool _done;
    private static void Typing(float now)
    {
        if (_type == null) { if (_keys && UnityEngine.InputSystem.Keyboard.current?.escapeKey.isPressed != true) Give(); return; }
        if (_type.panel == null) { EndTyping(); return; } Hold(); if (_wait > 0) { if (--_wait == 0) { _type.Focus(); _type.SelectAll(); _typeAt = now; } return; }
        string s = _type.text ?? ""; if (s != _typed) { _typed = s; _typedAt = now; } if (_f.Find != _typed && (now - _typedAt > 0.18f || _done)) { _f.Find = _typed; Fresh(); }
        bool has = _type.panel.focusController?.focusedElement?.TryCast<VisualElement>() is { } f && (f.Pointer == _type.Pointer || _type.Contains(f)); if (has) _had = true; else if (_had || now - _typeAt > 1.5f) _done = true;
        if (_done) EndTyping();
    }
    private static void EndTyping()
    {
        if (_type == null) { if (_page == null || _f == null) Give(); return; } var t = _type; _type = null; try { t.RemoveFromHierarchy(); } catch { } if (_f != null) { _f.Typing = false; _change++; if (_f.Find != _typed) { _f.Find = _typed; Fresh(); } }
        if (UnityEngine.InputSystem.Keyboard.current?.escapeKey.isPressed != true) Give();
    }

    // ---- FM's own message beside the archive ------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Going { public string Key; public int Uid, Step; public bool Tab; public float From, At; }
    private static Going _going;
    private static void Go(KeptMessage m, int uid)
    {
        _going = new Going { Key = m.Key, Uid = uid, From = Time.realtimeSinceStartup }; _f.Opening = true; _moved = true; if (MessageKeep.Away(uid)) MessageKeep.Whole(true);      // FM's list has to have its row
    }
    private static void Opening(float now)
    {
        if (_going is not { } g || _f == null) return;
        if (_uid == g.Uid) { MessageKeep.Note($"FM's own message is open beside the archive after {(now - g.From) * 1000:0} ms"); Live(true); return; } if (now - g.From > 3f) { Not($"FM didn't open it in 3 s (step {g.Step})", "FM didn't open its own message. This is what was kept of it."); return; }
        if (!MessageKeep.Settled || _list?.panel == null || now < g.At) return;
        if (g.Step == 0)
        {
            var l = _list.SourceData; int at = -1; for (int i = 0, n = l == null ? 0 : Fm.N(l); i < n && at < 0; i++) if (MessageKeep.Uid(l[i]) == g.Uid) at = i;
            if (at < 0)
            {
                // another of FM's tabs (New, Tasks, Unread) has fewer: its All is pressed once
                bool all = false; for (VisualElement a = _list; a != null && !all; a = a.hierarchy.parent) all = a.name == "AllTab"; if (!all && !g.Tab && _tabs?.Q("AllMessagesTutorial", (string)null)?.Q("buttons-button-primary-default", (string)null)?.TryCast<SIButton>() is { } b) { g.Tab = true; g.At = now + 0.2f; MessageKeep.Note("FM's list shows another tab: All is pressed first"); b.SimulateButtonClick(false); return; }
                if (g.Tab && now - g.From < 1.5f) { g.At = now + 0.1f; return; } Not("it isn't in FM's list", "FM's list doesn't have this message now. This is what was kept of it."); return;
            }
            _list.ListElement.ScrollTo(at); g.Step = 1; g.At = now + 0.06f; return;
        }
        g.At = now + 0.06f; var rows = _list.Query<VisualElement>("NewsItemButton", (string)null).ToList(); for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].TryCast<SIButton>() is not { } b || b.resolvedStyle.display == DisplayStyle.None || MessageKeep.Uid(Fm.Context(b, "newsitem", out _)?.Get()) != g.Uid) continue;
            b.SimulateButtonClick(false); g.Step = 2; g.At = now + 1f; return;
        }
    }
    // FM's own couldn't be opened: what was kept of it, and why
    private static void Not(string log, string words) { MessageKeep.Note(log + ": shown as it was kept"); var m = _f.Sel; Live(false); Text(m); _f.InFm = false; _f.Said = words; }
}
