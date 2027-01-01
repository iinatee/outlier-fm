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
//  * FM asks an agent in the window of a short talk as well (run of 0.48.0: Ask Agent About Availability, Discuss New Contract With Agent): "person" is the player then and
//    the one who speaks his agent. Who speaks decides which of the two it is (MeetRule.With); neither, or not known: FM's window.
//  * An agent who comes with an offer (owner 1 Jan 2027, 14:03, on 0.54): "person" is the agent himself, and whom it is about is conversation.ConversationSubject, as FM's own
//    page has it (QuickChatHeader: "[surname]'s agent"). Until then he was taken for a member of staff, and FM's window was shown.
//  * What an agent asks for has to be on the screen before anything can be answered: until it is in, no answer can be pressed, and if FM doesn't answer its own window is
//    shown (Demanded). It is asked for again with everything he says. Where FM says there is nothing, the page says so and the talk goes on: FM's own window says no more.
//  * FM opens that window anew after an answer: the talk goes on in the new one (Carry).
//  * The talk itself is looked for by its name on FM's page ("conversation", else "speakto"), for FM tells several possible ones apart by names there.
//  * A window is hidden whole, and ours stands in the middle of the screen. Its cross is FM's own. It has a ground of its own: a view draws only what is in it.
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
        public readonly MeetFacts F; public MeetFacts Before; public MeetRead(MeetFacts f) { F = f; }
        public readonly List<(Named By, string Said, bool Mine)> Lines = new(); public string Owed = "";           // Owed: what was pressed, until FM has gone on from there
        public bool Quick, Sure, Taken, Good, Need; public Spoken Of; public float OfAt, WantAt; public bool Answered, Heard, Twice;   // Quick: FM's window for short talks; Sure: whose it is is known; Of: for which words of his the demands are read
        public TypedValue Who, Agent, With, Subject; public bool Offer, Bare; public Spoken Fed; public bool? Plays; public bool Told; public float Looked;
        public List<Sat> In = new(), Beside = new(); public bool ShowsMood = true, ShowsRoom; public string Mood = "";
        public List<string> High = new(), Acts = new(); public List<(string Said, string Right)> Vows = new(), Aims = new(); public string Sum = "";
    }

    // ---- where it stands ---------------------------------------------------------------------------------------------------------------------------------------

    // A window: in the middle of the screen, wherever FM's own panel begins (it moves as it opens)
    private static bool Windowed(Page p, out float w, out float h, out float k)
    {
        w = h = 1; k = 1; if (p.Panel.panel?.visualTree is not { } root || !(root.layout.height > 100)) return false; k = root.layout.height / Units; if (Math.Abs(k - 1) <= 0.02f) k = 1; k = Math.Clamp(k, 0.5f, 3);
        float tall = MatchGrid.MeetTall(_r?.Meet is { } m ? m.F.Kind : p.Meet ?? MeetKind.Chat); if (root.layout.width / k >= MatchGrid.MeetW + 20 && root.layout.height / k >= tall + 20) { w = MatchGrid.MeetW; h = tall; } return true;
    }
    private static void Centred(Page p)
    {
        if (p.Host == null || p.Panel.panel?.visualTree is not { } root) return; Lands(p); var at = p.Loose ? new Rect(0, 0, 1, 1) : p.Panel.worldBound; var s = p.Host.style; float x = (float)Math.Round((root.layout.width - p.W * p.K) / 2 - at.x), y = (float)Math.Round((root.layout.height - p.H * p.K) / 2 - at.y);
        if (float.IsNaN(x + y) || Math.Abs(x - p.At.x) < 0.5f && Math.Abs(y - p.At.y) < 0.5f) return; p.At = new Vector2(x, y); s.left = x; s.top = y; Behind(p.Behind, -at.x, -at.y, root);
    }
    // What lies behind a window steps back (owner 28 Dec 2026, 22:01, on 0.49: "Pop up interaction windows need better framing"). It lies in FM's panel, so it comes and goes with it,
    // and is never pressed: a press beside the window does what it did
    private const float BehindA = 0.65f;
    private static VisualElement Behind() { var e = new VisualElement { name = "olr-match-day-behind", pickingMode = PickingMode.Ignore }; e.style.position = Position.Absolute; e.style.backgroundColor = KeyFindings.Hex(Olr.Deep, BehindA); return e; }
    private static void Behind(VisualElement e, float x, float y, VisualElement root)
    {
        if (e == null || float.IsNaN(x + y) || !(root.layout.width > 1)) return; float w = root.layout.width, h = root.layout.height; var s = e.style; s.left = x; s.top = y; s.width = w; s.height = h;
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
        var kind = p.Meet.Value; var r = Roomed(now, kind == MeetKind.Team); var m = r.Meet = new MeetRead(new MeetFacts(r.Room) { Kind = kind }) { Quick = p.Panel.name == "QuickChatDynamicCard", Sure = kind != MeetKind.Chat };
        Fm.Once("game.CurrentGameDate", v => { if (r.Over) return; m.F.Today = ContractPlan.GameDate(v?.AsString() ?? ""); r.A.Version++; }); Sought(p, r, now); return r;
    }
    // Whom it is about, by the name FM's page has for him. FM may set the names a moment after the panel
    private static void Sought(Page p, Reading r, float now)
    {
        var m = r.Meet; if (now < m.Looked) return; m.Looked = now + 0.1f; var e = Inside(p);
        if (m.Agent == null && p.Meet == MeetKind.Agent && !m.Quick && On(e, "agent") is { } a) { m.Agent = a; Bond(r, a); }
        if (m.Who == null && p.Meet != MeetKind.Team && (m.Offer ? m.Subject : On(e, p.Meet == MeetKind.Agent && !m.Quick ? "player" : "person")) is { } who) { m.Who = who; About(r, who); }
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
        if (own) Stars(a, who, at, "", s => q.Now = s, s => q.May = s);
        else
        {
            // one of your own players has an agent too: nobody scouts him
            a.Named(who, "Team", q.Club, 1, false, at); a.Ask(who, "Team.KitHome.BackgroundColour", v => q.One = ClubAsk.Colour(v), false, at); a.Ask(who, "Team.KitHome.ForegroundColour", v => q.Two = ClubAsk.Colour(v), false, at); bool set = false; a.Ask(who, "CanViewPlayerInjuryRisk", x => { if (set) return; set = true; bool ours = ClubAsk.Yes(x); Stars(a, who, at, ours ? "" : "Scout", s => q.Now = s, s => q.May = s); if (!ours) Scouted(); }, false, at);
            void Scouted() => a.Ask(who, "PlayerReportForContextTeam", v => { if (v.Get() == null) return; var t = Fm.Rewrap(v); bool seen = false; string none = ""; void Set() => q.Report = seen ? "" : none; a.Ask(t, "HasScoutedInfo", x => { seen = ClubAsk.Yes(x); Set(); }, false, at); a.Words(t, "NoScoutedInfoString", s => { none = s; Set(); }, false, at); }, false, at);
            return;
        }
        T("FullContract.ContractTimeRemainingDecription", s => q.Left = s); T("FullContract.AgreedPlayingTime.DisplayValue", s => q.Time = s); T("TransferStatusDetails.TransferStatusDescription", s => q.Status = s); N("ActiveInterestedClubsCount", n => q.Suitors = n);
        a.Ask(who, "FullContract.MinimumFeeReleaseClauseValue", v => { double n = ClubAsk.Number(v); string s = ClubAsk.Str(v); if (n > 0 || s.Any(char.IsDigit) && s.Any(c => "\u00a3\u20ac$".Contains(c))) q.Clause = MeetRule.Fee(s, n, q.Wage); else if (n <= 0) q.Clause = "None"; }, false, at);
        void Why(string path, List<Named> into) => a.List(who, path, rows => { q.Felt = true; into.Clear(); foreach (var row in rows) { var w = new Named(); into.Add(w); a.Words(row, "Name", s => w.Name = w.Raw = s, false, at); } }, false, at, 20);          // a sentence, with a name in it as a link: Text gives the name alone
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
        void Speak(TypedValue to) { found = true; a.Ask(to, "InteractionIsComplete", x => w.Done = ClubAsk.Yes(x), false, here); Words(r, w, a, to, here); if (r.Meet.Quick) { const string npc = "Actions.PrimaryNpcWithActions.NPC"; a.Ask(to, npc + ".IsAgent", x => w.ByAgent = ClubAsk.Yes(x), false, here); a.Ask(to, npc, x => { if (x.Get() != null) r.Meet.Agent ??= Fm.Rewrap(x); }, false, here); } }
        void Whole(TypedValue v) { if (found || v?.Get() == null || r.Over || r.Now != w) return; found = true; var t = Fm.Rewrap(v); Here(r, t, here); if (r.Meet.Quick) a.Ask(t, "ConversationSubject", x => { if (x.Get() != null) r.Meet.Subject = Fm.Rewrap(x); }, false, here); a.Ask(t, "SpeakTo", x => { if (x.Get() != null) Speak(Fm.Rewrap(x)); }, true, here); }
        void Alone(TypedValue v) { if (found || v?.Get() == null || r.Over || r.Now != w) return; Speak(Fm.Rewrap(v)); }
        if (p.Meet == MeetKind.Agent && !r.Meet.Quick) { if (On(e, "speakto") is { } s) { Alone(s); return; } Fm.Release(Hold); try { Hold.Add(Fm.Within(Fm.Scope(e, out _), "speakto", Alone)); } catch { } }
        else if (On(e, "conversation") is { } c) { Whole(c); return; }
        else { Fm.Release(Hold); try { Hold.Add(Fm.Within(Fm.Scope(e, out _), "conversation", Whole)); } catch { } }
        // by way of who it is with, as FM's page finds it
        var with = p.Meet == MeetKind.Team ? r.Ours : r.Meet.With ?? r.Meet.Who; if (with != null) a.Ask(with, "ConversationEditSession", p.Meet == MeetKind.Agent && !r.Meet.Quick ? v => { if (!found && v.Get() != null) a.Ask(Fm.Rewrap(v), "SpeakTo", Alone, false, here); } : Whole, false, here);
    }
    // Whose window it is: FM has one for short talks and for questions to an agent. False: not known yet, or left to FM
    private static bool Sure(Page p, Reading r, float now)
    {
        var m = r.Meet; if (!m.Quick || m.Sure) return true; bool late = now - p.From > 0.8f; var w = r.Now;
        switch (MeetRule.With(m.Plays, w.ByAgent, w.Asker.Name, m.F.Man.P.Name))
        {
            case MeetRule.Who.Player: if (!MeetWanted(MeetKind.Chat)) { Leave("switched off"); return false; } m.Sure = true; return true;
            case MeetRule.Who.Agent:
                if (!MeetWanted(MeetKind.Agent)) { Leave("an agent's, switched off"); return false; }
                m.Sure = true; p.Meet = m.F.Kind = MeetKind.Agent; p.Framed = p.Took; m.F.Man = new MeetMan();
                // he came himself: the player is the one FM says it is about
                if (m.Plays == false) { m.Offer = true; m.With = m.Agent = m.Who; m.Who = null; m.Looked = 0; Sought(p, r, now); } else About(r, m.Who);
                if (m.Agent != null) Bond(r, m.Agent); r.A.Version++; Note($"Agent: {(m.Offer ? $"he comes with an offer, {(m.Who != null ? "the player is known" : "the player is not known yet")}" : "FM asks him in its window for short talks")}"); return true;
            case MeetRule.Who.Else: Leave("with somebody else"); return false;
            default: if (late) Leave("not known whom it is with"); return false;
        }
    }

    // What the agent asks for, read with everything he says. True: it is in, or FM says there is nothing. No answer of FM's: its own window, but for an offer, where that has no more
    private static bool Demanded(Page p, Reading r, float now)
    {
        var m = r.Meet; if (p.Meet != MeetKind.Agent) return true;
        if (m.Of != r.Now) { m.Of = r.Now; m.OfAt = now; m.WantAt = 0; m.Answered = m.Heard = m.Twice = false; m.Need = m.Owed != "" || m.Lines.Any(l => l.Mine) || _carried is { } c && r.From - c.At < 1.5f; }
        if (m.Who != null && m.Fed != r.Now) { m.Fed = r.Now; Feeds(r); }
        if (m.Who != null && now >= m.WantAt && now - m.OfAt < 5 && (!m.Heard || !m.Twice && now - m.OfAt > 0.6f)) { if (m.Heard) m.Twice = true; m.WantAt = now + (m.Answered ? 0.15f : 0.4f); Wants(r); }
        float since = now - m.OfAt; if (MeetRule.Told(m.Heard, m.Answered, m.Need, r.Now.Done, m.Offer, m.F.Man.P.Is, since)) { if (!m.Heard && !r.Now.Done && (m.Need || !m.Answered) && !m.Bare) { m.Bare = true; Note($"{Name(p)}: {(m.Answered ? "FM says he asks for nothing" : "FM doesn't say what he asks for")}: it goes on"); } return true; }
        if (!m.Answered && since > 1.5f) { Leave("what the agent asks for was not answered"); return false; }
        // nothing can be pressed until it is on the screen
        if (p.Shown) { if (!r.F.Turning) { r.F.Turning = true; p.Light = true; } p.TurnTill = now + 0.1f; }
        return false;
    }
    // What the agent has told of the clubs the player could go to. The only place where FM could have what one of them would pay before it bids (owner 1 Jan 2027, 18:18, on 0.56:
    // "I can't see the offer value?"): a club that is interested has a name and a reason with FM, and no sum
    private static void Feeds(Reading r)
    {
        var m = r.Meet; var of = m.Fed; r.A.List(m.Who, "AgentOfferToClubsInfo", rows =>
        {
            var l = rows.Select(_ => "").ToArray();
            for (int i = 0; i < l.Length; i++) { int k = i; r.A.Words(rows[k], "Name", s => { l[k] = s; if (m.Fed != of || l.Any(q => q == "")) return; m.F.Fed = l.ToList(); r.A.Version++; if (_notes < 300) Note($"Agent: FM has {l.Length} lines of his feedback on clubs, {l.Count(MeetRule.Sum)} with a sum"); }, false); }
            if (l.Length == 0 && m.Fed == of) { m.F.Fed = new(); if (_notes < 300) Note("Agent: FM has none of his feedback on clubs"); }
        }, false, null, 12);
    }
    private static void Wants(Reading r)
    {
        var m = r.Meet; var of = m.Of; var a = r.Wanted.New(r.A.At); a.List(m.Who, "PlayerAgentDemands.AgentPlayerDemandsStrings", rows =>
        {
            if (m.Of != of) return; m.Answered = true; m.F.Wanted = true; var l = new List<Named>(); if (rows.Count == 0) { m.F.Wants = l; m.Heard = false; return; }
            foreach (var _ in rows) l.Add(new Named());
            // shown when every one of them has its words: none is missing without a sign of it
            for (int i = 0; i < l.Count; i++) { var q = l[i]; a.Words(rows[i], "AgentPlayerDemandsStringDataString", s => { q.Name = q.Raw = s; if (m.Of == of && l.All(n => n.Is)) { m.F.Wants = l; if (!m.Heard && m.Good && _p is { } p) p.StandAt = Time.realtimeSinceStartup; m.Heard = true; } }, false); }
        }, false, null, 100);
    }

    // FM opens its window anew after an answer to an agent: what was said goes on in the new one, if it is about the same player
    private static (string Him, MeetKind Kind, List<(Named By, string Said, bool Mine)> Lines, string Owed, MeetFacts Facts, float At)? _carried;
    private static void Carry(Page p) { _carried = p is { Window: true, Shown: true, Shutting: false } && _r?.Meet is { } m && !_r.Now.Done && m.F.Man.P.Is ? (m.F.Man.P.Name, p.Meet.Value, m.Lines.ToList(), m.Owed, m.F, Time.realtimeSinceStartup) : null; }
    private static void Taken(Reading r)
    {
        var m = r.Meet; if (m.Taken || !m.F.Window || !m.F.Man.P.Is || m.Quick && !m.Sure) return; m.Taken = true; if (_carried is not { } c) return; _carried = null;
        if (c.Him == m.F.Man.P.Name && c.Kind == m.F.Kind && r.From - c.At < 1.5f) { m.Before = c.Facts; var now = m.Lines.ToList(); m.Lines.Clear(); m.Lines.AddRange(c.Lines); if (now.Count == 0) m.Owed = c.Owed; else MeetRule.Join(m.Lines, now, r.Room.Boss, c.Owed); r.A.Version++; }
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
        if (m.Quick) a.Words(talk, "ConversationQuickChatSummaryText", s => m.Sum = s, false);
    }

    // ---- from the answers to what the page says -------------------------------------------------------------------------------------------------------------------

    // What FM has of the talk now, put after what is known of it
    private static void Kept(Reading r)
    {
        var m = r.Meet; var w = r.Now; var by = w.Asker.Is ? w.Asker : r.F.Asker; var now = w.Lines.Where(l => !string.IsNullOrEmpty(l.Said)).Select(l => (l.You ? r.Room.Boss : by, l.Said, l.You)).ToList();
        Taken(r); bool on = m.Owed != "" && (w.Done || w.Question != r.Was.Question); MeetRule.Join(m.Lines, now, r.Room.Boss, on ? m.Owed : ""); if (on || now.Count > 0 && m.Lines.Any(l => l.Mine && l.Said == m.Owed)) m.Owed = "";
    }

    private static readonly Regex Scope = new(@"^(Local|Regional|National|Continental|International|Worldwide|Global|World)\b.* Agent$", RegexOptions.CultureInvariant);
    private static void Meeting(Page p, Reading r)
    {
        var m = r.Meet; var f = r.F; var o = m.F; if (o.Kind == MeetKind.Team) Round(r);
        o.In = MeetRule.Take(o.In, o.Kind == MeetKind.Team ? MeetRule.Up(m.In.Concat(m.Beside)) : m.In.Concat(m.Beside).ToList(), m.ShowsMood, r.Room.Turn); foreach (var q in o.In) q.Speaks = f.Asker.Is && !f.Done && q.P.Name == f.Asker.Name;
        if (m.Before is { } was && was.Man.P.Name == o.Man.P.Name) MeetRule.Known(o, was); r.Room.Mood = m.ShowsRoom ? m.Mood : ""; o.Man.Years = MeetRule.Latest(o.Man.Years);
        o.Ended.Clear(); if (f.Done) foreach (var (head, l) in new[] { ("Notable highlights", m.High.Select(s => (s, "")).ToList()), ("Promises", m.Vows), ("Player targets", m.Aims), ("Actions", m.Acts.Select(s => (s, "")).ToList()) }) if (l.Count > 0) o.Ended.Add((head, l));
        o.Sum = f.Done ? m.Sum : ""; bool sums = o.Ended.Count > 0 || o.Sum != ""; if (sums) { f.Question = ""; f.Says.Clear(); } o.Past = MeetRule.Before(m.Lines, f.Question, sums);
        if (f.Paper == "") f.Paper = o.Kind == MeetKind.Agent ? o.Man.P.Is ? $"{o.Man.P.Name}'s agent" : "" : o.In.Find(q => q.P.Name == f.Asker.Name)?.Standing ?? (o.Kind == MeetKind.Team ? "" : o.Man.P.Name == f.Asker.Name ? o.Man.Plays : "");
        // nothing to say but what ends it: that is the answer
        if (f.Says.Count == 0 && f.More.Count > 0 && !f.Done) { f.Says.AddRange(f.More); f.More.Clear(); f.Open = ""; }
        MeetRule.WayOut(f);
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
