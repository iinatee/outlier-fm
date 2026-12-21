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

// 0.10.2 (WTS idea 17, Nathan 21 Dec 22:08 "All five, in the doc's order"): Club > Finances > Wages lists the wage bill by
// player type in a long table whose bars are a few pixels wide. Over that table Outlier puts one bar of the whole basic wage
// bill split by squad status (key players, rotation, back-ups, prospects, others: WageMix), with each group's players,
// weekly total and share beside it; a part's tip lists the player types in it. FM's balance projection is FM's own chart
// on the finance overview (Finance.cs gives it hover values), so nothing is added for it.
// Read only: FM's own table rows (Club.WagesData.PlayerTypeWageData: Name, Quantity, TotalBasicWage). A fault takes the
// bar away for the session and logs one line. Part of [Views] Finances.
internal static class FinanceWages
{
    private const string FrameName = "tile-states-finances_wages-frame";
    public static bool Wants(string nm) => nm == FrameName;

    private sealed class R
    {
        public TypedValue Src;
        public readonly WageMix.Line L = new();
        public double Num = double.NaN;
        public string Text = "";
        public int Got;
    }
    private const int Asks = 4;

    private static VisualElement _frame, _box;
    private static StreamedListView _table;
    private static IntPtr _src;
    private static int _count = -1, _tries, _notes, _gotVer, _builtVer = -1;
    private static float _next, _askedAt, _builtAt;
    private static bool _broken;
    private static readonly List<R> Rows = new();
    private static readonly Queue<R> ToAsk = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();

    private static readonly Color[] Colours = { Hex(0x3CC4F5), Hex(0x8478E0), Hex(0x9DB9DA), Hex(0xFFD60A), Hex(0x6B7686) };

    private static void Note(string s) { if (_notes++ < 20) Out.Line("financewages: " + s); }

    public static void Notice(VisualElement frame)
    {
        if (_broken) return;
        if (_frame != null && _frame.Pointer == frame.Pointer && _frame.panel != null) return;
        Drop();
        _frame = frame;
        _next = 0;
        Note("Finances > Wages found");
    }

    private static void Drop()
    {
        Fm.Release(Handles);
        Rows.Clear(); ToAsk.Clear();
        try { _box?.RemoveFromHierarchy(); } catch { }
        _frame = _box = null; _table = null;
        _src = IntPtr.Zero; _count = -1; _tries = 0; _builtVer = -1;
    }

    public static void Tick(float now)
    {
        if (_frame == null) return;
        try
        {
            if (_frame.panel == null) { Drop(); return; }
            if (ToAsk.Count > 0 && Idle.Take(now, out long until))
            {
                bool first = true;
                while (ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; Ask(ToAsk.Dequeue()); }
                if (ToAsk.Count == 0) { _askedAt = now; _next = 0; }
            }
            if (now < _next) return;
            _next = now + 0.25f;
            if (_box == null && !Setup()) return;
            if (_box.panel == null) { var f = _frame; Drop(); _frame = f; return; }   // FM made the frame again: set up again
            Read(now);
        }
        catch (Exception e)
        {
            _broken = true;
            try { _box?.RemoveFromHierarchy(); } catch { }
            Fm.Release(Handles);
            _frame = null;
            Out.Line("financewages: off for this session: " + Hover.FirstLine(e.Message));
        }
    }

    private static bool Setup()
    {
        _table = null;
        for (int i = 0; i < _frame.hierarchy.childCount; i++)
        {
            var t = _frame.hierarchy[i].TryCast<StreamedListView>();
            if (t != null) { _table = t; break; }
        }
        if (_table == null)
        {
            if (++_tries >= 40) { Note("no table in the wages frame after 10 s: nothing added"); _frame = null; }
            return false;
        }
        _box = new VisualElement { name = "olr-wage-mix" };
        _box.style.flexShrink = 0;
        _box.style.alignSelf = Align.Stretch;
        _box.style.marginBottom = 16;
        _box.style.display = DisplayStyle.None;   // until there is something to show
        _frame.hierarchy.Insert(_frame.hierarchy.IndexOf(_table), _box);
        Note("bar added over FM's wage table");
        return true;
    }

    private static void Read(float now)
    {
        Il2CppSystem.Collections.IList src = null;
        try { src = _table.SourceData; } catch { }
        if (src == null) return;
        int n = Fm.N(src);
        IntPtr ptr = src.Pointer;
        if (ptr != _src || n != _count)
        {
            _src = ptr; _count = n; _builtVer = -1;
            Fm.Release(Handles);
            Rows.Clear(); ToAsk.Clear();
            for (int i = 0; i < Math.Min(n, 60); i++)
            {
                var row = Fm.AsTyped(src[i]);
                if (row == null) continue;
                var r = new R { Src = row };
                Rows.Add(r);
                ToAsk.Enqueue(r);
            }
            _askedAt = float.PositiveInfinity;
            _gotVer++;
            Note($"reading {Rows.Count} player types");
            return;
        }
        if (ToAsk.Count > 0) return;
        bool all = Rows.All(r => r.Got >= Asks);
        if (!all && now - _askedAt < 3f) return;
        if (_builtVer == _gotVer) return;
        if (_builtVer >= 0 && now - _builtAt < 2f) return;
        _builtVer = _gotVer;
        _builtAt = now;
        Build();
    }

    private static void Req(R r, string path, Action<TypedValue> sink)
    {
        bool done = false;
        bool got = false;   // 0.10.6: a value after a first null answer is still taken (as Contracts.Req)
        Handles.Add(Fm.Request(r.Src, path, v => { if (got) return; if (!done) { done = true; r.Got++; } if (v == null) return; got = true; _gotVer++; try { sink(v); } catch { } }));
    }

    private static string Str(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }

    private static void Ask(R r)
    {
        Req(r, "Name", v => r.L.Name = Str(v));
        Req(r, "Quantity", v => { var x = Fm.Num(v); if (x != null && !double.IsNaN(x.Value)) r.L.Players = (int)Math.Round(x.Value); else if (int.TryParse(Str(v), NumberStyles.Integer, CultureInfo.InvariantCulture, out var q)) r.L.Players = q; });
        Req(r, "TotalBasicWage", v =>
        {
            var x = Fm.Num(v);
            r.Num = x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value;
            var s = Str(v);
            if (r.Text == "" && s.Any(ch => !char.IsDigit(ch) && ch != '.' && ch != ',') && !double.IsNaN(ContractPlan.ParseMoney(s).Value)) r.Text = s;
        });
        Req(r, "TotalBasicWage.DisplayValue", v => { var s = Str(v); if (s != "") r.Text = s; });
    }

    private static void Build()
    {
        // FM's number to money (the shares need none): the most common factor between a row's number and its text
        var votes = new Dictionary<double, int>();
        string sym = null, unit = "";
        foreach (var r in Rows)
        {
            var (s, money, u) = ContractPlan.ParseMoney(r.Text);
            if (sym == null && s != null) sym = s;
            if (unit == "" && u != "") unit = u;
            double f = ContractPlan.Factor(r.Num, money);
            if (!double.IsNaN(f)) votes[f] = votes.TryGetValue(f, out var c) ? c + 1 : 1;
        }
        double factor = votes.Count == 0 ? 1 : votes.OrderByDescending(kv => kv.Value).First().Key;
        sym ??= "£";
        foreach (var r in Rows)
        {
            double t = !double.IsNaN(r.Num) ? r.Num * factor : ContractPlan.ParseMoney(r.Text).Value;
            r.L.Total = double.IsNaN(t) ? 0 : t;
        }
        var lines = Rows.Where(r => r.L.Name != "").Select(r => r.L).ToList();
        var totals = lines.Where(l => WageMix.IsTotal(l, lines)).ToList();   // 0.10.6: FM's own "Overall" row is left out
        var groups = WageMix.Mix(lines);
        double all = groups.Sum(g => g.Total);
        int players = groups.Sum(g => g.Players);
        Draw(groups, all, players, sym, unit);
        Note($"built: {Rows.Count} types, {players} players, basic bill {ContractPlan.Money(all, sym)}{(unit != "" ? " " + unit : "")}; factor {factor.ToString(CultureInfo.InvariantCulture)} ({votes.Values.Sum()} rows checked against FM's text, e.g. '{Rows.Select(r => r.Text).FirstOrDefault(t => t != "")}'); "
            + string.Join(", ", groups.Select(g => $"{g.Name} {g.Players} / {(g.Share * 100).ToString("0", CultureInfo.InvariantCulture)}%"))
            + (lines.Any(l => !totals.Contains(l) && WageMix.GroupOf(l.Name) == 4) ? "; in Others: " + string.Join(", ", lines.Where(l => !totals.Contains(l) && WageMix.GroupOf(l.Name) == 4).Select(l => $"{l.Name} ({l.Players})")) : "")
            + (totals.Count > 0 ? "; left out as FM's total: " + string.Join(", ", totals.Select(l => $"{l.Name} ({l.Players} players, {ContractPlan.Money(l.Total, sym)})")) : "; no total row found"));
    }

    private static void Draw(List<WageMix.Group> groups, double all, int players, string sym, string unit)
    {
        _box.Clear();
        if (groups.Count == 0 || all <= 0) { _box.style.display = DisplayStyle.None; return; }

        var cap = Row(_box);
        cap.style.alignItems = Align.Center; cap.style.marginBottom = 8;
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Hex(0x9DB9DA);
        cap.Add(accent);
        var t = Lbl(cap, "WAGES BY SQUAD STATUS", 12, Muted, true);
        t.style.letterSpacing = 1.2f;
        t.style.flexGrow = 1;
        Lbl(cap, $"Basic wages{(unit != "" ? " " + unit : "")} of {players} players, {ContractPlan.Money(all, sym)} in all, from FM's table below", 11, Muted);

        // the bar: one part per group, as wide as its share; 2 units between parts
        var bar = Row(_box);
        bar.style.height = 16;
        bar.style.marginBottom = 10;
        Radius(bar, 4);
        bar.style.overflow = Overflow.Hidden;
        bar.style.backgroundColor = Track;
        bool firstPart = true;
        foreach (var g0 in groups)
        {
            var g = g0;
            if (g.Share <= 0) continue;
            var part = new VisualElement();
            part.style.width = Length.Percent((float)(g.Share * 100));
            part.style.flexShrink = 1;
            part.style.backgroundColor = Colours[g.Index];
            if (!firstPart) { part.style.borderLeftWidth = 2; part.style.borderLeftColor = Deep; }
            firstPart = false;
            part.pickingMode = PickingMode.Position;
            bar.Add(part);
            Tip.Add(part, (_, __) => GroupTip(g, sym, unit));
        }

        // beside it: each group's players, total and share
        var key = Row(_box);
        key.style.flexWrap = Wrap.Wrap;
        foreach (var g0 in groups)
        {
            var g = g0;
            var item = Row(key);
            item.style.alignItems = Align.Center; item.style.marginRight = 28; item.style.height = 20;
            item.pickingMode = PickingMode.Position;
            var sw = new VisualElement();
            sw.style.width = 10; sw.style.height = 10; sw.style.marginRight = 7;
            sw.style.backgroundColor = Colours[g.Index];
            Radius(sw, 2);
            sw.pickingMode = PickingMode.Ignore;
            item.Add(sw);
            Lbl(item, g.Name, 12, Text, true).style.marginRight = 8;
            string share = (g.Share * 100).ToString(g.Share < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%";
            Lbl(item, $"{share}  \u00b7  {ContractPlan.Money(g.Total, sym)}  \u00b7  {g.Players} player{(g.Players == 1 ? "" : "s")}", 12, Soft);
            Tip.Add(item, (_, __) => GroupTip(g, sym, unit));
        }
        _box.style.display = DisplayStyle.Flex;
        Fade.Reveal(_box, 0.16f);
    }

    private static Tip.Info GroupTip(WageMix.Group g, string sym, string unit)
    {
        var i = new Tip.Info { Title = g.Name.ToUpperInvariant(), Accent = Colours[g.Index] };
        i.Row("Share of the basic wage bill", (g.Share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%");
        i.Row("Basic wages" + (unit != "" ? " " + unit : ""), ContractPlan.Money(g.Total, sym));
        i.Row("Players", g.Players.ToString(CultureInfo.InvariantCulture));
        if (g.Players > 0) i.Row("Average", ContractPlan.Money(g.Total / g.Players, sym));
        foreach (var l in g.Lines) i.Row(l.Name, $"{l.Players}  \u00b7  {ContractPlan.Money(l.Total, sym)}", Soft);
        return i;
    }
}
