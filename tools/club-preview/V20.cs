using System;
using System.Collections.Generic;
using System.Linq;
using static Outlier.Sheet;

using Stand = Outlier.MatchGrid.Stand;

namespace Outlier;

// The drawings shown to the owner on 2 Jan 2027: the squad bar with reactions on the faces, the large live match. Pages "v20-"
internal static class V20
{
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("v20-strip", Strip()); yield return ("v20-live", Live(false)); yield return ("v20-goal", Live(true)); { var q = Live(false, 1680, 786, true); yield return ("v20-slim", q); }
    }
    private static StageFacts Facts()
    {
        var f = MatchGrids.Roled(MatchGrids.Late()); MatchGrids.Bench(f); var men = f.Now.Away.Men; var l = new (string Name, string Role, double Fit, double Mark, string Mood, int Level, int On, int Goals, int Assists, bool Card)[] {
            ("Keller", "GK", 91, 6.6, "Uninterested", 14, 0, 0, 0, false), ("Disasi", "BCB", 88, 6.7, "Calm", 13, 71, 0, 0, false), ("Chaloupek", "BCB", 78, 6.7, "Uninterested", 14, 0, 0, 0, false), ("Ahanor", "BCB", 79, 7.0, "Calm", 13, 0, 0, 0, true), ("Kamada", "DM", 78, 7.4, "Motivated", 21, 0, 1, 0, false), ("Doucouré", "DLP", 72, 7.3, "Confident", 18, 65, 0, 1, false),
            ("Chilwell", "AWB", 69, 7.3, "Normal", 12, 0, 1, 0, false), ("Osorio", "W", 66, 6.8, "Frustrated", 2, 0, 0, 0, true), ("Mora", "AM", 60, 7.5, "Normal", 12, 0, 0, 1, false), ("C. Álvarez", "AP", 90, 8.3, "Fired up", 22, 71, 1, 1, true), ("Larsen", "CFD", 75, 7.3, "Calm", 13, 0, 2, 0, false) };
        for (int i = 0; i < 11; i++) { var m = men[i]; var q = l[i]; m.Shirt = q.Name; m.Role = q.Role; m.Fit = q.Fit; m.Rating = q.Mark; m.Mood = q.Mood; m.MoodLevel = q.Level; m.On = q.On > 0 ? q.On : -1; m.Goals = q.Goals; m.Assists = q.Assists; m.Yellow = q.Card; m.Red = m.Hurt = false; m.Harm = 0; }
        return f;
    }
    private static readonly (bool Home, int No, float U, float V)[] Men = { (true, 1, .07f, .5f), (true, 17, .47f, .9f), (true, 5, .36f, .6f), (true, 15, .37f, .36f), (true, 16, .55f, .1f), (true, 8, .52f, .47f), (true, 6, .64f, .72f), (true, 7, .68f, .3f), (true, 32, .77f, .5f), (true, 19, .84f, .27f), (true, 18, .88f, .62f),
        (false, 1, .965f, .5f), (false, 4, .87f, .45f), (false, 22, .85f, .58f), (false, 5, .86f, .34f), (false, 13, .8f, .78f), (false, 25, .74f, .4f), (false, 2, .71f, .58f), (false, 14, .79f, .16f), (false, 7, .63f, .42f), (false, 10, .58f, .6f), (false, 9, .45f, .5f) };
    private static Bx Live(bool goal, float w = MatchGrids.W, float h = MatchGrids.H, bool slim = false)
    {
        var f = MatchGrids.Roled(MatchGrids.Late()); f.Said = goal ? "Svanbäck turns it in from close range" : "Helguera looks for a way through"; var page = slim ? Slims.Whole(f) : MatchGrids.Whole(f, null); var (sx, sy, _, _) = MatchGrid.SceneAt(w, h); var n = f.Now;
        var men = Men.Select(m => new LiveMan { Home = m.Home, No = m.No, U = m.U, V = m.V, Keeper = m.No == 1, Back = m.No == 1 ? m.Home ? 0xE2582Bu : 0x5C6BC0u : m.Home ? 0xFFFFFFu : 0xFFD900u, Ink = m.No == 1 ? 0xFFFFFFu : m.Home ? 0x0F6B38u : 0x15130Au }).ToList(); if (goal) { men[10] = men[10] with { U = .93f, V = .54f }; men[11] = men[11] with { U = .955f, V = .42f }; men[9] = men[9] with { U = .9f, V = .3f }; }
        var ball = goal ? (U: 1.008f, V: .47f) : (U: .693f, V: .318f); var play = new LivePlay { HomeLeft = true }; float now = 0; for (int i = 0; i < 100; i++) play.Ball(now += 0.2f, 31, i < 18 ? .1f : i < 49 ? .5f : .8f, .5f); float fu = .8f, fv = .5f;
        foreach (int no in goal ? new[] { 8, 7, 19, 18 } : new[] { 15, 16, 8, 6, 7 }) { var m = men.First(q => q.Home && q.No == no); for (int k = 1; k <= 8; k++) play.Ball(now += 0.02f, 31, fu + (m.U - fu) * k / 8, fv + (m.V - fv) * k / 8); (fu, fv) = (m.U, m.V); for (int i = 0; i < 3; i++) play.Men(now += 0.1f, men); }
        var who = men.Select(m => n.Of(m.Home).Men.Find(q => q.No == m.No)).ToList(); int on = men.FindIndex(m => m.Key == play.Key); var (s, ly) = MatchGrid.Standing(w, h); var all = new List<Bx>(MatchGrid.Scene(f, w, h).Kids) { MatchGrid.MoveTile(w, h, play) };
        void At(Bx t, float u, float v, float lift = 0, bool size = true) { var (x, y) = s.At(u, v); if (size) t.Zoom(Stand.K(v)); t.X += x + 1; t.Y += y + ly + 1 - lift; all.Add(t); } var near = MatchGrid.Named(s, men, who, ball.U, ball.V, on);
        foreach (int i in Enumerable.Range(0, men.Count).OrderBy(i => men[i].V)) { if (i == on) continue; if (men[i].Home) At(MatchGrid.WayTile(i, men[i]), men[i].U, men[i].V, MatchGrid.Dot * 0.42f * Stand.K(men[i].V)); At(MatchGrid.ManTile(i, men[i]), men[i].U, men[i].V); } foreach (int i in near) At(MatchGrid.NameTile(i, who[i]), men[i].U, men[i].V); At(MatchGrid.OnTile(on, men[on], who[on]), men[on].U, men[on].V); At(MatchGrid.BallShade(), ball.U, ball.V); At(MatchGrid.BallTile(), ball.U, ball.V, goal ? 11 : 5);
        var e = goal ? new NowEvent { Kind = NowKind.Goal, Home = true, Minute = 31, Who = who[on].Says, Assist = "Norchayev" } : null; all.Add(MatchGrid.FootTile(f, w, h, play, who[on], e)); if (goal) all.Add(MatchGrid.GoalTile(f, w, h, e, who[on])); var shade = new Bx { X = sx, Y = sy + 48, W = MatchGrid.SceneAt(w, h).W, H = MatchGrid.SceneAt(w, h).H, Kids = all }; page.Kids.RemoveAll(k => MatchGrid.UnderLive.Contains(k.Key)); page.Add(shade); return page;
    }
    private static Bx Strip()
    {
        const float w = 1276; var page = new Bx { W = w + 24, H = 392, Fill = 0x2F6A39 }; var f = Facts(); float y = 10;
        void One(string said, int mode) { T(page, 14, y, 900, said, 15, Olr.White, true); y += 24; foreach (int i in new[] { 0, 7, 9 }) f.Now.Away.Men[i].StirTill = mode == 1 ? 1 : 0; var p = MatchGrid.StripPart(f, "squad", 2258, mode == 2 ? 46 : 94); p.Y = y; page.Add(p); y += 94 + 6; }
        One("The bar", 0); One("In the seconds after a reaction changes (Keller, Osorio, C. Álvarez)", 1); One("Low", 2); return page;
    }
}
