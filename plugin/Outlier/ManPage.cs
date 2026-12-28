using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A player's own Player Analytics (profile > Performance; the owner 27 Dec 2026, on 0.41.0: "make these graphs interactable like they are in
// the data hub under team and player analytics"). Its graphs are the Data Hub's and are drawn, hovered and opened as there (Projection,
// Captions, Expand); only what they are about is another: this player, not all of ours. Here: whose page it is and their figures, asked for
// once as the page gets its graphs (TileRows.Meet) and settled before any of them is drawn, so that nothing changes over on show.
internal static class ManPage
{
    internal const string Class = "olr-man-graphs";              // playergraphs.py
    private const float FigureCap = 1.2f;

    private static TypedValue _player;
    private static IntPtr _grid;                                  // the graphs of the page that player was met on
    private static float[] _values;
    private static OtherLeagues.Whose _whose;
    private static PeerPool _pool;
    private static string _pos;
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Still _still = new();
    private static int _asked, _got, _notes, _missed;
    private static float _from;
    private static bool _settled = true;
    private static readonly HashSet<string> Without = new();    // players who are in none of a kind's graphs, FM's list read: not waited for again

    internal static string Name { get; private set; }
    internal static string Team { get; private set; }
    internal static bool Known => _player != null;
    internal static int Turn { get; private set; }               // moves with every player met

    internal static bool Grid(VisualElement e) => e != null && e.ClassListContains(Class);
    internal static bool On(VisualElement grid) => grid != null && grid.Pointer == _grid;

    // Is this one of the graphs of the page last met? The page before it may still stand, with another player's graphs: those keep what they show
    // (0.42.0: they were gone through again for the new player, who isn't in them, and marked everyone of the club's)
    internal static bool Here(VisualElement chart)
    {
        for (var a = chart?.hierarchy.parent; a != null; a = a.hierarchy.parent) if (Grid(a)) return On(a);
        return false;
    }

    // From TileRows: another player's graphs, or the same one's on a page opened anew. null: FM doesn't say whose they are
    internal static void Met(TypedValue player, VisualElement grid)
    {
        _grid = grid?.Pointer ?? IntPtr.Zero;
        Fm.Release(Handles);
        Turn++;
        _player = player; Name = Team = null; _values = null; _whose = null; _pool = null; _pos = null;
        _asked = _got = 0; _still.Clear();
        _from = Time.realtimeSinceStartup;
        _settled = player == null;
        if (player == null) { if (_notes++ < 12) Out.Line("manpage: FM doesn't say whose page it is: the graphs mark ours, as in the Data Hub"); return; }
        try
        {
            int turn = Turn;
            Text("Name", s => { if (turn == Turn) Name = s; });
            Text("Team.Name", s => { if (turn == Turn) Team = s; });
            if (!League.Ready) return;
            var vals = _values = new float[League.Fields.Length];
            for (int i = 0; i < vals.Length; i++) vals[i] = float.NaN;
            _whose = OtherLeagues.Ask(player, Handles);
            League.Asks(vals, (at, what) =>
            {
                _asked++;
                try
                {
                    Handles.Add(Fm.Request(player, what, v =>
                    {
                        if (!float.IsNaN(vals[at])) return;
                        if (turn == Turn) _got++;
                        vals[at] = (float)(Fm.Num(v) ?? double.NaN);
                        if (float.IsNaN(vals[at])) vals[at] = float.NegativeInfinity;
                    }));
                }
                catch { _got++; }
            });
        }
        catch (Exception e) { if (_notes++ < 12) Out.Line("manpage: " + Settings.FirstLine(e.Message)); }
    }

    private static void Text(string what, Action<string> set) => Handles.Add(Fm.Request(_player, what, v =>
    {
        string s = Fm.Text(v?.AsString() ?? "");
        if (!string.IsNullOrWhiteSpace(s)) set(s.Trim());
    }));

    // Is it still to be known what the pizzas are measured against? Decided once a player.
    internal static bool Asking(float now)
    {
        if (_settled) return false;
        bool all = _values != null && (_got >= _asked || ScoreRule.Had(_values) || _got > 0 && _still.Look(_got, now));
        if (_values != null && all)
        {
            var t = Hover.Template(_values);
            _pos = t?.Short;
            _pool = t == null ? null : OtherLeagues.For(_whose, t);
        }
        bool late = now - _from > FigureCap;
        if (!late && (_values != null && _pool == null && !(all && _pos == null) || Name == null)) return true;
        _settled = true;
        if (Name != null) Fm.Release(Handles);
        if (_notes++ < 12)
            Out.Line($"manpage: a player's page: name {(Name == null ? "NOT known" : "known")}, {_got} of {_asked} figures, " +
                (_values == null ? "the league is not read yet: pizzas on FM's range" : _pool == null ? "no players to compare with: pizzas on FM's range" : $"{_pos}, {_pool.Count(_pos)} to compare with") +
                $", {(now - _from) * 1000:0} ms");
        return false;
    }

    // The player's dot, in a scatter's points: they alone are marked, and nobody where they aren't in it. False: not known yet, ask again (from: since when it is asked)
    internal static bool Mark(KeyFindings.Scatter sc, float from, float now)
    {
        sc.One = false;
        if (_player == null) return true;
        int at = ManRule.Find(sc.Points.ConvertAll(p => (p.Player, p.Team)), Name, Team);
        if (at < 0)
        {
            int blank = sc.Points.Count(p => string.IsNullOrEmpty(p.Player));
            bool named = Name != null && blank == 0;
            string who = $"{HubPicks.Whose}|{Name}|{Team}";
            bool reading = named && !Without.Contains(who) && Picker.Astray();
            if (ManRule.Mark(at, named, reading, now - from) == ManRule.Dot.Wait) return false;
            if (named && !reading) Without.Add(who);
            foreach (var p in sc.Points) p.Own = false;
            if (_missed++ < 6) Out.Line($"manpage: the player's own dot was not found among {sc.Points.Count} ({(Name == null ? "their name is not known" : blank + " without a name")}; graphs of kind '{HubPicks.Whose}', FM's list {(reading ? "still being read" : "read or not needed")}, {(now - from) * 1000:0} ms): nobody is marked");
            return true;
        }
        for (int i = 0; i < sc.Points.Count; i++) sc.Points[i].Own = i == at;
        sc.One = true;
        if (sc.Points[at].Team is { Length: > 0 } club) { Team ??= club; ClubTint.Learn(club, _player); }
        return true;
    }

    // A pizza of this player's on Outlier's own scale, with its words. Null: it stays as FM gave it
    internal static (List<KeyFindings.Stat> Stats, string Chip, string Said)? Rank(List<KeyFindings.Stat> stats)
    {
        if (!_settled || _pool == null || _values == null || stats == null || stats.Count < 3) return null;
        var on = KeyFindings.OnPeers(stats, _values, _pos, _pool, out _, out _);
        if (on == null) return null;
        var ranked = on.Where(s => !s.Unranked).ToList();
        return (on, KeyFindings.InWords(ranked).Chip, ManRule.Summary(ranked.ConvertAll(s => (KeyFindings.ShortNice(s).Replace(" \u2193", ""), s.Pct ?? 50, s.Better))));
    }
}
