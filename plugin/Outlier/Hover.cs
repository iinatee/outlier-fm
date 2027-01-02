using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The player hover card (FM's PlayerReportTooltip grid). Outlier adds a data section under FM's
// tiles: the data score for the player's position, a percentile pizza (the only place a graph is
// used, per the owner 13 Dec), and the template's measures as a small table with percentile badges.
// FM's own card stays as it is. Nothing here writes game data.
//
// 0.7.63 (owner 14 Dec 23:01: "Hovering over a player profile needs to load it quicker"). What B59/B60's logs showed:
// on every new FM card instance the card was held invisible for 0.6 s ("shown after 615 ms (time limit)"), because the
// strip could only be lined up with FM's tiles once 4 tiles were "found", and 7 of the 10 were only accepted after a
// 0.6 s wait for the skin's styles; the alignment then landed one frame AFTER the card showed, which is the 2 px
// "JUMP ... 924 -> 922" in every log. Now:
// - the strip's alignment (the same on every card: "margins l 11.8 r 12.5, top gap 15.8") is measured once from the
//   tiles' geometry (no skin wait) and kept; every later card's strip is created already lined up, so nothing about
//   the card's size or place changes after it shows;
// - the card is held only until FM has placed it (one still frame), 60 ms at most, then fades in as before (0.12 s);
// - a card never changes size once shown: alignment found after showing only sets the sides (the top gap waits for
//   the next card), and a card that opened with the one-line strip (league not read yet) keeps it;
// - the data strip is built in steps of at most 2.5 ms a frame (inside its fixed height, so nothing moves);
// - the tiles are no longer searched every frame: only the first card of a session (or of a new card size);
// - a timing line per card: "hover: card #N: shown X ms after FM's show ..., strip built over K frames ...".
internal static class Hover
{
    private const string SetName = "PlayerReportTooltipGridCompositionSet";
    private const string SectionName = "olr-hover-data";

    private static Tooltip _pending;
    private static float _pendingAt;
    private static int _notes;
    private static readonly List<object> Keep = new();

    private static Color Hex(uint rgb, float a = 1f) => KeyFindings.Hex(rgb, a);
    private static readonly Color Banded = new(157 / 255f, 185 / 255f, 218 / 255f, 0.075f);   // as .olr-ov-band
    private static Color Deep => Hex(Olr.Well); private static Color Rule => Hex(Olr.Edge); private static Color Soft => Hex(Olr.Soft); private static Color Muted => Hex(Olr.Mute); private static Color Text => Hex(Olr.Text); private static Color Track => Hex(Olr.Rule);
    private static Color Band(int p) => Hex(Scale.Band(p));

    public static void Install(Harmony h)
    {
        var m = AccessTools.Method(typeof(Tooltip.Visuals), nameof(Tooltip.Visuals.Show));
        h.Patch(m, prefix: new HarmonyMethod(typeof(Hover), nameof(ShowPrefix)), postfix: new HarmonyMethod(typeof(Hover), nameof(ShowPostfix)));
        Out.Line("hover: watching player hover cards");
    }

    // After 0.59.1 (owner 2 Jan 2027: "Data should never be above"): what an earlier tooltip left in FM's frame goes before the next comes
    private static void ShowPrefix(Tooltip.Visuals __instance, Tooltip tooltip, out bool __state)
    {
        __state = false;
        try { __state = TipFrame.Before(__instance, tooltip); }
        catch (Exception e) { if (_readNotes++ < 4) Out.Line("tipframe: " + e.GetType().Name + ": " + FirstLine(e.Message)); }
    }

    private static void ShowPostfix(Tooltip tooltip, bool __state)
    {
        try { ScatterPop.Shown(tooltip); } catch { }
        try { PitchStill.Shown(tooltip); } catch { }   // 0.15
        // 0.7.69: a Key Findings icon's card without its player never gets FM's frame (PlayerIcon takes it down here)
        try { if (PlayerIcon.Guard(tooltip)) return; } catch { }
        try
        {
            // the same card a second time on one hover (FM's own listener after Outlier's): it stays as it is, with no second fade
            if (__state && _card is { } up && up.Tip.Pointer == tooltip.Pointer && up.Section?.panel != null && Time.realtimeSinceStartup - up.Since < 1.5f) return;
            _pending = tooltip;
            _pendingAt = Time.realtimeSinceStartup;
            // Try at once, so the card is hidden before its first frame is drawn.
            if (Open(tooltip, _pendingAt, _pendingAt)) _pending = null;
        }
        catch { }
    }

    // A card being read: its section and the values asked for.
    private sealed class Card
    {
        public Tooltip Tip; public VisualElement Host, Section, Grid, Box; public Label Placeholder; public VisualElement Waiting;
        public float[] Values;
        public int Asked, Got;
        public float Since, FmShowAt, ShownAt = -1f, BuiltAt = -1f;
        public string Name = "", ShowWhy = "", AlignHow;
        public bool Built, Measured, Full, Timed;
        public int AlignTries, HoldFrames, N; public bool Aligned, Verified;
        public IEnumerator<bool> Steps;
        public FillResult Result;
        public League.Template T; public OtherLeagues.Whose Whose; public PeerPool Pool;   // 0.10.14: who the player is ranked against
        public double BuildMs, BuildMax; public int BuildFrames;
        public List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    private static Card _card;
    private static int _cards;
    private static readonly Still CardStill = new();   // 0.13: nothing more comes (it asks for twice as many figures now)

    public static void Tick(float now)
    {
        try
        {
            // Every frame from the moment FM shows the card, until the player grid is there or half a second has passed.
            if (_pending != null)
            {
                var t = _pending;
                if (Open(t, now, _pendingAt) || now - _pendingAt > 0.5f) _pending = null;
            }
            if (_card != null && _card.Host.panel == null) Close();
            if (_card != null && !_card.Verified) Measure(_card);   // before the veil decides: an aligned card shows at once
            TickVeil(now);
            if (_card == null) return;
            if (!_card.Built && _card.Full && League.Ready && (_card.Got >= _card.Asked || ScoreRule.Had(_card.Values) || CardStill.Look(_card.Got, now, 0.25f) && _card.Got > 0 || now - _card.Since > 1.5f) && Ranked(_card))
            {
                _card.Built = true;
                Fm.Release(_card.Handles);
                StartBuild(_card);
            }
            if (_card.Steps != null) RunBuild(_card, now);
            else if (_card.Built && !_card.Measured && _card.Box != null && _card.Box.childCount > 0)
            {
                var last = _card.Box[_card.Box.childCount - 1].layout;
                if (!float.IsNaN(last.yMax) && last.height > 0)
                {
                    _card.Measured = true;
                    if (_notes < 8) Note($"hover: data strip needs {_card.Box.layout.y + last.yMax + 11:0} of the {Reserved:0} reserved");
                }
            }
            Timing(_card);
        }
        catch (Exception e) { Note("hover: " + e.GetType().Name + ": " + FirstLine(e.Message)); }   // 0.7.78: one line, not the stack
    }

    // 0.10.14: the league the player is ranked in is known, and read if it isn't ours (a second or two the first time).
    private static bool Ranked(Card c)
    {
        var t = c.T ??= Template(c.Values);
        c.Pool = OtherLeagues.For(c.Whose, t);
        if (c.Pool != null) return true;
        if (c.Placeholder != null) { string s = OtherLeagues.Reading(c.Whose, t); if (c.Placeholder.text != s) c.Placeholder.text = s; }
        return false;
    }

    // The position a player is ranked in, from their League.Fields values
    internal static League.Template Template(float[] values)
    {
        float pos = values[League.Measures.Length];
        return float.IsNaN(pos) || float.IsInfinity(pos) ? null : League.For((int)pos);
    }

    private static void Close()
    {
        try { Timing(_card, true); } catch { }
        try { _card?.Section?.RemoveFromHierarchy(); Fm.Release(_card.Handles); } catch { }
        _card = null;
    }

    private static bool Open(Tooltip tip, float now, float fmShowAt)
    {
        // Find FM's player report grid in this tooltip's own content, wherever FM has it (in the tooltip, or in its frame). Never in all
        // that is in the frame: an earlier card's came first there, and DATA stood in that one, above the card
        var grid = Find(tip.Root, 0);
        if (grid == null) return false;

        var sw = grid.hierarchy.parent;
        var host = sw?.hierarchy.parent;
        if (host == null) return false;

        // The player this card is about: the tooltip's "binding" parameter.
        TypedValue player = null;
        try
        {
            var key = tip.Key;
            var span = Fm.Span("binding");
            var nk = Fm.B.FindNodeWithName(ref key, ref span);
            player = Fm.B.Get(ref nk);
        }
        catch (Exception e) { if (_readNotes++ < 2) Out.Line("hover: could not read the card's player: " + e.GetType().Name + ": " + FirstLine(e.Message)); }
        if (player == null) { if (_readNotes++ < 3) Out.Line("hover: card has no player value"); return true; }

        if (_card != null) Close();
        for (int i = host.hierarchy.childCount - 1; i >= 0; i--)
            if (host.hierarchy[i]?.name == SectionName) host.hierarchy[i].RemoveFromHierarchy();

        var card = new Card { Tip = tip, Host = host, Since = now, FmShowAt = fmShowAt, N = ++_cards, Full = League.Ready };
        var fields = League.Fields;
        card.Values = new float[fields.Length];
        for (int i = 0; i < fields.Length; i++) card.Values[i] = float.NaN;
        League.Asks(card.Values, (fi, what) =>
        {
            card.Asked++;
            try
            {
                card.Handles.Add(Fm.Request(player, what, v =>
                {
                    if (!float.IsNaN(card.Values[fi])) return;
                    card.Got++;
                    card.Values[fi] = (float)(Fm.Num(v) ?? double.NaN);
                    if (float.IsNaN(card.Values[fi])) card.Values[fi] = float.NegativeInfinity;
                }));
            }
            catch { card.Got++; }
        });
        card.Whose = OtherLeagues.Ask(player, card.Handles);
        card.Handles.Add(Fm.Request(player, "Name", v => card.Name = Fm.Text(v?.AsString() ?? "")));
        _card = card; CardStill.Clear();

        // Placeholder while the numbers arrive (and while the league read finishes).
        card.Grid = grid;
        card.Section = Section(host, card.Full);
        Fit(card, false);
        // 0.10.18: with the passing move over it where the strip has its full height
        if (card.Full) (card.Waiting, card.Placeholder) = Loader.Wait(card.Section, "Reading player data…", 180f, true);
        else card.Waiting = card.Placeholder = Lbl(card.Section, "OUTLIER DATA · reading your league, ready in a moment", 11, Muted);
        HideUntilSettled(host, now);
        Measure(card);
        if (_notes < 8) { var who = Fm.Text(Fm.Describe(player)); Note($"hover: card for {who.Substring(0, Math.Min(120, who.Length))} in #{host.name} ({host.GetType().Name}), grid {grid.layout}"); }
        return true;
    }

    // All of it on the screen, DATA with it: nothing to do but where the screen has less room than the card takes
    private static bool Fit(Card c, bool laidOut)
    {
        try { return TipFrame.Fit(c.Tip, c.Full ? 0f : Reserved - OneLine, laidOut); }
        catch (Exception e) { if (_readNotes++ < 4) Out.Line("tipframe: fit: " + FirstLine(e.Message)); return false; }
    }

    // ---- no jump (owner 13 Dec 20:41: "Fix the jump that happens when loading the player pop up") ----
    // Our section has its final height and place from the start (Reserved, the kept alignment), and the whole card is
    // kept invisible only until FM has placed it (one still frame; 60 ms at most), then faded in.
    // 0.7.64 (B61 Gate: "hover: JUMP 56 ms after showing: moved 0,-268.4, size 0x0 -> 49x268" on the first card): FM
    // had not laid the first card out when the 60 ms ran out, so it was shown unplaced, and the element hidden had been
    // picked before layout (an inner box). Now the 60 ms only count once FM has laid the player grid out (and at least
    // one frame after that), the card's outer box is picked again at that moment, and only a card FM never lays out is
    // shown unplaced, at 0.4 s. The jump watch measures from the card's first laid-out frame.
    private const float Reserved = 236f, OneLine = 34f, MaxHidden = 0.06f, FadeTime = 0.12f, MaxWait = 0.4f;
    private static VisualElement _veil, _veilHost;
    private static float _veilSince, _validAt = -1f; private static double _fadeFrom;
    private static Rect _veilRect;
    private static int _still, _validFrames;

    private static void HideUntilSettled(VisualElement host, float now)
    {
        var top = CardRoot(host);
        if (top == null) return;
        if (_veil != null && _veil.Pointer != top.Pointer) Show(_veil);
        _veil = top;
        _veilHost = host;
        Fade.CancelUp(_veil);
        _veil.style.opacity = 0f;
        _veilSince = now;
        _fadeFrom = -1;
        _still = 0;
        _validAt = -1f;
        _validFrames = 0;
        _veilRect = default;
        _watch = null;   // a new card: the last card's jump watch ends here
    }

    // FM has laid the card out: its player grid has a real size.
    private static bool LaidOut()
    {
        try
        {
            var g = _card?.Grid;
            if (g == null || g.panel == null) { var r0 = _veil.worldBound; return !float.IsNaN(r0.width) && r0.width > 100 && r0.height > 100; }
            var r = g.worldBound;
            return !float.IsNaN(r.width) && !float.IsNaN(r.height) && r.width > 100 && r.height > 100;
        }
        catch { return false; }
    }

    // The card's outermost box: the highest ancestor of the card content that is still card-sized
    // (never a full-screen layer, never the panel root).
    private static VisualElement CardRoot(VisualElement host)
    {
        var root = host.panel?.visualTree;
        if (root == null) return host;
        var rb = root.worldBound;
        VisualElement best = host;
        for (var a = host.hierarchy.parent; a != null && a.Pointer != root.Pointer; a = a.hierarchy.parent)
        {
            var wb = a.worldBound;
            if (float.IsNaN(wb.width) || float.IsNaN(wb.height)) break;
            if (wb.width >= rb.width * 0.7f || wb.height >= rb.height * 0.85f) break;
            best = a;
        }
        return best;
    }

    private static void Show(VisualElement e)
    {
        try { e.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
    }

    // After the card is shown: log once if it still moves or resizes in the next 1.5 s (what the owner sees as a jump).
    private static VisualElement _watch;
    private static float _watchFrom;
    private static Rect _watchRect;
    private static bool _watchNoted;
    private static int _jumpNotes;

    private static bool _watchArm;   // shown before FM laid it out: the watch starts at its first laid-out frame

    private static void TickWatch(float now)
    {
        if (_watch == null) return;
        if (_watch.panel == null || now - _watchFrom > 1.5f) { _watch = null; return; }
        var r = _watch.worldBound;
        if (float.IsNaN(r.x)) return;
        if (_watchArm)
        {
            if (float.IsNaN(r.width) || r.width <= 10 || r.height <= 10) return;
            _watchArm = false; _watchRect = r; _watchFrom = now;
            return;
        }
        if (!_watchNoted && (Mathf.Abs(r.x - _watchRect.x) > 1f || Mathf.Abs(r.y - _watchRect.y) > 1f || Mathf.Abs(r.height - _watchRect.height) > 1f || Mathf.Abs(r.width - _watchRect.width) > 1f))
        {
            _watchNoted = true;
            if (_jumpNotes++ < 8) Note2($"hover: JUMP {(now - _watchFrom) * 1000:0} ms after showing: moved {r.x - _watchRect.x:0.#},{r.y - _watchRect.y:0.#}, size {_watchRect.width:0}x{_watchRect.height:0} -> {r.width:0}x{r.height:0}; card #{_card?.N}, aligned {_card?.Aligned}, built {_card?.Built}");
        }
        _watchRect = r;
    }

    internal static bool Moving => _veil != null && _fadeFrom >= 0;
    private static float Faded => Mathf.Clamp01((float)((Beat.Clock - _fadeFrom) / FadeTime));
    internal static void Between() { if (_veil.panel != null) _veil.style.opacity = Faded; }      // its end is for the next beat

    private static void TickVeil(float now)
    {
        TickWatch(now);
        if (_veil == null) return;
        // 0.7.78 (code sweep 18 Dec): its opacity back before letting it go (FM can put the same frame up again)
        if (_veil.panel == null) { Show(_veil); _veil = null; return; }
        if (_fadeFrom >= 0)
        {
            float t = Faded;
            if (t >= 1f) { Show(_veil); _veil = null; return; }
            _veil.style.opacity = t;
            return;
        }
        bool valid = LaidOut();
        if (valid && _validAt < 0)
        {
            _validAt = now;
            // the card's outer box, picked again now that it has a layout (before layout the climb stops early)
            VisualElement top = null;
            try { if (_veilHost != null && _veilHost.panel != null) top = CardRoot(_veilHost); } catch { }
            if (top != null && top.Pointer != _veil.Pointer)
            {
                Show(_veil);
                _veil = top;
                Fade.CancelUp(_veil);
                _veil.style.opacity = 0f;
                _still = 0;
                _veilRect = default;
            }
        }
        if (valid && _validFrames == 0 && _card != null) Fit(_card, true);      // its own size now, still unseen
        if (valid) _validFrames++;
        var r = _veil.worldBound;
        bool same = valid && Mathf.Abs(r.x - _veilRect.x) < 0.5f && Mathf.Abs(r.y - _veilRect.y) < 0.5f && Mathf.Abs(r.width - _veilRect.width) < 0.5f && Mathf.Abs(r.height - _veilRect.height) < 0.5f;
        _still = same ? _still + 1 : 0;
        _veilRect = r;
        if (_card != null) _card.HoldFrames++;
        // aligned = the strip's place is final (kept from an earlier card, or measured on this one)
        bool aligned = _card == null || _card.Aligned || _card.Section == null;
        bool placed = _still >= 1 && aligned;
        bool limit = valid && _validFrames >= 2 && now - _veilSince > MaxHidden;   // laid out, and one frame to settle
        bool hard = now - _veilSince > MaxWait;                                   // FM never laid it out
        if (placed || limit || hard)
        {
            _watch = _veil; _watchFrom = now; _watchRect = r; _watchNoted = false; _watchArm = !valid;
            if (valid && _card?.Section is { panel: not null } data)
                try { if (!TipFrame.Stands(_card.Tip, _card.Grid, data)) _card.Host.hierarchy.Add(data); } catch { }      // last in its column
            if (_card != null) { _card.ShownAt = now; _card.ShowWhy = placed ? "placed" : limit ? "60 ms limit (laid out)" : $"{MaxWait * 1000:0} ms limit (not laid out)"; }
            _fadeFrom = Beat.Clock;
        }
    }

    private static bool IsPlayerGrid(VisualElement e)
    {
        var g = e.TryCast<ScalableBindableGridLayoutElement>();
        if (g == null) return false;
        string n = null;
        try { n = g.m_gridCompositionSet?.name; } catch { }
        return n == SetName;
    }

    private static VisualElement Find(VisualElement e, int depth)
    {
        if (e == null || depth > 12) return null;
        if (IsPlayerGrid(e)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var f = Find(e.hierarchy[i], depth + 1);
            if (f != null) return f;
        }
        return null;
    }

    // ---- the tiles and the strip's alignment ----
    // The skin (cards.uss) boxes FM's tiles (one owner per box, 14 Dec 00:01); Outlier only finds them, by GEOMETRY: the
    // card's layout (PlayerReportTooltipGridComposition, 14 x 8) says where each tile sits, and the outermost element
    // whose bounds match a tile's rect is that tile (Geo). Where the skin's box (a visible outline) is found inside a
    // tile, the strip lines up with the box (Boxes). Done for the first card of a session (and of each new card
    // size), not every frame: the alignment it gives is kept for every later card.
    private const string PlateName = "olr-plate";
    private static int _boxNotes;
    private static readonly (string Name, int X, int Y, int W, int H)[] Layout =
    {
        ("banner", 0, 0, 14, 2), ("attributes", 0, 2, 10, 4),
        ("positional ability", 10, 2, 4, 2), ("contract", 10, 4, 4, 2), ("form", 0, 6, 4, 2),
        ("season stats", 4, 6, 4, 2), ("career stats", 8, 6, 2, 2), ("happiness", 10, 6, 2, 2), ("fitness", 12, 6, 2, 2),
    };
    private static IntPtr _boxedGrid;
    private static readonly Dictionary<int, VisualElement> Found = new();
    private static readonly Dictionary<int, VisualElement> Geo = new();   // each tile's element, by geometry alone
    // The element that draws each tile's visible outline (the skin's box), when found; the strip aligns to these.
    private static readonly Dictionary<int, VisualElement> Boxes = new();
    private static readonly HashSet<IntPtr> Skin = new();
    private static float _seenAt;

    // The kept alignment: the strip's side and top margins, for cards whose grid has this size.
    private static bool _haveAlign;
    private static float _alL, _alR, _alT;
    private static string _alKey;
    private static int _alignNotes;

    private static void Measure(Card c)
    {
        if (c.Verified || c.Section == null || c.Section.panel == null) return;
        if (Time.realtimeSinceStartup - c.Since > 1.5f)
        {
            // tiles never found (another card layout): stop looking (no walk of the card every frame while it is open)
            c.Verified = c.Aligned = true;
            c.AlignHow ??= "gave up (tiles not found within 1.5 s)";
            if (_alignNotes++ < 4) Note2($"hover: strip alignment gave up on card #{c.N} (tiles not found within 1.5 s; {Geo.Count} of {Layout.Length} by geometry)");
            return;
        }
        var gl = c.Grid.layout;
        if (float.IsNaN(gl.width) || gl.width < 200 || float.IsNaN(gl.height) || gl.height < 100) return;   // not laid out yet
        string key = $"{gl.width:0}x{gl.height:0}";
        if (_haveAlign && key == _alKey)
        {
            c.Verified = c.Aligned = true;
            c.AlignHow ??= "kept from an earlier card";
            return;
        }
        long t0 = Perf.Now();
        BoxTiles(c.Grid);
        AlignStrip(c, key);
        Perf.PartSince("hover-measure", t0);
    }

    private static void BoxTiles(VisualElement grid)
    {
        if (grid == null) return;
        float now0 = Time.unscaledTime;
        if (_boxedGrid != grid.Pointer) { _boxedGrid = grid.Pointer; Found.Clear(); Geo.Clear(); Boxes.Clear(); Skin.Clear(); _seenAt = now0; }
        if (Found.Count == Layout.Length) return;
        var holder = grid;
        for (int d = 0; d < 6 && holder.hierarchy.childCount == 1; d++) holder = holder.hierarchy[0];
        var rb = grid.worldBound;
        if (float.IsNaN(rb.width) || rb.width < 200) rb = holder.worldBound;
        if (float.IsNaN(rb.width) || rb.width < 200 || float.IsNaN(rb.height) || rb.height < 100) return;
        float cw = rb.width / 14f, chh = rb.height / 8f;
        float tol = Mathf.Min(cw, chh) * 0.3f;

        // Every element in the card (breadth first, so the outermost match wins), each one's bounds read once.
        var q = new Queue<(VisualElement, int)>();
        q.Enqueue((grid, 0));
        var all = new List<(VisualElement E, int D, Rect R)>();
        while (q.Count > 0 && all.Count < 6000)
        {
            var (e, d) = q.Dequeue();
            if (e == null || d > 18 || e.name == PlateName || e.name == SectionName) continue;
            if (e.Pointer != grid.Pointer && e.Pointer != holder.Pointer) all.Add((e, d, e.worldBound));
            for (int i = 0; i < e.hierarchy.childCount; i++) q.Enqueue((e.hierarchy[i], d + 1));
        }
        for (int t = 0; t < Layout.Length; t++)
        {
            if (Found.ContainsKey(t)) continue;
            var L = Layout[t];
            float x0 = rb.xMin + L.X * cw, y0 = rb.yMin + L.Y * chh, x1 = x0 + L.W * cw, y1 = y0 + L.H * chh;
            foreach (var (e, d, wb) in all)
            {
                if (float.IsNaN(wb.width) || wb.width < 20) continue;
                if (Mathf.Abs(wb.xMin - x0) > tol || Mathf.Abs(wb.xMax - x1) > tol || Mathf.Abs(wb.yMin - y0) > tol || Mathf.Abs(wb.yMax - y1) > tol) continue;
                if (e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) continue;
                Geo[t] = e;
                // One owner per box (00:01 with the skin thread): the skin's cards.uss raises FM's own tile and block
                // frames; Outlier adds nothing, it only lines the strip up with them.
                var uss = VisibleBox(e, wb);
                if (uss != null)
                {
                    Found[t] = e;
                    Boxes[t] = uss;
                    Skin.Add(e.Pointer);
                    if (_boxNotes++ < 3) Note($"hover: {L.Name} boxed by the skin: #{uss.name} [{Classes(uss)}] border {uss.resolvedStyle.borderTopWidth:0.#} px, {wb.width:0}x{wb.height:0} at ({wb.xMin - rb.xMin:0},{wb.yMin - rb.yMin:0}) in the card");
                    break;
                }
                if (now0 - _seenAt < 0.6f) break;   // the skin's styles may not have resolved yet: its box may still show
                Found[t] = e;
                if (_boxNotes++ < 3) Note($"hover: {L.Name} has no box of its own (the skin may box it deeper): #{e.name} {e.GetType().Name} [{Classes(e)}] depth {d}, {wb.width:0}x{wb.height:0} at ({wb.xMin - rb.xMin:0},{wb.yMin - rb.yMin:0}) in the card");
                break;
            }
        }
        if (Found.Count == Layout.Length && _boxNotes < 6) { _boxNotes++; Note($"hover: all {Layout.Length} tiles checked, {Skin.Count} boxed by the skin (card {rb.width:0}x{rb.height:0}, cell {cw:0}x{chh:0})"); }
    }

    // An element in the tile (itself or up to 5 levels down) that covers most of it and draws a visible
    // outline: the skin's raised frame. Null if none.
    private static VisualElement VisibleBox(VisualElement tile, Rect tb)
    {
        var stack = new Stack<(VisualElement, int)>();
        stack.Push((tile, 0));
        while (stack.Count > 0)
        {
            var (e, d) = stack.Pop();
            if (e == null || d > 5 || e.name == PlateName) continue;
            var wb = e.worldBound;
            if (!float.IsNaN(wb.width) && wb.width >= tb.width * 0.8f && wb.height >= tb.height * 0.75f)
            {
                var rs = e.resolvedStyle;
                if (rs.display != DisplayStyle.None && rs.borderTopWidth >= 0.9f && rs.borderLeftWidth >= 0.9f && rs.borderTopColor.a > 0.2f && rs.borderLeftColor.a > 0.2f) return e;
                for (int i = 0; i < e.hierarchy.childCount; i++) stack.Push((e.hierarchy[i], d + 1));
            }
        }
        return null;
    }

    private static string Classes(VisualElement e)
    {
        try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); var parts = new List<string>(); for (int k = 0; k < l.Count; k++) parts.Add(l[k]); return string.Join(".", parts); }
        catch { return ""; }
    }

    // Look's ask A1214-L03 (the owner's 00:39 shot): the strip's outline lines up with the outer edges of the tiles FM
    // drew (their skin boxes where found, else the tiles) and its top gap equals the tiles' own row gutter. Set while
    // the card is still hidden; once it holds, kept (_al*) for every later card of the same size. Found after the card
    // has shown (60 ms limit): only the sides are set, the top gap waits for the next card (no resize while shown).
    private static void AlignStrip(Card c, string key)
    {
        if (c.Aligned || c.Section == null || c.Section.panel == null) return;
        if (Geo.Count < Layout.Length && (Geo.Count < 4 || c.AlignTries < 3)) { if (Geo.Count >= 4) c.AlignTries++; return; }   // the bottom row too, if FM shows it
        if (c.AlignTries++ > 40) { c.Aligned = c.Verified = true; c.AlignHow = "gave up (tiles not measurable)"; if (_alignNotes++ < 4) Note2("hover: strip alignment gave up (tiles not measurable)"); return; }
        var host = c.Section.hierarchy.parent;
        if (host == null) return;
        float minX = float.MaxValue, maxX = float.MinValue, bottom = float.MinValue, gutter = float.MaxValue;
        var rects = new List<Rect>();
        foreach (var kv in Geo)
        {
            var e = Boxes.TryGetValue(kv.Key, out var bx) && bx != null ? bx : kv.Value;
            if (e == null || e.panel == null) continue;
            var r = e.worldBound;
            if (float.IsNaN(r.width) || r.width < 4 || r.height < 4) continue;
            rects.Add(r);
            minX = Mathf.Min(minX, r.xMin); maxX = Mathf.Max(maxX, r.xMax); bottom = Mathf.Max(bottom, r.yMax);
        }
        if (rects.Count < 4) return;
        foreach (var a in rects)
            foreach (var b in rects)
            {
                float g = b.yMin - a.yMax;
                bool overlapX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin) > 4;
                if (overlapX && g > 0.5f && g < gutter) gutter = g;
            }
        var hs = host.resolvedStyle;
        var hb = host.worldBound;
        float z = host.layout.width > 1 && hb.width > 1 ? hb.width / host.layout.width : 1f;      // drawn smaller (TipFrame.Fit): what is measured on the screen is put in the card's own units
        if (gutter == float.MaxValue || gutter > 40) gutter = 6f * z;
        float innerL = hb.xMin + (hs.borderLeftWidth + hs.paddingLeft) * z, innerR = hb.xMax - (hs.borderRightWidth + hs.paddingRight) * z;
        float ml = Mathf.Round((minX - innerL) / z * 10f) / 10f, mr = Mathf.Round((innerR - maxX) / z * 10f) / 10f;
        var ss = c.Section.resolvedStyle;
        float mt = Mathf.Round((ss.marginTop + (bottom + gutter - c.Section.worldBound.yMin) / z) * 10f) / 10f;
        if (ml < -2 || mr < -2 || ml > 60 || mr > 60 || mt < 0 || mt > 40) { if (c.AlignTries == 41 && _alignNotes++ < 4) Note2($"hover: strip alignment out of range (l {ml}, r {mr}, top {mt})"); return; }
        ml = Mathf.Max(0, ml); mr = Mathf.Max(0, mr);
        bool shown = c.ShownAt >= 0;
        bool sides = Mathf.Abs(ss.marginLeft - ml) < 0.6f && Mathf.Abs(ss.marginRight - mr) < 0.6f;
        bool top = Mathf.Abs(ss.marginTop - mt) < 0.6f;
        if (sides && (top || shown))
        {
            c.Aligned = c.Verified = true;
            _alL = ml; _alR = mr; _alT = mt; _alKey = key; _haveAlign = true;
            c.AlignHow = shown && !top ? $"measured after showing: sides set, top gap {mt:0.#} kept for the next card (no resize)" : c.AlignHow ?? "measured on this card before it showed";
            if (_alignNotes++ < 4) Note2($"hover: strip aligned to the tiles: margins l {ml:0.#} r {mr:0.#}, top {mt:0.#} (gap {gutter:0.#}, the tile gutter); kept for every card {key}");
            return;
        }
        c.Section.style.marginLeft = ml;
        c.Section.style.marginRight = mr;
        if (!shown) c.Section.style.marginTop = mt;
    }

    private static VisualElement Section(VisualElement host, bool full)
    {
        var s = new VisualElement { name = SectionName };
        var st = s.style;
        // the kept alignment from the start, so the strip never moves once the card shows
        st.marginTop = _haveAlign ? _alT : 6;
        if (_haveAlign) { st.marginLeft = _alL; st.marginRight = _alR; }
        st.paddingLeft = 14; st.paddingRight = 14; st.paddingTop = 8; st.paddingBottom = 10;
        // 22 Dec (owner: "tidier"): the surface of the panels above it, not a darker box of its own. Since his 18:51 ("Tiles that
        // you can interact with should be visually different") that is the flat one: nothing here opens a page. The colours are
        // --olr-flat, --olr-border and --olr-flat-edge (theme.uss; cards.uss gives FM's blocks the same).
        st.alignItems = Align.Stretch;
        st.backgroundColor = Hex(Olr.Lifted, 0.92f);
        st.borderTopWidth = 1; st.borderBottomWidth = 1; st.borderLeftWidth = 1; st.borderRightWidth = 1;
        st.borderTopColor = Hex(Olr.Edge); st.borderBottomColor = Hex(Olr.Rule); st.borderLeftColor = Hex(Olr.Rule); st.borderRightColor = Hex(Olr.Rule);
        st.borderTopLeftRadius = 6; st.borderTopRightRadius = 6;
        st.borderBottomLeftRadius = 6; st.borderBottomRightRadius = 6;
        s.pickingMode = PickingMode.Ignore;
        // Final height from the start, so filling it in later never resizes (and moves) the card.
        // 00:24: while the league read is still running, a one-line strip (no big empty box), kept for this card.
        st.height = full ? Reserved : OneLine;
        st.flexShrink = 0;
        st.overflow = Overflow.Hidden;
        host.hierarchy.Add(s);
        return s;
    }

    // ---- the data strip, built in steps (at most 2.5 ms a frame) inside its fixed height ----
    // Built out of sight (a box over the strip's content area, opacity 0) while the placeholder line stays; when the
    // last step is done the placeholder goes and the whole strip fades in at once (0.12 s): no rows appearing a few at
    // a time, and nothing on the card moves or resizes.
    private const double StepMs = 2.5;

    private static void StartBuild(Card c)
    {
        var s = c.Section;
        Lent.Over(Keep);      // the card before this one is gone
        c.Result = new FillResult();
        var box = new VisualElement { name = "olr-hover-build" };
        box.pickingMode = PickingMode.Ignore;
        var bs = box.style;
        bs.position = Position.Absolute; bs.left = 14; bs.right = 14; bs.top = 8; bs.bottom = 10;   // the section's padding
        bs.opacity = 0f;
        s.Add(box);
        c.Box = box;
        c.Steps = FillSteps(box, c.Values, Keep, 176f, c.Result, true, c.Pool).GetEnumerator();
    }

    private static void RunBuild(Card c, float now)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        long cap = (long)(System.Diagnostics.Stopwatch.Frequency * StepMs / 1000.0);
        bool done = false;
        while (true)
        {
            bool more;
            try { more = c.Steps.MoveNext(); }
            catch (Exception e) { Note2("hover: strip build failed: " + e.Message); more = false; }
            if (!more) { done = true; break; }
            if (System.Diagnostics.Stopwatch.GetTimestamp() - t0 > cap) break;
        }
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Perf.Part("hover-build", ms);
        c.BuildMs += ms; c.BuildFrames++;
        if (ms > c.BuildMax) c.BuildMax = ms;
        if (!done) return;
        c.Steps = null;
        c.BuiltAt = now;
        try
        {
            c.Waiting?.RemoveFromHierarchy();
            c.Box.style.opacity = new StyleFloat(StyleKeyword.Null);
            Fade.In(c.Box, FadeTime, 0f);   // at once if Fade has no room
        }
        catch { }
        if (_notes < 20) Note($"hover: built for {c.Name}: {c.Result?.Desc}, {c.Got}/{c.Asked} values");
    }

    // One line per card (first 12), then every 25th card: how soon it showed and how its strip was built.
    private static int _timeNotes;
    private static double _sumShow, _maxShow, _sumBuild, _maxFrame;
    private static int _timed;

    private static void Timing(Card c, bool closing = false)
    {
        if (c == null || c.Timed) return;
        bool shown = c.ShownAt >= 0;
        bool built = !c.Full || c.BuiltAt >= 0;
        if (!closing && !(shown && built)) return;
        c.Timed = true;
        if (!shown) return;   // closed before it showed: nothing to time
        double show = (c.ShownAt - c.FmShowAt) * 1000.0;
        _timed++; _sumShow += show; if (show > _maxShow) _maxShow = show;
        _sumBuild += c.BuildMs; if (c.BuildMax > _maxFrame) _maxFrame = c.BuildMax;
        string strip = !c.Full ? "one-line strip (league not read yet)"
            : c.BuiltAt >= 0 ? $"strip {c.BuildFrames} frames, {c.BuildMs:0.0} ms, max {c.BuildMax:0.0} ms a frame, done {(c.BuiltAt - c.FmShowAt) * 1000:0} ms"
            : "strip not built (closed first)";
        if (_timeNotes < 8)
        {
            _timeNotes++;
            Out.Line($"hover: card #{c.N} shown {show:0} ms after FM's show ({c.HoldFrames} frames, {c.ShowWhy}); {strip}; aligned: {c.AlignHow ?? "not yet"}");
        }
        else if (_timed % 25 == 0 && _timeNotes < 12)
        {
            _timeNotes++;
            Out.Line($"hover: {_timed} cards: shown {_sumShow / _timed:0} ms after FM's on average ({_maxShow:0} max); strips {_sumBuild / _timed:0.0} ms on average, max {_maxFrame:0.0} ms a frame; jumps {_jumpNotes}");
        }
    }

    // Lines that must print even after the first card's notes have used up Note's budget.
    private static int _notes2;
    private static void Note2(string s) { if (_notes2++ < 16) Out.Line(s); }

    internal sealed class FillResult { public string Desc = ""; }

    // The data strip (header, pizza, two measure columns) for one player's League.Fields values.
    // Used by the hover card (in steps, FillSteps) and by the profile's Performance Data tile (ProfileFill).
    // h = strip height (176 on the hover card). Returns a short description for the log.
    internal static string Fill(VisualElement s, float[] values, List<object> keep, float h = 176f, PeerPool pool = null, float wide = 0f)
    {
        var r = new FillResult();
        foreach (var _ in FillSteps(s, values, keep, h, r, false, pool, wide)) { }
        return r.Desc;
    }

    // The strip in steps: header, pizza, then each column's rows a few at a time. Each step adds to the fixed-height
    // strip only, so nothing on the card moves while it fills.
    // takeaway: the hover card's header (FM's card is 1,156 units wide at 21:9 and 16:9) has room for the best and
    // weakest measure beside the caption; the profile's narrower box does not, so it leaves them to the rows.
    // 22 Dec: the hover card also has its own look, one panel like the tiles above it: "DATA" as their titles are, the two
    // tables without boxes, a thin line between them, rows as tall as the room allows.
    // 23 Dec (owner on the profile: "Also needs some outlier polish", then "Build it as drawn"): there too the tables stand
    // without boxes; the caption is a sentence; "PER 90" is the heading, so a name is the measure alone, whole and at the left
    // (FM's tile centres its texts); every other row is banded, as in the header.
    internal static IEnumerable<bool> FillSteps(VisualElement s, float[] values, List<object> keep, float h, FillResult res, bool takeaway = true, PeerPool pool = null, float wide = 0f)
    {
        int nm = League.Measures.Length;
        pool ??= League.Home;
        values = League.Trusted(values);   // 0.10.14: "Header % 0.0" beside 2.5 headers won is no figure: "-", and never the weakest
        float mins = values[nm + 1];
        var t = Template(values);
        if (t == null) { Lbl(s, "No data template for this player's position.", 12, Muted); res.Desc = "no template"; yield break; }
        int peers = League.Peers(t, pool);
        var w = League.View(t);
        var score = League.Score(t, values, w, pool);

        // Header line: template, peers, minutes; score on the right.
        var head = Row(s);
        var hs = head.style;
        hs.alignItems = Align.Center;
        hs.marginBottom = takeaway ? 6 : 8;
        // 0.8.1 (WTS idea 5): a peer group under 20 says so beside its count (GK had 17 in the 0.7.89 run)
        string tag = Guards.SampleTag(peers);
        if (takeaway) TileTitle(head, "DATA");
        string lens = w != t ? w.Short : ""; int played = float.IsNaN(mins) || float.IsInfinity(mins) ? -1 : (int)mins;
        string none = mins < League.MinMinutes ? $"Under {League.MinMinutes} minutes: no score yet" : "No score";
        var cap = takeaway ? Lbl(head, Guards.DataCaption(t.Short, lens, played, peers, pool.League, pool.Ours, true), 11, Muted)
            : Lbl(head, Sentence(RailFold.On && pool.Ours ? "" : pool.League), 13, Muted);      // 16:9: the league's name ran into "Data score"
        // The line on the profile keeps clear of what stands at its end (28 Dec: "(too few peers)Under 300 minutes: no score yet", cut at
        // the tile's edge): without the league's name where both don't fit, and never past its own room.
        string Sentence(string league)
        {
            string Said(string of) => Guards.ProfileCaption(t.Short, lens, played, peers, of, pool.Ours, League.MinMinutes);
            string end = score != null && mins >= League.MinMinutes ? "Data score 100" : none;
            return wide <= 0f || Sheet.Wide(Said(league), 13) + 12 + Sheet.Wide(end, 12) <= wide - 54f ? Said(league) : Said("");
        }
        var cs0 = cap.style;
        if (!takeaway) { cs0.marginRight = 12; cs0.flexShrink = 1; cs0.minWidth = 0; cs0.whiteSpace = WhiteSpace.NoWrap; cs0.overflow = Overflow.Hidden; cs0.textOverflow = TextOverflow.Ellipsis; }
        if (!takeaway) cs0.unityTextAlign = TextAnchor.MiddleLeft;
        cs0.flexGrow = 1;
        // 0.8.1 (WTS idea 7): the takeaway before the chart: "BEST xA 100 · WEAKEST Shots 23", under the same lens as
        // the score. Left out where the header would run short of room (estimated from the characters: caption at
        // ~6.9 units each, this at ~6.4, the title ~40, the score block ~140, of the ~1,100 the strip has).
        if (takeaway && score != null && mins >= League.MinMinutes)
        {
            var pm = new List<(string Label, int P, int W)>();
            for (int i = 0; i < nm; i++)
            {
                if (w.W[i] == 0) continue;
                float v = values[i];
                var pc = League.Pct(t, i, v, pool);
                if (pc != null) pm.Add((League.Measures[i].Label, pc.Value, w.W[i]));
            }
            var bw = Guards.BestWeakest(pm);
            if (bw != null)
            {
                var b = bw.Value;
                float est = 40 + cap.text.Length * 6.9f + (14 + b.Best.Length + b.Weak.Length + 9) * 6.4f + 14 + 140;
                if (est <= 1040f)
                {
                    var tk = Row(head);
                    var tks = tk.style;
                    tks.flexShrink = 0; tks.marginRight = 16; tks.alignItems = Align.Center;
                    void Part(string text, Color col, bool bold, float gap)
                    {
                        var l = Lbl(tk, text, 11, col, bold);
                        var ls = l.style; ls.whiteSpace = WhiteSpace.NoWrap; ls.marginRight = gap;
                    }
                    Part("BEST", Muted, false, 5); Part($"{b.Best} {b.BestP}", Band(b.BestP), true, 12);
                    Part("WEAKEST", Muted, false, 5); Part($"{b.Weak} {b.WeakP}", Band(b.WeakP), true, 0);
                    res.Desc += $", best {b.Best} {b.BestP}, weakest {b.Weak} {b.WeakP}";
                }
                else if (_takeNotes++ < 3) Note2($"hover: best/weakest left out of the header (caption {cap.text.Length} characters, estimated {est:0} of 1040)");
            }
        }
        if (score != null && mins >= League.MinMinutes)
        {
            Lbl(head, "Data score", takeaway ? 12 : 13, Muted).style.marginRight = 8;
            var big = Lbl(head, score.Value.score.ToString(), 22, Band(score.Value.score), true);
            if (!takeaway) Tip.Add(big, (_, __) => ScoreTip.Of("", t, values, w, pool));   // on the profile; the hover card is itself a tip
        }
        else Lbl(head, none, 12, Muted).style.flexShrink = 0;
        res.Desc = $"{t.Short}{(w != t ? " as " + w.Short : "")}, {peers} peers{(tag.Length > 0 ? " (" + tag + ")" : "")}, score {score?.score.ToString() ?? "-"}" + res.Desc;
        yield return true;

        // Rows of the template, in measure order.
        var rows = new List<(string Label, float V, int? P, int W, int I)>();
        for (int i = 0; i < nm; i++)
        {
            if (w.W[i] == 0) continue;
            float v = values[i];
            rows.Add((League.Measures[i].Label, v, League.Pct(t, i, v, pool), w.W[i], i));
        }
        res.Desc += $", {rows.Count} measures";

        // A strip short enough to stay on screen under FM's card: pizza, then the measures in two bordered columns.
        var body = Row(s);
        var bs = body.style;
        bs.alignItems = Align.FlexStart;
        bs.height = h;
        float k = h / 176f;
        // below the hover card's 176 (a profile box fitted smaller, ProfileFill) the pizza shrinks but its canvas keeps
        // the card's 300 width, so the side labels keep their room
        // the profile: 300 as drawn, so that the names beside it are whole; 240 in the narrower tile of a 16:9 screen (616 inside)
        bool slim = !takeaway && wide > 0f && wide < 700f;
        float kw = takeaway ? Math.Max(k, 1f) : slim ? 0.8f : 1f, reach = 62 * k;
        if (!takeaway) reach = Math.Min(reach, slim ? 60f : 80f);
        var canvas = new VisualElement();
        var cvs = canvas.style;
        cvs.width = 300 * kw; cvs.height = h; cvs.flexShrink = 0;
        body.Add(canvas);
        string peerText = Guards.PeerPhrase(peers, t.Short, pool.League, pool.Ours, League.MinMinutes);
        Tip.Info Says(int i) => PctTip(rows[i].Label + " / 90".Substring(rows[i].Label.EndsWith("%") || rows[i].Label == "Clean sheets" ? 5 : 0), rows[i].V, rows[i].P, peerText,
            League.Middle(t, rows[i].I, pool));
        var glow = new Glow();
        Pizza(canvas, rows.Select(r => (r.Label, r.P)).ToList(), new Vector2(150 * kw, h / 2f), reach, keep, h > 190 ? 10.5f : 10f, Says, 11f, null, glow, s, mid: rows.Select(x => League.MedianAt(t, x.I, pool)).ToArray());      // 0.15: on the profile too "Headers won" ran into "xA"
        yield return true;

        int per = Math.Min(Math.Max(7, (int)((h - 22) / 21)), (rows.Count + 1) / 2);
        // A1214-D09 (Gate A2: GK profile, 4 measures in two half-empty columns): a short template gets ONE table
        // across the width, taller rows and a percentile bar in each row, so the strip is used edge to edge.
        bool few = rows.Count > 0 && rows.Count <= 6;
        float rowH = 21;
        if (few) { per = rows.Count; rowH = Mathf.Clamp((h - 24) / rows.Count, 21f, takeaway ? 38f : 34f); }
        else if (per > 0) rowH = Mathf.Clamp(Mathf.Floor((h - 22) / per * 2f) / 2f, 21f, 31f);
        float inL = takeaway ? 2 : slim ? 5 : 8, inR = inL, valueW = slim ? 40 : 50;
        for (int col = 0; per > 0 && col * per < rows.Count && col < 2; col++)
        {
            var table = new VisualElement();
            var ts = table.style;
            ts.flexGrow = 1;
            ts.flexBasis = 0;
            ts.overflow = Overflow.Hidden;
            if (takeaway)
            {
                ts.marginLeft = col == 0 ? 20 : 14;
                if (col > 0) { ts.alignSelf = Align.Stretch; ts.borderLeftWidth = 1; ts.borderLeftColor = Rule; ts.paddingLeft = 15; }
            }
            else
            {
                ts.marginLeft = slim ? 10 : 14;
            }
            body.Add(table);
            var th = Row(table);
            var ths = th.style;
            ths.height = 22; ths.alignItems = Align.Center;
            ths.paddingLeft = inL; ths.paddingRight = inR;
            var h1 = Lbl(th, takeaway ? "Measure" : "Per 90", 11, Muted); var h1s = h1.style; h1s.flexGrow = 1; h1s.unityTextAlign = TextAnchor.MiddleLeft;
            var h2 = Lbl(th, "Value", 11, Muted); var h2s = h2.style; h2s.width = valueW; h2s.unityTextAlign = TextAnchor.MiddleRight; h2s.marginRight = 8;
            var h3 = Lbl(th, "PCT", 10.5f, Muted); var h3s = h3.style; h3s.width = 30; h3s.unityTextAlign = TextAnchor.MiddleCenter;
            int done = 0;
            foreach (var r in rows.Skip(col * per).Take(per))
            {
                var tr = Row(table);
                var trs = tr.style;
                trs.height = rowH;
                trs.alignItems = Align.Center;
                trs.paddingLeft = inL; trs.paddingRight = inR;
                if (takeaway || done == 0) { trs.borderTopWidth = 1; trs.borderTopColor = Rule; }
                if (!takeaway && done % 2 == 1) trs.backgroundColor = Banded;
                int at = col * per + done;
                glow.Row(r.Label, tr, () => { var q = Says(at); q.Place = Glow.Clear(s, tr); return q; });
                bool per90 = !(r.Label.EndsWith("%") || r.Label == "Clean sheets");
                var n = Lbl(tr, takeaway && per90 ? r.Label + " / 90" : r.Label, takeaway || slim ? 12 : 13, Soft);
                var ns = n.style;
                ns.unityTextAlign = TextAnchor.MiddleLeft; ns.whiteSpace = WhiteSpace.NoWrap;
                ns.flexGrow = 1;
                if (r.W >= 3) ns.color = Text;
                // 0.8.1 (WTS idea 6): every peer as a dot, their median as a dotted line, the player in magenta. The name keeps
                // 150 (the longest, "Interceptions / 90", needs about 120) and the strip takes what is left; a row too
                // narrow for it (a 16:9 profile) draws nothing there.
                var spread = takeaway || few ? League.Spread(t, r.I, pool) : null;      // the profile's two tables have the room for the names
                if (spread != null && Guards.Strip(spread, r.V, League.Measures[r.I].LowerIsBetter, out var dots, out var med, out var me))
                {
                    ns.flexGrow = 0; ns.width = 150; ns.flexShrink = 1;
                    var strip = new VisualElement();
                    var sts = strip.style;
                    sts.flexGrow = 1; sts.flexShrink = 1; sts.flexBasis = 0; sts.minWidth = 0;
                    sts.height = Math.Min(rowH, 14f); sts.marginLeft = 8; sts.marginRight = 10;
                    strip.pickingMode = PickingMode.Ignore;
                    tr.Add(strip);
                    DistStrip(strip, dots, med, me, keep);
                    if (_stripNotes++ < 2) Note2($"hover: peer strips in the data rows ({dots.Length} {t.Short} peers for {League.Measures[r.I].Label}, median at {med:0.00}, player at {me:0.00} of the strip)");
                }
                else if (few)
                {
                    // name, then the percentile bar filling the middle of the row
                    ns.flexGrow = 0; ns.width = 150; ns.flexShrink = 0;
                    var track = new VisualElement();
                    var tks = track.style;
                    tks.flexGrow = 1; tks.height = 6; tks.marginLeft = 10; tks.marginRight = 14;
                    tks.backgroundColor = Hex(Olr.Lifted);
                    tks.borderTopLeftRadius = 3; tks.borderTopRightRadius = 3; tks.borderBottomLeftRadius = 3; tks.borderBottomRightRadius = 3;
                    if (r.P != null)
                    {
                        var fill = new VisualElement();
                        var fs = fill.style;
                        fs.height = 6;
                        fs.width = Length.Percent(Mathf.Max(r.P.Value, 2));
                        fs.backgroundColor = Band(r.P.Value);
                        fs.borderTopLeftRadius = 3; fs.borderTopRightRadius = 3; fs.borderBottomLeftRadius = 3; fs.borderBottomRightRadius = 3;
                        track.Add(fill);
                    }
                    tr.Add(track);
                }
                var v = Lbl(tr, Num(r.V), 12, r.P == null ? Text : Band(r.P.Value), true);
                var vs = v.style;
                vs.width = valueW; vs.unityTextAlign = TextAnchor.MiddleRight; vs.marginRight = 8;
                var b = Lbl(tr, r.P?.ToString() ?? "-", 11, Deep, true);
                var bst = b.style;
                bst.width = 30; bst.height = 16; bst.unityTextAlign = TextAnchor.MiddleCenter;
                bst.backgroundColor = r.P == null ? Hex(Olr.Edge) : Band(r.P.Value);
                bst.borderTopLeftRadius = 3; bst.borderTopRightRadius = 3; bst.borderBottomLeftRadius = 3; bst.borderBottomRightRadius = 3;
                if (++done % 3 == 0) yield return true;
            }
            yield return true;
        }
    }

    private static int _stripNotes, _takeNotes;

    // One row's peer strip (Guards.Strip places, 0..1 with better to the right): a faint line, the stretch between the
    // median and the player tinted in the scale's good (better than the median) or low (worse), the peers as small slate dots, the
    // median as a dotted line and the player as a white dot. Under 40 units wide it draws nothing.
    private static void DistStrip(VisualElement e, float[] dots, float med, float me, List<object> keep)
    {
        var dot = new Color(0.541f, 0.584f, 0.647f, 0.6f);      // #8A95A5
        var pop = Text;                                         // the player: white, so the dot never reads as good or bad
        KeyFindings.Paint(e, (p, rc) =>
        {
            float w = rc.width, hh = rc.height;
            if (w < 40f || hh < 6f) return;
            const float pad = 4f;
            float y = hh / 2f, span = w - 2 * pad;
            float X(float t) => pad + t * span;
            p.fillColor = Track;
            p.BeginPath(); p.MoveTo(new Vector2(pad, y - 1f)); p.LineTo(new Vector2(w - pad, y - 1f)); p.LineTo(new Vector2(w - pad, y + 1f)); p.LineTo(new Vector2(pad, y + 1f)); p.ClosePath(); p.Fill();
            if (me >= 0f)
            {
                float a = X(Math.Min(med, me)), b = X(Math.Max(med, me));
                if (b - a >= 1f)
                {
                    p.fillColor = Hex(me >= med ? Scale.Good : Scale.Low, 0.55f);
                    p.BeginPath(); p.MoveTo(new Vector2(a, y - 2f)); p.LineTo(new Vector2(b, y - 2f)); p.LineTo(new Vector2(b, y + 2f)); p.LineTo(new Vector2(a, y + 2f)); p.ClosePath(); p.Fill();
                }
            }
            // the peers as small diamonds in ONE path and one fill (a circle each was ~600 arcs a card), one per
            // half unit: peers on the same spot are one dot
            p.fillColor = dot;
            p.BeginPath();
            float last = float.NegativeInfinity;
            foreach (var d in dots)
            {
                float x = Mathf.Round(X(d) * 2f) / 2f;
                if (x == last) continue;
                last = x;
                p.MoveTo(new Vector2(x, y - 2f)); p.LineTo(new Vector2(x + 2f, y)); p.LineTo(new Vector2(x, y + 2f)); p.LineTo(new Vector2(x - 2f, y)); p.ClosePath();
            }
            p.Fill();
            KeyFindings.Dotted(p, new Vector2(X(med), y - Math.Min(6f, y - 1f)), new Vector2(X(med), y + Math.Min(6f, y - 1f)), Text, 2f, 3.4f);
            if (me >= 0f)
            {
                p.fillColor = Deep;
                p.BeginPath(); p.Arc(new Vector2(X(me), y), 4.6f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                p.fillColor = pop;
                p.BeginPath(); p.Arc(new Vector2(X(me), y), 3.6f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
            }
        }, keep);
    }

    internal static string Num(float v) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : Mathf.Abs(v) >= 100 ? v.ToString("0", CultureInfo.InvariantCulture)
        : Mathf.Abs(v) < 1 && v != 0 ? v.ToString("0.00", CultureInfo.InvariantCulture) : v.ToString("0.0", CultureInfo.InvariantCulture);

    // wide: how wide a name is as FM draws it, where that was measured; else it is estimated, on the wide side
    internal static void Pizza(VisualElement canvas, List<(string Label, int? P)> slices, Vector2 c, float R, List<object> keep = null, float labelSize = 10f, Func<int, Tip.Info> tip = null, float split = 0f, Func<string, float> wide = null,
        Glow glow = null, VisualElement panel = null, string[] keys = null, float[] mid = null, uint[] ink = null)      // mid: where each slice's median stands, 0 to 1: a dotted line; ink: colours of another scale (attributes)
    {
        int n = slices.Count;
        if (n == 0) return;
        tip ??= i => PctTip(slices[i].Label, null, slices[i].P, null);
        float step = 360f / n, r0 = 8f;
        var ps = slices.Select(x => x.P ?? 0).ToArray();
        // what lights up under the mouse: the slice, its name and, with glow, its row in the table beside it. panel: what the tip keeps clear of
        glow ??= new Glow(); keep ??= Keep;
        var pie = new Pie
        {
            X = c.x, Y = c.y, Core = r0, R = R, Keys = keys ?? slices.Select(x => x.Label).ToArray(), Ink = ink ?? ps.Select(q => Scale.Band(q)).ToArray(),
            Reach = slices.Select(x => x.P == null ? 0f : r0 + (R - r0) * Mathf.Max(x.P.Value, 3) / 100f).ToArray(),
        };
        Rect[] rects = null;
        glow.Slices(canvas, () => pie, keep);
        var place = panel != null ? Glow.Clear(panel, canvas) : Glow.Beside(canvas, () => pie);
        Tip.Add(canvas, (lp, rect) =>
        {
            int i = pie.At(lp.x, lp.y);
            if (i < 0 && rects != null) i = Array.FindIndex(rects, q => q.Contains(lp));
            if (i < 0) return null;
            var info = tip(i); info.Place = place;
            return glow.Of(info, pie.Keys[i]);
        });
        Action<MeshGenerationContext> draw = ctx =>
        {
            try
            {
                var p = ctx.painter2D;
                WheelGround.Draw(new ClubView.Pen(p), c.x, c.y, R, n, 0f, r0);
                for (int i = 0; i < n; i++)
                {
                    float a0 = -90 + i * step + 0.8f, a1 = -90 + (i + 1) * step - 0.8f;
                    if (slices[i].P == null) continue;      // no figure: no wedge, not a red one
                    Sector(p, c, r0, r0 + (R - r0) * Mathf.Max(ps[i], 3) / 100f, a0, a1, ink != null ? Hex(ink[i]) : Band(ps[i]));
                    if (mid != null && !float.IsNaN(mid[i])) KeyFindings.DottedArc(p, c, r0 + (R - r0) * mid[i], a0, a1, KeyFindings.MedianInk);
                }
                p.fillColor = Deep;
                p.BeginPath();
                p.Arc(c, r0, Angle.Degrees(0), Angle.Degrees(360));
                p.Fill();
            }
            catch { }
        };
        canvas.generateVisualContent = Lent.Brush(draw, keep);
        canvas.MarkDirtyRepaint();

        // 0.7.59 (owner 19:56: "Pass %" ran into "Passes"): labels placed by PizzaLabels, which keeps them apart,
        // off the pizza and inside the canvas.
        var mids = new float[n]; var sizes = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            mids[i] = (-90 + (i + 0.5f) * step) * Mathf.Deg2Rad;
            sizes[i] = new Vector2(wide != null ? wide(slices[i].Label) : PizzaLabels.TextW(slices[i].Label, labelSize), labelSize * 1.3f);
        }
        float cw = canvas.style.width.value.value, chh = canvas.style.height.value.value;
        rects = PizzaLabels.Place(c, R, 8f, mids, sizes, new Rect(0, 0, cw > 0 ? cw : c.x * 2, chh > 0 ? chh : c.y * 2), split);
        for (int i = 0; i < n; i++)
        {
            float cs = Mathf.Cos(mids[i]);
            if (split > 0f && PizzaLabels.Beside(cs)) cs = Mathf.Sign(cs);   // these two stand on the middle line's side
            var l = Lbl(canvas, slices[i].Label, labelSize, Soft);
            l.style.position = Position.Absolute;
            l.style.left = rects[i].x; l.style.top = rects[i].y;
            l.style.width = rects[i].width; l.style.height = rects[i].height;
            l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = cs > 0.3f ? TextAnchor.MiddleLeft : cs < -0.3f ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter;
            glow.Words(pie.Keys[i], l, Soft, Hex(Olr.White));
        }
    }

    // Hover tip for a percentile slice: the measure, the player's value and percentile among the peers.
    internal static Tip.Info PctTip(string label, float? value, int? p, string peers, Guards.Mids? all = null)
    {
        var info = new Tip.Info { Title = label, Accent = p == null ? Hex(Olr.Edge) : Band(p.Value) };
        var col = p == null ? Text : Band(p.Value);
        if (value.HasValue) info.Row("Value", float.IsNaN(value.Value) || float.IsInfinity(value.Value) ? "-" : Num(value.Value), col);
        info.Row("Percentile", p == null ? "-" : Tip.Ord(p.Value) + " percentile", col);
        if (all is { } m) info.Row("Median", Num((float)m.Mid)).Row("Mean", Num((float)m.Mean));
        if (!string.IsNullOrEmpty(peers)) info.Note = "Against " + peers;
        return info;
    }

    private static void Sector(Painter2D p, Vector2 c, float r0, float r1, float a0, float a1, Color col)
    {
        p.fillColor = col;
        p.BeginPath();
        p.Arc(c, r0, Angle.Degrees(a0), Angle.Degrees(a1));
        p.Arc(c, r1, Angle.Degrees(a1), Angle.Degrees(a0), ArcDirection.CounterClockwise);
        p.ClosePath();
        p.Fill();
    }

    private static VisualElement Row(VisualElement parent)
    {
        var r = new VisualElement();
        r.style.flexDirection = FlexDirection.Row;
        r.pickingMode = PickingMode.Ignore;
        parent.Add(r);
        return r;
    }

    // A title as FM's tiles have theirs (font, size) in the skin's title colour: from the classes, so nothing is set here.
    private static void TileTitle(VisualElement parent, string text)
    {
        var l = new Label(text);
        l.AddToClassList("thematic-sm"); l.AddToClassList("tile-title-color");
        var st = l.style;
        st.marginLeft = 0; st.marginRight = 8; st.marginTop = 0; st.marginBottom = 0;
        st.paddingLeft = 0; st.paddingRight = 0; st.paddingTop = 0; st.paddingBottom = 0;
        st.flexShrink = 0;
        l.pickingMode = PickingMode.Ignore;
        parent.Add(l);
    }

    // 0.7.63: the style object is fetched once (each .style is an interop wrapper of its own)
    private static Label Lbl(VisualElement parent, string text, float size, Color col, bool bold = false)
    {
        var l = new Label(text ?? "");
        var st = l.style;
        st.fontSize = size;
        st.color = col;
        st.marginLeft = 0; st.marginRight = 0; st.marginTop = 0; st.marginBottom = 0;
        st.paddingLeft = 0; st.paddingRight = 0; st.paddingTop = 0; st.paddingBottom = 0;
        if (bold) st.unityFontStyleAndWeight = FontStyle.Bold;
        l.pickingMode = PickingMode.Ignore;
        parent.Add(l);
        return l;
    }

    private static void Note(string s)
    {
        if (_notes++ < 16) Out.Line(s);   // 0.7.63: 16 (timing lines have their own cap; log budget)
    }

    // 0.7.69: a failed read is one short line (an IL2CPP exception's message carries its whole stack: 8 lines each in
    // the 0.7.68 log), with its own cap.
    private static int _readNotes;
    internal static string FirstLine(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int i = s.IndexOfAny(new[] { '\r', '\n' });
        return i < 0 ? s : s.Substring(0, i);
    }
}
