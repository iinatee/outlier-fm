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
internal static class SaveCheck
{
    private sealed class Check
    {
        public bool Club;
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

    internal static void NewSave() { foreach (var c in Open) Fm.Release(c.Asks); Open.Clear(); Seen.Clear(); }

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
        for (int i = Open.Count - 1; i >= 0; i--)
        {
            var c = Open[i];
            if (c.Said.Count < c.Paths.Length && now - c.From < 3f) continue;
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
