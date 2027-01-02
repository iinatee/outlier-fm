using System;
using System.Collections.Generic;
using System.Linq;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The match on one grid (MatchGrid*.cs) on the screen; [Views] MatchGrid. The page itself stands where that of 0.22 stood and is lived on the same way
// (MatchNow.cs). Here is what it has besides: which of its panels a new figure belongs to, the two panels beside a highlight, the squad and the bench over
// FM's own squad bar, and what is pressed on them.
//
//  * FM's squad bar stays under ours, whole and alive: its button makes it low and high, its menus are opened, and it is what is seen the moment ours has a
//    fault, no room or nobody to show. Ours is laid exactly over it, so nothing of FM's page moves.
//  * The panels beside a highlight are as large as they look: what lies between them is FM's, for the mouse too.
internal static partial class MatchNow
{
    internal static readonly string[] MoreParts = { "scores", "squad", "set" };
    private static GridState _state;                                          // what is chosen on it stays so in the next match, but for what was opened: that begins shut
    private static void Keep(Match m) { _state ??= new GridState(); _state.Begins(); m.Stage.F.Grid = _state; }

    private class Layer
    {
        public VisualElement Host; public ClubView View; public Bx Page; public bool Seen, New; public float At, X, Y, W, H, K; public string Key;
        public void End() { try { View?.Dispose(); Host?.RemoveFromHierarchy(); } catch { } View = null; Host = null; }
        public void Show(bool on) { if (Host == null || on == Seen) return; Seen = on; Host.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }
        public bool Place(float x, float y, float w, float h, float k)
        {
            if (Math.Abs(x - X) < 0.5f && Math.Abs(y - Y) < 0.5f && Math.Abs(w - W) < 0.5f && Math.Abs(h - H) < 0.5f && k == K) return false;
            (X, Y, W, H, K) = (x, y, w, h, k); var s = Host.style; s.left = x; s.top = y; s.width = w; s.height = h; View.Zoom = k; return New = true;
        }
    }
    // One of a side's pitches opened: it grows out of the small one and goes back into it. On: what of it can be seen, 0 to 1, by itself
    private sealed class Spread : Layer { public string What = ""; public float On; public bool Ready, Sized; }
    private sealed class GridHost
    {
        public readonly HashSet<string> New = new(); public readonly Dictionary<string, float> Due = new(); public string Open = "", Menu = ""; public bool Again, Told, Sided, Growing;      // Again: something was chosen: the whole page looks at itself again; Growing: the live match is on its way between small and large
        public readonly Layer Strip = new(), Left = new(), Right = new(), Pages = new(); public readonly Spread[] Wide = { new(), new() }; public readonly LiveHost Live = new(); public MatchSet Set; public float Alone = -1; public int Away; public readonly List<VisualElement> Lit = new();      // Alone: since when a highlight has the screen; Away: FM's bar is out of sight, 1 under ours, 2 all but what is in Lit
        public VisualElement Bar, Tweaks, Tactic, Button, Drop; public float NextLook, NextStats, NextSaid; public VisualElement Said; public Vector2 SaidBy; public bool SaidTold; public readonly List<object> Kept = new();
        public void Take(string raw) { foreach (string k in Of(raw)) New.Add(k); Strip.New |= raw is "pitch" or "best" or "squad" or "ground" or "watch"; Left.New = Right.New = Wide[0].New = Wide[1].New = true; Live.New |= raw is "band" or "best" or "ground" or "squad"; }
        public void End() { foreach (var l in new[] { Strip, Left, Right, Pages, Wide[0], Wide[1], Live }) l.End(); if (Away != 0 && Bar?.panel != null) { Bar.style.opacity = StyleKeyword.Null; Bar.style.visibility = StyleKeyword.Null; } Away = 0; foreach (var e in Lit) if (e.panel != null) e.style.visibility = StyleKeyword.Null; Lit.Clear(); Figures(this, null, 0); if (Said?.panel != null) Said.style.translate = StyleKeyword.Null; Said = null; }
    }
    // The page of 0.22 names its parts by what stands together there: which of the grid's a new figure is for
    private static readonly string[] Everyone = { "hteam", "ateam", "best", "full" };
    private static string[] Of(string raw) => raw switch
    {
        "band" => new[] { "mom", "events", "live" }, "pitch" => new[] { "hteam", "ateam", "hshape", "ashape", "hnet", "anet", "hheat", "aheat" }, "best" or "watch" => Everyone, "stats" => new[] { "stats", "full" }, "shots" => new[] { "hshots", "ashots" },
        "table" => new[] { "table" }, "advice" => new[] { "advice" }, "scores" => new[] { "scores" }, _ => Array.Empty<string>()
    };

    // What has come since: once for all of the grid's pages. While Tactics lies over them it asks first, and passes it on (News)
    private static void Drain(Page p, Match m)
    {
        if (Covered) return; bool any = false; foreach (string k in MatchStage.Parts) if (m.New.Remove(k)) { if (k == "table") Rows(m); p.Grid.Take(k); any = true; }
        foreach (string k in MoreParts) if (m.New.Remove(k)) p.Grid.Take(k); if (any) p.Card?.Mark();
    }

    // The page: one of its panels a frame, the one that has waited longest for its turn; at once where something was chosen on it
    private static void Grids(Page p, Match m, float now)
    {
        var g = p.Grid; var f = m.Stage.F; float w = p.W / p.K, h = p.H / p.K;
        if (g.Growing && !g.Again) return;                                   // the frames are the live match's
        if (g.Again) { g.Again = false; Dims(p, f.Grid); p.View.Show(MatchGrid.Build(f, w, h).Zoom(p.K)); return; }
        foreach (string k in MatchGrid.Parts)
        {
            if (!g.New.Contains(k) || now < g.Due.GetValueOrDefault(k)) continue; g.New.Remove(k); g.Due[k] = now + (k == "advice" ? 0.3f : k is "hteam" or "ateam" ? 1.5f : 1f); if (p.View.Renew(MatchGrid.Part(f, k, w, h).Zoom(p.K))) break;
        }
    }
    // A side's pitch opened over that side's columns (owner 24 Dec 18:44: "should be smoothly expandable when selected"). It is laid out whole, out of sight, and then
    // uncovered from where the small one stands: nothing in it is drawn or laid out again while it grows
    private const float Grow = 0.24f;
    private static void Widen(Page p, Match m, float now)
    {
        if (p.Grid is not { } g) return; var f = m.Stage.F; bool here = p.Shown && !Covered && p.Host?.panel != null; float w = p.W / p.K, h = p.H / p.K;
        for (int i = 0; i < 2; i++)
        {
            var l = g.Wide[i]; bool home = i == 0; string want = f.Grid.Wide[i]; if (!here) { l.Show(false); l.On = 0; l.What = ""; l.Ready = false; continue; } if (want == "" && l.What == "") continue;
            if (l.Host == null) { Made(p, l, home ? "olr-match-wide-h" : "olr-match-wide-a", what => { if (_p == p && _m != null) Clicked(p, what); }, p.Card?.Host); var c = l.Host.style; c.borderTopLeftRadius = c.borderTopRightRadius = c.borderBottomLeftRadius = c.borderBottomRightRadius = 6; }
            if (want != "" && want != l.What) { l.What = want; l.New = true; l.At = 0; } var (tx, ty, tw, th) = MatchGrid.ManAt(w, h, home);
            if (tx * p.K != l.X || ty * p.K != l.Y || tw * p.K != l.W || th * p.K != l.H || l.K != p.K) { (l.X, l.Y, l.W, l.H, l.K) = (tx * p.K, ty * p.K, tw * p.K, th * p.K, p.K); l.View.Zoom = p.K; l.New = true; var r = l.View.Root.style; r.right = r.bottom = StyleKeyword.Auto; r.width = l.X + l.W; r.height = l.Y + l.H; l.Sized = false; }
            if (want != "" && l.New && now >= l.At) { l.New = false; l.At = now + 1f; if (MatchWide.Whole(f, home, want, tw, th) is { } large) l.View.Show(MatchWide.Parts(large, tx, ty).Zoom(p.K)); else { Note("large graph: " + MatchWide.Fault); f.Grid.Wide[i] = ""; continue; } }
            bool done = l.View.Pump(l.Seen ? 2 : 6); if (!l.Seen && (want == "" || !done)) { if (want == "") { l.What = ""; l.On = 0; } l.Ready = false; continue; }
            l.Ready = true;
        }
    }
    // Every frame, between two beats too: a pitch that opens or closes, and the live match that grows over the three beside and under it or gives them back (owner 25 Dec 2026,
    // of 0.35: "could be smoother. Fade it open instead of instantly opening")
    private static void Grown(float dt)
    {
        if (_p is not { Grid: { } g, Shown: true } p || _m is not { } m || Covered || p.Host?.panel == null || !(p.K > 0)) return; var f = m.Stage.F; float w = p.W / p.K, h = p.H / p.K, step = Math.Min(dt, 0.034f) / Grow;
        for (int i = 0; i < 2; i++)
        {
            var l = g.Wide[i]; if (!l.Ready || l.Host == null) continue; bool home = i == 0; string want = f.Grid.Wide[i]; if (l.What == "") continue; var (tx, ty, tw, th) = MatchGrid.ManAt(w, h, home);
            float was = l.On; l.On = Math.Clamp(l.On + (want != "" ? step : -step), 0, 1); if (l.Seen && l.On == was && l.Sized) continue; l.Sized = true;      // the bar made low or high gives it another height while it stands open
            if (l.On <= 0 && want == "") { l.Show(false); l.What = ""; l.Ready = false; continue; }
            var (sx, sy, sw, sh) = MatchGrid.Place((home ? "h" : "a") + l.What, w, h); float e = MatchGrid.Eased(l.On); float At(float a, float b) => (a + (b - a) * e) * p.K; float x = At(sx, tx), y = At(sy, ty); var s = l.Host.style;
            // on whole dots all the way, or the name in it goes up and down by a dot as it opens (owner 1 Jan 2027, of 0.56.0: "The name still moves slightly upwards when graphs are opened.")
            float dots = PageShot.Dots(p.Host), hx = PageScale.Dot(p.X + x, dots), hy = PageScale.Dot(p.Y + y, dots); s.left = hx; s.top = hy; s.width = At(sw, tw); s.height = At(sh, th);
            var o = l.View.Root.style; o.left = p.X - hx; o.top = p.Y - hy;      // the match page's own corner
            s.opacity = Math.Min(1, l.On * 2.5f); l.Show(true);
        }
        // the live match and the match stats, each by itself: one goes back while the other comes
        float to = f.Grid.Large ? 1 : 0, full = f.Grid.Stats ? 1 : 0; bool live = f.Grid.On != to, stats = f.Grid.Full != full; if (!live && !stats) { g.Growing = false; return; } g.Growing = true; if (g.Again || p.View.Busy) return;      // first the page as it is about to be, with the panels under it on it
        if (live) f.Grid.On = Math.Clamp(f.Grid.On + (to > 0 ? step : -step), 0, 1); if (stats) f.Grid.Full = Math.Clamp(f.Grid.Full + (full > 0 ? step : -step), 0, 1); Dims(p, f.Grid); if (live) Lay(p); if (stats) Pitched(p);
        foreach (string k in live ? stats ? _both : _lives : _stats) p.View.Renew(MatchGrid.Part(f, k, w, h).Zoom(p.K));
        if (f.Grid.On == to && f.Grid.Full == full) { g.Growing = false; foreach (string k in MatchGrid.Beneath) g.New.Add(k); g.Due.Clear(); }
    }
    private static readonly string[] _lives = { "ground", "live" }, _stats = { "full" }, _both = { "ground", "live", "full" };
    // How much can be seen of what lies under the one that grows; the match stats come on as they begin to
    private static void Dims(Page p, GridState s) { foreach (string k in MatchGrid.Under) p.View.Dim(k, MatchGrid.UnderAt(s.On)); p.View.Dim("full", Math.Min(1, s.Full * 4)); if (p.Grid?.Live is { Dims: true } l) Under(p, l.On); }
    internal static bool Growing => _p?.Grid is { } g && (g.Growing || g.Wide[0].Ready && g.Wide[0].On is > 0 and < 1 || g.Wide[1].Ready && g.Wide[1].On is > 0 and < 1);
    private static void Wider(GridHost g, int i) { g.Wide[i].New = true; g.Wide[i].At = 0; }

    // The heat map of a pitch that is opened large, for whom and in the phase that is chosen: drawn off the game's thread, kept while a newer one is on its way
    private static readonly HashSet<(Match, int, int, int, uint)> _drawing = new();
    private static void Maps(Match m)
    {
        var s = m.Stage.F.Grid; for (int i = 0; i < 2; i++)
        {
            if (s.Wide[i] != "heat") continue; bool home = i == 0; int who = MatchWide.Who(m.Stage.F, home), phase = s.Phase[i], at = i; var heat = m.F.Of(home).Heat; var p = heat.Phases[phase]; if (p.Round == 0) continue;
            uint ink = MatchNowPlan.Mark(m.F, home); var key = (who, phase); if (heat.Big.TryGetValue(key, out var was) && was.Round == p.Round && was.Ink == ink) continue; var job = (m, i, who, phase, ink); if (!_drawing.Add(job)) continue;
            var lying = MatchWide.Lying(heat, who, phase); int round = p.Round; string name = $"wide{i}-{who}-{phase}-{round}-{ink:X6}"; WideMap made = null;
            m.Work.Add((System.Threading.Tasks.Task.Run(() => { try { made = MatchWide.Drawn(lying, ink, round, name); } catch { made = new WideMap { Round = round, Ink = ink }; } return made.Pic ?? _none; }), _ =>
            {
                _drawing.Remove(job); if (heat.Big.Count >= 8 && !heat.Big.ContainsKey(key)) heat.Big.Clear(); heat.Big[key] = made; m.Mark("pitch"); if (_p?.Grid is { } g) Wider(g, at);
            }));
        }
    }
    private static readonly Dots _none = new();
    // Whether the grid's pages have a place on this screen: the page is on the grid, and the screen is wide enough. Else all is as before it
    private static bool Broad(Page p) => GridOn && !p.Flat && Broad(p, p.Root.worldBound);
    private static bool Broad(Page p, Rect all) { float high = High(p), k = MatchTool.Grown(high); return MatchGrid.Broad(all.width / k, high / k); }
    private static void Redraw(Page p) { if (p.Grid is not { } g) return; g.Again = g.Strip.New = g.Left.New = g.Right.New = g.Wide[0].New = g.Wide[1].New = true; g.Strip.At = g.Left.At = g.Right.At = g.Wide[0].At = g.Wide[1].At = 0; }

    private static Layer Made(Page p, Layer l, string name, Action<string> pressed, VisualElement before)
    {
        if (l.Host == null)
        {
            BlackBox.Made(Part); var e = l.Host = new VisualElement { name = name, pickingMode = PickingMode.Position }; var s = e.style; s.position = Position.Absolute; s.overflow = Overflow.Hidden; s.display = DisplayStyle.None; ClubStage.Dress(e);
            l.View = new ClubView(name + "-view", Part, pressed); e.Add(l.View.Root); l.Seen = false; l.X = l.W = float.NaN;
        }
        if (l.Host.hierarchy.parent?.Pointer != p.Root.Pointer) { if (before != null) l.Host.PlaceBehindIn(p.Root, before); else p.Root.hierarchy.Add(l.Host); }
        return l;
    }
    private static void PlaceBehindIn(this VisualElement e, VisualElement root, VisualElement before) { for (int i = 0; i < root.hierarchy.childCount; i++) if (before != null && root.hierarchy[i].Pointer == before.Pointer) { root.hierarchy.Insert(i, e); return; } root.hierarchy.Add(e); }

    // ---- your squad and your bench, over FM's squad bar ----------------------------------------------------------------------------------------------------------------

    private static void Strip(Page p, Match m, Foot f, float now)
    {
        if (!Broad(p)) { if (p.Grid is { } was) { Aside(was, false); if (was.Button != null || was.Drop != null) Figures(was, null, now); foreach (var q in new[] { was.Strip, was.Left, was.Right, was.Pages, was.Wide[0], was.Wide[1], was.Live }) q.Show(false); } return; } p.Grid ??= new GridHost(); var g = p.Grid; Drain(p, m); string open = p.Card?.Open ?? ""; if (open != g.Open) { g.Open = m.Stage.F.Grid.Open = open; Redraw(p); }
        var l = g.Strip; var bar = f.Squad; var us = m.F.Of(m.F.OursHome); bool there = bar?.panel != null && !Covered && bar.areAncestorsAndSelfDisplayed && us.Men.Count >= 7;
        float k = MatchTool.Grown(High(p)); var at = there ? bar.worldBound : default; var all = p.Root.worldBound; float w = all.width / k, h = at.height / k; there &= h is > 26 and < 140;
        if (!there) { Aside(g, Covered); l.Show(false); return; }
        if (MatchGrid.NeedW(w) is var need && w < need) { k *= w / need; w = need; h = at.height / k; }
        if (l.Host == null)
        {
            Made(p, l, "olr-match-strip", what => { if (_p == p && _m is { } q && !Chosen(p, q, what) && what.StartsWith("man:", StringComparison.Ordinal)) Open(p, what); }, null);
            // the right button: FM's own menu of him, as on FM's bar
            Action<PointerDownEvent> right = e => { try { if (e.button == 1 && _p == p && l.Page != null && Hit(l.Page, l.Host.WorldToLocal(e.position)) is { } id && _m?.F.Man(id[4..]) is { } man) { e.StopPropagation(); Tell(p, man.No, -1, "his menu"); } } catch (Exception x) { Note("the strip: " + Hover.FirstLine(x.Message)); } };
            var d = DelegateSupport.ConvertDelegate<EventCallback<PointerDownEvent>>(right); g.Kept.Add(right); g.Kept.Add(d); l.Host.RegisterCallback(d, TrickleDown.TrickleDown);
        }
        // over FM's foot, under the card and the button that skips a replay
        if (l.Host.hierarchy.parent?.Pointer != p.Root.Pointer) l.Host.PlaceBehindIn(p.Root, null);
        foreach (var over in new[] { p.Card?.Host, p.Foot?.Host }) if (over?.hierarchy.parent?.Pointer == p.Root.Pointer && p.Root.hierarchy.IndexOf(over) < p.Root.hierarchy.IndexOf(l.Host)) { p.Root.hierarchy.Remove(l.Host); l.Host.PlaceBehindIn(p.Root, over); }
        bool moved = l.Place(0, at.y - all.y, all.width, at.height, k);
        // a reaction that is new is said in words for a while
        foreach (var q in us.Men) { if (q.Stirs != 0) { q.Stirs = 0; q.StirTill = now + 6; l.New = true; } else if (q.Stirred && now > q.StirTill) { q.StirTill = 0; l.New = true; } }
        if (l.New && now >= l.At) { l.New = false; l.At = now + 1f; l.Page = MatchGrid.Strip(m.Stage.F, w, h).Zoom(k); l.View.Show(l.Page); }
        bool done = l.View.Pump(3); if (!done) return;
        if (!g.Told) { g.Told = true; Note($"your squad and bench over FM's bar: {w:0} x {h:0} at {at.y - all.y:0} ({us.Men.Count} and {us.Rest.Count}, {m.F.Subs} of {m.F.SubsOf} changes and {m.F.Stops} of {m.F.StopsOf} stoppages left; sharpness on the bench {string.Join(" ", us.Rest.ConvertAll(q => q.Sharp.ToString("0")))})"); }
        l.Show(true); Aside(g, true, bar);
    }
    // FM's bar out of sight: under ours, and while Tactics, Set Pieces, Penalties or Opposition Instructions are up, where it shone through at the foot. Its menus open out
    // of it, and to 0.35 it came back while one was open, through ours (owner 25 Dec 2026, 85: "this seems to cause a bug with Fm's own menu"): now only the menu does
    private static void Aside(GridHost g, bool away, VisualElement bar = null)
    {
        if (away && _tell is { Type: not 0, Quiet: false, Menu: not null }) _menuAt = _tell.Menu; if (_menuAt != null && (_menuAt.panel == null || !_menuAt.IsOpen && _tell?.Menu != _menuAt)) _menuAt = null;
        if (g.Bar != null && (g.Bar.panel == null || bar != null && g.Bar.Pointer != bar.Pointer)) { if (g.Bar.panel != null) Hide(g, 0); g.Away = 0; g.Bar = null; }
        if (bar != null) g.Bar = bar; if (g.Bar == null) return;
        // a menu that hangs in the bar is lost with it by its opacity: then the bar is hidden another way, which what is in it can be excepted from
        bool within = false; if (away && _menuAt is { IsOpen: true } menu) Popups(menu, at => { for (var e = at; e != null; e = e.hierarchy.parent) if (e.Pointer == g.Bar.Pointer) { within = true; if (g.Lit.All(q => q.Pointer != at.Pointer)) { g.Lit.Add(at); at.style.visibility = Visibility.Visible; } return; } });
        if (!within && g.Lit.Count > 0) { foreach (var e in g.Lit) if (e.panel != null) e.style.visibility = StyleKeyword.Null; g.Lit.Clear(); }
        Hide(g, !away ? 0 : within || Covered ? 2 : 1);
    }
    private static void Hide(GridHost g, int how) { if (how == g.Away) return; g.Away = how; g.Bar.style.opacity = how == 1 ? 0f : StyleKeyword.Null; if (how == 2) g.Bar.style.visibility = Visibility.Hidden; else g.Bar.style.visibility = StyleKeyword.Null; }
    private static void Popups(SIDropdown menu, Action<VisualElement> each)
    {
        if (menu.m_floatingElement?.Root is { } at) each(at); if (menu.m_childrenDropdowns is { } kids) for (int i = 0; i < kids.Count; i++) if (kids[i]?.m_floatingElement?.Root is { panel: not null } sub) each(sub);
    }
    private static SIDropdown _menuAt;
    // Whose cell is there: "man:0:9"
    private static string Hit(Bx b, Vector2 at)
    {
        for (int i = (b.Kids?.Count ?? 0) - 1; i >= 0; i--) { var k = b.Kids[i]; if (at.x >= k.X && at.x < k.X + k.W && at.y >= k.Y && at.y < k.Y + k.H) return k.Do?.StartsWith("man:", StringComparison.Ordinal) == true ? k.Do : Hit(k, new Vector2(at.x - k.X, at.y - k.Y)); } return null;
    }
    // ---- on the way to Tactics ------------------------------------------------------------------------------------------------------------------------------------------

    // At the press the tiles and the strip go and our Tactics, kept from the last time, comes on over the stadium: then FM is asked for its page (MatchShape.Early)
    private static float _ahead, _aheadTo, _aheadAt; private static bool _aheadPress; private const float AheadFor = 0.12f;
    private static bool Ahead(Page p)
    {
        if (!p.Shown || p.Host == null || Covered || _pass.On || _m == null || !MatchShape.Ready(_m, p.Root)) return false; p.Card?.Shut(); _aheadTo = 1; _aheadAt = Time.realtimeSinceStartup; return true;
    }
    private static void Aheaded(float dt)
    {
        if (_p is not { Host: not null } p) { _ahead = _aheadTo = 0; _aheadPress = false; return; }
        _ahead = Math.Clamp(_ahead + (_aheadTo > _ahead ? 1 : -1) * Math.Min(dt, 0.034f) / AheadFor, 0, 1); float on = _ahead * _ahead * (3 - 2 * _ahead); MatchShape.Early(p.Root, on); Tiles(p, on);
    }
    private static void Tiles(Page p, float on) { if (!p.Hidden) { if (on > 0) p.Host.style.opacity = 1 - on; else p.Host.style.opacity = StyleKeyword.Null; } if (p.Grid is { } g) foreach (var l in new[] { g.Strip, g.Pages }) if (l.Host != null) { if (on > 0) l.Host.style.opacity = 1 - on; else l.Host.style.opacity = StyleKeyword.Null; } }
    private static void Going(Page p, float now)
    {
        if (_aheadTo == 0 && _ahead == 0) return;
        if (Covered) { _ahead = _aheadTo = 0; _aheadPress = false; Tiles(p, 0); return; }                               // Tactics is there
        if (_aheadPress && _ahead >= 1) { _aheadPress = false; _aheadAt = now; if (Way(p) is { } t) t.SimulateButtonClick(false); else _aheadTo = 0; return; }
        if (_aheadTo > 0 && !MatchShape.Coming && now - _aheadAt > 1f) { _aheadTo = 0; Note("Tactics didn't come after a press on its button: back to the match page"); }
        if (_aheadTo > 0 && MatchShape.Coming && now - _aheadAt > 4f) _aheadTo = 0;
    }

    // FM's own button for it: FM keeps which it is, and moves its page
    private static void Fold(Page p)
    {
        var bar = p.Foot?.Squad; SIButton b = null; void Look(VisualElement e, int deep) { if (b != null || deep > 30 || e.resolvedStyle.display == DisplayStyle.None) return; if (e.name == "SIButton_Collapse" && e.TryCast<SIButton>() is { } q && q.areAncestorsAndSelfDisplayed) { b = q; return; } for (int i = 0; i < e.hierarchy.childCount; i++) Look(e.hierarchy[i], deep + 1); }
        if (bar?.panel != null) Look(bar, 0); if (b == null) { Note("no button of FM's to fold its squad bar"); return; } b.SimulateButtonClick(false); if (p.Grid != null) { p.Grid.Strip.New = true; p.Grid.Strip.At = 0; }
    }

    // ---- FM's bar on top goes on: Set Pieces, Penalties and Opposition, which FM has only once Tactics is open -----------------------------------------------------------

    private static void Pages(Page p, float now)
    {
        if (p.Grid is not { } g || !Broad(p)) return; var l = g.Pages; if (now < l.At && !(l.Seen && g.Tactic is { } its && (its.panel == null || !its.areAncestorsAndSelfDisplayed))) return; l.At = now + 0.1f;      // FM's bar has turned to its four pages: gone in the same frame
        // looked for in the whole screen once, and again only when FM has made its bar anew
        if ((g.Tweaks?.panel == null || g.Tactic?.panel == null) && now >= g.NextLook) { g.NextLook = now + 0.5f; g.Tweaks = p.Root.panel?.visualTree.Q("tweaks-button", (string)null); g.Tactic = p.Root.panel?.visualTree.Q("tactic", (string)null); }
        var last = g.Tweaks?.panel == null ? null : g.Tweaks; var first = g.Tactic is { } b && b.panel != null && b.areAncestorsAndSelfDisplayed && b.enabledInHierarchy ? b : null;
        if (Covered || first == null || last == null || !last.areAncestorsAndSelfDisplayed || !(last.worldBound.width > 1)) { l.Show(false); return; }
        var all = p.Root.worldBound; float k = MatchTool.Grown(High(p)), x = last.worldBound.xMax - all.x + 7 * k, h = first.worldBound.height + 2 * k, y = first.worldBound.y - all.y - k; bool slim = MatchGrid.Slim(all.width / k); float w = (slim ? MatchGrid.PagesSlim : MatchGrid.PagesW) * k;
        if (x + w > all.width / 2 - (slim ? 140 : 170) * k || !(h > 20 * k)) { l.Show(false); return; }      // the score stands there
        if (l.Host == null) { Made(p, l, "olr-match-pages", what => { if (_p == p && _m is { } q) Chosen(p, q, what); }, null); l.Host.pickingMode = PickingMode.Ignore; }
        if (l.Place(x, y, w, h, k) || l.New) { l.New = false; l.View.Show(MatchGrid.Pages(h / k, slim).Zoom(k)); } if (l.View.Pump(3)) l.Show(true);
    }

    // The match's figures stand in our panel at the right: FM's button for them and what it opens lay under it, a second time (0.23.0). grid null: both back
    private static void Figures(GridHost g, VisualElement tree, float now)
    {
        static void Away(VisualElement e, bool drop, bool on)
        {
            if (e?.panel == null) return; var s = e.style; if (drop) { s.translate = on ? new StyleTranslate(new Translate(0, -4000)) : StyleKeyword.Null; return; }
            if (on) { s.maxWidth = 0; s.overflow = Overflow.Hidden; s.marginRight = 0; s.borderLeftWidth = s.borderRightWidth = 0; } else { s.maxWidth = StyleKeyword.Null; s.overflow = StyleKeyword.Null; s.marginRight = StyleKeyword.Null; s.borderLeftWidth = s.borderRightWidth = StyleKeyword.Null; }
        }
        if (tree == null) { try { Away(g.Button, false, false); Away(g.Drop, true, false); } catch { } g.Button = g.Drop = null; return; }
        if (now < g.NextStats || g.Button?.panel != null && g.Drop?.panel != null) return; g.NextStats = now + 0.5f;
        if (g.Button?.panel == null && tree.Q("stats-visible", (string)null) is { } b) Away(g.Button = b, false, true); if (g.Drop?.panel == null && tree.Q((string)null, "olr-stats-drop") is { } d) Away(g.Drop = d, true, true);
    }

    // ---- beside a highlight -----------------------------------------------------------------------------------------------------------------------------------------------

    private static void Beside(Page p, Match m, float now)
    {
        if (p.Grid is not { } g || !Broad(p) || !m.Sides) return; var f = m.Stage.F; bool alone = !p.Shown && !Covered && m.F.Known && MatchMode.Live && NowRule.Beside(p.Tiles?.panel != null, p.Tiles is { panel: not null } t && t.areAncestorsAndSelfDisplayed, m.Clock) && p.Root.areAncestorsAndSelfDisplayed;
        if (!alone) { g.Alone = -1; g.Left.Show(false); g.Right.Show(false); Tipped(p, g, now); return; }
        Figures(g, p.Root.panel?.visualTree, now);
        if (g.Alone < 0) { g.Alone = now; g.Left.New = g.Right.New = true; g.Left.At = g.Right.At = 0; } if (now - g.Alone < 0.15f) return;      // between two of FM's screens there is nothing to stand beside
        if (f.Grid.Left == "set" && !f.Grid.HideLeft) { g.Set ??= new MatchSet(p.Panel, Part); if (g.Set.Tick(now, f, m.Figures is { Rounds: > 0 } ? f.Waits : null)) { g.Left.New = true; g.Left.At = 0; f.Waiting = string.Join(", ", SetRule.Waits(f.Set)); } }
        var all = p.Root.worldBound; float k = MatchTool.Grown(High(p)), y = Head(p, all, k), bar = p.Foot?.Squad?.panel != null ? p.Foot.Squad.worldBound.y - all.y - 44 * k : all.height - 150 * k; float h = p.W > 0 ? Math.Min(p.H, bar - y) : bar - y; k = Math.Min(k, h / MatchGrid.LeastH); if (!(k >= 0.6f)) { g.Left.Show(false); g.Right.Show(false); Tipped(p, g, now); return; }
        foreach (bool left in new[] { true, false })
        {
            var l = left ? g.Left : g.Right; Made(p, l, left ? "olr-match-left" : "olr-match-right", what => { if (_p == p && _m is { } q && !Chosen(p, q, what)) { if (what.StartsWith("man:", StringComparison.Ordinal)) Open(p, what); else Clicked(p, what); } }, p.Foot?.El); l.Host.pickingMode = PickingMode.Ignore;      // under the rail and beside the panel the mouse is FM's
            var (x, sy, w, sh) = MatchGrid.SideAt(f, left, all.width / k, h / k); l.Place(x * k, y + sy * k, w * k, sh * k, k);
            // once in a second and a half, a tile or two a frame: the match itself moves beside it
            if (l.New && now >= l.At) { l.New = false; l.At = now + 1.5f; l.View.Show(MatchGrid.SidePage(f, left, w, sh).Zoom(k)); }
            if (l.View.Pump(l.Seen ? 1.2 : 3)) l.Show(true);
        }
        Tipped(p, g, now);
        if (!g.Sided) { g.Sided = true; Note($"beside a highlight: {(now - g.Alone) * 1000:0} ms after it began, drawn {k:0.000} times as large"); }
    }

    // Preferences > Outlier > Display > Dugout pop-ups: with them off nobody sees or presses what FM opens there. What holds it is kept out of sight, so FM's own times for it
    // go on, and nothing said before comes up late when they are on again. The advice itself is read elsewhere (Dugout) and stays in our panels
    private static VisualElement _word; private static bool _quiet, _quietTold; private static float _nextWord;
    private static void Quieted(Page p, float now)
    {
        bool off = Display.Dugout.Is("off");
        if (_word?.panel == null) { _quiet = false; if (!off || now < _nextWord) return; _nextWord = now + 0.1f; 
            var said = p.Panel.panel.visualTree.Q("SiVisible_HasDugoutEvent", (string)null); if (said == null) return; var over = said.hierarchy.parent; _word = over == null || over.name == "SIVisible_IsNOTInOverview" ? said : over;      // never what else FM has over the play
        }
        if (off == _quiet) return; _quiet = off; _word.style.visibility = off ? Visibility.Hidden : StyleKeyword.Null; _word.style.opacity = off ? 0f : StyleKeyword.Null;
        if (!_quietTold) { _quietTold = true; Note($"the dugout's pop-ups are {(off ? "kept away" : "back")}"); }
    }

    // FM's own word from the dugout, which it opens in the upper left corner during a highlight: moved to the right of what stands there, so that it can be read and
    // pressed whole (0.25.0: under our signs; the owner 24 Dec 22:22: "Fix dugout popups"). It keeps all it can do, its larger form too
    private static void Tipped(Page p, GridHost g, float now)
    {
        if (g.Said?.panel == null) { if (now < g.NextSaid) return; g.NextSaid = now + 0.25f; g.SaidBy = default; g.Said = p.Root.panel?.visualTree.Q("SiVisible_HasDugoutEvent", (string)null); if (g.Said == null) return; }
        if (!g.Said.areAncestorsAndSelfDisplayed) return; var l = g.Left; var by = Vector2.zero;
        if (l.Seen && First(g.Said, e => e.name == "Body", 0) is { } body)
        {
            var at = body.worldBound; var ours = l.Host.worldBound; if (!(at.width > 1) || !(ours.width > 1) || float.IsNaN(at.x + ours.x)) return;
            float x = at.x - g.SaidBy.x, y = at.y - g.SaidBy.y; by = new Vector2(Math.Max(0, ours.xMax + MatchGrid.RailGap * l.K - x), ours.y - y);
        }
        if ((by - g.SaidBy).sqrMagnitude < 1) return; g.SaidBy = by; g.Said.style.translate = by == Vector2.zero ? StyleKeyword.Null : new StyleTranslate(new Translate(by.x, by.y));
        if (!g.SaidTold && by != Vector2.zero) { g.SaidTold = true; Note($"FM's word from the dugout stands {by.x:0} further right and {by.y:0} lower, beside ours"); }
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------------------

    // What is chosen on any of the grid's pages, Tactics among them. True: it was for this
    internal static bool Choose(Match m, string what)
    {
        var s = m.Stage.F.Grid; var q = what.Split(':');
        switch (q[0])
        {
            case "side": return true;
            case "menu": if (q.Length > 1 && q[1] == "stay") return true; s.Menu = q.Length < 2 || q[1] == "" || q[1] == s.Menu ? "" : q[1]; return true;
            case "ins": s.Menu = s.Menu == what ? "" : what; return true;
            case "set" when q.Length == 3 && int.TryParse(q[1], out int side) && int.TryParse(q[2], out int i): s.Menu = ""; if (i >= MatchGrid.Sets.Length) { s.Roles = true; return true; } s.Roles = false; s.Set[side] = i; m.MoreOf = default; m.MoreAt = -100; return true;
            case "live": bool large = q[^1] == "large"; s.Scene = large && s.Drawn; s.Large = large && !s.Scene; if (large) s.Stats = false; return true;
            case "stats": s.Stats = q[^1] == "large"; if (s.Stats) s.Large = s.Scene = false; return true;
            case "map": s.Map = q[^1]; return true;
            // five columns: which pitch stands under a side's formation
            case "second" when q.Length == 3 && MatchGrid.Seconds.Contains(q[2]): s.Menu = ""; s.Second[q[1] == "h" ? 0 : 1] = q[2]; return true;
            // on a pitch opened large: whom it is about, and which phase of play
            case "pick" when q.Length == 3 && int.TryParse(q[2], out int no): s.Pick[q[1] == "h" ? 0 : 1] = no; return true;
            case "phase" when q.Length == 3 && int.TryParse(q[2], out int which): s.Phase[q[1] == "h" ? 0 : 1] = Math.Clamp(which, 0, MatchWide.Phases.Length - 1); return true;
            case "phase": s.Out = q[^1] == "out"; s.Menu = ""; return true;
            // the one that is open is put away by its own sign
            case "tab": { s.Menu = ""; string to = q[^1]; if (MatchGrid.LeftTabs.Contains(to)) { s.HideLeft = !s.HideLeft && s.Left == to; s.Left = to; } else { s.HideRight = !s.HideRight && s.Right == to; s.Right = to; } return true; }
            case "wide" when q.Length == 3: { s.Menu = ""; int at = q[1] == "h" ? 0 : 1; if (s.Wide[at] == "" && q[2] != "") m.WideAt[at] = Time.realtimeSinceStartup; s.Wide[at] = q[2]; return true; }
            // an empty part of it was pressed; not the second press of a double click on the small one
            case "shut" when q.Length == 3: { int at = q[1] == "h" ? 0 : 1; if (Time.realtimeSinceStartup - m.WideAt[at] < 0.45f) return true; s.Menu = ""; s.Wide[at] = ""; return true; }
            case "hide": s.Menu = ""; if (q[^1] == "left") s.HideLeft = !s.HideLeft; else s.HideRight = !s.HideRight; return true;
        }
        return false;
    }
    private static bool Chosen(Page p, Match m, string what)
    {
        if (what.StartsWith("choose:", StringComparison.Ordinal) && what.Split(':') is { Length: 3 } c && int.TryParse(c[1], out int i) && int.TryParse(c[2], out int to)) { m.Stage.F.Grid.Menu = ""; p.Grid?.Set?.Choose(i, to); Redraw(p); return true; }
        switch (what)
        {
            case "strip": Fold(p); return true;
            case "tactics": if (Way(p) == null) Note("no button for Tactics"); else if (Ahead(p)) _aheadPress = true; else Way(p).SimulateButtonClick(false); return true;
            case "undo": if (Waiting(p, "ui-concepts-delete_small") is { } back) { _undoAt = Time.realtimeSinceStartup; back.SimulateButtonClick(false); } else Note("FM has no button to undo here"); return true;
            case "page:SetPieces": case "page:Penalties": case "page:OppositionInstructions": Beyond(what[5..]); return true;
        }
        if (!Choose(m, what)) return false;
        // nothing but the large pitch is about whom it shows
        if (what.Split(':') is { Length: 3 } on && on[0] is "pick" or "phase" && p.Grid is { } at) { Wider(at, on[1] == "h" ? 0 : 1); return true; }
        if (what.StartsWith("stats:", StringComparison.Ordinal)) Pitched(p); Redraw(p); return true;
    }
}
