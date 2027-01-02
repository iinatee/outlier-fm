using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BepInEx;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.Input;
using UnityEngine;
using Mouse = UnityEngine.InputSystem.Mouse;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.12: the bookmarks of the page list in categories (owner, 23 Dec 03:22: "collapsible categories, and scrollable in it's own
// right"; 03:30 "Your own categories", "initially sorted automatically, but able to be customised", "I'd like custom ones").
//  * FM still keeps which of its own bookmarks are chosen (its cog), and opens them. Its list lies hidden under this one, and comes
//    back if this is switched off ([Views] BookmarkCategories) or fails.
//  * What stands where: MarkBook.cs. Any page as a bookmark: MarkPages.cs. Kept in BepInEx/config/outlier-bookmarks.txt.
//  * A press on a category folds it, on a bookmark opens it; a bookmark is dragged to another place; the right mouse button and the
//    + beside the heading open the menus.
//  * The mouse's place and its left button are read while a bookmark is held, as Tip does: nothing here takes the mouse from FM.
internal static class Marks
{
    private const float LookEvery = 0.25f, Head = 30f, Left = 16f, Indent = 30f, Right = 12f, FontMark = 13.5f, FontLeast = 12f, Faded = 26f;
    private static Color Name => Hex(Olr.Second); private static Color Quiet => Hex(Olr.Soft); private static Color Count => Hex(Olr.Mute); private static Color Lit => Hex(Olr.Rule); private static Color Edge => Hex(Olr.Accent); private static Color Ground => Hex(Olr.Well); private static Color None => new(0, 0, 0, 0);

    private static MarkBook _book;
    private static VisualElement _marks, _fmList, _plus, _cog, _box, _line, _fade;
    private static ScrollView _sv;
    private static Label _meas;
    private static readonly List<object> Keep = new(), RowKeep = new(), MenuKeep = new();
    private static readonly List<VisualElement> Els = new();
    private static readonly List<Label> Texts = new();
    private static List<MarkBook.Row> _rows = new();
    private static readonly Dictionary<string, (string Name, BookmarkInfo Info)> Fms = new();
    private static GameWorldTabsAndBookmarksModule _module;
    // FM's part that fills the top bar, null until it was found (TabLists)
    internal static GameWorldTabsAndBookmarksModule Module => _module;
    private static string _drawn, _lit, _sig = "", _career = "";
    private static bool _broken, _shaky, _more;
    private static float _lookAt, _hereAt = -1f, _triedAt = -1f, _since, _sizeAt = -1f;
    private static int _notes, _finds, _fitIn, _faults;
    private static MarkPages.Found _here;
    private static PanelHistoryManager _history;
    private static int _at = -1;

    private static void Note(string s) { if (_notes++ < 30) Out.Line("marks: " + s); }
    private static string FilePath => Path.Combine(Paths.ConfigPath, "outlier-bookmarks.txt");
    internal static bool Wanted => !_broken && Settings.On("BookmarkCategories") && !Settings.PartOff("marks");
    internal static bool On => _box != null;

    // ---- with the page list (Rail.cs) ---------------------------------------------------------------------------------------------

    // marks: what holds the heading and FM's list; list: what of it is FM's list
    internal static void Take(VisualElement marks, VisualElement list)
    {
        Drop();
        if (!Wanted || marks == null || list == null) return;
        try
        {
            _marks = marks; _since = Time.realtimeSinceStartup;
            _fmList = list;
            while (_fmList.hierarchy.parent != null && !_fmList.hierarchy.parent.ClassListContains("olr-rail-marks-head") && _fmList.hierarchy.parent.Q(null, "olr-rail-marks-head") == null) _fmList = _fmList.hierarchy.parent;
            Build(marks);
            _drawn = _lit = null; _sig = ""; _lookAt = 0f; _finds = 0; _sizeAt = _since + 2f;
        }
        catch (Exception e) { Fail(e); }
    }

    internal static void Drop()
    {
        CloseMenu(); EndEdit(false); EndDrag();
        try { _box?.RemoveFromHierarchy(); _plus?.RemoveFromHierarchy(); _fmList?.style.SetDisplay(true); } catch { }
        _marks = _fmList = _plus = _cog = _box = _line = _fade = null; _sv = null; _meas = null; _down = null; _rows = new(); Els.Clear(); Texts.Clear(); Keep.Clear(); RowKeep.Clear();
    }

    private static void SetDisplay(this IStyle s, bool on) => s.display = on ? DisplayStyle.Flex : DisplayStyle.None;

    private static void Fail(Exception e)
    {
        _broken = true;
        Out.Line($"marks: FM's own list of bookmarks is back for this session: {e.GetType().Name}: {Settings.FirstLine(e.Message)}");
        try { Drop(); } catch { }
    }

    internal static void NewSave() { MarkPages.NewSave(); _module = null; _finds = 0; _sig = ""; _here = null; _ahead = _guess = _opened = null; _new = false; _hereAt = Time.realtimeSinceStartup + 1f; _drawn = null; Early.Clear(); }

    // FM's history moved: another page is open, or will be in a moment
    internal static void Turned(PanelHistoryManager history, int at) { _history = history; _at = at; _turnedAt = Time.realtimeSinceStartup; _new = true; if (_ahead == null) _opened = null; _hereAt = _turnedAt + Up; _looks = 0; CloseMenu(); if (_edit != null) EndEdit(true); }

    // ---- the lit row (0.19) ----------------------------------------------------------------------------------------------------------
    // The owner 23 Dec 19:49: "Sidebar is slow to update." A bookmark was lit 0.35 to 0.6 s after its page. Now the one that is pressed is lit
    // at the press; with any other page the one before goes out as the page begins, and its own is lit at once where the page's number
    // is enough to know it by. What a page is about is only known once it is up (Up): then it is looked at, and that counts.
    private const float Up = 0.2f, Never = 1.2f, NeverOwn = 2.5f;
    private static string _ahead, _guess;                // the bookmark pressed, until its page is up; the one a page's number gives. "": none
    private static string _opened;                       // the bookmark the open page was opened by
    private static float _aheadAt, _turnedAt = -1f;
    private static bool _new;                            // a page has begun
    private static int _looks, _timed;                   // _looks: at this page, so far

    private static void Ahead(string mark) { _ahead = _opened = mark; _guess = null; _aheadAt = Time.realtimeSinceStartup; _new = false; _hereAt = -1f; Light(); }      // a look still due would be at the page before

    private static void Follow(float now)
    {
        if (_book == null || _drawn == null) return;
        if (_new)
        {
            _new = false;
            if (_ahead == null && MarkPages.Next(_history, _at) is { Uid: not 0 } n)
            {
                _guess = MarkBook.Guess(_lit, n.Uid, n.Whole, There, m => MarkBook.Own(m) && _book.Pages.TryGetValue(m, out var p) ? p.Uid : 0);
                Light();
            }
        }
        if (_hereAt >= 0f && now >= _hereAt)
        {
            _hereAt = -1f;
            Here();
            // a page that takes longer to come up is looked at again; until then what was lit stays
            if (Open_() == "" && MarkBook.Again(++_looks, _here?.Page != null, _ahead != null) is > 0f and var wait) { _hereAt = now + wait; return; }
            string was = _lit, how = _ahead != null ? $"lit at the press, {(_turnedAt - _aheadAt) * 1000:0} ms before FM began the page" : _guess is { Length: > 0 } ? "lit as the page began" : "lit once the page was up";
            _ahead = _guess = null;
            Light();
            if (_lit != "" && now - _turnedAt < 3f && _timed++ < 8) Note($"the open page's bookmark was {how}; sure {(now - _turnedAt) * 1000:0} ms after it began{(was == _lit ? "" : ", another than thought")}");
        }
        if (_ahead != null && _hereAt < 0f && now - _aheadAt > (MarkBook.Own(_ahead) ? NeverOwn : Never)) { _ahead = _opened = null; Here(); Light(); }      // FM didn't open it
    }

    private static void Build(VisualElement marks)
    {
        var head = marks.Q(null, "olr-rail-marks-head");
        if (head != null)
        {
            _plus = new VisualElement { name = "olr-marks-add" };
            _plus.AddToClassList("olr-mark");
            var p = _plus.style;
            p.width = 18; p.height = 18; p.marginLeft = StyleKeyword.Auto; p.marginRight = 7; Radius(_plus, 4);
            Paint(_plus, (g, r) =>
            {
                g.strokeColor = Hex(Olr.Mute); g.lineWidth = 1.6f; g.lineCap = LineCap.Round;
                g.BeginPath(); g.MoveTo(new Vector2(r.center.x - 4.5f, r.center.y)); g.LineTo(new Vector2(r.center.x + 4.5f, r.center.y));
                g.MoveTo(new Vector2(r.center.x, r.center.y - 4.5f)); g.LineTo(new Vector2(r.center.x, r.center.y + 4.5f)); g.Stroke();
            }, Keep);
            Slots.Click(_plus, () => Safe(AddMenu), Keep);
            _cog = head.hierarchy.childCount > 0 ? head.hierarchy[head.hierarchy.childCount - 1] : null;
            head.hierarchy.Insert(Math.Max(0, head.hierarchy.childCount - 1), _plus);     // before FM's cog
        }
        _box = new VisualElement { name = "olr-marks" };
        var s = _box.style;
        s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch;
        _sv = new ScrollView(ScrollViewMode.Vertical);
        _sv.style.flexGrow = 1; _sv.style.flexShrink = 1; _sv.style.minHeight = 0;
        SlimScroll(_sv);
        _sv.contentContainer.style.paddingRight = 0;          // a row's fill runs to the edge; its words stop before the bar
        _sv.verticalScroller.style.right = 4;
        _sv.mouseWheelScrollSize = 40f;
        _box.Add(_sv);
        _meas = Lbl(_box, "", FontMark, None);
        _meas.style.position = Position.Absolute; _meas.style.whiteSpace = WhiteSpace.NoWrap;
        _fade = new VisualElement { pickingMode = PickingMode.Ignore };
        var f = _fade.style; f.position = Position.Absolute; f.left = 0; f.right = 12; f.bottom = 0; f.height = Faded; f.display = DisplayStyle.None;
        Paint(_fade, (g, r) =>
        {
            for (int i = 0; i < 13; i++)
            {
                g.fillColor = new Color(Ground.r, Ground.g, Ground.b, (i + 1) / 14f);
                float y = r.yMin + r.height * i / 13f, h = r.height / 13f;
                g.BeginPath(); g.MoveTo(new Vector2(r.xMin, y)); g.LineTo(new Vector2(r.xMax, y)); g.LineTo(new Vector2(r.xMax, y + h)); g.LineTo(new Vector2(r.xMin, y + h)); g.ClosePath(); g.Fill();
            }
        }, Keep);
        _box.Add(_fade);
        _more = false;
        Action<PointerDownEvent> down = e => Safe(() => Pressed(e));
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(down);
        Keep.Add(down); Keep.Add(d);
        _box.RegisterCallback(d);
        marks.hierarchy.Add(_box);
        _fmList.style.SetDisplay(false);
    }

    private static void Safe(Action a) { try { a(); } catch (Exception e) { Note(Settings.FirstLine(e.Message)); } }

    // ---- each frame ----------------------------------------------------------------------------------------------------------------

    // A fault here must never leave him without bookmarks or with FM's keys held off: after a few, FM's own list is back
    internal static void Tick(float now)
    {
        try { Step(now); }
        catch (Exception e)
        {
            Note($"{e.GetType().Name}: {Settings.FirstLine(e.Message)}");
            if (++_faults >= 5) Fail(e); else if (_edit != null || _keys) EndEdit(false);
        }
    }

    private static void Step(float now)
    {
        if (_box == null) return;
        if (!Wanted || _box.panel == null) { Drop(); return; }
        MarkPages.Tick(now); Hears();
        if (!Rail.Beside) { if (_menu != null) CloseMenu(); if (_edit != null) EndEdit(true); if (_down != null) EndDrag(); return; }     // a match, a page that fills the screen
        if (_down != null) Held(now);
        if (_edit != null) Editing();
        if (_fitIn > 0 && --_fitIn == 0 && !Fit()) _fitIn = 10;
        Follow(now);
        if (_late && !Glide.Later) { _late = false; Light(); }
        Glides();
        if (now < _lookAt) return;
        _lookAt = now + LookEvery;
        if (_book == null) Load();
        if (_triedAt >= 0f && now > _triedAt + 2f) { _triedAt = -1f; _book.Trying = ""; Save(); }     // the page he opened stands
        if (MarkPages.Numbered()) Save();
        if (_career != MarkPages.Career)
        {
            _career = MarkPages.Career; _drawn = null;
            if (_career != "" && Early.Count > 0) { foreach (var p in Early) p.Career = _career; Early.Clear(); Save(); }
        }
        if (!Fresh()) { Fail(new InvalidOperationException("FM's bookmarks were not found")); return; }
        _above = Rail.RowsUp;
        Draw();
        Light();
        var bar = _sv.verticalScroller;
        bool more = _sv.contentContainer.layout.height - _sv.layout.height - _sv.scrollOffset.y > 2f && bar != null;
        if (more != _more) { _more = more; _fade.style.SetDisplay(more); }
        if (_sizeAt < 0f || now < _sizeAt) return;
        _sizeAt = -1f;                                       // for the log, once each time the list comes up: in 0.30 it was made too low in a new game
        Note($"{_rows.Count(x => x.Mark != null)} bookmarks and {_rows.Count(x => x.Mark == null)} categories show, {_sv.contentContainer.layout.height:0} high, with room for {_sv.layout.height:0}");
    }

    // The page he is on, for "Bookmark this page" and the lit row
    private static void Here()
    {
        MarkPages.Refresh(Time.realtimeSinceStartup);
        try { _here = _history == null ? null : MarkPages.Now(_history, _at, Rail.PageName); PrefReturn.Kept(_here?.Page); }
        catch (Exception e) { _here = null; Note("the open page could not be read: " + Settings.FirstLine(e.Message)); }
    }

    // FM's own bookmarks, as its list has them now. False: they are nowhere to be found
    private static bool Fresh()
    {
        if (_module == null)
        {
            if (++_finds > 40) return false;
            var all = Resources.FindObjectsOfTypeAll<GameWorldTabsAndBookmarksModule>();
            for (int i = 0; i < all.Length && _module == null; i++) if (all[i].m_currentSelectedBookmarksList?.m_value != null) _module = all[i];
            if (_module == null) return true;
        }
        var list = _module.m_currentSelectedBookmarksList?.m_value?.m_bookmarks;
        if (list == null) return true;
        int n = list.Count;
        string sig = list.Pointer + "/" + n + "/" + list._version;
        if (sig == _sig) return true;
        _sig = sig;
        Fms.Clear();
        var got = new List<(uint, string)>();
        for (int i = 0; i < n; i++)
        {
            var b = list[i];
            if (b == null) continue;
            uint uid = b.PanelUID;
            if (uid == 0) continue;
            got.Add((uid, b.MainPanelIDRef?.AssetGUID ?? ""));
            string name = Fm.Text(b.BookmarkText ?? "") ?? "";
            if (name == "") _sig = "";                          // FM hasn't put its words to it yet: looked at again
            Fms[MarkBook.Of(uid)] = (name, b);
        }
        if (_book.Sort(got)) Save();
        return true;
    }

    private static readonly List<MarkBook.Page> Early = new();      // kept before the game had said which career it is: theirs as soon as it has
    private static bool _above = true;                   // the rows MarkBook.Listed knows stand in the list above
    // Whether a bookmark shows: FM has it chosen, or a page of his own is of this career, and no row of the list above opens the same page
    private static bool There(string mark) => MarkBook.Own(mark) ? _book.Pages.TryGetValue(mark, out var p) && p.In(_career) && !(_above && MarkBook.Listed(p))
        : Fms.ContainsKey(mark) && !(_above && MarkBook.Listed(uint.Parse(mark)));
    private static string Words(string mark) => MarkBook.Own(mark) ? _book.Pages[mark].Title : Fms[mark].Name;

    // ---- the list ------------------------------------------------------------------------------------------------------------------

    private static void Draw()
    {
        var rows = _book.Rows(There);
        string what = string.Join("\n", rows.Select(r => r.Mark == null ? $"{r.Group}\t{_book.Groups[r.Group].Name}\t{_book.Groups[r.Group].Shut}\t{r.Count}" : r.Mark + "\t" + Words(r.Mark)));
        if (what == _drawn || _down != null) return;
        _drawn = what; _rows = rows; _lit = null; _again = true;
        _sv.contentContainer.Clear(); Els.Clear(); Texts.Clear(); Lent.Over(RowKeep); _line = null;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var e = new VisualElement();
            e.AddToClassList("olr-mark"); e.AddToClassList("HasSIClickable");
            var s = e.style;
            s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.flexShrink = 0; s.paddingRight = r.Mark == null ? Left : Right;      // a name may run up to the scroll bar, a count stays under the cog
            Label l;
            if (r.Mark == null)
            {
                s.height = MarkBook.GroupH; s.paddingLeft = Left; if (i > 0) s.marginTop = MarkBook.Gap;
                Chevron(e, _book.Groups[r.Group].Shut);
                l = Lbl(e, _book.Groups[r.Group].Name, 13f, Name, true);
                l.style.marginLeft = 5;
                Lbl(e, r.Count.ToString(), 12f, Count).style.marginLeft = 8;
            }
            else
            {
                s.height = MarkBook.MarkH; s.paddingLeft = Indent;
                l = Lbl(e, Words(r.Mark), FontMark, Quiet);
            }
            l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.overflow = Overflow.Hidden; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.textOverflow = TextOverflow.Ellipsis;
            l.style.unityTextAlign = TextAnchor.MiddleLeft;
            _sv.contentContainer.Add(e); Els.Add(e); Texts.Add(l);
        }
        _fitIn = 2;              // once they are laid out, unless they can be measured now
        Fit();
    }

    private static void Chevron(VisualElement into, bool shut)
    {
        var c = new VisualElement { pickingMode = PickingMode.Ignore };
        c.style.width = 9; c.style.height = 9; c.style.flexShrink = 0;
        Paint(c, (g, r) =>
        {
            g.strokeColor = Hex(Olr.Mute); g.lineWidth = 1.6f; g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            g.BeginPath();
            if (shut) { g.MoveTo(new Vector2(r.xMin + 3f, r.yMin + 1f)); g.LineTo(new Vector2(r.xMin + 6.5f, r.center.y)); g.LineTo(new Vector2(r.xMin + 3f, r.yMax - 1f)); }
            else { g.MoveTo(new Vector2(r.xMin + 1f, r.yMin + 3f)); g.LineTo(new Vector2(r.center.x, r.yMin + 6.5f)); g.LineTo(new Vector2(r.xMax - 1f, r.yMin + 3f)); }
            g.Stroke();
        }, RowKeep);
        into.Add(c);
    }

    // A long name gets smaller before it is cut off; one that is cut off all the same is whole in its tooltip (Told)
    private static bool Fit()
    {
        float wide = _box.layout.width;
        if (float.IsNaN(wide) || wide < 60f || _meas.resolvedStyle.fontSize < 1f) return false;
        _fitIn = 0;                                             // once for each drawing: a name cut here is not measured again
        for (int i = 0; i < _rows.Count && i < Texts.Count; i++)
        {
            var r = _rows[i]; var l = Texts[i]; string t = l.text;
            float full = r.Mark == null ? 13f : FontMark, room = r.Mark == null ? wide - Left - 14f - Left - 8f - 7f * r.Count.ToString().Length : wide - Indent - Right;
            bool bold = r.Mark == null;
            float need = Wide(t, full, bold), size = need <= room ? full : Math.Max(FontLeast, (float)Math.Floor(full * room / need * 4f) / 4f);
            if (size != full) l.style.fontSize = size;
            if (need * size / full <= room + 0.5f) continue;
            l.text = MarkBook.Fit(t, s => Wide(s, size, bold) <= room);
        }
        return true;
    }

    private static float Wide(string t, float size, bool bold)
    {
        _meas.style.unityFontStyleAndWeight = bold ? FontStyle.Bold : FontStyle.Normal;
        return _meas.MeasureTextSize(t, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * size / _meas.resolvedStyle.fontSize * (bold ? 1.06f : 1f);
    }

    // ---- the tooltips (0.14, Rail.Told) ----------------------------------------------------------------------------------------------

    // A menu is open, a name is being typed or a bookmark dragged: none then
    internal static bool Busy => _menu != null || _edit != null || _down is { Moving: true };

    // What the mouse is on among the bookmarks: which, where it stands and what there is to say of it
    internal static (string Row, Rect Where, Func<RailCard> Card) Told(Vector2 at, Func<string, string> page)
    {
        if (_plus != null && _plus.worldBound.Contains(at)) return ("+", _plus.worldBound, RailCards.Plus);
        if (_cog != null && _cog.worldBound.Contains(at)) return ("cog", _cog.worldBound, () => RailCards.Cog(_module == null ? -1 : Fms.Keys.Count(There), Choice()));
        if (_book == null || !_sv.worldBound.Contains(at) || _sv.verticalScroller.worldBound.Contains(at)) return ("", default, null);
        int i = RowAt(at);
        if (i < 0 || i >= _rows.Count) return ("", default, null);
        var r = _rows[i]; var where = Els[i].worldBound;
        if (r.Mark == null) return ("group " + r.Group, where, () => RailCards.Group(_book.Groups[r.Group].Name, r.Count, _book.Groups[r.Group].Shut));
        if (!There(r.Mark)) return ("", default, null);
        if (!MarkBook.Own(r.Mark)) return (r.Mark, where, () => RailCards.Mark(uint.Parse(r.Mark), Words(r.Mark), page, RailRead.Now()) ?? new RailCard { Name = Words(r.Mark) });
        return (r.Mark, where, () => { var p = _book.Pages[r.Mark]; return RailCards.Own(p.Title, MarkBook.About(p), p.Args.Any(a => a.Kind == 'm'), p.Lacks == null ? null : MarkBook.Word(p.Lacks) ?? ""); });
    }

    // How many bookmarks FM has to choose from that would show here. -1: it hasn't said
    private static int Choice()
    {
        var all = _module?.m_allBookmarksList?.m_value?.m_bookmarks;
        if (all == null) return -1;
        int n = 0;
        for (int i = 0; i < all.Count; i++) if (all[i] is { } b && !(_above && MarkBook.Listed(b.PanelUID))) n++;
        return n;
    }

    // The bookmark of the page that is open, as last looked at. "": none
    private static string Open_()
    {
        if (_here?.Page is not { } p) return "";
        if (_book.Find(p) is { } own && There(own.Id)) return own.Id;
        if (!p.OfOne && There(MarkBook.Of(p.Uid))) return MarkBook.Of(p.Uid);
        // one that is always about the next opponent opens a page about that club: the same page by its number
        return _opened != null && There(_opened) && (MarkBook.Own(_opened) ? _book.Pages[_opened].Uid == p.Uid : _opened == MarkBook.Of(p.Uid)) ? _opened : "";
    }

    private static void Light()
    {
        string lit = _ahead ?? _guess ?? Open_();
        if (lit == _lit) return;
        if (_ahead == null && Glide.Later) { _late = true; return; }          // its words with the mark
        _lit = lit;
        for (int i = 0; i < _rows.Count; i++) if (_rows[i].Mark is { } m) Mark(i, m == lit);
        Glides();
    }

    // The mark under the lit one goes there from the one before (Glide). Drawn anew, the rows have no place yet: it comes to stand under its own then, without the way
    private static bool _again, _glided, _late;
    private static void Glides()
    {
        // (the lit row has the fill and the line itself where the mark has gone, or hasn't come yet)
        if (_glided != Glide.On && _rows != null) { _glided = Glide.On; for (int i = 0; i < _rows.Count && i < Els.Count; i++) if (_rows[i].Mark is { } m) Mark(i, m == _lit); }
        if (!Glide.On || _sv == null || Glide.Later) return;      // later: FM is making the page, and nothing could move
        int at = string.IsNullOrEmpty(_lit) ? -1 : _rows.FindIndex(r => r.Mark == _lit);
        if (at < 0 || at >= Els.Count) { Glide.Book.Rule.None(); _again = false; return; }
        var a = Els[at].layout; if (!(a.width > 1f && a.height > 1f)) return;
        Glide.Book.Into(_sv.contentContainer);
        if (Glide.Book.Rule.To(_lit, new GlideRule.Box(a.x, a.y, a.width, a.height), _again || Glide.Pictured, _ahead == _lit))
        {
            var s = Glide.Book.El.style; s.backgroundColor = new StyleColor(Lit); s.borderLeftWidth = 3; s.borderLeftColor = Edge;
            Glide.Book.Draw();
        }
        _again = false;
    }

    private static void Mark(int i, bool on)
    {
        var s = Els[i].style;
        bool own = on && !Glide.On;                             // else the mark that lies under the rows has the fill and the line
        s.backgroundColor = own ? new StyleColor(Lit) : new StyleColor(StyleKeyword.Null);
        s.borderLeftWidth = own ? 3 : 0; s.borderLeftColor = Edge; s.paddingLeft = own ? Indent - 3 : Indent;
        Texts[i].style.color = on ? Color.white : Quiet;
    }

    // ---- the mouse -----------------------------------------------------------------------------------------------------------------

    private sealed class Down { public int Row; public Vector2 From; public bool Moving; public VisualElement Ghost; public int Into = -1; public string Before; public int Over = -1; public float Last; }
    private static Down _down;

    private static int RowAt(Vector2 world)
    {
        for (int i = 0; i < Els.Count; i++) if (Els[i].worldBound.Contains(world)) return i;
        return -1;
    }

    private static void Pressed(PointerDownEvent e)
    {
        var p = e.position; var at = new Vector2(p.x, p.y);
        int row = RowAt(at);
        if (_sv.verticalScroller.worldBound.Contains(at)) return;
        CloseMenu();
        if (e.button == 1) { e.StopPropagation(); if (row < 0) AddMenu(at); else if (_rows[row].Mark == null) GroupMenu(_rows[row].Group, at); else MarkMenu(_rows[row], at); return; }
        if (e.button != 0 || row < 0) return;
        _down = new Down { Row = row, From = at, Last = Time.realtimeSinceStartup };
    }

    private static Vector2 Pointer() { var p = PointerDeviceState.GetPointerPosition(0, ContextType.Player); return new Vector2(p.x, p.y); }

    private static void Held(float now)
    {
        var d = _down;
        if (d.Row >= _rows.Count) { EndDrag(); return; }
        var at = Pointer();
        bool still = Mouse.current?.leftButton.isPressed == true;
        var r = _rows[d.Row];
        if (!d.Moving)
        {
            if (!still)
            {
                _down = null;
                if (RowAt(at) == d.Row) { if (r.Mark == null) { _book.Fold(r.Group); Save(); Draw(); Light(); } else Press(r.Mark); }
                return;
            }
            if (r.Mark == null || (at - d.From).sqrMagnitude < 16f) return;
            d.Moving = true;
            d.Ghost = new VisualElement { pickingMode = PickingMode.Ignore };
            var s = d.Ghost.style;
            s.position = Position.Absolute; s.height = 22; s.paddingLeft = 10; s.paddingRight = 10; s.justifyContent = Justify.Center; s.backgroundColor = Hex(Olr.Rule, 0.94f);
            Radius(d.Ghost, 4); Border(d.Ghost, 1, Hex(Olr.ActionEdge));
            Lbl(d.Ghost, Words(r.Mark), FontMark, Color.white).style.whiteSpace = WhiteSpace.NoWrap;
            _box.panel.visualTree.Add(d.Ghost); Tip.Font(Texts[d.Row], d.Ghost);
            Els[d.Row].style.opacity = 0.35f;
            _line = new VisualElement { pickingMode = PickingMode.Ignore };
            _line.style.position = Position.Absolute; _line.style.left = Indent - 6; _line.style.right = 12; _line.style.height = 2; _line.style.backgroundColor = Edge;
            _sv.contentContainer.Add(_line);
        }
        var root = _box.panel.visualTree; var to = root.WorldToLocal(at);
        d.Ghost.style.left = to.x + 12; d.Ghost.style.top = to.y - 11;
        // near an end of the list it moves on by itself
        var view = _sv.worldBound; float step = (now - d.Last) * 220f; d.Last = now;
        float most = Math.Max(0f, _sv.contentContainer.layout.height - _sv.layout.height), y = _sv.scrollOffset.y;
        if (at.y < view.yMin + 16f && at.y > view.yMin - 40f) y = Math.Max(0f, y - step); else if (at.y > view.yMax - 16f) y = Math.Min(most, y + step);
        if (Math.Abs(y - _sv.scrollOffset.y) > 0.01f) _sv.scrollOffset = new Vector2(0, y);
        bool over = at.x >= view.xMin - 20f && at.x <= view.xMax + 40f && at.y >= view.yMin - 40f;
        var (into, before, line) = over ? _book.Spot(_rows, _sv.contentContainer.WorldToLocal(at).y) : (-1, null, -1f);
        d.Into = into; d.Before = before;
        _line.style.SetDisplay(into >= 0 && line >= 0f); if (line >= 0f) _line.style.top = line - 1;
        int lit = into >= 0 && line < 0f ? _rows.FindIndex(x => x.Mark == null && x.Group == into) : -1;
        if (lit != d.Over)
        {
            if (d.Over >= 0 && d.Over < Els.Count) Els[d.Over].style.backgroundColor = new StyleColor(StyleKeyword.Null);
            if (lit >= 0) Els[lit].style.backgroundColor = Lit;
            d.Over = lit;
        }
        if (still) return;
        bool moved = into >= 0 && _book.Put(r.Mark, into, before == r.Mark ? After(into, before) : before);
        EndDrag();
        if (moved) Save();
        _drawn = null; Draw(); Light();
    }

    // Held over itself: it stays before what comes after it
    private static string After(int g, string mark) { var l = _book.Groups[g].Marks; int i = l.IndexOf(mark); return i >= 0 && i + 1 < l.Count ? l[i + 1] : null; }

    private static void EndDrag()
    {
        var d = _down; _down = null;
        try { d?.Ghost?.RemoveFromHierarchy(); _line?.RemoveFromHierarchy(); if (d != null && d.Row < Els.Count) Els[d.Row].style.opacity = 1f; } catch { }
        _line = null;
    }

    // ---- opening -------------------------------------------------------------------------------------------------------------------

    private static void Press(string mark)
    {
        // after 0.51.0: FM begins once the mark is there (Glide)
        if (!MarkBook.Own(mark))
        {
            var of = Fms[mark].Info; bool card = ContinueCard.On; Glide.Ahead(MarkPages.Uid(of.PanelIDRef?.AssetGUID), true); Ahead(mark);
            Glide.Then(() => { if (_module != null && (card || !ContinueCard.On)) MarkPages.OpenFm(_module, of); else Glide.Not(); });
            return;
        }
        if (_book.Pages[mark].Lacks is { } lacks)       // kept by 0.12 without its club: FM would open an empty page
        {
            Menu(At(mark), MarkBook.Without(lacks), new() { new("", null, "Bookmark that page again to mend it", true), new("Remove this bookmark", () => Remove(mark)) });
            return;
        }
        if (_shaky && _book.Trying == mark)
        {
            Menu(At(mark), "FM closed on this page", new() { new("Open it again", () => { _shaky = false; Open(mark); }), new("Remove this bookmark", () => { _shaky = false; _book.Trying = ""; Remove(mark); }) });
            return;
        }
        Open(mark);
    }

    private static void Open(string mark)
    {
        var p = _book.Pages[mark];
        _shaky = false; _triedAt = -1f; _book.Trying = mark; Save();      // still there at the next start: FM closed on it
        Glide.Ahead(p.Uid, !p.OfOne); Ahead(mark);
        MarkPages.Open(p, why =>
        {
            _triedAt = Time.realtimeSinceStartup;
            if (why == "") return;
            _book.Trying = ""; _triedAt = -1f; Save();
            _ahead = _opened = null; Light();
            Menu(At(mark), why, new() { new("Remove this bookmark", () => Remove(mark)) });
        }, Time.realtimeSinceStartup);
    }

    private static Vector2 At(string mark) { int i = _rows.FindIndex(r => r.Mark == mark); if (i < 0) return Pointer(); var b = Els[i].worldBound; return new Vector2(b.xMax - 30f, b.center.y); }
    private static void Remove(string mark) { _book.Remove(mark); Changed(); }
    private static void Changed() { Save(); Draw(); Light(); }

    // ---- the menus -----------------------------------------------------------------------------------------------------------------

    private sealed record Item(string Text, Action Do, string Under = "", bool Line = false);      // Do null: it can't be done now, Under says why
    private static VisualElement _menu, _away;

    private static void CloseMenu()
    {
        foreach (var e in new[] { _menu, _away }) try { e?.RemoveFromHierarchy(); } catch { }
        _menu = _away = null; Lent.Over(MenuKeep);
    }

    // Escape puts it away, as it does with FM's own (run of 0.58.2). Unity says a press in one frame only: heard between two beats as well (Probe).
    // Escape is FM's Cancel too, which shuts a window of FM's that may be behind the menu. So FM's keys are off while a menu is up, and it gets them
    // back once Escape is up again. Looked at in every frame: FM has one such hold for everybody, and a box of its own that is left ends ours as well.
    internal static void Hears() { if (_menu != null || _keys) Safe(Listen); }

    private static void Listen()
    {
        var esc = UnityEngine.InputSystem.Keyboard.current?.escapeKey;
        if (_menu != null && esc?.wasPressedThisFrame == true) CloseMenu();
        if (_menu != null || _edit != null) Hold(); else if (esc?.isPressed != true) Give();
    }

    private static bool _keys;      // FM's are off: for a menu, or for the name that is typed

    private static bool Hold()
    {
        var keys = ManualSingleton<InputManager>.Instance;
        if (keys == null) return false;
        if (!_keys || !keys.IsExclusiveInputActive) keys.OnExclusiveInputBegin();
        return _keys = true;
    }

    private static void Give()
    {
        if (!_keys) return;
        _keys = false;
        try { ManualSingleton<InputManager>.Instance?.OnExclusiveInputEnd(); } catch (Exception x) { Note("FM's keys: " + Settings.FirstLine(x.Message)); }
    }

    private static void AddMenu() { if (_menu != null) { CloseMenu(); return; } var b = _plus.worldBound; AddMenu(new Vector2(b.xMin, b.yMax + 2f)); }
    private static void AddMenu(Vector2 at)
    {
        var l = Page(-1);
        l.Add(new("New category", () => Name_(_book.Add("New category")), Line: true));
        Menu(at, "", l);
    }

    // "Bookmark this page", into this category (-1: his own, "Custom")
    private static List<Item> Page(int group)
    {
        Here();
        var l = new List<Item>(); string say = group < 0 ? "Bookmark this page" : "Bookmark this page here";
        var p = _here?.Page;
        if (_here is { Page: null, Said: not "" } no) Note($"this page can't be kept: {no.Said}");
        if (p == null) { l.Add(new(say, null, _here?.Why is { Length: > 0 } w ? w : "No page is open")); return l; }
        bool has = _book.Find(p) != null || !p.OfOne && There(MarkBook.Of(p.Uid));
        if (_above && MarkBook.Listed(p)) l.Add(new(say, null, "It is in the list above already"));
        else if (has) l.Add(new(say, null, "It is in your bookmarks already"));
        else
        {
            var f = _here;
            l.Add(new(say, () => { p.Career = MarkPages.Career; if (p.Career == "") Early.Add(p); string id = _book.Keep(p, group); MarkPages.Number(f); Show(id); }, p.Title));
        }
        if (_here.Next is { } next && _book.Find(next) == null) l.Add(new("Always for your next opponent", () => Show(_book.Keep(next, group)), next.Title));
        return l;
    }

    // Seen where it went: its category open, the list there
    private static void Show(string mark)
    {
        int g = _book.Groups.FindIndex(x => x.Marks.Contains(mark));
        if (g >= 0) _book.Groups[g].Shut = false;
        Changed();
        See(_rows.FindIndex(r => r.Mark == mark));
    }

    private static void See(int row)
    {
        if (row < 0) return;
        float top = MarkBook.Top(_rows, row), h = _sv.layout.height, y = _sv.scrollOffset.y;
        if (float.IsNaN(h)) return;
        if (top < y) _sv.scrollOffset = new Vector2(0, top); else if (top + MarkBook.GroupH > y + h) { _seeAt = top + MarkBook.GroupH - h; _sv.schedule.Execute((Il2CppSystem.Action)(Action)(() => Safe(() => { if (_sv != null) _sv.scrollOffset = new Vector2(0, _seeAt); }))); }
    }
    private static float _seeAt;

    private static void MarkMenu(MarkBook.Row r, Vector2 at)
    {
        var l = new List<Item>(); string m = r.Mark;
        if (MarkBook.Own(m)) { l.Add(new("Rename", () => Name_(m))); l.Add(new("Remove", () => Remove(m))); }
        bool first = l.Count > 0;
        for (int g = 0; g < _book.Groups.Count; g++)
        {
            if (g == r.Group) continue;
            int to = g;
            l.Add(new("Move to " + _book.Groups[g].Name, () => { _book.Put(m, to); Changed(); }, Line: first)); first = false;
        }
        l.Add(new("Move to a new category", () => { int g = _book.Add("New category", r.Group); _book.Put(m, g); Name_(g); }, Line: first));
        if (!MarkBook.Own(m)) l.Add(new("", null, "FM's own: take it off with the cog", true));
        Menu(at, Words(m), l);
    }

    private static void GroupMenu(int g, Vector2 at)
    {
        var l = Page(g);
        l.Add(new("Rename", () => Name_(g), Line: true));
        if (_book.Groups.Count > 1)
        {
            var shown = _rows.Where(r => r.Mark == null).Select(r => r.Group).ToList();
            if (shown.Count > 0 && shown[0] != g) l.Add(new("Move up", () => { _book.Move(g, -1, There); Changed(); }));
            if (shown.Count > 0 && shown[^1] != g) l.Add(new("Move down", () => { _book.Move(g, 1, There); Changed(); }));
            l.Add(new("Delete category", () => { _book.Delete(g); Changed(); }, _book.Groups[g].Marks.Count > 0 ? "Its bookmarks go to " + _book.Groups[g > 0 ? g - 1 : 1].Name : ""));
        }
        l.Add(new("New category below", () => Name_(_book.Add("New category", g)), Line: true));
        Menu(at, _book.Groups[g].Name, l);
    }

    // Outlier's menu (RecruitData.Menu): no box a row, lit across, a line at its left edge
    private static void Menu(Vector2 at, string title, List<Item> items)
    {
        CloseMenu();
        var root = _box?.panel?.visualTree;
        if (root == null) return;
        _away = new VisualElement { name = "olr-marks-away" };
        _away.style.position = Position.Absolute; _away.style.left = 0; _away.style.top = 0; _away.style.right = 0; _away.style.bottom = 0;
        Action<PointerDownEvent> shut = e => { CloseMenu(); e.StopPropagation(); };
        var sd = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(shut);
        MenuKeep.Add(shut); MenuKeep.Add(sd); _away.RegisterCallback(sd);
        root.Add(_away);
        _menu = new VisualElement { name = "olr-marks-menu" };
        var s = _menu.style;
        const float width = 288f;
        s.position = Position.Absolute; s.width = width; s.backgroundColor = Hex(Olr.Lifted); s.paddingTop = 6; s.paddingBottom = 6;
        Border(_menu, 1, Hex(Olr.ActionEdge)); Radius(_menu, 6);
        float h = 14f;
        if (title != "")
        {
            var t = Cut(Lbl(_menu, title, 13f, Hex(Olr.Accent), true));
            t.style.marginLeft = 14; t.style.marginRight = 14; t.style.height = 24; t.style.unityTextAlign = TextAnchor.MiddleLeft; h += 24f;
        }
        VisualElement into = _menu;
        float all = items.Sum(i => (i.Text == "" ? 24f : i.Under != "" ? 42f : 28f) + (i.Line ? 9f : 0f)), room = root.layout.height - 40f - h;
        if (all > room)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.height = room; SlimScroll(sv); sv.mouseWheelScrollSize = 40f;
            _menu.Add(sv); into = sv.contentContainer; all = room;
        }
        h += all;
        bool any = title != "";
        foreach (var i in items)
        {
            if (i.Line && any) { var ln = new VisualElement(); ln.style.height = 1; ln.style.marginTop = 4; ln.style.marginBottom = 4; ln.style.flexShrink = 0; ln.style.backgroundColor = new Color(0.89f, 0.91f, 0.93f, 0.12f); into.Add(ln); }
            any = true;
            var r = new VisualElement();
            r.style.height = i.Text == "" ? 24 : i.Under != "" ? 42 : 28; r.style.flexShrink = 0; r.style.justifyContent = Justify.Center; r.style.paddingLeft = 14; r.style.paddingRight = 14;
            if (i.Text != "") Cut(Lbl(r, i.Text, 14f, i.Do != null ? Hex(Olr.Text) : Hex(Olr.Dim)));
            if (i.Under != "") Cut(Lbl(r, i.Under, 12f, Hex(Olr.Mute)));
            into.Add(r);
            if (i.Do == null) continue;
            Tip.Hot(r, None, Hex(Olr.Picked), None, None);        // the menu lies outside FM's styles
            var go = i.Do;
            Slots.Click(r, () => { CloseMenu(); Safe(go); }, MenuKeep);
        }
        var p = root.WorldToLocal(at);
        s.left = Math.Max(4f, Math.Min(p.x, root.layout.width - width - 8f));
        s.top = Math.Max(4f, Math.Min(p.y, root.layout.height - h - 8f));
        root.Add(_menu);
        Tip.Font(_meas, _menu);
        Hold();
    }

    private static Label Cut(Label l) { l.style.whiteSpace = WhiteSpace.NoWrap; l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis; return l; }

    // ---- a new name ----------------------------------------------------------------------------------------------------------------

    private sealed class Edit { public TextField Box; public VisualElement Away; public Action<string> Say; public string Was; public int Wait; public float From; public bool Focus; public int Row; public readonly List<object> Keep = new(); }
    private static Edit _edit;

    private static void Name_(int group) { _book.Groups[group].Shut = _book.Groups[group].Shut && _book.Groups[group].Marks.Count > 0; Changed(); int row = _rows.FindIndex(r => r.Mark == null && r.Group == group); Type(row, _book.Groups[group].Name, s => _book.Rename(group, s)); }
    private static void Name_(string mark) => Type(_rows.FindIndex(r => r.Mark == mark), _book.Pages[mark].Title, s => { if (MarkBook.Clean(s) is { Length: > 0 } t) _book.Pages[mark].Title = t; });

    // Unity's own text box over the row. FM's keys (space is Continue) are held off the way FM's own text boxes do it, and given back
    // whatever happens to the box. Enter or a press elsewhere keeps the name, Escape leaves the old one.
    private static void Type(int row, string now, Action<string> say)
    {
        EndEdit(true);
        if (row < 0) return;
        See(row);
        if (!Hold()) { Note("no text box: FM's keys can't be held off"); return; }
        var root = _box.panel.visualTree;
        var e = _edit = new Edit { Say = say, Was = now, Wait = 2, From = Time.realtimeSinceStartup };
        e.Away = new VisualElement();
        e.Away.style.position = Position.Absolute; e.Away.style.left = 0; e.Away.style.top = 0; e.Away.style.right = 0; e.Away.style.bottom = 0;
        Action<PointerDownEvent> off = x => { x.StopPropagation(); EndEdit(true); };
        var od = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(off);
        e.Keep.Add(off); e.Keep.Add(od); e.Away.RegisterCallback(od);
        root.Add(e.Away);
        var t = e.Box = new TextField { maxLength = MarkBook.LongestName };
        t.SetValueWithoutNotify(now);
        var s = t.style;
        s.position = Position.Absolute; s.height = 24; s.marginLeft = s.marginRight = s.marginTop = s.marginBottom = 0; s.paddingLeft = s.paddingRight = 7; s.paddingTop = s.paddingBottom = 0;
        s.backgroundColor = Hex(Olr.Well); s.color = Color.white; s.fontSize = FontMark; s.flexDirection = FlexDirection.Row; s.alignItems = Align.Stretch;
        Border(t, 1, Edge); Radius(t, 4);
        Plain(t, FontMark);
        Action<KeyDownEvent> key = k =>
        {
            if (k.keyCode is KeyCode.Return or KeyCode.KeypadEnter) { k.StopPropagation(); EndEdit(true); }
            else if (k.keyCode == KeyCode.Escape) { k.StopPropagation(); EndEdit(false); }
        };
        var kd = DelegateSupport.ConvertDelegate<EventCallback<KeyDownEvent>>(key);
        e.Keep.Add(key); e.Keep.Add(kd); t.RegisterCallback(kd, TrickleDown.TrickleDown);
        root.Add(t);
        Tip.Font(_meas, t);
        Place(row);
    }

    // what is inside Unity's text box: no box, room or line of its own (also Edit Search's search box)
    internal static void Plain(TextField t, float size)
    {
        foreach (var inner in new[] { "unity-text-input", null })
        {
            var x = inner != null ? t.Q(inner, (string)null) : t.Q(null, "unity-text-element");
            if (x == null) continue;
            var q = x.style;
            q.flexGrow = 1; q.flexShrink = 1; q.marginLeft = q.marginRight = q.marginTop = q.marginBottom = 0; q.paddingLeft = q.paddingRight = q.paddingTop = q.paddingBottom = 0;
            q.backgroundColor = None; q.color = Color.white; q.fontSize = size; q.unityTextAlign = TextAnchor.MiddleLeft; q.whiteSpace = WhiteSpace.NoWrap; q.overflow = Overflow.Hidden;
            q.borderLeftWidth = q.borderRightWidth = q.borderTopWidth = q.borderBottomWidth = 0;
        }
    }


    private static void Place(int row)
    {
        if (_edit == null || row < 0 || row >= Els.Count) return;
        var b = Els[row].worldBound; var p = _box.panel.visualTree.WorldToLocal(new Vector2(b.xMin, b.center.y));
        float left = _rows[row].Mark == null ? Left + 6f : Indent - 8f;
        _edit.Box.style.left = p.x + left; _edit.Box.style.top = p.y - 12f; _edit.Box.style.width = Math.Max(120f, _box.layout.width - left - 6f);
        _edit.Row = row;
    }

    private static void Editing()
    {
        var e = _edit;
        if (e.Box.panel == null) { EndEdit(true); return; }
        if (e.Wait > 0 && --e.Wait == 0) { Place(e.Row); e.Box.Focus(); e.Box.SelectAll(); return; }
        if (e.Wait > 0) return;
        bool has = e.Box.panel.focusController?.focusedElement?.TryCast<VisualElement>() is { } f && (f.Pointer == e.Box.Pointer || e.Box.Contains(f));
        if (has) e.Focus = true;
        else if (e.Focus) EndEdit(true);                                            // something else took the keys
        else if (Time.realtimeSinceStartup - e.From > 1.5f) { Note("the text box didn't get the keys"); EndEdit(false); }
    }

    private static void EndEdit(bool keep)
    {
        var e = _edit; _edit = null;
        string s = null;
        if (e != null) try { s = e.Box.text; e.Box.RemoveFromHierarchy(); e.Away.RemoveFromHierarchy(); } catch { }
        Give();
        if (e == null || !keep || s == null || s == e.Was) return;
        Safe(() => { e.Say(s); Changed(); });
    }

    // ---- the file ------------------------------------------------------------------------------------------------------------------

    private static void Load()
    {
        _book = new MarkBook();
        try
        {
            if (!File.Exists(FilePath)) return;
            if (!File.Exists(FilePath + ".0190")) File.Copy(FilePath, FilePath + ".0190");      // as it was before 0.19.1 first wrote it: some no longer show (MarkBook.Listed)
            var b = MarkBook.Read(File.ReadAllText(FilePath), out int bad);
            if (b == null || bad > 0) File.Copy(FilePath, FilePath + ".unread", true);        // nothing of his is lost
            if (b != null) { _book = b; _book.Check(MarkPages.Needs); }
            foreach (var p in _book.Pages.Values.Where(p => p.Lacks != null)) Note($"{p.Id} was kept without its {p.Lacks}: it isn't opened, and says so");
            Out.Line($"marks: {_book.Groups.Count} categories and {_book.Pages.Count} pages of his own read{(b == null ? "; the file is not one of Outlier's, kept as .unread" : bad > 0 ? $"; {bad} lines not understood, the file kept as .unread" : "")}");
            _shaky = _book.Trying != "";
            if (_shaky) Out.Line("marks: FM closed while a page of his own was being opened: it asks first now");
        }
        catch (Exception e) { Note("the file could not be read: " + Settings.FirstLine(e.Message)); }
    }

    private static void Save()
    {
        try { File.WriteAllText(FilePath + ".new", _book.Write()); File.Move(FilePath + ".new", FilePath, true); }
        catch (Exception e) { Note("the bookmarks could not be kept: " + Settings.FirstLine(e.Message)); }
    }
}
