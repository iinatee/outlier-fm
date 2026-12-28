using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// The line over a page that isn't the match's own, with its name and Close (MatchOutPlan.cs says which pages and why). FM's page stays as it is.
//
//  * It stands in the page's own panel, over its top edge, where FM keeps the room free that its own bars over a match need; ours are lower (MatchLift). Where there
//    is no such room, the page gives it some at its top.
//  * Close leads to where he was: to Tactics, Set Pieces, Penalties or Opposition Instructions, which FM shuts for such a page, through FM's own button for it;
//    from everywhere else FM shuts the page, and what lies under it is there again. FM's "back" isn't used: it opens earlier pages anew, a team talk among them.
//  * The press is heard on its way down from the top of the screen: FM's bar has a layer of its own, whose empty part may lie over this line.
//  * While such a page is up, the match page under it is out of sight as it is under Tactics (MatchNow.Covered): it stood in the gap over the page (0.24.0).
internal static class MatchOut
{
    private const string Part = "matchout";
    private sealed class Page
    {
        public Panel Panel; public VisualElement Host; public string Name = "", From = "", Title = "", Who = ""; public (string, float, float) Drawn; public float At, OutAt = -1, W, H, NextRoom; public bool Inside, Gave;
        public StyleLength Pad; public ClubView View; public ClubAsk Ask; public readonly MatchLeave Leave = new(); public Action Undo; public readonly List<object> Kept = new();
    }
    private static Page _p; private static int _notes, _faults; private static bool _off;
    private static string _tool = ""; private static VisualElement _toolOf; private static float _toolGone;      // the page of the match that was open last
    private static readonly List<VisualElement> Around = new();                                                       // the screens around a match FM has open

    internal static bool Up => _p != null;
    private static bool News => Around.Exists(e => MatchOutRule.Barless(e.name) && e.areAncestorsAndSelfDisplayed);
    private static void Note(string s) { if (_notes++ < 80) Out.Line($"{Part}: {s}"); }

    public static void Opened(VisualElement panel)
    {
        if (panel == null) return; string name = panel.name ?? ""; float now = Time.realtimeSinceStartup;
        if (MatchOutRule.Button(name) != "") { _tool = name; _toolOf = panel; _toolGone = -1; return; }
        if (MatchOutRule.Flows(name)) { Around.RemoveAll(e => e.panel == null); Around.Add(panel); return; }
        if (_off || !Settings.On("MatchClose") || Settings.PartOff(Part)) return;
        try
        {
            Around.RemoveAll(e => e.panel == null); bool around = Around.Exists(e => e.areAncestorsAndSelfDisplayed); if (!MatchMode.Live && !around || !MatchOutRule.Needs(Layer(panel), name, MatchMode.Live, around) || panel.TryCast<Panel>() is not { } fm) return;
            if (MatchOutRule.GoesOn(name, MatchMode.Live, News)) { End(); Note($"{name} after the match's news: the game goes on, no line"); return; }
            Watch(now); string from = MatchOutRule.From(_p != null, _p?.From ?? "", MatchMode.Live ? _tool : "", _toolOf?.panel != null, now - _toolGone); End();
            _p = new Page { Panel = fm, Name = name, From = from, At = now, Title = MatchOutRule.Called(name, Said(fm)) }; MatchNow.Lies(panel);
            Note($"{name} opened over {(MatchMode.Live ? "the match" : "a screen around it")}{(from == "" ? "" : $", from {from}")}: \"{_p.Title}\"");
        }
        catch (Exception e) { Fault(e); }
    }

    public static void Tick(float now)
    {
        Watch(now); if (_p is not { } p) return;
        try
        {
            // shut, by us or by FM (a moment out of the tree isn't its end)
            if (p.Panel.panel == null || p.Leave.On && !p.Panel.areAncestorsAndSelfDisplayed) { if (p.OutAt < 0) p.OutAt = now; if (p.Leave.On || now - p.OutAt > 0.3f) { if (p.Leave.On) Note($"{p.Name} closed {(now - p.Leave.From) * 1000:0} ms after the press{(p.From == "" || _toolOf?.panel == null ? "" : ", back on " + _tool)}"); End(); } return; }
            p.OutAt = -1; p.Ask?.Pump(Idle.ForPage(1)); if (now >= p.NextRoom) { p.NextRoom = now + (p.Host == null ? 0 : 0.2f); Room(p, now); }
            if (p.Host != null) { if (p.Drawn != (p.Who, p.W, p.H)) { p.Drawn = (p.Who, p.W, p.H); p.View.Show(MatchOutPlan.Line(p.Title, p.Who, p.W, p.H)); } p.View.Pump(2); }
            switch (p.Leave.Look(p.Leave.On && p.From != "" && MatchNow.Has(MatchOutRule.Button(p.From)), now))
            {
                case MatchLeave.Do.Button: if (!MatchNow.Go(MatchOutRule.Button(p.From))) Note("FM's button for " + p.From + " took no press"); break;
                case MatchLeave.Do.Close: MatchNow.Rises(p.Panel); ManualSingleton<PanelManager>.Instance.Close(p.Panel, PanelCloseOptions.None); break;
                case MatchLeave.Do.Lost: Note($"FM doesn't close {p.Name}"); break;
            }
        }
        catch (Exception e) { Fault(e); }
    }
    private static void Watch(float now) { if (_toolOf != null && _toolGone < 0 && _toolOf.panel == null) _toolGone = now; }
    private static void Fault(Exception e) { _off = ++_faults >= ClubStage.MaxFaults; Note($"{(_off ? "off for this session" : "fault")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); End(); }

    public static void End()
    {
        if (_p is not { } p) return; _p = null; p.Leave.End(); MatchNow.Rises(p.Panel); try { p.Undo?.Invoke(); } catch { } try { p.Ask?.End(); p.View?.Dispose(); } catch { } try { p.Host?.RemoveFromHierarchy(); } catch { }
        if (p.Gave) try { p.Panel.style.paddingTop = p.Pad; } catch { }
    }

    // FM's layers are elements with their names (ReportBody, MenuBody ...), the panels in them
    private static string Layer(VisualElement panel) { int up = 0; for (var e = panel.hierarchy.parent; e != null && up++ < 8; e = e.hierarchy.parent) if (e.name is "ReportBody" or "Report" or "MenuBody" or "Menu" or "CardBody") return e.name; return ""; }
    private static string Said(Panel p) { try { return ClubRead.Said(Fm.Text(p.PanelID?.Title.GetTranslatedString() ?? "")); } catch { return ""; } }

    private static void Room(Page p, float now)
    {
        var at = p.Panel.worldBound; if (!(at.width > 100) || p.Inside && p.Host != null && Math.Abs(at.width - p.W) < 0.5f) return;
        float gap = MatchLift.Gap(p.Panel, out bool cut);
        // around a match our own bar isn't there: how far FM's leaves room over its pages is measured as for our pages at the breaks and the talk
        if (float.IsNaN(gap) && p.Panel.panel.visualTree is { } root && (root.Q("ContinuePanel", (string)null) ?? root.Q("BindingRoot_TeamTalkHeaderPanel", (string)null)) is { } bar) gap = MatchLift.Above(p.Panel, bar, out _);
        bool none = !MatchMode.Live && News;
        var (high, inside) = MatchOutRule.Room(gap, cut, now - p.At, none); if (high <= 0 || p.Host != null && Math.Abs(high - p.H) < 0.5f && Math.Abs(at.width - p.W) < 0.5f) return;
        if (p.Host == null) { Mount(p); p.Inside = inside; Note($"{p.Name}: {(inside ? $"no room over it ({(float.IsNaN(gap) ? "no bar measured" : $"{gap:0}")}{(cut ? ", cut off" : "")}): it has the line at its top" : $"the line stands in the {gap:0} over it")}, {at.width:0} wide"); }
        p.W = at.width; p.H = high; var s = p.Host.style; s.left = 0; s.top = p.Inside ? 0 : -high; s.width = at.width; s.height = high; if (p.Inside && !p.Gave) { p.Gave = true; p.Pad = p.Panel.style.paddingTop; p.Panel.style.paddingTop = high; }
    }

    private static void Mount(Page p)
    {
        BlackBox.Made(Part); var h = p.Host = new VisualElement { name = "olr-" + Part, pickingMode = PickingMode.Position }; h.style.position = Position.Absolute; h.style.overflow = Overflow.Hidden; ClubStage.Dress(h);
        p.View = new ClubView("olr-" + Part + "-view", Part, _ => Close(p)); h.Add(p.View.Root); p.Panel.hierarchy.Add(h);
        // whose page it is, as the page itself has it
        VisualElement inner = p.Panel; for (int i = 0; i < 4 && inner.hierarchy.childCount > 0; i++) inner = inner.hierarchy[0];
        foreach (string of in new[] { "player", "person", "nonplayer", "club", "team" })
        {
            TypedValue v = null; try { v = Fm.Context(inner, of, out _, true); } catch { } if (v?.Get() == null) continue;
            p.Ask = new ClubAsk(Part) { At = ClubAsk.PlaceIn(inner) }; p.Ask.Text(Fm.Rewrap(v), "Name", s => p.Who = s, false); break;
        }
        var root = p.Panel.panel.visualTree;
        Action<PointerDownEvent> safe = e => { try { if (_p != p || e.button != 0 || p.Host?.panel == null) return; var (x, y, w, bh) = MatchOutPlan.Button(p.W, p.H); var o = p.Host.worldBound; if (!new Rect(o.x + x, o.y + y, w, bh).Contains(e.position) || Beneath(e.target?.TryCast<VisualElement>())) return; e.StopPropagation(); Close(p); } catch (Exception q) { Note("a press: " + Hover.FirstLine(q.Message)); } };
        var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(safe); p.Kept.Add(safe); p.Kept.Add(d); root.RegisterCallback(d, TrickleDown.TrickleDown); p.Undo = () => root.UnregisterCallback(d, TrickleDown.TrickleDown);
    }

    // What was pressed is a card, a question or a menu that lies over the page: the press is theirs. One of FM's layers or what fills it whole isn't: an empty one
    // may lie over everything, and Close would be dead
    private static bool Beneath(VisualElement hit)
    {
        if (hit == null || hit.panel == null || hit.worldBound.width > hit.panel.visualTree.worldBound.width * 0.9f) return false;
        for (var e = hit; e != null; e = e.hierarchy.parent) if (e.name is "CardBody" or "Card" or "ModalDialog" or "Overlay") return true; return false;
    }
    private static void Close(Page p) { if (_p == p) p.Leave.Start(p.From != "", Time.realtimeSinceStartup); }
}

// What it needs of the match page
internal static partial class MatchNow
{
    // A page lies over the match page, as Tactics does; and it is about to go
    internal static void Lies(VisualElement page) { _over = page; _overAt = Time.realtimeSinceStartup; }
    internal static void Rises(VisualElement page) { if (_over != null && page != null && _over.Pointer == page.Pointer) _over = null; }
    // FM's button in the match's bar for one of the match's pages: from one page to the next the match page isn't shown
    private static SIButton For(string button) => _p is not { } p || button == "" ? null : On(p, button) ?? (button == "Tactics" ? Way(p) : null);
    internal static bool Has(string button) => For(button) != null;
    internal static bool Go(string button) { if (For(button) is not { } b) return false; _tabAt = Time.realtimeSinceStartup; b.SimulateButtonClick(false); return true; }
}
