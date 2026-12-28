using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// The figures of the players in the pop-up for picking one, for its graph (PickData.cs) and its column (PickList.cs) alike. The owner 25 Dec 2026
// 20:13: "Graphs need to load quicker between players". Until 0.34 FM was asked for 45 figures at every click, and for the player's league.
// The squad's are read at the start for the Data Hub (Squad.cs), so they are here already; anybody else is asked for once.
internal static class PickMen
{
    internal sealed class Man
    {
        public TypedValue P; public string Name; public float[] Values; public OtherLeagues.Whose Whose; public bool Ours, Done; public int Asked, Got; public float Since; public readonly Still Quiet = new();
        public readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
        public float Minutes => Values[League.Measures.Length + 1];
    }
    private static readonly List<Man> All = new();
    private static int _version = -1, _told;

    internal static void Clear() { foreach (var m in All) Fm.Release(m.Handles); All.Clear(); _version = -1; }

    // from Player's row or the graph. p: FM's player, asked for only where the squad has nobody, or two, of the name
    internal static Man Of(string name, Func<TypedValue> p)
    {
        if (_version != Squad.Version) { Clear(); _version = Squad.Version; }
        if (string.IsNullOrEmpty(name)) return null;
        var had = All.Where(m => m.Name == name).ToList();
        if (had.Count == 1 && had[0].Ours) return had[0];
        var named = had.Count == 0 ? Squad.Players.Where(s => s.Name == name).ToList() : new();
        if (named.Count == 1) return Add(new Man { Name = name, Values = named[0].Values, Ours = true, Done = true });
        var who = p?.Invoke(); if (who == null) return null;
        // in 0.35 none of them was known by name, so all 45 figures were asked for each: by FM's own player then
        if (had.Count == 0)
        {
            var his = Squads(who);
            if (_told++ < 2) Out.Line($"pickmen: {named.Count} of that name among the squad's {Squad.Players.Count}, {(his == null ? "nobody" : "found")} by FM's player");
            if (his != null) return Add(new Man { Name = name, Values = his.Values, Ours = true, Done = true });
        }
        if (had.FirstOrDefault(m => m.P != null && PickPlayer.Same(m.P, who)) is { } known) return known;
        if (All.Count > 120) return null;
        return Add(Ask(new Man { Name = name, P = who }));
    }

    private static Squad.Player Squads(TypedValue who)
    {
        try { var o = who.Get(); return o == null ? null : Squad.Players.FirstOrDefault(s => s.Obj != null && (s.Obj.Pointer == o.Pointer || s.Obj.Equals(o))); }
        catch { return null; }
    }

    private static Man Add(Man m) { All.Add(m); return m; }

    private static Man Ask(Man m)
    {
        var vals = m.Values = new float[League.Fields.Length]; for (int i = 0; i < vals.Length; i++) vals[i] = float.NaN;
        m.Since = Time.realtimeSinceStartup; m.Whose = OtherLeagues.Ask(m.P, m.Handles);
        League.Asks(vals, (fi, what) =>
        {
            m.Asked++;
            try
            {
                m.Handles.Add(Fm.Request(m.P, what, v =>
                {
                    if (!float.IsNaN(vals[fi])) return;
                    m.Got++; float x = (float)(Fm.Num(v) ?? double.NaN); vals[fi] = float.IsNaN(x) ? float.NegativeInfinity : x;
                }));
            }
            catch { m.Got++; }
        });
        return m;
    }

    // Everything FM has to say of him is here
    internal static bool Come(Man m, float now)
    {
        if (m.Done) return true;
        if (!(m.Got >= m.Asked || ScoreRule.Had(m.Values) || m.Quiet.Look(m.Got, now) && m.Got > 0 || now - m.Since > 1.5f)) return false;
        m.Values = League.Trusted(m.Values); m.Done = true;
        return true;
    }

    // Whom he is ranked among. Null: that league is being read
    internal static PeerPool Pool(Man m, League.Template t)
    {
        if (m.Ours) return League.Home;
        var pool = OtherLeagues.For(m.Whose, t); if (pool != null) Fm.Release(m.Handles);
        return pool;
    }

    internal static League.Template Shares(string set, League.Template t) =>
        set == t.Short ? t : League.Roles.FirstOrDefault(r => r.Short == set) ?? new League.Template { Name = set == "SS" ? "Second striker" : t.Name, Short = set, W = t.W };

    // His data score for the position and role being filled. Null: not known yet; -1: none
    internal static int? Score(Man m, League.Template t, string set, float now)
    {
        if (!Come(m, now) || t == null) return null;
        if (!(m.Minutes >= League.MinMinutes)) return -1;
        var pool = Pool(m, t); if (pool == null) return null;
        return League.Score(t, m.Values, Shares(set, t), pool)?.score ?? -1;
    }
}
