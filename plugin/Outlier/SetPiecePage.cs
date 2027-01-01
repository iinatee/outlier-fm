using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.19: Data Hub > Set Piece Analysis as the owner chose it ("Build it as drawn", 23 Dec 2026 20:11, set-pieces.png): corners and free
// kicks each in a half of their own over the four graphs the game only has for both together, and the first contacts' pop-up. The
// figures come from FM's insights (SetPieceKinds), whose list stays in the page, out of sight. FM's list is shown again when nothing in
// it can be read (another language), and after a fault. Logged as "setpieces:".
internal static class SetPiecePage
{
    private const string Kinds = "olr-sp-kinds", Attack = "olr-sp-att", Defend = "olr-sp-def", Mixed = "olr-sp-mixed", Ours = "olr-sp-ours", PopName = "olr-sp-pop";
    private const float Unsettled = 2f, Quick = 0.06f, Slow = 0.5f, Empty = 1.2f;
    private static Color Ink => KeyFindings.Hex(Olr.Text); private static Color Text => KeyFindings.Hex(Olr.Second); private static Color Soft => KeyFindings.Hex(Olr.Mute);
    private static Color Head => KeyFindings.Hex(Olr.Accent); private static Color Rule => KeyFindings.Hex(Olr.Lifted); private static Color Split => KeyFindings.Hex(Olr.Rule);
    private static Color Edge => KeyFindings.Hex(Olr.Dim); private static Color White => KeyFindings.Hex(Olr.White);

    private sealed class Page
    {
        public VisualElement Root, List;                     // the page's part; or the pop-up's map and FM's zones in it
        public bool Pop, Shown, Back, Fms;
        public float Born, At, W, H, AwaySince = -1f;
        public int Tint = -1, Ver = -1; public string Sig;
        public readonly List<object> Keep = new();
    }

    private static readonly Dictionary<IntPtr, Page> All = new();
    private static readonly List<IntPtr> Dead = new();
    private static int _faults, _notes, _ver;

    // What the analyst's sentences say now, for the graphs under them and the pop-up. Null: not read yet
    internal static SetPieceKinds.Both Now { get; private set; }
    internal static bool On => _faults < 4 && SetPieceNotes.On;

    // FM binds a list: one of the two of the analyst's sentences?
    internal static void Bound(StreamedListView list)
    {
        if (!On) return;
        try
        {
            VisualElement up = list; bool ours = false;
            for (int i = 0; up != null && i < 6; up = up.hierarchy.parent, i++)
            {
                string n = up.name;
                if (n == Attack || n == Defend) ours = true;
                else if (n == Kinds) break;
            }
            if (ours && up != null) Know(up, null);
        }
        catch (Exception e) { Fault(e); }
    }

    // The zones of the first contacts' pop-up
    internal static bool Pop(VisualElement list)
    {
        if (!On) return false;
        try
        {
            VisualElement up = list;
            for (int i = 0; up != null && up.name != PopName && i < 4; i++) up = up.hierarchy.parent;
            if (up?.name != PopName) return false;
            Know(up, list); return true;
        }
        catch (Exception e) { Fault(e); return false; }
    }

    private static void Know(VisualElement root, VisualElement zones)
    {
        float now = Time.realtimeSinceStartup;
        if (All.TryGetValue(root.Pointer, out var g)) { g.Born = g.At = now; g.AwaySince = -1f; g.Back = g.Fms = false; if (zones != null) { g.List = zones; g.Sig = null; } }
        else All[root.Pointer] = g = new Page { Root = root, List = zones, Pop = zones != null, Born = now, At = now };
        Hide(g, true);
    }

    // FM's own out of sight, still laid out (the sentences in a room high enough for all of them)
    private static void Hide(Page g, bool on)
    {
        for (int i = 0; i < g.Root.hierarchy.childCount; i++)
        {
            var c = g.Root.hierarchy[i]; if (c.name == Ours) { c.style.display = on ? StyleKeyword.Null : DisplayStyle.None; continue; }
            c.style.opacity = on ? 0f : StyleKeyword.Null;
            if (g.Pop) continue;
            var s = c.style;
            if (on) { s.position = Position.Absolute; s.left = 0f; s.top = 0f; s.width = 900f; s.height = 900f; }
            else { s.position = StyleKeyword.Null; s.left = StyleKeyword.Null; s.top = StyleKeyword.Null; s.width = StyleKeyword.Null; s.height = StyleKeyword.Null; }
            c.visible = !on || c.name is Attack or Defend;
        }
    }

    public static void Tick(float now)
    {
        if (All.Count == 0) return;
        foreach (var kv in All)
        {
            var g = kv.Value;
            if (now < g.At || g.Back) continue;
            g.At = now + (now - g.Born < Unsettled ? Quick : Slow);
            try
            {
                if (g.Root.panel == null)
                {
                    if (g.AwaySince < 0f) g.AwaySince = now; else if (now - g.AwaySince > 120f) Dead.Add(kv.Key);
                    continue;
                }
                g.AwaySince = -1f;
                var box = g.Root.layout; if (float.IsNaN(box.width) || box.width < 200f || box.height < 100f) continue;
                if (g.Pop) PopUp(g, box.width, box.height, now); else Halves(g, box.width, box.height, now);
            }
            catch (Exception e) { Fault(e); if (!On) return; g.Back = true; try { Hide(g, false); } catch { } }
        }
        foreach (var k in Dead) All.Remove(k);
        Dead.Clear();
    }

    private static List<string> Said(VisualElement root, string column)
    {
        var to = new List<string>(); var c = root.Q(column, (string)null); if (c == null) return to;
        var rows = UQueryExtensions.Query(c, "InsightsText", (string)null).ToList();
        for (int i = 0; i < rows.Count; i++)
        {
            string s = Dump.Plain(rows[i].TryCast<TextElement>()?.text ?? "");
            if (s != "" && !to.Contains(s)) to.Add(s);
        }
        return to;
    }

    // ---- the page: two halves ----
    private static void Halves(Page g, float w, float h, float now)
    {
        var att = Said(g.Root, Attack); var def = Said(g.Root, Defend); int tint = ClubTint.Version;
        if (att.Count + def.Count == 0 && now - g.Born < Empty) return;       // FM is still writing them
        string sig = string.Join("\n", att) + "\t" + string.Join("\n", def);
        if (g.Shown && sig == g.Sig && tint == g.Tint && MathF.Abs(w - g.W) < 0.5f && MathF.Abs(h - g.H) < 0.5f) return;
        var b = SetPieceKinds.Read(att, def);
        bool news = sig != g.Sig || Now == null; g.Sig = sig; g.Tint = tint; g.W = w; g.H = h;
        if (!b.Any && att.Count + def.Count > 0)
        {
            g.Back = true; Hide(g, false); Now = b; _ver++;
            Out.Line($"setpieces: none of the {att.Count + def.Count} insights could be read: FM's list stays"); return;
        }
        var on = Fresh(g); float half = (w - 58f) / 2f;
        Half(g, on, b.Corners, 0f, half, h); Half(g, on, b.Free, half + 58f, half, h);
        var line = new VisualElement { pickingMode = PickingMode.Ignore };
        var s = line.style; s.position = Position.Absolute; s.left = half + 28f; s.top = 0f; s.bottom = 6f; s.width = 1f; s.backgroundColor = Split; on.Add(line);
        Under(g, b.Mixed);
        g.Shown = true; Now = b;
        if (!news) return;
        _ver++; SetPieceNotes.Again();
        if (_notes++ < 4)
            Out.Line($"setpieces: {att.Count} + {def.Count} insights read: corners {SetPieceKinds.Line(b.Corners)}, free kicks {SetPieceKinds.Line(b.Free)}; as FM wrote them: {b.Corners.Rest.Count + b.Free.Rest.Count + b.Mixed.Count}");
    }

    private static VisualElement Fresh(Page g)
    {
        for (int i = g.Root.hierarchy.childCount - 1; i >= 0; i--) if (g.Root.hierarchy[i].name == Ours) g.Root.hierarchy[i].RemoveFromHierarchy();
        Lent.Over(g.Keep);
        var on = new VisualElement { name = Ours, pickingMode = PickingMode.Ignore };
        var s = on.style; s.position = Position.Absolute; s.left = 0f; s.top = 0f; s.right = 0f; s.bottom = 0f;
        g.Root.hierarchy.Add(on); return on;
    }

    private static Label Put(VisualElement on, string words, float x, float y, float w, float h, float size, Color c, TextAnchor at = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false)
    {
        var l = KeyFindings.Lbl(on, words, size, c, bold); var s = l.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h; s.unityTextAlign = at; s.whiteSpace = wrap ? WhiteSpace.Normal : WhiteSpace.NoWrap; return l;
    }

    private static void Half(Page g, VisualElement on, SetPieceKinds.Kind k, float x, float w, float h)
    {
        const float Top = 52f, Foot = 48f, RowH = 37f;
        float bw = MathF.Round(w * 0.487f), bh = h - Top - Foot, rx = x + bw + 30f, rw = w - bw - 30f;
        Put(on, k.Corners ? "CORNERS" : "FREE KICKS", x, 0f, 300f, 22f, 17f, Head, bold: true);
        Put(on, SetPieceKinds.Count(k), x + w - 260f, 0f, 260f, 22f, 13f, Soft, TextAnchor.MiddleRight);
        Put(on, "Delivery zones", x, 28f, bw, 18f, 12.5f, Soft); Put(on, "Results", rx, 28f, rw, 18f, 12.5f, Soft);
        // the box
        int most = k.Zones == null ? 1 : Math.Max(1, k.Zones.Max()); var ours = ClubTint.Ours.Mark; var fill = new Color[3]; var big = new string[3]; var small = new string[3];
        for (int i = 0; i < 3; i++)
        {
            int n = k.Zones?[i] ?? 0; ours.a = n == 0 ? 0.04f : 0.08f + 0.54f * n / most; fill[i] = ours;
            big[i] = k.Zones == null ? "" : n.ToString(); small[i] = k.Zones == null ? "" : $"of {k.Sent}";
        }
        Box(g, on, x, Top, bw, bh, fill, big, small, 27f);
        // the rows, then what the game says that isn't a figure
        var rows = SetPieceKinds.Rows(k); float y = Top; var lines = new List<float>();
        foreach (var (what, n, of) in rows)
        {
            lines.Add(y);
            Put(on, what, rx, y, rw - 180f, RowH, 14f, KeyFindings.Hex(Olr.Soft)); Put(on, n, rx + rw - 180f, y, 60f, RowH, 17f, Ink, TextAnchor.MiddleRight, true);
            Put(on, of, rx + rw - 112f, y + 1f, 112f, RowH, 13f, Soft); y += RowH;
        }
        if (rows.Count == 0) Put(on, "No data yet", rx, y, rw, RowH, 14f, Soft);
        foreach (var said in k.Rest)
        {
            if (y + 40f > h - Foot) break;
            lines.Add(y); Put(on, said, rx, y + 3f, rw, 38f, 13f, Text, wrap: true); y += 42f;
        }
        foreach (float at in lines)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore }; var s = r.style;
            s.position = Position.Absolute; s.left = rx; s.top = at; s.width = rw; s.height = 1f; s.backgroundColor = Rule; on.Add(r);
        }
        // the sentence, and what is worth trying
        var (says, go) = SetPieceKinds.Words(k);
        string all = go == "" ? says : $"{says} <b><color=#E3E8EE>Suggestion:</color></b> {go}";
        Put(on, all, x, h - Foot + 6f, w, Foot - 8f, 14f, Text, TextAnchor.UpperLeft, wrap: true);
    }

    // The penalty area from above, their goal at the top: near post, centre, far post
    private static void Box(Page g, VisualElement on, float x, float y, float w, float h, Color[] fill, string[] big, string[] small, float size)
    {
        float k = w / 40.32f, deep = h - 4.2f * k, u = w / 3f;
        var plot = new VisualElement { pickingMode = PickingMode.Ignore }; var s = plot.style;
        s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h; on.Add(plot);
        KeyFindings.Paint(plot, (p, r) =>
        {
            void Rect(float a, float b, float c, float d) { p.BeginPath(); p.MoveTo(new Vector2(a, b)); p.LineTo(new Vector2(a + c, b)); p.LineTo(new Vector2(a + c, b + d)); p.LineTo(new Vector2(a, b + d)); p.ClosePath(); }
            for (int i = 0; i < 3; i++) { p.fillColor = fill[i]; Rect(i * u + 2f, 2f, u - 4f, deep - 4f); p.Fill(); }
            var line = Edge; p.strokeColor = line; p.lineWidth = 1.2f; Rect(0.6f, 0.6f, w - 1.2f, deep - 0.6f); p.Stroke();
            line.a = 0.5f; p.strokeColor = line; Rect(w / 2f - 9.16f * k, 0.6f, 18.32f * k, deep / 3f); p.Stroke();
            line.a = 0.6f; p.strokeColor = line; p.BeginPath();
            for (int i = 0; i <= 16; i++)
            {
                float f = i / 8f - 1f; var at = new Vector2(w / 2f + f * 7.3f * k, deep + (1f - f * f) * 3.4f * k);
                if (i == 0) p.MoveTo(at); else p.LineTo(at);
            }
            p.Stroke();
            p.strokeColor = KeyFindings.Hex(Olr.Text); p.lineWidth = 3f; p.BeginPath(); p.MoveTo(new Vector2(w / 2f - 3.66f * k, 1.5f)); p.LineTo(new Vector2(w / 2f + 3.66f * k, 1.5f)); p.Stroke();
        }, g.Keep);
        string[] names = { "Near post", "Centre", "Far post" };
        for (int i = 0; i < 3; i++)
        {
            float mid = deep * 0.56f;
            Put(plot, big[i], i * u, mid - size, u, size * 1.3f, size, White, TextAnchor.MiddleCenter, true);
            Put(plot, names[i], i * u, mid + 6f, u, 18f, 13f, KeyFindings.Hex(Olr.Text), TextAnchor.MiddleCenter);
            if (small[i] != "") Put(plot, small[i], i * u, mid + 24f, u, 16f, 12f, KeyFindings.Hex(Olr.Soft), TextAnchor.MiddleCenter);
        }
    }

    // Beside "Corners and free kicks together": what the game says of both at once
    private static void Under(Page g, List<string> said)
    {
        VisualElement page = g.Root;
        for (int i = 0; page != null && page.name != "GridLayoutElementContent" && i < 20; i++) page = page.hierarchy.parent;
        var row = page?.Q(Mixed, (string)null); if (row == null) return;
        row.Q(Ours, (string)null)?.RemoveFromHierarchy();
        if (said.Count == 0) return;
        var l = KeyFindings.Lbl(row, string.Join(" ", said), 13.5f, Text); l.name = Ours; l.style.marginLeft = 24f; l.style.flexShrink = 1f; l.style.overflow = Overflow.Hidden; l.style.textOverflow = TextOverflow.Ellipsis;
    }

    // ---- first to the ball, opened ----
    private static void PopUp(Page g, float w, float h, float now)
    {
        var at = new List<(float X, string T)>(); Texts(g.List, at, 0);
        if (at.Count != 3)                                                   // FM hasn't written them yet; after a while its own map says what it has
        {
            if (!g.Fms && now - g.Born > Unsettled) { g.Fms = true; g.Sig = null; Hide(g, false); }
            return;
        }
        if (g.Fms) { g.Fms = false; Hide(g, true); }
        at.Sort((a, b) => a.X.CompareTo(b.X));
        string sig = string.Join("|", at.Select(a => a.T));
        if (sig == g.Sig && g.Ver == _ver && MathF.Abs(w - g.W) < 0.5f && MathF.Abs(h - g.H) < 0.5f) return;
        g.Sig = sig; g.Ver = _ver; g.W = w; g.H = h;
        var won = at.Select(a => ZoneText.Number(a.T)).ToArray();
        VisualElement main = g.Root;
        for (int i = 0; main != null && main.name != "olr-sp-main" && i < 12; i++) main = main.hierarchy.parent;
        if (main == null) return;
        var kind = main.Q("olr-sp-type", (string)null)?.TryCast<TextElement>(); var when = main.Q("olr-sp-when", (string)null)?.TryCast<TextElement>();
        bool own = Dump.Plain(kind?.text ?? "").ToUpperInvariant().Contains("OWN BOX");
        string season = Dump.Plain(when?.text ?? "").Replace("This Season", "this season");
        LastMatch.Title(main, main.Q("olr-sp-bar", (string)null), own ? "First contacts: own box" : "First contacts: opposition box", (season == "" ? "" : season + " · ") + "corners and free kicks combined");
        var on = Fresh(g); bool feet = !own && Now != null && (Now.Corners.Zones != null || Now.Free.Zones != null); float foot = feet ? 62f : 0f;
        Box(g, on, 0f, 0f, w, h - foot, won.Select(v => { var c = KeyFindings.Hex(Scale.Band((int)MathF.Round(v))); c.a = 0.34f; return c; }).ToArray(), at.Select(a => a.T).ToArray(), new[] { "", "", "" }, 46f);
        if (feet)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore }; var s = r.style; s.position = Position.Absolute; s.left = 0f; s.right = 0f; s.bottom = 52f; s.height = 1f; s.backgroundColor = Split; on.Add(r);
            float x = 0f;
            foreach (var (head, k) in new[] { ("Your corners", Now.Corners), ("Your free kicks", Now.Free) })
            {
                string line = SetPieceKinds.Line(k); if (line == "") continue;
                Put(on, head, x, h - 46f, 330f, 18f, 12.5f, Soft); Put(on, line, x, h - 26f, 330f, 20f, 14f, Ink); x += 340f;
            }
        }
        var words = main.Q("olr-sp-words", (string)null); var by = main.Q("olr-sp-by", (string)null); Wrap(by);
        if (words == null) return;
        words.Q(Ours, (string)null)?.RemoveFromHierarchy();
        foreach (var n in new[] { "SummaryHeading", "BodyText" }) { var e = words.Q(n, (string)null); if (e != null) e.style.display = DisplayStyle.None; }
        var col = new VisualElement { name = Ours, pickingMode = PickingMode.Ignore }; words.hierarchy.Add(col);
        var note = SetPieceText.Contacts(own, won);
        Part(col, "Measure", own ? "Share of first contacts won in each zone, opposition set pieces." : "Share of first contacts won in each zone, your set pieces.");
        Part(col, "Summary", (own ? null : SetPieceKinds.Contacts(won, Now, true)) ?? note.Says);
    }

    // An analyst's long role on two lines instead of cut off
    internal static void Wrap(VisualElement by)
    {
        var t = by == null ? null : LastMatch.Last(by); if (t == null) return;
        var s = t.style; s.whiteSpace = WhiteSpace.Normal; s.maxWidth = 200f; s.overflow = Overflow.Visible;
    }

    private static void Part(VisualElement col, string head, string words)
    {
        var a = KeyFindings.Lbl(col, head, 16f, Ink, true); a.style.marginTop = 18f; a.style.marginBottom = 6f;
        var b = KeyFindings.Lbl(col, words, 14f, Text); b.style.whiteSpace = WhiteSpace.Normal; a.style.unityTextAlign = b.style.unityTextAlign = TextAnchor.UpperLeft;
    }

    private static void Texts(VisualElement e, List<(float, string)> to, int deep)
    {
        if (e == null || deep > 14 || to.Count > 6) return;
        for (int i = 0; i < e.hierarchy.childCount; i++)
        {
            var c = e.hierarchy[i]; var t = c.TryCast<TextElement>(); string s = t == null ? "" : Dump.Plain(t.text ?? "");
            if (s != "" && s.Any(char.IsDigit)) { float x = c.worldBound.x; if (!float.IsNaN(x) && c.worldBound.width > 1f) to.Add((x, s)); }
            Texts(c, to, deep + 1);
        }
    }

    private static void Fault(Exception e)
    {
        if (_faults++ < 4) Out.Line("setpieces: " + Settings.FirstLine(e.Message));
        if (_faults < 4) return;
        foreach (var g in All.Values) try { Hide(g, false); } catch { }
        All.Clear();                                                         // FM's list and map for this session
    }
}
