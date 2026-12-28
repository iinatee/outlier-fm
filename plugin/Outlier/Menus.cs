using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Drop-down menus with details (Nathan 21 Dec 23:02 "They often lack detail/where to click", 23:07 "New style with details").
// The look is USS (chrome.uss "Menus"); this adds what a sheet can't, on the menus that are open and nothing else:
//  * the main menu bar: our club's figures at the right of their rows (MenuFacts.Of), read when the menu opens;
//  * a menu in contract or transfer talks: why a row is greyed out (FM's own reason, or that the clause is already in the
//    offer), and in a list of amounts the offer as it stands and the wage now;
//  * any drop-down: the choice FM ticks in bold, the row whose side menu is open kept lit;
//  * a right-click menu: tidied (Tidy), its first row in bold as the title, with its face from the first moment (Face).
// Nothing here acts on a menu: labels ignore the mouse, and all of it goes when the menu closes (FM uses rows again).
// 0.10.13 (Nathan 21 Dec 23:56: the details "take a split second to load and cause it to jitter"): a menu is held clear from
// the moment FM shows it until its rows, details and size are final (Guards.SettleStep, 0.2 s at most), and after that
// nothing here changes its size or its words. Our club's figures are read ahead and stay bound, so they are there.
// 0.10.14: the hold is a Fade run on the menu's root. 0.10.13 put it on the box inside, which FM always gives an opacity of
// its own, so it never held anything. Right-click menus tidied (Tidy).
// A fault takes it away for the session. Off in matches. [Views] MenuDetails.
internal static class Menus
{
    private const string Team = "game.GameCurrentManagerClubTeam";
    private const float Edge = 14f, ArrowEdge = 34f, Gap = 28f, HoldCap = 0.2f, AnswerCap = 0.1f, ShowDur = 0.07f;

    private sealed class RowRef
    {
        public VisualElement El, Left;
        public TextElement Text;
        public SIDropdown Child;
        public Label Fact;
        public string Shown = "", ReasonFor, Reason;
        public bool On, Open;
    }

    // a right-click menu's row: whether FM has a line above it, and whether it has one now
    private sealed class LineRef { public VisualElement El; public string Name; public bool Fm, Now; }

    private sealed class Open
    {
        public FloatingElement F;
        public VisualElement Root, Anchor, View, List;
        public float Since, Next;
        public bool Context, Nav, Talks, Money, Sorted;
        // a right-click menu's title, whether FM's picture in it is drawn, and what stands in its place until then
        public VisualElement Title, Stand;
        public bool Person, Faced;
        public MenuFacts.Stand Stands;
        public string Parent = "", Offer = "", Now = "";
        public readonly Dictionary<IntPtr, RowRef> Rows = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
        // what is put back when the menu closes
        public VisualElement Widened;
        public StyleLength MinWas;
        public int Widens;
        public readonly Dictionary<IntPtr, (int Kind, Action Back)> Undo = new();   // Tidy's changes to FM's own rows and scroll bar
        public readonly Dictionary<IntPtr, float> Moved = new();
        public readonly Dictionary<IntPtr, LineRef> Lines = new();
        public MenuFacts.Joint? Joint;       // a side menu: how it stands against the menu it came from
        public bool Told;
        // the hold: clear until everything in the menu is final; then each row's words stay as they were shown. Held: the
        // menu's box, whose place and size are watched
        public VisualElement Held;
        public bool Final;
        public int Waiting;                  // answers from FM the details still need
        public float Reserved;
        public float[] Prev; public float Sig = float.NaN; public int Still;
        public readonly Dictionary<string, string> Said = new();
    }

    private static readonly List<Open> Opened = new();
    private static bool _broken;
    private static int _notes, _said;
    private static void Note(string s) { if (_notes++ < 60) Out.Line("menus: " + s); }

    // ---- opening and closing -------------------------------------------------------------------------------------------

    public static void Install(Harmony h)
    {
        int n = 0;
        foreach (var m in typeof(FloatingElement).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.DeclaredOnly))
        {
            if (m.Name == "Show") { h.Patch(m, postfix: new HarmonyMethod(typeof(Menus), nameof(ShowPostfix))); n++; }
            else if (m.Name == "Hide") { h.Patch(m, prefix: new HarmonyMethod(typeof(Menus), nameof(HidePrefix))); n++; }
        }
        Out.Line($"menus: details on drop-down and right-click menus ({n} hooks)");
    }

    private static void ShowPostfix(FloatingElement __instance)
    {
        if (_broken || MatchMode.Live) return;
        try
        {
            var root = __instance.Root;
            if (root == null) return;
            foreach (var p in Opened) if (p.Root.Pointer == root.Pointer) return;
            if (Opened.Count > 12) CloseAll();
            var o = new Open { F = __instance, Root = root, Since = Time.realtimeSinceStartup };
            Opened.Add(o);
            Hold(o);
        }
        catch (Exception e) { Fail(e); }
    }

    private static void HidePrefix(FloatingElement __instance)
    {
        if (Opened.Count == 0) return;
        try
        {
            var root = __instance.Root;
            if (root == null) return;
            for (int i = Opened.Count - 1; i >= 0; i--)
                if (Opened[i].Root.Pointer == root.Pointer) { Close(Opened[i]); Opened.RemoveAt(i); }
        }
        catch (Exception e) { Fail(e); }
    }

    // Clear from the start, if this is a menu (a tooltip or a card is not held). Opacity, so FM lays it out as ever.
    private static void Hold(Open o)
    {
        var box = o.F.ContentContainer;
        if (box == null || Menu(o) == null) { o.Final = true; return; }
        if (!Fade.HoldFloat(o.Root, () => o.Final, HoldCap * 2, ShowDur))
        {
            o.Final = true;
            if (_unheld++ == 0) Note("a menu could not be held until complete");
            return;
        }
        o.Held = box;
    }
    private static int _unheld, _late;

    private static void Reveal(Open o, float now, string why)
    {
        o.Final = true;
        if (o.Held == null) return;
        o.Held = null;
        _holds++; _holdSum += now - o.Since; _holdMost = Mathf.Max(_holdMost, now - o.Since);
        if (why != "still") _holdCapped++;
        if (_holds is 1 or 10 or 40) Note($"{_holds} opened complete, held {_holdSum * 1000 / _holds:0} ms on average, {_holdMost * 1000:0} at most; {_holdCapped} not complete after {HoldCap * 1000:0} ms");
    }
    private static int _holds, _holdCapped;
    private static float _holdSum, _holdMost;

    // One frame of the hold: shown once it has its details and has kept its place and size for a whole frame.
    private static void Settle(Open o, float now)
    {
        float held = now - o.Since;
        bool ready = o.Sorted && (o.Waiting <= 0 || held > AnswerCap) && (o.Context ? !MenuFacts.FaceDue(o.Title != null, Picture(o.Title) != null, held) : o.Rows.Count > 0);
        if (!ready && held < HoldCap) { o.Prev = null; return; }
        var b = o.Held.worldBound;
        var box = new[] { b.x, b.y, b.width, b.height };
        float sig = o.View == null ? 0 : o.View.hierarchy.childCount + o.View.layout.width + o.View.layout.height * 0.01f;
        bool go = Guards.SettleStep(o.Prev, o.Sig, box, sig, ref o.Still, held, HoldCap, out string why);
        o.Prev = box; o.Sig = sig;
        if (go) Reveal(o, now, ready ? why : "cap");
    }

    private static void Close(Open o)
    {
        o.Held = null; o.Final = true;
        foreach (var l in o.Lines.Values) try { SetLine(l, l.Fm); } catch { }
        o.Lines.Clear();
        try { o.Stand?.RemoveFromHierarchy(); } catch { }
        o.Stand = o.Title = null;
        foreach (var u in o.Undo.Values) try { u.Back(); } catch { }
        o.Undo.Clear();
        if (o.Nav) Turned();
        Fm.Release(o.Handles);
        if (o.Nav && _said < 4) { _said++; Note("main menu closed; our figures: " + Answered()); }
        foreach (var r in o.Rows.Values)
            try
            {
                r.Fact?.RemoveFromHierarchy();
                if (r.On) r.El.RemoveFromClassList("olr-menu-on");
                if (r.Open) r.El.RemoveFromClassList("olr-menu-open");
            }
            catch { }
        o.Rows.Clear();
        try { if (o.Widened != null) o.Widened.style.minWidth = o.MinWas; } catch { }
    }

    private static void CloseAll()
    {
        foreach (var o in Opened) Close(o);
        Opened.Clear();
    }

    private static void Fail(Exception e)
    {
        _broken = true;
        try { CloseAll(); } catch { }
        Opened.Clear();
        Fm.Release(ClubHandles); Fm.Release(EndHandles);
        Out.Line("menus: details off for this session: " + Hover.FirstLine(e.ToString()));
    }

    public static void NewSave() { Mail.NewSave(); _reading++; _askFrame = -1; Fm.Release(ClubHandles); Fm.Release(EndHandles); _club = null; _us = _you = null; _when = new(); _ends = null; _place = null; _askedAt = -1f; Stand.Clear(); Later.Clear(); }

    // ---- while a menu is open ------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        if (!_broken)
            try
            {
                ReadAhead(now);
            }
            catch (Exception e) { Fail(e); }
        Mail.Tick(now);
        if (Opened.Count == 0) return;
        try
        {
            if (MatchMode.Live) { CloseAll(); return; }
            for (int i = Opened.Count - 1; i >= 0; i--)
            {
                var o = Opened[i];
                // FM can take a menu away with its screen, without Hide
                if (now - o.Since > 0.5f && (o.Root.panel == null || !o.F.IsVisible)) { Close(o); Opened.RemoveAt(i); continue; }
                if (o.Held != null && now - o.Since > HoldCap * 2) Reveal(o, now, "cap");   // whatever happens, it shows
                if (o.Title != null && !o.Faced && now - o.Since < 5f) Face(o, now);
                if (o.Held == null && now < o.Next || o.Root.panel == null) continue;
                o.Next = now + (o.Context && o.Final ? 0.25f : 0.05f);
                if (!o.Sorted && !Sort(o, now))
                {
                    if (o.Held != null) Settle(o, now);
                    if (now - o.Since > 1.5f) { Close(o); Opened.RemoveAt(i); }
                    continue;
                }
                if (o.Context) Tidy(o, now); else Work(o, now);
                if (o.Held != null) Settle(o, now);
            }
        }
        catch (Exception e) { Fail(e); }
    }

    // Tooltips and cards come through here too: only a menu's own list near the top is looked into.
    private static VisualElement Menu(Open o) => Find(o.F.ContentContainer, 4, 4, e => e.ClassListContains("si-dropdown__binding-root") || e.ClassListContains("cascading-menu") || e.ClassListContains("cascading-menu__folder"));

    // What kind of menu this is, once FM has filled it. False: not filled yet, or not a menu (a tooltip, a card).
    private static bool Sort(Open o, float now)
    {
        var box = Menu(o);
        var first = box == null ? null : Find(box, 14, 12, e => e.ClassListContains("sub-dropdown-content-container") || e.ClassListContains("cascading-menu__folder__entry"));
        if (first == null) return false;
        o.View = first.hierarchy.parent;
        o.Anchor = AnchorOf(o.F);
        o.Context = first.ClassListContains("cascading-menu__folder__entry");
        if (o.Context)
        {
            // the anchor of a right-click menu's side menu is a row, not an element: o.Anchor is null there
            o.Sorted = true;
            if (o.Final && _late++ == 0) Note("a right-click menu was shown before its rows were there: not held");
            return true;
        }
        for (var e = o.View; e != null && o.List == null; e = e.hierarchy.parent) if (e.TryCast<StreamedDropdownList>() != null) o.List = e;
        for (var e = o.Anchor; e != null; e = e.hierarchy.parent)
        {
            string nm = e.name ?? "";
            if (nm == "MainNavigationBar") { o.Nav = true; break; }
            if (nm.Contains("Negotiation") || nm.Contains("Transfer Offer")) { o.Talks = true; break; }
            // a side menu: it is of its parent's kind
            bool side = false;
            foreach (var p in Opened)
                if (p != o && p.Rows.TryGetValue(e.Pointer, out var row)) { o.Nav = p.Nav; o.Talks = p.Talks; o.Parent = TextOf(row); if (o.Anchor != null && p.Talks) o.Anchor = p.Anchor; side = true; break; }
            if (side) break;
        }
        o.Sorted = true;
        if (o.Nav && _club == null) AskClub();
        return true;
    }

    private static VisualElement AnchorOf(FloatingElement f)
    {
        try { return f.m_target?.TryCast<FloatingElement.VisualElementAnchorTarget>()?.Target; } catch { return null; }
    }

    // deep: levels still to go down; wide: children looked at in each element
    private static VisualElement Find(VisualElement e, int deep, int wide, Func<VisualElement, bool> yes)
    {
        if (e == null || deep < 0) return null;
        if (yes(e)) return e;
        int n = Math.Min(e.hierarchy.childCount, wide);
        for (int i = 0; i < n; i++) { var r = Find(e.hierarchy[i], deep - 1, wide, yes); if (r != null) return r; }
        return null;
    }

    // The first text showing in an element, in reading order.
    private static TextElement FirstText(VisualElement e, int d = 0)
    {
        if (e == null || d > 12 || e.name == "Tooltip" || e.name == "olr-menu-fact" || e.name == "ChildDropdown") return null;
        if (e.resolvedStyle.display == DisplayStyle.None) return null;
        var t = e.TryCast<TextElement>();
        if (t != null && !string.IsNullOrWhiteSpace(t.text)) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var r = FirstText(e.hierarchy[i], d + 1); if (r != null) return r; }
        return null;
    }

    private static string TextOf(RowRef r) => r.Text == null ? "" : Dump.Plain(r.Text.text);

    private static RowRef Ref(Open o, VisualElement el)
    {
        if (!o.Rows.TryGetValue(el.Pointer, out var r))
        {
            r = new RowRef { El = el };
            for (int i = 0; i < el.hierarchy.childCount; i++)
            {
                var c = el.hierarchy[i];
                if (c.name == "LeftIconIndicator") r.Left = c;
                else if (c.name == "ChildDropdown") r.Child = c.TryCast<SIDropdown>();
            }
            o.Rows[el.Pointer] = r;
        }
        // FM fills a row again when the list scrolls or changes, sometimes with another text element
        if (r.Text == null || r.Text.panel == null || string.IsNullOrWhiteSpace(r.Text.text)) r.Text = FirstText(el);
        return r;
    }

    private static void Work(Open o, float now)
    {
        if (o.View == null || o.View.panel == null) { o.Sorted = false; return; }
        var rows = new List<RowRef>();
        var names = new List<string>();
        for (int i = 0; i < o.View.hierarchy.childCount && rows.Count < 60; i++)
        {
            var el = o.View.hierarchy[i];
            if (!el.ClassListContains("sub-dropdown-content-container") || el.resolvedStyle.display == DisplayStyle.None) continue;
            var r = Ref(o, el);
            string t = TextOf(r);
            if (t == "") continue;
            rows.Add(r); names.Add(t);
        }
        if (rows.Count == 0) return;
        // 0.19: the Player Database's own views under their own names, before anything is measured
        if (!o.Talks && !o.Nav && rows.Count >= 5) OwnColumns.Menu(rows.ConvertAll(r => r.Text), names);

        if (o.Talks && !o.Money && o.Offer == "" && MenuFacts.IsMoney(names)) StartMoney(o);
        int offer = o.Money ? MenuFacts.Same(names, o.Offer) : -1, wage = o.Money ? MenuFacts.Nearest(names, o.Now) : -1;

        var facts = new string[rows.Count];
        bool arrows = false;
        for (int i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            string f = "";
            if (o.Nav) f = _club == null ? "" : MenuFacts.Words(MenuFacts.Of(o.Parent, names, names[i]), _club);
            else if (o.Money) f = i == offer ? (i == wage ? $"Your offer, now on {MenuFacts.Bare(o.Now)}" : "Your offer") : i == wage ? "Now on " + MenuFacts.Bare(o.Now) : "";
            else if (o.Talks && r.Text != null && !r.Text.enabledInHierarchy) f = Why(o, r, names[i]);
            // once shown, nothing turns up late in a row and nothing makes the menu wider; a better reason may take the
            // place of "Not available" where it fits
            if (o.Final)
            {
                o.Said.TryGetValue(names[i], out var said);   // null: a row scrolled in
                if (said == "" || f != "" && f != said && !Fits(o, r, f)) f = said ?? "";
            }
            o.Said[names[i]] = f;
            facts[i] = f;
            arrows |= Arrow(r);
            Class(r.El, "olr-menu-on", ref r.On, i == offer || r.Left != null && r.Left.ClassListContains("indicator-tick"));
            Class(r.El, "olr-menu-open", ref r.Open, r.Child != null && r.El.panel != null && r.Child.resolvedStyle.display != DisplayStyle.None && r.Child.IsOpen);
        }

        float need = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            Show(rows[i], facts[i], arrows ? ArrowEdge : Edge);
            if (facts[i] == "" || rows[i].Text == null) continue;
            float left = rows[i].Text.worldBound.x - rows[i].El.worldBound.x;
            if (float.IsNaN(left)) continue;
            need = Mathf.Max(need, left + Measure(rows[i].Text) + Gap + Measure(rows[i].Fact) + (arrows ? ArrowEdge : Edge));
        }
        if (need > 0) Widen(o, o.List, need);
    }

    private static void Class(VisualElement e, string cls, ref bool was, bool on)
    {
        if (on == was) return;
        was = on;
        if (on) e.AddToClassList(cls); else e.RemoveFromClassList(cls);
    }

    private static void Show(RowRef r, string fact, float right)
    {
        if (fact == r.Shown && (r.Fact == null || r.Fact.panel != null)) { if (r.Fact != null && fact != "") r.Fact.style.right = right; return; }
        r.Shown = fact;
        if (fact == "") { if (r.Fact != null) r.Fact.style.display = DisplayStyle.None; return; }
        if (r.Fact == null)
        {
            r.Fact = Lbl(r.El, fact, 13, Muted);
            r.Fact.name = "olr-menu-fact";
            var s = r.Fact.style;
            s.position = Position.Absolute; s.top = 0; s.bottom = 0;
            s.unityTextAlign = TextAnchor.MiddleRight; s.whiteSpace = WhiteSpace.NoWrap;
        }
        else if (r.Fact.panel == null) r.El.Add(r.Fact);
        r.Fact.text = fact;
        r.Fact.style.right = right;
        r.Fact.style.display = DisplayStyle.Flex;
    }

    private static float Measure(TextElement t) => t == null ? 0 : t.MeasureTextSize(t.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

    // 0.10.14: an arrow at the right of the row (16 wide, 8 from the edge). FM marks a row that opens a side menu on the row's
    // own drop-down; the arrow's class differs by side ("indicator-left-arrow" in the dumps), so it isn't asked. In a
    // reverse-order row the arrow is at the left.
    private static bool Arrow(RowRef r) => r.Child != null && r.Child.ClassListContains("enabled-sub-dropdown") && !r.El.ClassListContains("reverse-order");

    private static bool Fits(Open o, RowRef r, string fact)
    {
        if (r.Text == null || o.List == null) return false;
        float left = r.Text.worldBound.x - r.El.worldBound.x;
        return left + Measure(r.Text) + Gap + Width(r, fact) + (Arrow(r) ? ArrowEdge : Edge) <= o.List.layout.width + 0.5f;
    }

    // A fact's width before it is written
    private static float Width(RowRef r, string fact) => (r.Fact ?? r.Text).MeasureTextSize(fact, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x;

    // Room for the facts: FM keeps its list's least width inline (the widest row's). It may write it again while the menu
    // is open, so it is looked at each time, 20 times at most.
    private static void Widen(Open o, VisualElement el, float need)
    {
        if (el == null || o.Widens >= 20) return;
        need = Mathf.Ceil(need);
        // shown: it keeps the width it opened with (FM may have written its own again)
        if (!o.Final) o.Reserved = Mathf.Max(o.Reserved, need); else need = o.Reserved;
        float w = el.layout.width;
        if (float.IsNaN(w) || w >= need - 0.5f) return;
        if (o.Widened == null) { o.Widened = el; o.MinWas = el.style.minWidth; }
        el.style.minWidth = need;
        o.Widens++;
        if (o.Widens == 1) Note($"{(o.Context ? "right-click" : o.Nav ? "main" : "talks")} menu widened {w:0} -> {need:0}");
    }

    // ---- contract and transfer talks -----------------------------------------------------------------------------------

    private static void StartMoney(Open o)
    {
        o.Money = true;
        // the field the list opened from: its amount (a plain number while it is being typed in)
        o.Offer = "-";
        foreach (var t in Texts(o.Anchor, 60))
        {
            string s = Dump.Plain(t.text);
            if (!double.IsNaN(ContractPlan.ParseMoney(s).Value)) { o.Offer = s; break; }
        }
        var who = Fm.Context(o.Anchor, "person", out _, true) ?? Fm.Context(o.Anchor, "player", out _, true);
        if (who != null) o.Waiting++;
        bool answered = false;
        if (who != null)
            o.Handles.Add(Fm.Request(who, "FullContract.Wage.DisplayValue", v =>
            {
                if (v == null) return;
                if (!answered) { answered = true; o.Waiting--; }
                string s = Fm.Text(v.AsString() ?? "") ?? "";
                if (!double.IsNaN(ContractPlan.ParseMoney(s).Value)) { o.Now = s; o.Next = 0; }
            }));
        Note($"amounts: offer '{o.Offer}', the person {(who == null ? "not found" : "found")}");
    }

    private static List<TextElement> Texts(VisualElement from, int most)
    {
        var l = new List<TextElement>();
        void Go(VisualElement e, int d)
        {
            if (e == null || d > 30 || l.Count >= most || e.resolvedStyle.display == DisplayStyle.None) return;
            var t = e.TryCast<TextElement>();
            if (t != null && !string.IsNullOrWhiteSpace(t.text)) l.Add(t);
            for (int i = 0; i < e.hierarchy.childCount; i++) Go(e.hierarchy[i], d + 1);
        }
        Go(from, 0);
        return l;
    }

    private static readonly string[] ReasonPaths = { "InvalidOrDisabledReason", "PropertyValue.InvalidOrDisabledReason", "PropertyValue.BaseComponentData.InvalidOrDisabledReason" };

    private static string Why(Open o, RowRef r, string name)
    {
        if (r.ReasonFor == name) return r.Reason;
        r.ReasonFor = name;
        r.Reason = InOffer(o, name) ? "Already in the offer" : "Not available";
        var row = Fm.Context(r.Text, "row", out _, false, o.Root);
        if (row != null)
        {
            bool waited = !o.Final;
            if (waited) o.Waiting++;
            foreach (var p in ReasonPaths)
                o.Handles.Add(Fm.Request(row, p, v =>
                {
                    string s = MenuFacts.Reason(Fm.Text(v?.AsString() ?? ""));
                    if (s == "" || r.ReasonFor != name) return;
                    if (waited) { waited = false; o.Waiting--; }
                    r.Reason = s; o.Next = 0;
                }));
        }
        return r.Reason;
    }

    // Whether the clause stands among the terms: the menu's page has its name outside the menu.
    private static bool InOffer(Open o, string name)
    {
        VisualElement page = null;
        for (var e = o.Anchor; e != null; e = e.hierarchy.parent)
        {
            string nm = e.name ?? "";
            if (nm.Contains("Negotiation") || nm.Contains("Transfer Offer")) { page = e; break; }
        }
        return page != null && Texts(page, 250).Any(t => Dump.Plain(t.text) == name);
    }

    // ---- right-click menus ---------------------------------------------------------------------------------------------

    // The menu's title is FM's own first row, its link to the thing clicked, with the face or the badge: its name in bold, its picture
    // beside it. 0.10.13 to 0.34 had a heading of ours above it at the first right-click of a session, and 0.35 left that one menu as
    // FM's: both told the row by its picture, which FM adds only once it knows whether faces are switched off. At the first right-click
    // that answer comes after the row is made, and FM's menu isn't told of it (MenuDescription.SetIconPath only writes the picture's
    // name down), so that menu never had its face. Now the row is known by what it does, looks the same with and without its picture,
    // and is told of the picture here (Face). FM leaves the row out on that thing's own page, which has the name at the top.
    private const string StandName = "olr-menu-face";
    private static VisualElement Picture(VisualElement row)
    {
        if (row == null || Part(row, "LeftIndicatorSection") is not { } left) return null;
        for (int i = 0; i < left.hierarchy.childCount; i++) if (left.hierarchy[i].name != StandName) return left.hierarchy[i];
        return null;
    }

    // Whether clicking a row opens the page of the thing clicked (FM's action ObjectLink), and whether that is a person
    private static bool Link(VisualElement row, out bool person)
    {
        person = false;
        if (_noLink) return false;
        try
        {
            if (Bound(row) is not { } e) return false;
            var does = e.m_controller.Description.m_entries[e.Target.Index]?.HandleInteraction?.Target?.TryCast<FM.Game.PluginContextMenuContributor.__c__DisplayClass48_0>();
            if (does == null || does.actionID != FM.GamePlugin.ActionID.ObjectLink) return false;
            person = does.__4__this?.m_objectsType == FM.UI.DatabaseTableType.Person;
            return true;
        }
        catch (Exception ex)
        {
            _noLink = true;
            Note("right-click menu: what its rows do can't be read, the title is told by its picture: " + Hover.FirstLine(ex.ToString()));
            return false;
        }
    }
    private static bool _noLink;

    // FM's row, while it stands for something in its menu
    private static CascadingMenu.EntryElement Bound(VisualElement row)
    {
        var e = row?.TryCast<CascadingMenu.EntryElement>();
        return e?.m_controller?.Description is { } d && d.HasEntry(e.Target) ? e : null;
    }

    // Each frame until FM's picture is drawn in the title: FM's row is told to look at its picture's name again (it does nothing where
    // that is the same), and until FM has loaded the picture (0.3 to 0.5 s the first time it shows someone), Outlier's copy of it or a
    // head and shoulders stands in its place.
    private static void Face(Open o, float now)
    {
        if (_noFace || o.Title.panel == null || Part(o.Title, "LeftIndicatorSection") is not { } left) return;
        try
        {
            var picture = Picture(o.Title);
            if (picture == null && Bound(o.Title) is { } row)
            {
                row.EntryChanged(MenuDescription.EntryChangeKind.Icon);
                picture = Picture(o.Title);
                if (picture != null && _named++ < 3) Note($"right-click menu: FM's picture named {(now - o.Since) * 1000:0} ms after it opened, after its row was made");
            }
            var img = picture?.TryCast<UnityEngine.UIElements.Image>();
            o.Faced = img != null && (img.sprite != null || img.image != null);
            bool has = o.Stands == MenuFacts.Stand.Copy;
            var copy = o.Faced || has ? null : Faces.OfFm(left, img?.TryCast<SI.UI.Image>()?.m_imageAddressableID, FaceSide);
            StandIn(o, left, MenuFacts.StandIn(o.Faced, has || copy != null, o.Person), copy);
            if (o.Faced && _drawn++ < 6) Note($"right-click menu: FM's picture drawn {(now - o.Since) * 1000:0} ms after it opened");
        }
        catch (Exception e)
        {
            _noFace = true;
            StandIn(o, left, MenuFacts.Stand.None, null);
            Note("right-click menu: the title's picture is left to FM: " + Hover.FirstLine(e.ToString()));
        }
    }
    private static bool _noFace;

    private static void StandIn(Open o, VisualElement left, MenuFacts.Stand what, Texture2D copy)
    {
        if (what == o.Stands) return;
        o.Stand?.RemoveFromHierarchy();
        o.Stand = what == MenuFacts.Stand.None ? null : Faces.Still(StandName, FaceSide, copy);
        if (o.Stand != null) left.hierarchy.Add(o.Stand);
        o.Stands = what;
    }
    private const float FaceSide = 16f;      // FM's own for it, in units
    private static int _named, _drawn;

    // The title is another row, or none: FM fills its rows again while the menu is still being made up
    private static void Entitle(Open o, VisualElement row, bool person, float now)
    {
        if (o.Title?.Pointer == row?.Pointer && o.Person == person) return;
        StandIn(o, null, MenuFacts.Stand.None, null);
        o.Faced = false;
        o.Title = row; o.Person = person;
        if (row != null) Face(o, now);
    }

    private static VisualElement Part(VisualElement row, string name)
    {
        for (int k = 0; k < row.hierarchy.childCount; k++) if (row.hierarchy[k].name == name) return row.hierarchy[k];
        return null;
    }

    // 0.34: a side menu whose rows all begin with the same words says them once. Only while it is held clear: the rows' words
    // decide its width, and FM's list never gets narrower by itself (it keeps its greatest width inline).
    private static void Shorten(Open o, List<VisualElement> rows)
    {
        if (o.Final || o.Anchor != null || rows.Count < 3) return;
        var texts = rows.ConvertAll(r => FirstText(Part(r, "ContentBaseElement")));
        if (texts.Contains(null)) return;
        if (MenuFacts.Shorter(texts.ConvertAll(t => MenuFacts.NoDots(t.text) ?? t.text)) is not { } to) return;
        for (int i = 1; i < to.Length; i++) texts[i].text = to[i];
        for (var e = o.View; e != null; e = e.hierarchy.parent)
            if (e.ClassListContains("cascading-menu__folder")) { e.style.minWidth = StyleKeyword.Null; break; }
        if (_shortened++ < 3) Note($"side menu: {to.Length} rows began with the same words, said once");
    }
    private static int _shortened;

    // 0.34: the page showed in a strip between a menu and its side menu, and each had its own edge and round corners there. The
    // side menu's own ground now reaches the menu, and its rows with it; the corners on that side are square. FM still places both.
    private static void Join(Open o)
    {
        var box = o.F.ContentContainer;
        if (box == null || o.Anchor != null) return;
        MenuFacts.Joint? j = null;
        var b = box.worldBound;
        for (int i = Opened.IndexOf(o) - 1; i >= 0 && j == null; i--)
        {
            var p = Opened[i];
            if (!p.Context || p.Root.panel == null || !p.F.IsVisible) continue;
            var m = p.F.ContentContainer.worldBound;
            j = MenuFacts.Join((m.x, m.y, m.width, m.height), (b.x, b.y, b.width, b.height));
        }
        if (j == null ? o.Joint == null : o.Joint is { } was && was.Like(j.Value)) return;
        Put(o, box, 0, null);
        o.Joint = j;
        if (j is not { } n) return;
        var held = o.View;
        while (held != null && held.hierarchy.parent?.Pointer != box.Pointer) held = held.hierarchy.parent;
        if (held == null) return;
        Put(o, box, 1, () =>
        {
            // the box's own side edge, moved onto the menu's: from inside its 1 unit border, over the old edge and its corners
            var look = box.resolvedStyle;
            var ground = new VisualElement { name = "olr-menu-join", pickingMode = PickingMode.Ignore };
            var s = ground.style;
            s.position = Position.Absolute; s.top = -1; s.bottom = -1; s.width = n.Gap + 9f;
            s.backgroundColor = look.backgroundColor;
            s.borderTopWidth = 1; s.borderTopColor = look.borderTopColor;
            s.borderBottomWidth = 1; s.borderBottomColor = look.borderBottomColor;
            float top = n.AtTop ? 0 : 6, end = n.AtEnd ? 0 : 6;
            if (n.Right)
            {
                s.left = -n.Gap - 2f; s.borderLeftWidth = 1; s.borderLeftColor = look.borderLeftColor;
                s.borderTopLeftRadius = top; s.borderBottomLeftRadius = end;
            }
            else
            {
                s.right = -n.Gap - 2f; s.borderRightWidth = 1; s.borderRightColor = look.borderRightColor;
                s.borderTopRightRadius = top; s.borderBottomRightRadius = end;
            }
            box.style.overflow = Overflow.Visible;
            box.hierarchy.Insert(0, ground);
            if (n.Right) held.style.marginLeft = -n.Gap - 1f; else held.style.marginRight = -n.Gap - 1f;
            return () =>
            {
                ground.RemoveFromHierarchy();
                box.style.overflow = StyleKeyword.Null;
                if (n.Right) held.style.marginLeft = StyleKeyword.Null; else held.style.marginRight = StyleKeyword.Null;
            };
        });
        if (_joined++ < 3) Note($"side menu joined to its menu: on the {(n.Right ? "right" : "left")}, {n.Gap:0.0} were between them");
    }
    private static int _joined;

    // 0.10.14 (Nathan 22 Dec 01:37, of the player menu and its Squad side menu: "These also need tidying"): what the sheet
    // can't do for them. Even groups between the lines, the words level with the arrows, a picture beside its name, no dots
    // before an arrow, no scroll bar for a menu that fits, the lit row inside the round corners. Every change is taken back
    // when the menu closes, or made again by FM when it fills the row.
    private const float FitsAnyway = 12f;   // a scroll bar with less than this to scroll is hidden (FM hides it under 4)

    private static void Tidy(Open o, float at)
    {
        if (o.View == null || o.View.panel == null) { o.Sorted = false; return; }
        var rows = new List<VisualElement>();
        for (int i = 0; i < o.View.hierarchy.childCount && rows.Count < 60; i++)
        {
            var el = o.View.hierarchy[i];
            if (el.ClassListContains("cascading-menu__folder__entry") && el.resolvedStyle.display != DisplayStyle.None && !float.IsNaN(el.layout.y)) rows.Add(el);
        }
        if (rows.Count == 0) return;
        rows.Sort((a, b) => a.layout.y.CompareTo(b.layout.y));
        Shorten(o, rows);
        Join(o);
        bool right = false;
        for (var e = o.View; e != null && !right; e = e.hierarchy.parent) right = e.ClassListContains("cascades-right");

        // a menu taller than the screen has rows FM has not made yet: its lines stay FM's
        var bar = Find(o.F.ContentContainer, 8, 6, e => e.TryCast<ScrollView>() != null)?.TryCast<ScrollView>()?.verticalScroller;
        float range = bar == null ? 0 : Mathf.Abs(bar.highValue - bar.lowValue);
        bool whole = float.IsNaN(range) || range <= FitsAnyway;
        var lines = new List<LineRef>();
        foreach (var r in rows)
        {
            // FM fills a row again while the menu is still being made up: it has then set the line itself, for another name
            bool now = r.ClassListContains(Line);
            string name = FirstText(r)?.text ?? "";
            name = MenuFacts.NoDots(name) ?? name;
            if (!o.Lines.TryGetValue(r.Pointer, out var l)) o.Lines[r.Pointer] = l = new LineRef { El = r, Name = name, Fm = now, Now = now };
            else if (l.Name != name || l.Now != now) { l.Name = name; l.Fm = l.Now = now; }
            lines.Add(l);
        }
        int kept = lines.Count(l => l.Fm);
        if (whole)
        {
            var keep = MenuFacts.Lines(lines.Select(l => l.Fm).ToList());
            kept = keep.Count(k => k);
            for (int i = 0; i < rows.Count; i++) SetLine(lines[i], keep[i]);
        }
        else foreach (var l in lines) SetLine(l, l.Fm);
        Put(o, bar, whole && range > 0 ? 1 : 0, () =>
        {
            var s = bar.style;
            s.visibility = Visibility.Hidden; s.width = 0; s.minWidth = 0;
            return () => { s.visibility = StyleKeyword.Null; s.width = StyleKeyword.Null; s.minWidth = StyleKeyword.Null; };
        });

        bool titled = MenuFacts.HasTitle(o.Anchor == null, Link(rows[0], out bool person), Picture(rows[0]) != null);
        Entitle(o, titled ? rows[0] : null, person, at);
        float off = 0;
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            bool more = row.ClassListContains(More);
            VisualElement left = Part(row, "LeftIndicatorSection"), words = Part(row, "ContentBaseElement");
            // FM uses rows again for another menu: looked at each time, and put back when it no longer holds
            bool title = titled && i == 0, picture = title || Picture(row) != null;    // the title's place for it is kept
            var part = left == null ? MenuFacts.Left.AsIs : MenuFacts.LeftPart(picture, more, row.ClassListContains("cascading-menu__folder__entry__selected"), right);
            Put(o, left, (int)part, () =>
            {
                var s = left.style;
                if (part == MenuFacts.Left.Picture) { s.position = Position.Relative; s.right = StyleKeyword.Auto; s.marginRight = 6; }
                else if (part == MenuFacts.Left.Hidden) s.visibility = Visibility.Hidden;
                else s.right = 35;
                return () => { s.position = StyleKeyword.Null; s.right = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; s.visibility = StyleKeyword.Null; };
            });
            // round where the menu's own corners are, but not where a side menu stands against its menu
            bool top = i == 0, end = i == rows.Count - 1;
            bool atTop = o.Joint is { AtTop: true }, atEnd = o.Joint is { AtEnd: true }, onRight = o.Joint is { Right: true };
            bool tl = top && !(atTop && onRight), tr = top && !(atTop && !onRight), bl = end && !(atEnd && onRight), br = end && !(atEnd && !onRight);
            Put(o, row, whole ? (tl ? 1 : 0) + (tr ? 2 : 0) + (bl ? 4 : 0) + (br ? 8 : 0) : 0, () =>
            {
                var s = row.style;
                if (tl) s.borderTopLeftRadius = 5;
                if (tr) s.borderTopRightRadius = 5;
                if (bl) s.borderBottomLeftRadius = 5;
                if (br) s.borderBottomRightRadius = 5;
                return () => { s.borderTopLeftRadius = StyleKeyword.Null; s.borderTopRightRadius = StyleKeyword.Null; s.borderBottomLeftRadius = StyleKeyword.Null; s.borderBottomRightRadius = StyleKeyword.Null; };
            });

            var t = FirstText(words);
            if (t == null) continue;
            // the title in bold (its words' box, not the words: their own entry is their place)
            Put(o, words, title ? 1 : 0, () => { t.style.unityFontStyleAndWeight = FontStyle.Bold; return () => t.style.unityFontStyleAndWeight = StyleKeyword.Null; });
            if (more && MenuFacts.NoDots(t.text) is { } plain) t.text = plain;
            var rb = row.worldBound; var tb = t.worldBound;
            if (float.IsNaN(tb.height) || tb.height < 1 || rb.height < 1) continue;
            o.Moved.TryGetValue(t.Pointer, out var by);
            float d = rb.center.y - tb.center.y;
            if (i == 0) off = d - by;
            if (Mathf.Abs(d) > 0.8f && Mathf.Abs(d) < 12f && Mathf.Abs(by + d) < 12f)
            {
                o.Moved[t.Pointer] = by += d;
                t.style.translate = new StyleTranslate(new Translate(0, by));
                o.Undo[t.Pointer] = (1, () => t.style.translate = StyleKeyword.Null);
            }
        }
        if (o.Told || _tidied >= 6 || rows[0].layout.height <= 1) return;
        o.Told = true; _tidied++;
        Note($"right-click menu tidied: {rows.Count} rows of {rows[0].layout.height:0.#}, lines {lines.Count(l => l.Fm)} -> {kept}, words {off:0.0} off the row's middle, {range:0.0} to scroll, side menus on the {(right ? "right" : "left")}");
    }
    private static int _tidied;

    private const string Line = "cascading-menu__folder__separator", More = "cascading-menu__folder__entry__has_children";
    private static void SetLine(LineRef l, bool on)
    {
        if (l.Now == on) return;
        l.Now = on;
        if (on) l.El.AddToClassList(Line); else l.El.RemoveFromClassList(Line);
    }

    // A change to one of FM's elements while it holds, and its way back. kind: which change it is, 0 for none; another kind takes
    // the one before back first.
    private static void Put(Open o, VisualElement e, int kind, Func<Action> change)
    {
        if (e == null) return;
        bool had = o.Undo.TryGetValue(e.Pointer, out var was);
        if (kind == (had ? was.Kind : 0)) return;
        if (had) { was.Back(); o.Undo.Remove(e.Pointer); }
        if (kind != 0) o.Undo[e.Pointer] = (kind, change());
    }

    // ---- our club's figures --------------------------------------------------------------------------------------------

    // 0.19 (Nathan 23 Dec 19:49: "Sidebar is slow to update."). They were read again only when another page was opened and they were over a
    // minute old, so after a Continue they could be those of days before. Now: as soon as the Continue card has gone, and with each page
    // opened (no more than every 4 s): about a dozen asks, which stay open in between. Each figure stands until FM gives the new one.
    // The players' contracts are two asks a player: after a Continue and every two minutes, in a quiet moment, and let go once counted.
    private static MenuFacts.Club _club;                 // one for as long as the club is ours
    private static TypedValue _us, _you;                 // its first team, and you, as FM gave them last
    private static readonly MenuFacts.Standing Stand = new();
    private static MenuFacts.Readings _when = new();
    private static int _reading, _askFrame = -1;         // _askFrame: the figures are asked for in the frame after it
    private static readonly Queue<Action> Later = new();   // the players' contracts, a few a frame
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> ClubHandles = new(), EndHandles = new();

    // for the main page list (Rail.cs): the figures as they stand
    internal static string Beside(MenuFacts.Fact f) => _club == null ? "" : MenuFacts.Short(f, _club);
    internal static MenuFacts.Club Ours => _club;
    internal static (TypedValue You, ClubAsk.Place At) Asker => (_you, _place);       // for Mail.cs
    internal static void Turned() => _when.Turn(Time.realtimeSinceStartup);
    internal static void Stale() => _when.Day();         // a Continue

    private static void ReadAhead(float now)
    {
        if (League.BeforeCareer || MatchMode.Live) return;
        if (Later.Count > 0 && !Calm.Busy) for (int i = 0; i < 6 && Later.Count > 0; i++) Later.Dequeue()();
        if (_ends != null)
        {
            float t = Time.unscaledTime;
            if (_ends.Due(t)) { _ends.Settle(); _endsRead(); }
            if (_ends.Over(t)) { if (_club != null && _club.Ending != _ends.Ending()) { _club.Ending = _ends.Ending(); Rail.Fresh(); } _endsStory = _ends.Story; _ends = null; Fm.Release(EndHandles); }
        }
        if (_askFrame >= 0) { if (Beat.Count > _askFrame) { _askFrame = -1; AskFigures(false); } return; }
        Tell(now);
        bool known = _club is { Players: >= 0 } && _us != null, card = ProcTime.Up;
        var due = _when.Due(now, known, card, () => Calm.MayRead("menus"));
        if (due == MenuFacts.Reading.None) { if (!card && Stand.Look(now)) Rail.Fresh(); return; }
        _why = card ? "while the days go by" : _when.AfterDay ? "after a Continue" : due == MenuFacts.Reading.All ? "in a quiet moment" : "with another page";
        _when.Begun(due, now, known, card);
        if (due == MenuFacts.Reading.All) AskClub(); else { _reading++; Fm.Release(ClubHandles); _askFrame = Beat.Count; }     // the last asks are let go first: FM works each out afresh
    }

    // Everything, from the club on
    private static void AskClub()
    {
        int no = ++_reading;
        _askFrame = -1;
        Fm.Release(ClubHandles); Fm.Release(EndHandles); Later.Clear(); _ends = null;
        Fm.Once(Team, v =>
        {
            if (_reading != no) return;
            var team = Fm.Rewrap(v);
            if (team == null) { _club = null; _us = null; Stand.Clear(); Rail.Fresh(); return; }      // you manage no club
            if (_club == null || _us == null || ClubAsk.Differ(_us, team)) { _club = new MenuFacts.Club(); Stand.Clear(); }
            _us = team; _place = null;
            AskFigures(true);
        });
    }

    private static void AskFigures(bool all)
    {
        if (_us == null || _club == null) return;
        var (team, c, no) = (_us, _club, _reading);
        _askedAt = Time.realtimeSinceStartup; _firstAt = _lastAt = -1f; _was = Said(c);
        // sink: false for no figure. gone: what is left when FM has none
        void Q(TypedValue from, string path, Func<TypedValue, bool> sink, Action gone = null, ClubAsk.Place at = null)
        {
            if (gone != null) Stand.Asked(path, Time.realtimeSinceStartup, gone);
            ClubHandles.Add(Fm.Request(from, path, x =>
            {
                if (_reading != no) return;
                if (x != null && sink(x)) { Stand.Said(path); Came(path); }
                else if (gone != null) Stand.Nothing(path, Time.realtimeSinceStartup, gone);
                GC.KeepAlive(at);
            }, at?.Key ?? default));
        }
        void N(string path, Action<int> set) => Q(team, path, x => { if (Fm.Num(x) is not { } d || d is not (>= 0 and < 1000)) return false; set((int)d); return true; }, () => set(-1));
        void S(string path, Action<string> set, bool keep = false) => Q(team, path, x =>
        {
            string s = Fm.Text(x.AsString() ?? "") ?? "";
            if (s == "" || s.StartsWith("FM.") || s.StartsWith("SI.")) return false;
            set(s); return true;
        }, keep ? null : () => set(""));
        // cash is a bare number, which FM's own tiles put the symbol to: ours comes from the wage budget's words
        static double Sum(TypedValue x) => Fm.Num(x) ?? ContractPlan.ParseMoney(Fm.Text(x.AsString() ?? "") ?? "").Value;
        N("PlayerCount", x => c.Players = x);
        N("CurrentInjuryListCount", x => c.Injured = x);
        N("Club.PlayersOutOnLoanCount", x => c.OnLoan = x);
        S("NextFixture.TeamOpponent.Name", x => c.Opponent = x);
        S("NextMatchDaysText", x => c.When = x);
        foreach (var p in new[] { "Club.WageBudget.DisplayValue", "Club.WagesData.CurrentWageBudgetValueWithShortText" }) S(p, x => c.Symbol = ContractPlan.ParseMoney(x).Sym ?? c.Symbol, true);
        Q(team, "Club.TransferBudget", x =>
        {
            double d = Sum(x);
            if (double.IsNaN(d)) { if (_odd++ < 3) Note($"Club.TransferBudget: no amount in '{Hover.FirstLine(x.AsString() ?? "")}'"); return false; }
            c.Transfer = d; return true;
        }, () => c.Transfer = double.NaN);
        // 0.10.17: FM never sends an ask for a manager's scouting that has no "team" around it, nor one for "on loan to us?" without
        // a "club" (tools/fm-names, reference-contexts), so both were never answered (0.10.13 to 0.10.16). They are asked
        // with our club and team around them. The log names the step that stays empty.
        void Placed(ClubAsk.Place at)
        {
            _scout.Clear();
            foreach (var step in new[] { "Manager", "Manager.ScoutingInfo", "Manager.ScoutingInfo.ScoutingBudget" })
            {
                bool sum = step.EndsWith("Budget", StringComparison.Ordinal);
                Q(team, step, x =>
                {
                    _scout[step] = true;
                    if (!sum) return true;
                    double d = Sum(x);
                    if (double.IsNaN(d)) return false;
                    c.Scouting = d; return true;
                }, sum ? () => c.Scouting = double.NaN : () => _scout.TryAdd(step, false), at);
            }
            // the unread messages are asked for by themselves (Mail.cs)
            if (_you == null) Fm.Once("game.GameCurrentManager", h => { if (_reading == no && h?.Get() != null) _you = Fm.Rewrap(h); });
            if (all) AskEnding(team, c, at);
        }
        if (!all && _place != null) { Placed(_place); return; }
        bool asked = false;
        Q(team, "Club", v =>
        {
            var club = Fm.Rewrap(v);
            if (club == null || asked) return club != null;
            asked = true;
            Placed(_place = ClubAsk.PlaceOf(club, team, null));
            return true;
        });
    }

    // ---- how long they took, for the log -----------------------------------------------------------------------------------

    private static string _why = "", _was = "", _endsStory = "";
    private static float _askedAt = -1f, _firstAt = -1f, _lastAt = -1f;
    private static int _told, _self;
    private static readonly MenuFacts.Fact[] Told_ = { MenuFacts.Fact.Players, MenuFacts.Fact.NextMatch, MenuFacts.Fact.ScoutingBudget, MenuFacts.Fact.TransferBudget, MenuFacts.Fact.Injured, MenuFacts.Fact.OnLoan };
    private static string Said(MenuFacts.Club c) => string.Join("|", Told_.Select(f => MenuFacts.Short(f, c)));

    private static void Came(string path)
    {
        Rail.Fresh();
        float now = Time.realtimeSinceStartup;
        if (_askedAt < 0f) { if (_self++ < 6) Note($"FM gave {path} anew by itself, {now - _heldFrom:0.0} s after it was asked for"); return; }
        if (_firstAt < 0f) _firstAt = now;
        _lastAt = now;
    }
    private static float _heldFrom;

    private static void Tell(float now)
    {
        if (_askedAt < 0f || now - _askedAt < 1.5f) return;
        if (_club != null && _told < 16)
        {
            var (a, b) = (_was.Split('|'), Said(_club).Split('|'));
            string other = string.Join(", ", Told_.Where((_, i) => i < a.Length && i < b.Length && a[i] != b[i]));
            _told++;
            Note($"figures asked for {_why}: " + (_firstAt < 0f ? "no answer in 1.5 s" : $"the first after {(_firstAt - _askedAt) * 1000:0} ms, the last after {(_lastAt - _askedAt) * 1000:0} ms") + (other == "" ? ", all as they were" : ", new: " + other));
        }
        _heldFrom = _askedAt; _askedAt = -1f;
    }

    // Our own players' contract ends (MenuFacts.Contracts has the rules).
    private static MenuFacts.Contracts _ends;
    private static Action _endsRead;
    private static ClubAsk.Place _place;                 // our club and team, held for as long as the asks made from them
    private static readonly Dictionary<string, bool> _scout = new();
    private static int _odd;
    private static void AskEnding(TypedValue team, MenuFacts.Club c, ClubAsk.Place at)
    {
        var e = _ends = new MenuFacts.Contracts();
        void Count() { int n = e.Ending(); if (n < 0 || _ends != e || c.Ending == n) return; c.Ending = n; Rail.Fresh(); }      // the last count stands until this one is whole
        _endsRead = Count;
        Fm.Once("game.CurrentGameDate", v => { if (_ends != e) return; e.Today = ContractPlan.GameDate(v?.AsString() ?? ""); Count(); });
        EndHandles.Add(Fm.Request(team, "Players", v =>
        {
            if (v == null || _ends != e || e.Players >= 0) return;
            var players = new List<TypedValue>();
            var l = Fm.AsList(v);
            for (int i = 0; i < Math.Min(Fm.N(l), 80); i++)
            {
                var p = Fm.AsTyped(l[i]);
                if (p == null) return;
                players.Add(p);
            }
            e.Players = players.Count;
            for (int i = 0; i < players.Count; i++)
            {
                int k = i;
                var p = players[i];
                Later.Enqueue(() =>
                {
                    if (_ends != e) return;
                    EndHandles.Add(Fm.Request(p, "FullContract.EndDateShortText", x => { if (x == null) return; e.Ends[k] = Fm.Text(x.AsString() ?? "") ?? ""; Count(); }));
                    EndHandles.Add(Fm.Request(p, "IsLoanIn", x => { e.OnLoan(k, x?.AsString()); Count(); GC.KeepAlive(at); }, at.Key));
                    e.Asked(k, Time.unscaledTime);
                });
            }
        }));
    }

    // For the log of a test run: which of the club's figures answered (no names).
    private static string Answered() => _club == null ? "not asked" : $"players {_club.Players}, out on loan {_club.OnLoan}, injured {_club.Injured}, next match {(_club.Opponent != "" && _club.When != "" ? "known" : "not known")}, transfer budget {_club.Symbol}{_club.Transfer:0}, scouting budget {_club.Symbol}{_club.Scouting:0}{(double.IsNaN(_club.Scouting) ? " (" + string.Join(", ", _scout.Select(e => e.Key + (e.Value ? " there" : " empty"))) + ")" : "")}, contracts ending {_club.Ending}, unread {_club.Unread}" + (_club.Ending < 0 ? $" ({_ends?.Story ?? (_endsStory != "" ? _endsStory : "our club not found")})" : "");
}
