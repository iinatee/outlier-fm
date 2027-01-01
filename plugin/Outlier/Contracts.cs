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

// 0.10.1 (WTS idea 13, the owner 21 Dec 22:08 "All five, in the doc's order"): a wage timeline on Recruitment > Contracts, the
// planning view FM lacks. Each player FM's contracts table lists, with their wage in this season and the next four, a gold
// ENDS chip in the season their contract ends, and FM's end date; under them, per season, the wage bill of the players
// listed, the club's wage budget (this season and next, where FM gives one) and the listed players' share of it, players
// under contract and contracts ending. Header and totals stay put while the players scroll.
//
// Two chips beside FM's Filter button switch between Outlier's timeline and FM's own table (FM's table is only hidden while
// the timeline shows; the choice is kept in outlier.cfg). Figures: ContractPlan. Read only: every figure is FM's own,
// read from the table's own list (FullContract.*) and the block's club.
// Anything that fails puts FM's table back for the session and logs one line.
internal static partial class Contracts
{
    private const string TileName = "RecruitmentContractsTable";   // the tile's name in FM's Contracts card
    public static bool Wants(string nm) => nm == TileName;

    // Which shows: Outlier's timeline (true) or FM's table. Settings reads and stores it ([Contracts] Opens).
    internal static bool Timeline = true;
    internal static Action<bool> Store;

    private sealed class P
    {
        public string No = "", Said = ""; public VisualElement El;      // No: its place in what was read; Said: what FM said under the columns added (ContractsCols)
        public TypedValue Src;
        public Il2CppSystem.Object Obj;
        public string Raw = "";
        // 0.10.6: per season, FM's number and FM's text ("£17.25K p/w"). In the 0.10.3 run no wage number answered (the
        // contract's wages are not plain numbers), only the text: the text's money is used where the number is missing.
        public readonly double[] Num = { double.NaN, double.NaN, double.NaN, double.NaN, double.NaN };
        public readonly string[] Txt = { "", "", "", "", "" };
        public readonly ContractPlan.Deal D = new();
    }

    private static readonly Answers _ans = new("contracts");   // 0.10.15
    private const double AskMs = 1.0;      // within the frame's background budget (Idle), at least a player a granted frame
    private const double BuildMs = 1.5;    // rows made a frame
    private const int MaxPlayers = 120;

    private static VisualElement _tile, _block, _switch, _panel, _chips, _chipRow, _list, _head, _foot, _cap, _status, _view;
    private static StreamedListView _table;
    private static IntPtr _src;
    private static int _count = -1, _setupTries, _notes, _gotVer, _builtVer = -1;
    private static float _next, _builtAt;
    private static bool _broken, _revealed, _clubAsked, _dateAsked;
    private static readonly List<P> Rows = new();
    private static readonly Queue<P> ToAsk = new();
    private static readonly Queue<Action> ToBuild = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new(), ClubHandles = new();
    private static readonly List<object> Keep = new();

    // the club's budget and FM's own figures (for the log's cross-check)
    private static double _b0 = double.NaN, _b1 = double.NaN;
    private static string _b0Text = "", _bShort = "", _spendShort = "";
    // the game's date: this season's end year (0 not known)
    private static int _thisEndGame;
    private static string _dateSeen = "";

    private static void Note(string s) { if (_notes++ < 30) Out.Line("contracts: " + s); }

    // From the census walk: FM's contracts table tile.
    public static void Notice(VisualElement tile)
    {
        if (_broken) return;
        if (_tile != null && _tile.Pointer == tile.Pointer && _tile.panel != null) return;
        Drop();
        _tile = tile;
        _next = 0;
        Note("Contracts table tile found");
    }

    private static void Drop(bool keepTile = false)
    {
        var tile = _tile;
        Fm.Release(Handles);
        Fm.Release(ClubHandles);
        Cols.Close(); Cols.Over(null); Extra.End(); _extraOf = new(); _extraAt = null; _res = null; _order = null;
        Rows.Clear(); ToAsk.Clear(); ToBuild.Clear(); Keep.Clear();
        try { _panel?.RemoveFromHierarchy(); } catch { }
        try { _chips?.RemoveFromHierarchy(); } catch { }
        _tile = _block = _switch = _panel = _chips = _chipRow = _list = _head = _foot = _cap = _status = _view = null;
        _table = null;
        _ans.Clear();
        _src = IntPtr.Zero; _count = -1; _setupTries = 0; _builtVer = -1;
        _revealed = _clubAsked = false;
        _b0 = _b1 = double.NaN; _b0Text = _bShort = _spendShort = "";
        if (keepTile) { _tile = tile; _next = 0; }
    }

    public static void Tick(float now)
    {
        if (_tile == null) return;
        try
        {
            if (_tile.panel == null) { Drop(); return; }
            // FM made the tile again at the same address: set up again on the new one
            if (_panel != null && _panel.panel == null) { Note("the block was made again: set up again"); Drop(true); return; }
            if (ToAsk.Count > 0) AskSome(Idle.ForPage());   // 0.10.15: on screen and waited for
            if (ToBuild.Count > 0) BuildSome();
            if (_panel != null && Timeline) ColsTick(now, now >= _next);
            if (now < _next && !_again) return;
            _next = _builtVer < 0 && Timeline ? now : now + 0.25f;   // 0.10.15: every frame until it is there
            if (_panel == null && !Setup(now)) { _next = now + (_setupTries < 10 ? 0.03f : 0.25f); return; }
            if (!Timeline) return;
            // FM's switch shows itself again (a rebind): hidden again under the timeline
            if (_switch.resolvedStyle.display != DisplayStyle.None) { _switch.style.display = DisplayStyle.None; Note("FM showed its table again: hidden under the timeline"); }
            Read(now);
        }
        catch (Exception e) { Fail(e); }
    }

    // A fault: FM's table back, Outlier's off for the session.
    private static void Fail(Exception e)
    {
        _broken = true;
        try { if (_switch != null) _switch.style.display = StyleKeyword.Null; } catch { }
        try { _panel?.RemoveFromHierarchy(); } catch { }
        try { _chips?.RemoveFromHierarchy(); } catch { }
        Out.Line("contracts: off for this session, FM's table shown: " + Hover.FirstLine(e.Message));
        Fm.Release(Handles); Fm.Release(ClubHandles);
        _tile = null;
    }

    // ---- setting up on FM's block ------------------------------------------------------------------------------------

    private static bool Setup(float now)
    {
        BlackBox.Made("contracts");
        _table = FindTable(_tile, 0);
        if (_table == null)
        {
            if (++_setupTries >= 40) { Note("no table in the tile after 10 s: nothing added"); _tile = null; }
            return false;
        }
        _switch = _table.hierarchy.parent;        // FM's switch between the table and its phone layout
        _block = _switch?.hierarchy.parent;      // the block's body: title row, switch, speak-to actions
        if (_switch == null || _block == null) { Note("the table has no block around it: nothing added"); _tile = null; return false; }

        _panel = new VisualElement { name = "olr-contracts" };
        var ps = _panel.style;
        ps.flexGrow = 1; ps.flexShrink = 1; ps.minHeight = 0; ps.alignSelf = Align.Stretch;
        ps.flexDirection = FlexDirection.Column;
        ps.backgroundColor = Hex(Olr.Well);
        Radius(_panel, 6);
        ps.paddingLeft = 12; ps.paddingRight = 12; ps.paddingTop = 10; ps.paddingBottom = 10;
        ps.marginTop = 4;
        ps.overflow = Overflow.Hidden;
        ps.display = DisplayStyle.None;
        int at = _block.hierarchy.IndexOf(_switch);
        _block.hierarchy.Insert(at + 1, _panel);

        _cap = Row(_panel);
        _cap.style.alignItems = Align.Center; _cap.style.flexShrink = 0; _cap.style.marginBottom = 8;
        _head = Row(_panel);
        _head.style.flexShrink = 0;
        var sv = new ScrollView(ScrollViewMode.Vertical);
        sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.minHeight = 0;
        SlimScroll(sv);
        _panel.Add(sv);
        _list = sv.contentContainer;
        _view = sv.contentViewport;
        Loader.Wait(_list, "Reading the contracts…", 210f, false);   // 0.10.18; the rows' first drawing clears the list
        _foot = new VisualElement();
        _foot.style.flexShrink = 0;
        _panel.Add(_foot);

        Cols.Strip = () => ColumnDrag.Of(_head, _panel, 8, _at.Select(c => (c.C.Key, c.C.Name, c.W, c.C.Key != "seasons")), "name", true); Cols.Over(_panel); Cols.Hear(_panel, At, Keep);
        Chips();
        Apply();
        Note($"timeline added under FM's table in its block ({_block.hierarchy.childCount} parts); opens on {(Timeline ? "Outlier's timeline" : "FM's table")}");
        return true;
    }

    private static StreamedListView FindTable(VisualElement e, int d)
    {
        if (e == null || d > 12) return null;
        var t = e.TryCast<StreamedListView>();
        if (t != null && e.name == "table") return t;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var r = FindTable(e.hierarchy[i], d + 1);
            if (r != null) return r;
        }
        return null;
    }

    // The two chips, beside FM's Filter button (the title row's right-hand group), or in a row of their own over the table.
    private static void Chips()
    {
        VisualElement host = null;
        int at = _block.hierarchy.IndexOf(_switch);
        var title = at > 0 ? _block.hierarchy[at - 1] : null;
        if (title != null) host = WithClass(title, "justify-content-end", 0);
        _chipRow = new VisualElement { name = "olr-contracts-chips" };
        _chipRow.style.flexDirection = FlexDirection.Row; _chipRow.style.alignItems = Align.Center;
        _chipRow.style.marginRight = 10; _chipRow.style.flexShrink = 0;
        if (host != null) { host.hierarchy.Insert(0, _chipRow); _chips = _chipRow; }
        else
        {
            _chips = new VisualElement();
            _chips.style.flexDirection = FlexDirection.Row; _chips.style.justifyContent = Justify.FlexEnd;
            _chips.style.alignSelf = Align.Stretch; _chips.style.marginBottom = 4;
            _chips.Add(_chipRow);
            _block.hierarchy.Insert(at, _chips);
            Note("FM's title row has no right-hand group: the chips have a row of their own");
        }
        DrawChips();
    }

    private static VisualElement WithClass(VisualElement e, string cls, int d)
    {
        if (e == null || d > 3) return null;
        if (e.ClassListContains(cls)) return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var r = WithClass(e.hierarchy[i], cls, d + 1);
            if (r != null) return r;
        }
        return null;
    }

    private static void DrawChips()
    {
        _chipRow.Clear();
        ChipButton(_chipRow, "Wage timeline", Timeline, () => Choose(true), Keep);
        ChipButton(_chipRow, "FM's table", !Timeline, () => Choose(false), Keep);
    }

    private static void Choose(bool timeline)
    {
        try { Pick(timeline); } catch (Exception e) { Fail(e); }
    }

    private static void Pick(bool timeline)
    {
        if (Timeline == timeline) return;
        Timeline = timeline;
        try { Store?.Invoke(timeline); } catch { }
        DrawChips();
        Cols.Close();
        Apply();
        _next = 0;
        Note(timeline ? "Outlier's timeline chosen" : "FM's table chosen");
    }

    private static void Apply()
    {
        if (_panel == null) return;
        if (Timeline) _switch.style.display = DisplayStyle.None; else _switch.style.display = StyleKeyword.Null;
        _panel.style.display = Timeline ? DisplayStyle.Flex : DisplayStyle.None;
        if (Timeline && !_revealed) { _revealed = true; Fade.Reveal(_panel, 0.16f); }
    }

    // ---- reading -------------------------------------------------------------------------------------------------------

    private static void Read(float now)
    {
        if (!_clubAsked) AskClub();
        if (!_dateAsked) AskDate();
        Il2CppSystem.Collections.IList src = null;
        try { src = _table.SourceData; } catch { }
        if (src == null) return;   // FM has not bound its table yet
        int n = Fm.N(src);
        IntPtr ptr = src == null ? IntPtr.Zero : src.Pointer;
        if (ptr != _src || n != _count)
        {
            _src = ptr; _count = n; _builtVer = -1;
            Fm.Release(Handles);
            Rows.Clear(); ToAsk.Clear(); ToBuild.Clear(); _ans.Clear();
            for (int i = 0; i < Math.Min(n, MaxPlayers); i++)
            {
                var row = Fm.AsTyped(src[i]);
                if (row == null) continue;
                var p = new P { Src = row, No = i.ToString(CultureInfo.InvariantCulture) };
                try { p.Obj = row.Get(); } catch { }
                Rows.Add(p);
                ToAsk.Enqueue(p);
            }
            _gotVer++; _extraOf = new(); _extraAt = null; _order = null;
            if (n > MaxPlayers) Note($"{n} players listed: the first {MaxPlayers} read");
            Note($"reading {Rows.Count} contracts");
            return;
        }
        if (ToAsk.Count > 0) return;
        // 0.10.15: a figure FM never sends (a season's wage as text) no longer holds the page for 3 s
        if (_builtVer < 0 && !_ans.Settled(now, Rows.All(p => p.D.Name != ""), 3f)) return;
        if (Cols.Own && Math.Abs(RowW - _drawnW) > 2) _again = true;      // the window has another size
        if (_builtVer == _gotVer && !_again || !Ready) return;
        if (_builtVer >= 0 && !_again && now - _builtAt < 0.5f) return;   // a late answer: drawn again at most twice a second
        _builtVer = _gotVer; _again = false;
        _builtAt = now;
        Build();
    }

    private static void AskSome(long until)
    {
        bool first = true;
        while (ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            Ask(ToAsk.Dequeue());
        }
        if (ToAsk.Count == 0) _next = 0;
    }

    // 0.10.6: FM may answer null first and the value a moment later (Slots.Num waits for it): the first answer counts the
    // ask as in, and a value that comes after a null is still taken (a rebuild follows, at most every 2 s).
    private static void Req(P p, string path, Action<TypedValue> sink)
    {
        bool counted = false, got = false;
        _ans.Sent(path);
        Handles.Add(Fm.Request(p.Src, path, v =>
        {
            if (got) return;
            if (!counted) { counted = true; _ans.In(path); }
            if (v == null) return;
            got = true; _gotVer++;
            try { sink(v); } catch { }
        }));
    }

    private static string Str(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }
    private static double Dbl(TypedValue v) { var x = Fm.Num(v); return x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value; }
    private static bool Yes(TypedValue v)
    {
        var x = Fm.Num(v);
        if (x != null && !double.IsNaN(x.Value)) return x.Value != 0;
        return Str(v).Equals("true", StringComparison.OrdinalIgnoreCase);
    }

    private static readonly string[] WagePaths = { "FullContract.Wage", "FullContract.WageNextSeason", "FullContract.WageTwoSeasonsTime", "FullContract.WageThreeSeasonsTime", "FullContract.WageFourSeasonsTime" };

    private static bool LooksMoney(string s) => s != "" && !double.IsNaN(ContractPlan.ParseMoney(s).Value) && s.Any(ch => !char.IsDigit(ch) && ch != '.' && ch != ',' && ch != '-');

    private static void Ask(P p)
    {
        var d = p.D;
        Req(p, "Name", v => { p.Raw = v?.AsString() ?? ""; d.Name = Fm.Text(p.Raw); if (d.Name != "") Out.AddPrivate(new[] { d.Name }); });
        Req(p, "Age", v => d.Age = (float)Dbl(v));
        for (int k = 0; k < WagePaths.Length; k++)
        {
            int kk = k;
            Req(p, WagePaths[k], v =>
            {
                p.Num[kk] = Dbl(v);
                if (p.Txt[kk] == "") { var s = Str(v); if (LooksMoney(s)) p.Txt[kk] = s; }
            });
            Req(p, WagePaths[k] + ".DisplayValue", v => { var s = Str(v); if (s != "") p.Txt[kk] = s; });
        }
        Req(p, "FullContract.EndDateShortText", v => { var s = Str(v); if (s != "") d.Ends = s; });
        Req(p, "FullContract.HasAgreedRenewal", v => d.Renewed = Yes(v));
        Req(p, "FullContract.WillLeaveAtEndOfContract", v => d.Leaving |= Yes(v));
        Req(p, "FullContract.SetForRelease", v => d.Leaving |= Yes(v));
    }

    private static void AskClub()
    {
        _clubAsked = true;
        var club = Fm.Context(_table, "club", out var where);
        if (club == null) { Note("no club above the tile: no budget line"); return; }
        void Q(string path, Action<TypedValue> sink)
        {
            bool done = false;
            ClubHandles.Add(Fm.Request(club, path, v => { if (done) return; done = true; _gotVer++; try { sink(v); } catch { } }));
        }
        Q("WageBudget", v => _b0 = Dbl(v));
        Q("WageBudget.DisplayValue", v => _b0Text = Str(v));
        Q("WageBudgetNextSeason", v => _b1 = Dbl(v));
        Q("WagesData.CurrentWageBudgetValueWithShortText", v => _bShort = Str(v));
        Q("WagesData.CurrentWageTotalValueWithShortText", v => _spendShort = Str(v));
        Note($"club from {where}");
    }

    // The game's date, for this season's years: the first path that gives a day and month wins.
    private static void AskDate()
    {
        _dateAsked = true;   // once a session (the season moves on with it: a new save reads it again, NewSave)
        foreach (var path in new[] { "game.CurrentGameDate", "game.CurrentGameDateString" })
        {
            var pth = path;
            Fm.Once(pth, v =>
            {
                string s = Str(v);
                var (y, m) = ContractPlan.ParseDate(s);
                if (_dateSeen == "") _dateSeen = $"{pth} '{s}'";
                if (_thisEndGame == 0 && y > 0 && m > 0) { _thisEndGame = ContractPlan.SeasonEnd(y, m); _dateSeen = $"{pth} '{s}'"; _gotVer++; }
            });
        }
    }

    public static void NewSave() { Cols.Close(); Extra.NewSave(); _extraAt = null; _dateAsked = false; _thisEndGame = 0; _dateSeen = ""; }

    // ---- drawing -------------------------------------------------------------------------------------------------------

    private static string _sym = "£", _unit = "";
    private static ContractPlan.Result _res;
    private static List<P> _order;

    private static void Build()
    {
        BlackBox.Made("contracts");
        var deals = Rows.Select(p => p.D).ToList();
        // FM's number to money: the most common factor between a wage's number and its text
        var votes = new Dictionary<double, int>();
        string sym = null, unit = null;
        foreach (var p in Rows)
            for (int k = 0; k < ContractPlan.Seasons; k++)
            {
                var (s, money, u) = ContractPlan.ParseMoney(p.Txt[k]);
                if (sym == null && s != null) sym = s;
                if (unit == null && u != "") unit = u;
                double f = ContractPlan.Factor(p.Num[k], money);
                if (!double.IsNaN(f)) votes[f] = votes.TryGetValue(f, out var c) ? c + 1 : 1;
            }
        double factor = votes.Count == 0 ? double.NaN : votes.OrderByDescending(kv => kv.Value).First().Key;
        // each season's wage in money: FM's number times the factor where both are known, else the money in FM's text
        int fromNum = 0, fromText = 0;
        foreach (var p in Rows)
            for (int k = 0; k < ContractPlan.Seasons; k++)
            {
                double num = p.Num[k], txt = ContractPlan.ParseMoney(p.Txt[k]).Value;
                if (!double.IsNaN(num) && !double.IsNaN(factor)) { p.D.Wage[k] = num * factor; fromNum++; }
                else if (!double.IsNaN(txt)) { p.D.Wage[k] = txt; fromText++; }
                else if (!double.IsNaN(num) && double.IsNaN(factor) && num == 0) p.D.Wage[k] = 0;
                else p.D.Wage[k] = double.NaN;
            }
        _sym = sym ?? "£"; _unit = unit ?? "";
        _res = ContractPlan.Work(deals, _thisEndGame, 1);
        _order = Rows.Where(p => p.D.Name != "").ToList();
        _order.Sort((a, b) => ContractPlan.Order(a.D, b.D));

        // the budget in the wages' money and unit
        var (bs, bMoney, bUnit) = ContractPlan.ParseMoney(_b0Text != "" ? _b0Text : _bShort);
        double bf = ContractPlan.Factor(_b0, bMoney);
        if (double.IsNaN(bf)) bf = double.IsNaN(factor) ? 1 : factor;
        double conv = 1;
        double py = ContractPlan.PerYear(_unit), bpy = ContractPlan.PerYear(bUnit);
        if (py > 0 && bpy > 0) conv = bpy / py;
        double budget0 = !double.IsNaN(_b0) ? _b0 * bf * conv : bMoney * conv;
        double budget1 = !double.IsNaN(_b1) ? _b1 * bf * conv : double.NaN;
        // FM's "Next season's budget: Not yet announced" is a 0, not a budget of nothing
        if (!(budget0 > 0)) budget0 = double.NaN;
        if (!(budget1 > 0)) budget1 = double.NaN;

        _at = Placed(); Order_(); ToBuild.Clear();
        DrawCaption();
        DrawHead();
        foreach (var p in Rows) p.El = null;
        _list.Clear();
        _status = null;
        if (_order.Count == 0) { _status = Lbl(_list, "No contracts to show for these players.", 12, Muted); _status.style.marginTop = 10; }
        foreach (var p0 in _order) { var p = p0; ToBuild.Enqueue(() => DrawRow(p)); }
        DrawFoot(budget0, budget1);

        int wagesAnswered = Rows.Count(p => !double.IsNaN(p.D.Wage[1]));
        var f0 = Rows.FirstOrDefault();
        if (f0 != null)
            Note($"first row's answers: numbers {string.Join(" / ", f0.Num.Select(x => x.ToString(CultureInfo.InvariantCulture)))}; texts '{string.Join("' / '", f0.Txt)}'; ends '{f0.D.Ends}'");
        Note($"timeline: {_order.Count} players; money factor {(double.IsNaN(factor) ? "none" : factor.ToString(CultureInfo.InvariantCulture))} ({votes.Values.Sum()} numbers checked against FM's text, e.g. '{Rows.Select(p => p.Txt[0]).FirstOrDefault(t => t != "")}'), unit '{_unit}'; wages from numbers {fromNum}, from FM's text {fromText}; "
            + $"next season's wage answered for {wagesAnswered}; end season by wages {_res.ByWage}, by date {_res.ByDate}, not known {_res.Unknown}; wages and date agree {_res.Agree}, differ {_res.Disagree}; carried {_res.Carried}; "
            + $"this season ends {(_res.ThisEnd > 0 ? _res.ThisEnd.ToString(CultureInfo.InvariantCulture) : "?")} (from {(_res.ThisEndFrom == "" ? "nothing" : _res.ThisEndFrom)}; game date {(_dateSeen == "" ? "not answered" : _dateSeen)}); "
            + $"bill {string.Join(" / ", _res.Bill.Select(b => ContractPlan.Money(b, _sym)))}; budget {ContractPlan.Money(budget0, _sym)} / {ContractPlan.Money(budget1, _sym)} (FM's '{_b0Text}' '{_bShort}', number {_b0}, next {_b1}); FM's own spend '{_spendShort}'");
    }

    private static void BuildSome()
    {
        long until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(System.Diagnostics.Stopwatch.Frequency * BuildMs / 1000.0);
        bool first = true;
        while (ToBuild.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            ToBuild.Dequeue()();
        }
    }

    // column widths: name, age, ends, (five seasons share the rest), share of this season's bill
    private const float NameW = 290, AgeW = 48, EndsW = 118, ShareW = 128, RowH = 30;
    private static Color Gold => Hex(0xFFD60A); private static Color Seg => Hex(Olr.Lifted); private static Color SegCarried => Hex(Olr.Bar); private static Color Accent => Hex(Olr.Accent);

    private static VisualElement Mid(VisualElement cell) { cell.style.justifyContent = Justify.Center; cell.style.paddingLeft = cell.style.paddingRight = 0; return cell; }
    private static VisualElement Cell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 96; }
        c.pickingMode = PickingMode.Ignore;
        row.Add(c);
        return c;
    }

    private static void H(VisualElement row, string text, float w, bool right)
    {
        var c = Cell(row, w, right);
        if (right) Mid(c);
        ColLbl(c, text);
    }

    private static void DrawCaption()
    {
        _cap.Clear();
        var accent = new VisualElement();
        accent.style.width = 3; accent.style.height = 12; accent.style.marginRight = 8;
        accent.style.backgroundColor = Accent;
        _cap.Add(accent);
        var t = HeadLbl(_cap, "WAGE TIMELINE");
        t.style.flexGrow = 1;
        string unit = _unit != "" ? " " + _unit : "";
        // FM's own club-wide figures beside ours (the timeline's totals are the listed players' only)
        string club = _spendShort != "" && _bShort != "" ? $"  \u00b7  whole club now {_spendShort} of a {_bShort} budget (FM)" : "";
        Lbl(_cap, $"Wages{unit} as FM gives them, a season at a time  \u00b7  totals are for the players listed{club}", 11, Muted);
        var gap = new VisualElement(); gap.style.width = 10; gap.style.flexShrink = 0; _cap.Add(gap); HeadKeep.Clear(); Cols.Button(_cap, HeadKeep);
    }

    private static readonly List<object> HeadKeep = new();
    private static void DrawHead()
    {
        _head.Clear();
        _head.style.height = 26; _head.style.alignItems = Align.Center;
        _head.style.paddingLeft = 8; _head.style.paddingRight = 8 + Gutter;
        _head.style.borderBottomWidth = 1; _head.style.borderBottomColor = Line;
        foreach (var (c, _, w) in _at)
        {
            if (c.Key == "seasons")
            {
                for (int k = 0; k < ContractPlan.Seasons; k++) H(_head, ContractPlan.SeasonName(k, _res.ThisEnd).ToUpperInvariant(), w / ContractPlan.Seasons, true);
                continue;
            }
            var cell = Cell(_head, w, c.Align > 0); cell.style.height = 26; cell.pickingMode = PickingMode.Position;
            Mid(cell);
            var l = ColLbl(cell, c.Heading); string key = c.Key; if (_sort == key) { l.style.color = Text; l.style.unityFontStyleAndWeight = FontStyle.Bold; }
            ColumnDrag.Ground(cell, _sort == key); Cols.Acts[key] = () => Sort(key);
            { var of = c; Tip.Add(cell, (_, __) => ColumnHost.Told(of, of.Key == "name", Accent)); }
        }
    }

    private static void DrawRow(P p)
    {
        if (_list == null) return;
        var d = p.D;
        var r = Row(_list);
        r.style.height = RowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        r.style.paddingLeft = 8; r.style.paddingRight = 8;
        r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
        r.pickingMode = PickingMode.Position;

        p.El = r; p.Said = ColumnHost.Says(Extra, Id(p), _at);
        VisualElement icon = null;
        foreach (var (col, _, width) in _at)
        {
            switch (col.Key)
            {
                case "name":
                    var nc = Cell(r, width, false);
                    nc.pickingMode = PickingMode.Position;
                    icon = p.Obj != null ? PlayerIcon.For(nc, p.Obj, () => RowTip(p), FaceSize.Row, Faces.Id(p.Raw, d.Name)) : null;
                    Fill(NameLink(nc, p.Raw, d.Name, 12.5f, Text, true));
                    break;
                case "age": Lbl(Mid(Cell(r, width, true)), float.IsNaN(d.Age) ? "-" : ((int)d.Age).ToString(CultureInfo.InvariantCulture), 12, Soft); break;
                case "expires":
                    var ec = Cell(r, width, false); if (Cols.Own) ec.style.paddingLeft = OwnCols.Pad;
                    Lbl(ec, d.Ends != "" ? d.Ends : "-", 12, d.EndSeason == 0 ? Text : Soft);
                    break;
                case "seasons": Seasons_(r, d, width); break;
                case "share": Share_(r, d, width); break;
                default:
                    var xc = Cell(r, width, col.Align > 0); if (col.Align <= 0) xc.style.paddingLeft = OwnCols.Pad; else Mid(xc);
                    ColumnHost.Value(xc, Extra.Of(Id(p), col.Key), Extra.Known(Id(p), col.Key), width - OwnCols.Pad - 2, 12, Soft, Muted);
                    break;
            }
        }
        // 0.10.6 (run 0.10.3): a row scrolled out of the list still took the mouse (its tip showed over the Clauses tile
        // below), and the row's tip lay over FM's player card on the icon: only the part of a row inside the list's view,
        // and not its icon, shows the row's tip
        Tip.Add(r, (lp, __) =>
        {
            var w = r.LocalToWorld(lp);
            if (_view == null || !_view.worldBound.Contains(w)) return null;
            if (icon != null && icon.worldBound.Contains(w)) return null;
            return RowTip(p);
        });
    }

    // The wage of each season, a piece a season
    private static void Seasons_(VisualElement r, ContractPlan.Deal d, float width)
    {
        for (int k = 0; k < ContractPlan.Seasons; k++)
        {
            var c = Cell(r, width / ContractPlan.Seasons, true);
            c.style.height = RowH;
            double w = d.Shown[k];
            if (double.IsNaN(w)) continue;
            bool startHere = k == 0, endHere = k == d.EndSeason;
            var seg = new VisualElement();
            seg.style.flexGrow = 1; seg.style.height = 22;
            seg.style.flexDirection = FlexDirection.Row; seg.style.alignItems = Align.Center; seg.style.justifyContent = Justify.FlexEnd;
            seg.style.backgroundColor = d.Carried[k] ? SegCarried : Seg;
            seg.style.paddingRight = endHere ? 4 : 8; seg.style.paddingLeft = 6;   // the wage's right edge where the heading's is
            seg.style.marginLeft = startHere ? 4 : 0;
            seg.style.marginRight = endHere ? 4 : 0;
            if (startHere) { seg.style.borderTopLeftRadius = 4; seg.style.borderBottomLeftRadius = 4; }
            if (endHere) { seg.style.borderTopRightRadius = 4; seg.style.borderBottomRightRadius = 4; }
            seg.pickingMode = PickingMode.Ignore;
            c.Add(seg);
            if (!endHere) { seg.style.justifyContent = Justify.Center; seg.style.paddingRight = seg.style.paddingLeft = 0; }
            if (endHere)
            {
                string chip = d.Renewed ? "RENEWED" : d.Leaving ? "LEAVING" : "ENDS";
                var b = new VisualElement();
                b.style.height = 16; b.style.paddingLeft = 6; b.style.paddingRight = 6; b.style.marginRight = 8; b.style.flexShrink = 0;
                b.style.alignItems = Align.Center; b.style.justifyContent = Justify.Center;
                b.style.backgroundColor = d.Renewed ? Hex(Olr.Action) : Gold;
                Radius(b, 4);
                b.pickingMode = PickingMode.Ignore;
                seg.Add(b);
                Lbl(b, chip, 9.5f, d.Renewed ? Text : Deep, true);
                // the chip first, the wage after it at the right
                var spacer = new VisualElement(); spacer.style.flexGrow = 1; spacer.pickingMode = PickingMode.Ignore;
                seg.Insert(0, spacer);
            }
            var wl = Lbl(seg, ContractPlan.Money(w, _sym), 12, d.Carried[k] ? Muted : Text);
            wl.style.unityTextAlign = TextAnchor.MiddleRight;
            wl.style.flexShrink = 0;
        }
    }

    private static void Share_(VisualElement r, ContractPlan.Deal d, float width)
    {
        var sc = Cell(r, width, true);
        sc.style.paddingRight = 8;
        double bill = _res.Bill[0];
        double sh = !double.IsNaN(d.Shown[0]) && bill > 0 ? d.Shown[0] / bill : double.NaN;
        if (!double.IsNaN(sh))
        {
            var bar = Slots.Bar(sc, (float)sh / 0.2f, Accent, 6, Track);   // full bar = a fifth of the bill
            bar.style.width = 56; bar.style.marginRight = 8; bar.style.flexShrink = 0;
            var pl = Lbl(sc, (sh * 100).ToString(sh < 0.1 ? "0.0" : "0", CultureInfo.InvariantCulture) + "%", 12, Soft);
            pl.style.width = 40; pl.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        else Lbl(sc, "-", 12, Muted);
    }

    private static Tip.Info RowTip(P p)
    {
        var d = p.D;
        var i = new Tip.Info { Title = d.Name, Accent = Gold };
        if (d.Ends != "") i.Row("Contract ends", d.Ends);
        if (d.EndSeason >= 0 && d.EndSeason < ContractPlan.Later) i.Row("Last season", ContractPlan.SeasonName(d.EndSeason, _res.ThisEnd));
        if (d.Renewed) i.Row("Renewal", "Agreed");
        if (d.Leaving) i.Row("At the end", "Leaving");
        for (int k = 0; k < ContractPlan.Seasons; k++)
            if (!double.IsNaN(d.Shown[k])) i.Row(ContractPlan.SeasonName(k, _res.ThisEnd), ContractPlan.Money(d.Shown[k], _sym) + (d.Carried[k] ? " (FM gives none: the season before's)" : ""), d.Carried[k] ? Muted : Text);
        if (_unit != "") i.Note = "Wages " + _unit + ", as FM gives them for each season of the contract";
        return i;
    }

    private static void DrawFoot(double budget0, double budget1)
    {
        _foot.Clear();
        int at = _at.FindIndex(c => c.C.Key == "seasons"); _foot.style.display = at < 0 ? DisplayStyle.None : DisplayStyle.Flex; if (at < 0) return;      // the sums stand under the seasons
        float before = _at.Take(at).Sum(c => c.W), each = _at[at].W / ContractPlan.Seasons, after = _at.Skip(at + 1).Sum(c => c.W);
        _foot.style.borderTopWidth = 1; _foot.style.borderTopColor = Line;
        _foot.style.paddingTop = 4;
        var budgets = new[] { budget0, budget1, double.NaN, double.NaN, double.NaN };

        VisualElement FootRow(string label)
        {
            var r = Row(_foot);
            r.style.height = 24; r.style.alignItems = Align.Center;
            r.style.paddingLeft = 8; r.style.paddingRight = 8 + Gutter;
            ColLbl(Cell(r, before, false), label);
            return r;
        }
        void Value(VisualElement r, string text, Color col, bool bold = false)
        {
            var c = Cell(r, each, true);
            Mid(c);
            Lbl(c, text, 12, col, bold).style.unityTextAlign = TextAnchor.MiddleCenter;
        }

        var bill = FootRow("WAGE BILL");
        for (int k = 0; k < ContractPlan.Seasons; k++) Value(bill, _res.Under[k] > 0 ? ContractPlan.Money(_res.Bill[k], _sym) : "-", Text, true);
        if (after > 0) Cell(bill, after, true);

        bool anyBudget = !double.IsNaN(budget0) || !double.IsNaN(budget1);
        if (anyBudget)
        {
            var bud = FootRow("CLUB WAGE BUDGET");
            for (int k = 0; k < ContractPlan.Seasons; k++) Value(bud, double.IsNaN(budgets[k]) ? "-" : ContractPlan.Money(budgets[k], _sym), double.IsNaN(budgets[k]) ? Muted : Soft);
            if (after > 0) Cell(bud, after, true);
            // the budget is the whole club's, the bill only the listed players': their share of it, not a "room left"
            var share = FootRow("LISTED PLAYERS' SHARE");
            for (int k = 0; k < ContractPlan.Seasons; k++)
            {
                if (double.IsNaN(budgets[k]) || _res.Under[k] == 0) { Value(share, "-", Muted); continue; }
                double f = _res.Bill[k] / budgets[k];
                Value(share, (f * 100).ToString("0", CultureInfo.InvariantCulture) + "% of the budget", f > 1 ? Hex(Scale.Low) : Soft, f > 1);
            }
            if (after > 0) Cell(share, after, true);
        }
        var under = FootRow("UNDER CONTRACT");
        for (int k = 0; k < ContractPlan.Seasons; k++) Value(under, _res.Under[k].ToString(CultureInfo.InvariantCulture), Soft);
        if (after > 0) Cell(under, after, true);
        var end = FootRow("CONTRACTS ENDING");
        for (int k = 0; k < ContractPlan.Seasons; k++) Value(end, _res.Ending[k].ToString(CultureInfo.InvariantCulture), _res.Ending[k] > 0 ? Gold : Muted, _res.Ending[k] > 0);
        if (after > 0) Cell(end, after, true);
    }
}
