using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// 0.10.23: 0.10.16 to 0.10.22 overwrote a manager's club, team and gender and a club's gender in the memory FM's pages share, and
// FM sent those on to the game (Fm.Place). Whether the game took any of them can't be read from FM's code. So what the game says
// itself is logged here, once for each manager and club that is read, before anything else is asked about them. Reads only.
//
// And right after a save loads, one verdict on you: "savecheck: at load: ...". With it, whether you may see the playing time of three
// of your club's own players (player.CanViewPlayingTimeInfo with you by name): a "no" would mean that the game has you at no club, or
// at another.
internal static class SaveCheck
{
    private sealed class Check
    {
        public bool Club, Load;
        public SaveSays.Rec Of;
        public float From;
        public readonly Dictionary<string, (SaveSays.Rec Rec, string Text)> Said = new();
        public string[] Paths;
        public Bindings.Key Place;
        public readonly List<(Bindings.Key, Bindings.ValueChangedCallback)> Asks = new();
    }

    private static readonly List<Check> Open = new();
    private static readonly HashSet<string> Seen = new();
    private static int _faults;
    private const int Most = 24;

    private static readonly string[] OfManager = { "Club", "Team", "Gender", "JobType", "FullContract.MainTeam", "FullContract.MainTeam.Club", "IsCurrentHuman" };
    private static readonly string[] OfClub = { "Gender", "MainTeam.Gender" };

    internal static void NewSave() { foreach (var c in Open) Fm.Release(c.Asks); Open.Clear(); Seen.Clear(); _load = 1; _tries = 0; _loadAt = 0; _me = _team = null; _squad = null; }

    // ---- at load ---------------------------------------------------------------------------------------------------------------

    private const string Me = "game.GameCurrentManager", MyTeam = "game.GameCurrentManagerClubTeam";
    private const int Players = 3;
    private static int _load, _tries;                  // _load: 0 done, 1 to ask who you are, 2 waiting for that
    private static float _loadAt;
    private static TypedValue _me, _team;
    private static List<TypedValue> _squad;
    private static string PlayerPath(int i) => $"player {i + 1}";

    private static void AtLoad(float now)
    {
        if (_load == 0 || now < _loadAt || League.BeforeCareer || MatchMode.Live) return;
        if (_load == 1)
        {
            _load = 2; _loadAt = now; _tries++;
            Fm.Once(Me, v => { if (v?.Get() != null) _me = Fm.Rewrap(v); });
            Fm.Once(MyTeam, v => { if (v?.Get() != null) _team = Fm.Rewrap(v); });
            Fm.Once(MyTeam + ".Players", v =>
            {
                var l = Fm.AsList(v);
                if (l == null) return;
                // from all through the list, not its first three
                int n = Fm.N(l);
                _squad = Enumerable.Range(0, Math.Min(Players, n)).Select(i => Fm.AsTyped(l[i * n / Players])).Where(p => p != null).ToList();
            });
            return;
        }
        bool all = _me != null && _team != null && _squad != null;
        if (!all && now - _loadAt < 2f) return;
        // FM may answer nothing in the first seconds after a load
        if (_me == null || !all && _tries < 4) { if (_tries >= 4) { _load = 0; Out.Line("savecheck: at load: NOT KNOWN: FM didn't say who the manager is"); } else { _load = 1; _loadAt = now + 2f; } return; }
        _load = 0;
        var c = new Check { Load = true, Of = Record(_me), From = now, Paths = OfManager.Concat((_squad ?? new()).Select((_, i) => PlayerPath(i))).ToArray(), Place = Fm.Place(null, ("club", _me)) };
        Open.Add(c);
        void Ask(TypedValue of, string path, string name, Bindings.Key at) => c.Asks.Add(Fm.Request(of, path, v => c.Said.TryAdd(name, (Record(v), Words(v))), at));
        foreach (var path in OfManager) Ask(_me, path, path, c.Place);
        var human = Fm.Place(null, ("human", _me));
        for (int i = 0; i < (_squad?.Count ?? 0); i++) Ask(_squad[i], "CanViewPlayingTimeInfo", PlayerPath(i), human);
    }

    internal static void Manager(TypedValue person) => Begin(person, false);
    internal static void Club(TypedValue club) => Begin(club, true);

    private static void Begin(TypedValue of, bool club)
    {
        if (_faults > 2) return;
        try
        {
            var rec = Record(of);
            if (!rec.Is || Seen.Count >= Most || !Seen.Add(rec.ToString())) return;
            var c = new Check { Club = club, Of = rec, From = Time.realtimeSinceStartup, Paths = club ? OfClub : OfManager };
            if (!club) c.Place = Fm.Place(null, ("club", of));   // JobType is asked with it, as on FM's own page
            Open.Add(c);
            foreach (var path in c.Paths) c.Asks.Add(Fm.Request(of, path, v => c.Said.TryAdd(path, (Record(v), Words(v))), c.Place));
        }
        catch (Exception e) { Fault(e); }
    }

    internal static void Tick(float now)
    {
        if (_load != 0 && _faults <= 2) try { AtLoad(now); } catch (Exception e) { _load = 0; Fault(e); }
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            var c = Open[i];
            if (c.Said.Count < c.Paths.Length && now - c.From < (c.Load ? 8f : 3f)) continue;
            Open.RemoveAt(i);
            Fm.Release(c.Asks);
            try { Say(c); } catch (Exception e) { Fault(e); }
        }
    }

    private static void Say(Check c)
    {
        SaveSays.Rec R(string path) => c.Said.TryGetValue(path, out var v) ? v.Rec : SaveSays.Rec.None;
        string S(string path) => c.Said.TryGetValue(path, out var v) ? v.Text : "";
        var silent = c.Paths.Where(p => !c.Said.ContainsKey(p)).ToList();
        if (c.Load)
        {
            Out.Line("savecheck: at load: " + SaveSays.Load(R("Club"), R("FullContract.MainTeam.Club"), R("Team"), R("FullContract.MainTeam"), Record(_team), S("Gender"), S("JobType"), silent,
                c.Paths.Skip(OfManager.Length).Select(p => !c.Said.TryGetValue(p, out var v) || v.Text == "" ? (bool?)null : v.Text is "1" || v.Text.Equals("true", StringComparison.OrdinalIgnoreCase)).ToList()));
            return;
        }
        Out.Line("savecheck: " + (c.Club
            ? SaveSays.Club(c.Of, S("Gender"), S("MainTeam.Gender"), silent)
            : SaveSays.Manager(S("IsCurrentHuman") is "1" or "True" or "true", R("Club"), R("FullContract.MainTeam.Club"), R("Team"), R("FullContract.MainTeam"), Record(ClubOurs.Team), S("Gender"), S("JobType"), silent)));
    }

    // the number, and FM's word for it where it has one
    private static string Words(TypedValue v)
    {
        try
        {
            double n = ClubAsk.Number(v);
            string s = ClubAsk.Str(v), d = double.IsNaN(n) ? "" : n.ToString("0", Sheet.Inv);
            return d == "" || d == s ? s : s == "" ? d : d + " " + s;
        }
        catch { return ""; }
    }

    private static SaveSays.Rec Record(TypedValue v)
    {
        try { return v?.Get()?.TryCast<FM.UI.DatabaseRecordReference>() is { } r ? new((int)r.Type, r.Index) : SaveSays.Rec.None; }
        catch { return SaveSays.Rec.None; }
    }

    private static void Fault(Exception e) { if (_faults++ < 3) Out.Line("savecheck: " + Hover.FirstLine(e.Message)); }
}
