using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Staff tabs (owner 13 Dec 21:06: "I want charts displaying my staff's proficiency against other teams
// in my league for each tab").
//
// Under FM's "... team comparison" panel (ClubStaffComparisonBlockTemplate: the attribute dropdown,
// "1st in Eredivisie", most respected, room for improvement) every measure of that department gets a
// 1-20 strip with every club in the league as a dot and ours highlighted, with our value and place.
// A club's figure for a measure is the average of its best three staff at it (the people who would do
// that work). Read from FM's own staff lists and attributes; nothing is written.
internal static class Staff
{
    private const string RootName = "olr-staff-chart";

    internal sealed class Dept   // 0.10.12: and the staff contract page (Negotiation.cs)
    {
        public string Key, Sub, Title;
        public (string Name, string Prop)[] Measures;
    }

    internal static readonly Dept[] Depts =
    {
        new Dept { Key = "coaching", Sub = "StaffCoachingSubGroup", Title = "coaching", Measures = new[]
        {
            ("Attacking", "AttackingAttribute"), ("Defending", "DefendingAttribute"), ("Fitness", "CoachingFitnessAttribute"),
            ("Goalkeeping", "GoalkeepingCoachingAttribute"), ("Possession", "PossessionAttribute"), ("Set pieces", "SetPiecesAttribute"),
            ("Tactical", "TacticalAttribute"), ("Technical", "TechnicalAttribute"), ("Youngsters", "WorkingWithYoungsterAttribute"),
        } },
        new Dept { Key = "recruitment", Sub = "StaffRecruitmentSubGroup", Title = "recruitment", Measures = new[]
        {
            ("Judging ability", "JudgingPlayerAbilityAttribute"), ("Judging potential", "JudgingPlayerPotentialAttribute"),
            ("Analysing data", "AnalysingDataAttribute"), ("Tactical knowledge", "TacticalKnowledgeAttribute"),
        } },
        new Dept { Key = "medical", Sub = "StaffMedicalSubGroup", Title = "medical", Measures = new[]
        {
            ("Physiotherapy", "PhysiotherapyAttribute"), ("Sports science", "SportsScienceAttribute"),
        } },
    };

    private sealed class Club
    {
        public string Name = "";
        public bool Own;
        public TypedValue Team;
        public readonly List<float[]> People = new();   // one array of measure values per person (NaN = unknown)
        public bool ListDone;
        public int Want, Got;
    }

    private sealed class Read
    {
        public Dept D;
        public readonly List<Club> Clubs = new();
        public readonly Queue<Club> ToAsk = new();
        // 0.7.86 (L2): a club's people, asked from Pump (they were asked in the answer to the club's list: up to ~95
        // requests at once for coaching)
        public readonly Queue<(Club C, TypedValue P, float[] V)> PeopleToAsk = new();
        public double AskMsMax;   // 0.7.86: the most one frame's asking took
        public readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();
        public float Started, Done = -1;
        public int Empties;   // 0.7.78: empty reads in a row before this one (spaces the next try)
        public bool TeamsKnown;
        public string OwnName = "";
    }

    private static VisualElement _drop, _cont, _root;
    private static Dept _dept;
    // 0.7.86: the panel's version when the department was last looked for (0: look), and what that look found (null: no
    // heading shown; review: the last department found had been used then)
    private static uint _deptVer;
    private static Dept _deptSeen;
    private static IntPtr _seenDrop;   // 0.7.86 (review): the dropdown "panel seen" was logged for (once each)
    // 0.7.86 (L2): a read is pumped every frame, asking for about this long (at least one ask a frame; Youth's budget)
    private const double AskMs = 1.5;
    private static int _pumpFrame = -1;
    private static readonly Dictionary<string, Read> Cache = new();
    private static Read _cur;
    private static bool _built;
    private static float _next;
    private static int _notes;
    private static readonly List<object> Keep = new();
    // 0.7.84 (F11, 19 Dec run): the box grows to the panel's foot but its rows were 28 units each, so about a third of
    // it sat empty under the coaching chart (more under recruitment's 4 measures and medical's 2). The strip rows now
    // grow from 28 units (to 64 beside the table; without one they take the box) and stack clubs on the same figure up
    // and down from the line, so each dot shows. Where the rows alone would grow past what reads well, a club-by-club
    // table ranks the league on the department's average without squeezing them (StaffFit chooses; FitTable, again
    // whenever the box changes size). What is in the box shows once it is fitted (or half a second after the box is
    // laid out, if its size keeps changing), so the rows are never seen filling it and then shrinking for the table;
    // the box itself, its background and border, stays (third review: hiding it all blinked the box on every rebuild).
    private static VisualElement _table, _headRow, _subLbl, _scaleRow;
    private static readonly List<VisualElement> _rows = new();   // the strip rows
    private static List<(Club Club, float Avg)> _rankList;
    private static StaffFit.Fit _fit;
    private static bool _fitDone, _shown;
    private static int _flips, _seenFrames, _checkIn;
    private static float _laidAt = -1f, _fillWidth;   // _laidAt: when the box was first laid out since it was made
    private static Vector2 _fitSize, _seenSize;
    private static string _deptTitle = "";
    private static readonly HashSet<string> FitLogged = new(), HeightLogged = new();   // one cap each (fourth review)
    private const float ShowWait = 0.5f;

    // Everything Build made, let go (the panel left the screen, or a build starts again).
    private static void Forget()
    {
        _table = _headRow = _subLbl = _scaleRow = null;
        _rows.Clear();
        _rankList = null;
        _fit = default; _fitDone = false; _flips = 0; _seenFrames = 0; _checkIn = 0; _fillWidth = 0f; _laidAt = -1f;
        _fitSize = _seenSize = Vector2.zero;
        Ticks.Clear();
    }

    public static bool Wants(VisualElement e) => e.name == "AttributeDropdown";
    public static bool Wants(string name) => name == "AttributeDropdown";   // 0.7.78: the census's one read of the name

    // 0.7.78 (code sweep 18 Dec): another save loaded: the last save's staff reads go (kept up to 10 min before)
    public static void NewSave()
    {
        foreach (var r in Cache.Values) { try { Fm.Release(r.Handles); } catch { } }
        Cache.Clear();
        _cur = null;
        _built = false;
        _next = 0;
    }

    public static void Notice(VisualElement dropdown)
    {
        if (_drop != null && _drop.Pointer == dropdown.Pointer && _root?.panel != null) return;
        var heading = dropdown.hierarchy.parent;
        var cont = heading?.hierarchy.parent;
        if (cont == null) return;
        bool hasData = false;
        for (int i = 0; i < cont.hierarchy.childCount; i++) if (cont.hierarchy[i]?.name == "HasDataCheck") hasData = true;
        if (!hasData) return;   // some other dropdown called AttributeDropdown
        _drop = dropdown; _jobs = null;
        _cont = cont;
        _dept = _deptSeen = null;
        _deptVer = 0;
        _built = false;
        _next = 0;
        // 0.7.86 (L2): how long after the last click (a tab's or the screen's) the census found the panel; once a
        // dropdown (the census may find it again before the box is made, and the lines share one cap)
        if (dropdown.Pointer == _seenDrop) return;
        _seenDrop = dropdown.Pointer;
        float since = Time.realtimeSinceStartup - Expand.LastClickAt;
        if (_notes++ < 30) Out.Line("staff: comparison panel seen" + (since >= 0f && since < 30f ? $" ({since:0.00} s after the last click)" : ""));
    }

    // 16:9 (0.48.2 in FM): the list of roles beside the comparison is a third as wide as on Overview, and FM shares it between a role's name and a
    // dot for each person: "Head of Youth Devel", "Coaches (General, Go...". There the names have the dots' room; "8/13" before them says the same
    // (cards.add.uss, olr-stf-tight). Overview has the same block with room for both
    private const float TightW = 330f;
    private static VisualElement _jobs;
    private static void Tight()
    {
        if (!RailFold.On || _jobs?.panel != null) return;
        VisualElement at = _cont;
        for (int i = 0; i < 24 && at != null; i++, at = at.hierarchy.parent)
        {
            var list = at.Q("StreamedTable_JobsList", (string)null);
            if (list == null) continue;
            float w = list.layout.width;
            if (!(w > 0f) || w >= TightW) return;           // not laid out yet, or Overview's, still there: again at the next change
            _jobs = list; list.AddToClassList("olr-stf-tight");
            if (_notes++ < 30) Out.Line($"staff: the list of roles is {w:0} wide: names alone");
            return;
        }
    }

    public static void Tick(float now)
    {
        TickAxis();
        FitTable(now);
        if (_cont == null) return;
        if (now < _next)
        {
            // 0.7.86 (L2): the read the panel shows is pumped every frame between the 0.1 s looks; once complete, its chart
            // is made at a look in the next frame (review: not in the frame that asked and let the read go, 8.5 ms in the
            // 0.7.85 run with the chart), not at the next 0.1 s look
            var cur = _cur;
            if (cur == null || cur.Done >= 0) return;
            try { Pump(cur, now); } catch (Exception e) { if (_notes++ < 30) Out.Line("staff: " + e.Message); return; }
            if (cur.Done >= 0) _next = 0f;
            return;
        }
        _next = now + 0.1f;
        try
        {
            if (_cont.panel == null) { _cont = _drop = null; _root = null; DropUnfinished(_cur); _cur = null; _seenDrop = IntPtr.Zero; Forget(); return; }
            // 0.7.86: the department looked for again only when something in the panel changed since the last look (a
            // walk of FM's panel every 0.1 s while it showed: ~55 ms a minute in the 0.7.85 run)
            uint pv = Ui.Ver(_cont);
            if (pv == 0 || pv != _deptVer) { _deptSeen = WhichDept(); Tight(); _deptVer = Ui.Ver(_cont); }
            var d = _deptSeen;
            if (d == null) return;
            if (_dept != d)
            {
                _dept = d;
                _built = false;
                if (_notes++ < 30) Out.Line($"staff: {d.Key} comparison");
            }
            // 0.7.78: an empty read is tried again after 30 s, then 60, 120... up to 10 min (it was kept 10 min)
            if (!Cache.TryGetValue(d.Key, out var rd) || (rd.Done >= 0 && now - rd.Done > (rd.Clubs.Count == 0 ? Math.Min(600f, 30f * (1 << Math.Min(rd.Empties, 5))) : 600f)))
            {
                int empties = rd == null ? 0 : rd.Clubs.Count == 0 ? rd.Empties + 1 : 0;
                if (rd != null) Fm.Release(rd.Handles);
                rd = Start(d, now);
                if (rd == null) return;
                rd.Empties = empties;
                Cache[d.Key] = rd;
                _built = false;
            }
            if (_cur != rd) DropUnfinished(_cur);
            _cur = rd;
            // 0.7.78 (code sweep 18 Dec): when Pump finished the read in this tick it cleared _built, and the old line
            // then built the LOADING view again and marked it built, so "Reading every club's staff…" stayed for good.
            // 0.7.86 (review): a read that finishes here is drawn at the next frame's look, not with this frame's asks.
            if (rd.Done < 0)
            {
                Pump(rd, now);
                if (rd.Done >= 0) { _next = 0f; return; }
                if (!_built) { Build(rd, loading: true); _built = true; }
                return;
            }
            if (!_built || _root == null || _root.panel == null) { Build(rd, loading: false); _built = true; }
        }
        catch (Exception e) { if (_notes++ < 30) Out.Line("staff: " + e.Message); }
    }

    // 0.7.86 (review): only the shown read is pumped, so a read left unfinished (another department chosen, or the panel
    // gone) timed out half-asked when shown again after 12 s, and was kept for 10 minutes: it is let go, and read again
    private static void DropUnfinished(Read rd)
    {
        if (rd == null || rd.Done >= 0) return;
        try { Fm.Release(rd.Handles); } catch { }
        if (Cache.TryGetValue(rd.D.Key, out var c) && c == rd) Cache.Remove(rd.D.Key);
        if (_notes++ < 30) Out.Line($"staff: {rd.D.Key} read left unfinished after {Time.realtimeSinceStartup - rd.Started:0.0} s: let go (read again when shown)");
    }

    // Which department this panel is showing: FM shows one of three headings.
    private static Dept WhichDept()
    {
        foreach (var e in Walk(_cont))
        {
            string key = e.name == "CoachingText" ? "coaching" : e.name == "RecruitmentText" ? "recruitment" : e.name == "MedicalText" ? "medical" : null;
            if (key == null) continue;
            bool shown = true;
            for (var a = e; a != null && a.Pointer != _cont.Pointer; a = a.hierarchy.parent)
                if (a.resolvedStyle.display == DisplayStyle.None) { shown = false; break; }
            if (shown) return Depts.First(x => x.Key == key);
        }
        return null;
    }

    private static Read Start(Dept d, float now)
    {
        var team = Fm.Context(_cont, "team", out var where);
        if (team == null) { if (_notes++ < 30) Out.Line("staff: no team binding above the panel yet"); _next = now + 2f; return null; }
        var rd = new Read { D = d, Started = now };
        if (_notes++ < 30) Out.Line($"staff: reading the league's {d.Key} staff (team from {where})");
        rd.Handles.Add(Fm.Request(team, "Name", v => rd.OwnName = Fm.Text(v?.AsString() ?? "")));
        rd.Handles.Add(Fm.Request(team, "Division.TeamList", v =>
        {
            if (rd.TeamsKnown) return;
            rd.TeamsKnown = true;
            var list = Fm.AsList(v);
            int n = Fm.N(list);
            for (int i = 0; i < n; i++)
            {
                var c = new Club { Team = Fm.AsTyped(list[i]) };
                rd.Clubs.Add(c);
                rd.ToAsk.Enqueue(c);
            }
            if (_notes++ < 30) Out.Line($"staff: {n} clubs in the league");
        }));
        return rd;
    }

    // 0.7.86 (0.7.85 run, L2: two clubs every 0.1 s made a read take 1.0-1.1 s, and each club's people were all asked in
    // the answer to its list): every frame while a read runs, clubs and then people are asked for about AskMs (at least
    // one ask a frame), so a read takes a few tenths of a second and no frame asks more than about a millisecond's worth.
    private static void Pump(Read rd, float now)
    {
        if (_pumpFrame != Beat.Count)
        {
            _pumpFrame = Beat.Count;
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            long until = t0 + (long)(System.Diagnostics.Stopwatch.Frequency * AskMs / 1000.0);
            bool first = true;
            while (rd.ToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; Ask(rd, rd.ToAsk.Dequeue()); }
            while (rd.PeopleToAsk.Count > 0 && (first || System.Diagnostics.Stopwatch.GetTimestamp() < until)) { first = false; AskPerson(rd, rd.PeopleToAsk.Dequeue()); }
            if (!first)
            {
                double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                if (ms > rd.AskMsMax) rd.AskMsMax = ms;
            }
        }
        bool all = rd.TeamsKnown && rd.ToAsk.Count == 0 && rd.PeopleToAsk.Count == 0;
        if (all) foreach (var c in rd.Clubs) if (!c.ListDone || c.Got < c.Want) { all = false; break; }
        bool late = now - rd.Started > 12f;
        if (!all && !late) return;
        rd.Done = now;
        Fm.Release(rd.Handles);
        foreach (var c in rd.Clubs) c.Own = c.Name != "" && c.Name == rd.OwnName;
        int people = rd.Clubs.Sum(c => c.People.Count);
        if (_notes++ < 30) Out.Line($"staff: {rd.D.Key} read in {now - rd.Started:0.0} s{(all ? "" : " (timed out)")}: {rd.Clubs.Count} clubs, {people} staff, ours '{rd.OwnName}' found {rd.Clubs.Any(c => c.Own)}; asking took at most {rd.AskMsMax:0.0} ms a frame");
        _built = false;
    }

    private static void Ask(Read rd, Club c)
    {
        var d = rd.D;
        rd.Handles.Add(Fm.Request(c.Team, "Name", v => c.Name = Fm.Text(v?.AsString() ?? "")));
        rd.Handles.Add(Fm.Request(c.Team, d.Sub + ".StaffSubGroupPersonList", v =>
        {
            if (c.ListDone) return;
            var list = Fm.AsList(v);
            int n = Fm.N(list);
            c.Want = n * d.Measures.Length;
            for (int i = 0; i < n; i++)
            {
                var person = Fm.AsTyped(list[i]);
                var vals = new float[d.Measures.Length];
                for (int m = 0; m < vals.Length; m++) vals[m] = float.NaN;
                c.People.Add(vals);
                // 0.7.86: asked from Pump (a person FM gave no value for counts as answered, as before)
                if (person == null) { c.Got += d.Measures.Length; continue; }
                rd.PeopleToAsk.Enqueue((c, person, vals));
            }
            c.ListDone = true;
        }));
    }

    // One person's measures for the department being read.
    private static void AskPerson(Read rd, (Club C, TypedValue P, float[] V) w)
    {
        var d = rd.D;
        var (c, person, vals) = w;
        for (int m = 0; m < d.Measures.Length; m++)
        {
            int mi = m;
            bool got = false;
            try
            {
                rd.Handles.Add(Fm.Request(person, d.Measures[m].Prop, x =>
                {
                    if (got) return;
                    got = true;
                    c.Got++;
                    var num = Fm.Num(x);
                    if (num.HasValue && num.Value >= 1 && num.Value <= 20) vals[mi] = (float)num.Value;
                }));
            }
            catch { c.Got++; }
        }
    }

    // A club's figure: the average of its best three at that measure.
    private static float Figure(Club c, int m)
    {
        var v = c.People.Select(p => p[m]).Where(x => !float.IsNaN(x)).OrderByDescending(x => x).Take(3).ToList();
        return v.Count == 0 ? float.NaN : v.Average();
    }

    // ---- drawing --------------------------------------------------------------------------------------

    private static void Build(Read rd, bool loading)
    {
        Keep.Clear();
        if (_root == null || _root.panel == null || _root.hierarchy.parent == null || _root.hierarchy.parent.Pointer != _cont.Pointer)
        {
            _root?.RemoveFromHierarchy();
            _root = new VisualElement { name = RootName };
            _root.style.flexGrow = 1;
            _root.style.flexShrink = 0;
            // 0.7.88 (16:9 check 2, S2, dump c2stm): as wide as FM's panel, whatever it holds. At 1920 x 1080 FM uses its
            // LoRes comparison template, whose panel lines its children up at the start (the skin stretches only the
            // usual one's), so the box took its content's width: 445 with one column of clubs, 481 (past the tile) with
            // two, and the table went back and forth until it was dropped.
            _root.style.alignSelf = Align.Stretch;
            _root.style.marginTop = 14;
            _root.style.paddingLeft = 14; _root.style.paddingRight = 14; _root.style.paddingTop = 12; _root.style.paddingBottom = 12;
            _root.style.backgroundColor = Hex(Olr.Well);
            Border(_root, 1, Hex(Olr.Rule));
            Radius(_root, 6);
            Tip.Font(_drop, _root);
            _cont.Add(_root);
        }
        _root.Clear();
        Forget();
        _shown = false;
        var d = rd.D;
        _deptTitle = d.Title;
        var head = Row(_root);
        _headRow = head;
        head.style.alignItems = Align.Center;
        head.style.flexShrink = 0;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 12; acc.style.marginRight = 8;
        acc.style.backgroundColor = Hex(Olr.Accent);
        head.Add(acc);
        var cap = HeadLbl(head, "LEAGUE COMPARISON");
        var sub = Lbl(_root, $"Each club's best three {d.Title} staff at each, out of 20. Hover a dot for the club.", 12, Muted);
        sub.style.marginTop = 4;
        sub.style.whiteSpace = WhiteSpace.Normal;
        sub.style.flexShrink = 0;
        _subLbl = sub;

        if (loading || rd.Clubs.Count == 0)
        {
            if (loading) Loader.Wait(_root, "Reading every club's staff…", 180f, false);
            else Lbl(_root, "FM gave no clubs for this league.", 12.5f, Muted).style.marginTop = 14;
            Content(false);
            return;
        }

        int n = rd.Clubs.Count;
        for (int m = 0; m < d.Measures.Length; m++)
        {
            var figs = rd.Clubs.Select(c => (Club: c, V: Figure(c, m))).Where(x => !float.IsNaN(x.V)).ToList();
            if (figs.Count == 0) continue;
            var own = figs.FirstOrDefault(x => x.Club.Own);
            int place = own.Club == null ? 0 : 1 + figs.Count(x => x.V > own.V + 1e-4f);
            float t = own.Club == null || figs.Count <= 1 ? 0.5f : 1f - (place - 1f) / (figs.Count - 1f);
            Color band = Charts.Band(t);
            var all = Guards.Middle(figs.Select(x => x.V)).Value;

            var r = Row(_root);
            r.style.alignItems = Align.Center;
            r.style.minHeight = StaffFit.RowLeast(false);   // no most without a table: the rows take the box (FitTable sets them beside one)
            r.style.flexGrow = 1; r.style.flexShrink = 0;
            bool first = _rows.Count == 0;   // (a measure with no figures has no row)
            _rows.Add(r);
            r.style.marginTop = first ? 10 : 0;
            r.style.borderTopWidth = first ? 0 : 1; r.style.borderTopColor = Hex(Olr.Lifted);
            var nm = Lbl(r, d.Measures[m].Name, 12.5f, Soft);
            nm.style.width = 130; nm.style.flexShrink = 0;
            var strip = new VisualElement();
            strip.style.flexGrow = 1;
            strip.style.alignSelf = Align.Stretch;
            strip.style.minHeight = 24;
            strip.style.marginTop = 2; strip.style.marginBottom = 2;
            strip.style.marginLeft = 6; strip.style.marginRight = 12;
            r.Add(strip);
            var pts = figs.Select(x => (x.V, x.Club.Own)).ToArray();
            Paint(strip, (p, rect) => DrawStrip(p, rect, pts, (float)all.Mid), Keep);
            string title = d.Measures[m].Name;
            var figsCopy = figs;
            Tip.Add(strip, (lp, rect) => StripTip(title, figsCopy, all, lp, rect));
            var val = Lbl(r, own.Club == null ? "-" : own.V.ToString("0.0"), 13, own.Club == null ? Muted : band, true);
            val.style.width = 44; val.style.flexShrink = 0; val.style.unityTextAlign = TextAnchor.MiddleRight;
            var pl = Lbl(r, own.Club == null ? "" : $"{Tip.Ord(place)} of {figs.Count}", 12, own.Club == null ? Muted : band);
            pl.style.width = 72; pl.style.flexShrink = 0; pl.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        // the scale under the strips
        var scale = Row(_root);
        scale.style.height = 16;
        scale.style.marginTop = 2;
        scale.style.flexShrink = 0;
        _scaleRow = scale;
        var sp = new VisualElement(); sp.style.width = 136; sp.style.flexShrink = 0; scale.Add(sp);
        var axis = new VisualElement(); axis.style.flexGrow = 1; axis.style.marginRight = 128; scale.Add(axis);
        foreach (var v in new[] { 1, 5, 10, 15, 20 })
        {
            var l = Lbl(axis, v.ToString(), 10.5f, Muted);
            l.style.position = Position.Absolute;
            l.style.left = new Length(Pad + 0f, LengthUnit.Pixel);
            l.style.width = 24;
            l.style.unityTextAlign = TextAnchor.UpperCenter;
            Place(axis, l, v);
        }
        // the club-by-club table: made when the box is laid out and has room for it (FitTable)
        var avgs = new List<(Club Club, float Avg)>();
        foreach (var c in rd.Clubs)
        {
            float sum = 0f; int k = 0;
            for (int m = 0; m < d.Measures.Length; m++) { float v = Figure(c, m); if (!float.IsNaN(v)) { sum += v; k++; } }
            if (k > 0) avgs.Add((c, sum / k));
        }
        if (_rows.Count > 0 && avgs.Count >= 2)
        {
            _rankList = avgs.OrderByDescending(x => x.Avg).ThenBy(x => x.Club.Name).ToList();
            _table = new VisualElement();
            _table.style.flexGrow = 1; _table.style.flexShrink = 0;   // its entries take what the rows leave (StaffFit)
            _table.style.marginTop = StaffFit.TableTop;
            _table.style.display = DisplayStyle.None;
            _root.Add(_table);
        }
        Content(false);   // shown once fitted (FitTable)
    }

    private static float Tall(VisualElement e)
    {
        float h = e.layout.height;
        return float.IsNaN(h) ? 0f : h + e.resolvedStyle.marginTop + e.resolvedStyle.marginBottom;
    }

    // Fits the box to its room once laid out (a size held two frames: FM lays the panel out over a few), again whenever
    // its size changes: StaffFit chooses the club-by-club table (or none) and the rows keep RowWithTable beside one. A
    // box whose size followed the table's (16:9 check 2, before the box was stretched to its panel) makes the choice go
    // back and forth: after 4 changes of mind it stays without the table, which always fits. Third review: a box not laid out yet is not shown early (its
    // first layout would show the rows unfitted), a change of width alone fills the table again (its bars and name
    // widths follow the column width), and a few frames after each fit one line gives the heights UI Toolkit made,
    // against StaffFit's (it predicts Yoga's flex rule; FM's own layout engine is checked by this line).
    private static void FitTable(float now)
    {
        if (_root == null) return;
        try
        {
            if (_root.panel == null) return;
            if (_checkIn > 0 && --_checkIn == 0) CheckHeights();
            var box = _root.layout;
            if (float.IsNaN(box.width) || float.IsNaN(box.height) || box.width <= 0f || box.height <= 0f) return;
            if (_laidAt < 0f) _laidAt = now;
            var size = new Vector2(box.width, box.height);
            if (Mathf.Abs(size.x - _seenSize.x) >= 1f || Mathf.Abs(size.y - _seenSize.y) >= 1f) { _seenSize = size; _seenFrames = 0; }
            if (++_seenFrames < 2)
            {
                if (!_shown && now - _laidAt > ShowWait) Show();
                return;
            }
            if (Mathf.Abs(size.x - _fitSize.x) < 1f && Mathf.Abs(size.y - _fitSize.y) < 1f) { if (!_shown) Show(); return; }
            _fitSize = size;
            if (_table == null || _rankList == null) { Show(); return; }   // nothing to fit: the rows have the box
            var cr = _root.contentRect;
            float used = Tall(_headRow) + Tall(_subLbl) + 10f + _rows.Count * StaffFit.RowMin + Tall(_scaleRow);
            float free = cr.height - used;
            var fit = StaffFit.Choose(free, cr.width, _rows.Count, _rankList.Count);
            if (_flips > 4 && fit.Table) fit = StaffFit.Predict(free, _rows.Count, _rankList.Count, 0, 0);
            bool same = _fitDone && fit.Cols == _fit.Cols && fit.PerCol == _fit.PerCol && fit.Shown == _fit.Shown;
            bool refill = fit.Table && (!same || Mathf.Abs(cr.width - _fillWidth) >= 1f);
            double ms = 0;
            if (!same && _fitDone) _flips++;
            _fit = fit; _fitDone = true;
            if (!same)
            {
                foreach (var r in _rows)
                {
                    r.style.minHeight = StaffFit.RowLeast(fit.Table);
                    if (fit.Table) r.style.maxHeight = StaffFit.RowMax; else r.style.maxHeight = StyleKeyword.Null;
                }
                if (!fit.Table) { _table.Clear(); _table.style.display = DisplayStyle.None; }
            }
            if (refill)
            {
                long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
                _table.Clear();
                FillTable(fit, cr.width);
                _fillWidth = cr.width;
                ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
                _table.style.display = DisplayStyle.Flex;
            }
            // one line per department and size (second review: 6 lines a session left recruitment and medical out;
            // third review: the time it took is left out of the check for a line already given)
            string line = $"staff: {_deptTitle} box {box.width:0}x{box.height:0} ({cr.width:0} wide inside), {_rows.Count} strip rows, {free:0} units under them at their least; "
                + (fit.Table ? $"club-by-club table, {fit.Cols} column(s) of {fit.PerCol}, {fit.Shown} of {_rankList.Count} clubs, rows to {fit.RowH:0} and entries to {fit.EntryH:0.0} units"
                             : $"no club-by-club table, rows to {fit.RowH:0} units")
                + $", {fit.Empty:0} units left empty{(_flips > 4 ? " (size kept changing: no table)" : "")}";
            if (FitLogged.Count < 24 && FitLogged.Add(line)) Out.Line(line + (refill ? $" (table made in {ms:0.0} ms)" : ""));
            _checkIn = 3;
            Show();
        }
        catch (Exception e)
        {
            if (_notes++ < 30) Out.Line("staff: table not fitted: " + e.Message);
            _table = null;
            Show();
        }
    }

    // The heights UI Toolkit gave the box after a fit, once per department and size: the first strip row, the table
    // and its first entry, and what stays empty (under the first column's last entry and under the content), each
    // against StaffFit's prediction. Its own try: a failed check must not take the table away (fourth review).
    private static void CheckHeights()
    {
        try
        {
            if (_root == null || _root.panel == null || !_fitDone) return;
            var cr = _root.contentRect;
            var h = _root.hierarchy;
            VisualElement last = null;
            for (int i = h.childCount - 1; i >= 0; i--)
            {
                var c = h[i];
                if (c != null && c.resolvedStyle.display != DisplayStyle.None) { last = c; break; }
            }
            if (last == null || float.IsNaN(last.layout.height)) return;
            float under = cr.yMax - (last.layout.yMax + last.resolvedStyle.marginBottom);
            float rowH = _rows.Count > 0 ? _rows[0].layout.height : 0f;
            float inTable = 0f;
            string table = "";
            if (_fit.Table && _table != null && _table.hierarchy.childCount >= 2)
            {
                var grid = _table.hierarchy[1];
                var col = grid.hierarchy.childCount > 0 ? grid.hierarchy[0] : null;
                int ec = col == null ? 0 : col.hierarchy.childCount;
                if (ec > 0)
                {
                    var first = col.hierarchy[0];
                    var end = col.hierarchy[ec - 1];
                    inTable = col.layout.height - end.layout.yMax;
                    table = $", table {_table.layout.height:0} with entries {first.layout.height:0.0} (predicted {_fit.EntryH:0.0})";
                }
            }
            string line = $"staff: {_deptTitle} heights in a {_root.layout.width:0}x{_root.layout.height:0} box: rows {rowH:0.0} (predicted {_fit.RowH:0.0}){table}; "
                + $"{under + inTable:0} units empty (predicted {_fit.Empty:0}): {under:0} under the content" + (_fit.Table ? $", {inTable:0} under the last entry" : "");
            if (HeightLogged.Count < 24 && HeightLogged.Add(line)) Out.Line(line);
        }
        catch (Exception e)
        {
            if (_notes++ < 30) Out.Line("staff: heights not read: " + Hover.FirstLine(e.Message));
        }
    }

    private static void Show()
    {
        if (_shown) return;   // (fourth review: not every child again on each fit)
        _shown = true;
        Content(true);
    }

    // What is in the box, hidden or shown (its background and border stay). The table's own entries follow it.
    private static void Content(bool show)
    {
        try
        {
            if (_root == null) return;
            var h = _root.hierarchy;
            for (int i = 0; i < h.childCount; i++)
            {
                var c = h[i];
                if (c == null) continue;
                if (show) c.style.visibility = StyleKeyword.Null;
                else c.style.visibility = Visibility.Hidden;
            }
        }
        catch { }
    }

    // The table: per entries in each of cols columns, the league's top (ours in the last place when it would be left
    // out). An empty slot keeps the columns' rows level. Over StaffFit.BarFrom a column's bar takes its spare width.
    private static void FillTable(StaffFit.Fit fit, float width)
    {
        int n = _rankList.Count, cols = fit.Cols, per = fit.PerCol;
        var shown = _rankList.Take(fit.Shown).ToList();
        int ownAt = _rankList.FindIndex(x => x.Club.Own);
        bool ownAdded = fit.Shown < n && ownAt >= fit.Shown && shown.Count > 0;
        if (ownAdded) shown[shown.Count - 1] = _rankList[ownAt];
        var title = Row(_table);
        title.style.alignItems = Align.Center;
        title.style.height = StaffFit.TitleH; title.style.flexShrink = 0;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 12; acc.style.marginRight = 8;
        acc.style.backgroundColor = Hex(Olr.Accent);
        title.Add(acc);
        var cap = HeadLbl(title, "ALL CLUBS");
        cap.style.flexShrink = 0;
        // (0.7.88 16:9 check: the long form, "...on each club's average of the figures above", was cut with an ellipsis
        //  at "...of the figure". The short form needs at most 269 units, "top 10 of 24 on each club's average, and ours"
        //  measured in FM's ABC Social at 12 px on Larger text, beside the 99-unit caption; the club-by-club list sits
        //  under the figures it averages.)
        string what = shown.Count >= n ? "ranked on each club's average"
            : $"top {(ownAdded ? shown.Count - 1 : shown.Count)} of {n} on each club's average{(ownAdded ? ", and ours" : "")}";
        var sub = Lbl(title, what, 12, Muted);
        sub.style.marginLeft = 10; sub.style.flexShrink = 1;
        sub.style.overflow = Overflow.Hidden; sub.style.whiteSpace = WhiteSpace.NoWrap; sub.style.textOverflow = TextOverflow.Ellipsis;
        var grid = Row(_table);
        grid.style.marginTop = StaffFit.GridTop;
        grid.style.flexGrow = 1;
        float colW = StaffFit.ColWidth(width, cols);
        bool bars = colW >= StaffFit.BarFrom;
        for (int c = 0; c < cols; c++)
        {
            var col = new VisualElement();
            col.style.flexGrow = 1; col.style.flexBasis = 0; col.style.flexShrink = 1;
            col.style.marginLeft = c == 0 ? 0 : StaffFit.ColGap;
            grid.Add(col);
            for (int slot = 0; slot < per; slot++)
            {
                var e = Row(col);
                e.style.flexGrow = 1; e.style.flexShrink = 0;
                e.style.minHeight = StaffFit.EntryMin; e.style.maxHeight = StaffFit.EntryMax;
                e.style.alignItems = Align.Center;
                e.style.paddingLeft = 4; e.style.paddingRight = 4;
                int i = c * per + slot;
                if (i >= shown.Count) continue;
                var (club, avg) = shown[i];
                int place = 1 + _rankList.Count(x => x.Avg > avg + 1e-4f);
                Color band = Charts.Band(n <= 1 ? 0.5f : 1f - (place - 1f) / (n - 1f));
                if (club.Own) { e.style.backgroundColor = ClubTint.Ours.Wash(0.12f); Radius(e, 4); }
                var rk = Lbl(e, place.ToString(), 12, Muted);
                rk.style.width = 22; rk.style.flexShrink = 0; rk.style.unityTextAlign = TextAnchor.MiddleRight;
                var nm = Lbl(e, club.Name == "" ? "-" : club.Name, 12.5f, club.Own ? ClubTint.Ours.Ink : Soft, club.Own);
                nm.style.marginLeft = 8; nm.style.minWidth = 90; nm.style.flexShrink = 1;
                nm.style.overflow = Overflow.Hidden; nm.style.whiteSpace = WhiteSpace.NoWrap; nm.style.textOverflow = TextOverflow.Ellipsis;
                if (bars)
                {
                    nm.style.width = Mathf.Min(180f, colW * 0.42f);
                    var bar = new VisualElement();
                    bar.style.flexGrow = 1; bar.style.minWidth = 40; bar.style.flexShrink = 1;
                    bar.style.height = 6; bar.style.marginLeft = 10; bar.style.marginRight = 10;
                    bar.style.backgroundColor = Track; Radius(bar, 4);
                    var fill = new VisualElement();
                    fill.style.height = 6;
                    fill.style.width = new Length(Mathf.Clamp01((avg - 1f) / 19f) * 100f, LengthUnit.Percent);
                    fill.style.backgroundColor = band; Radius(fill, 4);
                    bar.Add(fill);
                    e.Add(bar);
                }
                else nm.style.flexGrow = 1;
                var vl = Lbl(e, avg.ToString("0.0"), 12.5f, band, true);
                vl.style.width = 40; vl.style.flexShrink = 0; vl.style.unityTextAlign = TextAnchor.MiddleRight;
            }
        }
    }

    private const float Pad = 8f;
    private static float XOf(Rect r, float v) => r.x + Pad + (r.width - 2 * Pad) * (Mathf.Clamp(v, 1f, 20f) - 1f) / 19f;

    // Axis numbers follow the strip width: placed again whenever the axis is laid out.
    private static readonly List<(VisualElement Axis, Label L, int V)> Ticks = new();
    private static void Place(VisualElement axis, Label l, int v) => Ticks.Add((axis, l, v));

    internal static void TickAxis()
    {
        if (Ticks.Count == 0) return;
        Ticks.RemoveAll(t => t.L.panel == null);
        foreach (var (axis, l, v) in Ticks)
        {
            float w = axis.layout.width;
            if (float.IsNaN(w) || w <= 0) continue;
            float x = XOf(new Rect(0, 0, w, 1), v) - 12f;
            if (Mathf.Abs(l.style.left.value.value - x) > 0.5f) l.style.left = x;
        }
    }

    private static void DrawStrip(Painter2D p, Rect r, (float V, bool Own)[] pts, float median)
    {
        float cy = r.center.y;
        // 0.7.84: the strip is as tall as its row: a club whose dot would sit on another's goes up or down from the line
        // (one step at a time, nearest first), so every club shows; ours stays on the line
        float reach = Mathf.Max(0f, r.height / 2f - 5f);
        p.strokeColor = Hex(Olr.Rule);
        p.lineWidth = 2;
        p.BeginPath(); p.MoveTo(new Vector2(XOf(r, 1), cy)); p.LineTo(new Vector2(XOf(r, 20), cy)); p.Stroke();
        p.strokeColor = new Color(1, 1, 1, 0.08f);
        p.lineWidth = 1;
        foreach (var v in new[] { 5f, 10f, 15f })
        {
            float x = XOf(r, v);
            p.BeginPath(); p.MoveTo(new Vector2(x, cy - 6)); p.LineTo(new Vector2(x, cy + 6)); p.Stroke();
        }
        Vector2? ownAt = null;
        foreach (var (v, own) in pts) if (own) ownAt = new Vector2(XOf(r, v), cy);
        var others = pts.Where(x => !x.Own).OrderBy(x => x.V).Select(x => XOf(r, x.V)).ToArray();
        var offs = Swarm.Offsets(others, reach, ownAt?.x);
        p.fillColor = new Color(0.54f, 0.58f, 0.65f, 0.7f);
        for (int i = 0; i < others.Length; i++)
        {
            p.BeginPath(); p.Arc(new Vector2(others[i], cy + offs[i]), Swarm.Dot, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
        }
        // the clubs' median, over the stacked dots
        float ah = Mathf.Min(Mathf.Max(9f, reach + 4f), r.height / 2f - 1f), ax = XOf(r, median);
        KeyFindings.Dotted(p, new Vector2(ax, cy - ah), new Vector2(ax, cy + ah), KeyFindings.MedianInk);
        if (ownAt.HasValue)
        {
            var c = ownAt.Value;
            p.fillColor = Deep;
            p.BeginPath(); p.Arc(c, 9f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
            p.fillColor = ClubTint.Ours.Mark;
            p.BeginPath(); p.Arc(c, 6.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
            p.strokeColor = Color.white;
            p.lineWidth = 1.5f;
            p.BeginPath(); p.Arc(c, 8.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
        }
    }

    private static Tip.Info StripTip(string title, List<(Club Club, float V)> figs, Guards.Mids all, Vector2 lp, Rect r)
    {
        if (figs.Count == 0) return null;
        var near = figs.Select(x => (x.Club, x.V, D: Mathf.Abs(XOf(r, x.V) - lp.x))).Where(x => x.D <= 7f).OrderBy(x => x.D).ToList();
        if (near.Count == 0) return null;
        float v0 = near[0].V;
        var here = figs.Where(x => Mathf.Abs(XOf(r, x.V) - XOf(r, v0)) <= 4f).OrderByDescending(x => x.Club.Own).ThenBy(x => x.Club.Name).ToList();
        var info = new Tip.Info { Title = title, Accent = here.Any(x => x.Club.Own) ? ClubTint.Ours.Mark : Hex(Olr.Mute) };
        foreach (var (c, v) in here.Take(6)) info.Row(c.Name == "" ? "-" : c.Name, v.ToString("0.0"), c.Own ? ClubTint.Ours.Ink : Text);
        if (here.Count > 6) info.Row($"and {here.Count - 6} more", "");
        info.Row("Median", all.Mid.ToString("0.0")).Row("Mean", all.Mean.ToString("0.0"));
        info.Note = $"Best three staff at it, out of 20.";
        return info;
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 30) yield break;
        yield return e;
        int n = e.hierarchy.childCount;
        for (int i = 0; i < n; i++)
        {
            var c = e.hierarchy[i];
            if (c == null || c.name == RootName) continue;
            foreach (var d in Walk(c, depth + 1)) yield return d;
        }
    }
}
