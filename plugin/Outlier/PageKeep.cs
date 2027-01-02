using System;
using System.Collections.Generic;
using System.Linq;
using FM.GamePlugin;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using SI.Bindable.Events;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;
using Info = SI.Bindable.PanelRegistry.PanelInfo;
using Layer = SI.Bindable.PanelManager.LayerInfo;
using Panel = SI.Bindable.Panel;

namespace Outlier;

// After 0.51.0 (owner 29 Dec 2026, on 0.51: "It's a noticeable stutter that's only present on fm's own screens and it needs to go.", "Is it really necessary to build them entirely every
// time they're loaded?", "Could the structure/skeleton of each skin be held whilst the data displayed is refreshed each time it's loaded?"): Squad and Tactics stay standing once they are left,
// and after 0.53.0, with [Views] MorePagesKept, which starts off, News and Player Database too (PageKeepRule.Pages).
//
// Measured in his game: of the 257 ms FM works on each visit to Squad, 57 are its structure, 73 its figures, 115 style, layout and drawing, and 12 taking the old page apart. A page that
// stays costs none of it. FM does the same with its own main screens under other pages; for these it can't, as they are closed.
//  * FM closes a page in PanelManager.PanelClosed or, where nothing is left in its layer, from Panel.Hide. For one of these, opened by its own row, everything FM does there is done here but for
//    taking it apart: the panel manager, the history, the bar and the navigation are told in FM's order, it is out of FM's lists, and stands beside the screen, bound as before.
//  * Its row, or Back to that very visit, puts it in its place again: FM is told what it is told of a page that opens, and the page before it closes as ever.
//  * It is only ever shown again as good as new (PageKeepRule): FM goes on writing its figures into it, and it goes as soon as the game is told anything that could change one, with each
//    Continue, match and save, and with what is saved in Preferences. Then FM makes it anew, as always. Taking it apart is one frame of 30 to 59 ms, nearly all of
//    it in one call of FM's, and that comes right after whatever you had just pressed. With MorePagesKept it waits beside the screen for a moment in which nothing moves and nobody touches the mouse
//    (PageKeepRule.MayGo), and with a Continue until FM has the press and works under Outlier's panel (DayGoes).
//  * One second after it came back it is looked at whether it is there, in FM's words too. If not, this is off for the session, and FM opens the page.
// FM's own things are written to in one place only: the three lists a page is in while it is open.
// [Views] PagesKept, MorePagesKept: off, all of this is as it was seen to work in 0.53.0. Log: "pagekeep:".
// After 0.55.0, with [Views] PagesAhead: one can also be made ready before anybody has opened it (PageAhead.cs). Fresh, below, is one of those that nobody has seen yet.
internal static partial class PageKeep
{
    private const string Part = "pagekeep";
    private static readonly string[] Pages = { "MenuBody", "ReportBody", "Report" };       // from the lowest up
    private const int Active = 3;                  // Panel.State

    // A page that was opened by its own row: what it was asked for
    private sealed class Own { public PageKeepRule.Page Page; public string Asked; public List<PageKeepRule.Given> About; public float At; }
    // One that stands beside the screen. Over: why it isn't to come back any more, null: it may
    private sealed class One { public Panel P; public IntPtr At; public uint Number; public Own Of; public Info Info; public string Over; public float Since, None; public (int, int, int, bool) Room;
        public bool Fresh; public float Bound; public int Asks; public readonly List<StreamedListView> Tables = new(); }

    private static readonly List<One> Kept = new();
    internal static int Count => Kept.Count + Going.Count;
    // One that is being taken apart, a step at a time
    private sealed class Leaving { public One K; public string Why; public int Step, Faults, Waited = -1; public float At; public double Ms, Most; public PanelManager Pm; public VisualElement Root; }
    private static readonly List<Leaving> Going = new();
    // What a page took the place of as it came back: put out of sight at once, until FM has taken it off. FM reads from where a page stands whether it is to be seen (Panel.IsVisible), so how it
    // was is noted before that. On 0.54.0 it wasn't: News, left for Squad, was taken for one FM had hidden, and never kept
    private readonly record struct Aways(VisualElement El, bool Whole, bool Seen);
    private static readonly List<Aways> Gone = new();
    private static readonly Dictionary<uint, Own> Owns = new();          // by FM's number for one opening of a page, which it keeps for Back
    private static Own _asked;                                           // by its row, and not there yet
    private static IntPtr _took; private static One _takes;              // the ask that is answered by one that stands, and that one
    private static string _row = ""; private static float _rowAt = -100f;
    private static bool _on, _broken, _quiet;
    private static int _notes, _asks, _faults, _unlike;
    private static float _lookAt;
    // the one that came back last, until it is known to be there
    private static One _back; private static float _backAt; private static int _backAsks, _backIndex; private static string _how = "";
    private static readonly List<int> Lengths = new();                   // of the frames after it, for the log
    private static double _ms;

    internal static bool On => _on && !_broken && Settings.On("PagesKept") && !Settings.PartOff(Part);
    private static bool _more;                      // News and Player Database too, and all else that came with them
    private static float Now => Time.realtimeSinceStartup;
    private static void Note(string s) { if (_notes++ < 250) Out.Line($"{Part}: {s}"); }
    private static PanelManager Fms => ManualSingleton<PanelManager>.Instance;

    public static void Install(Harmony h)
    {
        _more = Settings.On("MorePagesKept");
        // What the game is told has to be heard, or nothing may stay: these two first
        var plugin = typeof(GameInteropSubsystem).Assembly.GetType("FM.GamePlugin.GamePlugin") ?? throw new TypeLoadException("FM's way to the game wasn't found");
        h.Patch(AccessTools.Method(plugin, "SendEvent"), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Tells)));
        h.Patch(AccessTools.Method(typeof(GameInteropSubsystem), nameof(GameInteropSubsystem.UpdateChannelData)), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Writes)));
        // Before HomeTurn, which keeps a main screen that is open and lies under another page, and after it: it tells the others what is asked for while the page before is still there
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.OnOpenPanelEvent), new[] { typeof(OpenPanelEvent) }), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Asked)) { priority = Priority.First });
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.OnOpenPanelEvent), new[] { typeof(OpenPanelEvent) }), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Brings)) { priority = Priority.Last });
        h.Patch(AccessTools.Method(typeof(PanelHistoryManager), nameof(PanelHistoryManager.OpenPanel), new[] { typeof(int), typeof(Panel.TransitionCompleteCallback) }), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Returns)));
        // After PageStay and HomeTurn, which let FM wait for the page they hold
        h.Patch(AccessTools.Method(typeof(PanelManager), nameof(PanelManager.PanelClosed), new[] { typeof(Panel), typeof(bool) }), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Shuts)) { priority = Priority.Last });
        h.Patch(AccessTools.Method(typeof(Panel), nameof(Panel.Hide), new[] { typeof(Panel.HideTransition), typeof(Panel.TransitionCompleteCallback) }), prefix: new HarmonyMethod(typeof(PageKeep), nameof(Hides)) { priority = Priority.Last });
        _on = true; _ahead = Settings.On("PagesAhead");
        Out.Line($"{Part}: {string.Join(", ", PageKeepRule.Kept(_more).Select(p => "#" + p.Name))} stay standing once they are left, until the game goes on or is told something" + (_more ? "; taken apart while nobody touches the mouse" : "")
            + (_ahead ? $"; {string.Join(", ", PageKeepRule.Pages.Where(p => p.Ahead).Select(p => "#" + p.Name))} are made ready beforehand" : ""));
    }

    // ---- for the other parts -----------------------------------------------------------------------------------------------------------------------

    // Rail: a row of the list is pressed
    internal static void Pressed(string row) { _row = row; _rowAt = Now; }

    // This row's page will be there by itself
    internal static bool Stands(string row)
    {
        if (Kept.Count == 0 && _making == null || !On) return false;
        Mark(); Ready(row);
        try { foreach (var k in Kept) if (k.Of.Page.Row == row) return k.Over == null && Rail.OpenPage() is var open && open != 0 && open != k.Of.Page.Uid; } catch { }
        return false;
    }

    // FM's number of one opening of a page: does that stand beside the screen?
    internal static bool Has(uint number) { Mark(); if (number != 0) foreach (var k in Kept) if (k.Number == number && k.Over == null) return true; return false; }

    // Beside the screen, or on its way out and put there: not one of the pages that are open
    internal static bool Away(VisualElement e)
    {
        if (Kept.Count + Gone.Count + Going.Count == 0 && _making == null || e == null) return false;
        var at = e.Pointer; if (_making is { } m && m.K.At == at) return true;
        foreach (var k in Kept) if (k.At == at) return true;
        foreach (var l in Going) if (l.K.At == at) return true;
        foreach (var g in Gone) if (g.El.Pointer == at) return true;
        return false;
    }

    // A part of one of those: whoever works on a page rests meanwhile (after 0.53.0: RecruitData)
    internal static bool Beside(VisualElement e)
    {
        if (Kept.Count + Gone.Count + Going.Count == 0 && _making == null) return false;
        int up = 0; for (var a = e; a != null && up < 60; a = a.hierarchy.parent, up++) if (Away(a)) return true;
        return false;
    }

    // HomeTurn: this ask is answered
    internal static bool Took(OpenPanelEvent e) => _took != IntPtr.Zero && e != null && e.Pointer == _took;

    // Fade: FM's navigation is told of a page that has been there before. Nothing on it is new to anybody
    internal static bool Quiet => _quiet;

    // Fade, for every page FM announces
    internal static void Opened(VisualElement element)
    {
        if (_asked is not { } own || element == null) return;
        try
        {
            VisualElement page = null; int up = 0;
            for (var a = element; a != null && up < 6; page = a, a = a.hierarchy.parent, up++)
            {
                if (Array.IndexOf(Pages, a.name) < 0) continue;
                if (Now - own.At > PageKeepRule.Opens) { _asked = null; return; }
                if (a.name != own.Page.Layer || page?.TryCast<Panel>() is not { } p || p.PanelID?.ID != own.Page.Uid || p.Identifier == 0) return;
                if (!Same(p, own)) { _asked = null; Note($"#{own.Page.Name} came about something else than it was asked for ({own.Asked})"); return; }
                if (Owns.Count > 100) Owns.Clear();
                Owns[p.Identifier] = own; _asked = null; Planned(p, own);
                return;
            }
        }
        catch (Exception x) { Fail(x); }
    }

    // Something that no page can be kept over, told by whoever knows of it. That may be in the middle of FM's work: it is only written down here
    private static volatile string _over;
    internal static void Over(string why) { if (Kept.Count > 0 || _making != null) _over ??= why; }
    private static void Mark() { if (_over is not { } why) return; _over = null; foreach (var k in Kept) k.Over ??= why; if (_making is { } m) m.K.Over ??= why; }

    // ---- what the game is told ----------------------------------------------------------------------------------------------------------------------

    private static readonly PageKeepRule.Ear Ear = new();
    private static readonly HashSet<string> Heard = new();               // each once, for the log
    private static int _main;                                            // the thread the screen is drawn in
    // With no page kept it is only listened to for the log, and to know what pages say by themselves as they open
    private static bool Hears => Kept.Count > 0 || _making != null ? _over == null : Heard.Count < 80 && !MatchMode.Live && Ear.Since(Now) < PageKeepRule.Ear.Settles;

    private static void Tells(uint __0)
    {
        if (!PageKeepRule.Changes(__0, _more)) return;
        if (Environment.CurrentManagedThreadId != _main) { Over("the game was told something from the side"); return; }
        if (Hears) Hear(__0.ToString("X8"), true, __0);
    }
    private static string Word(uint id) { try { return ((InteropEventIDs)unchecked((int)id)).ToString().Replace("EventFmx", ""); } catch { return id.ToString("X8"); } }

    private static void Writes(Bindings.Key __0)
    {
        if (Environment.CurrentManagedThreadId != _main) { Over("something was changed from the side"); return; }
        if (!Hears) return;
        string path; try { path = Fm.B.GetPathDebug(ref __0) ?? ""; } catch { path = ""; }
        if (!PageKeepRule.Nothing(path, _more)) Hear(path, false, 0);
        else if (Heard.Count < 80 && Heard.Add("?" + PageKeepRule.Short(path))) Note($"heard, and no change: {PageKeepRule.Short(path)}");
    }

    private static void Hear(string what, bool told, uint id)
    {
        if (!told) what = PageKeepRule.Short(what);
        bool counts = Ear.Counts(what, told, Beat.Count, Now), fresh = Heard.Count < 80 && Heard.Add((counts ? "+" : "-") + what);
        if (!counts && !fresh) return;
        string name = told ? "the game was told " + Word(id) : what == "" ? "something without a name was changed" : what + " was changed";
        if (fresh) Note($"heard: {name}; {(counts ? "it counts" : "the page's own as it opens")} ({Ear.Said})");
        if (counts) Over(name);
    }

    private static float _touched; private static Vector2 _mouse;         // when the mouse or a key was last touched

    // In every frame: was something pressed? What a press leads to is known by the page FM is asked for after it
    private static void Presses()
    {
        var m = UnityEngine.InputSystem.Mouse.current; var k = UnityEngine.InputSystem.Keyboard.current; var g = UnityEngine.InputSystem.Gamepad.current;
        if (_more && Going.Count > 0 || _ahead)
        {
            var at = m?.position.ReadValue() ?? _mouse;
            if ((at - _mouse).sqrMagnitude > 1f || m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.scroll.ReadValue().y != 0f) || k != null && k.anyKey.isPressed) { _mouse = at; _touched = Now; }
        }
        if (m != null && (m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame || m.backButton.wasPressedThisFrame || m.forwardButton.wasPressedThisFrame)
            || k != null && k.anyKey.wasPressedThisFrame
            || g != null && (g.buttonSouth.wasPressedThisFrame || g.buttonEast.wasPressedThisFrame || g.buttonWest.wasPressedThisFrame || g.buttonNorth.wasPressedThisFrame)) Ear.Press();
    }

    private static PageKeepRule.State State() => new(Closing.Gone, MatchMode.Live, !League.BeforeCareer, ContinueCard.On || ProcTime.Up, SaveLoad.Loading, Rail.Beside);

    // ---- it is left ------------------------------------------------------------------------------------------------------------------------------------

    // FM closes a page: PanelManager.Tick once the next one is there. False: it is done
    private static bool Shuts(Panel __0, bool __1)
    {
        if (Owns.Count == 0 || __0 == null) return true;
        if (PageStay.Holding(__0)) return false;
        return __1 || !Stays(__0);
    }

    // FM takes a page off the screen, and closes it once it is off. Only for one that is closing: FM hides others too
    private static bool Hides(Panel __instance)
    {
        if (Owns.Count == 0 || __instance == null) return true;
        if (PageStay.Holding(__instance) || HomeTurn.Holding(__instance)) return false;
        return !Stays(__instance);
    }

    private static bool Stays(Panel p)
    {
        if (!On) return false;
        bool began = false; One one = null;
        try
        {
            Mark();                                          // what was told before this one stays is about the others
            if (!Owns.TryGetValue(p.Identifier, out var own) || (int)p.CurrentState != Active || p.PanelID is not { } id || id.ID != own.Page.Uid) return false;
            var pm = Fms; var all = Layers(pm, p); var l = Of(all, p); if (l == null || l.Closing is not { } closing || !closing.Contains(p)) return false;
            // everything is looked up first: from the first change on nothing may fail for want of something
            string why = PageKeepRule.Ends(State());
            var info = why == null ? Registered(pm, p) : null; var ticks = GameSubsystems.Get<TickSubsystem>(); var ticked = pm.TryCast<ITickable>(); var root = l.Root; var layer = l.Layer;
            int gave = Gone.FindIndex(g => g.El.Pointer == p.Pointer);
            why ??= PageKeepRule.Not(new PageKeepRule.Left(Whole(p) && (gave < 0 || Gone[gave].Whole), Same(p, own), Open(all, p), Twice(p), gave < 0 ? p.IsVisible : Gone[gave].Seen, info != null && ticks != null && ticked != null && Holds(l)));
            if (why != null) { Note($"#{own.Page.Name} goes as FM has it: {why}"); return false; }
            var focus = GameSubsystems.Get<FocusSubsystem>(); var nav = NavigationManager.Exists() ? NavigationManager.Instance : null;
            float from = Now;
            one = new One { P = p, At = p.Pointer, Number = p.Identifier, Of = own, Info = info, Since = from, Room = Room };

            // As PanelManager.PanelClosed does it, in its order, but for taking the page apart
            began = closing.Remove(p); if (!began) return false;
            int closes = pm.m_numClosingPanels - 1; pm.m_numClosingPanels = closes; if (closes == 0) ticks.Unregister(ticked);
            pm.m_registry.m_panelInfos.Remove(info);           // FM asks this one whether a page is open
            Kept.Add(one); Gone.RemoveAll(g => g.El.Pointer == one.At);      // it may have given way to another of these, that came back
            pm.m_onPanelClosed?.Invoke(id, p.Identifier);
            PanelManager.UnblockAllInput(p);
            focus?.ReleaseUnityFocusWithin(p);
            p.CloseFocusPane();
            Aside(p);
            UIVisibilityListener.TriggerVisibilityChanged(p, false);
            Fade.Cancel(p); PageStay.Gone(p); HomeTurn.Gone(p);
            p.style.opacity = new StyleFloat(StyleKeyword.Null);
            pm.m_onNewHighestPanelAfterClosing?.Invoke(pm.GetHighestOpenPanelUpToLayer(layer));
            nav?.OnPanelClosed(p, layer);
            Note($"#{own.Page.Name} stays standing ({own.Asked}), in {(Now - from) * 1000:0.0} ms");
            Beat.Wake();
            return true;
        }
        catch (Exception x)
        {
            if (one != null && began) { if (!Kept.Contains(one)) Kept.Add(one); LetGo(one, "a fault"); }
            Fail(x);
            return began;                                     // FM's own way still, where nothing was changed
        }
    }

    // ---- it comes back ----------------------------------------------------------------------------------------------------------------------------------

    // FM is asked for a page: is it one that stands?
    private static void Asked(OpenPanelEvent __0)
    {
        _took = _fresh = IntPtr.Zero; _takes = null;
        if (__0 == null || !On) return;
        try
        {
            Ear.Asked(Beat.Count, Now, Now - _rowAt < PageKeepRule.Press);
            uint uid = MarkPages.Uid(__0.PanelID?.AssetGUID); if (uid == 0) return;
            _asks++; Mark();
            if (PageKeepRule.Of(uid, _more) is not { } page) return;
            for (int i = Going.Count - 1; i >= 0; i--) if (Going[i].K.Of.Page == page) Finish(Going[i]);      // two of one page at a time would be one too many for whoever looks for it by name
            bool row = _row == page.Row && Now - _rowAt < PageKeepRule.Press, plain = __0.RebindMethod == RebindMethod.None && string.IsNullOrEmpty(__0.Anchor);
            if (row) _row = "";
            _asked = null; if (_making is { } m && m.Of.Page == page && !Ready(page.Row)) Drop("it was asked for before it was ready");
            var about = row && plain ? MarkPages.Given(uid, __0.Arguments) : null; string asked = PageKeepRule.Asked(uid, about);
            if (row && asked == null && _unlike++ < 6) Note($"#{page.Name} can't be kept: {(about == null ? "it is to show something of its own" : "what it is about can't be told: " + string.Join(", ", about.Where(g => g.What == null).Select(g => g.Name)))}");
            if (asked != null) { _asked = new Own { Page = page, Asked = asked, About = about, At = Now }; Plans(_asked, __0); }
            var k = Kept.Find(x => x.Of.Page == page); if (k == null) return;
            string why = k.Over ?? PageKeepRule.Ends(State()) ?? PageKeepRule.Not(Asks(k, row && Rail.History.Of is { m_ignoreEvents: false }, plain, asked == k.Of.Asked));
            if (why != null) { LetGo(k, why); return; }
            _takes = k; if (k.Fresh) { _fresh = __0.Pointer; return; }                                        // for everybody else a page that FM makes now
            _took = __0.Pointer; __0.RebindMethod = RebindMethod.MaintainPanel;      // for whoever looks at it after this: nothing is made
        }
        catch (Exception x) { Fail(x); }
    }

    // And FM's turn now. False: it is there
    private static bool Brings(OpenPanelEvent __0)
    {
        if (_takes is not { } k || !(k.Fresh ? Readied(__0) : Took(__0))) return true;
        _took = _fresh = IntPtr.Zero; _takes = null; bool came = false;
        try
        {
            __0.RebindMethod = RebindMethod.None;
            Comes(k, "by its row", __0.Arguments); came = true;
            _asked = null; _backIndex = Rail.History.At;
            return false;
        }
        catch (Exception x)
        {
            if (!came) LetGo(k, "a fault");
            if (k.Fresh) NotAhead(x); else Fail(x);
            return !came;                                       // FM makes one, whatever became of this one: it closes what is open in that layer
        }
    }

    // FM goes to a page of its history, and it isn't open. False: it is there
    private static bool Returns(PanelHistoryManager __instance, int __0, Panel.TransitionCompleteCallback __1)
    {
        _asks++; if (On) Ear.Asked(Beat.Count, Now, true);
        if (Kept.Count + Going.Count == 0 && _making == null || __instance == null) return true;
        One k = null; bool came = false;
        try
        {
            Mark();
            var list = __instance.m_history; if (list == null || __0 < 0 || __0 >= list.Count) return true;
            var node = list[__0]; uint uid = node.PanelID;
            for (int i = Going.Count - 1; i >= 0; i--) if (Going[i].K.Of.Page.Uid == uid) Finish(Going[i]);      // as in Asked: never two of one page
            if (_making is { } m && m.Of.Page.Uid == uid) Drop("Back leads to an earlier visit");
            k = Kept.Find(x => x.Of.Page.Uid == uid); if (k == null) return true;
            string why = k.Over ?? (On ? null : "it is off") ?? PageKeepRule.Ends(State()) ?? PageKeepRule.Not(Asks(k, true, true, node.Identifier == k.Number) with { Open = false });
            if (why != null) { LetGo(k, why); return true; }
            Comes(k, "by Back", null); came = true;
            if (Rail.History.At == __0) __instance.PointCurrentEntryAt(k.Number);      // as FM notes it of a page it has opened again: this entry is open
            _backIndex = __0;
            __1?.Invoke(k.P);                                   // FM opens the page over this one now, or takes note of its history again
            return false;
        }
        catch (Exception x)
        {
            if (k != null && !came) LetGo(k, "a fault");
            Fail(x);
            return !came;
        }
    }

    // What a page is asked for with, under a name of its own, as FM lays it down for a page it makes (PanelManager.OpenPanel). Taken away again once the page is gone, as FM's is
    private static readonly List<(VisualElement Page, Bindings.Key At)> Named = new();
    private static Bindings.Key Names(Il2CppSystem.Collections.Generic.List<IOpenPanelEvent.Argument> about)
    {
        var key = Fm.Child(Bindings.RootKey, "olrkept"); if (!key.IsValid()) throw new InvalidOperationException("FM made no place for what it is about");
        for (int i = 0; i < about.Count; i++)
        {
            if (about[i] is not { name: { Length: > 0 } } a) continue;
            var name = Fm.Span(a.name);
            if (a.method == BindMethod.Remap) { BindingUtils.Remap(Fm.B, key, name, Fm.Span(a.path ?? "")); continue; }
            var from = a.key; if (from.IsValid()) Fm.B.Set(ref key, ref name, Fm.B.Get(ref from), Bindings.NodeFlags.None, Bindings.SetFlags.Default);
        }
        return key;
    }

    // Of the pages that are gone, and of this one
    private static void Unname(VisualElement of)
    {
        for (int i = Named.Count - 1; i >= 0; i--) if (Named[i].Page.panel == null || of != null && Named[i].Page.Pointer == of.Pointer) { Fm.Leave(Named[i].At); Named.RemoveAt(i); }
    }

    private static PageKeepRule.Asks Asks(One k, bool straight, bool plain, bool same)
    {
        var all = Layers(Fms, k.P); var l = Of(all, k.P); if (l == null) return default;
        bool over = false, holds = false;
        foreach (var x in all) if (x.Layer?.Name == "Report" && x.Open is { Count: > 0 }) over = true;
        for (int i = 0; i < (l.Open?.Count ?? 0); i++) if (l.Open[i] is { } q) holds |= (int)q.CurrentState != Active || q.PanelID?.Description is not { HideInsteadOfCloseOnSameLayerOpen: false };
        return new(straight && k.P.panel != null && !k.P.IsVisible, plain, same, Rail.OpenPage() == k.Of.Page.Uid, over, holds);
    }

    // As PanelManager.Open does it for a page it makes, and OnPanelLoadedInternal once that is there, in their order. One that nobody has seen yet (Fresh) comes as any page FM makes does: the one
    // before it stays until it is whole (PageStay), and every part of Outlier's hears of it (Fade)
    private static void Comes(One k, string how, Il2CppSystem.Collections.Generic.List<IOpenPanelEvent.Argument> about)
    {
        var p = k.P; var pm = Fms; float from = Now; long at = System.Diagnostics.Stopwatch.GetTimestamp();
        var l = Of(Layers(pm, p), p) ?? throw new InvalidOperationException("its layer is gone");
        var layer = l.Layer; var root = l.Root; var open = l.Open; var closing = l.Closing; var id = p.PanelID; var nav = NavigationManager.Exists() ? NavigationManager.Instance : null;
        bool walks = nav != null && layer <= pm.m_navigationManagerHighestLayer, resets = id.Description.ResetFocusBeforeAttaching;
        var history = Rail.History.Of ?? throw new InvalidOperationException("FM's history isn't there");
        var names = about != null ? Names(about) : default;
        bool fresh = k.Fresh; if (!fresh) { PageStay.Let(); HomeTurn.Let(); }      // one may be giving way to a page that isn't there yet
        Kept.Remove(k); Gone.RemoveAll(g => g.El.Pointer == k.At);
        try
        {
            // The history notes a visit with everything it finds under the page's name. FM has nothing there yet but what the page is about; here all of the page is by now. So it
            // is told by itself, with only that. (On the way back it has the visit already.)
            bool deaf = history.m_ignoreEvents; history.m_ignoreEvents = true;
            try { pm.m_onPanelOpening?.Invoke(id, p.Identifier, p.Key, RebindMethod.None); } finally { history.m_ignoreEvents = deaf; }
            if (about != null) { history.OnPanelOpening(id, p.Identifier, names, RebindMethod.None); Unname(p); Named.Add((p, names)); }
            var others = new List<Panel>(); for (int i = open.Count - 1; i >= 0; i--) if (open[i] is { } q && q.Pointer != k.At) others.Add(q);
            foreach (var q in others) pm.CloseInternal(q, PanelCloseOptions.CausedByOpen);
            for (int i = 0; i < closing.Count && !fresh; i++)
                if (closing[i] is { } q)
                {
                    if (!Gone.Exists(g => g.El.Pointer == q.Pointer)) Gone.Add(new(q, Whole(q), q.IsVisible));      // before the next line, which changes both
                    Fade.Cancel(q); Aside(q); PanelManager.UnblockAllInput(q);
                }
            root.style.display = DisplayStyle.Flex;
            if (walks) nav.OnBeforePanelIsAttached(root, p, layer, resets);
            // Its place for the keyboard and the pad was closed as it was put aside, with all that is in it: opened as for a page FM makes (Panel.SetState). What is in it follows once it shows
            p.m_focusContentInitialised = false; p.m_focusAcquired = false; p.EnsureFocusPaneOpen();
            pm.m_registry.m_panelInfos.Add(k.Info);
            if (fresh) PageStay.Comes(p, root);
            open.Add(p);
            pm.m_onPanelOpened?.Invoke(p);
            p.style.opacity = new StyleFloat(StyleKeyword.Null);
            p.Show(Panel.ShowTransition.None, null);
            pm.m_onPanelReady?.Invoke(p);
            if (fresh) foreach (var t in k.Tables) if (t.panel != null) Fade.Bound(t);      // what is waited for before it is shown
            _quiet = !fresh; try { nav?.OnPanelOpened(p); } finally { _quiet = false; }
        }
        catch { Kept.Add(k); throw; }                            // whoever asked lets it go
        if (!fresh) { Beneath.Opened(p, true); PagePicture.Main(p); }      // what lies under a page that comes, or is a main screen that does
        _back = k; _backAt = from; _backAsks = _asks; _how = how; Lengths.Clear();
        _ms = (System.Diagnostics.Stopwatch.GetTimestamp() - at) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Beat.Wake();
    }

    // ---- it goes ---------------------------------------------------------------------------------------------------------------------------------------

    // FM was told that it is closed as it was put aside: the rest of PanelManager.PanelClosed, and nobody hears of it. Each step by itself, so that none is left out. slowly: a step at a time,
    // when it may (MayGo); it is out of the running from now on either way
    private static void LetGo(One k, string why, bool slowly = false)
    {
        Kept.Remove(k); PagePicture.Changed(k.Of.Page.Name); if (k.Fresh) Unseen(k);
        var l = new Leaving { K = k, Why = why, At = Now }; Going.Add(l);
        if (slowly) { _touched = Now; Step(l); } else Finish(l);
    }

    private static void Finish(Leaving l) { while (Step(l)) { } }

    // False: that was the last one
    private static bool Step(Leaving l)
    {
        var k = l.K; var p = k.P; long at = System.Diagnostics.Stopwatch.GetTimestamp();
        void Do(Action a) { try { a(); } catch (Exception x) { if (l.Faults++ == 0) Out.Line($"{Part}: letting #{k.Of.Page.Name} go: {Hover.FirstLine(x.Message)}"); } }
        switch (l.Step++)
        {
            case 0:
                Do(() => { l.Pm = Fms; l.Root = p.hierarchy.parent; });
                Do(() => { if (Of(Layers(l.Pm, p), p)?.Open is { } open) open.Remove(p); });       // only after a fault as it came back
                Do(() => Fade.Cancel(p));
                Do(() => GameSubsystems.Get<FocusSubsystem>()?.ReleaseUnityFocusWithin(p));
                break;
            case 1: if (_more && ContinueCard.On) l.Waited = Beat.Count - _hadAt; if ((int)p.CurrentState > Made) Do(p.Unbind); break;
            case 2:
                Do(p.RemoveFromHierarchy);
                Do(() => { if (l.Root != null && Array.IndexOf(Pages, l.Root.name) >= 0 && l.Root.childCount == 0) l.Root.style.display = DisplayStyle.None; });
                break;
            default:
                Do(p.Release);
                Do(() => l.Pm.m_registry.Unregister(k.Info));
                break;
        }
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - at) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; l.Ms += ms; l.Most = Math.Max(l.Most, ms);
        if (l.Step < 4) return true;
        Going.Remove(l);
        Note($"#{k.Of.Page.Name} is let go after {l.At - k.Since:0} s: {l.Why} ({l.Ms:0.0} ms, {l.Most:0.0} at most in one go{(l.Waited >= 0 ? $", {l.Waited} beats after FM had the press" : "")}, over {Now - l.At:0.0} s)");
        return false;
    }

    // Nothing is on its way on the screen. Without MorePagesKept: nothing is held, either
    private static bool Calm => !Fade.HoldsPage && !PagePicture.Moving && !RowPace.Moving && Ear.Since(Now) > 0.8f
        && (_more ? !Fade.Busy && !Glide.Moving : UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed != true);

    // With MorePagesKept. Continue was pressed, Outlier's panel is up and stands still, and FM has just had the press. None is shown again from here on; they are taken apart in the frames that
    // follow, a step in each (Tick), once FM's long frame is over (PageKeepRule.Eases). To 0.57.0 that came first, in one go: two pages held the press up by 88 ms
    private static int _hadAt = -PageKeepRule.Patience;              // the beat in which FM had it
    internal static void DayGoes()
    {
        if (!_more) return;
        _hadAt = Beat.Count;
        try { Drop("the game goes on", true); while (Kept.Count > 0) LetGo(Kept[^1], "the game goes on", true); }
        catch (Exception x) { Fail(x); }
    }

    // ---- each beat -------------------------------------------------------------------------------------------------------------------------------------

    public static void Tick(float now)
    {
        for (int i = Gone.Count - 1; i >= 0; i--) if (Gone[i].El.panel == null) Gone.RemoveAt(i);
        Unname(null);
        if (Going.Count > 0)
        {
            if (_more && ContinueCard.Comes) { }                                                              // not before FM has the press (DayGoes)
            else if (PageKeepRule.Hurries(_more, State())) while (Going.Count > 0) Finish(Going[^1]);      // what they are bound to may be about to go
            else if (PageKeepRule.Steps(_more, State())) { if (PageKeepRule.Eases(Beat.Count - _hadAt, Time.unscaledDeltaTime)) Step(Going[0]); }      // FM's own long frame is not to be longer for it
            else if (MatchDay.InTalk && now - Going[0].At < PageKeepRule.Lingers) { }                          // 30 to 40 ms at a time: not while talks are clicked through
            else if (Going[0] is { } l && (PageKeepRule.MayGo(_more, Calm, now - _touched, now - l.At) || _more && l.Step == 1 && Twice(l.K.P))) Step(l);
        }
        if (_ahead) try { Ahead(now); } catch (Exception x) { NotAhead(x); }
        if (Kept.Count == 0 && _back == null) return;
        try
        {
            if (Kept.Count > 0)
            {
                string why = !On ? "it is off" : PageKeepRule.Ends(State()); bool slowly = why == null || _more && (ContinueCard.Comes || On && !PageKeepRule.Hurries(true, State()));
                if (why != null) Over(why);
                Mark();
                bool looks = now >= _lookAt; if (looks) _lookAt = now + 0.25f;
                for (int i = Kept.Count - 1; i >= 0; i--)
                {
                    var k = Kept[i];
                    if (k.P.panel == null) { k.Over ??= "FM's screen is gone"; slowly = false; }
                    else if (k.Room != Room) k.Over ??= PageKeepRule.Ends(State() with { Room = false });
                    else if (looks && k.Over == null)
                    {
                        if (Open(Layers(Fms, k.P), k.P)) k.None = 0f; else if (k.None <= 0f) k.None = now; else if (now - k.None > 0.5f) k.Over = "no page is open";      // between two there may be none for a moment
                        if (Twice(k.P)) k.Over ??= "FM has made it anew";
                    }
                    if (k.Over != null) LetGo(k, k.Over, slowly);
                }
            }
            if (_back != null) Look(now);
        }
        catch (Exception x) { Fail(x); }
    }

    // In every frame: how long those after a return are
    internal static void Frame(float dt) { _main = Environment.CurrentManagedThreadId; if (_on && !_broken) try { Presses(); } catch (Exception x) { Fail(x); } if (_back != null && Lengths.Count < 40) Lengths.Add((int)(dt * 1000f + 0.5f)); }

    private static void Look(float now)
    {
        var k = _back; float since = now - _backAt;
        if (_asks != _backAsks || Rail.History.At != _backIndex || PageKeepRule.Ends(State()) != null) { Said("something else was opened"); return; }
        bool there = There(k.P), known = Rail.OpenPage() == k.Of.Page.Uid;
        switch (PageKeepRule.Look(since, there && known))
        {
            case PageKeepRule.Is.Right: Said(""); return;
            case PageKeepRule.Is.Wrong:
                Said(there ? "FM's history doesn't have it" : "it isn't on the screen");
                if (k.Fresh) NotAhead(new InvalidOperationException("a page made ready wasn't there")); else Fail(new InvalidOperationException("a page didn't come back whole"), true);
                Rail.Press(k.Of.Page.Row);
                return;
        }
    }

    private static void Said(string but)
    {
        var k = _back; _back = null;
        Note($"#{k.Of.Page.Name} was {(k.Fresh ? "ready beforehand" : "there at once")}, {_how}, after {_backAt - k.Since:0} s: {_ms:0.0} ms of work, then frames of {string.Join(" ", Lengths)} ms{(but == "" ? "" : $" ({but})")}");
    }

    // The uppermost page that is on the screen?
    private static bool There(Panel p)
    {
        if (!p.IsVisible || p.hierarchy.parent?.hierarchy.parent is not { } all) return false;
        for (int n = Pages.Length - 1; n >= 0; n--)
            for (int i = all.hierarchy.childCount - 1; i >= 0; i--)
            {
                if (all.hierarchy[i] is not { } layer || layer.name != Pages[n]) continue;
                for (int c = layer.hierarchy.childCount - 1; c >= 0; c--) if (layer.hierarchy[c] is { } e && e.TryCast<Panel>() != null && ClubStage.Showing(e)) return e.Pointer == p.Pointer;
            }
        return false;
    }

    // ---- FM's lists -----------------------------------------------------------------------------------------------------------------------------------

    private static List<Layer> Layers(PanelManager pm, Panel p) => Layers(pm, p.Document);
    private static List<Layer> Layers(PanelManager pm, SI.UI.Document document)
    {
        var o = new List<Layer>(); if (document == null) return o;
        var all = new Il2CppSystem.Collections.Generic.List<Layer>(); pm.GetLayersForDocument(document.Handle, all);
        for (int i = 0; i < all.Count; i++) if (all[i] is { } l) o.Add(l);
        return o;
    }
    private static Layer Of(List<Layer> all, Panel p) { var root = p.hierarchy.parent; if (root != null) foreach (var l in all) if (l.Root is { } r && r.Pointer == root.Pointer) return l; return null; }

    // Is a page open, other than this one?
    private static bool Open(List<Layer> all, Panel but)
    {
        foreach (var l in all)
        {
            if (Array.IndexOf(Pages, l.Layer?.Name ?? "") < 0 || l.Open is not { } open) continue;
            for (int i = 0; i < open.Count; i++) if (open[i] is { } q && q.Pointer != but.Pointer) return true;
        }
        return false;
    }

    private static bool Twice(Panel p)
    {
        var root = p.hierarchy.parent; uint uid = p.PanelID.ID;
        for (int i = 0; root != null && i < root.hierarchy.childCount; i++) if (root.hierarchy[i] is { } e && e.Pointer != p.Pointer && e.name == p.name && e.TryCast<Panel>() is { } q && q.PanelID?.ID == uid) return true;
        return false;
    }

    private static Info Registered(PanelManager pm, Panel p)
    {
        var all = pm.m_registry?.m_panelInfos; for (int i = (all?.Count ?? 0) - 1; i >= 0; i--) if (all[i] is { } x && x.m_panel is { } q && q.Pointer == p.Pointer) return x;
        return null;
    }

    // What holds the page stays on with it alone in it: it is to let the mouse through and be seen through, and no other layer may be out of sight with it
    private static bool _saidLayer;
    private static bool Holds(Layer l)
    {
        var root = l.Root; var d = l.Description; if (root == null || d == null) return false;
        var s = root.resolvedStyle; int with = d.DependentLayers?.Length ?? 0; bool clear = s.backgroundColor.a <= 0f && s.backgroundImage.texture == null && s.backgroundImage.sprite == null && s.backgroundImage.renderTexture == null && s.backgroundImage.vectorImage == null;
        bool good = root.pickingMode == PickingMode.Ignore && with == 0 && clear;
        if (!good && !_saidLayer) { _saidLayer = true; Out.Line($"{Part}: #{root.name} can't keep a page: {root.pickingMode}, {with} layers with it, {(clear ? "seen through" : "a ground of its own")}"); }
        return good;
    }

    // Nothing of it is still to come
    private static bool Whole(Panel p) => Fade.There(p) && !Fade.Under(p) && !RowPace.Coming(p);

    // Is it about what it was opened for?
    private static bool Same(Panel p, Own own) { var key = p.Key; return key.IsValid() && PageKeepRule.Still(own.About, name => MarkPages.Now(key, name)); }

    // As FM moves a page off the screen, but for its visibility: what is hidden is drawn anew as it comes back
    private static void Aside(Panel p) { var to = Panel.s_offScreenTranslation; p.style.translate = new StyleTranslate(new Translate(to.x, to.y, to.z)); }

    // Without the list on the left (Team Selection) the pages are wider, and what comes and goes then is a picture of the whole screen
    private static (int, int, int, bool) Room => (Screen.width, Screen.height, PagePicture.Looks, Rail.Beside);

    public static void NewSave() { NoPlans(); _asked = null; _back = null; _took = IntPtr.Zero; _takes = null; _over = null; _rowAt = -100f; _row = ""; while (Kept.Count > 0) LetGo(Kept[^1], "another save"); while (Going.Count > 0) Finish(Going[^1]); Owns.Clear(); }

    // Whatever failed, FM makes its pages as without this. The first fault is enough
    private static void Fail(Exception x, bool said = false)
    {
        bool was = _broken; _broken = true; _asked = null; _back = null; _faults++;
        foreach (var k in Kept) k.Over ??= "a fault";
        if (!was || _faults < 4) Out.Line($"{Part}: off for this session: {Hover.FirstLine(x.Message)}{(said ? "" : " " + ClubPage.Where(x))}");
    }
}
