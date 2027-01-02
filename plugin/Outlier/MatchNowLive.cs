using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI.MatchSimulation;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The large live match on the screen (MatchGridLive.cs draws it, LiveRule.cs makes of it whose ball it is): ball and men are read from what FM's own small pitch is given, and each is moved by itself,
// frame by frame, without anything being laid out or drawn again. Where FM's places can't be read the live match grows as it did before, FM's own pitch made large.
internal static partial class MatchNow
{
    // One thing that moves: only what is another than it was is told to FM
    private sealed class Piece
    {
        public readonly string Key; private VisualElement _e; private float _x = float.NaN, _y, _k, _turn; private bool? _on; public Piece(string key) { Key = key; }
        public void Go(ClubView v, bool on, float x = 0, float y = 0, float k = 1, float turn = 0)
        {
            var e = v.At(Key); if (e == null) return; var s = e.style; if (!ReferenceEquals(e, _e)) { _e = e; _x = float.NaN; _k = 1; _turn = 0; _on = null; }
            if (on != _on) { _on = on; s.display = on ? DisplayStyle.Flex : DisplayStyle.None; } if (!on) return;
            if (!(Math.Abs(x - _x) < 0.05f && Math.Abs(y - _y) < 0.05f)) { (_x, _y) = (x, y); s.translate = new StyleTranslate(new Translate(x, y)); } if (Math.Abs(k - _k) > 0.004f) { _k = k; s.scale = new StyleScale(new UnityEngine.UIElements.Scale(new Vector3(k, k, 1))); }
            if (Math.Abs(turn - _turn) > 1) { _turn = turn; s.rotate = new StyleRotate(new Rotate(new Angle(turn, AngleUnit.Degree))); }
        }
    }
    private sealed class One { public Piece Man, Way, Name, On; public float U = float.NaN, V, Turn; public bool Here; public NowMan Who; }
    private sealed class LiveHost : Layer
    {
        public float On; public bool Dims, Ready, Dead, Is; public FMMatchSimulationWidget Widget; public MatchSimulationData Data; public readonly List<PlayerEntityData> All = new(); public readonly List<LiveMan> Men = new(); public One[] Ones = Array.Empty<One>();
        public LiveMap Map; public string Sig = "", Made = ""; public int[] Up = Array.Empty<int>(); public bool[] Plays = Array.Empty<bool>(); public int Says; public string Last = ""; public float NextFind, NextLook, NextBall, NextFoot, NextNames, LostAt = -1, GoalTill, U = float.NaN, V, High; public int Foot = -1, Move = -1; public List<int> Named = new(); public NowEvent Goal; public readonly HashSet<string> Goals = new();
        public readonly Piece Ball = new("ball"), Shade = new("bs"); public readonly Piece[] Trail = Enumerable.Range(0, MatchGrid.Trail).Select(i => new Piece("t" + i)).ToArray(); public readonly List<(float U, float V, float H)> Been = new(); public float BeenAt;
        // those who are on the pitch now: what is asked of LivePlay
        public readonly List<LiveMan> There = new(); public readonly List<int> Which = new();
    }
    internal static bool Living => _p?.Grid?.Live is { Ready: true, Dead: false };

    // ---- what FM's pitch is given -----------------------------------------------------------------------------------------------------------------------------------------

    private static void Watch(Page p, Match m, LiveHost l, float now, bool all)
    {
        if (l.Widget?.panel == null || p.Pitch?.panel == null)
        {
            l.Widget = null; l.Data = null; l.Is = false; if (now < l.NextFind) return; l.NextFind = now + 0.5f; if (p.Pitch?.panel == null) return; l.Widget = p.Pitch.Q("FMMatchSimulationWidget", (string)null)?.TryCast<FMMatchSimulationWidget>(); l.NextLook = 0; if (l.Widget == null) return;
        }
        if (now >= l.NextLook) { l.NextLook = now + (all || !l.Is ? 0.5f : 2f); Look(m, l); } if (!l.Is || !all && now < l.NextBall) return; l.NextBall = now + 0.1f;
        var at = l.Data.Ball is { } b ? b.Position : default; var (u, v) = l.Map.At(at.x, at.y); if (!all) { (l.U, l.V) = (u, v); m.Live.Ball(now, m.F.Minute, u, v); return; }
        l.High = l.Data.Ball is { } ball ? ball.Height : 0; (l.U, l.V) = (u, v); m.Live.Ball(now, m.F.Minute, u, v); Places(l); m.Live.Men(now, l.There);
    }
    private static void Places(LiveHost l)
    {
        l.There.Clear(); l.Which.Clear(); for (int i = 0; i < l.Men.Count; i++)
        {
            var q = l.All[i].Position; var (u, v) = l.Map.At(q.x, q.y); bool here = i < l.Plays.Length && l.Plays[i] && u is > -0.08f and < 1.08f && v is > -0.1f and < 1.1f; if (i < l.Ones.Length) l.Ones[i].Here = here; l.Men[i] = l.Men[i] with { U = u, V = v }; if (here) { l.There.Add(l.Men[i]); l.Which.Add(i); }
        }
    }
    // Twice a second: who they are, how FM's pitch lies, and whether what is read can be true
    private static void Look(Match m, LiveHost l)
    {
        l.Is = false; var w = l.Widget; l.Data = w.m_data; if (l.Data?.Players is not { } men || l.Data.Ball == null) return; int n = men.Count; if (n is < 14 or > 60) return;
        Vector2 o = w.CalculatePosition(Vector2.zero), a = w.CalculatePosition(new Vector2(1, 0)), b = w.CalculatePosition(new Vector2(0, 1)); l.Map = LiveMap.Of(o.x, o.y, a.x, a.y, b.x, b.y); if (!l.Map.Is) return;
        l.All.Clear(); var said = new List<(int, uint)>(); var ink = new List<uint>(); for (int i = 0; i < n; i++) { var q = men[i]; if (q == null) return; l.All.Add(q); said.Add((q.ShirtNumber, Rgb(q.PrimaryColour))); ink.Add(Rgb(q.TextColour)); }
        HashSet<int> Nos(NowSide s) => s.Men.Concat(s.Rest).Select(q => q.No).ToHashSet(); var sides = LivePlay.Sides(said, Nos(m.F.Home), Nos(m.F.Away)); string sig = string.Join(" ", said.Select((q, i) => $"{q.Item1}{(sides[i] == true ? 'h' : sides[i] == false ? 'a' : '?')}{q.Item2:X6}"));
        if (l.Men.Count != n) { l.Men.Clear(); for (int i = 0; i < n; i++) l.Men.Add(default); } for (int i = 0; i < n; i++) l.Men[i] = l.Men[i] with { Home = sides[i] ?? true, No = said[i].Item1, Back = said[i].Item2, Ink = ink[i], Keeper = false };
        if (sig != l.Sig || l.Ones.Length != n) { l.Sig = sig; l.New = true; l.At = 0; l.Made = ""; l.Ones = Enumerable.Range(0, n).Select(i => new One { Man = new Piece("m" + i), Way = new Piece("w" + i), Name = new Piece("n" + i), On = new Piece("on" + i) }).ToArray(); l.Named.Clear(); }
        for (int i = 0; i < n; i++) { var s = m.F.Of(l.Men[i].Home); int no = l.Men[i].No; l.Ones[i].Who = s.Men.Find(q => q.No == no) ?? s.Rest.Find(q => q.No == no); }
        // those on the bench are given too: a tile is made for who is playing. By the two elevens as we know them, else as FM's own small pitch shows them, else as FM calls them
        bool[] shown = null; var marks = w.m_playerInstances; if (marks != null && marks.Count == n) { shown = new bool[n]; for (int i = 0; i < n; i++) shown[i] = marks[i] is { } e && e.resolvedStyle.display != DisplayStyle.None && e.resolvedStyle.visibility == Visibility.Visible && e.resolvedStyle.opacity > 0.05f; }
        var known = new bool[n]; var first = new bool[n]; for (int i = 0; i < n; i++) { known[i] = l.Ones[i].Who is { } who && m.F.Of(l.Men[i].Home).Men.Contains(who); first[i] = !l.All[i].IsSubstitute; }
        int by; (l.Plays, by) = LivePlay.Playing(sides, known, shown, first);
        Places(l); string made = string.Join(" ", l.Which); if (made != l.Made) { l.Made = made; l.Up = l.Which.ToArray(); l.New = true; l.At = 0; } if (l.There.Count is < 14 or > 24 || sides.Count(q => q != null) < 14 || l.There.Max(q => q.U) - l.There.Min(q => q.U) < 0.04f) { Say("its places make no match"); return; }
        foreach (bool home in new[] { true, false }) { int k = LivePlay.Keeper(l.There, home); if (k < 0) continue; int i = l.Which[k]; l.Men[i] = l.Men[i] with { Keeper = true }; if (home) m.Live.HomeLeft = l.Men[i].U < 0.5f; }
        l.Is = true; Say("read");
        void Say(string what) { if (what + by == l.Last || l.Says++ >= 8) return; l.Last = what + by; var q = l.Data.Ball.Position; var (u, v) = l.Map.At(q.x, q.y); Note($"the live match's men: {what}; {n} given, {(shown == null ? "-" : shown.Count(q => q))} shown by FM ({(shown == null ? 0 : Enumerable.Range(0, n).Count(i => shown[i] != known[i]))} not as in the elevens), {known.Count(q => q)} in the elevens, {first.Count(q => q)} no substitutes, by {by}, {l.There.Count} on the pitch, {sides.Count(s => s == true)} and {sides.Count(s => s == false)} of a side, ball {q.x:0.00} {q.y:0.00} = {u:0.00} {v:0.00}, height {l.Data.Ball.Height:0.00}, FM's corners {o.x:0} {o.y:0}, {a.x:0} {a.y:0}, {b.x:0} {b.y:0}"); }
    }
    private static uint Rgb(Color c) => Seen(new Color(c.r, c.g, c.b, 1)) & 0xFFFFFF;

    // ---- on the screen ------------------------------------------------------------------------------------------------------------------------------------------------------

    // On every beat: what it shows is made, out of sight at first as a side's large pitch is
    private static void Scened(Page p, Match m, float now)
    {
        if (p.Grid is not { } g) return; var l = g.Live; if (l.Dead) return; var s = m.Stage.F.Grid;
        try
        {
            bool here = p.Shown && !Covered && p.Host?.panel != null && p.K > 0; if (!here || !l.Ready) Watch(p, m, l, now, here && (s.Scene || l.On > 0)); s.Drawn = l.Is;
            // a highlight or another page over it: it is there again with the page, as large as it was
            if (!here) { l.Show(false); l.Ready = false; if (!s.Scene && l.On > 0) { l.On = 0; Under(p, 0); } return; } if (!s.Scene && l.On <= 0) { l.Show(false); return; }
            // FM's pitch is gone for longer: as it was before
            if (l.Is) l.LostAt = -1; else if (l.LostAt < 0) l.LostAt = now; else if (now - l.LostAt > 3 && s.Scene) { Note("the live match's men are gone: FM's own pitch is made large"); s.Scene = false; s.Large = true; return; }
            float w = p.W / p.K, h = p.H / p.K; var (x, y, sw, sh) = MatchGrid.SceneAt(w, h);
            if (l.Host == null) { Made(p, l, "olr-match-live", what => { if (_p == p && _m != null) Clicked(p, what); }, g.Wide[0].Host ?? g.Wide[1].Host ?? p.Card?.Host); var c = l.Host.style; c.borderTopLeftRadius = c.borderTopRightRadius = c.borderBottomLeftRadius = c.borderBottomRightRadius = 6; }
            if (x * p.K != l.X || y * p.K != l.Y || sw * p.K != l.W || sh * p.K != l.H || l.K != p.K) { (l.X, l.Y, l.W, l.H, l.K) = (x * p.K, y * p.K, sw * p.K, sh * p.K, p.K); l.View.Zoom = p.K; l.New = true; l.At = 0; var r = l.View.Root.style; r.right = r.bottom = StyleKeyword.Auto; r.width = l.W; r.height = l.H; if (l.On >= 1) Stands(p, l, 1, w, h); }
            if (l.Men.Count == 0) return; if (Fallen(m, l, now)) { l.New = true; l.At = 0; }
            if (l.New && now >= l.At) { l.New = false; l.At = now + 1; l.View.Show(Scene(m, l, w, h).Zoom(p.K)); l.Move = l.Foot = m.Live.Version; l.NextFoot = now + 0.4f; }
            else { if (l.Move != m.Live.Version) { l.Move = m.Live.Version; l.View.Renew(MatchGrid.MoveTile(w, h, m.Live).Zoom(p.K)); } if (now >= l.NextFoot) { l.NextFoot = now + (l.Foot == m.Live.Version ? 1 : 0.4f); l.Foot = m.Live.Version; l.View.Renew(Foots(m, l, w, h).Zoom(p.K)); } }
            bool done = l.View.Pump(l.Seen ? 2 : 6); if (!l.Seen && done) { if (!l.Ready) Move(p, m, l, 1); l.Ready = true; }
        }
        catch (Exception e) { Broke(p, l, s, e); }
    }
    private static void Broke(Page p, LiveHost l, GridState s, Exception e) { l.Dead = true; l.End(); l.Seen = false; l.On = 0; l.Is = false; if (s.Scene) { s.Scene = false; s.Large = true; } s.Drawn = false; Under(p, 0); Note($"the large live match is off for this page: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
    private static Bx Scene(Match m, LiveHost l, float w, float h)
    {
        var f = m.Stage.F; var page = MatchGrid.Scene(f, w, h); page.Add(MatchGrid.MoveTile(w, h, m.Live)); foreach (int i in l.Up) page.Add(MatchGrid.WayTile(i, l.Men[i])); foreach (int i in l.Up) page.Add(MatchGrid.ManTile(i, l.Men[i]));
        for (int i = MatchGrid.Trail - 1; i >= 0; i--) page.Add(MatchGrid.TrailTile(i)); foreach (int i in l.Up) page.Add(MatchGrid.NameTile(i, l.Ones[i].Who)); foreach (int i in l.Up) page.Add(MatchGrid.OnTile(i, l.Men[i], l.Ones[i].Who));
        page.Add(MatchGrid.BallShade()); page.Add(MatchGrid.BallTile()); page.Add(Foots(m, l, w, h)); if (l.Goal is { } e) { var t = MatchGrid.GoalTile(f, w, h, e, Scorer(m.F, e)); t.Fade = true; page.Add(t); } return page;
    }
    private static Bx Foots(Match m, LiveHost l, float w, float h) { var man = l.Goal is { } e ? Scorer(m.F, e) : null; if (man == null) { int i = l.Men.FindIndex(q => q.Key == m.Live.Key); man = i < 0 ? null : l.Ones[i].Who; } return MatchGrid.FootTile(m.Stage.F, w, h, m.Live, man, l.Goal); }
    private static NowMan Scorer(NowFacts f, NowEvent e) { NowMan In(NowSide s) => s.Men.Find(q => q.Says == e.Who || q.P.Name == e.Who) ?? s.Rest.Find(q => q.Says == e.Who || q.P.Name == e.Who); bool own = e.Kind == NowKind.Own; return In(f.Of(e.Home != own)) ?? In(f.Of(e.Home == own)); }
    // A goal is shown once, for a while from when it can be seen: one that fell in a highlight, as the page is back. True: it came or went
    private static bool Fallen(Match m, LiveHost l, float now)
    {
        if (l.Goal != null) { if (now < l.GoalTill) return false; l.Goal = null; return true; } if (l.On < 1) return false; NowEvent one = null;
        foreach (var e in m.F.Events) if (e.Kind is NowKind.Goal or NowKind.Own or NowKind.Pen && e.Who != "" && l.Goals.Add($"{e.Kind} {e.Home} {e.Minute} {e.Who}") && m.F.Minute - e.Minute is >= -1 and <= 2) one = e; if (one == null) return false; l.Goal = one; l.GoalTill = now + 7; return true;
    }

    // In every frame while it is there: it opens or closes, and everybody is put where he is
    internal static void Lived(float dt)
    {
        if (_p is not { Grid: { Live: { Dead: false } l } g, Shown: true } p || _m is not { } m || Covered || p.Host?.panel == null || !(p.K > 0) || l.Host == null || !l.Ready) return; var s = m.Stage.F.Grid; float now = Time.realtimeSinceStartup;
        try
        {
            float to = s.Scene ? 1 : 0; if (l.On != to) { float w = p.W / p.K, h = p.H / p.K; l.On = Math.Clamp(l.On + (to > 0 ? 1 : -1) * Math.Min(dt, 0.034f) / Grow, 0, 1); Under(p, l.On); if (l.On <= 0) { l.Show(false); l.Ready = false; return; } Stands(p, l, l.On, w, h); }
            Watch(p, m, l, now, true); Move(p, m, l, dt); l.Show(true);
        }
        catch (Exception e) { Broke(p, l, s, e); }
    }
    private static void Under(Page p, float on) { if (p.View == null) return; if (on <= 0 && p.Grid is { } g) { if (!g.Live.Dims) return; g.Live.Dims = false; } else p.Grid.Live.Dims = true; float a = MatchGrid.UnderAt(on); foreach (string k in MatchGrid.UnderLive) p.View.Dim(k, a); if (on <= 0 && _m != null) Dims(p, _m.Stage.F.Grid); }
    private static void Stands(Page p, LiveHost l, float on, float w, float h)
    {
        var (sx, sy, sw, sh) = MatchGrid.Place("live", w, h); var (tx, ty, tw, th) = MatchGrid.SceneAt(w, h); float e = MatchGrid.Eased(on); float At(float a, float b) => (a + (b - a) * e) * p.K; float dots = PageShot.Dots(p.Host), hx = PageScale.Dot(p.X + At(sx, tx), dots), hy = PageScale.Dot(p.Y + At(sy, ty), dots); var s = l.Host.style; s.left = hx; s.top = hy; s.width = At(sw, tw); s.height = At(sh, th); s.opacity = Math.Min(1, on * 2.5f);
        var o = l.View.Root.style; o.left = PageScale.Dot(p.X + tx * p.K, dots) - hx; o.top = PageScale.Dot(p.Y + ty * p.K, dots) - hy;
    }
    private static void Move(Page p, Match m, LiveHost l, float dt)
    {
        if (l.Ones.Length != l.Men.Count) return; float now = Time.realtimeSinceStartup; var (s, top) = MatchGrid.Standing(p.W / p.K, p.H / p.K); var v = l.View; float soft = 1 - MathF.Exp(-Math.Min(dt, 0.2f) * 16); (float X, float Y) At(float a, float b, float lift = 0) { var (x, y) = s.At(a, b); return ((x + 1) * p.K, (y + top + 1 - lift) * p.K); }
        int on = -1; for (int i = 0; i < l.Men.Count && on < 0; i++) if (l.Ones[i].Here && l.Men[i].Key == m.Live.Key && m.Live.On) on = i;
        if (now >= l.NextNames) { l.NextNames = now + 0.3f; int there = l.Which.IndexOf(on); l.Named = MatchGrid.Named(s, l.There, l.Which.ConvertAll(i => l.Ones[i].Who), l.U, l.V, there).ConvertAll(i => l.Which[i]); }
        for (int i = 0; i < l.Ones.Length; i++)
        {
            var o = l.Ones[i]; if (!o.Here) { o.U = float.NaN; o.Man.Go(v, false); o.Way.Go(v, false); o.Name.Go(v, false); o.On.Go(v, false); continue; } var q = l.Men[i]; float du = q.U - o.U, dv = q.V - o.V;
            // a cut, or the match run on: he is there at once
            if (float.IsNaN(o.U) || Math.Abs(du) + Math.Abs(dv) > 0.12f) (o.U, o.V) = (q.U, q.V); else { o.U += du * soft; o.V += dv * soft; if (Math.Abs(du) * LivePlay.Long + Math.Abs(dv) * LivePlay.Broad > 0.25f) { float want = MathF.Atan2(dv * LivePlay.Broad, du * LivePlay.Long) * 57.2958f, by = MathF.IEEERemainder(want - o.Turn, 360); o.Turn += by * soft * 0.5f; } }
            var (x, y) = At(o.U, o.V); float k = MatchGrid.Stand.K(o.V); bool his = i == on; o.Man.Go(v, !his, x, y, k); o.Way.Go(v, !his, x, y - MatchGrid.Dot * 0.42f * k * p.K, k, o.Turn); o.On.Go(v, his, x, y, k); o.Name.Go(v, !his && l.Named.Contains(i), x, y, k);
        }
        if (float.IsNaN(l.U)) { l.Ball.Go(v, false); l.Shade.Go(v, false); foreach (var t in l.Trail) t.Go(v, false); return; }
        float high = Math.Clamp(l.High, 0, 12) * 5, bk = MatchGrid.Stand.K(l.V); var (bx, by2) = At(l.U, l.V); l.Shade.Go(v, true, bx, by2, bk); var (ax, ay) = At(l.U, l.V, 5 + high); l.Ball.Go(v, true, ax, ay, bk);
        // where it was a moment ago, a dot every thirtieth of a second
        if (l.Been.Count > 0 && LivePlay.Metres(l.Been[0].U, l.Been[0].V, l.U, l.V) > 12) l.Been.Clear(); if (now - l.BeenAt >= 1 / 30f) { l.BeenAt = now; l.Been.Insert(0, (l.U, l.V, high)); if (l.Been.Count > l.Trail.Length + 1) l.Been.RemoveAt(l.Been.Count - 1); }
        for (int i = 0; i < l.Trail.Length; i++) { bool there = i + 1 < l.Been.Count; if (!there) { l.Trail[i].Go(v, false); continue; } var b = l.Been[i + 1]; var (tx, ty) = At(b.U, b.V, 5 + b.H); l.Trail[i].Go(v, true, tx, ty); }
    }
}
