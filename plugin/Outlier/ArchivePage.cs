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
//  * The archive lies over FM's two cards and goes as soon as FM opens another message. A name in an old text is a link only where FM's record under it still has that name: a player who has left the
//    game may have given their number to somebody else.
//  * "Open in inbox" presses FM's own row, after putting the message back into the list for as long as that takes.
// Log: "archive:". Off with [Views] MessageArchive.
internal static class ArchivePage
{
    private const uint Messages = 3199626752;           // PortalMessagesTool
    private static bool _broken; private static int _faults;
    private static bool Wanted => !_broken && MessageKeep.On && !MatchMode.Live && !League.BeforeCareer;
    internal static bool Up { get; private set; }       // Messages is open: what is missing is read without waiting for a quiet moment

    // FM's parts
    private static MessagesStreamedObjectList _list; private static VisualElement _listCard, _head, _tabs, _acts, _msgCard, _base, _time; private static PortalPage.View _view; private static float _find, _findMsg;
    private static TypedValue _item; private static int _uid; private static bool? _priority, _answered; private static float _askAt, _itemAt, _openAt; private static ClubAsk _ask;

    // what floats
    private sealed class Part_ { public VisualElement Host; public ClubView View; public string Sig = ""; public bool Shown; }
    private static Part_ _switch, _button, _page;

    internal static void NewSave() { try { Leave(); } catch { } _list = null; _listCard = _head = _tabs = _acts = _msgCard = _base = _time = null; _view = null; _uid = 0; _item = null; Up = false; _season = null; }

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            bool up = Wanted && Rail.OpenPage() == Messages; if (up && !Up) MessageKeep.Came(); Up = up;
            if (!up) { if (_switch != null || _button != null || _page != null || _shot != null || _going != null) Leave(); return; }
            if (!Find(now)) { Gone(ref _switch); Gone(ref _button); if (_page != null) Close(); return; }
            Item(now); Shooting(now); Opening(now);
            if (_page != null) Archive(now); else { Switch(); Button(now); }
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults; Out.Line($"archive: {(_broken ? "its page is off for this session" : "the page was put away")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { Leave(); } catch { }
        }
    }

    private static void Leave() { Close(); Stop(); Gone(ref _switch); Gone(ref _button); _ask?.End(); _ask = null; if (_going != null) { _going = null; MessageKeep.Shown = 0; MessageKeep.Anew(); } }
    private static void Gone(ref Part_ p) { if (p == null) return; var q = p; p = null; try { q.View.Dispose(); } catch { } try { q.Host.RemoveFromHierarchy(); } catch { } }

    // ---- FM's page ---------------------------------------------------------------------------------------------------------------------------------------------------

    private static bool Find(float now)
    {
        if (_list?.panel == null || _base?.panel == null || !ClubStage.Showing(_list))
        {
            _list = null; if (now < _find) return false; _find = now + 0.15f; if (Rail.Holder?.panel?.visualTree is not { } root) return false;
            // FM's list stands in the tab that is up (HasMessagesSwitch), some forty elements under the page's own (ElementBindingRoot), and the message beside it (PortalMessagesFlipView) under the same
            var all = root.Query<VisualElement>("HasMessagesSwitch", (string)null).ToList(); _base = _listCard = _head = _tabs = _acts = null; int shown = 0; var flips = root.Query<VisualElement>("PortalMessagesFlipView", (string)null).ToList();
            for (int i = 0; i < all.Count && _list == null; i++)
            {
                var e = all[i]; if (!ClubStage.Showing(e)) continue; shown++; if (ListIn(e, 0) is not { } l || !ClubStage.Showing(l) || !Good(l.worldBound)) continue; VisualElement named = null, near = null;
                for (var a = e.hierarchy.parent; a != null && named == null; a = a.hierarchy.parent)
                {
                    if (_listCard == null && a.ClassListContains("messages-tile-background")) _listCard = a;
                    for (int j = 0; j < flips.Count && near == null; j++) if (a.Contains(flips[j])) near = a; if (near != null && a.name == "ElementBindingRoot") named = a;
                }
                _base = named ?? near; if (_base == null) { Why("FM's list is there without a message beside it"); _listCard = null; continue; } _list = l; if (named == null) Why("the page's own element has another name: " + near.name);
            }
            if (_list == null) { if (all.Count > 0) Why($"FM's list isn't up: {shown} of {all.Count} tabs are shown"); return false; }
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
            if (uid != _uid) { _uid = uid; _openAt = now; _item = v == null ? null : Fm.Rewrap(v); _priority = _answered = null; _askAt = 0; _failed = 0; if (_page != null && _going == null) Close(); }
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
        _switch ??= Made("olr-archive-switch", a => { if (a == "archive") Open(); }); Put(_switch, p.X, p.Y - ArchivePlan.SwitchH / 2, w, ArchivePlan.SwitchH); bool was = _switch.Shown; Draw(_switch, "inbox" + Theme.Version, () => ArchivePlan.Switch(false));
        if (!was && _switch.Shown) Why($"the switch is shown, {p.X - c.x:0} from the left of a list {c.width:0} wide");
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
        var at = State(); if (at == ArchiveAt.No || _time?.panel == null || _msgCard?.panel == null || !PortalPage.Still(_view) || !Good(_time.worldBound) || !Good(_msgCard.worldBound)) { if (_button is { Shown: true }) { _button.Shown = false; _button.Host.style.display = DisplayStyle.None; } return; }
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
        public int Uid, At = -1, Wait, W, H; public KeptMessage M; public ScrollView Scroll; public VisualElement Cards; public float Was, From, Wide, K; public bool Moved; public List<(float Scroll, float From, float To)> Parts; public readonly List<(byte[] Rgba, int H)> Got = new(); public Task<(string Name, float Part)> Saving;
    }
    private static Shot _shot; private static int _failed;
    private static void Stop() { var s = _shot; _shot = null; if (s is { Moved: true }) try { s.Scroll.scrollOffset = new Vector2(0, s.Was); } catch { } }
    private static void Failed(string why) { int uid = _shot?.Uid ?? 0; Stop(); _failed = uid; MessageKeep.Note("not archived: " + why); }

    private static void Shooting(float now)
    {
        if (_shot is not { } s) return; if (s.Uid != _uid && s.Saving == null) { Stop(); MessageKeep.Note("another message was opened first: nothing archived"); return; } if (s.M == null) return;
        if (s.Saving != null)
        {
            if (!s.Saving.IsCompleted) return; _shot = null; var (name, part) = s.Saving.IsFaulted ? ("", 0f) : s.Saving.Result; if (s.Saving.IsFaulted) MessageKeep.Note("its picture could not be kept: " + Hover.FirstLine(s.Saving.Exception?.InnerException?.Message));
            MessageKeep.Archive(s.M.Key, name, s.Wide * part); MessageKeep.Note($"archived by hand{(name == "" ? ", without a picture" : $" with a picture of {s.W} x {s.H} in {s.Got.Count} parts")}, {(now - s.From) * 1000:0} ms"); return;
        }
        if (s.Parts == null) { if (!Cards(s)) { Kept(s, now); return; } s.Was = s.Scroll?.scrollOffset.y ?? 0; }
        // each part: scrolled to, drawn by FM for a few frames, then copied
        if (s.At >= 0 && --s.Wait > 0) return;
        if (s.At >= 0 && !Grab(s)) { s.Got.Clear(); Kept(s, now); return; }
        if (++s.At >= s.Parts.Count) { Kept(s, now); return; }
        if (s.Scroll != null) { s.Scroll.scrollOffset = new Vector2(0, s.Parts[s.At].Scroll); s.Moved = true; } s.Wait = 5;
    }

    private static bool Cards(Shot s)
    {
        var parent = _view.Scroll.hierarchy.parent; var ours = parent?.Q("olr-nxgn", (string)null) ?? parent?.Q("olr-frame-main", (string)null);
        if (ours != null && ClubStage.Showing(ours)) { s.Cards = ours; s.Scroll = null; var o = ours.worldBound; if (!Good(o)) return false; s.Parts = new() { (0, 0, o.height) }; s.Wide = o.width; return true; }
        if (s.Scroll == null || s.Scroll.contentContainer.Q("MessagesDynamicRemapper", (string)null) is not { } cards || !ClubStage.Showing(cards)) return false; var c = cards.worldBound; if (!Good(c) || c.height < 24) return false;
        s.Cards = cards; s.Wide = c.width; float end = Math.Max(0, s.Scroll.verticalScroller?.highValue ?? 0); s.Parts = SliceRule.Of(c.yMin - s.Scroll.contentContainer.worldBound.yMin, c.height, s.Scroll.contentViewport.worldBound.height, float.IsFinite(end) ? end : 0); return s.Parts.Count > 0;
    }

    private static bool Grab(Shot s)
    {
        if (PageShot.Screen(_base) is not { } screen) { MessageKeep.Note("no picture: FM doesn't draw its screens into one"); return false; }
        float k = PageShot.Dots(_base); var c = s.Cards.worldBound; var (_, from, to) = s.Parts[s.At]; var d = PagePictureRule.Dots(c.xMin, c.yMin + from, c.width, to - from, k, screen.width, screen.height); if (d.W < 8) return false;
        if (s.Scroll?.contentViewport.worldBound is { } seen && (c.yMin + from < seen.yMin - 1 || c.yMin + to > seen.yMax + 1)) { MessageKeep.Note($"no picture: the cards didn't come into sight (part {s.At + 1} of {s.Parts.Count})"); return false; }
        if (s.W == 0) s.W = d.W; if (d.W != s.W || s.H + d.H > SliceRule.Most) return s.Got.Count > 0;
        var before = RenderTexture.active; Texture2D t = null;
        try { RenderTexture.active = screen; t = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, true) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(d.X, screen.height - d.Y - d.H, d.W, d.H), 0, 0, false); s.Got.Add((t.GetRawTextureData(), d.H)); s.H += d.H; return true; }
        finally { RenderTexture.active = before; if (t != null) UnityEngine.Object.Destroy(t); }
    }

    private static void Kept(Shot s, float now)
    {
        if (s.Moved) { s.Scroll.scrollOffset = new Vector2(0, s.Was); s.Moved = false; } string name = s.M.Key.Replace(':', '-') + ".png", file = MessageKeep.PicOf(name); var got = s.Got; int w = s.W;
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
        _page = Made("olr-archive", Clicked); Fresh(); Choose(f.Show.Count > 0 ? f.Show[0] : null); Gone(ref _switch); Gone(ref _button); MessageKeep.Note($"opened: {f.Show.Count} of {f.Book?.Count ?? 0} shown");
    }
    private static void Close() { EndTyping(); _names?.End(); _names = null; _links = null; _pic = null; Gone(ref _page); _f = null; Give(); }

    private static void Fresh() { var f = _f; f.Book = MessageKeep.Book; f.Show = f.Book == null ? new() : MessageRule.Show(f.Book, f.Mine, f.Kind, f.Season, f.Find); _book = MessageKeep.Version; if (f.Sel != null) { f.Sel = f.Book?.Of(f.Sel.Key); f.InFm = Has(f.Sel); } _change++; }
    private static bool? Has(KeptMessage m)
    {
        if (m == null) return false; if (MessageKeep.FullOf(_list) is not { } all) return null; for (int i = 0, n = Fm.N(all); i < n; i++) if (MessageKeep.Of(MessageKeep.Uid(all[i]))?.Key == m.Key) return true; return MessageKeep.UidOf(m.Key) == null ? null : false;
    }

    private static void Archive(float now)
    {
        if (_listCard?.panel == null) { Close(); return; }
        if (now >= _look)
        {
            _look = now + 0.2f; var l = _listCard.worldBound; var c = _msgCard?.panel != null && Good(_msgCard.worldBound) ? _msgCard.worldBound : new Rect(l.xMax + 14, l.y, Math.Max(0, _base.worldBound.xMax - l.xMax - 28), l.height);
            var r = Rect.MinMaxRect(Math.Min(l.xMin, c.xMin), Math.Min(l.yMin, c.yMin), Math.Max(l.xMax, c.xMax), Math.Max(l.yMax, c.yMax)); var li = (l.x - r.x, l.y - r.y, l.width, l.height); var ca = (c.x - r.x, c.y - r.y, c.width, c.height);
            if (!Good(r) || l.width < ArchivePlan.MinList || c.width < ArchivePlan.MinCard || r.height < ArchivePlan.MinH) { MessageKeep.Note($"no room for it: {l.width:0} and {c.width:0} x {r.height:0}"); Close(); return; }
            if (Math.Abs(r.x - _room.x) > 1 || Math.Abs(r.y - _room.y) > 1 || Math.Abs(r.width - _room.width) > 1 || Math.Abs(r.height - _room.height) > 1 || Math.Abs(_f.List.W - li.width) > 1) { _room = r; _f.List = li; _f.Card = ca; Put(_page, r.x, r.y, r.width, r.height); _change++; }
        }
        if (_book != MessageKeep.Version) { bool none = _f.Sel == null; Fresh(); if (_f.Sel == null && _f.Show.Count > 0) Choose(_f.Show[0]); else if (_f.Sel == null && !none) Choose(null); }
        Typing(now); Names(now); if (_pic is { IsCompleted: true } p) { _pic = null; if (p.IsFaulted) _f.NoPic = true; else _f.Pic = p.Result; _change++; }
        if (_built != _change && !_page.View.Busy) { _built = _change; _page.View.Show(ArchivePlan.Build(_f, _room.width, _room.height)); }
        if (!_page.View.Pump(_page.Shown ? 4 : 10) || _page.Shown) return; _page.Shown = true; _page.Host.style.display = DisplayStyle.Flex;
    }

    private static void Choose(KeptMessage m)
    {
        var f = _f; f.Sel = m; f.Sure = f.NoPic = false; f.Pic = null; f.Parts = new(); f.From = new(); _pic = null; _names?.End(); _names = null; _links = null; _change++; if (m == null) return; f.InFm = Has(m);
        _raw = MessageRule.Parts(m.Body); f.Parts = _raw.ConvertAll(r => Paragraph(r, _ => false)); f.From.Name = f.From.Raw = m.From;
        // whose each link is: FM's own text tells, unseen; then who that is now is asked
        _links = new(); _good = new(); _namesDone = false; _names = new ClubAsk(MessageKeep.Part) { Stays = true }; _namesAt = Time.realtimeSinceStartup; for (int i = 0; i < _raw.Count; i++) Whose(_raw[i], i); Whose(m.FromRaw, -1);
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
                _names.Text(of, "Name", s => { if (MessageRule.Names(words[link], s)) { _good.Add((part, link)); if (part < 0 && _f != null) { _f.From.Ref = of.Get(); _f.From.Raw = raw; } } });
            }
        }
        finally { t.RemoveFromHierarchy(); }
    }
    private static int _odd;
    private static void Names(float now)
    {
        if (_names == null || _namesDone) return; _names.Pump(Idle.ForPage(2)); if (!_names.AllIn && now - _namesAt < 2f) return;
        _namesDone = true; _names.End(); for (int i = 0; i < _raw.Count; i++) { int k = i; _f.Parts[i] = Paragraph(_raw[i], l => _good.Contains((k, l))); } _change++;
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
            case "msg": Choose(f.Book?.Of(of)); return;
            case "delete": f.Sure = true; return;
            case "gone": { var m = f.Sel; int at = f.Show.IndexOf(m); MessageKeep.Delete(m.Key); Fresh(); Choose(f.Show.Count == 0 ? null : f.Show[Math.Clamp(at, 0, f.Show.Count - 1)]); return; }
            case "open": Go(f.Sel); return;
            default: return;
        }
        Fresh(); if (f.Sel == null || !f.Show.Contains(f.Sel)) Choose(f.Show.Count > 0 ? f.Show[0] : null);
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

    // ---- back in FM's inbox -----------------------------------------------------------------------------------------------------------------------------------------------

    private sealed class Going { public string Key; public int Uid, Step, Beats; public float From, At; }
    private static Going _going;
    private static void Go(KeptMessage m)
    {
        if (m == null || _going != null) return; int uid = MessageKeep.UidOf(m.Key) ?? 0; if (uid == 0) { _f.InFm = false; return; } if (uid == _uid) { Close(); return; }
        _going = new Going { Key = m.Key, Uid = uid, From = Time.realtimeSinceStartup }; _f.Opening = true; MessageKeep.Shown = uid; MessageKeep.Anew();
    }
    private static void Opening(float now)
    {
        if (_going is not { } g) { return; }
        if (_uid == g.Uid) { MessageKeep.Note($"opened in FM's inbox after {(now - g.From) * 1000:0} ms"); Arrived(true); return; } if (now - g.From > 3f) { MessageKeep.Note($"FM didn't open it in 3 s (step {g.Step})"); Arrived(false); return; }
        if (!MessageKeep.Settled || _list?.panel == null || now < g.At) return;
        if (g.Step == 0)
        {
            var l = _list.SourceData; int at = -1; for (int i = 0, n = l == null ? 0 : Fm.N(l); i < n && at < 0; i++) if (MessageKeep.Uid(l[i]) == g.Uid) at = i; if (at < 0) { MessageKeep.Note("it isn't in FM's list"); Arrived(false); return; }
            _list.ListElement.ScrollTo(at); g.Step = 1; g.At = now + 0.06f; return;
        }
        g.At = now + 0.06f; var rows = _list.Query<VisualElement>("NewsItemButton", (string)null).ToList(); for (int i = 0; i < rows.Count; i++)
        {
            if (rows[i].TryCast<SIButton>() is not { } b || b.resolvedStyle.display == DisplayStyle.None || MessageKeep.Uid(Fm.Context(b, "newsitem", out _)?.Get()) != g.Uid) continue;
            b.SimulateButtonClick(false); g.Step = 2; g.At = now + 1f; return;
        }
    }
    private static void Arrived(bool well) { _going = null; MessageKeep.Shown = 0; MessageKeep.Anew(); if (well) Close(); else if (_f != null) { _f.Opening = false; _f.InFm = false; _change++; } }
}
