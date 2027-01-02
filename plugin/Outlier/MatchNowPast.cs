using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A match that is over, asked of FM for its report (MatchPast.cs): the same facts as those of a match being played, so that the same drawings show them, but asked
// once, and of a fixture: FM calls it `fixture` on that page and knows no `match` there. The two are another type to FM, so "match" is never set beside these asks.
//
// What only FM's own elements can say (both passing maps, momentum, the chances added up) stands out of sight beside FM's report (matchdata.py, #OlrPast) and is read off them;
// where that isn't there, off FM's own tiles under ours. The thirds are read off FM's own tile.
// How much FM keeps of a match differs: nothing here is waited for in vain, and what doesn't come has no panel (MatchGrid.PastPlan).
internal static partial class MatchNow
{
    internal sealed class PastRead
    {
        private const string Of = "matchreport"; private const float Enough = 1.6f;          // after that what FM has said so far is written down as it is

        private sealed class One
        {
            public List<PastMan> Men = new(); public List<PastPlace> Places = new(); public Pulse Rest; public ClubAsk Rows, Eleven; public readonly double[] Figures = Enumerable.Repeat(double.NaN, PastRule.Figures.Length).ToArray();
            public readonly List<List<NowEvent>> Told = new() { new(), new() }; public List<PastRow> Short = new(), Long = new(); public int Seen = -1, Areas, Looks; public double Pens = double.NaN; public string Boss = "";
        }
        internal readonly Match M; internal readonly PastFacts F = new(); internal readonly TypedValue V; internal bool Known, Settled;
        private readonly One[] _s = { new(), new() }; private readonly Page _p; private readonly VisualElement _fm; private readonly float _from; private FMActionZonesPanel _zones;
        private readonly List<NowEvent> _both = new(); private readonly List<string> _spot = new();      // _spot: who scored in a shoot-out
        private double _homeN = double.NaN, _awayN = double.NaN, _sumH = double.NaN, _sumA = double.NaN; private bool _second, _toldAll, _noShots; private string _result = "", _best = ""; private TypedValue _star;
        private int _heard = -1, _chances = -1; private float _bookAt, _zonesAt, _shotsAt; private static GridState _state;
        private void Note(string s) => Out.Line($"{Of}: {s}");

        internal PastRead(TypedValue fixture, VisualElement panel, VisualElement fm, float now)
        {
            V = fixture; _from = now; _fm = fm; M = new Match { V = fixture, From = now, Ours = ClubOurs.Team, Past = true, Playing = false }; M.Book = new NowBook(M.F); M.Stage = new StageRead(M); M.F.Minute = 90; M.F.NoTable = true; M.F.Wait = "Loading";
            // the choices of its tables stay from one report to the next, and are another matter than those of a match being played
            _state ??= new GridState(); _state.Begins(); _state.Wide[0] = _state.Wide[1] = ""; M.Stage.F.Grid = _state; F.Report.Stage = M.Stage.F; F.Report.Settled = false; _p = new Page { Panel = panel, From = now, Shown = true };
            var a = M.A; a.At = M.At = ClubAsk.PlaceOf(null, M.Ours, null, null, null, ("fixture", fixture));
            a.Ask(fixture, "HomeTeam", v => { if (v.Get() != null) M.S[0].Team ??= Fm.Rewrap(v); }); a.Ask(fixture, "AwayTeam", v => { if (v.Get() != null) M.S[1].Team ??= Fm.Rewrap(v); });
            a.Num(fixture, "HomeScore", n => { _homeN = n; Other("score"); }); a.Num(fixture, "AwayScore", n => { _awayN = n; Other("score"); }); a.Text(fixture, "Result", x => { _result = x; Other("score"); }, false);
        }
        private void Other(params string[] parts) => M.Mark(parts);

        private static TypedValue Side(bool home) => TypedValue.Create(home);

        // Both teams known: the rest
        private void Sides()
        {
            M.Sides = true; var f = M.F; var a = M.A; try { if (M.Ours != null) f.OursHome = !M.Ours.Equals(M.S[1].Team); } catch { }
            foreach (bool home in new[] { true, false })
            {
                int i = home ? 0 : 1; var s = M.S[i]; var one = _s[i]; var d = f.Of(home); var other = M.S[1 - i].Team; string which = home ? "Home" : "Away"; M.Stage.F.Side(home).Team = d.Team;
                var at = s.At = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("ishometeam", Side(home)), ("oppoteam", other), ("fixture", V));
                a.Named(s.Team, "", d.Team, 0, true, at); a.Text(s.Team, "ShortName", x => { d.Team.Brief = x; Other(MatchGrid.PastParts); }, false, at); a.Text(s.Team, "Name", _ => Other(MatchGrid.PastParts), true, at);
                a.Ask(V, "KitShirtStyle", k =>
                {
                    if (k.Get() == null) return; var kit = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("kittype", Fm.Rewrap(k)), ("oppoteam", other), ("fixture", V));
                    a.Ask(s.Team, "KitForMatch.TextBackgroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.One) { d.One = c; Coloured(M, home); Other(MatchGrid.PastParts); } }, false, kit); a.Ask(s.Team, "KitForMatch.ForegroundColour", x => { if (ClubAsk.Colour(x) is { } c && c != d.Two) { d.Two = c; Other(MatchGrid.PastParts); } }, false, kit);
                }, false, at);
                a.Text(V, which + "TeamManager.Name", x => { one.Boss = x; if (home) F.HomeBoss = x; else F.AwayBoss = x; Other("score"); }, false, at);
                a.List(V, "PlayerMatchStats", l => Men(one, s, l), true, at, 30);
                a.List(V, "PastMatchPlayerTacticData", l => Eleven(one, s, l), true, ClubAsk.PlaceOf(null, s.Team, null, true, null, ("ishometeam", Side(home)), ("fixture", V)), 30);
                // what happened to the side: FM has it in several lists, and which of them it keeps for how long nobody has seen
                var kinds = ClubAsk.PlaceOf(null, s.Team, null, null, null, ("ishometeam", Side(home)), ("oppoteam", other), ("fixture", V), ("showalleventtypes", Side(true)));
                a.List(V, $"Incidents{which}Team", l => Told(one.Told[0], l, home), false, kinds, 80); a.List(V, "TeamIncidents", l => Told(one.Told[1], l, home), false, at, 80); a.List(V, which + "EventInfos", l => { if (l.Count > 0 || one.Short.Count == 0) one.Short = Brief(l); }, false, at, 40); a.List(V, which + "EventInfosLong", l => { if (l.Count > 0 || one.Long.Count == 0) one.Long = Brief(l); }, false, at, 60);
                a.List(V, $"HeatMap{which}TeamPlayerList", l => { if (l.Count > 0) Listed(M, s, l); }, false, at, 40);
                for (int n = 0; n < PastRule.Figures.Length; n++) { int k = n; a.Num(V, "Stats." + PastRule.Figures[k].Path, x => { one.Figures[k] = x; int j = Array.FindIndex(NowRule.Stats, q => q.Path == PastRule.Figures[k].Path); if (j >= 0) d.S[j] = x; Other("stats"); }, true, at); }
                for (int n = 0; n < LastMatchPlan.Cells.Length; n++)
                {
                    int k = n; string cell = $"{which}ShotMap.ShotLocationPitch.{NowRule.Cell(k)}.";
                    a.Num(V, cell + "SubjectStatValue", x => { d.Shots[k] = ((int)x, d.Shots[k].Xg); if (!d.Told[k]) { d.Told[k] = true; one.Areas++; } Other("shots"); }, false, at); a.Num(V, cell + "XgValue", x => { d.Shots[k] = (d.Shots[k].N, x); Other("shots"); }, false, at);
                }
                a.Num(V, $"PenaltyShootoutIncidents.PenaltyShootout{which}Score", x => { one.Pens = x; Other("score"); }, false, at);
            }
            a.Ask(V, "HasChalkboardData", v => { if (v.Get() == null) return; F.Graphs = ClubAsk.Yes(v); Other(MatchGrid.PastParts); }, false);
            a.List(V, "Incidents", l => Told(_both, l, true), false, M.At, 120);
            a.Ask(V, "FixtureDate", v => { F.Day = PastRule.Day(ClubRead.Day(ClubAsk.Str(v))); Other("score"); }); a.Text(V, "Stadium.Name", x => { if (F.Ground == "") F.Ground = x; Other("score"); }, false); a.Text(V, "Stadium.NameForComp", x => { if (x != "") F.Ground = x; Other("score"); }, false);
            a.Text(V, "Weather.WeatherWindDescriptionString", x => { F.Weather = NowRule.Plain(x); Other("score"); }, false); a.Num(V, "Attendance", n => { F.Crowd = PastRule.Crowd(n); Other("score"); }, false);
            a.Num(V, "AggregateHomeScore", n => _sumH = n, false); a.Num(V, "AggregateAwayScore", n => _sumA = n, false); a.Ask(V, "IsSecondLeg", v => { _second = ClubAsk.Yes(v); Other("score"); }, false);
            a.Ask(V, "PlayerOfTheMatch", v => { if (v.Get() != null) { _star = Fm.Rewrap(v); Other("star"); } }, false); foreach (string path in new[] { "PlayerOfTheMatch.Name", "PlayerOfTheMatch.Player.Name" }) a.Text(V, path, x => { _best = x; Other("star"); }, false); a.Num(V, "PlayerOfTheMatchRating", n => { F.Report.StarMark = NowRule.Mark(n); Other("star"); }, false);
        }

        // All who played: PlayerMatchStatsReference, with every figure at once, as nothing of it changes any more
        private void Men(One one, SideOf s, List<TypedValue> l)
        {
            if (l.Count == 0 && one.Men.Count > 0) return; one.Rest?.End(); one.Rows?.End(); var a = one.Rows = new ClubAsk(Of) { At = s.At, Stays = true }; var u = one.Rest = new Pulse(Of, "everybody's figures", 60f, s.At) { Quick = false, Silent = true }; var men = one.Men = new();
            foreach (var row in l)
            {
                var m = new PastMan { S = Man(a, u, row) }; men.Add(m); for (int i = NowRule.Row; i < NowRule.Count; i++) { int k = i; u.Num(row, NowRule.Paths[k], n => m.S.V[k] = n); }
                a.Num(row, "IncidentType", n => m.What = n, false); a.Num(row, "MatchTime", n => m.At = n, false);
            }
        }
        // The eleven FM shows on its two pitches: PastMatchTacticPlayerReference
        private void Eleven(One one, SideOf s, List<TypedValue> l)
        {
            if (l.Count == 0 && one.Places.Count > 0) return; one.Eleven?.End(); var a = one.Eleven = new ClubAsk(Of) { At = s.At, Stays = true }; var all = one.Places = new();
            foreach (var row in l)
            {
                var p = new PastPlace(); all.Add(p); a.Num(row, "SquadNumber", n => p.No = (int)n); a.Ask(row, "Position", v => p.Pos = Placed(v)); a.Num(row, "PositionRole", n => p.Role = n, false); a.Num(row, "MatchRating", n => p.Mark = n, false);
            }
        }
        // home: whose list it is; the list of both says true for all, and is parted by the names later
        private void Told(List<NowEvent> into, List<TypedValue> rows, bool home)
        {
            into.Clear(); if (ReferenceEquals(into, _both)) _spot.Clear(); foreach (var row in rows)
            {
                var e = new NowEvent { Home = home, Minute = -1 }; bool ours = ReferenceEquals(into, _both);
                M.A.Num(row, "IncidentType", n =>
                {
                    if (NowRule.Kind((int)n) is { } k) { e.Kind = k; if (!into.Contains(e)) into.Add(e); }
                    if (ours && n == 7) M.A.Text(row, "Player.ShirtName", x => _spot.Add(x), false);
                }, false);
                M.A.Text(row, "TimeString", x => e.Minute = NowRule.Minute(x), false); M.A.Text(row, "Player.ShirtName", x => e.Who = x, false); M.A.Text(row, "Player2.ShirtName", x => e.Second = x, false);
            }
        }
        private List<PastRow> Brief(List<TypedValue> rows)
        {
            var l = new List<PastRow>(); foreach (var row in rows)
            {
                var e = new PastRow(); l.Add(e); M.A.Num(row, "EventType", n => e.Kind = (int)n, false); M.A.Text(row, "TimeString", x => e.When = x, false);
                M.A.Text(row, "Player.ShirtName", x => e.Who = x, false); M.A.Text(row, "Player2.ShirtName", x => e.Second = x, false);
            }
            return l;
        }

        // ---- every frame ------------------------------------------------------------------------------------------------------------------------------------------

        internal void Tick(float now, long until, string open)
        {
            M.A.Pump(until); if (M.Work.Count > 0) Made(M); if (!M.Sides) { if (M.S[0].Team != null && M.S[1].Team != null) Sides(); return; }
            if (M.Stage.Tick(now, until) && M.Stage.Hued) { M.Stage.Hued = false; Other(MatchGrid.PastParts); }
            int heard = M.A.Version; bool all = M.A.AllIn;
            for (int i = 0; i < 2; i++)
            {
                var one = _s[i]; one.Rows?.Pump(until); one.Eleven?.Pump(until); one.Rest?.Tick(now, until, 1, "", true); M.S[i].Heat.Who?.Pump(until);
                all &= one.Rows is { AllIn: true } && one.Eleven is not { AllIn: false } && one.Rest is { Rounds: > 0 }; heard += (one.Rows?.Version ?? 0) + (one.Eleven?.Version ?? 0) + (one.Rest?.Version ?? 0);
            }
            if (heard != _heard && now >= _bookAt) { _heard = heard; _bookAt = now + (Known ? 0.4f : 0.05f); Write(all || now - _from > Enough); }
            Heat(M, now); Maps(M); Read(now); Shots(now);
            if (M.ChancesAt != _chances) { _chances = M.ChancesAt; F.Report.Chances.Clear(); F.Report.Chances.AddRange(M.Chances); Other("race"); }
            if (open.StartsWith("man:", StringComparison.Ordinal) && M.F.Man(open[4..]) is { } man) Drawn(M, man);
            // shown as soon as all but the graphs is in; where FM has graphs their places are kept, and they come into them (0.52 and 0.53 waited for them all: 1.6 s each time)
            float age = now - _from; bool told = all && M.F.Known && F.Report.Score != "" && _heard == heard; if (told && !_told) { _told = true; Note($"told after {age * 1000:0} ms; FM {(F.Graphs switch { true => "has its graphs", false => "has no graphs loaded", _ => "hasn't said whether it has graphs" })}"); }
            if (!Settled && PastRule.Over(F, told, Drawings(), age)) { Settled = F.Report.Settled = true; M.F.Wait = "No data for this match"; Note($"{(Drawings() ? "all graphs are in" : "no more graphs are waited for")} after {age * 1000:0} ms"); Other(MatchGrid.PastParts); }
            Known = M.F.Known && F.Report.Score != "" && PastRule.Ready(F, _told, age) || now - _from > 3 && F.Report.Score != "" && M.F.Home.Team.Is && M.F.Away.Team.Is;
            if (!_toldAll && now - _from > 6) { _toldAll = true; Tell(); }
        }
        private bool _told; private bool Drawings() => M.F.Home.Net != null && M.F.Away.Net != null && M.F.Momentum.Count > 0 && F.Report.Chances.Count > 1;

        private void Write(bool enough)
        {
            var n = M.F; var names = new HashSet<string>[2];
            for (int i = 0; i < 2; i++)
            {
                var one = _s[i]; bool home = i == 0; names[i] = one.Men.Select(m => PastRule.Says(m.S)).Where(x => x != "").ToHashSet(); if (one.Men.Count == 0 || one.Men.Any(m => m.S.No <= 0) && !enough) continue;
                var (began, unsaid) = PastRule.Sort(one.Men, one.Places); M.Book.Whole(home, one.Men.Select(m => m.S).ToList(), began, unsaid); var d = n.Of(home); n.Known |= d.Men.Count > 0;
                foreach (var p in one.Places) if (RoleNames.Short(p.Role) is { } role && d.Men.Find(m => m.No == p.No) is { } man) (man.Role, man.RoleId) = (role, p.Role);
            }
            for (int i = 0; i < 2; i++)
            {
                bool home = i == 0; var one = _s[i]; var its = _s[1 - i]; var all = new List<List<NowEvent>>(one.Told) { PastRule.Of(home, _both, names[i], names[1 - i]), PastRule.Each(home, one.Short, its.Short, names[i], names[1 - i]), PastRule.Each(home, one.Long, its.Long, names[i], names[1 - i]) };
                var told = PastRule.Fullest(all); told.AddRange(PastRule.Marked(home, one.Men, told)); M.Book.Told(home, told);
            }
            M.Book.Events(); n.Extra = PastRule.Length(n.Events, n.MomentumAt.Length > 0 && n.Momentum.Count > 0 ? n.MomentumAt[^1] : 0) > 90; n.Minute = n.Extra ? 120 : 90;
            PastRule.Put(F, _s[0].Figures, _s[1].Figures); F.Sum = PastRule.Sum(_sumH, _sumA, _second);
            // FM's score; without one the goals that are known, and only once FM has had its time
            string score = BreakRule.Score(_homeN, _awayN); if (score == "" && enough) score = _result.Contains('-') && _result.Length < 12 ? _result : BreakRule.Score(_homeN, _awayN, n); if (score != "") F.Report.Score = score;
            if (_s[0].Pens >= 0 && _s[1].Pens >= 0) F.Report.Pens = ((int)_s[0].Pens, (int)_s[1].Pens); if (F.Report.Pens == null && _spot.Count > 0 && names[0] != null && names[1] != null) F.Report.Pens = (_spot.Count(x => names[0].Contains(x)), _spot.Count(x => !names[0].Contains(x) && names[1].Contains(x)));
            if (F.Report.Pens == null && _s.Any(o => o.Short.Exists(r => r.Kind == 4))) F.Report.Pens = (_s[0].Short.Count(r => r.Kind == 4), _s[1].Short.Count(r => r.Kind == 4));
            var men = n.Home.Men.Concat(n.Home.Rest).Concat(n.Away.Men).Concat(n.Away.Rest).ToList(); var star = ClubAsk.Record(_star); F.Report.Star = (_best != "" ? men.Find(x => x.P.Name == _best) : null) ?? (star.Kind >= 0 ? men.Find(x => x.Who is TypedValue who && ClubAsk.Record(who) == star) : null);
            Other("score", "hteam", "ateam", "hshape", "ashape", "events", "best", "star", "stats", "mom");
        }

        // The shots one by one, from what the areas and the players have; in one go, once FM has answered for the areas it is going to
        private void Shots(float now)
        {
            if (_noShots || now < _shotsAt || !M.F.Known) return; _shotsAt = now + 0.3f; bool late = now - _from > Enough;
            for (int i = 0; i < 2; i++)
            {
                var one = _s[i]; var d = M.F.Of(i == 0); if (one.Areas == 0 || !late && one.Areas < LastMatchPlan.Cells.Length || one.Seen == one.Areas && one.Looks > 12) continue;
                if (one.Seen != one.Areas) { one.Seen = one.Areas; one.Looks = 0; d.Log = new ShotLog(); } one.Looks++;
                try { if (d.Log.Look(M.F.Minute, d.Shots, d.Told, d.Men.Concat(d.Rest).ToList(), x => M.F.Events.Where(e => e.Home == (i == 0) && e.Kind is NowKind.Goal or NowKind.Pen && e.Who == x.Says).Select(e => e.Minute).ToList())) Other("shots"); } catch (Exception e) { _noShots = true; Note("shots: " + Hover.FirstLine(e.Message)); return; }
            }
            if (ShotSpots.Past(M.F)) Other("shots");
        }

        // What stands on FM's own elements
        private void Read(float now)
        {
            var p = _p; if (p.Fm?.panel == null && now >= p.NextFind)
            {
                p.NextFind = now + 0.1f; p.Fm = p.Panel.Q("OlrPast", (string)null); p.Renew = null; bool own = p.Fm != null; if (!own && now - p.From < 1f) return;
                for (int i = 0; i < 2; i++) p.Net[i] = p.Fm?.Q($"OlrNowPass{i}", (string)null)?.TryCast<FMPassMapPanel>(); p.Fm ??= _fm;
                p.Mom = MatchNow.First(p.Fm, e => e.TryCast<FMMatchMomentumChart>() != null)?.TryCast<FMMatchMomentumChart>(); p.Xg = MatchNow.First(p.Fm, e => e.TryCast<FMXGMatchStoryChart>() != null)?.TryCast<FMXGMatchStoryChart>();
                Note($"{(own ? "our own part" : "FM's report")} is there after {(now - p.From) * 1000:0} ms (passing {(p.Net[0] != null && p.Net[1] != null ? "yes" : "no")}, momentum {(p.Mom != null ? "yes" : "no")}, chances {(p.Xg != null ? "yes" : "no")})");
            }
            if (p.Fm?.panel == null || now < p.NextRead) return; p.NextRead = now + (now - _from < 12 ? 0.25f : 3f);
            if (p.Mom?.m_matchMomentumData is { _size: > 0 } list && list._items is { } a && M.F.Minute < 120) { int n = Math.Min(list._size, a.Length); var at = new int[n]; for (int i = 0; i < n; i++) at[i] = a[i]._MatchTime_k__BackingField; if (NowRule.Stretches(at) is { Length: > 0 } when && when[^1] > 100) { M.F.Minute = 120; M.F.Extra = true; } }
            Momentum(p, M); for (int i = 0; i < 2; i++) Passing(p, M, i, now); Chances(p, M);
            if (now < _zonesAt || !double.IsNaN(F.Zones[0])) return; _zonesAt = now + 0.3f;
            // by the name of FM's tile: First looks 24 elements deep, and FM's grid may go deeper (0.52: no zones, even with the graphs loaded)
            if (_zones?.panel == null) { _zones = MatchNow.First(_fm.Q("action-zones-map-4x6", (string)null), e => e.TryCast<FMActionZonesPanel>() != null)?.TryCast<FMActionZonesPanel>(); if (_zones != null) Note($"FM's action zones are there after {(now - _from) * 1000:0} ms"); }
            if (_zones != null) { PastRule.Thirds(F, LastMatch.ThirdsOf(_zones.m_homeDataRef), LastMatch.ThirdsOf(_zones.m_awayDataRef)); if (!double.IsNaN(F.Zones[0])) Other("zones", "best"); }
        }

        // What has come since, by the page's own parts
        internal void News(HashSet<string> into)
        {
            foreach (string k in M.New)
                switch (k)
                {
                    case "band": foreach (string q in new[] { "mom", "race", "events" }) into.Add(q); break; case "shots": foreach (string q in new[] { "hshots", "ashots", "hwide", "awide" }) into.Add(q); break;
                    case "pitch": foreach (string q in new[] { "hteam", "ateam", "hshape", "ashape", "hnet", "anet", "hheat", "aheat", "hwide", "awide" }) into.Add(q); break;
                    default: into.Add(k); break;
                }
            M.New.Clear();
        }

        // For the log, once: what FM keeps of such a match, which no run has seen yet
        private void Tell()
        {
            string No(double v) => double.IsNaN(v) ? "-" : v.ToString("0.##", Sheet.Inv); var n = M.F;
            Note($"FM says: {n.Home.Team.Name} {No(_homeN)} - {No(_awayN)} {n.Away.Team.Name} (\"{_result}\"{(F.Report.Pens is { } pens ? $", penalties {pens.Home}-{pens.Away}" : "")}{(F.Sum != "" ? ", " + F.Sum : "")}), \"{F.Day}\" at \"{F.Ground}\", {F.Figures.Count} figures, {n.Momentum.Count} stretches of momentum, {F.Report.Chances.Count} steps of chances, zones {string.Join("/", F.Zones.Select(No))} and {string.Join("/", F.Theirs.Select(No))}, best \"{_best}\" {No(F.Report.StarMark)}: {F.Report.Star?.Says ?? "nobody here"}");
            foreach (bool home in new[] { true, false })
            {
                var one = _s[home ? 0 : 1]; var d = n.Of(home);
                Note($"{(home ? "home" : "away")}: {one.Men.Count} players, {one.Places.Count} in FM's line-up ({string.Join(" ", one.Places.Select(p => $"{p.No}:{NowRule.Place(p.Pos)}:{RoleNames.Short(p.Role) ?? No(p.Role)}"))}), {d.Men.Count} began, {MatchGrid.Took(n, home).Count} played; incidents {string.Join(" ", one.Men.Where(m => m.What > 0).Select(m => $"{m.S.No}={No(m.What)}@{No(m.At)}"))}; lists {string.Join("/", one.Told.Select(l => l.Count))}, short [{Rows(one.Short)}], long [{Rows(one.Long)}], goals {n.Events.Count(e => e.Home == home && NowTable.Scores(e))} of {No(home ? _homeN : _awayN)}; passing {d.Net?.Men.Count ?? 0}, heat map {(d.Heat.Pic != null ? "yes" : d.Heat.None ? "none" : "no")}, shots in {one.Areas} places, {d.Shots.Sum(q => q.N)}");
            }
            Note($"both: {_both.Count} incidents, {n.Events.Count} on the page"); if (M.A.Missing is { Length: > 0 } gone && gone != "none") Note("without an answer: " + gone);
        }

        private static string Rows(List<PastRow> l) => string.Join(" ", l.Select(r => $"{r.Kind}@{r.When.Replace(" ", "")}{(r.Second != "" ? "+" : "")}"));

        internal void End() { M.End(); foreach (var one in _s) { one.Rows?.End(); one.Eleven?.End(); one.Rest?.End(); } }
    }
}
