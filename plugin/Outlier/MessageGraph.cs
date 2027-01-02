using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The graph in an analyst's message ("Best Performing Attacking Player Analysis", "... Team Analysis"): FM's template OnThePitchSpiderGraphBlock, until 0.60.0 with FM's wheel, two bare
// figures at each name and a key that said "Premier League Average" (the owner, 2 Jan 2027). Outlier's pizza stands in its place, as in the Data Hub: a club among the league's clubs
// (ClubScale), a player among the league's players of the same position, with the median. FM's sentence beside it compares with FM's average, so ours stands there then. Where a graph can't
// be put on our scale (another league) it has our look on FM's range, and FM's sentence stays. FM's own goes on unseen under it. Parts are found by FM's names for them. Log: "messagegraph:".
internal static class MessageGraph
{
    private const string Part = "messagegraph", Name = "olr-message-graph", Says = "olr-message-says";
    private const float Cap = 1.2f, LeagueCap = 40f, KeyH = 30f, ValueSize = 15f, NameSize = 13f;

    private sealed class One
    {
        public FMSpiderChart Chart; public VisualElement Block, Field, Has, Title, Logo, Fms, Ours, Box; public string Sig; public float From = -1f, CheckAt, TryAt; public bool Dirty = true, Waits, Back, Late; public Vector2 Size; public List<object> Keep;
    }
    private static readonly Dictionary<IntPtr, One> Ones = new(); private static readonly Held<bool> Others = new(60f, 2000); private static int _notes, _faults;
    private static bool On => _faults < 4 && Settings.On("MessageGraphs") && !Settings.PartOff(Part);
    private static void Note(string s) { if (_notes++ < 20) Out.Line($"{Part}: {s}"); }

    // FM has filled a wheel or is about to draw it: true where it is a message's, which is then out of sight before its first frame
    internal static bool Seen(FMSpiderChart ch, bool data)
    {
        if (MatchMode.Live) return false; if (Ones.TryGetValue(ch.Pointer, out var o)) { if (data && !o.Dirty) { o.Dirty = true; o.TryAt = 0f; } return !o.Back; }
        if (ch.panel == null || Others.Contains(ch.Pointer, Time.realtimeSinceStartup)) return false;
        if (!On || (o = Meet(ch)) == null) { Others.Set(ch.Pointer, ch, true, Time.realtimeSinceStartup); return false; }
        Ones[ch.Pointer] = o; if (data) o.Has.style.opacity = 0f; else o.Late = true; return true;      // in the middle of a drawing nothing may be set: in the next Tick then
    }

    private static One Meet(FMSpiderChart ch)
    {
        var o = new One { Chart = ch }; bool card = false, mail = false; string over = "";
        for (var a = ch.hierarchy.parent; a != null; a = a.hierarchy.parent)
        {
            string n = a.name ?? ""; if (n == "olr-expand" || n == "olr-keyfindings" || n == "DataHubTabsContent") return null;
            if (o.Block == null) { if (n == "HasData") o.Has ??= a; else if (n is "SpiderGraphField" or "SpiderChartField") o.Field = a; else if (string.Equals(n, "card-states-spider-graph", StringComparison.OrdinalIgnoreCase)) o.Block = a; }
            else { card |= a.TryCast<BaseCardTemplateImpl>() != null; mail |= n.Contains("message", StringComparison.OrdinalIgnoreCase) || n.Contains("inbox", StringComparison.OrdinalIgnoreCase); if (n != "" && over.Length < 200) over += " < " + n; }
        }
        if (o.Block == null || o.Field == null || o.Has == null) return null;
        bool ours = mail || !card; Note($"a graph of FM's in{over}: {(ours ? "ours in its place" : "a card's, left as it is")}"); if (!ours) return null;
        o.Title = o.Field.hierarchy.childCount > 0 ? o.Field.hierarchy[0] : null; o.Logo = o.Field.Q("ui-concepts-fm-logo_large", (string)null);
        var head = o.Block.Q("SummaryHeading", (string)null); if (head?.hierarchy.parent is { } col) { int i = col.hierarchy.IndexOf(head); if (i >= 0 && i + 1 < col.hierarchy.childCount) o.Fms = col.hierarchy[i + 1]; }
        return o;
    }

    internal static void Tick(float now)
    {
        if (Ones.Count == 0) return; List<IntPtr> gone = null;
        foreach (var (k, o) in Ones)
        {
            try
            {
                if (o.Chart.panel == null) { (gone ??= new()).Add(k); continue; } if (o.Late) { o.Late = false; if (!o.Back) o.Has.style.opacity = 0f; } if (o.Back || now < (o.Dirty ? o.TryAt : o.CheckAt)) continue; o.TryAt = now + 0.1f; o.CheckAt = now + 0.5f;
                var size = new Vector2(o.Field.layout.width, o.Field.layout.height); if (!(size.x > 200f) || !(size.y > 160f)) continue;
                if (!o.Dirty && o.Box != null && Near(size, o.Size) && o.Box.hierarchy.parent != null) continue; if (!Shown(o.Field)) continue;
                Draw(o, size, now);
            }
            catch (Exception e) { _faults++; Out.Line($"{Part}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { Give(o); } catch { } }
        }
        if (gone != null) foreach (var k in gone) Ones.Remove(k);
    }
    private static bool Near(Vector2 a, Vector2 b) => Mathf.Abs(a.x - b.x) < 1.5f && Mathf.Abs(a.y - b.y) < 1.5f;

    // FM's as it was
    private static void Give(One o)
    {
        o.Back = true; o.Chart.MarkDirtyRepaint(); o.Has.style.opacity = StyleKeyword.Null; o.Box?.RemoveFromHierarchy(); o.Box = null; if (o.Logo != null) o.Logo.style.display = StyleKeyword.Null; Words(o, "", "");
    }

    private static void Draw(One o, Vector2 size, float now)
    {
        if (o.From < 0f) o.From = now; var stats = KeyFindings.Stats(o.Chart); if (stats == null || stats.Count < 3) { if (now - o.From > 3f && o.Box == null) { Note("FM gave its graph no figures: left to FM"); Give(o); } return; }
        string chip = "", said = "", kind; var man = Man(o, out bool team);
        if (!team && !League.Ready && now - o.From < LeagueCap) { League.Want(); if (!o.Waits) { o.Waits = true; Box(o, size); Middle(o.Box, "Reading the league\u2019s players\u2026"); } return; }
        if (team && ClubScale.Hold(null, now)) return;
        if (team && ClubScale.Put(stats, League.Competition != "" && Line(o).StartsWith(League.Competition, StringComparison.OrdinalIgnoreCase))) { (chip, said) = KeyFindings.InWords(stats); kind = "a club, among the league's"; }
        else if (man != null && Hover.Template(man.Values) is { } t && KeyFindings.OnPeers(stats, man.Values, t.Short, League.Home, out _, out _) is { } on)
        {
            stats = on; var ranked = on.Where(s => !s.Unranked).ToList(); chip = KeyFindings.InWords(ranked).Chip; kind = "a player, among the league's " + Guards.Group(t.Short);
            said = ManRule.Summary(ranked.ConvertAll(s => (KeyFindings.ShortNice(s).Replace(" \u2193", ""), s.Pct ?? 50, s.Better)));
        }
        else { if (now - o.From < Cap && !team && man == null) return; kind = team ? "a club, on FM's range" : man == null ? "a player who isn't in our league's list, on FM's range" : "a player, on FM's range"; }
        o.Dirty = o.Waits = false; string sig = $"{size.x:0}x{size.y:0}|{chip}|{said}|" + string.Join(",", stats.ConvertAll(s => $"{s.Name}{s.Subj:0.###}/{s.Comp:0.###}/{s.Pct}/{s.Club:0.###}"));
        if (sig == o.Sig && o.Box?.hierarchy.parent != null) return; bool first = o.Sig == null; o.Sig = sig; Box(o, size); Words(o, chip, said);
        float w = o.Box.style.width.value.value, h = o.Box.style.height.value.value - KeyH; var c = new Vector2(w / 2f, h / 2f); var inner = new Rect(10f, 2f, w - 20f, h - 4f); float most = h / 2f - (ValueSize + NameSize) * 1.35f - KeyFindings.LabelPad - 2f;
        float r = PizzaLabels.FitNames(c, inner, Math.Min(60f, most), most, KeyFindings.LabelPad, stats.Select(KeyFindings.ShortNice).ToArray(), NameSize, out var wrap, out bool ok, out _);
        if (!ok || r < 50f) { Note($"{w:0} by {h:0} is too small for it: left to FM"); Give(o); return; }
        var canvas = new VisualElement(); var s_ = canvas.style; s_.position = Position.Absolute; s_.left = 0; s_.top = 0; s_.width = w; s_.height = h; o.Box.Add(canvas); o.Keep = new();
        KeyFindings.PizzaWithLabels(canvas, stats, c, r, 0f, ValueSize, NameSize, 0f, o.Keep, inner, null, wrap, "Value"); Key(o.Box, stats); if (first) Fade.Reveal(o.Box, 0.16f);
        Note($"{kind}: {stats.Count} figures, {w:0} by {h:0}, R {r:0}, {(now - o.From) * 1000:0} ms after FM's");
    }

    // Under the graph's title, as large as FM's part of it
    private static void Box(One o, Vector2 size)
    {
        o.Box?.RemoveFromHierarchy(); float top = o.Title == null || float.IsNaN(o.Title.layout.yMax) ? 50f : Mathf.Clamp(o.Title.layout.yMax, 0f, 90f); var b = o.Box = new VisualElement { name = Name }; var s = b.style;
        s.position = Position.Absolute; s.left = 0; s.top = top; s.width = size.x; s.height = size.y - top; o.Field.hierarchy.Add(b); o.Size = size; if (o.Logo != null) o.Logo.style.display = DisplayStyle.None;
    }
    private static void Middle(VisualElement box, string say) { var l = KeyFindings.Lbl(box, say, 13f, KeyFindings.Muted); var s = l.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = Length.Percent(45); s.unityTextAlign = TextAnchor.MiddleCenter; }
    private static void Key(VisualElement box, List<KeyFindings.Stat> stats)
    {
        var k = KeyFindings.Row(box); var s = k.style; s.position = Position.Absolute; s.left = 0; s.right = 0; s.bottom = 6; s.height = KeyH - 8f; s.alignItems = Align.Center; s.justifyContent = Justify.Center;
        if (stats.Any(x => x.All != null)) { KeyFindings.DotKey(k, 0f); KeyFindings.Lbl(k, "Median", 12f, KeyFindings.Soft).style.marginRight = 18; }
        KeyFindings.Lbl(k, KeyFindings.KeyFor(stats).Split(". ")[0], 12f, KeyFindings.Soft);
    }

    // Our words in place of FM's sentence, or FM's again
    private static void Words(One o, string chip, string said)
    {
        o.Ours?.RemoveFromHierarchy(); o.Ours = null; if (o.Fms == null) return; o.Fms.style.display = said == "" ? StyleKeyword.Null : DisplayStyle.None; if (said == "") return;
        var b = o.Ours = new VisualElement { name = Says }; b.style.alignSelf = Align.Stretch; var col = o.Fms.hierarchy.parent; col.hierarchy.Insert(col.hierarchy.IndexOf(o.Fms) + 1, b);
        if (chip != "") KeyFindings.Lbl(b, chip, 14f, KeyFindings.Text, true).style.marginBottom = 8; var l = KeyFindings.Lbl(b, said, 13f, KeyFindings.Text); l.style.whiteSpace = WhiteSpace.Normal;
    }

    private static bool Shown(VisualElement e) { if (e == null) return false; for (var a = e; a != null; a = a.hierarchy.parent) if (a.resolvedStyle.display == DisplayStyle.None || a.resolvedStyle.visibility == Visibility.Hidden) return false; return true; }
    private static string Said(VisualElement e) => e == null ? "" : (Fm.Text((e.TryCast<TextElement>() ?? UQueryExtensions.Q<TextElement>(e))?.text ?? "") ?? "").Trim();
    private static string Line(One o) => Said(o.Title);      // "Premier League, This Season"
    // Whose graph it is: FM's key names a club, or "club - player"
    private static League.Known Man(One o, out bool team)
    {
        var club = o.Has.Q("subject-team_text", (string)null); var him = o.Has.Q("subject-player_text", (string)null); bool up = Shown(him) && Said(him) != ""; team = !up && Shown(club) && Said(club) != ""; if (!up) return null;
        string say = Said(him); var all = League.ByTeam.Values.SelectMany(l => l).ToList(); int at = ManRule.Named(say, all.ConvertAll(k => (k.Name, k.Team))); return at < 0 ? null : all[at];
    }
}
