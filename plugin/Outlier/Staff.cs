using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Staff tabs (Nathan 13 Dec 21:06: "I want charts displaying my staff's proficiency against other teams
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

    private sealed class Dept
    {
        public string Key, Sub, Title;
        public (string Name, string Prop)[] Measures;
    }

    private static readonly Dept[] Depts =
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
        public readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();
        public float Started, Done = -1;
        public int Empties;   // 0.7.78: empty reads in a row before this one (spaces the next try)
        public bool TeamsKnown;
        public string OwnName = "";
    }

    private static VisualElement _drop, _cont, _root;
    private static Dept _dept;
    private static readonly Dictionary<string, Read> Cache = new();
    private static Read _cur;
    private static bool _built;
    private static float _next;
    private static int _notes;
    private static readonly List<object> Keep = new();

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
        _drop = dropdown;
        _cont = cont;
        _dept = null;
        _built = false;
        _next = 0;
        if (_notes++ < 30) Out.Line("staff: comparison panel seen");
    }

    public static void Tick(float now)
    {
        TickAxis();
        if (_cont == null || now < _next) return;
        _next = now + 0.1f;
        try
        {
            if (_cont.panel == null) { _cont = _drop = null; _root = null; _cur = null; return; }
            var d = WhichDept();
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
            _cur = rd;
            // 0.7.78 (code sweep 18 Dec): when Pump finished the read in this tick it cleared _built, and the old line
            // then built the LOADING view again and marked it built, so "Reading every club's staff…" stayed for good.
            // Now a read that finishes here goes straight on to the chart.
            if (rd.Done < 0) { Pump(rd, now); if (rd.Done < 0) { if (!_built) { Build(rd, loading: true); _built = true; } return; } }
            if (!_built || _root == null || _root.panel == null) { Build(rd, loading: false); _built = true; }
        }
        catch (Exception e) { if (_notes++ < 30) Out.Line("staff: " + e.Message); }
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

    // Two clubs a tick, so the reads are spread out.
    private static void Pump(Read rd, float now)
    {
        for (int k = 0; k < 2 && rd.ToAsk.Count > 0; k++) Ask(rd, rd.ToAsk.Dequeue());
        bool all = rd.TeamsKnown && rd.ToAsk.Count == 0 && rd.Clubs.All(c => c.ListDone && c.Got >= c.Want);
        bool late = now - rd.Started > 12f;
        if (!all && !late) return;
        rd.Done = now;
        Fm.Release(rd.Handles);
        foreach (var c in rd.Clubs) c.Own = c.Name != "" && c.Name == rd.OwnName;
        int people = rd.Clubs.Sum(c => c.People.Count);
        if (_notes++ < 30) Out.Line($"staff: {rd.D.Key} read in {now - rd.Started:0.0} s{(all ? "" : " (timed out)")}: {rd.Clubs.Count} clubs, {people} staff, ours '{rd.OwnName}' found {rd.Clubs.Any(c => c.Own)}");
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
            c.ListDone = true;
        }));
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
            _root.style.marginTop = 14;
            _root.style.paddingLeft = 14; _root.style.paddingRight = 14; _root.style.paddingTop = 12; _root.style.paddingBottom = 12;
            _root.style.backgroundColor = Hex(0x141B24);
            Border(_root, 1, Hex(0x2B3644));
            Radius(_root, 6);
            Tip.Font(_drop, _root);
            _cont.Add(_root);
        }
        _root.Clear();
        var d = rd.D;
        var head = Row(_root);
        head.style.alignItems = Align.Center;
        head.style.flexShrink = 0;
        var acc = new VisualElement();
        acc.style.width = 3; acc.style.height = 12; acc.style.marginRight = 8;
        acc.style.backgroundColor = Hex(0x9DB9DA);
        head.Add(acc);
        var cap = Lbl(head, "AGAINST THE LEAGUE", 11.5f, Muted);
        cap.style.letterSpacing = 1f;
        var sub = Lbl(_root, $"Each club's best three {d.Title} staff at each, out of 20. Hover a dot for the club.", 12, Muted);
        sub.style.marginTop = 4;
        sub.style.whiteSpace = WhiteSpace.Normal;

        if (loading || rd.Clubs.Count == 0)
        {
            Lbl(_root, loading ? "Reading every club's staff…" : "FM gave no clubs for this league.", 12.5f, Muted).style.marginTop = 14;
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
            float avg = figs.Average(x => x.V);

            var r = Row(_root);
            r.style.alignItems = Align.Center;
            r.style.height = 28;
            r.style.marginTop = m == 0 ? 10 : 0;
            r.style.borderTopWidth = m == 0 ? 0 : 1; r.style.borderTopColor = Hex(0x222C38);
            var nm = Lbl(r, d.Measures[m].Name, 12.5f, Soft);
            nm.style.width = 130; nm.style.flexShrink = 0;
            var strip = new VisualElement();
            strip.style.flexGrow = 1;
            strip.style.height = 24;
            strip.style.marginLeft = 6; strip.style.marginRight = 12;
            r.Add(strip);
            var pts = figs.Select(x => (x.V, x.Club.Own)).ToArray();
            Paint(strip, (p, rect) => DrawStrip(p, rect, pts, avg), Keep);
            string title = d.Measures[m].Name;
            var figsCopy = figs;
            Tip.Add(strip, (lp, rect) => StripTip(title, figsCopy, avg, lp, rect));
            var val = Lbl(r, own.Club == null ? "-" : own.V.ToString("0.0"), 13, own.Club == null ? Muted : band, true);
            val.style.width = 44; val.style.flexShrink = 0; val.style.unityTextAlign = TextAnchor.MiddleRight;
            var pl = Lbl(r, own.Club == null ? "" : $"{Tip.Ord(place)} of {figs.Count}", 12, own.Club == null ? Muted : band);
            pl.style.width = 72; pl.style.flexShrink = 0; pl.style.unityTextAlign = TextAnchor.MiddleRight;
        }
        // the scale under the strips
        var scale = Row(_root);
        scale.style.height = 16;
        scale.style.marginTop = 2;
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

    private static void DrawStrip(Painter2D p, Rect r, (float V, bool Own)[] pts, float avg)
    {
        float cy = r.center.y;
        p.strokeColor = Hex(0x2B3644);
        p.lineWidth = 2;
        p.BeginPath(); p.MoveTo(new Vector2(XOf(r, 1), cy)); p.LineTo(new Vector2(XOf(r, 20), cy)); p.Stroke();
        p.strokeColor = new Color(1, 1, 1, 0.08f);
        p.lineWidth = 1;
        foreach (var v in new[] { 5f, 10f, 15f })
        {
            float x = XOf(r, v);
            p.BeginPath(); p.MoveTo(new Vector2(x, cy - 6)); p.LineTo(new Vector2(x, cy + 6)); p.Stroke();
        }
        // league average
        p.strokeColor = new Color(1, 1, 1, 0.55f);
        p.lineWidth = 1.5f;
        float ax = XOf(r, avg);
        p.BeginPath(); p.MoveTo(new Vector2(ax, cy - 9)); p.LineTo(new Vector2(ax, cy + 9)); p.Stroke();
        foreach (var (v, own) in pts.OrderBy(x => x.Own))
        {
            var c = new Vector2(XOf(r, v), cy);
            if (own)
            {
                p.fillColor = Deep;
                p.BeginPath(); p.Arc(c, 9f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                p.fillColor = Pop;
                p.BeginPath(); p.Arc(c, 6.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
                p.strokeColor = Color.white;
                p.lineWidth = 1.5f;
                p.BeginPath(); p.Arc(c, 8.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Stroke();
            }
            else
            {
                p.fillColor = new Color(0.54f, 0.58f, 0.65f, 0.7f);
                p.BeginPath(); p.Arc(c, 4.5f, Angle.Degrees(0), Angle.Degrees(360)); p.Fill();
            }
        }
    }

    private static Tip.Info StripTip(string title, List<(Club Club, float V)> figs, float avg, Vector2 lp, Rect r)
    {
        if (figs.Count == 0) return null;
        var near = figs.Select(x => (x.Club, x.V, D: Mathf.Abs(XOf(r, x.V) - lp.x))).Where(x => x.D <= 7f).OrderBy(x => x.D).ToList();
        if (near.Count == 0) return null;
        float v0 = near[0].V;
        var here = figs.Where(x => Mathf.Abs(XOf(r, x.V) - XOf(r, v0)) <= 4f).OrderByDescending(x => x.Club.Own).ThenBy(x => x.Club.Name).ToList();
        var info = new Tip.Info { Title = title, Accent = here.Any(x => x.Club.Own) ? Pop : Hex(0x8A95A5) };
        foreach (var (c, v) in here.Take(6)) info.Row(c.Name == "" ? "-" : c.Name, v.ToString("0.0"), c.Own ? Pop : Text);
        if (here.Count > 6) info.Row($"and {here.Count - 6} more", "");
        info.Note = $"League average {avg:0.0}. Best three staff at it, out of 20.";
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
