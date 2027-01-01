using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// 0.10.16: the elements of a page drawn as boxes (Bx, ClubScene.cs). Every element has its place and size written on it, so FM's
// layout has nothing to work out. A page is shown tile by tile: what a tile says is compared with what it said before, and only one
// that changed is made again, out of sight and a few elements at a time (Pump), then put in the old one's place in one frame.
internal sealed class ClubView
{
    private sealed class Tile
    {
        public float FromEnd; public string Sig = "", Key = "", List = "";    // List: what its list is a list of (Bx.Sig): only the same one keeps its place
        public VisualElement El;
        public readonly List<object> Keep = new();
        public readonly Queue<(VisualElement In, Bx B)> Left = new();
        public readonly List<FmButton> Buttons = new();        // FM's own
        public readonly List<VisualElement> Icons = new(), Tips = new();     // told when the tile goes: a page may be put away for long and come back
        public readonly List<(string Pick, VisualElement El, VisualElement Bar)> Picks = new();
        public ScrollView Scroll;
        public readonly List<Later> Lazy = new();
        public readonly Dictionary<string, Lively> Live = new();     // what may change in it without its being made again (Bx.Live)
        public readonly List<Texture2D> Pics = new();                // its own pictures (Bx.Pic)
        public float Slow, Late; public bool Gone, Fades, Ground;                                     // Ground: it has a ground of its own; Gone: it is being faded out, and answers nothing any more; Fades: it comes on over the one before it (Bx.Fade)
        public Bx Now;             // said again while it was still being made: what is live in it is put right once it stands
        public float At;           // where the list was scrolled to
        public int AtLooks; public bool Turned;      // Turned: it was sent there (Bx.To), and isn't whole before it stands there
    }

    private sealed class Lively
    {
        public VisualElement El; public TextElement Words; public string Text, Sig; public float X, Y, W, H, FillA, EdgeA; public uint? Fill, Edge; public uint Ink; public Action<IPen> Draw; public bool Lit;     // Lit: the mouse is on it
        public Color Rest => Fill is { } f ? Hex(f, FillA) : new Color(0, 0, 0, 0);
    }

    // A long list: its rows are made as they come near what is in view, a screen ahead
    private sealed class Later
    {
        public ScrollView In; public VisualElement Home; public Bx List; public int Next;
        // rows come one under the other, so only their number in order is kept: scrolled far at once, those between are made on the way
        public int To(float at) => Math.Max(Next, Math.Min(List.Rows, (int)Math.Ceiling((at + List.H * 1.6f) / List.RowH)));
    }

    private static int _notes;

    public readonly VisualElement Root;
    private readonly Action<string> _do;
    private readonly Dictionary<string, Tile> _shown = new();
    private readonly List<(string Key, Tile T)> _making = new();   // in the page's order
    private readonly List<Tile> _scrolling = new();
    private readonly List<(Tile T, FmButton B)> _buttons = new();  // still to come from FM
    private HashSet<string> _picked = new();                       // the rows that are the chosen ones
    private readonly string _part;                                 // whose page it is, for the box (BlackBox)
    public int Made;                                               // elements, for the log

    private const double ButtonMs = 3;                             // of a frame, for making FM's own buttons
    private int _pressed = -1;                                                  // the frame of the last press that was answered
    public ClubView(string name, string part, Action<string> clicked)
    {
        _part = part;
        _do = clicked;
        Root = new VisualElement { name = name };
        var s = Root.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        Root.pickingMode = PickingMode.Ignore;
    }

    public float Zoom = 1;                     // how much larger than usual the page is (Bx.Zoom): FM's hover icon has a size of its own
    private float _small = 1;                  // the page is laid out for more room than there is, and drawn this much smaller (PageScale)
    public float Small { get => _small; set { _small = value; Zoom = value; } }
    public bool Busy => _making.Count > 0;
    public bool Any => _shown.Count > 0;

    public void Show(Bx page)
    {
        BlackBox.Made(_part);
        PageScale.Shrink(page, _small); _order = page.Kids.Select(k => k.Key).ToList();
        foreach (var b in page.Kids) Take(b);
        // a tile this page is without goes once the others are there
        _over = _shown.Keys.Where(k => !page.Kids.Exists(b => b.Key == k)).ToList();
        for (int i = _making.Count - 1; i >= 0; i--) if (!page.Kids.Exists(b => b.Key == _making[i].Key)) { Drop(_making[i].T); _making.RemoveAt(i); }
        if (_making.Count == 0) Clear();
        // another row chosen: nothing is made again for it
        _picked = new HashSet<string>((page.Pick ?? "").Split('\n'));
        foreach (var t in _shown.Values) foreach (var (key, el, bar) in t.Picks) Mark(key, el, bar);
    }

    private List<string> _order = new();       // the tiles of the page from the lowest to the topmost

    // One tile of the page that is up, and nothing else of it: for a page that is lived on while its parts change (MatchNow). True: it is made again
    public bool Renew(Bx b) { int n = _making.Count; Take(b); return _making.Count > n; }
    public bool Has(string key) => _shown.ContainsKey(key);
    // Where a tile stands on the screen; null: it isn't there, or FM hasn't laid it out yet
    public Rect? Where(string key) => _shown.TryGetValue(key, out var t) && t.El.worldBound is { width: > 1 } r ? r : null;

    // How much of a tile can be seen; it stays so when the tile is made again
    private readonly Dictionary<string, float> _dim = new();
    public void Dim(string key, float a) { if (a >= 1) { if (!_dim.Remove(key)) return; } else _dim[key] = a; if (_shown.TryGetValue(key, out var t)) t.El.style.opacity = a >= 1 ? StyleKeyword.Null : a; }

    private void Take(Bx b)
    {
        string sig = Theme.Version + Sign(b);     // made again for another theme
        int at = _making.FindIndex(m => m.Key == b.Key);
        if (at >= 0)
        {
            if (_making[at].T.Sig == sig) { Turn(_making[at].T, b, false); if (_making[at].T.Live.Count > 0 || _making[at].T.Now != null || b.Any(q => q.Live != null)) _making[at].T.Now = b; return; }
            Drop(_making[at].T);
            _making.RemoveAt(at);
        }
        if (_shown.TryGetValue(b.Key, out var was) && was.Sig == sig) { Turn(was, b, true); if (was.Live.Count > 0) Fresh(was, b); return; }
        var t = new Tile { Sig = sig, Key = b.Key, Fades = b.Fade, Slow = b.Slow, Late = b.Late, Ground = b.Fill != null && b.FillA > 0.8f };
        t.Left.Enqueue((null, b));
        _making.Add((b.Key, t));
    }

    // A list that is to stand somewhere else than it did (Bx.To), once for each turn
    private int _turn;
    private void Turn(Tile t, Bx b, bool stands)
    {
        if ((b.Scrolls ? b : b.Kids?.Find(k => k.Scrolls)) is not { Turn: not 0 } l || l.Turn == _turn) return;
        _turn = l.Turn; t.At = l.To; t.AtLooks = 0; t.Turned = true; if (stands && t.Scroll != null && !_scrolling.Contains(t)) _scrolling.Add(t);
    }

    // What is live in a tile, put on the elements that are there; only what is another than it was
    private static void Fresh(Tile t, Bx b)
    {
        if (b.Live != null && t.Live.TryGetValue(b.Live, out var l))
        {
            var s = l.El.style;
            if (l.Words != null && b.Text != l.Text) l.Words.text = l.Text = b.Text;
            if (l.Words != null && b.Ink != l.Ink) { l.Ink = b.Ink; s.color = Hex(b.Ink); }
            if (b.X != l.X) s.left = l.X = b.X;
            if (b.Y != l.Y) s.top = l.Y = b.Y;
            if (b.W != l.W) s.width = l.W = b.W;
            if (b.H != l.H) s.height = l.H = b.H;
            if (b.Fill != l.Fill || b.FillA != l.FillA) { l.Fill = b.Fill; l.FillA = b.FillA; s.backgroundColor = l.Rest; }
            if (b.Edge is { } edge && (b.Edge != l.Edge || b.EdgeA != l.EdgeA)) { l.Edge = b.Edge; l.EdgeA = b.EdgeA; Border(l.El, 1, Hex(edge, b.EdgeA)); }
            if (b.Draw != null && b.Sig != l.Sig) { l.Sig = b.Sig; l.Draw = b.Draw; l.El.MarkDirtyRepaint(); }
        }
        if (b.Kids != null) foreach (var k in b.Kids) Fresh(t, k);
    }

    private List<string> _over = new();
    private void Clear()
    {
        foreach (string k in _over) if (_shown.Remove(k, out var t)) Drop(t);
        _over.Clear();
    }

    private const uint PickFill = Olr.Picked, PickBar = Olr.Accent;
    private void Mark(string key, VisualElement el, VisualElement bar)
    {
        bool on = _picked.Contains(key);
        el.style.backgroundColor = on ? Hex(PickFill) : new Color(0, 0, 0, 0);
        bar.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
    }

    // Some of what is still to be made. True when nothing is left.
    public bool Pump(double ms)
    {
        if (_fading.Count > 0) Fades();
        for (int i = _scrolling.Count - 1; i >= 0; i--)
        {
            // a list takes its old place once FM has laid it out
            var t = _scrolling[i];
            if (++t.AtLooks < 3) continue;
            t.Scroll.scrollOffset = new Vector2(0, t.At); t.Turned = false;
            _scrolling.RemoveAt(i);
        }
        if (_buttons.Count > 0)
        {
            float now = Time.realtimeSinceStartup;
            // the first ones first, and no more of FM's own made than a frame can take (28 Dec 2026: 44 at once were 11 ms)
            long most = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * ButtonMs / 1000.0);
            for (int i = 0; i < _buttons.Count; i++) if (_buttons[i].B.Look(now, most)) _buttons.RemoveAt(i--);
            if (_buttons.Exists(static x => x.B.Its) && FmButton.Going(now) || _buttons.Exists(static x => x.B.Chooses) && FmButton.Choosing(now)) return false;               // a press that was held has just gone: its button stays until FM has sent it
        }
        if (_making.Count == 0) { More(); return !Turning; }
        BlackBox.Made(_part);
        long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * ms / 1000.0);
        while (_making.Count > 0)
        {
            var (key, t) = _making[0];
            while (t.Left.Count > 0)
            {
                var (into, b) = t.Left.Dequeue();
                Make(t, into, b);
                if (Stopwatch.GetTimestamp() >= until) break;
            }
            if (t.Left.Count > 0) return false;
            _making.RemoveAt(0);
            _shown.TryGetValue(key, out var old);
            if (t.FromEnd > 0) { t.At = t.FromEnd; _scrolling.Add(t); }
            if (old != null)
            {
                if (t.FromEnd <= 0 && old.Turned && !t.Turned) { t.At = old.At; t.Turned = true; old.Turned = false; }
                if (t.FromEnd <= 0 && !t.Turned && t.Scroll != null && old.Scroll != null && t.List == old.List && old.Scroll.scrollOffset.y is > 0.5f and var y) { t.At = y; _scrolling.Add(t); }
                if (!t.Fades) Drop(old);
            }
            if (t.Turned && t.Scroll != null) { t.AtLooks = 0; _scrolling.Add(t); }
            if (t.Now is { } now) { t.Now = null; Fresh(t, now); }
            t.El.style.display = DisplayStyle.Flex; if (_dim.TryGetValue(key, out float dim)) t.El.style.opacity = dim;
            _shown[key] = t; if (t.Fades) Fade(t, old);
            // a tile made again comes last among the others: back to its place, or a ground that others lie on covers them (Training's calendar was empty after every change)
            if (key != "menu" && Bx.Above(_order, key, k => k != "menu" && _shown.ContainsKey(k)) is { } above) t.El.PlaceBehind(_shown[above].El);
            if (key == "ground") t.El.SendToBack();                          // what all the others lie on, made again after them (a club's colour that came late)
            if (key != "menu" && _shown.TryGetValue("menu", out var menu)) menu.El.BringToFront();    // an open drop-down stays over a tile made again
            if (Stopwatch.GetTimestamp() >= until) break;
        }
        if (_making.Count > 0) return false;
        Clear();
        return !Turning;
    }
    private bool Turning => _scrolling.Exists(static t => t.Turned);

    private void More()
    {
        foreach (var t in _shown.Values)
            foreach (var l in t.Lazy)
            {
                if (l.Next >= l.List.Rows) continue;
                int to = l.To(l.In.scrollOffset.y);
                if (to <= l.Next) continue;
                BlackBox.Made(_part);
                long until = Stopwatch.GetTimestamp() + (long)(Stopwatch.Frequency * 3 / 1000.0);
                do
                {
                    Make(t, l.Home, l.List.Row(l.Next++));
                    while (t.Left.Count > 0) { var (into, b) = t.Left.Dequeue(); Make(t, into, b); }
                } while (l.Next < to && Stopwatch.GetTimestamp() < until);
            }
    }

    public void Dispose()
    {
        foreach (var (_, old, _) in _fading.ToList()) if (old != null) Drop(old);
        _fading.Clear();
        foreach (var t in _shown.Values) Drop(t);
        foreach (var (_, t) in _making) Drop(t);
        _shown.Clear(); _making.Clear(); _scrolling.Clear();
        try { Root.RemoveFromHierarchy(); } catch { }
    }

    // A tile that comes on: over the one it replaces, which stays whole beneath a panel with a ground of its own and goes as fast where there is none
    internal const float FadeFor = 0.12f;
    private readonly List<(Tile New, Tile Old, double From)> _fading = new();
    private void Fade(Tile t, Tile old)
    {
        if (!Outlier.Fade.Enabled) { if (old != null) Drop(old); return; }
        if (old != null) old.Gone = true; t.El.style.opacity = 0; _fading.Add((t, old, Beat.Clock)); if (!Fading.Contains(this)) Fading.Add(this);
    }
    // The pages with a tile that comes on: also in the frames between two beats
    private static readonly List<ClubView> Fading = new();
    internal static bool Moving => Fading.Count > 0;
    internal static void Between() { for (int i = Fading.Count - 1; i >= 0; i--) { var v = Fading[i]; if (v._fading.Count == 0) Fading.RemoveAt(i); else try { v.Fades(); } catch { Fading.RemoveAt(i); throw; } } }
    private void Fades()
    {
        double now = Beat.Clock;
        for (int i = _fading.Count - 1; i >= 0; i--)
        {
            var (t, old, from) = _fading[i]; float k = Mathf.Clamp01((float)((now - from - t.Late) / (t.Slow > 0 ? t.Slow : FadeFor)));
            if (k >= 1) { _fading.RemoveAt(i); t.El.style.opacity = StyleKeyword.Null; if (old != null) Drop(old); continue; }
            t.El.style.opacity = k; if (old != null && !t.Ground) old.El.style.opacity = Mathf.Clamp01(1 - 2 * k);
        }
    }

    private void Drop(Tile t)
    {
        // it was still coming on: what it was to replace goes with it
        for (int i = _fading.Count - 1; i >= 0; i--) if (ReferenceEquals(_fading[i].New, t)) { var was = _fading[i].Old; _fading.RemoveAt(i); if (was != null) Drop(was); }
        t.Left.Clear();
        _scrolling.Remove(t); if (t.Turned) _turn = 0;
        if (t.Buttons.Count > 0) { _buttons.RemoveAll(x => ReferenceEquals(x.T, t)); foreach (var b in t.Buttons) b.Drop(); t.Buttons.Clear(); }
        foreach (var i in t.Icons) PlayerIcon.Gone(i);
        foreach (var e in t.Tips) Tip.Gone(e);
        foreach (var g in _glows.Values) g.Gone(t);
        t.Icons.Clear(); t.Tips.Clear();
        foreach (var x in t.Pics) try { UnityEngine.Object.Destroy(x); } catch { }
        t.Pics.Clear();
        try { t.El?.RemoveFromHierarchy(); } catch { }
    }

    // ---- what a tile says ---------------------------------------------------------------------------------------------------------

    private static string Sign(Bx b) { var s = new StringBuilder(4096); Sign(s, b); return s.ToString(); }
    private static void Sign(StringBuilder s, Bx b)
    {
        void Of(char c, Named w) { if (w != null) s.Append(c).Append(w.Name).Append(w.Ref != null ? '+' : '-').Append(w.Raw?.Length ?? 0); }
        if (b.Live != null) { s.Append("[~").Append(b.Live); if (b.Text != null) s.Append('t').Append(b.Size).Append(b.Bold ? 'b' : ' '); }
        else
        {
            s.Append('[').Append(b.X).Append(',').Append(b.Y).Append(',').Append(b.W).Append(',').Append(b.H);
            if (b.Fill is { } f) s.Append('f').Append(f).Append('/').Append(b.FillA);
            if (b.Text != null) s.Append('t').Append(b.Text).Append('|').Append(b.Size).Append('|').Append(b.Ink).Append(b.Bold ? 'b' : ' ');
        }
        if (b.Pic != null) s.Append('#').Append(b.Pic.Key);
        if (b.Edge is { } e && b.Live == null) s.Append('e').Append(e);
        if (b.Faint < 1) s.Append('v').Append(b.Faint);
        Of('l', b.Link); Of(b.Cut ? 'q' : 'p', b.Face); Of('c', b.Badge); Of('i', b.Icon);
        if (b.Style != null) s.Append('s').Append(b.Style);
        if (b.Art != null) s.Append('a').Append(b.Art);
        if (b.Shirt != null) s.Append('k').Append(b.Shirt.Back).Append('/').Append(b.Shirt.Fore).Append('/').Append(b.Shirt.Pic).Append('/').Append(b.Shirt.Dye?[2] ?? 0);
        if (b.Sig != null && (b.Live == null || b.Draw == null)) s.Append('g').Append(b.Sig);
        if (b.Row != null) s.Append('r').Append(b.Rows).Append('/').Append(b.Holds);
        if (b.Do != null) s.Append('d').Append(b.Do); if (b.Alt != null) s.Append('R').Append(b.Alt);
        if (b.Stars.Known) s.Append('*').Append(b.Stars.Key);
        if (b.Act is { } a) s.Append('A').Append(a.Id).Append(a.Cell).Append(a.Own).Append(a.Key).Append(a.Text).Append(a.On != null ? '+' : '-').Append(a.Main ? '!' : ' ');
        if (b.Pick != null) s.Append('P').Append(b.Pick);
        if (b.Tip != null) { s.Append('h').Append(b.TipTitle); foreach (var (q, v) in b.Tip) s.Append(q).Append('=').Append(v).Append(';'); }
        if (b.Of != null) s.Append('y').Append(b.Of);
        if (b.Pie is { } pie) { s.Append('Y'); for (int i = 0; i < pie.N; i++) { s.Append(pie.Keys[i]).Append(pie.Reach[i]); if (pie.Says?.Invoke(i) is { } says) foreach (var (q, v) in says.Rows) s.Append(q).Append('=').Append(v).Append(';'); } }
        if (b.Spots != null) foreach (var q in b.Spots) { s.Append('o').Append(q.Title); foreach (var (_, v) in q.Rows) s.Append(v).Append(';'); }
        if (b.Kids != null) foreach (var k in b.Kids) Sign(s, k);
        s.Append(']');
    }

    // ---- one box --------------------------------------------------------------------------------------------------------------------

    private void Make(Tile t, VisualElement into, Bx b)
    {
        Made++;
        bool tile = into == null;
        VisualElement e;
        if (b.Text != null && !b.Plate) e = Words(tile ? Root : into, b);
        else { e = new VisualElement(); (tile ? Root : into).Add(e); }
        var s = e.style;
        s.position = Position.Absolute;
        s.left = b.X; s.top = b.Y; s.width = b.W; s.height = b.H;
        if (tile) { e.name = "olr-club-" + b.Key; s.display = DisplayStyle.None; t.El = e; }
        if (b.Fill is { } f) s.backgroundColor = Hex(f, b.FillA);
        if (b.Edge is { } c) Border(e, 1, Hex(c, b.EdgeA));
        if (b.Round > 0) Radius(e, b.Round);
        if (b.Clip) s.overflow = Overflow.Hidden;
        if (b.Faint < 1) s.opacity = b.Faint;
        bool icon = b.Icon != null, pick = b.Tip != null && !icon || b.Do != null;       // an icon's Tip: who it is, where FM's card doesn't come
        if (b.Link == null || b.Text == null) e.pickingMode = pick ? PickingMode.Position : PickingMode.Ignore;

        if (b.Hand) { e.AddToClassList("HasSIClickable"); e.AddToClassList("sitext-hover-cursor"); }

        if (b.Live != null) t.Live[b.Live] = new Lively { El = e, Words = b.Text != null ? e as TextElement ?? e.TryCast<TextElement>() : null, Text = b.Text, X = b.X, Y = b.Y, W = b.W, H = b.H, Fill = b.Fill, FillA = b.FillA, Ink = b.Ink, Edge = b.Edge, EdgeA = b.EdgeA, Sig = b.Sig, Draw = b.Draw };
        if (b.Pic is { } dots) Dotted(t, e, dots);
        if (b.Plate && b.Text != null) Plate(e, b);
        if (b.Art != null) Picture(e, ClubArt.Get(b.Art));
        if (b.Shirt is { Pic: not null } own) FmShirt(e, own);
        else if (b.Shirt != null) Picture(e, ClubArt.Shirt(b.Shirt.Back, b.Shirt.Fore, (int)Math.Round(b.W * Scale(e))));
        if (b.Style != null) e.AddToClassList(b.Style);
        if (b.Face != null) { var w = b.Face; Faces.Add(Row(e, b), b.W, () => Faces.Id(w.Raw, w.Name), () => w.Ref as Il2CppSystem.Object, b.Cut); }
        if (b.Badge is { Is: true } g) Faces.Crest(Row(e, b), b.W, g.Raw, g.Name, () => g.Ref as Il2CppSystem.Object, (Faces.Of)g.Kind, b.Faint < 1 ? FaceSize.Behind : 0);
        if (b.Icon?.Ref is Il2CppSystem.Object who)
        {
            e.pickingMode = PickingMode.Ignore;
            var i = PlayerIcon.For(Row(e, b), who, () => Says(b, b.Icon.Name, "FM's player card isn't available here."), kept: true);
            if (i != null) t.Icons.Add(i);
            if (i != null && Zoom != 1) Sized(i, Zoom);
        }
        if (b.Draw != null) { var d = b.Draw; var live = b.Live != null ? t.Live[b.Live] : null; Paint(e, (p, _) => { var pen = new Pen(p); (live?.Draw ?? d)(pen); pen.End(); }, t.Keep); }
        if (b.Tip != null && !icon)
        {
            var info = Says(b, "", null);
            if (b.Card != null) { info.Drawn = b.Card; info.Part = _part; info.Into = Root; info.Aside = b.Aside; info.Rest = ""; }
            if (b.From != null) GlowOf(t, b).Of(info, b.From);
            Tip.Add(e, null, (_, __) => PlayerIcon.Hovered ? null : info, true);
            t.Tips.Add(e);
        }
        if (b.Pie != null || b.Of != null) Glows(t, e, b);
        if (b.Spots != null)
        {
            var spots = b.Spots;
            e.pickingMode = PickingMode.Position;
            Tip.Add(e, null, (at, _) =>
            {
                if (PlayerIcon.Hovered || TipSpot.Near(spots, at.x, at.y) is not { } p) return null;
                var info = new Tip.Info { Title = p.Title, Accent = Hex(Olr.Accent) };
                foreach (var (q, v) in p.Rows) info.Row(q, v);
                return info;
            }, true);
            t.Tips.Add(e);
        }
        // a press goes on to what lies round it: only the innermost of ours answers (0.21.1: a field in a player's row opened its list and his card)
        if (b.Do != null) { var act = b.Do; Slots.Click(e, () => { if (t.Gone || _pressed == Beat.Count) return; _pressed = Beat.Count; _do(act); }, t.Keep); }
        if (b.Alt != null && tile) Right(t, e, b);
        if (b.Stars.Known) { var stars = DealView.Stars(e, b.Stars); if (_small != 1) Sized(stars, _small); }      // FM's pictures have a size of their own
        if (b.Act is { On: not null } act_) { var x = new FmButton(e, act_, b.W, b.H, t.Keep, _do, _small, t.Key); t.Buttons.Add(x); _buttons.Add((t, x)); }
        if (b.Pick != null)
        {
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            var bs = bar.style; bs.position = Position.Absolute; bs.left = 0; bs.top = 0; bs.bottom = 0; bs.width = 3; bs.backgroundColor = Hex(PickBar);
            e.Add(bar);
            t.Picks.Add((b.Pick, e, bar));
            Mark(b.Pick, e, bar);
        }
        if (b.Lit) Lit(t, e, b);
        if (b.Kids == null && b.Row == null) return;
        var home = e;
        if (b.Scrolls)
        {
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.width = b.W; sv.style.height = b.H;
            SlimScroll(sv); sv.name = "olr-list " + t.Key + " " + b.Sig;      // PagePlaces finds it again by that
            float end = b.Rows * b.RowH;
            if (b.Kids != null) foreach (var k in b.Kids) end = Math.Max(end, k.Y + k.H);
            home = sv.contentContainer;
            home.style.height = end; home.style.flexShrink = 0;
            e.Add(sv);
            t.Scroll = sv; t.List = b.Sig ?? ""; if (b.FromEnd) t.FromEnd = Math.Max(0, end - b.H);
            if (b.Row != null)
            {
                var l = new Later { In = sv, Home = home, List = b };
                t.Lazy.Add(l);
                // as far as what the list it stands in for was scrolled to
                Turn(t, b, false); float at = t.Turned ? t.At : _shown.TryGetValue(t.Key, out var old) && old.Scroll != null && old.List == t.List ? old.Scroll.scrollOffset.y : 0;
                for (int to = l.To(at); l.Next < to; l.Next++) t.Left.Enqueue((home, b.Row(l.Next)));
                return;
            }
        }
        foreach (var k in b.Kids) t.Left.Enqueue((home, k));
    }

    // The right mouse button on a tile (Bx.Alt). Taken on its way down, before anything in the tile hears of it, and its release with it: FM's buttons act on the release of any button, so
    // a right click on Praise would have praised
    private void Right(Tile t, VisualElement e, Bx b)
    {
        string act = b.Alt; var at = b.AltAt; float x = b.X, y = b.Y; bool mine = false; e.pickingMode = PickingMode.Position;
        void Hear<T>(Action<T> what) where T : UnityEngine.UIElements.EventBase<T>, new()
        {
            Action<T> safe = q => { try { if (!t.Gone) what(q); } catch (Exception fault) { if (_notes++ < 6) Out.Line($"{_part}: right click: {Hover.FirstLine(fault.Message)}"); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<T>>(safe); t.Keep.Add(safe); t.Keep.Add(d); e.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        Hear<PointerDownEvent>(q =>
        {
            if (q.button != 1) return; var o = e.worldBound; float k = _small > 0 ? _small : 1, px = (q.position.x - o.x) / k, py = (q.position.y - o.y) / k; mine = at == null || at(px, py); if (!mine) return;
            q.StopPropagation(); _do($"{act}:{Math.Round(x / k + px).ToString(Sheet.Inv)}:{Math.Round(y / k + py).ToString(Sheet.Inv)}");
        });
        // A release is stopped wherever a right click is the page's own, though the press wasn't heard here: it may have been on a tile that was made anew since, or beside this one
        Hear<PointerUpEvent>(q =>
        {
            if (q.button == 0) return; var o = e.worldBound; float k = _small > 0 ? _small : 1; bool stop = mine || at == null || at((q.position.x - o.x) / k, (q.position.y - o.y) / k);
            mine = false; if (stop) q.StopPropagation();
        });
    }

    // A pizza and what stands for its slices round it and beside it light up together (Glow). By name, so that a table in a tile of its own is
    // found too, whichever of the two is made again
    private readonly Dictionary<string, Glow> _glows = new();
    private Glow GlowOf(Tile t, Bx b)
    {
        string name = b.Glow ?? t.Key ?? "";
        if (!_glows.TryGetValue(name, out var g)) _glows[name] = g = new Glow();
        return g;
    }
    private void Glows(Tile t, VisualElement e, Bx b)
    {
        var glow = GlowOf(t, b);
        if (b.Of != null)
        {
            if (b.Text != null) glow.Words(b.Of, e, Hex(b.Ink), Hex(Olr.White), t); else glow.Ground(b.Of, e, t);
            }
        if (b.Tip != null || b.Pie == null && b.From == null) return;
        var pie = b.Pie;
        if (pie != null) glow.Slices(e, () => pie, t.Keep, t);
        var place = pie != null ? Glow.Beside(e, () => pie) : null;
        e.pickingMode = PickingMode.Position;
        Tip.Add(e, null, (at, _) =>
        {
            if (PlayerIcon.Hovered) return null;
            if (pie == null) return glow.Of(new Tip.Info { Quiet = true }, b.From);
            int i = pie.At(at.x, at.y);
            if (i < 0) return null;
            if (pie.Says == null) return glow.Of(new Tip.Info { Quiet = true }, pie.Keys[i]);
            var (title, rows) = pie.Says(i);
            var info = new Tip.Info { Title = title, Accent = Hex(pie.Ink[i]), Place = place };
            foreach (var (q, v) in rows) info.Row(q, v);
            return glow.Of(info, pie.Keys[i]);
        }, true);
        t.Tips.Add(e);
    }

    private static Tip.Info Says(Bx b, string title, string without)
    {
        var info = new Tip.Info { Title = b.TipTitle ?? title, Accent = Hex(Olr.Accent) };
        if (b.Tip != null) foreach (var (q, v) in b.Tip) info.Row(q, v); else info.Note = without;
        return info;
    }

    // Something of FM's that has its own size, drawn k times as large from its upper left corner
    internal static void Sized(VisualElement e, float k)
    {
        e.style.transformOrigin = new StyleTransformOrigin(new TransformOrigin(0, 0, 0));
        e.style.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1)));
    }

    private static float Scale(VisualElement e)
    {
        float k = e.panel == null ? 1.5f : e.scaledPixelsPerPoint;
        return float.IsNaN(k) || k < 0.2f || k > 8 ? 1.5f : k;
    }

    // the faces, badges and icons bring sizes and margins of their own: a row of their own keeps them out of the page's
    private static VisualElement Row(VisualElement e, Bx b) { e.style.flexDirection = FlexDirection.Row; return e; }

    private static TextAnchor Anchor(Bx b) => b.Wrap && !b.Mid ? b.Align < 0 ? TextAnchor.UpperLeft : b.Align > 0 ? TextAnchor.UpperRight : TextAnchor.UpperCenter
        : b.Align < 0 ? TextAnchor.MiddleLeft : b.Align > 0 ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;

    private static TextElement Words(VisualElement into, Bx b)
    {
        bool bold = b.Bold && !b.Narrow;      // the narrow face is a bold one already: made bold again, its letters run together
        var l = b.Link is { Is: true } w ? NameLink(into, Sheet.Linked(w.Raw, w.Name, b.Text), b.Text, b.Size, Hex(b.Ink), bold, b.Ink) : Lbl(into, b.Text, b.Size, Hex(b.Ink), bold);
        if (b.Narrow) { l.AddToClassList("thematic-sm"); l.style.unityFontStyleAndWeight = FontStyle.Normal; }
        var s = l.style;
        s.unityTextAlign = Anchor(b);
        s.overflow = Overflow.Hidden;
        s.whiteSpace = b.Wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap;
        s.textOverflow = TextOverflow.Ellipsis;
        s.minWidth = 0; s.flexShrink = 0;
        return l;
    }

    private static void Plate(VisualElement e, Bx b)
    {
        var l = Lbl(e, b.Text, b.Size, Hex(b.Ink), b.Bold);
        float w = Math.Min(b.W, Sheet.Wide(b.Text, b.Size, b.Bold) + 8), h = (float)Math.Round(b.Size * 1.45f);
        var s = l.style;
        s.position = Position.Absolute;
        s.left = b.Align < 0 ? 0 : b.Align > 0 ? b.W - w : (b.W - w) / 2; s.top = (b.H - h) / 2; s.width = w; s.height = h;
        s.unityTextAlign = TextAnchor.MiddleCenter; s.whiteSpace = WhiteSpace.NoWrap;
        s.backgroundColor = Hex(Olr.Well, 0.85f);
        Radius(l, h / 2);
    }

    internal static void Picture(VisualElement e, Texture2D t)
    {
        if (t == null) return;
        e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(t));
        e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(BackgroundSizeType.Contain));
    }

    // A picture of our own numbers, as large as the box
    private static unsafe void Dotted(Tile t, VisualElement e, Dots d)
    {
        var x = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, false) { name = "olr-dots", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        t.Pics.Add(x);
        fixed (byte* p = d.Rgba) x.LoadRawTextureData((IntPtr)p, d.Rgba.Length);          // a heat map has 1.7 MB: not copied into an array of the game's first
        x.Apply(false, true);
        e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(x));
        e.style.backgroundSize = new StyleBackgroundSize(new BackgroundSize(new Length(100, LengthUnit.Percent), new Length(100, LengthUnit.Percent)));
    }

    // FM's own picture of a shirt, loaded by FM's image as in its Upcoming Match (OppReport reads there which it is)
    internal const string ShirtName = "olr-fm-shirt";
    private static void FmShirt(VisualElement e, Kit k)
    {
        var i = new SIImage { name = ShirtName, pickingMode = PickingMode.Ignore, scaleMode = ScaleMode.ScaleToFit };
        var s = i.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.width = e.style.width; s.height = e.style.height;
        e.Add(i);
        static Color32 C(uint c) => new((byte)(c >> 16), (byte)(c >> 8), (byte)c, 255);
        if (k.Dye is { Length: 3 } d) i.SetupImageRecolouring(C(d[0]), C(d[1]), C(d[2])); else i.ClearRecolouring();
        i.SetImage(k.Pic, k.Made as Il2CppSystem.Object);
    }

    private void Lit(Tile t, VisualElement e, Bx b)
    {
        bool words = b.Text != null;
        Color rest = words ? Hex(b.Ink) : b.Fill is { } f ? Hex(f, b.FillA) : new Color(0, 0, 0, 0), lit = words ? Color.white : b.Hot is { } hot ? Hex(hot, b.HotA) : Hex(Olr.White, 0.08f);
        string pick = b.Pick; var live = b.Live != null ? t.Live[b.Live] : null; uint? edge = b.HotEdge;
        // what is live in it may have another colour by the time the mouse leaves
        void Set(bool on) { try { rest = Live(rest); lit = Live(lit); if (edge is { } line) { uint? own = live != null ? live.Edge : b.Edge; Border(e, on || own != null ? 1 : 0, Hex(on ? line : own ?? line, on ? 1 : live?.EdgeA ?? b.EdgeA)); } if (live != null) rest = words ? Hex(live.Ink) : live.Rest; if (words) e.style.color = on ? lit : rest; else if (pick != null && _picked.Contains(pick)) e.style.backgroundColor = Hex(PickFill); else e.style.backgroundColor = on ? lit : rest; } catch { } }
        Action<PointerEnterEvent> a = _ => Set(true);
        Action<PointerLeaveEvent> z = _ => Set(false);
        var da = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(a);
        var dz = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(z);
        t.Keep.Add(a); t.Keep.Add(z); t.Keep.Add(da); t.Keep.Add(dz);
        e.RegisterCallback(da); e.RegisterCallback(dz);
    }

    // A row that is lit under the mouse (the history's list of clubs)
    internal static void Light(List<object> keep, VisualElement e, Color lit, Color? rest = null)
    {
        void Set(bool on) { try { e.style.backgroundColor = on ? lit : rest ?? new Color(0, 0, 0, 0); } catch { } }
        Action<PointerEnterEvent> a = _ => Set(true);
        Action<PointerLeaveEvent> z = _ => Set(false);
        var da = DelegateSupport.ConvertDelegate<EventCallback<PointerEnterEvent>>(a);
        var dz = DelegateSupport.ConvertDelegate<EventCallback<PointerLeaveEvent>>(z);
        keep.Add(a); keep.Add(z); keep.Add(da); keep.Add(dz);
        e.RegisterCallback(da); e.RegisterCallback(dz);
    }

    private static void Note(string s) { if (_notes++ < 4) Out.Line("clubview: " + s); }

    // ---- drawing ---------------------------------------------------------------------------------------------------------------------

    // Rectangles and dots of one colour in a row are one shape: fewer calls into the game, fewer triangles.
    internal sealed class Pen : IPen
    {
        private readonly Painter2D _p;
        private uint _c; private float _a; private bool _open;
        public Pen(Painter2D p) { _p = p; }
        public void End() { if (!_open) return; _open = false; _p.Fill(FillRule.NonZero); }
        private void Fill(uint c, float a)
        {
            if (_open && c == _c && a == _a) return;
            End();
            _c = c; _a = a; _open = true;
            _p.fillColor = Hex(c, a);
            _p.BeginPath();
        }
        public void Rect(float x, float y, float w, float h, uint c, float a)
        {
            Fill(c, a);
            _p.MoveTo(new Vector2(x, y)); _p.LineTo(new Vector2(x + w, y)); _p.LineTo(new Vector2(x + w, y + h)); _p.LineTo(new Vector2(x, y + h)); _p.ClosePath();
        }
        public void Disc(float x, float y, float r, uint c, float a)
        {
            End();
            _p.fillColor = Hex(c, a); _p.BeginPath(); _p.Arc(new Vector2(x, y), r, 0f, 360f); _p.Fill(FillRule.NonZero);
        }
        public void Area(float[] v, uint c, float a)
        {
            End();
            _p.fillColor = Hex(c, a); _p.BeginPath(); Along(v); _p.ClosePath(); _p.Fill(FillRule.NonZero);
        }
        private void Along(float[] v) { for (int i = 0; i + 1 < v.Length; i += 2) if (i == 0) _p.MoveTo(new Vector2(v[0], v[1])); else _p.LineTo(new Vector2(v[i], v[i + 1])); }
        private void Stroke(uint c, float a, float w) { End(); _p.strokeColor = Hex(c, a); _p.lineWidth = w; _p.lineJoin = LineJoin.Round; _p.BeginPath(); }
        public void Path(float[] v, uint c, float a, float w, bool closed = false) { if (v.Length < 4) return; Stroke(c, a, w); Along(v); if (closed) _p.ClosePath(); _p.Stroke(); }
        public void Ring(float x, float y, float r, uint c, float a, float w) { Stroke(c, a, w); _p.Arc(new Vector2(x, y), r, 0f, 360f); _p.Stroke(); }
        public void Line(float x0, float y0, float x1, float y1, uint c, float a, float w, bool dashed = false)
        {
            Stroke(c, a, w);
            if (!dashed) { _p.MoveTo(new Vector2(x0, y0)); _p.LineTo(new Vector2(x1, y1)); }
            else
            {
                float len = Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));
                for (float d = 0; d < len; d += 8)
                {
                    float q = d / len, z = Math.Min(len, d + 4) / len;
                    _p.MoveTo(new Vector2(x0 + (x1 - x0) * q, y0 + (y1 - y0) * q)); _p.LineTo(new Vector2(x0 + (x1 - x0) * z, y0 + (y1 - y0) * z));
                }
            }
            _p.Stroke();
        }
    }
}
