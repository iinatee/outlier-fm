using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Bindable.Events;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.UIElements;
using Document = SI.UI.Document;
using Info = SI.Bindable.PanelRegistry.PanelInfo;
using Panel = SI.Bindable.Panel;
using Position = UnityEngine.UIElements.Position;

namespace Outlier;

// After 0.55.0 (owner 1 Jan 2027, of Squad and Tactics: "Slight hitch as previously noted."): both are made ready beside the screen before anybody asks for them.
//
// A page that is kept is there at once, but it goes with every Continue and every change, and FM makes the next one: in the log of 0.55.0 Squad was whole after 0.41 to 0.59 s with one frame of 44 to
// 50 ms, Tactics after 0.48 to 0.67 s with one of 100 to 106. Keeping them over a Continue would show old figures: FM doesn't tell every ask that is open when something has changed. And making the
// rows in smaller pieces makes none of it shorter. So it is done at another time: while the mouse and the keys rest and nothing moves, a step at a time (PageAheadRule).
//  * It is made as PanelManager.Open makes it, out of FM's own description of it and with what its row asked for it with on the last visit. But FM is told nothing of it: it is in none of FM's lists,
//    and no part of FM or Outlier takes it for one that is open (Away). From then on it is a page that is kept, with all that holds for one: it goes as soon as anything could make it wrong.
//  * When its row is pressed it comes as a page that FM has just made (Comes): the one before it stays until it is whole, and whatever is Outlier's on it is put there. Not by Back: FM keeps how a
//    page was left under the number of that visit, and a page reads it as it is made (Persistence).
//  * FM's description of a page (PanelID) is one of its files, let go of as the page closes. One more hold on it keeps it there, taken while the page is open: so FM's loader has it at hand, and never
//    has to call anybody back later.
//
// After 0.58.2 (its run of 2 Jan 2027: nothing was ready after the first Continue that followed a load). Until then a page was only made once its row had been pressed since the save was loaded: what the row
// asks for it with was learnt from that, and FM's description of it was there to be held. Now neither has to wait for a press (First): what a row asks with is the same in every log but for the team, and the
// description is loaded in a quiet moment, as FM does it.
//
// Whatever fails, this is off for the session, and FM makes the page. [Views] PagesAhead. Log: "pagekeep:".
internal static partial class PageKeep
{
    private const int Made = 1;                          // Panel.State: there, and bound to nothing
    private const int Fills = 4, Drawn = 5;              // the steps of Make: FM fills it, and it has been drawn

    // What it takes to make a page again: as its row asked for it last
    private sealed class Plan { public PageKeepRule.Page Page; public Own Of; public AssetReferenceT<PanelID> From; public Bindings.Key Names; public Document Document; }
    private sealed class Making { public Plan Of; public One K; public int Step; public float At, Stepped, Whole, Longest; public double Ms, Most; }
    private static readonly Dictionary<string, Plan> Known = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, ResourceHandle<PanelID>> Holding = new(StringComparer.Ordinal);      // for good: two small files
    private static PageAheadRule _rule = new();
    private static Plan _plan;                           // of the page that was asked for, until it is there
    private static Making _making;                       // one at a time
    private static IntPtr _fresh;                        // the ask that is answered by one that is ready
    private static bool _ahead;
    private static float _standsAt, _aheadAt;
    private static Panel.OnLoadedCallback _loaded; private static object _loadedKept;

    // ---- for the other parts -----------------------------------------------------------------------------------------------------------------------

    // PagePicture: this ask is answered by a page that is ready
    internal static bool Readied(OpenPanelEvent e) => _fresh != IntPtr.Zero && e != null && e.Pointer == _fresh;
    // PageStay: this is the one that is being made
    internal static bool Readies(VisualElement e) => _making?.K is { P: not null } k && e != null && e.Pointer == k.At;
    // RowPace: FM fills one
    internal static bool Makes => _making is { Step: >= Fills };
    // a page that somebody has asked for is on its way meanwhile: its rows go first, all of them
    internal static bool Waits(IntPtr page) => page != IntPtr.Zero && _making is { } m && m.K.At == page && Fade.HoldsPage;
    // and this is in it
    internal static VisualElement MakesFor(VisualElement e)
    {
        if (_making?.K is not { P: not null } k) return null;
        int up = 0; for (var a = e; a != null && up < 80; a = a.hierarchy.parent, up++) if (a.Pointer == k.At) return k.P;
        return null;
    }
    // Fade: a table that FM begins to fill. It is waited for once the page comes
    internal static bool Collects(StreamedListView l)
    {
        if (_making == null || MakesFor(l) == null) return false;
        var has = _making.K.Tables; if (has.Count < 16 && !has.Exists(t => t.Pointer == l.Pointer)) has.Add(l);
        return true;
    }

    // ---- what it is made from ---------------------------------------------------------------------------------------------------------------------

    // FM is asked for one of these by its row. What it is asked for with is FM's for no longer than that: laid down under a name of our own
    private static void Plans(Own own, OpenPanelEvent e)
    {
        if (!_ahead || !own.Page.Ahead) return;
        try
        {
            if (Known.TryGetValue(own.Page.Name, out var has) && has.Of.Asked == own.Asked) { _plan = has; return; }
            Forget(_plan);
            _plan = new Plan { Page = own.Page, Of = own, From = e.PanelID, Names = e.Arguments is { Count: > 0 } about ? Names(about) : default };
        }
        catch (Exception x) { NotAhead(x); }
    }
    private static void Forget(Plan p) { if (p != null && !Known.ContainsValue(p) && p.Names.IsValid()) Fm.Leave(p.Names); }

    // And it is there
    private static void Planned(Panel p, Own own)
    {
        if (!_ahead || !own.Page.Ahead || _plan is not { } plan || plan.Of.Asked != own.Asked) return;
        _plan = null; string name = own.Page.Name;
        try
        {
            if (!Holding.ContainsKey(name))
            {
                if (Registered(Fms, p)?.PanelID is not { } id || id.ID != own.Page.Uid) { Forget(plan); Note($"#{name} can't be made ready beforehand: FM's description of it isn't there"); return; }
                Holding[name] = Loads(plan.From);
            }
            if (Known.TryGetValue(name, out var old) && old != plan) { Known.Remove(name); Forget(old); }
            plan.Document = p.Document; Known[name] = plan;
            _rule.Visited(name, PagePicture.Day);
        }
        catch (Exception x) { NotAhead(x); }
    }

    // Only while somebody has it already: then it is there on the spot. Later FM would want somebody to call
    private static ResourceHandle<PanelID> Loads(AssetReferenceT<PanelID> from) => ResourcesSubsystem.LoadAssetAsync<PanelID>(from, null, null);

    // ---- before its row was ever pressed -----------------------------------------------------------------------------------------------------------

    // FM's description of a page on its way, in FM's own note of a page: that one says when it is there, without anybody being called
    private sealed class Coming { public Info Info; public AssetReferenceT<PanelID> From; }
    private static readonly Dictionary<string, Coming> Fetched = new(StringComparer.Ordinal);      // over saves as well: it is FM's file
    private static bool _noFirst;                        // for the session
    private static int _saves, _tries; private static float _firstAt;
    private static bool? _has; private static string _shape = "";      // has the club a tactic, in FM's word, and its formation
    private const int Tries = 24, Enough = 4, Anew = 8;  // quiet moments
    private static ClubAsk _tactic; private static int _tacticAt;

    // After 0.58.3 (its run of 2 Jan 2027: "FM didn't say whether there is a tactic", 24 times). It was asked by its path alone, and FM never sends an ask for a team's tactic that has no "boolean"
    // beside it, nor one for a formation without "inpossession" (reference-contexts.txt). So it is asked of the team, from a place of our own that has both, as the recruitment pages and Training do
    private static void AskTactic(TypedValue team)
    {
        if (_tactic != null && _tries - _tacticAt < Anew) return;
        NoAsks(); _tacticAt = _tries; int save = _saves;
        var a = _tactic = new ClubAsk(Part) { At = ClubAsk.PlaceOf(ClubOurs.Club, team, null, true, null, ("boolean", TypedValue.Create(true))) };
        a.Ask(team, "Tactic.HasTactic", v => { if (save == _saves && !v.IsNull) _has = ClubAsk.Yes(v); }, false);
        a.Text(team, "Tactic.FormationNameNoWords", s => { if (save == _saves) _shape = s; }, false);
        a.Pump(long.MaxValue);
    }
    private static void NoAsks() { _tactic?.End(); _tactic = null; }

    // One step, while somebody reads: true if it was one. Each page once after a load, as if its row had been pressed that day
    private static bool First(float now)
    {
        if (_noFirst || now < _firstAt || _tries >= Tries) return false;
        _firstAt = now + 1f;
        try
        {
            var left = PageKeepRule.Pages.Where(p => p.Ahead && !Known.ContainsKey(p.Name)).ToList(); if (left.Count == 0) { _tries = Tries; NoAsks(); return false; }
            // Without a tactic FM's page begins on a new one, and nobody asked for that. The formation is known to be answered, should FM leave the other question open
            if (_has == false) { _tries = Tries; NoAsks(); Note("the club has no tactic yet: no page is made ready before its row was pressed"); return false; }
            bool has = _has == true || _tries >= Enough && _shape.Any(char.IsDigit); var ours = MarkPages.Ours_("team");
            if (++_tries >= Tries)
            {
                NoAsks();
                Note($"#{string.Join(", #", left.Select(p => p.Name))}: not made ready before the row was pressed: " + (Fetched.Count > 0 ? "FM's description of it didn't come" : ours == null ? "FM didn't say which team is yours" : !has ? "FM didn't say whether there is a tactic" : "the page that is open doesn't tell where it goes"));
                return false;
            }
            if (ours == null) MarkPages.Refresh(now);
            if (!has && ours is { } us) AskTactic(us.Value);
            foreach (var page in left)
            {
                if (!Holding.ContainsKey(page.Name)) { if (Fetch(page, now)) return true; continue; }
                if (!has || ours is not { } team || PageAheadRule.First(page.Name, team.Words) is not { } about) continue;
                if (!Fms.TryGetPanel(Rail.OpenPage(), out var open) || open == null || !Layers(Fms, open.Document).Exists(l => l.Layer?.Name == page.Layer)) continue;
                var own = new Own { Page = page, Asked = PageKeepRule.Asked(page.Uid, about), About = about, At = now };
                Known[page.Name] = new Plan { Page = page, Of = own, From = From(page), Names = Names(about, team.Value), Document = open.Document };
                _rule.Visited(page.Name, PagePicture.Day); _firstAt = now + 0.25f;
                Note($"#{page.Name} can be made ready before its row was pressed ({own.Asked}){(_has == true ? "" : ", by the formation " + _shape)}");
                return true;
            }
        }
        catch (Exception x) { _noFirst = true; Out.Line($"{Part}: no page is made ready before its row was pressed, in this session: {Hover.FirstLine(x.Message)} {ClubPage.Where(x)}"); }
        return false;
    }

    private static AssetReferenceT<PanelID> From(PageKeepRule.Page page) => Fetched.TryGetValue(page.Name, out var c) ? c.From : new(MarkPages.Guid(page.Uid) ?? throw new InvalidOperationException($"#{page.Name} isn't in the table of pages"));

    // FM's description of a page. FM's loader has two forms. This one, with one thing beside it, asks whether there is anybody to call, before and after the file is there (27.2.1, LoadInternal), so nobody has
    // to be: the note is looked at. The other (Loads) asks only for a file that is there, and FM would close later on: it is only used once this one is through
    private static bool Fetch(PageKeepRule.Page page, float now)
    {
        if (!Fetched.TryGetValue(page.Name, out var c))
        {
            c = new Coming { From = From(page) }; var all = Fms.m_registry; c.Info = all.Prepare(c.From); all.m_inProgress.Remove(c.Info);
            var handle = new ResourceHandle<PanelID>(); ResourcesSubsystem.LoadAssetAsync<PanelID, Panel.TransitionCompleteCallback>(ref handle, c.From, null, null);
            Fm.SetValue(c.Info, "PanelIDHandle", handle); Fetched[page.Name] = c; _firstAt = now + 0.25f;
            return true;
        }
        if (c.Info.PanelID is not { } id) return false;
        if (id.ID != page.Uid) throw new InvalidOperationException($"FM's description of #{page.Name} is another page's");
        Holding[page.Name] = Loads(c.From); Fms.m_registry.Unregister(c.Info); Fetched.Remove(page.Name); _firstAt = now + 0.25f;      // ours first: it is never let go of in between
        return true;
    }

    // Laid down as FM does it with what a row asks for (Names)
    private static Bindings.Key Names(List<PageKeepRule.Given> about, TypedValue team)
    {
        var key = Fm.Child(Bindings.RootKey, "olrkept"); if (!key.IsValid()) throw new InvalidOperationException("FM made no place for what it is about");
        foreach (var g in about)
        {
            var name = Fm.Span(g.Name);
            if (g.Other) BindingUtils.Remap(Fm.B, key, name, Fm.Span(g.What));
            else Fm.B.Set(ref key, ref name, g.What == "b1" ? TypedValue.Create(true) : team, Bindings.NodeFlags.None, Bindings.SetFlags.Default);
        }
        return key;
    }

    // As PanelBuilder lays down what a page is asked for with. Null: some of it isn't what it was
    private static Bindings.Key? Again(Plan plan)
    {
        foreach (var g in plan.Of.About) if (!g.Other && MarkPages.Now(plan.Names, g.Name) != g.What) return null;
        var key = Fm.Child(Bindings.RootKey, "olrahead"); if (!key.IsValid()) throw new InvalidOperationException("FM made no place for what it is about");
        foreach (var g in plan.Of.About)
        {
            var name = Fm.Span(g.Name);
            if (g.Other) { BindingUtils.Remap(Fm.B, key, name, Fm.Span(g.What)); continue; }
            var from = Bindings.MakeKey(ref plan.Names, ref name); if (Fm.B.Get(ref from) is { } v) Fm.B.Set(ref key, ref name, v, Bindings.NodeFlags.None, Bindings.SetFlags.Default);
        }
        return key;
    }

    // ---- it is made -------------------------------------------------------------------------------------------------------------------------------

    private static bool Restful(float now) => PageAheadRule.Quiet(!Fade.HoldsPage && !Fade.Busy && !PagePicture.Moving && !PageStay.Moving && !RowPace.Moving && !Glide.Moving && Going.Count == 0 && _back == null,
        now - _touched, Ear.Since(now), now - _standsAt);

    // Each beat
    private static void Ahead(float now)
    {
        string ends = !On ? "it is off" : PageKeepRule.Ends(State()); if (ends != null) _standsAt = now;
        if (_making is { } m) { Mark(); Make(m, now, ends); return; }
        if (now < _aheadAt) return;
        _aheadAt = now + 0.25f;
        if (ends != null || !Restful(now) || First(now)) return;
        // Somebody is at work in a window of FM's over the page (run of 0.58.4: Edit Search). Each condition set there is something the game is told, and the pages go for it again
        if (PagePicture.Windows(Beneath.Root)) return;
        foreach (var plan in Known.Values)
        {
            string name = plan.Page.Name;
            if (!_rule.Wants(name, PagePicture.Day, now) || Kept.Exists(k => k.Of.Page == plan.Page) || LeadsBack(plan.Page) || Rail.OpenPage() is var open && (open == 0 || open == plan.Page.Uid) || Here(plan)) continue;
            _rule.Begins(name, PagePicture.Day);
            _making = new Making { Of = plan, At = now, Stepped = now, K = new One { Of = plan.Of, Fresh = true, Room = Room, Since = now } };
            Beat.Wake();
            return;
        }
    }

    // Does Back lead to a visit of it from today? It was let go for something that was changed since, and FM makes that visit again. One from before a Continue is hardly ever gone back to
    private static bool LeadsBack(PageKeepRule.Page page)
    {
        var list = Rail.History.Of?.m_history; int at = Rail.History.At - 1; if (list == null || at < 0 || at >= list.Count) return false;
        var node = list[at]; return node.PanelID == page.Uid && Owns.TryGetValue(node.Identifier, out var own) && own.At > _standsAt;
    }

    // Is there one in any of FM's layers? Tactics stays open under other pages
    private static bool Here(Plan plan)
    {
        foreach (var l in Layers(Fms, plan.Document))
            for (int i = (l.Root?.hierarchy.childCount ?? 0) - 1; i >= 0; i--) if (l.Root.hierarchy[i] is { } e && e.name == plan.Page.Name && e.TryCast<Panel>() != null) return true;
        return false;
    }

    // One step a frame, each of them only while somebody reads. Once FM fills it, it goes on by itself: a few rows a frame (RowPace)
    private static void Make(Making m, float now, string ends)
    {
        var k = m.K; var p = k.P; var plan = m.Of; if (k.Bound <= 0f) k.Over = null;      // bound to nothing yet: nothing in it can be wrong
        string why = ends ?? k.Over ?? (k.Room != Room ? "the screen has another size or look" : now - m.Stepped > (m.Step < Fills ? 60f : PageAheadRule.Slow) ? "it was never whole" : null);
        if (why == null && p != null && m.Step >= Fills && p.panel == null) why = "FM's screen is gone";
        if (why != null) { Drop(why, ends == null || !PageKeepRule.Hurries(true, State())); return; }
        if (m.Step < Fills && !Restful(now)) return;
        Beat.Wake(); m.Longest = Math.Max(m.Longest, Time.unscaledDeltaTime);
        long at = System.Diagnostics.Stopwatch.GetTimestamp(); int step = m.Step; var pm = Fms;
        switch (step)
        {
            case 0:          // PanelBuilder.OpenAsync: FM's note of a page, with the description it is made from. Not in FM's list of those that are on their way: FM would wait for it
                k.Info = pm.m_registry.Prepare(plan.From); pm.m_registry.m_inProgress.Remove(k.Info);
                Fm.SetValue(k.Info, "PanelIDHandle", Loads(plan.From));
                if (k.Info.PanelID is not { } have || have.ID != plan.Page.Uid) throw new InvalidOperationException("FM's description of the page isn't there");
                m.Step++; break;
            case 1:          // PanelManager.Open, from here on
                uint number = PanelManager.s_nextIdentifier; PanelManager.s_nextIdentifier = number == uint.MaxValue ? 1u : number + 1u;
                p = new Panel(k.Info.PanelID, number, pm.m_templatePool) { pickingMode = PickingMode.Ignore };
                k.P = p; k.At = p.Pointer; k.Number = number;
                p.style.flexGrow = 1f; p.Document = plan.Document; k.Info.Panel = p;
                p.style.position = Position.Absolute; p.style.left = p.style.top = p.style.right = p.style.bottom = 0f;
                p.CloseFocusPane();          // the keyboard and the pad have no business on it (Comes opens that)
                m.Step++; break;
            case 2:
                var l = Layers(pm, plan.Document).Find(x => x.Layer?.Name == plan.Page.Layer);
                if (l?.Root is not { } root || !Holds(l)) throw new InvalidOperationException("its layer isn't as expected");
                root.style.display = DisplayStyle.Flex; root.Add(p); p.CloseFocusPane();
                m.Step++; break;
            case 3:
                if (Again(plan) is not { } key) { Drop("what it is about has changed"); return; }
                p.add_OnPanelLoaded(Loaded());                                  // FM calls whoever waits for it, and doesn't ask whether there is anybody
                k.Bound = now; k.Asks = _asks; Ear.Alone(Beat.Count, now); m.Step++;      // before the next line: FM's lists are filled in it
                p.Bind(key); p.CloseFocusPane();
                break;
            case Fills:
                bool whole = (int)p.CurrentState == Active && !RowPace.Coming(p) && (now - k.Bound > 2f || Whole(p));
                if (!whole) { m.Whole = 0f; return; }
                if (m.Whole <= 0f) m.Whole = now;
                if (now - m.Whole < PageAheadRule.Rests) return;
                if (!Same(p, plan.Of)) { Drop("it shows something else"); return; }
                p.style.visibility = Visibility.Visible;                        // it is beside the screen still: drawn now, and not as it comes
                m.Step++; break;
            case Drawn:
                if (now - m.Stepped < PageAheadRule.Rests) return;
                Ready(plan.Page.Row);
                return;
        }
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - at) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; m.Ms += ms; m.Most = Math.Max(m.Most, ms); m.Stepped = now;
    }

    private static Panel.OnLoadedCallback Loaded()
    {
        if (_loaded != null) return _loaded;
        Action<Panel> there = p => { try { if (_making?.K.At == p?.Pointer) p.CloseFocusPane(); } catch (Exception x) { Note("a page made ready: " + Hover.FirstLine(x.Message)); } };
        _loadedKept = there; return _loaded = DelegateSupport.ConvertDelegate<Panel.OnLoadedCallback>(there);
    }

    // It is one of those that are kept from now on. Also when its row is pressed a moment before it is whole: FM has filled it, and what is still to come is waited for as with any page. False: it isn't there
    private static bool Ready(string row)
    {
        if (_making is not { } m || m.Of.Page.Row != row || m.Step < Fills || m.K.Over != null || (int)m.K.P.CurrentState != Active) return false;
        var k = m.K; _making = null; k.Since = Now; Kept.Add(k);
        Note($"#{k.Of.Page.Name} is ready beforehand ({k.Of.Asked}), {Now - m.At:0.0} s after it was begun: {m.Ms:0.0} ms in steps, {m.Most:0.0} the longest; a frame of {m.Longest * 1000:0} ms at most, {k.Tables.Count} tables");
        return true;
    }

    // ---- it isn't used ----------------------------------------------------------------------------------------------------------------------------

    // The one that is being made
    private static void Drop(string why, bool slowly = false)
    {
        if (_making is not { } m) return;
        _making = null; var k = m.K;
        if (k.P != null) { LetGo(k, why, slowly); return; }
        Unseen(k); if (k.Info != null) Fms.m_registry.Unregister(k.Info);
    }

    // LetGo: one that nobody has seen
    private static void Unseen(One k)
    {
        bool day = PageKeepRule.Ends(State()) != null, itself = !day && k.Bound > 0f && !Ear.Pressed && _asks == k.Asks && Now - k.Bound < PageKeepRule.Ear.Settles + 1f; string name = k.Of.Page.Name;
        _rule.Went(name, Now, itself, day);
        if (itself && _rule.Given(name)) Note($"#{name} isn't made ready any more: it goes each time by what it says itself");
    }

    private static void NoPlans()
    {
        Drop("another save"); Forget(_plan); _plan = null; _fresh = IntPtr.Zero;
        foreach (var p in Known.Values) if (p.Names.IsValid()) Fm.Leave(p.Names);
        Known.Clear(); _rule = new PageAheadRule();
        NoAsks(); _saves++; _tries = 0; _firstAt = 0f; _has = null; _shape = "";
    }

    // Whatever failed, FM makes its pages as without this, and those that have been seen stay as they did
    private static void NotAhead(Exception x)
    {
        if (!_ahead) return;
        _ahead = false; _fresh = IntPtr.Zero;
        Out.Line($"{Part}: no page is made ready beforehand in this session: {Hover.FirstLine(x.Message)} {ClubPage.Where(x)}");
        try { Drop("a fault"); } catch { }
        foreach (var k in Kept) if (k.Fresh) k.Over ??= "a fault";
    }
}
