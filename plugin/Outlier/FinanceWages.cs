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

// 0.10.2 (WTS idea 17, the owner 21 Dec 22:08 "All five, in the doc's order"): Club > Finances > Wages lists the wage bill by
// player type in a long table whose bars are a few pixels wide. Over that table Outlier puts one bar of the whole basic wage
// bill split by squad status (key players, rotation, back-ups, prospects, others: WageMix), with each group's players,
// weekly total and share beside it; a part's tip lists the player types in it. FM's balance projection is FM's own chart
// on the finance overview (Finance.cs gives it hover values), so nothing is added for it.
// Read only: FM's own table rows (Club.WagesData.PlayerTypeWageData: Name, Quantity, TotalBasicWage). A fault takes the
// bar away for the session and logs one line. Part of [Views] Finances.
//
// 0.10.13 (owner 21 Dec 23:56 on 0.10.12: "Decent. Let me click each group to see the players + contracts"): a part of
// the bar, or a group in the key under it, is clicked: FM's table gives way to that group's players and their contracts
// (picture and FM's player card, name as FM's link, position, age, squad status as the contract names it, basic wage, the
// share of the group's wages, contract end, renewal agreed or leaving), best paid first; the other groups are dimmed. The
// same group again, or "FM's table", brings FM's table back. The club's players are read once the bar is built, so a click
// finds them ready: the managed club's teams (Club.Teams, each team's Players) and its players out on loan, a player on two
// lists once (WageMix.Key), within Idle's budget. A player's group comes from the contract's squad status
// (FullContract.AgreedPlayingTime.DisplayValue, FM's own cell for it), the same names as FM's wage table rows; the log
// compares each group's players with FM's count.
//
// 0.10.14 (owner 22 Dec 01:36 on 0.10.13: "Add more information to the wages screen & replace the whole table with an
// outlier version"; 02:13 he picked "Build it as drawn": screens/wages/v1-wages-table-before-and-after.png and
// v1-wages-group-before-and-after.png). FM's table is replaced for good by Outlier's page under the bar:
//  * all groups: on the left "By player type", FM's rows in the bar's groups (players, basic wages with a bar, share of the
//    bill, lowest, average, highest, advised maximum, the highest as a share of it, room left), types with no players on
//    one line; on the right the wage budget, all of it (each group, bonuses and other pay, what is left), a player on
//    average in each group, and the committed wage total;
//  * a group clicked: its players (picture and FM's card, position, age, squad status, basic wage, share of the group,
//    share of his type's advised maximum, contract end, years left) and its player types; on the right the group at a
//    glance and when its contracts end, season by season. The same group again, or "All groups", goes back.
// FM's header above stays FM's, tidied: its figures no longer squeezed onto their labels (its column was shrunk by the
// table under it, which is 100% high), "of the wage budget used" under the percentage, the three figures in thirds and
// FM's Adjust Wage Budget button on their line. Lowest, average and advised maximum are FM's own row properties, found
// by name from FM's list of them (WageTable.PickPath; the log names them); where one is missing, lowest comes from the
// players' contracts and average from the total, and the advised columns are left out. The budget figures are read from
// FM's own header texts. FM's table is kept out of sight (not out of the layout) until Outlier's page is built, and comes
// back if nothing is built in 8 s.
internal static partial class FinanceWages
{
    private const string FrameName = "tile-states-finances_wages-frame";
    public static bool Wants(string nm) => nm == FrameName;

    private sealed class R
    {
        public TypedValue Src;
        public readonly WageMix.Line L = new();
        public double Num = double.NaN;
        public string Text = "";
        // 0.10.14: lowest, average, highest, advised maximum: FM's number and the money in its text, then in money
        public readonly double[] N = { double.NaN, double.NaN, double.NaN, double.NaN }, T = { double.NaN, double.NaN, double.NaN, double.NaN };
        public double Low = double.NaN, Avg = double.NaN, High = double.NaN, Adv = double.NaN;
    }
    private const int VLow = 0, VAvg = 1, VHigh = 2, VAdv = 3;

    private static VisualElement _frame, _box;
    private static StreamedListView _table;
    private static IntPtr _src;
    private static int _count = -1, _tries, _notes;
    private static float _next, _builtAt;
    private static bool _broken;

    private static readonly Color[] Colours = { Plain(0x3CC4F5), Plain(0x8478E0), Plain(Theme.Raw(0x9DB9DA)), Plain(0xFFD60A), Plain(Theme.Raw(0x6B7686)) };

    private static void Note(string s) { if (_notes++ < 40) Out.Line("financewages: " + s); }   // 0.10.14: 40 (the page's own lines)

    // 0.10.15 (owner 22 Dec 18:51: "Takes a second to load. again, but is good other than that."): one reading of FM's wage
    // rows. His log had the page 3.2 s after it opened, 3 of them waiting for answers FM never sends (Answers). Now the
    // rows are read once the career has loaded and again after a Continue, in quiet moments (Ahead), so the page is drawn from
    // them the moment it opens; FM's own table is then read as before, and the page drawn again only where it says otherwise.
    private sealed class Bill
    {
        public readonly List<R> Rows = new();
        public readonly Queue<R> ToAsk = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
        public readonly Answers In = new("financewages");
        public float From;
        public int Ver;
        public bool Done;
        public string Sign() => string.Join("|", Rows.Select(r => string.Join(",", r.L.Name, r.L.Players, r.Num, r.Text, string.Join(",", r.N), string.Join(",", r.T))));
    }
    private static Bill _bill, _new;               // what is drawn (or would be), and the reading under way
    private static int _drawnVer = -1;
    private static string _drawnSign;
    private static List<R> Rows => _bill?.Rows ?? NoRows;
    private static readonly List<R> NoRows = new();

    // From the census walk, or as FM fills the page's table (Bound), which is before it is drawn.
    public static void Notice(VisualElement frame)
    {
        if (_broken) return;
        if (_frame != null && _frame.Pointer == frame.Pointer && (_frame.panel != null || Time.realtimeSinceStartup - _foundAt < 1f)) return;
        Drop();
        _frame = frame;
        _foundAt = Time.realtimeSinceStartup;
        _next = 0;
        Fade.Await(frame, () => _broken || _shown || _frame == null || _frame.Pointer != frame.Pointer);   // 0.10.17: FM's screen comes with it
        Note("Finances > Wages found" + (_bill != null ? ", its figures read already" : ""));
    }
    private static float _foundAt;

    public static void Bound(StreamedListView t)
    {
        if (_broken || t.hierarchy.parent is not { } f || f.name != FrameName || !Settings.On("Finances")) return;
        Notice(f);
        if (_table == null && _frame != null && _frame.Pointer == f.Pointer) t.style.visibility = Visibility.Hidden;   // as Setup does
    }

    private static void Drop()
    {
        StopReading();
        try { _box?.RemoveFromHierarchy(); } catch { }
        try { _body?.RemoveFromHierarchy(); } catch { }
        ShowFmTable();
        _frame = _box = null; _table = null;
        _src = IntPtr.Zero; _count = -1; _tries = 0; _drawnVer = -1; _drawnSign = null;
        DropPeople(); ColsDrop();
        _body = _left = _leftView = _right = _rightIn = null; _shown = _redraw = _barUp = false; _wide = -1; _setupAt = 0;
        _tidied = false; _btn = _details = null; _btnW = 0; _hdrKey = ""; _cur = _bud = _rem = _com = double.NaN; _nextTxt = ""; _period = "";
        _sel = -1; _groups = null; _lines = null; Parts.Clear(); Items.Clear(); Keep.Clear(); ToDraw.Clear();
    }

    // The reading under way is let go; what was read stays.
    private static void StopReading()
    {
        if (_new != null) { Fm.Release(_new.Handles); _new.ToAsk.Clear(); _new = null; }
        if (_bill != null) Fm.Release(_bill.Handles);
    }

    // Another career: nothing read before is this club's.
    public static void NewSave()
    {
        Drop(); Extra.NewSave(); _extraAt = null;
        _bill = null; _pDone = null;
        _ahead = 0; _stale = _again = false;
    }

    // A Continue: the bill may be another one now.
    public static void Stale() => _stale = _again = true;

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (_frame == null) { Ahead(now); return; }
            // FM may fill the page a moment before it is on the screen
            if (_frame.panel == null) { if (now - _foundAt > 1f) Drop(); return; }
            Asks(now, !_shown);
            // 0.10.14: a group chosen or left (drawn here, after the click)
            if (_redraw) { _redraw = false; DrawBody(); }
            // a chosen group's rows, a few a frame (the first ones at once)
            if (ToDraw.Count > 0) DrawSome();
            PeopleCols(now);
            if (now < _next) return;
            _next = _shown ? now + 0.25f : now;   // every frame until the page is there
            if (_box == null && !Setup()) { _next = now + (_tries < 10 ? 0.03f : 0.25f); return; }
            if (_box.panel == null) { var f = _frame; Drop(); _frame = f; _foundAt = now; return; }   // FM made the frame again: set up again
            Read(now);
        }
        catch (Exception e)
        {
            _broken = true;
            try { _box?.RemoveFromHierarchy(); } catch { }
            try { _body?.RemoveFromHierarchy(); } catch { }
            ShowFmTable();   // 0.10.13: FM's table back
            try { StopReading(); } catch { }
            Fm.Release(PHandles);
            _frame = null;
            Out.Line("financewages: off for this session: " + Hover.FirstLine(e.Message));
        }
    }

    // What is still to be asked of FM: the rows of a page being waited for at once, everything else within Idle's budget.
    private static void Asks(float now, bool waited)
    {
        if (_new != null && _new.ToAsk.Count > 0)
        {
            long until = 0;
            if (!waited && !Idle.Take(now, out until)) return;
            if (waited) until = Idle.ForPage();
            do Ask(_new, _new.ToAsk.Dequeue()); while (_new.ToAsk.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until);
        }
        // 0.10.13: the club's players, a few a frame (after FM's own table rows)
        else if (PToAsk.Count > 0 && Idle.Take(now, out long pUntil))
        {
            bool first = true;
            while (PToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < pUntil)) { first = false; AskPerson(PToAsk.Dequeue()); }
            if (PToAsk.Count == 0) _pAskedAt = now;
        }
    }

    private static Bill Start(Il2CppSystem.Collections.IList src)
    {
        if (_new != null) Fm.Release(_new.Handles);
        _new = new Bill { From = Time.realtimeSinceStartup };
        for (int i = 0, n = Math.Min(Fm.N(src), 60); i < n; i++)
        {
            var row = Fm.AsTyped(src[i]);
            if (row == null) continue;
            var r = new R { Src = row };
            _new.Rows.Add(r);
            _new.ToAsk.Enqueue(r);
        }
        return _new;
    }

    // The reading under way is in: true once, when it takes the place of the one before.
    private static bool Finished(float now)
    {
        var b = _new;
        if (b == null || b.ToAsk.Count > 0 || !b.In.Settled(now, b.Rows.All(r => r.L.Name != "" && (r.Text != "" || !double.IsNaN(r.Num))), 3f)) return false;
        b.Done = true; _stale = false;
        if (_bill != null) Fm.Release(_bill.Handles);
        _bill = b; _new = null;
        return true;
    }

    // ---- ahead of the page: the rows once the career has loaded and after a Continue, the club's players once a career -------

    private static int _ahead;                     // 0 not read, 1 the list asked, 2 its rows, 3 the players, 4 done
    private static bool _stale, _again;          // _stale: the bill was read before the last Continue; _again: it is to be read again
    private static float _aheadAt, _aheadNext;

    private static void Ahead(float now)
    {
        if (_ahead == 4 && _again) { _ahead = 0; _again = false; }
        if (_ahead == 4 || !Settings.On("Finances")) return;
        if (_ahead == 0)
        {
            if (now < _aheadNext) return;
            _aheadNext = now + 0.25f;
            if (League.BeforeCareer || !League.Ready || MatchMode.Live || !Outlier.Calm.MayRead("wages", 5f)) return;
            _ahead = 1; _aheadAt = now;
            Discover();
            Fm.Once(ClubPath + ".WagesData.PlayerTypeWageData", v =>
            {
                if (_ahead != 1 || _frame != null) return;
                var l = Fm.AsList(v);
                if (Fm.N(l) == 0) return;
                Start(l);
                _ahead = 2;
            });
            return;
        }
        if (_ahead == 1) { if (now - _aheadAt > 5f) { _ahead = 4; Note("read ahead: FM gave no list of wages"); } return; }
        if (!Outlier.Calm.MayRead("wages")) return;
        Asks(now, false);
        if (_ahead == 2)
        {
            if (_new == null) { _ahead = 4; return; }
            if (!Finished(now)) return;
            if (_readNotes++ < 4) Note($"read ahead: {_bill.Rows.Count} player types in {(now - _bill.From) * 1000:0} ms; not answered: {_bill.In.Missing()}");
            Fm.Release(_bill.Handles);
            if (_pDone != null) { _ahead = 4; return; }
            _ahead = 3;
            StartPeople();
            return;
        }
        if (now < _aheadNext) return;
        _aheadNext = now + 0.1f;
        PeopleTick(now);
        if (_pState is 3 or 0) { _ahead = 4; Fm.Release(PHandles); PSeen.Clear(); _pState = 0; }
    }
    private static int _readNotes;

    private static bool Setup()
    {
        BlackBox.Made("financewages");
        _table = null;
        for (int i = 0; i < _frame.hierarchy.childCount; i++)
        {
            var t = _frame.hierarchy[i].TryCast<StreamedListView>();
            if (t != null) { _table = t; break; }
        }
        if (_table == null)
        {
            if (++_tries >= 40) { Note("no table in the wages frame after 8 s: nothing added"); _frame = null; }
            return false;
        }
        _box = new VisualElement { name = "olr-wage-mix" };
        _box.style.flexShrink = 0;
        _box.style.alignSelf = Align.Stretch;
        _box.style.marginBottom = 14;
        _box.style.display = DisplayStyle.None;   // until there is something to show
        _frame.hierarchy.Insert(_frame.hierarchy.IndexOf(_table), _box);
        MountBody();
        // 0.10.14: FM's table out of sight while Outlier's page is made (still laid out and bound: its rows are read)
        _table.style.visibility = Visibility.Hidden;
        _setupAt = Time.realtimeSinceStartup;
        Discover();
        try { Tidy(); } catch (Exception e) { Note("header not tidied: " + Hover.FirstLine(e.Message)); }
        Note("Outlier's page set up under FM's header; FM's table hidden until it is built");
        return true;
    }

    private static void Read(float now)
    {
        PeopleTick(now);
        if (_shown && _table != null)
        {
            // FM showed its table again (a rebind): out again, under Outlier's page
            var d = _table.style.display;   // Outlier's own setting on it, unless FM changed it since
            if (d.keyword != StyleKeyword.Undefined || d.value != DisplayStyle.None) { _table.style.display = DisplayStyle.None; Note("FM showed its table again: hidden under Outlier's page"); }
        }
        else if (!_shown && _setupAt > 0 && now - _setupAt > 8f && _table != null && _table.style.visibility.keyword == StyleKeyword.Undefined)
        {
            _table.style.visibility = StyleKeyword.Null;
            Note("nothing built in 8 s: FM's table shown meanwhile");
        }
        try { Tidy(); } catch { }
        if (_shown)
        {
            Fit();
            string per = _period;
            if (Figures()) { if (per != _period) DrawBody(); else DrawRight(); }   // FM's header figures came in or changed
        }
        else Figures();
        // drawn at once from what was read ahead; FM's header, whose texts the page uses, is a frame or two behind its own rows
        if (!_shown && !_stale && _bill is { Done: true } && (_period != "" || now - _setupAt > 0.15f)) { Show(now); _next = now + 0.05f; }
        Il2CppSystem.Collections.IList src = null;
        try { src = _table.SourceData; } catch { }
        if (src == null) return;
        int n = Fm.N(src);
        IntPtr ptr = src.Pointer;
        if (ptr != _src || n != _count)
        {
            _src = ptr; _count = n;
            Start(src);
            Note($"reading {_new.Rows.Count} player types");
            return;
        }
        if (_new != null)
        {
            if (!Finished(now)) { _next = now; return; }
            if (_readNotes++ < 4) Note($"FM's table read {(now - _bill.From) * 1000:0} ms after its rows came; not answered: {_bill.In.Missing()}");
        }
        else if (_bill == null || _bill.Ver == _drawnVer || now - _builtAt < 0.5f) return;   // a late answer: at most twice a second
        Show(now);
        if (_pState == 0) StartPeople();
    }

    // The page from the bill read last; as it is where that says the same.
    private static void Show(float now)
    {
        Figures();
        _drawnVer = _bill.Ver;
        string sign = _bill.Sign();
        if (sign == _drawnSign) return;
        _drawnSign = sign;
        _builtAt = now;
        Build();
    }

    private static void Req(Bill b, R r, string path, Action<TypedValue> sink)
    {
        bool done = false;
        bool got = false;   // 0.10.6: a value after a first null answer is still taken (as Contracts.Req)
        b.In.Sent(path);
        b.Handles.Add(Fm.Request(r.Src, path, v => { if (got) return; if (!done) { done = true; b.In.In(path); } if (v == null) return; got = true; b.Ver++; try { sink(v); } catch { } }));
    }

    private static string Str(TypedValue v) { try { return Fm.Text(v?.AsString() ?? ""); } catch { return ""; } }

    private static void Ask(Bill b, R r)
    {
        Req(b, r, "Name", v => r.L.Name = Str(v));
        Req(b, r, "Quantity", v => { var x = Fm.Num(v); if (x != null && !double.IsNaN(x.Value)) r.L.Players = (int)Math.Round(x.Value); else if (int.TryParse(Str(v), NumberStyles.Integer, CultureInfo.InvariantCulture, out var q)) r.L.Players = q; });
        Req(b, r, "TotalBasicWage", v =>
        {
            var x = Fm.Num(v);
            r.Num = x == null || double.IsInfinity(x.Value) ? double.NaN : x.Value;
            var s = Str(v);
            if (r.Text == "" && s.Any(ch => !char.IsDigit(ch) && ch != '.' && ch != ',') && !double.IsNaN(ContractPlan.ParseMoney(s).Value)) r.Text = s;
        });
        Req(b, r, "TotalBasicWage.DisplayValue", v => { var s = Str(v); if (s != "") r.Text = s; });
        // 0.10.14: FM's other columns (Discover)
        void V(string path, int k)
        {
            if (path == null) return;
            Req(b, r, path, v => { var x = Fm.Num(v); if (x != null && !double.IsInfinity(x.Value)) r.N[k] = x.Value; var t = Str(v); if (double.IsNaN(r.T[k]) && LooksMoney(t)) r.T[k] = ContractPlan.ParseMoney(t).Value; });
        }
        V(_pHigh, VHigh); V(_pLow, VLow); V(_pAvg, VAvg); V(_pAdv, VAdv);
    }

    private static void Build()
    {
        BlackBox.Made("financewages");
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
            // 0.10.14: FM's other columns in the same money (its number times the same factor, else its text)
            double M(int k) => !double.IsNaN(r.N[k]) ? r.N[k] * factor : r.T[k];
            r.Low = M(VLow); r.Avg = M(VAvg); r.High = M(VHigh); r.Adv = M(VAdv);
            if (double.IsNaN(r.Avg) && r.L.Players > 0) r.Avg = r.L.Total / r.L.Players;
        }
        var lines = Rows.Where(r => r.L.Name != "").Select(r => r.L).ToList();
        var totals = lines.Where(l => WageMix.IsTotal(l, lines)).ToList();   // 0.10.6: FM's own "Overall" row is left out
        var groups = WageMix.Mix(lines);
        double all = groups.Sum(g => g.Total);
        int players = groups.Sum(g => g.Players);
        _groups = groups; _sym = sym; _unit = unit; _all = all;
        _lines = Rows.Where(r => r.L.Name != "" && !totals.Contains(r.L)).ToList();
        Draw(groups, all, players, sym, unit);
        Figures();
        DrawBody();
        var adv = _lines.Where(r => !double.IsNaN(r.Adv)).Select(r => $"{r.L.Name} {WageTable.Short(r.Adv, sym)}").Take(3).ToList();
        Note($"FM's columns read: highest for {_lines.Count(r => !double.IsNaN(r.High))}, lowest {_lines.Count(r => !double.IsNaN(r.Low))}, average {_lines.Count(r => !double.IsNaN(r.Avg))}, "
             + $"advised maximum {_lines.Count(r => !double.IsNaN(r.Adv))} of {_lines.Count} types{(adv.Count > 0 ? " (" + string.Join(", ", adv) + ")" : "")}; "
             + $"header: total {WageTable.Full(_cur, sym)}, budget {WageTable.Full(_bud, sym)}, committed {WageTable.Full(_com, sym)}, next season '{_nextTxt}', per '{_period}'");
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
        accent.style.backgroundColor = Hex(Olr.Accent);
        cap.Add(accent);
        var t = HeadLbl(cap, "WAGES BY SQUAD STATUS");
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
        if (!_barUp && Time.realtimeSinceStartup - _setupAt > 0.2f) Fade.Reveal(_box, 0.16f);   // 0.10.15: at once where nothing was waited for
        _barUp = true;
        // the chosen group stays chosen (its list as it is), dimmed as before; gone from FM's table: FM's table back
        if (_sel >= 0 && !groups.Any(x => x.Index == _sel)) _sel = -1;
        Dim();
    }

    private static Tip.Info GroupTip(WageMix.Group g, string sym, string unit)
    {
        var i = new Tip.Info { Title = g.Name.ToUpperInvariant(), Accent = Colours[g.Index] };
        i.Row("Share of the basic wage bill", (g.Share * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%");
        i.Row("Basic wages" + (unit != "" ? " " + unit : ""), ContractPlan.Money(g.Total, sym));
        i.Row("Players", g.Players.ToString(CultureInfo.InvariantCulture));
        if (g.Players > 0) i.Row("Average", ContractPlan.Money(g.Total / g.Players, sym));
        foreach (var l in g.Lines) i.Row(l.Name, $"{l.Players}  \u00b7  {ContractPlan.Money(l.Total, sym)}", Soft);
        i.Note = _sel == g.Index ? "Click again for all groups" : "Click for these players and their contracts";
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
        public string No = "", Said = ""; public VisualElement El;      // the columns added (FinanceWagesCols)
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
    private static readonly Still _pStill = new();
    private static string _pSign = "";
    private static List<PP> _pDone;                // the players read, one each, wages in money
    private static string _pSym = "£", _pUnit = "";

    private static List<WageMix.Group> _groups;
    private static string _sym = "£", _unit = "";
    private static double _all;
    private static int _sel = -1;
    private static List<R> _lines;                 // FM's rows, its total row left out (Build)
    private static readonly List<(int G, VisualElement E)> Parts = new(), Items = new();
    private static readonly List<object> Keep = new(), KeepBar = new();
    private static readonly Queue<Action> ToDraw = new();

    private static void DropPeople()
    {
        Fm.Release(PHandles);
        _pGen++;
        People.Clear(); PToAsk.Clear(); TeamAsk.Clear(); PSeen.Clear();
        _pState = 0; _pTeams = -1; _pTeamsDone = 0; _pLoans = -1; _pVer = 0; _pDoneVer = -1; _pFinishes = 0;
        _pAskedAt = float.PositiveInfinity;   // 0.10.15: the players read before stay until the new reading is in
    }

    // Once the bar is built: the club's teams and its players out on loan.
    private static void StartPeople()
    {
        float now = Time.realtimeSinceStartup;
        _pState = 1; _pAt = _pLastAns = now; _pStill.Clear();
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
        Fm.Once("game.CurrentGameDate", v => { if (gen != _pGen) return; var d = ContractPlan.GameDate(v?.AsString() ?? ""); if (d.Year > 0) { _today = d; _pVer++; } });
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
            // 0.10.15: a figure FM never sends no longer holds the lists for 3 s
            bool answers = People.All(p => p.Got >= PAsks) || _pStill.Look(_pVer, now) && People.All(p => p.Raw != "") || now - _pAskedAt > 3f;
            if (!lists || !answers) return;
            _pState = 3;
            Finish(now);
            return;
        }
        // a late answer (a value after a first null): the lists again, at most every 2 s
        if (_pVer != _pDoneVer && now - _pDoneAt > 1f) Finish(now);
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
        // 0.10.15: the same players and contracts as read before: what is drawn stays as it is
        string sign = string.Join("|", done.Select(p => string.Join(",", p.Raw, p.Age, p.Pos, p.Pos2, p.Pay.Type, p.Pay.Wage, p.Ends, p.Renewed, p.Leaving, p.Loan)));
        bool same = _pDone != null && sign == _pSign;
        _pSign = sign;
        if (!same) { _pDone = done; for (int i = 0; i < done.Count; i++) done[i].No = i.ToString(CultureInfo.InvariantCulture); _extraOf = new(); _extraAt = null; }
        if (!same) foreach (var p in done) if (p.Obj != null) Faces.Fetch(p.Raw, p.Pay.Name, () => p.Obj, false);   // a group opens with its pictures
        _pSym = sym ?? _sym; _pUnit = unit;
        if (_pFinishes++ == 0)
        {
            var pays = done.Select(p => p.Pay).ToList();
            string check = _groups == null ? "" : string.Join(", ", _groups.Select(g => $"{g.Name} {WageMix.Members(pays, g.Index).Count}/{g.Players}"));
            int noType = pays.Count(x => WageMix.GroupOfPlayer(x.Type) < 0), withWage = pays.Count(x => !double.IsNaN(x.Wage));
            Note($"players read: {done.Count} ({People.Count} asked; {_pTeamsDone} of {Math.Max(0, _pTeams)} teams, {Math.Max(0, _pLoans)} out on loan); squad status for {pays.Count - noType}, none for {noType}; wages for {withWage} "
                + $"(factor {(double.IsNaN(factor) ? "none" : factor.ToString(CultureInfo.InvariantCulture))}, e.g. '{People.Select(p => p.Txt).FirstOrDefault(t => t != "")}'); by group, read/FM's: {check}");
        }
        if (_shown && !same) DrawBody();   // the players are in: a group's list, and lowest wages where FM gave none
    }

    // ---- 0.10.14: FM's header, tidied ------------------------------------------------------------------------------

    private static bool _tidied;
    private static VisualElement _btn, _details;
    private static float _btnW;

    private static VisualElement Named(string n) => _frame?.Q(n, (string)null);

    // Once a frame (inline, on FM's own elements; nothing is moved out of FM's hierarchy), then the button's width when
    // FM has laid it out.
    private static void Tidy()
    {
        if (_frame == null) return;
        if (!_tidied)
        {
            _tidied = true;
            var done = new List<string>();
            // the figures were squeezed onto their labels: FM's header column shrank under its table, which is 100% high
            var main = Named("MainContent");
            if (main != null) { main.style.flexShrink = 0; done.Add("header kept whole"); }
            var desc = Named("description-text")?.hierarchy.parent;
            if (desc != null && desc != _frame) desc.style.flexShrink = 0;
            foreach (var n in new[] { "remaining-budget-title-text", "next-season-budget-title-text", "commited-wage-title-text" })
            {
                var t = Named(n);
                if (t != null) t.style.marginBottom = 3;
            }
            var remRow = Named("remaining-budget-title-text")?.hierarchy.parent;
            if (remRow != null && remRow.name != "RemainingBudget") remRow.style.marginBottom = 0;
            // the percentage with its words under it, as FM words the line beside it
            var pc = Named("wage-percentage-value-text")?.hierarchy.parent;
            if (pc != null && pc.Q("olr-wage-used", (string)null) == null)
            {
                pc.style.flexDirection = FlexDirection.Column;
                pc.style.alignItems = Align.FlexEnd;
                pc.style.justifyContent = Justify.FlexStart;
                var w = new Label("of the wage budget used") { name = "olr-wage-used" };
                w.AddToClassList("body-md");
                w.AddToClassList("secondary-text-colour");
                w.AddToClassList("margin-top-global-gap-regular");
                w.pickingMode = PickingMode.Ignore;
                pc.Add(w);
                done.Add("percentage worded");
            }
            // the three figures in thirds, next season's in the middle; FM's button on their line at the right
            _details = Named("DetailsContent");
            if (_details != null)
            {
                foreach (var n in new[] { "RemainingBudget", "NextSeasonBudget", "CommitedWageTotal" })
                {
                    var c = _details.Q(n, (string)null);
                    if (c == null) continue;
                    c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.flexShrink = 1; c.style.minWidth = 0;
                }
                var ns = _details.Q("NextSeasonBudget", (string)null);
                if (ns != null) ns.style.alignItems = Align.Center;
                done.Add("figures in thirds");
            }
            _btn = Named("adjust-budget-button");
            if (_btn != null && main != null && _btn.hierarchy.parent == main && _details != null)
            {
                _btn.style.position = Position.Absolute;
                _btn.style.right = 0; _btn.style.bottom = 0;
                _btn.style.marginTop = 0; _btn.style.marginBottom = 0;
                _details.style.paddingRight = 200;   // until FM has laid the button out (then its own width)
                done.Add("button on the figures' line");
            }
            else _btn = null;
            Note("header: " + (done.Count > 0 ? string.Join(", ", done) : "FM's elements not found, left as FM's"));
        }
        if (_btn != null && _details != null)
        {
            float w = _btn.layout.width;
            if (!float.IsNaN(w) && w > 20f && Mathf.Abs(w - _btnW) > 0.5f) { _btnW = w; _details.style.paddingRight = w + 22f; }
        }
    }

    // ---- 0.10.14: FM's own figures ---------------------------------------------------------------------------------

    private static bool _discovered;
    private static string _pLow, _pAvg, _pAdv, _pHigh = "HighestBasicWage";   // HighestBasicWage: FM's own cell binds it

    // Lowest, average and advised maximum: their names in FM's own list of a wage row's properties (once a session).
    private static void Discover()
    {
        if (_discovered) return;
        _discovered = true;
        var names = new List<string>();
        try
        {
            var list = new Il2CppSystem.Collections.Generic.List<SI.Bindable.Reference.Core.PropertyID>();
            FM.UI.FinancePlayerTypeWageRowReference.GetPropertiesInternal(list);
            for (int i = 0; i < list.Count; i++) names.Add(Fm.PropName(list[i].ID));
        }
        catch (Exception e) { Note("FM's wage row properties unreadable: " + Hover.FirstLine(e.Message)); }
        _pLow = WageTable.PickPath(names, "lowest");
        _pAvg = WageTable.PickPath(names, "average");
        _pAdv = WageTable.PickPath(names, "advised");
        _pHigh = WageTable.PickPath(names, "highest") ?? "HighestBasicWage";
        Note($"FM's wage row has {names.Count} properties ({string.Join(", ", names.Take(40))}); using lowest {_pLow ?? "none"}, average {_pAvg ?? "none"}, "
             + $"highest {_pHigh}, advised maximum {_pAdv ?? "none"}");
    }

    private static double _cur = double.NaN, _bud = double.NaN, _rem = double.NaN, _com = double.NaN;
    private static string _nextTxt = "", _period = "", _hdrKey = "";
    private static (int Year, int Month, int Day) _today;

    private static string TextAt(string n)
    {
        var t = Named(n)?.TryCast<TextElement>();
        return t == null ? "" : Dump.Plain(t.text ?? "");
    }

    // FM's header texts as money (they show what FM's own figures are, in its money): true when they changed.
    private static bool Figures()
    {
        if (_frame == null) return false;
        string cur = TextAt("wage-value-left-value-text"), bud = TextAt("wage-value-right-value-text"), rem = TextAt("remaining-budget-text"),
               com = TextAt("commited-wage-text"), next = TextAt("next-season-budget-text"), desc = TextAt("description-text");
        string key = string.Join("|", cur, bud, rem, com, next, desc);
        if (key == _hdrKey) return false;
        _hdrKey = key;
        var c = ContractPlan.ParseMoney(cur);
        _cur = c.Value;
        _bud = ContractPlan.ParseMoney(bud).Value;
        _rem = ContractPlan.ParseMoney(rem).Value;
        _com = ContractPlan.ParseMoney(com).Value;
        _nextTxt = next;
        _period = WageTable.Period(desc);
        return true;
    }

    private static string Per => WageTable.PerShort(_period);
    private static string APer => _period != "" ? " a " + _period : "";

    // ---- 0.10.14: Outlier's page ------------------------------------------------------------------------------------

    private const float SideW = 676, SideGap = 30, WideFrom = 1970;   // the right column, shown where the page is this wide (1,976 beside the main page list)
    private const float RowH = 26, GroupH = 30, HeadH = 28, PRowH = 27, TextSz = 12.5f;
    private static Color White => Hex(Olr.White); private static Color Body => Hex(Olr.Second); private static Color Head => Hex(Olr.Second); private static Color Gold => Hex(0xFFD60A);
    private static Color Warm => Hex(Olr.Gold); private static Color Hot => Hex(Olr.Bad); private static Color Calm => Hex(Olr.Accent); private static Color LeftInk => Hex(Olr.Rule); private static Color LeftEdge => Hex(Olr.Edge);

    private static VisualElement _body, _left, _leftView, _right, _rightIn;
    private static bool _shown, _redraw, _barUp;
    private static int _wide = -1;
    private static float _setupAt;

    private static void MountBody()
    {
        _body = new VisualElement { name = "olr-wage-page" };
        var s = _body.style;
        s.flexDirection = FlexDirection.Row;
        s.flexGrow = 1; s.flexShrink = 1; s.minHeight = 0; s.alignSelf = Align.Stretch;
        s.display = DisplayStyle.None;
        var lsv = new ScrollView(ScrollViewMode.Vertical);
        lsv.style.flexGrow = 1; lsv.style.flexShrink = 1; lsv.style.flexBasis = 0; lsv.style.minWidth = 0;
        SlimScroll(lsv);
        _body.Add(lsv);
        _left = lsv.contentContainer;
        _leftView = lsv.contentViewport;
        _right = new VisualElement { name = "olr-wage-side" };
        var r = _right.style;
        r.width = SideW; r.flexShrink = 0; r.marginLeft = SideGap; r.paddingLeft = 30;
        r.borderLeftWidth = 1; r.borderLeftColor = Divide;
        var rsv = new ScrollView(ScrollViewMode.Vertical);
        rsv.style.flexGrow = 1; rsv.style.flexShrink = 1; rsv.style.minHeight = 0;
        SlimScroll(rsv);
        _right.Add(rsv);
        _rightIn = rsv.contentContainer;
        _body.Add(_right);
        _frame.hierarchy.Insert(_frame.hierarchy.IndexOf(_table), _body);
        Cols.Strip = () => _sel < 0 || _people == null || _heads?.panel == null ? null : new() { Grips = _people.Select((c, i) => new Grip(c.C.Key, c.C.Name, i < _heads.childCount ? _heads[i].layout.x : c.X, i < _heads.childCount ? _heads[i].layout.width : c.W, "sort:" + c.C.Key, c.C.Key == "name")).ToList(), X = _heads.worldBound.x, Top = _heads.worldBound.y, Bottom = _heads.worldBound.yMax, Foot = _leftView.worldBound.yMax }; Cols.Over(_body); ColKeep.Clear(); Cols.Hear(_body, At, ColKeep);
    }

    private static void ShowFmTable()
    {
        try { if (_table != null) { _table.style.display = StyleKeyword.Null; _table.style.visibility = StyleKeyword.Null; } } catch { }
    }

    // The right column where the page is wide enough for both (21:9); the left alone where not (16:9).
    private static void Fit()
    {
        if (_body == null || _right == null) return;
        float w = _body.layout.width;
        if (float.IsNaN(w) || w < 10f) return;
        int wide = w >= WideFrom ? 1 : 0;
        if (wide == _wide) return;
        _wide = wide;
        _right.style.display = wide == 1 ? DisplayStyle.Flex : DisplayStyle.None;
        Note($"page {w:0} wide: {(wide == 1 ? "both columns" : "the left column only")}");
    }

    // A group clicked: its page; the same group again (or "All groups"): all of them.
    private static void Choose(int g)
    {
        try
        {
            _sel = _sel == g ? -1 : g;
            Dim();
            _redraw = true;   // on the next frame, not inside the click (the clicked row is one of those drawn again)
            if (_choiceNotes++ < 6)
                Note(_sel < 0 ? "all groups shown again"
                    : $"{WageMix.Groups[g]} chosen: " + (_pDone == null ? "the club's players are still being read" : $"{WageMix.Members(_pDone.Select(p => p.Pay), g).Count} players listed"));
        }
        catch (Exception e)
        {
            _sel = -1;
            Note("a group's page failed: " + Hover.FirstLine(e.Message));
            try { Dim(); _redraw = true; } catch { }
        }
    }

    private static void Dim()
    {
        foreach (var (g, e) in Parts) e.style.opacity = _sel < 0 || g == _sel ? new StyleFloat(StyleKeyword.Null) : 0.3f;
        foreach (var (g, e) in Items)
        {
            bool on = g == _sel;
            e.style.opacity = _sel < 0 || on ? new StyleFloat(StyleKeyword.Null) : 0.45f;
            // the chosen group's key: lit, with a line in its colour under it (as drawn)
            var c = Colours[g];
            e.style.backgroundColor = on ? new Color(c.r, c.g, c.b, 0.12f) : new StyleColor(StyleKeyword.Null);
            e.style.borderBottomWidth = on ? 2 : 0;
            e.style.borderBottomColor = c;
            e.style.paddingLeft = on ? 8 : 0; e.style.paddingRight = on ? 8 : 0;
            e.style.marginLeft = on ? -8 : 0; e.style.marginRight = on ? 20 : 28;
            Radius(e, on ? 4 : 0);
        }
    }

    // Both columns for what is chosen; FM's table out for good once Outlier's page is there.
    private static void DrawBody()
    {
        BlackBox.Made("financewages"); _people = null; _men = null; _holder = null;
        if (_body == null || _left == null) return;
        ToDraw.Clear(); Keep.Clear();
        _left.Clear();
        if (_groups == null || _groups.Count == 0 || _lines == null) return;
        if (_sel >= 0) DrawGroup(); else DrawAll();
        DrawRight();
        if (!_shown)
        {
            _shown = true;
            if (_table != null) { _table.style.display = DisplayStyle.None; _table.style.visibility = StyleKeyword.Null; }
            _body.style.display = DisplayStyle.Flex;
            if (Time.realtimeSinceStartup - _setupAt > 0.2f) Fade.Reveal(_body, 0.16f);
            Note($"Outlier's page shown {(Time.realtimeSinceStartup - _setupAt) * 1000f:0} ms after the frame was found; FM's table out");
        }
    }

    private static void DrawRight()
    {
        if (_rightIn == null || _groups == null) return;
        _rightIn.Clear();
        if (_sel >= 0) GroupSide(); else AllSide();
    }

    // ---- pieces ----

    private static VisualElement Cell(VisualElement row, float w, bool right)
    {
        var c = new VisualElement();
        c.style.flexDirection = FlexDirection.Row;
        c.style.alignItems = Align.Center;
        c.style.justifyContent = right ? Justify.FlexEnd : Justify.FlexStart;
        c.style.overflow = Overflow.Hidden;
        c.style.paddingLeft = 6; c.style.paddingRight = 6;
        c.style.alignSelf = Align.Stretch;
        if (w > 0) { c.style.width = w; c.style.flexShrink = 0; } else { c.style.flexGrow = 1; c.style.flexBasis = 0; c.style.minWidth = 180; }
        c.pickingMode = PickingMode.Ignore;
        row.Add(c);
        return c;
    }

    private static Label CellText(VisualElement row, float w, bool right, string text, Color col, bool bold = false, float size = TextSz)
    {
        var l = Lbl(Cell(row, w, right), text, size, col, bold);
        l.style.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        l.style.whiteSpace = WhiteSpace.NoWrap;
        if (!right) Clip(l);
        return l;
    }

    private static VisualElement HeadRow(VisualElement parent, (string Text, float W, bool Right)[] cols)
    {
        var h = Row(parent);
        h.style.height = HeadH; h.style.alignItems = Align.FlexEnd; h.style.flexShrink = 0;
        h.style.borderBottomWidth = 1; h.style.borderBottomColor = Line;
        foreach (var (t, w, right) in cols)
        {
            var c = Cell(h, w, right);
            c.style.alignItems = Align.FlexEnd; c.style.paddingBottom = 6;
            var l = ColLbl(c, t); l.style.whiteSpace = WhiteSpace.NoWrap;
            l.style.unityTextAlign = right ? TextAnchor.LowerRight : TextAnchor.LowerLeft;
        }
        return h;
    }

    // A bar and its figure, right-aligned in a cell (as drawn: bar 84 wide, the figure after it).
    private static void BarCell(VisualElement row, float w, double frac, Color col, float alpha, string text, float textW, Color textCol, bool bold = false)
    {
        var c = Cell(row, w, true);
        var bar = Slots.Bar(c, (float)(double.IsNaN(frac) ? 0 : frac), new Color(col.r, col.g, col.b, alpha), 6, Deep);
        bar.style.width = 84; bar.style.flexShrink = 0; bar.style.marginRight = 8;
        var l = Lbl(c, text, TextSz, textCol, bold);
        l.style.width = textW; l.style.flexShrink = 0; l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
    }

    private static void AdvisedCell(VisualElement row, float w, double ofAdvised)
    {
        int band = WageTable.Band(ofAdvised);
        if (band < 0) { CellText(row, w, true, "-", Muted); return; }
        var col = band == 2 ? Hot : band == 1 ? Warm : Calm;
        BarCell(row, w, Math.Min(1, ofAdvised), col, 1f, WageTable.Pct(ofAdvised, 0), 46, band == 0 ? Body : col);
    }

    private static VisualElement Swatch(VisualElement parent, Color c, float size = 11)
    {
        var sw = new VisualElement();
        sw.style.width = size; sw.style.height = size; sw.style.flexShrink = 0; sw.style.marginRight = 8;
        sw.style.backgroundColor = c;
        Radius(sw, 2);
        sw.pickingMode = PickingMode.Ignore;
        parent.Add(sw);
        return sw;
    }

    // A section's heading in capitals, with words after it in the body's case.
    private static VisualElement Heading(VisualElement parent, string caps, string after, float top, bool mark = true)
    {
        var h = Row(parent);
        h.style.alignItems = Align.Center; h.style.flexShrink = 0; h.style.marginTop = top; h.style.marginBottom = 6; h.style.minHeight = 20;
        if (mark)
        {
            var m = new VisualElement();
            m.style.width = 3; m.style.height = 12; m.style.marginRight = 8; m.style.backgroundColor = Muted; m.style.flexShrink = 0;
            Radius(m, 1);
            h.Add(m);
        }
        var t = HeadLbl(h, caps.ToUpperInvariant());
        t.style.whiteSpace = WhiteSpace.NoWrap;
        if (!string.IsNullOrEmpty(after)) { var a = Lbl(h, after, 11, Muted); a.style.marginLeft = 8; a.style.whiteSpace = WhiteSpace.NoWrap; }
        return h;
    }

    private static double Share(double v) => _all > 0 && !double.IsNaN(v) ? v / _all : double.NaN;

    // ---- "By player type" ----

    private static (string, float, bool)[] TypeCols()
    {
        var cols = new List<(string, float, bool)>
        {
            ("Player type", 0, false), ("Players", 74, true), ("Basic wages" + (Per != "" ? " " + Per : ""), 200, true), ("Of the bill", 80, true),
            ("Lowest", 100, true), ("Average", 100, true), ("Highest", 100, true),
        };
        if (HasAdvised) { cols.Add(("Advised max", 116, true)); cols.Add(("Highest of advised", 170, true)); cols.Add(("Room", 110, true)); }
        return cols.Select(c => (c.Item1.ToUpperInvariant(), c.Item2, c.Item3)).ToArray();
    }

    private static bool HasAdvised => _lines != null && _lines.Any(r => !double.IsNaN(r.Adv));

    private static R RowOf(WageMix.Line l) => _lines?.FirstOrDefault(r => ReferenceEquals(r.L, l));

    // A type's lowest wage: FM's, else the lowest of its players' contracts read.
    private static double Lowest(R r)
    {
        if (!double.IsNaN(r.Low)) return r.Low;
        if (_pDone == null) return double.NaN;
        string k = WageTable.TypeKey(r.L.Name);
        var w = _pDone.Where(p => WageTable.TypeKey(p.Pay.Type) == k && !double.IsNaN(p.Pay.Wage)).Select(p => p.Pay.Wage).ToList();
        return w.Count > 0 ? w.Min() : double.NaN;
    }

    private static void TypeTable(VisualElement parent, IList<WageMix.Group> groups, bool clickable)
    {
        bool adv = HasAdvised;
        HeadRow(parent, TypeCols());
        double topGroup = _groups.Max(g => g.Total), topType = _lines.Max(r => r.L.Total);
        foreach (var g0 in groups)
        {
            var g = g0;
            var col = Colours[g.Index];
            var gr = Row(parent);
            gr.style.height = GroupH; gr.style.paddingTop = 4; gr.style.alignItems = Align.Center; gr.style.flexShrink = 0;
            gr.style.borderBottomWidth = 1; gr.style.borderBottomColor = Line;
            var nc = Cell(gr, 0, false);
            Swatch(nc, col);
            Clip(Lbl(nc, g.Name, TextSz, White, true));
            CellText(gr, 74, true, g.Players.ToString(CultureInfo.InvariantCulture), White, true);
            BarCell(gr, 200, topGroup > 0 ? g.Total / topGroup : 0, col, 1f, WageTable.Short(g.Total, _sym), 76, White, true);
            CellText(gr, 80, true, WageTable.Pct(g.Share), White, true);
            CellText(gr, 100, true, "", White);
            CellText(gr, 100, true, g.Players > 0 ? WageTable.Short1(g.Total / g.Players, _sym) : "-", White, true);
            CellText(gr, 100, true, "", White);
            if (adv) { CellText(gr, 116, true, "", White); CellText(gr, 170, true, "", White); CellText(gr, 110, true, "", White); }
            gr.pickingMode = PickingMode.Position;
            Tip.Add(gr, (_, __) => GroupTip(g, _sym, Per));
            if (clickable) Slots.Click(gr, () => Choose(g.Index), Keep);
            foreach (var l in g.Lines)
            {
                var r = RowOf(l);
                if (r == null || l.Players <= 0) continue;
                var tr = Row(parent);
                tr.style.height = RowH; tr.style.alignItems = Align.Center; tr.style.flexShrink = 0;
                tr.style.borderBottomWidth = 1; tr.style.borderBottomColor = RowLine;
                var tc = Cell(tr, 0, false);
                tc.style.paddingLeft = 26;
                Clip(Lbl(tc, l.Name, TextSz, Body));
                CellText(tr, 74, true, l.Players.ToString(CultureInfo.InvariantCulture), Body);
                BarCell(tr, 200, topType > 0 ? l.Total / topType : 0, col, 0.75f, WageTable.Full(l.Total, _sym), 76, Body);
                CellText(tr, 80, true, WageTable.Pct(Share(l.Total), 1), Body);
                CellText(tr, 100, true, WageTable.Short(Lowest(r), _sym), Body);
                CellText(tr, 100, true, WageTable.Short(r.Avg, _sym), Body);
                CellText(tr, 100, true, WageTable.Short(r.High, _sym), White);
                if (adv)
                {
                    CellText(tr, 116, true, WageTable.Short(r.Adv, _sym), Body);
                    AdvisedCell(tr, 170, WageTable.OfAdvised(r.High, r.Adv));
                    double room = WageTable.Room(r.High, r.Adv);
                    CellText(tr, 110, true, WageTable.Short(room, _sym), room < 0 ? Hot : Body);
                }
                var rr = r;
                tr.pickingMode = PickingMode.Position;
                Tip.Add(tr, (_, __) => TypeTip(rr, g.Index));
            }
        }
        // types with no players, on one line
        var idx = new HashSet<int>(groups.Select(g => g.Index));
        var zero = _lines.Where(r => r.L.Players <= 0 && r.L.Total <= 0 && idx.Contains(WageMix.GroupOf(r.L.Name))).ToList();
        if (zero.Count > 0)
        {
            var z = Lbl(parent, "No players: " + string.Join("  \u00b7  ", zero.Select(r => r.L.Name + (double.IsNaN(r.Adv) ? "" : $" (advised max {WageTable.Short(r.Adv, _sym)})"))), 11.5f, Muted);
            z.style.whiteSpace = WhiteSpace.Normal; z.style.marginTop = 7; z.style.paddingLeft = 6; z.style.flexShrink = 0;
        }
    }

    private static Tip.Info TypeTip(R r, int g)
    {
        var i = new Tip.Info { Title = r.L.Name.ToUpperInvariant(), Accent = Colours[g] };
        i.Row("Players", r.L.Players.ToString(CultureInfo.InvariantCulture));
        i.Row("Basic wages" + APer, WageTable.Full(r.L.Total, _sym));
        i.Row("Of the basic bill", WageTable.Pct(Share(r.L.Total), 1));
        double lo = Lowest(r);
        if (!double.IsNaN(lo)) i.Row("Lowest", WageTable.Full(lo, _sym));
        if (!double.IsNaN(r.Avg)) i.Row("Average", WageTable.Full(r.Avg, _sym));
        if (!double.IsNaN(r.High)) i.Row("Highest", WageTable.Full(r.High, _sym));
        if (!double.IsNaN(r.Adv)) i.Row("Advised maximum", WageTable.Full(r.Adv, _sym));
        double room = WageTable.Room(r.High, r.Adv);
        if (!double.IsNaN(room)) i.Row(room >= 0 ? "Below maximum" : "Above maximum", WageTable.Full(Math.Abs(room), _sym));
        i.Note = double.IsNaN(r.Low) && !double.IsNaN(lo) ? "FM's figures; the lowest from the players' contracts" : "FM's figures";
        return i;
    }

    private static void DrawAll()
    {
        Heading(_left, "By player type", $"basic wages{APer}, FM's figures, in the bar's groups", 0);
        TypeTable(_left, _groups, true);
    }

    // ---- a group ----

    private static List<PP> Members(int g) =>
        _pDone == null ? null : WageMix.Members(_pDone.Select(p => p.Pay), g).Select(x => (PP)x.Tag).ToList();

    private static double AdvisedFor(string type)
    {
        string k = WageTable.TypeKey(type);
        var r = _lines?.FirstOrDefault(x => WageTable.TypeKey(x.L.Name) == k);
        return r?.Adv ?? double.NaN;
    }

    private static void DrawGroup()
    {
        var g = _groups.FirstOrDefault(x => x.Index == _sel);
        var col = Colours[_sel];
        var head = Row(_left);
        head.style.alignItems = Align.Center; head.style.flexShrink = 0; head.style.marginBottom = 6; head.style.minHeight = 26;
        var m = new VisualElement();
        m.style.width = 3; m.style.height = 12; m.style.marginRight = 8; m.style.backgroundColor = Muted; m.style.flexShrink = 0;
        head.Add(m);
        Swatch(head, col);
        var t = HeadLbl(head, WageMix.Groups[_sel].ToUpperInvariant());
        var list = Members(_sel);
        string facts = g == null ? "" :
            $"{g.Players} player{(g.Players == 1 ? "" : "s")}  \u00b7  {WageTable.Short(g.Total, _sym)}{APer} in basic wages  \u00b7  {WageTable.Pct(g.Share)} of the club's bill"
            + (list != null && list.Count != g.Players ? $"  \u00b7  {list.Count} found in the club's squads" : "");
        var f = Lbl(head, facts, 11, Muted);
        f.style.marginLeft = 10; f.style.flexGrow = 1; f.style.whiteSpace = WhiteSpace.NoWrap;
        ChipButton(head, "All groups", false, () => Choose(_sel), Keep);

        bool adv = HasAdvised;
        _people = PlacedPeople(adv); PeopleHead(head);
        if (list == null || list.Count == 0)
        {
            if (list == null) Loader.Wait(_left, "Reading the club's players and their contracts…", 210f, false);   // 0.10.18
            else { var msg = Lbl(_left, "No player of the club has this squad status in FM.", 12, Muted); msg.style.marginTop = 10; msg.style.marginLeft = 6; }
        }
        else
        {
            double total = list.Where(p => !double.IsNaN(p.Pay.Wage)).Sum(p => p.Pay.Wage);
            double top = list.Where(p => !double.IsNaN(p.Pay.Wage)).Select(p => p.Pay.Wage).DefaultIfEmpty(0).Max();
            // the rows go into a holder now (so the types come after them), filled a few a frame
            var holder = new VisualElement();
            holder.style.flexShrink = 0;
            _left.Add(holder);
            _holder = holder; _make = pp => PersonRow(holder, pp, total, top, col, adv);
            foreach (var p in _men = InOrder(list, total)) { var pp = p; pp.El = null; ToDraw.Enqueue(() => PersonRow(holder, pp, total, top, col, adv)); }
            DrawSome();
        }
        if (g != null)
        {
            Heading(_left, "Player types in " + g.Name, "FM's figures", 20);
            TypeTable(_left, new List<WageMix.Group> { g }, false);
        }
    }

    private static void DrawSome()
    {
        long until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(System.Diagnostics.Stopwatch.Frequency * 1.5 / 1000.0);
        bool first = true;
        while (ToDraw.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; ToDraw.Dequeue()(); }
    }

    private static string PosOf(PP p) => p.Pos != "" ? p.Pos : p.Pos2;

    private static void PersonRow(VisualElement parent, PP p, double total, double top, Color col, bool adv)
    {
        if (parent?.panel == null) return;
        var d = p.Pay;
        var r = Row(parent);
        r.style.height = PRowH; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
        r.pickingMode = PickingMode.Position;

        p.El = r; p.Said = SaysOf(p);
        VisualElement icon = null;
        double sh = !double.IsNaN(d.Wage) && total > 0 ? d.Wage / total : double.NaN;
        foreach (var (c, _, w) in _people)
        {
            bool right = c.Align > 0; void Figure(string s, Color ink, bool bold = false) { var l = CellText(r, w, true, s, ink, bold); l.parent.style.justifyContent = Justify.Center; l.style.unityTextAlign = TextAnchor.MiddleCenter; }
            switch (c.Key)
            {
                case "name":
                    var nc = Cell(r, w, false);
                    nc.pickingMode = PickingMode.Position;
                    icon = p.Obj != null ? PlayerIcon.For(nc, p.Obj, () => PersonTip(p), FaceSize.Row, Faces.Id(p.Raw, d.Name)) : null;
                    Fill(NameLink(nc, p.Raw, d.Name, TextSz, White, true));
                    break;
                case "position": CellText(r, w, right, PosOf(p) is { Length: > 0 } pos ? pos : "-", Body); break;
                case "age": Figure(float.IsNaN(p.Age) ? "-" : ((int)p.Age).ToString(CultureInfo.InvariantCulture), Body); break;
                case "playing": CellText(r, w, right, d.Type != "" ? d.Type : "-", Body); break;
                case "wage": Figure(WageTable.Short(d.Wage, _pSym), double.IsNaN(d.Wage) ? Muted : White, true); break;
                case "part":
                    if (!double.IsNaN(sh)) BarCell(r, w, top > 0 ? d.Wage / top : 0, col, 1f, WageTable.Pct(sh), 46, Body); else Figure("-", Muted);
                    break;
                case "advised": AdvisedCell(r, w, WageTable.OfAdvised(d.Wage, AdvisedFor(d.Type))); break;
                case "expires": Figure(p.Ends != "" ? p.Ends : "-", p.Leaving ? Gold : Body, p.Leaving); break;
                case "left":
                    double yl = WageTable.YearsLeft(WageTable.Day(p.Ends), _today);
                    Figure(double.IsNaN(yl) ? "-" : yl.ToString("0.0", CultureInfo.InvariantCulture), Body);
                    break;
                default: var xc = Cell(r, w, right); if (right) xc.style.justifyContent = Justify.Center; ColumnHost.Value(xc, Extra.Of(p.No, c.Key), Extra.Known(p.No, c.Key), w - 14, TextSz, Body, Muted); break;
            }
        }
        // the row's tip inside the list's view only, and not over the icon (FM's player card is there)
        Tip.Add(r, (lp, __) =>
        {
            var w = r.LocalToWorld(lp);
            if (_leftView == null || !_leftView.worldBound.Contains(w)) return null;
            if (icon != null && icon.worldBound.Contains(w)) return null;
            return PersonTip(p);
        });
    }

    private static Tip.Info PersonTip(PP p)
    {
        var d = p.Pay;
        int g = WageMix.GroupOfPlayer(d.Type);
        var i = new Tip.Info { Title = d.Name, Accent = g >= 0 ? Colours[g] : Calm };
        string pos = PosOf(p);
        if (pos != "") i.Row("Position", pos);
        if (!float.IsNaN(p.Age)) i.Row("Age", ((int)p.Age).ToString(CultureInfo.InvariantCulture));
        if (d.Type != "") i.Row("Squad status", d.Type);
        i.Row("Basic wage", WageTable.Full(d.Wage, _pSym) + (Per != "" ? " " + Per : _pUnit != "" ? " " + _pUnit : ""));
        double adv = AdvisedFor(d.Type);
        if (!double.IsNaN(adv)) i.Row("Advised maximum", WageTable.Full(adv, _pSym) + $" ({WageTable.Pct(WageTable.OfAdvised(d.Wage, adv), 0)})");
        if (p.Ends != "") i.Row("Contract ends", p.Ends);
        if (p.Renewed) i.Row("Renewal", "Agreed");
        if (p.Leaving) i.Row("At the end", "Leaving");
        if (p.Loan) i.Row("Now", "Out on loan");
        i.Note = "From the player's contract in FM";
        return i;
    }

    // ---- the right column ----

    private static VisualElement Line2(VisualElement parent, float h = 25)
    {
        var r = Row(parent);
        r.style.height = h; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
        r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
        return r;
    }

    private static void Fig(VisualElement row, string text, float w, Color c, bool bold = false)
    {
        var l = Lbl(row, text, TextSz, c, bold);
        l.style.width = w; l.style.flexShrink = 0; l.style.unityTextAlign = TextAnchor.MiddleRight; l.style.whiteSpace = WhiteSpace.NoWrap;
    }

    private static Color PartInk(int idx) => idx >= 0 ? Colours[idx] : idx == WageTable.Other ? Colours[4] : idx == WageTable.Over ? Hot : LeftInk;

    private static void AllSide()
    {
        Heading(_rightIn, "The wage budget, all of it", APer.Trim(), 2, false);
        var parts = WageTable.Budget(_groups.Select(g => (g.Name, g.Index, g.Total)), _cur, _bud);
        if (parts.Count == 0)
        {
            Lbl(_rightIn, "FM's wage total and budget are not in yet.", 12, Muted).style.marginBottom = 8;
        }
        else
        {
            var stack = Row(_rightIn);
            stack.style.height = 14; stack.style.marginTop = 2; stack.style.marginBottom = 10; stack.style.flexShrink = 0;
            bool first = true;
            foreach (var p in parts)
            {
                var e = new VisualElement();
                e.style.flexGrow = (float)p.Value; e.style.flexBasis = 0; e.style.flexShrink = 1; e.style.height = 14;
                e.style.backgroundColor = PartInk(p.Index);
                if (p.Index == WageTable.Left) KeyFindings.Border(e, 1, LeftEdge);
                if (!first) e.style.marginLeft = 2;
                first = false;
                stack.Add(e);
            }
            foreach (var p in parts)
            {
                var r = Line2(_rightIn);
                var n = Row(r);
                n.style.flexGrow = 1; n.style.alignItems = Align.Center; n.style.minWidth = 0;
                var sw = Swatch(n, PartInk(p.Index));
                if (p.Index == WageTable.Left) KeyFindings.Border(sw, 1, LeftEdge);
                Clip(Lbl(n, p.Name, TextSz, p.Index == WageTable.Over ? Hot : Body));
                Fig(r, WageTable.Short(p.Value, _sym), 110, White);
                Fig(r, WageTable.Pct(p.Share, 1), 64, Soft);
            }
            var tr = Line2(_rightIn);
            tr.style.borderBottomWidth = 0;
            var tn = Lbl(tr, "Wage budget", TextSz, White, true);
            tn.style.flexGrow = 1;
            Fig(tr, WageTable.Full(_bud, _sym), 110, White, true);
            Fig(tr, "100%", 64, Soft, true);
        }

        Heading(_rightIn, "A player, on average", "basic wage" + APer, 20, false);
        double top = _groups.Where(g => g.Players > 0).Select(g => g.Total / g.Players).DefaultIfEmpty(0).Max();
        foreach (var g in _groups)
        {
            if (g.Players <= 0) continue;
            double a = g.Total / g.Players;
            var r = Row(_rightIn);
            r.style.height = 25; r.style.alignItems = Align.Center; r.style.flexShrink = 0;
            var n = Lbl(r, g.Name, TextSz, Body);
            n.style.width = 120; n.style.flexShrink = 0;
            var bar = Slots.Bar(r, top > 0 ? (float)(a / top) : 0, Colours[g.Index], 8, Deep);
            bar.style.flexGrow = 1; bar.style.marginRight = 12;
            Fig(r, WageTable.Short1(a, _sym), 76, White);
        }

        Heading(_rightIn, "Committed", "", 20, false);
        var cr = Line2(_rightIn);
        cr.style.borderBottomWidth = 0;
        var cn = Lbl(cr, "Committed wage total", TextSz, Body);
        cn.style.flexGrow = 1;
        Fig(cr, WageTable.Full(_com, _sym), 140, White);
        string diff = WageTable.Committed(_com, _cur, _sym, _period);
        string next = _nextTxt == "" ? "" : !double.IsNaN(ContractPlan.ParseMoney(_nextTxt).Value)
            ? "next season's budget " + WageTable.Full(ContractPlan.ParseMoney(_nextTxt).Value, _sym)
            : "next season's budget " + char.ToLowerInvariant(_nextTxt[0]) + _nextTxt.Substring(1);
        string note = string.Join("  \u00b7  ", new[] { diff, next }.Where(x => x != ""));
        if (note != "") { var nl = Lbl(_rightIn, note, 11, Soft); nl.style.whiteSpace = WhiteSpace.Normal; nl.style.marginTop = 2; }
    }

    private static void GroupSide()
    {
        var g = _groups.FirstOrDefault(x => x.Index == _sel);
        if (g == null) return;
        var col = Colours[_sel];
        var list = Members(_sel);
        Heading(_rightIn, g.Name + " summary", "", 2, false);
        var kv = Row(_rightIn);
        kv.style.flexWrap = Wrap.Wrap; kv.style.flexShrink = 0; kv.style.marginTop = 2;
        void KV(string label, string value)
        {
            var c = new VisualElement();
            c.style.width = Length.Percent(33.3f); c.style.marginBottom = 12; c.style.flexDirection = FlexDirection.Column;
            kv.Add(c);
            Lbl(c, label, 11, Muted);
            var v = Lbl(c, value, 16.5f, White, true);
            v.style.whiteSpace = WhiteSpace.NoWrap; v.style.marginTop = 2;
        }
        KV("Players", g.Players.ToString(CultureInfo.InvariantCulture));
        KV("Basic wages" + APer, WageTable.Short(g.Total, _sym));
        KV("Of the club's basic bill", WageTable.Pct(g.Share));
        KV("Of the wage budget", double.IsNaN(_bud) || _bud <= 0 ? "-" : WageTable.Pct(g.Total / _bud));
        KV("Average wage", g.Players > 0 ? WageTable.Short1(g.Total / g.Players, _sym) : "-");
        var ages = list?.Where(p => !float.IsNaN(p.Age)).Select(p => (double)p.Age).ToList();
        KV("Average age", ages != null && ages.Count > 0 ? ages.Average().ToString("0.0", CultureInfo.InvariantCulture) : "-");

        Heading(_rightIn, "When their contracts end", "wages" + APer + " coming off the bill", 22, false);
        if (list == null) { Lbl(_rightIn, "Reading the players' contracts...", 12, Muted); return; }
        var seasons = WageTable.Seasons(list.Select(p => (p.Pay.Name, p.Pay.Wage, p.Ends)));
        double total = list.Where(p => !double.IsNaN(p.Pay.Wage)).Sum(p => p.Pay.Wage);
        foreach (var s in seasons)
        {
            var r = Row(_rightIn);
            r.style.alignItems = Align.FlexStart; r.style.flexShrink = 0; r.style.minHeight = 46;
            r.style.paddingTop = 5; r.style.paddingBottom = 5;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = RowLine;
            var y = new VisualElement();
            y.style.width = 118; y.style.flexShrink = 0; y.style.marginRight = 12;
            r.Add(y);
            Lbl(y, s.Label, TextSz, White, true).style.whiteSpace = WhiteSpace.NoWrap;
            if (s.Ends != "") Lbl(y, s.Ends, 10.5f, Muted).style.whiteSpace = WhiteSpace.NoWrap;
            var b = new VisualElement();
            b.style.flexGrow = 1; b.style.flexBasis = 0; b.style.minWidth = 0; b.style.marginRight = 12;
            r.Add(b);
            var bar = Slots.Bar(b, total > 0 ? (float)(s.Wage / total) : 0, col, 8, Deep);
            bar.style.marginTop = 6;
            var w = Lbl(b, string.Join(", ", s.Names), 11, Soft);
            w.style.whiteSpace = WhiteSpace.Normal; w.style.marginTop = 5;
            var v = new VisualElement();
            v.style.width = 132; v.style.flexShrink = 0; v.style.alignItems = Align.FlexEnd;
            r.Add(v);
            Lbl(v, WageTable.Short(s.Wage, _pSym), TextSz, White).style.whiteSpace = WhiteSpace.NoWrap;
            Lbl(v, $"{s.Count} player{(s.Count == 1 ? "" : "s")}  \u00b7  {(total > 0 ? WageTable.Pct(s.Wage / total, 0) : "-")}", 11, Muted).style.whiteSpace = WhiteSpace.NoWrap;
        }
        var note = Lbl(_rightIn, "Hover a player for FM's card; click his name for his profile.", 11, Soft);
        note.style.marginTop = 10; note.style.whiteSpace = WhiteSpace.Normal;
    }
}
