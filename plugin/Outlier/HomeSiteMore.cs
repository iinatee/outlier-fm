using System;
using System.Collections.Generic;
using System.Linq;
using SI.Core;

namespace Outlier;

// For 0.19 (Nathan 23 Dec 2026 20:02, on the drawings of four more presets for Home: "Build all four as drawn"): what they show beyond the first
// two. All but one part of it other pages of Outlier have read already, so opening a preset asks FM for nothing more: the expected team is that
// of your club's page (ClubPage), the data scores the squad's (Squad), money, offers, contracts and moods those of the page list's tooltips and
// the recruitment pages (RailRead, RecruitPages). Those come in when they come in, so they are looked at twice a second while one of the four is
// up. The teams' expected goals are asked for, once a day, for Numbers alone: as the league's own page does (CompTable). Read only.
internal static partial class HomeSite
{
    private const float MoreEvery = 0.5f;
    private const int XgFor = 54, XgAgainst = 55;            // FM's numbers (CompTable.Types)

    private sealed class Stage { public string Name = ""; public int Index = -9; }
    private static readonly Dictionary<string, (double For, double Against)> Chance = new();     // by the team's name, until a Continue
    private static bool _chanceIn;
    private static float _moreAt;
    private static string _moreMark = "";

    private static void Forget() { Chance.Clear(); _chanceIn = false; }

    // The page's reading asks for these with the rest; they hold nothing up
    private static void Chances(Reading r, TypedValue team)
    {
        if (_design != HomePlan.Numbers || _chanceIn || ClubOurs.Comp == null) return;
        var a = r.A; var comp = ClubOurs.Comp; var stages = new List<Stage>(); string now = ""; bool asked = false;
        static ClubAsk.Place At(TypedValue comp, params (string, TypedValue)[] more) => ClubAsk.PlaceOf(null, ClubOurs.Team, null, null, null, more.Append(("comp", comp)).Append(("competition", comp)).ToArray());
        void Try()
        {
            // the figures of the stage whose table is shown; which one is known by its name, unless the league has but one
            if (asked || stages.Count == 0 || stages.Any(s => s.Index == -9 || s.Name == "") || now == "" && stages.Count > 1) return;
            int index = CompTablePlan.StageFor(now, stages.Select(s => (s.Name, s.Index)).ToList());
            asked = true;
            if (index < -1) { r.ChancesDone = true; return; }
            int open = 2;
            foreach (int type in new[] { XgFor, XgAgainst })
            {
                var at = At(comp, ("type", TypedValue.Create(type)), ("stage", TypedValue.Create(index)));
                a.List(comp, "TeamStats.Teams", rows =>
                {
                    foreach (var row in rows)
                    {
                        string who = ""; double v = double.NaN;
                        void Put()
                        {
                            if (r != _r && r != _next || who == "" || double.IsNaN(v)) return;
                            Chance.TryGetValue(who, out var was); if (!Chance.ContainsKey(who)) was = (double.NaN, double.NaN);
                            Chance[who] = type == XgFor ? (v, was.Against) : (was.For, v);
                            _chanceIn |= !double.IsNaN(Chance[who].For) && !double.IsNaN(Chance[who].Against);
                        }
                        a.Text(row, "Team.Name", s => { who = s; Put(); }, false, at);
                        a.Text(row, "StatValue.DisplayValue", s => { v = CompTablePlan.Figure(s); Put(); }, false, at);
                    }
                    if (--open == 0) r.ChancesDone = true;
                }, false, at, 80);
            }
        }
        a.Text(team, "Division.CurrentStage.Name", s => { now = s; Try(); }, false);
        a.List(comp, "CreatedStagesWithStats", rows =>
        {
            stages.Clear();
            foreach (var row in rows)
            {
                var s = new Stage(); stages.Add(s);
                a.Text(row, "Name", x => { s.Name = x; Try(); }, false, At(comp)); a.Num(row, "StageIndex", n => { s.Index = (int)n; Try(); }, false, At(comp));
            }
        }, false, At(comp), 40);
    }

    // What the four say, from what is known just now
    private static void Extra(HomeFacts f, Reading r)
    {
        var m = f.More;
        switch (_design)
        {
            case HomePlan.SquadRoom:
                var ours = ClubPage.Ours;
                m.TeamIn = ours?.ExpectedIn == true;
                if (ours != null) m.Team = ours.Expected;
                break;
            case HomePlan.Numbers:
                foreach (var row in f.Table) if (Chance.TryGetValue(row.Team.Name, out var x)) { row.Xg = x.For; row.Xga = x.Against; }
                m.ChancesIn = _chanceIn || r.ChancesDone || UnityEngine.Time.realtimeSinceStartup - r.From > Cap * 2;
                Best(m);
                break;
            case HomePlan.Boardroom: HomeFill.Boardroom(m, RailRead.Now(), RecruitPages.Ours); break;
        }
    }

    // Your five best by data score, each with the four measures of the position he ranks highest in
    private static void Best(HomeExtra m)
    {
        if (m.BestIn && m.BestOf == Squad.Version) return;
        m.BestOf = Squad.Version; m.Best.Clear(); m.BestIn = Squad.Players.Count > 0;
        int nm = League.Measures.Length;
        foreach (var p in Squad.Players.Where(p => p.Score != null && p.Template != null && p.Values != null && p.Values.Length > nm + 1 && p.Minutes >= League.MinMinutes).OrderByDescending(p => p.Score).ThenByDescending(p => p.Minutes).Take(5))
        {
            var s = new HomeScore { P = new Named { Name = p.Name, Raw = p.Raw, Ref = p.Obj }, Pos = p.Pos, Score = p.Score.Value };
            var w = League.View(p.Template);
            var all = new List<(string What, int Pct)>();
            for (int i = 0; i < nm; i++) if (w.W[i] > 0 && League.Pct(p.Template, i, p.Values[i]) is { } pc) all.Add((League.Measures[i].Label, pc));
            s.Top.AddRange(all.OrderByDescending(x => x.Pct).Take(4));
            m.Best.Add(s);
        }
    }

    // Something of it came since: the page is drawn again with it
    private static void More(Reading r, float now)
    {
        if (_design < HomePlan.SquadRoom || now < _moreAt) return;
        _moreAt = now + MoreEvery;
        Extra(r.F, r);
        string mark = _design + HomeFill.Mark(r.F.More) + (_design == HomePlan.Numbers ? Chance.Count + "," + Chance.Values.Count(v => !double.IsNaN(v.For) && !double.IsNaN(v.Against)) + r.F.More.ChancesIn : "");
        if (mark == _moreMark) return;
        _moreMark = mark; r.A.Version++;
    }
}
