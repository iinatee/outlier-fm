using System;
using FM.Match.Camera;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The ground of the match behind the match page (owner 24 Dec 2026 18:44, on 0.23.0: "Is a pitch background of sorts possible? You don't feel very in the match
// between highlights"). FM switches its match camera off between highlights (MatchVisualizationMode.SetEnabledMainMatchCamera) and leaves the screen dark. So one
// picture, as large as the screen, is taken while a highlight has the screen, and stands behind the page once that comes back (small and soft until 0.35; the owner 25 Dec: "could be
// sharper and from a fixed position each time"): FM's camera is put over the halfway line for that one picture and is back before FM draws its own.
//
//  * Only while FM's camera is on and drawing by itself, a second into a highlight or a replay (on Key highlights goals come only as replays: until
//    the run of 2 Jan 2027 those were left out, and a whole match brought no picture): the state FM draws in every frame. A camera that is off is
//    never asked for a picture: FM's own parts of the drawing run from Unity's side, no catch of ours reaches a fault in there, and FM closes the game over one.
//  * One good picture for each match, kept over the break. Empty: the next highlight is tried, three in all.
//  * Until there is one, a ground of our own in the home club's colours stands there from the kick-off (MatchGroundPlan.cs): not every match begins with a highlight
//    (owner 24 Dec 20:09). It is worked out off the game's thread and asks nothing of FM.
//  * Where FM draws its camera into a picture of its own, that is copied and nothing is drawn at all.
internal static partial class MatchGround
{
    private const string Part = "matchground"; private const int Most = 3; private const float Into = 1f;
    private static VisualElement _at; private static RenderTexture _pic; private static Camera _cam; private static bool _was, _off, _had, _tried; private static Texture2D _own; private static uint _ownOf; private static System.Threading.Tasks.Task<Dots> _making; private static float _since = -1, _born; private static int _empty; private static float _on = -1, _find = -1000; private static double _from = -1;

    private static void Note(string s) => Out.Line($"{Part}: {s}");

    // Each frame of the match page. root: the whole of FM's screen of the match; shown: the page has it; under: something else lies over it; replay: FM shows something again
    internal static void Tick(VisualElement root, bool shown, bool under, bool replay, NowFacts f, float now)
    {
        if (_off) return; var home = f.Home;
        try
        {
            if (!Settings.On("MatchGround") || root?.panel == null) { End(); return; }
            if (_born < MatchMode.EndedAt) Forget(); if (_since < 0) _since = _born = now; if (root.panel.visualTree.worldBound is { width: > 100 } all) _whole = all; Stands(root); Laid(root, now); if (!_had) Own(home, now);
            if (shown) _begun = true; if (!shown) { _was = false; if (!under && MatchMode.Live) HighlightAt = now; Seen(false); FromTunnel(root, under || !MatchMode.Live, f, now); if (!_had && _empty < Most) Highlight(root, under || !MatchMode.Live, f, now); else if (_had) Goal(root, under || replay || !MatchMode.Live, f, now); return; }
            if (!_was) { _was = true; _tried = false; _on = -1; _from = !_had && _own == null ? -1 : now - _lentAt < 1 ? Math.Max(0, Beat.Clock - 1) : Beat.Clock; }      // it stood behind the page just before: no coming on
            bool any = _had || _own != null; if (any && _from < 0) _from = Beat.Clock; Seen(any && !under); if (any) Coming();
        }
        catch (Exception e) { _off = true; Note($"off for this session: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); try { End(); } catch { } }
    }
    // It comes on over 0.4 s, in every frame
    private static void Coming()
    {
        if (_at == null) return; float on = (float)Math.Clamp((Beat.Clock - _from) / 0.4, 0, 1);
        if (_at.style.opacity.value != on) _at.style.opacity = on; if (_top != null && _top.style.opacity.value != on) _top.style.opacity = on;
    }
    internal static bool Moving => _was && !_off && _at != null && (_had || _own != null) && _from >= 0 && Beat.Clock - _from < 0.4;
    internal static void Between() => Coming();
    // The match page has the screen: no highlight is on
    internal static bool Page => _was;
    // When a highlight last had it (HighlightPace)
    internal static float HighlightAt { get; private set; } = -1000;
    private static void Seen(bool on) { if (_at == null) return; var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (_at.style.display.value != d) _at.style.display = d; if (_top != null && _top.style.display.value != d) _top.style.display = d; }

    // Ours, in the colours the home side plays in: they come some frames after the page, and where FM doesn't say them it is drawn without after a second
    private static void Own(NowSide home, float now)
    {
        if (_making != null)
        {
            if (!_making.IsCompleted) return; var made = _making; _making = null; if (made.IsFaulted) { Note("our own: " + Hover.FirstLine(made.Exception?.InnerException?.Message ?? "")); return; }
            var d = made.Result; if (_own != null) UnityEngine.Object.Destroy(_own);
            _own = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, false) { name = "olr-match-own-ground", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            unsafe { fixed (byte* p = d.Rgba) _own.LoadRawTextureData((IntPtr)p, d.Rgba.Length); } _own.Apply(false, true); Note($"our own ground is there after {(now - _since) * 1000:0} ms"); Shows(); return;
        }
        uint one = home.One, two = home.Two, of = one * 31 + two; bool told = one != new NowSide().One; if (of == _ownOf || !told && now - _since < 1) return;
        _ownOf = of; _making = System.Threading.Tasks.Task.Run(() => MatchGroundPlan.Picture(one, two));
    }

    // FM's camera has the screen: a picture once it has had it for a second without a break
    private static void Highlight(VisualElement root, bool other, NowFacts f, float now)
    {
        if (_tried) return;
        if (other) { _on = -1; return; }
        if (!Sees(now)) { _on = -1; return; }
        if (_on < 0) _on = now; if (now - _on < Into) return;
        _tried = true; _goals = Ours(f); Take(root, f);
    }

    // The camera that draws the highlight now. FM's director names one, but in the owner's matches on 0.24 and 0.25 that one was never on while a highlight was shown, so no
    // picture was ever taken: then the one that does draw the screen is taken from Unity's own list, which has only cameras that are on
    private static string _by = ""; private static float _none = -1; private static bool _told; private static int _tries; private const int Tries = 5;
    private static bool Sees(float now)
    {
        if (_cam != null && _cam.isActiveAndEnabled) { _none = -1; return true; }
        if (_tries > Tries || now - _find < (_told ? 20 : 0.5f)) return false; _find = now;       // looking goes through everything there is: a few times in a match, spread over its highlights
        _cam = null; string by = "", named = "";
        foreach (var d in UnityEngine.Object.FindObjectsByType<CameraDirectorComponent>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var c = d.m_mainMatchCamera; named += $" {(c == null ? "none" : $"{c.name} {(c.isActiveAndEnabled ? "on" : "off")}")}"; if (_cam == null && c != null && c.isActiveAndEnabled) { _cam = c; by = "the director's"; }
        }
        var all = Camera.allCameras; var seen = new CameraSeen[all.Length];
        for (int i = 0; i < all.Length; i++) { var c = all[i]; seen[i] = new CameraSeen(c.name, c.CompareTag("MainCamera"), c.orthographic, c.pixelWidth, c.pixelHeight, c.targetTexture != null, c.depth); }
        if (_cam == null && MatchGroundPlan.Camera(seen, Screen.width, Screen.height) is >= 0 and var at) { _cam = all[at]; by = "the one that draws the screen"; }
        if (_cam == null)
        {
            if (_none < 0) _none = now; if (_told) { if (++_tries >= Tries) { _tries = Tries + 1; Note($"no camera after {Tries} more tries: no more looking in this match; on: {string.Join(", ", seen)}"); } return false; }
            if (now - _none < 2) return false; _told = true;
            Note($"no camera draws this highlight; the director's:{named}; on: {string.Join(", ", seen)}"); return false;
        }
        _none = -1; if (_by != by + _cam.name) { _by = by + _cam.name; Note($"camera {_cam.name}, {by}; the director's:{named}; on: {string.Join(", ", seen)}"); }
        return true;
    }

    // Your side scores while FM's camera has the screen: another one for the start screen (StartKeep.cs), a moment into it. The ground stays as it is
    private static int _goals; private static float _goalAt = -1;
    private static int Ours(NowFacts f) => f.Events.Count(e => e.Home == f.OursHome && NowTable.Scores(e));
    private static void Goal(VisualElement root, bool other, NowFacts f, float now)
    {
        int n = Ours(f); if (n > _goals) _goalAt = now; _goals = n; if (_goalAt < 0) return;
        if (now - _goalAt > 4 || !StartKeep.Again) { _goalAt = -1; return; }
        if (now - _goalAt < 0.6f || other || !Sees(now)) return;
        _goalAt = -1; var pic = Draw(root, out string how); if (pic == null) return; float light = Light(pic); Note($"a picture of your goal, {how}, {light:0.00} bright"); if (light > 0.02f) StartKeep.Take(pic, Club(f)); else Free(pic);
    }
    private static string Club(NowFacts f) => f.Of(f.OursHome).Team.Name;
    private static void Free(RenderTexture t) { t.Release(); UnityEngine.Object.Destroy(t); }

    // What FM's camera sees now, large; from: from there instead
    private static RenderTexture Draw(VisualElement root, out string how, MatchGroundPlan.Sight? from = null)
    {
        // Another shape than the screen's, by a few dots: with it Unity forgets where the camera was the frame before, for this picture and for FM's own after it, so that neither is
        // smeared by the way between the two places
        var all = _whole.width > 100 ? _whole : root.worldBound; var (w, h) = StartKeep.Size(all.width, all.height); if (from != null) w -= 32;
        var to = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = from != null ? "olr-match-ground" : "olr-start-shot", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        BlackBox.Made(Part); var was = _cam.targetTexture; float began = Time.realtimeSinceStartup; string fans = "";
        try
        {
            if (was != null && from == null) Graphics.Blit(was, to);
            else if (from is not { } s) try { fans = Fans(); _cam.targetTexture = to; _cam.Render(); } finally { _cam.targetTexture = was; }
            else
            {
                var t = _cam.transform; Vector3 at = t.position; Quaternion turn = t.rotation; float lens = _cam.fieldOfView, focal = _cam.focalLength; bool real = _cam.usePhysicalProperties;
                try { _cam.usePhysicalProperties = false; _cam.fieldOfView = s.Lens; var eye = new Vector3(s.X, s.Y, s.Z); t.SetPositionAndRotation(eye, Quaternion.LookRotation(new Vector3(s.ToX, s.ToY, s.ToZ) - eye, Vector3.up)); fans = Fans(); _cam.targetTexture = to; _cam.Render(); }
                finally { _cam.targetTexture = was; t.SetPositionAndRotation(at, turn); _cam.fieldOfView = lens; if (real) { _cam.usePhysicalProperties = true; _cam.focalLength = focal; } }
            }
        }
        catch { Free(to); throw; }
        how = $"{w} x {h}, in {(Time.realtimeSinceStartup - began) * 1000:0.0} ms{(was != null && from == null ? ", copied from FM's own" : "")}{fans}"; return to;
    }

    // The crowd isn't part of the stadium: FM works out who is in view and hands them to the camera anew in every frame, after all of ours has run (CrowdController.LateUpdate),
    // so a picture taken here had empty stands (owner 26 Dec 2026, of 0.37: "Where are the fans?"). It is asked for them now, for where the camera stands now; twice, because
    // what it works out the first time is only drawn by the second. The time it is told is none, so nobody moves
    private const int Drawn = 0x30007;        // CrowdOptions: people culled, drawn or animated, seats culled or drawn
    private static string Fans()
    {
        try
        {
            foreach (var g in UnityEngine.Object.FindObjectsByType<FM.Match.Stadium.StadiumAPI>(FindObjectsSortMode.None))
            {
                var c = g.m_crowdController; if (c == null || !c.isActiveAndEnabled) continue; if (c.m_isBuilding) return ", the fans aren't in yet"; if (c.m_emptyStands) return ", played without fans";
                // FM draws nobody and builds nothing to draw them from while its crowd is off (its own LateUpdate asks this too): the graphics setting can be changed during a match
                if (c.m_crowdMatchData is not { } d || ((int)d.m_crowdOptions & Drawn) == 0) return ", the crowd is off";
                if (c.m_crowdRender is not { } r) return ", nobody draws the fans"; r.Update(0); r.Update(0); return ", with the fans";
            }
            return ", no fans found";
        }
        catch (Exception e) { return ", fans: " + Hover.FirstLine(e.Message); }
    }

    // Over the halfway line of FM's stadium; without one that can be read FM's own view
    private static MatchGroundPlan.Sight? Stand(out string why)
    {
        why = ""; try
        {
            foreach (var g in UnityEngine.Object.FindObjectsByType<FM.Match.Stadium.StadiumAPI>(FindObjectsSortMode.None))
            {
                var b = g.FieldBounds; Vector3 c = b.center, z = b.size, at = _cam.transform.position; why = $", field {z.x:0} x {z.z:0} at {c.x:0},{c.y:0},{c.z:0}, FM's camera at {at.x:0},{at.y:0},{at.z:0}";
                if (MatchGroundPlan.From((c.x, c.y, c.z), (z.x, z.y, z.z), (at.x, at.y, at.z)) is { } s) { why += $", ours at {s.X:0},{s.Y:0},{s.Z:0}"; return s; }
            }
            if (why == "") why = ", no stadium"; return null;
        }
        catch (Exception e) { why = ", stadium: " + Hover.FirstLine(e.Message); return null; }
    }

    // One from the mouth of the tunnel, for the interview after the match and for the next match here: some frames after the other, in this highlight or the next
    private static int _mouthDue;
    private static void FromTunnel(VisualElement root, bool other, NowFacts f, float now)
    {
        if (_mouthDue == 0 || Beat.Count < _mouthDue || other || !Sees(now)) return; _mouthDue = 0; if (Mouth() is not { } mouth) { Note("no field to see from the tunnel"); return; }
        RenderTexture far = null; try { far = Draw(root, out string how, mouth); float bright = Light(far); Note($"the stadium from the tunnel, {how}, {bright:0.00} bright"); if (bright > 0.02f) MatchTunnel.Take(far, f.Home.Team.Name); } catch (Exception e) { Note($"the stadium from the tunnel: {Hover.FirstLine(e.Message)}"); } finally { if (far != null) Free(far); }
    }
    private static MatchGroundPlan.Sight? Mouth()
    {
        foreach (var g in UnityEngine.Object.FindObjectsByType<FM.Match.Stadium.StadiumAPI>(FindObjectsSortMode.None)) { var b = g.FieldBounds; Vector3 c = b.center, z = b.size; if (MatchGroundPlan.Mouth((c.x, c.y, c.z), (z.x, z.y, z.z), 1) is { } s) return s; }
        return null;
    }

    private static void Take(VisualElement root, NowFacts f)
    {
        // the start screen's is as FM shows the highlight, ours always from the same place
        if (StartKeep.Free) { var big = Draw(root, out string first); if (Light(big) > 0.02f) { Note($"a picture for the start screen, {first}"); StartKeep.Take(big, Club(f)); } else Free(big); }
        var from = Stand(out string why); var pic = Draw(root, out string how, from); float light = Light(pic); bool some = light > 0.02f; Note($"a picture of the ground, {how}, {light:0.00} bright{(some ? "" : ": empty")}{(from != null ? ", from the halfway line" : ", FM's own view")}{why}");
        if (!some) { Free(pic); _empty++; return; }
        if (_pic != null) Free(_pic); _pic = pic; _empty = 0; _had = true; Shows();
        _mouthDue = Beat.Count + 20;      // the one from the tunnel has a frame of its own
        if (Trying) try { Mouths(root, "highlight"); } catch (Exception e) { _trialOff = true; Step($"highlight: {Hover.FirstLine(e.Message)}"); }
    }
    // How bright it is in the middle, from a few dots of it
    private static float Light(RenderTexture of)
    {
        var small = RenderTexture.GetTemporary(8, 8, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var before = RenderTexture.active; Texture2D t = null;
        try { Graphics.Blit(of, small); RenderTexture.active = small; t = new Texture2D(8, 8, TextureFormat.RGBA32, false, false) { hideFlags = HideFlags.HideAndDontSave }; t.ReadPixels(new Rect(0, 0, 8, 8), 0, 0); t.Apply(); float sum = 0; for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) sum += t.GetPixel(x, y).maxColorComponent; return sum / 64; }
        finally { RenderTexture.active = before; RenderTexture.ReleaseTemporary(small); if (t != null) UnityEngine.Object.Destroy(t); }
    }
    private static void Stands(VisualElement root) { if (_at == null || _at.panel == null || _at.hierarchy.parent?.Pointer != root.Pointer) { _at?.RemoveFromHierarchy(); Mount(root); } }
    private static void Shows() { _round++; if (_at != null) Shows(_at.hierarchy[0]); if (_top != null) Shows(_top.hierarchy[0]); }
    private static void Shows(VisualElement e) { if (_had) e.style.backgroundImage = new StyleBackground(Background.FromRenderTexture(_pic)); else if (_own != null) e.style.backgroundImage = new StyleBackground(Background.FromTexture2D(_own)); e.MarkDirtyRepaint(); }
    private static void Mount(VisualElement root) { _at = Pane("olr-match-ground"); root.hierarchy.Insert(0, _at); _laid = default; Shows(); if (_had || _own != null) _from = Time.realtimeSinceStartup; }
    // A window on the picture, which lies behind it as large as the screen
    private static VisualElement Pane(string name)
    {
        VisualElement Layer(string n) { var e = new VisualElement { name = n, pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; return e; }
        var at = Layer(name); at.style.overflow = Overflow.Hidden; at.style.display = DisplayStyle.None; at.style.opacity = 0; var still = Layer(name + "-still"); Lit(still.style); at.hierarchy.Add(still); return at;
    }
    // FM's match page begins under its bar, some 74 units down, and what is above it was black: a strip across the top of the stadium (owner 26 Dec 2026, of 0.37: "I don't
    // understand the strip at the top?"). The picture reaches to the top of the screen. Where FM's bar lies over the page it simply begins higher; where it doesn't, or something on
    // the way up would cut it off, the piece above the page stands in the bar itself, under its buttons
    private static VisualElement _top, _band; private static (Rect Root, Rect Whole, IntPtr Band) _laid; private static float _look;
    private static void Laid(VisualElement root, float now)
    {
        var r = root.worldBound; if (!(r.width > 100) || !(_whole.width > 100)) return;
        if ((_band?.panel == null || !_band.areAncestorsAndSelfDisplayed) && now >= _look) { _look = now + 0.25f; _band = MatchLift.Seen(root.panel.visualTree); }
        var now_ = (r, _whole, _band?.Pointer ?? IntPtr.Zero); if (_laid == now_) return; _laid = now_; _top?.RemoveFromHierarchy(); _top = null;
        float up = r.y - _whole.y; bool over = false; if (up > 1 && _band != null) { over = Over(_band, root) && MatchLift.Cut(root, _whole.y) == null && !root.ShouldClip(); }
        void Put(VisualElement pane, Rect at, Vector2 from)
        {
            var s = pane.style; s.left = at.x - from.x; s.top = at.y - from.y; s.width = at.width; s.height = at.height; var i = pane.hierarchy[0].style; i.left = _whole.x - at.x; i.top = _whole.y - at.y; i.width = _whole.width; i.height = _whole.height;
        }
        Put(_at, over ? _whole : r, r.position); if (!over && up > 1 && _band != null) { _top = Pane("olr-match-ground-top"); _band.hierarchy.Insert(0, _top); Put(_top, new Rect(_whole.x, _whole.y, _whole.width, up), _band.worldBound.position); Shows(_top.hierarchy[0]); _top.style.display = _at.style.display; _top.style.opacity = _at.style.opacity; }
        if (_lays++ < 6) Note($"it lies {(over ? "behind the whole screen" : _top != null ? "behind the page and, apart, behind the bar" : "behind the page")}: the page begins at {r.y:0}, the screen is {_whole.width:0} x {_whole.height:0}");
    }
    private static int _lays;
    // Is a drawn after b?
    private static bool Over(VisualElement a, VisualElement b)
    {
        var line = new System.Collections.Generic.List<VisualElement>(); for (var e = b; e != null; e = e.hierarchy.parent) line.Add(e);
        for (var e = a; e.hierarchy.parent is { } up; e = up) { int k = line.FindIndex(q => q.Pointer == up.Pointer); if (k == 0) return true; if (k > 0) return up.hierarchy.IndexOf(e) > up.hierarchy.IndexOf(line[k - 1]); }
        return false;
    }
    private static void Lit(IStyle s) { s.unityBackgroundImageTintColor = new Color(0.92f, 0.92f, 0.92f, 1); s.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover); }

    // Behind the reports, the talk and the interview after the match too (MatchBreak, MatchDay): the same picture in the same place, as dark as behind the match page's
    // panels. at: where that element begins, before it is laid out. It is given back as the element goes
    private sealed class Loan { public VisualElement Of, Pic; public Vector2 At; public int Round = -1; }
    private static readonly System.Collections.Generic.List<Loan> _lent = new(); private static Rect _whole; private static int _round; private static float _lentAt = -1000;
    internal static void Lend(VisualElement to, Vector2 at)
    {
        VisualElement Layer(string name) { var e = new VisualElement { name = name, pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; return e; }
        var dark = Layer("olr-ground-dark"); var d = dark.style; d.left = d.top = d.right = d.bottom = 0; d.backgroundImage = new StyleBackground(Background.FromTexture2D(Shade())); d.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
        var l = new Loan { Of = to, Pic = Layer("olr-ground-still"), At = at }; Lit(l.Pic.style); to.hierarchy.Insert(0, dark); to.hierarchy.Insert(0, l.Pic); _lent.Add(l); try { Lies(l); } catch (Exception e) { Lost(e); }
    }
    private static Texture2D _shade;
    private static unsafe Texture2D Shade()
    {
        if (_shade != null) return _shade; var d = MatchGrid.Dark; _shade = new Texture2D(d.W, d.H, TextureFormat.RGBA32, false, false) { name = "olr-ground-shade", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        fixed (byte* p = d.Rgba) _shade.LoadRawTextureData((IntPtr)p, d.Rgba.Length); _shade.Apply(false, true); return _shade;
    }
    // A fault costs the picture behind these pages, not the page: they are dark then
    private static void Lost(Exception e) { Note($"behind a break: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); foreach (var l in _lent) try { l.Pic.RemoveFromHierarchy(); } catch { } _lent.Clear(); }
    private static void Lies(Loan l)
    {
        if (l.Of.panel != null && l.Of.worldBound is { width: > 1 } b) { if ((l.At - b.position).sqrMagnitude > 0.2f) { l.At = b.position; l.Round = -1; } }
        if (l.Round == _round) return; l.Round = _round; var s = l.Pic.style; bool some = Holds && (_had || _own != null) && _whole.width > 1; s.display = some ? DisplayStyle.Flex : DisplayStyle.None; if (!some) { s.backgroundImage = StyleKeyword.None; return; }
        s.left = _whole.x - l.At.x; s.top = _whole.y - l.At.y; s.width = _whole.width; s.height = _whole.height; Shows(l.Pic);
    }
    // A page that follows is about to borrow it: it is kept over the frames between the two (PressPage)
    private static float _keep = -1000; internal static void Keep(float now) => _keep = now + 2;
    // Every frame of a break
    internal static void Lending(float now)
    {
        if (_lent.Count > 0) try { Lay(now); } catch (Exception e) { Lost(e); }
        // the interview after the match has it too: it goes once nothing of ours stands before it any more
        if (_lent.Count == 0 && Holds && !MatchMode.Live && now - MatchMode.EndedAt > 8 && now > _keep) End();
    }
    private static void Lay(float now)
    {
        // the size everything is laid out for changes when the list comes back beside the page (SideSize): the picture ended at nine tenths of Breaking News
        foreach (var l in _lent) if (l.Of.panel?.visualTree.worldBound is { width: > 100 } all && all != _whole) { _whole = all; _round++; }
        for (int i = _lent.Count - 1; i >= 0; i--) { var l = _lent[i]; if (l.Of.hierarchy.parent == null) { _lent.RemoveAt(i); continue; } Lies(l); if (l.Of.panel != null) _lentAt = now; }
    }

    // The page is gone, at the break or for good: what was drawn waits for it to come back
    internal static void Rest() { _at?.RemoveFromHierarchy(); _top?.RemoveFromHierarchy(); _at = _top = _band = null; _laid = default; _look = 0; _cam = null; _was = _tried = false; _on = -1; _find = -1000; }
    // The match is over
    internal static void End() { Rest(); Forget(); _told = false; _tries = 0; _by = ""; _none = -1; }
    private static void Forget()
    {
        _round++; foreach (var l in _lent) { l.Pic.style.backgroundImage = StyleKeyword.None; l.Pic.style.display = DisplayStyle.None; }
        if (_pic != null) { _pic.Release(); UnityEngine.Object.Destroy(_pic); } _pic = null; if (_own != null) UnityEngine.Object.Destroy(_own); _own = null; _making = null; _ownOf = 0; _had = false; _empty = 0; _mouthDue = 0; _since = -1; _from = -1;
    }
    internal static bool Holds => _pic != null || _own != null;
}
