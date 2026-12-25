using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// For 0.18 (Nathan 23 Dec 18:38, on the drawings of the Home screen and of the Continue pop-up: "I like all of them; can we have a few
// customisable options implemented?"): the one place for these choices. A button (Button(), put on Home by its page) opens a panel with a
// row for each screen; a click applies at once and is kept in outlier.cfg ([Layouts]). A screen reads its value as it opens (Home,
// Continue) and is told by Changed when another is picked. All on the game's thread.
internal static class Layouts
{
    internal const float ButtonW = 96, ButtonH = 26;
    internal const int Matchday = 0, FrontPage = 1;            // Home

    internal static int Home, Continue;                                     // Continue: as in Look_
    internal static event Action Changed;
    internal static Action<LayoutRule.Choice, string> Store;                // Settings: writes it to outlier.cfg

    private static Color Panel => Hex(Olr.Bar); private static Color Edge => Hex(Olr.EdgeStrong); private static Color Quiet => Hex(Olr.Well); private static Color Thin => Hex(Olr.Rule); private static Color Mark => Hex(Olr.Accent);
    private const int Across = 4;                                           // cards in a row: with three, six and eight choices were taller than the screen
    private const float Pad = 18, CardW = 178, Gap = 8, Wide = Across * CardW + (Across - 1) * Gap + 2 * Pad + 2, PicW = CardW - 2, PicH = 78;

    private static VisualElement _button, _cover, _pop, _body;
    private static List<object> _buttonKeep = new(), _before = new();
    private static readonly List<object> Keep = new();
    private static bool _open, _shut, _again;
    private static int _notes;

    // The button, new each time it is asked for. No place of its own: whoever asks puts it somewhere.
    internal static VisualElement Button()
    {
        Close();
        _before = _buttonKeep;             // the one before this may still be on screen for a frame
        _buttonKeep = new();
        var home = new VisualElement { name = "olr-layout" };
        home.style.width = ButtonW; home.style.height = ButtonH; home.style.flexShrink = 0; home.style.flexDirection = FlexDirection.Row;
        var b = ChipButton(home, "Layout", false, () => { if (_pop == null) _open = true; else _shut = true; }, _buttonKeep);
        var s = b.style;
        s.width = ButtonW; s.height = ButtonH; s.fontSize = 12f; s.flexShrink = 0;
        s.marginLeft = 0; s.marginRight = 0; s.marginTop = 0; s.marginBottom = 0;
        // as the page's other buttons
        s.color = Hex(Olr.Text); s.backgroundColor = Hex(Olr.Bar); Border(b, 1, Hex(Olr.ActionEdge)); Tip.Hot(b, Hex(Olr.Bar), Hex(Olr.Rule), Hex(Olr.ActionEdge), Hex(Olr.MainEdge));
        _button = home;
        return home;
    }

    internal static void Tick()
    {
        if (_shut) { _shut = false; Close(); }
        if (_open) { _open = false; Open(); }
        if (_pop == null) return;
        if (_button?.panel == null || _pop.panel == null || MatchMode.Live) { Close(); return; }
        if (_again) { _again = false; Fill(); }
    }

    internal static void Close()
    {
        try { _pop?.RemoveFromHierarchy(); _cover?.RemoveFromHierarchy(); } catch { }
        _pop = _cover = _body = null; _again = false;
        Keep.Clear();
    }

    private static void Open()
    {
        Close();
        var root = _button?.panel?.visualTree;
        if (root == null) return;
        _cover = new VisualElement { name = "olr-layout-cover" };           // a click anywhere else closes the panel
        var cs = _cover.style;
        cs.position = Position.Absolute; cs.left = 0; cs.top = 0; cs.right = 0; cs.bottom = 0;
        Slots.Click(_cover, () => _shut = true, Keep);
        _cover.RemoveFromClassList("HasSIClickable");
        root.Add(_cover);
        _pop = new VisualElement { name = "olr-layout-panel" };
        var s = _pop.style;
        s.position = Position.Absolute; s.width = Wide;
        s.paddingLeft = Pad; s.paddingRight = Pad; s.paddingTop = 16; s.paddingBottom = 18;
        s.backgroundColor = Panel;
        Border(_pop, 1, Edge); Radius(_pop, 8);
        Tip.Font(_button, _pop);
        var at = root.WorldToLocal(new Vector2(_button.worldBound.xMax, _button.worldBound.yMax));
        s.left = Mathf.Max(8f, Mathf.Min(at.x - Wide, root.layout.width - Wide - 8f)); s.top = at.y + 8f;
        root.Add(_pop);
        Fill();
        Fade.Reveal(_pop, 0.12f);
    }

    private static void Fill()
    {
        _body?.RemoveFromHierarchy();
        _body = new VisualElement();
        _pop.Add(_body);
        var head = Row(_body);
        head.style.alignItems = Align.Center;
        HeadLbl(head, "LAYOUT", Olr.HeadSize).style.flexGrow = 1;
        ChipButton(head, "Close", false, () => _shut = true, Keep);
        Choices(LayoutRule.Home, Home);
        Choices(LayoutRule.Continue, Continue);
    }

    private static void Choices(LayoutRule.Choice c, int now)
    {
        var cap = Lbl(_body, c.Title, 14, Hex(Sheet.Head), true);
        cap.style.marginTop = 16; cap.style.marginBottom = 8; cap.style.whiteSpace = WhiteSpace.NoWrap;
        VisualElement row = null;
        for (int i = 0; i < c.Names.Length; i++)
        {
            if (i % Across == 0) { row = Row(_body); if (i > 0) row.style.marginTop = Gap; }
            int pick = i;
            bool on = i == now;
            var card = new VisualElement();
            var s = card.style;
            s.width = CardW; s.flexShrink = 0; s.paddingBottom = 10; s.overflow = Overflow.Hidden;
            if (i % Across > 0) s.marginLeft = Gap;
            Color bg = on ? Hex(Olr.Rule) : Quiet, bd = on ? Mark : Thin;
            s.backgroundColor = bg;
            Border(card, 1, bd); Radius(card, 6);
            row.Add(card);
            Slots.Click(card, () => Pick(c, pick), Keep);
            Tip.Hot(card, bg, on ? Hex(Olr.Action) : Hex(Olr.Bar), bd, Mark);
            var pic = new VisualElement { pickingMode = PickingMode.Ignore };
            pic.style.height = PicH; pic.style.width = PicW; pic.style.flexShrink = 0; pic.style.backgroundColor = Hex(Olr.Deep);
            card.Add(pic);
            foreach (var p in LayoutRule.Sketch(c, i))
            {
                var e = new VisualElement { pickingMode = PickingMode.Ignore };
                var es = e.style;
                es.position = Position.Absolute;
                es.left = p.X * PicW / 100; es.top = p.Y * PicH / 44; es.width = p.W * PicW / 100; es.height = p.H * PicH / 44;
                es.backgroundColor = p.How == 2 ? (on ? Mark : Hex(Olr.MainEdge)) : p.How == 1 ? Hex(Olr.Picked) : Hex(Olr.Bar);
                Radius(e, 2);
                pic.Add(e);
            }
            var name = Lbl(card, c.Names[i], 13.5f, Hex(on ? Sheet.Txt : Sheet.Soft), true);
            name.style.marginTop = 8; name.style.marginLeft = 10; name.style.whiteSpace = WhiteSpace.NoWrap;
            var hint = Lbl(card, c.Hints[i], 12, Hex(Sheet.Mute));
            hint.style.marginLeft = 10; hint.style.marginRight = 8; hint.style.marginTop = 2; hint.style.height = 32; hint.style.whiteSpace = WhiteSpace.Normal;
        }
    }

    private static void Pick(LayoutRule.Choice c, int i)
    {
        bool home = c == LayoutRule.Home;
        if ((home ? Home : Continue) == i) return;
        if (home) Home = i; else Continue = i;
        _again = true;
        if (_notes++ < 12) Out.Line($"layouts: {c.Title}: {c.Names[i]}");
        try { Store?.Invoke(c, c.Words[i]); } catch (Exception e) { Out.Line("layouts: not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
        try { Changed?.Invoke(); } catch (Exception e) { Out.Line("layouts: " + Settings.FirstLine(e.Message)); }
    }
}
