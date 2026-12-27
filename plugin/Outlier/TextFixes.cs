using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using SI.Core;
using UnityEngine.UIElements;

namespace Outlier;

// Small FM text fixes found by Gate's A5 audit (v1.0, 14 Dec). Run from the census walk (every shown element, on
// each walk); each check is a cheap string test first. Logged as "textfix:".
//  * A1214-D11: Youth Setup's B Team tile reads "Average Age 0 years old": FM's team.AverageAge is 0 for the B team
//    (the U19 tile, same template, is right). The plugin averages the ages of the tile's team.Players and writes
//    that figure instead. Nothing is written if the ages can't be read.
//  * A1214-D12: Data Hub header "Eredivisie(2nd)": a league position glued to the name gets its space back.
internal static class TextFixes
{
    private static readonly Regex Glued = new(@"([^\s(])(\(\d+(st|nd|rd|th)\))", RegexOptions.Compiled);
    private static readonly Regex Pos = new(@"^\(\d+(st|nd|rd|th)\)$", RegexOptions.Compiled);
    private static readonly Dictionary<IntPtr, string> Ages = new();      // team value pointer -> "21"
    private static readonly HashSet<IntPtr> Asked = new();
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 12) Out.Line("textfix: " + s); }

    // 0.7.80: the census hands over the text element and its text, read once for all its checks
    public static void Notice(TextElement te, string raw)
    {
        if (te == null || string.IsNullOrEmpty(raw) || raw.Length > 200) return;
        // A1214-D12 attempt 2 (dump B31-d12-pos): "(2nd)" is its own SIText (#text5) after the league link, margin 0.
        if (raw.Length <= 8 && raw[0] == '(' && Pos.IsMatch(raw))
        {
            var par = te.hierarchy.parent;
            int idx = par == null ? -1 : par.hierarchy.IndexOf(te);
            if (idx > 0 && te.resolvedStyle.marginLeft < 2f) { te.style.marginLeft = 5; Note($"league position '{raw}' spaced from #{par.hierarchy[idx - 1].name}"); }
            return;
        }
        if (raw.IndexOf('(') >= 0 && (raw.Contains("st)") || raw.Contains("nd)") || raw.Contains("rd)") || raw.Contains("th)")))
        {
            string f = Glued.Replace(raw, "$1 $2");
            if (f != raw) { te.text = f; Note($"league position spaced: '{Dump.Plain(f)}'"); }
            return;
        }
        if (raw.EndsWith("/90 Minutes", StringComparison.Ordinal) && te.ClassListContains("olr-ps-chip-text")) { te.text = MenuFacts.Per90(raw) ?? raw; return; }   // the stat picker: one line a name
        if (raw.StartsWith("Select a player to view their individual training", StringComparison.OrdinalIgnoreCase)) { FirstRow(te); return; }
        if (raw.Length < 20 && raw.StartsWith("0 ") && raw.EndsWith(" old", StringComparison.OrdinalIgnoreCase)) Age(te, raw);
    }

    // A1214-S33/E5 (Gate A5, coordinator 15:22): Training > Individual Training shows an empty "Select a player ..."
    // pane until a row is clicked. While that pane is showing (so nothing is selected), the first row of the
    // screen's player table is selected, once per pane instance: a choice the user makes, including clearing
    // the selection later, is never overridden. Logged as "textfix: individual training: ...".
    private static readonly HashSet<IntPtr> Selected = new();
    private static void FirstRow(TextElement pane)
    {
        if (pane.layout.width < 100 || !Selected.Add(pane.Pointer)) return;
        if (Selected.Count > 50) { Selected.Clear(); Selected.Add(pane.Pointer); }
        SI.Bindable.StreamedListView table = null;
        var a = pane.hierarchy.parent;
        for (int up = 0; up < 16 && a != null && table == null; up++, a = a.hierarchy.parent) table = Find(a, 0);
        if (table == null) { Note("individual training: empty pane, but no player table found near it"); return; }
        try
        {
            var le = table.ListElement;
            int rows = 0;
            try { rows = Fm.N(table.SourceData?.TryCast<Il2CppSystem.Collections.IList>()); } catch { }
            if (le == null) { Note("individual training: table has no list element"); return; }
            le.SetSelection(0);
            Note($"individual training: nothing selected, first row selected ({rows} rows)");
        }
        catch (Exception e) { Note("individual training: select failed: " + e.Message); }
    }

    private static SI.Bindable.StreamedListView Find(VisualElement e, int d)
    {
        if (e == null || d > 18) return null;
        if (e.resolvedStyle.display == DisplayStyle.None) return null;
        var t = e.TryCast<SI.Bindable.StreamedListView>();
        if (t != null) return t;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var r = Find(e.hierarchy[i], d + 1); if (r != null) return r; }
        return null;
    }

    internal static void NewSave() { Ages.Clear(); Asked.Clear(); Fm.Release(Handles); }

    private static void Age(TextElement te, string raw)
    {
        var team = Fm.Context(te, "team", out _, true) ?? Fm.Context(te, "reportcontextteam", out _, true);
        if (team == null) { Note("average age 0: no team on the tile"); return; }
        IntPtr key = team.Pointer;
        if (Ages.TryGetValue(key, out var a)) { te.text = a + raw.Substring(1); return; }
        if (!Asked.Add(key)) return;
        Handles.Add(Fm.Request(team, "Players", v =>
        {
            var l = Fm.AsList(v);
            int n = Math.Min(Fm.N(l), 120);
            if (n == 0) { Note("average age 0: the team's player list is empty; left as FM shows it"); return; }
            var ages = new List<double>();
            int answered = 0;
            for (int i = 0; i < n; i++)
            {
                var p = Fm.AsTyped(l[i]);
                if (p == null) { answered++; continue; }
                Handles.Add(Fm.Request(p, "Age", av =>
                {
                    answered++;
                    var x = Fm.Num(av);
                    if (x != null && x.Value > 10 && x.Value < 60) ages.Add(x.Value);
                    if (answered == n && ages.Count > 0)
                    {
                        double sum = 0; foreach (var y in ages) sum += y;
                        string s = Math.Round(sum / ages.Count).ToString("0");
                        Ages[key] = s;
                        // 0.7.80 (code review): written here, on the answer, not on the census's next look at the tile
                        // (a still screen is now walked only every 30-40 s); a tile FM has since changed is left alone
                        bool put = false;
                        try
                        {
                            var cur = te.panel != null ? te.text ?? "" : "";
                            if (cur.Length < 20 && cur.StartsWith("0 ") && cur.EndsWith(" old", StringComparison.OrdinalIgnoreCase)) { te.text = s + cur.Substring(1); put = true; }
                        }
                        catch { }
                        Note($"average age 0 (FM's team.AverageAge) -> {s}, from {ages.Count} of {n} players{(put ? "" : "; the tile no longer shows it")}");
                        Fm.Release(Handles);
                    }
                }));
            }
        }));
    }
}
