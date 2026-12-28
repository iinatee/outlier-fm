using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using static Outlier.LeaguePick;

namespace Outlier;

// The leagues the save runs, with their country, continent, flag and strength, for the Leagues menu (RecruitLeagues.cs).
//
// FM's own list of them is the one its "Add/Remove Leagues" screen shows: game.ActiveRuleGroups, a rule group a country, each
// with its divisions. It needs a gender in the scope of the ask; the asks Outlier made for lists of leagues in December (World)
// lacked that, were never sent, and so were never answered.
// Should it not answer now either: the leagues of the players in FM's search and of those met (RecruitStore.Found_), asked the
// same things through the player's Division. Read once a save, and again beside our own league while the list is in use:
// about eight asks a league, in what is left of a frame.
internal static class LeagueBook
{
    internal sealed class Source { public TypedValue From; public string Path = ""; public Il2CppSystem.Object Flag; public string Detail = ""; public int Teams; }

    private const float NoAnswer = 4f, Settled = 0.7f, Longest = 12f;
    private const int MostTimes = 3;            // so often; the players' leagues stand in from the first time it fails

    private static List<Entry> _all = new(), _next = new();
    private static readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Handles = new();
    private static readonly Queue<Action> Asks = new();
    private static readonly HashSet<int> Seen = new();          // FM's number of a league: one stands in more than one of the lists
    private static readonly HashSet<string> Met = new(StringComparer.OrdinalIgnoreCase);     // the players' leagues asked about
    private static TypedValue _gender, _game;
    private static ClubAsk.Place _place;
    private static int _stage, _times, _gen, _notes, _issued, _answered, _groups, _order;
    private static float _at, _last, _again, _playersAt;
    private static bool _fromPlayers, _ranking, _within;

    internal static int Version { get; private set; }           // another list
    internal static bool Whole { get; private set; }            // FM's own list answered: a league that isn't on it isn't run in full
    internal static bool Busy => _stage != 0;
    internal static IReadOnlyList<Entry> All => _all;
    internal static Entry Find(string key) => _all.Find(e => PeerPool.Same(e.Key, key));

    private static void Note(string s) { if (_notes++ < 12) Out.Line("leaguebook: " + s); }

    internal static void NewSave()
    {
        End();
        _all = new(); Met.Clear(); _times = 0; _again = _playersAt = 0; Whole = false; _gender = _game = null; _place = null;
        Version++;
    }

    // Our league was read again: the leagues may be others by now (a new season)
    internal static void Stale() { if (_stage == 0) { _times = 0; _again = 0; Met.Clear(); } }

    private static void End()
    {
        _gen++;       // answers still on their way are dropped
        Fm.Release(Handles);
        Asks.Clear(); Seen.Clear(); _next = new();
        _stage = 0;
    }

    // until: the Stopwatch time to stop sending by. players: the leagues known through a player of theirs
    internal static void Tick(float now, long until, Func<IEnumerable<(string Name, TypedValue Player)>> players)
    {
        try { Step(now, until, players); }
        catch (Exception e) { Note($"stage {_stage}: {Hover.FirstLine(e.Message)}"); End(); _times++; _again = now + 20f; }
    }

    private static void Step(float now, long until, Func<IEnumerable<(string, TypedValue)>> players)
    {
        switch (_stage)
        {
            case 0:
                if (_times < MostTimes && now >= _again && !(Whole && _times > 0)) { Begin(now); return; }
                if (!Whole && _times > 0 && now >= _playersAt) { _playersAt = now + 1f; Players(now, players); }
                return;
            case 1:         // who is looking, and men's or women's football
                if (!ClubOurs.Who(now) || _gender == null && now - _at < 2f) return;
                _place = new ClubAsk.Place();
                _place.Held.Add(_gender ??= TypedValue.Create(false));
                if (ClubOurs.Human != null) _place.Held.Add(ClubOurs.Human);
                _place.Key = Fm.Place((n, e) => Note($"'{n}' set, but: {Hover.FirstLine(e.Message)}"), ("gender", _gender), ("human", ClubOurs.Human));
                _stage = 2; _at = _last = now; _groups = -1; _within = false;
                if (_game != null) Req(_game, "ActiveRuleGroups", v => Groups(v, "FM's game"), true);
                return;
            case 2:         // the countries
                if (_groups > 0) { _stage = 3; return; }
                // the same ask as FM's own screen makes it, by the name of the thing
                if (!_within && now - _at > (_game == null ? 0f : 1.5f)) { _within = true; _at = now; Handles.Add(Fm.Within(_place.Key, "game.ActiveRuleGroups", Guard(v => Groups(v, "FM's page")))); }
                if (now - _at < NoAnswer) return;
                Note($"FM's list of leagues: {(_groups == 0 ? "answered empty" : "no answer")} in {now - _at:0} s (game {(_game == null ? "not given" : "given")}), try {_times}");
                End();
                _again = now + 20f;
                return;
            case 3:         // their leagues, and what is asked of each
                while (Asks.Count > 0 && System.Diagnostics.Stopwatch.GetTimestamp() < until) { Asks.Dequeue()(); _last = now; }
                if (Asks.Count > 0 || now - _at < Longest && now - _last < Settled) return;
                if (!_ranking && !_fromPlayers && _next.Count > 0 && !Ranked(_next)) { _ranking = true; _last = now + 1.5f; Ranking(); return; }
                Finish(now);
                return;
        }
    }

    private static Action<TypedValue> Guard(Action<TypedValue> sink) { int gen = _gen; return v => { if (gen == _gen) { _last = Time.realtimeSinceStartup; sink(v); } }; }

    // place: asked beside the gender and the manager, which FM looks for before it sends some of them
    private static void Req(TypedValue from, string path, Action<TypedValue> sink, bool place = false)
    {
        _issued++;
        bool first = true;
        Handles.Add(Fm.Request(from, path, Guard(v => { if (first) { first = false; _answered++; } if (v != null) sink(v); }), place && _place != null ? _place.Key : default));
    }

    private static string Str(TypedValue v) { try { string s = Fm.Text(v?.AsString() ?? "").Trim(); return s.StartsWith("FM.") ? "" : s; } catch { return ""; } }

    private static void Begin(float now)
    {
        End();
        _times++; _stage = 1; _at = _last = now; _issued = _answered = _order = 0; _ranking = _fromPlayers = false;
        int gen = _gen;
        if (_game == null) Fm.Once("game", v => { if (gen == _gen && v?.Get() != null) _game = Fm.Rewrap(v); });
        if (_gender == null) Fm.Once("game.GameCurrentManagerClubTeam.Gender", v => { if (gen == _gen && v != null) _gender = TypedValue.Create(Fm.Num(v) is { } n && !double.IsNaN(n) ? n != 0 : Str(v).Equals("true", StringComparison.OrdinalIgnoreCase)); });
    }

    private static void Groups(TypedValue v, string how)
    {
        var l = Fm.AsList(v);
        int n = Fm.N(l);
        if (_groups > 0) return;
        _groups = n;
        if (n == 0) return;
        if (_times == 1 || !Whole) Note($"FM's list answered, by {how}: {n} rule groups");
        for (int i = 0; i < n; i++)
        {
            var g = Fm.AsTyped(l[i]);
            if (g == null) continue;
            // the first needs no gender, the other two are what FM's own screen shows; a league is taken from the first to name it
            foreach (var path in new[] { "ActiveDivisions", "LockedActiveDivisions", "RemovableActiveDivisions" })
                Asks.Enqueue(() => Req(g, path, Divisions, true));
        }
    }

    private static void Divisions(TypedValue v)
    {
        var l = Fm.AsList(v);
        for (int i = 0, n = Math.Min(Fm.N(l), 60); i < n; i++)
        {
            var c = Fm.AsTyped(l[i]);
            if (c == null) continue;
            var (kind, no) = ClubAsk.Record(c);
            if (kind == Comp) { if (Seen.Add(no)) Take(new Source { From = c }); }
            // a list for a drop-down holds pairs of a name and the league
            else if (kind < 0) Asks.Enqueue(() => Req(c, "PropertyValue", x => { if (ClubAsk.Record(x) is { Kind: Comp } r && Seen.Add(r.No) && Fm.Rewrap(x) is { } y) Take(new Source { From = y }); }));
        }
    }
    private const int Comp = (int)FM.UI.DatabaseTableType.Comp;

    private static void Take(Source s, string name = "")
    {
        var e = new Entry { Name = name, Tag = s, At = _order++ };
        _next.Add(e);
        string p = s.Path == "" ? "" : s.Path + ".";
        Asks.Enqueue(() =>
        {
            if (name == "") Req(s.From, p + "Name", v => { var t = Str(v); if (t != "") e.Name = t; });
            Req(s.From, p + "Nation.Name", v => { var t = Str(v); if (t != "") e.Nation = t; });
            Req(s.From, p + "Nation", v => { if (v.Get() is { } o) s.Flag = o; });
            Req(s.From, p + "Continent.Name", v => { var t = Str(v); if (t != "") e.Continent = t; });
        });
        Asks.Enqueue(() =>
        {
            Req(s.From, p + "Reputation", v => { if (Fm.Num(v) is { } n && n > 0 && !double.IsInfinity(n)) e.Rep = n; });
            Req(s.From, p + "CurrentReputationPosition", v => { if (Fm.Num(v) is { } n && n is > 0 and < 100000) e.Place = (int)n; });
            Req(s.From, p + "DetailLevel", v => { if (s.Detail == "") s.Detail = Str(v) is { Length: > 0 } t ? t : Fm.Num(v)?.ToString("0") ?? ""; });
            Req(s.From, p + "TeamList", v => s.Teams = Math.Max(s.Teams, Fm.N(Fm.AsList(v))));
        });
    }

    // FM said nothing of how strong they are: its ranking of our continent's leagues, as its page about one shows it
    private static void Ranking()
    {
        if (ClubOurs.Comp == null) return;
        Req(ClubOurs.Comp, "Continent.DomesticDivisionsReferenceList", v =>
        {
            var l = Fm.AsList(v);
            var at = new Dictionary<int, int>();
            for (int i = 0, n = Math.Min(Fm.N(l), 400); i < n; i++) { var (kind, no) = ClubAsk.Record(Fm.AsTyped(l[i])); if (kind == Comp) at.TryAdd(no, i + 1); }
            foreach (var e in _next) if (((Source)e.Tag).From is { } f && at.TryGetValue(ClubAsk.Record(f).No, out int k)) e.Place = k;
            Note($"FM's ranking of the continent's leagues: {at.Count}");
        }, true);
    }

    // FM's list doesn't answer: the leagues players were met in, as they become known
    private static void Players(float now, Func<IEnumerable<(string Name, TypedValue Player)>> players)
    {
        var l = players().Where(x => x.Player != null).ToList();
        if (l.All(x => Met.Contains(x.Name))) return;        // each new one once: not those left out again and again
        foreach (var (name, _) in l) Met.Add(name);
        End();
        _stage = 3; _at = _last = now; _issued = _answered = _order = 0; _fromPlayers = true;
        foreach (var (name, p) in l) Take(new Source { From = p, Path = "Division" }, name);
    }

    private static void Finish(float now)
    {
        var l = _next.Where(e => e.Name != "").ToList();
        int nameless = _next.Count - l.Count;
        // FM names divisions nobody plays in (the owner's 0.11 session: Northeast (PPP) Division, no teams): left out, once it has
        // given the teams of most
        int teams = l.Count(e => ((Source)e.Tag).Teams > 0), bare = l.Count - teams;
        if (teams * 2 > l.Count) l.RemoveAll(e => ((Source)e.Tag).Teams == 0); else bare = 0;
        string home = League.Home.League;
        // ours by its name, in our own country where two share it
        var mine = l.Where(e => PeerPool.Same(e.Name, home)).ToList();
        int no = ClubOurs.Comp == null ? -1 : ClubAsk.Record(ClubOurs.Comp).No;
        var me = mine.Find(e => ((Source)e.Tag).Path == "" && ClubAsk.Record(((Source)e.Tag).From).No == no) ?? mine.FirstOrDefault();
        if (me != null) me.Ours = true;
        LeaguePick.Keys(l);
        bool players = _fromPlayers;
        if (_groups > 0 && l.Count == 0 && !players) Note($"{_groups} rule groups, but no league of theirs has a name ({_answered}/{_issued} answers)");
        int asked = _issued, got = _answered;
        float took = now - _at;
        End();
        if (l.Count == 0) { _again = now + 20f; return; }
        bool same = l.Count == _all.Count && l.All(e => _all.Exists(o => o.Key == e.Key && o.Nation == e.Nation && o.Place == e.Place && (o.Rep == e.Rep || double.IsNaN(o.Rep) && double.IsNaN(e.Rep))));
        Whole = !players;
        _all = l;
        if (same) return;
        Version++;
        Note($"{l.Count} leagues of {l.Select(e => e.Nation).Where(n => n != "").Distinct().Count()} countries{(players ? ", through the players in FM's search" : "")}, {took:0.0} s, {got}/{asked} answers{(nameless > 0 ? $", {nameless} without a name" : "")}{(bare > 0 ? $", {bare} without teams left out" : "")}; "
            + $"country {l.Count(e => e.Nation != "")}, continent {l.Count(e => e.Continent != "")}, reputation {l.Count(e => e.Rep > 0)}, ranking {l.Count(e => e.Place > 0)}, flags {l.Count(e => ((Source)e.Tag).Flag != null)}, ours {(me == null ? "NOT AMONG THEM" : "found")}");
        Note("strongest: " + string.Join("; ", Strongest(l).Take(12).Select(e => $"{e.Key} [{e.Nation}, rep {e.Rep:0}, place {e.Place}, detail '{((Source)e.Tag).Detail}']")));
        var quiet = l.GroupBy(e => ((Source)e.Tag).Detail).Select(g => $"'{g.Key}' {g.Count()}");
        Note("match detail: " + string.Join(", ", quiet));
    }
}
