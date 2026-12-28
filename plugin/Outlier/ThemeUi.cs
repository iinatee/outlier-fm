using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// The theme in the game (Theme.cs has the colours, PrefPage the tab they are chosen on). A choice reaches everything the way the ratings'
// colours do (ScaleUi): one class on the game's root element gives the skin's sheets their colours, and what the plugin has drawn is
// walked once and swapped. Here is what goes beside it: whose club "Your club" stands for, the top bar's class, and the tint.
//
// The tint is the page behind the panels: the backdrop on every screen's frame (.olr-bd, patches.py) is a plain colour with a picture of
// light over it, and the plain colour is written on the element, with a little of the club's in it. Off, nothing is looked for.
// Log: "theme:".
internal static class ThemeUi
{
    internal static bool BarClub, Tint, Screen;                 // Screen: the tint is the club's on screen, not the one you manage
    internal static Action Store;                               // Settings: writes [Theme] to outlier.cfg
    internal static Action<uint> Keep;                          // and the club's colour, for the next start

    private const string BarClass = "olr-bar-club", BareClass = "olr-ground-bare", Backdrop = "olr-bd";
    internal static uint? Own => _own;
    private static uint? _own;                                  // the managed club's colour
    private static int _notes;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("theme: " + s); }

    internal static void Classes(List<string> to)
    {
        foreach (string c in new[] { Theme.Class, Theme.AccentClass, Theme.PitchClass, BarClub ? BarClass : null, Display.Behind.Is("grid") ? null : BareClass }) if (c != null) to.Add(c);
    }
    private static bool Fades => Display.Behind.Is("fade");     // the light on the page behind the panels in the club's colour

    // ClubTint has asked FM for the managed club's colours: the title bar's, its first and its second
    internal static void Ours(uint?[] got)
    {
        uint? pick = null;
        foreach (var c in got) if (c is { } x && (pick == null || Theme.HueOf(pick.Value) < 0 && Theme.HueOf(x) >= 0)) pick = x;
        if (pick is not { } rgb || pick == _own) return;
        _own = rgb;
        Theme.Club(rgb);
        try { Keep?.Invoke(rgb); } catch { }
        Note($"your club's colour #{rgb:X6}: {Theme.ClubSet.Key}");
        if (Tint || Fades) _all = true;
    }
    internal static void Was(uint rgb) { _own = rgb; Theme.Club(rgb); }        // the last session's club

    internal static void Set(Action what)
    {
        what(); _all = true;
        try { Store?.Invoke(); } catch (Exception e) { Note("not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
        Note($"{Theme.Choice} ({Theme.Now.Key}), top bar {(BarClub ? "club" : "theme")}, tint {(Tint ? Screen ? "of the club on screen" : "of your club" : "off")}, highlight {Theme.Accent?.Key ?? "theme"}, pitch {Theme.Pitch}"); _painted = 0;
    }

    // ---- the tint ------------------------------------------------------------------------------------------------------------------

    private sealed class Tinted { public VisualElement El; public uint? Club; public bool Asked; public int Ask; }
    private static readonly List<Tinted> On = new();
    private static readonly List<(VisualElement Panel, float At, int Look)> Fresh = new();     // screens FM has just opened
    private static readonly float[] Looks = { 0, 0.05f, 0.25f, 0.8f };                          // a page's frame can come a moment after it
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Asks = new();
    private static bool _all;
    private static int _version = 1;
    private static string _behind = "grid";

    // Fade's hook for every panel FM opens
    internal static void Opened(VisualElement panel) { if ((Tint || Fades) && panel != null && Fresh.Count < 24) Fresh.Add((panel, Time.realtimeSinceStartup, 0)); }

    internal static void Tick(float now)
    {
        if (_behind != Display.Behind.Now) { _behind = Display.Behind.Now; _all = true; _painted = 0; }
        if (_all) { _all = false; All(); }
        else if (_version != Theme.Version) foreach (var t in On) Paint(t);
        _version = Theme.Version;
        for (int i = Fresh.Count - 1; i >= 0; i--)
        {
            var (panel, at, look) = Fresh[i];
            if (now - at < Looks[look]) continue;
            bool found = false;
            try { found = Find(panel, look == 0, look == Looks.Length - 1); } catch (Exception e) { Note("tint: " + Settings.FirstLine(e.Message)); }
            if (found || look == Looks.Length - 1) Fresh.RemoveAt(i); else Fresh[i] = (panel, at, look + 1);
        }
    }

    // A page Outlier lays over FM's has a plain ground of its own, which hid the tint and the fade (0.33.0; the owner 25 Dec 2026 18:41: "Nor does
    // club tint that I can tell"). It gets the backdrop of FM's pages, out of sight while neither is on.
    private const string Page_ = "olr-page-ground";
    private static int _painted;
    internal static void Page(VisualElement host)
    {
        var e = new VisualElement { name = Page_, pickingMode = PickingMode.Ignore };
        e.AddToClassList(Backdrop); ClubStage.Dress(e); e.style.display = DisplayStyle.None;
        host.hierarchy.Insert(0, e);
        if (!Tint && !Fades) return;
        var one = new Tinted { El = e }; On.Add(one); Paint(one);
        if (Fresh.Count < 24) Fresh.Add((host, Time.realtimeSinceStartup, 0));      // whose club, once it stands on the page
    }

    private static void Bare(VisualElement e) { if (e.name == Page_) e.style.display = DisplayStyle.None; e.style.backgroundColor = StyleKeyword.Null; e.style.unityBackgroundImageTintColor = StyleKeyword.Null; }

    private static void All()
    {
        foreach (var t in On) try { Bare(t.El); } catch { }
        On.Clear(); Fm.Release(Asks);
        if (!Tint && !Fades) { Fresh.Clear(); return; }
        foreach (var r in ScaleUi.Roots_) if (r.panel != null) try { Find(r, true, true); } catch (Exception e) { Note("tint: " + Settings.FirstLine(e.Message)); }
    }

    // anew: FM has just opened it, perhaps with another club on a frame it had; last: what has no club by now is your own's
    private static bool Find(VisualElement under, bool anew, bool last)
    {
        // FM keeps pages it doesn't show: one that is forgotten here must not come back with a colour of ours
        On.RemoveAll(t => { try { if (t.El.panel != null) return false; Bare(t.El); } catch { } return true; });
        if (On.Count == 0 && Asks.Count > 0) Fm.Release(Asks);
        var all = under.Query<VisualElement>((string)null, Backdrop).ToList();
        bool done = all.Count > 0;
        for (int i = 0; i < all.Count; i++)
        {
            var e = all[i];
            var one = On.Find(t => t.El.Pointer == e.Pointer);
            if (one == null) { On.Add(one = new Tinted { El = e }); Paint(one); }
            else if (anew) one.Asked = false;
            if (!Screen || one.Asked) continue;
            Whose(one);
            if (!one.Asked) { done = false; if (last && one.Club != null) { one.Club = null; Paint(one); } }
        }
        return done;
    }

    private static void Paint(Tinted t)
    {
        try
        {
            if ((t.Club ?? _own) is not { } c) return;
            if (Tint) t.El.style.backgroundColor = Plain(Theme.Tinted(c));
            if (Fades || Tint) t.El.style.unityBackgroundImageTintColor = Plain(Fades ? Theme.Faded(c) : Theme.Lit(c));
            if (t.El.name == Page_) t.El.style.display = DisplayStyle.Flex;
            if (_painted++ == 0) Out.Line($"theme: page behind the panels: {(Tint ? $"tint #{Theme.Tinted(c):X6}" : "no tint")}, {(Fades ? "club fade" : "no fade")}, for #{c:X6}");
        }
        catch { }
    }

    // The club a page is about, under the names FM's pages have it: until it answers, and on a page about none, your own
    private static readonly (string Name, string Path)[] Names = { ("club", "TitlebarBackgroundColour"), ("team", "Club.TitlebarBackgroundColour"), ("person", "Club.TitlebarBackgroundColour"), ("player", "Club.TitlebarBackgroundColour") };
    private static void Whose(Tinted t)
    {
        foreach (var (name, path) in Names)
        {
            TypedValue v = null;
            try { v = Fm.Context(t.El, name, out _, true); } catch { }
            if (v?.Get() == null) continue;
            if (Asks.Count > 60) Fm.Release(Asks);
            t.Asked = true; int ask = ++t.Ask;
            Asks.Add(Fm.Request(Fm.Rewrap(v), path, a => { if (ask == t.Ask && ClubAsk.Colour(a) is { } c) { t.Club = c; Paint(t); } }));
            return;
        }
    }
}
