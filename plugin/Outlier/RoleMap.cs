using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using FM.UI.Bodymovin;
using Il2CppInterop.Runtime;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.RolePathRule;
using Position = UnityEngine.UIElements.Position;

namespace Outlier;

// What a role does, on the roles pop-up (Nathan 23 Dec 14:32: "change the role map for our own animation, something between the two" - FM's
// pitch full of moving men and a still arrow; 14:42 "Build it as shown"). The movement is FM's own for that role, read from the picture FM
// loads for it; drawn is the one player: where the role takes him, as a soft patch, a thin line and an arrow that stay, and his run along it,
// with the team mates and the ball small behind him. On the side of the pitch he plays on. Opponents are left out.
// The still part is drawn once a role. What moves are elements that are only shifted, every frame, and the line behind the player, drawn
// again only when it has grown by a few units (his disc covers the rest). A role's picture is read once a session, a little a frame.
// Nothing runs when the pop-up is closed. FM's pitch stays under it, unseen and stopped (tactics.py, role_details). Which picture is a
// role's: RoleNames.cs, for FM keeps the last one when it finds none (Nathan 23 Dec 17:12, Second Striker).
internal static class RoleMap
{
    private const float Man = 6.8f, Ball = 6.2f, Me = 20f, Grown = 4f, Longest = 0.05f;
    private const double Budget = 1.0, Unseen = 2.0;       // milliseconds a frame for reading pictures, both pitches together; while the card is still out of sight

    // what a role does, as FM's picture has it: shares of the pitch, on the side FM drew it
    private sealed class Run
    {
        public string Name;
        public (float X, float Y)[] My, Ball; public readonly List<(float X, float Y)[]> Men = new();
        public float Seconds; public bool Keeper;          // the last of the men is the goalkeeper
        // as read; the ways are worked out from it beside the game, once (Whole)
        public List<Leg> MyLegs, BallLegs, KeeperLegs; public readonly List<List<Leg>> MenLegs = new(); public int Steps; public float End, Wide, High; private bool _whole;
        public bool Empty => MyLegs == null && KeeperLegs == null;
        public int Mates => MenLegs.Count + (MyLegs != null && KeeperLegs != null ? 1 : 0);

        public void Whole()
        {
            lock (MenLegs)
            {
                if (_whole) return; Men.Clear();
                (float X, float Y)[] Of(List<Leg> l) => l == null ? null : Way(l, End, Steps, Wide, High);
                foreach (var l in MenLegs) Men.Add(Of(l));
                My = Of(MyLegs ?? KeeperLegs); Ball = Of(BallLegs);                       // a goalkeeper's own in possession is only "Keeper"
                if (MyLegs != null && KeeperLegs != null) { Men.Add(Of(KeeperLegs)); Keeper = true; }
                _whole = true;
            }
        }
    }

    private sealed class Map
    {
        public VisualElement Host, Box, Room, Still, Trail, Disc, BallAt; public Texture2D Patch;
        public FMBodymovinWidget Fm;
        public bool With, Placed, Turn;
        public int Side; public bool Middle;               // Middle: he plays in the middle for certain; Side 0 alone may be "not known"
        public TypedValue Spot; public int Mask; public int[] Eleven; public bool Asked11;      // his position and the whole eleven's, as FM has them in this phase
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
        public readonly List<VisualElement> Mates = new();
        public readonly List<object> Keep = new();
        // whose picture
        public double Role = double.NaN; public TextElement Label; public string Title = "", Name, Asked, Loaded, Before; public bool Settled, Helped; public float Changed;
        public Reading At;                                 // being read
        public Run Next; public Task<Laid> Job;            // the one chosen, and its picture being worked out beside the game
        public Run Now;                                    // drawn; null: an empty pitch
        // as drawn, in units, from the pitch's top left
        public float W, H; public (float X, float Y)[] My, BallWay; public readonly List<(float X, float Y)[]> Men = new();
        public (float X, float Y)[] Way; public float? Points;
        public readonly Dictionary<IntPtr, (float X, float Y)> Stands = new();
        public float Clock, Share = -1, Show = -1; public (float X, float Y) End;
    }

    // a run in this formation, as drawn: in units, from the pitch's top left. Dots: the room he covers
    private sealed class Laid
    {
        public Run Of; public (float X, float Y)[] My, Ball, Way; public List<(float X, float Y)[]> Men; public byte[] Dots; public int Wide, High; public string Said;
    }

    private static readonly List<Map> Maps = new();
    private static readonly Dictionary<string, Run> Known = new();       // every role's once read, for the session
    private static VisualElement _card; private static ClubAsk _shape;
    private static float _from, _look, _last, _side;
    private static int _errors, _lines;
    private static bool _told;

    // from Fade, each time FM shows the card
    public static void Opened(VisualElement card)
    {
        if (_errors > 5 || !Settings.On("RoleAnimation") || _card != null && _card.Pointer == card.Pointer) return;
        Drop(); _told = false; _card = card; _from = _last = Time.realtimeSinceStartup; _look = _side = 0;
    }

    // drawn, or not coming soon: the card may be shown
    public static bool Ready() => _card == null || Maps.Count > 1 && Maps.All(m => m.Now != null && m.Job == null && !m.Turn && m.Placed && (m.Eleven != null || !m.Asked11)) || Time.realtimeSinceStartup - _from > 0.3f;

    public static void NewSave() => Drop();

    private static void Drop()
    {
        foreach (var m in Maps)
        {
            try { m.Box?.RemoveFromHierarchy(); m.Fm.style.visibility = StyleKeyword.Null; if (m.Box != null && !m.Fm.m_isPlayerEnabled && m.Fm.panel != null) { m.Fm.m_isPlayerEnabled = true; m.Fm.PlayerLoop(); } } catch { }
            try { if (m.Patch != null) UnityEngine.Object.Destroy(m.Patch); } catch { }
            m.Patch = null; Fm.Release(m.Handles); m.Keep.Clear();
        }
        Maps.Clear(); _card = null; _shape?.End(); _shape = null;
    }

    public static void Tick(float now)
    {
        if (_card == null) return;
        try
        {
            if (_card.panel == null) { if (now - _from > 1f) Drop(); return; }
            float step = Mathf.Min(now - _last, Longest); _last = now;                 // after a long frame of FM's the men go on from where they were
            bool look = now >= _look; if (look) { _look = now + 0.1f; Look(now); }
            _shape?.Pump(System.Diagnostics.Stopwatch.GetTimestamp() + System.Diagnostics.Stopwatch.Frequency / 1000);
            // one part of the work a frame: in 0.21.0 both pictures were read in one, 8.4 ms at the first opening
            long read = Stamp() + (long)((Time.realtimeSinceStartup - _from < 0.3f ? Unseen : Budget) / 1000 * System.Diagnostics.Stopwatch.Frequency); bool put = false;
            foreach (var m in Maps)
            {
                if (m.Box == null) { long a = Stamp(); if (!Build(m)) continue; m.Changed = now; Took(0, a); break; }
                Which(m, now, look);
                if (m.At != null && Stamp() < read) { long a = Stamp(); Read(m, read); Took(1, a); }
                if (m.Turn && m.Next != null) Lay(m);
                if (!put && m.Job is { IsCompleted: true } job) { put = true; long a = Stamp(); m.Job = null; if (job.IsFaulted) { if (_errors++ < 4) Out.Line("rolemap: " + Settings.FirstLine(job.Exception.InnerException?.Message)); } else Put(m, job.Result); Took(2, a); }
                if (m.Now == null) continue;
                m.Clock += step; Move(m);
            }
            if (!_timed && Maps.Count > 1 && Maps.All(m => m.Now != null && m.Job == null && !m.Turn))
            {
                _timed = true;
                Out.Line($"rolemap: first opening, the longest at once: building {Most[0]:0.0} ms, reading {Most[1]:0.0}, onto the pitch {Most[2]:0.0}; shown after {(now - _from) * 1000f:0} ms");
            }
        }
        catch (Exception e) { if (_errors++ < 4) Out.Line("rolemap: " + Settings.FirstLine(e.Message)); Drop(); }
    }

    internal static bool Runs { get { if (_card != null) foreach (var m in Maps) if (m.Now != null) return true; return false; } }
    // The men on their runs, in a frame between two beats
    internal static void Between(float now)
    {
        try
        {
            if (_card.panel == null) return;
            float step = Mathf.Min(now - _last, Longest); _last = now;
            foreach (var m in Maps) if (m.Box != null && m.Now != null) { m.Clock += step; Move(m); }
        }
        catch (Exception e) { if (_errors++ < 4) Out.Line("rolemap: " + Settings.FirstLine(e.Message)); Drop(); }
    }

    private static readonly double[] Most = new double[3]; private static bool _timed;
    private static long Stamp() => System.Diagnostics.Stopwatch.GetTimestamp();
    private static void Took(int part, long from) { double ms = (Stamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; if (ms > Most[part]) Most[part] = ms; }

    private static void Look(float now)
    {
        if (Maps.Count < 2 && now - _from < 5f) Find(_card, false);
        else if (Maps.Count < 2 && !_told) { _told = true; if (_lines++ < 60) Out.Line($"rolemap: {Maps.Count} of 2 pitches found on the roles in 5 s"); }
        if (now < _side && Maps.All(m => m.Placed)) return;
        _side = now + 0.25f;
        foreach (var m in Maps) Where(m);
    }

    private static void Find(VisualElement e, bool without)
    {
        for (int i = 0, n = e.hierarchy.childCount; i < n; i++)
        {
            var k = e.hierarchy[i];
            string name = k.name ?? "";
            if (name == "OlrRoleMap")
            {
                if (Maps.Any(m => m.Host.Pointer == k.Pointer)) continue;
                var w = k.Q("widget", (string)null)?.TryCast<FMBodymovinWidget>();
                if (w != null) Maps.Add(new Map { Host = k, Fm = w, With = !without });
                continue;
            }
            if (name is "OlrRoleList" or "OlrPlayerHead") continue;
            Find(k, without || k.ClassListContains("olr-out"));
        }
    }

    // which side of the pitch: the place in the formation, which FM's list in the bar changes in place
    private static void Where(Map m)
    {
        if (!m.Asked11) Formation(m);
        var spot = Fm.Rewrap(Fm.Context(m.Host, "position", out _, true, _card.hierarchy.parent));
        if (spot == null) return;
        bool same; try { same = m.Spot != null && (m.Spot.Pointer == spot.Pointer || m.Spot.Equals(spot)); } catch { same = false; }
        if (same) return;
        Fm.Release(m.Handles); m.Spot = spot;
        m.Handles.Add(Fm.Request(spot, "Position", v =>
        {
            double n = ClubAsk.Number(v); int mask = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n;
            int side = Spots.Line(mask).Side; m.Mask = mask;
            m.Side = side != 0 ? side : (mask & Spots.LeftOf) != 0 ? -1 : (mask & Spots.RightOf) != 0 ? 1 : 0;
            m.Middle = m.Side == 0 && Spots.Line(mask).Row >= 0;
            m.Placed = true; m.Turn = true;
        }));
    }

    // The formation shown, for this phase: FM's list for the Combined pitch has both positions of each of the eleven
    private static void Formation(Map m)
    {
        var tactic = Fm.Rewrap(Fm.Context(m.Host, "tactic", out _, true, _card.hierarchy.parent));
        if (tactic == null) return;
        m.Asked11 = true; _shape ??= new ClubAsk("rolemap") { Stays = true };
        _shape.List(tactic, "TacticalPositionsCombined", rows =>
        {
            var come = new int[rows.Count];
            for (int i = 0; i < come.Length; i++)
            {
                int k = i;
                _shape?.Ask(rows[i], m.With ? "IPPosition" : "OOPPosition", v =>
                {
                    double n = ClubAsk.Number(v); int was = come[k]; come[k] = double.IsNaN(n) ? Spots.Mask(ClubAsk.Str(v)) : (int)n;
                    if (come[k] == was || come.Any(c => c == 0)) return;
                    m.Eleven = (int[])come.Clone(); m.Turn = true;
                    if (_lines++ < 60) Out.Line($"rolemap: {(m.With ? "in" : "out of")} possession the eleven stand as {Spots.Shape(come)}, he at {m.Mask}{(RoleShape.Places(come) == null ? ", which can't be placed: " + string.Join(" ", come) : "")}");
                });
            }
        }, most: 11);
    }

    // Which picture belongs here. FM is asked at every frame what it holds (two names), and ten times a second which role is chosen
    private static void Which(Map m, float now, bool look)
    {
        string asked = m.Fm.m_animationName ?? "", loaded = m.Fm.m_lastLoadedAnimation ?? "";
        bool moved = asked != m.Asked || loaded != m.Loaded;
        m.Asked = asked; m.Loaded = loaded;
        double role = m.Role;
        if ((look || moved) && Fm.Context(m.Host, "role", out _, true, _card.hierarchy.parent) is { } v) { double n = Fm.Num(v) ?? double.NaN; if (!double.IsNaN(n)) role = n; }
        // its number is what counts; can't it be read, the name over the pitch says that it is another one
        string title = m.Title;
        if ((look || moved) && double.IsNaN(role)) title = (m.Label ??= Label(m.Host))?.text ?? "";
        if (!role.Equals(m.Role) || title != m.Title || moved && m.Settled && m.Name == null)
        {
            // another role: the run of the last one goes at once
            m.Role = role; m.Title = title; m.Name = RoleNames.Of(m.With, role) ?? (double.IsNaN(role) ? RoleNames.Like(m.With, asked, title) : null); m.Settled = m.Helped = false; m.Changed = now; m.At = null;
            if ((m.Next ?? m.Now) is { } shown && shown.Name != m.Name) Clear(m);
        }
        if (m.Settled) { if (moved) m.Fm.m_isPlayerEnabled = false; return; }
        if (m.Name != null && Known.TryGetValue(m.Name, out var had)) { Settle(m, had); return; }
        switch (RoleNames.Next(m.Name, asked, loaded, m.Before, m.Helped, now - m.Changed))
        {
            case RoleNames.Do.Draw:
                if (Known.TryGetValue(asked, out had)) { Settle(m, had); break; }
                if (m.Fm.m_data is { } data && (m.At == null || m.At.To.Name != asked)) m.At = Reading.Of(data, asked);
                break;
            case RoleNames.Do.Load:
                m.Helped = true;
                if (_lines++ < 60) Out.Line($"rolemap: {m.Name}: FM asked for \"{asked}\" and has \"{loaded}\"; loaded by its own name");
                m.Fm.SetAnimation(m.Name);
                break;
            case RoleNames.Do.Nothing:
                m.Settled = true;
                if (_lines++ < 60) Out.Line($"rolemap: no picture for role {role:0} {(m.With ? "in" : "out of")} possession, FM asked for \"{asked}\": empty pitch");
                break;
        }
    }

    private static TextElement Label(VisualElement host)
    {
        for (var a = host.hierarchy.parent; a != null && a.Pointer != _card.Pointer; a = a.hierarchy.parent)
            if (a.Q("selected-tactic-name", (string)null)?.TryCast<TextElement>() is { } t) return t;
        return null;
    }

    private static void Settle(Map m, Run run)
    {
        m.Settled = true; m.At = null; m.Before = run.Name;
        m.Fm.m_isPlayerEnabled = false;                    // FM's own pitch is unseen: it needn't move
        if (run.Empty) { Clear(m); return; }
        if (m.Next == run) return;
        m.Next = run; Lay(m);
    }

    // FM's picture of the role: a layer for each man, "Outfield Focus" for the one whose role it is; a goalkeeper's own in possession is only "Keeper"
    private sealed class Reading
    {
        public Run To; private AnimationData _from; private int _at; private bool _none;

        public static Reading Of(AnimationData d, string name)
        {
            var o = new Run { Name = name, Wide = d.Width, High = d.Height, End = (float)d.OutPoint }; var r = new Reading { To = o, _from = d };
            float rate = d.FrameRate;
            r._none = d.Layers == null || !(o.Wide > 0 && o.High > 0 && o.End > 1 && rate > 0);
            if (r._none) return r;
            o.Seconds = o.End / rate; o.Steps = Mathf.Clamp(Mathf.RoundToInt(o.End / 2f), 8, 120);
            return r;
        }

        // some of it; true when it is whole
        public bool More(long until)
        {
            if (_none) return true;
            var layers = _from.Layers;
            while (_at < layers.Count)
            {
                Layer(layers[_at++]);
                if (Stamp() > until) break;
            }
            return _at >= layers.Count;
        }

        private void Layer(FM.UI.Bodymovin.Layer l)
        {
            string name = l?.Name ?? "";
            if (l?.Transform == null || name.Contains("Opposition")) return;
            bool me = name.Contains("Focus"), ball = name.Contains("Ball"), keeper = name.Contains("Keeper");
            if (!me && !ball && !keeper && !name.Contains("Outfield")) return;
            var legs = Legs(l.Transform);
            if (legs.Count == 0) return;
            if (me) To.MyLegs = legs; else if (ball) To.BallLegs = legs; else if (keeper) To.KeeperLegs = legs; else To.MenLegs.Add(legs);
        }
    }

    private static void Read(Map m, long until)
    {
        if (!m.At.More(until)) return;
        var run = m.At.To; Known[run.Name] = run;
        if (_lines++ < 60) Out.Line($"rolemap: {run.Name}: {(run.Empty ? "no player" : "player")}, {run.Mates} mates, {(run.BallLegs == null ? "no ball" : "ball")}, {run.Seconds:0.0} s, side {(m.Middle ? "middle" : m.Side)}, position {m.Mask}, role {m.Role:0}");
        Settle(m, run);
    }

    private static List<Leg> Legs(FM.UI.Bodymovin.Transform t)
    {
        var o = new List<Leg>();
        var keys = t.PositionsByFrames?.Value;
        if (keys == null || keys.Count == 0)
        {
            var v = t.field_Public_FloatArrayValueKeyFramed_0?.Value;
            if (v != null && v.Length > 1) o.Add(new Leg(0, (v[0], v[1]), default, false, default, default, default, default));
            return o;
        }
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            var from = Two(k.StartValue); if (from == null) { if (o.Count == 0) continue; from = o[^1].To; }
            var to = Two(k.EndValue);
            o.Add(new Leg((float)k.StartFrame, from.Value, to ?? from.Value, to != null, Of(k.OutCurvePoint), Of(k.InCurvePoint), Two(k.OutTangent) ?? default, Two(k.InTangent) ?? default));
        }
        return o;
    }

    private static (float X, float Y)? Two(Il2CppSystem.Collections.Generic.List<float> v) => v != null && v.Count > 1 ? (v[0], v[1]) : null;
    private static (float X, float Y) Of(FM.UI.Bodymovin.Position p) => p == null ? (0.5f, 0.5f) : (p.X, p.Y);

    // no run on the pitch
    private static void Clear(Map m)
    {
        m.Now = m.Next = null; m.Job = null; m.Show = m.Share = -1; m.Way = null; m.Points = null; m.Room.style.opacity = 0f;
        foreach (var e in Moving(m)) e.style.opacity = 0f;
        m.Still.MarkDirtyRepaint();
    }

    private static IEnumerable<VisualElement> Moving(Map m) { foreach (var e in m.Mates) yield return e; yield return m.Trail; yield return m.Disc; yield return m.BallAt; }

    private static Color Grass => Hex(Olr.Pitch); private static Color Line => Hex(Theme.Mix(Olr.Pitch, Olr.White, 0.3)); private static Color White => Color.white; private static Color Ink => Hex(Olr.OnFill);
    private static Color Hex(uint c, float a = 1f) => KeyFindings.Hex(c, a);
    private static Vector2 V((float X, float Y) p) => new(p.X, p.Y);

    // The pitch and the men, once a card: another role only moves them. False: not laid out yet
    private static bool Build(Map m)
    {
        float w = m.Host.contentRect.width, h = m.Host.contentRect.height;
        if (!(w > 20 && h > 20)) return false;
        BlackBox.Made("rolemap");
        m.W = w; m.H = h;
        var side = m.With ? Hex(0x22625F) : Hex(0x77533A);
        m.Box = Part(m.Host, 0, 0, w, h); m.Box.style.overflow = Overflow.Hidden; m.Box.style.backgroundColor = Grass;
        Round(m.Box, 5f);
        m.Room = Part(m.Box, 0, 0, w, h); m.Room.style.unityBackgroundImageTintColor = Tint(m);
        m.Still = Part(m.Box, 0, 0, w, h);
        Paint(m, m.Still, g =>
        {
            g.lineCap = LineCap.Butt; g.strokeColor = Line; g.lineWidth = 1.3128f;
            void Rect(float x, float y, float a, float b) { g.BeginPath(); g.MoveTo(new Vector2(x, y)); g.LineTo(new Vector2(x + a, y)); g.LineTo(new Vector2(x + a, y + b)); g.LineTo(new Vector2(x, y + b)); g.ClosePath(); g.Stroke(); }
            Rect(.66f, .66f, w - 1.32f, h - 1.32f); Rect(w * .21f, .66f, w * .58f, h * .15f); Rect(w * .21f, h * .85f - .66f, w * .58f, h * .15f);
            g.BeginPath(); g.MoveTo(new Vector2(0, h / 2)); g.LineTo(new Vector2(w, h / 2)); g.Stroke();
            g.BeginPath(); g.Arc(new Vector2(w / 2, h / 2), w * .13f, Angle.Degrees(0), Angle.Degrees(360)); g.Stroke();
            if (m.Way == null || m.Points is not { } an) return;                             // he stays where he is: only the room he covers
            // one thin line, and an open arrow that never leaves the pitch
            Vector2 on = new(Mathf.Cos(an), Mathf.Sin(an)), up = new(-on.y, on.x), tip = V(m.Way[^1]) + on * Room(m.Way[^1], an, w, h);
            g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            g.strokeColor = Color.Lerp(Color.Lerp(Grass, Tint(m), 0.22f), White, 0.42f); g.lineWidth = 1.5f; Path(g, m.Way); g.LineTo(tip); g.Stroke();
            g.strokeColor = White; g.lineWidth = 1.9f; g.BeginPath(); g.MoveTo(tip - on * 4.6f - up * 4.2f); g.LineTo(tip); g.LineTo(tip - on * 4.6f + up * 4.2f); g.Stroke();
        });
        for (int i = 0; i < 10; i++) m.Mates.Add(Dot(m.Box, Man, Hex(0xCFE3DA, 0.55f)));
        m.Trail = Part(m.Box, 0, 0, w, h);
        Paint(m, m.Trail, g =>
        {
            if (m.Now == null) return;
            var way = Behind(m.My, Mathf.Max(0, m.Share), 3f);
            if (way.Count < 2) return;                                   // he hasn't left yet
            g.strokeColor = White; g.lineWidth = 2.2f; g.lineCap = LineCap.Round; g.lineJoin = LineJoin.Round;
            Path(g, way); g.Stroke();
        });
        m.Disc = Dot(m.Box, Me, side); Ring(m.Disc, White, 2f);
        m.BallAt = Dot(m.Box, Ball, White); Ring(m.BallAt, Ink, 1f);
        m.Fm.style.visibility = Visibility.Hidden;                    // it keeps its place and its picture; Unity draws nothing of it
        foreach (var e in Moving(m)) e.style.opacity = 0f;
        return true;
    }

    // The role's run on this pitch, on the side the player plays on. Working it out is arithmetic alone, and is done beside the game: in 0.20
    // it held up one frame by 18.6 ms when the pop-up was first opened. Nothing of FM's or Unity's is touched there
    private static void Lay(Map m)
    {
        m.Turn = false;
        var r = m.Next; var eleven = m.Eleven; int mask = m.Mask, side = m.Side; bool with = m.With, middle = m.Middle; float w = m.W, h = m.H;
        m.Job = Task.Run(() => Work(r, eleven, mask, side, middle, with, w, h));
    }

    private static Laid Work(Run r, int[] eleven, int mask, int side, bool centre, bool with, float w, float h)
    {
        r.Whole(); var o = new Laid { Of = r }; var men = r.Men; var my = r.My; var ball = r.Ball;
        // everybody starts from his place in the formation shown; is that not known, or he isn't in it, only his side of the pitch counts
        RoleShape.Scene fit = null;
        try { if (eleven != null) fit = RoleShape.Fit(my, ball, men, r.Keeper, eleven, mask, with); } catch (Exception e) { o.Said = "the formation: " + Settings.FirstLine(e.Message); }
        if (fit == null && eleven != null) o.Said ??= $"{r.Name}: not placed in the formation, position {mask} of {string.Join(" ", eleven)}";
        if (fit != null) (my, ball, men) = (fit.My, fit.Ball, fit.Men);
        bool turn = fit == null && Turned(my, side), middle = fit == null && centre; float by = middle ? Middle(my) : 0; var (lo, hi) = Wide(my);
        float X(float x) => middle ? Across(x, by, lo, hi) : turn ? 1 - x : x;
        (float X, float Y)[] On((float X, float Y)[] way) => way?.Select(p => (X(p.X) * w, p.Y * h)).ToArray();
        (o.Way, o.My) = Rounded(Clean(On(my), 6f, 18f)); o.Ball = On(ball); o.Men = men.Select(On).ToList();
        // the room he covers, a dot a unit
        o.Wide = Math.Max(1, (int)MathF.Round(w)); o.High = Math.Max(1, (int)MathF.Round(h));
        var on = Patch(o.Way, o.Wide, o.High); o.Dots = new byte[on.Length * 4];
        for (int i = 0; i < on.Length; i++) { o.Dots[4 * i] = o.Dots[4 * i + 1] = o.Dots[4 * i + 2] = 255; o.Dots[4 * i + 3] = (byte)(on[i] * 255f + 0.5f); }
        return o;
    }

    // it is worked out: onto the pitch with it, from the beginning
    private static void Put(Map m, Laid o)
    {
        if (o.Said != null && _lines++ < 60) Out.Line("rolemap: " + o.Said);
        m.Now = o.Of; m.Way = o.Way; m.My = o.My; m.BallWay = o.Ball; m.Men.Clear(); m.Men.AddRange(o.Men);
        while (m.Mates.Count > m.Men.Count) { m.Mates[^1].RemoveFromHierarchy(); m.Mates.RemoveAt(m.Mates.Count - 1); }
        while (m.Mates.Count < m.Men.Count) { var d = Dot(m.Box, Man, Hex(0xCFE3DA, 0.55f)); d.PlaceBehind(m.Trail); m.Mates.Add(d); }
        m.Points = RolePathRule.Points(m.Way);
        try { Shade(m, o); } catch (Exception e) { if (_errors++ < 4) Out.Line("rolemap: the room: " + Settings.FirstLine(e.Message)); }     // the run shows without it
        m.Clock = 0; m.Share = m.Show = -1; m.Stands.Clear();
        if (m.BallWay == null) m.BallAt.style.opacity = 0f;
        m.Still.MarkDirtyRepaint(); m.Trail.MarkDirtyRepaint();
        Move(m);
    }

    private static Color Tint(Map m) => m.With ? Hex(0x9BD8D0) : Hex(0xF0C9A4);

    // The room he covers, as a small picture made once a role (a dot a unit): soft at its edge all round and stronger where he ends up. It was
    // a 27 wide line drawn by Unity until 0.17: a hard edge, bends where FM's man bends, and hair-thin seams at each. A new picture each
    // time, for Unity may keep a copy of one it has drawn
    private static unsafe void Shade(Map m, Laid o)
    {
        var t = new Texture2D(o.Wide, o.High, TextureFormat.RGBA32, false, false) { name = "olr-room", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        fixed (byte* p = o.Dots) t.LoadRawTextureData((IntPtr)p, o.Dots.Length);
        t.Apply(false, true);
        m.Room.style.backgroundImage = new StyleBackground(Background.FromTexture2D(t)); m.Room.style.opacity = 1f;
        if (m.Patch != null) UnityEngine.Object.Destroy(m.Patch);
        m.Patch = t;
    }

    private static void Move(Map m)
    {
        var (run, show) = Clock(m.Clock, m.Now.Seconds);
        if (show != m.Show)
        {
            m.Show = show;
            m.Disc.style.opacity = show; m.Trail.style.opacity = show; if (m.BallWay != null) m.BallAt.style.opacity = show;
            foreach (var d in m.Mates) d.style.opacity = show;
        }
        if (run == m.Share) return;                                    // the moment at the end
        bool again = run < m.Share || m.Share < 0;
        m.Share = run;
        for (int i = 0; i < m.Mates.Count; i++) To(m, m.Mates[i], m.Men[i], Man);
        To(m, m.Disc, m.My, Me);
        if (m.BallWay != null) To(m, m.BallAt, m.BallWay, Ball);
        var at = Glide(m.My, run);
        if (!again && run < 1f && Mathf.Abs(at.X - m.End.X) + Mathf.Abs(at.Y - m.End.Y) < Grown) return;
        m.End = at; m.Trail.MarkDirtyRepaint();
    }

    // a man who stands still costs nothing
    private static void To(Map m, VisualElement e, (float X, float Y)[] way, float size)
    {
        var p = way == m.BallWay ? Along(way, m.Share) : Glide(way, m.Share);          // a ball that is played goes off at once
        if (m.Stands.TryGetValue(e.Pointer, out var was) && Mathf.Abs(p.X - was.X) < 0.03f && Mathf.Abs(p.Y - was.Y) < 0.03f) return;
        m.Stands[e.Pointer] = p;
        e.style.translate = new StyleTranslate(new Translate(new Length(p.X - size / 2f), new Length(p.Y - size / 2f)));
    }

    private static void Path(Painter2D g, IReadOnlyList<(float X, float Y)> way)
    {
        g.BeginPath(); g.MoveTo(V(way[0]));
        for (int i = 1; i < way.Count; i++) g.LineTo(V(way[i]));
    }

    private static void Paint(Map m, VisualElement e, Action<Painter2D> what)
    {
        Action<MeshGenerationContext> draw = c => { try { what(c.painter2D); } catch (Exception x) { if (_errors++ < 4) Out.Line("rolemap: drawing: " + Settings.FirstLine(x.Message)); } };
        var d = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(draw);
        m.Keep.Add(draw); m.Keep.Add(d);
        e.generateVisualContent = d; e.MarkDirtyRepaint();
    }

    private static VisualElement Part(VisualElement parent, float x, float y, float w, float h, bool moves = false)
    {
        var e = new VisualElement { pickingMode = PickingMode.Ignore };
        if (moves) e.usageHints = UsageHints.DynamicTransform;       // before it is on a panel: Unity refuses it after
        var s = e.style; s.position = Position.Absolute; s.left = x; s.top = y; s.width = w; s.height = h;
        parent.Add(e);
        return e;
    }

    private static VisualElement Dot(VisualElement parent, float size, Color c)
    {
        var e = Part(parent, 0, 0, size, size, true); var s = e.style;
        s.backgroundColor = c;
        Round(e, size / 2f);
        return e;
    }

    private static void Round(VisualElement e, float by) { var s = e.style; s.borderTopLeftRadius = s.borderTopRightRadius = s.borderBottomLeftRadius = s.borderBottomRightRadius = by; }

    private static void Ring(VisualElement e, Color c, float wide)
    {
        var s = e.style;
        s.borderTopColor = s.borderBottomColor = s.borderLeftColor = s.borderRightColor = c;
        s.borderTopWidth = s.borderBottomWidth = s.borderLeftWidth = s.borderRightWidth = wide;
    }
}
