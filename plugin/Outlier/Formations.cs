using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// Data Hub > Formation Analysis (Nathan 13 Dec 22:48 "Expand on it - customise it with outlier";
// 23:08 "should be more than just chances per 90. More will be available, just not exposed. If not,
// create it.").
//
// Above each side's formations table (In Possession / Out Of Possession) the skin leaves a slot; it becomes
// a multi-measure comparison of every formation: minutes (and share), matches started in it, games,
// clear-cut chances for (IP) / against (OOP) in total, per 90 and one-every-N-minutes, plus every further
// per-formation figure FM holds on the row but doesn't show. Those are found at run time: every property
// name FM registers that sounds like a football figure (goals, xG, shots, points, wins, possession,
// conceded...) is asked of the first formation row once; the ones that answer with a number become columns
// for all rows (logged as "formations: hidden figure"). Rated measures are band coloured by the formation's
// place among ours with 90+ minutes (100 best, 0 worst; fewer is better for anything conceded/against);
// the score is the mean of those places. Best and worst flagged, hover shows every figure, click selects
// the row in FM's table (FM's pitch preview follows).
//
// The same probe is run once on the team's match lists (previous fixtures, recent form) and logs what a
// past match carries ("formations: match record"), so per-formation results built from match history can
// follow where FM keeps the formation per match.
internal static class Formations
{
    private sealed class F
    {
        public int Index;
        public TypedValue Src;
        public string Name = "";
        public float Min = float.NaN, Ccc = float.NaN, Starts = float.NaN, Every = float.NaN, Pct = float.NaN, Games = float.NaN, Used = float.NaN;
        public readonly Dictionary<string, float> Extra = new();
        public float Per90 => Min > 0 && !float.IsNaN(Ccc) ? Ccc * 90f / Min : float.NaN;
        public int Score = -1;
        public readonly Dictionary<string, int> Places = new();
    }

    private sealed class M
    {
        public string Key, Head, Tip;
        public Func<F, float> Get;
        public int Dir;        // 1 higher better, -1 lower better, 0 not rated
        public string Fmt = "0";
        public float W = 70;
        public string Suffix = "";
        public string Chip;
        public string Short => Chip ?? Tip;
    }

    private sealed class Side
    {
        public VisualElement Slot;
        public bool Ip;
        public StreamedListView Table;
        public IntPtr Src;
        public int Count = -1;
        public readonly List<F> Rows = new();
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
        public float AskedAt = -1, ExtraAt = -1;
        public bool Built, ExtraAsked;
        public int Sel = -1;
        public readonly List<object> Keep = new();
        public readonly Dictionary<int, VisualElement> RowEls = new();
    }

    private static readonly Dictionary<IntPtr, Side> Sides = new();
    private static float _next;
    private static int _notes;
    private const float MinMinutes = 90f;

    // Hidden per-formation figures found on the row (name -> answered on the probe row).
    private static readonly HashSet<string> Known = new()
    {
        "FormationUsedMinutes", "ChancesCreated", "FormationStarted", "FormationChancesFrequency", "FormationUsedPercentage",
        "FormationTotalGames", "FormationTotalUsedOrFaced",
    };
    private static List<string> _candidates;
    private static readonly Dictionary<string, float> Found = new();
    private static bool _probed, _matchProbed, _matchListDone;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> ProbeHandles = new();

    public static void Slot(VisualElement slot, bool ip)
    {
        if (Sides.ContainsKey(slot.Pointer)) return;
        Sides[slot.Pointer] = new Side { Slot = slot, Ip = ip };
        _next = 0;
        if (_notes++ < 30) Out.Line($"formations: {(ip ? "IP" : "OOP")} slot found");
    }

    public static void Tick(float now)
    {
        if (Sides.Count == 0 || now < _next) return;
        _next = now + 0.4f;
        if (ProbeHandles.Count > 0 && _probed && now - _probeAt > 10f) Fm.Release(ProbeHandles);
        List<IntPtr> dead = null;
        foreach (var kv in Sides)
        {
            var s = kv.Value;
            if (s.Slot.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
            try { Run(s, now); }
            catch (Exception e) { if (_notes++ < 30) Out.Line("formations: " + e.Message); }
        }
        if (dead != null) foreach (var k in dead) { Fm.Release(Sides[k].Handles); Sides.Remove(k); }
    }

    private static void Run(Side s, float now)
    {
        if (s.Table == null || s.Table.panel == null)
        {
            s.Table = Slots.TableNear(s.Slot);
            if (s.Table == null) return;
        }
        Il2CppSystem.Collections.IList src = null;
        try { src = s.Table.SourceData; } catch { }
        int n = Fm.N(src);
        IntPtr ptr = src == null ? IntPtr.Zero : src.Pointer;
        if (n == 0)
        {
            if (s.Count != 0) { s.Count = 0; s.Slot.Clear(); s.Slot.style.height = StyleKeyword.Null; s.Slot.style.display = DisplayStyle.None; }
            return;
        }
        if (ptr != s.Src || n != s.Count)
        {
            s.Src = ptr; s.Count = n; s.Built = false; s.ExtraAsked = false;
            Fm.Release(s.Handles);
            s.Rows.Clear();
            for (int i = 0; i < Math.Min(n, 16); i++)
            {
                var row = Fm.AsTyped(src[i]);
                var f = new F { Index = i, Src = row };
                s.Rows.Add(f);
                if (row == null) continue;
                AskName(s.Handles, row, f, i == 0);
                Slots.Num(s.Handles, row, new[] { "FormationUsedMinutes" }, (v, _) => { f.Min = v; _next = 0; });
                Slots.Num(s.Handles, row, new[] { "ChancesCreated" }, (v, _) => { f.Ccc = v; _next = 0; });
                Slots.Num(s.Handles, row, new[] { "FormationStarted" }, (v, _) => f.Starts = v);
                Slots.Num(s.Handles, row, new[] { "FormationChancesFrequency" }, (v, _) => f.Every = v);
                Slots.Num(s.Handles, row, new[] { "FormationUsedPercentage" }, (v, _) => f.Pct = v);
                Slots.Num(s.Handles, row, new[] { "FormationTotalGames" }, (v, _) => f.Games = v);
                Slots.Num(s.Handles, row, new[] { "FormationTotalUsedOrFaced" }, (v, _) => f.Used = v);
            }
            s.AskedAt = now;
            if (!_probed && s.Rows.Count > 0 && s.Rows[0].Src != null) Probe(s.Rows[0].Src, now);
            if (!_matchProbed) ProbeMatches(s.Slot);
            return;
        }
        // Hidden figures found on the probe row: ask every row for them once.
        if (!s.ExtraAsked && _probed && now - _probeAt > 3f)
        {
            s.ExtraAsked = true;
            foreach (var name in Found.Keys.ToList())
                foreach (var f in s.Rows)
                {
                    if (f.Src == null) continue;
                    var ff = f; var nm = name;
                    Slots.Num(s.Handles, f.Src, new[] { nm }, (v, _) => { ff.Extra[nm] = v; s.Built = false; _next = 0; });
                }
            s.ExtraAt = now;
            s.Built = false;
        }
        if (s.Built) return;
        bool all = s.Rows.All(f => f.Name != "" && !float.IsNaN(f.Min) && !float.IsNaN(f.Ccc));
        if (!all && now - s.AskedAt < 3f) return;
        if (s.ExtraAsked && Found.Count > 0 && now - s.ExtraAt < 1.5f) return;
        s.Built = true;
        Build(s);
    }

    private static readonly string[] NamePaths = { "FormationName", "FormationNameNoWords", "Formation.FormationName", "Formation.Name", "Name", "FormationType", "Formation" };

    private static void AskName(List<(Bindings.Key, Bindings.ValueChangedCallback)> handles, TypedValue row, F f, bool log)
    {
        int best = int.MaxValue;
        for (int k = 0; k < NamePaths.Length; k++)
        {
            int rank = k; var path = NamePaths[k];
            handles.Add(Fm.Request(row, path, v =>
            {
                if (v == null) return;
                string t = null;
                try { t = Fm.Text(v.AsString() ?? ""); } catch { }
                if (log && _notes++ < 40) Out.Line($"formations: name path {path} -> '{t}' ({Fm.Cls(v.Get())})");
                if (string.IsNullOrWhiteSpace(t) || t.StartsWith("FM.") || t.StartsWith("SI.") || t.StartsWith("Il2Cpp") || rank >= best) return;
                if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) return;
                if (t.StartsWith("Formation") && t.Length > 9 && char.IsDigit(t[9])) t = Pretty(t.Substring(9));
                best = rank; f.Name = t; _next = 0;
                foreach (var sd in Sides.Values) if (sd.Rows.Contains(f)) sd.Built = false;
            }));
        }
    }

    // Enum names like "4231DMWide" -> "4-2-3-1 DM Wide".
    private static string Pretty(string e)
    {
        int k = 0;
        while (k < e.Length && char.IsDigit(e[k])) k++;
        var digits = string.Join("-", e.Substring(0, k).ToCharArray());
        var rest = Nice(e.Substring(k)).Replace("D M", "DM").Replace("A M", "AM").Replace("W B", "WB").Replace("S W", "SW").Replace("F B", "FB");
        return (digits + " " + rest).Trim();
    }

    // ---- finding figures FM holds but doesn't show ------------------------------------------------------

    private static float _probeAt;
    private static readonly Regex Stat = new(
        "(Goal|Expected|Xg|XG|Shot|Points|Won|Drawn|Lost|Wins|Draws|Defeats|Losses|Possession|Conceded|Against|CleanSheet|Result|Tackle|Press|Interception|Cross|Dribble|Header|Corner|Foul|Card|Offside|Save|Pass|Chance)",
        RegexOptions.Compiled);

    private static List<string> Candidates()
    {
        if (_candidates != null) return _candidates;
        _candidates = new List<string>();
        try
        {
            var set = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance;
            foreach (var kv in set.m_idToInfo)
            {
                var name = kv.Value?.Name;
                if (string.IsNullOrEmpty(name) || name.Length > 40 || name.StartsWith("Debug") || name.Contains("String") || name.Contains("Tooltip")
                    || name.Contains("Dropdown") || name.Contains("List") || name.Contains("Label") || name.Contains("Text") || Known.Contains(name)) continue;
                if (Stat.IsMatch(name)) _candidates.Add(name);
            }
        }
        catch (Exception e) { Out.Line("formations: property names unreadable: " + e.Message); }
        _candidates.Sort(StringComparer.Ordinal);
        if (_candidates.Count > 700) _candidates = _candidates.Take(700).ToList();
        Out.Line($"formations: {_candidates.Count} candidate figure names to try");
        return _candidates;
    }

    private static void Probe(TypedValue row, float now)
    {
        _probed = true;
        _probeAt = now;
        foreach (var name in Candidates())
        {
            var nm = name;
            ProbeHandles.Add(Fm.Request(row, nm, v =>
            {
                if (v == null || Found.ContainsKey(nm)) return;
                var x = Fm.Num(v);
                if (x == null || double.IsNaN(x.Value) || double.IsInfinity(x.Value)) return;
                Found[nm] = (float)x.Value;
                if (Found.Count <= 40) Out.Line($"formations: hidden figure on the formation row: {nm} = {x.Value:0.###}");
                _next = 0;
            }));
        }
        Out.Line("formations: asked the first formation row for every candidate figure");
    }

    // Match lists on the team: what does a past match carry? (logged only)
    private static void ProbeMatches(VisualElement slot)
    {
        _matchProbed = true;
        var team = Fm.Context(slot, "team", out var where);
        if (team == null) { Out.Line("formations: no team for the match-history probe"); return; }
        int lines = 0;
        foreach (var path in new[] { "PreviousFixtures", "RecentFormFixtures", "LastFiveMatchesForm.LastFiveMatchesList", "Fixtures", "Results", "TeamReportLastTactic", "MostUsedFormation" })
        {
            var p = path;
            ProbeHandles.Add(Fm.Request(team, p, v =>
            {
                if (v == null) return;
                var list = Fm.AsList(v);
                int n = Fm.N(list);
                string s = null;
                try { s = Fm.Text(v.AsString() ?? ""); } catch { }
                Out.Line($"formations: team.{p} -> {(list != null ? n + " items" : "'" + s + "'")} ({Fm.Cls(v.Get())})");
                if (n == 0 || _matchListDone) return;
                _matchListDone = true;
                var first = Fm.AsTyped(list[0]);
                if (first == null) return;
                foreach (var name in Candidates().Concat(new[] { "Formation", "Tactic", "Tactic.Formation", "HomeTeam.Name", "AwayTeam.Name", "Date", "Score", "Result", "HomeGoals", "AwayGoals" }))
                {
                    var nm = name;
                    ProbeHandles.Add(Fm.Request(first, nm, mv =>
                    {
                        if (mv == null || lines >= 60) return;
                        string t = null;
                        try { t = Fm.Text(mv.AsString() ?? ""); } catch { }
                        if (string.IsNullOrEmpty(t) || t.StartsWith("FM.") && !t.Contains("Formation")) return;
                        lines++;
                        Out.Line($"formations: match record ({p}[0]).{nm} = {(t.Length > 60 ? t.Substring(0, 60) : t)}");
                    }));
                }
            }));
        }
    }

    // ---- the view ------------------------------------------------------------------------------------

    private static string Nice(string prop)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < prop.Length; i++)
        {
            char c = prop[i];
            if (i > 0 && char.IsUpper(c) && (char.IsLower(prop[i - 1]) || i + 1 < prop.Length && char.IsLower(prop[i + 1]))) sb.Append(' ');
            sb.Append(c);
        }
        return sb.ToString().Replace("Per 90", "/90").Replace("Percentage", "%");
    }

    private static int DirOf(string prop)
    {
        if (Regex.IsMatch(prop, "Against|Conceded|Lost|Defeat|Losses|Foul|Card|Offside")) return -1;
        if (Regex.IsMatch(prop, "Goal|Expected|Xg|XG|Shot|Points|Won|Win|Possession|CleanSheet|Chance|Pass|Tackle|Interception|Press|Save")) return 1;
        return 0;
    }

    private static List<M> Measures(Side s, List<F> rows)
    {
        var ms = new List<M>
        {
            new M { Key = "starts", Head = "STARTS", Get = f => f.Starts, Dir = 0, W = 62, Tip = "Matches started in it" },
            new M { Key = "games", Head = "GAMES", Get = f => f.Games, Dir = 0, W = 62, Tip = "Games it was used in" },
            new M { Key = "ccc", Head = s.Ip ? "CCC FOR" : "CCC AGST", Get = f => f.Ccc, Dir = 0, W = 72, Tip = s.Ip ? "Clear-cut chances for" : "Clear-cut chances against" },
            new M { Key = "ccc90", Head = "CCC /90", Get = f => f.Per90, Dir = s.Ip ? 1 : -1, Fmt = "0.00", W = 72, Tip = s.Ip ? "Clear-cut chances for per 90" : "Clear-cut chances against per 90", Chip = s.Ip ? "Chances created /90" : "Chances conceded /90" },
            new M { Key = "every", Head = "1 EVERY", Get = f => f.Every > 0 ? f.Every : f.Ccc > 0 && f.Min > 0 ? f.Min / f.Ccc : float.NaN, Dir = 0, W = 78, Suffix = "'", Tip = s.Ip ? "One clear-cut chance created every" : "One clear-cut chance conceded every" },
        };
        foreach (var name in Found.Keys.OrderBy(k => k))
        {
            if (!rows.Any(f => f.Extra.ContainsKey(name))) continue;
            bool rate = Regex.IsMatch(name, "Per90|Percentage|Ratio|Average|Possession|Rate");
            int dir = DirOf(name);
            var nm = name;
            if (rate)
                ms.Add(new M { Key = nm, Head = Nice(nm).ToUpperInvariant(), Get = f => f.Extra.TryGetValue(nm, out var v) ? v : float.NaN, Dir = dir, Fmt = "0.##", W = 86, Tip = Nice(nm) });
            else
            {
                ms.Add(new M { Key = nm, Head = Nice(nm).ToUpperInvariant(), Get = f => f.Extra.TryGetValue(nm, out var v) ? v : float.NaN, Dir = 0, Fmt = "0.##", W = 76, Tip = Nice(nm) });
                if (dir != 0)
                    ms.Add(new M { Key = nm + "/90", Head = (Nice(nm) + " /90").ToUpperInvariant(), Get = f => f.Extra.TryGetValue(nm, out var v) && f.Min > 0 ? v * 90f / f.Min : float.NaN, Dir = dir, Fmt = "0.00", W = 86, Tip = Nice(nm) + " per 90", Chip = Nice(nm) + " /90" });
            }
        }
        return ms;
    }

    // Which measure the bars show, per side (Nathan 23:12: richer, but shown cleanly, not crammed).
    private static readonly Dictionary<bool, string> Shown = new();

    private static void Build(Side s)
    {
        var rows = s.Rows.Where(f => f.Name != "" || !float.IsNaN(f.Min)).ToList();
        var ok = rows.Where(f => f.Min >= MinMinutes).ToList();
        var ms = Measures(s, rows);
        foreach (var f in rows) { f.Places.Clear(); f.Score = -1; }
        foreach (var m in ms.Where(m => m.Dir != 0))
        {
            var vals = ok.Where(f => !float.IsNaN(m.Get(f))).ToList();
            if (vals.Count < 2) { foreach (var f in vals) f.Places[m.Key] = 50; continue; }
            var worstFirst = m.Dir > 0 ? vals.OrderBy(m.Get).ToList() : vals.OrderByDescending(m.Get).ToList();
            for (int i = 0; i < worstFirst.Count; i++) worstFirst[i].Places[m.Key] = Mathf.RoundToInt(100f * i / (worstFirst.Count - 1));
        }
        foreach (var f in ok) if (f.Places.Count > 0) f.Score = Mathf.RoundToInt((float)f.Places.Values.Average());
        var ranked = ok.Where(f => f.Score >= 0).OrderBy(f => f.Score).ToList();
        var best = ranked.Count > 1 ? ranked[^1] : null;
        var worst = ranked.Count > 1 && ranked[0].Score < ranked[^1].Score ? ranked[0] : null;
        float maxMin = rows.Count > 0 ? rows.Max(f => float.IsNaN(f.Min) ? 0 : f.Min) : 1f;
        if (maxMin <= 0) maxMin = 1f;
        var rated = ms.Where(m => m.Dir != 0).ToList();
        if (!Shown.TryGetValue(s.Ip, out var shownKey) || rated.All(m => m.Key != shownKey)) shownKey = rated.Count > 0 ? rated[0].Key : null;
        var sm = rated.FirstOrDefault(m => m.Key == shownKey);
        var order = sm == null ? rows.OrderByDescending(f => f.Min).ToList()
            : rows.OrderByDescending(f => f.Places.TryGetValue(sm.Key, out var p) ? p : -1).ThenByDescending(f => float.IsNaN(f.Min) ? 0 : f.Min).ToList();
        float maxV = sm == null ? 1f : Mathf.Max(1e-4f, rows.Select(sm.Get).Where(v => !float.IsNaN(v)).DefaultIfEmpty(1f).Max());

        var slot = s.Slot;
        slot.Clear();
        s.Keep.Clear();
        s.RowEls.Clear();
        slot.style.display = DisplayStyle.Flex;
        slot.style.flexShrink = 0;
        slot.style.marginBottom = 12;
        slot.style.minWidth = 0;
        int shownRows = Math.Min(order.Count, 8);
        float h = 12 + 22 + (rated.Count > 1 ? 30 : 0) + 20 + shownRows * 24 + 22 + 12;
        slot.style.height = h;
        // The panel sits absolutely inside the slot: its content never widens FM's column.
        var box = Slots.Box(slot);
        box.style.position = Position.Absolute;
        box.style.left = 0; box.style.right = 0; box.style.top = 0; box.style.bottom = 0;
        box.style.overflow = Overflow.Hidden;
        Tip.Font(s.Table ?? slot, box);

        var head = Row(box);
        head.style.alignItems = Align.Center;
        head.style.height = 22;
        var cap = Lbl(head, s.Ip ? "IN POSSESSION · FORMATIONS COMPARED" : "OUT OF POSSESSION · FORMATIONS COMPARED", 11, Muted, true);
        cap.style.letterSpacing = 1.1f;
        Fill(Lbl(head, "", 1, Muted));
        Lbl(head, $"{ok.Count} rated · {MinMinutes:0}+ min", 11, Muted);

        if (rated.Count > 1)
        {
            var chips = Row(box);
            chips.style.height = 30; chips.style.alignItems = Align.Center; chips.style.flexWrap = Wrap.NoWrap; chips.style.overflow = Overflow.Hidden;
            foreach (var m in rated)
            {
                var mk = m.Key;
                var b = ChipButton(chips, m.Short, m.Key == shownKey, () => { Shown[s.Ip] = mk; Build(s); }, s.Keep);
                b.style.marginLeft = 0; b.style.marginRight = 6; b.style.flexShrink = 0;
            }
        }

        var colHead = Row(box);
        colHead.style.height = 20;
        colHead.style.alignItems = Align.Center;
        colHead.style.borderBottomWidth = 1; colHead.style.borderBottomColor = Line;
        Cell(colHead, "FORMATION", 0, false, 10.5f, Muted, true).style.flexGrow = 1.1f;
        Cell(colHead, "MINUTES", 0, false, 10.5f, Muted, true).style.flexGrow = 0.9f;
        Cell(colHead, sm == null ? "" : sm.Short.ToUpperInvariant(), 0, false, 10.5f, Soft, true).style.flexGrow = 1.4f;
        Cell(colHead, "SCORE", 54, true, 10.5f, Text, true);
        for (int ci = 0; ci < colHead.childCount; ci++) { var l = colHead[ci]; if (ci < 3) l.style.flexBasis = 0; l.style.letterSpacing = 0.6f; }

        foreach (var f in order.Take(shownRows))
        {
            bool isRated = f.Score >= 0;
            var r = Row(box);
            r.style.height = 24; r.style.flexShrink = 0;
            r.style.alignItems = Align.Center;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Hex(0x1C2530);
            s.RowEls[f.Index] = r;

            var nameCell = Row(r);
            nameCell.style.flexGrow = 1.1f; nameCell.style.flexBasis = 0; nameCell.style.minWidth = 0; nameCell.style.alignItems = Align.Center; nameCell.style.paddingLeft = 6;
            var nl = Lbl(nameCell, f.Name == "" ? "Formation " + (f.Index + 1) : f.Name, 12.5f, isRated ? Text : Soft, true);
            nl.style.flexShrink = 1; nl.style.overflow = Overflow.Hidden; nl.style.textOverflow = TextOverflow.Ellipsis;
            if (f == best) Flag(nameCell, "BEST", Hex(0x4ED67E));
            else if (f == worst) Flag(nameCell, "WORST", Hex(0xE07B39));

            var minCell = Row(r);
            minCell.style.flexGrow = 0.9f; minCell.style.flexBasis = 0; minCell.style.minWidth = 0; minCell.style.alignItems = Align.Center; minCell.style.paddingLeft = 6; minCell.style.paddingRight = 10;
            var mt = Slots.Bar(minCell, float.IsNaN(f.Min) ? 0 : f.Min / maxMin, Hex(0x5B6B7E), 5, Track);
            mt.style.flexGrow = 1; mt.style.minWidth = 12;
            var ml = Lbl(minCell, float.IsNaN(f.Min) ? "-" : f.Min.ToString("#,0", CultureInfo.InvariantCulture) + "'", 11.5f, Soft);
            ml.style.width = 50; ml.style.flexShrink = 0; ml.style.unityTextAlign = TextAnchor.MiddleRight;

            var valCell = Row(r);
            valCell.style.flexGrow = 1.4f; valCell.style.flexBasis = 0; valCell.style.minWidth = 0; valCell.style.alignItems = Align.Center; valCell.style.paddingLeft = 6; valCell.style.paddingRight = 6;
            float v = sm == null ? float.NaN : sm.Get(f);
            bool has = sm != null && f.Places.TryGetValue(sm.Key, out var place);
            int pl = has ? f.Places[sm.Key] : -1;
            var col = pl >= 0 ? Band(pl) : Hex(0x3A4656);
            var vb = Slots.Bar(valCell, float.IsNaN(v) ? 0 : v / maxV, col, 8, Track);
            vb.style.flexGrow = 1; vb.style.minWidth = 12;
            var vl = Lbl(valCell, float.IsNaN(v) ? "-" : v.ToString(sm.Fmt, CultureInfo.InvariantCulture), 12.5f, pl >= 0 ? col : Muted, pl >= 0);
            vl.style.width = 46; vl.style.flexShrink = 0; vl.style.unityTextAlign = TextAnchor.MiddleRight;

            Cell(r, isRated ? f.Score.ToString(CultureInfo.InvariantCulture) : "–", 54, true, 13, isRated ? Band(f.Score) : Muted, isRated);

            var ff = f;
            Slots.Click(r, () => Select(s, ff.Index), s.Keep);
            Tip.Hot(r, Color.clear, Hex(0x1D2734), Color.clear, Color.clear);
            Tip.Add(r, (_, __) => TipFor(s, ff, ms, ranked.Count, ranked.IndexOf(ff)));
        }
        string more = order.Count > shownRows ? $"{order.Count - shownRows} more with fewer minutes. " : "";
        var note = Lbl(box, more + "Hover a row for every figure; click it to show it on the pitch. Score = mean place among your rated formations (100 best).", 10.5f, Muted);
        note.style.marginTop = 5;
        note.style.whiteSpace = WhiteSpace.NoWrap; note.style.overflow = Overflow.Hidden; note.style.textOverflow = TextOverflow.Ellipsis;
        Highlight(s);
        Fade.In(box, 0.18f, 0.3f);
        if (_notes++ < 30) Out.Line($"formations: {(s.Ip ? "IP" : "OOP")} view, {order.Count} formations ({ok.Count} with {MinMinutes:0}+ min), {rated.Count} rated measures ({Found.Count} hidden figures), showing {sm?.Short}: " +
            string.Join(", ", order.Take(4).Select(f => $"'{f.Name}' {f.Min:0}' st {f.Starts} g {f.Games} ccc {f.Ccc}")));
    }

    private static Label Cell(VisualElement row, string t, float w, bool right, float size, Color c, bool bold)
    {
        var l = Lbl(row, t, size, c, bold);
        if (w > 0) { l.style.width = w; l.style.flexShrink = 0; } else { l.style.minWidth = 0; l.style.flexShrink = 1; }
        l.style.paddingLeft = 6; l.style.paddingRight = 6;
        l.style.unityTextAlign = right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft;
        l.style.overflow = Overflow.Hidden;
        return l;
    }

    private static void Flag(VisualElement parent, string t, Color c)
    {
        var l = Lbl(parent, t, 9.5f, c, true);
        l.style.marginLeft = 6;
        l.style.paddingLeft = 4; l.style.paddingRight = 4; l.style.paddingTop = 1; l.style.paddingBottom = 1;
        KeyFindings.Border(l, 1, new Color(c.r, c.g, c.b, 0.6f));
        KeyFindings.Radius(l, 3);
        l.style.letterSpacing = 0.6f;
    }

    private static Tip.Info TipFor(Side s, F f, List<M> ms, int n, int rankFromWorst)
    {
        var i = new Tip.Info { Title = f.Name, Accent = f.Score >= 0 ? Band(f.Score) : Muted };
        i.Row("Minutes used", float.IsNaN(f.Min) ? "-" : f.Min.ToString("#,0", CultureInfo.InvariantCulture) + (float.IsNaN(f.Pct) ? "" : $" ({f.Pct:0}% of minutes)"));
        foreach (var m in ms)
        {
            float v = m.Get(f);
            if (float.IsNaN(v)) continue;
            string val = v.ToString(m.Fmt, CultureInfo.InvariantCulture) + (m.Suffix == "'" ? " min" : m.Suffix);
            if (f.Places.TryGetValue(m.Key, out var p)) i.Row(m.Tip, $"{val}  ·  {p} / 100", Band(p));
            else i.Row(m.Tip, val);
        }
        if (f.Score >= 0) i.Row("Score", $"{f.Score} / 100 ({Tip.Ord(n - rankFromWorst)} of {n})", Band(f.Score));
        i.Note = f.Score >= 0 ? "Places among your formations with 90+ minutes." : "Under 90 minutes: too few to rate.";
        return i;
    }

    private static void Select(Side s, int index)
    {
        try
        {
            s.Table?.ListElement?.SetSelection(index);
            s.Sel = index;
            Highlight(s);
            if (_notes++ < 30) Out.Line($"formations: row {index} selected in FM's table");
        }
        catch (Exception e) { if (_notes++ < 30) Out.Line("formations: select failed: " + e.Message); }
    }

    private static void Highlight(Side s)
    {
        foreach (var kv in s.RowEls)
        {
            bool on = kv.Key == s.Sel;
            kv.Value.style.borderLeftWidth = on ? 3 : 0;
            kv.Value.style.borderLeftColor = Pop;
        }
    }
}
