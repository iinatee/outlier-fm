using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// What each team instruction does to the tactic's Intensity (owner 29 Dec 2026: each one is to show plainly whether it raises or lowers it; "Build both as drawn": Fm Skin/screens/
// matchday-overhaul/v12-injury-intensity). On Tactics, Team Instructions, as on the match pages: an arrow before each choice that raises it (orange, up) or lowers it (green, down), two
// points for much, the word in the same colour; and beside the side's name over the pitch how many of its instructions do which.
// FM has no figure for one instruction, only the total. What counts is FM's own text about it (press, tempo, tackling): SetRule.Load.
//
// The choices are FM's lists (tactics.py, LOADS), filled when FM likes and again when it wants to: a few times a second it is looked whether they are still the ones that were marked. An
// arrow lies in a place of its own beside the word and is made once: a list filled anew gets the same ones. Read only. [Views] IntensityMarks. Log: "intensity:".
internal static class IntensityMarks
{
    private const string Part = "intensity", Switch = "OlrSides", Page = "OlrTeamInstructions", Total = "OlrIntensity";
    private const float Every = 0.12f, Early = 1.5f, Room = 17f, Wide = 10f;

    private sealed class Mark { public VisualElement El; public int Load; public uint Ink; }
    private sealed class Row { public IntPtr Of; public Mark M; public VisualElement In; public TextElement Word; public string Said; }
    private sealed class Listing { public string Name; public bool Ball, Steps; public VisualElement Root; public SIRadioGroup Radio; public int[] Loads = Array.Empty<int>(); public int At = -1; public readonly List<Row> Rows = new(); public readonly Row Chosen = new(); }
    private sealed class Site { public BindableSwitchElement Sides; public VisualElement Out, In, Total; public readonly List<Listing> Lists = new(); public string Told; public float From, Sought; public bool Logged, Above; public readonly (Mark M, Label N)[] Counts = new (Mark, Label)[2]; }

    private static readonly List<Site> Sites = new();
    private static readonly List<object> Keep = new();
    private static float _next;
    private static int _faults, _lines;

    private static bool On => _faults < 3 && Settings.On("IntensityMarks") && !Settings.PartOff(Part);

    // from Fade's hook on FM turning a switch: a side of the page is there, or on show again
    public static void Turned(BindableSwitchElement turner)
    {
        if (turner.name != Switch || !On) return;
        try
        {
            Sites.RemoveAll(s => s.Sides.Pointer != turner.Pointer && s.Sides.panel == null);      // of a page FM has put away
            var site = Sites.FirstOrDefault(s => s.Sides.Pointer == turner.Pointer);
            if (site == null) Sites.Add(site = new Site { Sides = turner });
            site.Out ??= turner.Q("OlrOutOfPossession", (string)null); site.In ??= turner.Q("OlrInPossession", (string)null);
            foreach (var (part, name, ball) in IntensityRule.All)
                if (site.Lists.All(l => l.Name != name) && (ball ? site.In : site.Out)?.Q(part, (string)null) is { } root) site.Lists.Add(new Listing { Name = name, Ball = ball, Root = root, Steps = name == "Tempo" });
            float from = site.From = Time.realtimeSinceStartup; site.Told = null; _next = 0;
            Fade.Await(turner, () => !On || site.Told != null || Time.realtimeSinceStartup - from > 0.5f);
        }
        catch (Exception e) { Fault(e); }
    }

    public static void NewSave() => _next = 0;

    public static void Tick(float now)
    {
        if (Sites.Count == 0 || now < _next || _faults >= 3) return;
        _next = now + Every;
        try
        {
            foreach (var s in Sites)
            {
                if (s.Sides.panel == null || !s.Sides.areAncestorsAndSelfDisplayed) continue;
                if (s.Told == null && now - s.From < Early) _next = now;      // every frame until its lists are filled, a moment at most
                Look(s, now);
            }
        }
        catch (Exception e) { Fault(e); }
    }

    private static void Fault(Exception e)
    {
        Out.Line($"{Part}: {Settings.FirstLine(e.Message)}");
        if (++_faults < 3) return;
        foreach (var s in Sites) try { s.Total?.Clear(); foreach (var l in s.Lists) { foreach (var r in l.Rows) Bare(r); Bare(l.Chosen); } } catch { }
        Sites.Clear();
    }

    private static void Look(Site s, float now)
    {
        bool ball = s.Sides.IsVisible(1); var side = s.Lists.Where(l => l.Ball == ball).ToList();
        foreach (var l in side) Look(l);
        var n = IntensityRule.Count(side.Select(l => (l.Loads, l.At)).ToList());
        if (n == null && now - s.From < Early) return;
        if (Placed(s, now)) s.Told = null; else if (s.Total == null && now - s.From < Early) return;
        string told = n is { } c ? $"{c.Up} {c.Down}" : "";
        if (told != s.Told) { s.Told = told; Say(s, n); }
        if (!s.Logged && _lines++ < 4) { s.Logged = true; Out.Line($"{Part}: {(ball ? "in" : "out of")} possession, {(n == null ? "not all could be read" : told.Replace(" ", " up, ") + " down")}, {(now - s.From) * 1000:0} ms after the page{(s.Total == null ? (s.Above ? ", no place for the count yet" : ", its page not found yet") : "")}: {string.Join("; ", side.Select(l => $"{l.Name} {l.At} of [{string.Join(" ", l.Loads)}]"))}"); }
    }

    // Where the count goes. FM may turn the switch before the page it is on hangs together, or before the bar over the pitch is made (0.52.0, the page opened straight on
    // Out of Possession after a load: no place, so no count for as long as the page stood), and it may make that bar anew. True: there is a new place
    private static bool Placed(Site s, float now)
    {
        if (s.Total?.panel != null || now - s.Sought < (now - s.From > Early ? 1f : 0.05f)) return false;
        s.Sought = now; s.Total = null; s.Counts[0] = s.Counts[1] = default;
        VisualElement page = s.Sides; for (int i = 0; i < 40 && page != null && page.name != Page; i++) page = page.hierarchy.parent;
        s.Above = page != null; s.Total = page?.Q(Total, (string)null); if (s.Total == null) return false;
        if (s.Logged && _lines++ < 8) Out.Line($"{Part}: the place for the count is there, {(now - s.From) * 1000:0} ms after the page"); return true;
    }

    private static void Look(Listing l)
    {
        if (l.Radio == null || l.Radio.panel == null) l.Radio = l.Root.Q("OlrChoices", (string)null)?.TryCast<SIRadioGroup>();
        var b = l.Radio?.m_radioButtons; int n = b?.Count ?? 0; if (n == 0) { l.At = -1; return; }
        int at = l.Radio.m_selectionIndex; bool other = n != l.Loads.Length;
        while (l.Rows.Count < n) l.Rows.Add(new Row());
        for (int i = 0; i < n; i++)
        {
            var r = l.Rows[i]; var e = b[i];
            if (r.Of != e.Pointer || r.In?.panel == null)
            {
                r.Of = e.Pointer; r.Word = null; r.In = e.Q("OlrChoice", (string)null) ?? e; r.Said = null; other = true;
            }
            if (!l.Steps && r.Word == null && (r.Word = Words(e, 0)) != null) { r.In = r.Word.hierarchy.parent; other = true; }
            string raw = r.Word?.text ?? ""; if (raw != r.Said) { r.Said = raw; other = true; }
        }
        if (other) l.Loads = IntensityRule.Loads(l.Name, l.Rows.Take(n).Select(r => NowRule.Plain(r.Said)).ToArray());
        if (other || at != l.At) for (int i = 0; i < n; i++) if (l.Steps || l.Rows[i].Word != null) Put(l.Rows[i], l.Loads[i], i == at, l.Steps);
        l.At = at;
        if (!l.Steps) return;
        // steps have no words: FM's for the one that is set stands beside the instruction's name
        var c = l.Chosen; if (c.In?.panel == null) { c.In = l.Root.Q("OlrStepsHead", (string)null)?.Q("OlrSet", (string)null); c.Word = null; other = true; }
        if (c.In != null && c.Word == null) { c.Word = Words(c.In, 0); other = true; }
        if (c.Word != null && at >= 0 && at < n && (other || c.M == null || c.M.Load != l.Loads[at])) Put(c, l.Loads[at], false, false, 8f);
    }

    private static TextElement Words(VisualElement e, int deep)
    {
        if (e.TryCast<TextElement>() is { } t && !string.IsNullOrWhiteSpace(t.text)) return t;
        for (int i = 0; deep < 8 && i < e.hierarchy.childCount; i++) if (Words(e.hierarchy[i], deep + 1) is { } q) return q;
        return null;
    }

    // alone: a step, the arrow in its middle. Otherwise before the word, and a choice without an arrow keeps the same room, so the words stand under each other
    private static void Put(Row r, int load, bool set, bool alone, float left = 0f)
    {
        var m = r.M ??= Make(); uint ink = IntensityRule.Ink(load, set); float high = IntensityRule.High(load); var s = m.El.style;
        if (m.El.hierarchy.parent?.Pointer != r.In.Pointer) r.In.Add(m.El);
        if (alone) { s.left = Length.Percent(50); s.marginLeft = -Wide / 2; } else { s.left = left; s.marginLeft = 0; r.In.style.paddingLeft = Room; }
        s.height = high; s.marginTop = -high / 2; s.display = load == 0 ? DisplayStyle.None : DisplayStyle.Flex;
        if (m.Load != load || m.Ink != ink) { m.Load = load; m.Ink = ink; m.El.MarkDirtyRepaint(); }
        if (r.Word != null) r.Word.style.color = load == 0 ? new StyleColor(StyleKeyword.Null) : new StyleColor(KeyFindings.Hex(ink));
    }

    private static void Bare(Row r) { r.M?.El.RemoveFromHierarchy(); if (r.In != null) r.In.style.paddingLeft = StyleKeyword.Null; if (r.Word != null) r.Word.style.color = StyleKeyword.Null; }

    private static Mark Make()
    {
        var m = new Mark { El = new VisualElement { name = "OlrLoad", pickingMode = PickingMode.Ignore } }; var s = m.El.style;
        s.position = Position.Absolute; s.top = Length.Percent(50); s.width = Wide; s.flexShrink = 0;
        KeyFindings.Paint(m.El, (p, _) => { var pen = new ClubView.Pen(p); foreach (var v in IntensityRule.Points(m.Load)) pen.Area(v, m.Ink, 1); pen.End(); }, Keep);
        return m;
    }

    // "Intensity", then how many raise it and how many lower it
    private static void Say(Site s, (int Up, int Down)? n)
    {
        if (s.Total == null) return; s.Total.style.display = n == null ? DisplayStyle.None : DisplayStyle.Flex; if (n is not { } c) return;
        if (s.Counts[0].M == null)
        {
            s.Total.Clear(); KeyFindings.Lbl(s.Total, "Intensity", 13f, KeyFindings.Soft).style.whiteSpace = WhiteSpace.NoWrap;
            for (int i = 0; i < 2; i++)
            {
                var m = Make(); var e = m.El.style; e.position = Position.Relative; e.top = 0; e.height = IntensityRule.High(1); e.marginLeft = 11; e.marginRight = 5; s.Total.Add(m.El);
                s.Counts[i] = (m, KeyFindings.Lbl(s.Total, "", 14f, KeyFindings.Text, true));
            }
        }
        for (int i = 0; i < 2; i++)
        {
            int count = i == 0 ? c.Up : c.Down; var (m, l) = s.Counts[i]; m.Load = i == 0 ? 1 : -1; m.Ink = IntensityRule.Ink(m.Load, false); m.El.style.opacity = count == 0 ? 0.45f : 1f; m.El.MarkDirtyRepaint();
            l.text = count.ToString(); l.style.color = count == 0 ? KeyFindings.Muted : KeyFindings.Text;
        }
    }
}
