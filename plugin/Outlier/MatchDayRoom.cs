using System;
using System.Collections.Generic;
using System.Linq;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Every press conference as an interview with the room round it (PressRoomPlan.cs says what goes where; owner 28 Dec 2026, 04:21 and 04:31). What is asked, pressed and
// followed is the interview's, for FM keeps both in one session (Human.PressConferenceEditSession); here is what only a press conference has.
//
//  * FM has three panels for it (ui-panelids, 27.2.1): PressConferenceDynamicCard, PressConferenceSingleQuestionDynamicCard for a single question, PressConferenceCard.
//    In each FM's bar on top (FullScreenExperienceTitleBar) and the page below it (FigmaBaseMeetingTemplate) are neighbours: the page is made invisible, the bar stays.
//  * The bar says once what it said twice: its second row (the title again, one tab "Overview"), the mood of the room and the count of questions are put out of sight, for
//    the page has them; your club's name comes before the title. "Leave Press Conference", Back and Forward are FM's own. All of it is put back with FM's page.
//  * Its window for a comment of your own (PressConferenceAdditionalComments) opens over ours and is FM's.
//  * The league, your matches and your career are asked of your team and of you, not of the page: what FM leaves unanswered costs a panel, never the page.
// [Views] PressConference. Log: "matchday: Press Conference".
internal static partial class MatchDay
{
    private sealed class RoomRead
    {
        public readonly List<Game> Games = new(); public List<Writer> Crowd = new(); public double Years = double.NaN, Clubs = double.NaN, Nations = double.NaN;
        public string Born = "", Fame = "", Badge = "", Long = "", Short = ""; public bool Asked;
    }
    // What was changed in FM's bar, and the club's name put into it
    private sealed class BarRead { public readonly List<VisualElement> Gone = new(), Faint = new(); public VisualElement Row, Host; public ClubView View; public int At; public bool Drawn; }

    private const string BarClass = "fullscreen-experience-header";
    private static bool RoomWanted => !_broken && !Settings.PartOff(Part) && Settings.On("PressConference");
    private static bool Some(Reading r) => r.Now.Question != "" || r.Now.Done || r.Now.All.Any(s => s.Text != "" || s.In.Any(q => q.Text != ""));

    // ---- FM's page and its bar -------------------------------------------------------------------------------------------------------------------------------

    // Everything after the bar is the page. Nothing is touched until both are there
    private static void Bare(Page p)
    {
        var bar = p.Panel.Q((string)null, BarClass); var right = bar?.Q("RightAlignedContainer", (string)null); if (right?.hierarchy.parent is not { } row) return;
        for (var e = bar; p.Fm.Count == 0 && e.Pointer != p.Panel.Pointer && e.hierarchy.parent is { } up; e = up) for (int i = up.hierarchy.IndexOf(e) + 1; i < up.hierarchy.childCount; i++) p.Fm.Add(up.hierarchy[i]);
        if (p.Fm.Count == 0) return;
        p.Bar = bar; var b = p.Bared = new BarRead { Row = row };
        for (int i = 0; i < bar.hierarchy.childCount; i++) if (bar.hierarchy[i] is { } k && k.Q("RightAlignedContainer", (string)null) == null) b.Gone.Add(k);
        string info = p.Meet != null ? "MeetingInfo" : "PressInfo"; var said = row.Q(info, (string)null); if (said?.Q("BottomFrame", (string)null) is { } under) b.Gone.Add(under);
        // the mood stands between the title and what is at the right
        int at = row.hierarchy.IndexOf(right); if (at > 0 && row.hierarchy[at - 1] is { } mood && mood.Q(info, (string)null) == null) b.Faint.Add(mood); if (right.Q("IsPressConference", (string)null) is { } count) b.Faint.Add(count);
        b.At = -1; for (int i = 0; said != null && i < row.hierarchy.childCount; i++) if (row.hierarchy[i].Q(info, (string)null) != null) b.At = i;
        foreach (var e in b.Gone) e.style.display = DisplayStyle.None; foreach (var e in b.Faint) e.style.visibility = Visibility.Hidden;
        Note($"{Name(p)}: FM's {p.Panel.name}: {p.Fm.Count} parts under its bar, {b.Gone.Count} and {b.Faint.Count} of the bar put away, title {(b.At < 0 ? "not found" : "found")}");
    }
    private static void Barred(Page p)
    {
        if (p.Bared is not { } b) return; p.Bared = null;
        foreach (var e in b.Gone) try { e.style.display = StyleKeyword.Null; } catch { } foreach (var e in b.Faint) try { e.style.visibility = StyleKeyword.Null; } catch { }
        try { b.View?.Dispose(); } catch { } try { b.Host?.RemoveFromHierarchy(); } catch { }
    }

    // The club's name before the title, in Outlier's letters, once it is known
    private static void Named(Page p, float now)
    {
        if (p.Bared is not { At: >= 0 } b) return;
        if (b.View == null)
        {
            string name = _r is { Room: { } q } ? q.Day.Us.H.Team.Name : ""; if (name == "") return;
            var t = p.Meet is { } kind ? MatchGrid.MeetBar(name, Titled(kind)) : MatchGrid.PressBar(name); b.Host = new VisualElement { name = "olr-press-club", pickingMode = PickingMode.Ignore }; var s = b.Host.style; s.width = t.W * p.K; s.height = t.H * p.K; s.flexShrink = 0; s.alignSelf = Align.Center; s.marginLeft = 12 * p.K;
            b.View = new ClubView("olr-press-club-view", Part, _ => { }) { Zoom = p.K }; b.Host.Add(b.View.Root); ClubStage.Dress(b.Host); b.Row.hierarchy.Insert(b.At, b.Host); b.View.Show(t.Zoom(p.K));
        }
        if (!b.Drawn) b.Drawn = b.View.Pump(1);
    }

    // ---- what FM is asked ----------------------------------------------------------------------------------------------------------------------------------------

    private static Reading Roomed(float now, bool league = true, bool career = true)
    {
        Fm.Release(Hold);
        var r = new Reading { From = now, Ours = ClubOurs.Team, After = true, Sides = true, Early = false }; var a = r.A; var f = r.F; var o = r.Around; var you = ClubOurs.Human; var t = r.Ours;
        r.Room = new RoomFacts { Day = f }; f.Room = f.OursHome = f.Known = true;
        a.At = r.Side[0].At = r.Side[1].At = ClubAsk.PlaceOf(ClubOurs.Club, t, null, true, null, ("teamrequestingreport", t), ("previousamount", V(8)), ("futureamount", V(16)), ("number", V(10)));
        if (you != null)
        {
            a.Named(you, "", r.Room.Boss, 0, false);
        }
        if (you != null && career)
        {
            a.Num(you, "Age", n => o.Years = n, false); a.Ask(you, "DateOfBirth", v => o.Born = ManagerPlan.Date(TransferPlan.DateOf(ClubAsk.Str(v))), false);
            // a figure: FM's own pages have the word for it from a table
            a.Num(you, "NonPlayerDisplayableReputation", n => { if (StaffCardPlan.Standing(n) is > 0 and var id) o.Fame = Dump.Plain(Fm.Text(new SI.Translation.TranslationID { GameID = id }.GetTranslatedString() ?? "")); }, false);
            a.Text(you, "CoachingBadges.CoachingQualificationBadgeString", s => o.Badge = s, false); a.Num(you, "NumberOfClubsManaged", n => o.Clubs = n, false); a.Num(you, "NumberOfNationsManaged", n => o.Nations = n, false);
            a.Text(you, "LongestTimeAtClub", s => o.Long = s, false); a.Text(you, "ShortestTimeAtClub", s => o.Short = s, false);
        }
        if (t == null) { r.Room.NoTable = true; return r; }
        a.Named(t, "", f.Home.H.Team, 0, false); a.Text(t, "ShortName", s => f.Home.H.Team.Brief = s, false);
        a.Named(t, "DivisionOrNextDivisionIfNone", f.League, 2, false); if (!league) return r;
        a.List(t, "FixtureList", rows => { o.Games.Clear(); foreach (var row in rows) o.Games.Add(HomeSite.Row(a, row)); }, most: 26);
        a.List(t, "Division.CurrentStage.LeagueTable", rows => { f.Table.Clear(); foreach (var row in rows) f.Table.Add(CompSite.Row(a, row)); }, most: 40);
        a.List(t, "Division.CurrentStage.LeagueTableColorGroups", rows =>
        {
            f.Zones.Clear(); foreach (var row in rows) { var z = new CompZone(); f.Zones.Add(z); a.Num(row, "LeagueTableColorGroupId", v => z.Id = (int)v, false); a.Text(row, "ShortName", x => z.Name = x, false); }
        }, false, most: 12);
        return r;
    }

    // Who is there and how they take it: read again with every question. The next question doesn't wait for it
    private static void Crowd(Reading r, TypedValue session, ClubAsk.Place at)
    {
        var a = r.Crowd.New(at); var room = r.Room; const string mood = "InteractionBodyLanguage.InteractionBodyLanguage";
        a.Text(session, "ConversationRoomAtmosphere.InteractionBodyLanguageString", s => room.Mood = s, false);
        a.List(session, "JournalistsAttending", rows =>
        {
            var l = new List<Writer>();
            foreach (var row in rows)
            {
                var q = new Writer(); l.Add(q); a.Named(row, "Person", q.P, 0, false); a.Text(row, "Person.NewsMediaSource.Name", s => q.Paper = s, false);
                a.Text(row, mood + "String", s => q.Mood = s, false); a.Num(row, mood + "Level", n => q.Level = (int)n, false);
            }
            r.Around.Crowd = l;
        }, false, most: 40);
    }

    // ---- from the answers to what the page says -------------------------------------------------------------------------------------------------------------------

    private static void Round(Reading r)
    {
        var q = r.Room; var o = r.Around; var f = r.F; string ours = f.Us.H.Team.Name;
        foreach (var row in f.Table) row.Ours = ours != "" && row.Team.Name == ours; f.Table.Sort((x, y) => (x.Pos == 0 ? 999 : x.Pos).CompareTo(y.Pos == 0 ? 999 : y.Pos));
        if (ours != "") foreach (var g in o.Games) g.Side(n => n == ours); var (last, next) = RoomFacts.Split(o.Games); f.Last.Clear(); f.Last.AddRange(last); q.Next.Clear(); q.Next.AddRange(next);
        q.Born = RoomFacts.Age(o.Years, o.Born); q.Career.Clear(); if (q.Boss.Is) q.Career.AddRange(RoomFacts.Record(o.Fame, o.Badge, o.Clubs, o.Nations, o.Long, o.Short));
        q.Writers = RoomFacts.Take(q.Writers, o.Crowd); foreach (var w in q.Writers) w.Asks = f.Asker.Is && !f.Done && w.P.Name == f.Asker.Name;
    }

    private static void Listed(Page p, Reading r, float now)
    {
        if (r.Around.Asked) return; r.Around.Asked = true; Round(r); var q = r.Room; var o = r.Around;
        Note($"Press Conference: all in after {(now - p.From) * 1000:0} ms: question {r.Now.Asked} of {r.Now.Of}, {r.Now.Count}, {o.Crowd.Count} journalists ({o.Crowd.Count(w => w.Paper != "")} with their media, {o.Crowd.Count(w => w.Mood != "")} with a mood), atmosphere {(q.Mood != "" ? "known" : "not known")}, table {r.F.Table.Count}, {r.F.Last.Count} matches played and {q.Next.Count} to come; you: {(q.Boss.Is ? $"{q.Career.Count(c => c.Said != "-")} of {q.Career.Count} lines" : "not known")}; not answered: {r.Missing}");
    }
}
