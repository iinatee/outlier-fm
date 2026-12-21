using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Contract and transfer talks (Nathan 21 Dec 22:09 "Negotiation screens need major work also", 22:46 "Build them like this"):
// the page is one sheet, laid out by negotiation.py: a header with the player's picture, FM's terms on the left, and on the
// right, in place of one of FM's small tiles, the figures the decision turns on:
//  * contract: the squad's wages by playing time with the offer among them, what the contract costs each season, and the
//    player beside our own players of the position; the wage budget along the bottom;
//  * transfer: the fee against the player's value, our budget and the Director of Football's opening bid, the player's wage
//    among ours, the same comparison; the transfer budget along the bottom.
// Read only. The terms are read off FM's own fields a few times a second, so the figures follow the offer as it is changed;
// amounts the page doesn't show are written by FM into hidden texts of the header (olr-fig-*). The sums are OfferFigures.
// Each part is drawn again only when what it shows has changed, one part a frame. A fault takes the panel away for the
// session and FM's own tile shows again. [Views] Negotiation.
internal static class Negotiation
{
    private const string ContractTile = "Contract Negotiation Other Info Block", TransferTile = "Transfer Offer Information Block";
    private const string ContractTerms = "Contract Negotiation Contents Block", TransferTerms = "Transfer Offer Terms Block";
    private const float MinW = 900f, MinH = 520f, FootH = 64f, LeftW = 460f, Pad = 24f, PlotW = LeftW - 2 * Pad;
    private const int MaxRungs = 8, MaxPeers = 3, Measures = 5;

    public static bool Wants(string nm) => nm == ContractTile || nm == TransferTile;

    private static readonly Color Heading = Hex(0x9DB9DA), Steel = Hex(0x4F6C8E), Bar = Hex(0x6F89A8), Mark = Hex(0x8FA6C2), Join = Hex(0x4A5A6E), Mine = Hex(0x9DB9DA, 0.09f), Hair = Hex(0xE3E8EE, 0.08f), Ink = Hex(0x0B1016);

    // ---- one part of the panel: what it shows as text (Key), and how it is drawn when that has changed
    private sealed class Part
    {
        public VisualElement Box;
        public Func<string> Key;
        public Action<VisualElement> Draw;
        public string Shown;
        public readonly List<object> Keep = new();
    }

    // ---- a player's figures
    private sealed class Person
    {
        public string Name = "";
        public float[] Values;
        public float Age = float.NaN, Rating = float.NaN;
        public League.Template T;
        public int Asked, Got;
        public float Minutes => Values == null ? float.NaN : Values[League.Measures.Length + 1];
        public bool Rated => Minutes >= League.MinMinutes;
    }

    private sealed class Pay
    {
        public string Name, Wage = "", Status = "";
        public Il2CppSystem.Object Obj;
        public double Rank = double.NaN;
        public int Got;
    }

    private static VisualElement _tile, _terms, _head, _grid, _host, _root, _sheet;
    private static bool _contract, _broken, _hid;
    private static readonly List<Part> Parts = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), PayHandles = new();
    private static readonly List<VisualElement> Hidden = new();
    private static float _next, _since, _talkAt, _askedAt;
    private static int _notes;
    private static string _noteKey = "";

    // what the page shows now
    private static Person _who;
    private static string _status = "", _wage = "", _loyalty = "", _agent = "", _length = "", _rise = "", _cost = "", _now = "", _average = "", _before = "", _after = "";
    private static string _fee = "", _value = "", _budget = "", _feeCost = "", _club = "", _bid = "", _bidder = "";
    private static bool _loan, _buying = true;

    private static void Note(string s) { if (_notes++ < 40) Out.Line("negotiation: " + s); }

    public static void Notice(VisualElement tile)
    {
        if (_broken) return;
        if (_tile != null && _tile.Pointer == tile.Pointer && _tile.panel != null) return;
        // both pages of a contract's talks can be in the tree: the one with no size yet waits its turn
        if (_tile != null && _tile.panel != null && _root != null && _root.worldBound.width > 1) return;
        Drop();
        _tile = tile;
        _contract = tile.name == ContractTile;
        _since = Time.realtimeSinceStartup;
        _next = 0;
    }

    public static void NewSave() { Drop(); Pays.Clear(); PayAsk.Clear(); Fm.Release(PayHandles); _paysOf = -1; }

    private static void Drop()
    {
        Fm.Release(Handles);
        try { _root?.RemoveFromHierarchy(); } catch { }
        try { _sheet?.RemoveFromHierarchy(); } catch { }
        try { _grid?.RemoveFromClassList("olr-neg-on"); } catch { }
        foreach (var h in Hidden) try { h.style.display = StyleKeyword.Null; } catch { }
        Hidden.Clear(); Parts.Clear(); Spots.Clear();
        _tile = _terms = _head = _grid = _host = _root = _sheet = null;
        _who = null; _hid = false; _placed = default; _noteKey = "";
        _status = _wage = _loyalty = _agent = _length = _rise = _cost = _now = _average = _before = _after = "";
        _fee = _value = _budget = _feeCost = _club = _bid = _bidder = "";
        _loan = false; _buying = true;
    }

    public static void Tick(float now)
    {
        if (_tile == null) return;
        try
        {
            if (_tile.panel == null) { Drop(); return; }
            AskPays(now);
            if (now < _next) return;
            _next = now + 0.25f;
            if (_root != null && (_root.panel == null || _sheet.panel == null)) { var t = _tile; bool c = _contract; Drop(); _tile = t; _contract = c; _since = now; return; }
            if (!Place(now)) return;
            Read(now);
            if (now - _since < 0.3f) return;   // FM's fields fill in over the first moments
            foreach (var p in Parts)
            {
                string k = p.Key();
                if (k == p.Shown) continue;
                p.Box.Clear(); p.Keep.Clear();
                p.Draw(p.Box);
                p.Shown = k;
                _next = 0;   // the next part in the next frame
                return;
            }
            if (!_hid) Show();
        }
        catch (Exception e)
        {
            _broken = true;
            Drop();
            Out.Line("negotiation: off for this session: " + Hover.FirstLine(e.ToString()));
        }
    }

    // ---- the page ------------------------------------------------------------------------------------------------------

    private static Rect _placed;

    private static VisualElement Child(VisualElement e, string name)
    {
        for (int i = 0; i < e.hierarchy.childCount; i++) { var c = e.hierarchy[i]; if (c.name == name) return c; }
        return null;
    }

    // The tile has the size negotiation.py gives it (FM's own layouts have it small: nothing is done there), with the terms
    // and the header beside it. The sheet lies under all three.
    private static bool Place(float now)
    {
        var r = _tile.layout;
        if (float.IsNaN(r.width) || r.width < MinW || r.height < MinH)
        {
            if (_root == null && now - _since > 5f && _noteKey != "small") { _noteKey = "small"; Note($"{(_contract ? "contract" : "transfer")} tile is {r.width:0}x{r.height:0}: FM's own layout, nothing added"); }
            return false;
        }
        if (_grid == null)
        {
            var g = _tile.hierarchy.parent;
            for (int up = 0; g != null && up < 4; up++, g = g.hierarchy.parent)
            {
                var t = Child(g, _contract ? ContractTerms : TransferTerms);
                if (t == null) continue;
                _grid = g; _terms = t;
                _head = Child(g, _contract ? "ContractNegotiationPlayerHeaderWithPatience" : "Transfer Offer Status Block");
                break;
            }
            if (_grid == null || _head == null) { if (_noteKey != "grid") { _noteKey = "grid"; Note($"the terms {(_terms == null ? "not found" : "found")}, the header {(_head == null ? "not found" : "found")}"); } _grid = null; return false; }
            _host = _grid.hierarchy.parent;
            if (_host == null) { _grid = null; return false; }
        }
        if (_root == null) Mount();
        Rect a = _head.layout, b = _terms.layout, g0 = _grid.layout;
        if (float.IsNaN(a.width) || float.IsNaN(b.width) || a.width < MinW) return false;
        float x = Mathf.Min(a.xMin, b.xMin), y = a.yMin, x1 = Mathf.Max(a.xMax, r.xMax), y1 = Mathf.Max(b.yMax, r.yMax);
        var sheet = new Rect(g0.x + x, g0.y + y, x1 - x, y1 - y);
        if (sheet != _placed)
        {
            _placed = sheet;
            var s = _sheet.style;
            s.left = sheet.x; s.top = sheet.y; s.width = sheet.width; s.height = sheet.height;
            var inset = _sheet.hierarchy[0].style;   // the darker ground under the figures
            inset.left = r.xMin - x; inset.top = a.yMax - y; inset.right = 0; inset.bottom = 0;
            var foot = _sheet.hierarchy[1].style;
            foot.left = 0; foot.right = 0; foot.bottom = 0; foot.height = FootH;
            var line = _sheet.hierarchy[2].style;
            line.left = 0; line.right = 0; line.top = a.yMax - y; line.height = 1;
            Note($"{(_contract ? "contract" : "transfer")} sheet {sheet.width:0}x{sheet.height:0} at {sheet.x:0},{sheet.y:0}; figures {r.width:0}x{r.height:0}");
        }
        return true;
    }

    private static VisualElement Block(VisualElement parent, Color bg)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        e.style.position = Position.Absolute;
        e.style.backgroundColor = bg;
        parent.hierarchy.Add(e);
        return e;
    }

    private static void Mount()
    {
        _sheet = new VisualElement { name = "olr-neg-sheet", pickingMode = PickingMode.Ignore };
        _sheet.style.position = Position.Absolute;
        _sheet.style.backgroundColor = Base;
        _sheet.style.overflow = Overflow.Hidden;
        Border(_sheet, 1f, Line); Radius(_sheet, 9);
        var inset = Block(_sheet, Hex(0x10171F));
        inset.style.borderLeftWidth = 1; inset.style.borderLeftColor = Line;
        var foot = Block(_sheet, Hex(0x1A232E));
        foot.style.borderTopWidth = 1; foot.style.borderTopColor = Line;
        Block(_sheet, Line);
        _sheet.style.display = DisplayStyle.None;
        _host.hierarchy.Insert(_host.hierarchy.IndexOf(_grid), _sheet);

        _root = new VisualElement { name = "olr-negotiation" };
        var s = _root.style;
        s.position = Position.Absolute; s.left = 0; s.top = 0; s.right = 0; s.bottom = 0;
        s.color = Text;
        s.opacity = 0;   // until every part is drawn
        var main = KeyFindings.Row(_root);
        main.style.flexGrow = 1; main.style.flexShrink = 1; main.style.minHeight = 0;
        var left = Col(main, LeftW);
        var right = Col(main, 0);
        right.style.borderLeftWidth = 1; right.style.borderLeftColor = Hair;
        var bottom = KeyFindings.Row(_root);
        bottom.style.height = FootH; bottom.style.flexShrink = 0; bottom.style.alignItems = Align.Center;
        bottom.style.paddingLeft = Pad; bottom.style.paddingRight = 20;
        if (_contract)
        {
            Add(left, LadderKey, LadderDraw);
            Add(left, SeasonKey, SeasonDraw);
            Add(right, TableKey, TableDraw);
            Add(bottom, WageFootKey, WageFootDraw, true);
        }
        else
        {
            Add(left, FeeKey, FeeDraw);
            Add(left, LadderKey, LadderDraw);
            Add(right, TableKey, TableDraw);
            Add(bottom, FeeFootKey, FeeFootDraw, true);
        }
        _tile.hierarchy.Add(_root);
    }

    private static VisualElement Col(VisualElement parent, float w)
    {
        var c = new VisualElement();
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; }
        c.style.paddingLeft = Pad; c.style.paddingRight = Pad;
        c.style.overflow = Overflow.Hidden;
        parent.Add(c);
        return c;
    }

    private static void Add(VisualElement parent, Func<string> key, Action<VisualElement> draw, bool foot = false)
    {
        var box = new VisualElement();
        box.style.flexShrink = 0;
        if (foot) { box.style.flexGrow = 1; box.style.flexDirection = FlexDirection.Row; box.style.alignItems = Align.Center; }
        parent.Add(box);
        Parts.Add(new Part { Box = box, Key = key, Draw = draw });
    }

    // All parts drawn: FM's own contents of the tile go, the sheet comes, once.
    private static void Show()
    {
        _hid = true;
        for (int i = 0; i < _tile.hierarchy.childCount; i++)
        {
            var c = _tile.hierarchy[i];
            if (c.Pointer == _root.Pointer) continue;
            c.style.display = DisplayStyle.None;
            Hidden.Add(c);
        }
        _grid.AddToClassList("olr-neg-on");
        _sheet.style.display = DisplayStyle.Flex;
        _root.style.opacity = 1;
        Fade.Reveal(_root, 0.16f);
        Note($"shown: wage {_wage}, length {_length}, rise {_rise}, status {_status}, cost {_cost} / {_now} / {_average}, budget {_before} -> {_after}; fee {_fee}, value {_value}, our budget {_budget}, cost {_feeCost}, bid {_bid}, loan {_loan}, buying {_buying}; {Pays.Count(p => p.Wage != "")} of {Pays.Count} wages, {Pays.Count(p => !double.IsNaN(p.Rank))} ranked");
    }

    // ---- reading -------------------------------------------------------------------------------------------------------

    // The texts under an element, in order (hidden ones too)
    private static IEnumerable<string> TextsIn(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 30) yield break;
        var t = e.TryCast<TextElement>();
        if (t != null) { var s = Fm.Text(t.text ?? "") ?? ""; if (s.Length > 0) yield return s; }
        for (int i = 0; i < e.hierarchy.childCount; i++) foreach (var s in TextsIn(e.hierarchy[i], depth + 1)) yield return s;
    }

    private static readonly Dictionary<string, VisualElement> Spots = new();
    private static VisualElement Spot(VisualElement under, string name)
    {
        if (under == null) return null;
        if (Spots.TryGetValue(name, out var e) && e != null) { try { if (e.panel != null) return e; } catch { } }
        e = under.Q(name, (string)null);
        Spots[name] = e;
        return e;
    }

    // An amount as FM shows it in one of its fields: the text with a currency sign (the field also holds the bare number)
    private static string MoneyIn(VisualElement e)
    {
        foreach (var s in TextsIn(e)) if (OfferFigures.Sign(s) != "" && OfferFigures.Money(s, out _, out _)) return s;
        return "";
    }

    private static string Fig(string name)
    {
        foreach (var s in TextsIn(Spot(_head, name))) return s;
        return "";
    }

    private static string Fact(string name)
    {
        var c = Spot(_head, name);
        if (c == null || c.hierarchy.childCount < 2) return "";
        foreach (var s in TextsIn(c.hierarchy[1])) return s;
        return "";
    }

    private static void Read(float now)
    {
        string name = "";
        foreach (var s in TextsIn(Spot(_head, "olr-neg-who"))) { name = s; break; }
        if (name != "" && (_who == null || _who.Name != name)) { if (!Out.Names) Out.AddPrivate(new[] { name }); AskWho(name, now); }
        if (_contract)
        {
            _wage = MoneyIn(Spot(_terms, "wage-term"));
            _loyalty = MoneyIn(Spot(_terms, "loyalty-bonus-term"));
            _agent = MoneyIn(Spot(_terms, "agent-fee-term"));
            _length = "";
            foreach (var s in TextsIn(Spot(_terms, "contract-length-term"))) if (OfferFigures.Length(s, out _, out _)) { _length = s; break; }
            _cost = Fig("olr-fig-cost"); _now = Fig("olr-fig-now"); _average = Fig("olr-fig-average"); _before = Fig("olr-fig-before"); _after = Fig("olr-fig-after");
            _rise = Fig("olr-fig-rise");
            if (double.IsNaN(OfferFigures.Percent(_rise)))
            {
                // the only bare percentage in the list of clauses is the yearly rise
                var all = TextsIn(Spot(_terms, "add-on-list")).Where(s => s.Length <= 6 && s.EndsWith("%") && !double.IsNaN(OfferFigures.Percent(s))).ToList();
                _rise = all.Count == 1 ? all[0] : "";
            }
            return;
        }
        _wage = Fact("olr-fact-wage");
        _value = Fact("olr-fact-transfer-value");
        _club = Fact("olr-fact-club");
        if (_status == "") _status = Fact("olr-fact-playing-time");
        _loan = On(Spot(_terms, "loan-offer-contents-visible"));
        _fee = _loan ? "" : MoneyIn(Spot(_terms, "transfer-base-clauses-list"));
        _feeCost = _loan ? "" : MoneyIn(Spot(_terms, "Text_TransferCostValue"));
        _budget = MoneyIn(Spot(_head, "olr-fig-budget"));
        if (_budget == "") _budget = MoneyIn(Spot(_head, "olr-fig-budget-buyer"));
        if (now >= _talkAt) { _talkAt = now + 1f; ReadBid(); }
    }

    private static bool On(VisualElement e) => e != null && e.resolvedStyle.display != DisplayStyle.None && e.worldBound.height > 1;

    // The Director of Football's opening bid, from the talks beside the page ("My starting point would be £11.25M up
    // front..."). In English only: elsewhere the mark is left out.
    private const string BidWords = "starting point would be";
    private static void ReadBid()
    {
        var top = _host;
        for (int up = 0; top != null && up < 30 && top.name != "CardRoot"; up++) top = top.hierarchy.parent;
        var talk = Spot(top, "SpeakToContainer");
        if (talk == null) return;
        string first = "";
        _bid = _bidder = "";
        foreach (var s in TextsIn(talk))
        {
            if (first == "") first = s;
            int i = s.IndexOf(BidWords, StringComparison.OrdinalIgnoreCase);
            if (i < 0) continue;
            var rest = s.Substring(i + BidWords.Length).Trim().Split(' ')[0].TrimEnd('.', ',');
            if (!OfferFigures.Money(rest, out _, out _)) continue;
            _bid = rest; _bidder = first.Length is > 0 and < 24 ? OfferFigures.Surname(first) : "Suggested";
            return;
        }
    }

    private static readonly string[] Ratings = { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" };

    // The player's statistics: from the squad read when he is ours, else asked from FM as the comparison screen's are.
    private static void AskWho(string name, float now)
    {
        Fm.Release(Handles);
        Spots.Clear();
        var fields = League.Fields;
        var w = _who = new Person { Name = name, Values = Enumerable.Repeat(float.NaN, fields.Length).ToArray() };
        _status = "";
        _askedAt = now;
        var from = Spot(_head, "olr-neg-head");
        string where = null;
        var src = from == null ? null : Fm.Context(from, "person", out where, true) ?? Fm.Context(from, "player", out where, true);
        src ??= Fm.Context(_tile, "player", out where, true);
        if (src == null) { Note("no player above the header: no statistics"); return; }
        void Q(string path, Action<TypedValue> sink)
        {
            w.Asked++;
            bool done = false;
            try { Handles.Add(Fm.Request(src, path, v => { if (!done) { done = true; w.Got++; } try { sink(v); } catch { } })); } catch { w.Got++; }
        }
        for (int i = 0; i < fields.Length; i++) { int fi = i; Q(fields[i], v => { float x = (float)(Fm.Num(v) ?? double.NaN); w.Values[fi] = float.IsNaN(x) ? float.NegativeInfinity : x; }); }
        Q("Age", v => w.Age = (float)(Fm.Num(v) ?? double.NaN));
        foreach (var p in Ratings) Q(p, v => { var x = Fm.Num(v); if (x != null && !double.IsNaN(x.Value) && float.IsNaN(w.Rating)) w.Rating = (float)x.Value; });
        // the playing time on offer; without one, the present contract's
        if (_contract)
            foreach (var p in new[] { "ContractEditSession.agreedplayingtime.DisplayValue", "ContractEditSession.agreedplayingtime", "PreContractPromisesEditSession.agreedplayingtime.DisplayValue", "PreContractPromisesEditSession.agreedplayingtime" })
                Q(p, v => { var s = Words(v); if (s != "") { Note($"playing time from {p}"); _status = s; } });
        Q("FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Words(v); if (_status == "" && s != "") _status = s; });
        Note($"player from {where}: {w.Asked} asked");
    }

    // a value's text, "" for a number or FM's name of a type
    private static string Words(TypedValue v)
    {
        string s = Fm.Text(v?.AsString() ?? "") ?? "";
        return s.Length is 0 or > 40 || s.StartsWith("FM.") || s.StartsWith("SI.") || s.StartsWith("Il2Cpp") || s.All(c => char.IsDigit(c) || c is '-' or '.') ? "" : s;
    }

    private static bool WhoReady(float now)
    {
        if (_who == null) return false;
        if (_who.Got < _who.Asked && now - _askedAt < 2.5f) return false;
        if (_who.T == null) { float p = _who.Values[League.Measures.Length]; if (!float.IsNaN(p) && !float.IsInfinity(p)) _who.T = League.For((int)p); }
        return true;
    }

    // ---- the squad's wages (asked once for a read of the squad, and again after two minutes) --------------------------------

    private static readonly List<Pay> Pays = new();
    private static readonly Queue<Pay> PayAsk = new();
    private static int _paysOf = -1, _payVer;
    private static float _paysAt;

    private static void AskPays(float now)
    {
        if (Squad.Players.Count > 0 && (_paysOf != Squad.Version || now - _paysAt > 120f) && PayAsk.Count == 0)
        {
            _paysOf = Squad.Version; _paysAt = now;
            Fm.Release(PayHandles);
            Pays.Clear();
            foreach (var p in Squad.Players) { var x = new Pay { Name = p.Name, Obj = p.Obj }; Pays.Add(x); PayAsk.Enqueue(x); }
        }
        if (PayAsk.Count == 0 || !Idle.Take(now, out long until)) return;
        bool first = true;
        while (PayAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var x = PayAsk.Dequeue();
            var src = Fm.AsTyped(x.Obj);
            if (src == null) { x.Got = 3; continue; }
            void Q(string path, Action<TypedValue> sink)
            {
                bool done = false;
                try { PayHandles.Add(Fm.Request(src, path, v => { if (done) return; done = true; x.Got++; _payVer++; try { sink(v); } catch { } })); } catch { x.Got++; }
            }
            Q("FullContract.Wage.DisplayValue", v => x.Wage = Fm.Text(v?.AsString() ?? "") ?? "");
            Q("FullContract.AgreedPlayingTime.DisplayValue", v => x.Status = Words(v));
            Q("FullContract.AgreedPlayingTime.SortValue", v => { var n = Fm.Num(v); if (n != null) x.Rank = n.Value; });
        }
    }

    private static bool PaysReady(float now) => PayAsk.Count == 0 && Pays.Count > 0 && (Pays.All(p => p.Got >= 3) || now - _paysAt > 4f);

    private static string PayOf(string name) => Pays.FirstOrDefault(p => p.Name == name)?.Wage ?? "";
    private static string StatusOf(string name) => Pays.FirstOrDefault(p => p.Name == name)?.Status ?? "";

    // ---- drawing helpers -------------------------------------------------------------------------------------------------

    private static VisualElement Head(VisualElement parent, string title, string strong, string soft)
    {
        var h = KeyFindings.Row(parent);
        h.style.height = 36; h.style.alignItems = Align.Center; h.style.marginBottom = 6; h.style.flexShrink = 0;
        var t = Fill(Lbl(h, title.ToUpperInvariant(), 19, Heading));
        t.AddToClassList("olr-neg-heading");
        t.style.marginRight = 12;
        if (!string.IsNullOrEmpty(strong)) Lbl(h, strong, 14.5f, Text, true).style.marginRight = string.IsNullOrEmpty(soft) ? 0 : 5;
        if (!string.IsNullOrEmpty(soft)) Lbl(h, soft, 14, Muted);
        return h;
    }

    // a text at a place of a plot: its left edge, or its right one, or its middle
    private static Label At(VisualElement plot, string text, float size, Color col, bool bold, float x, float y, float w, TextAnchor side)
    {
        var l = Lbl(plot, text, size, col, bold);
        l.style.position = Position.Absolute;
        l.style.left = side is TextAnchor.MiddleRight ? x - w : side is TextAnchor.MiddleCenter ? x - w / 2 : x;
        l.style.top = y; l.style.width = w; l.style.height = 20;
        l.style.unityTextAlign = side;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        return l;
    }

    private static VisualElement Plot(VisualElement parent, float w, float h, Action<Painter2D> draw)
    {
        var p = new VisualElement();
        p.style.width = w; p.style.height = h; p.style.flexShrink = 0;
        parent.Add(p);
        Paint(p, (g, _) => draw(g), Parts.First(x => x.Box.Pointer == parent.Pointer).Keep);
        return p;
    }

    private static void Rule(Painter2D g, float x0, float y0, float x1, float y1, Color c, float w)
    {
        g.strokeColor = c; g.lineWidth = w;
        g.BeginPath(); g.MoveTo(new Vector2(x0, y0)); g.LineTo(new Vector2(x1, y1)); g.Stroke();
    }

    private static void Box(Painter2D g, float x, float y, float w, float h, float r, Color c, bool flatFoot = false)
    {
        r = Mathf.Min(r, w / 2, h / 2);
        g.fillColor = c;
        g.BeginPath();
        g.MoveTo(new Vector2(x, y + h - (flatFoot ? 0 : r)));
        g.LineTo(new Vector2(x, y + r));
        g.ArcTo(new Vector2(x, y), new Vector2(x + r, y), r);
        g.LineTo(new Vector2(x + w - r, y));
        g.ArcTo(new Vector2(x + w, y), new Vector2(x + w, y + r), r);
        if (flatFoot) { g.LineTo(new Vector2(x + w, y + h)); g.LineTo(new Vector2(x, y + h)); }
        else
        {
            g.LineTo(new Vector2(x + w, y + h - r));
            g.ArcTo(new Vector2(x + w, y + h), new Vector2(x + w - r, y + h), r);
            g.LineTo(new Vector2(x + r, y + h));
            g.ArcTo(new Vector2(x, y + h), new Vector2(x, y + h - r), r);
        }
        g.ClosePath(); g.Fill();
    }

    // a dot with a ring of the ground's colour, so that dots on one another still read as two
    private static void Dot(Painter2D g, float x, float y, float r, Color c)
    {
        g.fillColor = Hex(0x10171F); g.BeginPath(); g.Arc(new Vector2(x, y), r + 2, 0f, 360f); g.Fill();
        g.fillColor = c; g.BeginPath(); g.Arc(new Vector2(x, y), r, 0f, 360f); g.Fill();
    }

    private static string Str(double v) => OfferFigures.Short(v, _sign);
    private static string _sign = "";

    private static void Empty(VisualElement box, string text)
    {
        var l = Lbl(box, text, 14, Muted);
        l.style.whiteSpace = WhiteSpace.Normal; l.style.marginTop = 4; l.style.marginBottom = 16;
    }

    private static string Period(string unit) => unit switch { "p/w" => "a week", "p/m" => "a month", "p/a" => "a year", _ => unit };

    // ---- wages by playing time ---------------------------------------------------------------------------------------------

    private static string LadderKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!PaysReady(now) || !WhoReady(now)) return "wait";
        return $"{_wage}|{_status}|{_who.Name}|{_paysOf}|{_payVer}|{_loan}";
    }

    private static void LadderDraw(VisualElement box)
    {
        string title = _contract ? "Wages by playing time" : "Wage in your squad";
        if (LadderKey() == "wait") { Head(box, title, "", ""); Empty(box, "Reading the squad's wages"); return; }
        var others = Pays.Where(p => p.Name != _who.Name).ToList();
        var amounts = OfferFigures.SamePeriod(others.Select(p => p.Wage).ToList(), out string unit, out _);
        bool has = OfferFigures.Money(_wage, out double offer, out string mine) && (mine == unit || others.Count == 0);
        _sign = OfferFigures.Sign(others.Select(p => p.Wage).Append(_wage).FirstOrDefault(s => OfferFigures.Sign(s) != "") ?? "");
        var rungs = OfferFigures.Ladder(others.Select((p, i) => (p.Name, p.Status, double.IsNaN(p.Rank) ? (double?)null : p.Rank, amounts[i])), _status, MaxRungs);
        Head(box, title, "", (_sign + " " + Period(unit)).Trim());
        if (rungs.Count == 0 || rungs.All(r => r.Wages.Count == 0)) { Empty(box, "FM gives no wages for the squad here"); return; }

        const float L = 132f, R = 54f, Top = 22f;
        float h = Mathf.Clamp((_contract ? 216f : 226f) / rungs.Count, 24f, 40f), foot = Top + h * rungs.Count;
        var (end, steps) = OfferFigures.Axis(Math.Max(has ? offer : 0, rungs.SelectMany(r => r.Wages).Max(w => w.Wage)));
        float X(double v) => L + (float)(v / end) * (PlotW - L - R - 10);
        var plot = Plot(box, PlotW, foot + 26, g =>
        {
            for (int i = 0; i <= steps; i++) Rule(g, X(end * i / steps), Top, X(end * i / steps), foot, Hair, 1);
            for (int i = 0; i < rungs.Count; i++)
            {
                var r = rungs[i];
                float y = Top + h * i + h / 2;
                if (r.Mine) Box(g, 0, y - h / 2, PlotW, h, 4, Mine);
                if (r.Wages.Count > 0)
                {
                    Rule(g, X(r.Wages.Min(w => w.Wage)), y, X(r.Wages.Max(w => w.Wage)), y, Join, 2);
                    foreach (var w in r.Wages) Dot(g, X(w.Wage), y, 5, Mark);
                    Rule(g, X(r.Average), y - 9, X(r.Average), y + 9, Text, 2);
                }
                if (r.Mine && has) Dot(g, X(offer), y, 7, Pop);
            }
        });
        for (int i = 0; i <= steps; i++) At(plot, Str(end * i / steps), 13, Muted, false, X(end * i / steps), foot + 4, 60, TextAnchor.MiddleCenter);
        At(plot, "Average", 13, Muted, false, PlotW - 6, -2, 70, TextAnchor.MiddleRight);
        for (int i = 0; i < rungs.Count; i++)
        {
            var r = rungs[i];
            float y = Top + h * i + h / 2 - 10;
            Clip(At(plot, r.Name, 14.5f, r.Mine ? Color.white : Text, r.Mine, 8, y, L - 12, TextAnchor.MiddleLeft));
            At(plot, double.IsNaN(r.Average) ? "-" : Str(r.Average), 14, Text, false, PlotW - 6, y, R, TextAnchor.MiddleRight);
            if (r.Mine && has)
            {
                string text = (_contract ? "Offer " : "Now ") + Str(offer);
                float w = text.Length * 7.9f + 8, x = X(offer);
                // above the row (the first one shares that line with "Average"), or where rows are low, beside the dot
                if (i == 0 || h >= 34) At(plot, text, 14, Color.white, true, Mathf.Clamp(x, L + w / 2 - 10, PlotW - w / 2 - (i == 0 ? 64 : 0)), i == 0 ? -2 : y - h / 2 - 4, w, TextAnchor.MiddleCenter);
                else
                {
                    bool left = x + 14 + w > PlotW - R;
                    var l = At(plot, text, 14, Color.white, true, left ? x - 14 : x + 14, y, w, TextAnchor.MiddleCenter);
                    if (left) l.style.left = x - 14 - w;
                    l.style.backgroundColor = Hex(0x1C2631);   // other dots under it don't show through
                }
            }
        }
        Tip.Add(plot, (m, _) =>
        {
            int i = Mathf.FloorToInt((m.y - Top) / h);
            if (i < 0 || i >= rungs.Count) return null;
            var r = rungs[i];
            var t = new Tip.Info { Title = r.Name, Accent = r.Mine ? Pop : Heading };
            if (r.Mine && has) t.Row(_contract ? "This offer" : _who.Name + " now", Str(offer), Pop);
            foreach (var w in r.Wages.OrderByDescending(w => w.Wage).Take(10)) t.Row(w.Who, Str(w.Wage));
            if (r.Wages.Count > 1) t.Row("Average", Str(r.Average));
            if (r.Wages.Count > 10) t.Note = $"and {r.Wages.Count - 10} more";
            else if (r.Wages.Count == 0) t.Note = "Nobody else in the squad has this playing time";
            else if (r.Mine && has && r.Wages.Count > 1) { var p = OfferFigures.Place(r.Wages.Select(w => w.Wage).ToList(), offer); t.Note = $"{OfferFigures.Nth(p.Place)} highest of {p.Of}"; }
            return t;
        });
    }

    // ---- what the contract costs each season ---------------------------------------------------------------------------------

    private static string SeasonKey() => $"{_wage}|{_loyalty}|{_agent}|{_length}|{_rise}";

    private static void SeasonDraw(VisualElement box)
    {
        Thin(box);
        double fees = 0;
        foreach (var f in new[] { _loyalty, _agent }) if (OfferFigures.Money(f, out var x, out _)) fees += x;
        double rise = OfferFigures.Percent(_rise);
        if (!OfferFigures.Money(_wage, out var wage, out var unit) || !OfferFigures.Length(_length, out int from, out int to) || double.IsNaN(OfferFigures.PerYear(unit)))
        {
            Head(box, "Cost by season", "", "");
            Empty(box, "Shown once the offer has a wage and a length");
            return;
        }
        _sign = OfferFigures.Sign(_wage);
        var s = OfferFigures.Seasons(wage * OfferFigures.PerYear(unit) / 52, rise, from, to);
        double sum = s.Sum(x => x.Cost);
        Head(box, "Cost by season", Str(sum + fees), fees > 0 ? "with fees" : "in wages");
        const float H = 190f, Top = 26f, Foot = 24f;
        double most = s.Max(x => x.Cost);
        float step = PlotW / s.Count, bw = Mathf.Min(62f, step - 10);
        float Bh(double v) => most <= 0 ? 0 : (float)(v / most) * (H - Top - Foot);
        var plot = Plot(box, PlotW, H, g =>
        {
            for (int i = 0; i < s.Count; i++) if (Bh(s[i].Cost) > 0.5f) Box(g, step * i + (step - bw) / 2, H - Foot - Bh(s[i].Cost), bw, Bh(s[i].Cost), 4, Bar, true);
            Rule(g, 0, H - Foot + 0.5f, PlotW, H - Foot + 0.5f, Hex(0xE3E8EE, 0.18f), 1);
        });
        for (int i = 0; i < s.Count; i++)
        {
            float x = step * i + step / 2;
            At(plot, Str(s[i].Cost), 14, Color.white, true, x, H - Foot - Bh(s[i].Cost) - 22, step, TextAnchor.MiddleCenter);
            At(plot, s[i].Season, 13, Muted, false, x, H - 20, step, TextAnchor.MiddleCenter);
        }
        Tip.Add(plot, (m, _) =>
        {
            int i = Mathf.FloorToInt(m.x / step);
            if (i < 0 || i >= s.Count) return null;
            var t = new Tip.Info { Title = "Season " + s[i].Season, Accent = Heading }.Row("Wages", Str(s[i].Cost)).Row("A week", Str(s[i].Weekly));
            if (fees > 0) t.Row("Loyalty bonus and agent fee", Str(fees));
            t.Note = (double.IsNaN(rise) || rise == 0 ? "No yearly rise. " : $"With the yearly rise of {rise.ToString("0.#", CultureInfo.InvariantCulture)}%. ") + "Bonuses and other clauses are not counted.";
            return t;
        });
    }

    private static void Thin(VisualElement box)
    {
        var l = new VisualElement();
        l.style.height = 1; l.style.backgroundColor = Hair; l.style.marginTop = 8; l.style.marginBottom = 6;
        box.Add(l);
    }

    // ---- the fee ---------------------------------------------------------------------------------------------------------------

    private static string FeeKey() => $"{_fee}|{_value}|{_budget}|{_feeCost}|{_bid}|{_bidder}|{_loan}";

    private static bool Fee(out double v) => OfferFigures.Money(_feeCost != "" ? _feeCost : _fee, out v, out _);

    private static void FeeDraw(VisualElement box)
    {
        bool fee = OfferFigures.Money(_fee, out double f, out _), value = OfferFigures.Range(_value, out double lo, out double hi);
        if (_loan || (!fee && !value)) return;   // a loan has no fee to place: the wages take the room
        _sign = OfferFigures.Sign(_fee != "" ? _fee : _value);
        bool budget = OfferFigures.Money(_budget, out double b, out _), bid = OfferFigures.Money(_bid, out double d, out _);
        string strong = "", soft = "";
        if (fee && value)
        {
            var side = OfferFigures.Against(f, lo, hi);
            if (side == OfferFigures.Side.Inside) soft = "Within the value range";
            else { strong = Str(side == OfferFigures.Side.Below ? lo - f : f - hi); soft = side == OfferFigures.Side.Below ? "below the value range" : "above the value range"; }
        }
        Head(box, "Fee against value", strong, soft);
        double most = Math.Max(fee ? f : 0, Math.Max(value ? hi : 0, bid ? d : 0));
        bool bdot = budget && b > 0 && b <= most * 1.6;   // a budget far beyond the fee would squeeze everything else to the left
        var (end, steps) = OfferFigures.Axis(Math.Max(most, bdot ? b : 0));
        float X(double v) => 8 + (float)(v / end) * (PlotW - 16);
        // the fee's label first (it keeps the row nearest the line), then the others where they fit
        var marks = new List<(double V, string Text, Color C, bool Mine)>();
        if (fee) marks.Add((f, "Fee " + Str(f), Pop, true));
        if (bid) marks.Add((d, $"{_bidder} {Str(d)}", Text, false));
        if (bdot) marks.Add((b, "Budget " + Str(b), Text, false));
        float W(string s) => s.Length * 7.9f + 6;
        var at = OfferFigures.Labels(marks.Select(m => (X(m.V), W(m.Text))).ToList(), PlotW, 6);
        int rows = at.Length == 0 ? 1 : at.Max(a => a.Row) + 1;
        float line = 12 + rows * 20 + 10;
        var plot = Plot(box, PlotW, line + 62, g =>
        {
            for (int i = 0; i <= steps; i++) Rule(g, X(end * i / steps), line - 12, X(end * i / steps), line + 12, Hair, 1);
            Rule(g, X(0), line, X(end), line, Hex(0x33404F), 2);
            if (value) Box(g, X(lo), line - 7, Mathf.Max(X(hi) - X(lo), 4), 14, 4, Steel);
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                if (at[i].Row > 0) Rule(g, X(marks[i].V), line - 12 - at[i].Row * 20 + 2, X(marks[i].V), line, Hex(0xE3E8EE, 0.22f), 1);
                Dot(g, X(marks[i].V), line, marks[i].Mine ? 7 : 5.5f, marks[i].C);
            }
        });
        for (int i = 0; i <= steps; i++) At(plot, Str(end * i / steps), 13, Muted, false, i == 0 ? X(0) - 8 : i == steps ? X(end) + 8 : X(end * i / steps), line + 14, 60, i == 0 ? TextAnchor.MiddleLeft : i == steps ? TextAnchor.MiddleRight : TextAnchor.MiddleCenter);
        for (int i = 0; i < marks.Count; i++)
            At(plot, marks[i].Text, 14, marks[i].Mine ? Color.white : Text, marks[i].Mine, at[i].Left, line - 32 - at[i].Row * 20, W(marks[i].Text), TextAnchor.MiddleCenter);
        if (value) At(plot, $"Value {Str(lo)} to {Str(hi)}", 14, Soft, false, Mathf.Clamp((X(lo) + X(hi)) / 2, 90, PlotW - 90), line + 36, 180, TextAnchor.MiddleCenter);
        Tip.Add(plot, (_, __) =>
        {
            var t = new Tip.Info { Title = "Fee against value", Accent = Heading };
            if (fee) t.Row("Fee offered", Str(f), Pop);
            if (value) t.Row("Transfer value", $"{Str(lo)} to {Str(hi)}");
            if (bid) t.Row($"{_bidder}'s opening bid", Str(d));
            if (budget) t.Row("Our transfer budget", Str(b));
            t.Note = "The fee is the base fee. Additional fees and players in exchange are not in it.";
            return t;
        });
        Thin(box);
    }

    // ---- the comparison -----------------------------------------------------------------------------------------------------

    private static string TableKey()
    {
        float now = Time.realtimeSinceStartup;
        if (!WhoReady(now)) return "wait";
        return $"{_who.Name}|{_who.Got}|{(_contract ? _wage : _wage + _club)}|{Squad.Version}|{League.Reads}|{League.LensVersion}|{Scale.Version}|{(PaysReady(now) ? _payVer : -1)}";
    }

    private static readonly Dictionary<string, string> Long = new()
    {
        ["xG"] = "Expected goals", ["xA"] = "Expected assists", ["Prog"] = "Progressive passes", ["PossW"] = "Possession won", ["xGP"] = "Goals prevented", ["Pas%"] = "Pass completion", ["Hdr%"] = "Header success", ["Sv%"] = "Saves",
    };

    private static string Group(League.Template t) => t.Short switch
    {
        "GK" => "goalkeepers", "CB" => "centre-backs", "FB" => "full-backs", "DM" => "holding midfielders", "CM" => "central midfielders", "W" => "wingers", "AM" => "attacking midfielders", "ST" => "strikers", _ => "squad",
    };

    private sealed class Column
    {
        public string Name = "", Sub = "", Wage = "";
        public float Age, Rating, Minutes;
        public float[] Values;
        public Func<Tip.Info> Tip;
        public bool Rated => Minutes >= League.MinMinutes;
    }

    private static void TableDraw(VisualElement box)
    {
        if (_who == null || TableKey() == "wait") { Head(box, "Comparison", "", ""); Empty(box, "Reading the statistics"); return; }
        var t = _who.T;
        string me = OfferFigures.Surname(_who.Name);
        if (t == null) { Head(box, me, "", ""); Empty(box, "FM has no statistics to compare for this player"); return; }
        var cols = new List<Column> { new() { Name = me, Sub = _contract ? "This offer" : _club, Wage = _wage, Age = _who.Age, Rating = _who.Rating, Minutes = _who.Minutes, Values = _who.Values } };
        foreach (var p in Squad.Players.Where(p => p.Template == t && p.Name != _who.Name && p.Minutes > 0).OrderByDescending(p => p.Minutes).Take(MaxPeers))
        {
            var q = p;
            cols.Add(new Column { Name = OfferFigures.Surname(p.Name), Sub = StatusOf(p.Name), Wage = PayOf(p.Name), Age = p.Age, Rating = p.Rating, Minutes = p.Minutes, Values = p.Values, Tip = () => PlayerTip(q) });
        }
        Head(box, cols.Count > 1 ? $"{me} and our {Group(t)}" : me, "", "Per 90, with percentile");

        bool tall = cols.Count > 3 && cols.Any(c => c.Sub.Length > 15);   // "Breakthrough Prospect" goes on two lines
        var head = Line_(box, tall ? 64 : 50, true);
        First(head, "");
        for (int i = 0; i < cols.Count; i++)
        {
            var c = Cell(head, i == 0, true);
            if (i == 0) { c.style.borderTopWidth = 3; c.style.borderTopColor = Pop; }
            var n = Lbl(c, cols[i].Name, 18, Color.white); n.AddToClassList("olr-neg-heading"); Clip(n); n.style.maxWidth = new StyleLength(new Length(100, LengthUnit.Percent));
            var s = Lbl(c, cols[i].Sub, 12.5f, Muted);
            if (tall) { s.style.whiteSpace = WhiteSpace.Normal; s.style.unityTextAlign = TextAnchor.UpperRight; } else Clip(s);
            s.style.maxWidth = new StyleLength(new Length(100, LengthUnit.Percent));
            if (cols[i].Tip is { } tip) { c.pickingMode = PickingMode.Position; Outlier.Tip.Add(c, (_, __) => tip()); }
        }
        string F(float v, string f) => float.IsNaN(v) || float.IsInfinity(v) ? "-" : v.ToString(f, CultureInfo.InvariantCulture);
        Row_(box, "Data score", cols, (cell, c) =>
        {
            var sc = c.Rated ? League.Score(t, c.Values, League.View(t)) : null;
            if (sc is { } s) Badge(cell, s.score.ToString(), Band(s.score), Ink, 40, 25, 17); else Lbl(cell, "-", 15, Soft);
        });
        Row_(box, "Wage", cols, (cell, c) => Lbl(cell, OfferFigures.Money(c.Wage, out var v, out _) ? OfferFigures.Short(v, OfferFigures.Sign(c.Wage)) : "-", 15, Text));
        Row_(box, "Average rating", cols, (cell, c) => Lbl(cell, c.Rating > 0 ? F(c.Rating, "0.00") : "-", 15, Text));
        Row_(box, "Minutes", cols, (cell, c) => Lbl(cell, F(c.Minutes, "0"), 15, Text));
        Row_(box, "Age", cols, (cell, c) => Lbl(cell, F(c.Age, "0"), 15, Text));
        foreach (int m in KeyMeasures(t, Measures))
        {
            var ms = League.Measures[m];
            string full = Long.TryGetValue(ms.Key, out var l) ? l : ms.Label;
            var row = Row_(box, full, cols, (cell, c) =>
            {
                float v = c.Values[m];
                Lbl(cell, c.Minutes > 0 ? Num(float.IsInfinity(v) ? float.NaN : v) : "-", 15, Text);
                var pc = c.Rated ? League.Pct(t, m, v) : null;
                var slot = new VisualElement { pickingMode = PickingMode.Ignore };
                slot.style.width = 32; slot.style.marginLeft = 9; slot.style.flexShrink = 0;
                cell.Add(slot);
                if (pc is { } p) Badge(slot, p.ToString(), Band(p), Ink, 32, 21, 13.5f);
            });
            Outlier.Tip.Add(row, (_, __) =>
            {
                var tip = new Tip.Info { Title = full, Accent = Heading };
                foreach (var c in cols)
                {
                    var pc = c.Rated ? League.Pct(t, m, c.Values[m]) : null;
                    string v = c.Minutes > 0 && !float.IsInfinity(c.Values[m]) ? Num(c.Values[m]) : "-";
                    if (pc is { } p) tip.Row(c.Name, $"{v}, {Outlier.Tip.Ord(p)} percentile", Band(p)); else tip.Row(c.Name, v);
                }
                tip.Note = $"Percentiles against {Guards.PeerPhrase(League.Peers(t), t.Name.ToLowerInvariant(), League.Scope, League.MinMinutes)}.";
                return tip;
            });
        }
        string note = cols.Count == 1 ? $"No other {Group(t)} have played this season." : "";
        if (cols.Any(c => !c.Rated)) note += (note == "" ? "" : " ") + $"No percentile under {League.MinMinutes} minutes.";
        if (note != "") { var l = Lbl(box, note, 13, Muted); l.style.marginTop = 10; l.style.whiteSpace = WhiteSpace.Normal; }
    }

    private static VisualElement Line_(VisualElement box, float h, bool strong)
    {
        var r = KeyFindings.Row(box);
        r.style.height = h; r.style.flexShrink = 0; r.style.alignItems = Align.Stretch;
        r.style.borderBottomWidth = 1; r.style.borderBottomColor = Hex(0xE3E8EE, strong ? 0.16f : 0.06f);
        return r;
    }

    private static void First(VisualElement row, string text)
    {
        var c = new VisualElement();
        c.style.width = 130; c.style.flexShrink = 0; c.style.justifyContent = Justify.Center;
        row.Add(c);
        Clip(Lbl(c, text, 15, Hex(0xC6CFDA)));
    }

    private static VisualElement Cell(VisualElement row, bool mine, bool stacked)
    {
        var c = new VisualElement { pickingMode = PickingMode.Ignore };
        c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 0; c.style.overflow = Overflow.Hidden;
        c.style.paddingRight = 10; c.style.paddingLeft = 4;
        if (stacked) { c.style.alignItems = Align.FlexEnd; c.style.justifyContent = Justify.Center; }
        else { c.style.flexDirection = FlexDirection.Row; c.style.alignItems = Align.Center; c.style.justifyContent = Justify.FlexEnd; }
        if (mine) c.style.backgroundColor = Mine;
        row.Add(c);
        return c;
    }

    private static VisualElement Row_(VisualElement box, string label, List<Column> cols, Action<VisualElement, Column> fill)
    {
        var r = Line_(box, 42, false);
        First(r, label);
        for (int i = 0; i < cols.Count; i++) fill(Cell(r, i == 0, false), cols[i]);
        return r;
    }

    // ---- the budget along the bottom ---------------------------------------------------------------------------------------

    private static void Sum(VisualElement foot, string label, string value, Color? col = null)
    {
        var c = KeyFindings.Row(foot);
        c.style.alignItems = Align.Center; c.style.flexShrink = 0; c.style.marginRight = 28;
        Lbl(c, label, 14.5f, Soft).style.marginRight = 9;
        Lbl(c, value == "" ? "-" : value, 19, col ?? Text, true);
    }

    private static void Meter(VisualElement foot, string label, (double Share, Color C)[] parts, string strong, string soft)
    {
        Lbl(foot, label, 14.5f, Soft).style.marginRight = 12;
        var bar = KeyFindings.Row(foot);
        bar.style.flexGrow = 1; bar.style.flexBasis = 0; bar.style.minWidth = 60; bar.style.height = 14; bar.style.backgroundColor = Deep; bar.style.overflow = Overflow.Hidden;
        Radius(bar, 4);
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Share <= 0) continue;
            var p = new VisualElement();
            p.style.flexGrow = (float)parts[i].Share; p.style.flexBasis = 0; p.style.backgroundColor = parts[i].C;
            if (i < parts.Length - 1) p.style.marginRight = 2;
            bar.Add(p);
        }
        Lbl(foot, strong, 14.5f, Text, true).style.marginLeft = 14;
        if (soft != "") Lbl(foot, soft, 14.5f, Soft).style.marginLeft = 5;
    }

    private static string WageFootKey() => $"{_cost}|{_now}|{_average}|{_before}|{_after}|{_status}|{Scale.Version}";

    private static void WageFootDraw(VisualElement box)
    {
        Sum(box, "Cost", _cost);
        Sum(box, "Now", _now);
        Sum(box, _status == "" ? "Average" : _status + " average", _average);
        // what is left after the deal, out of what is left before it; a deal cheaper than the present one frees some
        if (!OfferFigures.Money(_before, out double b, out _) || !OfferFigures.Money(_after, out double a, out _) || a > 1.5 * b)
        {
            if (_before != "") Sum(box, "Wage budget left", _before);
            return;
        }
        _sign = OfferFigures.Sign(_before);
        if (a <= b) Meter(box, "Wage budget", new[] { (b - a, Pop), (a, Steel) }, _after, $"left of {Str(b)}");
        else Meter(box, "Wage budget", new[] { (b, Steel), (a - b, Hex(Scale.Good)) }, _after, $"left, {Str(a - b)} more than before");
    }

    private static string FeeFootKey() => $"{_budget}|{_feeCost}|{_fee}|{_loan}|{Scale.Version}";

    private static void FeeFootDraw(VisualElement box)
    {
        bool budget = OfferFigures.Money(_budget, out double b, out _), cost = Fee(out double f);
        Sum(box, "Transfer budget", _budget);
        if (_loan || !budget || !cost) return;
        _sign = OfferFigures.Sign(_budget);
        Sum(box, "This offer", _feeCost != "" ? _feeCost : _fee);
        if (f <= b) Meter(box, "", new[] { (f, Pop), (b - f, Steel) }, Str(b - f), "left after it");
        else Meter(box, "", new[] { (b, Steel), (f - b, Hex(Scale.Low)) }, Str(f - b), "short");
    }
}
