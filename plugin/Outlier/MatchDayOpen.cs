using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// How a press conference, a talk, a team meeting and an agent's window come onto the screen (owner 28 Dec 2026, 14:34, on 0.48.2: "The fm window also stutters in, it should be
// a smooth transition.").
//
// What was seen until then, from the log of 0.48.2: FM's bar and our empty panels in the first frame, in one jump; the words 54 to 175 ms later in one of the longest frames;
// the club's name pushing the title aside; the faces 78 to 270 ms after that. A window moved with FM's own opening besides, a frame behind it.
//  * FM's panel, its bar and ours in it, is out of sight until all of that is there (OpeningRule), and then fades in once. What was on the screen stays until then.
//  * An agent's window that FM opens anew after an answer: the old one stays, and the new one goes on in it (Takes).
//  * A window of its own doesn't wait for FM's, whose opening takes 250 ms (owner 1 Jan 2027, on 0.55: "Stuttery and make you feel like the game is going to crash"; in his logs 39 of
//    39 stood ready, unseen, until that was over, 0.2 s each): it lies over everything as soon as its words are there, and goes into FM's panel once that stands (Loosed, Lands).
//  * Whatever fails, it is on the screen after OpeningRule.Cap; a page left to FM comes at once.
// Log: "matchday: ... on the screen".
internal static partial class MatchDay
{
    private static (VisualElement Host, VisualElement Behind, ClubView View, Vector2 Size, float K, float At)? _staying;       // the window before this one

    // Out of sight, and nothing in it can be pressed yet
    internal static bool Coming => _p is { Held: true } p && Fade.Holding(p.Panel);

    private static void Covered(Page p)
    {
        // (between two windows of one talk there is nothing to fade: the one before is as it was)
        // (nor under a picture of what was on the screen: that one fades away over it)
        p.Held = Fade.Hold(p.Panel, () => Open(p), OpeningRule.Cap, p.Window || _staying != null || PagePicture.Entering(p.Panel) ? 0.001f : OpeningRule.FadeIn, true);
        if (!p.Held && _notes < 300) Note($"{Name(p)}: FM's panel has an opacity of its own: not held");
    }
    // A panel of FM's for a talk that has the whole screen; and is that one ours? (PageStay)
    internal static bool Whole(string name) => name != null && (name.StartsWith("PressConference") && Panels.ContainsKey(name) || Meets.TryGetValue(name, out var k) && k is MeetKind.Player or MeetKind.Team || name.Contains("Meeting"));
    internal static bool Comes(string name) => Panels.ContainsKey(name) && (Meets.TryGetValue(name, out var k) ? k is MeetKind.Player or MeetKind.Team && MeetWanted(k) : name.StartsWith("PressConference") && RoomWanted);
    // Has this seen to it, and is it on the screen whole? One left to FM is when nothing holds it back
    internal static (bool Has, bool There) Stands(VisualElement panel) => _p is { } p && p.Panel.Pointer == panel.Pointer ? (true, p.Shown && !Fade.Has(panel)) : _left != null && _left.Pointer == panel.Pointer ? (true, !Fade.Has(panel)) : (false, false);
    private static bool Open(Page p)
    {
        float now = Time.realtimeSinceStartup; bool gone = _p != p;
        if (!gone && !p.Shown) return false;
        bool ready = OpeningRule.Ready(gone, p.Shown, p.Bared is not { At: >= 0 } b || b.Drawn, gone || p.Loose || Faces.All(p.Host), gone || Rests(p), now - p.ShownAt);
        if (ready && !gone && !p.Loose && _notes < 300) Note($"{Name(p)}: on the screen {(now - p.From) * 1000:0} ms after FM's, {(now - p.ShownAt) * 1000:0} ms after its words");
        return ready;
    }
    // FM moves a window as it opens
    private static bool Rests(Page p) { try { return !p.Window || p.Panel.TryCast<SI.Bindable.Panel>() is not { } fm || !fm.IsTransitioning; } catch { return true; } }

    // The window goes, and FM may open the next one in its place: it stays on the screen as a picture of itself
    private static bool Stays(Page p)
    {
        if (p.Host == null || _r is not { } r || !OpeningRule.Stays(p.Window, p.Shown, p.Shutting, r.Now.Done, Time.realtimeSinceStartup - p.PressedAt) || Coming && !p.Loose) return false;
        try
        {
            if (p.Root?.panel == null) return false;
            Gone(); Kept(p.Host, false); var s = p.Host.style; p.Host.RemoveFromHierarchy(); p.Host.pickingMode = PickingMode.Position;
            s.left = (float)System.Math.Round((p.Root.layout.width - p.W * p.K) / 2); s.top = (float)System.Math.Round((p.Root.layout.height - p.H * p.K) / 2);
            if (p.Behind is { } b) { b.RemoveFromHierarchy(); Behind(b, 0, 0, p.Root); p.Root.hierarchy.Add(b); } p.Root.hierarchy.Add(p.Host); _staying = (p.Host, p.Behind, p.View, new Vector2(p.W, p.H), p.K, Time.realtimeSinceStartup); return true;
        }
        catch { return false; }
    }
    // ... and the next one goes on in it (owner 28 Dec 2026, 23:34, on 0.50: "so much smoother when clicking through quickly"): the same view, in which only what is another
    // than before is made. It lies over everything until FM's new panel is let onto the screen, and then in that panel (Lands)
    private static bool Takes(Page p, float k)
    {
        if (!p.Window || _staying is not { View: { } view } w || System.Math.Abs(w.K - k) > 0.002f || w.Host?.panel == null) return false;
        _staying = null; p.Host = w.Host; p.Behind = w.Behind; p.View = view; p.W = w.Size.x; p.H = w.Size.y; p.K = k; p.Top = 0; p.Took = p.Loose = p.Framed = true; return true;
    }
    // A window's first one: over everything as well, unseen until it is made
    private static void Loosed(Page p)
    {
        var root = p.Root; p.Behind = Behind(); p.Loose = p.ComesIn = true; p.At = new Vector2(float.MinValue, 0); Seen(p, 0);
        Behind(p.Behind, 0, 0, root); root.hierarchy.Add(p.Behind); root.hierarchy.Add(p.Host); Centred(p);
    }
    private static void Seen(Page p, float a) { p.Host.style.opacity = a; if (p.ComesIn && p.Behind != null) p.Behind.style.opacity = a; }

    // How long each frame was for a while after something, in the log: a freeze that isn't ours can only be told from what FM did then
    private static (string Of, float Till, System.Collections.Generic.List<int> Ms)? _after; private static int _timed;
    private static void Times(Page p, string when) { if (_after != null || _timed >= 60) return; _timed++; _after = ($"{Name(p)}: frames {when}", Time.realtimeSinceStartup + 0.45f, new()); }
    internal static void Timed()
    {
        if (_after is not { } t) return; t.Ms.Add((int)(Time.unscaledDeltaTime * 1000 + 0.5f)); if (Time.realtimeSinceStartup < t.Till) return; _after = null;
        int most = 0; foreach (int ms in t.Ms) most = System.Math.Max(most, ms); if (most >= 40) Out.Line($"matchday: {t.Of}: {string.Join(" ", t.Ms)}; {PageKeep.Count} pages kept");
    }
    private static void Lands(Page p)
    {
        if (!p.Loose || !p.Shown || Fade.Has(p.Panel)) return; p.Loose = false; p.At = new Vector2(float.MinValue, 0);
        if (p.Behind is { } b) { b.RemoveFromHierarchy(); p.Panel.hierarchy.Add(b); } p.Host.RemoveFromHierarchy(); p.Panel.hierarchy.Add(p.Host);
    }
    // Each frame: has the next one come?
    private static void Gives(float now)
    {
        if (_staying is not { } w) return;
        bool window = _p is { Window: true }; if (OpeningRule.Goes(window && _p.Shown && !Fade.Has(_p.Panel), window, now - w.At)) { if (window) Gone(); else Alone(); }
    }
    private static void Gone()
    {
        if (_staying is not { } w) return; _staying = null;
        try { w.View?.Dispose(); } catch { }
        try { w.Behind?.RemoveFromHierarchy(); w.Host.RemoveFromHierarchy(); } catch { }
    }
}
