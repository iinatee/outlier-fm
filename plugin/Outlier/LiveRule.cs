using System;
using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What is made of the places FM gives of ball and men for its small pitch: whose ball it is, how the move went, where the ball has been (the large live match, owner 2 Jan 2027, of 0.59.1:
// "Can this have more life to it when expanded."; drawing v20, "Build both as drawn"). U runs along the pitch from the left of the screen, V from the far side to the near one, each 0 to 1.
// No Unity or FM types
internal struct LiveMan { public bool Home; public int No; public float U, V; public uint Back, Ink; public bool Keeper; public int Key => (Home ? 0 : 1000) + No; }

internal sealed class LivePlay
{
    internal const float Long = 105, Broad = 68;
    // who has the ball: near enough to play it, and for a moment, or a ball that flies past a man would be his
    internal const float Near = 2.2f, Held = 0.12f, Lost = 0.6f, Cut = 24, Over = 5; internal const int Most = 7;
    public readonly List<(float U, float V)> Move = new(); public int Passes, Key = -1, Version; public bool On, Home; public bool? HomeLeft;      // Key: who has or had it last (LiveMan.Key); On: he has it now
    private int _next = -1; private float _nextAt, _seenAt, _u = float.NaN, _v, _at;
    private readonly Dictionary<int, float[]> _minutes = new();

    internal static float Metres(float u0, float v0, float u1, float v1) { float x = (u1 - u0) * Long, y = (v1 - v0) * Broad; return MathF.Sqrt(x * x + y * y); }

    public void Ball(float now, int minute, float u, float v)
    {
        float dt = Math.Clamp(now - _at, 0, 0.25f); _at = now; if (float.IsNaN(u) || float.IsNaN(v)) return;
        // another highlight, or the match run on: a move doesn't go on over that
        if (!float.IsNaN(_u) && Metres(_u, _v, u, v) > Cut) Fresh(); (_u, _v) = (u, v); if (minute < 0 || HomeLeft is not { } left) return;
        if (!_minutes.TryGetValue(minute, out var l)) { _minutes[minute] = l = new float[3]; foreach (int old in _minutes.Keys.Where(m => m <= minute - Over || m > minute).ToList()) _minutes.Remove(old); }
        int third = Math.Clamp((int)(u * 3), 0, 2); l[left ? third : 2 - third] += dt;
    }
    public void Men(float now, IReadOnlyList<LiveMan> men)
    {
        if (float.IsNaN(_u)) return; int best = -1; float least = Near; for (int i = 0; i < men.Count; i++) { float d = Metres(men[i].U, men[i].V, _u, _v); if (d < least) { least = d; best = i; } }
        int key = best < 0 ? -1 : men[best].Key; if (key != _next) { _next = key; _nextAt = now; }
        if (key < 0) { if (On && now - _seenAt > Lost) { On = false; Version++; } return; }
        if (key == Key && On) { _seenAt = now; return; } if (now - _nextAt < Held) return;
        bool same = Key >= 0 && Move.Count > 0 && men[best].Home == Home; if (!same) { Move.Clear(); Passes = 0; } else if (key != Key) Passes++;
        if (!same || key != Key) { Move.Add((men[best].U, men[best].V)); if (Move.Count > Most) Move.RemoveAt(0); } Key = key; Home = men[best].Home; On = true; _seenAt = now; Version++;
    }
    private void Fresh() { if (Move.Count == 0 && !On) return; Move.Clear(); Passes = 0; On = false; _next = -1; Version++; }
    // The share of the last five minutes the ball was in the home side's own third, in the middle, and in the other's; null: nothing seen yet
    public float[] Thirds() { var s = new float[3]; foreach (var l in _minutes.Values) for (int i = 0; i < 3; i++) s[i] += l[i]; float all = s.Sum(); return all < 1 ? null : s.Select(x => x / all).ToArray(); }
    // In whole parts of a hundred that come to a hundred
    internal static int[] Whole(float[] s) { var o = s.Select(x => (int)MathF.Floor(x * 100)).ToArray(); foreach (int i in Enumerable.Range(0, s.Length).OrderByDescending(i => s[i] * 100 - o[i]).Take(100 - o.Sum())) o[i]++; return o; }

    // Whose men they are. FM gives each his number and colours, not his side: the two colours most of them wear are the sides', which is which the numbers say; a goalkeeper, in a colour of
    // his own, is of the side that has his number and nobody else with it, or of those he stands among in FM's list, where he comes first
    internal static bool?[] Sides(IReadOnlyList<(int No, uint Back)> l, ICollection<int> home, ICollection<int> away)
    {
        var o = new bool?[l.Count]; var most = l.GroupBy(m => m.Back).OrderByDescending(g => g.Count()).Take(2).Where(g => g.Count() >= 5).ToList(); if (most.Count < 2) return o;
        int Fit(int a, ICollection<int> of) => most[a].Count(m => of.Contains(m.No)); bool first = Fit(0, home) + Fit(1, away) >= Fit(0, away) + Fit(1, home);
        for (int i = 0; i < l.Count; i++) if (l[i].Back == most[0].Key) o[i] = first; else if (l[i].Back == most[1].Key) o[i] = !first;
        for (int i = 0; i < l.Count; i++)
        {
            if (o[i] != null) continue; bool Free(bool side) => (side ? home : away).Contains(l[i].No) && !Enumerable.Range(0, l.Count).Any(j => j != i && o[j] == side && l[j].No == l[i].No); bool h = Free(true), a = Free(false);
            if (h != a) { o[i] = h; continue; } int next = -1; for (int j = i + 1; j < l.Count && next < 0; j++) if (o[j] != null) next = j; for (int j = i - 1; j >= 0 && next < 0; j--) if (o[j] != null) next = j; if (next >= 0) o[i] = o[next];
        }
        return o;
    }
    // Who of them is playing: FM gives the benches too, each man with a place on the pitch (0.60.0: 45 given, 45 on the pitch). Each way of telling that there is, the surest first; one
    // that leaves too few men or more than eleven of a side says nothing. by: which it was, -1 none
    internal static (bool[] On, int By) Playing(IReadOnlyList<bool?> sides, params bool[][] ways)
    {
        for (int k = 0; k < ways.Length; k++)
        {
            if (ways[k] is not { } on || on.Length != sides.Count) continue; int Of(bool side) => Enumerable.Range(0, on.Length).Count(i => on[i] && sides[i] == side); int h = Of(true), a = Of(false);
            if (h is >= 7 and <= 11 && a is >= 7 and <= 11) return (Enumerable.Range(0, on.Length).Select(i => on[i] && sides[i] != null).ToArray(), k);
        }
        return (new bool[sides.Count], -1);
    }
    // The goalkeeper of a side is the one in a colour of his own; where all wear the same, the one nearest to a goal line
    internal static int Keeper(IReadOnlyList<LiveMan> men, bool home)
    {
        var l = Enumerable.Range(0, men.Count).Where(i => men[i].Home == home).ToList(); if (l.Count == 0) return -1; var by = l.GroupBy(i => men[i].Back).OrderBy(g => g.Count()).ToList();
        return by.Count > 1 && by[0].Count() == 1 ? by[0].First() : l.OrderBy(i => Math.Min(men[i].U, 1 - men[i].U)).First();
    }
}

// From the places FM counts in to ours: where three of its corners come to on its own pitch says how it lies, turned round after half-time too
internal struct LiveMap
{
    public float X0, Y0, Xx, Xy, Yx, Yy; public bool Is;
    internal static LiveMap Of(float ox, float oy, float ax, float ay, float bx, float by)
    {
        // (0,0), (1,0) and (0,1) as FM draws them
        float x1 = ax - ox, y1 = ay - oy, x2 = bx - ox, y2 = by - oy, left = ox + Math.Min(0, x1) + Math.Min(0, x2), top = oy + Math.Min(0, y1) + Math.Min(0, y2), w = Math.Abs(x1) + Math.Abs(x2), h = Math.Abs(y1) + Math.Abs(y2);
        if (!(w > 20 && h > 20 && w < 1e5f && h < 1e5f)) return default; return new LiveMap { Is = true, X0 = (ox - left) / w, Y0 = (oy - top) / h, Xx = x1 / w, Xy = x2 / w, Yx = y1 / h, Yy = y2 / h };
    }
    public readonly (float U, float V) At(float x, float y) => (X0 + Xx * x + Xy * y, Y0 + Yx * x + Yy * y);
}
