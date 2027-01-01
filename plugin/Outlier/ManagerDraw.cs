using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using static Outlier.ManagerPlan;

namespace Outlier;

// Draws a manager's page: the four panels under the header and the four boxes in it, from what ManagerPlan says. Only plain
// elements with their styles set here, so the same code is laid out in FM's layout engine outside the game
// (Fm Skin/screens/manager/engine-check).
internal static class ManagerDraw
{
    // What only the plugin can add: a badge, a name that opens its page, FM's own words for what a manager is known for.
    internal interface IExtras
    {
        void Badge(VisualElement at, float size, object tag);
        TextElement Name(VisualElement at, object tag, string text, float size, Color col, bool bold);
        void Known(VisualElement at, object tag);
        uint Attribute(double v);
        void Flag(VisualElement at);
        void Click(VisualElement at, Action what, Color? rest = null);   // lit under the mouse; rest: the ground it has else
        void Press(VisualElement at, Action what);   // not lit, and no hand over it
        void Later(VisualElement at, Action make);   // in a frame after the page is up, if that part is still there
    }

    internal const float PadX = 13, PadY = 12, Side = 20, Pitch_ = 222, HeadH = 26, HeadGap = 5;
    private static Color Ink => Hex(Olr.White); private static Color Body => Hex(Olr.Text); private static Color Soft_ => Hex(Olr.Soft); private static Color Quiet => Hex(Olr.Mute);
    private static Color Title => Hex(Olr.Second); private static Color Accent => Hex(Olr.Accent); private static Color Orange => Hex(0xE0A34A);
    private static Color Stripe => Hex(Olr.Text, .035f); private static Color Hair => Hex(Olr.Text, .05f); private static Color Rule => Hex(Olr.Text, .12f);
    private static Color Edge => Hex(Olr.Text, .11f);

    // ---- a panel -------------------------------------------------------------------------------------------------------------

    internal static VisualElement Panel(VisualElement parent, float x, float width, float height)
    {
        var p = new VisualElement { name = "olr-manager-panel" };
        var s = p.style;
        s.position = Position.Absolute; s.left = x; s.top = 0; s.width = width; s.height = height;
        s.backgroundColor = Base;
        s.paddingLeft = PadX; s.paddingRight = PadX; s.paddingTop = PadY; s.paddingBottom = PadY;
        s.overflow = Overflow.Hidden;
        Radius(p, 8); Border(p, 1, Edge);
        parent.Add(p);
        return p;
    }

    // w, h: the panel's size
    internal static void Fill(VisualElement panel, List<Bit> bits, bool own, IExtras x, float w, float h)
    {
        panel.Clear();
        foreach (var b in bits) Part(panel, b, own, x, w, h);
    }

    private static void Part(VisualElement at, Bit b, bool own, IExtras x, float w, float h)
    {
        switch (b.Kind)
        {
            case K.Head: { var l = Heading(at, b.A, b.B, 15, HeadH, HeadGap); if (b.For != null) Field(l.hierarchy.parent, b, x); else if (b.Do != null && b.Rows.Count > 0) Views(l.hierarchy.parent, b, x); break; }
            case K.Eleven: Eleven(at, b, x, w, h); break;
            case K.Legend: Legend(at, b); break;
            case K.Gap: Box(at).style.height = b.Height; break;
            case K.Sub: { var l = HeadLbl(Box(at, 22), b.A.ToUpperInvariant()); Middle(l, 22); break; }
            case K.Attrs: Attributes(at, b.Attrs, 26, x); break;
            case K.Rows: foreach (var r in b.Rows) Fact(at, r[0], r[1], 24); break;
            case K.Figures: Figures(at, b); break;
            case K.Pitches: Pitches(at, b.A, b.B); break;
            case K.Lines: Lines(at, b); break;
            case K.Jobs: Jobs(at, b, x); break;
            case K.Feats: Feats(at, b, own, x); break;
            case K.Ties: Ties(at, b, x); break;
            case K.Known: Known(at, b, x); break;
            case K.Ladder: Ladder(at, b); break;
            case K.Text: Story(at, b); break;
            case K.Split:
            {
                var r = Row(at);
                if (b.Fill) { r.style.flexGrow = 1; r.style.flexShrink = 1; r.style.flexBasis = 0; r.style.minHeight = 0; } else r.style.flexShrink = 0;
                foreach (var (side, bits) in new[] { (0, b.Left), (1, b.Right) })
                {
                    var c = new VisualElement();
                    c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
                    if (side == 1) c.style.marginLeft = own ? 18 : Side;
                    r.Add(c);
                    foreach (var k in bits) Part(c, k, own, x, w, h);
                }
                break;
            }
        }
    }

    // ---- the best eleven ---------------------------------------------------------------------------------------------------------

    // Games, goals and assists stand under each man's name, each with its picture (owner 23 Dec 14:19: "Design an icon for games &
    // rating - a cap for apps maybe?"; of three caps drawn he chose the one that internationals are awarded). The rating is on
    // his picture, in the pill it has in FM's tables and on the talks pages (14:32: "rating on the face, I think it'll be
    // clearer in more crowded formations"), in the colour every rating has. The others are totals, neither good nor bad by
    // themselves, so they are white (12:46: "Make the statistic colours contextually relevant to the rest of the skin").
    // Art: a picture of Outlier's (art/, drawn by tools/club-preview/cap.py); Class: FM's own. The ball fills its picture, the
    // boot about two thirds of it: Empty is what it leaves free at each end. In the order of the figures; the rating has none.
    private static readonly (string Class, string Art, float W, float H, float Empty)[] Icons =
    {
        (null, null, 0, 0, 0), (null, "cap", 19, 15.2f, 0), ("game-concepts-goal_small", null, 11, 11, 0), ("game-concepts-assist_small", null, 17, 17, 2.5f),
    };
    private const float LegendH = 22, Between = 8, IconGap = 3, FigureSize = 12;

    // The line above the pitch: whose eleven it is, and what each sign on it stands for
    private static void Legend(VisualElement at, Bit b)
    {
        var r = Row(at);
        r.style.height = LegendH; r.style.flexShrink = 0; r.style.alignItems = Align.Center;
        KeyFindings.Fill(Middle(Lbl(r, b.A, 13, Hex(Olr.Second)), LegendH));
        for (int i = 0; i < b.Rows.Count; i++)
        {
            if (i == 0) Pill(r, 17, 9, Hex(Olr.Edge), Body).style.marginLeft = 8;
            Said(r, i, b.Rows[i][0], 12.5f, Body, false, LegendH, i == 0 ? 4 : 8, 4);
        }
    }

    private static VisualElement Pill(VisualElement at, float w, float h, Color fill, Color rim)
    {
        var p = new VisualElement { pickingMode = PickingMode.Ignore };
        p.style.width = w; p.style.height = h; p.style.flexGrow = 0; p.style.flexShrink = 0;
        p.style.backgroundColor = fill;
        Radius(p, h / 2); Border(p, 1.3f, rim);
        at.Add(p);
        return p;
    }

    // A figure (or its word) with its picture before it
    private static void Said(VisualElement line, int kind, string text, float size, Color ink, bool bold, float height, float before, float after)
    {
        var (icon, art, w, h, empty) = Icons[kind];
        var own = art != null ? ClubArt.Get(art) : null;
        if (icon != null || own != null)
        {
            var p = new VisualElement { pickingMode = PickingMode.Ignore };
            // FM's class says a height and a basis of 16
            p.style.width = w; p.style.height = h; p.style.flexBasis = w; p.style.flexGrow = 0; p.style.flexShrink = 0; p.style.marginLeft = before - empty; p.style.marginRight = after - empty;
            if (own != null) ClubView.Picture(p, own); else p.AddToClassList(icon);
            line.Add(p);
            before = 0;
        }
        Middle(Lbl(line, text, size, ink, bold), height).style.marginLeft = before;
    }

    // How wide the figures under a man's name are at the most: FM's digits are narrower than Sheet.Wide has them (0.13 on his
    // screen: "6.95" 24.6)
    internal static float Wide(string[] row)
    {
        float w = 0;
        for (int k = 3; k < row.Length; k++)
            if (row[k] != "") w += (w > 0 ? Between : 0) + Icons[k - 2].W - 2 * Icons[k - 2].Empty + IconGap + row[k].Sum(c => c is '.' or ',' ? 3.6f : 7.4f);
        return w;
    }

    // The eleven on one pitch, attacking up: picture, name, figures and rating, where ManagerPlan.Stand puts them. w, h: the panel's.
    private static void Eleven(VisualElement at, Bit b, IExtras x, float w, float h)
    {
        w -= 2 * PadX + 2; h -= 2 * PadY + 2 + HeadH + HeadGap + LegendH + 6;
        var p = Box(at, h);
        p.style.marginTop = 6;
        p.style.backgroundColor = Hex(Olr.Well); p.style.overflow = Overflow.Hidden;
        Radius(p, 6);
        Paint(p, Marks, new List<object>());
        var stand = Stand(b.Rows.Select(r => int.Parse(r[1], System.Globalization.CultureInfo.InvariantCulture)).ToList(), b.Rows.Select(r => r[0]).ToList(), b.Rows.Select(Wide).ToList(), w, h);
        for (int i = 0; i < b.Rows.Count; i++)
        {
            var (row, to) = (b.Rows[i], stand[i]);
            // the picture in a disc of its own, with a rim
            var disc = Row(p);
            disc.pickingMode = PickingMode.Ignore;
            disc.style.position = Position.Absolute; disc.style.left = to.X - Disc / 2; disc.style.top = to.Y; disc.style.width = Disc; disc.style.height = Disc;
            disc.style.backgroundColor = Hex(Olr.Action);
            Radius(disc, Disc / 2); Border(disc, 2, Hex(Olr.Second, .85f));
            x.Badge(disc, Disc - 4, b.Tags[i]);
            // the words, on a ground of their own as wide as they are, so the pitch's lines don't run through them. Their middle is
            // where the name has its room, and nothing here can cut it.
            var place = Box(p);
            place.style.position = Position.Absolute; place.style.left = to.At - w / 2; place.style.width = w; place.style.top = to.Y + Disc + 2; place.style.alignItems = Align.Center;
            var words = Box(place); words.style.alignItems = Align.Center; words.style.paddingLeft = 3; words.style.paddingRight = 3;
            words.style.backgroundColor = Hex(Olr.Well, .72f); Radius(words, 4);
            Middle(x.Name(words, b.Tags[i], to.Name, NameSize * to.Fit, Ink, true), NameH);
            var line = Row(words); line.style.height = FiguresH; line.style.flexShrink = 0; line.style.alignItems = Align.Center;
            bool first = true;
            for (int k = 3; k < row.Length; k++)
            {
                if (row[k] == "") continue;
                Said(line, k - 2, row[k], FigureSize, Ink, true, FiguresH, first ? 0 : Between, IconGap);
                first = false;
            }
        }
        // the ratings last, so that nothing lies over them
        for (int i = 0; i < b.Rows.Count; i++)
        {
            string rating = b.Rows[i][2];
            if (rating == "") continue;
            // FM's pill is its colour at .4 over what is behind it: here over a dark ground, so that the face doesn't show through
            Color c = Hex(Sheet.RatingInk(Ratings.Parse(rating))), under = Hex(Olr.Tile);
            float Part(float a, float z) => a + (z - a) * .4f;
            var pill = Pill(p, PillW, PillH, new Color(Part(under.r, c.r), Part(under.g, c.g), Part(under.b, c.b), 1f), c);
            pill.style.position = Position.Absolute; pill.style.left = stand[i].PillX; pill.style.top = stand[i].PillY;
            var l = Lbl(pill, rating, 11, Hex(Olr.White), true);
            l.style.position = Position.Absolute; l.style.left = -1.3f; l.style.top = -1.3f; l.style.width = PillW; l.style.height = PillH; l.style.unityTextAlign = TextAnchor.MiddleCenter; l.style.whiteSpace = WhiteSpace.NoWrap;
        }
    }

    // The pitch: mown in bands, its lines clear to see
    private static void Marks(Painter2D g, Rect box)
    {
        const int bands = 10;
        float mid = box.center.x, w = box.width, h = box.height, band = h / bands;
        void Area(float l, float t, float r, float d)
        {
            g.BeginPath(); g.MoveTo(new Vector2(l, t)); g.LineTo(new Vector2(r, t)); g.LineTo(new Vector2(r, d)); g.LineTo(new Vector2(l, d)); g.ClosePath();
        }
        g.fillColor = Hex(Olr.Bar);
        for (int i = 0; i < bands; i += 2) { Area(box.xMin, box.yMin + i * band, box.xMax, box.yMin + (i + 1) * band); g.Fill(); }
        g.strokeColor = Hex(Olr.Text, .30f); g.lineWidth = 1.3f;
        Area(box.xMin + 1, box.yMin + 1, box.xMax - 1, box.yMax - 1); g.Stroke();
        g.BeginPath(); g.MoveTo(new Vector2(box.xMin, box.center.y)); g.LineTo(new Vector2(box.xMax, box.center.y)); g.Stroke();
        g.BeginPath(); g.Arc(box.center, 48, 0f, 360f); g.ClosePath(); g.Stroke();
        // the two areas, deep enough for the keeper and the striker to stand in
        foreach (var (from, to) in new[] { (box.yMin + 1, box.yMin + ManH + 17), (box.yMax - 1, box.yMax - ManH - 17) })
        {
            g.BeginPath(); g.MoveTo(new Vector2(mid - w * .27f, from)); g.LineTo(new Vector2(mid - w * .27f, to)); g.LineTo(new Vector2(mid + w * .27f, to)); g.LineTo(new Vector2(mid + w * .27f, from)); g.Stroke();
        }
    }

    private static VisualElement Box(VisualElement at, float height = 0)
    {
        var e = new VisualElement();
        e.style.flexShrink = 0;
        e.pickingMode = PickingMode.Ignore;
        if (height > 0) e.style.height = height;
        at.Add(e);
        return e;
    }

    // One line of text, in the middle of a height, never wrapped
    private static TextElement Middle(TextElement l, float height)
    {
        l.style.height = height; l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.whiteSpace = WhiteSpace.NoWrap; l.style.flexShrink = 0;
        return l;
    }

    private static Label Heading(VisualElement at, string text, string right, float size, float height, float after)
    {
        var r = Row(at);
        r.style.height = height; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.marginBottom = after;
        if (after > 0) { r.style.borderBottomWidth = 1; r.style.borderBottomColor = Rule; }
        var l = Lbl(r, text.ToUpperInvariant(), size, Title);
        l.AddToClassList("thematic-sm");   // FM's condensed face for headings
        l.style.whiteSpace = WhiteSpace.NoWrap; l.style.flexShrink = 0;
        if (string.IsNullOrEmpty(right)) return l;
        var b = Lbl(r, right, 12, Quiet);
        b.style.marginLeft = StyleKeyword.Auto; b.style.paddingLeft = 12;
        Clip(b);
        return b;
    }

    // The two views of a panel, side by side at the right of its heading: the one shown filled, the other a button
    private static void Views(VisualElement heading, Bit b, IExtras x)
    {
        var g = Row(heading);
        g.style.marginLeft = StyleKeyword.Auto; g.style.height = 22; g.style.flexShrink = 0;
        g.style.backgroundColor = Hex(Olr.Well); g.style.overflow = Overflow.Hidden;
        Radius(g, 6); Border(g, 1, Hex(Olr.Accent, .45f));
        foreach (var v in b.Rows)
        {
            bool on = v[1] == "on";
            var c = Box(g);
            c.style.height = 20; c.style.paddingLeft = 11; c.style.paddingRight = 11; c.style.flexShrink = 0;
            if (on) c.style.backgroundColor = Hex(Olr.Accent, .30f);
            var l = Middle(Lbl(c, v[0], 12.5f, on ? Ink : Body, true), 20); l.style.whiteSpace = WhiteSpace.NoWrap;
            if (!on) x.Click(c, b.Do);
        }
    }

    // ---- the parts --------------------------------------------------------------------------------------------------------------

    private static void Attributes(VisualElement at, List<Attr> all, float height, IExtras x)
    {
        int i = 0;
        foreach (var a in all)
        {
            var r = Row(at);
            r.style.height = height; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.paddingLeft = 4; r.style.paddingRight = 3;
            Radius(r, 4);
            if (a.Key) { r.style.backgroundColor = Hex(Olr.Picked); r.style.borderLeftWidth = 2; r.style.borderLeftColor = Accent; r.style.paddingLeft = 2; }
            else if (i % 2 == 0) r.style.backgroundColor = Stripe;
            i++;
            KeyFindings.Fill(Lbl(r, a.Name, RailFold.On && a.Name.Length > 19 ? 11.5f : 13, Body));      // 16:9: "Judging Player Potential" whole
            var v = Lbl(r, a.Text != "" ? a.Text : Whole(a.Value), 13.5f, double.IsNaN(a.Value) ? Body : Hex(x.Attribute(a.Value)), true);
            v.style.marginLeft = 6; v.style.flexShrink = 0;
        }
    }

    // How well a role suits them: a ring as full as FM's figure for it
    private static void Ringed(VisualElement at, double value, float after)
    {
        float part = Ring(value), r = 7;
        var g = new VisualElement();
        g.style.width = 2 * r; g.style.height = 2 * r; g.style.marginRight = after; g.style.flexShrink = 0;
        g.pickingMode = PickingMode.Ignore;
        Paint(g, (p, box) =>
        {
            p.fillColor = Hex(Olr.Edge);
            p.BeginPath(); p.Arc(box.center, r, 0f, 360f); p.ClosePath(); p.Fill();
            if (part <= 0) return;
            p.fillColor = Hex(Green);
            p.BeginPath();
            if (part < .999f) p.MoveTo(box.center);
            p.Arc(box.center, r, -90f, -90f + 360f * part); p.ClosePath(); p.Fill();
        }, new List<object>());
        at.Add(g);
    }

    private static void Arrow(VisualElement at)
    {
        var g = new VisualElement();
        g.style.width = 9; g.style.height = 6; g.style.marginLeft = 8; g.style.flexShrink = 0;
        g.pickingMode = PickingMode.Ignore;
        Paint(g, (p, box) =>
        {
            p.strokeColor = Hex(Olr.Soft); p.lineWidth = 1.6f;
            p.BeginPath(); p.MoveTo(new Vector2(box.xMin + 1, box.yMin + 1)); p.LineTo(new Vector2(box.center.x, box.yMax - 1)); p.LineTo(new Vector2(box.xMax - 1, box.yMin + 1)); p.Stroke();
        }, new List<object>());
        at.Add(g);
    }

    // At the right of a heading: the role the attributes are looked at for, a button that opens the list of them
    private static void Field(VisualElement heading, Bit b, IExtras x)
    {
        var said = Middle(Lbl(heading, "Role", 12, Quiet), 22); said.style.marginLeft = StyleKeyword.Auto; said.style.marginRight = 8;
        var g = Row(heading);
        g.style.height = 22; g.style.flexShrink = 0; g.style.alignItems = Align.Center; g.style.paddingLeft = 8; g.style.paddingRight = 9;
        g.style.backgroundColor = Hex(Olr.Well);
        Radius(g, 6); Border(g, 1, Hex(Olr.Accent, .45f));
        if (b.For.Value > 0) Ringed(g, b.For.Value, 7);
        Middle(Lbl(g, b.For.Name, 12.5f, Ink, true), 20);
        Arrow(g);
        x.Click(g, b.Do, Hex(Olr.Well));
    }

    // The list of roles over the page: a press on one looks at the attributes for it, a press beside it closes it. x, y: where its corner goes.
    internal const float ListW = 476, RoleH = 26;
    private const float ListPad = 10, ColGap = 12, FootH = 28;
    internal static float ListH(Facts f) => 2 * ListPad + 2 + FootH + RoleH * RoleList(f).Max(c => c.Sum(p => p.Roles.Count + 1));
    internal static VisualElement Choose(VisualElement layer, float left, float top, Facts f, IExtras x, Action<string> pick, Action close)
    {
        var all = new VisualElement { name = "olr-manager-roles" };
        all.style.position = Position.Absolute; all.style.left = 0; all.style.right = 0; all.style.top = 0; all.style.bottom = 0;
        layer.Add(all);
        var beside = new VisualElement();
        beside.style.position = Position.Absolute; beside.style.left = 0; beside.style.right = 0; beside.style.top = 0; beside.style.bottom = 0;
        all.Add(beside);
        x.Press(beside, close);
        var p = new VisualElement();
        p.style.position = Position.Absolute; p.style.left = left; p.style.top = top; p.style.width = ListW; p.style.height = ListH(f);
        p.style.backgroundColor = Hex(Olr.Bar); p.style.paddingLeft = ListPad; p.style.paddingRight = ListPad; p.style.paddingTop = ListPad; p.style.paddingBottom = ListPad;
        Radius(p, 8); Border(p, 1, Hex(Olr.EdgeStrong));
        all.Add(p);
        var (now, job) = (Looked(f), JobOf(f));
        var two = Row(p); two.style.flexGrow = 1; two.style.flexShrink = 1;
        int at = 0;
        foreach (var col in RoleList(f))
        {
            var c = new VisualElement();
            c.pickingMode = PickingMode.Ignore;
            c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
            if (at++ > 0) c.style.marginLeft = ColGap;
            two.Add(c);
            foreach (var (kind, roles) in col)
            {
                var h = Box(c, RoleH); h.style.paddingLeft = 8; Middle(HeadLbl(h, kind.ToUpperInvariant()), RoleH);
                foreach (var r in roles)
                {
                    bool on = r.Name == now?.Name, theirs = r.Name == job?.Name;
                    var l = Row(c);
                    l.style.height = RoleH; l.style.flexShrink = 0; l.style.alignItems = Align.Center; l.style.paddingLeft = 8; l.style.paddingRight = 6;
                    Radius(l, 4);
                    if (on) { l.style.backgroundColor = Hex(Olr.Picked); l.style.borderLeftWidth = 2; l.style.borderLeftColor = Accent; l.style.paddingLeft = 6; }
                    if (r.Value > 0) Ringed(l, r.Value, 8);
                    KeyFindings.Fill(Lbl(l, r.Name, 13, on ? Ink : Body, on));
                    if (theirs) { var t = Lbl(l, f.Own ? "Your job" : "Their job", 11.5f, Quiet); t.style.marginLeft = 6; t.style.flexShrink = 0; }
                    string name = r.Name;
                    x.Click(l, () => pick(name), on ? Hex(Olr.Picked) : null);
                }
            }
        }
        var foot = Box(p, FootH); foot.style.borderTopWidth = 1; foot.style.borderTopColor = Rule; foot.style.paddingLeft = 8; foot.style.paddingTop = 4;
        Middle(Lbl(foot, RolesOf(f).Any(r => r.Value > 0) ? "The fuller the ring, the better the role suits " + (f.Own ? "you" : "them") : "The attributes that count for the role are lit", 12, Quiet), FootH - 5);
        return all;
    }

    private static void Fact(VisualElement at, string what, string value, float height)
    {
        var r = Row(at);
        r.style.minHeight = height; r.style.flexShrink = 0; r.style.alignItems = Align.Center;
        var a = Lbl(r, what, 13, Quiet);
        a.style.width = LabelW; a.style.flexShrink = 0;
        Whole_(Lbl(r, value, 13, Body));   // nine languages take two lines
    }

    // Figures side by side, each under what it is
    private static void Figures(VisualElement at, Bit b)
    {
        var r = Row(at);
        r.style.flexShrink = 0;
        for (int i = 0; i < b.Rows.Count; i++) Figure(r, b.Rows[i][0], b.Rows[i][1], b.Big ? 18 : 13.5f, b.Big ? 28 : 23, b.Shares?[i] ?? 1, i == 0);
    }

    private static VisualElement Figure(VisualElement row, string what, string value, float size, float height, float share, bool first)
    {
        var c = new VisualElement();
        c.pickingMode = PickingMode.Ignore;
        c.style.flexGrow = share; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
        if (!first) c.style.marginLeft = 7;
        row.Add(c);
        var a = Middle(Lbl(c, what, 11.5f, Quiet), 18); Cut(a);
        var v = Middle(Lbl(c, value, size, Ink, true), height); Cut(v);
        return c;
    }

    private static void Cut(TextElement l) { l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis; }

    private static void Pitches(VisualElement at, string with, string without)
    {
        var r = Row(at);
        r.style.flexShrink = 0;
        foreach (var (name, what, col, side) in new[] { (with, "In possession", Accent, 0), (without, "Out of possession", Orange, 1) })
        {
            var c = new VisualElement();
            c.pickingMode = PickingMode.Ignore;
            c.style.flexGrow = 1; c.style.flexShrink = 1; c.style.flexBasis = 0; c.style.minWidth = 0;
            if (side == 1) c.style.marginLeft = Side;
            r.Add(c);
            var p = Box(c, Pitch_);
            p.style.backgroundColor = Hex(Olr.Bar);
            Radius(p, 6); Border(p, 1, Hex(Olr.Text, .10f));
            var men = ManagerPlan.Pitch(name);
            var ink = col;
            Paint(p, (g, box) =>
            {
                g.strokeColor = Hex(Olr.Text, .12f); g.lineWidth = 1;
                g.BeginPath(); g.MoveTo(new Vector2(box.center.x, box.yMin)); g.LineTo(new Vector2(box.center.x, box.yMax)); g.Stroke();
                g.BeginPath(); g.Arc(box.center, 22, 0f, 360f); g.ClosePath(); g.Stroke();
                void Dot(float px, float py, Color k)
                {
                    g.fillColor = k; g.BeginPath(); g.Arc(new Vector2(box.xMin + px * box.width, box.yMin + py * box.height), 6.5f, 0f, 360f); g.ClosePath(); g.Fill();
                }
                if (men.Count == 0) return;
                Dot(.06f, .5f, Hex(Olr.Mute));
                foreach (var (px, py) in men) Dot(px, py, ink);
            }, new List<object>());
            var n = Middle(Lbl(c, name == "" ? "-" : name, 13, Body, true), 24); Cut(n);
            Middle(Lbl(c, what, 11.5f, Quiet), 16);
        }
    }

    // A list that takes the room left, or shows so many rows and scrolls
    private static VisualElement List(VisualElement at, Bit b, float row, int rows)
    {
        if (!b.Fill && (b.Most == 0 || rows <= b.Most)) return at;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        if (b.Fill) { sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.flexBasis = 0; sv.style.minHeight = 0; }
        else { sv.style.height = row * b.Most; sv.style.flexShrink = 0; }
        SlimScroll(sv);
        at.Add(sv);
        return sv.contentContainer;
    }

    // The rows of a list: the first ones now, as many as can be seen, the rest a few at a time once the page is up (150
    // honours made at once were most of a frame of 23 ms, 0.10.22).
    private static void Each(VisualElement at, VisualElement list, int n, int first, IExtras x, Action<int> row)
    {
        if (list == at) first = n;   // it doesn't scroll, and more may follow under it
        for (int i = 0; i < Math.Min(n, first); i++) row(i);
        for (int k = first; k < n; k += 10)
        {
            int from = k, to = Math.Min(n, k + 10);
            x.Later(list, () => { for (int i = from; i < to; i++) row(i); });
        }
    }

    private static VisualElement Line(VisualElement list, int i, float height)
    {
        var r = Row(list);
        r.style.height = height; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.paddingLeft = 6; r.style.paddingRight = 6;
        Radius(r, 4);
        if (i % 2 == 1) r.style.backgroundColor = Stripe;
        return r;
    }

    private static bool None(VisualElement at, Bit b, int n)
    {
        if (n > 0) return false;
        if (b.A != "") Middle(Lbl(at, b.A, 13, Quiet), 26);
        return true;
    }

    private static void Lines(VisualElement at, Bit b)
    {
        if (None(at, b, b.Rows.Count)) return;
        b.Fill = true;
        var list = List(at, b, 27, b.Rows.Count);
        foreach (var t in b.Rows)
        {
            var r = Row(list);
            r.style.minHeight = 27; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.paddingTop = 3; r.style.paddingBottom = 3;
            Bullet(r, Hex(b.Ink));
            Whole_(Lbl(r, t[0], 13, Body));
        }
    }

    // All of a text in the width left, on a second line where it needs one
    private static void Whole_(TextElement l)
    {
        l.style.whiteSpace = WhiteSpace.Normal; l.style.flexGrow = 1; l.style.flexShrink = 1; l.style.flexBasis = 0; l.style.minWidth = 0;
    }

    private static void Bullet(VisualElement r, Color c)
    {
        var d = new VisualElement();
        d.style.width = 6; d.style.height = 6; d.style.marginRight = 9; d.style.flexShrink = 0; d.style.backgroundColor = c;
        d.pickingMode = PickingMode.Ignore;
        Radius(d, 4);
        r.Add(d);
    }

    private static void Jobs(VisualElement at, Bit b, IExtras x)
    {
        if (None(at, b, b.Rows.Count)) return;
        var list = List(at, b, 27, b.Rows.Count);
        Each(at, list, b.Rows.Count, 16, x, i =>
        {
            var j = b.Rows[i];
            var r = Line(list, i, 27);
            var y = Lbl(r, j[0], 13, Soft_); y.style.width = 64; y.style.flexShrink = 0;
            var c = Box(r); c.style.width = 27; c.style.flexDirection = FlexDirection.Row;
            x.Badge(c, FaceSize.Small, b.Tags[i]);
            KeyFindings.Fill(x.Name(r, b.Tags[i], j[1], 13, Body, true));
            var role = Lbl(r, j[2], 13, Soft_); role.style.marginLeft = 10; role.style.flexShrink = 0;
        });
    }

    // A year, what happened, and a figure at the right with what goes with it
    private static void Feats(VisualElement at, Bit b, bool own, IExtras x)
    {
        if (None(at, b, b.Rows.Count)) return;
        float h = own ? 29 : 27;
        var list = List(at, b, h, b.Rows.Count);
        Each(at, list, b.Rows.Count, 16, x, i =>
        {
            var f = b.Rows[i];
            var r = Line(list, i, h);
            var y = Lbl(r, f[0], 13, Soft_); y.style.width = 66; y.style.flexShrink = 0;
            // a milestone can be a whole sentence: it takes two lines, and the row grows with it
            r.style.height = StyleKeyword.Auto; r.style.minHeight = h; r.style.paddingTop = 3; r.style.paddingBottom = 3;
            var what = Lbl(r, f[1], 13, Body);
            Whole_(what);
            if (f[3] != "") { var t = Lbl(r, f[3], 13, Hex(Olr.Gold)); t.style.marginLeft = 10; t.style.flexShrink = 0; }
            if (f[2] != "") { var v = Lbl(r, f[2], 13, Soft_); v.style.marginLeft = 10; v.style.flexShrink = 0; }
        });
    }

    private static void Ties(VisualElement at, Bit b, IExtras x)
    {
        if (None(at, b, b.Rows.Count)) return;
        var list = List(at, b, 29, b.Rows.Count);
        Each(at, list, b.Rows.Count, 12, x, i =>
        {
            var r = Line(list, i, 29);
            x.Badge(r, FaceSize.Small, b.Tags[i]);
            KeyFindings.Fill(x.Name(r, b.Tags[i], b.Rows[i][0], 13, Body, true));
            var t = Lbl(r, b.Rows[i][1], 13, Soft_); t.style.marginLeft = 10; t.style.flexShrink = 0;
        });
    }

    private static void Known(VisualElement at, Bit b, IExtras x)
    {
        if (None(at, b, b.Tags.Count)) return;
        var list = List(at, b, 33, b.Tags.Count);
        Each(at, list, b.Tags.Count, 8, x, i =>
        {
            var r = Row(list);
            r.style.height = 33; r.style.flexShrink = 0; r.style.alignItems = Align.Center; r.style.borderBottomWidth = 1; r.style.borderBottomColor = Hair;
            Bullet(r, Hex(Green));
            x.Known(r, b.Tags[i]);
        });
    }

    private static void Ladder(VisualElement at, Bit b)
    {
        var n = Middle(Lbl(at, b.A, 13, Ink, true), 22); Cut(n);
        if (b.Most >= 0)
        {
            var r = Row(at);
            r.style.flexShrink = 0; r.style.marginTop = 7; r.style.marginBottom = 7;
            for (int i = 0; i < Badges; i++)
            {
                var s = new VisualElement();
                s.style.height = 7; s.style.flexGrow = 1; s.style.flexShrink = 1; s.style.flexBasis = 0; if (i > 0) s.style.marginLeft = 4;
                s.style.backgroundColor = i < b.Most ? Accent : Hex(Olr.Rule);
                Radius(s, 2);
                r.Add(s);
            }
        }
        if (b.B != "") { var t = Middle(Lbl(at, b.B, 12, Soft_), 20); Cut(t); }
    }

    private static void Story(VisualElement at, Bit b)
    {
        var list = List(at, b, 20, 1);
        var l = Lbl(list, b.A, 13, Hex(Olr.Second));
        l.style.whiteSpace = WhiteSpace.Normal;
    }

    // ---- the header ------------------------------------------------------------------------------------------------------------

    internal const float BoxH = 158, Portrait = 148, Edges = 14;   // from the page's own left edge: beside the page list that is not the screen's

    internal sealed class HeadFacts
    {
        public string Name = "", Role = "", Nation = "", Born = "", Reputation = "", Caps = "";
        public object Club;
        public string League = "", Place = "", Points = "", Diff = "", Played = "";
        public bool Career, CanSwitch;
        public Action Switch;
        public float ActionsX, ActionsY, ActionsW = 112;   // where FM's own Actions button goes, in the first box
    }

    // The four boxes over the club's colour. x: where each starts and how wide it is, in the layer.
    internal static void Header(VisualElement layer, (float X, float W)[] x, float top, Facts f, HeadFacts h, IExtras ex)
    {
        layer.Clear();
        Who(HeadBox(layer, x[0], top), x[0], top, f, h, ex);
        JobBox(HeadBox(layer, x[1], top), f, h, ex);
        RecordBox(HeadBox(layer, x[2], top), f, h, ex);
        NowBox(HeadBox(layer, x[3], top), f, h);
    }

    private static VisualElement HeadBox(VisualElement layer, (float X, float W) at, float top)
    {
        var b = new VisualElement { name = "olr-manager-box" };
        var s = b.style;
        s.position = Position.Absolute; s.left = at.X; s.width = at.W; s.top = top; s.height = BoxH;
        s.backgroundColor = Hex(Olr.Deep, .36f);
        s.paddingLeft = 18; s.paddingRight = 18; s.paddingTop = 9; s.paddingBottom = 9;
        s.overflow = Overflow.Hidden;
        b.pickingMode = PickingMode.Ignore;
        Radius(b, 8); Border(b, 1, Hex(Olr.Text, .17f));
        layer.Add(b);
        return b;
    }

    private static VisualElement Second(VisualElement box, float top, float gap)
    {
        var r = Row(box);
        r.pickingMode = PickingMode.Ignore;
        r.style.marginTop = top; r.style.paddingTop = gap; r.style.borderTopWidth = 1; r.style.borderTopColor = Hex(Olr.Text, .14f); r.style.flexShrink = 0;
        return r;
    }

    private static Color HeadLabel => Hex(Olr.Soft);

    private static VisualElement Fig(VisualElement row, string what, string value, float size, float height, float share, bool first)
    {
        var c = Figure(row, what, value, size, height, share, first);
        c.hierarchy[0].style.color = HeadLabel;
        return c;
    }

    private static void Who(VisualElement b, (float X, float W) at, float top, Facts f, HeadFacts h, IExtras ex)
    {
        var n = Middle(Lbl(b, h.Name, NameFit(h.Name, at.W - 38), Ink), 32); n.AddToClassList("thematic-sm"); Cut(n);
        var role = Middle(Lbl(b, h.Role, 14, Hex(0xC77DFF)), 22); Cut(role);
        var r = Row(b);
        r.style.height = 23; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        ex.Flag(r);
        void T(string s, Color c) { if (s != "") { var l = Lbl(r, s, 13.5f, c); l.style.marginRight = 9; l.style.whiteSpace = WhiteSpace.NoWrap; } }
        T(h.Nation, Body);
        double age = f.Num("Age");
        T(age > 0 ? Whole(age) + " years old" : "", Body);
        T(h.Born == "" ? "" : "(" + h.Born + ")", Soft_);
        var two = Second(b, 9, 9);
        two.style.height = 48; two.style.alignItems = Align.Center;
        h.ActionsX = at.X + 19; h.ActionsY = top + 1 + 9 + 32 + 22 + 23 + 9 + 1 + 9;
        var room = Box(two); room.style.width = h.ActionsW + 20;   // FM's own Actions button stands here
        Fig(two, "Reputation", h.Reputation, 13.5f, 21, 1, true);
        if (!f.Own) Fig(two, "Caps", h.Caps == "" ? "None" : Capped(h.Caps), 13.5f, 21, 1.4f, false);
    }

    // The name as large as its box takes, in FM's condensed face (its letters are about 0.46 of the size wide).
    internal static float NameFit(string name, float width) => Math.Max(16, Math.Min(25, width / Math.Max(1, (name ?? "").Length) / .5f));

    private static void JobBox(VisualElement b, Facts f, HeadFacts h, IExtras ex)
    {
        Heading(b, "Job and contract", "", 13.5f, 20, 0).style.color = Hex(Olr.Second);
        string team = f.Team, c = f.Contract;
        var r = Row(b);
        r.style.height = 50; r.style.marginTop = 6; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        r.pickingMode = PickingMode.Ignore;
        if (team == "")
        {
            Middle(Lbl(r, f.Settled ? "Without a club" : "", 17, Ink, true), 26);
        }
        else
        {
            var badge = Box(r); badge.style.width = 57; badge.style.height = 44; badge.style.flexDirection = FlexDirection.Row; badge.style.alignItems = Align.Center;
            ex.Badge(badge, FaceSize.Large, h.Club);
            var t = new VisualElement();
            t.style.flexGrow = 1; t.style.flexShrink = 1; t.style.flexBasis = 0; t.style.minWidth = 0;
            t.pickingMode = PickingMode.Ignore;
            r.Add(t);
            var name = ex.Name(t, h.Club, team, 17, Ink, true); Middle(name, 26); Cut(name);
            double days = f.Nation ? double.NaN : f.Num("CurrentClubDaysInCharge");
            string job = f.Text(c + "PrimaryJob.DisplayValue"), since = f.JobFrom.Year > 0 ? Since(job, f.JobFrom, f.Today) : Since(job, days, f.Today);
            var s = Middle(Lbl(t, since, 13, Hex(Olr.Second)), 20); Cut(s);
        }
        var two = Second(b, 7, 7);
        Fig(two, "Wage", V(f, c + "Wage.DisplayValue"), 14.5f, 24, .95f, true);
        Fig(two, "Contract ends", V(f, c + "EndDateShortText"), 14.5f, 24, .9f, false);
        Fig(two, "Time left", V(f, c + "ContractTimeRemainingDecription"), 14.5f, 24, 1.5f, false);
        Fig(two, "Clubs managed", Whole(f.Num("NumberOfClubsManaged")), 14.5f, 24, .95f, false);
    }

    private static void RecordBox(VisualElement b, Facts f, HeadFacts h, IExtras ex)
    {
        var rec = RecordOf(f, h.Career);
        string here = f.Team == "" ? "" : (f.Nation ? "with " : "at ") + f.Team;
        var l = Heading(b, "Record", h.Career ? "Whole career" : here, 13.5f, 20, 0);
        l.style.color = HeadLabel;
        if (h.CanSwitch)
        {
            // the other record, one click away
            var o = Lbl(l.hierarchy.parent, h.Career ? here : "Whole career", 12, Accent);
            o.style.marginLeft = 14; o.style.whiteSpace = WhiteSpace.NoWrap; Clip(o);
            ex.Click(o, h.Switch);
        }
        float[] share = { .8f, 1.35f, .8f, 1.25f };
        var one = Row(b);
        one.pickingMode = PickingMode.Ignore; one.style.marginTop = 6; one.style.flexShrink = 0;
        Fig(one, "Games", rec.Games, 18, 28, share[0], true);
        var w = Fig(one, "Won, drawn, lost", "", 12, 17, share[1], false);
        w.hierarchy[1].RemoveFromHierarchy();
        var n = Row(w);
        n.style.justifyContent = Justify.SpaceBetween; n.style.height = 17; n.style.flexShrink = 0;
        foreach (var (v, c) in new[] { (rec.Win, Win), (rec.Draw, ManagerPlan.Draw), (rec.Loss, Loss) }) Middle(Lbl(n, v, 12.5f, Hex(c), true), 17);
        var bar = Row(w);
        bar.style.height = 8; bar.style.marginTop = 2; bar.style.flexShrink = 0;
        int k = 0;
        foreach (var (v, c) in new[] { (rec.W, Olr.Good), (rec.D, Olr.Mute), (rec.L, Olr.Bad) })
        {
            if (v <= 0) continue;
            var s = new VisualElement();
            s.style.flexGrow = (float)v; s.style.flexShrink = 1; s.style.flexBasis = 0; s.style.backgroundColor = Hex(c);
            if (k++ > 0) s.style.marginLeft = 2;
            Radius(s, 2);
            bar.Add(s);
        }
        Fig(one, "Win rate", rec.Rate, 18, 28, share[2], false);
        var g = rec.PerGame != "" ? Fig(one, "Points a game", rec.PerGame, 18, 28, share[3], false) : Fig(one, "Goals a game", rec.For, 18, 28, share[3], false);
        if (rec.For != "-")
        {
            var first = g.hierarchy[1]; first.RemoveFromHierarchy();
            var line = Row(g); line.style.height = 28; line.style.alignItems = Align.Center; line.style.flexShrink = 0;
            line.Add(first); first.style.flexShrink = 0;
            var to = Lbl(line, "to", 12, HeadLabel); to.style.marginLeft = 6; to.style.marginRight = 6;
            Middle(Lbl(line, rec.Against, 18, Ink, true), 28);
        }
        var two = Second(b, 6, 6);
        bool club = h.Career || !f.Nation;
        Fig(two, club ? "League titles" : "Trophies", club ? rec.Titles : rec.Cups, 18, 28, share[0], true);
        Fig(two, club ? "Cups" : "", club ? rec.Cups : "", 18, 28, share[1], false);
        Fig(two, club ? "Promoted" : "", rec.Up, 18, 28, share[2], false);
        Fig(two, club ? "Relegated" : "", rec.Down, 18, 28, share[3], false);
    }

    private static void NowBox(VisualElement b, Facts f, HeadFacts h)
    {
        Heading(b, f.Team == "" ? "The club now" : f.Team + " now", h.League, 13.5f, 20, 0).style.color = h.League == "" ? Hex(Olr.Second) : HeadLabel;
        var one = Row(b);
        one.pickingMode = PickingMode.Ignore; one.style.marginTop = 6; one.style.flexShrink = 0;
        Fig(one, "Position", h.Place, 18, 28, 1, true);
        Fig(one, "Points", h.Points, 18, 28, 1, false);
        Fig(one, "Goal difference", h.Diff, 18, 28, 1, false);
        var two = Second(b, 6, 6);
        var form = Fig(two, "Last five", "", 12, 28, 2, true);
        form.hierarchy[1].RemoveFromHierarchy();
        var r = Row(form);
        r.style.height = 28; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        foreach (char c in f.Form)
        {
            var t = Lbl(r, c.ToString(), 11, Hex(Olr.Deep), true);
            t.style.width = 24; t.style.height = 22; t.style.marginRight = 4; t.style.flexShrink = 0; t.style.unityTextAlign = TextAnchor.MiddleCenter;
            t.style.backgroundColor = Hex(c == 'W' ? Olr.Good : c == 'D' ? Olr.Mute : Olr.Bad);
            Radius(t, 4);
        }
        Fig(two, "Played", h.Played, 18, 28, 1, false);
    }
}
