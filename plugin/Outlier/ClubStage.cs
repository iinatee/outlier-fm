using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.16: Outlier's page in the place of one of FM's (a club's page, its history). FM's own stays where it is, out of sight: its
// parts go on filling, and it comes back whole when Outlier's can't be shown, or when asked for ("All of FM's records").
//
// FM's page is an image, #Card-frame, that holds its heading (#Header) and its tiles (#GridSafeArea) one under the other. Outlier's
// takes the room of both.
internal sealed class ClubStage
{
    private readonly string _name, _part;   // _part: whose page it is, for the box (BlackBox)
    private readonly Action<string> _clicked;
    private readonly List<VisualElement> _fm = new();
    private readonly List<object> _keep = new();
    private VisualElement _back;
    private bool _away;                     // FM's page is shown, asked for
    public VisualElement Card, Host, Found;  // Found: the part of FM's page it was known by
    public ClubView View;
    public float W, H;                       // the room the page is laid out in
    private float _k = 1;                    // and how much smaller it is drawn (PageScale)
    public float K { get => _k; set { _k = value; if (View != null) View.Small = value; } }
    public bool Home;                        // Club > Overview, your own club's

    public ClubStage(string name, string part, Action<string> clicked) { _name = name; _part = part; _clicked = clicked; }

    internal const int MaxFaults = 3;        // one after the other, with no page shown between them: Outlier's is off for the session

    public bool On => Card != null;
    public bool Away => _away;

    internal static VisualElement CardOf(VisualElement e)
    {
        int up = 0;
        for (var a = e; a != null && up < 40; a = a.hierarchy.parent, up++) if (a.name == "Card-frame") return a;
        return null;
    }

    // 0.10.17: FM's sheets give #Card-frame a material of its own (-unity-material, for its background picture), and in Unity 6.3 every
    // element inside takes it on: it paints whatever picture was drawn last over all plain colours, lines and shapes. FM's own parts of the
    // page carry the class that ends it (.material-reset), and so must all of Outlier's.
    internal static void Into(VisualElement card, VisualElement e) { Dress(e); card.hierarchy.Add(e); }
    internal static void Dress(VisualElement e)
    {
        e.AddToClassList("material-reset");
        try { e.style.unityMaterial = new StyleMaterialDefinition(StyleKeyword.None); } catch { }
    }

    // Is this #FirstTeam a club's page's (ClubPlan.IsClubs)?
    internal static bool Clubs(VisualElement first)
    {
        var row = first?.hierarchy.parent;
        if (row == null) return false;
        var names = new List<string>();
        for (int i = 0; i < row.hierarchy.childCount && i < 12; i++) names.Add(row.hierarchy[i].name);
        return ClubPlan.IsClubs(names);
    }

    // Not in one of FM's pages that stand beside the screen for the next visit (PageKeep, after 0.51.0): nothing there is seen, and it isn't what is open
    internal static bool Showing(VisualElement e)
    {
        if (e?.panel == null) return false;
        for (var a = e; a != null; a = a.hierarchy.parent) if (a.resolvedStyle.display == DisplayStyle.None || PageKeep.Away(a)) return false;
        return true;
    }

    // The room FM's page has; false until FM has laid it out.
    internal static bool Size(VisualElement card, out float w, out float h)
    {
        var r = card.contentRect;
        w = r.width; h = r.height;
        return !float.IsNaN(w) && !float.IsNaN(h) && w > 100 && h > 100;
    }

    // The room a page is laid out in that needs minW by minH: FM's own, or as much more as it is then drawn smaller by k. Where even that is too
    // little, FM's room as it is, which the page's own Fits refuses
    internal static bool Room(VisualElement card, float minW, float minH, out float w, out float h, out float k)
    {
        k = 1; if (!Size(card, out w, out h)) return false;
        PageScale.Fit(w, h, minW, minH, out w, out h, out k); return true;
    }

    // Another room than the page is laid out in?
    internal bool Other(float w, float h, float k, float by) => Math.Abs(w - W) > by || Math.Abs(h - H) > by || Math.Abs(k - _k) > 0.002f;

    public bool Mount(VisualElement found, VisualElement card, float w, float h, float k)
    {
        BlackBox.Made(_part);
        Leave();
        for (int i = 0; i < card.hierarchy.childCount; i++) if (card.hierarchy[i].name is "Header" or "GridSafeArea") _fm.Add(card.hierarchy[i]);
        // Club > Overview holds one part without a name
        if (_fm.Count == 0 && Home) for (int i = 0; i < card.hierarchy.childCount; i++) _fm.Add(card.hierarchy[i]);
        if (_fm.Count == 0) return false;
        Card = card; Found = found; W = w; H = h;
        Host = new VisualElement { name = _name };
        var s = Host.style;
        s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch;
        s.backgroundColor = Hex(Olr.Deep);
        View = new ClubView(_name + "-view", _part, _clicked); K = k;
        Host.Add(View.Root); ThemeUi.Page(Host);
        Into(card, Host);
        ShowFm(false);
        return true;
    }

    private void ShowFm(bool on)
    {
        foreach (var e in _fm) try { e.style.display = on ? StyleKeyword.Null : DisplayStyle.None; } catch { }
        if (Host != null) Host.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
    }

    // FM's own page, with a way back on it
    public void ToFm(string back)
    {
        if (!On || _away) return;
        _away = true;
        ShowFm(true);
        _back = new VisualElement { name = _name + "-back" };
        var s = _back.style;
        s.position = Position.Absolute; s.right = 16; s.top = 1; s.height = 24;   // in the gap over FM's tiles
        s.paddingLeft = 16; s.paddingRight = 16; s.justifyContent = Justify.Center;
        s.backgroundColor = Hex(Olr.Bar);
        Border(_back, 1, Hex(Olr.Edge));
        Radius(_back, 6);
        Lbl(_back, back, 13, Hex(Olr.Text), true);
        Slots.Click(_back, () => { try { Return(); } catch { } }, _keep);
        Into(Card, _back);
    }

    public void Return()
    {
        if (!_away) return;
        _away = false;
        try { _back?.RemoveFromHierarchy(); } catch { }
        _back = null; _keep.Clear();
        ShowFm(false);
    }

    public void Leave()
    {
        if (Card == null) return;
        PageStay.Loses(Card);
        try { View?.Dispose(); } catch { }
        ShowFm(true);
        foreach (var e in new[] { Host, _back }) try { e?.RemoveFromHierarchy(); } catch { }
        _fm.Clear(); _keep.Clear();
        Card = Host = Found = _back = null; View = null; _away = false;
    }
}

// FM opens a page: is it the one looked for? Its tiles may be made a moment after it is announced, so a page that could be it is
// looked at for a few frames, out of sight; one that isn't is let go at once.
internal sealed class ClubWatch
{
    private const float Wait = 0.1f, Give = 1.5f;
    private const int Looks = 3;
    private readonly string _root, _context, _part;
    private readonly Func<VisualElement, bool> _is;          // whether a part of that name is the page's own
    private VisualElement _page;
    private float _at, _next;
    private int _looks;
    private bool _held, _straight;     // _straight: its tiles were there as it was announced; then no other page is ever waited for
    public string Said = "";

    public ClubWatch(string root, string context, string part, Func<VisualElement, bool> itsOwn = null) { _root = root; _context = context; _part = part; _is = itsOwn; }
    private VisualElement Part(VisualElement page) => page.Q(_part, (string)null) is { } p && (_is == null || _is(p)) ? p : null;

    private static VisualElement Named(VisualElement e, string name, int depth)
    {
        if (e.name == name) return e;
        if (depth >= 4) return null;
        for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) if (Named(e.hierarchy[i], name, depth + 1) is { } hit) return hit;
        return null;
    }

    // The part, if it is there already. hold: called with the page when it is that one or may be.
    public VisualElement Opened(VisualElement element, Action<VisualElement> hold)
    {
        _page = null;
        var root = Named(element, _root, 0);
        if (root == null) return null;
        if (Part(element) is { } p) { _straight = true; hold(element); return p; }
        if (_context != null && Fm.Context(root, _context, out _, false, root.hierarchy.parent) == null) return null;
        _page = element; _at = Time.realtimeSinceStartup; _looks = 0;
        _held = !_straight;
        if (_held) hold(element);
        return null;
    }

    public bool Waiting => _page != null && _held;

    public VisualElement Look(float now)
    {
        if (_page == null || !_held && now < _next) return null;
        _next = now + 0.1f;
        _looks++;
        var p = Part(_page);
        if (p != null) { Said = $"its tiles came {(now - _at) * 1000:0} ms after the page"; _page = null; return p; }
        if (_looks >= Looks && now - _at > Wait) _held = false;
        if (now - _at > Give) _page = null;
        return null;
    }

    public void Drop() { _page = null; _held = false; }
}
