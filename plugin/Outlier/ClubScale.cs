using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;

namespace Outlier;

// Every team graph on Outlier's own scale: 0 the league's worst club, 100 its best (owner 25 Dec 2026 19:02: "We should be using our own scale
// throughout. It's cleaner."; 18:34, of slices that changed over one by one: "Why do these graphs change?"). FM gives a team's figures in the
// three lists of its Data Hub wheels (KeyFindingsVisuals), a property of every team: they are asked of each club of a league, and the graphs
// take the worst, the best, the median and the place from the answers (ClubScaleRule: all of a graph's figures or none).
//  * Read ahead: in a quiet moment after a save has loaded, each Continue and each match, one club a frame. A page that wants it sooner has it
//    asked at once (Hold) and waits for it before its graph is drawn, for Cap at most: nothing on show changes.
//  * What a graph was drawn with it keeps for as long as it is looked at (Drawn), also where that was FM's range because nothing came.
//  * Another league's clubs (the opponent's in a cup) are read the same way when its report asks. Kept: the last few leagues.
// Read only. [Views] ClubScale. Log: "clubscale:".
internal static class ClubScale
{
    private const string Part = "clubscale";
    private const float Cap = 1.1f, PageBy = 3f, AheadBy = 12f, Seen = 20f;
    private const int PageClubs = 3, Most = 3, MostClubs = 40;

    private sealed class Table
    {
        public TypedValue Of;                        // the team it was asked for: yours, or the opponent
        public bool Ours, Page, Old, Done;           // Old: the game has moved on since
        public readonly ClubAsk A = new(Part);
        public float From, Wanted = -1f, LastAt;
        public List<TypedValue> Teams = new();
        public ClubScaleRule Rule;                   // null: nothing to be had
        public int Next, Lists;
        public readonly Queue<(int Club, List<TypedValue> Rows)> Rows = new();
        public double Worst;
    }

    private static readonly List<Table> Tables = new();
    private static Table _now;
    private static readonly Dictionary<string, (Table Of, float At)> Drawn = new();
    private static int _faults, _notes, _missed;

    private static bool On => _faults < 4 && Settings.On("ClubScale") && !Settings.PartOff(Part);
    private static bool Same(TypedValue a, TypedValue b) { try { return a != null && b != null && a.Equals(b); } catch { return false; } }

    // ---- when it is out of date ----------------------------------------------------------------------------------------------------------

    internal static void NewSave() { _now?.A.End(); _now = null; Soon = null; Tables.Clear(); Drawn.Clear(); }
    internal static void Stale()
    {
        if (_now != null) { _now.A.End(); _now = null; }
        foreach (var t in Tables) t.Old = true;
        Tables.RemoveAll(t => t.Rule == null);       // what could not be had may be had now
        Drawn.Clear();
    }

    // ---- for the pages -------------------------------------------------------------------------------------------------------------------

    // The league of a team: one that was read holds all its clubs
    private static Table Find(TypedValue team) => team == null ? Tables.Find(t => t.Ours) : Tables.Find(t => Same(t.Of, team)) ?? Tables.Find(t => t.Teams.Any(c => Same(c, team)));

    // A graph of this team is about to be drawn (null: your own team): true while its league is being read and it should wait
    internal static bool Hold(TypedValue team, float now)
    {
        if (!On || MatchMode.Live || League.BeforeCareer) return false;
        if (team != null && ClubOurs.IsTeam(team)) team = null;
        if (Find(team) is { Old: false }) return false;
        if (_now != null && (team == null ? _now.Ours : Same(_now.Of, team)))
        {
            _now.Page = true;
            if (_now.Wanted < 0f) _now.Wanted = now;
            return now - _now.Wanted < Cap;
        }
        if (_now != null) { if (_now.Page) return now - _now.Wanted < Cap; _now.A.End(); _now = null; }      // one that nobody waits for makes way
        if (team == null && !ClubOurs.Who(now)) return true;
        Start(team ?? ClubOurs.Team, team == null, now, true);
        return _now != null;
    }

    // The next opponent's league, once your own is known: its report opens with it
    internal static TypedValue Soon;
    internal static bool OursIn => !On || _now == null && Tables.Exists(t => t.Ours && !t.Old);      // your own league is read: another reading can have its turn

    // Your own league's clubs with all that was read of them, for what is kept of a season (SeasonKeep). null: not read, or the game has moved on since
    internal static List<(TypedValue Team, IReadOnlyDictionary<string, double> V)> Clubs() => Tables.Find(t => t.Ours && !t.Old && t.Rule != null) is { } t ? t.Teams.Select((c, i) => (c, t.Rule.Of(i))).ToList() : null;

    private static void Start(TypedValue team, bool ours, float now, bool page)
    {
        if (team == null) return;
        var t = _now = new Table { Of = team, Ours = ours, Page = page, From = now, Wanted = page ? now : -1f };
        t.A.List(team, "Division.TeamList", rows => { if (t.Rule != null || rows.Count == 0) return; t.Teams = rows; t.Rule = new ClubScaleRule(rows.Count); }, most: MostClubs);
    }

    internal static void Tick(float now)
    {
        if (_now == null && Tables.Count > 0 && Soon == null && Tables.Exists(t => t.Ours && !t.Old) || !On || League.BeforeCareer) return;
        try
        {
            if (_now == null) Ahead(now);
            if (_now != null) Step(_now, now);
        }
        catch (Exception e)
        {
            Out.Line($"{Part}: {Hover.FirstLine(e.Message)}");
            _now?.A.End(); _now = null;
            _faults++;
        }
    }

    private static void Ahead(float now)
    {
        if (Tables.Exists(t => t.Ours && !t.Old))
        {
            var them = Soon; if (them == null || !Calm.MayRead(Part, 3f)) return;
            Soon = null;
            if (Find(them) is not { Old: false }) Start(them, false, now, false);
        }
        else if (ClubOurs.Ready(now, Part) && ClubOurs.Team != null) Start(ClubOurs.Team, true, now, false);
    }

    private static void Step(Table t, float now)
    {
        long until;
        if (t.Page) until = Idle.ForPage(3.0);
        else if (!Calm.MayRead(Part) || !Idle.Take(now, out until)) { t.From += Beat.Delta; return; }       // its clock waits with it
        long began = Stopwatch.GetTimestamp();
        for (int i = 0; i < (t.Page ? PageClubs : 1) && t.Next < t.Teams.Count; i++) Club(t, t.Next++);
        t.A.Pump(until);
        while (t.Rows.Count > 0 && Stopwatch.GetTimestamp() < until) { var (club, rows) = t.Rows.Dequeue(); foreach (var r in rows) if (Read(r) is { } f) t.Rule.Add(club, f.Name, f.Value); }
        t.Worst = Math.Max(t.Worst, (Stopwatch.GetTimestamp() - began) * 1000.0 / Stopwatch.Frequency);
        if (t.Rows.Count > 0 || t.Next < t.Teams.Count) return;
        // all three lists of every club; or of enough of them and nothing more for a moment; or its time is up
        int all = t.Teams.Count * 3;
        bool whole = all > 0 && t.Lists >= all && t.A.Empty, enough = all > 0 && t.Lists >= all * 0.75f && now - t.LastAt > 0.3f;
        if (!whole && !enough && now - t.From < (t.Page ? PageBy : AheadBy)) return;
        Take(t, now);
    }

    private static void Club(Table t, int i)
    {
        var team = t.Teams[i];
        // asked for as the opposition's report asks: the team, and yours as the one that wants to know
        var at = ClubAsk.PlaceOf(null, team, null, true, null, ("teamrequestingreport", ClubOurs.Team ?? team));
        foreach (string list in new[] { TeamFigures.General, TeamFigures.With, TeamFigures.Without })
            t.A.List(team, list + ".DataPointList", rows => { t.Lists++; t.LastAt = Time.realtimeSinceStartup; t.Rows.Enqueue((i, rows)); }, true, at, 24);
    }

    // The two things of FM's row this needs (OppReport.Of reads all of it)
    private static (string Name, double Value)? Read(TypedValue row)
    {
        try
        {
            var rec = row?.Get()?.TryCast<Record>(); uint id = Charts.Id("StatNameLabel");
            if (rec == null || !rec.ContainsKey(id) || Charts.Field(rec, null, "SubjectStatValue") is not { } v) return null;
            return (ClubAsk.Str(rec[id]), v);
        }
        catch { return null; }
    }

    private static void Take(Table t, float now)
    {
        t.Done = true; _now = null;
        string open = t.A.AllIn ? "" : "; not answered: " + t.A.Missing, fault = t.Rule == null ? "no list of clubs" : t.Rule.Fault();
        if (_notes++ < 12)
            Out.Line($"{Part}: {(t.Ours ? "your league" : "another league")}: {t.Rule?.Known ?? 0} of {t.Teams.Count} clubs, {t.Rule?.Measures.Count() ?? 0} measures in {(now - t.From) * 1000:0} ms, {t.A.Count} asks, {t.Lists} lists, " +
                $"longest step {t.Worst:0.0} ms, {(t.Page ? "for a page" : "ahead")}{open}{(fault == "" ? "" : "; NOT USED: " + fault)}" +
                (t.Rule != null && t.Rule.Known > 0 && t.Rule.Measures.Where(m => t.Rule.Has(m) < t.Rule.Known).ToList() is { Count: > 0 } thin ? "; not of every club: " + string.Join(", ", thin.Take(8).Select(m => $"{m} {t.Rule.Has(m)}")) : ""));
        t.A.End();
        if (fault != "") t.Rule = null;
        // the last reading of this league goes; where the new one failed, the last one's figures are of another day and are not kept either
        Tables.RemoveAll(x => t.Ours ? x.Ours : Same(x.Of, t.Of));
        Tables.Insert(0, t);
        for (int i = Tables.Count - 1; i > 0 && Tables.Count > Most; i--) if (!Tables[i].Ours) Tables.RemoveAt(i);
    }

    // ---- for the graphs ------------------------------------------------------------------------------------------------------------------

    // Where a graph's figures stand among the clubs, all of them or null. The same graph gets the same answer for as long as it is on show
    private static ClubScaleRule.Place[] Fit(List<ClubScaleRule.Figure> all, bool any = false)
    {
        if (!On || all.Count == 0) return null;
        float now = Time.realtimeSinceStartup;
        string key = string.Join("|", all.Select(f => LeagueFigures.Norm(f.Name) + f.Value.ToString("R", Sheet.Inv)));
        if (Drawn.TryGetValue(key, out var was) && now - was.At < Seen)
        {
            Drawn[key] = (was.Of, now);
            return was.Of?.Rule?.Fit(all, out _);
        }
        if (Drawn.Count > 60) Drawn.Clear();
        string why = Tables.Count == 0 ? "nothing read yet" : "";
        if (any && Tables.Find(t => t.Ours)?.Rule is { } ours && ours.Fit(all, out _) == null && ours.Fit(all, out _, true) is { } near) return near;      // a message of some days ago: no club has just these any more
        foreach (var t in Tables)
        {
            if (t.Rule == null) { why = "the clubs could not be read"; continue; }
            if (t.Rule.Fit(all, out string no) is { } o) { Drawn[key] = (t, now); return o; }
            if (why == "" || t.Ours) why = no;
        }
        Drawn[key] = (null, now);
        if (_missed++ < 10) Out.Line($"{Part}: a graph of {all.Count} figures ({string.Join(", ", all.Take(3).Select(f => f.Name))}...) stays on FM's range: {why}");
        return null;
    }

    // A pizza of the team's (Key Findings, Team Analytics, the opened graph). lists: drawn together, so on one scale together
    internal static bool Put(params List<KeyFindings.Stat>[] lists) => Put(lists.Where(l => l != null).SelectMany(l => l).ToList(), false);
    // any: known to be of a club in your own league, also where the figures are of an earlier day
    internal static bool Put(List<KeyFindings.Stat> all, bool any)
    {
        if (all == null || Fit(all.ConvertAll(s => new ClubScaleRule.Figure(s.Name, s.Subj, s.Neg)), any) is not { } at) return false;
        for (int i = 0; i < at.Length; i++)
        {
            var s = all[i]; var p = at[i];
            s.League = true; s.OwnScale = s.OwnAvg = false; s.All = p.All; s.Club = p.At;
            (s.Comp, s.Min, s.Max, s.Rank, s.N) = ((float)p.All.Mid, (float)p.Low, (float)p.High, p.Rank, p.Of);
        }
        return true;
    }

    // The same for a wheel's spokes
    internal static bool Put(IReadOnlyCollection<Spoke> spokes)
    {
        var all = spokes.Where(s => s != null && !double.IsNaN(s.Value)).ToList();
        if (Fit(all.ConvertAll(s => new ClubScaleRule.Figure(s.Whole == "" ? s.Label : s.Whole, s.Value, s.Less))) is not { } at) return false;
        for (int i = 0; i < at.Length; i++) { var s = all[i]; var p = at[i]; (s.Mean, s.Median, s.Low, s.High, s.Rank, s.Of, s.League, s.At) = (p.All.Mean, p.All.Mid, p.Low, p.High, p.Rank, p.Of, true, p.At); }
        return true;
    }
}
