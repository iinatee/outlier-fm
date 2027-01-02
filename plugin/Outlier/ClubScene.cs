using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;

namespace Outlier;

// 0.10.16 (owner 22 Dec 2026: "The WTS skin also has a great club overview and history screens ... All of this should be done
// without compromising performance"): a page drawn as plain boxes, each at its own place in the one it stands in. ClubView makes
// FM's elements of it; tools/club-preview draws the same tree as a page to look at and lays it out with Yoga, so what is
// checked without the game is what the game gets. No Unity or FM types here (tests: plugin/Outlier.Tests/ClubPlanTests.cs).
//
// Every place and size is given, nothing flows: FM's layout has no text to measure and no sizes to work out, and a late answer
// changes one tile, not the page.
internal readonly record struct Grip(string Key, string Name, float X, float W, string Do, bool Stays);      // a column's heading; Stays: it can't be taken; Do: what a press without a move does

internal sealed class Bx
{
    // The tile that key's lies right under: the next one of the page's own order (from the lowest up) that is up. null: none, it is the topmost, or not one of the page's
    internal static string Above(List<string> order, string key, Func<string, bool> up) { int at = order.IndexOf(key); return at < 0 ? null : order.Skip(at + 1).FirstOrDefault(up); }

    public string Key;                         // a tile, for its place in the page (Sheet.Tiles)
    public float X, Y, W, H;                   // in the parent's own box, its outline not counted
    public uint? Fill, Edge;
    public float FillA = 1, EdgeA = 1, Round;
    public uint? Top;  public float TopA = 1, TopW = 1;      // a line along its upper side
    public string Text;                        // one line, cut at the box, or with Wrap as many as fit
    private float _size;                       // whole units from 11 up: the pages had come to some forty sizes a half or a fifth apart (25 Dec 2026)
    public float Size { get => _size; set => _size = value >= 11 ? (float)Math.Floor(value + 0.01f) : value; }
    public uint Ink = Sheet.Txt;
    public bool Mid;                           // with Wrap: in the middle of the box's height, should FM need fewer lines than were counted
    public bool Bold, Narrow, Wrap, Plate;     // Narrow: FM's condensed heading face; Plate: a dark ground, round ends, behind the words only
    public sbyte Align = -1;                   // -1 left, 0 middle, 1 right
    public Named Link;                           // the words are FM's link to it, where the name has one
    public bool Clip;                          // nothing of what is in it shows outside it
    public float Faint = 1;                    // with Badge: how much of it shows, where it lies large behind words
    public bool Cut;                           // with Face: the picture as FM has it, large, with no circle round it and nothing behind it
    public Named Face, Badge, Icon;              // a player's picture, a club's (or competition's) badge, FM's hover icon: fills the box
    public string Style;                       // one of FM's icon classes: fills the box
    public string Art;                         // one of Outlier's own pictures (ClubArt)
    public Kit Shirt;                          // a shirt in a kit's colours: fills the box
    public Action<IPen> Draw;
    public string Sig;                         // what the drawing depends on and no other field of the tile says (ClubView makes only changed tiles again)
    public string Do;                          // what a click does (the page's Clicked)
    // What the right mouse button does: Do's words with the place in the page after them ("cols:open:812:64"). AltAt: only where it says so, in the tile's own units; elsewhere the press goes on
    // to what lies there, so that FM's own menu on a player's name stays. Only on a tile
    public string Alt; public Func<float, float, bool> AltAt;
    // Where a tile's columns have their headings, to be taken by the mouse and put somewhere else (ColumnDrag); GripY and GripH: the band they stand in
    public List<Grip> Grips; public float GripY, GripH;
    // A tile, and the rows of its list, whose boxes stay as they are when only some of them changed: those that moved are moved, and only new ones are made (BxMend; a player's row has six of FM's
    // own buttons, and a column more had all hundred and fifty of them made and bound again). Not with Live, Fade or a pizza in it
    public bool Mends, Apart; public object Made, Part;      // ClubView's: Apart: a part of its own; Made: the element; Part: what goes with it
    public bool Hand;                          // the hand over it, where no click says so: an icon that opens something under the mouse, a name that is a link
    public bool Lit;                           // lit under the mouse
    public bool Solid;                         // a press on it doesn't reach what lies under it: a card over the page that can be pressed
    public List<(string, string)> Tip; public string TipTitle;
    public bool Left;                          // with Tip: the tip stands left of the page, clear of the rows under the mouse
    public Func<Bx> Card;                      // with Tip: a card drawn for it (its W and H are its size), shown in the tip's place; the Tip then says only what the card depends on
    public float? Aside;                       // with Card: how far from the page's left it stands, beside what is pointed at and not under it
    public bool Scrolls, FromEnd;              // FromEnd: it opens at its last line, and goes there again when one is added
    // with Scrolls, a list of hundreds: Row says what stands in row i, from 0, and is asked only as that row comes near what is in view. Rows of RowH, one
    // under the other. Holds: a number that is another one as soon as any row says something else (what Sig is for a drawing; Sig is then which list it is)
    public Func<int, Bx> Row; public int Rows; public float RowH; public ulong Holds;
    public bool Whole;                         // its height is so many rows: it comes to rest at a row, so that none is cut at its top or foot (RowRest)
    // Where the list is to stand, once for each new Turn (0: it stays where it is): someone comes to the page for one of its rows
    public float To; public int Turn;
    public List<TipSpot> Spots;                   // points in it to be pointed at: the nearest one within reach has its tip
    // A pizza's slices, for the light under the mouse (25 Dec 2026); Glow: a name for the pizza within the page, where a table has rows about its
    // slices. Those have the same Glow; Of and From are the slice's key: Of lights up with it, and the mouse on From lights it
    public Pie Pie; public string Glow, Of, From;
    public DealRule.Stars Stars;               // FM's ability stars, 72 by 16 (0.10.22, the recruitment pages)
    public FmAct Act;                          // one of FM's own buttons: fills the box
    public string Pick;                        // a row that can be the chosen one ("sel:" and what it stands for): ClubView.Pick lights it, nothing is made again
    public bool PickLine;                      // with Pick: only the line at its left says so, and its ground stays its own (a row that can be selected too)
    public Dots Pic;                           // a picture made of numbers, as large as the box
    // For what changes while it is looked at (the match page): the words, their colour, the box's place and size and its fill are put on the
    // element that is there, and are no reason to make the tile again. A name of its own within the tile; not for a linked name (Link).
    public string Live;
    public bool Fade;                          // a tile that comes on over the one it replaces, and doesn't stand there from one frame to the next (the talks)
    public float Slow, Late;                   // with Fade: how long it takes where that isn't the usual time, and what it waits before it begins (seconds)
    public bool Pop;                           // with Fade: it grows to its size as it comes, a little past it and back
    public bool Counts; public float[] Steps;  // with Fade: a tile whose number (the text with Steps) goes up by one at each of these times (seconds) until it is what the text says
    public bool Moves;                                 // somebody else puts it where it is, frame by frame (MatchNowLive): Unity is told before it is on a panel, and refuses it after
    public float[] Way; public float Takes, Ahead;      // it goes along these points (x and y by turns, in the box it stands in) in Takes seconds, again and again, Ahead of it by so much of the way (WayRule)
    public uint? Hot, HotEdge; public float HotA = 1;      // with Lit: its fill and outline under the mouse, where they aren't the usual light
    public float? Flush;                       // a layer within a tile (0: of a page of its own): what is in it lands on the very dot it would land on as the tile's own, outline and rounding included (Zoom)
    public List<Bx> Kids;

    internal Bx About(string glow, string of) { Glow = glow; Of = From = of; return this; }
    public Bx Add(Bx b) { (Kids ??= new()).Add(b); return b; }
    internal Bx With(Bx b) { Add(b); return this; }
    // A page's tiles are known by their names, and one without a name would empty the whole page (0.57.0): it is called by its place. How many had none
    internal int Called() { int n = 0; Kids ??= new(); for (int i = 0; i < Kids.Count; i++) if (Kids[i].Key == null) { Kids[i].Key = "piece " + i; n++; } return n; }
    // The whole of it k times as large. In a match FM has another scale (1.063 dots to a unit where the menus have 1.524: his log of 0.17, 23 Dec
    // 2026), so a page laid out for the menus' units would be small print there. Outlines stay one unit wide.
    internal Bx Zoom(float k)
    {
        GripY *= k; GripH *= k; if (Grips != null) Grips = Grips.ConvertAll(g => g with { X = g.X * k, W = g.W * k });
        if (k == 1) return Flushed();
        X *= k; Y *= k; W *= k; H *= k; _size *= k; Round *= k; TopW *= k; RowH *= k; To *= k;
        if (Way != null) Way = Array.ConvertAll(Way, v => v * k);
        if (Draw is { } d) Draw = p => d(new Lens(p, k));
        Pie?.Zoom(k);
        if (Spots != null) foreach (var s in Spots) { s.X *= k; s.Y *= k; }
        if (Row is { } r) Row = i => r(i).Zoom(k);
        if (Kids != null) foreach (var b in Kids) b.Zoom(k);
        return Flushed(false);
    }
    // FM rounds every box's place within its parent to a whole dot, the parent's outline (one unit at any size) included, and its size by where it lies on the screen. So a layer stands
    // where its tile stands, and the outline goes to what is in it
    private Bx Flushed(bool deep = true)
    {
        if (deep && Kids != null) foreach (var b in Kids) b.Flushed();
        if (Flush is { } at) { Flush = null; X += at; Y += at; W += 2; H += 2; if (Kids != null) foreach (var b in Kids) { b.X++; b.Y++; } }
        return this;
    }

    internal bool Any(Func<Bx, bool> of) => of(this) || Kids != null && Kids.Exists(k => k.Any(of));

    // Everything in it, a list's rows made for the purpose: for the pictures and tests
    public IEnumerable<Bx> Every() { if (Kids != null) foreach (var k in Kids) yield return k; if (Row != null) for (int i = 0; i < Rows; i++) yield return Row(i); }
}

// A small picture as numbers (four to a dot, the lowest row first, as Unity has them), drawn as large as its box with soft dots. Key: another one, another picture
internal sealed class Dots { public int W, H; public byte[] Rgba; public string Key = ""; }

internal sealed class TipSpot
{
    public float X, Y; public string Title = ""; public List<(string, string)> Rows;
    internal const float Reach = 22;           // more than a dot is wide (owner 23 Dec 16:02: "You need to be right on the line - it isn't very nice to use")
    internal static TipSpot Near(List<TipSpot> all, float x, float y)
    {
        TipSpot best = null; float d = Reach * Reach;
        foreach (var s in all) { float q = (s.X - x) * (s.X - x) + (s.Y - y) * (s.Y - y); if (q <= d) { d = q; best = s; } }
        return best;
    }
}

// An action of FM's on a player, team or club (its number in FM.GamePlugin.ActionID): FM makes the button, says what it is called
// and whether it can be done, and does it. Id 0: FM's whole menu for the player. Text: what stands there without the game. Cell: one of
// FM's own templates for a transfer offer (its name), which has the button in it; On is then the offer, Key says which, and Can whether
// FM allows it, where that is known already; Offer is its number, the same after it is read again, and After what stands there once it is given.
// Desk: the page it is an answer on, where that isn't Transfer Offers (null): an AnswerDesk.
internal sealed class FmAct { public uint Id; public object On; public string Text = "", Cell = "", Key = "", Offer = "", After = ""; public bool? Can; public bool Main; public object Desk; public string Kind => Cell != "" ? Cell : Own != "" ? Own : Id.ToString();
    // 0.49, the Training pages: Own is one of FM's own drop-downs by the number of its template, With what it looks for by name beside On (as "person");
    // Bare: nothing of ours is drawn for it, as the page has drawn what is seen underneath
    // Told: what the page calls it, to hear when something was chosen in it (FmButton.Chosen)
    public string Told = ""; public string Groups = "";      // Groups: with Id 0, which of FM's lists of actions the menu has, by its number
    public string Own = ""; public (string Name, object Value)[] With; public bool Bare;
    public string Along = ""; public string For = "", In = ""; public object[] More;      // Along: what the page does of its own as FM's button is pressed (the row it stands in is chosen)
    // Size: how large its letters are. Of one of FM's actions by number, Along comes once FM has sent it on (FmButton.Then); Sent: and only then (a decision), not where FM's button can't be pressed
    public float Size = 13; public bool Sent;
    // Else: another way to the same, where FM makes no button of this one that can be pressed; Instead: what the page does at a press where no way has one; Heard: told FM's words on its button
    public FmAct Else; public string Instead = ""; public Action<string> Heard;
    // For: the name FM's part looks for On by, where it isn't a person; In: which of the buttons in it is meant, by the beginning of its name (Staff's "PlaceAdvertAction"), with "!" before it any but that; More: with Id 0, the others the menu is for
}

// Someone or something of FM's: its name as FM writes it (with the link in it) and as shown, and FM's own object.
internal sealed class Named
{
    public string Raw = "", Name = "";
    public object Ref;
    public string Brief = "";                  // a shorter name of theirs, for where the whole one has no room (the competition pages)
    public byte Kind;                          // whose badge: 0 a team's, 1 a club's, 2 a competition's, 3 a nation's flag
    public bool Many;                          // a paragraph with several links in it: each keeps the look FM gives a link
    public bool Is => !string.IsNullOrEmpty(Name);
    public Named() { }
    public Named(string name) { Raw = Name = name; }
}

internal interface IPen
{
    void Rect(float x, float y, float w, float h, uint c, float a);
    void Line(float x0, float y0, float x1, float y1, uint c, float a, float width, bool dashed = false);
    void Path(float[] xy, uint c, float a, float width, bool closed = false);
    void Area(float[] xy, uint c, float a);
    void Disc(float x, float y, float r, uint c, float a);
    void Ring(float x, float y, float r, uint c, float a, float width);
}

// A drawing seen k times as large
internal sealed class Lens : IPen
{
    private readonly IPen _p; private readonly float _k;
    public Lens(IPen p, float k) { _p = p; _k = k; }
    private float[] Of(float[] xy) { var o = new float[xy.Length]; for (int i = 0; i < o.Length; i++) o[i] = xy[i] * _k; return o; }
    public void Rect(float x, float y, float w, float h, uint c, float a) => _p.Rect(x * _k, y * _k, w * _k, h * _k, c, a);
    public void Line(float x0, float y0, float x1, float y1, uint c, float a, float width, bool dashed = false) => _p.Line(x0 * _k, y0 * _k, x1 * _k, y1 * _k, c, a, width * _k, dashed);
    public void Path(float[] xy, uint c, float a, float width, bool closed = false) => _p.Path(Of(xy), c, a, width * _k, closed);
    public void Area(float[] xy, uint c, float a) => _p.Area(Of(xy), c, a);
    public void Disc(float x, float y, float r, uint c, float a) => _p.Disc(x * _k, y * _k, r * _k, c, a);
    public void Ring(float x, float y, float r, uint c, float a, float width) => _p.Ring(x * _k, y * _k, r * _k, c, a, width * _k);
}

internal static class Sheet
{
    internal const uint Txt = Olr.Text, Soft = Olr.Soft, Mute = Olr.Mute, Head = Olr.Accent, White = Olr.White, Tile = Olr.Tile, Bar = Olr.Bar, Edge = Olr.Edge,
        Line = Olr.Text, Deep = Olr.Well, Win = Olr.Good, Draw = Olr.Mute, Loss = Olr.Bad, Gold = Olr.Gold, Steel = Olr.Mute, Before = Olr.Second;
    internal const float HeadH = 38, FaceIcon = 16;

    internal static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    internal static Bx Box(Bx p, float x, float y, float w, float h) => p.Add(new Bx { X = x, Y = y, W = w, H = h });

    // One line of text: y is the top of its line, a third taller than the letters
    internal static Bx T(Bx p, float x, float y, float w, string s, float size, uint ink = Txt, bool bold = false, sbyte align = -1, Named link = null) =>
        p.Add(new Bx { X = x, Y = y, W = w, H = Mathf_(size * 1.4f), Text = s ?? "", Size = size, Ink = ink, Bold = bold, Align = align, Link = link });

    private static float Mathf_(float v) => (float)Math.Ceiling(v);

    // The page's tile: a heading bar over its own part. head: words at the right of the bar, from the right edge.
    internal static Bx TileAt(Bx page, string key, float x, float y, float w, float h, string title, string go = null)
    {
        var t = page.Add(new Bx { Key = key, X = x, Y = y, W = w, H = h, Fill = Tile, Edge = Edge, Round = 8 });
        if (title == null) return t;
        Band(t, w - 2, HeadH);
        var words = t.Add(new Bx { X = 16, Y = 8, W = Wide(title, 16, true) + 8, H = 23, Text = title.ToUpperInvariant(), Size = 16, Ink = Head, Bold = true, Narrow = true, Do = go });
        if (go != null) words.Lit = true;
        return t;
    }

    // The bar behind a panel's heading, w wide inside its outline: its upper corners follow the panel's
    internal static void Band(Bx t, float w, float h)
    {
        t.Add(new Bx { W = w, H = h - 1, Fill = Bar, Round = Olr.InPanel });
        t.Add(new Bx { Y = 12, W = w, H = h - 13, Fill = Bar });
        t.Add(new Bx { Y = h - 1, W = w, H = 1, Fill = Line, FillA = 0.12f });
    }

    // Won, drawn, lost: one chip for it on every page (r 1, 0, -1), d wide
    internal static uint Went(int r) => r > 0 ? Win : r < 0 ? Loss : Draw;
    internal static void Result(Bx p, float x, float y, float d, int r, float h = 0)
    {
        if (h == 0) h = d; float z = Math.Min(13, h * 0.62f);
        var b = p.Add(new Bx { X = x, Y = y, W = d, H = h, Fill = Went(r), Round = Olr.Chip });
        T(b, 0, (float)Math.Round((h - Math.Ceiling(z * 1.4f)) / 2 - 0.2), d, r > 0 ? "W" : r < 0 ? "L" : "D", z, Olr.OnFill, true, 0);
    }

    // What is the manager's own, on every page: its row in a wash of the club's colour, its name bold in it. ClubTint sets them; until FM has said
    // the colour they are the page's blue. UsMark for fills, UsInk for words (as clear as any text)
    internal static uint UsMark = Olr.Accent, UsInk = Olr.Accent;
    internal const float UsWash = 0.18f;

    // A choice in a tile's bar; its right edge given, its left edge returned for the next
    internal static float Tab(Bx tile, float right, string text, bool on, string act, uint accent)
    {
        float w = Wide(text, 13, on) + 18;
        var b = tile.Add(new Bx { X = right - w, Y = 0, W = w, H = HeadH - 1, Do = on ? null : act, Lit = !on });
        T(b, 0, 9, w, text, 13, on ? White : Soft, on, 0);
        if (on) b.Add(new Bx { X = 4, Y = HeadH - 4, W = w - 8, H = 3, Fill = accent });
        return right - w - 2;
    }

    // Width of a text in FM's font as the owner has it (measured: its own metrics and a sixth more). An upper bound, so a box made
    // by it never cuts.
    internal static float Wide(string s, float size, bool bold = false)
    {
        float w = 0;
        foreach (char c in s ?? "")
            w += c is 'i' or 'l' or 'I' or 'j' or '.' or ',' or '\'' or ':' or '|' or '!' ? 0.31f : c is ' ' or 'f' or 't' or 'r' or '(' or ')' ? 0.40f : c == '-' ? 0.62f                         // (a hyphen is as wide as a letter: "Hudson-Odoi" lost its end)
               : c is 'm' or 'w' or 'M' or 'W' or '%' or '@' or '\u2026' ? 0.98f : char.IsUpper(c) ? 0.77f : char.IsDigit(c) || c == '\u00a3' || c == '\u20ac' || c == '$' ? 0.68f : 0.64f;
        return (float)Math.Ceiling(w * size * (bold ? 1.06f : 1f));
    }

    // picture, hover icon, name: what every row of a player begins with. Returns where the name ends.
    internal static void Player(Bx row, float x, float mid, float w, Named p, float face, float size, bool bold = false, uint ink = Txt, float lead = 0, bool link = true)      // lead: room kept before the name; link: a press on the name opens the page of its own, never so where the row has a press of its own
    {
        if (p == null || !p.Is) { T(row, x + (face > 0 ? face + 8 : 0), mid - size * 0.7f, w, "Not known", size, Mute); return; }
        if (face > 0) { row.Add(new Bx { X = x, Y = mid - face / 2, W = face, H = face, Face = p }); x += face + 8; w -= face + 8; }
        if (p.Ref != null) row.Add(new Bx { X = x, Y = mid - 11, W = FaceIcon, H = 22, Icon = p });
        T(row, x + FaceIcon + 5 + lead, mid - size * 0.7f, w - FaceIcon - 5 - lead, Fitted(p.Name, w - FaceIcon - 5 - lead, size, bold, link), size, ink, bold, -1, link ? p : null);
    }
    // A player's name as it fits: whole, else with an initial, never cut in the middle (owner 13 Dec, 23 Dec 00:32)
    // linked: drawn as FM's link (Drawn)
    internal static string Fitted(string name, float w, float size, bool bold = false, bool linked = false)
    {
        string s = name;
        for (int k = 0; k < 3 && (linked ? Full(s, size, bold) : Wide(s, size, bold)) > w; k++) s = ManagerPlan.Short(name, k);
        return s;
    }

    // The room a name that is a link takes at the most: a box made by Wide alone cut "Gabriel" to "Gabri..." with half its column free (0.46.1)
    internal static float Full(string s, float size, bool bold = false) => Math.Max(Wide(s, size, bold), Drawn(s, size));

    // Width of a name that is a link: FM's own text, whose letters run 1.3 times as wide as its font has them, wider than Wide allows where many of them
    // are round ("Martin \u00d8degaard" at 14: 137 on the picture of 0.46.0, 131 by Wide, and cut to "Martin \u00d8degaa..."). The font's widths in hundredths of the
    // size, a to z and A to Z; a letter with a mark as the one under it
    private static readonly byte[] Letters = { 56, 56, 50, 56, 53, 33, 56, 55, 22, 23, 51, 22, 88, 55, 54, 56, 56, 36, 47, 36, 54, 50, 75, 49, 49, 47,
                                               62, 63, 65, 67, 58, 54, 67, 70, 26, 51, 62, 52, 87, 70, 69, 60, 69, 64, 56, 59, 67, 60, 92, 60, 58, 56 };
    internal static float Drawn(string s, float size)
    {
        float w = 0;
        foreach (char c in (s ?? "").Normalize(System.Text.NormalizationForm.FormD))
        {
            if (c is >= '\u0300' and <= '\u036f') continue;
            w += c is >= 'a' and <= 'z' ? Letters[c - 'a'] : c is >= 'A' and <= 'Z' ? Letters[26 + c - 'A'] : c == '\u00d8' ? 69 : c is '\u0142' or '\u0131' ? 22 : c is '\u00e6' or '\u00c6' or '\u0153' ? 90 : c is ' ' or '.' or ',' or '\'' ? 23 : c is '-' or '1' ? 38 : c is '\u20ac' or '$' ? 74 : char.IsDigit(c) ? 60 : 56;
        }
        return (float)Math.Ceiling(w * size * 0.013f);
    }

    // FM's text of a linked name ("\x01<link>\x02Name\x01") saying other words. FM draws that text, not ours: until 0.11 a name given an
    // initial to fit was drawn whole all the same, and cut ("Aleksandar Spas...").
    internal static string Linked(string raw, string name, string words)
    {
        if (string.IsNullOrEmpty(raw) || words == name) return raw;
        int a = raw.IndexOf('\x02'), b = a < 0 ? -1 : raw.IndexOf('\x01', a + 1);
        return b < 0 ? raw : raw.Substring(0, a + 1) + words + raw.Substring(b);
    }

    internal static void Hair(Bx p, float x, float y, float w, float a = 0.07f) => p.Add(new Bx { X = x, Y = y, W = w, H = 1, Fill = Line, FillA = a });

    internal static void Pill(Bx p, float x, float mid, float w, float h, string s, uint fill, float size = 11.5f, uint ink = White)
    {
        var b = p.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Fill = fill, Round = 4 });
        b.Add(new Bx { W = w, H = h, Text = s, Size = size, Ink = ink, Bold = true, Align = 0 });
    }

    // The words FM gives for a club it has no answer for
    internal static string Or(string s, string none = "-") => string.IsNullOrWhiteSpace(s) ? none : s.Trim();

    internal static string N(double v) => double.IsNaN(v) ? "-" : Math.Round(v).ToString("#,0", Inv);

    internal static uint RatingInk(double r) => Ratings.Step((float)r) is { } s ? Scale.Percentiles.At(s) : Soft;

    // Two colours mixed: t of b, in the theme's colours
    internal static uint Mix(uint a, uint b, double t) => Theme.Mix(a, b, t);

    // ---- shapes used by both pages -------------------------------------------------------------------------------------------

    // A shirt in a square of s at x, y: the body, the collar and the hem in the second colour
    internal static void Shirt(IPen p, float x, float y, float s, uint body, uint trim)
    {
        float k = s / 40f;
        float[] At(params float[] v) { var o = new float[v.Length]; for (int i = 0; i < v.Length; i += 2) { o[i] = x + v[i] * k; o[i + 1] = y + v[i + 1] * k; } return o; }
        // the neck as FM's curve, in eight steps
        var neck = new List<float>();
        for (int i = 0; i <= 8; i++) { float t = i / 8f, u = 1 - t; neck.Add(27 * u * u * u + 3 * 25 * u * u * t + 3 * 15 * u * t * t + 13 * t * t * t); neck.Add(4 * u * u * u + 3 * 8 * u * u * t + 3 * 8 * u * t * t + 4 * t * t * t); }
        var shape = new List<float> { 13, 4, 3, 9, 6, 18, 10, 16, 10, 37, 30, 37, 30, 16, 34, 18, 37, 9 };
        shape.AddRange(neck);
        var all = At(shape.ToArray());
        p.Area(all, body, 1);
        var collar = new List<float>(neck);
        for (int i = 8; i >= 0; i--) { float t = i / 8f, u = 1 - t; collar.Add(29.5f * u * u * u + 3 * 27 * u * u * t + 3 * 13 * u * t * t + 10.5f * t * t * t); collar.Add(5 * u * u * u + 3 * 11 * u * u * t + 3 * 11 * u * t * t + 5 * t * t * t); }
        p.Area(At(collar.ToArray()), trim, 1);
        p.Rect(x + 10 * k, y + 34.5f * k, 20 * k, 2.5f * k, trim, 1);
        p.Path(all, Olr.Deep, 1, Math.Max(0.8f, k), true);
    }

    // A pitch, w by h, goal at each end of its longer side
    internal static void Pitch(IPen p, float w, float h)
    {
        const uint c = Olr.White; const float a = 0.22f, t = 1.3f;
        if (h >= w)
        {
            p.Line(0, h / 2, w, h / 2, c, a, t); p.Ring(w / 2, h / 2, w * 0.115f, c, a, t);
            float d = h * 0.13f;
            p.Path(new[] { w * 0.25f, 0, w * 0.25f, d, w * 0.75f, d, w * 0.75f, 0 }, c, a, t);
            p.Path(new[] { w * 0.25f, h, w * 0.25f, h - d, w * 0.75f, h - d, w * 0.75f, h }, c, a, t);
        }
        else
        {
            p.Line(w / 2, 0, w / 2, h, c, a, t); p.Ring(w / 2, h / 2, h * 0.135f, c, a, t);
            float d = w * 0.12f;
            p.Path(new[] { 0, h * 0.24f, d, h * 0.24f, d, h * 0.76f, 0, h * 0.76f }, c, a, t);
            p.Path(new[] { w, h * 0.24f, w - d, h * 0.24f, w - d, h * 0.76f, w, h * 0.76f }, c, a, t);
        }
    }

    // Colour to colour, left to right, in opaque strips that lap over each other (no seams where a strip ends between points)
    internal static void Fade(IPen p, float w, float h, params (float At, uint C)[] stops)
    {
        const int n = 48; stops = Array.ConvertAll(stops, s => (s.At, Theme.Map(s.C)));
        for (int i = 0; i < n; i++)
        {
            float t = (i + 0.5f) / n; int k = 0;
            while (k < stops.Length - 2 && t > stops[k + 1].At) k++;
            var (a, ca) = stops[k]; var (b, cb) = stops[k + 1];
            float x = w * i / n;
            p.Rect(x, 0, Math.Min(w - x, w / n + 1.5f), h, Theme.Blend(ca, cb, Math.Clamp((t - a) / (b - a), 0, 1)), 1);
        }
    }

    // How strong a club's own colour may be on the page: muted, not taken away (owner 15 Dec 22:40)
    internal static uint Tint(uint? club, double much) => club is { } c ? Mix(Tile, c, much) : Bar;
    internal static uint Accent(uint? club) => ClubInk.Lift(club ?? Head, ClubInk.MarkRatio);
}

// How large what pops in is, k from 0 to 1 of its time: from a little over half, past its size and back to it
internal static class PopRule
{
    internal static float Size(float k) { k = Math.Clamp(k, 0, 1) - 1; const float s = 1.4f; return 0.55f + 0.45f * (k * k * ((s + 1) * k + s) + 1); }
}
