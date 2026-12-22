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

// Squad > Loans (Nathan 13 Dec 22:50: "Loans doesn't serve a purpose - rework it with a data focus using
// outlier"). The question it answers: which loans are working?
//
// Every loanee is read from FM's own loan report (LoanReport.*: agreed and actual playing time,
// appearances, goals, assists, average rating, happiness, loan club and its division) and gets a status:
//   On track   actual playing time at or above what was agreed
//   Behind     one step below the agreement
//   At risk    two or more steps below, or not playing at all
// plus flags: low rating (under 6.60 with 3+ games), falling form (last five 0.25+ below their loan
// average), unhappy.
// #OlrLoanSummary (above the list): counts by status, average rating, games and goal involvements, and
// who needs attention. #OlrLoanChart (in the selected player's report): their status and why, agreed vs
// actual playing time on FM's ladder, loan rating vs last five (trend), and their rating's percentile among
// players with 5+ games in the loan club's division (coloured by percentile, Scale).
internal static class Loans
{
    private sealed class P
    {
        public TypedValue Src;
        public string Name = "", Raw = "", Agreed = "", Actual = "", Happy = "", Club = "", Div = "";
        public float Apps = float.NaN, Goals = float.NaN, Assists = float.NaN, Rating = float.NaN, Last5 = float.NaN, Age = float.NaN;
        // 0.7.81: each rung read once per text (Status is asked for every row on every look)
        private string _agreedFor, _actualFor;
        private int _agreedLv, _actualLv;
        public int AgreedLv { get { if (!ReferenceEquals(_agreedFor, Agreed)) { _agreedFor = Agreed; _agreedLv = Level(Agreed); } return _agreedLv; } }
        public int ActualLv { get { if (!ReferenceEquals(_actualFor, Actual)) { _actualFor = Actual; _actualLv = Level(Actual); } return _actualLv; } }
        public string Status
        {
            get
            {
                if (!float.IsNaN(Apps) && Apps <= 0) return "Not playing";
                int a = AgreedLv, b = ActualLv;
                if (a <= 0 || b <= 0) return "Unknown";
                return b >= a ? "On track" : a - b == 1 ? "Behind" : "At risk";
            }
        }
        public List<string> Flags
        {
            get
            {
                var f = new List<string>();
                if (!float.IsNaN(Rating) && Rating > 0 && Rating < 6.6f && Apps >= 3) f.Add("Low rating");
                if (!float.IsNaN(Last5) && !float.IsNaN(Rating) && Last5 > 0 && Rating > 0 && Last5 < Rating - 0.25f) f.Add("Falling form");
                var h = Happy.ToLowerInvariant();
                if (h.Contains("unhappy") || h.Contains("very poor") || h.Contains("poor") || h.Contains("frustrat")) f.Add("Unhappy");
                return f;
            }
        }
    }

    private sealed class Div
    {
        public string Name;
        public readonly List<(float Rating, float Apps)> Players = new();
        public int Teams = -1, TeamsDone, Want, Got;
        public float Started, Last;
        public bool Done;
        public int Queued;   // 0.7.78: players waiting in ToAsk (the read is not done while any wait)
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    }

    // 0.7.78 (code sweep 18 Dec): a division's players are asked for from Tick, within 1.5 ms a frame (at least one).
    // They were all asked inside FM's answer, up to 30 teams x 45 players x 6 asks: 8,100 asks in one frame.
    private static readonly Queue<(Div D, TypedValue X)> ToAsk = new();
    private const double AskMs = 1.5;
    private const int MaxLoanees = 200;
    // 0.7.81 (0.7.80 run: opening Loans took a 20.7 ms frame, 40 loanees x 28 asks at once): the loanees' own asks go
    // out from Tick too, a row at a time within the same 1.5 ms a frame (at least one row a frame).
    private static readonly Queue<(TypedValue Row, P Player)> RowAsk = new();

    private static void AskRows(long until)
    {
        bool first = true;
        while (RowAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var (row, p) = RowAsk.Dequeue();
            try { Ask(row, p); } catch (Exception e) { if (_askFailNotes++ < 2) Out.Line("loans: a loanee's asks failed: " + e.Message); }   // 0.7.81 (code review)
        }
        if (RowAsk.Count == 0) { _askedAt = Time.realtimeSinceStartup; _next = 0; }   // the 3 s wait counts from the last row's asks
    }

    private static void AskSome(long until)
    {
        bool first = true;
        while (ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until))
        {
            first = false;
            var (dd, x) = ToAsk.Dequeue();
            dd.Queued--;
            if (dd.Done || !Divs.TryGetValue(dd.Name, out var cur) || cur != dd) continue;   // that read is over or dropped
            AskPlayer(dd, x);
        }
    }

    // The screen left, or another save loaded: unfinished division reads stop (their asks let go) and start afresh
    // next time, and so do finished ones over 10 min old (read again on the next visit, never while one is on screen);
    // with a new save, every one goes (they are another save's).
    private static void DropDivs(bool all)
    {
        float now = Time.realtimeSinceStartup;
        foreach (var dv in Divs.Values.ToList())
        {
            if (!all && dv.Done && now - dv.Started <= 600f) continue;
            Fm.Release(dv.Handles);
            Divs.Remove(dv.Name);
        }
        ToAsk.Clear();
    }

    public static void NewSave()
    {
        RowAsk.Clear();
        DropDivs(true);
        _next = 0;
    }

    private static VisualElement _sum, _chart;
    private static StreamedListView _table;
    private static IntPtr _src;
    private static int _count = -1;
    private static readonly List<P> Rows = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> SelHandles = new();
    private static readonly Dictionary<string, Div> Divs = new();
    private static float _askedAt, _next, _selAt;
    private static string _sumSig, _chartSig, _sel = "";
    // 0.7.81: answers that came in (the summary's texts are made again only after one), and the selected player FM's
    // panel shows (the name is asked again only when it is another player; it was asked every 0.6 s)
    private static int _gotVer, _sumVer = -1;
    private static readonly Still _still = new();   // 0.10.15
    private static bool _making;
    private static Il2CppSystem.Object _selObj;
    private static int _notes, _askFailNotes;
    private static readonly List<object> Keep = new();
    private const float MinPeerApps = 5f;

    public static void SummarySlot(VisualElement e) { if (_sum == null || _sum.Pointer != e.Pointer) { _sum = e; _sumSig = null; _next = 0; Note("summary slot found"); } }
    public static void ChartSlot(VisualElement e) { if (_chart == null || _chart.Pointer != e.Pointer) { _chart = e; _chartSig = null; _next = 0; Note("player slot found"); } }

    private static void Note(string s) { if (_notes++ < 16) Out.Line("loans: " + s); }

    // FM's playing-time ladder, highest first (TopRung = Star Player).
    // 0.7.81: "Regular Starter" contains "star" and was read as Star Player: a regular starter playing as an important
    // player showed Behind, and a star playing as a regular starter On track. FM 27 writes the goalkeepers' rungs with a
    // hyphen ("First-Choice Goalkeeper": four loans showed Unknown in the 0.7.80 run). Now the status is read as whole
    // words (tags dropped; hyphens, dashes and anything else not a letter are spaces), and every rung has its place, in
    // the order FM lists them: Star, Important, Regular Starter, Squad Player, Impact Sub, Fringe Player, Breakthrough
    // Prospect, Future Prospect / Youngster, Not Needed. The goalkeepers' rungs sit beside them: first choice = regular
    // starter, cup = squad player, a domestic or continental cup keeper = impact sub, back-up = fringe, emergency back-up
    // one below it. Rungs that share a word with a higher one are checked first (B Team Regular, Emergency Back-Up,
    // Domestic Cup Goalkeeper, Breakthrough Prospect).
    internal const int TopRung = 9;

    internal static int Level(string s)
    {
        if (string.IsNullOrEmpty(s)) return 0;
        var sb = new System.Text.StringBuilder(s.Length + 2);
        sb.Append(' ');
        bool tag = false, space = true;
        foreach (char ch0 in s)
        {
            if (ch0 == '<') { tag = true; continue; }
            if (tag) { if (ch0 == '>') tag = false; continue; }
            if (char.IsLetter(ch0)) { sb.Append(char.ToLowerInvariant(ch0)); space = false; }
            else if (!space) { sb.Append(' '); space = true; }
        }
        if (!space) sb.Append(' ');
        string w = sb.ToString();
        bool Has(string x) => w.Contains(x, StringComparison.Ordinal);
        if (Has(" star ") || Has(" key player ")) return 9;
        if (Has(" important ")) return 8;
        if (Has(" team regular ") && !Has(" first team ")) return 2;   // B Team / Reserve / U21 Team Regular
        if (Has(" first choice ") || Has(" regular ") || Has(" first team ")) return 7;
        if (Has(" domestic cup ") || Has(" continental cup ")) return 5;
        if (Has(" cup ") || Has(" squad ") || Has(" rotation ")) return 6;
        if (Has(" impact ")) return 5;
        if (Has(" emergency ")) return 3;
        if (Has(" fringe ") || Has(" backup ") || Has(" back up ")) return 4;
        if (Has(" breakthrough ")) return 3;
        if (Has(" future ") || Has(" youngster ") || Has(" prospect ") || Has(" young ")) return 2;
        if (Has(" not needed ") || Has(" surplus ")) return 1;
        return 0;
    }

    private static Color StatusCol(string st) => st switch
    {
        "On track" => Hex(Scale.Good),
        "Behind" => Hex(Scale.Mid),
        "At risk" => Hex(Scale.SlightlyLow),
        "Not playing" => Hex(Scale.Low),
        _ => Muted,
    };

    public static void Tick(float now)
    {
        if (RowAsk.Count > 0 || ToAsk.Count > 0)
        {
            long until = System.Diagnostics.Stopwatch.GetTimestamp() + (long)(System.Diagnostics.Stopwatch.Frequency * AskMs / 1000.0);
            if (RowAsk.Count > 0) AskRows(until);
            if (ToAsk.Count > 0) AskSome(until);
        }
        if (now < _next) return;
        _next = now + (_making ? 0.03f : 0.4f);   // 0.10.15: often until the figures are there
        if (_sum != null && _sum.panel == null) _sum = null;
        if (_chart != null && _chart.panel == null) _chart = null;
        if (_sum == null && _chart == null) { if (_count != -1) { Fm.Release(Handles); Fm.Release(SelHandles); Rows.Clear(); RowAsk.Clear(); _selObj = null; _count = -1; _table = null; DropDivs(false); } return; }
        try { Run(now); } catch (Exception e) { Note(e.Message); }
    }

    private static void Run(float now)
    {
        var anchor = _sum ?? _chart;
        if (_table == null || _table.panel == null)
        {
            _table = Slots.TableNear(anchor, "PlayersTable") ?? Slots.TableNear(anchor);
            if (_table == null) return;
            _src = IntPtr.Zero; _count = -1;
        }
        Il2CppSystem.Collections.IList src = null;
        try { src = _table.SourceData; } catch { }
        int n = Fm.N(src);
        IntPtr ptr = src == null ? IntPtr.Zero : src.Pointer;
        if (ptr != _src || n != _count)
        {
            _src = ptr; _count = n; _sumSig = null; _chartSig = null;
            Fm.Release(Handles);
            Rows.Clear();
            RowAsk.Clear();
            // 0.7.84 (0.7.83 run: 55 loanees, the first 40 read; the summary said "40 PLAYERS" and the 15 others could not
            // be checked): every loanee, their asks a row at a time within 1.5 ms a frame (AskRows); a list longer than
            // MaxLoanees (no club has one) is read to that many and the caption says so
            for (int i = 0; i < Math.Min(n, MaxLoanees); i++)
            {
                var row = Fm.AsTyped(src[i]);
                if (row == null) continue;
                var p = new P { Src = row };
                Rows.Add(p);
                RowAsk.Enqueue((row, p));   // asked from Tick (AskRows)
            }
            _askedAt = Rows.Count == 0 ? now : float.PositiveInfinity;
            _gotVer++; _still.Clear(); _making = true;
            Note($"reading {Rows.Count} loanees");
            return;
        }
        bool ready = RowAsk.Count == 0 && (_still.Look(_gotVer, now) && Rows.All(p => p.Name != "") || Rows.All(p => p.Name != "" && !float.IsNaN(p.Apps) && p.Agreed != "") || now - _askedAt > 3f);
        _making = !ready;
        if (!ready) return;
        if (_sum != null) Summary(now);
        if (_chart != null) Chart(now);
    }

    private static void Ask(TypedValue row, P p)
    {
        Fm.Request(row, "Name", v => { try { p.Raw = v?.AsString() ?? ""; p.Name = Fm.Text(p.Raw); _gotVer++; } catch { } }).Also(Handles);
        Slots.Text(Handles, row, new[] { "LoanReport.AgreedPlayingTime.DisplayValue", "LoanReport.AgreedPlayingTime", "LoanContract.AgreedPlayingTime.DisplayValue", "LoanContract.AgreedPlayingTime" }, (t, _) => { p.Agreed = t; _gotVer++; });
        Slots.Text(Handles, row, new[] { "LoanReport.ActualPlayingTime.DisplayValue", "LoanReport.ActualPlayingTime", "PlayingTime.DisplayValue", "PlayingTime" }, (t, _) => { p.Actual = t; _gotVer++; });
        Slots.Text(Handles, row, new[] { "LoanReport.LoanHappiness.DisplayValue", "LoanReport.LoanHappiness.Name", "LoanReport.LoanHappiness", "LoanReport.LoanHappiness.HappinessString", "HappinessString", "Happiness.DisplayValue" }, (t, _) => { p.Happy = t; _gotVer++; });
        Slots.Text(Handles, row, new[] { "LoanReport.LoanClub.Name" }, (t, _) => { p.Club = t; _gotVer++; });
        Slots.Text(Handles, row, new[] { "LoanReport.LoanClub.Division.Name" }, (t, _) => { p.Div = t; _gotVer++; });
        Lead(row, new[] { "LoanReport.LoanAppearances" }, v => p.Apps = v);
        Lead(row, new[] { "LoanReport.LoanGoals" }, v => p.Goals = v);
        Lead(row, new[] { "LoanReport.LoanAssists" }, v => p.Assists = v);
        Lead(row, new[] { "LoanReport.LoanAverageRating" }, v => p.Rating = v);
        Lead(row, new[] { "LastFiveMatchesForm.LastFiveMatchesRating", "LastFiveMatchesForm.LastFiveMatchesRating.Value", "LastFiveMatchesForm.LastFiveMatchesRating.DisplayValue", "LastFiveMatchesForm.LastFiveMatchesRating.Rating", "LastFiveMatchesForm.AverageRating", "LastFiveClubMatchesForm.LastFiveMatchesRating" }, v => p.Last5 = v);
        Lead(row, new[] { "Age" }, v => p.Age = v);
    }

    // A number, or the number a text starts with ("12 (3)" -> 12, "6.85" -> 6.85).
    private static void Lead(TypedValue row, string[] paths, Action<float> sink)
    {
        bool done = false;
        foreach (var path in paths)
        {
            Fm.Request(row, path, v =>
            {
                if (done || v == null) return;
                var x = Fm.Num(v);
                float f = float.NaN;
                if (x != null && !double.IsNaN(x.Value)) f = (float)x.Value;
                else
                {
                    string s = null;
                    try { s = Fm.Text(v.AsString() ?? ""); } catch { }
                    if (!string.IsNullOrEmpty(s))
                    {
                        int k = 0;
                        while (k < s.Length && (char.IsDigit(s[k]) || s[k] == '.' || s[k] == ',')) k++;
                        if (k > 0 && float.TryParse(s.Substring(0, k).Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var g)) f = g;
                        else if (s == "-") f = 0;
                    }
                }
                if (float.IsNaN(f)) return;
                done = true;
                sink(f);
                _gotVer++;
                _next = 0;
            }).Also(Handles);
        }
    }

    // ---- summary strip -------------------------------------------------------------------------------

    private static void Summary(float now)
    {
        // 0.7.81: its texts (40 rows' worth, every 0.4 s) are made again only once an answer came in
        if (_sumSig != null && _sumVer == _gotVer) return;
        _sumVer = _gotVer;
        var ps = Rows.Where(p => p.Name != "").ToList();
        string sig = string.Join("|", ps.Select(p => $"{p.Name}{p.Status}{p.Apps}{p.Rating}{string.Join(",", p.Flags)}"));
        if (sig == _sumSig) return;
        _sumSig = sig;
        var slot = _sum;
        slot.Clear();
        slot.style.flexShrink = 0;
        slot.style.marginTop = 2; slot.style.marginBottom = 8;
        if (ps.Count == 0) return;
        var box = Slots.Box(slot);
        Tip.Font(_table ?? slot, box);

        // 23:27 (Nathan 23:12 "still some empty space"): the strip used only the left ~55% of the box.
        // Now three columns share the full width: status counts over a status-share bar | the squad's loan
        // output | who needs attention, as wrapping tags.
        var row = Row(box);
        row.style.alignItems = Align.Stretch;
        VisualElement Col(float grow)
        {
            var c = new VisualElement();
            c.style.flexGrow = grow; c.style.flexBasis = 0; c.style.minWidth = 0;
            c.style.flexDirection = FlexDirection.Column; c.style.justifyContent = Justify.Center;
            c.pickingMode = PickingMode.Ignore;
            row.Add(c);
            return c;
        }
        void Divider()
        {
            var d = new VisualElement();
            d.style.width = 1; d.style.backgroundColor = Line; d.style.marginLeft = 18; d.style.marginRight = 18;
            row.Add(d);
        }
        Label Caption(VisualElement parent, string t)
        {
            var l = Lbl(parent, t, 10.5f, Muted, true);
            l.style.letterSpacing = 1.2f; l.style.marginBottom = 4;
            return l;
        }

        var statuses = new[] { "On track", "Behind", "At risk", "Not playing", "Unknown" };
        var colA = Col(1.25f);
        Caption(colA, _count > ps.Count ? $"LOANS AT A GLANCE · {ps.Count} OF {_count} PLAYERS" : $"LOANS AT A GLANCE · {ps.Count} PLAYERS");
        var counts = Row(colA);
        counts.style.alignItems = Align.Center; counts.style.flexWrap = Wrap.Wrap;
        foreach (var st in statuses)
        {
            var who = ps.Where(p => p.Status == st).ToList();
            if (st == "Unknown" && who.Count == 0) continue;
            var chip = Stat(counts, who.Count.ToString(CultureInfo.InvariantCulture), st, StatusCol(st), who.Count == 0);
            var list = who;
            var stName = st;
            Tip.Add(chip, (_, __) =>
            {
                var i = new Tip.Info { Title = stName, Accent = StatusCol(stName) };
                if (list.Count == 0) i.Row("Players", "none");
                foreach (var p in list) i.Row(p.Name, $"{Short(p.Actual)} (agreed {Short(p.Agreed)})");
                i.Note = "Actual playing time at the loan club against what was agreed.";
                return i;
            });
        }
        var share = Row(colA);
        share.style.height = 6; share.style.marginTop = 6; share.style.marginRight = 4;
        KeyFindings.Radius(share, 3);
        share.style.overflow = Overflow.Hidden;
        share.style.backgroundColor = Track;
        foreach (var st in statuses)
        {
            int n = ps.Count(p => p.Status == st);
            if (n == 0) continue;
            var seg = new VisualElement();
            seg.style.flexGrow = n; seg.style.flexBasis = 0; seg.style.marginRight = 1;
            seg.style.backgroundColor = StatusCol(st);
            seg.pickingMode = PickingMode.Ignore;
            share.Add(seg);
        }

        Divider();
        var colB = Col(0.95f);
        Caption(colB, "OUT ON LOAN · THIS SEASON");
        var figs = Row(colB);
        figs.style.alignItems = Align.Center; figs.style.justifyContent = Justify.FlexStart; figs.style.flexWrap = Wrap.Wrap;   // 0.7.30: figures ran together when squeezed (A1214-D04)
        var rated = ps.Where(p => p.Apps > 0 && p.Rating > 0).ToList();
        float apps = ps.Sum(p => float.IsNaN(p.Apps) ? 0 : p.Apps);
        float avg = rated.Count > 0 ? rated.Sum(p => p.Rating * p.Apps) / Mathf.Max(1, rated.Sum(p => p.Apps)) : float.NaN;
        float ga = ps.Sum(p => (float.IsNaN(p.Goals) ? 0 : p.Goals) + (float.IsNaN(p.Assists) ? 0 : p.Assists));
        int playing = ps.Count(p => p.Apps > 0);
        Stat(figs, float.IsNaN(avg) ? "-" : avg.ToString("0.00", CultureInfo.InvariantCulture), "avg rating", Text, false);
        Stat(figs, apps.ToString("0", CultureInfo.InvariantCulture), "games", Text, false);
        Stat(figs, ga.ToString("0", CultureInfo.InvariantCulture), "goals + assists", Text, false);
        Stat(figs, $"{playing}/{ps.Count}", "have played", Text, false);

        Divider();
        var attention = ps.Where(p => p.Status is "At risk" or "Not playing" or "Behind" || p.Flags.Count > 0)
            .OrderByDescending(p => p.Status == "Not playing" ? 3 : p.Status == "At risk" ? 2 : p.Status == "Behind" ? 1 : 0).ToList();
        var colC = Col(1.8f);
        if (attention.Count == 0)
        {
            Caption(colC, "NEEDS ATTENTION");
            Lbl(colC, "Every loan is on track.", 13, Hex(Scale.Good));
        }
        else
        {
            Caption(colC, $"NEEDS ATTENTION · {attention.Count}");
            var line = Row(colC);
            line.style.alignItems = Align.Center;
            line.style.flexWrap = Wrap.Wrap;
            foreach (var p in attention.Take(10))
            {
                var why = new List<string>();
                if (p.Status != "On track" && p.Status != "Unknown") why.Add(p.Status.ToLowerInvariant());
                why.AddRange(p.Flags.Select(f => f.ToLowerInvariant()));
                var c = StatusCol(p.Status == "On track" ? "Behind" : p.Status);
                var tag = Row(line);
                tag.style.alignItems = Align.Center;
                tag.style.marginRight = 6; tag.style.marginTop = 2; tag.style.marginBottom = 2;
                tag.style.paddingLeft = 8; tag.style.paddingRight = 8; tag.style.height = 22;
                tag.style.backgroundColor = Hex(0x1A222D);
                KeyFindings.Border(tag, 1, new Color(c.r, c.g, c.b, 0.55f));
                KeyFindings.Radius(tag, 4);
                var who = p;
                PlayerIcon.For(tag, Got(p.Src), () => new Tip.Info { Title = who.Name, Note = "FM's player card isn't available here." }, FaceSize.Tiny, Faces.Id(p.Raw, p.Name));
                NameLink(tag, p.Raw, p.Name, 12, Text, true);
                Lbl(tag, "  " + string.Join(", ", why), 11.5f, c);
            }
            if (attention.Count > 10) Lbl(line, $"+{attention.Count - 10} more", 11.5f, Muted);
        }
        Fade.Reveal(box, 0.2f, 0.3f);
        var unk = ps.Where(p => p.Status == "Unknown").Take(4).Select(p => $"{p.Name}: agreed '{p.Agreed}' actual '{p.Actual}' apps {p.Apps}");
        if (unk.Any()) Note("unknown status: " + string.Join("; ", unk));
        Note($"summary: {ps.Count} loanees, " + string.Join(", ", ps.GroupBy(p => p.Status).Select(g => $"{g.Key} {g.Count()}")) +
             $"; first: {ps[0].Name} agreed '{ps[0].Agreed}' actual '{ps[0].Actual}' apps {ps[0].Apps} rating {F2(ps[0].Rating)} last5 {F2(ps[0].Last5)} happy '{ps[0].Happy}' div '{ps[0].Div}'");
    }

    private static Il2CppSystem.Object Got(TypedValue v) { try { return v?.Get(); } catch { return null; } }

    private static string Short(string s) => string.IsNullOrEmpty(s) ? "unknown" : s;

    private static VisualElement Stat(VisualElement row, string big, string small, Color c, bool dim)
    {
        var e = Row(row);
        e.style.alignItems = Align.Center;
        e.style.marginRight = 18;
        e.style.height = 26; e.style.flexShrink = 0;
        e.pickingMode = PickingMode.Position;
        var b = Lbl(e, big, 17, dim ? Muted : c, true);
        b.style.marginRight = 6; b.style.flexShrink = 0;
        Lbl(e, small, 12, dim ? Muted : Soft).style.flexShrink = 0;
        return e;
    }

    private static void Sep(VisualElement row)
    {
        var s = new VisualElement();
        s.style.width = 1; s.style.height = 20; s.style.backgroundColor = Line; s.style.marginRight = 16;
        row.Add(s);
    }

    // ---- selected player -----------------------------------------------------------------------------

    private static void Chart(float now)
    {
        if (now >= _selAt)
        {
            _selAt = now + 0.6f;
            var who = Fm.Context(_chart, "player", out _) ?? Fm.Context(_chart, "selectedplayer", out _);
            if (who != null)
            {
                Il2CppSystem.Object o = null;
                try { o = who.Get(); } catch { }
                // 0.7.81: the same player (their object kept, so its address can't be another's): the name is still bound
                if (o == null || _selObj == null || o.Pointer != _selObj.Pointer || SelHandles.Count == 0)
                {
                    _selObj = o;
                    Fm.Release(SelHandles);
                    Fm.Request(who, "Name", v => { try { var s = Fm.Text(v?.AsString() ?? ""); if (s != "" && s != _sel) { _sel = s; _next = 0; } } catch { } }).Also(SelHandles);
                }
            }
        }
        var p = Rows.FirstOrDefault(r => r.Name == _sel);
        if (p == null) return;
        var div = Peers(p, now);
        // 0.7.81: the division's count only once its read is done (0.7.80 built the panel again every 0.4 s while the
        // league was read, five times, with nothing new to show: the percentile waits for the whole league)
        string sig = $"{p.Name}|{p.Status}|{p.Rating}|{p.Last5}|{div != null}|{div?.Done}|{(div != null && div.Done ? div.Players.Count : -1)}";
        if (sig == _chartSig) return;
        _chartSig = sig;
        BuildChart(p, div);
    }

    private static void BuildChart(P p, Div div)
    {
        var slot = _chart;
        slot.Clear();
        slot.style.flexShrink = 0;
        slot.style.marginTop = 8; slot.style.marginBottom = 8;
        var box = Slots.Box(slot);
        box.style.paddingTop = 10; box.style.paddingBottom = 12;
        Tip.Font(_table ?? slot, box);
        var st = p.Status;
        var sc = StatusCol(st);

        var top = Row(box);
        top.style.alignItems = Align.Center;
        var cap = Lbl(top, "LOAN CHECK", 11, Muted, true);
        cap.style.letterSpacing = 1.2f;
        Fill(Lbl(top, "", 1, Muted));
        var pill = Lbl(top, st.ToUpperInvariant(), 11, sc, true);
        pill.style.paddingLeft = 8; pill.style.paddingRight = 8; pill.style.paddingTop = 2; pill.style.paddingBottom = 2;
        pill.style.backgroundColor = new Color(sc.r, sc.g, sc.b, 0.14f);
        KeyFindings.Border(pill, 1, new Color(sc.r, sc.g, sc.b, 0.6f));
        KeyFindings.Radius(pill, 4);
        pill.style.letterSpacing = 0.8f;

        var why = Lbl(box, Reason(p), 12, Soft);
        why.style.whiteSpace = WhiteSpace.Normal;
        why.style.marginTop = 6;
        if (p.Flags.Count > 0)
        {
            var fl = Row(box);
            fl.style.marginTop = 6; fl.style.flexWrap = Wrap.Wrap;
            foreach (var f in p.Flags) Badge(fl, f.ToUpperInvariant(), Hex(0x2A1E16), Hex(Scale.SlightlyLow), 0, 20, 10);
            for (int i = 0; i < fl.childCount; i++) fl[i].style.marginRight = 6;
        }

        // Playing time: agreed vs actual on FM's ladder.
        Section(box, "PLAYING TIME");
        Ladder2(box, "Agreed", p.Agreed, p.AgreedLv, Hex(0x5B6B7E));
        Ladder2(box, "Actual", p.Actual, p.ActualLv, p.ActualLv > 0 ? sc : Muted);

        // Rating: loan average, last five and trend, then the division percentile.
        Section(box, "RATING");
        var rr = Row(box);
        Big(rr, p.Rating > 0 ? p.Rating.ToString("0.00", CultureInfo.InvariantCulture) : "-", "loan average");
        if (p.Last5 > 0)
        {
            Big(rr, p.Last5.ToString("0.00", CultureInfo.InvariantCulture), "last five");
            if (p.Rating > 0)
            {
                float d = p.Last5 - p.Rating;
                var tc = d > 0.1f ? Hex(Scale.Good) : d < -0.1f ? Hex(Scale.Low) : Soft;
                Big(rr, (d >= 0 ? "+" : "") + d.ToString("0.00", CultureInfo.InvariantCulture), d > 0.1f ? "improving" : d < -0.1f ? "falling" : "steady", tc);
            }
        }
        int pct = -1;
        int n = 0;
        if (div != null && div.Done && p.Rating > 0)
        {
            var peers = div.Players.Where(x => x.Apps >= MinPeerApps && x.Rating > 0).Select(x => x.Rating).ToList();
            n = peers.Count;
            if (n >= 10) pct = Scale.Percentile(peers, p.Rating, near: 0.001f);
        }
        if (p.Div != "" && p.Rating > 0)
        {
            var lh = Row(box);
            lh.style.marginTop = 8;
            lh.style.alignItems = Align.Center;
            var lt = Lbl(lh, "Among players in " + p.Div, 11.5f, Soft);
            // 0.7.31 (A1214-D06): the division name wraps instead of being cut ("Primera F...").
            lt.style.flexShrink = 1; lt.style.minWidth = 0; lt.style.whiteSpace = WhiteSpace.Normal;
            Fill(Lbl(lh, "", 1, Muted));
            bool reading = div != null && !div.Done;
            var pv = Lbl(lh, pct >= 0 ? Tip.Ord(pct) + " percentile" : reading ? "reading league" : "too few rated", 12, pct >= 0 ? Band(pct) : Muted, pct >= 0);
            pv.style.flexShrink = 0; pv.style.marginLeft = 8;
            var pb = Slots.Bar(box, pct < 0 ? 0 : pct / 100f, pct < 0 ? Muted : Band(pct), 6, Track);
            pb.style.marginTop = 5;
            if (pct >= 0)
            {
                var pn = Lbl(box, $"{n} players with {MinPeerApps:0}+ games", 10.5f, Muted);
                pn.style.marginTop = 3;
            }
        }

        // Output.
        Section(box, "OUTPUT");
        var orow = Row(box);
        Big(orow, F0(p.Apps), "games");
        Big(orow, F0(p.Goals), "goals");
        Big(orow, F0(p.Assists), "assists");
        Big(orow, p.Apps > 0 ? (((float.IsNaN(p.Goals) ? 0 : p.Goals) + (float.IsNaN(p.Assists) ? 0 : p.Assists)) / p.Apps).ToString("0.00", CultureInfo.InvariantCulture) : "-", "G+A / game");
        Fade.Reveal(box, 0.18f, 0.3f);
        Note($"player panel: {p.Name} {st}, rating {F2(p.Rating)} last5 {F2(p.Last5)}, percentile {(pct < 0 ? "-" : pct.ToString())} of {n} in '{p.Div}'");
    }

    private static string F0(float v) => float.IsNaN(v) ? "-" : v.ToString("0", CultureInfo.InvariantCulture);
    private static string F2(float v) => float.IsNaN(v) ? "-" : v.ToString("0.00", CultureInfo.InvariantCulture);

    private static string Reason(P p)
    {
        switch (p.Status)
        {
            case "Not playing": return "No games for the loan club yet.";
            case "On track": return p.ActualLv > p.AgreedLv ? $"Playing more than agreed: {Short(p.Actual)}." : $"Playing as agreed: {Short(p.Actual)}.";
            case "Behind": return $"One step below what was agreed: {Short(p.Actual)} instead of {Short(p.Agreed)}.";
            case "At risk": return $"Well below what was agreed: {Short(p.Actual)} instead of {Short(p.Agreed)}. Worth a recall or a word with the club.";
            default: return "FM gives no playing-time comparison for this loan.";
        }
    }

    private static void Section(VisualElement box, string t)
    {
        var l = Lbl(box, t, 10.5f, Muted, true);
        l.style.letterSpacing = 1f;
        l.style.marginTop = 10; l.style.marginBottom = 5; l.style.paddingTop = 8;
        l.style.borderTopWidth = 1; l.style.borderTopColor = Hex(0x1F2935);
    }

    private static void Ladder2(VisualElement box, string label, string text, int lv, Color c)
    {
        var r = Row(box);
        r.style.alignItems = Align.Center;
        r.style.height = 22;
        var a = Lbl(r, label, 12, Soft);
        a.style.width = 56;
        var b = Slots.Bar(r, lv / (float)TopRung, c, 8, Track);
        b.style.flexGrow = 1; b.style.marginRight = 10;
        var t = Lbl(r, Short(text), 12, lv > 0 ? Text : Muted, true);
        t.style.width = 120; t.style.unityTextAlign = TextAnchor.MiddleRight;
    }

    private static void Big(VisualElement row, string big, string small, Color? c = null)
    {
        var e = new VisualElement();
        e.style.flexGrow = 1; e.style.flexBasis = 0;
        row.Add(e);
        Lbl(e, big, 18, c ?? Text, true);
        Lbl(e, small, 11, Muted);
    }

    // The loan division's players (rating, games), read once per division.
    private static Div Peers(P p, float now)
    {
        if (p.Div == "") return null;
        if (Divs.TryGetValue(p.Div, out var d))
        {
            if (!d.Done && (d.Teams >= 0 && d.TeamsDone >= d.Teams && d.Queued <= 0 && (d.Got >= d.Want || now - d.Last > 1.2f) || now - d.Started > 20f)) { d.Done = true; Fm.Release(d.Handles); Note($"division {d.Name}: {d.Players.Count} players read in {now - d.Started:0.0} s"); _next = 0; }
            return d;
        }
        d = new Div { Name = p.Div, Started = now };
        Divs[p.Div] = d;
        var dd = d;
        Fm.Request(p.Src, "LoanReport.LoanClub.Division.TeamList", v =>
        {
            var teams = Fm.AsList(v);
            int nt = Math.Min(Fm.N(teams), 30);
            if (dd.Teams >= 0) return;
            dd.Teams = nt;
            for (int i = 0; i < nt; i++)
            {
                var t = Fm.AsTyped(teams[i]);
                if (t == null) { dd.TeamsDone++; continue; }
                bool gotTeam = false;
                Fm.Request(t, "Players", pv =>
                {
                    if (gotTeam || dd.Done) return;   // 0.7.78: a team's list counted once (FM may answer again)
                    gotTeam = true;
                    var pl = Fm.AsList(pv);
                    int np = Math.Min(Fm.N(pl), 45);
                    for (int j = 0; j < np; j++)
                    {
                        var x = Fm.AsTyped(pl[j]);
                        if (x == null) continue;
                        ToAsk.Enqueue((dd, x));   // asked from Tick, a few a frame
                        dd.Queued++;
                    }
                    dd.TeamsDone++;
                    dd.Last = Time.realtimeSinceStartup;
                    _next = 0;
                }).Also(dd.Handles);
            }
        }).Also(d.Handles);
        return d;
    }

    // One division player's rating and appearances (the first of each that answers).
    private static void AskPlayer(Div dd, TypedValue x)
    {
        int idx = dd.Players.Count;
        dd.Players.Add((float.NaN, float.NaN));
        dd.Want++;
        dd.Last = Time.realtimeSinceStartup;
        bool gotR = false, gotA = false;
        foreach (var path in new[] { "SeasonStatsCombinedRow.AverageRating", "SeasonStatsSelectedCompetitionsData.AverageRating", "SeasonStats.AverageRating" })
            Fm.Request(x, path, rv => { var r = Fm.Num(rv); if (gotR || r == null || double.IsNaN(r.Value)) return; gotR = true; dd.Last = Time.realtimeSinceStartup; dd.Players[idx] = ((float)r.Value, dd.Players[idx].Apps); if (gotA) dd.Got++; }).Also(dd.Handles);
        foreach (var path in new[] { "SeasonStatsSelectedCompetitionsData.Appearances", "SeasonStatsCombinedRow.Appearances", "SeasonStats.Appearances" })
            Fm.Request(x, path, av =>
            {
                if (gotA || av == null) return;
                var a = Fm.Num(av);
                float f = a != null && !double.IsNaN(a.Value) ? (float)a.Value : float.NaN;
                if (float.IsNaN(f)) { try { var s = Fm.Text(av.AsString() ?? ""); int k = 0; while (k < s.Length && char.IsDigit(s[k])) k++; if (k > 0) f = float.Parse(s.Substring(0, k), CultureInfo.InvariantCulture); } catch { } }
                if (float.IsNaN(f)) return;
                gotA = true; dd.Last = Time.realtimeSinceStartup; dd.Players[idx] = (dd.Players[idx].Rating, f); if (gotR) dd.Got++;
            }).Also(dd.Handles);
    }

    private static void Also(this (Bindings.Key, Bindings.ValueChangedCallback) h, List<(Bindings.Key, Bindings.ValueChangedCallback)> list) => list.Add(h);
}
