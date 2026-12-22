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
//
// 0.10.13 (Nathan 21 Dec 23:56 on 0.10.12: "Decent. Let me click each group to see the players + contracts"): a part of
// the bar, or a group in the key under it, is clicked: FM's table gives way to that group's players and their contracts
// (picture and FM's player card, name as FM's link, position, age, squad status as the contract names it, basic wage, the
// share of the group's wages, contract end, renewal agreed or leaving), best paid first; the other groups are dimmed. The
// same group again, or "FM's table", brings FM's table back. The club's players are read once the bar is built, so a click
// finds them ready: the managed club's teams (Club.Teams, each team's Players) and its players out on loan, a player on two
// lists once (WageMix.Key), within Idle's budget. A player's group comes from the contract's squad status
// (FullContract.AgreedPlayingTime.DisplayValue, FM's own cell for it), the same names as FM's wage table rows; the log
// compares each group's players with FM's count.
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

    private static void Note(string s) { if (_notes++ < 30) Out.Line("financewages: " + s); }   // 0.10.13: 30 (the groups' lists add a few)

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
        try { _pane?.RemoveFromHierarchy(); } catch { }
        try { if (_table != null) _table.style.display = StyleKeyword.Null; } catch { }
        _frame = _box = null; _table = null;
        _src = IntPtr.Zero; _count = -1; _tries = 0; _builtVer = -1;
        DropPeople();
        _pane = _paneHead = _paneCols = _paneList = _paneView = null;
        _sel = -1; _groups = null; Parts.Clear(); Items.Clear(); Keep.Clear(); ToDraw.Clear();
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
            // 0.10.13: the club's players, a few a frame (after FM's own table rows)
            else if (PToAsk.Count > 0 && Idle.Take(now, out long pUntil))
            {
                bool first = true;
                while (PToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < pUntil)) { first = false; AskPerson(PToAsk.Dequeue()); }
                if (PToAsk.Count == 0) _pAskedAt = now;
            }
            // a chosen group's rows, a few a frame (the first ones at once)
            if (ToDraw.Count > 0) DrawSome();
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
            try { _pane?.RemoveFromHierarchy(); } catch { }
            try { if (_table != null) _table.style.display = StyleKeyword.Null; } catch { }   // 0.10.13: FM's table back
            Fm.Release(Handles); Fm.Release(PHandles);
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
        MountPane();
        Note("bar added over FM's wage table");
        return true;
    }

    private static void Read(float now)
    {
        PeopleTick(now);
        // a group's list is open and FM showed its table again (a rebind): hidden again under the list
        if (_sel >= 0 && _table != null)
        {
            var d = _table.style.display;   // Outlier's own setting on it, unless FM changed it since
            if (d.keyword != StyleKeyword.Undefined || d.value != DisplayStyle.None) { _table.style.display = DisplayStyle.None; Note("FM showed its table again: hidden under the group's list"); }
        }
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
        _groups = groups; _sym = sym; _unit = unit; _all = all;
        Draw(groups, all, players, sym, unit);
        if (_pState == 0) StartPeople();
        Note($"built: {Rows.Count} types, {players} players, basic bill {ContractPlan.Money(all, sym)}{(unit != "" ? " " + unit : "")}; factor {factor.ToString(CultureInfo.InvariantCulture)} ({votes.Values.Sum()} rows checked against FM's text, e.g. '{Rows.Select(r => r.Text).FirstOrDefault(t => t != "")}'); "
            + string.Join(", ", groups.Select(g => $"{g.Name} {g.Players} / {(g.Share * 100).ToString("0", CultureInfo.InvariantCulture)}%"))
            + (lines.Any(l => !totals.Contains(l) && WageMix.GroupOf(l.Name) == 4) ? "; in Others: " + string.Join(", ", lines.Where(l => !totals.Contains(l) && WageMix.GroupOf(l.Name) == 4).Select(l => $"{l.Name} ({l.Players})")) : "")
            + (totals.Count > 0 ? "; left out as FM's total: " + string.Join(", ", totals.Select(l => $"{l.Name} ({l.Players} players, {ContractPlan.Money(l.Total, sym)})")) : "; no total row found"));
    }

    private static void Draw(List<WageMix.Group> groups, double all, int players, string sym, string unit)
    {
        _box.Clear();
        Parts.Clear(); Items.Clear(); KeepBar.Clear();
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
        Lbl(cap, $"Basic wages{(unit != "" ? " " + unit : "")} of {players} players, {ContractPlan.Money(all, sym)} in all, from FM's table  \u00b7  click a group for its players and contracts", 11, Muted);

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
            Slots.Click(part, () => Choose(g.Index), KeepBar);   // 0.10.13
            Parts.Add((g.Index, part));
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
            Slots.Click(item, () => Choose(g.Index), KeepBar);   // 0.10.13
            Items.Add((g.Index, item));
        }
        _box.style.display = DisplayStyle.Flex;
        Fade.Reveal(_box, 0.16f);
        // the chosen group stays chosen (its list as it is), dimmed as before; gone from FM's table: FM's table back
        if (_sel >= 0 && !groups.Any(x => x.Index == _sel)) { _sel = -1; ApplyChoice(); }
        else Dim();
    }

    private static Tip.Info GroupTip(WageMix.Group g, string sym, string unit)
    {
        var i = new Tip.Info { Title = g.Name.ToUpperInvariant(), Accent = Colours[g.Index] };
        i.Row("Share of the basic wage bill", (g.Share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%");
        i.Row("Basic wages" + (unit != "" ? " " + unit : ""), ContractPlan.Money(g.Total, sym));
        i.Row("Players", g.Players.ToString(CultureInfo.InvariantCulture));
        if (g.Players > 0) i.Row("Average", ContractPlan.Money(g.Total / g.Players, sym));
        foreach (var l in g.Lines) i.Row(l.Name, $"{l.Players}  \u00b7  {ContractPlan.Money(l.Total, sym)}", Soft);
        i.Note = _sel == g.Index ? "Click again for FM's table" : "Click for these players and their contracts";
        return i;
    }

    // ---- 0.10.13: the club's players, and a group's list in place of FM's table -----------------------------------------

    private sealed class PP
    {
        public TypedValue Src;
        public Il2CppSystem.Object Obj;
        public string Raw = "", Pos = "", Pos2 = "", Ends = "", Txt = "";
        public double Num = double.NaN;
        public float Age = float.NaN;
        public bool Renewed, Leaving, Loan;
        public readonly WageMix.Pay Pay = new();
        public int Got;
    }
    private const int PAsks = 11;                 // a player's asks (AskPerson)
    private const int MaxPeople = 200, MaxTeams = 12;
    private const string ClubPath = "game.GameCurrentManagerClubTeam.Club";   // Finances is the managed club's (Youth reads the same)

    private static readonly List<PP> People = new();
    private static readonly Queue<PP> PToAsk = new();
    private static readonly Queue<TypedValue> TeamAsk = new();
    private static readonly Dictionary<IntPtr, PP> PSeen = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> PHandles = new();
    private static int _pState, _pGen, _pTeams = -1, _pTeamsDone, _pLoans = -1, _pVer, _pDoneVer = -1, _choiceNotes, _pFinishes;
    private static float _pAt, _pAskedAt = float.PositiveInfinity, _pLastAns, _pDoneAt;
    private static List<PP> _pDone;                // the players read, one each, wages in money
    private static string _pSym = "£", _pUnit = "";

    private static List<WageMix.Group> _groups;
    private static string _sym = "£", _unit = "";
    private static double _all;
    private static int _sel = -1;
    private static VisualElement _pane, _paneHead, _paneCols, _paneList, _paneView;
    private static readonly List<(int G, VisualElement E)> Parts = new(), Items = new();
    private static readonly List<object> Keep = new(), KeepBar = new();
    private static readonly Queue<Action> ToDraw = new();

    private static void DropPeople()
    {
        Fm.Release(PHandles);
        _pGen++;
        People.Clear(); PToAsk.Clear(); TeamAsk.Clear(); PSeen.Clear();
        _pState = 0; _pTeams = -1; _pTeamsDone = 0; _pLoans = -1; _pVer = 0; _pDoneVer = -1; _pFinishes = 0;
        _pAskedAt = float.PositiveInfinity; _pDone = null;
    }

    // Once the bar is built: the club's teams and its players out on loan.
    private static void StartPeople()
    {
        float now = Time.realtimeSinceStartup;
        _pState = 1; _pAt = _pLastAns = now;
        int gen = _pGen;
        Fm.Once(ClubPath + ".Teams", v =>
        {
            if (gen != _pGen || _pTeams >= 0) return;
            var l = Fm.AsList(v);
            int n = Math.Min(Fm.N(l), MaxTeams);
            _pTeams = n;
            for (int i = 0; i < n; i++) { var t = Fm.AsTyped(l[i]); if (t != null) TeamAsk.Enqueue(t); else _pTeamsDone++; }
            _pLastAns = Time.realtimeSinceStartup;
        });
        Fm.Once(ClubPath + ".PlayersOutOnLoan", v =>
        {
            if (gen != _pGen || _pLoans >= 0) return;
            _pLoans = Take(v, true);
            _pLastAns = Time.realtimeSinceStartup;
        });
        Note("reading the club's players for the groups' lists");
    }

    // A list of FM's players: each one not already taken is asked from Tick, a few a frame.
    private static int Take(TypedValue v, bool loan)
    {
        var l = Fm.AsList(v);
        int n = Fm.N(l), took = 0;
        for (int i = 0; i < n && People.Count < MaxPeople; i++)
        {
            var x = Fm.AsTyped(l[i]);
            if (x == null) continue;
            Il2CppSystem.Object obj = null;
            try { obj = x.Get(); } catch { }
            if (obj != null && PSeen.TryGetValue(obj.Pointer, out var seen)) { seen.Loan |= loan; continue; }   // on two of the club's lists
            var pp = new PP { Src = x, Obj = obj, Loan = loan };
            if (obj != null) PSeen[obj.Pointer] = pp;
            People.Add(pp);
            PToAsk.Enqueue(pp);
            took++;
        }
        if (took > 0) { _pAskedAt = float.PositiveInfinity; _pVer++; if (_pState == 1) _pState = 2; }
        return took;
    }

    // Every 0.25 s while the page is up: teams asked (not inside FM's answer), the reading finished when all is in.
    private static void PeopleTick(float now)
    {
        if (_pState == 0) return;
        int gen = _pGen;
        while (TeamAsk.Count > 0)
        {
            var t = TeamAsk.Dequeue();
            bool got = false;
            PHandles.Add(Fm.Request(t, "Players", v =>
            {
                if (got || v == null || gen != _pGen) return;   // a team's list taken once (FM may answer null first)
                got = true;
                _pTeamsDone++;
                Take(v, false);
                _pLastAns = Time.realtimeSinceStartup;
            }));
        }
        if (_pState == 1)
        {
            if (now - _pAt > 6f) { _pState = 3; Note("the club's players: no list came in 6 s (the groups' lists stay empty)"); Finish(now); }
            return;
        }
        if (_pState == 2)
        {
            if (PToAsk.Count > 0) return;
            bool lists = _pTeams >= 0 && _pTeamsDone >= _pTeams && _pLoans >= 0 || now - _pLastAns > 2f;
            bool answers = People.All(p => p.Got >= PAsks) || now - _pAskedAt > 3f;
            if (!lists || !answers) return;
            _pState = 3;
            Finish(now);
            return;
        }
        // a late answer (a value after a first null): the lists again, at most every 2 s
        if (_pVer != _pDoneVer && now - _pDoneAt > 2f) Finish(now);
    }

    private static void PReq(PP p, string path, Action<TypedValue> sink)
    {
        bool counted = false, got = false;
        PHandles.Add(Fm.Request(p.Src, path, v =>
        {
            if (got) return;
            if (!counted) { counted = true; p.Got++; }
            if (v == null) return;
            got = true; _pVer++;
            try { sink(v); } catch { }
        }));
    }

    private static double Dbl(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value; }
    private static bool Yes(TypedValue v)
    {
        var x = Fm.Num(v);
        if (x != null && !double.IsNaN(x.Value)) return x.Value != 0;
        return Str(v).Equals("true", StringComparison.OrdinalIgnoreCase);
    }
    private static bool LooksMoney(string s) => s != "" && !double.IsNaN(ContractPlan.ParseMoney(s).Value) && s.Any(ch => !char.IsDigit(ch) && ch != '.' && ch != ',' && ch != '-');

    // A player's asks: the paths FM's own cells show (Recruitment > Contracts, the squad's playing time cell, report tiles).
    private static void AskPerson(PP p)
    {
        var d = p.Pay;
        PReq(p, "Name", v => { p.Raw = v?.AsString() ?? ""; d.Name = Fm.Text(p.Raw); if (d.Name != "") Out.AddPrivate(new[] { d.Name }); });
        PReq(p, "Age", v => p.Age = (float)Dbl(v));
        PReq(p, "BestPositionShortString", v => p.Pos = Str(v));
        PReq(p, "PositionCombinedString", v => p.Pos2 = Str(v));
        PReq(p, "FullContract.AgreedPlayingTime.DisplayValue", v => { var s = Str(v); if (s != "") d.Type = s; });
        PReq(p, "FullContract.Wage", v => { p.Num = Dbl(v); if (p.Txt == "") { var s = Str(v); if (LooksMoney(s)) p.Txt = s; } });
        PReq(p, "FullContract.Wage.DisplayValue", v => { var s = Str(v); if (s != "") p.Txt = s; });
        PReq(p, "FullContract.EndDateShortText", v => { var s = Str(v); if (s != "") p.Ends = s; });
        PReq(p, "FullContract.HasAgreedRenewal", v => p.Renewed = Yes(v));
        PReq(p, "FullContract.WillLeaveAtEndOfContract", v => p.Leaving |= Yes(v));
        PReq(p, "FullContract.SetForRelease", v => p.Leaving |= Yes(v));
    }

    // The players read: wages in money (FM's number to the money its texts show, as Contracts), one each, the log's check
    // of each group against FM's table; the open list drawn again.
    private static void Finish(float now)
    {
        _pDoneVer = _pVer; _pDoneAt = now;
        var votes = new Dictionary<double, int>();
        string sym = null, unit = "";
        foreach (var p in People)
        {
            var (s0, money, u) = ContractPlan.ParseMoney(p.Txt);
            if (sym == null && s0 != null) sym = s0;
            if (unit == "" && u != "") unit = u;
            double f = ContractPlan.Factor(p.Num, money);
            if (!double.IsNaN(f)) votes[f] = votes.TryGetValue(f, out var c) ? c + 1 : 1;
        }
        double factor = votes.Count == 0 ? double.NaN : votes.OrderByDescending(kv => kv.Value).First().Key;
        var keys = new HashSet<string>();
        var done = new List<PP>();
        foreach (var p in People)
        {
            p.Pay.Wage = WageMix.WageOf(p.Num, ContractPlan.ParseMoney(p.Txt).Value, factor);
            p.Pay.Tag = p;
            var k = WageMix.Key(p.Raw, p.Pay.Name);
            if (k == null || !keys.Add(k)) continue;   // no name, or already listed
            done.Add(p);
        }
        _pDone = done;
        _pSym = sym ?? _sym; _pUnit = unit;
        if (_pFinishes++ == 0)
        {
            var pays = done.Select(p => p.Pay).ToList();
            string check = _groups == null ? "" : string.Join(", ", _groups.Select(g => $"{g.Name} {WageMix.Members(pays, g.Index).Count}/{g.Players}"));
            int noType = pays.Count(x => WageMix.GroupOfPlayer(x.Type) < 0), withWage = pays.Count(x => !double.IsNaN(x.Wage));
            Note($"players read: {done.Count} ({People.Count} asked; {_pTeamsDone} of {Math.Max(0, _pTeams)} teams, {Math.Max(0, _pLoans)} out on loan); squad status for {pays.Count - noType}, none for {noType}; wages for {withWage} "
                + $"(factor {(double.IsNaN(factor) ? "none" : factor.ToString(CultureInfo.InvariantCulture))}, e.g. '{People.Select(p => p.Txt).FirstOrDefault(t => t != "")}'); by group, read/FM's: {check}");
        }
        if (_sel >= 0 && _pane != null) DrawPane();   // the open list (a group is chosen only while its list shows)
    }

    // ---- the list ------------------------------------------------------------------------------------------------------

    private const float PRowH = 28, PPosW = 96, PAgeW = 52, PTypeW = 220, PWageW = 124, PShareW = 156, PEndsW = 132, PStateW = 132;
    private static readonly Color Gold = Hex(0xFFD60A);

    // In FM's frame between the bar and FM's table, hidden until a group is chosen; as tall as FM's table, which it stands
    // in for (FM's table is hidden meanwhile).
    private static void MountPane()
    {
        _pane = new VisualElement { name = "olr-wage-players" };
        var ps = _pane.style;
        ps.flexDirection = FlexDirection.Column;
        ps.alignSelf = Align.Stretch;
        ps.height = Length.Percent(100); ps.flexGrow = 1; ps.flexShrink = 1; ps.minHeight = 0;
        ps.display = DisplayStyle.None;
        _paneHead = Row(_pane);
        _paneHead.style.alignItems = Align.Center; _paneHead.style.height = 28; _paneHead.style.flexShrink = 0; _paneHead.style.marginBottom = 4;
        _paneCols = Row(_pane);
        _paneCols.style.flexShrink = 0;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.minHeight = 0;
        SlimScroll(sv);
        _pane.Add(sv);
        _paneList = sv.contentContainer;
        _paneView = sv.contentViewport;
        _frame.hierarchy.Insert(_frame.hierarchy.IndexOf(_table), _pane);
    }

    // A group clicked: its list in place of FM's table; the same group again (or the button): FM's table back.
    private static void Choose(int g)
    {
        try
        {
            _sel = _sel == g ? -1 : g;
            ApplyChoice();
            if (_choiceNotes++ < 6)
                Note(_sel < 0 ? "FM's table shown again"
                    : $"{WageMix.Groups[g]} chosen: " + (_pDone == null ? "the club's players are still being read" : $"{WageMix.Members(_pDone.Select(p => p.Pay), g).Count} players listed"));
        }
        catch (Exception e)
        {
            _sel = -1;
            try { if (_table != null) _table.style.display = StyleKeyword.Null; if (_pane != null) _pane.style.display = DisplayStyle.None; } catch { }
            Note("a group's list failed, FM's table kept: " + Hover.FirstLine(e.Message));
        }
    }

    private static void Dim()
    {
        foreach (var (g, e) in Parts) e.style.opacity = _sel < 0 || g == _sel ? new StyleFloat(StyleKeyword.Null) : 0.3f;
        foreach (var (g, e) in Items) e.style.opacity = _sel < 0 || g == _sel ? new StyleFloat(StyleKeyword.Null) : 0.45f;
    }

    private static void ApplyChoice()
    {
        Dim();
        if (_pane == null || _table == null) return;
        if (_sel < 0)
        {
            ToDraw.Clear();
            _pane.style.display = DisplayStyle.None;
            _table.style.display = StyleKeyword.Null;
            return;
        }
        _table.style.display = DisplayStyle.None;
        _pane.style.display = DisplayStyle.Flex;
        DrawPane();
    }

    private static VisualElement PCell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 140; }
        c.pickingMode = PickingMode.Ignore;
        row.Add(c);
        return c;
    }

    private static void PHead(VisualElement row, string text, float w, bool right)
    {
        var c = PCell(row, w, right);
        if (right) c.style.paddingRight = 8;
        var l = Lbl(c, text, 10.5f, Muted, true);
        l.style.letterSpacing = 0.8f;
    }

    private static void DrawPane()
    {
        ToDraw.Clear(); Keep.Clear();
        _paneHead.Clear(); _paneCols.Clear(); _paneList.Clear();
        if (_sel < 0) return;
        var g = _groups?.FirstOrDefault(x => x.Index == _sel);
        var col = Colours[_sel];

        var sw = new VisualElement();
        sw.style.width = 10; sw.style.height = 10; sw.style.marginRight = 8; sw.style.flexShrink = 0;
        sw.style.backgroundColor = col;
        Radius(sw, 2);
        sw.pickingMode = PickingMode.Ignore;
        _paneHead.Add(sw);
        var t = Lbl(_paneHead, WageMix.Groups[_sel].ToUpperInvariant(), 12, Text, true);
        t.style.letterSpacing = 1.1f; t.style.marginRight = 12;
        var list = _pDone == null ? null : WageMix.Members(_pDone.Select(p => p.Pay), _sel);
        string unit = _pUnit != "" ? " " + _pUnit : "";
        string facts;
        if (list == null) facts = "Reading the club's players...";
        else
        {
            double sum = list.Where(p => !double.IsNaN(p.Wage)).Sum(p => p.Wage);
            facts = $"{list.Count} player{(list.Count == 1 ? "" : "s")}  \u00b7  {ContractPlan.Money(sum, _pSym)}{unit} in basic wages";
            if (g != null) facts += $"  \u00b7  {(g.Share * 100).ToString(g.Share < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture)}% of the club's bill";
            if (g != null && list.Count != g.Players) facts += $"  \u00b7  FM's table counts {g.Players}";
        }
        var f = Lbl(_paneHead, facts, 11.5f, Soft);
        f.style.flexGrow = 1;
        ChipButton(_paneHead, "Back to FM's table", false, () => Choose(_sel), Keep);

        _paneCols.style.height = 24; _paneCols.style.alignItems = Align.Center;
        _paneCols.style.paddingLeft = 4; _paneCols.style.paddingRight = 4 + Gutter;   // the list's scroll bar (as Contracts)
        _paneCols.style.borderBottomWidth = 1; _paneCols.style.borderBottomColor = Line;
        PHead(_paneCols, "PLAYER", 0, false);
        PHead(_paneCols, "POSITION", PPosW, false);
        PHead(_paneCols, "AGE", PAgeW, true);
        PHead(_paneCols, "SQUAD STATUS", PTypeW, false);
        PHead(_paneCols, "BASIC WAGE" + unit.ToUpperInvariant(), PWageW, true);
        PHead(_paneCols, "SHARE OF THE GROUP", PShareW, true);
        PHead(_paneCols, "CONTRACT ENDS", PEndsW, false);
        PHead(_paneCols, "", PStateW, false);

        if (list == null || list.Count == 0)
        {
            var m = Lbl(_paneList, list == null ? "Reading the club's players and their contracts..." : "No player of the club has this squad status in FM.", 12, Muted);
            m.style.marginTop = 10; m.style.marginLeft = 4;
            return;
        }
        double total = list.Where(p => !double.IsNaN(p.Wage)).Sum(p => p.Wage);
        double top = list.Where(p => !double.IsNaN(p.Wage)).Select(p => p.Wage).DefaultIfEmpty(0).Max();
        foreach (var x in list) { var pp = (PP)x.Tag; ToDraw.Enqueue(() => PersonRow(pp, total, top, col)); }
        DrawSome();   // the first rows at once, the rest over the next frames
    }

    private static void DrawSome()
    {
        long until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(System.Diagnostics.Stopwatch.Frequency * 1.5 / 1000.0);
        bool first = true;
        while (ToDraw.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; ToDraw.Dequeue()(); }
    }

    private static string PosOf(PP p) => p.Pos != "" ? p.Pos : p.Pos2;

    private static void PersonRow(PP p, double total, double top, Color col)
    {
        if (_paneList == null) return;
        var d = p.Pay;
        var r = Row(_paneList);
        r.style.height = PRowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        r.style.paddingLeft = 4; r.style.paddingRight = 4;
        r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
        r.pickingMode = PickingMode.Position;

        var nc = PCell(r, 0, false);
        nc.pickingMode = PickingMode.Position;
        var icon = p.Obj != null ? PlayerIcon.For(nc, p.Obj, () => PersonTip(p), FaceSize.Row, Faces.Id(p.Raw, d.Name)) : null;
        Fill(NameLink(nc, p.Raw, d.Name, 12.5f, Text, true));
        string pos = PosOf(p);
        Fill(Lbl(PCell(r, PPosW, false), pos != "" ? pos : "-", 12, Soft));
        Lbl(PCell(r, PAgeW, true), float.IsNaN(p.Age) ? "-" : ((int)p.Age).ToString(CultureInfo.InvariantCulture), 12, Soft).style.marginRight = 8;
        Fill(Lbl(PCell(r, PTypeW, false), d.Type, 12, Soft));
        var wc = PCell(r, PWageW, true);
        wc.style.paddingRight = 8;
        Lbl(wc, ContractPlan.Money(d.Wage, _pSym), 12.5f, double.IsNaN(d.Wage) ? Muted : Text, true);
        var sc = PCell(r, PShareW, true);
        sc.style.paddingRight = 8;
        double sh = !double.IsNaN(d.Wage) && total > 0 ? d.Wage / total : double.NaN;
        if (!double.IsNaN(sh))
        {
            var bar = Slots.Bar(sc, top > 0 ? (float)(d.Wage / top) : 0f, col, 6, Track);   // full: the group's best paid
            bar.style.width = 64; bar.style.marginRight = 8; bar.style.flexShrink = 0;
            var pl = Lbl(sc, (sh * 100).ToString(sh < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%", 12, Soft);
            pl.style.width = 44; pl.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        else Lbl(sc, "-", 12, Muted);
        Lbl(PCell(r, PEndsW, false), p.Ends != "" ? p.Ends : "-", 12, Text);
        var st = PCell(r, PStateW, false);
        if (p.Renewed) Lbl(st, "Renewal agreed", 12, Soft);
        else if (p.Leaving) Lbl(st, "Leaving", 12, Gold, true);
        else if (p.Loan) Lbl(st, "Out on loan", 12, Muted);
        // the row's tip inside the list's view only, and not over the icon (FM's player card is there)
        Tip.Add(r, (lp, __) =>
        {
            var w = r.LocalToWorld(lp);
            if (_paneView == null || !_paneView.worldBound.Contains(w)) return null;
            if (icon != null && icon.worldBound.Contains(w)) return null;
            return PersonTip(p);
        });
    }

    private static Tip.Info PersonTip(PP p)
    {
        var d = p.Pay;
        int g = WageMix.GroupOfPlayer(d.Type);
        var i = new Tip.Info { Title = d.Name, Accent = g >= 0 ? Colours[g] : Hex(0x9DB9DA) };
        string pos = PosOf(p);
        if (pos != "") i.Row("Position", pos);
        if (!float.IsNaN(p.Age)) i.Row("Age", ((int)p.Age).ToString(CultureInfo.InvariantCulture));
        if (d.Type != "") i.Row("Squad status", d.Type);
        i.Row("Basic wage", ContractPlan.Money(d.Wage, _pSym) + (_pUnit != "" ? " " + _pUnit : ""));
        if (p.Ends != "") i.Row("Contract ends", p.Ends);
        if (p.Renewed) i.Row("Renewal", "Agreed");
        if (p.Leaving) i.Row("At the end", "Leaving");
        if (p.Loan) i.Row("Now", "Out on loan");
        i.Note = "From the player's contract in FM";
        return i;
    }
}
