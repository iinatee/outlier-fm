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

// Data Hub > Formation Analysis (Nathan 13 Dec 22:48: "Expand on it - customise it with outlier").
//
// Above each side's formations table (In Possession / Out Of Possession) the skin leaves a slot; here it
// becomes a ranked comparison of every formation we used (IP) or played against them with (OOP): minutes
// used, and clear-cut chances for (IP) or against (OOP) per 90 as a bar in band colours. The score is the
// formation's place among our formations with 90+ minutes (0 = worst, 100 = best; fewer chances against
// is better). Best and worst are flagged, hover shows every figure, and a click selects that formation in
// FM's table (FM's pitch preview follows). Figures are FM's own (the table's rows: FormationUsedMinutes,
// ChancesCreated, FormationStarted, FormationChancesFrequency).
internal static class Formations
{
    private sealed class F
    {
        public int Index;
        public string Name = "";
        public float Min = float.NaN, Ccc = float.NaN, Starts = float.NaN, Every = float.NaN, Pct = float.NaN;
        public float Per90 => Min > 0 && !float.IsNaN(Ccc) ? Ccc * 90f / Min : float.NaN;
        public int Score = -1;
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
        public float AskedAt = -1;
        public bool Built;
        public int Sel = -1;
        public readonly List<object> Keep = new();
        public readonly Dictionary<int, VisualElement> RowEls = new();
    }

    private static readonly Dictionary<IntPtr, Side> Sides = new();
    private static float _next;
    private static int _notes;
    private const float MinMinutes = 90f;

    public static void Slot(VisualElement slot, bool ip)
    {
        if (Sides.ContainsKey(slot.Pointer)) return;
        Sides[slot.Pointer] = new Side { Slot = slot, Ip = ip };
        _next = 0;
        if (_notes++ < 12) Out.Line($"formations: {(ip ? "IP" : "OOP")} slot found");
    }

    public static void Tick(float now)
    {
        if (Sides.Count == 0 || now < _next) return;
        _next = now + 0.4f;
        List<IntPtr> dead = null;
        foreach (var kv in Sides)
        {
            var s = kv.Value;
            if (s.Slot.panel == null) { (dead ??= new()).Add(kv.Key); continue; }
            try { Run(s, now); }
            catch (Exception e) { if (_notes++ < 12) Out.Line("formations: " + e.Message); }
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
            s.Src = ptr; s.Count = n; s.Built = false;
            Fm.Release(s.Handles);
            s.Rows.Clear();
            for (int i = 0; i < Math.Min(n, 16); i++)
            {
                var row = Fm.AsTyped(src[i]);
                var f = new F { Index = i };
                s.Rows.Add(f);
                if (row == null) continue;
                Slots.Text(s.Handles, row, new[] { "FormationName", "Name", "Formation", "Formation.Name" }, (t, _) => { f.Name = t; _next = 0; });
                Slots.Num(s.Handles, row, new[] { "FormationUsedMinutes" }, (v, _) => { f.Min = v; _next = 0; });
                Slots.Num(s.Handles, row, new[] { "ChancesCreated" }, (v, _) => { f.Ccc = v; _next = 0; });
                Slots.Num(s.Handles, row, new[] { "FormationStarted" }, (v, _) => f.Starts = v);
                Slots.Num(s.Handles, row, new[] { "FormationChancesFrequency" }, (v, _) => f.Every = v);
                Slots.Num(s.Handles, row, new[] { "FormationUsedPercentage" }, (v, _) => f.Pct = v);
            }
            s.AskedAt = now;
            return;
        }
        if (s.Built) return;
        bool all = s.Rows.All(f => f.Name != "" && !float.IsNaN(f.Min) && !float.IsNaN(f.Ccc));
        if (!all && now - s.AskedAt < 3f) return;
        s.Built = true;
        Build(s);
    }

    private static void Build(Side s)
    {
        var rows = s.Rows.Where(f => f.Name != "" || !float.IsNaN(f.Min)).ToList();
        var ok = rows.Where(f => f.Min >= MinMinutes && !float.IsNaN(f.Per90)).ToList();
        // Rank: IP more chances is better, OOP fewer is better.
        var ranked = s.Ip ? ok.OrderBy(f => f.Per90).ToList() : ok.OrderByDescending(f => f.Per90).ToList();   // worst first
        for (int i = 0; i < ranked.Count; i++) ranked[i].Score = ranked.Count == 1 ? 50 : Mathf.RoundToInt(100f * i / (ranked.Count - 1));
        var order = rows.OrderByDescending(f => f.Score).ThenByDescending(f => f.Min).ToList();
        float maxPer = ok.Count > 0 ? ok.Max(f => f.Per90) : 1f;
        if (maxPer <= 0) maxPer = 1f;
        float maxMin = rows.Count > 0 ? rows.Max(f => float.IsNaN(f.Min) ? 0 : f.Min) : 1f;
        if (maxMin <= 0) maxMin = 1f;

        var slot = s.Slot;
        slot.Clear();
        s.Keep.Clear();
        s.RowEls.Clear();
        slot.style.display = DisplayStyle.Flex;
        slot.style.flexShrink = 0;
        slot.style.marginBottom = 12;
        float h = 44 + 22 + order.Count * 26 + 18;
        slot.style.height = Mathf.Clamp(h, 120, 300);
        var box = Slots.Box(slot);
        box.style.flexGrow = 1;
        Tip.Font(s.Table ?? slot, box);

        var head = Row(box);
        head.style.alignItems = Align.Center;
        head.style.marginBottom = 6;
        var cap = Lbl(head, "FORMATIONS COMPARED", 11, Muted, true);
        cap.style.letterSpacing = 1.2f;
        cap.style.marginRight = 12;
        Fill(Lbl(head, s.Ip ? "Clear-cut chances created per 90 minutes, best first" : "Clear-cut chances conceded per 90 minutes, best (fewest) first", 12, Soft));

        var colHead = Row(box);
        colHead.style.height = 20;
        colHead.style.alignItems = Align.Center;
        colHead.style.borderBottomWidth = 1; colHead.style.borderBottomColor = Line;
        Head(colHead, "FORMATION", 120, false);
        Head(colHead, "MINUTES", 0, false).style.flexGrow = 0.8f;
        Head(colHead, s.Ip ? "CHANCES FOR / 90" : "CHANCES AGAINST / 90", 0, false).style.flexGrow = 1.4f;
        Head(colHead, "SCORE", 64, true);

        var best = ranked.Count > 1 ? ranked[^1] : null;
        var worst = ranked.Count > 1 ? ranked[0] : null;
        foreach (var f in order)
        {
            bool rated = f.Score >= 0;
            var col = rated ? Band(f.Score) : Muted;
            var r = Row(box);
            r.style.height = 26;
            r.style.alignItems = Align.Center;
            r.style.borderBottomWidth = 1; r.style.borderBottomColor = Hex(0x1C2530);
            KeyFindings.Radius(r, 3);
            s.RowEls[f.Index] = r;

            var nameCell = Row(r);
            nameCell.style.width = 120; nameCell.style.flexShrink = 0; nameCell.style.alignItems = Align.Center;
            nameCell.style.paddingLeft = 6;
            var nm = Lbl(nameCell, f.Name == "" ? "-" : f.Name, 13, rated ? Text : Soft, true);
            if (f == best) Flag(nameCell, "BEST", Hex(0x4ED67E));
            else if (f == worst) Flag(nameCell, "WORST", Hex(0xE07B39));

            var minCell = Row(r);
            minCell.style.flexGrow = 0.8f; minCell.style.flexBasis = 0; minCell.style.alignItems = Align.Center; minCell.style.paddingRight = 14;
            var mt = Slots.Bar(minCell, float.IsNaN(f.Min) ? 0 : f.Min / maxMin, Hex(0x5B6B7E), 6, Track);
            mt.style.flexGrow = 1;
            var ml = Lbl(minCell, float.IsNaN(f.Min) ? "-" : f.Min.ToString("#,0", CultureInfo.InvariantCulture) + "'", 12, Soft);
            ml.style.width = 58; ml.style.unityTextAlign = TextAnchor.MiddleRight;

            var perCell = Row(r);
            perCell.style.flexGrow = 1.4f; perCell.style.flexBasis = 0; perCell.style.alignItems = Align.Center; perCell.style.paddingRight = 10;
            var pb = Slots.Bar(perCell, float.IsNaN(f.Per90) ? 0 : f.Per90 / maxPer, rated ? col : Hex(0x3A4656), 10, Track);
            pb.style.flexGrow = 1;
            var pl = Lbl(perCell, float.IsNaN(f.Per90) ? "-" : f.Per90.ToString("0.00", CultureInfo.InvariantCulture), 13, rated ? col : Muted, true);
            pl.style.width = 52; pl.style.unityTextAlign = TextAnchor.MiddleRight;

            var sc = Lbl(r, rated ? f.Score.ToString(CultureInfo.InvariantCulture) : "few mins", rated ? 13 : 11, rated ? col : Muted, rated);
            sc.style.width = 64; sc.style.unityTextAlign = TextAnchor.MiddleRight; sc.style.paddingRight = 6;

            var ff = f;
            Slots.Click(r, () => Select(s, ff.Index), s.Keep);
            Tip.Hot(r, Color.clear, Hex(0x1D2734), Color.clear, Color.clear);
            Tip.Add(r, (_, __) => TipFor(s, ff, ranked.Count, ranked.IndexOf(ff)));
        }
        var note = Lbl(box, $"Score = place among your formations with {MinMinutes:0}+ minutes (100 best, 0 worst). Click a row to show it on the pitch.", 11, Muted);
        note.style.marginTop = 6;
        note.style.whiteSpace = WhiteSpace.Normal;
        Highlight(s);
        Fade.In(box, 0.2f, 0.2f);
        if (_notes++ < 12) Out.Line($"formations: {(s.Ip ? "IP" : "OOP")} chart, {order.Count} formations ({ok.Count} with {MinMinutes:0}+ min): " +
            string.Join(", ", order.Take(5).Select(f => $"{f.Name} {f.Min:0}' {f.Ccc:0} ccc")));
    }

    private static Label Head(VisualElement row, string t, float w, bool right)
    {
        var l = Lbl(row, t, 10.5f, Muted, true);
        l.style.letterSpacing = 0.8f;
        if (w > 0) { l.style.width = w; l.style.flexShrink = 0; } else l.style.flexBasis = 0;
        l.style.paddingLeft = 6; l.style.paddingRight = 6;
        if (right) l.style.unityTextAlign = TextAnchor.MiddleRight;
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

    private static Tip.Info TipFor(Side s, F f, int n, int rankFromWorst)
    {
        var i = new Tip.Info { Title = f.Name, Accent = f.Score >= 0 ? Band(f.Score) : Muted };
        i.Row("Minutes used", float.IsNaN(f.Min) ? "-" : f.Min.ToString("#,0", CultureInfo.InvariantCulture));
        if (!float.IsNaN(f.Starts)) i.Row("Matches started in it", f.Starts.ToString("0", CultureInfo.InvariantCulture));
        if (!float.IsNaN(f.Pct)) i.Row("Share of minutes", f.Pct.ToString("0", CultureInfo.InvariantCulture) + "%");
        i.Row(s.Ip ? "Clear-cut chances for" : "Clear-cut chances against", float.IsNaN(f.Ccc) ? "-" : f.Ccc.ToString("0", CultureInfo.InvariantCulture));
        if (f.Score >= 0) i.Row("Per 90 minutes", f.Per90.ToString("0.00", CultureInfo.InvariantCulture), Band(f.Score));
        if (!float.IsNaN(f.Every) && f.Every > 0) i.Row(s.Ip ? "One created every" : "One conceded every", f.Every.ToString("0", CultureInfo.InvariantCulture) + " min");
        if (f.Score >= 0) i.Row("Score", $"{f.Score} / 100 ({Tip.Ord(n - rankFromWorst)} of {n})", Band(f.Score));
        i.Note = f.Score >= 0 ? "Score: place among your formations with 90+ minutes." : "Under 90 minutes: too few to rate.";
        return i;
    }

    private static void Select(Side s, int index)
    {
        try
        {
            s.Table?.ListElement?.SetSelection(index);
            s.Sel = index;
            Highlight(s);
            if (_notes++ < 12) Out.Line($"formations: row {index} selected in FM's table");
        }
        catch (Exception e) { if (_notes++ < 12) Out.Line("formations: select failed: " + e.Message); }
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
