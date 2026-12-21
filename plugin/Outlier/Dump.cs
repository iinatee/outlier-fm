using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Layout dumps on request, for any role (workflow: "Data provides layout dumps").
//
// Gate writes BepInEx\outlier-probe\dump-requests.txt (FM may be running). One request per line:
//     <id> <selector> [up=N] [all]
//   id        letters, digits, - and _ ; names the output file dumps\<id>.txt. A request runs once per id
//             per FM session; to run it again, use a new id.
//   selector  #Name       first shown element with that name
//             .class      first shown element with that class
//             Type        first shown element whose type name is Type (e.g. FMSpiderChart)
//             text:Words  first shown text element whose text (tags stripped, any case) is or contains Words (use _ for spaces)
//             pointer     the element under the mouse at the moment the request is read
//   up=N      dump from the match's Nth ancestor instead of the match (default 0)
//   all       every shown match (at most 6), not only the first
// Lines starting with # are ignored. A request whose element isn't on screen waits until it is.
//
// Each dump: the ancestor chain from the panel root to the dump root, then the whole subtree (no depth
// limit; at most 6000 elements, 2 MB), every element with type, #name, .classes, world bounds, layout,
// resolved style (sizes, flex, margins, padding, borders, colours, text), the style properties set
// INLINE (which beat USS), picking mode and text. Read-only: nothing on FM's elements changes.
internal static class Dump
{
    private const float Every = 1.5f;
    private const int MaxElements = 6000, MaxBytes = 2_000_000, MaxMatches = 6;

    private sealed class Req { public string Id, Sel; public int Up; public bool All; public bool Waiting; public float At; }
    private const float GiveUpAfter = 600f;   // 0.7.78 (code sweep 18 Dec): a request not met in 10 min is dropped (each pass walks the whole UI)

    private static readonly List<Req> Pending = new();
    private static readonly HashSet<string> Done = new();
    private static string _body, _seen;
    private static float _next;
    private static int _notes;

    private static System.Threading.Timer _reader;
    private static volatile string _fileBody, _readError;
    // 0.7.85 (0.7.84 run): requests are for the FM session they were written in. The 0.7.83 run's two lines were read
    // again at the next FM start and walked the whole UI every 1.5 s for 10 minutes (17-25 ms each), on screens they were
    // never going to be on. A file last written before this FM started is not read (written again, it is).
    private static readonly DateTime Since = StartedUtc();
    private static volatile bool _stale;
    private static bool _staleNoted;

    private static DateTime StartedUtc()
    {
        try { return System.Diagnostics.Process.GetCurrentProcess().StartTime.ToUniversalTime(); }
        catch { return DateTime.UtcNow; }
    }

    public static void Tick(float now)
    {
        if (now < _next) return;
        _next = now + Every;
        // 0.7.56: the file is read on a background timer (no disk access on the game's thread); compared here.
        _reader ??= new System.Threading.Timer(_ =>
        {
            try
            {
                string file = Path.Combine(Out.Dir, "dump-requests.txt");
                if (!File.Exists(file)) { _fileBody = null; return; }
                if (File.GetLastWriteTimeUtc(file) < Since) { _fileBody = null; _stale = true; return; }
                _stale = false;
                using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var sr = new StreamReader(fs);
                _fileBody = sr.ReadToEnd();
            }
            catch (Exception e) { _readError = e.Message; }
        }, null, 0, 1500);
        try
        {
            if (_readError != null) { var m = _readError; _readError = null; throw new IOException(m); }
            string body = _fileBody;
            if (body != null)
            {
                // read once the content has stayed the same for one pass (never a half-written line)
                if (body != _body) { if (body == _seen) { _body = body; Read(body); } else _seen = body; }
            }
        }
        catch (Exception e) { Note("dump: could not read dump-requests.txt: " + e.Message); }
        if (_stale && !_staleNoted)
        {
            _staleNoted = true;
            Note($"dump: dump-requests.txt was last written before this FM started ({Since.ToLocalTime():dd MMM HH:mm}): its requests are not run (write it again to run them)");
        }
        if (Pending.Count == 0) return;
        // 0.8.1: no names in files unless asked for: the requests are dropped before any search of the screen
        if (!Out.Names)
        {
            Note($"dump: {Pending.Count} request(s) not run: [Privacy] NamesInLogs is off in outlier.cfg");
            foreach (var r0 in Pending) Done.Add(r0.Id);
            Pending.Clear();
            return;
        }

        List<VisualElement> roots = Roots();
        if (roots.Count == 0) return;
        for (int i = Pending.Count - 1; i >= 0; i--)
        {
            var r = Pending[i];
            List<VisualElement> hits;
            try { hits = Find(r, roots); }
            catch (Exception e) { Note($"dump: {r.Id}: search failed: {e.Message}"); Pending.RemoveAt(i); continue; }
            if (hits.Count == 0)
            {
                if (!r.Waiting) { r.Waiting = true; r.At = now; Note($"dump: {r.Id}: '{r.Sel}' not on screen yet, waiting"); }
                else if (now - r.At > GiveUpAfter) { Pending.RemoveAt(i); Done.Add(r.Id); Note($"dump: {r.Id}: '{r.Sel}' never came on screen in {GiveUpAfter / 60f:0} min; dropped"); continue; }
                if (r.Sel == "pointer") Pending.RemoveAt(i); // the mouse moment has passed
                continue;
            }
            Pending.RemoveAt(i);
            Done.Add(r.Id);
            Write(r, hits);
        }
    }

    private static void Read(string body)
    {
        foreach (var raw in body.Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line[0] == '#') continue;
            var parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) { Note($"dump: ignored '{line}' (need: id selector)"); continue; }
            var r = new Req { Id = Clean(parts[0]), Sel = parts[1] };
            for (int k = 2; k < parts.Length; k++)
            {
                if (parts[k].StartsWith("up=") && int.TryParse(parts[k].Substring(3), out int up)) r.Up = Math.Clamp(up, 0, 40);
                else if (parts[k] == "all") r.All = true;
            }
            if (r.Id.Length == 0 || Done.Contains(r.Id) || Pending.Exists(p => p.Id == r.Id)) continue;
            Pending.Add(r);
            Note($"dump: request {r.Id} '{r.Sel}'{(r.Up > 0 ? " up=" + r.Up : "")}{(r.All ? " all" : "")}");
        }
    }

    internal static string Plain(string s) =>
        System.Text.RegularExpressions.Regex.Replace(Fm.Text(s ?? ""), "<[^>]*>", "").Replace('\u00A0', ' ').Trim();

    private static string Clean(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s) if (char.IsLetterOrDigit(c) || c == '-' || c == '_') sb.Append(c);
        return sb.Length > 60 ? sb.ToString(0, 60) : sb.ToString();
    }

    // Every runtime panel's root, front-most last (FM has a few: game UI, tooltips, overlays).
    private static List<VisualElement> Roots()
    {
        var list = new List<VisualElement>();
        try
        {
            var panels = UIElementsRuntimeUtility.GetSortedPlayerPanels();
            for (int i = 0; i < panels.Count; i++)
            {
                var vt = panels[i]?.visualTree;
                if (vt != null) list.Add(vt);
            }
        }
        catch (Exception e) { Note("dump: can't list FM's panels: " + e.Message); }
        return list;
    }

    private static List<VisualElement> Find(Req r, List<VisualElement> roots)
    {
        var hits = new List<VisualElement>();
        if (r.Sel == "pointer")
        {
            var p = PointerDeviceState.GetPointerPosition(0, ContextType.Player);
            var panel = PointerDeviceState.GetPanel(0, ContextType.Player);
            if (panel == null || float.IsNaN(p.x)) return hits;
            var picked = panel.Pick(new Vector2(p.x, p.y));
            if (picked != null) hits.Add(Up(picked, r.Up));
            return hits;
        }
        string sel = r.Sel;
        Func<VisualElement, bool> match;
        if (sel.StartsWith("#")) { string n = sel.Substring(1); match = e => e.name == n; }
        else if (sel.StartsWith(".")) { string c = sel.Substring(1); match = e => e.ClassListContains(c); }
        else if (sel.StartsWith("text:"))
        {
            string t = sel.Substring(5).Replace('_', ' ');
            // 0.7.40: names are links / rich text ("<link=..><style=..>Napoli</style></link>"): tags stripped,
            // case ignored; whole text first, else text containing the words (4+ characters).
            match = e =>
            {
                var te = e.TryCast<TextElement>();
                if (te == null) return false;
                string x = Plain(te.text);
                return string.Equals(x, t, StringComparison.OrdinalIgnoreCase) || t.Length >= 4 && x.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0;
            };
        }
        else match = e => TypeName(e) == sel;

        // Front-most panel first, so a pop-up's element wins over the screen beneath it.
        for (int k = roots.Count - 1; k >= 0 && hits.Count < (r.All ? MaxMatches : 1); k--)
        {
            var stack = new Stack<VisualElement>();
            stack.Push(roots[k]);
            int seen = 0;
            while (stack.Count > 0 && seen++ < 200_000)
            {
                var e = stack.Pop();
                if (e == null || !Shown(e)) continue;
                if (match(e))
                {
                    var top = Up(e, r.Up);
                    if (!hits.Exists(h => h.Pointer == top.Pointer)) hits.Add(top);
                    if (hits.Count >= (r.All ? MaxMatches : 1)) break;
                }
                for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push(e.hierarchy[i]);
            }
        }
        return hits;
    }

    private static VisualElement Up(VisualElement e, int n)
    {
        for (int i = 0; i < n && e.hierarchy.parent != null; i++) e = e.hierarchy.parent;
        return e;
    }

    private static bool Shown(VisualElement e)
    {
        try
        {
            var rs = e.resolvedStyle;
            return rs.display != DisplayStyle.None && rs.visibility != Visibility.Hidden;
        }
        catch { return false; }
    }

    // A dump the plugin asks for itself (a diagnostic when something it built comes out empty). Once per id.
    internal static void Now(string id, VisualElement e)
    {
        if (e == null || Done.Contains(id)) return;
        Done.Add(id);
        try { Write(new Req { Id = id, Sel = "(plugin) #" + (e.name ?? "") }, new List<VisualElement> { e }); }
        catch (Exception ex) { Note($"dump: {id}: {ex.Message}"); }
    }

    private static void Write(Req r, List<VisualElement> hits)
    {
        // 0.8.1 (WTS idea 25): a dump is FM's screen text, names and all: only with [Privacy] NamesInLogs on
        if (!Out.Names) { Out.Line($"dump: {r.Id} not written: [Privacy] NamesInLogs is off in outlier.cfg"); return; }
        var sb = new StringBuilder();
        sb.Append($"Outlier {Plugin.Version} layout dump '{r.Id}' ({r.Sel}{(r.Up > 0 ? " up=" + r.Up : "")}) {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
        sb.Append($"Screen {Screen.width}x{Screen.height}. Units are UI Toolkit px (world). inline{{...}} = set in code/UXML inline style (beats USS).\n");
        int count = 0;
        bool cut = false;
        for (int h = 0; h < hits.Count; h++)
        {
            var top = hits[h];
            sb.Append($"\n=== match {h + 1} of {hits.Count} ===\n--- ancestors (root first) ---\n");
            var chain = new List<VisualElement>();
            for (var a = top.hierarchy.parent; a != null; a = a.hierarchy.parent) chain.Add(a);
            for (int i = chain.Count - 1; i >= 0; i--) sb.Append(new string(' ', (chain.Count - 1 - i) * 2)).Append(Describe(chain[i])).Append('\n');
            sb.Append("--- subtree ---\n");
            var stack = new Stack<(VisualElement, int)>();
            stack.Push((top, 0));
            while (stack.Count > 0)
            {
                if (count >= MaxElements || sb.Length >= MaxBytes) { cut = true; break; }
                var (e, d) = stack.Pop();
                if (e == null) continue;
                count++;
                sb.Append(new string(' ', Math.Min(d, 60) * 2)).Append('[').Append(d).Append("] ").Append(Describe(e)).Append('\n');
                for (int i = e.hierarchy.childCount - 1; i >= 0; i--) stack.Push((e.hierarchy[i], d + 1));
            }
            if (cut) break;
        }
        if (cut) sb.Append($"\n(cut at {count} elements / {sb.Length / 1024} KB)\n");
        Directory.CreateDirectory(Path.Combine(Out.Dir, "dumps"));
        string name = Path.Combine("dumps", r.Id + ".txt");
        Out.File_(name, sb.ToString());
        Out.Line($"dump: {r.Id} written to outlier-probe\\{name} ({hits.Count} match(es), {count} elements{(cut ? ", cut" : "")})");
    }

    private static string TypeName(VisualElement e)
    {
        try { return e.GetIl2CppType().Name; } catch { return e.GetType().Name; }
    }

    private static string F(float v) => float.IsNaN(v) ? "nan" : v.ToString("0.#");
    private static string C(Color c) => c.a <= 0.001f ? "none" : $"#{ColorUtility.ToHtmlStringRGBA(c)}";
    private static string L(StyleFloat s) => s.keyword == StyleKeyword.Undefined ? F(s.value) : s.keyword.ToString();

    internal static string Describe(VisualElement e)
    {
        var sb = new StringBuilder();
        sb.Append(TypeName(e)).Append(" #").Append(e.name ?? "");
        try
        {
            var il = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses());
            for (int i = 0; i < il.Count; i++) sb.Append(" .").Append(il[i]);
        }
        catch { }
        try
        {
            var wb = e.worldBound;
            var lay = e.layout;
            sb.Append($" | world {F(wb.x)},{F(wb.y)} {F(wb.width)}x{F(wb.height)} layout {F(lay.x)},{F(lay.y)} {F(lay.width)}x{F(lay.height)}");
        }
        catch { }
        try
        {
            var s = e.resolvedStyle;
            sb.Append($" | {s.display} {s.position}");
            if (s.visibility != Visibility.Visible) sb.Append(" hidden");
            if (s.opacity < 0.999f) sb.Append($" opacity {F(s.opacity)}");
            sb.Append($" w {F(s.width)} h {F(s.height)} min {L(s.minWidth)}x{L(s.minHeight)} max {L(s.maxWidth)}x{L(s.maxHeight)}");
            sb.Append($" | flex {s.flexDirection} {s.flexWrap} grow {F(s.flexGrow)} shrink {F(s.flexShrink)} basis {s.flexBasis} align {s.alignItems} justify {s.justifyContent} self {s.alignSelf}");
            if (s.position == Position.Absolute) sb.Append($" ltrb {F(s.left)},{F(s.top)},{F(s.right)},{F(s.bottom)}");
            Quad(sb, "margin", s.marginLeft, s.marginTop, s.marginRight, s.marginBottom);
            Quad(sb, "pad", s.paddingLeft, s.paddingTop, s.paddingRight, s.paddingBottom);
            if (s.borderLeftWidth + s.borderTopWidth + s.borderRightWidth + s.borderBottomWidth > 0)
            {
                Quad(sb, "border", s.borderLeftWidth, s.borderTopWidth, s.borderRightWidth, s.borderBottomWidth);
                sb.Append($" bcol {C(s.borderLeftColor)}/{C(s.borderTopColor)}/{C(s.borderRightColor)}/{C(s.borderBottomColor)}");
            }
            if (s.borderTopLeftRadius + s.borderTopRightRadius + s.borderBottomLeftRadius + s.borderBottomRightRadius > 0)
                sb.Append($" radius {F(s.borderTopLeftRadius)}/{F(s.borderTopRightRadius)}/{F(s.borderBottomRightRadius)}/{F(s.borderBottomLeftRadius)}");
            if (s.backgroundColor.a > 0.001f) sb.Append($" bg {C(s.backgroundColor)}");
            try { if (s.backgroundImage.texture != null || s.backgroundImage.sprite != null || s.backgroundImage.vectorImage != null) sb.Append(" bgimage"); } catch { }
            if (s.unityBackgroundImageTintColor != Color.white) sb.Append($" tint {C(s.unityBackgroundImageTintColor)}");
        }
        catch (Exception ex) { sb.Append(" | style? " + ex.Message); }
        try
        {
            var te = e.TryCast<TextElement>();
            if (te != null)
            {
                var s = e.resolvedStyle;
                string t = Fm.Text(te.text ?? "").Replace("\n", "\\n");
                if (t.Length > 80) t = t.Substring(0, 80) + "…";
                sb.Append($" | text \"{t}\" size {F(s.fontSize)} {s.unityFontStyleAndWeight} col {C(s.color)} align {s.unityTextAlign} ws {s.whiteSpace} overflow {s.textOverflow}");
            }
        }
        catch { }
        try { if (e.pickingMode == PickingMode.Ignore) sb.Append(" | pick ignore"); } catch { }
        try { if (e.hierarchy.childCount > 0) sb.Append($" | children {e.hierarchy.childCount}"); } catch { }
        string inl = Inline(e);
        if (inl.Length > 0) sb.Append(" | inline{").Append(inl).Append('}');
        return sb.ToString();
    }

    private static void Quad(StringBuilder sb, string what, float l, float t, float r, float b)
    {
        if (l == 0 && t == 0 && r == 0 && b == 0) return;
        sb.Append($" {what} {F(l)},{F(t)},{F(r)},{F(b)}");
    }

    // Style properties set inline on the element (StyleKeyword.Null = not set inline).
    private static string Inline(VisualElement e)
    {
        var parts = new List<string>();
        IStyle st;
        try { st = e.style; } catch { return ""; }
        void K(string n, Func<StyleKeyword> k)
        {
            try { var kw = k(); if (kw != StyleKeyword.Null) parts.Add(n); } catch { }
        }
        K("width", () => st.width.keyword); K("height", () => st.height.keyword);
        K("minWidth", () => st.minWidth.keyword); K("minHeight", () => st.minHeight.keyword);
        K("maxWidth", () => st.maxWidth.keyword); K("maxHeight", () => st.maxHeight.keyword);
        K("flexGrow", () => st.flexGrow.keyword); K("flexShrink", () => st.flexShrink.keyword); K("flexBasis", () => st.flexBasis.keyword);
        K("flexDirection", () => st.flexDirection.keyword); K("flexWrap", () => st.flexWrap.keyword);
        K("alignItems", () => st.alignItems.keyword); K("alignSelf", () => st.alignSelf.keyword); K("justifyContent", () => st.justifyContent.keyword);
        K("position", () => st.position.keyword);
        K("left", () => st.left.keyword); K("top", () => st.top.keyword); K("right", () => st.right.keyword); K("bottom", () => st.bottom.keyword);
        K("marginLeft", () => st.marginLeft.keyword); K("marginTop", () => st.marginTop.keyword); K("marginRight", () => st.marginRight.keyword); K("marginBottom", () => st.marginBottom.keyword);
        K("paddingLeft", () => st.paddingLeft.keyword); K("paddingTop", () => st.paddingTop.keyword); K("paddingRight", () => st.paddingRight.keyword); K("paddingBottom", () => st.paddingBottom.keyword);
        K("borderLeftWidth", () => st.borderLeftWidth.keyword); K("borderTopWidth", () => st.borderTopWidth.keyword); K("borderRightWidth", () => st.borderRightWidth.keyword); K("borderBottomWidth", () => st.borderBottomWidth.keyword);
        K("borderColor", () => st.borderLeftColor.keyword);
        K("radius", () => st.borderTopLeftRadius.keyword);
        K("backgroundColor", () => st.backgroundColor.keyword); K("backgroundImage", () => st.backgroundImage.keyword);
        K("color", () => st.color.keyword); K("fontSize", () => st.fontSize.keyword); K("fontStyle", () => st.unityFontStyleAndWeight.keyword);
        K("textAlign", () => st.unityTextAlign.keyword); K("whiteSpace", () => st.whiteSpace.keyword);
        K("opacity", () => st.opacity.keyword); K("display", () => st.display.keyword); K("visibility", () => st.visibility.keyword);
        K("overflow", () => st.overflow.keyword);
        K("translate", () => st.translate.keyword); K("scale", () => st.scale.keyword);
        return string.Join(",", parts);
    }

    private static void Note(string s)
    {
        if (_notes++ < 40) Out.Line(s);
    }
}
