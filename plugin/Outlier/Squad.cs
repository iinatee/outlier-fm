using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;

namespace Outlier;

// Our first-team squad against the league (data kit "Squad · data view", approved 13 Dec 04:58):
// per player the weighted data score for their best position, the two measures they stand out in,
// and their weakest weighted measure. Read once the league read is ready, and again after each re-read.
internal static class Squad
{
    public sealed class Player
    {
        public string Name = "", Raw = "", Pos = "";
        public float Age = float.NaN, Rating = float.NaN, Apps = float.NaN;      // of all competitions, as the minutes are
        internal (float Apps, float Rating) All = (float.NaN, float.NaN), Lge = (float.NaN, float.NaN);
        public float[] Values;
        public League.Template Template;
        public int Own, Mask, Can;        // FM's best position; the one the player is compared in (PlayAs); every position FM has for them
        public Il2CppSystem.Object Obj;   // FM's player object (for FM's hover icon)
        public int? Score;
        public List<(string Label, int Pct)> Top = new(), Low = new();
        public float Minutes => Values[League.Measures.Length + 1];
    }

    public static readonly List<Player> Players = new();
    public static int Version;

    private const string Club = "game.GameCurrentManagerClubTeam";
    private static readonly List<(SI.Bindable.Bindings.Key, SI.Bindable.Bindings.ValueChangedCallback)> Handles = new();
    private static readonly List<Player> Reading = new();
    private static int _leagueSeen = -1, _issued, _answered;
    private static float _deadline, _next, _quiet;
    private static int _seen = -1, _gen;   // _gen: the read in progress (0.7.78: answers to an older read are dropped)
    private static bool _busy;

    // 0.7.78 (code sweep 18 Dec): another save loaded: the last save's squad goes (its players are gone with it) and is
    // read again once the league is (League.NewSave).
    private static float _startedAt = -1f;   // when the read under way (or the last one) began
    public static void NewSave(float openedAt)
    {
        if (_startedAt >= openedAt) return;   // read after that loading screen opened: this save's squad
        _gen++;
        _busy = false;
        Fm.Release(Handles);
        Reading.Clear();
        Sources.Clear();
        PlayAs.NewSave();
        if (Players.Count > 0) { Players.Clear(); Version++; }
        _leagueSeen = -1;
        _next = 0;
    }

    // What the read is doing (0.7.64, for "screenfill:").
    public static string State => !_busy ? "idle" : Sources.Count > 0 ? $"asking, {Sources.Count} players to go" : $"waiting for answers {_answered}/{_issued}";
    private static float _lastTick = -1f;

    public static void Tick(float now)
    {
        float dt = _lastTick >= 0 ? now - _lastTick : 0f;
        _lastTick = now;
        if (now < _next) { if (_busy && Sources.Count > 0 && Calm.Busy) _deadline += dt; return; }
        _next = now + (League.Wanted ? 0.1f : 0.5f);
        try
        {
            if (!_busy)
            {
                if (!League.Ready || League.Reads == _leagueSeen) return;
                if (Pace <= 0) return;   // 0.7.64: not while FM fills a screen
                _leagueSeen = League.Reads;
                Start(now);
                return;
            }
            if (Sources.Count > 0)
            {
                double ms = Pace;
                if (ms <= 0) { _deadline += dt; return; }
                // 0.8.0: within the frame's background budget (Idle), shared with the league read; else the next frame
                if (!Idle.Take(now, out _until, ms)) { _deadline += dt; _next = now; return; }
                IssueSome(); _next = now; _quiet = now; return;
            }
            if (_answered != _seen) { _seen = _answered; _quiet = now; }
            // 0.10.14: as the league read, 4 s for the answers that never come only while many are still out
            if (_answered < _issued && now < _deadline && now - _quiet < (_answered >= _issued * 0.9f ? 1.5f : 4f)) return;
            Finish();
        }
        catch (Exception e) { _busy = false; Out.Line("squad: " + e.Message); }
    }

    private static void Start(float now)
    {
        _busy = true;
        _startedAt = now;
        _deadline = now + 20;
        Reading.Clear();
        _issued = _answered = 0;
        _seen = -1;
        Sources.Clear();
        _issued++;
        int gen = ++_gen;
        // which career it is: the positions chosen for it (PlayAs)
        foreach (bool made in new[] { true, false }) { _issued++; bool first = made; Fm.Once(first ? "game.DateCreated" : "game.GameStartDate", v => { if (gen != _gen) return; _answered++; PlayAs.Career_(first, v?.AsString() ?? ""); }); }
        Fm.Once(Club + ".Players", v =>
        {
            if (gen != _gen) return;
            _answered++;
            var l = Fm.AsList(v);
            int n = Math.Min(Fm.N(l), 70);
            for (int i = 0; i < n; i++)
            {
                var src = Fm.AsTyped(l[i]);
                if (src != null) Sources.Enqueue(src);
            }
        });
    }

    // After 0.46: quicker while a page on screen waits for it (Key Findings, right after a load), as the league before it. Nothing: not in this frame
    private static readonly Func<bool> MayRead = () => Calm.MayRead("the squad");
    private static double Pace => ReadPace.Ms(false, true, League.Wanted, Calm.SinceOpen, 0f, Calm.Card, MayRead);

    // Bindings are made from Update, a few players a frame.
    private static readonly Queue<TypedValue> Sources = new();
    private static long _until;   // 0.8.0: the frame's background budget (Idle.Take)

    private static void IssueSome()
    {
        var fields = League.Fields;
        // 0.7.78 (code sweep 18 Dec): within 2 ms a frame (at least one player), not 6 players (about 150 asks, 7.1 ms in
        // the 0.7.77 run) a frame; the next player only if the last one's cost still fits
        for (int k = 0; Sources.Count > 0; k++)
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            if (k > 0 && t0 + _playerTicks > _until) break;
            var src = Sources.Dequeue();
            var p = new Player { Values = new float[fields.Length] };
            try { p.Obj = src.Get(); } catch { }
            for (int f = 0; f < fields.Length; f++) p.Values[f] = float.NaN;
            Reading.Add(p);
            League.Asks(p.Values, (fi, what) => Ask(src, what == PlayAs.Path_ ? League.PositionField : what, tv =>
            {
                float x = (float)(Fm.Num(tv) ?? double.NaN);
                p.Values[fi] = float.IsNaN(x) ? float.NegativeInfinity : x;
            }));
            Ask(src, "Name", tv => { p.Raw = tv?.AsString() ?? ""; p.Name = Fm.Text(p.Raw); });
            Ask(src, "PositionCombinedString", tv => p.Can = Posn.Parse(Fm.Text(tv?.AsString() ?? "")));
            Ask(src, "Age", tv => p.Age = (float)(Fm.Num(tv) ?? double.NaN));
            // AverageRating / Appearances don't answer on the player itself (0.5.4: NaN for all 33); they live on the player's season stats: a row of
            // all competitions, and the league's. Both are kept and one is chosen when all are in (Finish): the first to answer won until 0.35, so the
            // table had the league's 13 appearances beside the minutes of 19 games
            Ask(src, "SeasonStatsCombinedRow.AverageRating", tv => p.All.Rating = (float)(Fm.Num(tv) ?? double.NaN));
            Ask(src, "SeasonStatsSelectedCompetitionsData.AverageRating", tv => p.Lge.Rating = (float)(Fm.Num(tv) ?? double.NaN));
            Ask(src, "SeasonStatsCombinedRow.Appearances", tv => p.All.Apps = Games(tv));
            Ask(src, "SeasonStatsSelectedCompetitionsData.Appearances", tv => p.Lge.Apps = Games(tv));
            _playerTicks = System.Diagnostics.Stopwatch.GetTimestamp() - t0;
        }
    }
    private static long _playerTicks;   // what the last player cost (Stopwatch ticks)

    private static void Ask(TypedValue src, string path, Action<TypedValue> sink)
    {
        _issued++;
        bool done = false;
        int gen = _gen;
        try
        {
            Handles.Add(Fm.Request(src, path, v =>
            {
                if (done || gen != _gen) return;
                done = true;
                _answered++;
                try { sink(v); } catch { }
            }));
        }
        catch { _answered++; }
    }

    private static float Games(TypedValue tv)
    {
        if (tv == null) return float.NaN;
        if (Fm.Num(tv) is { } n && !double.IsNaN(n)) return (float)n;
        try { return ScoreRule.Games(Fm.Text(tv.AsString() ?? "")); } catch { return float.NaN; }
    }

    private static void Finish()
    {
        _busy = false;
        long f0 = System.Diagnostics.Stopwatch.GetTimestamp();   // 0.8.2: what finishing costs (0.8.1 run: 8.3 ms in one frame)
        Fm.Release(Handles);
        int nm = League.Measures.Length;
        foreach (var p in Reading)
        {
            p.Values = League.Trusted(p.Values);   // 0.10.14: no figure where FM left a success rate at 0
            (p.Apps, p.Rating) = ScoreRule.InAll(p.All.Apps, p.All.Rating, p.Lge.Apps, p.Lge.Rating);
            float pos = p.Values[nm];
            p.Own = float.IsNaN(pos) || float.IsInfinity(pos) ? 0 : (int)pos;
        }
        PlayAs.Take(Reading);      // the template and the position's name
        Players.Clear();
        Players.AddRange(Reading.Where(p => !string.IsNullOrEmpty(p.Name)));
        if (!Out.Names) Out.AddPrivate(Players.Select(p => p.Name));   // 0.8.1: out of the logs (WTS idea 25)
        Reading.Clear();
        long f1 = System.Diagnostics.Stopwatch.GetTimestamp();
        Rescore();
        long f2 = System.Diagnostics.Stopwatch.GetTimestamp();
        double ms(long d) => d * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        Out.Line($"squad: {Players.Count} players read ({_answered}/{_issued} answers); finishing {ms(f2 - f0):0.0} ms (templates and names {ms(f1 - f0):0.0}, scores {ms(f2 - f1):0.0}); scored {Players.Count(p => p.Score != null)}; " +
                 string.Join(", ", Players.Take(4).Select(p => $"{p.Name} {p.Pos} {p.Template?.Short} {p.Score?.ToString() ?? "-"} age {p.Age} rat {p.Rating} (all {p.All.Rating}, league {p.Lge.Rating}) apps {p.Apps} (all {p.All.Apps}, league {p.Lge.Apps}) mins {p.Minutes}")));
        Faces.Yours(Players);   // 0.10.21
    }

    // Score, stands out and weak spot under the current measures lens (League.Lens); peers stay the
    // player's own position. Re-run when the lens changes (Relens, from Key Findings' tick).
    private static int _lensSeen;
    public static void Relens()
    {
        if (_lensSeen == League.LensVersion || Players.Count == 0) return;
        Rescore();
    }

    internal static void Again() => Rescore();      // somebody is compared in another position (PlayAs)
    private static void Rescore()
    {
        _lensSeen = League.LensVersion;
        int nm = League.Measures.Length;
        foreach (var p in Players)
        {
            p.Score = null; p.Top = new(); p.Low = new();
            if (p.Template == null) continue;
            var w = League.View(p.Template);
            p.Score = League.Score(p.Template, p.Values, w)?.score;
            int k = 0;
            for (int i = 0; i < nm; i++)
            {
                if (w.W[i] == 0 || k >= _lab.Length) continue;
                var pc = League.Pct(p.Template, i, p.Values[i]);
                if (pc != null) { _lab[k] = League.Measures[i].Label; _pc[k] = pc.Value; _wt[k] = w.W[i]; k++; }
            }
            Guards.StandOut(_lab, _pc, _wt, k, p.Top, p.Low);
        }
        // position (the templates' order), then 300+ minutes first, then score; ties keep the read's order
        var rank = new Dictionary<Player, int>();
        for (int i = 0; i < Players.Count; i++) rank[Players[i]] = i;
        Players.Sort((x, y) =>
        {
            int c = TemplateIndex(x).CompareTo(TemplateIndex(y));
            if (c != 0) return c;
            c = (y.Minutes >= League.MinMinutes ? 1 : 0).CompareTo(x.Minutes >= League.MinMinutes ? 1 : 0);
            if (c != 0) return c;
            c = (y.Score ?? -1).CompareTo(x.Score ?? -1);
            return c != 0 ? c : rank[x].CompareTo(rank[y]);
        });
        Version++;
    }

    private static readonly string[] _lab = new string[64];
    private static readonly int[] _pc = new int[64], _wt = new int[64];
    private static int TemplateIndex(Player p) => p.Template == null ? 99 : Array.IndexOf(League.Templates, p.Template);
}
