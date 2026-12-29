using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// For the build after 0.13 (owner 23 Dec 12:50: "Both league and cup competitions need an outlier overhaul, too."; 12:57 "Build all as
// drawn": Fm Skin/screens/competitions/v1): a competition's own Overview as one page of Outlier's, any league's or cup's. CompSitePlan says
// what goes where, ClubView draws it, ClubStage puts it in FM's page's place (the same site page as a club's). Here: what is asked of FM, and
// when.
//
//  * The page is known by FM's table block (#CompetitionResultsAndTableBlock in #LeagueTable), which only the Overview has. FM's page is held
//    out of sight until Outlier's is drawn (HoldCap at the most): with all in, or FirstAt after the page came with what there is; a tile that
//    says more later is made again in its place. "None" is said only once FM has answered.
//  * A competition read before in this session is drawn from that at once, and read again behind.
//  * FM's own page stays for a cup that has not begun, a competition decided in groups, one with no stage, a small screen, and on a fault.
//  * The per-90 leaders are those of Outlier's league read (CompLeaders): only your own division has them, any other has FM's team lists.
// Read only. [Views] CompetitionOverview. Log: "compsite:".
internal static class CompSite
{
    private const string Part = "compsite", Block = "CompetitionResultsAndTableBlock";
    private const float HoldCap = 1.8f, FirstAt = 0.28f, StageBy = 1.7f, Cap = 2f, Gone = 20f, Pause = 0.12f, Every = 0.3f, PickBy = 0.12f;
    private const int Kept = 6;

    // A round of a cup: FM's row for it, and where its stage is in that ("Stage." or the row itself)
    private sealed class Round { public CompRound R = new(); public TypedValue Src; public string Pre = ""; public double Type = double.NaN; public bool Asked; public string First = "", Name = "", Inner = ""; public double Type2 = double.NaN; }
    internal sealed class Tie { public CompTie T = new(); public double H = double.NaN, A = double.NaN, AggH = double.NaN, AggA = double.NaN; public bool Agg, PensH, PensA; public string HomeFrom = "", AwayFrom = "", Day = "", Time = ""; public bool Divisions, Nations; public Named HomeDiv = new(), AwayDiv = new(), HomeNat = new(), AwayNat = new(); }
    private sealed class Figure { public int Type; public string Head = ""; public readonly CompList L = new(); }

    private sealed class Reading
    {
        public readonly CompFacts F = new();
        public readonly ClubAsk A = new(Part);
        public TypedValue Comp, Year, Stage;
        public float From, Next;
        public bool Final;
        public int Rank = 9;                          // which of FM's words for the stage it is: the lowest there is
        public bool Picked; public int Type = -1; public string StageName = "";
        public readonly List<Round> All = new(), Made = new(), Rounds = new();
        public readonly Dictionary<CompRound, List<Tie>> Ties = new();
        public int Chosen = -1, Current = -1, Named, Listed; public float NamedAt;   // FM's rows of the rounds that have a name so far, since when, and how many the strip was made of
        public readonly List<CompGame>[] Games = { new(), new(), new() };
        public readonly List<Figure> Teams = new();
        public readonly SortedDictionary<int, string> Heads = new();   // of the players' figures, by FM's number
        public readonly Named HoldClub = new(), HoldNation = new(), Nation = new() { Kind = 3 };
        public string World = "", Continent = "", Venue = "", Entry = "", Hosts = "";
        public double Rep = double.NaN; public bool Enters, International, Unbegun, MoreGames;
        public readonly bool[] GamesIn = new bool[3];
        public double SpentN = double.NaN; public double Status = double.NaN, Days = double.NaN;
        public int Reads = -1;                        // the league read the per-90 rows are of
        public ClubAsk.Place At;
        public void End() => A.End();
    }

    private static readonly ClubWatch Watch = new("BindingRoot", "comp", Block, Ours);
    private static readonly ClubStage Stage = new("olr-comp", "compsite", Clicked);
    private static Reading _r, _next;
    private static readonly List<Reading> Seen = new();
    private static VisualElement _found, _left;        // FM's part, just opened; one left to FM
    private static bool _broken, _held, _ours, _shown, _stale;   // _stale: a Continue went by: the page that is open is read again
    private static float _openedAt, _look, _goneAt = -1f, _drawnAt, _linkAt, _factor = 1;
    private static string _sym;
    private static int _built = -1, _faults, _notes, _pages, _linkTries, _strange;

    private static void Note(string s) { if (_notes++ < 30) Out.Line($"{Part}: {s}"); }

    // The column of FM's Overview the table's block stands in: straight in it on a league's page (CompetitionSiteBlock), with an unnamed box
    // between them on a cup's (CompetitionSiteBlock_Cup). 0.14 knew only the first: no cup's page was ever taken
    private static VisualElement Column(VisualElement block)
    {
        int up = 0;
        for (var e = block?.hierarchy.parent; e != null && up++ < 4; e = e.hierarchy.parent)
        {
            if (e.name == "LeagueTable") return e.hierarchy.parent?.name is "ActiveNoParent" or "Container" ? e : null;
            if (!CompSitePlan.Between(e.name)) return null;
        }
        return null;
    }
    private static bool Ours(VisualElement block) => Column(block) != null;
    private static string Path(VisualElement e)
    {
        var names = new List<string>();
        for (; e != null && names.Count < 7; e = e.hierarchy.parent) names.Add("#" + e.name);
        return string.Join(" < ", names);
    }

    // ---- FM's page ---------------------------------------------------------------------------------------------------------------------------

    private static bool Wanted => !_broken && Settings.On("CompetitionOverview") && !Settings.PartOff(Part) && !MatchMode.Live;

    // Fade's hook for every screen FM opens. True: held out of sight until Outlier's page is there.
    public static bool Opened(VisualElement element)
    {
        if (element == null || !Wanted) return false;
        _held = _ours = false;
        if (Watch.Opened(element, el => { _shown = false; _held = Fade.Hold(el, Ready, HoldCap, 0.14f); }) is { } p) { _ours = true; Notice(p); }
        return _held;
    }
    private static bool Ready() => _broken || _shown || (_ours ? !Stage.On && _found == null : !Watch.Waiting);

    // From the watch or the census. True: the page is Outlier's, false: FM's (CompLeaders then has its place under the table)
    public static bool Notice(VisualElement block)
    {
        if (block == null || !Wanted) return false;
        if (!Ours(block)) { if (_strange++ < 4) Note($"FM's table block stands where none is known: {Path(block)}: FM's page shown"); return false; }
        if (_left != null && _left.Pointer == block.Pointer && _left.panel != null) return false;
        if (Stage.On && Stage.Found.Pointer == block.Pointer || _found != null && _found.Pointer == block.Pointer) return true;
        if (ClubStage.CardOf(block) == null) return false;
        Drop();
        _found = block; _left = null; _openedAt = Time.realtimeSinceStartup; _shown = false;
        return true;
    }

    private static void Drop()
    {
        Stage.Leave();
        if (_next != null) { _next.End(); _next = null; }
        _r?.End(); _r = null;                          // the facts of the kept ones stay
        _found = null; _goneAt = -1f; _built = -1; _shown = false; _linkTries = 0; _linkAt = 0;
    }

    private static void LeaveToFm(string why)
    {
        var f = _found ?? Stage.Found;
        Drop();
        _left = f;
        Note(why);
        try { if (f?.panel != null && Settings.On("LeagueLeaders")) CompLeaders.Notice(f); } catch { }
    }

    public static void NewSave() { Drop(); Watch.Drop(); Seen.Clear(); _left = null; _sym = null; _factor = 1; }

    public static void Stale() { _stale = true; }

    public static void Tick(float now)
    {
        if (_broken) return;
        try
        {
            if (Watch.Look(now) is { } p) { _ours = true; Notice(p); }
            if (_found != null) Page(now);
            else if (Stage.On) { Live(now); MatchLink.Look(now); }
        }
        catch (Exception e)
        {
            // a fault costs the page it came on; the third in a row, this page for the session
            _broken = ++_faults >= ClubStage.MaxFaults;
            string said = $"{(_broken ? "off for this session" : "this page left to FM")}: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}";
            if (_r != null) Seen.Remove(_r);
            try { LeaveToFm(said); } catch { }
        }
    }

    private static void Page(float now)
    {
        if (_found.panel == null) { if (now - _openedAt > 2f) Drop(); return; }
        var card = ClubStage.CardOf(_found);
        if (card == null) { Drop(); return; }
        if (!ClubStage.Room(card, CompSitePlan.MinW, CompSitePlan.MinH, out float w, out float h, out float k)) { if (now - _openedAt > 3f) LeaveToFm("FM's page has no size: left as it is"); return; }
        if (!CompSitePlan.Fits(w, h)) { if (now - _openedAt > 0.1f) LeaveToFm($"the page is {w:0} x {h:0}, Outlier's needs {CompSitePlan.MinW:0} x {CompSitePlan.MinH:0}: FM's shown"); return; }
        var comp = Fm.Context(_found, "comp", out _, true);
        if (comp?.Get() == null) { if (now - _openedAt > 1f) LeaveToFm("no competition behind the page: FM's shown"); return; }
        if (!ClubOurs.Who(now)) return;
        var found = _found;
        if (!Stage.Mount(found, card, w, h, k)) { LeaveToFm("FM's page is not made as expected: left as it is"); return; }
        _found = null;
        Begin(Fm.Rewrap(comp), now);
        Live(now);
    }

    private static bool Same(TypedValue a, TypedValue b)
    {
        var (kind, no) = ClubAsk.Record(a);
        if (kind >= 0 && ClubAsk.Record(b) is { Kind: >= 0 } other) return other == (kind, no);
        try { return a.Equals(b); } catch { return true; }
    }

    private static void Begin(TypedValue comp, float now)
    {
        if (_next != null) { _next.End(); _next = null; }
        _r?.End();
        _stale = false; _built = -1; _linkTries = 0; _linkAt = 0;
        var known = Seen.FirstOrDefault(r => Same(r.Comp, comp));
        if (known != null) { _r = known; _next = Start(comp, now); }
        else _r = Start(comp, now);
    }

    private static void Keep(Reading r)
    {
        Seen.RemoveAll(x => x == r || Same(x.Comp, r.Comp)); Seen.Add(r);
        while (Seen.Count > Kept) Seen.RemoveAt(0);
    }

    private static void Live(float now)
    {
        if (Stage.Card.panel == null)
        {
            // FM may bring the same page back: it stands as it was for a while
            if (_goneAt < 0) _goneAt = now; else if (now - _goneAt > Gone) Drop();
            return;
        }
        if (Stage.Found.panel == null) { Drop(); return; }     // FM made the page's parts anew: the census finds them
        if (_goneAt >= 0)
        {
            _goneAt = -1f; _look = 0; _openedAt = now;
            if (_r != null && _next == null) _next = Start(_r.Comp, now);
        }
        if (now >= _look)
        {
            _look = now + Every;
            // the same page for another competition, or another size
            var comp = Fm.Context(Stage.Found, "comp", out _, true);
            if (comp?.Get() != null && _r != null && !Same(comp, _r.Comp)) { _openedAt = now; Begin(Fm.Rewrap(comp), now); }
            if (ClubStage.Room(Stage.Card, CompSitePlan.MinW, CompSitePlan.MinH, out float w, out float h, out float k) && Stage.Other(w, h, k, 0.5f))
            {
                if (!CompSitePlan.Fits(w, h)) { LeaveToFm($"the page became {w:0} x {h:0}: FM's shown"); return; }
                Stage.W = w; Stage.H = h; Stage.K = k; _built = -1;
            }
        }
        if (_r == null) return;
        if (_stale && _next == null && _r.Final && ClubStage.Showing(Stage.Card)) { _stale = false; _next = Start(_r.Comp, now); }
        var on = _next ?? _r;
        // a page known from before is drawn first, then read again
        if (!on.A.Empty && (_shown || on == _r)) on.A.Pump(Idle.ForPage(4));
        Follow(on, now);
        // a second reading that FM says nothing to costs nothing: what is drawn stays
        if (on == _next && !on.Unbegun && on.Type is not (1 or 3) && No(on, now) != null) { _next.End(); _next = on = null; }
        if (on != null && No(on, now) is { } why) { Seen.Remove(_r); LeaveToFm($"{(on.F.Comp.Is ? on.F.Comp.Name : "a competition")}: {why}: FM's page shown"); return; }
        if (_next is { Final: true })
        {
            // the round and the tab chosen stay; no answers this time: what is drawn stays
            if (!CompSitePlan.Can(_next.F)) _next.End();
            else
            {
                _next.F.ShowBosses = _r.F.ShowBosses;
                foreach (var l in _r.F.Links) _next.F.Links.Add(l);
                if (_r.Chosen != _r.Current && _r.Chosen >= 0 && _next.Rounds.FindIndex(q => q.R.Name == _r.Rounds[_r.Chosen].R.Name) is >= 0 and var at) { _next.Chosen = at; Ask(_next, at); }
                _linkTries = 0; _linkAt = 0;
                if (_r != _next) _r.End();
                _r = _next; Keep(_r); _built = -1;
            }
            _next = null;
        }
        Links(now);
        Paint(now);
    }

    // Why the page is not one Outlier draws; null: it is, or it is not known yet
    private static string No(Reading r, float now)
    {
        if (r.Unbegun) return "a cup that has not begun";
        if (r.Type is 1 or 3) return "in its group stage, or none yet";
        if (r.Type < 0 && now - r.From > StageBy) return $"FM named no stage of it (not answered: {r.A.Missing})";
        return r.Final && !CompSitePlan.Can(r.F) && r == _r ? $"neither a table nor ties (stage of kind {r.Type}, {r.F.Table.Count} teams, {r.Rounds.Count} rounds; not answered: {r.A.Missing})" : null;
    }

    // ---- what is asked ------------------------------------------------------------------------------------------------------------------------------

    // The league's own Overview has transfers and awards, a cup's has not
    private static bool League_ => Behind?.name == "ActiveNoParent";

    private static ClubAsk.Place PlaceOf(TypedValue comp, TypedValue year, params (string, TypedValue)[] more) =>
        ClubAsk.PlaceOf(null, ClubOurs.Team, year, null, null, more.Append(("comp", comp)).Append(("competition", comp)).ToArray());

    private static Reading Start(TypedValue comp, float now)
    {
        var r = new Reading { Comp = comp, From = now };
        var f = r.F; var a = r.A; var c = comp;
        f.League = League_;
        a.At = r.At = PlaceOf(c, null, ("number", TypedValue.Create(10)));
        f.Comp.Ref = c.Get();
        a.Named(c, "", f.Comp, 2);
        a.Named(c, "Nation", r.Nation, 3);
        a.Text(c, "ContinentOrWorld.Name", s => r.World = s);
        a.Text(c, "Continent.Name", s => r.Continent = s, false);
        a.Ask(c, "IsInternational", v => r.International = ClubAsk.Yes(v), false);
        a.Named(c, "Holder.Club", r.HoldClub, 1); a.Named(c, "Holder.Nation", r.HoldNation, 3, false);
        a.Text(c, "ReputationScope.DisplayString", s => f.Reputation = s);
        a.Num(c, "NumberOfTeams", n => f.Teams = n > 0 ? Sheet.N(n) : "");
        var cols = new uint?[2];
        void Colour(int i, string path) => a.Ask(c, path, v => { cols[i] = ClubAsk.Colour(v); f.Colour = cols[0] ?? cols[1]; });
        Colour(0, "SecondaryColor"); Colour(1, "PrimaryColor");
        if (f.League) a.Num(c, "CurrentReputationPosition", n => r.Rep = n);
        else
        {
            a.Ask(c, "HasStarted", v => r.Unbegun = ClubAsk.Str(v) != "" && !ClubAsk.Yes(v));
            a.Text(c, "FinalVenue.Name", s => r.Venue = s);
            a.List(c, "Hosts", rows =>
            {
                var names = rows.Select(_ => "").ToArray();
                for (int i = 0; i < rows.Count; i++) { int at = i; a.Text(rows[i], "Name", s => { names[at] = s; r.Hosts = string.Join(", ", names.Where(x => x != "")); }, false); }
            }, false, most: 4);
        }
        a.Ask(c, "TeamEntryInfo.PropertyValue", v => r.Enters = ClubAsk.Yes(v), false);
        a.Words(c, "TeamEntryInfo.DisplayValue", s => r.Entry = s, false);
        if (ClubOurs.Team != null) a.Named(ClubOurs.Team, "", f.Us);
        Fm.Once("game.CurrentGameDate", v => { try { f.Today = ClubRead.Day(v?.AsString() ?? ""); a.Version++; } catch { } });

        string[] stages = { "CurrentStageAllowGroupStage", "CurrentStage", "DefaultCreatedStage.Stage" };
        for (int i = 0; i < stages.Length; i++)
        {
            int rank = i;
            a.Ask(c, stages[i], v => { if (r.Picked || rank >= r.Rank || v.Get() == null) return; r.Rank = rank; r.Stage = Fm.Rewrap(v); if (rank == 0) Pick(r); });
        }
        Figures(r);
        Games(r, 0, "PreviousFixtures"); Games(r, 1, "CurrentFixtures");
        News(r);
        if (f.League)
        {
            a.Num(c, "TransfersTotalNumberInWindow", n => f.DealsN = Sheet.N(n));
            a.Num(c, "TransfersTotalSpentInWindow", n => r.SpentN = n);
            a.Num(c, "TransferWindowData.TransferWindowStatus", n => r.Status = n);
            a.Num(c, "TransferWindowData.TransferWindowDaysRemaining", n => r.Days = n);
            a.List(c, "TransfersTeamActivityList", rows =>
            {
                f.DealsIn = true; f.Deals.Clear();
                foreach (var row in rows)
                {
                    var d = new CompDeals();
                    f.Deals.Add(d);
                    Team(r.A, row, "Team", d.Team);      // (the rows are FM's TransferActivityTeamActivityReference)
                    Num(r.A, row, "TransferWindowIncomingPlayers", n => d.In = (int)n);
                    Num(r.A, row, "TransferWindowOutgoingPlayers", n => d.Out = (int)n);
                    Num(r.A, row, "TransferWindowNetCash", n => d.Net = n);
                }
            }, most: 26);
        }
        return r;
    }

    // What came along with FM's row is taken from it, anything else is asked for: a table of 36 is 500 asks fewer that way
    private static void Get(ClubAsk a, TypedValue row, string name, Action<TypedValue> sink)
    {
        try
        {
            if (row.Get()?.TryCast<Record>() is { } rec && Charts.Id(name) is var id && rec.ContainsKey(id) && rec[id] is { } v && (v.AsString() ?? "") != "") { sink(v); a.Version++; return; }
        }
        catch { }
        a.Ask(row, name, sink);
    }
    private static void Num(ClubAsk a, TypedValue row, string name, Action<double> sink) => Get(a, row, name, v => { double d = ClubAsk.Number(v); if (!double.IsNaN(d)) sink(d); });
    private static void Whole(ClubAsk a, TypedValue row, string name, Action<string> sink) => Num(a, row, name, n => sink(n.ToString("0", Sheet.Inv)));

    private static void Team(ClubAsk a, TypedValue row, string path, Named n, bool counts = true)
    {
        a.Named(row, path, n, 0, counts);
        a.Text(row, path + ".ShortName", s => n.Brief = s, false);
    }

    // The stage the page is about: its table, or its round of ties
    private static void Pick(Reading r)
    {
        if (r.Picked || r.Stage == null) return;
        r.Picked = true;
        var a = r.A; var f = r.F; var s = r.Stage;
        a.Text(s, "Name", x => r.StageName = x);
        a.Text(s, "StageName", x => { if (r.StageName == "") r.StageName = x; }, false);
        a.Num(s, "StageType", n =>
        {
            if (r.Type >= 0) return;
            r.Type = (int)n;
            if (r.Type == 2)
            {
                a.List(s, "LeagueTable", rows => { f.Table.Clear(); foreach (var row in rows) f.Table.Add(Row(r.A, row)); }, most: 64);
                a.List(s, "LeagueTableColorGroups", rows =>
                {
                    f.Zones.Clear();
                    foreach (var row in rows) { var z = new CompZone(); f.Zones.Add(z); Num(r.A, row, "LeagueTableColorGroupId", v => z.Id = (int)v); a.Text(row, "ShortName", x => z.Name = x); }
                }, most: 12);
            }
            else if (r.Type == 0)
            {
                f.Knockout = true;
                Stages(r, "CreatedStages", r.Made); Stages(r, "AllStages", r.All);
            }
        });
    }

    internal static CompRow Row(ClubAsk a, TypedValue row)
    {
        var q = new CompRow();
        Team(a, row, "Team", q.Team);
        Num(a, row, "TablePosition", n => q.Pos = (int)n);
        Num(a, row, "LeagueTableArrowState", n => q.Move = (sbyte)(n == 0 ? 1 : n == 2 ? -1 : 0));
        Num(a, row, "LeagueTableColorGroupId", n => q.Zone = (int)n);
        Whole(a, row, "LeagueGamesPlayed", s => q.Played = s); Whole(a, row, "LeagueGamesWon", s => q.Won = s); Whole(a, row, "LeagueGamesDrawn", s => q.Drawn = s); Whole(a, row, "LeagueGamesLost", s => q.Lost = s);
        Whole(a, row, "LeagueGoalsFor", s => q.For = s); Whole(a, row, "LeagueGoalsAgainst", s => q.Against = s); Whole(a, row, "LeagueGoalDifference", s => q.Diff = s); Whole(a, row, "LeaguePoints", s => q.Points = s);
        return q;
    }

    // ---- rounds and ties ---------------------------------------------------------------------------------------------------------------------------------

    private static void Stages(Reading r, string list, List<Round> into) => r.A.List(r.Comp, list, rows =>
    {
        into.Clear();
        foreach (var row in rows)
        {
            var q = new Round { Src = row };
            into.Add(q);
            r.A.Text(row, "Stage.Name", s => q.Inner = s, false); r.A.Text(row, "Name", s => q.Name = s, false);
            r.A.Num(row, "Stage.StageType", n => q.Type2 = n, false); r.A.Num(row, "StageType", n => q.Type = n, false);
            foreach (string pre in new[] { "Stage.", "" })
            {
                r.A.Num(row, pre + "CupTieCount", n => q.R.Count = (int)n, false);
                r.A.Text(row, pre + "DrawDateString", s => q.First = s, false);
            }
        }
    }, most: 24);

    // The strip's rounds: FM's whole list where it names them, else those that have been drawn; the page's own always among them
    private const string Unnamed = "This round";
    private static void Order(Reading r)
    {
        static string Of(Round q) => q.Inner != "" ? q.Inner : q.Name;
        var from = r.All.Count(q => Of(q) != "") >= r.Made.Count(q => Of(q) != "") ? r.All : r.Made;
        var o = new List<Round>();
        foreach (var q in from)
        {
            q.Pre = q.Inner != "" ? "Stage." : "";
            double kind = q.Inner != "" ? q.Type2 : q.Type;
            if (Of(q) == "" || !double.IsNaN(kind) && kind != 0 || o.Any(x => Of(x) == Of(q))) continue;
            q.R.Name = Of(q);
            o.Add(q);
        }
        int at = o.FindIndex(q => Of(q) == r.StageName);
        if (at < 0) { o.Add(new Round { Src = r.Stage, Name = r.StageName, R = new CompRound { Name = r.StageName == "" ? Unnamed : r.StageName } }); at = o.Count - 1; }
        else { o[at].Src = r.Stage; o[at].Pre = ""; }
        r.Rounds.Clear(); r.Rounds.AddRange(o);
        r.Current = r.Chosen = at;
        if (_pages < 6) Note($"{r.F.Comp.Name}: {o.Count} rounds ({string.Join(", ", o.Select(q => q.R.Name))}), at {o[at].R.Name}; FM's lists {r.All.Count} and {r.Made.Count}");
        Ask(r, at);
    }

    private static void Ask(Reading r, int at)
    {
        if (at < 0 || at >= r.Rounds.Count || r.Rounds[at].Asked) return;
        var q = r.Rounds[at];
        q.Asked = true;
        var a = r.A; var ties = r.Ties[q.R] = new List<Tie>();
        Read(a, q.Src, q.Pre + "CupTies", ties, () => q.R.In = true);
    }

    // The ties of a stage of FM's, for its own page too (CompTable)
    internal static void Read(ClubAsk a, TypedValue stage, string path, List<Tie> ties, Action come) => a.List(stage, path, rows =>
    {
        come(); ties.Clear();
        foreach (var row in rows)
        {
            var t = new Tie();
            ties.Add(t);
            Team(a, row, "HomeTeam.Team", t.T.Home, false); Team(a, row, "AwayTeam.Team", t.T.Away, false);
            a.Text(row, "HomeTeam.PreviousStage.Name", s => t.HomeFrom = s, false); a.Text(row, "AwayTeam.PreviousStage.Name", s => t.AwayFrom = s, false);
            a.Ask(row, "ShowTeamDivisions", v =>
            {
                if (t.Divisions || !ClubAsk.Yes(v)) return;
                t.Divisions = true;
                Team(a, row, "HomeTeam.Team.Division", t.HomeDiv, false); Team(a, row, "AwayTeam.Team.Division", t.AwayDiv, false);
            }, false);
            a.Ask(row, "ShowTeamNations", v =>
            {
                if (t.Nations || !ClubAsk.Yes(v)) return;
                t.Nations = true;
                a.Named(row, "HomeTeam.Team.Nation", t.HomeNat, 3, false); a.Named(row, "AwayTeam.Team.Nation", t.AwayNat, 3, false);
            }, false);
            a.Num(row, "ScoreType", n =>
            {
                bool was = t.T.Over; t.T.Over = n != 0;
                if (t.T.Over && !was) a.Ask(row, "Fixture.ResultLinkable", v => t.T.Link = MatchLinkRule.Of(v.AsString()), false);
            });
            a.Num(row, "HomeScore", n => t.H = n, false); a.Num(row, "AwayScore", n => t.A = n, false);
            a.Ask(row, "DisplayAggregateScore", v => t.Agg = ClubAsk.Yes(v), false);
            a.Num(row, "AggregateHomeScore", n => t.AggH = n, false); a.Num(row, "AggregateAwayScore", n => t.AggA = n, false);
            a.Text(row, "HomeResultType", s => t.PensH = s.Trim().Equals("p", StringComparison.OrdinalIgnoreCase), false); a.Text(row, "AwayResultType", s => t.PensA = s.Trim().Equals("p", StringComparison.OrdinalIgnoreCase), false);
            a.Ask(row, "Fixture.FixtureDate", v => t.Day = ClubRead.Day(ClubAsk.Str(v)), false);
            a.Text(row, "Fixture.KickoffTime", s => t.Time = s, false);
        }
    }, most: 64);

    // What follows for one tie from FM's answers. False: neither side is known
    internal static bool Whole(Tie t, CompFacts f)
    {
        var o = t.T;
        // a side not known yet: the round it comes from
        if (!o.Home.Is && t.HomeFrom != "") o.Home.Name = o.Home.Raw = t.HomeFrom;
        if (!o.Away.Is && t.AwayFrom != "") o.Away.Name = o.Away.Raw = t.AwayFrom;
        if (!o.Home.Is && !o.Away.Is) return false;
        o.HomeOf = t.Divisions ? t.HomeDiv : t.HomeNat; o.AwayOf = t.Divisions ? t.AwayDiv : t.AwayNat;
        o.HomeIsOurs = f.IsUs(o.Home); o.Ours = o.HomeIsOurs || f.IsUs(o.Away);
        if (t.Day != "") { o.Day = t.Day; o.Time = t.Time; }
        // FM gives a tie no match of its own before it is played (0.15's log: no day for any of 27): the competition's fixtures have it
        else if (!o.Over) CompSitePlan.Dated(o, f.Games);
        if (o.Over) (o.Main, o.Under, o.Won) = CompSitePlan.Decided(t.H, t.A, t.Agg, t.AggH, t.AggA, t.PensH, t.PensA);
        else (o.Main, o.Under) = o.Time != "" ? (o.Time, CompSitePlan.Date(o.Day)) : o.Day != "" ? (CompSitePlan.Date(o.Day), "") : ("v", "");
        return true;
    }

    private static void Rounds(Reading r)
    {
        var f = r.F;
        f.Rounds.Clear();
        for (int i = 0; i < r.Rounds.Count; i++)
        {
            var q = r.Rounds[i]; var ties = r.Ties.TryGetValue(q.R, out var l) ? l : null;
            q.R.Ties.Clear();
            if (ties != null) foreach (var t in ties)
            {
                var o = t.T;
                if (!Whole(t, f)) continue;
                q.R.Ties.Add(o);
            }
            if (q.R.Ties.Count > 0) q.R.Count = q.R.Ties.Count;
            // FM names no round of some cups (the KNVB Beker in 0.15): their matches do
            if (q.R.Name == Unnamed && (r.StageName != "" ? r.StageName : CompSitePlan.Called(q.R.Ties, f.Games)) is { Length: > 0 } called) q.R.Name = called;
            q.R.Over = q.R.Ties.Count > 0 ? q.R.Ties.All(t => t.Over) : i < r.Current;
            string day = ties?.Where(t => !t.T.Over && t.Day != "").OrderBy(t => ClubRead.DayNumber(t.Day)).Select(t => CompSitePlan.Date(t.Day)).FirstOrDefault() ?? (q.First == "" ? "" : "draw " + CompSitePlan.Date(q.First));
            q.R.Said = i == r.Rounds.Count - 1 && r.Venue != "" ? day == "" ? r.Venue : $"{day}, {r.Venue}" : day;
            f.Rounds.Add(q.R);
        }
        f.Round = Math.Max(0, r.Chosen);
    }

    // ---- figures, matches, news ------------------------------------------------------------------------------------------------------------------------------------

    private static readonly (int Type, string Title)[] Men = { (2, "Goals"), (5, "Assists"), (27, "Average rating"), (12, "Player of the match"), (20, "Clean sheets") };
    private static readonly int[] TeamTypes = { 15, 28, 54, 55, 24, 25, 41, 16 };

    private static void Figures(Reading r)
    {
        var a = r.A; var f = r.F;
        ClubAsk.Place At(int type) => PlaceOf(r.Comp, null, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(-1)));
        foreach (var (type, title) in Men)
        {
            var l = new CompList { Title = title, Aside = f.Players.Count == 0 ? "Players" : "" };
            f.Players.Add(l);
            var at = At(type);
            // FM's own heading of the figure it gives (its own lists show it): should the number stand for another one, the list says which
            a.Text(r.Comp, "PlayerStats.StatValueHeaderLong", s => { r.Heads[type] = s; if (!s.Equals(title, StringComparison.OrdinalIgnoreCase) && s != "") l.Title = s; }, false, at);
            a.List(r.Comp, "PlayerStats.Players", rows =>
            {
                l.In = true; l.Rows.Clear();
                foreach (var row in rows)
                {
                    var q = new CompLead();
                    l.Rows.Add(q);
                    a.Named(row, "Player", q.Who, 0, true, at);
                    a.Text(row, "StatValue", s => { q.Value = s; if (type == 27 && double.TryParse(s, System.Globalization.NumberStyles.Float, Sheet.Inv, out double d)) q.Rating = d; }, true, at);
                }
            }, true, at, 3);
        }
        foreach (int type in TeamTypes)
        {
            var g = new Figure { Type = type };
            r.Teams.Add(g);
            var at = At(type);
            a.Text(r.Comp, "TeamStats.StatValueHeaderLong", s => g.Head = s, true, at);
            a.List(r.Comp, "TeamStats.Teams", rows =>
            {
                g.L.In = true; g.L.Rows.Clear();
                foreach (var row in rows)
                {
                    var q = new CompLead { Team = true };
                    g.L.Rows.Add(q);
                    a.Named(row, "Team", q.Who, 0, true, at); a.Text(row, "Team.ShortName", s => q.Who.Brief = s, false, at);
                    a.Text(row, "StatValue.DisplayValue", s => q.Value = s, true, at);
                }
            }, true, at, type == 55 && f.League ? 40 : 3);   // FM has the most expected against first: the least is at the other end
        }
    }

    private static void Games(Reading r, int k, string list) => r.A.List(r.Comp, list, rows =>
    {
        r.F.GamesIn = r.GamesIn[k] = true;
        r.Games[k].Clear();
        foreach (var row in rows) r.Games[k].Add(Match(r.A, row));
    }, most: 18);

    internal static CompGame Match(ClubAsk a, TypedValue row)
    {
        var g = new CompGame(); double h = double.NaN, w = double.NaN;
        void Score() { if (!double.IsNaN(h) && !double.IsNaN(w)) g.Score = $"{h:0} - {w:0}"; }
        Team(a, row, "HomeTeam", g.Home); Team(a, row, "AwayTeam", g.Away);
        a.Ask(row, "FixtureDate", v => g.Day = ClubRead.Day(ClubAsk.Str(v)));
        a.Text(row, "KickoffTime", s => g.Time = s, false);
        a.Ask(row, "HasFinalResult", v =>
        {
            if (g.Over || !ClubAsk.Yes(v)) { g.Over = ClubAsk.Yes(v); return; }
            g.Over = true;
            a.Ask(row, "ResultLinkable", l => g.Link = MatchLinkRule.Of(l.AsString()), false);
        });
        a.Num(row, "HomeScore", n => { h = n; Score(); }, false); a.Num(row, "AwayScore", n => { w = n; Score(); }, false);
        a.Num(row, "MatchdayNumber", n => g.No = (int)n, false);
        a.Text(row, "StageName", s => g.Round = s, false);
        return g;
    }

    private static void News(Reading r)
    {
        if (ClubOurs.Human != null) Stories(r.A, ClubOurs.Human, "HumanCompetitionStories", r.F.News, 5, () => r.F.NewsIn = true, true);
    }

    // One of FM's lists of news, for the Continue pop-up too
    // each: what else a page wants to know of a story (the news after a match)
    internal static void Stories(ClubAsk a, TypedValue human, string path, List<CompStory> into, int most, Action come = null, bool counts = false, Action<CompStory, TypedValue> each = null)
    {
        a.List(human, path, rows =>
        {
            come?.Invoke(); into.Clear();
            foreach (var row in rows) { var s = new CompStory(); into.Add(s); Story(a, row, s, counts); each?.Invoke(s, row); }
        }, counts, most: most);
    }

    internal static void Story(ClubAsk a, TypedValue row, CompStory s, bool counts = false)
    {
        a.Words(row, "NewsTitleString", x => s.Title = x, counts);
        a.Text(row, "NewsItemAgeRoundedString", x => s.Age = x, false);
        // who it is about: FM's own picture is made of the same (a person; two sides; else a club, competition or nation)
        var pics = new Named[9];
        void Take()
        {
            s.Face = pics[0].Is ? pics[0] : pics[1];
            var two = pics[2].Is && pics[3].Is;
            s.One = two ? pics[2] : pics[4].Is ? pics[4] : pics[5].Is ? pics[5] : pics[6].Is ? pics[6] : pics[7];
            s.Two = two ? pics[3] : pics[4].Is && pics[8].Is ? pics[8] : new();
        }
        string[] paths = { "MediaNewsData.Person", "MediaNewsData.PrimaryPerson", "MediaNewsData.HomeTeam", "MediaNewsData.AwayTeam", "MediaNewsData.PrimaryClub", "BackgroundImageData.Club", "BackgroundImageData.Competition", "BackgroundImageData.Nation", "MediaNewsData.SecondaryClub" };
        byte[] kinds = { 0, 0, 0, 0, 1, 1, 2, 3, 1 };
        for (int i = 0; i < 9; i++) pics[i] = new Named();
        for (int i = 0; i < 9; i++)
        {
            var n = pics[i];
            n.Kind = kinds[i];
            a.Ask(row, paths[i], v => n.Ref = v.Get(), false);
            a.Ask(row, paths[i] + ".Name", v => { string raw = v.AsString() ?? "", name = ClubRead.Said(Fm.Text(raw)); if (name == "") return; n.Raw = raw; n.Name = name; Take(); }, false);
        }
        a.Ask(row, "BackgroundImageData.Competition.SecondaryColor", v => s.Colour ??= ClubAsk.Colour(v), false);
        a.Ask(row, "BackgroundImageData.Club.TitlebarBackgroundColour", v => s.Colour = ClubAsk.Colour(v) ?? s.Colour, false);
    }

    private static void Bosses(Reading r)
    {
        var a = r.A; var f = r.F;
        if (r.F.BossesIn || r.Next == float.MaxValue) return;
        r.Next = float.MaxValue;                       // asked once, when the tab is first opened
        a.List(r.Comp, "ManagerMovementList", rows =>
        {
            f.BossesIn = true; f.Bosses.Clear();
            foreach (var row in rows)
            {
                var b = new CompBoss();
                f.Bosses.Add(b);
                a.Named(row, "NewManager", b.New, 0, false); a.Named(row, "OldManager", b.Old, 0, false); Team(r.A, row, "Team", b.Team, false);
                a.Ask(row, "Date", v => b.Day = CompSitePlan.Date(ClubRead.Day(ClubAsk.Str(v))), false);
            }
        }, false, most: 8);
    }

    // ---- what follows from the answers ------------------------------------------------------------------------------------------------------------------------------------

    private static void Follow(Reading r, float now)
    {
        if (!r.Picked && r.Stage != null && (r.Rank == 0 || now - r.From > PickBy)) Pick(r);
        if (r.Type == 0 && r.A.Empty && r.Rounds.Count < 2)
        {
            int named = r.All.Concat(r.Made).Count(q => q.Inner != "" || q.Name != "");
            if (named != r.Named) { r.Named = named; r.NamedAt = now; }
            if (named > r.Listed && r.StageName != "" && now - r.NamedAt > 0.05f || r.Rounds.Count == 0 && now - r.From > FirstAt * 2) { r.Listed = named; Order(r); }
        }
        if (r.Type == 0 && r.Rounds.Count > 0 && r.A.Empty)
        {
            // a late round leaves room for those before it
            int from = r.Chosen, at = from; var shown = new List<int>();
            while (at >= 0 && r.Rounds[at].Asked && r.Rounds[at].R.In && r.Ties.TryGetValue(r.Rounds[at].R, out var l)) { shown.Add(l.Count); at--; }
            if (at >= 0 && at < from && !r.Rounds[at].Asked && CompSitePlan.Room(shown)) Ask(r, at);
        }
        // FM's two lists are of one day each (0.14 showed a Friday's one match as all there was next): its strip of scores has the days around
        if (!r.MoreGames && !r.Final && r.A.Empty && (r.GamesIn[0] && r.GamesIn[1] || now - r.From > FirstAt / 2))
        {
            r.MoreGames = true;
            if (r.Type != 0) Games(r, 2, "LatestFixturesAndResults");
        }
        Per90(r, now);
        if (r.F.ShowBosses) Bosses(r);
        if (r.Final) return;
        // all that was asked is in, but not yet all there is to ask: the stage first, then its rounds, then the round's ties
        bool known = r.Type >= 0 && (r.Type != 0 || r.Rounds.Count > 0 && r.Rounds[r.Current].R.In);
        if (!known && now - r.From < StageBy) return;
        if (!r.A.Settled(now, r.F.Comp.Is && known, Cap)) return;
        r.Final = r.F.Settled = true; r.A.Version++;
        Whole(r);
        if (r == _r) Keep(r);
        if (_pages < 10) Note($"{r.F.Comp.Name}: all in after {(now - r.From) * 1000:0} ms ({r.A.Count} asks; stage '{r.StageName}' of kind {r.Type}; {r.F.Table.Count} teams, zones {string.Join(", ", r.F.Zones.Select(z => z.Id + " " + z.Name))}; {r.F.Games.Count} matches; players' {string.Join(", ", r.Heads.Select(h => h.Key + " " + h.Value))}; team figures {string.Join(", ", r.Teams.Select(g => g.Type + " " + g.Head))}; {r.F.Deals.Count} clubs' transfers; {r.F.News.Count} stories; not answered: {r.A.Missing})");
    }

    // The best a 90 in your own division, from Outlier's league read
    private static void Per90(Reading r, float now)
    {
        if (!r.F.League || !r.F.Comp.Is || !League.Ready || r.Reads == League.Reads || !LeagueLeaders.SameCompetition(r.F.Comp.Name, League.Competition)) return;
        var with = CompLeaders.Firsts(true, now); var without = CompLeaders.Firsts(false, now);
        if (with == null || without == null) return;
        r.Reads = League.Reads;
        r.F.Per90.Clear();
        if (with.Count + without.Count > 0)
            foreach (var (title, rows) in new[] { ("In possession", with), ("Out of possession", without) })
            {
                var l = new CompList { Title = title, Aside = "per 90, all competitions", In = true };
                r.F.Per90.Add(l);
                foreach (var (label, value, who) in rows)
                {
                    var q = new CompLead { Label = label, Value = LeagueLeaders.Rate(value) };
                    q.Who.Name = q.Who.Raw = who.Name;
                    l.Rows.Add(q);
                    if (who.Src != null) r.A.Named(who.Src, "", q.Who, 0, false);
                }
            }
        r.A.Version++;
    }

    // From the answers to what the page says
    private static void Whole(Reading r)
    {
        var f = r.F;
        f.Holder = r.HoldNation.Is && (r.International || !r.HoldClub.Is) ? r.HoldNation : r.HoldClub;
        f.Place = r.Nation.Is ? r.Nation : new Named(r.World);
        string land = r.Continent != "" ? r.Continent : r.Nation.Is && r.World != r.Nation.Name ? r.World : "";
        f.Ranking = r.Rep > 0 ? LeagueGraph.Ordinal((int)r.Rep) + (land == "" ? "" : " in " + land) : "";
        f.Final = r.Venue; f.Hosts = r.Hosts;
        f.Yours = r.Enters ? CompSitePlan.Entry(r.Entry) : "";
        f.TableTitle = f.League || r.StageName == "" ? "Table" : r.StageName;
        f.Table.RemoveAll(q => f.Settled && !q.Team.Is);
        foreach (var q in f.Table) q.Ours = f.IsUs(q.Team);
        if (f.Table.All(q => q.Pos > 0)) f.Table.Sort((x, y) => x.Pos.CompareTo(y.Pos));
        else for (int i = 0; i < f.Table.Count; i++) if (f.Table[i].Pos <= 0) f.Table[i].Pos = i + 1;
        f.Games.Clear(); f.Games.AddRange(CompSitePlan.Once(r.Games.SelectMany(g => g)));
        if (f.Knockout) Rounds(r);        // (the ties' days are among the matches)
        string ours = League.TeamKey(f.Us.Name);
        foreach (var l in f.Players.Concat(f.Per90)) foreach (var q in l.Rows)
            q.Ours = ours != "" && q.Who.Is && League.ByName.TryGetValue(q.Who.Name.ToLowerInvariant(), out var k) && League.TeamKey(k.Team ?? "") == ours;
        Lists(r);
        Money(r);
    }

    private static void Lists(Reading r)
    {
        var f = r.F; var by = new Figure[6];
        foreach (var g in r.Teams)
        {
            var (place, title, _) = CompSitePlan.TeamFigure(g.Head);
            // a heading not in English: FM's numbers for the figures the drawing has
            if (place < 0 && g.Head != "" && f.Settled && r.Teams.All(x => CompSitePlan.TeamFigure(x.Head).Place < 0)) { place = Array.IndexOf(TeamTypes, g.Type); title = g.Head; if (place > 4) place = -1; }
            if (place < 0 || by[place] != null) continue;
            by[place] = g; g.L.Title = title;
            foreach (var q in g.L.Rows) q.Ours = f.IsUs(q.Who);
        }
        f.Clubs.Clear();
        foreach (var g in by.Take(5)) if (g != null) { var l = new CompList { Title = g.L.Title, Aside = f.Clubs.Count == 0 ? "Teams" : "", In = g.L.In }; l.Rows.AddRange(g.L.Rows.Take(3)); f.Clubs.Add(l); }
        f.Best = null;
        if (f.Per90.Count == 0) return;
        f.Best = new CompList { Title = "Teams", In = r.Teams.Any(g => g.L.In) };
        foreach (int i in new[] { 0, 5, 1, 2, 3 })
            if (by[i] != null && (i == 3 ? CompSitePlan.Least(by[i].L.Rows, f.Table.Count) : by[i].L.Rows.FirstOrDefault(q => q.Who.Is)) is { } first)
                f.Best.Rows.Add(new CompLead { Team = true, Who = first.Who, Value = first.Value, Ours = first.Ours, Label = CompSitePlan.TeamFigure(by[i].Head) is { Label: not "" } t ? t.Label : by[i].Head });
    }

    // FM's numbers are pounds; its own texts on the page behind say what they are in the currency shown
    private static void Money(Reading r)
    {
        var f = r.F;
        if (!f.League) return;
        string spent = Shown("TotalSpentText"), net = Shown("NetSpentText");
        if (spent != "" && r.SpentN > 0)
        {
            var (sym, value, _) = ContractPlan.ParseMoney(spent);
            double k = ContractPlan.Factor(r.SpentN, value);
            if (!double.IsNaN(k) && sym != null) { _factor = (float)k; _sym = sym; }
        }
        string Said(double v) => TransferPlan.Money(Math.Abs(v) * _factor, _sym ?? "\u00a3");
        f.Spent = spent != "" ? spent : double.IsNaN(r.SpentN) ? "-" : Said(r.SpentN);
        f.Net = net != "" ? CompSitePlan.Minus(net) : f.Deals.Count > 0 && f.Deals.All(d => !double.IsNaN(d.Net)) ? (f.Deals.Sum(d => d.Net) < 0 ? "-" : "") + Said(f.Deals.Sum(d => d.Net)) : "-";
        if (f.DealsN == "") f.DealsN = "-";
        f.Shut = r.Status != 1;
        f.Window = r.Status switch { 0 => "Closed", 1 => "Open", 2 => "Restricted", _ => "" };
        f.WindowSaid = f.Window == "" ? "" : r.Days > 0 ? $"{r.Days:0} {(r.Days == 1 ? "day" : "days")} left" : "Window";
        foreach (var d in f.Deals) { d.Ours = f.IsUs(d.Team); d.NetSaid = double.IsNaN(d.Net) ? "" : (d.Net < 0 ? "-" : "") + Said(d.Net); }
        foreach (var b in f.Bosses) b.Ours = f.IsUs(b.Team);
    }
    private static string Shown(string name) { try { return Fm.Text(Behind?.Q(name, (string)null)?.TryCast<TextElement>()?.text ?? "").Trim(); } catch { return ""; } }

    // ---- FM's own ways on ------------------------------------------------------------------------------------------------------------------------------------------------------

    // The block FM's page is made of
    private static VisualElement Behind => Column(Stage.Found)?.hierarchy.parent;

    private static readonly (string To, string[] In)[] Ways =
    {
        ("stages", new[] { "LeagueTable" }), ("awards", new[] { "TeamOfTheWeek" }), ("stats", new[] { "PlayerStats", "CompetitionStats", "TeamStatsVar", "Stats" }),
        ("fixtures", new[] { "Fixtures", "CompetitionSiteFixtures" }), ("news", new[] { "CompNews" }),
    };

    private static SIButton Way(string to)
    {
        var way = Ways.FirstOrDefault(w => w.To == to);
        if (way.In == null) return null;
        foreach (string name in way.In)
        {
            if (Heading(Behind?.Q(name, (string)null)) is { } b) return b;
            // one of the tiles beside the block: a neighbour of something the block stands in
            for (var e = Behind; e != null && e.Pointer != Stage.Card.Pointer; e = e.hierarchy.parent)
            {
                var row = e.hierarchy.parent;
                for (int i = 0; row != null && i < row.hierarchy.childCount && i < 24; i++)
                    if (row.hierarchy[i] is { } c && c.Pointer != e.Pointer && (c.name ?? "").Contains(name) && Heading(c) is { } hit) return hit;
            }
        }
        return null;
    }
    // Else FM's own tab over the page. A league's and a cup's have the same first five: Overview, Stages, Fixtures, News, Stats
    private static bool Tab(string to, bool press)
    {
        var (name, at) = to switch { "stages" => ("Stages", 1), "fixtures" => ("Fixtures", 2), "news" => ("News", 3), "stats" => ("Stats", 4), _ => ("", -1) };
        return at > 0 && (press ? Rail.PressTab(name, at) : Rail.HasTab(name, at));
    }
    // FM's heading of a part, which opens the page behind it
    private static SIButton Heading(VisualElement e) =>
        e == null ? null : e.Q("title-link-button", (string)null)?.TryCast<SIButton>() ?? e.Q((string)null, "buttons-button-tertiary-default")?.TryCast<SIButton>();

    // Looked for a few times while FM fills its page: a link is shown once FM's own is there
    private static void Links(float now)
    {
        if (now < _linkAt || _linkTries > 12) return;
        _linkAt = now + (_linkTries++ < 6 ? 0.15f : 0.6f);
        bool more = false;
        foreach (var (to, _) in Ways) if ((to != "awards" || _r.F.League) && !_r.F.Links.Contains(to) && (Way(to) != null || Tab(to, false))) more |= _r.F.Links.Add(to);
        if (_r.F.News.Any(s => !s.Opens && s.Title != "") && (_r.F.Links.Contains("news") || Behind?.Q("StoriesList", (string)null)?.Q((string)null, "news-button") != null)) { foreach (var s in _r.F.News) s.Opens = true; more = true; }
        if (more) _r.A.Version++;
        if (_linkTries == 12 && _pages < 6) Note($"FM's links found: {string.Join(", ", _r.F.Links)}; its stories {(_r.F.News.Any(s => s.Opens) ? "open" : "have no buttons")}");
    }

    private static void Clicked(string what)
    {
        if (_r == null || !Stage.On) return;
        try
        {
            if (MatchLink.Clicked(what, Stage.View.Root)) return;
            string arg = what.Substring(what.IndexOf(':') + 1);
            if (what.StartsWith("go:")) { if (Way(arg) is { } b) b.Submit(); else if (!Tab(arg, true)) Note($"FM's link to {arg} not found"); return; }
            if (what.StartsWith("news:"))
            {
                if (!int.TryParse(arg, out int i) || i < 0 || i >= _r.F.News.Count) return;
                var b = OppReport.Button(Behind?.Q("CompNews", (string)null), _r.F.News[i].Title, 0) ?? Way("news");
                if (b == null) Note("FM's button for the story not found"); else b.Submit();
                return;
            }
            if (what.StartsWith("tab:"))
            {
                bool on = arg == "bosses";
                _r.F.ShowBosses = on; if (_next != null) _next.F.ShowBosses = on;
                if (on) Bosses(_r);
            }
            else if (what.StartsWith("round:") && int.TryParse(arg, out int at) && at >= 0 && at < _r.Rounds.Count) { _r.Chosen = at; Ask(_r, at); }
            _built = -1;
        }
        catch (Exception e) { Note($"{what}: {Hover.FirstLine(e.Message)}"); }
    }

    // ---- on screen --------------------------------------------------------------------------------------------------------------------------------------------------------------------

    private static void Paint(float now)
    {
        // what the page is comes first (a table or ties); then nothing is drawn of the first answers until they are in, or it is time
        if (!_r.Final && (!CompSitePlan.Can(_r.F) && !(_r.F.Knockout && _r.Rounds.Count > 0) || !_shown && now - _r.From < FirstAt)) { if (_r.A.Empty && _r.Type == 0) Whole(_r); return; }
        // the asks of a round just opened, or of a tab: sent and followed although the reading is over
        if (_next != null && !_r.A.Empty) _r.A.Pump(Idle.ForPage(2));
        if (_built != _r.A.Version && !Stage.View.Busy && (_built < 0 || now - _drawnAt >= Pause))
        {
            _built = _r.A.Version; _drawnAt = now;
            Whole(_r);
            Stage.View.Show(CompSitePlan.Build(_r.F, Stage.W, Stage.H));
        }
        if (!Stage.View.Pump(_shown ? 1.5 : 5) || _shown) return;
        _shown = true; _faults = 0;
        if (_pages++ < 10) Note($"{_r.F.Comp.Name}: shown {(now - _openedAt) * 1000:0} ms after FM's page, {Stage.W:0} x {Stage.H:0}, {Stage.View.Made} elements{(_held ? "" : ", in view")} ({(_r.Final ? "all in" : "still open: " + _r.A.Missing)})");
    }
}
