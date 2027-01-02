using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes;
using SI.Bindable;
using SI.Bindable.Reference.Core;
using SI.Core;
using UnityEngine;

namespace Outlier;

internal static class Probe
{
    // 0.7.79: every part's call is a delegate made once. The lambdas here made a closure and ~40 delegates every frame
    // (about 150 KB a second of garbage, enough on its own to bring on a .NET collection every half minute, and a
    // collection tipped by them landed outside every part's time: 0.7.78's 20.6 ms frame with no part over 2 ms).
    // Each is a lambda, not the method itself: a lambda's body is compiled when its part first runs, inside Run's try,
    // so a module that fails to load (an FM update changing a type it uses) still stops only its own part.
    private static readonly Action<float> PMatch = t => MatchMode.Tick(t), PGc = t => { GcPace.Tick(t); MemoryNote.Tick(t); }, PData = t => Data.Tick(t),
        PTeam = t => KeyFindings.AskTeam(), PKeyFindings = t => KeyFindings.Tick(t), PPerfTable = t => PerfTable.Tick(),
        PLeague = t => League.Tick(t), PWorld = t => World.Tick(t), POtherLeagues = t => OtherLeagues.Tick(t), PSquad = t => Squad.Tick(t), PPop = t => ScatterPop.Tick(t),
        PPlayerIcon = t => PlayerIcon.Tick(t), PFaces = t => Faces.Tick(t), PSections = t => { HubKeep.Frame(); HubHeader.Frame(); TileRows.Frame(); Picker.Frame(); }, PSlots = t => { Slots.Tick(t); TacticCheck.Tick(t); },
        PFormations = t => Formations.Tick(t), PLoans = t => Loans.Tick(t), PYouth = t => Youth.Tick(t), PPlanner = t => Planner.Tick(t), PFixtureStats = t => FixtureStats.Tick(t),
        PClubSite = t => ClubSite.Tick(t), PClubPage = t => ClubPage.Tick(t), PCompSite = t => CompSite.Tick(t), PCompTable = t => CompTable.Tick(t), PCompStats = t => CompStats.Tick(t), POverTime = t => OverTime.Tick(t), PHome = t => HomeSite.Tick(t), PFixtureOpen = t => FixtureOpen.Tick(t), PClubHistory = t => ClubHistory.Tick(t), PSaveCheck = t => { SaveLoad.Tick(t); SaveCheck.Tick(t); }, PContracts = t => Contracts.Tick(t), PFinanceWages = t => FinanceWages.Tick(t), PTransferHistory = t => TransferHistory.Tick(t), PRecruitData = t => RecruitData.Tick(t), PRecruitPages = t => RecruitPages.Tick(t), PTrainingPages = t => TrainingPages.Tick(t), PPlannerPages = t => PlannerPages.Tick(t), PFeedback = t => FeedbackPage.Tick(t), PManagerPage = t => ManagerPage.Tick(t), POppShape = t => OppShape.Tick(t), POppPage = t => OppPage.Tick(t), POppReport = t => OppReport.Tick(t), PRatingStrip = t => RatingStrip.Tick(t), PProCon = t => { ProCon.Tick(t); FlagRows.Tick(t); }, PHidden = t => HiddenView.Tick(t), PCompLeaders = t => CompLeaders.Tick(t), PNegotiation = t => Negotiation.Tick(t), PCompPage = t => CompPage.Tick(t), PMatchUp = t => MatchUp.Tick(t), PCompare = t => Compare.Tick(t), PProfileFill = t => ProfileFill.Tick(t),
        PChartTint = t => Charts.Tick(t), PTip = t => Tip.Tick(t), PExpand = t => Expand.Tick(t), PCaptions = t => Captions.Tick(t),
        PProjection = t => { Projection.Tick(t); MessageGraph.Tick(t); InsightPlot.Tick(t); }, PZones = t => ZoneMaps.Tick(t), PLastMatch = t => { LastMatch.Tick(t); LastMatchOpen.Tick(t); LastMatchMen.Tick(t); SetPiecePage.Tick(t); }, PFinance = t => Finance.Tick(t),
        PStaff = t => Staff.Tick(t), PProcTime = t => { ProcTime.Tick(t); DayWatch.Tick(t); }, PCompColour = t => CompColour.Tick(t), PCellColour = t => CellColour.Tick(t), POwnViews = t => OwnColumns.Tick(t),
        PScreenFill = t => ScreenTime.Tick(t), PHover = t => Hover.Tick(t), PMatchCard = t => MatchCard.Tick(t), PMatchDay = t => MatchDay.Tick(t), PPress = t => PressPage.Tick(t), PMatchNow = t => MatchNow.Tick(t), PMatchShape = t => MatchShape.Tick(t), PMatchTool = t => MatchTool.Tick(t), PMatchTable = t => MatchTable.Tick(t), PMatchWatch = t => MatchWatch.Tick(t),
        PCensus = t => Census.Tick(t), PTableHeads = t => TableHeads.Tick(t), PMload = t => MatchLoadFade.Tick(t), PStartKeep = t => StartKeep.Tick(t), PStartScreen = t => StartScreen.Tick(t),
        PFade = t => Fade.Tick(), PHomeTurn = t => HomeTurn.Tick(t), PPicture = t => PagePicture.Tick(t), PPlaces = t => PagePlaces.Tick(t), PPageKeep = PageKeep.Tick, PNews = NewsSite.Tick, PLtDiag = t => LtDiag.Tick(t), PDump = t => Dump.Tick(t), PRelease = t => Fm.Pump(),
        PRail = Rail.Tick, PMarks = t => Marks.Tick(t), PPitchNames = t => { PitchNames.Tick(t); PitchFaces.Tick(t); PitchFrame.Tick(); PickStays.Tick(t); }, PPitchStill = t => PitchStill.Tick(t), PPitchPlaces = t => PitchPlaces.Tick(t), PTacticStars = t => TacticStars.Tick(t), PInstructionData = t => InstructionData.Tick(t), PTeamFigures = t => TeamFigures.Tick(t), PIntensity = t => IntensityMarks.Tick(t), PClubScale = t => { ClubScale.Tick(t); FindingMen.Tick(t); }, PTacticSetup = t => TacticSetup.Tick(t), PStaffDuties = t => StaffDuties.Tick(t), PStaffOffers = t => StaffOffers.Tick(t), PCrew = t => CrewPages.Tick(t), PEditor = t => EditorPage.Tick(t), PNxgn = t => NxgnPage.Tick(t), PMsgFrame = t => MessageFrame.Tick(t), PArchive = t => { MessageKeep.Tick(t); ArchivePage.Tick(t); }, PCardCancel = t => CardCancel.Tick(t), PPickPlayer = t => PickPlayer.Tick(t), PRoleMap = t => RoleMap.Tick(t), PEditSearch = t => EditSearch.Tick(t), PSearchGroups = t => SearchGroups.Tick(t), PSetPieceNames = t => SetPieceNames.Tick(t),
        PFrameRate = t => FrameRate.Tick(t), PSeasonKeep = t => SeasonKeep.Tick(t), PGraphics = t => MatchGraphics.Tick(t), PWarm = t => Warm.Tick(!MatchMode.Live && League.BeforeCareer), PInputs = t => Inputs.Tick(t), PTheme = t => { ThemeUi.Tick(t); AttrInk.Tick(); TableRows.Tick(t); Shade.Tick(t); }, PPrefs = t => { PrefPage.Tick(t); MatchPrefs.Tick(t); PrefHelp.Tick(); PrefReturn.Tick(t); }, PScale = t => ScaleUi.Tick(t), PContinue = t => ContinueCard.Tick(t), PMenus = t => Menus.Tick(t), PLaunch = t => Launch.Tick(t), PLoader = t => Loader.Tick(t);

    public static void Tick()
    {
        float t = Time.realtimeSinceStartup;
        Idle.BeginFrame(t);   // 0.8.0: this frame's budget for background reads
        // Each part runs on its own, so one fault can't stop the rest; its error is logged a few times, not every frame.
        Run("match", PMatch, t);
        Run("framerate", PFrameRate, t);   // after 0.33: how many frames a second FM draws
        Run("graphics", PGraphics, t);   // after 0.40: how finely a match is drawn
        Run("launch", PLaunch, t);   // 0.10.9: FM's start-up clips; nothing once they are over
        // 0.7.79: .NET collections paced (GcPace): a small one at the start of the frame, not a large one in any part
        Run("gc", PGc, t);
        // 0.7.66: before a career, compile Outlier ahead (0.7.79: timed as its own part, "warm", in perf.tsv; kept out of the
        // slow-frame lines, which are for the career and would otherwise be used up on the start screen)
        Run("warm", PWarm, t, false);
        if (!MatchMode.Live)
        {
            // the game world (0.7.62: none of this runs during a match; the owner 22:32 "still jittery")
            if (Data.Enabled) Run("data", PData, t);
            Run("team", PTeam, t);   // 0.8.0: our club's name (scatters mark it) asked apart from Key Findings, which may be off
            Run("clubscale", PClubScale, t);   // the league's clubs, for every team graph's scale: before the pages that wait for it
            Run("keyfindings", PKeyFindings, t);
            Run("perftable", PPerfTable, t);
            Run("league", PLeague, t);
            Run("otherleagues", POtherLeagues, t);   // 0.10.14: the league of a player looked at, when it isn't ours
            Run("inputs", PInputs, t);   // 0.8.1: two looks at FM's input actions (WTS idea 23), nothing bound
            if (World.Enabled) Run("world", PWorld, t);
            Run("squad", PSquad, t);
            Run("seasonkeep", PSeasonKeep, t);   // for the version after 0.57: every match and season kept, for the Data Hub's Over Time
            Run("pop", PPop, t);
            Run("playericon", PPlayerIcon, t);
            Run("faces", PFaces, t);
            Run("sections", PSections, t);
            Run("slots", PSlots, t);
            Run("formations", PFormations, t);
            Run("loans", PLoans, t);
            Run("youth", PYouth, t);
            Run("planner", PPlanner, t);
            Run("fixturestats", PFixtureStats, t);
            Run("savecheck", PSaveCheck, t);   // 0.10.23: what the game holds for the managers and clubs read
            Run("clubsite", PClubSite, t);
            Run("clubpage", PClubPage, t);   // 0.10.15: a club's own page
            Run("clubhistory", PClubHistory, t);   // 0.10.15: Club > Club History
            Run("contracts", PContracts, t);   // 0.10.1: the wage timeline on Recruitment > Contracts
            Run("financewages", PFinanceWages, t);   // 0.10.2: wages by squad status on Finances > Wages
            Run("transferhistory", PTransferHistory, t);   // 0.10.14: Recruitment > Transfer History as three lists
            Run("managerpage", PManagerPage, t);   // 0.10.15: a manager's profile, yours and others'
            Run("training", PTrainingPages, t); Run("planner page", PPlannerPages, t);   // 0.49: Training's pages
            Run("recruit", PRecruitPages, t);   // 0.10.22: Scouting (Find Players) and Transfers
            Run("feedback", PFeedback, t);   // 0.12: Club Vision > Performance Feedback
            Run("recruitdata", PRecruitData, t);   // 0.10.15: Recruitment > Player Database, the data list
            Run("oppreport", POppReport, t);   // after 0.11: that Overview as one page of Outlier's
            Run("oppshape", POppShape, t);   // 0.10.5: how they line up, on a team report's Overview
            Run("opppage", POppPage, t);   // 0.10.14: the rest of that Overview tidied, both sides in the league
            Run("negotiation", PNegotiation, t);   // 0.10.12: the figures beside the terms of a contract or transfer
            Run("comppage", PCompPage, t);   // 0.10.14: Portal > Competitions appears once, filled
            Run("hidden", PHidden, t);   // 0.49: the hidden attributes on a player's Overview
            Run("procon", PProCon, t);   // after 0.16: the squad list on a player's Overview
            Run("ratingstrip", PRatingStrip, t);   // 0.10.9: the last 20 ratings on a player's profile
            Run("overtime", POverTime, t);   // for the version after 0.57: the Data Hub's Over Time
            Run("compstats", PCompStats, t);   // after 0.16: Competition > Stats as three pages of Outlier's
            Run("home", PHome, t);   // for 0.18: Portal > Overview in Outlier's layouts
            Run("fixtureopen", PFixtureOpen, t);   // after 0.42: the match pressed on Home, in the Fixture Schedule
            Run("comptable", PCompTable, t);   // after 0.14: Competition > Stages, the table
            Run("compsite", PCompSite, t);   // after 0.13: a competition's own Overview as one page of Outlier's
            Run("compleaders", PCompLeaders, t);   // 0.10.9: the league's per-90 leaders under a competition's table
            Run("matchup", PMatchUp, t);
            Run("compare", PCompare, t);
            Run("profilefill", PProfileFill, t);
            Run("charttint", PChartTint, t);
            Run("rail", PRail, t);   // 0.10.17: the page list down the left
            EscapeKey.Hears();
            Run("marks", PMarks, t);   // 0.12: its bookmarks in categories
            Run("menus", PMenus, t);   // the details on open drop-down and right-click menus
            Run("tip", PTip, t);
            Run("expand", PExpand, t);
            Run("captions", PCaptions, t);   // 0.7.68: before Projection, which waits on it
            Run("projection", PProjection, t);
            Run("zones", PZones, t);
            Run("lastmatch", PLastMatch, t);   // 0.19
            Run("finance", PFinance, t);
            Run("staff", PStaff, t);
            Run("proctime", PProcTime, t);
            Run("continue", PContinue, t);   // for 0.18: the Continue pop-up as one panel
            Run("compcolour", PCompColour, t);
            Run("cellcolour", PCellColour, t);   // 0.10.7: average ratings by percentile, attributes on the comparison
            Run("ownviews", POwnViews, t);   // 0.19: the Player Database's own views: names, headings, sums
            Run("screenfill", PScreenFill, t);
        }
        // match work, and what both need: the player hover card (on a hover only), the match's Key Statistics headers,
        // the census (in a match: those tables only, 0.25 ms a frame), the match loading box, fades already running,
        // layout dumps on request, binding releases
        Run("theme", PTheme, t);   // after 0.30: the club tint, moved attribute limits
        Run("prefs", PPrefs, t);   // Preferences > Outlier
        Run("scale", PScale, t);   // 0.10.0: the colour scale and its key
        Run("hover", PHover, t);
        Run("pitchplaces", PPitchPlaces, t);   // 0.32: a marker gliding to its new role's place; nothing otherwise
        Run("pitchstill", PPitchStill, t);   // 0.15: before the names are measured
        Run("pitchnames", PPitchNames, t);   // 0.10.23: long names on the Tactics pitch, in a match too
        Run("tacticstars", PTacticStars, t);   // after 0.30: a player's ability in the tactic where FM has none
        Run("instructiondata", PInstructionData, t);   // 0.11: the chart on a player's instructions
        Run("teamfigures", PTeamFigures, t);   // 0.13: the team's figures beside its instructions
        Run("intensity", PIntensity, t);   // after 0.51: what each team instruction does to the intensity
        Run("tacticsetup", PTacticSetup, t);   // Create New Tactic: the pictures on its cards, the squad in the formation
        Run("staffduties", PStaffDuties, t);   // Staff > Responsibilities: who has what
        Run("archive", PArchive, t);   // Messages: every message kept as text, and the archive of those put aside by hand
        Run("nxgn", PNxgn, t);   // Messages: the NXGN list, with "Scout all" and "Shortlist all"
        Run("messageframe", PMsgFrame, t);   // Messages: who or what each is about beside it, and job offers, match findings and news in the same frame
        Run("editor", PEditor, t);               // the in-game editor's panel
        Run("crew", PCrew, t);                 // Staff > Overview, the three teams, All Staff
        Run("staffoffers", PStaffOffers, t);   // Staff > Staff Recruitment > offers, by department
        Run("editsearch", PEditSearch, t);   // 0.15: Edit Search on one page
        Run("searchgroups", PSearchGroups, t);   // after 0.55: the players who fit its attribute groups
        Run("cardcancel", PCardCancel, t);   // 0.15: Cancel on the roles and a player's instructions
        Run("pickplayer", PPickPlayer, t);   // after 0.32: picking a player for a position; only while that pop-up is open
        Run("rolemap", PRoleMap, t);   // 0.15: what a role does, moving; only while the roles are open
        Run("setpiecenames", PSetPieceNames, t);   // 0.11: names on the Set Pieces pitch, kept apart
        Run("matchcard", PMatchCard, t);
        Run("matchday", PMatchDay, t);   // after 0.18: the screens around a match
        Run("news", PPress, t);   // after 0.24: the news after a match
        Run("matchnow", PMatchNow, t);   // 0.20: the page while a match is played
        Run("matchwatch", PMatchWatch, t);   // 0.19.1: what comes and goes while a match plays, for the log
        Run("matchshape", PMatchShape, t);   // 0.20: Tactics while a match is on
        Run("matchtool", PMatchTool, t);     // 0.20: Penalties and Opposition Instructions while a match is on
        Run("matchtable", PMatchTable, t);   // after 0.18: the table on Tactics during a match
        // The league, where a match began before it was read (owner 27 Dec 2026, of 0.41: "No season stats are displayed.": a save loaded 14 seconds before kick-off): read during the
        // match, only between highlights or while a player's card is open, by the same small steps as elsewhere. Once it is there, not again before the match is over
        if (MatchMode.Live && !League.Ready && MatchNow.Up) Run("league", PLeague, t);
        // a tip that is up has to be looked after until it is gone: with the card it belonged to closed in a highlight, nothing of ours is up any more, and it stayed (0.46.1: "Close")
        bool served = MatchMode.Live && (MatchDay.Up || MatchNow.Up || MatchShape.Up || MatchTool.AnyUp || Tip.Up);
        if (served || MatchMode.Live && MatchNow.Bars) { Run("faces", PFaces, t); Run("playericon", PPlayerIcon, t); if (served || MatchNow.MouseOnBars) Run("tip", PTip, t); }   // which rest in a match otherwise
        Run("census", PCensus, t);
        Run("tableheads", PTableHeads, t);
        Run("startkeep", PStartKeep, t);     // after 0.27: what the start screen shows of the last career
        Run("startscreen", PStartScreen, t);
        Run("mload", PMload, t);
        Run("fade", PFade, t);
        Run("news", PNews, t);             // after 0.50: right after the fades, what is still to come on a page they have just shown
        Run("pagekeep", PPageKeep, t);     // after 0.51.0: may the pages beside the screen stay?
        Run("hometurn", PHomeTurn, t);     // after 0.37, right after the fades: is Home in sight yet?
        Moves(t);
        Run("places", PPlaces, t);         // after 0.55.0: before the next, which asks whether the lists of the page that comes stand
        Run("pagepicture", PPicture, t);   // after 0.39.1: taken when nothing moves
        if (OpenWait.On) OpenWait.Tick(t);   // after 0.41.0
        Run("loader", PLoader, t);   // 0.10.18: the passing move while something loads
        Run("ltdiag", PLtDiag, t);
        Run("dump", PDump, t);
        Run("release", PRelease, t);
    }

    private static readonly Action<float> BFade = t => Fade.Between(), BHomeTurn = t => HomeTurn.Tick(t), BTiles = t => TileRows.Between(), BCancel = t => CardCancel.Between(), BRoles = t => RoleMap.Between(), BHover = t => Hover.Between(),
        BDay = t => MatchDay.Between(), BTip = t => Tip.Between(), BStart = t => StartScreen.Between(), BProc = t => ProcTime.Between(t), BContinue = t => ContinueCard.Between(), BPages = t => ClubView.Between(), BPress = t => MatchNow.Between(), BWheel = t => HubKeep.Listen(), BDuties = _ => StaffDuties.Listen(),
        BStay = _ => PageStay.Between(), BPicture = _ => PagePicture.Between(), BTurns = _ => MatchNow.Turns(), BLive = _ => MatchNow.Lived(Beat.Step), BCarry = _ => MatchShape.Carried(), BGround = _ => MatchGround.Between(), BLit = _ => PrefHelp.Between(), BMload = _ => MatchLoadFade.Between(), BGlide = Glide.Between, BGlideOpen = Glide.Go, BRows = RowPace.Tick;

    // What moves whatever its page does: in every frame, a beat or not. A page that lies under a pop-up isn't looked at in each beat, and its tiles
    // stood still in every third frame for it.
    private static void Moves(float t)
    {
        RowPace.Frame(Time.unscaledDeltaTime); PageKeep.Frame(Time.unscaledDeltaTime); MatchDay.Timed(); PagePlaces.Frame(); PagePicture.Frame();
        if (RowPace.Moving) { if (RowPace.Off) RowPace.Tick(t); else Run("rowpace", BRows, t, false); }      // after 0.51.0: first, FM lays them out in this same frame; its rows are FM's
        if (PageStay.Moving) Run("pagestay", BStay, t);
        if (PagePicture.Moving) Run("pagepicture", BPicture, t);
        if (ClubView.Moving) Run("pages", BPages, t);
        if (MatchNow.Turning) Run("matchnow", BTurns, t);
        if (MatchNow.Living) Run("matchlive", BLive, t);
        if (MatchShape.Carrying) Run("matchshape", BCarry, t);
        if (MatchGround.Moving) Run("matchnow", BGround, t);
        if (MatchDay.Moving) Run("matchday", BDay, t);      // after 0.54: until then only between two beats, and at 60 frames a second there are none: a talk that had left stayed on the screen
        if (PrefHelp.Moving) Run("prefs", BLit, t);
        if (MatchLoadFade.Moving) Run("mload", BMload, t);
        if (Glide.Moving) Run("glide", BGlide, t);
        if (Glide.Due) Run("glideopen", BGlideOpen, t, false);      // what FM does for the page is FM's
        Watched();
    }

    // Something is on its way that will be over in a moment
    internal static bool Fading => Fade.Moving || PagePicture.Even || ClubView.Moving || ContinueCard.Moving || TileRows.Moving || Hover.Moving || Tip.Moving || CardCancel.Moving
        || PitchPlaces.Moving || MatchDay.Moving || MatchNow.Turning || MatchNow.Growing || MatchGround.Moving;

    // For the log: a movement that did not go evenly, and whose the long frame was. A frame's length is known in the next one
    private static readonly FrameRule.Even _even = new();
    private static int _unevenNotes;
    private static void Watched()
    {
        bool moves = Fading;
        if (!moves && !_even.On) return;
        if (_even.Frame(moves, Time.unscaledDeltaTime, _lastPluginMs)) _evenParts = Top(PrevParts);
        if (_even.On || !_even.Uneven || _unevenNotes++ >= 40) return;
        Out.Line($"moves: {_even.Frames} frames in {_even.Took * 1000:0} ms, {_even.Long} long, the longest {_even.Worst * 1000:0} ms, Outlier {_even.Own:0.0} ms of it ({_evenParts})");
    }
    private static string _evenParts = "";

    // After 0.33: a frame between two beats (Beat). What is moving goes on, so that it is as smooth as the monitor allows; everything else waits
    // for the beat. Each asks nothing of the game while nothing of its own moves.
    public static void Between()
    {
        FrameParts.Clear(); _frameMs = 0;
        float t = Time.realtimeSinceStartup;
        if (Fade.Moving) Run("fade", BFade, t);
        if (HomeTurn.Moving) Run("hometurn", BHomeTurn, t);
        Moves(t);
        if (ContinueCard.Moving) Run("continue", BContinue, t);
        if (ProcTime.Moving) Run("proctime", BProc, t);
        if (TileRows.Moving) Run("sections", BTiles, t);
        if (Hover.Moving) Run("hover", BHover, t);
        if (Tip.Moving) Run("tip", BTip, t);
        if (CardCancel.Moving) Run("cardcancel", BCancel, t);
        if (RoleMap.Runs) Run("rolemap", BRoles, t);
        if (PitchPlaces.Moving) Run("pitchplaces", PPitchPlaces, t);
        if (StartScreen.Moving) Run("startscreen", BStart, t);
        if (Loader.Moving) Run("loader", PLoader, t);
        if (MatchMode.Live) Run("matchnow", BPress, t); else if (HubKeep.Listens) Run("sections", BWheel, t);
        if (StaffDuties.Listens) Run("staffduties", BDuties, t);
        EscapeKey.Hears();
        Marks.Hears(); EditSearchKeys.Hears();
        if (MatchMode.Live) MatchMode.Frame(Time.unscaledDeltaTime, _lastPluginMs, _frameMs, TopNow);
        _lastPluginMs = _frameMs;
        PrevParts.Clear(); PrevParts.AddRange(FrameParts);
    }

    private static readonly Dictionary<string, int> Errors = new();

    // 0.7.56 (owner 19:34 "something is causing gameplay to stutter very occasionally"): every part is timed;
    // a frame where Outlier's own work passes 4 ms logs its slowest parts, and a game frame over 80 ms logs
    // whether Outlier was busy in it and whether a garbage collection ran (.NET side and the game's IL2CPP side).
    // 0.7.79: each part's .NET allocation and the .NET collections inside it are counted too (perf.tsv; a slow frame's
    // line names the part a collection ran in and how long its pause was), and the frame's part list is copied, not
    // turned into text, unless a line is written.
    private static readonly List<(string Part, double Ms)> FrameParts = new(), PrevParts = new();
    private static double _frameMs;
    private static int _longNotes, _matchLongNotes, _spikeNotes, _hitchNotes, _matchSpikeNotes, _matchHitchNotes;
    private static float _spikeAt, _longAt, _hitchAt;
    private static double _lastPluginMs;
    // collection counts (.NET gen0+, gen1+, gen2; the game's) at the start of this frame's Outlier work and of the previous
    // frame's: a hitch line counts those between the two (0.7.79, code review: counted from frame end to frame end, it also
    // took in this frame's own paced collection, which runs after the hitch)
    private static int _b0 = -1, _b1, _b2, _bi = -1, _p0 = -1, _p1, _p2, _pi = -1;
    // 0.7.88: the collection counts at this frame's start, for a part's own slow-frame line (Census.SlowFrame)
    public static int FrameNetGc0 => _b0;
    public static int FrameGameGc0 => _bi;
    private static string _gcPart;
    private static readonly Func<string> TopNow = () => Top(FrameParts);

    public static void BeginFrame()
    {
        FrameParts.Clear(); _frameMs = 0; _gcPart = null;
        _p0 = _b0; _p1 = _b1; _p2 = _b2; _pi = _bi;
        _b0 = GC.CollectionCount(0); _b1 = GC.CollectionCount(1); _b2 = GC.CollectionCount(2);
        try { _bi = Il2CppSystem.GC.CollectionCount(0); } catch { _bi = -1; }
    }

    // "census 1.2, league 0.8": a frame's three slowest parts of 0.3 ms or more
    private static string Top(List<(string Part, double Ms)> parts)
    {
        if (parts.Count == 0) return "";
        var sorted = new List<(string Part, double Ms)>(parts);
        sorted.Sort((x, y) => y.Ms.CompareTo(x.Ms));
        var sb = new StringBuilder();
        for (int i = 0; i < sorted.Count && i < 3; i++)
        {
            if (sorted[i].Ms < 0.3) break;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(sorted[i].Part).Append(' ').Append(sorted[i].Ms.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture));
        }
        return sb.ToString();
    }

    // the last .NET collection's pause (ms), for a log line only
    private static string LastPause()
    {
        try
        {
            var info = GC.GetGCMemoryInfo(GCKind.Any);
            var p = info.PauseDurations;
            return p.Length > 0 ? $"{p[0].TotalMilliseconds:0.0} ms pause, gen{info.Generation}" : "";
        }
        catch { return ""; }
    }

    public static void EndFrame()
    {
        float now = Time.realtimeSinceStartup;
        // the previous frame's length is known now: was it a hitch?
        float dt = Time.unscaledDeltaTime;
        bool m = MatchMode.Live;
        if (m) MatchMode.Frame(dt, _lastPluginMs, _frameMs, TopNow);
        // separate budgets in and out of matches, so the game world can't use up the match's lines (B59)
        if (_p0 >= 0 && dt > 0.08f && (m ? _matchHitchNotes < 15 : _hitchNotes < 100) && now - _hitchAt > 1f)
        {
            if (m) _matchHitchNotes++; else _hitchNotes++;
            _hitchAt = now;
            Out.Line($"perf: {(m ? "match " : "")}hitch {dt * 1000:0} ms; Outlier's previous frame {_lastPluginMs:0.0} ms ({Top(PrevParts)}); .NET GC +{_b0 - _p0}/{_b1 - _p1}/{_b2 - _p2}, game GC {(_bi >= 0 && _pi >= 0 ? "+" + (_bi - _pi) : "?")}");
        }
        _lastPluginMs = _frameMs;
        PrevParts.Clear();
        PrevParts.AddRange(FrameParts);
        // 0.7.79: the slow-frame threshold leaves out a paced collection's own time (its length is in perf.tsv and the
        // "gc:" lines), so these lines stay about Outlier's work; a frame over it still names any collection in it
        double own = _frameMs - GcPace.FrameMs;
        // 0.13: a frame over 15 ms has lines of its own: the short ones of the first two minutes used them all up in 0.12.0
        bool wide = own > 15 && (m ? _matchLongNotes < 10 : _longNotes < 20) && now - _longAt > 0.5f;
        if (wide || (m ? own > 1 && _matchSpikeNotes < 8 : own > 4 && _spikeNotes < 10) && now - _spikeAt > 2f)
        {
            if (wide) _longAt = now;
            if (wide && m) _matchLongNotes++; else if (wide) _longNotes++; else if (m) _matchSpikeNotes++; else _spikeNotes++;
            _spikeAt = now;
            int gcs = GC.CollectionCount(0) - _b0;
            string gc = gcs <= 0 ? "; no .NET collection" :
                $"; .NET collection +{gcs}{(_gcPart != null ? " in " + _gcPart : " outside the parts")} ({LastPause()})";
            // 0.7.88 (P1: the 26.2 ms census frame's line could not say whether the game's own collector ran in it)
            int ig = -1;
            try { ig = Il2CppSystem.GC.CollectionCount(0); } catch { }
            string game = _bi >= 0 && ig >= 0 ? $", game GC +{ig - _bi}" : "";
            Out.Line($"perf: {(m ? "match: " : "")}Outlier frame {_frameMs:0.0} ms: {Top(FrameParts)}{gc}{game}");
        }
    }

    private static void Run(string what, Action<float> a, float t, bool inFrame = true)
    {
        if (Settings.PartOff(what)) return;   // 0.8.0: switched off in outlier.cfg, or stopped after repeated failures
        long t0 = Stopwatch.GetTimestamp();
        long b0 = GC.GetAllocatedBytesForCurrentThread();
        int c0 = GC.CollectionCount(0);
        BlackBox.In(what);
        try { a(t); }
        catch (Exception e)
        {
            Errors.TryGetValue(what, out int n);
            Errors[what] = ++n;
            if (n <= 3 || n % 5000 == 0) Out.Line($"tick error in {what} (#{n}): {e.GetType().Name}: {e.Message}{(e.InnerException != null ? " / " + e.InnerException.Message : "")}");
            // 0.8.0 (WTS idea 3): a part failing again and again stops, instead of throwing every frame
            if (Settings.Failed(what, t))
                Out.Line($"settings: {what} stopped for this session after {Settings.FailLimit} errors in {Settings.FailWindow:0} s (last: {Settings.FirstLine(e.Message)}); FM's own view shows once FM rebuilds that screen");
        }
        double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
        BlackBox.Done();
        long bytes = GC.GetAllocatedBytesForCurrentThread() - b0;
        if (GC.CollectionCount(0) != c0) _gcPart ??= what;
        if (inFrame)
        {
            _frameMs += ms;
            if (ms >= 0.3) FrameParts.Add((what, ms));
        }
        Perf.Part(what, ms, bytes);   // 0.7.63: the minute's perf.tsv line (Outlier's time per part); 0.7.79: and its allocation
    }

    public static void Safe(string what, Action a)
    {
        try { a(); }
        catch (Exception e) { Out.Line($"{what}: FAILED {e.GetType().Name}: {e.Message}"); }
    }
}

// Everything that talks to FM's binding system.
internal static class Fm
{
    private static Bindings _b;
    // One ask: what has to live for as long as FM can answer it. Over, it empties: what an answer was for, whole readings with the places they
    // asked from, would otherwise stay as long as what FM calls does (to 0.14.0: 256 places made in the owner's 17 minutes, none given back).
    private sealed class Asked : Ask<Bindings.ValueChangedCallback, TypedValue>
    {
        public Il2CppSystem.Object Owner = new();
        public Bindings.ValueChangedCallback Mine;      // this ask's own word for what FM calls: what its page holds, so that one given back late is never taken for the ask that came after it
        public Bindings.Key Key;
        public AskWatch.Kind Kind;
        protected internal override void Came() { if (Waiting.Remove(this)) Kind.Came++; }
        protected internal override void Over() { Owned.Remove(Mine); Owner = null; }
    }

    // What FM calls when it answers, used for one ask after another, and whose each answer is: Replies. [Views] AsksReused, read at the first ask
    private static Replies<Bindings.ValueChangedCallback, TypedValue> _replies;
    private static Replies<Bindings.ValueChangedCallback, TypedValue> Heard => _replies ??= new(hears =>
    {
        Action<Bindings.Key, TypedValue> fms = (key, v) => hears(key.m_key, v);
        return DelegateSupport.ConvertDelegate<Bindings.ValueChangedCallback>(fms);
    }, () => Clock, Out.Line, Settings.On("AsksReused"));
    private static double Clock => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;

    // The asks FM can still answer, by what their page holds of them: that very object, not FM's behind it, which is another ask's later
    private static readonly Dictionary<Bindings.ValueChangedCallback, Asked> Owned = new(ReferenceEqualityComparer.Instance);
    private static readonly Queue<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> ToRelease = new();
    // Let go of without an answer: FM may still be at it, and what it calls is free only once it has
    private static readonly Queue<(Asked Ask, double Until)> Late = new();
    public static int Open => Owned.Count;
    // For the log at a Continue (ContinueRun): all asks so far, the pieces they were made with, and what FM's memory holds
    public static string Held => $"{Heard.Count}, {Open} not answered, FM's memory {MemoryMb} MB";
    public static long MemoryMb { get { try { return IL2CPP.il2cpp_gc_get_used_size() >> 20; } catch { return -1; } } }

    private static Asked Ask(string path, Action<TypedValue> sink, bool stands = false)
    {
        var ask = new Asked { Path = path, Sink = sink, Stands = stands };
        Heard.Give(ask); ask.Mine = new(ask.On.Fms.Pointer);
        return Owned[ask.Mine] = ask;
    }

    public static Bindings B
    {
        get
        {
            if (_b != null) return _b;
            var map = GameSubsystems.s_typeToSubsystem;
            if (map != null && map.TryGetValue(Il2CppType.Of<BindingSubsystem>(), out var sub) && sub != null)
                _b = new BindingSubsystem(sub.Cast<Il2CppSystem.Object>().Pointer);
            return _b;
        }
    }

    public static Il2CppSystem.ReadOnlySpan<char> Span(string s) => Il2CppSystem.MemoryExtensions.AsSpan(s);

    // A list for one of FM's tables, as its lists take one. A table's own way (StreamedTable.SetList) asks for the user's order too, and FM may
    // answer that with its whole list again. The method is called as it stands in the list's class, not the table's in its place.
    internal static unsafe void ListOnly(StreamedListView table, Il2CppSystem.Collections.IList rows)
    {
        IntPtr set = IL2CPP.il2cpp_class_get_method_from_name(Il2CppClassPointerStore<StreamedListView>.NativeClassPtr, "SetList", 1), fault = IntPtr.Zero;
        if (set == IntPtr.Zero) throw new InvalidOperationException("no SetList");
        var args = stackalloc void*[1]; args[0] = (void*)IL2CPP.Il2CppObjectBaseToPtr(rows);
        IL2CPP.il2cpp_runtime_invoke(set, IL2CPP.Il2CppObjectBaseToPtr(table), args, ref fault);
        GC.KeepAlive(rows); GC.KeepAlive(table);
        if (fault != IntPtr.Zero) throw new InvalidOperationException("FM's list refused its rows");
    }

    // One of FM's value types that holds a reference (BindingPath: one string), put in a list of FM's. Such a type is a class in the
    // interop DLLs, and their own list.Add hands FM the address of its box in place of the value in it: FM then took the box's type for
    // the text, and closed when it read it (0.10.22, Targets and Player Database; tools/interop-check finds these). So the value is
    // passed as FM passes it, and looked at in the list before anything of FM's reads it.
    public static unsafe void AddValue<T>(Il2CppSystem.Collections.Generic.List<T> list, T item) where T : Il2CppSystem.ValueType
    {
        IntPtr to = IL2CPP.Il2CppObjectBaseToPtrNotNull(list), value = IL2CPP.il2cpp_object_unbox(IL2CPP.Il2CppObjectBaseToPtrNotNull(item));
        IntPtr add = IL2CPP.il2cpp_class_get_method_from_name(IL2CPP.il2cpp_object_get_class(to), "Add", 1), fault = IntPtr.Zero;
        if (add == IntPtr.Zero) throw new MissingMethodException("FM's list has no Add");
        void** args = stackalloc void*[1];
        args[0] = (void*)value;
        IL2CPP.il2cpp_runtime_invoke(add, to, args, ref fault);
        Il2CppException.RaiseExceptionIfNecessary(fault);
        uint align = 0;
        int size = IL2CPP.il2cpp_class_value_size(Il2CppClassPointerStore<T>.NativeClassPtr, ref align), at = list.Count - 1;
        byte* there = *(byte**)(to + 2 * IntPtr.Size) + 4 * IntPtr.Size + at * size;      // the list's array, its first field (as List.Add in FM's code has it), past the array's own head
        if (!new ReadOnlySpan<byte>(there, size).SequenceEqual(new ReadOnlySpan<byte>((void*)value, size))) throw new InvalidOperationException("the value did not reach FM's list whole");
        GC.KeepAlive(list); GC.KeepAlive(item);
    }

    // The same kind of value into a field of one of FM's objects. The interop's own setter copies it there and says nothing to FM's collector, which
    // works a little at a time and looks again only at what it was told about: it cleared the text in the value away as nobody's, and FM later read
    // whatever had come in its place (0.38.0 closed on opening Preferences, 26 Dec 2026; tools/interop-check finds these, OLR003). FM's own code
    // tells it after each such write, and so does this.
    public static unsafe void SetValue<T>(Il2CppObjectBase owner, string field, T value) where T : Il2CppSystem.ValueType
    {
        IntPtr to = IL2CPP.Il2CppObjectBaseToPtrNotNull(owner), from = IL2CPP.il2cpp_object_unbox(IL2CPP.Il2CppObjectBaseToPtrNotNull(value));
        IntPtr at = IL2CPP.il2cpp_class_get_field_from_name(IL2CPP.il2cpp_object_get_class(to), field);
        if (at == IntPtr.Zero) throw new MissingFieldException("FM's object has no " + field);
        uint align = 0;
        int size = IL2CPP.il2cpp_class_value_size(Il2CppClassPointerStore<T>.NativeClassPtr, ref align);
        if (size <= 0 || size % IntPtr.Size != 0) throw new InvalidOperationException($"a value of {size} bytes");
        IntPtr there = to + (int)IL2CPP.il2cpp_field_get_offset(at);
        for (int i = 0; i < size; i += IntPtr.Size) IL2CPP.il2cpp_gc_wbarrier_set_field(to, there + i, *(IntPtr*)(from + i));
        GC.KeepAlive(owner); GC.KeepAlive(value);
    }

    // And one of FM's objects into a place of an array of FM's: the interop's arrays don't tell the collector either
    public static void SetItem<T>(Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppReferenceArray<T> array, int i, T item) where T : Il2CppObjectBase
    {
        if (i < 0 || i >= array.Length) throw new ArgumentOutOfRangeException(nameof(i));
        if (IL2CPP.il2cpp_class_is_valuetype(Il2CppClassPointerStore<T>.NativeClassPtr)) throw new InvalidOperationException("the array holds values");
        IntPtr to = IL2CPP.Il2CppObjectBaseToPtrNotNull(array);
        IL2CPP.il2cpp_gc_wbarrier_set_field(to, to + (4 + i) * IntPtr.Size, IL2CPP.Il2CppObjectBaseToPtr(item));      // past the array's own head
        GC.KeepAlive(array); GC.KeepAlive(item);
    }

    // One-shot read of an absolute binding path.
    public static void Once(string path, Action<TypedValue> sink)
    {
        var ask = Ask(path, sink); var span = Span(path);
        ask.Figure = B.BindOneShot(ref span, ask.Owner, ask.On.Fms).m_key;
    }

    // Read a path relative to a value FM handed us (e.g. one player from a list).
    // Returns a handle so the binding can be released once answered.
    // scope: the binding scope to ask from (Scope below). Some figures need more than the value they are read from: a player's
    // Goals and AverageRating need the team and the year of the page. FM looks for those by name from the ask upwards, and an
    // ask that lacks one is never sent, so it is never answered either (27.2.1, Bindings.GetContextInfo). An ask with no scope
    // stands alone and has none of them. named: it was to have them, also where the scope is none (for the log's word on FM gone quiet).
    public static (Bindings.Key Key, Bindings.ValueChangedCallback Cb) Request(TypedValue source, string path, Action<TypedValue> sink, Bindings.Key scope = default, bool named = false)
    {
        if (path == PlayAs.Path_) { path = League.PositionField; sink = PlayAs.Said(source, sink); }      // FM's position, or the one the player is compared in
        var ask = Ask(path, sink); var kind = ask.Kind = Asks.Of(path, named || scope.IsValid());
        Waiting[ask] = (System.Diagnostics.Stopwatch.GetTimestamp(), kind);
        if (Waiting.Count > _pruneAt) Prune();
        ask.Key = scope.IsValid() ? BindingUtils.Request(B, scope, source, path, ask.Owner, ask.On.Fms) : BindingUtils.Request(B, source, path, ask.Owner, ask.On.Fms);
        // FM gives back the node it asks from, and answers under the figure's own number, which it makes of that one and the path (27.2.1, RequestBuilder.BindOneShot, Bindings.Create)
        if (!ask.Stands) { var root = ask.Key; var span = Span(path); ask.Figure = Bindings.MakeKey(ref root, ref span).m_key; }
        kind.Sent++;
        return (ask.Key, ask.Mine);
    }

    // One figure asked for again and again (Mail.cs). FM works a figure out as an ask for it is opened, and not again while anybody has
    // it open: so it is let go first, and asked for in a later frame, once FM has taken that in. One callback for all of them: the game
    // collects hardly ever (Asked), and a new one each time would stay until it does.
    internal sealed class Repeated
    {
        private readonly Il2CppSystem.Object _owner = new();
        private readonly Action<Bindings.Key, TypedValue> _act;
        private readonly Bindings.ValueChangedCallback _cb;
        private Bindings.Key _key;
        public bool Open { get; private set; }
        public Action<TypedValue> Sink;

        public Repeated(Action<TypedValue> sink)
        {
            Sink = sink;
            _act = (_, v) => { if (!Open) return; try { Sink?.Invoke(v); } catch (Exception e) { Out.Line($"repeated ask: sink error {Settings.FirstLine(e.Message)}"); } };
            _cb = DelegateSupport.ConvertDelegate<Bindings.ValueChangedCallback>(_act);
        }

        public void Ask(TypedValue source, string path, Bindings.Key scope) { Let(); Open = true; _key = BindingUtils.Request(B, scope, source, path, _owner, _cb); }
        public void Let() { if (!Open) return; Open = false; try { var k = _key; B.Unbind(ref k, _cb); } catch { } }
    }

    // Read a path by its names from a scope, as FM's own elements do ("game.ActiveRuleGroups"): the first name is looked for from
    // the scope upwards, and what the ask needs beside it is found in the scope. Released like a Request.
    public static (Bindings.Key Key, Bindings.ValueChangedCallback Cb) Within(Bindings.Key scope, string path, Action<TypedValue> sink)
    {
        var ask = Ask(path, sink, true); var span = Span(path);
        return (ask.Key = BindingUtils.BindWithinScope(B, ref scope, ref span, ask.Owner, ask.On.Fms), ask.Mine);
    }

    // Something of FM's on a node of our own, so that what it has can be written as well as read, as FM's own elements do. A Request is no good for that: it is answered
    // once and then let go, and the key it gives back is that of the thing asked about, not of what was asked (27.2.1, BindingUtils.Request: RequestBuilder.Root). Left with Leave.
    public static Bindings.Key Hold(Bindings.Key under, TypedValue what)
    {
        var key = Child(under.IsValid() ? under : Bindings.RootKey, "olrheld", Bindings.NodeFlags.Temporary);
        if (key.IsValid()) B.Set(ref key, what, Bindings.SetFlags.Default);
        return key;
    }

    // What the thing on such a node says under a name, now and whenever it changes, until it is released. The key is that of the named value itself
    public static (Bindings.Key Key, Bindings.ValueChangedCallback Cb) Live(Bindings.Key node, string name, Action<TypedValue> sink)
    {
        var ask = Ask(name, sink, true); var span = Span(name);
        return (ask.Key = B.Bind(ref node, ref span, ask.Owner, ask.On.Fms), ask.Mine);
    }

    // A node of our own under a page's (or the root), named so that no other ever has its name. FM's own way, BindingUtils.
    // CreateUniqueChild, tells nodes of one name apart by two digits, 00 to FF, and once those 256 stand under one parent it gives
    // none, without a word (27.2.1). A place (below) never goes by itself, so from 0.10.17 to 0.13.0 every ask that needs a name
    // beside it stayed unanswered some minutes into a session, on every page, until FM was started again (the owner's sessions of 23 Dec
    // 2026: 04:49 on 0.12.0, 12:43 on 0.13.0). A key is made from the name, so a number is never used twice either: a key somebody
    // still has can't come to stand for something else. Kept by tests/test_contexts.py.
    private static long _nodes;
    private static int _noNode;
    public static Bindings.Key Child(Bindings.Key parent, string name, Bindings.NodeFlags flags = Bindings.NodeFlags.None)
    {
        var span = Span(name + ++_nodes);
        var key = B.Create(ref parent, ref span, flags);
        if (!key.IsValid() && _noNode++ < 6) Out.Line($"bindings: FM made no node for {name}{_nodes}: what is asked from it stays unanswered");
        return key;
    }

    // Places nobody asks from any more (ClubAsk.Place), taken away with their names as FM's own pages take theirs when they close: a few
    // a frame. Whoever lets go of one does so on any thread, once .NET has collected what asked from it (Asked).
    private static readonly System.Collections.Concurrent.ConcurrentQueue<Bindings.Key> Left = new();
    private static int _places, _placesGone, _placesSaid = 256;
    private static bool _keepPlaces;
    private static double _placeMs;
    public static void Leave(Bindings.Key place) => Left.Enqueue(place);
    // The same at once, with what was bound there: for asks whose being open changes what FM does (PlannerAim). Not from within an answer
    public static void Drop(Bindings.Key place, List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> handles)
    {
        foreach (var h in handles)
        {
            if (h.Cb is null || !Owned.TryGetValue(h.Cb, out var ask)) continue;
            try { var k = ask.Key; B.Unbind(ref k, ask.On.Fms); } catch { }
            ask.Sink = null; Owned.Remove(ask.Mine); Waiting.Remove(ask); if (ask.Stands) ask.Owner = null; else Late.Enqueue((ask, Clock + 10));
        }
        handles.Clear(); try { if (place.IsValid()) { B.Remove(ref place); _placesGone++; } } catch (Exception e) { Out.Line("bindings: a place can't be taken away: " + Settings.FirstLine(e.Message)); }
    }
    private static void Clear()
    {
        for (int n = 0; n < 3 && !_keepPlaces && Left.TryDequeue(out var place); n++)
            try
            {
                long from = System.Diagnostics.Stopwatch.GetTimestamp();
                B.Remove(ref place);
                _placeMs = Math.Max(_placeMs, (System.Diagnostics.Stopwatch.GetTimestamp() - from) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
                if (_placesGone++ == 0) Out.Line($"bindings: the first place to ask from was taken away again ({_places} made by then), in {_placeMs:0.00} ms");
            }
            catch (Exception e) { _keepPlaces = true; Out.Line("bindings: a place can't be taken away, they stay from now on: " + Settings.FirstLine(e.Message)); }
        if (_places < _placesSaid) return;
        Out.Line($"bindings: {_places} places made to ask from in this session, {_placesGone} of them taken away again, {_placeMs:0.00} ms for the longest");
        _placesSaid *= 2;
    }

    // The names an ask needs beside its value, as a scope for Request: on a node of our own that holds names and no value.
    // Never on a node that stands for FM's object. FM keeps one shared value per property of an object, so there
    // BuildRequest(object).AddContext(name) overwrites the property of that name for every page of FM's, and sends it on to the
    // game (27.2.1: Bindings.Create, UpdateNodeDataTarget, SetInternal). A person has Club, Team, Gender and JobType, a club has
    // Gender: from 0.10.17 to 0.10.22 the manager was their own club, and Club History opened empty. Kept by tests/test_contexts.py.
    // FM tells whoever listens as a name is set, and what they throw comes back here: the name is set by then.
    // The caller holds the values for as long as it asks from the scope.
    public static Bindings.Key Place(Action<string, Exception> threw, params (string Name, TypedValue Value)[] names)
    {
        var key = Child(Bindings.RootKey, "olrplace", Bindings.NodeFlags.Temporary);
        _places++;
        foreach (var (name, value) in names)
        {
            if (value == null) continue;
            var span = Span(name);
            try { B.Set(ref key, ref span, value, Bindings.NodeFlags.None, Bindings.SetFlags.Default); }
            catch (Exception e) { threw?.Invoke(name, e); }
        }
        return key;
    }

    // The scope FM's own rows inside an element are read in (for Request), and which of the named values can be found from it.
    public static Bindings.Key Scope(UnityEngine.UIElements.VisualElement e, out string found, params string[] names)
    {
        var has = new List<string>();
        Bindings.Key key = default;
        try
        {
            key = BindingUtils.GetViewKey(e);
            foreach (var name in names)
            {
                var span = Span(name);
                if (key.IsValid() && B.FindContext(ref key, ref span).IsValid()) has.Add(name);
            }
        }
        catch (Exception x) { Out.Line($"scope: {Settings.FirstLine(x.Message)}"); }
        found = has.Count == 0 ? "none" : string.Join(", ", has);
        return key;
    }

    // 0.7.64: Outlier's requests FM has not answered yet, with when each was asked (for "screenfill:" and "calm:").
    // Only those asked in the last 10 s are counted: a binding FM never answers stays until its owner lets it go.
    private static readonly Dictionary<Asked, (long At, AskWatch.Kind Kind)> Waiting = new();
    private static readonly AskWatch Asks = new();
    public static int InFlight
    {
        get
        {
            long since = System.Diagnostics.Stopwatch.GetTimestamp() - 10 * System.Diagnostics.Stopwatch.Frequency;
            int n = 0;
            foreach (var w in Waiting.Values) if (w.At >= since) n++;
            return n;
        }
    }

    // never answered and never let go: forgotten after a minute (keeps the list small)
    private static int _pruneAt = 20000;
    private static void Prune()
    {
        long since = System.Diagnostics.Stopwatch.GetTimestamp() - 60 * System.Diagnostics.Stopwatch.Frequency;
        var old = new List<Asked>();
        foreach (var kv in Waiting) if (kv.Value.At < since) old.Add(kv.Key);
        foreach (var k in old) Waiting.Remove(k);
        _pruneAt = Waiting.Count + 20000;
    }

    // Release what Request or Within gave: what FM still has is queued, and unbound a few hundred a frame from Update (Pump).
    public static void Release(List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> handles)
    {
        foreach (var h in handles) if (h.Cb is not null && Owned.ContainsKey(h.Cb)) ToRelease.Enqueue(h);
        handles.Clear();
    }

    public static void Pump()
    {
        if (Asks.Turn(UnityEngine.Time.realtimeSinceStartup) is { } quiet) Out.Line(quiet);
        while (Late.Count > 0 && Late.Peek().Until < Clock) Late.Dequeue().Ask.Owner = null;
        for (int n = 0; n < 300 && ToRelease.Count > 0; n++)
        {
            if (!Owned.TryGetValue(ToRelease.Dequeue().Cb, out var ask)) continue;      // answered since
            try { var k = ask.Key; B.Unbind(ref k, ask.On.Fms); } catch { }
            ask.Sink = null; Owned.Remove(ask.Mine);
            // What FM says again and again keeps its piece: there are few, and nothing here says that FM has really stopped. An ask of one answer isn't found by
            // Unbind (FM keeps it under the figure's own name): its answer may still come, to nobody, and then its piece is free
            if (ask.Stands) ask.Owner = null; else Late.Enqueue((ask, Clock + 10));
            if (Waiting.Remove(ask, out var w) && System.Diagnostics.Stopwatch.GetTimestamp() - w.At < AskWatch.Early * System.Diagnostics.Stopwatch.Frequency) w.Kind.Dropped++;
        }
        if (ToRelease.Count == 0) Clear();      // a place goes once nothing is open on it any more
    }

    // The value FM bound under a parameter name (e.g. "selectedleftplayer") for an element: walks up
    // to the nearest binding roots and asks each for the named node. Null when none answers.
    public static TypedValue Context(UnityEngine.UIElements.VisualElement e, string name, out string where) => Context(e, name, out where, false);

    // remappers: also ask BindingRemapper / BindingVariables elements (0.7.47, A1214-D11: the Youth Setup tile's
    // 'team' lives only on its BindingRemapper element). Off by default so existing callers keep their answers.
    public static TypedValue Context(UnityEngine.UIElements.VisualElement e, string name, out string where, bool remappers)
        => Context(e, name, out where, remappers, null);

    // stopAt: the climb ends below this element (0.7.68: a table's cell asks only bindings inside the table; B67's
    // Competitions screen answered a fixture cell's 'competition' from the page's own remapper, the Eredivisie, so the
    // UCL and Super Cup cells were barred in the Eredivisie's colour until the rows' own colours came in).
    internal static Bindings.Key Found;       // where Context found what it gave back last: the squad planner writes the tactic that is looked at there
    public static TypedValue Context(UnityEngine.UIElements.VisualElement e, string name, out string where, bool remappers,
        UnityEngine.UIElements.VisualElement stopAt)
    {
        where = null;
        var span = Span(name);
        for (var a = e; a != null; a = a.hierarchy.parent)
        {
            if (stopAt != null && a.Pointer == stopAt.Pointer) break;
            var keys = new List<Bindings.Key>();
            try { var br = a.TryCast<BindingRoot>(); if (br != null) keys.Add(br.Key); } catch { }
            if (remappers)
            {
                try { var rm = a.TryCast<BindingRemapper>(); if (rm != null) keys.Add(rm.Key); } catch { }
                try { var bv = a.TryCast<BindingVariables>(); if (bv != null) keys.Add(bv.Key); } catch { }
            }
            try
            {
                var ce = a.TryCast<SI.UI.ComponentElement>();
                var comps = ce?.m_components;
                if (comps != null)
                    for (int i = 0; i < comps.Count; i++)
                    {
                        var c = comps[i];
                        if (c == null) continue;
                        var rc = c.TryCast<BindingRootComponent>();
                        if (rc != null) { keys.Add(rc.Key); continue; }
                        var rm = c.TryCast<BindingRemapperComponent>();
                        if (rm != null) keys.Add(rm.Key);
                    }
            }
            catch { }
            foreach (var k0 in keys)
            {
                try
                {
                    var k = k0;
                    if (!k.IsValid()) continue;
                    var nk = B.FindNodeWithName(ref k, ref span);
                    if (!nk.IsValid()) continue;
                    var v = B.Get(ref nk);
                    if (v == null) continue;
                    where = $"#{a.name} ({a.GetIl2CppType().Name})";
                    Found = nk;
                    return v;
                }
                catch { }
            }
        }
        return null;
    }

    public static string PropName(uint id)
    {
        try
        {
            var info = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance.GetInfo(id);
            return info?.Name ?? $"#{id}";
        }
        catch { return $"#{id}"; }
    }

    public static string Cls(Il2CppSystem.Object o)
    {
        if (o == null) return "null";
        try { return o.GetIl2CppType().FullName; } catch { return "?"; }
    }

    // A value FM hands INTO a BindOneShot callback is not a usable Request source (reads on it never call
    // back: World 0.7.28/0.7.30, A1214-D02 review). Re-wrap its object first, as list items are.
    public static TypedValue Rewrap(TypedValue v) => AsTyped(v?.Get());

    public static Il2CppSystem.Collections.IList AsList(TypedValue v)
    {
        var o = v?.Get();
        return o?.TryCast<Il2CppSystem.Collections.IList>();
    }

    // FM prefixes some names with a base64 link blob ("Click to view X's profile").
    // Strip it: find the shortest base64 prefix that decodes to a blob ending in its own tooltip string.
    public static string Text(string s) => Clean(Raw(s));

    private static string Raw(string s)
    {
        // FM's link strings are "\x01<base64 link data>\x02<text>\x01" (seen in league-sample.tsv, 13 Dec).
        if (s != null && s.IndexOf('\x02') >= 0) return s.Substring(s.IndexOf('\x02') + 1).Split('\x01')[0];
        if (string.IsNullOrEmpty(s) || s.Length < 12 || !s.StartsWith("BAAAA") && !s.StartsWith("AwAAA") && !s.StartsWith("AgAAA") && !s.StartsWith("AQAAA")) return s;
        // The link data may be unpadded base64 of any length, so try every cut, padding as needed.
        for (int k = 8; k <= s.Length; k++)
        {
            try
            {
                string part = s.Substring(0, k);
                if (k % 4 == 1) continue;
                if (k % 4 != 0) part += new string('=', 4 - k % 4);
                var bytes = Convert.FromBase64String(part);
                string latin = System.Text.Encoding.Latin1.GetString(bytes);
                int at = latin.IndexOf("Click to view ", StringComparison.Ordinal);
                if (at < 4) continue;
                int len = BitConverter.ToInt32(bytes, at - 4);
                if (len > 0 && at + len == bytes.Length) return s.Substring(k);
            }
            catch { }
        }
        return s;
    }

    // Display text only: cut at the first control character (line breaks and tabs kept), drop zero-width and private-use marks.
    private static string Clean(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        var sb = new StringBuilder(s.Length);
        foreach (char c in s)
        {
            if (c == '\n' || c == '\r' || c == '\t') { sb.Append(c == '\t' ? ' ' : c); continue; }
            if (c < ' ' || c == '\x7f') break;
            if (c >= '\u200b' && c <= '\u200f' || c >= '\u2060' && c <= '\u206f' || c == '\ufeff' || c >= '\ue000' && c <= '\uf8ff') continue;
            sb.Append(c);
        }
        return sb.ToString().Trim();
    }

    public static int N(Il2CppSystem.Collections.IList l) => l == null ? 0 : l.Cast<Il2CppSystem.Collections.ICollection>().Count;

    public static TypedValue AsTyped(Il2CppSystem.Object item)
    {
        if (item == null) return null;
        var tv = item.TryCast<TypedValue>();
        if (tv != null) return tv;
        var r = new ReferenceTypedValue();
        r.SetValue(item);
        return r;
    }

    // Human-readable description of any value, including records and lists.
    public static string Describe(TypedValue v, int depth = 0)
    {
        if (v == null) return "null";
        var sb = new StringBuilder();
        string cls = Cls(v);
        Il2CppSystem.Object inner = null;
        try { inner = v.Get(); } catch { }
        string s = null;
        try { s = v.AsString(); } catch { }
        sb.Append($"[{cls.Split('.').Last()}");
        if (inner != null) sb.Append(" of " + Cls(inner).Split('.').Last());
        sb.Append("] ");
        var rec = inner?.TryCast<Record>();
        var list = inner?.TryCast<Il2CppSystem.Collections.IList>();
        if (rec != null && depth < 2)
        {
            sb.Append("{");
            int n = 0;
            foreach (var kv in rec)
            {
                if (n++ > 0) sb.Append(", ");
                sb.Append(PropName(kv.Key)).Append('=').Append(Describe(kv.Value, depth + 1));
            }
            sb.Append("}");
        }
        else if (list != null)
        {
            sb.Append($"list({N(list)})");
            if (N(list) > 0) sb.Append(" first item " + Cls(list[0]));
        }
        else sb.Append(s ?? "(no text)");
        return sb.ToString();
    }

    // Pull a number out of a value: plain numbers, or a record's PropertyValue/Value.
    public static double? Num(TypedValue v)
    {
        if (v == null) return null;
        try
        {
            var inner = v.Get();
            var rec = inner?.TryCast<Record>();
            if (rec != null)
            {
                foreach (var kv in rec)
                {
                    string n = PropName(kv.Key);
                    if (n == "PropertyValue" || n == "Value") return Num(kv.Value);
                }
                return null;
            }
            var ntv = v.TryCast<NumericTypedValue>();
            if (ntv != null)
            {
                try { double d0 = ntv.Value.GetDouble(); if (!double.IsNaN(d0)) return d0; } catch { }
            }
            string s = v.AsString();
            if (double.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d)) return d;
        }
        catch { }
        return null;
    }
}
