using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Messages in one frame (drawing screens/messages/overhaul-v2, "Build as drawn", 2 Jan 2027; MessageFramePlan draws, MessageFrameRead.cs asks).
//  * The header, the foot and the look of FM's blocks are the skin's. Here: the column at the right with who or what the message is about, for which FM's page is made narrower, and
//    for a job offered to one of the staff, what was found in a match, and a piece of news with what is said of it: a page of ours where FM's was.
//  * Nothing is taken away for good: FM's page gets its width back, and is shown again, as soon as another message is open. Where it isn't clear who a message is about, where FM's blocks
//    have no room beside the column, or where something goes wrong: FM's page as it was, in the same frame.
//  * FM's page is out of sight only for the few frames until it is known what it is about and FM has laid it out beside the column: then it is seen, with the column's ground, and what stands in the
//    column comes when all of it is there, Wait at the most. Only a page of ours is waited for, Longest at the most. Nothing of FM's moves under the eyes.
//  * Nothing of FM's that can be pressed goes out of reach: a page of ours stands only where all FM has to press in its own is on it (Left behind: FM's page), and beside the column every
//    box and button of FM's has to be in sight. Otherwise FM's page as it was, and a line in the log that says why.
//  * The NXGN message is NxgnPage's.
// [Views] MessageFrame. Log: "frame:".
internal static partial class MessageFrame
{
    private const string Part = "messageframe";
    private const uint Messages = 3199626752;           // PortalMessagesTool
    private const float Wait = 0.7f, Longest = 1.6f, Last = 3f, Nothing = 0.12f, Settle = 0.04f;    // for what stands in the column, for a page of ours, before FM's page is shown whatever happens, before no boxes means none, and before what FM has in its page counts

    private static bool _broken; private static int _faults, _notes;
    private static void Note(string s) { if (_notes++ < 200) Out.Line("frame: " + s); }
    private static bool Wanted => !_broken && !MatchMode.Live && Settings.On("MessageFrame") && !Settings.PartOff(Part);

    // FM's
    private static PortalPage.View _page; private static VisualElement _scroll, _top; private static TextElement _title; private static string _raw = ""; private static float _find, _lost;

    private sealed class Host { public VisualElement E; public ClubView V; public int Built = -1; public float W, H; public bool Ready; }
    private static Host _side, _main, _foot; private static bool _hid, _narrow;
    private static readonly List<VisualElement> Gone_ = new();       // FM's parts put out of sight beside ours
    private static readonly HashSet<string> Wide_ = new();           // what FM's blocks are in a message that had no room beside the column: not tried again in this session
    private static float _look; private static int _again;

    internal static void NewSave() { try { Leave(); } catch { } _page = null; _scroll = _top = null; _title = null; _raw = ""; }

    internal static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (!Wanted || League.BeforeCareer || Rail.OpenPage() != Messages) { if (_o != null) Leave(); _raw = ""; return; }
            if (!Find(now)) return;
            string title = PortalPage.TitleOf(_title); int uid = now >= _look ? Uid() : _o?.Uid ?? 0; if (title == "") return;
            if (title != _raw) _again = 0; if (title != _raw || _o != null && uid != 0 && _o.Uid != 0 && uid != _o.Uid) { Leave(); _raw = title; if (!NxgnRule.Is(title)) Begin(title, now); }
            if (_o == null) return; if (_o.Left) { if (now >= _look) { _look = now + 0.2f; Foot(); } return; }
            Read(now);
            if (_o is { Left: false }) Show(now);
        }
        catch (Exception e)
        {
            _broken = ++_faults >= ClubStage.MaxFaults; Out.Line($"frame: {(_broken ? "off for this session" : "this message left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}");
            try { string was = _raw; Leave(); _raw = was; } catch { }
        }
    }

    // By the page (_top), not by FM's scroll view in it: the NXGN page or one of ours can stand in its place, and it would be searched for anew in every frame
    private static bool Find(float now)
    {
        if (PortalPage.Still(_page) && (_main is { Ready: true } ? _main.E.panel != null && ClubStage.Showing(_main.E) : ClubStage.Showing(_top))) { _lost = now; return true; }
        if (_o != null) Leave(); _raw = ""; _page = null; _scroll = _top = null; _title = null; if (now < _find) return false; _find = now - _lost < 1f ? now : now + 0.2f;
        if (Rail.Holder?.panel?.visualTree is not { } root || PortalPage.Find(root) is not { } page) return false;
        _page = page; _scroll = page.Scroll; _top = _scroll.hierarchy.parent; _title = page.Title; _lost = now; return true;
    }
    private static TypedValue Item() => Fm.Context(_scroll, "newsitem", out _);
    private static int Uid() => MessageKeep.Uid(Item()?.Get());

    private static void Hide() { if (_hid) return; _hid = true; _scroll.style.opacity = 0f; }
    private static void Reveal() { if (!_hid) return; _hid = false; _scroll.style.opacity = StyleKeyword.Null; }

    // Waited for: a picture of it taken now would be empty (ArchivePage)
    internal static bool Unseen => _hid && _o != null;
    private static void Leave()
    {
        End(); foreach (var h in new[] { _side, _main, _foot }) Drop(h); _side = _main = _foot = null;
        Back();
        bool nxgn = NxgnPage.Hides(_scroll);        // it ticks first: what it has hidden of the same view stays so
        if (_scroll != null) try { if (_hid) _scroll.style.opacity = StyleKeyword.Null; if (!nxgn) _scroll.style.display = StyleKeyword.Null; if (_under) Above(false); if (nxgn) _scroll.style.opacity = 0f; if (_narrow) _scroll.style.marginRight = StyleKeyword.Null; _scroll.RemoveFromClassList("olr-msg-sided"); } catch { }
        _hid = _narrow = false;
    }
    // FM's page in its place, out of sight under ours: what it has to read goes on coming only while it stands
    private static void Above(bool on)
    {
        _under = on; var s = _scroll.style; if (!on) { s.position = StyleKeyword.Null; s.left = s.right = s.top = s.height = StyleKeyword.Null; s.opacity = StyleKeyword.Null; return; }
        var l = _scroll.layout; s.position = Position.Absolute; s.left = 0; s.right = 0; s.top = l.y; s.height = l.height; s.opacity = 0f;
    }
    private static bool _under;
    private static void Back() { foreach (var e in Gone_) try { e.style.display = StyleKeyword.Null; } catch { } Gone_.Clear(); }
    private static void Drop(Host h) { if (h == null) return; try { h.V?.Dispose(); } catch { } try { h.E?.RemoveFromHierarchy(); } catch { } }
    // FM's page in full, for good: this message has nothing of ours
    private static void ToFm(string why) { Leave(); _o = new Open { Left = true, Uid = Uid() }; if (why != "") Note("as FM has it: " + why); }

    // ---- what stands where ------------------------------------------------------------------------------------------------------------------------------------------------

    private static Host Made(string name, Action<string> does)
    {
        BlackBox.Made("messageframe"); var h = new Host { E = new VisualElement { name = name } }; ClubStage.Dress(h.E); ThemeUi.Page(h.E); h.V = new ClubView(name + "-view", Part, does); h.E.Add(h.V.Root); return h;
    }
    private static bool Good(float v) => !float.IsNaN(v) && v > 1;

    // FM's blocks in this message: the tiles of the grid that is up
    private static List<VisualElement> Tiles()
    {
        var l = new List<VisualElement>(); var all = _scroll.Query<VisualElement>("GridLayoutElementContent", (string)null).ToList();
        for (int i = 0; i < all.Count; i++) { var g = all[i]; if (!ClubStage.Showing(g)) continue; for (int k = 0; k < g.hierarchy.childCount; k++) if (g.hierarchy[k] is { } t && t.resolvedStyle.display != DisplayStyle.None) l.Add(t); if (l.Count > 0) break; }
        return l;
    }
    private static string Kinds(List<VisualElement> tiles) => string.Join(",", tiles.Select(t => { for (var e = t; ;) { if (!string.IsNullOrEmpty(e.name) && e.name != "ElementBindingRoot" || e.hierarchy.childCount == 0) return e.name ?? ""; e = e.hierarchy[0]; } }));

    // All there is to press in a part of FM's page, or that shows what none of ours does. Goes into what it finds too: a button can stand in a table
    private static List<VisualElement> Acting(VisualElement within)
    {
        var o = new List<VisualElement>(); void In(VisualElement e, int deep)
        {
            if (e == null || deep > 120 || e.resolvedStyle.display == DisplayStyle.None || e.resolvedStyle.visibility == Visibility.Hidden) return; if (e.TryCast<Scroller>() != null || e.name == "OlrPast") return;      // OlrPast: ours, to be read from (inbox.py)
            if (e.TryCast<SIButton>() != null || MessageFrameRule.Acts(KindOf(e))) o.Add(e); for (int i = 0; i < e.hierarchy.childCount; i++) In(e.hierarchy[i], deep + 1);
        }
        In(within, 0); return o;
    }
    private static string KindOf(VisualElement e) { try { return e.GetIl2CppType().Name; } catch { return ""; } }
    // What a page of ours would leave behind of FM's: the first of it, or nothing
    private static string LeftBehind()
    {
        var o = _o; foreach (var e in Acting(_scroll))
        {
            if (e.name is "ClubButton" or "NationButton") continue;     // a badge that leads to its club: a picture, and the club is a link in ours
            bool ours = false; if (o.F.Findings != null) for (var a = e; a != null && !ours; a = a.hierarchy.parent) ours = o.Rows.Exists(r => r.Pointer == a.Pointer);
            if (!ours) return $"{KindOf(e)} {e.name}".Trim();
        }
        if (o.F.Findings == null) return ""; for (int i = 0; i < o.Rows.Count; i++) { int n = Buttons(o.Rows[i]).Count; if (n > 1 || n == 1 && !o.F.Findings.Exists(f => f.Row == i || f.Rows.Contains(i) || f.More.Contains(i))) return $"a button of \"{Said(o.Rows[i], "Title")}\""; }
        return "";
    }
    // How many of FM's boxes lie over each other or beyond the sides, and how many of its buttons can't be reached there
    private static int Amiss()
    {
        var seen = _scroll.worldBound; var l = Tiles().ConvertAll(t => t.worldBound).ConvertAll(r => (r.xMin, r.yMin, r.xMax, r.yMax)); int n = MessageFrameRule.Amiss(l, seen.xMin, seen.xMax);
        foreach (var e in Acting(_scroll)) { var r = e.worldBound; if (r.width > 1 && r.height > 1 && (r.xMax > seen.xMax + 3 || r.xMin < seen.xMin - 3)) n++; }
        foreach (var t in Tiles()) { var box = t.worldBound; foreach (var e in Acting(t)) { var r = e.worldBound; if (r.width > 1 && r.height > 1 && (r.xMax > box.xMax + 3 || r.xMin < box.xMin - 3)) n++; } }
        return n;
    }

    private static void Show(float now)
    {
        var o = _o; float age = now - o.At;
        if (!o.Put)
        {
            if (age > Last) { ToFm($"not ready after {age:0.0} s (decided: {o.Decided}, all in: {o.A?.AllIn}, page: {_main?.Ready}, column: {_side?.Ready}, foot: {_foot?.Ready})"); return; }
            // FM's page waits out of sight until it is known what stands beside it
            if (!o.Decided) { if (age > Longest) ToFm("FM didn't say what is in it"); return; }
            if (o.F.Own || o.Offer.Is) { if (!Whole(now) && age < Longest) return; if (!o.F.Own) { Narrow(now); return; } Page(now); return; }
            Narrow(now); return;
        }
        if (now >= _look) { _look = now + 0.2f; Again(now); if (_o != o || o.Left) return; }
        Pumped(now);
    }

    // FM's page with the column beside it
    private static void Narrow(float now)
    {
        var o = _o; var l = _scroll.layout; float w = l.width + (_narrow ? MessageFrameRule.SideW : 0); if (!Good(w) || !Good(l.height)) { if (now - o.At > Longest) ToFm("no room yet"); return; }
        if (o.F.Kind == MsgKind.None) { Reveal(); o.Put = true; Foot(); Note($"about nobody in particular, seen {(now - o.At) * 1000:0} ms after it was opened"); return; }
        if (!_narrow)
        {
            var tiles = Tiles(); o.Blocks = Kinds(tiles); if (!MessageFrameRule.Room(w, tiles.Count > 0) || Wide_.Contains(o.Blocks)) { Wide(now, ""); return; }
            o.Before = Amiss(); _narrow = true; o.Narrowed = now; o.Frames = 0; _scroll.style.marginRight = MessageFrameRule.SideW; _scroll.AddToClassList("olr-msg-sided"); return;
        }
        // FM lays its blocks out again in the next frames; then every one of them has to be in sight
        if (++o.Frames < 4 && now - o.Narrowed < 0.5f && Tiles().Count > 0) return;
        int amiss = Amiss(); if (amiss > o.Before) { if (now - o.Narrowed < 0.15f) return; Wide_.Add(o.Blocks); Wide(now, $"{o.Blocks} has no room beside the column ({amiss} boxes or buttons over each other or beyond the side, {o.Before} without it)"); return; }
        // the advice alone waits for the column and the foot: FM's own tabs and buttons over it go for them, and the list moves up
        bool up = Side(now); if (o.F.Kind == MsgKind.Advice) { Advice(now); FootPump(now); if ((!up || _foot is { Ready: false }) && now - o.At < Wait) return; Advice(now); }
        Reveal(); o.Put = true; Foot(); Note($"{o.F.Kind} beside {(o.Blocks == "" ? "the text" : o.Blocks)}, seen {(now - o.At) * 1000:0} ms after it was opened");
    }
    private static void Wide(float now, string why)
    {
        if (_narrow) { _narrow = false; _scroll.style.marginRight = StyleKeyword.Null; _scroll.RemoveFromClassList("olr-msg-sided"); } Back(); Drop(_side); Drop(_foot); _side = _foot = null; if (why != "") Note(why); Reveal(); _o.Put = true; _o.F.Kind = MsgKind.None; Foot();
    }

    // The column: over FM's page's right edge, as high as it. Its ground stands at once, what is in it comes all together. True: that is there
    private static bool Side(float now)
    {
        var at = _main is { } m ? m.E : _scroll; var l = at.layout; if (!Good(l.height)) return false;
        if (_side == null) { _side = Made("olr-frame-side", Clicked); var s = _side.E.style; s.position = Position.Absolute; s.right = 0; s.width = MessageFrameRule.SideW; s.backgroundColor = KeyFindings.Hex(Olr.Tile); s.borderLeftWidth = 1; s.borderLeftColor = KeyFindings.Hex(Olr.Rule); _side.V.Root.style.opacity = 0f; _top.hierarchy.Add(_side.E); }
        if (Math.Abs(_side.H - l.height) > 0.5f || Math.Abs(_side.W - l.y) > 0.5f) { _side.H = l.height; _side.W = l.y; _side.E.style.top = l.y; _side.E.style.height = l.height; _side.Built = -1; }
        var o = _o; if (!_side.Ready && !o.Full && !(o.A.AllIn && o.Who_) && now - o.At < Wait) return false;
        if (_side.Built != _o.Change && !_side.V.Busy) { _side.Built = _o.Change; Ordered(); _side.V.Show(MessageFramePlan.Side(_o.F, _side.H)); }
        bool up = _side.V.Pump(_side.Ready ? 2 : 8); if (up && !_side.Ready) { _side.Ready = true; _side.V.Root.style.opacity = StyleKeyword.Null; if (now - o.At > 0.3f) Note($"the column was filled {(now - o.At) * 1000:0} ms after it was opened"); } return _side.Ready;
    }

    // A page of ours where FM's was
    private static void Page(float now)
    {
        var o = _o;
        if (_main == null)
        {
            var l = _scroll.layout; if (!Good(l.width) || !Good(l.height)) { if (now - o.At > Longest) ToFm("no room yet"); return; } if (!MessageFrameRule.Room(l.width, false)) { NotOwn(""); return; } if (LeftBehind() is { Length: > 0 } left) { NotOwn($"ours would leave {left} behind"); return; }
            _main = Made("olr-frame-main", Clicked); var s = _main.E.style; s.flexGrow = 1; s.flexShrink = 1; s.flexBasis = 0; s.minHeight = 0; s.alignSelf = Align.Stretch; s.display = DisplayStyle.None; if (o.F.Kind != MsgKind.None) s.marginRight = MessageFrameRule.SideW; s.backgroundColor = KeyFindings.Hex(Olr.Deep);
            _main.W = l.width - (o.F.Kind != MsgKind.None ? MessageFrameRule.SideW : 0); _main.H = l.height; _top.hierarchy.Insert(_top.hierarchy.IndexOf(_scroll) + 1, _main.E);
        }
        if (_main.Built != o.Change && !_main.V.Busy) { _main.Built = o.Change; _main.V.Show(MessageFramePlan.Main(o.F, _main.W, _main.H)); }
        if (!_main.V.Pump(10)) return;
        if (!_main.Ready) { _main.Ready = true; Above(true); _main.E.style.display = DisplayStyle.Flex; return; }
        if (o.F.Kind != MsgKind.None) { Side(now); if (_side == null) return; } o.Put = true; _look = now + 0.3f; Foot(); Note($"{(o.F.Staff != null ? "a job offer" : o.F.Findings != null ? "key findings" : "news")} as our page, seen {(now - o.At) * 1000:0} ms after it was opened ({_main.V.Made} elements, {_main.W:0} x {_main.H:0})");
    }
    // FM's page beside the column after all
    private static void NotOwn(string why) { if (why != "") Note("FM's page, not ours: " + why); var o = _o; var f = o.F; o.Findings_ = o.News_ = false; o.Offer = new(); o.Past?.End(); o.Past = null; f.Staff = null; f.Findings = null; f.Voices = null; }

    // Every so often: another width or height, and what FM has put into its page since
    private static void Again(float now)
    {
        var o = _o;
        // FM put its blocks in, or the next message's in place of the last one's, after it had been decided what this message is: once more, with them
        if (now - o.At < 4f && _scroll.resolvedStyle.display != DisplayStyle.None && Sign() is var seen && seen != o.Was) { if (seen != o.Seen) { o.Seen = seen; return; } if (_again++ < 3) { string was = o.Title; Note($"FM's page changed {(now - o.At) * 1000:0} ms after it was opened"); Leave(); Begin(was, now); } else ToFm("its page keeps changing"); return; }
        if (_main is { Ready: true } && !o.F.Own) { ToFm("there is nothing for a page of ours in it after all"); return; }
        if (_main is { Ready: true } m) { var l = m.E.layout; if (Good(l.width) && Good(l.height) && (Math.Abs(l.width - m.W) > 1 || Math.Abs(l.height - m.H) > 1)) { if (l.width < MessageFrameRule.LeastText) { ToFm($"the message became {l.width:0} wide"); return; } m.W = l.width; m.H = l.height; m.Built = -1; } }
        else if (_narrow && !MessageFrameRule.Room(_scroll.layout.width + MessageFrameRule.SideW, o.Blocks != "")) { Wide(now, $"the message became {_scroll.layout.width:0} wide"); return; }
        else if (_narrow && !o.Checked && now - o.Narrowed > 1f) { o.Checked = true; int amiss = Amiss(); if (amiss > o.Before) { Wide_.Add(Kinds(Tiles())); Wide(now, $"what came later has no room beside the column ({amiss} boxes or buttons, {o.Before} without it)"); return; } }
        if (_under && now - o.At > 4.2f && o.Past is null or { Settled: true }) { Above(false); _scroll.style.display = DisplayStyle.None; }
        if (o.F.Kind == MsgKind.Advice) Advice(now); Foot();
    }

    private static void Pumped(float now)
    {
        var o = _o; if (_side != null) Side(now);
        if (_main is { Ready: true } m) { if (m.Built != o.Change && !m.V.Busy && now >= o.DrawAt) { m.Built = o.Change; o.DrawAt = now + 0.25f; m.V.Show(MessageFramePlan.Main(o.F, m.W, m.H)); } m.V.Pump(2.5); }
        FootPump(now);
    }
    private static void FootPump(float now)
    {
        var o = _o; if (_foot is not { } f) return; if (f.Built != o.Change && !f.V.Busy && Good(f.E.layout.width)) { f.Built = o.Change; f.V.Show(MessageFramePlan.Foot(f.E.layout.width, o.Ack, o.CanAck, o.Apply, o.CanApply)); }
        if (f.V.Pump(2) && f.Built == o.Change) f.Ready = true;
    }

    // FM marks the button it recommends; where it marks none, the one that does something is lit (MessageFrameRule.Main)
    private static void Foot()
    {
        var bar = _top?.hierarchy.parent?.Q("PortalMessagesToolActionBar", (string)null); if (bar == null || bar.Q("Actions", (string)null) is not { } list || !ClubStage.Showing(list)) return; var all = Buttons(list); if (all.Count == 0) return;
        int at = MessageFrameRule.Main(all.ConvertAll(b => (Says(b), b.ClassListContains("buttons-button-primary-default"), b.enabledInHierarchy)));
        for (int i = 0; i < all.Count; i++) if (all[i].ClassListContains("olr-msg-main") != (i == at)) all[i].EnableInClassList("olr-msg-main", i == at);
    }
    private static List<SIButton> Buttons(VisualElement e)
    {
        var o = new List<SIButton>(); void In(VisualElement x, int deep) { if (x == null || deep > 24 || x.resolvedStyle.display == DisplayStyle.None || x.resolvedStyle.visibility == Visibility.Hidden) return; if (x.TryCast<SIButton>() is { } b) { o.Add(b); return; } for (int i = 0; i < x.hierarchy.childCount; i++) In(x.hierarchy[i], deep + 1); } In(e, 0); return o;
    }
    private static string Says(VisualElement e)
    {
        string In(VisualElement x, int deep) { if (x == null || deep > 12 || x.resolvedStyle.display == DisplayStyle.None) return ""; if (x.TryCast<TextElement>() is { } t && Fm.Text(t.text ?? "")?.Trim() is { Length: > 0 } s) return s; for (int i = 0; i < x.hierarchy.childCount; i++) if (In(x.hierarchy[i], deep + 1) is { Length: > 0 } q) return q; return ""; } return In(e, 0);
    }

    // ---- staff's advice ------------------------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement Shown(string name) { var l = _scroll.Query<VisualElement>(name, (string)null).ToList(); for (int i = 0; i < l.Count; i++) if (ClubStage.Showing(l[i])) return l[i]; return null; }
    private static string TextOf(string name) => Shown(name) is { } e ? Says(e) : "";

    // Its topics in the column, for the two tabs over them, and FM's two buttons for all of it at the foot
    private static void Advice(float now)
    {
        var o = _o; if (o.F.Kind != MsgKind.Advice || _side == null && o.Put) return; if (o.Tabs?.panel == null) { if (Shown("ActionsTabButton") is not { } tab) return; o.Tabs = tab.hierarchy.parent; while (o.Tabs != null && o.Tabs.name != "TabButtons") o.Tabs = o.Tabs.hierarchy.parent; if (o.Tabs == null) return; o.Act = tab; o.See = o.Tabs.Q("ObservationsTabButton", (string)null); o.Head = Shown("HeaderFrame"); }
        bool seeing = Shown("ObservationsList") != null && Shown("ActionsList") == null; var (_, actions) = MessageFrameRule.Count(Says(o.Act)); var (_, sees) = MessageFrameRule.Count(Says(o.See));
        var l = new List<MsgPlace> { new() { Title = "Actions", Says = "All", N = actions, Do = "msg:tab:0" } }; o.Topics = Shown(seeing ? "ObservationsList" : "ActionsList") is { } list ? Topics(list) : new();
        void Put(string title) { for (int i = 0; i < o.Topics.Count; i++) { var (says, n) = MessageFrameRule.Count(o.Topics[i].Says); l.Add(new MsgPlace { Title = title, Says = says, N = n, Do = "msg:topic:" + i }); } }
        if (!seeing && o.Topics.Count > 1) Put("Actions"); l.Add(new MsgPlace { Title = "Observations", Says = "All", N = sees, Do = "msg:tab:1" }); if (seeing && o.Topics.Count > 1) Put("Observations"); l[seeing ? l.FindIndex(p => p.Title == "Observations") : 0].On = true;
        string sig = string.Join("|", l.Select(p => $"{p.Title}{p.Says}{p.N}{p.On}"));
        // FM's two buttons; the tactics page has a list of its own in place of one of them, which stays where it is
        var apply = o.Head?.Q("ApplyAllAdviceAllMatchesButton", (string)null)?.TryCast<SIButton>(); var ack = o.Head?.Q("AcknowledgeAllButton", (string)null)?.TryCast<SIButton>(); bool whole = apply != null && ack != null && !Put_(o.Head, "TacticsApplyAllAdviceEnabled") && Only(o.Head, apply, ack);
        if (whole) { o.FmApply = apply; o.FmAck = ack; (o.Apply, o.CanApply, o.Ack, o.CanAck) = (Put_(o.Head, "ApplyAllAdviceAllMatchesButton") ? Said(apply, "ApplyAllActionsLabel") : "", apply.enabledInHierarchy, Put_(o.Head, "AcknowledgeAllButton") ? Said(ack, "AcknowledgeAllLabel") : "", ack.enabledInHierarchy); sig += $"|{o.Apply}{o.CanApply}{o.Ack}{o.CanAck}"; }
        if (sig != o.Sig) { o.Sig = sig; o.F.Places.Clear(); o.F.Places.AddRange(l); o.Change++; }
        // FM's own go only once ours stand in their place, with the same words and nothing of FM's left out
        if (!whole) { if (!o.Said_) { o.Said_ = true; Note($"the advice keeps FM's own buttons over it ({string.Join(", ", Acting(o.Head).ConvertAll(x => x.name))})"); } Back(o.Head); if (_foot != null) { Drop(_foot); _foot = null; } }
        if (whole && _foot == null && (o.Apply != "" || o.Ack != "")) { _foot = Made("olr-frame-foot", Clicked); var s = _foot.E.style; s.height = MessageFramePlan.FootH; s.flexShrink = 0; s.alignSelf = Align.Stretch; _top.hierarchy.Add(_foot.E); }
        if (_side is not { Ready: true }) return; if (o.Act != null && o.See != null && Says(o.Act) != "" && Says(o.See) != "" && Only(o.Tabs, o.Act, o.See)) Away(o.Tabs);
        if (whole && _foot is { Ready: true } && _foot.Built == o.Change && (o.Apply != "" || !Put_(o.Head, "ApplyAllAdviceAllMatchesButton")) && (o.Ack != "" || !Put_(o.Head, "AcknowledgeAllButton"))) Away(o.Head);
    }
    private static string Said(VisualElement b, string label) => b.Q(label, (string)null)?.TryCast<TextElement>() is { } t ? Fm.Text(t.text ?? "")?.Trim() ?? "" : "";
    // Up in its own row, whether or not the row itself is
    private static bool Put_(VisualElement within, string name) { var e = within?.Q(name, (string)null); for (var a = e; a != null && a.Pointer != within.Pointer; a = a.hierarchy.parent) if (a.resolvedStyle.display == DisplayStyle.None) return false; return e != null; }
    // Nothing else to press in there than these two, whether or not it is up itself
    private static bool Only(VisualElement within, VisualElement a, VisualElement b)
    {
        for (int i = 0; i < (within?.hierarchy.childCount ?? 0); i++) foreach (var e in Acting(within.hierarchy[i])) { bool ok = false; for (var x = e; x != null && x.Pointer != within.Pointer && !ok; x = x.hierarchy.parent) ok = x.Pointer == a.Pointer || x.Pointer == b.Pointer; if (!ok) return false; }
        return within != null;
    }
    private static void Back(VisualElement e) { if (e == null) return; int i = Gone_.FindIndex(x => x.Pointer == e.Pointer); if (i < 0) return; Gone_.RemoveAt(i); e.style.display = StyleKeyword.Null; }
    private static void Away(VisualElement e) { if (e == null || Gone_.Exists(x => x.Pointer == e.Pointer)) return; Gone_.Add(e); e.style.display = DisplayStyle.None; }
    private static List<(string Says, VisualElement E)> Topics(VisualElement list)
    {
        var o = new List<(string, VisualElement)>(); var all = list.Query<VisualElement>((string)null, "tile-title-color").ToList(); for (int i = 0; i < all.Count; i++) if (all[i].TryCast<TextElement>() is { } t && ClubStage.Showing(t) && Fm.Text(t.text ?? "")?.Trim() is { Length: > 0 } s) o.Add((s, t)); return o;
    }

    // ---- what is pressed -----------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Clicked(string act)
    {
        if (_o is not { Left: false } o) return; var p = act.Split(':'); int n = p.Length > 2 && int.TryParse(p[2], out int k) ? k : -1;
        void Press(SIButton b, string what) { if (b?.panel == null || !b.enabledInHierarchy) { Note($"FM's button for {what} isn't there"); return; } b.SimulateButtonClick(false); _look = 0; }
        switch (p.Length > 1 ? p[1] : "")
        {
            case "ack": Press(o.FmAck, "all of it read"); break; case "apply": Press(o.FmApply, "all of it done"); break;
            case "tab": Press((n == 1 ? o.See : o.Act)?.TryCast<SIButton>(), "the tab"); if (_scroll.TryCast<ScrollView>() is { } top) top.scrollOffset = Vector2.zero; break;
            case "topic": if (n >= 0 && n < o.Topics.Count && o.Topics[n].E.panel != null && _scroll.TryCast<ScrollView>() is { } s) s.scrollOffset = new Vector2(0, Math.Clamp(o.Topics[n].E.worldBound.yMin - s.contentContainer.worldBound.yMin - 12, 0, Math.Max(0, s.verticalScroller?.highValue ?? 0))); break;
            case "graph": if (n >= 0 && n < o.Rows.Count) Press(Buttons(o.Rows[n]).FirstOrDefault(), "the graph"); break;
        }
    }
}
