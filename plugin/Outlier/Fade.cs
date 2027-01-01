using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Smooth transitions throughout (owner 13 Dec 21:53: "I like the smoothness of the player pop up - can
// that be implemented in transitions throughout").
//
// The same short fade-in the hover card uses (opacity 0 -> 1, eased out) on:
//  * every screen, popup and dialog FM opens (FMNavigationManager.OnPanelOpened),
//  * FM's cards (BaseCardTemplateImpl, via Expand's hooks),
//  * large tab and content switches when they show a new page (BindableSwitchElement.ElementVisibilityChanged),
//  * Outlier's own screens when they mount.
// Only opacity is touched, never layout. A fade never starts on an element that already has an inline
// opacity (Outlier's tile view and the hover card veil set their own), and stops at once, leaving the
// element alone, if anything else changes the opacity while it runs.
internal static class Fade
{
    private sealed class Run
    {
        public VisualElement El; public float Start, Dur; public float Last, From;
        // 0.8.0 (WTS idea 1, settle gate): held at From until laid out and still, then faded
        public bool Settling; public int Still; public float[] Prev; public float Sig = float.NaN;
        // 0.10.13: held at From until Ready says so, or for Cap seconds at most
        public Func<bool> Ready; public float Cap;
        // 0.10.17: how far the fade is, by frames (a long one counts as PageReveal.Frame); a screen of FM's held until it is
        // filled; the held screen this element is in; Off: not on the screen yet since then
        public float T; public bool Begun;
        public bool Own;         // its fade is its own, whatever else is on the move (Hold)
        public bool Later; public int Bare;      // after 0.41.0: a table still filling on a page that is shown; so many rows of a page's tables have no word in them
        public PageReveal Page; public Run Under; public float Off = -1f; public List<TableFill> Tables; public List<Func<bool>> Parts;
    }

    private static readonly List<Run> Runs = new();
    private const int MaxRuns = 40;
    private const float MinW = 560f, MinH = 180f;
    private static int _notes, _panels, _tabs, _cards;
    private static float _sumAt;

    public static void Install(Harmony h)
    {
        h.Patch(AccessTools.Method(typeof(FMNavigationManager), nameof(FMNavigationManager.OnPanelOpened)),
            postfix: new HarmonyMethod(typeof(Fade), nameof(PanelPostfix)));
        h.Patch(AccessTools.Method(typeof(BindableSwitchElement), nameof(BindableSwitchElement.ElementVisibilityChanged)),
            postfix: new HarmonyMethod(typeof(Fade), nameof(SwitchPostfix)));
        // A1214-L17 (owner 14:20: the hover card's fade "applied to other suitable areas", never slowing anything):
        // FM shows every tooltip, dropdown list, cascading/context menu and small hover card through one class,
        // SI.UI.FloatingElement (Tooltip.Visuals holds one as s_floatingElement). Its Show/Hide are hooked.
        int n = 0;
        foreach (var m in typeof(SI.UI.FloatingElement).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
        {
            try
            {
                if (m.Name == "Show") { h.Patch(m, prefix: new HarmonyMethod(typeof(Fade), nameof(FloatPre)), postfix: new HarmonyMethod(typeof(Fade), nameof(FloatPost))); n++; }
                else if (m.Name == "Hide") { h.Patch(m, postfix: new HarmonyMethod(typeof(Fade), nameof(FloatHide))); n++; }
            }
            catch (Exception e) { Out.Line($"fade: could not hook FloatingElement.{m.Name}: {e.Message}"); }
        }
        Out.Line($"fade: smooth fade-in on screens, popups, cards and tab pages; floating elements hooked ({n} Show/Hide)");
    }

    // ---- floating elements (A1214-L17) ----
    private const float FloatDur = 0.11f, ReshowGap = 0.3f, MinFloatH = 40f;
    private static readonly Dictionary<IntPtr, float> FloatLast = new();   // root -> last show/hide time
    private static readonly Dictionary<string, int> Kinds = new();
    private static readonly HashSet<IntPtr> FloatRuns = new();
    private static int _floatNotes;

    private static void FloatPre(SI.UI.FloatingElement __instance, out bool __state)
    {
        __state = false;
        try { __state = __instance.IsVisible; } catch { }
    }

    private static void FloatHide(SI.UI.FloatingElement __instance)
    {
        try { var r = __instance.Root; if (r != null) { FloatLast[r.Pointer] = Time.realtimeSinceStartup; } } catch { }
        for (int i = Up.Count - 1; i >= 0; i--) if (Up[i].Pointer == __instance.Pointer) Up.RemoveAt(i);
    }

    // The floating elements that are up: a menu, a tooltip, a hover card (PagePicture)
    private static readonly List<SI.UI.FloatingElement> Up = new();
    internal static bool Floats
    {
        get
        {
            for (int i = Up.Count - 1; i >= 0; i--)
            {
                bool on; try { on = Up[i].IsVisible && Up[i].Root?.panel != null; } catch { on = false; }
                if (on) return true;
                Up.RemoveAt(i);
            }
            return false;
        }
    }

    // One of them lies over that part of the screen, and isn't a tooltip (EditSearchStill)
    internal static bool MenuOver(Rect at)
    {
        if (Up.Count == 0) return false;
        IntPtr tip = IntPtr.Zero; try { tip = Tooltip.Visuals.s_floatingElement?.Pointer ?? IntPtr.Zero; } catch { }
        foreach (var f in Up) try { if (f.Pointer != tip && f.IsVisible && f.ContentContainer is { } c && c.panel != null && c.worldBound.Overlaps(at)) return true; } catch { }
        return false;
    }

    // What opens from FM's bar over a match stays as far from the side of the screen as the bar does: Shouts and Tweaks (owner 26 and 27 Dec 2026: "don't need to touch the side of the
    // screen", "Both still touch"). FM centres a menu under its button and then keeps it within its Root, a layer over the whole screen, less that layer's padding (FloatingElement.
    // ComputeLimits, ClampToLimits). So the layer gets the padding, and FM does the rest. ExcludeLeftPadding: the layer writes its own padding with every size it gets, but for that.
    // 0.41 looked for the menu's size on Root, which has the screen's: it never found one
    private static SI.UI.FloatingElement _kept; private static float _keptAt, _keptBy; private static int _keptNotes;
    private static void Keep(SI.UI.FloatingElement f, VisualElement root)
    {
        VisualElement bar = null; try { bar = f.m_target?.TryCast<SI.UI.FloatingElement.VisualElementAnchorTarget>()?.Target; } catch { }
        // known by its name, and should that not be found by where it is: at the top left
        var all = (bar?.panel?.visualTree ?? root).worldBound; bool there = bar != null && bar.worldBound is var at && at.y < all.height * 0.1f && at.x < all.width * 0.4f;
        for (int i = 0; bar != null && bar.name != MatchBar && i < 20; i++) bar = bar.hierarchy.parent;
        bool named = bar != null && bar.name == MatchBar; if (!named && !there) return;
        float by = named ? bar.worldBound.x - all.x : 16; if (!(by > 6 && by < 80)) by = 16;
        if (root.TryCast<SI.UI.SISafeAreaElement>() is { } layer) layer.ExcludeLeftPadding = true;
        root.style.paddingLeft = by; f.m_isDirty = true; _kept = f; _keptBy = by; _keptAt = Time.realtimeSinceStartup;
    }
    internal const string MatchBar = "Left-part";
    // where it came to stand, for the log
    internal static void Kept(float now)
    {
        if (_kept is not { } f || now - _keptAt < 0.4f) return; _kept = null;
        try { if (_keptNotes < 6 && f.IsVisible && f.ContentContainer is { } c && c.worldBound is var b && b.width > 1) { _keptNotes++; Out.Line($"fade: a menu of the match's bar begins at {b.x:0.0}, {b.width:0} wide; the bar at {_keptBy:0.0}"); } } catch { }
    }

    private static void FloatPost(SI.UI.FloatingElement __instance, bool __state)
    {
        try
        {
            var root = __instance.Root;
            if (root == null) return;
            Beat.Wake();
            if (Up.Count < 20 && !Up.Exists(f => f.Pointer == __instance.Pointer)) Up.Add(__instance);
            float now = Time.realtimeSinceStartup;
            string kind = KindOf(__instance, root);
            if (MatchMode.Live && kind != "tooltip") try { Keep(__instance, root); } catch (Exception e) { if (_keptNotes++ < 6) Out.Line("fade: a menu of the match's bar: " + Hover.FirstLine(e.Message)); }
            bool recent = FloatLast.TryGetValue(root.Pointer, out var last) && now - last < ReshowGap;
            FloatLast[root.Pointer] = now;
            if (FloatLast.Count > 300) FloatLast.Clear();
            string skip = __state ? "already shown" : recent ? "re-shown within 0.3 s" : Time.unscaledDeltaTime > 0.05f ? "frame over 50 ms"
                : kind == "excluded" ? "excluded" : null;
            if (skip == null && In(root, FloatDur)) { FloatRuns.Add(root.Pointer); Count(kind); }
            else Count(kind + " skipped (" + (skip ?? "own opacity") + ")");
        }
        catch { }
    }

    private static string KindOf(SI.UI.FloatingElement f, VisualElement root)
    {
        var sb = new System.Text.StringBuilder();
        void Add(VisualElement e, int d)
        {
            if (e == null || d > 3 || sb.Length > 600) return;
            sb.Append(' ').Append(e.name).Append(' ').Append(Fm.Cls(e));
            try { var l = new Il2CppSystem.Collections.Generic.List<string>(e.GetClasses()); for (int k = 0; k < l.Count; k++) sb.Append(' ').Append(l[k]); } catch { }
            for (int i = 0; i < e.hierarchy.childCount && i < 6; i++) Add(e.hierarchy[i], d + 1);
        }
        try { Add(root, 0); } catch { }
        string s = sb.ToString().ToLowerInvariant();
        if (s.Contains("processingcard") || s.Contains("olr-proc") || s.Contains("loading") || s.Contains("matchview") || s.Contains("match-engine")) return "excluded";
        try { var tf = Tooltip.Visuals.s_floatingElement; if (tf != null && tf.Pointer == f.Pointer) return "tooltip"; } catch { }
        if (s.Contains("tooltip")) return "tooltip";
        if (s.Contains("cascading")) return "menu";
        if (s.Contains("context")) return "context menu";
        if (s.Contains("dropdown")) return "dropdown";
        return "popup";
    }

    private static void Count(string kind)
    {
        Kinds[kind] = Kinds.TryGetValue(kind, out var k) ? k + 1 : 1;
        if (_floatNotes < 12 && Kinds[kind] == 1) { _floatNotes++; Out.Line($"fade: first floating {kind}"); }
    }

    // After 0.41.0: a page that takes the place of another is there whole in one frame
    internal static bool Swift => PagePicture.Covers || PageStay.Moving || HomeTurn.Holds;

    private static void PanelPostfix(VisualElement element)
    {
        Beat.Wake();
        if (PageKeep.Quiet) return;      // after 0.51.0: it has been there all the time, and whatever is ours on it with it
        PageKeep.Opened(element);
        OpenWait.Opened(element);        // after 0.41.0: FM has the page
        try { Rail.Opened(element); } catch { }   // 0.10.17: the page list, before the page's first layout
        try { MatchNow.Opened(element); MatchShape.Opened(element); MatchTool.Opened(element); } catch { }   // 0.20
        try { ContinueCard.Opened(element); } catch { }   // after 0.18: what FM opens while the game continues
        try { ThemeUi.Opened(element); Shade.Opened(element); PrefPage.Opened(element); MatchPrefs.Opened(element); PrefReturn.Opened(element); } catch { }   // after 0.30: the club tint, Preferences > Outlier; after 0.37: the settings during a match
        try { StartScreen.Opened(element); } catch { }   // after 0.27: the start menu
        try { ProcTime.Opened(element); } catch { }
        try { Faces.Opened(element); } catch { }   // 0.10.21: where pictures are fetched ahead
        try { SaveLoad.Opened(element); } catch { }   // after 0.45.1: a save was picked
        try { Loader.Opened(element); } catch { }   // 0.10.18
        try { ScreenTime.Opened(element, "screen"); } catch { }   // 0.7.64: background reads pause, the fill is timed
        PressPage.Came();       // something opened: a press on Breaking News was answered
        MatchLink.Came();       // or one on a result of a competition's page
        // A1214-L16: the Continue/Processing card is shown at once (a fade from 0 there only delays the first look,
        // and FM may stall frames while it processes, holding the card faint).
        bool proc = false;
        try { proc = ProcTime.Contains(element); } catch { }
        try { if (!proc) CompPage.Opened(element); } catch { }   // 0.10.14: Portal > Competitions' columns are held until they are filled
        // 0.10.13: the contract and transfer pages are held until they are complete (Negotiation.Opened), then fade in once.
        // 0.12: so are the pages that come after the first one on them (Negotiation.Turns)
        // 0.10.15: a club's page and its history: held until Outlier's is in its place
        // 0.48.1: the pages known by their name before those a watch waits for (ClubWatch): it holds any page about a club for a moment, and none after it was asked
        // (0.48.0: Staff Offers never came up)
        bool club = false;
        try { club = !proc && (MatchPast.Holds(element) || MatchDay.Opened(element) || PressPage.Opened(element) || PlannerPages.Opened(element) || StaffOffers.Opened(element) || CrewPages.Opened(element) || ClubPage.Opened(element) || ClubHistory.Opened(element) || RecruitPages.Opened(element) || TrainingPages.Opened(element) || FeedbackPage.Opened(element) || CompSite.Opened(element) || CompTable.Opened(element) || CompStats.Opened(element) || HomeSite.Opened(element)); } catch { }
        try { club |= MatchNow.Swaps(element); } catch { }   // 0.24: from one page of a match to the next in one frame, once it is there
        try { if (!proc && !club && (Negotiation.Opened(element) || Page(element, Swift ? 0.001f : 0.14f))) _panels++; } catch { }
        try { if (Settings.On("Finances")) Finance.Look(element); } catch { }   // 0.8.0: outlier.cfg
        try { Slots.Watch(element); } catch { }
        OwnCard(element);
        try { EditorPage.Opened(element); } catch { }      // after 0.57.0
        NewsSite.Opened(element);        // after 0.50: its pictures belong to it
        try { LastMatchOpen.Opened(element); } catch (Exception e) { Out.Line("lastmatchopen: " + Settings.FirstLine(e.Message)); }
        try { TacticCheck.Opened(element); TacticStars.Opened(element); } catch { }   // 0.10.21
        Beneath.Opened(element, true);   // 0.14: after everything that may hold the page
        PageStay.Opened(element);        // after 0.38.1: the page it takes the place of
        FixtureOpen.Opened(element);     // after 0.42: the match pressed on Home
        PagePicture.Opened(element);     // after 0.39.1: the page a picture of it is up for
    }

    // Outlier's two cards on Tactics (tactics.py), and the one of a match, each opened by FM as a panel of its own: Cancel, the role's animation, and out of sight
    // until the chart or the animation is there. Until 0.15.0 this hung on Card() below, which FM never calls for them (0 cards in every
    // log kept), so neither ever ran; the panels are announced at every opening (seen for both cards, twice in one session).
    private static void OwnCard(VisualElement panel)
    {
        if (panel?.name == "TeamInstructions")      // of a match (matchinstructions.py). Its Cancel button is on it only then
        {
            try { CardCancel.Opened(panel, false, true); } catch (Exception e) { Out.Line("cardcancel: opening: " + Settings.FirstLine(e.Message)); }
            return;
        }
        if (panel?.name == ModalLook.Panel) { try { StaffOffers.Question(panel); } catch (Exception e) { Out.Line("staffoffers: a question: " + Settings.FirstLine(e.Message)); } try { if (!Settings.PartOff("modal")) ModalLook.Opened(panel); } catch (Exception e) { Out.Line("modal: " + Settings.FirstLine(e.Message)); } return; }
        if (panel?.name == TacticLoaded.Window) { try { TrainingPages.FilesOpened(panel); TacticLoaded.Opened(panel); } catch (Exception e) { Out.Line("tacticsetup: " + Settings.FirstLine(e.Message)); } return; }
        if (panel?.name == PickPlayer.Card)
        {
            try { PickPlayer.Opened(panel); Await(panel, PickPlayer.Ready); } catch (Exception e) { Out.Line("pickplayer: opening: " + Settings.FirstLine(e.Message)); }
            return;
        }
        bool roles = panel?.name == "PlayerInstructionRoleEditCard";
        if (!roles && panel?.name != "PlayerInstructionsCard") return;
        try { CardCancel.Opened(panel, roles); } catch (Exception e) { Out.Line("cardcancel: opening: " + Settings.FirstLine(e.Message)); }
        try { if (roles) RoleMap.Opened(panel); } catch (Exception e) { Out.Line("rolemap: opening: " + Settings.FirstLine(e.Message)); }
        try { Await(panel, roles ? RoleMap.Ready : InstructionData.Ready); } catch { }
    }

    private static void SwitchPostfix(BindableSwitchElement __instance, int index, bool isVisible)
    {
        if (Closing.Gone || HubKeep.Quiet(__instance)) return;      // 0.19: a part of the Data Hub made ready beside the screen
        try { Picker.OnSwitch(__instance, index, isVisible); } catch { }
        if (!isVisible) return;
        try { HubHeader.Turned(__instance, index); } catch { }   // 0.17
        try { if (__instance.name == "IsFMC") ClubPage.Switched(__instance); } catch { }   // 0.10.17: Club > Overview
        try { RecruitPages.Turned(__instance, index); } catch { }   // 0.10.22: Scouting
        try { TrainingPages.Turned(__instance, index); } catch { }   // 0.49: Training > Overview
        try { PitchNames.Turned(__instance); } catch { }   // 0.10.23: a name on the Tactics pitch
        try { TacticStars.Turned(__instance, index); } catch { }   // after 0.30: an ability FM has none of
        try { InstructionData.Turned(__instance); } catch { }   // a player's instructions, their data
        try { TeamFigures.Turned(__instance); } catch { }   // 0.13: the team's figures beside its instructions
        try { IntensityMarks.Turned(__instance); } catch { }   // after 0.51: which of them raise the intensity
        try { TacticSetup.Turned(__instance); } catch { }   // Create New Tactic, its three steps
        try { StaffDuties.Turned(__instance); } catch { }   // Staff > Responsibilities
        try { EditSearch.Turned(__instance); } catch { }   // 0.15: Edit Search on one page
        try { SetPieceNames.Turned(__instance); } catch { }   // names on the Set Pieces pitch
        try { TransferHistory.Turned(__instance); } catch { }   // 0.10.14: FM's transfer history, before it is drawn
        try { RecruitData.Turned(__instance); } catch { }   // 0.10.15: Player Database, its data list
        try { SearchGroups.Turned(__instance); } catch { }   // after 0.55: who doesn't fit the attribute groups of its search
        try
        {
            if (index >= 0 && index < __instance.hierarchy.childCount)
            {
                var pg = __instance.hierarchy[index];
                var pr = __instance.layout;
                if (pg != null && (float.IsNaN(pr.height) || pr.height >= 150)) Slots.Watch(pg);
            }
        }
        catch { }
        try
        {
            var r = __instance.layout;
            if (float.IsNaN(r.width) || r.width < MinW || r.height < MinH) return;   // rows, badges, small bits: no fade
            if (index < 0 || index >= __instance.hierarchy.childCount) return;
            // Only a real page change: the first page a switch shows comes with its screen's own fade, and
            // FM re-announces the visible page on rebinds, which must not flicker.
            var key = __instance.Pointer;
            bool known = Shown.TryGetValue(key, out var was);
            if (Shown.Count > 400) Shown.Clear();
            Shown[key] = index;
            if (!known || was == index) return;
            Beat.Wake();
            if (HubKeep.Back && __instance.name == "DataHubTabsContent")
            {
                // 0.19: it stands as it was left: nothing to wait for
                if (__instance.GetElementAt(index) is { } kept && In(kept, 0.1f)) _tabs++;
                return;
            }
            try { ScreenTime.Opened(__instance.hierarchy[index], "tab page"); } catch { }
            if (Page(__instance.hierarchy[index], 0.14f)) _tabs++;
        }
        catch { }
    }

    private static readonly Dictionary<IntPtr, int> Shown = new();
    private static readonly HashSet<IntPtr> CardsSeen = new();

    public static void Card(VisualElement card)
    {
        try
        {
            if (card == null) return;
            if (!CardsSeen.Add(card.Pointer)) return;   // FM's second hook call for the same card
            if (CardsSeen.Count > 300) { CardsSeen.Clear(); CardsSeen.Add(card.Pointer); }
            if (In(card, 0.14f)) _cards++;
        }
        catch { }
    }

    // The element and every ancestor: the player hover card fades itself (Hover's veil); a floating fade on its
    // frame would double it.
    public static void CancelUp(VisualElement el)
    {
        for (var a = el; a != null; a = a.hierarchy.parent)
            for (int i = Runs.Count - 1; i >= 0; i--)
                if (Runs[i].El.Pointer == a.Pointer) { Runs[i].El.style.opacity = new StyleFloat(StyleKeyword.Null); FloatRuns.Remove(a.Pointer); Pages.Remove(Runs[i]); Runs[i].Page = null; Runs.RemoveAt(i); }
    }

    // Something of ours is about to set this element's opacity itself: stop any fade on it first.
    public static void Cancel(VisualElement el)
    {
        if (el == null) return;
        for (int i = Runs.Count - 1; i >= 0; i--) if (Runs[i].El.Pointer == el.Pointer) { Pages.Remove(Runs[i]); Runs[i].Page = null; Runs.RemoveAt(i); }
    }

    // 0.8.0: Transitions off in outlier.cfg: no fade starts (callers then show at once, as when Fade has no room)
    public static bool Enabled => Settings.On("Transitions") && !Display.Motion.Is("off");

    // ---- reveal when ready (0.8.0, WTS idea 1) ----
    // For Outlier's own panels: the panel stays at its starting opacity until it is laid out and has kept the same place,
    // size and children's sizes for one whole frame (measured on two frames in a row), then fades in. So a panel that
    // FM's layout or its own build is still moving or growing is never seen moving. The hold is capped at SettleCap
    // (the panel then fades in anyway, and one line says so). FM's own screens, cards and pop-ups don't wait (In).
    private const float SettleCap = 0.25f;
    private static int _settled, _capped, _capNotes;
    private static float _heldSum;

    public static bool Reveal(VisualElement el, float dur, float from = 0f) => In(el, dur, from, true);

    // ---- hold until complete (0.10.13) ----
    // A page whose parts come at different moments (FM's own, then Outlier's) stays out of sight until ready() is true, for
    // cap seconds at most, then fades in once. Its opacity always comes back: when it is ready, when ready() fails, at the
    // cap, and when FM takes the page away. With Transitions off it is held all the same (the page would build up in view)
    // and shown at once. False when the element is unsuitable: nothing is held then.
    // own: it fades in at its own pace also where a page takes the place of another in one frame (Swift): it comes over that page
    public static bool Hold(VisualElement el, Func<bool> ready, float cap, float dur, bool own = false)
    {
        if (el == null || ready == null || el.style.opacity.keyword != StyleKeyword.Null || Runs.Count >= MaxRuns) return false;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return false;
        el.style.opacity = 0f;
        Runs.Add(new Run { El = el, Start = Time.realtimeSinceStartup, Dur = Enabled ? dur : 0.001f, Last = 0f, From = 0f, Ready = ready, Cap = cap, Under = Within(el), Own = own });
        if (!own) Beneath.Opened(el, false);   // 0.14: a page FM only brought back isn't announced
        return true;
    }

    // ... and how long its fade is to take, known only later
    public static void Paced(VisualElement el, float dur) { foreach (var r in Runs) if (r.El.Pointer == el.Pointer && r.Ready != null) r.Dur = Enabled ? dur : 0.001f; }

    // After 0.50.0: something on a page that is on show already comes in where it belongs, at its own pace. It isn't part of what the page is waited for (There)
    public static bool HoldLater(VisualElement el, Func<bool> ready, float cap, float dur)
    {
        if (!Enabled || !Hold(el, ready, cap, dur, true)) return false;
        Runs[^1].Later = true;
        return true;
    }

    // 0.10.14: the same for a floating element FM has just shown (a menu). It may have a fade of its own by now, from this
    // showing or the last one: that run becomes the hold.
    public static bool HoldFloat(VisualElement root, Func<bool> ready, float cap, float dur)
    {
        if (root == null || ready == null) return false;
        foreach (var r in Runs)
        {
            if (r.El.Pointer != root.Pointer) continue;
            FloatRuns.Remove(root.Pointer);
            r.Start = Time.realtimeSinceStartup; r.T = 0f; r.Begun = false; r.Dur = Enabled ? dur : 0.001f; r.From = r.Last = 0f; r.Settling = false; r.Ready = ready; r.Cap = cap;
            root.style.opacity = 0f;
            return true;
        }
        return Hold(root, ready, cap, dur);
    }

    public static bool Busy => Runs.Count > 0;

    // A page or a part of one is held out of sight until it is there
    internal static bool Waits { get { foreach (var r in Runs) if (!r.Later && (r.Ready != null || r.Page != null)) return true; return false; } }

    public static bool Holding(VisualElement el)
    {
        if (el != null) foreach (var r in Runs) if ((r.Ready != null || r.Page != null) && r.El.Pointer == el.Pointer) return true;
        return false;
    }

    // Is this very element held or fading?
    internal static bool Has(VisualElement el)
    {
        if (el != null) foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return true;
        return false;
    }

    // How much of this very element is seen: nothing while it is held, all of it when it is neither held nor fading
    internal static float Seen(VisualElement el)
    {
        if (el == null) return 0f;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return r.Page != null || r.Ready != null || r.Settling ? 0f : Mathf.Clamp01(r.Last);
        return 1f;
    }

    // After 0.41.0: is this page there, all of it that makes a page? Not while it is held or fades itself, nor while a large part of it is out of sight still: Outlier's page
    // in FM's (Scouting, a club's page). A table that fills late comes in where it belongs, and isn't waited for
    internal static bool There(VisualElement page)
    {
        if (page == null) return false;
        float all = -1f;
        foreach (var r in Runs)
        {
            if (r.Later) continue;
            int up = 0; bool inside = false;
            for (var a = r.El; a != null && up < 60 && !inside; a = a.hierarchy.parent, up++) inside = a.Pointer == page.Pointer;
            if (!inside) continue;
            if (up == 1) return false;
            if (all < 0f) { var p = page.worldBound; all = p.width * p.height; }
            var b = r.El.worldBound; float part = b.width * b.height;
            if (float.IsNaN(part) || float.IsNaN(all) || part >= all * 0.3f) return false;
        }
        return true;
    }

    // 0.12: a page of FM's that Outlier has parts on, held like every other screen (Page) and until done() says so too. Where
    // screens aren't held (Transitions or SmoothScreens off) it is held by the clock, cap seconds at most. False: nothing is.
    public static bool Whole(VisualElement el, Func<bool> done, float cap, float dur)
    {
        if (el == null || done == null) return false;
        if (!Holds || Plain(el.name)) return Hold(el, done, cap, dur);
        if (!Page(el, dur)) return false;
        Pages[Pages.Count - 1].Parts.Add(done);
        return true;
    }

    internal static bool HoldsPages => Holds;
    private static bool Holds => Enabled && Settings.On("SmoothScreens") && !MatchMode.Live && !League.BeforeCareer;

    // ---- a screen of FM's, shown whole (0.10.17) ----
    // Out of sight until FM has answered it and Outlier's parts of it are made, then one fade (PageReveal). Outlier's parts
    // inside don't fade on their own meanwhile. Before the career, and for FM's loading screens: a plain fade.
    private static readonly List<Run> Pages = new();
    private static readonly Queue<(StreamedListView L, float At)> Early = new();
    private static int _pageNotes, _pagesShown, _pageCaps;
    private static float _pageHeld;
    private static readonly Dictionary<string, int> Shorts = new();      // by page: how many of its tables FM leaves rows of empty (PageReveal.Short)
    private static readonly Dictionary<string, int> Bares = new();       // after 0.41.0: and how many rows of one, where most have words

    private static bool Page(VisualElement el, float dur)
    {
        // what stands behind or over every screen is there at once: a fade of it would blink (until now the long frame ate it)
        if (el.name != null && (el.name.Contains("Background") || el.name.Contains("TitleBar"))) return false;
        if (!Holds || Plain(el.name)) return In(el, dur + 0.02f);
        if (Within(el) != null || !In(el, dur)) return false;
        var r = Runs[Runs.Count - 1];
        r.Page = new PageReveal(Flow.Calm) { Quick = el.name == "PortalMessagesTool", Short = el.name != null && Shorts.TryGetValue(el.name, out int few) ? few : 0 };
        r.Bare = el.name != null && Bares.TryGetValue(el.name, out int bare) ? bare : 0;
        r.Tables = new List<TableFill>(); r.Parts = new List<Func<bool>>();
        Pages.Add(r);
        // FM binds a screen's tables before it announces the screen
        float now = Time.realtimeSinceStartup;
        for (int n = Early.Count; n > 0; n--)
        {
            var e = Early.Dequeue();
            if (now - e.At < 1f && !Adopt(e.L)) Early.Enqueue(e);
        }
        // and Outlier may have begun on one of its parts by then
        foreach (var o in Runs) if (o != r && o.Under == null && Within(o.El) == r) o.Under = r;
        foreach (var (part, done, at) in EarlyParts) if (now - at < 1f && Within(part) == r) r.Parts.Add(done);
        EarlyParts.Clear();
        return true;
    }

    private static bool Plain(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        foreach (var w in new[] { "Loading", "Splash", "Watermark", "GameVersion", "ProcessingCard" }) if (name.Contains(w)) return true;
        return false;
    }

    // The held screen an element is in, if any
    private static Run Within(VisualElement el)
    {
        if (Pages.Count == 0) return null;
        int up = 0;
        for (var a = el; a != null && up < 80; a = a.hierarchy.parent, up++)
            foreach (var p in Pages) if (p.El.Pointer == a.Pointer) return p;
        return null;
    }

    // After 0.51.0: the page of FM's out of sight this element is in (RowPace)
    internal static bool HoldsPage => Pages.Count > 0;
    internal static VisualElement HeldPage(VisualElement el) => Within(el)?.El;

    // ScreenTime's hook for every table FM fills
    public static void Bound(StreamedListView l)
    {
        if (l == null || !Enabled || PageKeep.Collects(l) || Adopt(l)) return;
        Early.Enqueue((l, Time.realtimeSinceStartup));
        while (Early.Count > 40) Early.Dequeue();
    }

    private static bool Adopt(StreamedListView l)
    {
        var p = Within(l);
        if (p == null) return false;
        if (p.Tables.Count < 16 && !p.Tables.Exists(t => t.T.Pointer == l.Pointer)) p.Tables.Add(new TableFill(l));
        return true;
    }

    // A part of Outlier's is being made in place of one of FM's: the screen it is in is not shown before done() is true, or
    // for PageReveal.PartCap at most. Nothing happens where the screen is on show already.
    public static void Await(VisualElement part, Func<bool> done)
    {
        if (part == null || done == null || !Enabled) return;
        if (Within(part) is { } p) { if (p.Parts.Count < 12) p.Parts.Add(done); }
        else { EarlyParts.Add((part, done, Time.realtimeSinceStartup)); if (EarlyParts.Count > 12) EarlyParts.RemoveAt(0); }
    }
    private static readonly List<(VisualElement Part, Func<bool> Done, float At)> EarlyParts = new();

    // laid out with a size: FM keeps tables it doesn't show
    private static bool On(VisualElement e) { var b = e.worldBound; return b.width > 1f && b.height > 1f; }

    // After 0.51.0: a page of Outlier's own lies over all of this one and is drawn: what FM still does under it is seen by nobody
    internal static bool Ours(VisualElement page)
    {
        try { return page != null && (RecruitPages.Fills(page) || TrainingPages.Fills(page) || PlannerPages.Fills(page)); } catch { return false; }
    }

    // One frame of a held screen: true while it stays out of sight
    private static bool Held(Run r, float now)
    {
        if (r.El.panel == null)
        {
            // FM may announce a screen a moment before it is on
            if (r.Off < 0f) r.Off = now;
            return now - r.Off < 1f;
        }
        r.Off = -1f;
        int with = 0, full = 0, parts = 0, bare = 0; string least = "";
        long until = TableFill.Budget(0.4);
        foreach (var t in r.Tables)
        {
            if (!On(t.T) || !t.Count(until) || t.Rows == 0) continue;
            with++;
            if (t.Whole && (t.WithText >= t.Rows || t.WithText > 0 && t.WithText >= t.Rows - r.Bare)) full++;
            if (t.Whole && t.WithText * 2 > t.Rows) bare = Math.Max(bare, t.Rows - t.WithText);
            least = $", {t.WithText} of {t.Rows} rows";
        }
        foreach (var o in Runs) if (o.Under == r && (o.Ready != null || o.Settling)) parts++;
        foreach (var d in r.Parts) try { if (!d()) parts++; } catch { }
        r.Page.Ours = parts == 0 && Ours(r.El);
        r.Page.Coming = RowPace.Coming(r.El);
        if (!r.Page.Look(Beat.Delta, Flow.Active, Flow.Pending, with, full, parts, Flow.Known)) return true;
        _pagesShown++; _pageHeld += r.Page.Age;
        if (r.El.name is { } known && r.Page.Without(Flow.Pending) is >= 0 and var none) { if (Shorts.Count > 300) Shorts.Clear(); Shorts[known] = none; }
        if (r.El.name is { } named && r.Page.Done && !r.Page.Ours && bare > 0) { if (Bares.Count > 300) Bares.Clear(); Bares[named] = bare; }
        if (r.Page.Why.StartsWith("cap")) _pageCaps++;
        if (_pageNotes++ < 60)
            Out.Line($"fade: #{r.El.name} shown whole {(now - r.Start) * 1000:0} ms after FM opened it ({r.Page.Age * 1000:0} ms of frames; {r.Page.Why}); {full} of {with} tables full{(with == 1 ? least : "")}; {(Flow.Known ? $"{r.Page.Open(Flow.Pending)} asks open, {r.Page.Asked} at most" : "FM's asks not followed")}"
                + (parts > 0 ? $"; {parts} parts of Outlier's still open" : ""));
        return false;
    }

    // The screen is shown now: its tables still to come fade in as they fill, instead of row by row
    // After 0.41.0 (owner 27 Dec 2026, on 0.41: "Remnants of the prior screen flash when transitioning."): but not one that has its words and nothing more to come. Squad has rows
    // without a word at every visit: its table was seen, taken away in the next frame for 0.1 s, and faded in again
    private static void Late(Run r)
    {
        Pages.Remove(r);
        bool done = r.Page.Done;
        if (!r.Page.Ours) foreach (var t in r.Tables)              // under a page of Outlier's own nobody sees them
        {
            var table = t;
            if (t.Whole && t.Rows > 0 && (t.WithText >= t.Rows || done && t.WithText > 0) || !On(t.T)) continue;
            var still = new Still();   // rows without a word in them are never full: then once nothing more comes
            if (t.RowArea is { } area && Hold(area, () => table.Count(TableFill.Budget(0.2)) && table.Whole && table.Rows > 0
                    && (table.WithText >= table.Rows || still.Look(table.Rows * 1000L + table.WithText, Time.realtimeSinceStartup, 0.1f)), 0.5f, 0.12f)) Runs[Runs.Count - 1].Later = true;
        }
        r.Tables = null; r.Parts = null; r.Page = null;
    }

    // Start a fade-in. False when the element is unsuitable or already has an opacity of its own.
    public static bool In(VisualElement el, float dur, float from = 0f) => In(el, dur, from, false);

    private static bool In(VisualElement el, float dur, float from, bool settle)
    {
        if (el == null || !Enabled) return false;
        if (el.style.opacity.keyword != StyleKeyword.Null) return false;
        if (el.name != null && (el.name == "olr-tip" || el.name.StartsWith("olr-fin-marker"))) return false;
        foreach (var r in Runs) if (r.El.Pointer == el.Pointer) return false;
        if (Runs.Count >= MaxRuns) return false;
        var under = Within(el);
        if (under != null && !settle) return false;   // its screen fades in as a whole
        from = Mathf.Clamp01(from);
        el.style.opacity = from;
        Runs.Add(new Run { El = el, Start = Time.realtimeSinceStartup, Dur = dur, Last = from, From = from, Settling = settle, Under = under });
        return true;
    }

    public static void Tick()
    {
        try { Flow.Tick(); Steps(); }
        finally { Beneath.Tick(Time.realtimeSinceStartup); }   // after the fades: what covers the main screen is there by now. Whatever failed in them, it comes back
    }

    // Is this page, something it is in or something in it held or fading?
    public static bool Under(VisualElement page)
    {
        foreach (var r in Runs) if (In(r.El, page) || In(page, r.El)) return true;
        return false;
        static bool In(VisualElement e, VisualElement of)
        {
            int up = 0;
            for (var a = e; a != null && up < 60; a = a.hierarchy.parent, up++) if (a.Pointer == of.Pointer) return true;
            return false;
        }
    }

    private static void Steps()
    {
        if (Runs.Count == 0) { Pages.Clear(); Summary(); return; }
        float now = Time.realtimeSinceStartup, step = PageReveal.Step(Time.unscaledDeltaTime);
        for (int i = Runs.Count - 1; i >= 0; i--)
        {
            if (i >= Runs.Count) continue;
            var r = Runs[i];
            try
            {
                var s = r.El.style.opacity;
                // Someone else set the opacity (the tile view hiding FM's card, the hover veil): hands off.
                if (s.keyword != StyleKeyword.Undefined || Mathf.Abs(s.value - r.Last) > 0.001f)
                {
                    if (r.Page != null) { Pages.Remove(r); r.Page = null; if (_pageNotes++ < 20) Out.Line($"fade: #{r.El.name}: FM set its opacity itself, not held"); }
                    Runs.RemoveAt(i);
                    continue;
                }
                if (r.Page != null)
                {
                    if (Held(r, now)) continue;
                    Late(r);
                }
                // A1214-L17: a floating element under 40 px tall (a hint, a badge tooltip) shows at once.
                if (FloatRuns.Contains(r.El.Pointer))
                {
                    var lh = r.El.layout.height;
                    if (!float.IsNaN(lh) && lh > 0 && lh < MinFloatH) { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); FloatRuns.Remove(r.El.Pointer); Runs.RemoveAt(i); continue; }
                }
                if (r.Ready != null)
                {
                    if (r.El.panel != null && Guards.HoldStep(r.Ready, now - r.Start, r.Cap)) continue;
                    r.Ready = null; r.Start = now;
                    if (Swift && !r.Own && !FloatRuns.Contains(r.El.Pointer)) r.Dur = 0.001f;
                }
                if (r.Settling)
                {
                    if (r.El.panel == null) { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); Runs.RemoveAt(i); continue; }
                    if (!Settled(r, now)) continue;   // still held at From
                }
                // by frames: one long frame is not the whole fade; the first is where it starts from
                if (r.Begun) r.T += step; else r.Begun = true;
                Go(r, i);
            }
            catch { Lost(r); }
        }
    }

    // A frame between two beats: the fades under way go on, nothing else
    internal static bool Moving { get { foreach (var r in Runs) if (Goes(r)) return true; return false; } }
    private static bool Goes(Run r) => r.Begun && r.Page == null && r.Ready == null && !r.Settling;
    internal static void Between()
    {
        float step = PageReveal.Step(Time.unscaledDeltaTime);
        for (int i = Runs.Count - 1; i >= 0; i--)
        {
            var r = Runs[i];
            if (!Goes(r)) continue;
            try
            {
                var s = r.El.style.opacity;
                if (s.keyword != StyleKeyword.Undefined || Mathf.Abs(s.value - r.Last) > 0.001f) continue;      // someone else's now: seen to at the next beat
                r.T += step;
                Go(r, i);
            }
            catch { Lost(r); }
        }
    }

    private static void Go(Run r, int i)
    {
        bool hidden = r.Under is { Page: not null };   // the screen around it is still out of sight: there at once
        float t = hidden || r.Dur <= 0.001f ? 1f : Mathf.Clamp01(r.T / (r.Dur * Display.Pace));
        if (t >= 1f || r.El.panel == null)
        {
            FloatRuns.Remove(r.El.Pointer);
            r.El.style.opacity = new StyleFloat(StyleKeyword.Null);
            Runs.RemoveAt(i);
            return;
        }
        float e = r.From + (1f - r.From) * PageReveal.Ease(t);
        r.El.style.opacity = e;
        r.Last = e;
    }

    // whatever failed, the element is never left out of sight
    private static void Lost(Run r)
    {
        Runs.Remove(r); Pages.Remove(r); r.Page = null;
        try { r.El.style.opacity = new StyleFloat(StyleKeyword.Null); } catch { }
    }

    // One frame of the hold: true once the panel may fade (its clock then starts from now).
    private static bool Settled(Run r, float now)
    {
        var rect = r.El.worldBound;
        var box = new[] { rect.x, rect.y, rect.width, rect.height };
        // the children's sizes: a panel that keeps its box while its content still grows is not still yet (the first 8:
        // each is two calls into the game, about 4 us each, for every held panel every frame)
        float sig = r.El.hierarchy.childCount;
        int n = Math.Min(r.El.hierarchy.childCount, 8);
        for (int k = 0; k < n; k++)
        {
            var l = r.El.hierarchy[k].layout;
            if (!float.IsNaN(l.width) && !float.IsNaN(l.height)) sig += l.width * 0.001f + l.height;
        }
        float held = now - r.Start;
        bool go = Guards.SettleStep(r.Prev, r.Sig, box, sig, ref r.Still, held, SettleCap, out string why);
        r.Prev = box;
        r.Sig = sig;
        if (!go) return false;
        if (why == "still") _settled++;
        else
        {
            _capped++;
            if (_capNotes++ < 5) Out.Line($"fade: #{r.El.name} {why.Substring(5)} after {SettleCap * 1000:0} ms; faded in anyway");
        }
        _heldSum += held;
        r.Settling = false;
        r.Start = now;
        return true;
    }

    private static void Summary()
    {
        float now = Time.realtimeSinceStartup;
        if (now < _sumAt || _panels + _tabs + _cards + Kinds.Count == 0 || _notes >= 5) return;   // 0.7.64: 5 (was 12; log budget)
        _sumAt = now + 60f;
        _notes++;
        int held = _settled + _capped;
        Out.Line($"fade: {_panels} screens/popups, {_tabs} tab pages, {_cards} cards faded in so far; floating: " + (Kinds.Count == 0 ? "none" : string.Join(", ", System.Linq.Enumerable.Select(Kinds, kv => kv.Key + " " + kv.Value)))
            + (_pagesShown == 0 ? "" : $"; {_pagesShown} of them held until filled ({_pageHeld * 1000 / _pagesShown:0} ms of frames on average, {_pageCaps} at the cap)")
            + (held == 0 ? "" : $"; Outlier panels held until still: {held} ({_heldSum * 1000 / held:0} ms on average, {_capped} hit the {SettleCap * 1000:0} ms cap)"));
    }
}
