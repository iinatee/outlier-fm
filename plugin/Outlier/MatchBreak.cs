using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The reports at half-time and at full time (Nathan 24 Dec 2026 18:59: "Build all four as drawn", Fm Skin/screens/matchday-overhaul/breaks-v2).
// MatchGridBreak.cs draws them on the match page's own grid, BreakRule says what is on them, MatchTool how such a page stands over FM's.
//
//  * FM closes the page of the match and opens HalfTimeTeamReport or FullTimeTeamReport under its own bar, whose button goes on to the team talk: the
//    bar is FM's and stays as it is.
//  * The match is known already (MatchNow), and goes on being asked about from here. What only FM's elements can say stands beside FM's report and is read
//    there (MatchNow.Behind); what only a break needs is asked here, once.
//  * At half-time "Swap" opens FM's Tactics and makes the change there, as a press on that page does; Confirm is FM's.
//  * At full time all of it is kept for the interview, which comes when FM has closed the match and answers nothing about it any more (Kept).
// [Views] MatchBreaks. Log: "halftime:", "fulltime:".
internal sealed class MatchBreak : MatchTool
{
    private readonly bool _over;
    internal MatchBreak(bool over) : base(over ? "fulltime" : "halftime", "MatchBreaks", over ? "FullTimeTeamReport" : "HalfTimeTeamReport") { _over = over; }

    // What is known of one break; it stays while FM's Tactics lies over the page
    private sealed class State
    {
        public MatchNow.Match M; public readonly BreakFacts F = new(); public ClubAsk A, Hurt; public MatchShape.Side Side; public readonly List<BreakRule.Other> Others = new(); public readonly List<Game> Games = new(), Met = new();
        public double HomeN = double.NaN, AwayN = double.NaN, PensH = double.NaN, PensA = double.NaN; public string Day = "", Ground = "", Best = "", HurtOf = ""; public TypedValue Star; public int Heard = -1, Chances = -1, HeardHurt = -1; public string Plan = ""; public readonly Dictionary<string, string> Injury = new();
        public float From, LookAt; public bool Told; public SIButton Tactics;
        public string[] Wide;                                                    // which pitches stood open on the match page: they do again once the match goes on
        public void End() { A?.End(); Hurt?.End(); Side?.End(); if (Wide != null) Wide.CopyTo(F.Stage.Grid.Wide, 0); }
    }
    private State _s; private readonly HashSet<string> _news = new();
    internal static BreakFacts Kept { get; private set; }
    internal static BreakFacts Seen { get; private set; }                    // the break the team talk that follows is about: at half-time too
    internal static void Drop() => Kept = Seen = null;

    protected override string[] Parts => MatchGrid.BreakParts;
    protected override (float W, float H) Least => (MatchGrid.BreakW, MatchGrid.BreakH);
    protected override (float W, float H, float K, bool Smaller) Narrow => (MatchGrid.NeedW(MatchGrid.LeastSlim), MatchGrid.BreakH, MatchGrid.LeastK(MatchGrid.LeastSlim), false);
    protected override bool Beneath => true;
    protected override Func<float, float, bool, (float X, float Y, float W, float H)> CardSide => (w, h, home) => MatchGrid.BreakMan(w, h, home, _over);
    protected override float Above(VisualElement panel) { float up = MatchLift.Above(panel, Bar(panel), out string why); if (!float.IsNaN(up)) Note($"{why}: ours begins {up:0} over FM's page"); return up; }
    // the sides, and the score; the rest comes in on the page
    protected override bool Known => _s is { M.F.Known: true, F.Score: not "" };
    protected override Bx Draw(string part, float w, float h) => _s == null ? null : MatchGrid.BreakPart(_s.F, part, w, h);
    protected override void Forget() { _s?.End(); _s = null; }
    protected override void Closed(VisualElement panel) { MatchNow.Forget(panel); Forget(); }

    protected override VisualElement Content(VisualElement panel) => panel.Q(_over ? "FullTimeReport" : "HalfTimeReport", (string)null);

    // ---- what FM is asked ----------------------------------------------------------------------------------------------------------------------------------

    protected override bool Begin(MatchNow.Match m, float now)
    {
        if (_s?.M == m) return true;
        // FM has this report for any match that is over: one of the others looked at meanwhile stays FM's
        TypedValue own = null; try { own = Fm.Context(P.Cover, "match", out _, true); } catch { }
        if (own?.Get() != null && ClubAsk.Record(own) is { Kind: >= 0 } its && ClubAsk.Record(m.V) is { Kind: >= 0 } ours && its.Kind == ours.Kind && its != ours) { Give("it is of another match"); return false; }
        _s?.End(); var s = _s = new State { M = m, From = now }; var f = s.F; f.Stage = m.Stage.F; f.Over = _over; f.Settled = false; f.Score = ""; var wide = f.Stage.Grid.Wide; s.Wide = (string[])wide.Clone(); wide[0] = wide[1] = "";
        var a = s.A = new ClubAsk(Part) { At = ClubAsk.PlaceOf(null, m.Ours, null, null, null, ("match", m.V), ("fixture", m.V)), Stays = true };
        a.Num(m.V, "MatchHomeScore", n => s.HomeN = n); a.Num(m.V, "MatchAwayScore", n => s.AwayN = n); a.Text(m.V, "Stadium.Name", x => s.Ground = x); a.Ask(m.V, "FixtureDate", v => s.Day = ClubRead.Day(ClubAsk.Str(v)));
        // a cup tie has no table: how the two have done against each other stands there
        if (m.F.NoTable && f.Stage.Meetings.Count == 0)
        {
            var place = ClubAsk.PlaceOf(null, m.Ours, null, true, null, ("teamrequestingreport", m.Ours), ("match", m.V), ("previousamount", TypedValue.Create(12)), ("futureamount", TypedValue.Create(0)));
            a.List(m.V, $"{(m.F.OursHome ? "AwayTeam" : "HomeTeam")}.PreviousMeetings.PreviousMeetingsTeamFixtureList", rows => { s.Met.Clear(); foreach (var row in rows) s.Met.Add(HomeSite.Row(a, row)); }, false, place, 12);
        }
        if (!_over) { s.Side = new MatchShape.Side(m); return true; }
        a.Ask(m.V, "PlayerOfTheMatch", v => { if (v.Get() != null) s.Star = Fm.Rewrap(v); }); foreach (bool home in new[] { true, false }) a.Num(m.V, $"PenaltyShootoutIncidents.PenaltyShootout{(home ? "Home" : "Away")}Score", n => { if (home) s.PensH = n; else s.PensA = n; if (s.PensH >= 0 && s.PensA >= 0) f.Pens = ((int)s.PensH, (int)s.PensA); }, false);
        foreach (string path in new[] { "PlayerOfTheMatch.Name", "PlayerOfTheMatch.Player.Name" }) a.Text(m.V, path, x => s.Best = x, false); a.Num(m.V, "PlayerOfTheMatchRating", n => f.StarMark = NowRule.Mark(n), false);
        a.List(m.V, "MatchLatestScores", rows =>
        {
            s.Others.Clear();
            foreach (var row in rows)
            {
                var o = new BreakRule.Other(); s.Others.Add(o); a.Named(row, "HomeTeam", o.Home); a.Named(row, "AwayTeam", o.Away); a.Text(row, "HomeTeam.ShortName", x => o.Home.Brief = x, false); a.Text(row, "AwayTeam.ShortName", x => o.Away.Brief = x, false);
                a.Num(row, "HomeScore", n => o.HomeN = n, false); a.Num(row, "AwayScore", n => o.AwayN = n, false); a.Text(row, "Result", x => o.Result = x, false); a.Ask(row, "HasFinalResult", v => o.Final = ClubAsk.Yes(v), false); a.Ask(row, "IsFutureMatch", v => o.Ahead = ClubAsk.Yes(v), false);
            }
        }, false, null, 14);
        var ahead = ClubAsk.PlaceOf(null, m.Ours, null, true, null, ("previousamount", TypedValue.Create(0)), ("futureamount", TypedValue.Create(3)));
        a.List(m.Ours, "FixtureList", rows => { s.Games.Clear(); foreach (var row in rows) s.Games.Add(HomeSite.Row(a, row)); }, false, ahead, 5);
        return true;
    }

    // What the injury is, asked once for whoever is hurt
    private void Hurts(State s, IEnumerable<NowMan> ours)
    {
        var hurt = ours.Where(x => x.Hurt && x.Who is TypedValue).ToList(); string who = string.Join(" ", hurt.Select(x => x.No)); if (who == s.HurtOf) return;
        s.HurtOf = who; s.Hurt?.End(); s.HeardHurt = -1; if (hurt.Count == 0) { s.Hurt = null; return; }
        var a = s.Hurt = new ClubAsk(Part) { At = s.A.At, Stays = true }; foreach (var x in hurt) { string id = x.Id; a.Text((TypedValue)x.Who, "CurrentInjury.InjuryDescription", t => s.Injury[id] = t, false); }
    }

    protected override void Read(MatchNow.Match m, float now, long until)
    {
        var s = _s; var f = s.F; s.A.Pump(until); s.Hurt?.Pump(until); MatchNow.Behind(P.Panel, P.Cover, m, now, P.Shown);
        // Tactics or a page like it lies over this one: nothing of ours is to be seen above it
        if (P.Host != null) { Dark(); bool under = MatchNow.Covered; if (under != _under) { _under = under; P.Host.style.opacity = under ? 0 : StyleKeyword.Null; } }
        bool men = false, own = false; _news.Clear(); MatchNow.News(m, _news);
        foreach (string k in _news)
            switch (k)
            {
                case "band": Mark("mom", "race", "events", "line"); break; case "stats": Mark("stats", "race"); break; case "shots": Mark("hshots", "ashots", "hwide", "awide"); break; case "table": Mark("table"); break; case "scores": Mark("scores"); break;
                case "advice": Mark("advice"); break; case "squad": Mark("squad", "bench"); break;
                case "pitch": Mark("hteam", "ateam", "hshape", "ashape", "hnet", "anet", "hheat", "aheat", "squad", "bench", "events", "hwide", "awide"); men = true; break; case "best": case "watch": Mark("hteam", "ateam", "star", "stand", "squad", "bench"); men = true; break;
            }
        if (s.A.Version != s.Heard) { s.Heard = s.A.Version; own = men = true; }
        if (s.Hurt != null && s.Hurt.Version != s.HeardHurt) { s.HeardHurt = s.Hurt.Version; men = true; }
        if (m.ChancesAt != s.Chances) { s.Chances = m.ChancesAt; f.Chances.Clear(); f.Chances.AddRange(m.Chances.Count > 0 ? m.Chances : BreakRule.Followed(m.Grown) ? m.Grown : new()); Mark("race"); }
        if (s.Side != null && s.Side.Tick(now, until)) own = true;
        if (now >= s.LookAt) { s.LookAt = now + 1f; if (s.Side != null) { if (s.Tactics?.panel == null) s.Tactics = Tactics(); bool can = Pressable(s.Tactics); if (can != f.CanSwap) { f.CanSwap = can; own = true; } } }
        if (own || men || f.Score == "" && now - s.From > 1) Say(s, m);
        // whose page is open is lit in the lists; a panel that comes or goes moves its neighbours
        var g = f.Stage.Grid; string open = P.Card?.Open ?? ""; if (open != g.Open) { g.Open = open; Soon("hteam", "ateam", "squad", "bench"); }
        bool settled = f.Settled; f.Settled |= now - s.From > 1.5f || s.A.AllIn && f.Chances.Count > 1 && (m.F.Table.Count > 0 || m.F.NoTable); string plan = MatchGrid.Plan(f); if (plan != s.Plan || settled != f.Settled) { s.Plan = plan; Soon(Parts); }
        if (!s.Told && P.Shown && now - s.From > 4) Tell(s, m);
    }
    private bool _under;
    private static VisualElement Bar(VisualElement panel) { var top = panel; while (top.hierarchy.parent is { } up) top = up; return top.Q("ContinuePanel", (string)null); }

    // FM lets the stadium through round its report and under its bar: behind ours it is as dark as behind the match page's panels. A sheet under both, for as long
    // as ours is on the screen, and on to the match (Away)
    private VisualElement _dark; private bool _said;
    private void Dark()
    {
        if (P is not { Shown: true, Panel: { panel: not null } panel }) { Away(); return; }
        if (_dark?.panel != null) return; Rid(ref _dark); if (_after?.panel != null) { _dark = _after; _after = null; return; }
        VisualElement bar = Bar(panel), ours = panel; if (bar == null) return;
        // what holds the two, and which of them comes first in it
        for (; ours.hierarchy.parent is { } all; ours = all)
            for (var e = bar; e.hierarchy.parent is { } over; e = over)
            {
                if (over.Pointer != all.Pointer) continue; if (e.Pointer == ours.Pointer) return;
                _dark = new VisualElement { name = "olr-break-ground", pickingMode = PickingMode.Ignore }; var s = _dark.style; s.position = Position.Absolute; s.left = s.top = s.right = s.bottom = 0; s.overflow = Overflow.Hidden;
                all.hierarchy.Insert(Math.Min(all.hierarchy.IndexOf(ours), all.hierarchy.IndexOf(e)), _dark); MatchGround.Lend(_dark, all.worldBound.position);
                if (!_said) { _said = true; Note($"dark ground in #{all.name}, {all.worldBound.width:0} x {all.worldBound.height:0}"); } return;
            }
    }
    private static void Rid(ref VisualElement e) { if (e == null) return; try { e.RemoveFromHierarchy(); } catch { } e = null; }
    // The report has gone: the team talk comes next, and then the match. The ground stays as dark as it is on the way there, for as long as the talk stands, and goes
    // once the match page is there or nothing of ours has come (Ground, every frame). Where the report was given back to FM it goes at once
    private static VisualElement _after; private static float _afterAt;
    protected override void Away() { if (_dark == null) return; if (P is { Given: true }) { Rid(ref _dark); return; } Rid(ref _after); _after = _dark; _dark = null; _afterAt = Time.realtimeSinceStartup; }
    protected override void Left() => Away();
    internal static void Ground(float now) { MatchGround.Lending(now); if (_after == null) return; if (MatchDay.Talks) _afterAt = now; if (_after.panel == null || MatchNow.Up || now - _afterAt > 0.7f) Rid(ref _after); }

    private void Say(State s, MatchNow.Match m)
    {
        var f = s.F; var n = m.F; string score = s.A.AllIn || !double.IsNaN(s.HomeN + s.AwayN) || Time.realtimeSinceStartup - s.From > 1 ? BreakRule.Score(s.HomeN, s.AwayN, n) : ""; if (score != "") f.Score = score;
        f.Ground = s.Ground; f.When = BreakRule.When(m.Stage.F.League.Name, s.Ground, s.Day); f.Line = BreakRule.Line(f.Called, s.Ground, m.Stage.F.League.Name, s.Day); Mark("line", "events", "advice", "scores", "next");
        if (Known) Seen = f;
        // they come in row by row
        if (s.Met.Count > 0) { string us = n.Of(n.OursHome).Team.Name; foreach (var q in s.Met) q.Side(t => t == us); var met = s.Met.Where(q => q.Over && q.Opp.Is && q.Score != "").OrderByDescending(q => ClubRead.DayNumber(q.Day)).ToList(); if (met.Count > 0) { f.Stage.Meetings.Clear(); f.Stage.Meetings.AddRange(met); Mark("table"); } }
        if (!_over) { f.Changes.Clear(); if (s.Side.F.Known) f.Changes.AddRange(BreakRule.Changes(s.Side.F)); return; }
        var ours = n.Of(n.OursHome); var men = ours.Men.Concat(ours.Rest).ToList(); Hurts(s, men);
        var all = men.Concat(n.Of(!n.OursHome).Men).Concat(n.Of(!n.OursHome).Rest).ToList(); var star = ClubAsk.Record(s.Star); f.Star = (s.Best != "" ? all.Find(x => x.P.Name == s.Best) : null) ?? (star.Kind >= 0 ? all.Find(x => x.Who is TypedValue who && ClubAsk.Record(who) == star) : null);
        f.After.Clear(); f.After.AddRange(BreakRule.After(men, x => s.Injury.GetValueOrDefault(x.Id, ""))); f.Others.Clear(); f.Others.AddRange(BreakRule.Others(s.Others, n.Home.Team, n.Away.Team));
        if (BreakRule.Next(s.Games, s.Day, ours.Team.Name) is { } next) { f.Next = next.Opp; f.NextWhen = BreakRule.In(s.Day, next.Day); f.NextWhere = BreakRule.Where(next); }
        Mark("star"); if (Known) Kept = f;
    }

    // For the log, once: what FM answered of the figures no run has seen yet
    private void Tell(State s, MatchNow.Match m)
    {
        s.Told = true; var f = s.F; string No(double n) => double.IsNaN(n) ? "-" : n.ToString("0.##", Sheet.Inv);
        Note($"FM says: score {No(s.HomeN)} and {No(s.AwayN)}{(s.PensH >= 0 || s.PensA >= 0 ? $" (penalties {No(s.PensH)} and {No(s.PensA)})" : "")}, at \"{s.Ground}\" on \"{s.Day}\", {m.F.Momentum.Count} stretches of momentum, {m.Chances.Count} steps of chances ({m.Grown.Count} seen), {f.Stage.Table.Count} in the table, advice \"{f.Stage.Advice}\""
            + (_over ? $"; best \"{s.Best}\" (record {ClubAsk.Record(s.Star)}, {No(f.StarMark)}): {(f.Star == null ? "nobody here" : f.Star.Says)}; {s.Others.Count} other matches, {f.Others.Count} with a score; {s.Games.Count} ahead, next {(f.Next.Is ? $"{f.Next.Name}, {f.NextWhen}, {f.NextWhere}" : "not known")}; {s.HurtOf.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length} hurt: {string.Join(", ", s.Injury.Values)}"
                : $"; {f.Changes.Count} changes worth it of {s.Side.F.Men.Count} men, {s.Side.F.Subs} left, FM's Tactics button {(f.CanSwap ? "there" : "not found")}"));
        if (s.A.Missing is { Length: > 0 } gone && gone != "none") Note("without an answer: " + gone);
    }

    // ---- what is pressed ---------------------------------------------------------------------------------------------------------------------------------------

    // FM's own button for Tactics, in its bar over the report
    private SIButton Tactics()
    {
        return Bar(P.Panel)?.Q("tactic", (string)null)?.TryCast<SIButton>();
    }
    private static bool Pressable(SIButton b) => b?.panel != null && b.enabledInHierarchy && b.areAncestorsAndSelfDisplayed;

    protected override void Pressed(string what, string[] q)
    {
        if (_s is not { } s) return; int N(int i) => i < q.Length && int.TryParse(q[i], out int n) ? n : -1;
        switch (q[0])
        {
            case "menu": case "set": if (MatchNow.Choose(s.M, what)) Soon("menu", "hteam", "ateam"); break;
            case "second": if (MatchNow.Choose(s.M, what)) Soon("menu", "hnet", "anet", "hshots", "ashots", "hheat", "aheat"); break;
            case "wide": case "shut": case "pick": case "phase": if (MatchNow.Choose(s.M, what)) Soon("menu", "hwide", "awide"); break;
            // what FM's staff say first, then the changes worth making; FM turns its own over
            case "tip":
                var f = s.F; int most = f.Changes.Count - 1; f.Tip = Math.Min(f.Tip, most); if (f.Stage.Advice == "" && most >= 0) f.Tip = Math.Max(0, f.Tip);
                if (q[^1] == "next" && (f.Tip >= 0 || !f.Now.TipOn) && most >= 0) f.Tip = Math.Min(f.Tip + 1, most); else if (q[^1] == "back" && f.Tip >= 0) f.Tip--; else MatchNow.Tip(q[^1]); Soon("advice"); break;
            case "tactics": if (Pressable(s.Tactics)) s.Tactics.SimulateButtonClick(false); else Note("FM's Tactics can't be opened now"); break;
            case "swap":
                if (!Pressable(s.Tactics)) { Note("FM's Tactics can't be opened now"); s.F.CanSwap = false; Soon("advice"); break; }
                MatchShape.Wish(N(1), N(2)); s.Tactics.SimulateButtonClick(false); break;
        }
    }
}
