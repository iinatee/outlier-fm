using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.17: the head of the Data Hub (Nathan 23 Dec 2026 17:12: "Remove the club logo and redesign the header ... Club colours are fine
// and are important to maintain a feel throughout"; 17:20: "make key findings, last match etc be in the header alongside data
// hub"; 17:23: "I don't like repeating statistics but I'm not sure about no header"; 17:27 he chose "One block"). FM's was 149
// high: the club's badge and name again, its standing, and the seven tabs. The tabs are in the top bar now (BarTabs), and what is left is
// one block in the club's colour:
//  * Team and Player Analytics: a line with how many graphs are selected, Select all, Deselect all and the colour key, and
//    under it, in the same panel, the list of graphs (Picker's band).
//  * Key Findings and Set Piece Analysis: that line with the key. The other three have no scores to read, so a thin strip only.
// FM's own header stays in the tree, unseen and as high as the line: its tabs go on saying which part shows, and everything
// under it is laid out from its foot. The pages' rows take the room (RowFill).
// 0.19 (19:49: "the club lighting is odd and not a clean enough fade"): no panel, no bar at the left. The club's colour falls from the
// club's strip in the bar above and is gone a good way down, the same on every tab; a faint line ends the list.
// Without a place for the tabs in the bar (FM's own bars), FM's header stays, less the badge.
internal static class HubHeader
{
    private const string Button = "OlrDataHubButton";
    // FM's seven parts by its own numbers, and Outlier's own (0.18: CompStats). In the bar ours stands after Player Analytics.
    private static readonly string[] Parts = { "Key Findings", "Last Match", "Team Analytics", "Player Analytics", "Formation Analysis", "Goal Analysis", "Set Piece Analysis", "Competition Analytics|Competition" };
    // 16:9: eight names in full ran under the search icon (0.47.0, 28 Dec 2026). Which of them are short: BarTabsRule.Brief
    private static readonly string[] Narrow = { "Key Findings", "Last Match", "Team Analytics", "Player Analytics", "Formation Analysis|Formations", "Goal Analysis|Goals", "Set Piece Analysis|Set Pieces", "Competition Analytics|Competition" };
    private static readonly int[] Whole_ = { 0, 1, 2, 3, CompStats.HubTab, 4, 5, 6 }, Seven = { 0, 1, 2, 3, 4, 5, 6 };
    private static int[] _row = Seven;                   // the part of each tab in the bar
    private const float Whole = 42f, Thin = 8f, Settle = 0.6f, Glow = Whole, Strength = 0.17f;

    private static VisualElement _switch, _host, _header, _fill, _wash, _rule, _line;
    private static Label _count;
    private static VisualElement _words;                  // Key Findings' own line on the head: what the figures are of, and their key
    private static Button _all, _none;
    private static VisualElement _places;                 // Player Analytics' position filter
    private static IReadOnlyList<string> _names; private static int _chosen = -1;
    private static readonly List<object> PlaceKeep = new();
    private static bool _slim, _tabsAsked, _plain;
    private static int _open = -1, _faults, _notes, _on = -1, _of = -1, _tint = -1;
    private static float _since, _high = -1f, _foot = -1f;
    private static bool _off;
    private static readonly List<object> Keep = new();
    private static Texture2D _ramp;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("hubheader: " + s); }

    // The head is the one block, and FM's row of tabs is out of sight
    internal static bool Slim => _slim;
    // The middle of the line, from the top of the page (the colour key stands on it)
    internal static float Middle => Whole / 2f;

    // The colour key and its button end the line (ScaleUi)
    internal const float KeyRoom = 520f;
    // 0.21: on Key Findings the line held the colour key alone, with a second line under it. What that second line said stands here
    // (KeyFindings.Head). Null while there is no such line.
    internal static VisualElement Words => _slim && !_off && High(0) == Whole && _words?.panel != null ? _words : null;

    internal static float High(int part) => part is 2 or 3 || (part is 0 or 6) && Settings.On("ColourKey") ? Whole : Thin;

    // Every frame, before the list of graphs is placed.
    internal static void Frame()
    {
        if (_off) return;
        try { Look(); }
        catch (Exception e)
        {
            if (_faults++ < 3) Note(Settings.FirstLine(e.Message));
            if (_faults < 3) return;
            _off = true;
            Note("off for this session, FM's header stays");
            try { Back(); } catch { }
        }
    }

    private static void Look()
    {
        var sw = Expand.DataHubSwitch;
        if (sw == null || sw.panel == null) { if (_switch != null) Drop(); return; }
        if (_switch == null || _switch.Pointer != sw.Pointer) { Drop(); if (!Take(sw)) return; }
        if (CompStats.HubOn && _slim)                                      // Outlier's own part lies over FM's, with a head of its own
        {
            if (!ClubStage.Showing(_host)) { _since = 0f; return; }
            if (_since == 0f) _since = Time.realtimeSinceStartup;
            if (!BarTabs.On && Time.realtimeSinceStartup - _since > Settle) CompStats.HubLeave(false);     // no tabs to leave it by
            return;
        }
        if (!sw.areAncestorsAndSelfDisplayed) { _since = 0f; return; }     // another page is over it: all stays as it is
        float now = Time.realtimeSinceStartup;
        if (_since == 0f) _since = now;
        int open = Expand.TabOnScreen();
        if (!_tabsAsked && BarTabs.Can) { _tabsAsked = true; _open = open; _row = CompStats.HubCan ? Whole_ : Seven; BarTabs.Show(_host, Button, Array.ConvertAll(_row, p => (RailFold.On ? Narrow : Parts)[p]), Place(CompStats.HubOn ? CompStats.HubTab : open), i => Expand.Press(_row[i])); }
        else if (open >= 0 && open != _open) { _open = open; BarTabs.Open(Place(open)); }
        // the row is asked for a moment before FM has written the page's name in the bar; if it never comes, FM's own tabs do
        bool slim = _tabsAsked && BarTabs.Can && (BarTabs.On || (_slim || !_plain) && now - _since < Settle);
        if (slim != _slim || !_slim && !_plain) { if (slim) Make(); else Back(); }
        if (!_slim) return;
        Height(_open);
        Fill();
    }

    private static int Place(int part) => Array.IndexOf(_row, part);
    // The part whose name in the bar is at this point of the screen, or -1
    internal static int TabAt(Vector2 pos) => BarTabs.At(pos) is >= 0 and var i && i < _row.Length ? _row[i] : -1;
    // Outlier's own part: is the Data Hub on the screen with its tabs in the bar, and what holds FM's part, which is to make way
    internal static bool Place(out VisualElement host, out VisualElement under)
    {
        host = _host; under = _switch?.hierarchy.parent;
        return _slim && !_off && host?.panel != null && under != null && Array.IndexOf(_row, CompStats.HubTab) >= 0 && ClubStage.Showing(host);
    }
    internal static void Mine() { if (_switch != null) BarTabs.Open(Place(CompStats.HubTab)); }
    // Which of FM's parts shows is looked at afresh
    internal static void Again() { _open = -1; }

    private static bool Take(VisualElement sw)
    {
        var host = sw.hierarchy.parent?.hierarchy.parent;
        VisualElement header = null;
        for (int i = 0; host != null && i < host.hierarchy.childCount; i++) if (host.hierarchy[i].name == "ReportHeader") { header = host.hierarchy[i]; break; }
        if (header == null) return false;                       // FM puts it in a frame later
        _switch = sw; _host = host; _header = header; _since = 0f;
        return true;
    }

    private static void Drop()
    {
        if (_switch != null) CompStats.HubGone();
        if (_header?.panel != null) try { Back(); } catch { }
        _switch = _host = _header = null;
        _slim = _tabsAsked = _plain = false;
        _open = -1;
    }

    // FM turns to another part (its switch says so before the frame is laid out): the head has that part's height at once, so the
    // part is laid out once.
    internal static void Turned(VisualElement sw, int part)
    {
        if (!_slim || _off || _switch == null || sw.Pointer != _switch.Pointer) return;
        CompStats.HubTurned();
        if (CompStats.HubOn) return;
        _open = part;
        BarTabs.Open(Place(part));
        Height(part);
    }

    private static void Height(int part)
    {
        if (part < 0) return;
        float h = High(part);
        if (h == _high) return;
        _high = h;
        var s = _header.style;
        s.height = h; s.minHeight = h; s.maxHeight = h;
    }

    private static void Make()
    {
        _slim = true; _plain = false; _high = -1f; _foot = -1f; _on = _of = -1; _tint = -1;
        var s = _header.style;
        s.overflow = Overflow.Hidden; s.visibility = Visibility.Hidden; s.opacity = 0f;
        Height(_open < 0 ? 0 : _open);
        if (_fill?.panel != null && _fill.hierarchy.parent?.Pointer == _host.Pointer) { _fill.style.display = DisplayStyle.Flex; return; }
        Keep.Clear();
        _fill = Plain("olr-hub-block"); _wash = Plain(null); _rule = Plain(null); _line = Plain("olr-hub-line");
        var f = _fill.style;
        f.left = 0f; f.right = 0f; f.top = 0f; f.height = _high;
        var w = _wash.style;
        w.left = 0f; w.right = 0f; w.top = 0f; w.height = Glow;        // the head's height, no further: the graphs stand on the plain ground (Nathan 25 Dec 2026)
        w.backgroundImage = new StyleBackground(Background.FromTexture2D(Ramp()));
        var e = _rule.style;
        e.left = 14f; e.right = 14f; e.bottom = 0f; e.height = 1f; e.display = DisplayStyle.None;
        e.backgroundColor = KeyFindings.Hex(Olr.Rule);
        var l = _line.style;
        l.left = 20f; l.top = 0f; l.height = Whole;
        l.flexDirection = FlexDirection.Row; l.alignItems = Align.Center; l.display = DisplayStyle.None;
        _count = KeyFindings.Lbl(_line, "", 17f, KeyFindings.Text, true);
        _count.style.whiteSpace = WhiteSpace.NoWrap; _count.style.marginRight = 16f;
        _all = Press("Select all", true); _none = Press("Deselect all", false);
        _places = new VisualElement { pickingMode = PickingMode.Ignore }; _names = null;
        _places.style.flexDirection = FlexDirection.Row; _places.style.marginLeft = 28f; _places.style.display = DisplayStyle.None;
        _line.Add(_places);
        _words = Plain("olr-hub-words");
        var d = _words.style;
        d.left = 20f; d.right = KeyRoom; d.top = 0f; d.height = Whole; d.overflow = Overflow.Hidden;
        d.flexDirection = FlexDirection.Row; d.alignItems = Align.Center; d.justifyContent = Justify.SpaceBetween; d.display = DisplayStyle.None;
        _fill.Add(_wash); _fill.Add(_rule); _fill.Add(_line); _fill.Add(_words);
        _host.hierarchy.Insert(0, _fill);                       // under the page's own parts, which the list of graphs is among
        Tip.Font(_switch, _fill);
        Note("one block in place of FM's header");
    }

    private static VisualElement Plain(string name)
    {
        var v = new VisualElement { name = name ?? "", pickingMode = PickingMode.Ignore };
        v.style.position = Position.Absolute;
        return v;
    }

    private static Button Press(string words, bool on)
    {
        var b = KeyFindings.ChipButton(_line, words, false, () => Picker.Everything(_open == 3 ? "player" : "team", on), Keep);
        b.AddToClassList("HasSIClickable");
        b.style.height = 26f; b.style.fontSize = 12f; b.style.marginLeft = 8f; b.style.paddingLeft = b.style.paddingRight = 14f;
        return b;
    }

    // FM's header again, less the badge: the club's is in the top bar.
    private static void Back()
    {
        _slim = false; _plain = true; _high = -1f;
        if (_fill != null) _fill.style.display = DisplayStyle.None;
        if (_header?.panel == null) return;
        var s = _header.style;
        s.height = StyleKeyword.Null; s.minHeight = StyleKeyword.Null; s.maxHeight = StyleKeyword.Null;
        s.overflow = StyleKeyword.Null; s.visibility = StyleKeyword.Null; s.opacity = StyleKeyword.Null;
        var logo = _header.Q("LogoFrame", (string)null); var rest = _header.Q("ContentFrame", (string)null);
        if (logo == null || rest == null) { _plain = false; return; }    // FM fills it a frame later
        logo.style.display = DisplayStyle.None;
        rest.style.marginLeft = 20f;
    }

    // Down to the foot of the list of graphs where that shows; the club's colour once it is known.
    private static void Fill()
    {
        bool list = Picker.OnShow(_open == 2 ? "team" : _open == 3 ? "player" : null, out float foot, out int on, out int of);
        foot = list ? foot : _high;
        if (Math.Abs(foot - _foot) > 0.5f) { _foot = foot; _fill.style.height = foot; }
        if (_tint != ClubTint.Version)
        {
            _tint = ClubTint.Version;
            var c = ClubTint.Ours.Any ? ClubTint.Ours.Mark : KeyFindings.Hex(Olr.EdgeStrong);     // not Outlier's pink while FM is asked
            _wash.style.unityBackgroundImageTintColor = new Color(c.r, c.g, c.b, Strength);
        }
        var shown = _open == 0 ? DisplayStyle.Flex : DisplayStyle.None;
        if (_words != null && _words.style.display.value != shown) _words.style.display = shown;
        if (!list) { if (_on >= 0) { _on = _of = -1; _line.style.display = _rule.style.display = DisplayStyle.None; } return; }
        Places();
        if (on == _on && of == _of) return;
        if (_on < 0) _line.style.display = _rule.style.display = DisplayStyle.Flex;
        _on = on; _of = of;
        _count.text = $"{on} of {of} graphs";
        Dim(_all, on == of); Dim(_none, on == 0);
    }

    // All, Goalkeepers, Defenders ...: beside Select all and Deselect all; the list under them has the whole width on both pages (0.19.1)
    private static void Places()
    {
        var names = Picker.Filter(_open == 3 ? "player" : null, out int chosen);
        if (ReferenceEquals(names, _names) && chosen == _chosen) return;
        _names = names; _chosen = chosen;
        _places.Clear(); PlaceKeep.Clear();
        _places.style.display = names == null ? DisplayStyle.None : DisplayStyle.Flex;
        for (int i = 0; names != null && i < names.Count; i++)
        {
            int at = i;
            var b = KeyFindings.ChipButton(_places, names[i], i == chosen, () => Picker.Filter(at), PlaceKeep);
            b.AddToClassList("HasSIClickable");
            b.style.height = 26f; b.style.fontSize = 12f; b.style.marginLeft = i == 0 ? 0f : 4f; b.style.paddingLeft = b.style.paddingRight = 12f;
        }
    }

    internal static void Dim(Button b, bool dim) { b.style.opacity = dim ? 0.4f : 1f; b.pickingMode = dim ? PickingMode.Ignore : PickingMode.Position; }

    // The club's colour from full at the top to nothing at the foot, which it reaches level, so that no edge shows (its strength is the tint's)
    private static Texture2D Ramp()
    {
        if (_ramp != null) return _ramp;
        const int n = 256;
        _ramp = new Texture2D(1, n, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int i = 0; i < n; i++) { float u = i / (n - 1f); _ramp.SetPixel(0, i, new Color(1f, 1f, 1f, u * u * (3f - 2f * u) * u)); }
        _ramp.Apply(false, false);
        return _ramp;
    }
}
