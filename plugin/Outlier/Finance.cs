using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SI.Bindable;
using SI.Bindable.Charts;
using SI.Core;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Finances (owner 13 Dec 21:06: "I want to see interactive pie charts, alongside interactive graphs for
// the finances").
//
// On FM's finance overview block (FinanceOverviewGraphsBlock, root #frames-transfer-budget-graphs):
//  * FM's four line charts (balance, profit/loss projection, income, expenditure) answer the mouse: a
//    marker on the nearest month and a tip with the month and the amount. Nothing is added inside FM's
//    charts: the tip and the marker live in the panel root.
//  * Income and expenditure breakdowns as donuts: hover a slice for the item, amount and share; chips
//    pick the period (this month, last month, this season, last season). They go in the containers the
//    skin's rework adds (#OlrFinIncomePie, #OlrFinExpPie) or, without them, in a row at the end of FM's
//    income and expenditure frames.
// Read only: amounts come from FM's own bindings on the block's club.
internal static class Finance
{
    private const string BlockName = "frames-transfer-budget-graphs";
    private static VisualElement _block;
    private static TypedValue _club;
    private static readonly List<object> Keep = new();
    private static readonly HashSet<IntPtr> Tipped = new();
    private static float _next, _clubAt;
    private static int _notes;

    // Money: FM's charts may hold thousands. The factor turns a chart number into money, checked against
    // FM's own printed balance (#OveralValue).
    private static string _sym = "£";
    private static double _lineFactor = double.NaN;
    private static float _factorAt;

    public static void Notice(VisualElement block)
    {
        if (block == null) return;
        if (block.name == WageCardName) { NoticeWageCard(block); return; }   // 0.7.86 (L5)
        if (_block != null && _block.Pointer == block.Pointer) return;
        _block = block;
        _club = null;
        _clubAt = 0;
        _lineFactor = double.NaN;
        _factorAt = 0;
        ClearPies();
        Tipped.Clear();
        Keep.Clear();
        Margins.Clear();
        _hookVer = _alignVer = 0;   // 0.7.78: the new block is walked and lined up at once
        _alignAt = 0;
        _step = 0;   // 0.7.83: then set up a step a frame (OpenStep)
        _gridContent = _wageChart = null; _wageTryAt = 0; _wageTries = 0;   // (its notes count for the session)
        _next = 0;
        if (_notes++ < 20) Out.Line("finance: overview block seen");
    }

    public static bool Wants(VisualElement e) => Wants(e.name);
    public static bool Wants(string name) => name == BlockName || name == WageCardName;   // 0.7.78: the census's one read of the name

    // Census finds the block within about two seconds; that left the donut space empty at first
    // (owner 22:13). When FM opens a screen, look for the block straight away, a few times a second
    // for three seconds (FM fills the screen over a few frames).
    private static VisualElement _look;
    private static float _lookUntil, _lookAt;

    public static void Look(VisualElement screen)
    {
        if (screen == null) return;
        _look = screen;
        _lookUntil = Time.realtimeSinceStartup + 3f;
        _lookAt = 0;
        _lookHv = 0;
    }

    private static void TickLook(float now)
    {
        if (_look == null) return;
        if (now > _lookUntil || _look.panel == null) { _look = null; return; }
        if (now < _lookAt) return;
        _lookAt = now + 0.1f;
        // 0.7.81: the block can only come with a change to the screen's elements, so the screen is searched again only
        // after one (every screen FM opened was searched ten times a second for 3 s: 40-90 ms a minute in the 0.7.80
        // run while moving between screens, 0.6 ms of the frame Loans opened)
        uint hv = Ui.HierVer(_look);
        if (hv != 0 && hv == _lookHv) return;
        _lookHv = hv;
        VisualElement b = null;
        try { b = _look.Q(BlockName, (string)null); } catch { }
        if (b == null) return;
        _look = null;
        Notice(b);
    }

    private static uint _lookHv;

    // ---- FM's axis labels carry their year; the four plots line up (rework thread for the owner 21:50:
    // "Can't see years, the charts aren't aligned properly") ------------------------------------------

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(SILineChart), nameof(SILineChart.BuildXAxisLabels)),
            postfix: new HarmonyMethod(typeof(Finance), nameof(XLabelsPostfix)));
        Out.Line("finance: watching finance graph axis labels");
    }

    private static bool IsFinanceChart(VisualElement el)
    {
        if (el == null) return false;
        if (el.name == "OveralChart" || el.name == "ProjectionChart" || el.name == "FMLineChart_TotalIncome" || el.name == "FMLineChart_Expenditures") return true;
        return el.ClassListContains("fm-finance-graph-overal") || el.ClassListContains("fm-finance-graph-projections")
            || el.ClassListContains("fm-finance-graph-income") || el.ClassListContains("fm-finance-graph-expenditures") || el.ClassListContains("olr-fin-chart");
    }

    private static int _yearNotes;

    private static void XLabelsPostfix(SILineChart __instance)
    {
        try
        {
            if (!IsFinanceChart(__instance)) return;
            var labels = __instance.m_xAxisLabels;
            if (labels == null || labels.Count == 0) return;
            int year = -1, prev = -1, changed = 0;
            var before = new List<string>();
            for (int i = 0; i < labels.Count; i++)
            {
                var l = labels[i];
                if (l == null) continue;
                string t = Fm.Text(l.text ?? "").Trim();
                before.Add(t);
                var parts = t.Split(new[] { ' ', '\'' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;
                int m = Array.IndexOf(Months, parts[0].Length >= 3 ? parts[0].Substring(0, 3).ToLowerInvariant() : "");
                if (m < 0) return;   // not a month axis
                if (parts.Length > 1 && int.TryParse(parts[parts.Length - 1], out var y)) year = y < 100 ? 2000 + y : y;
                else if (year > 0 && prev >= 0 && m <= prev) year++;
                prev = m;
                if (year < 0 || parts.Length > 1) continue;
                l.text = $"{parts[0]} {year % 100:00}";
                l.style.whiteSpace = WhiteSpace.NoWrap;
                l.style.overflow = Overflow.Visible;
                l.style.unityTextAlign = TextAnchor.UpperCenter;
                changed++;
            }
            if (changed > 0 && _yearNotes++ < 6) Out.Line($"finance: years added to #{__instance.name}'s axis ({string.Join(", ", before)})");
        }
        catch (Exception e) { if (_notes++ < 20) Out.Line("finance: axis years: " + e.Message); }
    }

    // The plot area starts after FM's y-axis gutter, which is as wide as that chart's longest label, so the
    // four plots start at different x. Charts in the same column get a left margin that lines them up.
    private static readonly Dictionary<IntPtr, float> Margins = new();
    private static float _alignAt;

    private static void AlignCharts(float now)
    {
        if (now < _alignAt) return;
        _alignAt = now + 0.5f;
        var charts = new List<(VisualElement El, SILineChart Lc, float Base)>();
        foreach (var (e, lc) in LineCharts())
        {
            if (!IsFinanceChart(e)) continue;
            float x0 = PlotLeft(e, lc);
            if (float.IsNaN(x0)) continue;
            Margins.TryGetValue(e.Pointer, out var mine);
            charts.Add((e, lc, x0 - mine));
        }
        if (charts.Count < 2) return;
        // columns: charts whose boxes start within 120 px of each other
        var groups = new List<List<(VisualElement El, SILineChart Lc, float Base)>>();
        foreach (var c in charts.OrderBy(c => c.El.worldBound.x))
        {
            var g = groups.FirstOrDefault(gr => Mathf.Abs(gr[0].El.worldBound.x - c.El.worldBound.x) < 120f);
            if (g == null) groups.Add(g = new());
            g.Add(c);
        }
        foreach (var g in groups)
        {
            if (g.Count < 2) continue;
            float target = g.Max(c => c.Base);
            foreach (var c in g)
            {
                float want = Mathf.Round(target - c.Base);
                Margins.TryGetValue(c.El.Pointer, out var have);
                if (Mathf.Abs(want - have) < 1f) continue;
                Margins[c.El.Pointer] = want;
                c.El.style.marginLeft = want;
                if (_notes++ < 30) Out.Line($"finance: #{c.El.name} plot moved {want:0} px right to line up with its column");
            }
        }
    }

    // Where the plot starts, in panel coordinates: the first data point's x (the line starts on the axis), else FM's Origin.
    private static float PlotLeft(VisualElement el, SILineChart lc)
    {
        try
        {
            var series = lc.m_series;
            if (series != null && series.Count > 0)
            {
                var locs = series[0].DataPointLocations;
                int n = locs?.Count ?? 0;
                if (n > 1)
                {
                    // 0.7.83: the line's ends only (a series runs left to right, or right to left): every point was read,
                    // some 60 calls into the game a chart, each time the screen changed
                    float a = locs[0].x, b = locs[n - 1].x;
                    float minX;
                    if (float.IsNaN(a) || float.IsNaN(b))
                    {
                        // an end without a value (never seen): every point, as before
                        minX = float.MaxValue;
                        for (int i = 0; i < n; i++) { float x = locs[i].x; if (!float.IsNaN(x)) minX = Mathf.Min(minX, x); }
                    }
                    else minX = Mathf.Min(a, b);
                    float w = el.layout.width;
                    if (minX > -2 && minX < w) return el.LocalToWorld(new Vector2(minX, 0)).x;
                }
            }
            var o = lc.Origin;
            if (o.x > 0 && o.x < el.layout.width) return el.LocalToWorld(new Vector2(o.x, 0)).x;
        }
        catch { }
        return float.NaN;
    }

    public static void Tick(float now)
    {
        TickMarker();
        TickLook(now);
        foreach (var p in Pies.Values) p.TickHot();
        if (_block == null || now < _next) return;
        // 0.10.15: a donut waiting for its figures is looked at every few frames, the rest of the block as before
        bool wait = false, rows = false;
        foreach (var p in Pies.Values) { if (p.Asked && !p.Built) wait = true; if (p.Due != null) wait = rows = true; }
        if (_step >= Steps && now < _fullAt && wait)
        {
            _next = rows ? now : now + 0.03f;
            try
            {
                if (_block.panel != null && _club != null)
                {
                    Pie("income", "IncomeBreakdown", "OlrFinIncomePie", "IcomeFrame", "INCOME", now);
                    Pie("expenditure", "ExpenditureBreakdown", "OlrFinExpPie", "ExpendituresFrame", "EXPENDITURE", now);
                }
            }
            catch (Exception e) { if (_notes++ < 20) Out.Line("finance: " + e.Message); }
            return;
        }
        _fullAt = now + 0.3f;
        _next = wait ? now + 0.03f : _club == null && _clubLooks < 15 ? now + 0.05f : _fullAt;
        try
        {
            if (_block.panel == null) { _block = null; ClearPies(); return; }
            if (_step < Steps) { OpenStep(now); _next = now; return; }   // the next step at the next frame
            // 0.7.78 (code sweep 18 Dec): the block is walked only when FM has changed the screen (each walk looked at
            // every element of the finance overview, three times a second while it was open)
            if (Ui.Changed(Ui.HierVer(_block), ref _hookVer, now, ref _hookVerAt, 5f)) HookCharts();
            HookWageChart(now);
            if (now >= _alignAt && Ui.Changed(Ui.Ver(_block), ref _alignVer, now, ref _alignVerAt, 3f)) AlignCharts(now);
            // The owner 22:13: "the space should at least be there" while it loads. The donut boxes (same size
            // as the finished ones) go in as soon as the screen is seen, before FM's club binding answers.
            Pie("income", "IncomeBreakdown", "OlrFinIncomePie", "IcomeFrame", "INCOME", now, placeOnly: true);
            Pie("expenditure", "ExpenditureBreakdown", "OlrFinExpPie", "ExpendituresFrame", "EXPENDITURE", now, placeOnly: true);
            if (_club == null)
            {
                if (now < _clubAt) return;
                _clubAt = now + (_clubLooks++ < 15 ? 0.05f : 0.5f);
                _club = Fm.Context(_block, "club", out var where);
                if (_club == null) { if (_notes++ < 20) Out.Line("finance: no club binding above the block yet"); return; }
                if (_notes++ < 20) Out.Line($"finance: club from {where}");
            }
            Pie("income", "IncomeBreakdown", "OlrFinIncomePie", "IcomeFrame", "INCOME", now);
            Pie("expenditure", "ExpenditureBreakdown", "OlrFinExpPie", "ExpendituresFrame", "EXPENDITURE", now);
        }
        catch (Exception e) { if (_notes++ < 20) Out.Line("finance: " + e.Message); }
    }

    // 0.7.83: a newly seen block is set up a step a frame: FM's charts answer the mouse, the plots line up, each donut's
    // box goes in, then the club binding is looked for (0.7.82 in game, 19 Dec: all of it, with each donut's box made
    // twice, took one frame of 6.2 ms on opening Finances). The steps' times are logged once a session.
    private const int Steps = 5;
    private static int _step, _stepNotes;
    private static float _fullAt;
    private static int _clubLooks;
    private static readonly double[] StepMs = new double[Steps];

    private static void OpenStep(float now)
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        switch (_step)
        {
            case 0: if (Ui.Changed(Ui.HierVer(_block), ref _hookVer, now, ref _hookVerAt, 5f)) HookCharts(); break;
            case 1: if (Ui.Changed(Ui.Ver(_block), ref _alignVer, now, ref _alignVerAt, 3f)) AlignCharts(now); break;
            case 2: Pie("income", "IncomeBreakdown", "OlrFinIncomePie", "IcomeFrame", "INCOME", now, placeOnly: true); break;
            case 3: Pie("expenditure", "ExpenditureBreakdown", "OlrFinExpPie", "ExpendituresFrame", "EXPENDITURE", now, placeOnly: true); break;
            default:
                if (_club == null && now >= _clubAt)
                {
                    _clubAt = now + 0.05f; _clubLooks = 0;
                    _club = Fm.Context(_block, "club", out var where);
                    if (_notes++ < 20) Out.Line(_club == null ? "finance: no club binding above the block yet" : $"finance: club from {where}");
                }
                break;
        }
        StepMs[_step] = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        if (++_step == Steps && _stepNotes++ < 3)
            Out.Line($"finance: set up a step a frame: charts {StepMs[0]:0.00} ms, lining up {StepMs[1]:0.00} ms, income box {StepMs[2]:0.00} ms, expenditure box {StepMs[3]:0.00} ms, club {StepMs[4]:0.00} ms");
    }

    // ---- FM's line charts answer the mouse ------------------------------------------------------------

    private static void HookCharts()
    {
        foreach (var (e, lc) in LineCharts())
        {
            if (Tipped.Contains(e.Pointer)) continue;
            Tipped.Add(e.Pointer);
            var el = e;
            string title = ChartTitle(el);
            Tip.Add(el, (lp, r) => LineTip(el, lc, title, lp, r));
            if (_notes++ < 20) Out.Line($"finance: hover values on '{title}' (#{el.name})");
        }
    }

    // 0.7.84 (F6, 19 Dec run): the wage budget tile (6x4 since B79) holds FM's wage chart, which showed FM's dot on hover
    // but no value. It sits in its own tile of the same grid, outside the graphs block: found from the grid's content (a
    // chart whose parent is FM's wage budget tile, #tile-states-wage-budget-...), given the same hover values, and not
    // lined up with the block's charts. Looked for every 0.5 s while missing (20 tries; again after FM makes it anew).
    // 0.7.85 (0.7.84 run): its points are not the weekly figure printed beside it ('£1.2M p/w' against a last point of
    // 3,797,716), so 0.7.84's check against that figure gave no values at all. The chart binds
    // club.FinanceWageExpenditureHistory, which FM's own recruitment wage card (RecruitmentWageBudgetCardExpenditure-
    // GraphBlock) draws under "Expenditure: This month (including bonuses)": one point a month, the wage costs paid in
    // it. Its money is the finance charts' own (the factor proved on the balance chart, LineFactor), so the tip says
    // what each point is: the month and its wage costs, bonuses included.
    private static VisualElement _gridContent, _wageChart;
    private static float _wageTryAt;
    private static int _wageTries, _wageNotes;
    internal const string WageTitle = "Wage costs (incl. bonuses)";

    private static void HookWageChart(float now)
    {
        if (_wageChart != null && _wageChart.panel != null) return;
        if (_wageTries >= 20 || now < _wageTryAt) return;
        _wageTries++;
        _wageTryAt = now + 0.5f;
        if (_gridContent == null || _gridContent.panel == null)
        {
            _gridContent = null;
            for (var a = _block.hierarchy.parent; a != null; a = a.hierarchy.parent)
                if (a.name == "GridLayoutElementContent") { _gridContent = a; break; }
            if (_gridContent == null) { if (_wageTries == 20 && _wageNotes++ < 3) Out.Line("finance: no tile grid above the graphs block: the wage chart has no hover values"); return; }
        }
        var q = UQueryExtensions.Query(_gridContent).Class("fm-budget-chart").ToList();
        int n = q?.Count ?? 0;
        for (int i = 0; i < n; i++)
        {
            var e = q[i];
            string pn = e?.hierarchy.parent?.name;
            if (e == null || pn == null || !pn.StartsWith("tile-states-wage-budget", StringComparison.Ordinal)) continue;
            SILineChart lc = null;
            try { lc = e.TryCast<SILineChart>(); } catch { }
            if (lc == null) continue;
            _wageChart = e;
            _wageTries = 0;   // FM making the tile anew is looked for again
            if (!Tipped.Add(e.Pointer)) return;
            var el = e;
            Tip.Add(el, (lp, r) => LineTip(el, lc, WageTitle, lp, r));
            if (_wageNotes++ < 3) Out.Line($"finance: hover values on the wage budget tile's chart (#{pn}): a month's wage costs, bonuses included, {WageLast(lc)}");
            return;
        }
        if (_wageTries == 20 && _wageNotes++ < 3) Out.Line($"finance: no wage budget chart in the tile grid ({n} budget charts there)");
    }

    // 0.7.86 (0.7.85 run, L5: FM's hover dot only): the wage budget tile's card (RecruitmentWageBudgetCard) draws the same
    // wage history, larger, under "Expenditure / This month (including bonuses)": its chart (.fm-budget-wage-graph, the only
    // one in FM's templates, in the card's #frames-transfer-budget-graph) gets the tile chart's hover values. Found by the
    // census (a click on the tile opens the card; the census looks 0.15 s after a click); a card FM fills a few frames
    // later is found by the census's next walk.
    private const string WageCardName = "frames-transfer-budget-graph";
    private static VisualElement _wageCardChart;
    private static IntPtr _wageCard;   // the card whose chart has them (review: not looked into again at each walk)
    private static int _cardNotes;

    private static void NoticeWageCard(VisualElement card)
    {
        if (card.Pointer == _wageCard && _wageCardChart != null && _wageCardChart.panel != null) return;
        VisualElement e = null;
        try { e = card.Q(null, "fm-budget-wage-graph"); } catch { }
        if (e == null) return;
        if (_wageCardChart != null && _wageCardChart.Pointer == e.Pointer && _wageCardChart.panel != null) { _wageCard = card.Pointer; return; }   // has them
        SILineChart lc = null;
        try { lc = e.TryCast<SILineChart>(); } catch { }
        if (lc == null) { if (_cardNotes++ < 3) Out.Line("finance: the wage budget card's chart is not a line chart: no hover values"); return; }
        _wageCardChart = e;
        _wageCard = card.Pointer;
        // (review: not put in Tipped, the overview's own list: an address FM gives again later would leave one of the
        // overview's charts without values)
        var el = e;
        Tip.Add(el, (lp, r) => LineTip(el, lc, WageTitle, lp, r));
        if (_cardNotes++ < 3) Out.Line($"finance: hover values on the wage budget card's chart: a month's wage costs, bonuses included, {WageLast(lc)}");
    }

    // For the log: the chart's last point and the one before, with their labels (to set beside FM's "This month (including
    // bonuses)" figure on the recruitment wage card).
    private static string WageLast(SILineChart lc)
    {
        try
        {
            var series = lc.m_series;
            var pts = series != null && series.Count > 0 ? series[0]?.DataPoints : null;
            if (pts == null || pts.Count == 0) return "no points yet";
            var sb = new System.Text.StringBuilder($"{series.Count} line(s), {pts.Count} points, last ");
            int shown = 0;
            for (int i = pts.Count - 1; i >= 0 && shown < 2; i--)
            {
                if (!pts[i].HasValue) continue;
                if (shown++ > 0) sb.Append(", before it ");
                sb.Append(pts[i].Value.ToString("0", System.Globalization.CultureInfo.InvariantCulture)).Append(" ('").Append(Fm.Text(pts[i].Label ?? "").Trim()).Append("')");
            }
            return sb.ToString();
        }
        catch (Exception e) { return "points not read: " + e.Message; }
    }

    private static string ChartTitle(VisualElement el)
    {
        bool Has(string c) => el.ClassListContains(c);
        if (Has("fm-finance-graph-overal") || el.name == "OveralChart") return "Overall balance";
        if (Has("fm-finance-graph-projections") || el.name == "ProjectionChart") return "Profit / (loss) this season";
        if (Has("fm-finance-graph-income") || el.name == "FMLineChart_TotalIncome") return "Income";
        if (Has("fm-finance-graph-expenditures") || el.name == "FMLineChart_Expenditures") return "Expenditure";
        return "Finances";
    }

    private static VisualElement _marker, _markerDot;
    private static int _markerFrame = -10;
    private static IntPtr _markerFor;   // 0.7.81: the chart the marker was last drawn for

    private static Tip.Info LineTip(VisualElement el, SILineChart lc, string title, Vector2 lp, Rect r, double factor = double.NaN, string amount = "Amount")
    {
        var series = lc.m_series;
        if (series == null || series.Count == 0) return null;
        var s0 = series[0];
        var pts = s0.DataPoints;
        if (pts == null || pts.Count == 0) return null;
        int n = pts.Count;
        var locs = s0.DataPointLocations;
        float w = el.layout.width, h = el.layout.height;
        bool locOk = locs != null && locs.Count == n && n > 1;
        if (locOk)
        {
            float minX = float.MaxValue, maxX = float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var v = locs[i];
                if (float.IsNaN(v.x) || v.x < -2 || v.x > w + 2 || v.y < -2 || v.y > h + 2) { locOk = false; break; }
                minX = Mathf.Min(minX, v.x); maxX = Mathf.Max(maxX, v.x);
            }
            if (maxX - minX < 4) locOk = false;
        }
        float X(int i)
        {
            if (locOk) return locs[i].x;
            var o = lc.Origin; var cs = lc.ChartSize;
            return o.x + (n <= 1 ? 0 : cs.x * i / (n - 1f));
        }
        int best = -1; float bd = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            float d = Mathf.Abs(X(i) - lp.x);
            if (d < bd) { bd = d; best = i; }
        }
        if (best < 0) return null;
        float step = n > 1 ? Mathf.Abs(X(n - 1) - X(0)) / (n - 1) : 40f;
        if (bd > Mathf.Max(step * 0.75f, 14f)) return null;

        double f = double.IsNaN(factor) ? LineFactor() : factor;
        var p = pts[best];
        var info = new Tip.Info { Title = title, Accent = title == "Expenditure" ? Charts.BandLow : title == "Income" ? Charts.BandGood : Hex(Olr.Accent) };
        string lab = WithYear(pts, best);
        if (!string.IsNullOrWhiteSpace(lab)) info.Row("When", lab);
        int shown = 0;
        for (int k = 0; k < series.Count; k++)
        {
            var sk = series[k];
            var pk = sk.DataPoints;
            if (pk == null || best >= pk.Count) continue;
            var dp = pk[best];
            if (!dp.HasValue) continue;
            double v = dp.Value * f;
            info.Row(series.Count > 1 ? (k == 0 ? amount : "Line " + (k + 1)) : amount, Cash(v), v < 0 ? Charts.BandLow : Text);
            shown++;
        }
        if (shown == 0) info.Row(amount, "no figure yet");

        // marker on that month
        float ly = locOk ? locs[best].y : float.NaN;
        var world = el.LocalToWorld(new Vector2(X(best), 0));
        var top = el.LocalToWorld(Vector2.zero);
        var bottom = el.LocalToWorld(new Vector2(0, h));
        Marker(el, world.x, top.y, bottom.y, float.IsNaN(ly) ? float.NaN : el.LocalToWorld(new Vector2(0, ly)).y);
        return info;
    }

    // FM labels only the first point with its year ("Oct 28", then "Feb", "Jun" ...): carry the year forward,
    // adding one each time the months wrap round (owner 21:50: "Can't see years").
    private static readonly string[] Months = { "jan", "feb", "mar", "apr", "may", "jun", "jul", "aug", "sep", "oct", "nov", "dec" };

    private static string WithYear(Il2CppSystem.Collections.Generic.List<SILineChart.DataPoint> pts, int idx)
    {
        string Lab(int i) => Fm.Text(pts[i].Label ?? "").Trim();
        string target = Lab(idx);
        int year = -1, prevMonth = -1;
        for (int i = 0; i <= idx; i++)
        {
            var parts = Lab(i).Split(new[] { ' ', '\'' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) continue;
            int m = Array.IndexOf(Months, parts[0].Length >= 3 ? parts[0].Substring(0, 3).ToLowerInvariant() : "");
            if (m < 0) return target;   // not month labels: leave FM's text alone
            if (parts.Length > 1 && int.TryParse(parts[parts.Length - 1], out var y)) year = y < 100 ? 2000 + y : y;
            else if (year > 0 && prevMonth >= 0 && m < prevMonth) year++;
            prevMonth = m;
        }
        if (year < 0) return target;
        var head = target.Split(' ')[0];
        return head.Length >= 3 ? $"{char.ToUpperInvariant(head[0])}{head.Substring(1, 2).ToLowerInvariant()} {year}" : target;
    }

    private static void Marker(VisualElement el, float x, float y0, float y1, float yDot)
    {
        var root = el.panel?.visualTree;
        if (root == null) return;
        if (_marker == null || _marker.panel == null || _marker.hierarchy.parent == null || _marker.panel != el.panel
            || _markerDot == null || _markerDot.hierarchy.parent == null)   // 0.7.81: a dot taken off alone came back never
        {
            _marker?.RemoveFromHierarchy();
            _markerDot?.RemoveFromHierarchy();
            _marker = new VisualElement { name = "olr-fin-marker", pickingMode = PickingMode.Ignore };
            _marker.style.position = Position.Absolute;
            _marker.style.width = 1;
            _marker.style.backgroundColor = new Color(1, 1, 1, 0.45f);
            _markerDot = new VisualElement { name = "olr-fin-marker-dot", pickingMode = PickingMode.Ignore };
            _markerDot.style.position = Position.Absolute;
            _markerDot.style.width = 10; _markerDot.style.height = 10;
            _markerDot.style.backgroundColor = Text;
            Radius(_markerDot, 6);
            Border(_markerDot, 2, Deep);
            root.Add(_marker);
            root.Add(_markerDot);
        }
        var a = root.WorldToLocal(new Vector2(x, y0));
        var b = root.WorldToLocal(new Vector2(x, y1));
        _marker.style.left = a.x;
        _marker.style.top = a.y;
        _marker.style.height = Mathf.Max(1, b.y - a.y);
        _marker.style.display = DisplayStyle.Flex;
        if (!float.IsNaN(yDot))
        {
            var d = root.WorldToLocal(new Vector2(x, yDot));
            _markerDot.style.left = d.x - 5;
            _markerDot.style.top = d.y - 5;
            _markerDot.style.display = DisplayStyle.Flex;
        }
        else _markerDot.style.display = DisplayStyle.None;
        // 0.7.81 (code review): moved to the front only when something else has come after them (each move counts as a
        // hierarchy change, and the two moved past each other on every hovered frame). The tip's box, which Show puts
        // last right after this, may stay above them.
        var rh = root.hierarchy;
        int rn = rh.childCount, end = rn;
        if (rn > 0) { var last = rh[rn - 1]; if (last != null && last.Pointer == Tip.BoxPtr) end = rn - 1; }
        if (end < 2 || rh[end - 2]?.Pointer != _marker.Pointer || rh[end - 1]?.Pointer != _markerDot.Pointer)
        {
            _marker.BringToFront();
            _markerDot.BringToFront();
        }
        _markerFrame = Beat.Count;
        _markerFor = el.Pointer;
    }

    private static void TickMarker()
    {
        if (_marker == null || Beat.Count - _markerFrame <= 1) return;
        if (Tip.Showing(_markerFor)) return;   // 0.7.81: the mouse is still on the chart (Tip skips still frames)
        if (_marker.style.display.value != DisplayStyle.None) _marker.style.display = DisplayStyle.None;
        if (_markerDot != null && _markerDot.style.display.value != DisplayStyle.None) _markerDot.style.display = DisplayStyle.None;
    }

    // The chart numbers against FM's printed balance: 1, or 1000 when FM's charts count in thousands.
    private static double LineFactor()
    {
        if (!double.IsNaN(_lineFactor)) return _lineFactor;
        // 0.7.86 (review): no overview to read it from (the wage budget card shown without it): 1, as while FM's figures
        // are missing, without a walk of nothing and its log line every 2 s
        if (_block == null || _block.panel == null) return 1;
        if (Time.realtimeSinceStartup < _factorAt) return 1;
        _factorAt = Time.realtimeSinceStartup + 2f;   // not every hovered frame while FM's figures are missing
        double f = 1;
        try
        {
            string txt = null;
            SILineChart bal = null;
            foreach (var e in Walk(_block))
            {
                if (e.name == "OveralValue") txt = TextOf(e);
                if (bal == null && (e.name == "OveralChart" || e.ClassListContains("fm-finance-graph-overal"))) bal = e.TryCast<SILineChart>();
            }
            var (sym, money) = ParseCash(txt);
            if (sym != null) _sym = sym;
            double last = double.NaN;
            var pts = bal?.m_series != null && bal.m_series.Count > 0 ? bal.m_series[0].DataPoints : null;
            if (pts != null) for (int i = pts.Count - 1; i >= 0; i--) if (pts[i].HasValue) { last = pts[i].Value; break; }
            if (!double.IsNaN(money) && !double.IsNaN(last) && Math.Abs(last) > 1e-9) f = Snap(money / last);
            if (_notes++ < 20) Out.Line($"finance: balance printed '{txt}' = {money}, chart's last point {last} -> factor {f}, currency '{_sym}'");
            if (double.IsNaN(money) || double.IsNaN(last)) { _lineFactor = double.NaN; return f; }
        }
        catch (Exception e) { if (_notes++ < 20) Out.Line("finance: factor: " + e.Message); }
        _lineFactor = f;
        return f;
    }

    private static double Snap(double ratio)
    {
        if (double.IsNaN(ratio) || ratio <= 0) return 1;
        double[] c = { 1, 1000, 1e6, 0.001, 100, 0.01 };
        return c.OrderBy(x => Math.Abs(Math.Log(ratio / x))).First();
    }

    // "£59.71M", "£59,711,389", "(£30.35M)", "-£1.2K" -> ("£", value). UK formatting (comma thousands).
    internal static (string Sym, double Value) ParseCash(string s) { var (sym, v, _) = ContractPlan.ParseMoney(s); return (sym, v); }

    internal static string Cash(double v) => MoneyRule.Said(v, _sym);

    // ---- breakdown donuts ----------------------------------------------------------------------------

    private static readonly string[] Periods = { "ThisMonth", "LastMonth", "ThisSeason", "LastSeason" };
    private static readonly string[] PeriodNames = { "This month", "Last month", "This season", "Last season" };
    private static readonly string[] PeriodChips = { "Month", "Last month", "Season", "Last season" };
    private static int _period = 2;
    private static int _periodVersion;

    private static readonly Color[] Palette =
    {
        Plain(0x3CC4F5), Plain(0x4ED67E), Plain(0xFFD60A), Plain(0x8478E0), Plain(0xE07B39), Plain(0x2FB9A8), Plain(0xFF5FAE), Plain(Theme.Raw(0x9DB9DA)),
    };
    private static Color OtherCol => Hex(Olr.ActionEdge);

    private sealed class Item { public string Name = "", Shown = ""; public double V; public Color C; public FinanceRule.Kind K => new(Name, V, Shown); }

    private sealed class PieState
    {
        public string Kind, Caption;
        public VisualElement Host, Canvas;
        public int Period = -1, Version = -1;
        public bool Asked, Built;
        public bool ShowsLoading;      // 0.7.83: what the box shows: loading, for this period
        public int ShownPeriod = -1;
        public float AskedAt;
        public int Want, Got;
        public List<Item> Items = new();
        public readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();
        // 28 Dec: Outlier's table in place of FM's (which knows this month alone), and the period before for its last column
        public VisualElement FmTable, Table, Head; public ScrollView Rows; public string Since = "";
        public FinanceRule.Columns Cols; public float Inside;      // for the width the table has, 0 until it is laid out
        public List<Item> Before = new(); public bool BeforeAsked; public int BeforeWant, BeforeGot;
        public List<FinanceRule.Row> Due; public VisualElement Sheet;      // rows still to be made, and where they gather until all are there
        public int Hot = -1, HotFrame = -10;

        public void TickHot()
        {
            // 0.7.81: kept while the tip still shows for the donut (Tip skips still frames)
            if (Hot >= 0 && Beat.Count - HotFrame > 1 && Canvas != null && !Tip.Showing(Canvas))
            {
                Hot = -1;
                try { Canvas.MarkDirtyRepaint(); } catch { }
            }
        }
    }

    private static readonly Dictionary<string, PieState> Pies = new();
    private static uint _hookVer, _alignVer;
    private static float _hookVerAt, _alignVerAt;

    // 0.7.78 (code sweep 18 Dec): a pie's asks to FM go with it (they were dropped still bound, answering for good)
    private static void ClearPies()
    {
        foreach (var p in Pies.Values) { try { Fm.Release(p.Handles); } catch { } }
        Pies.Clear();
    }

    private static void Pie(string kind, string prop, string slotName, string frameName, string caption, float now, bool placeOnly = false)
    {
        if (!Pies.TryGetValue(kind, out var st) || st.Host == null || st.Host.panel == null)
        {
            var host = Slot(slotName, frameName, kind);
            if (host == null) return;
            if (st != null) Fm.Release(st.Handles);   // 0.7.78: the old pie's asks let go
            st = new PieState { Kind = kind, Caption = caption, Host = host };
            Pies[kind] = st;
            BuildPie(st, loading: true);
            Seat(st, slotName);
        }
        if (placeOnly) return;
        if (st.Period != _period || st.Version != _periodVersion)
        {
            Fm.Release(st.Handles);
            st.Period = _period; st.Version = _periodVersion;
            st.Asked = st.Built = false;
            st.Items = new List<Item>();
            st.Before = new List<Item>(); st.BeforeAsked = false; st.BeforeWant = st.BeforeGot = 0;
            st.Due = null; st.Sheet = null; st.Rows?.Clear();
        }
        if (!st.Asked)
        {
            st.Asked = true;
            st.AskedAt = now;
            Ask(st, prop + Periods[_period]);
            // 0.7.83: the box made a moment ago already shows this period loading (it was made twice in one frame)
            if (!st.ShowsLoading || st.ShownPeriod != _period) BuildPie(st, loading: true);
            return;
        }
        if (st.Built)
        {
            if (st.Due != null) Guarded(st, SomeRows);
            else if (st.Table != null && Headed(st)) Guarded(st, StartTable);      // laid out only now, or at another width
            return;
        }
        if (st.Table != null) Headed(st);
        // the period before in a frame of its own, once this one's list is there
        if (!st.BeforeAsked && st.Want != 0) { st.BeforeAsked = true; if (st.Table != null && Earlier[_period] is { } was) Ask(st, prop + was, before: true); else st.BeforeWant = -1; }
        bool all = st.Want > 0 && st.Got >= st.Want, both = all && st.BeforeAsked && (st.BeforeWant < 0 || st.BeforeWant > 0 && st.BeforeGot >= st.BeforeWant);
        if (both || all && now - st.AskedAt > 1.5f || now - st.AskedAt > 2.5f)
        {
            if (!both) st.Before = new List<Item>();      // half of it would say wrong shares
            st.Built = true;
            Fm.Release(st.Handles);
            BuildPie(st, loading: false);
            Guarded(st, StartTable);
        }
    }

    // The rework's container when it is there; otherwise our own row at the end of FM's frame.
    private static VisualElement Slot(string slotName, string frameName, string kind)
    {
        // 0.7.81: found by name in the game (one query each), not by a walk of the block
        VisualElement slot = null, frame = null;
        try { slot = _block.Q(slotName, (string)null); } catch { }
        if (slot == null) { try { frame = _block.Q(frameName, (string)null); } catch { } }
        string ours = "olr-fin-pie-" + kind;
        if (slot != null)
        {
            // The rework thread boxes the slot and the breakdown tables in rework.uss (22:2x), so inside its
            // slot our donut draws no box of its own (no double outlines).
            for (int i = 0; i < slot.hierarchy.childCount; i++) if (slot.hierarchy[i]?.name == ours) return slot.hierarchy[i];
            var h = new VisualElement { name = ours };
            h.style.flexGrow = 1;
            h.AddToClassList("olr-fin-in-slot");
            slot.Add(h);
            if (_notes++ < 20) Out.Line($"finance: {kind} donut in #{slotName}");
            return h;
        }
        if (frame == null) return null;
        for (int i = 0; i < frame.hierarchy.childCount; i++) if (frame.hierarchy[i]?.name == ours) return frame.hierarchy[i];
        var own = new VisualElement { name = ours };
        own.style.flexShrink = 0;
        own.style.marginTop = 10;
        frame.Add(own);
        if (_notes++ < 20) Out.Line($"finance: {kind} donut appended to #{frameName} (no rework slot)");
        return own;
    }

    private static void Ask(PieState st, string path, bool before = false)
    {
        if (before) { AskBefore(st, path); return; }
        st.Want = st.Got = 0;
        var items = st.Items;
        try
        {
            st.Handles.Add(Fm.Request(_club, path, v =>
            {
                var list = Fm.AsList(v);
                int n = Fm.N(list);
                if (n == 0) { st.Want = -1; return; }
                st.Want = n * 3;
                for (int i = 0; i < n; i++)
                {
                    var it = new Item();
                    items.Add(it);
                    var row = Fm.AsTyped(list[i]);
                    bool a = false, b = false, c = false;
                    st.Handles.Add(Fm.Request(row, "Name", x => { if (a) return; a = true; st.Got++; it.Name = Fm.Text(x?.AsString() ?? ""); }));
                    st.Handles.Add(Fm.Request(row, "PropertyValue", x => { if (b) return; b = true; st.Got++; it.V = Math.Abs(Fm.Num(x) ?? 0); }));
                    st.Handles.Add(Fm.Request(row, "DisplayValue", x => { if (c) return; c = true; st.Got++; it.Shown = Fm.Text(x?.AsString() ?? ""); }));
                }
            }));
        }
        catch (Exception e) { if (_notes++ < 20) Out.Line($"finance: {path}: {e.Message}"); }
    }

    private static void BuildPie(PieState st, bool loading)
    {
        var host = st.Host;
        st.ShowsLoading = loading;
        st.ShownPeriod = _period;
        host.Clear();
        // 21:50 in game: the card gives about 200 px; the 0.7.4 layout (caption, two chip rows, 168 px donut)
        // ran past its bottom and cut legend names. Now: one chip row, 150 px donut, top six + the rest,
        // names wrap instead of being cut.
        host.style.paddingLeft = 10; host.style.paddingRight = 10; host.style.paddingTop = 8; host.style.paddingBottom = 8;
        if (!host.ClassListContains("olr-fin-in-slot"))
        {
            host.style.backgroundColor = Hex(Olr.Well);
            Border(host, 1, Hex(Olr.Rule));
            Radius(host, 6);
        }
        host.style.minHeight = 196;   // chips 26 + gap 6 + donut 150 + padding 16: held while loading too

        var chips = Row(host);
        chips.style.marginLeft = -4;
        chips.style.flexShrink = 0;
        chips.style.alignItems = Align.Center;
        for (int i = 0; i < Periods.Length; i++)
        {
            int pi = i;
            var b = ChipButton(chips, PeriodChips[i], _period == i, () => { if (_period == pi) return; _period = pi; _periodVersion++; _next = 0; }, Keep);
            b.style.flexShrink = 0;
            b.style.paddingLeft = 8; b.style.paddingRight = 8;
        }

        var body = Row(host);
        body.style.marginTop = 6;
        body.style.alignItems = Align.Center;
        body.style.flexGrow = 1;

        var kinds = FinanceRule.Items(st.Items.Select(x => x.K)); double mf = FinanceRule.Rate(kinds);
        var (named, rest, smaller) = FinanceRule.Ring(kinds);
        var items = named.Select(k => new Item { Name = k.Name, Shown = k.Said, V = Math.Abs(k.V) }).ToList();
        if (smaller > 0) items.Add(new Item { Name = FinanceRule.Smaller(smaller), V = rest, C = OtherCol, Shown = double.IsNaN(mf) ? "" : Cash(rest * mf) });
        Sign(kinds);
        for (int i = 0; i < items.Count; i++) if (items[i].C.a == 0) items[i].C = Palette[i % Palette.Length];
        double total = items.Sum(x => x.V);

        const float D = 150;
        if (loading || items.Count == 0 || total <= 0)
        {
            // The same footprint as the finished donut (an empty ring where it will be), so nothing jumps.
            var ring = new VisualElement();
            ring.style.width = D; ring.style.height = D; ring.style.flexShrink = 0;
            body.Add(ring);
            Paint(ring, (p, rect) =>
            {
                var c = rect.center;
                float R = Mathf.Min(rect.width, rect.height) / 2f - 7f;
                Sector(p, c, R * 0.6f, R, -90f, 269.9f, Hex(Olr.Bar));
            }, Keep);
            var msg = Lbl(body, loading ? "Reading FM's breakdown…" : $"Nothing recorded for {PeriodNames[_period].ToLowerInvariant()}.", 12.5f, Muted);
            msg.style.marginLeft = 16;
            msg.style.flexShrink = 1;
            msg.style.whiteSpace = WhiteSpace.Normal;
            if (!loading && _notes++ < 20) Out.Line($"finance: {st.Kind} {Periods[_period]}: {st.Items.Count} rows, none above zero");
            return;
        }
        if (_notes++ < 20) Out.Line($"finance: {st.Kind} {Periods[_period]}: " + string.Join(", ", items.Select(x => $"{x.Name}={x.V}({x.Shown})")));

        var canvas = new VisualElement { name = "olr-fin-donut" };
        canvas.style.width = D; canvas.style.height = D;
        canvas.style.flexShrink = 0;
        body.Add(canvas);
        st.Canvas = canvas;
        var fracs = items.Select(x => (float)(x.V / total)).ToArray();
        var cols = items.Select(x => x.C).ToArray();
        Paint(canvas, (p, rect) =>
        {
            var c = rect.center;
            float R = Mathf.Min(rect.width, rect.height) / 2f - 7f, r0 = R * 0.6f;
            float a = -90f;
            for (int i = 0; i < fracs.Length; i++)
            {
                float sweep = fracs[i] * 360f;
                if (sweep <= 0.05f) continue;
                float gap = fracs.Length > 1 ? Mathf.Min(1.2f, sweep * 0.3f) : 0f;
                bool hot = i == st.Hot;
                var col = Live(cols[i]);
                Sector(p, c, r0, hot ? R + 6f : R, a + gap / 2f, a + sweep - gap / 2f, hot ? col : new Color(col.r, col.g, col.b, st.Hot >= 0 ? 0.55f : 1f));
                a += sweep;
            }
        }, Keep);

        // centre: the total
        var centre = new VisualElement();
        centre.style.position = Position.Absolute;
        centre.style.left = 0; centre.style.top = 0; centre.style.right = 0; centre.style.bottom = 0;
        centre.style.alignItems = Align.Center;
        centre.style.justifyContent = Justify.Center;
        centre.pickingMode = PickingMode.Ignore;
        canvas.Add(centre);
        if (!double.IsNaN(mf)) Lbl(centre, Cash(total * mf), 14, Text, true).pickingMode = PickingMode.Ignore;
        Lbl(centre, PeriodNames[_period], 11, Muted).pickingMode = PickingMode.Ignore;

        Tip.Add(canvas, (lp, rect) =>
        {
            var c = rect.center;
            float R = Mathf.Min(rect.width, rect.height) / 2f - 7f, r0 = R * 0.6f;
            var d = lp - c;
            float dist = d.magnitude;
            if (dist < r0 - 2 || dist > R + 8) return null;
            float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg + 90f;
            ang = ((ang % 360f) + 360f) % 360f;
            float acc2 = 0; int idx = -1;
            for (int i = 0; i < fracs.Length; i++) { acc2 += fracs[i] * 360f; if (ang <= acc2) { idx = i; break; } }
            if (idx < 0) return null;
            if (st.Hot != idx) { st.Hot = idx; canvas.MarkDirtyRepaint(); }
            st.HotFrame = Beat.Count;
            var it = items[idx];
            var info = new Tip.Info { Title = it.Name, Accent = Live(it.C) };
            string amount = !string.IsNullOrEmpty(it.Shown) ? it.Shown : double.IsNaN(mf) ? "-" : Cash(it.V * mf);
            info.Row("Amount", amount, Live(it.C));
            info.Row("Share", $"{fracs[idx] * 100f:0.0}%");
            if (!double.IsNaN(mf)) info.Row("Of total", Cash(total * mf));
            info.Note = $"{(st.Kind == "income" ? "Income" : "Expenditure")}, {PeriodNames[_period].ToLowerInvariant()}";
            return info;
        });

        // legend: colour, item, share (the amount is in the tip)
        var legend = new VisualElement();
        legend.style.flexGrow = 1;
        legend.style.marginLeft = 12;
        legend.style.flexShrink = 1;
        legend.style.minWidth = 0;
        body.Add(legend);
        for (int i = 0; i < items.Count; i++)
        {
            var r = Row(legend);
            r.style.alignItems = Align.Center;
            r.style.minHeight = 19;
            r.style.paddingTop = 1; r.style.paddingBottom = 1;
            var sw = new VisualElement();
            sw.style.width = 9; sw.style.height = 9; sw.style.marginRight = 8; sw.style.flexShrink = 0;
            sw.style.backgroundColor = items[i].C;
            Radius(sw, 2);
            r.Add(sw);
            var nm = Lbl(r, items[i].Name, 11.5f, Soft);
            nm.style.flexGrow = 1; nm.style.flexShrink = 1; nm.style.flexBasis = 0;
            nm.style.whiteSpace = WhiteSpace.Normal;   // The owner 14:57: never cut a name; wrap it
            var pc = Lbl(r, $"{fracs[i] * 100f:0}%", 11.5f, items[i].C, true);
            pc.style.width = 34; pc.style.flexShrink = 0;
            pc.style.unityTextAlign = TextAnchor.MiddleRight;
        }
    }

    // The currency of FM's own texts
    private static void Sign(List<FinanceRule.Kind> kinds) { foreach (var k in kinds) if (ContractPlan.ParseMoney(k.Said).Sym is { } sym) { _sym = sym; return; } }

    // ---- the table beside the ring -----------------------------------------------------------------------------------

    private static readonly string[] Earlier = { "LastMonth", null, "LastSeason", null };      // FM has no period before last month or last season

    private static void AskBefore(PieState st, string path)
    {
        var items = st.Before;
        try
        {
            st.Handles.Add(Fm.Request(_club, path, v =>
            {
                if (st.BeforeWant != 0) return;
                var list = Fm.AsList(v);
                int n = Fm.N(list);
                if (n == 0) { st.BeforeWant = -1; return; }
                st.BeforeWant = n * 2;
                for (int i = 0; i < n; i++)
                {
                    var it = new Item(); items.Add(it);
                    var row = Fm.AsTyped(list[i]);
                    bool a = false, b = false;
                    st.Handles.Add(Fm.Request(row, "Name", x => { if (a) return; a = true; st.BeforeGot++; it.Name = Fm.Text(x?.AsString() ?? ""); }));
                    st.Handles.Add(Fm.Request(row, "PropertyValue", x => { if (b) return; b = true; st.BeforeGot++; it.V = Math.Abs(Fm.Num(x) ?? 0); }));
                }
            }));
        }
        catch (Exception e) { st.BeforeWant = -1; if (_notes++ < 20) Out.Line($"finance: {path}: {e.Message}"); }
    }

    // Outlier's table goes in where FM's stands, in the box the skin draws round FM's. Only where the skin has made the row for the two
    private static void Seat(PieState st, string slotName)
    {
        try
        {
            string name = st.Kind == "income" ? "IncomeTable" : "ExpendituresTable";
            var fm = _block.Q(name, (string)null); var row = fm?.hierarchy.parent;
            if (row == null || row.name != slotName.Replace("Pie", "Split")) { if (_notes++ < 20) Out.Line($"finance: #{name} not beside its ring: FM's table stays"); return; }
            string ours = "olr-fin-table-" + st.Kind;
            for (int i = row.hierarchy.childCount - 1; i >= 0; i--) if (row.hierarchy[i]?.name == ours) row.hierarchy[i].RemoveFromHierarchy();
            var box = new VisualElement { name = ours };
            box.AddToClassList("olr-fin-table");
            var s = box.style; s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minWidth = 0; s.minHeight = 0; s.overflow = Overflow.Hidden;
            var head = Row(box); head.style.height = 24; head.style.flexShrink = 0; head.style.alignItems = Align.Center; head.style.marginRight = Gutter;
            head.style.borderBottomWidth = 1; head.style.borderBottomColor = Hex(Olr.Rule);
            Tip.Add(head, (at, r) => st.Since == "" || at.x < r.xMax - st.Cols.Change ? null : new Tip.Info { Title = "Change", Accent = Hex(Olr.Accent), Note = "How much more or less of the whole it is than " + st.Since });
            st.Head = head;
            var sv = new ScrollView(ScrollViewMode.Vertical);
            sv.style.flexGrow = 1; sv.style.flexShrink = 1; sv.style.flexBasis = 0; sv.style.minHeight = 0;
            SlimScroll(sv);
            box.Add(sv);
            row.hierarchy.Insert(row.hierarchy.IndexOf(fm) + 1, box);
            st.FmTable = fm; st.Table = box; st.Rows = sv;
            fm.style.display = DisplayStyle.None;
        }
        catch (Exception e) { FmTableBack(st); if (_notes++ < 20) Out.Line($"finance: {st.Kind} table: {e.Message}; FM's stays"); }
    }

    private static void FmTableBack(PieState st)
    {
        try { if (st.FmTable != null) st.FmTable.style.display = StyleKeyword.Null; } catch { }
        try { if (st.Table != null) st.Table.style.display = DisplayStyle.None; } catch { }
    }

    private static Color Mute => Hex(Olr.Mute);

    private static Label TableCell(VisualElement row, float w, string text, float size, Color col, float pad, bool bold = false)
    {
        var l = Lbl(row, text, size, col, bold);
        l.style.whiteSpace = WhiteSpace.NoWrap; l.style.unityTextAlign = TextAnchor.MiddleLeft; l.style.paddingLeft = pad;
        l.style.width = w; l.style.flexShrink = 0;
        return l;
    }

    // A fault of ours: FM's table comes back
    private static void Guarded(PieState st, Action<PieState> part)
    {
        try { part(st); }
        catch (Exception e) { st.Due = null; st.Sheet = null; FmTableBack(st); if (_notes++ < 20) Out.Line($"finance: {st.Kind} table: {e.Message}; FM's is back"); }
    }

    // The headings, for the width the table has. True: it is another one than before, so rows made for that one have to be made again
    private static bool Headed(PieState st, bool again = false)
    {
        float inside = st.Table.contentRect.width;
        if (!(inside > 1)) return false;      // not laid out yet, or not shown
        bool other = Math.Abs(inside - st.Inside) > 1;
        if (!other && !again) return false;
        st.Inside = inside;
        var c = st.Cols = FinanceRule.Lay(inside);
        st.Head.Clear();
        if (!c.Stacked) TableCell(st.Head, c.Name, st.Kind == "income" ? "Breakdown" : "Item", 12, Mute, c.Pad, true);
        TableCell(st.Head, c.Total, "Total", 12, Mute, c.Pad, true);
        TableCell(st.Head, c.Share, "Share", 12, Mute, c.Pad, true);
        if (st.Since != "" || !st.Built) TableCell(st.Head, c.Change, "Change", 12, Mute, c.Pad, true);
        return other;
    }

    private static void StartTable(PieState st)
    {
        if (st.Table == null) return;
        var now = FinanceRule.Items(st.Items.Select(x => x.K));
        // no answer at all: FM's own table, where it is of the period chosen
        if (now.Count == 0 && _period == 0) { FmTableBack(st); return; }
        st.FmTable.style.display = DisplayStyle.None; st.Table.style.display = DisplayStyle.Flex;
        var before = st.Before.Count == 0 ? null : FinanceRule.Items(st.Before.Select(x => x.K));
        var rows = FinanceRule.Table(now, before, _sym);
        bool since = rows.Any(r => !double.IsNaN(r.Change));
        st.Since = since ? PeriodNames[_period == 0 ? 1 : 3].ToLowerInvariant() : "";
        Headed(st, again: true);
        st.Due = rows; st.Sheet = new VisualElement();
        if (_notes++ < 30) Out.Line($"finance: {st.Kind} table {Periods[_period]}: {rows.Count} rows; " + string.Join(", ", rows.OrderByDescending(r => r.Share).Take(4).Select(r => $"{r.Name} {r.Total} {FinanceRule.Percent(r.Share)} {FinanceRule.Percent(r.Change)}")) + (since ? "" : "; no period before"));
    }

    // Six rows a frame, about a millisecond, off the page; all of them go on it together
    private static void SomeRows(PieState st)
    {
        if (st.Inside <= 1) { if (!Headed(st)) return; }      // its width first
        for (int end = Math.Min(st.Due.Count, st.Sheet.childCount + 6); st.Sheet.childCount < end;) TableLine(st.Sheet, st.Sheet.childCount, st.Due[st.Sheet.childCount], st.Cols, st.Since != "");
        if (st.Sheet.childCount < st.Due.Count) return;
        st.Rows.Clear(); st.Rows.scrollOffset = Vector2.zero;
        st.Rows.Add(st.Sheet);
        st.Due = null; st.Sheet = null;
    }

    private static void TableLine(VisualElement sheet, int i, FinanceRule.Row r, FinanceRule.Columns c, bool since)
    {
        VisualElement line;
        if (c.Stacked)
        {
            var both = new VisualElement();
            both.style.height = c.High; both.style.flexShrink = 0; both.style.justifyContent = Justify.Center;
            if (i % 2 == 1) both.style.backgroundColor = Hex(Olr.Tile);
            sheet.Add(both);
            TableCell(both, c.Name, r.Name, FinanceRule.Fit(r.Name, c.Name - c.Pad, c.NameSize), Text, c.Pad);
            line = Row(both);
        }
        else
        {
            line = Row(sheet);
            line.style.height = c.High; line.style.flexShrink = 0;
            if (i % 2 == 1) line.style.backgroundColor = Hex(Olr.Tile);
            TableCell(line, c.Name, r.Name, FinanceRule.Fit(r.Name, c.Name - c.Pad, c.NameSize), Text, c.Pad);
        }
        line.style.alignItems = Align.Center;
        var ink = c.Stacked ? Hex(Olr.Second) : Text;
        string total = c.Stacked ? r.Short : r.Total, share = FinanceRule.Percent(r.Share), change = FinanceRule.Percent(r.Change);
        TableCell(line, c.Total, total, FinanceRule.Fit(total, c.Total - c.Pad, c.Size), ink, c.Pad);
        TableCell(line, c.Share, share, FinanceRule.Fit(share, c.Share - c.Pad, c.Size), ink, c.Pad);
        if (!since) return;
        int way = FinanceRule.Way(r.Change);
        var arrow = new VisualElement { pickingMode = PickingMode.Ignore };
        arrow.style.width = c.Arrow; arrow.style.height = 14; arrow.style.flexShrink = 0;
        line.Add(arrow);
        if (way != 0) Paint(arrow, (p, box) =>
        {
            float x = 7, y = box.height / 2;
            p.strokeColor = way > 0 ? Hex(Olr.Good) : Hex(Olr.Bad); p.lineWidth = 1.6f; p.BeginPath();
            p.MoveTo(new Vector2(x - 4, y + 2 * way)); p.LineTo(new Vector2(x, y - 2 * way)); p.LineTo(new Vector2(x + 4, y + 2 * way)); p.Stroke();
        }, Keep);
        TableCell(line, c.Change - c.Arrow, change, FinanceRule.Fit(change, c.Change - c.Arrow - 2, c.Size), ink, 2);
    }

    private static void Sector(Painter2D p, Vector2 c, float r0, float r1, float a0, float a1, Color col)
    {
        p.fillColor = col;
        p.BeginPath();
        p.Arc(c, r1, Angle.Degrees(a0), Angle.Degrees(a1));
        p.Arc(c, r0, Angle.Degrees(a1), Angle.Degrees(a0), ArcDirection.CounterClockwise);
        p.ClosePath();
        p.Fill();
    }

    // ---- helpers -------------------------------------------------------------------------------------

    // 0.7.81: FM's line charts in the block, from one query in the game (FM gives each its "silinechart" class, which the
    // skin's own rules for these charts rely on) instead of a walk of every element of the block with a cast each: the
    // 0.7.80 run's Finances screen opened in a 13.8 ms frame (four walks), and the charts were lined up by a walk every
    // 0.5 s while anything on screen moved. A block whose query finds no chart is walked as before.
    private static bool _chartClassNoted;
    private static int _chartWalkNotes;

    private static List<(VisualElement El, SILineChart Lc)> LineCharts()
    {
        var list = new List<(VisualElement El, SILineChart Lc)>();
        try
        {
            var q = UQueryExtensions.Query(_block).Class("silinechart").ToList();
            int n = q?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                var e = q[i];
                if (e == null) continue;
                SILineChart lc = null;
                try { lc = e.TryCast<SILineChart>(); } catch { }
                if (lc != null) list.Add((e, lc));
            }
        }
        catch { list.Clear(); }
        if (list.Count > 0)
        {
            if (!_chartClassNoted) { _chartClassNoted = true; Out.Line($"finance: {list.Count} line charts found by FM's class"); }
            return list;
        }
        if (_chartWalkNotes++ < 2) Out.Line("finance: no line chart by FM's class; the block is walked");
        foreach (var e in Walk(_block))
        {
            SILineChart lc = null;
            try { lc = e.TryCast<SILineChart>(); } catch { }
            if (lc != null) list.Add((e, lc));
        }
        return list;
    }

    internal static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 40) yield break;
        yield return e;
        int n = e.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = e.hierarchy[i];
            if (c == null || (c.name != null && c.name.StartsWith("olr-fin-pie"))) continue;
            foreach (var d in Walk(c, depth + 1)) yield return d;
        }
    }

    private static string TextOf(VisualElement e)
    {
        var t = e?.TryCast<TextElement>();
        return t == null ? null : Fm.Text(t.text ?? "");
    }
}
