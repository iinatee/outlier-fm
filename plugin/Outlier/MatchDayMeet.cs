using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// Talks with players, team meetings, an agent's window and short talks (MeetingPlan.cs says what goes where; owner 28 Dec 2026, 04:40, 04:46 and 04:50). Said, pressed and
// followed as an interview is (MatchDay), with the bar and the page of a press conference (MatchDayRoom.cs); here is what only these have.
//
//  * FM's panels (27.2.1): PlayerAndAgentMeetingDynamicCard (person) and TeamSpeakToDynamicCard (team), full pages of bar and page like a press conference;
//    AgentChatCard (player, agent) and QuickChatDynamicCard (person), windows with the answers in a panel beside them. In all of them SpeakTo has what is said.
//  * The talk itself is looked for by its name on FM's page ("conversation", else "speakto"), for FM tells several possible ones apart by names there.
//  * A window is hidden whole, and ours stands in the middle of the screen. Its cross is FM's own. A short talk with somebody who is no player stays FM's.
//  * FM's history of a talk may hold only the last speaker's lines: what was said is kept here (MeetRule.Join).
//  * Board, staff and club vision meetings, which FM opens as other panels, are left to it.
// [Views] PlayerTalks (the short ones too), TeamMeetings, AgentWindow. Log: "matchday: Player Meeting", "Team Meeting", "Agent", "Player chat".
internal static partial class MatchDay
{
    private static readonly Dictionary<string, MeetKind> Meets = new(StringComparer.Ordinal)
    {
        ["PlayerAndAgentMeetingDynamicCard"] = MeetKind.Player, ["TeamSpeakToDynamicCard"] = MeetKind.Team, ["AgentChatCard"] = MeetKind.Agent, ["QuickChatDynamicCard"] = MeetKind.Chat,
    };
    private static string Titled(MeetKind k) => k switch { MeetKind.Player => "Player Meeting", MeetKind.Team => "Team Meeting", MeetKind.Agent => "Agent", _ => "Player chat" };
    private static bool MeetWanted(MeetKind k) => !_broken && !Settings.PartOff(Part) && Settings.On(k switch { MeetKind.Player or MeetKind.Chat => "PlayerTalks", MeetKind.Team => "TeamMeetings", _ => "AgentWindow" });

    // What is read of a talk besides what is said
    private sealed class MeetRead
    {
        public readonly MeetFacts F; public MeetRead(MeetFacts f) { F = f; }
        public readonly List<(Named By, string Said, bool Mine)> Lines = new(); public string Owed = "";           // Owed: what was pressed, until FM has gone on from there
        public TypedValue Who, Agent; public bool? Plays; public bool Told; public float Looked;
        public List<Sat> In = new(), Beside = new(); public bool ShowsMood = true, ShowsRoom; public string Mood = "";
        public List<string> High = new(), Acts = new(); public List<(string Said, string Right)> Vows = new(), Aims = new(); public string Sum = "";
    }

    // ---- where it stands ---------------------------------------------------------------------------------------------------------------------------------------

    // A window: in the middle of the screen, wherever FM's own panel begins (it moves as it opens)
    private static bool Windowed(Page p, out float w, out float h, out float k)
    {
        w = h = 1; k = 1; if (p.Panel.panel?.visualTree is not { } root || !(root.layout.height > 100)) return false; k = root.layout.height / Units; if (Math.Abs(k - 1) <= 0.02f) k = 1; k = Math.Clamp(k, 0.5f, 3);
        if (root.layout.width / k >= MatchGrid.MeetW + 20 && root.layout.height / k >= MatchGrid.MeetH + 20) { w = MatchGrid.MeetW; h = MatchGrid.MeetH; } return true;
    }
    private static void Centred(Page p)
    {
        if (p.Host == null || p.Panel.panel?.visualTree is not { } root) return; var at = p.Panel.worldBound; var s = p.Host.style; float x = (float)Math.Round((root.layout.width - p.W * p.K) / 2 - at.x), y = (float)Math.Round((root.layout.height - p.H * p.K) / 2 - at.y);
        if (float.IsNaN(x + y) || Math.Abs(x - p.At.x) < 0.5f && Math.Abs(y - p.At.y) < 0.5f) return; p.At = new Vector2(x, y); s.left = x; s.top = y;
    }
    // FM's own cross
    private static void Shut(Page p)
    {
        var cross = p.Panel.Q("close-button", (string)null); var b = cross == null ? null : cross.Q("buttons-controls-pc-default", (string)null)?.TryCast<SIButton>() ?? First<SIButton>(cross, 0);
        if (b != null) { b.SimulateButtonClick(false); return; }
        if (p.Panel.TryCast<SI.Bindable.Panel>() is { } fm) { Note($"{Name(p)}: FM's cross was not found: closed as a panel"); ManualSingleton<PanelManager>.Instance.Close(fm, PanelCloseOptions.None); } else Leave("FM's cross was not found");
    }

    // ---- what FM is asked ----------------------------------------------------------------------------------------------------------------------------------------

    private static VisualElement Inside(Page p) => p.Panel.Q("SpeakToContainerExpect", (string)null) ?? p.Panel.Q("SpeakToContainer", (string)null) ?? (p.Fm.Count > 0 ? Deep(p.Fm[0], 6) : p.Panel);
    private static TypedValue On(VisualElement e, string name) { try { return Fm.Context(e, name, out _, true) is { } v && v.Get() != null ? Fm.Rewrap(v) : null; } catch { return null; } }

    private static Reading Met(Page p, float now)
    {
        var kind = p.Meet.Value; var r = Roomed(now, kind == MeetKind.Team, false); var m = r.Meet = new MeetRead(new MeetFacts(r.Room) { Kind = kind });
        Fm.Once("game.CurrentGameDate", v => { if (r.Over) return; m.F.Today = ContractPlan.GameDate(v?.AsString() ?? ""); r.A.Version++; }); Sought(p, r, now); return r;
    }
    // Whom it is about, by the name FM's page has for him. FM may set the names a moment after the panel
    private static void Sought(Page p, Reading r, float now)
    {
        var m = r.Meet; if (now < m.Looked) return; m.Looked = now + 0.1f; var e = Inside(p);
        if (m.Agent == null && p.Meet == MeetKind.Agent && On(e, "agent") is { } a) { m.Agent = a; Bond(r, a); }
        if (m.Who == null && p.Meet != MeetKind.Team && On(e, p.Meet == MeetKind.Agent ? "player" : "person") is { } who) { m.Who = who; About(r, who); }
    }
    private static void Bond(Reading r, TypedValue agent)
    {
        var a = r.A; var f = r.Meet.F; a.Text(agent, "RelationshipWithHuman.RelationshipString", s => f.Bond = s, false); a.Text(agent, "AgentScope.DisplayValue", s => { if (s.Any(char.IsLetter)) f.Sort = s; }, false);
    }
    private static void About(Reading r, TypedValue who)
    {
        var a = r.A; var m = r.Meet; var q = m.F.Man; bool own = m.F.Kind != MeetKind.Agent; var at = ClubAsk.PlaceOf(ClubOurs.Club, r.Ours, null, true, null, ("player", who), ("person", who), ("teamrequestingreport", r.Ours), ("contextteam", r.Ours));
        void T(string path, Action<string> sink) => a.Text(who, path, s => { if (!s.Contains('{')) sink(s); }, false, at); void N(string path, Action<double> sink) => a.Num(who, path, sink, false, at); void D(string path, Action<(int, int, int)> sink) => a.Ask(who, path, v => { if (TransferPlan.DateOf(ClubAsk.Str(v)) is { Year: > 0 } d) sink(d); }, false, at);
        a.Ask(who, "IsPlayer", v => m.Plays = ClubAsk.Yes(v), true, at); a.Named(who, "", q.P, 0, true, at); T("Nation.Name", s => q.Nation = s); N("Age", n => q.Age = n); a.Words(who, "PositionCombinedString", s => q.Plays = s, false, at);
        N("BestSinglePositionMask", n => { int b = RecruitRule.Base((int)n); if (b != 0) q.Mask = b & -b; }); T("Personality", s => q.Nature = s); T("MoraleString", s => q.Morale = s);
        T("TransferValueRange.TransferValueRangeString", s => q.Value = s); T("FullContract.Wage.DisplayValue", s => q.Wage = s); D("FullContract.EndDateShortText", d => q.Until = d); D("FullContract.StartDate", d => q.From = d);
        Stars(a, who, at, own ? "" : "Scout", s => q.Now = s, s => q.May = s); if (!own) { a.Named(who, "Team", q.Club, 1, false, at); a.Ask(who, "PlayerReportForContextTeam", v => { if (v.Get() == null) return; var t = Fm.Rewrap(v); bool seen = false; string none = ""; void Set() => q.Report = seen ? "" : none; a.Ask(t, "HasScoutedInfo", x => { seen = ClubAsk.Yes(x); Set(); }, false, at); a.Words(t, "NoScoutedInfoString", s => { none = s; Set(); }, false, at); }, false, at); return; }
        T("FullContract.ContractTimeRemainingDecription", s => q.Left = s); T("FullContract.AgreedPlayingTime.DisplayValue", s => q.Time = s); T("TransferStatusDetails.TransferStatusDescription", s => q.Status = s); N("ActiveInterestedClubsCount", n => q.Suitors = n);
        a.Ask(who, "FullContract.MinimumFeeReleaseClauseValue", v => { double n = ClubAsk.Number(v); string s = ClubAsk.Str(v); if (n > 0 || s.Any(char.IsDigit) && s.Any(c => "\u00a3\u20ac$".Contains(c))) q.Clause = MeetRule.Fee(s, n, q.Wage); else if (n <= 0) q.Clause = "None"; }, false, at);
        void Why(string path, List<Named> into) => a.List(who, path, rows => { q.Felt = true; into.Clear(); foreach (var row in rows) { var w = new Named(); into.Add(w); a.Text(row, "Name", s => w.Name = w.Raw = s, false, at); } }, false, at, 20);
        Why("HappinessPositives", q.Pleased); Why("HappinessNegatives", q.Worried);
        a.List(who, "ActivePromisesMadeByManager", rows => { q.Promised = true; q.Promises.Clear(); foreach (var row in rows) { var w = new MeetPromise(); q.Promises.Add(w); a.Words(row, "InteractionPromiseDescription", s => w.Said = s, false, at); a.Num(row, "InteractionPromiseDaysRemaining", n => w.Days = n, false, at); } }, false, at, 12);
        if (m.F.Kind != MeetKind.Player) return;
        a.List(who, "CareerStatsPerSeason", rows =>
        {
            var l = new List<MeetSeason>(); foreach (var row in rows)
            {
                var y = new MeetSeason(); l.Add(y); a.Text(row, "SeasonYear", s => y.Year = s, false, at); a.Text(row, "Team.Name", s => y.Club = s, false, at); a.Text(row, "Appearances", s => y.Games = s, false, at); a.Text(row, "Goals", s => y.Goals = s, false, at);
                a.Text(row, "SeasonStatLeagueOnly.Assists", s => y.Assists = s, false, at); a.Num(row, "SeasonStatLeagueOnly.AverageRating", n => y.Rating = n > 0 ? n.ToString("0.00", Sheet.Inv) : "-", false, at);
            }
            q.Years = l;
        }, false, at, 12);
        if (r.Ours != null) a.List(r.Ours, "Players", rows =>
        {
            var l = new List<Rival>(); foreach (var row in rows)
            {
                var w = new Rival(); l.Add(w); bool asked = false; a.Num(row, "BestSinglePositionMask", n =>
                {
                    int b = RecruitRule.Base((int)n); w.Mask = b & -b; if (asked || q.Mask != 0 && (w.Mask & q.Mask) == 0) return; asked = true;
                    a.Named(row, "", w.P, 0, false, at); Stars(a, row, at, "", s => w.Now = s, s => w.May = s); a.Text(row, "FullContract.EndDateShortText", s => w.Until = TransferPlan.DateOf(s) is { Year: > 0 } d ? ManagerPlan.Date(d) : s, false, at);
                }, false, at);
            }
            m.F.Squad = l;
        }, false, at, 90);
    }
    private static void Stars(ClubAsk a, TypedValue who, ClubAsk.Place at, string by, Action<DealRule.Stars> now, Action<DealRule.Stars> may)
    {
        foreach (var (path, sink) in new[] { (by + "CurrentAbilityStarRange.", now), (by + "PotentialAbilityStarRange.", may) }) { double lo = double.NaN, hi = double.NaN; void Set() { if (RecruitRule.Sure(lo, hi) is { Known: true } s) sink(s); } a.Num(who, path + "MinValue", n => { lo = n; Set(); }, false, at); a.Num(who, path + "MaxValue", n => { hi = n; Set(); }, false, at); }
    }

    // The talk FM's page shows, and what is said in it. Until FM has set its names it is asked for as they come
    private static void Talking(Page p, Reading r, Spoken w, ClubAsk a)
    {
        var e = Inside(p); var here = ClubAsk.PlaceIn(e) ?? r.A.At; bool found = false;
        void Speak(TypedValue to) { found = true; a.Ask(to, "InteractionIsComplete", x => w.Done = ClubAsk.Yes(x), false, here); Words(r, w, a, to, here); }
        void Whole(TypedValue v) { if (found || v?.Get() == null || r.Over || r.Now != w) return; found = true; var t = Fm.Rewrap(v); Here(r, t, here); a.Ask(t, "SpeakTo", x => { if (x.Get() != null) Speak(Fm.Rewrap(x)); }, true, here); }
        void Alone(TypedValue v) { if (found || v?.Get() == null || r.Over || r.Now != w) return; Speak(Fm.Rewrap(v)); }
        if (p.Meet == MeetKind.Agent) { if (r.Meet.Who != null) Wants(r, r.Crowd.New(here)); if (On(e, "speakto") is { } s) { Alone(s); return; } Fm.Release(Hold); try { Hold.Add(Fm.Within(Fm.Scope(e, out _), "speakto", Alone)); } catch { } }
        else if (On(e, "conversation") is { } c) { Whole(c); return; }
        else { Fm.Release(Hold); try { Hold.Add(Fm.Within(Fm.Scope(e, out _), "conversation", Whole)); } catch { } }
        // by way of who it is with, as FM's page finds it
        var with = p.Meet == MeetKind.Team ? r.Ours : r.Meet.Who; if (with != null) a.Ask(with, "ConversationEditSession", p.Meet == MeetKind.Agent ? v => { if (!found && v.Get() != null) a.Ask(Fm.Rewrap(v), "SpeakTo", Alone, false, here); } : Whole, false, here);
    }
    private static void Wants(Reading r, ClubAsk a)
    {
        var f = r.Meet.F; a.List(r.Meet.Who, "PlayerAgentDemands.AgentPlayerDemandsStrings", rows => { f.Wanted = true; var l = new List<Named>(); foreach (var row in rows) { var q = new Named(); l.Add(q); a.Words(row, "AgentPlayerDemandsStringDataString", s => q.Name = q.Raw = s, false); } f.Wants = l; }, false, null, 20);
    }

    // Who is there, how they take it and what comes of it: read again with every answer. What is said doesn't wait for it
    private static void Here(Reading r, TypedValue talk, ClubAsk.Place here)
    {
        var a = r.Crowd.New(here); var m = r.Meet; var ours = r.A.At; bool team = m.F.Kind == MeetKind.Team; const string mood = "InteractionBodyLanguage.InteractionBodyLanguage";
        a.Text(talk, "ConversationRoomAtmosphere.InteractionBodyLanguageString", s => m.Mood = s, false); a.Ask(talk, "ConversationShowRoomAtmosphere", v => m.ShowsRoom = ClubAsk.Yes(v), false); a.Ask(talk, "ConversationShowBodyLanguage", v => m.ShowsMood = ClubAsk.Yes(v), false);
        List<Sat> Those(List<TypedValue> rows, bool beside)
        {
            var l = new List<Sat>(); foreach (var row in rows)
            {
                var q = new Sat(); l.Add(q); a.Named(row, "Person", q.P, 0, false); a.Text(row, mood + "String", s => q.Mood = s, false); a.Num(row, mood + "Level", n => q.Level = (int)n, false);
                if (beside) a.Text(row, "Person.JobString", s => q.Sort = s, false, ours); else { a.Text(row, "Person.HierarchyInfluenceCategoryString", s => q.Standing = s, false, ours); a.Words(row, "Person.PositionCombinedString", s => q.Plays = s, false, ours); }
                if (team) a.Num(row, "Person.PlayingTimeHappinessLevel", n => q.Glad = n, false, ours); else a.Text(row, "Person.Personality", s => q.Nature = s, false, ours);
            }
            return l;
        }
        a.List(talk, "ConversationInteractees", rows => m.In = Those(rows, false), false, most: 60); a.List(talk, "ConversationSpectators", rows => m.Beside = Those(rows, true), false, most: 12);
        List<string> Plain(List<TypedValue> rows) => rows.Select(ClubAsk.Whole).Where(s => s != "").ToList();
        a.List(talk, "ConversationSummaryNotableHighlights", rows => m.High = Plain(rows), false, most: 60); a.List(talk, "ConversationSummaryActions", rows => m.Acts = Plain(rows), false, most: 60);
        void Pairs(string path, string said, string right, bool who, Action<List<(string, string)>> into) => a.List(talk, path, rows =>
        {
            var all = new (string Who, string Said, string Right)[rows.Count]; void Set() => into(all.Where(q => q.Said is { Length: > 0 }).Select(q => (q.Who is { Length: > 0 } ? $"{q.Who}: {q.Said}" : q.Said, q.Right ?? "")).ToList()); Set();
            for (int i = 0; i < all.Length; i++) { int k = i; a.Words(rows[k], said, s => { all[k].Said = s; Set(); }, false); a.Words(rows[k], right, s => { all[k].Right = s; Set(); }, false); if (who) a.Text(rows[k], "Player.Name", s => { all[k].Who = s; Set(); }, false); }
        }, false, most: 60);
        Pairs("ConversationSummaryPromises", "ConversationSummaryPromiseTitleString", "ConversationSummaryPromiseEndStateString", false, l => m.Vows = l);
        Pairs("ConversationSummaryPlayerTargets", "ConversationSummaryTargetDescriptionString", "ConversationSummaryTargetTimeLeftString", true, l => m.Aims = l);
        if (m.F.Kind == MeetKind.Chat) a.Words(talk, "ConversationQuickChatSummaryText", s => m.Sum = s, false);
    }

    // ---- from the answers to what the page says -------------------------------------------------------------------------------------------------------------------

    // What FM has of the talk now, put after what is known of it
    private static void Kept(Reading r)
    {
        var m = r.Meet; var w = r.Now; var by = w.Asker.Is ? w.Asker : r.F.Asker; var now = w.Lines.Where(l => !string.IsNullOrEmpty(l.Said)).Select(l => (l.You ? r.Room.Boss : by, l.Said, l.You)).ToList();
        bool on = m.Owed != "" && (w.Done || w.Question != r.Was.Question); MeetRule.Join(m.Lines, now, r.Room.Boss, on ? m.Owed : ""); if (on || now.Count > 0 && m.Lines.Any(l => l.Mine && l.Said == m.Owed)) m.Owed = "";
    }

    private static readonly Regex Scope = new(@"^(Local|Regional|National|Continental|International|Worldwide|Global|World)\b.* Agent$", RegexOptions.CultureInvariant);
    private static void Meeting(Page p, Reading r)
    {
        var m = r.Meet; var f = r.F; var o = m.F; if (o.Kind == MeetKind.Team) Round(r);
        o.In = MeetRule.Take(o.In, o.Kind == MeetKind.Team ? MeetRule.Up(m.In.Concat(m.Beside)) : m.In.Concat(m.Beside).ToList(), m.ShowsMood); foreach (var q in o.In) q.Speaks = f.Asker.Is && !f.Done && q.P.Name == f.Asker.Name;
        r.Room.Mood = m.ShowsRoom ? m.Mood : ""; o.Man.Years = MeetRule.Latest(o.Man.Years);
        o.Ended.Clear(); if (f.Done) foreach (var (head, l) in new[] { ("Notable highlights", m.High.Select(s => (s, "")).ToList()), ("Promises", m.Vows), ("Player targets", m.Aims), ("Actions", m.Acts.Select(s => (s, "")).ToList()) }) if (l.Count > 0) o.Ended.Add((head, l));
        o.Sum = f.Done ? m.Sum : ""; bool sums = o.Ended.Count > 0 || o.Sum != ""; if (sums) { f.Question = ""; f.Says.Clear(); } o.Past = MeetRule.Before(m.Lines, f.Question, sums);
        if (f.Paper == "") f.Paper = o.Kind == MeetKind.Agent ? o.Man.P.Is ? $"{o.Man.P.Name}'s agent" : "" : o.In.Find(q => q.P.Name == f.Asker.Name)?.Standing ?? (o.Kind == MeetKind.Team ? "" : o.Man.P.Name == f.Asker.Name ? o.Man.Plays : "");
        // nothing to say but what ends it: that is the answer
        if (f.Says.Count == 0 && f.More.Count > 0 && !f.Done) { f.Says.AddRange(f.More); f.More.Clear(); f.Open = ""; }
        if (o.Kind == MeetKind.Agent && o.Sort == "" && p.Texts.Count > 0) foreach (var t in p.Texts) try { if (t.panel != null && Fm.Text(t.text ?? "").Trim() is var s && Scope.IsMatch(s)) { o.Sort = s; break; } } catch { }
    }

    private static Bx Drawn(Page p, MeetKind kind, DayFacts f, bool still)
    {
        var m = _r?.Meet is { } q && q.F.Day == f ? q.F : new MeetFacts(new RoomFacts { Day = f }) { Kind = kind }; return m.Window ? MatchGrid.MeetWindow(m, still) : MatchGrid.Meeting(m, p.W, p.H, still);
    }

    private static void Counted(Page p, Reading r, float now)
    {
        var m = r.Meet; if (m.Told || !r.Final || now - p.From < 1.5f) return; m.Told = true; var q = m.F.Man; int Has(params string[] l) => l.Count(s => s != "");
        Note($"{Name(p)}: all in: {r.Now.Count}, {r.Now.Lines.Count(l => l.You)} of {r.Now.Lines.Length} lines yours; {m.In.Count} in it and {m.Beside.Count} beside, {m.In.Concat(m.Beside).Count(s => s.Mood != "")} with a mood; {(m.Who == null && p.Meet != MeetKind.Team ? "nobody found it is about" : $"he: {Has(q.Plays, q.Nation, q.Nature, q.Morale, q.Value)} of 5 facts, {Has(q.Left, q.Wage, q.Time, q.Clause, q.Status)} of 5 of the contract, dates {q.From.Year} to {q.Until.Year}, {q.Years.Count} seasons, {(q.Felt ? $"{q.Pleased.Count} and {q.Worried.Count}" : "no")} reasons, {(q.Promised ? q.Promises.Count.ToString() : "no")} promises, squad {m.F.Squad.Count}")}; {(p.Meet == MeetKind.Agent ? $"agent \"{m.F.Sort}\", \"{m.F.Bond}\", demands {(m.F.Wanted ? m.F.Wants.Count.ToString() : "not known")}" : $"table {r.F.Table.Count}, matches {r.F.Last.Count} and {r.Room.Next.Count}")}; not answered: {r.Missing}");
    }
}
