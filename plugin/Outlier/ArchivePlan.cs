using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

namespace Outlier;

// What the archive of messages shows (ArchivePage reads, MessageBook keeps): the list of what was kept over FM's own list, the message over FM's own message, as in the drawing the owner
// agreed to on 2 Jan 2027 ("Build it as drawn"). And the two small parts that stand in FM's inbox: the switch in the list's title row, and the button in the sender's header. No FM types.
internal sealed class ArchiveFacts
{
    public MessageBook Book; public List<KeptMessage> Show = new();
    public bool Mine; public int Kind = -1; public string Season = "", Find = "", Menu = "";      // Menu: "kind", "season": that list is open
    public bool Typing;                         // the field lies over the box, and has its own words
    public KeptMessage Sel; public List<Named> Parts = new(); public Named From = new(); public Dots Pic; public bool NoPic;      // Parts: the paragraphs, with the links that lead where they say
    public bool Live; public string Said = "";      // Live: the message on the right is FM's own, and only the list is ours. Said: what went otherwise than was pressed for
    public List<(Named Who, bool Player)> People = new();      // those the text names whom FM still knows
    public bool? InFm; public bool Opening, Sure; public int Turn; public float To;      // InFm: FM's inbox still has it; null: not known yet
    public (float X, float Y, float W, float H) List, Card;      // where FM's two cards stand in the page
}

internal enum ArchiveAt { No, Can, Must, Working, Done, Failed }      // FM's open message: not to be archived here, can be, must be answered first, its picture is being taken, archived, could not be

internal static class ArchivePlan
{
    internal const float MinW = 700, MinH = 420, MinList = 300, MinCard = 380;
    internal const float Unit = 26, Row = 3 * Unit, SwitchH = 28, ButtonH = 30;
    private const float Pad = 14, HeadH_ = 66, Foot = 58, Strip = 44, Chip = 34, FieldY = 78, FieldH = 31, ListY = FieldY + FieldH + 9, Body = 16;
    private const uint Mark_ = Olr.Accent;

    // ---- in FM's inbox ----------------------------------------------------------------------------------------------------------------------------------------------

    internal static float SwitchW => Inbox + Archive + 2;
    private static float Inbox => Wide("Inbox", 13) + 22; private static float Archive => Wide("Archive", 13) + 22 + 20;
    // Where the switch goes in FM's list: its left edge and its middle. Null: no room for it. Title: where it ends, and its middle; tabs: where they end; buttons: where they begin, and their middle
    internal static (float X, float Y)? SwitchAt((float X, float W) card, (float Right, float Y)? title, float? tabs, (float Left, float Y)? buttons)
    {
        if (card.W < MinList) return null; float x = card.X + card.W - Pad - 1 - SwitchW;
        if (title is { } t) return x >= t.Right + 4 ? (x, t.Y) : null;
        return tabs is { } end && buttons is { } b && b.Left - 8 - SwitchW >= end + 8 ? (b.Left - 8 - SwitchW, b.Y) : null;
    }
    internal static Bx Switch(bool archive) { var page = new Bx { W = SwitchW, H = SwitchH }; Switch(page, 0, 0, archive); return page; }
    private static void Switch(Bx page, float x, float y, bool archive)
    {
        var t = page.Add(new Bx { Key = "switch", X = x, Y = y, W = SwitchW, H = SwitchH, Fill = Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Clip = true });
        void One(float at, float w, string s, bool on, string act, bool box)
        {
            var b = t.Add(new Bx { X = at, W = w, H = SwitchH - 2, Fill = on ? Olr.Action : Olr.Bar, Do = on ? null : act, Lit = !on, Hot = Olr.Rule });
            if (box) Box_(b, 10, 6, on ? White : Soft, 14);
            b.Add(new Bx { X = box ? 30 : 0, W = box ? w - 30 : w, H = SwitchH - 2, Text = s, Size = 13, Ink = on ? White : Soft, Align = (sbyte)(box ? -1 : 0) });
        }
        One(0, Inbox, "Inbox", !archive, "inbox", false); One(Inbox, Archive, "Archive", archive, "archive", true);
    }

    internal static (string Words, bool Press, string Tip) Says(ArchiveAt at) => at switch
    {
        ArchiveAt.Can => ("Archive", true, "Keeps it with its cards and takes it out of the inbox"),
        ArchiveAt.Must => ("Archive", false, "Answer it first: FM is waiting for your decision"),
        ArchiveAt.Working => ("Archiving...", false, null),
        ArchiveAt.Done => ("Back to inbox", true, "It is in the archive. This shows it in the inbox again"),
        ArchiveAt.Failed => ("Not archived", true, "It could not be kept. Press to try again"),
        _ => ("", false, null),
    };
    internal static float ButtonW(ArchiveAt at) => Wide(Says(at).Words, 14) + 46;
    internal static Bx Button(ArchiveAt at)
    {
        var (s, can, tip) = Says(at); float w = ButtonW(at); var page = new Bx { W = w, H = ButtonH }; if (s == "") return page;
        var b = page.Add(new Bx { Key = "archive", W = w, H = ButtonH, Fill = Olr.Bar, FillA = can ? 1 : 0.6f, Edge = can ? Olr.ActionEdge : Olr.Rule, Round = 4, Do = can ? "press" : null, Lit = can, Hot = Olr.Rule });
        if (tip != null) { b.TipTitle = tip; b.Tip = new(); }
        uint ink = can ? Txt : Mute; Box_(b, 11, 7, ink, 15); b.Add(new Bx { X = 33, W = w - 37, H = ButtonH - 2, Text = s, Size = 14, Ink = ink }); return page;
    }

    // ---- the archive ------------------------------------------------------------------------------------------------------------------------------------------------

    // The list's rows, in units: a month takes one, a message three. (The list that is made as it is scrolled has rows of one height.)
    internal static List<(string Month, KeptMessage M)> Units(List<KeptMessage> l)
    {
        var o = new List<(string, KeptMessage)>(l.Count * 3 + 12); string was = null;
        foreach (var m in l) { string s = MessageRule.Month(m.Day); if (s != was) o.Add((was = s, null)); o.Add((null, m)); o.Add(default); o.Add(default); }
        return o;
    }
    // Where the list is to be scrolled to for one of its messages to be in sight
    internal static float At(List<KeptMessage> l, KeptMessage m, float high) { int i = Units(l).FindIndex(u => u.M == m); return i < 0 ? 0 : Math.Max(0, i * Unit - Math.Max(0, (high - Row) / 2)); }
    internal static float ListHigh(ArchiveFacts f) => f.List.H - 2 - ListY - (Below(f) ? Strip + 6 : 8);
    private static bool Below(ArchiveFacts f) => f.Live && f.Sel != null;      // what can be done with it stands under the list then: the rest is FM's
    // The box the words to look for are written in, in the page's units
    internal static (float X, float Y, float W, float H) Field(ArchiveFacts f) => (f.List.X + 1 + Pad + 28, f.List.Y + 1 + FieldY + 1, f.List.W - 2 - 2 * Pad - 60, FieldH - 2);

    internal static Bx Build(ArchiveFacts f, float w, float h)
    {
        var page = new Bx { W = w, H = h, Pick = f.Sel != null ? "msg:" + f.Sel.Key : "" };
        float lw = f.List.W - 2, x = f.List.X, y = f.List.Y;
        var t = page.Add(new Bx { Key = "list", X = x, Y = y, W = f.List.W, H = f.List.H, Fill = Tile, Edge = Edge, Round = 8, Solid = true });
        string n = N(f.Book?.Count ?? 0); float tw = Wide("MESSAGES KEPT", 16) * 0.74f;
        t.Add(new Bx { X = Pad, Y = 10, W = tw, H = 23, Text = "MESSAGES KEPT", Size = 16, Ink = White, Bold = true, Narrow = true });
        if (Pad + tw + 6 + Wide(n, 12, true) + 14 < lw - SwitchW - Pad) Pill(t, Pad + tw + 2, 21, Wide(n, 12, true) + 12, 18, n, Olr.Action, 12);
        Switch(page, x + f.List.W - Pad - SwitchW, y + 8, true);
        Choices(t, f, lw);
        var box = t.Add(new Bx { X = Pad, Y = FieldY, W = lw - 2 * Pad, H = FieldH, Edge = f.Typing ? Olr.MainEdge : Olr.ActionEdge, Round = 4, Do = f.Typing ? null : "find", Lit = !f.Typing });
        Glass(box, 10, 8);
        if (!f.Typing) box.Add(new Bx { X = 31, W = lw - 2 * Pad - 64, H = FieldH - 2, Text = f.Find != "" ? f.Find : "Search sender, title or text", Size = 14, Ink = f.Find != "" ? White : Mute });
        if (f.Find != "") { var c = box.Add(new Bx { X = lw - 2 * Pad - 30, Y = 1, W = 27, H = FieldH - 4, Round = 4, Do = "clear", Lit = true }); Cross(c, 9, 9); }
        Rows(page, f, lw);
        if (!f.Live) Message(page, f); else if (Below(f)) Live(page, f);
        if (f.Menu != "") Menu(page, f, w, h);
        return page;
    }

    private static (float X, float W)[] Places(ArchiveFacts f, float lw, out string[] words)
    {
        words = new[] { "All", $"Archived by you ({N(f.Book?.Mine ?? 0)})", f.Kind >= 0 ? MessageRule.Kind(f.Kind) : "Any kind", f.Season != "" ? f.Season : "All seasons" };
        float[] w = Of(words); float room = lw - 2 * Pad - 18; if (w.Sum() > room) { words[1] = $"By you ({N(f.Book?.Mine ?? 0)})"; w = Of(words); }
        if (w.Sum() > room) { float left = (room - w[0] - w[1]) / 2; if (w[3] < left) w[2] = room - w[0] - w[1] - w[3]; else if (w[2] < left) w[3] = room - w[0] - w[1] - w[2]; else w[2] = w[3] = left; }
        var o = new (float, float)[4]; float x = Pad; for (int i = 0; i < 4; i++) { o[i] = (x, w[i]); x += w[i] + 6; } return o;
        static float[] Of(string[] s) => s.Select((q, i) => Wide(q, 13) + (i < 2 ? 18 : 34)).ToArray();
    }
    private static void Choices(Bx t, ArchiveFacts f, float lw)
    {
        var at = Places(f, lw, out var words);
        for (int i = 0; i < 4; i++)
        {
            bool on = i == 0 ? !f.Mine : i == 1 ? f.Mine : i == 2 ? f.Kind >= 0 : f.Season != "", drop = i > 1; float w = at[i].W;
            var b = t.Add(new Bx { X = at[i].X, Y = 43, W = w, H = 28, Fill = on && !drop ? Olr.Action : Olr.Bar, Edge = Olr.ActionEdge, Round = 4, Do = i == 0 ? "all" : i == 1 ? "mine" : i == 2 ? "menu:kind" : "menu:season", Lit = true, Hot = Olr.Rule });
            b.Add(new Bx { X = drop ? 9 : 0, W = drop ? w - 27 : w - 2, H = 26, Text = words[i], Size = 13, Ink = on ? White : Txt, Align = (sbyte)(drop ? -1 : 0) });
            if (drop) b.Add(new Bx { X = w - 19, Y = 10, W = 9, H = 6, Draw = p => p.Area(new float[] { 0, 0, 9, 0, 4.5f, 6 }, Soft, 1) });
        }
    }

    private static void Rows(Bx page, ArchiveFacts f, float lw)
    {
        float h = ListHigh(f); var t = page.Add(new Bx { Key = "rows", X = f.List.X + 7, Y = f.List.Y + 1 + ListY, W = lw - 12, H = h });
        if (f.Show.Count == 0)
        {
            string s = f.Book == null ? "Reading what has been kept..." : f.Book.Count == 0 ? "Nothing kept yet. Messages are kept here as they come, from now on." : f.Mine && f.Book.Mine == 0 ? "You haven't archived a message yet. The button is at the top of each message." : "No message fits what you chose.";
            FeedbackPlan.Para(t, 12, 14, lw - 40, 80, s, 14, Soft); return;
        }
        var l = Units(f.Show); ulong holds = (ulong)f.Book.Version; float w = lw - 22; foreach (var m in f.Show) holds = holds * 1000003 + (ulong)(uint)m.Order * 2 + (m.Mine ? 1u : 0);
        t.Add(new Bx { W = lw - 12, H = h, Scrolls = true, Sig = $"kept {f.Mine} {f.Kind} {f.Season} {f.Find}", Rows = l.Count, RowH = Unit, Holds = holds, To = f.To, Turn = f.Turn, Row = i => One(l[i], i, w) });
    }
    private static Bx One((string Month, KeptMessage M) u, int i, float w)
    {
        float y = i * Unit;
        if (u.Month != null) { var g = new Bx { Y = y, W = w, H = Unit, Fill = Olr.Lifted }; T(g, 12, 4, w - 20, u.Month, 13, Before, true); return g; }
        if (u.M is not { } m) return new Bx { Y = y, W = 1, H = 1 };
        var r = new Bx { Y = y, W = w, H = Row, Do = "msg:" + m.Key, Pick = "msg:" + m.Key, Lit = true }; float right = w - 9;
        if (m.Tags.FirstOrDefault(t => MessageRule.Kind(t) != "", -1) is >= 0 and var tag)
        {
            var (name, ink) = MessageRule.Kinds[tag]; float tw = Wide(name, 12) + 14; right -= tw;
            var b = r.Add(new Bx { X = right, Y = 11, W = tw, H = 21, Fill = ink, FillA = 0.22f, Edge = ink, Round = 4 }); b.Add(new Bx { W = tw - 2, H = 19, Text = name, Size = 12, Align = 0 }); right -= 8;
        }
        if (m.Mine) { right -= 17; Box_(r, right, 13, Mark_, 16); right -= 8; }
        T(r, 16, 11, right - 16, m.From, 13, Soft);
        string day = MessageRule.Short(m.Day); float dw = Wide(day, 13) + 2; T(r, w - 9 - dw, 46, dw, day, 13, Soft, false, 1);
        T(r, 16, 42, w - 9 - dw - 10 - 16, m.Title, 16); Hair(r, 0, Row - 1, w, 0.2f); return r;
    }

    private static void Message(Bx page, ArchiveFacts f)
    {
        float x = f.Card.X, y = f.Card.Y, w = f.Card.W, h = f.Card.H, iw = w - 2; var m = f.Sel;
        var t = page.Add(new Bx { Key = "card", X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8, Solid = true });
        if (m == null) { if (f.Book is { Count: > 0 }) T(t, 0, h / 2 - 12, iw, "Choose a message on the left", 15, Mute, false, 0); return; }
        t.Add(new Bx { W = iw, H = HeadH_ - 1, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { Y = 12, W = iw, H = HeadH_ - 13, Fill = Olr.Bar }); t.Add(new Bx { Y = HeadH_ - 1, W = iw, H = 1, Fill = Line, FillA = 0.5f });
        float tx = 18; if (f.From.Ref != null) { t.Add(new Bx { X = 14, Y = 9, W = 48, H = 48, Face = f.From }); tx = 74; }
        string when = MessageRule.Long(m); float ww = Wide(when, 14) + 4; T(t, iw - 16 - ww, 22, ww, when, 14, Soft, false, 1);
        float room = iw - 16 - ww - 16 - tx; T(t, tx, 10, room, m.From, 14, Soft); T(t, tx, 31, room, m.Title, 18, White, true);

        float high = h - 2 - HeadH_ - Foot, bw = Math.Min(iw - 2 * 22 - 12, 1180), at = 18; var b = page.Add(new Bx { Key = "text", X = x + 1, Y = y + 1 + HeadH_, W = iw, H = high });
        var s = b.Add(new Bx { W = iw, H = high, Scrolls = true, Sig = "text " + m.Key }); float line = (float)Math.Round(Body * 1.42f);
        foreach (var p in f.Parts)
        {
            int n = FeedbackPlan.Lines(p.Name, Body, bw * 0.97f); float ph = n * line;
            s.Add(new Bx { X = 22, Y = at, W = bw, H = ph, Text = p.Name, Size = Body, Wrap = true, Link = p.Raw.IndexOf('\x02') >= 0 ? p : null }); at += ph + 15;
        }
        if (f.Parts.Count == 0) { T(s, 22, at, bw, "This message had no words of its own.", Body, Mute); at += 40; }
        if (f.People.Count > 0) at = People(s, f, at, iw - 44);
        if (f.Pic is { } d && d.W > 0)
        {
            float pw = Math.Min(m.PicW > 50 ? m.PicW : d.W / 1.5f, iw - 2 * 10 - 12), ph = pw * d.H / d.W; at += 6; Hair(s, 10, at, iw - 32, 0.25f); at += 12;
            s.Add(new Bx { X = 10, Y = at, W = pw, H = ph, Pic = d }); at += ph + 16;
        }
        else if (m.Pic != "" && f.NoPic) { Hair(s, 10, at, iw - 32, 0.25f); T(s, 22, at + 12, bw, "The picture of its cards is missing from Outlier's folder.", 14, Mute); at += 46; }
        s.Kids.Add(new Bx { Y = at, W = 1, H = 1 });
        Under(page, f, m, x, y + h - Foot - 1, iw);
    }

    // Who is named in it: each opens by itself, and a player has FM's card under the icon, as beside any name of Outlier's
    private static float People(Bx s, ArchiveFacts f, float at, float room)
    {
        T(s, 22, at, room, "In this message", 13, Before, true); at += 24; float x = 22;
        for (int i = 0; i < f.People.Count; i++)
        {
            var (n, player) = f.People[i]; float tw = Wide(n.Name, 14) * 1.05f + 8, lead = player ? 62 : 38, w = Math.Min(room, lead + tw + 12); if (x > 22 && x + w > 22 + room) { x = 22; at += Chip + 8; }
            var c = s.Add(new Bx { X = x, Y = at, W = w, H = Chip, Fill = Olr.Lifted, Edge = Olr.ActionEdge, Round = 4, Do = "who:" + i.ToString(Inv), Lit = true, Hot = Olr.Rule });
            c.Add(new Bx { X = 5, Y = 3, W = 26, H = 26, Face = n }); if (player) c.Add(new Bx { X = 37, Y = 5, W = 20, H = 22, Icon = n }); c.Add(new Bx { X = lead, W = w - lead - 8, H = Chip - 2, Text = n.Name, Size = 14, Ink = White }); x += w + 8;
        }
        return at + Chip + 16;
    }

    // Under the list, while FM's own message stands beside it
    private static void Live(Bx page, ArchiveFacts f)
    {
        float w = f.List.W - 2, y = f.List.Y + f.List.H - Strip - 1; var t = page.Add(new Bx { Key = "live", X = f.List.X + 1, Y = y, W = w, H = Strip }); Hair(t, 0, 0, w, 0.25f);
        float bw = Wide("Delete for good?", 13) + 24; if (!f.Opening) { var b = t.Add(new Bx { X = w - Pad - bw, Y = 8, W = bw, H = 28, Fill = f.Sure ? Olr.Harm : Olr.Lifted, Edge = Olr.ActionEdge, Round = 4, Do = f.Sure ? "gone" : "delete", Lit = true, Hot = f.Sure ? Olr.Bad : Olr.Rule, TipTitle = f.Sure ? "Press again and its text and picture are gone" : "Takes it out of the archive. FM keeps its own", Tip = new() }); b.Add(new Bx { W = bw - 2, H = 26, Text = f.Sure ? "Delete for good?" : "Delete", Size = 13, Ink = White, Align = 0 }); }
        float tx = Pad; if (f.Sel.Mine) { Box_(t, Pad, 14, Mark_, 16); tx += 24; } T(t, tx, 13, w - Pad - bw - 10 - tx, f.Opening ? "Opening FM's message..." : "FM still has this one", 13, Soft);
    }

    // What the message still can do, in words, and the two buttons
    internal static string Can(ArchiveFacts f)
    {
        if (f.Said != "") return f.Said; string s = f.Sel.Mine ? "Archived by you." : "Kept as text by itself."; if (f.InFm == false) s += " FM no longer has it."; if (f.Pic != null) s += " The cards are a picture from that day.";
        return s + (f.Parts.Exists(p => p.Raw.IndexOf('\x02') >= 0) ? " Names in the text still open." : "");
    }
    private static void Under(Bx page, ArchiveFacts f, KeptMessage m, float x, float y, float iw)
    {
        var t = page.Add(new Bx { Key = "under", X = x + 1, Y = y, W = iw, H = Foot }); t.Add(new Bx { W = iw, H = Foot, Fill = Olr.Bar, Round = Olr.InPanel }); t.Add(new Bx { W = iw, H = 12, Fill = Olr.Bar }); Hair(t, 0, 0, iw, 0.25f);
        float right = iw - 16;
        void One(string s, string act, string tip, bool harm = false)
        {
            float w = Wide(s, 14) + 26; right -= w; bool can = act != null;
            var b = t.Add(new Bx { X = right, Y = 13, W = w, H = 32, Fill = harm ? Olr.Harm : Olr.Lifted, FillA = can ? 1 : 0.5f, Edge = can ? Olr.ActionEdge : Olr.Rule, Round = 4, Do = act, Lit = can, Hot = harm ? Olr.Bad : Olr.Rule });
            if (tip != null) { b.TipTitle = tip; b.Tip = new(); }
            b.Add(new Bx { W = w - 2, H = 30, Text = s, Size = 14, Ink = can ? White : Mute, Align = 0 }); right -= 10;
        }
        One(f.Sure ? "Delete for good?" : "Delete from archive", f.Sure ? "gone" : "delete", f.Sure ? "Press again and its text and picture are gone" : null, f.Sure);
        One(f.Opening ? "Opening..." : "Open in FM", f.InFm == true && !f.Opening ? "open" : null, f.InFm == false ? "FM no longer has this message. What you see here is what was kept of it" : f.Opening ? null : "Opens FM's own message, with its buttons");
        float tx = 22; if (m.Mine) { Box_(t, 22, 20, Mark_, 18); tx = 50; }
        FeedbackPlan.Para(t, tx, 8, right - tx - 8, Foot - 14, Can(f), 14, Before, mid: true);
    }

    // ---- the open list of kinds or seasons --------------------------------------------------------------------------------------------------------------------------

    private static void Menu(Bx page, ArchiveFacts f, float w, float h)
    {
        bool kind = f.Menu == "kind"; var at = Places(f, f.List.W - 2, out _)[kind ? 2 : 3]; const float rh = 28;
        var rows = new List<(string Words, string Count, string Act, bool On)>();
        if (kind) { rows.Add(("Any kind", "", "kind:-1", f.Kind < 0)); foreach (var (tag, n) in MessageRule.KindsOf(f.Book)) rows.Add((MessageRule.Kind(tag), N(n), "kind:" + tag.ToString(Inv), f.Kind == tag)); }
        else { rows.Add(("All seasons", "", "season:", f.Season == "")); foreach (var (s, n) in MessageRule.Seasons(f.Book)) rows.Add((s, N(n), "season:" + s, f.Season == s)); }
        float mw = Math.Max(at.W, rows.Max(r => Wide(r.Words, 13) + Wide(r.Count, 12)) + 56), y = f.List.Y + 1 + 43 + 30, full = rows.Count * rh, mh = Math.Min(full, h - y - 20); float x = Math.Min(f.List.X + 1 + at.X, w - mw - 8);
        var back = page.Add(new Bx { Key = "menu", W = w, H = h, Do = "shut" });
        var b = back.Add(new Bx { X = x, Y = y, W = mw + 2, H = mh + 10, Fill = Olr.Bar, Edge = Olr.EdgeStrong, Round = 6, Do = "stay", Solid = true });
        bool over = full > mh + 0.5f; var into = over ? b.Add(new Bx { Y = 4, W = mw, H = mh, Scrolls = true, Sig = "menu" }) : b; float top = over ? 0 : 4, rw = over ? mw - 10 : mw;
        for (int i = 0; i < rows.Count; i++)
        {
            var (s, n, act, on) = rows[i]; var r = into.Add(new Bx { Y = top + i * rh, W = rw, H = rh, Do = act, Lit = true });
            if (on) r.Add(new Bx { Y = 5, W = 3, H = rh - 10, Fill = Olr.Accent });
            T(r, 12, 5, rw - 24 - Wide(n, 12), s, 13, on ? White : Txt, on); if (n != "") T(r, rw - 12 - Wide(n, 12), 6, Wide(n, 12), n, 12, Mute, false, 1);
        }
    }

    // ---- signs ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Box_(Bx p, float x, float y, uint ink, float s) => p.Add(new Bx
    {
        X = x, Y = y, W = s, H = s, Sig = "box" + ink,
        Draw = d => { float k = s / 16; float[] O(params float[] v) => v.Select(q => q * k).ToArray(); d.Path(O(1.2f, 2, 14.8f, 2, 14.8f, 5.6f, 1.2f, 5.6f), ink, 1, 1.5f * k, true); d.Path(O(2.4f, 5.6f, 2.4f, 14, 13.6f, 14, 13.6f, 5.6f), ink, 1, 1.5f * k); d.Line(6 * k, 8.8f * k, 10 * k, 8.8f * k, ink, 1, 1.5f * k); },
    });
    private static void Glass(Bx p, float x, float y) => p.Add(new Bx { X = x, Y = y, W = 14, H = 14, Draw = d => { d.Ring(5.6f, 5.6f, 4.6f, Soft, 1, 1.5f); d.Line(9, 9, 13, 13, Soft, 1, 1.6f); } });
    private static void Cross(Bx p, float x, float y) => p.Add(new Bx { X = x, Y = y, W = 9, H = 9, Draw = d => { d.Line(0, 0, 9, 9, Soft, 1, 1.5f); d.Line(9, 0, 0, 9, Soft, 1, 1.5f); } });
}
