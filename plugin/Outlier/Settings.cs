using System;
using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;

namespace Outlier;

// 0.8.0 (WTS ideas 3 and 4, the owner 21 Dec: "make the proposed changes & apply"): BepInEx\config\outlier.cfg.
//
// One switch per Outlier view. A view switched off is never set up: its hooks are not installed and its part is not
// ticked, so FM shows its own screen there (every view here draws over or beside FM's, and hides FM's only from its own
// code). The file is read once, when FM starts; a change needs an FM restart. The file is written with every switch on
// the first time, so it lists them all with their descriptions.
//
// Two more things live here:
//  * a part that keeps failing (FailLimit exceptions within FailWindow seconds) stops for the rest of the session, with
//    one log line, instead of throwing every frame (not the few parts the rest stand on: Core). What it had already
//    drawn stays until FM next rebuilds that screen. Isolated exceptions (an element FM removed mid-frame) change
//    nothing, as before.
//  * the FM versions this build was made and checked on. On any other version the plugin stays off (FM's own views),
//    unless [Safety] RunOnUnknownFmVersion is true.
//
// Views left out on purpose (their code is shared with other views, so one can't be off alone yet): the pizzas, the Data
// Hub's tile views / visuals band / plots, and the Continue card (its hooks also run the match loading fade).
internal static class Settings
{
    // The builds Outlier was made and checked on (Application.version). 27.2.1 since 15 Dec 2026.
    public static readonly string[] KnownFm = { "27.2.1.2536568" };

    public sealed class View
    {
        public readonly string Key, Desc;
        public readonly string[] Parts;
        public string Also;        // a part that has work to do with the view off as well: the file's switch doesn't stop it
        public bool On = true, Was = true;      // Was: what the file said when FM started
        public bool Starts = true;              // what a file without a line for it gets. False: on trial, for whoever switches it on
        public Func<bool> Reads, Saved; public Action<bool> Writes;      // what the file says, which is for the next start of FM; Reads: or will say with Confirm (PrefHold)
        public View(string key, string desc, params string[] parts) { Key = key; Desc = desc; Parts = parts; }
    }

    // Keys are what the file shows; Parts are Probe's part names for the view's per-frame work.
    public static readonly View[] Views =
    {
        new("HoverCard", "The data section Outlier adds under FM's player hover card (data score, strip, pizza).", "hover"),
        new("KeyFindings", "Data Hub > Key Findings as Outlier's screen (with the squad data board). Off: FM's Key Findings tiles.", "keyfindings", "squad"),
        new("CompetitionColours", "The competition colour bar on fixture tables.", "compcolour"),
        new("RatingColours", "FM's ratings (averages and single matches) coloured by their percentile among your league's players, and the attributes on a player comparison by their value. Off: FM's own, by the whole number and by who is ahead.", "cellcolour"),
        new("DataHubGraphs", "Outlier's statistical graphs on the Data Hub's scatter tiles (0.9.0). Off: the two measures as Outlier's plain scatter."),
        new("ZoneMaps", "Outlier's zone maps in the Data Hub (Defensive Actions, Set Piece First Contacts). Off: FM's.", "zones"),
        new("SetPieceNotes", "Data Hub > Set Piece Analysis: under each graph, what it shows and what it says about your club. Off: the short verdicts, FM's sentences under the maps."),   // 0.18
        new("LastMatch", "Data Hub > Last Match: Outlier's drawing on its seven graphs, and what opens on a click. Off: FM's, on Outlier's page.", "lastmatch"),   // 0.19
        new("FormationAnalysis", "Outlier's charts on Data Hub > Formation Analysis.", "formations"),
        new("MatchCard", "Outlier's player card in matches, in place of FM's in-match player panel.", "matchcard"),
        new("FixtureStats", "Player stats on the line-ups of Portal > Calendar > Fixtures match cards.", "fixturestats"),
        new("MatchUp", "The key players match-up box on an upcoming match in Fixture Schedule.", "matchup"),
        new("Loans", "Outlier's loan summary and chart on Squad > Loans.", "loans"),
        new("YouthSetup", "Outlier's youth table on Squad > Youth Setup.", "youth"),
        new("SquadPlannerPage", "Recruitment > Squad Planner as Outlier's: the plan on a pitch with every place by itself, all three seasons beside one another or as a list; players are dragged from place to place, each place says how good they would be there, and Undo. Off: FM's page.", "plannerpage"),
        new("SquadPlanner", "The First XI check and position issues under Squad Planner's position table.", "planner"),
        new("Staff", "The 'against the league' box on the Staff tabs.", "staff"),
        new("Finances", "Outlier's finance charts and graph axis years, and Outlier's Finances > Wages page (wages by squad status, the table by player type, the budget, each group's players and contracts; FM's header tidied).", "finance", "financewages"),
        new("ContractsTimeline", "Outlier's wage timeline on Recruitment > Contracts: each player's wage this season and the next four, the season their contract ends, and the wage bill against the club's wage budget. Two chips switch between it and FM's table. Off: FM's table only.", "contracts"),   // 0.10.1 (WTS idea 13)
        new("TransferHistory", "Recruitment > Transfers > Transfer History as three lists: arrivals, players sold and released, and players out on loan, each sorted by its headings, with the season's balance and profit on sales. Off: FM's two lists.", "transferhistory"),
        new("ManagerProfile", "A manager's profile, your own and every other manager's: the header's space used for the job and contract, the record, and how the club stands; and under it every attribute, with a list of roles to look at them for, playing style, tendencies, transfers, hall of fame, career and honours on one page. Off: FM's pages.", "managerpage"),   // 0.10.15
        new("Recruitment", "Recruitment > Scouting and Transfers as Outlier's pages: Find Players (who fits a position, from your scouts, your shortlist and the leagues you picked, with the reasons for and against) and Compare, Scout Reports (decide on your scouts' reports one at a time, or several in a list), and what your deals do to the budgets. Off: FM's pages.", "recruit"),
        new("ConfirmAnswers", "On the transfer offers page: Reject, Withdraw and Call Off ask for a second press (Confirm) before the answer goes to FM; Accept goes on the first. Off: the first press sends every answer."),   // 0.13
        new("Feedback", "Club > Club Vision > Performance Feedback as Outlier's page: on each of its five tabs what the board and the supporters say side by side, every deal and every match with both grades, and the players as the supporters see them. On screens narrower than 21:9, for another team, or off: FM's page.", "feedback"),   // 0.12
        new("RecruitmentData", "Recruitment > Player Database: a switch beside FM's Edit Search to Outlier's data list: the players of up to twenty leagues with a data score and per-90 figures, coloured by percentile among their position in their own league, with a player's pizza, similar players and a comparison beside it. Its leagues are read ahead in the background. Off: FM's page only, nothing read ahead.", "recruitdata"),   // 0.10.15
        new("DatabaseViews", "The names of Outlier's 14 Player Database views and their columns, and the columns that are worked out (first-year cost, wage demand, room to grow, npxG and xA together, the attribute areas). Off: the views stay, with FM's nearest words, and those columns are empty.", "ownviews"),   // 0.19
        new("EditSearch", "Edit Search in Player Database: \"Any\" in the fields nothing is picked in, Add Condition as a panel in groups with a search box beside it, and the pitch of positions following the search (how many are picked, Clear). Off: those fields stay empty, FM's own list opens, and positions come back after Clear all.", "editsearch"),   // 0.15
        new("AttributeGroups", "Edit Search in Player Database, for players: the attributes in groups (all of these, and any two of those three), with the players who don't fit them taken out of the list. Only with FM in English. Off: FM's one \"Match\" number for all attributes."),   // after 0.55.0
        new("SteadyConditions", "Edit Search in Player Database: as a condition or an attribute is added, changed or removed, the rows stand still until FM has filled all of them again. Off: they go empty and come back in that moment."),   // after 0.57.0
        new("SteadyComparisons", "Edit Search in Player Database: how a condition or an attribute is compared (\"Is At Least\", \"Is Between\") stays as you chose it. Off: a box can go back to what it said before, though the search has your choice."),   // after 0.58.4
        new("NextOpposition", "How they line up, on a team report's Overview (the next opposition's above all): the team's shapes this season with and without the ball, the clear-cut chances they make and let in a 90 in each, and a few lines in plain words, in the space right of the lowest tiles; and the rest of the next opposition's Overview tidied: both sides in the league (place, points, results, points and goals a game) in Upcoming Match, Manager Information and Notable Players in columns, Fixture Schedule's competitions by badge. Off: FM's tiles only (the tiles' widths are the skin's).", "oppshape", "opppage"),   // 0.10.5 (WTS idea 18); 0.10.14 the page as drawn
        new("OppositionReport", "A team report's Overview (the next opposition's above all) as one page of Outlier's: the next match and team news, fixtures, the expected eleven on a pitch, how they play, their figures beside the league's and the news. On screens narrower than 21:9, FM's tiles as NextOpposition tidies them. Off: those tiles. Needs NextOpposition.", "oppreport"),
        new("InstructionsChart", "The player's percentile chart and data score beside their instructions (Tactics, a player's instructions). Off: that corner of the card stays empty.", "instructiondata"),   // 0.11
        new("TeamFigures", "How It Is Working: your team's figures this season beside the league's median, and the shapes used, beside the pitch on Tactics, Team Instructions. Off: the instructions take the room.", "teamfigures"),   // 0.13
        new("IntensityMarks", "Team Instructions on Tactics: an arrow before each choice that raises or lowers the tactic's Intensity, and how many of them do. Off: the choices without it.", "intensity"),   // after 0.51.0
        new("MessageGraphs", "An analyst's message about a club or a player has the same graph as the Data Hub: against the league, with the median, and a sentence that says the same. Off: FM's own.", "messagegraph"),
        new("ClubScale", "Every team graph on Outlier's own scale: 0 is the league's worst club, 100 its best, 50 the median club (Key Findings, Team Analytics, Home, Tactic Performance, Performance Feedback, a team report). The clubs' figures are read in quiet moments. Off: FM's chart range.", "clubscale"),
        new("OverTime", "Data Hub > Over Time: the season's matches on one line, two periods of them against each other for the team and every player (since the tactic changed, the last five, your own), and past seasons. Made of what KeepStatistics keeps; FM is asked nothing. Off: the Data Hub has no such tab.", "overtime"),
        new("KeepStatistics", "Keeps your career's statistics by itself, in BepInEx's config folder (outlier-seasons): every match of your team's with each player's figures, and the league's as each season stands, which FM starts anew every season. Read in quiet moments, never written into FM's save. Off: nothing more is kept; what is there stays.", "seasonkeep"),
        new("TacticSetup", "Create New Tactic: a picture for each tactical style, each formation as a pitch with its places, the formation chosen with the squad's natural players for each position, and which positions change without the ball. Off: plain cards, and FM's own pitch of the formation.", "tacticsetup"),   // after 0.31.0
        new("StaffDuties", "Staff Responsibilities: who has what in every area and all that one person has, on Overview; how each area is split between you and the staff, on Delegation. Off: FM's own Overview.", "staffduties"),   // after 0.32.0
        new("Training", "Training's pages as Outlier's: Overview with the tactical effectiveness on top, a session chosen beside its slot, sessions and days dragged to copy them, and Undo; Individual Training with praise and criticism on every row; Development, how every player has come on; Mentoring, Intensity and Coach Assignments. Off: FM's own pages.", "training"),   // after 0.48.2
        new("StaffOffers", "Staff > Staff Recruitment > offers as Outlier's page: your offers under the job they are for, by department, with how many staff, offers and places each job has and whether you have too many or too few offers out. Off: FM's own page.", "staffoffers"),   // after 0.47.2
        new("StaffPages", "Staff > Overview, Coaching, Recruitment and Medical Team and All Staff as Outlier's pages: a face for everybody with a ring for how well their job suits them, the places that are open, what each is best at, and how your staff compare with every club in the league. Off: FM's own pages.", "crew"),   // after 0.56.0
        new("EditorPanel", "The in-game editor: a panel over its pages with every section by group and a count beside each list, and for a club's kits each part of each kit; one press opens it, and only that is loaded. Off: FM's tabs.", "editor"),   // after 0.57.0
        new("LastMatchPlayers", "Data Hub > Last Match > Player Statistics as Outlier's page: who led in what, everybody who played beside what they usually have, and one player in full beside the league's median. Off: FM's own table.", "lastmatchmen"),   // after 0.55.0
        new("Wonderkids", "Messages: FM's NXGN list of the best young players as Outlier's page, all of them at once with position, age and club, your own marked, and with Scout all and a shortlist of them all. Off: FM's own message.", "nxgn"),   // after 0.53
        new("MessageFrame", "Messages: who or what a message is about in a column beside it, and job offers, match findings and news as Outlier's pages in one frame. Off: FM's own pages, at their full width.", "messageframe"),   // after 0.60.2
        new("MessageArchive", "Messages: every message is kept as text in a file of Outlier's own for each career, past the number FM keeps, and the Archive button puts one aside with a picture of its cards and takes it out of the inbox. FM's save isn't touched. Off: nothing is kept, and FM's inbox shows all it has.", "archive"),   // after 0.60.1
        new("PhotoEdges", "Players' photos read from a graphics folder have no faint line along their top. Off: as FM draws them.", "photoedge"),   // after 0.25.0
        new("StillMarkers", "The player markers on the tactics pitches keep their place when a card opens over one for the first time. Off: FM places them all again, a dot or less to a side.", "pitchstill"),   // 0.15
        new("SharpFaces", "The players' pictures on the tactics pitches sharpened once more. Off: as FM makes them.", "pitchfaces"),   // after 0.49.0
        new("RolePlaces", "The player markers on the tactics pitches stand where their roles take them: up and down by FM's steps, twice as far, and out to the flank or inside for the roles that go there (a wide centre-back drifts out). Combined shows the middle of both. Off: FM's places.", "pitchplaces"),   // 0.32
        new("CardCancel", "Cancel on the roles and the player instructions (Tactics) and on a match's Instructions: puts every choice made since the pop-up was opened back as it was, for the player on show. A match's says what was changed, too. Off: no Cancel, and the cross in the corner is back.", "cardcancel"),   // 0.15
        new("PickPlayer", "Picking a player for a position (Tactics): Pick in a player's row puts them in with one press, the assistant's panel is gone, a data score for the role stands in each row, players picked elsewhere carry that position's colour, and the selected player's figures for the role are a pizza among the players of that position. Off: a click on the row and then Confirm in FM's own panel, and the role's key attributes in place of the figures.", "pickplayer"),   // after 0.32
        new("RoleAnimation", "What a role does as Outlier's own small animation on the roles pop-up (Tactics): the player's run on the side of the pitch they play on, with team mates and ball behind it. Off: FM's moving pitch at half its size.", "rolemap"),   // 0.15
        new("SetPieceNames", "The names on the Set Pieces pitch moved to another side of their letter where two would lie over each other. Off: every name under its letter.", "setpiecenames"),   // 0.11
        new("Negotiation", "In contract and transfer talks: the small table of the player beside ours of the position (a staff member beside ours in the job), the notes beside FM's terms (against the present wage and contract, the fee against the player's value, a bonus in all) and what the deal does to the budget; the page appears once, complete. Off: FM's page without them.") { Also = "negotiation" },   // 0.10.12, new in 0.10.13
        new("CompetitionOverview", "A league's or cup's own Overview as one page of Outlier's: the table or the round's ties, who leads in what, the latest and next matches, transfers and news. On screens narrower than 21:9, for a cup that has not begun or is in its group stage, or off: FM's page.", "compsite"),
        new("LeagueTables", "Competition > Stages: the league table as Outlier's, every team in view with its form, expected goals and possession, and the matchday to come and the last one beside it. FM's own drop-downs stay; rounds of ties, groups and FM's other views are FM's. On screens narrower than 21:9, or off: FM's page.", "comptable"),
        new("CompetitionStats", "Competition Analytics: every team of a competition compared and who leads its players, on one page of Outlier's. A tab of the Data Hub, with the competitions your club is in, and in the place of any competition's own Stats. On screens narrower than 21:9, for a competition that has not begun, or off: no such tab, and FM's pages.", "compstats"),   // 0.18
        new("ContinuePanel", "The pop-up while the game continues as one panel of Outlier's, there whole from the start. Which of the eight it is, from a full screen of the days ahead to one line at the bottom, is chosen in Preferences > Outlier > Layouts ([Layouts] Continue). Off: FM's tiles.", "continue"),   // for 0.18
        new("ContinueStart", "That pop-up is there from the press of Continue, before FM begins to work, and gives way to the page behind it without a gap. Off: it comes when FM shows its own."),   // after 0.18
        new("ContinueHome", "Back to Home once the game has stopped after a Continue, unless FM asks for something: a match, team selection, a press conference. Off: FM's choice of page."),   // after 0.18
        new("HomePage", "Portal > Overview in Outlier's layouts, picked in Preferences > Outlier > Layouts: your next match across the top, or the news as a front page. On screens narrower than 21:9 FM's tiles. Off: FM's page.", "home"),   // for 0.18
        new("MatchDayPages", "The screens around a match as Outlier's: the box before you leave for it (with the players who can't play and somebody for each, where there are any), Instant Result, Team News, Team Talk and the tunnel interview. What you press there is pressed on FM's own page behind. On screens narrower than 21:9 where there is no room, or off: FM's.", "matchday"),   // after 0.18
        new("PressConference", "Every press conference as Outlier's, like the interview before a match: the question and your answers in the middle, the journalists and all you have said so far beside it, and the league, your matches and your career. What you press there is pressed on FM's own page behind. Off: FM's page.", "matchday"),   // after 0.47.2
        new("PlayerTalks", "Talks with one player, his agent beside him, as Outlier's, like a press conference: what is said and your answers in the middle, who is there and how they take it, and the player's contract, happiness and rivals round it; a short talk with a player in a window. What you press there is pressed on FM's own page behind. Off: FM's page.", "matchday"),   // after 0.47.2
        new("TeamMeetings", "Team meetings as Outlier's: what is said and your answers in the middle, the players and how they take it, the league and your matches round it. What you press there is pressed on FM's own page behind. Off: FM's page.", "matchday"),   // after 0.47.2
        new("AgentWindow", "The window of a player's agent as Outlier's: the conversation, the player and what he asks for. What you press there is pressed on FM's own window behind. Off: FM's window.", "matchday"),   // after 0.47.2
        new("MatchDayCards", "The two line-ups and the league table shown before kick-off as Outlier's cards. A competition with broadcast graphics of its own keeps them. Off: FM's cards.", "matchday"),
        new("MatchScale", "A match's screens at the size of the menus. Off: at the size FM keeps for matches, for which Outlier's own parts of a match are not laid out."),   // 0.21
        new("MatchPage", "The page while a match is played as Outlier's: both teams with their figures, momentum, heat maps, passing maps, shots, the live table and the dugout round FM's own pitch; a click on a player opens their own match. On screens narrower than 21:9 FM's page. Off: Outlier's page of 0.19, seen while the match is paused."),   // 0.20
        new("MatchGrid", "The match on one grid: both teams, momentum, stats, events, table and other grounds' scores round FM's small live pitch, your squad and bench in one strip along the foot, panels to put aside beside a highlight, one player over their own team's column, and on Tactics every instruction beside the match. Off: the match page and Tactics as 0.22 had them. Needs MatchPage and TacticsPage."),   // after 0.22
        new("MatchGround", "Behind the match page between highlights the ground itself: one still picture by FM's own match camera, taken during the first highlight; until then one drawn by Outlier in the home club's colours. Off: dark. Needs MatchGrid."),   // after 0.23
        new("TacticsPage", "Tactics while a match is on as Outlier's: FM's own pitch, larger, beside your eleven and your bench as two lists with rating, condition, figures of the match and what each could change; swaps and roles go through FM's own lists. On screens narrower than 21:9 FM's page. Off: the page of 0.19."),   // 0.20
        new("PenaltiesPage", "Penalties while a match is on as Outlier's: who takes one in what order, the three rules, their keeper today, and all of yours by how good they are from the spot; every press goes through FM's own page behind. Off: FM's page as 0.19 lays it out."),   // 0.20
        new("OppositionPage", "Opposition Instructions while a match is on as Outlier's: their side as it stands now, each player with the figures of the match and what your team is told to do about them, their bench, your assistant's advice and their best this season; every press goes through FM's own page behind. Off: FM's page as 0.19 lays it out."),   // 0.20
        new("MatchBreaks", "The reports at half-time and at full time as Outlier's: the score, how the match went minute by minute with the chances added up, the figures, the best player, everybody's marks with heat maps and passing maps, the table, and what the break is for: whom to change, or who is hurt and who comes next. FM's button for what follows stays. On screens narrower than 21:9, or off: FM's page."),   // 0.22
        new("MatchReport", "The report of a match that is over, opened from Fixtures, results and the like, on one page like the full-time report: both line-ups, how it went, the figures, what happened, who stood out, and both teams' passing maps, shots and heat maps. Goals, View Stats and Load Graphs are FM's own buttons. A match FM keeps less of has fewer panels. Off: FM's page.", "matchreport"),   // after 0.51
        new("MatchClose", "A page that isn't the match's own, opened over a match or the screens around it (a player's contract, fitness ...): what it is and a Close button in a line over it, which leads back to where you were. Off: as FM has it, without a way out there.", "matchout"),   // after 0.24
        new("StartScreen", "On the game's start screen a picture from the last match of your last career, its position and form, its last and next match. They are noted while you play and kept in files (outlier-probe\\start in this folder's BepInEx folder). Off: nothing is noted or shown; the dressing room stands behind the menu. The picture needs MatchGround too.", "startscreen", "startkeep"),
        new("MatchNews", "The news after a match as Outlier's: the match and its report, the other news, the day's results with who scored, the league table with what each team did today, your position and the next match. Every press goes through FM's own page behind. On screens narrower than 21:9, or off: FM's page.", "news"),   // after 0.24
        new("MatchTable", "Tactics during a match: the names of Match view and its columns, that view picked once for each of the page's three tables (after that the choice is yours), and who comes on and goes off beside Confirm Changes. Off: the view stays in the menu, with FM's nearest words."),   // after 0.18
        new("CompetitionsPage", "Portal > Competitions appears once, with every column filled. Off: the columns fill in view.") { Also = "comppage" },   // 0.10.14
        new("ProsCons", "On a player's Overview: what a pro or con icon stands for, under the icons while the mouse is on one, and the list In your squad fitted to whole rows with the player in sight; under Coach Report the reason beside each badge. Off: icons without words, the list as FM scrolls it, and the badges with their titles only.", "procon"),   // after 0.16
        new("HiddenAttributes", "On a player's Overview: a switch between the pros and cons and the player's hidden attributes (consistency, professionalism and the like), with a note that FM normally keeps these hidden. Outlier only reads them and never changes them; the in-game editor isn't needed. Off: no switch, and nothing is read.", "hidden"),   // 0.49
        new("RatingStrip", "A player's last 20 match ratings as bars on the profile, on a scale from 5 to 9, each in its rating's colour, with their average; the match, the average, the last five, best and worst on hover. Off: nothing under that heading.", "ratingstrip"),   // 0.10.9 (WTS idea 20)
        new("MenuDetails", "Details on drop-down menus: our squad size, injuries, loans, budgets and next match beside their rows in the main menus, why a row is greyed out in contract and transfer talks, your offer and the wage now in a list of amounts, and the clicked name on top of a right-click menu. Off: the menus' names only.", "menus"),
        new("ListTips", "What a page is for and what there is to know about it now, beside the page list on the left once the mouse has stayed on a row, a bookmark or one of its buttons for a moment. Off: no tooltips on the list."),   // 0.14
        new("BarTabs", "The Data Hub's own tabs (Key Findings, Last Match and so on) in the top bar beside the page's name, like other pages' tabs. Only with the page list on the left. Off: they stay on the page."),   // 0.17
        new("BookmarkCategories", "The bookmarks in the page list sorted into categories that fold, are renamed, added and moved, with any page of the game as a bookmark (the + beside the heading, or the right mouse button). What stands where is kept in outlier-bookmarks.txt, beside this file. Off: FM's own list of bookmarks; the file stays.", "marks"),   // 0.12
        new("LeagueLeaders", "The league's per-90 leaders under the league table on a competition's Overview (only the league Outlier reads, the managed club's): with the ball (xG, xA, key passes, progressive passes, dribbles) and without it (tackles, interceptions, possession won, pressures, headers won), players with 300+ minutes, the top five on hover. Shown only where the space under the table holds two rows or more. Off: FM's page as it is.", "compleaders"),   // 0.10.9 (WTS idea 19)
        new("ClubOverview", "A club's own page as Outlier's: season, key people, the eleven, players on data, honours, transfers and league finishes. On screens narrower than 21:9, FM's page with the squad data panel. Off: FM's page.", "clubpage", "clubsite"),
        new("ClubOverviewOwn", "Club > Overview opens your own club's page as Outlier's, with a button to FM's page (board, staff, finances) and back. Off: FM's page. Needs ClubOverview.", "clubpage"),
        new("ClubHistory", "Club > Club History as Outlier's page: trophies, titles, records, best eleven, league history and managers. Off: FM's page. FM's own is also a click away on the page.", "clubhistory"),
        new("Comparison", "Outlier's percentile comparison on the player comparison screen.", "compare"),
        new("PlayerPictures", "The small player picture at the start of a player's row on Outlier's screens, as on FM's squad screen. Off: the hover icon and the name only.", "faces"),   // 0.10.8
        new("PreferencesTab", "The Outlier tab in FM's Preferences: colour themes, top bar, club tint, the colours of attributes and percentiles, the attributes' limits, how figures, tables, pitches and the page behind look, and which screens are Outlier's. Off: no tab; what is saved under [Theme], [Colours] and [Display] still applies.", "prefs"),
        new("ColourKey", "The colour key beside the Data Hub's tabs, and its Colours button, which changes the colours of attributes and statistics everywhere. Off: no key; the colours saved under [Colours] still apply."),
        new("LoadingAnimation", "The small passing move (three passes and a goal) on Outlier's panels that are still reading and on the loading screens. Off: the words only."),   // 0.10.18
        new("Transitions", "The short fade-in on screens, pop-ups, cards and Outlier's panels."),
        new("FrameRate", "How many frames a second FM draws, in menus and in matches, as chosen in Preferences > Outlier > Display. Off: FM's own Frame Rate setting for both.", "framerate"),   // after 0.33
        new("MatchGraphics", "A match drawn with less work for the graphics card: fewer samples where Render Scale is above 1 already, and the choice Match graphics (Full or Lighter) in Preferences > Outlier > Display. Off: FM's own graphics settings only.", "graphics"),   // after 0.40
        new("SmoothScreens", "A screen FM opens appears once, filled, with one fade: it stays out of sight for the few frames FM needs to fill it, about a third of a second at most (0.6 s where the game itself stalls). Off: it is there at once and fills in view. Goes with Transitions."),   // 0.10.17
        new("HomeStays", "Home, Tactics, Training and Recruitment stay open under the pages over them: going back to one from the list loads nothing, and the page you leave makes way for it at once. Off: FM makes them anew each time.", "hometurn"),   // after 0.37
        new("PageStays", "The page you leave stays until the next one is whole: it stands as it is and goes in one frame when that one is there. The two are never seen together. Off: nothing moves until the next page is there, and between two pages the screen is empty for a moment. Goes with Transitions and SmoothScreens.", "pagestay"),   // after 0.38.1
        new("PagePictures", "A page you have been on is there at once, as you left it, its name and tabs along the top with it, while FM makes it anew under that picture: by the list on the left, the tabs along the top, a link or Back. For a page you have not been on yet, a picture of the page you leave covers what FM takes off and puts on until the next one is whole. The last pages, 4 to 30 by the graphics card's memory (3 % of it, 450 MB at most), let go when a match begins on cards under 12 GB. Off: the page you leave stays until the next one is there. Goes with Transitions, SmoothScreens and ListPress.", "pagepicture"),   // after 0.39.1
        new("ListPlaces", "The lists of a page stand where you left them when you come back to it, by Back, by the list on the left, by a tab or by a link, and so does the tab that was open on it. Off: only where a picture of the page is kept (PagePictures).", "places"),   // after 0.55.0
        new("ShortWaits", "Before FM shows a page it waits up to a tenth of a second for parts that have nothing to say; with this less than half of that. FM's own number for it, changed only while a page opens. Off: FM's wait.", "openwait"),   // after 0.41
        new("NewsWhole", "A page of News is shown once the pictures of its stories are there, for a third of a second at most; one that comes later fades in where it belongs. After a Continue the stories of the day before are not shown first. Off: its words come first, and then its pictures one by one.", "news"),   // after 0.50.0
        new("MenuGlide", "The mark of the open page, in the page list on the left, on the tabs along the top and among the bookmarks, goes to the next one as that page is asked for, however you get there, in a sixth of a second at most. FM begins on a page pressed in the list once the mark is there, about a tenth of a second at most. Off: FM's way, which lights it once the page is ready.", "glide"),   // after 0.50.0
        new("PickedRowsStay", "On Tactics, a right click on a player's Pkd box changes the box where it is: the rows stay in their places until the mouse leaves the table, and are sorted then. Off: FM's way, which sends the row to its new place at once, so that another player's comes under the mouse."),   // after 0.59.2
        new("RowsInTurn", "The rows of FM's lists are made a few in each frame while a page is still out of sight, and so are the ones FM keeps ready below what is in sight as the mouse is first on a list. Off: all of them in one frame, which stands still for up to a fifth of a second.", "rowpace"),   // after 0.51.0
        new("PagesKept", "Squad and Tactics stay loaded once you leave them, and are there at once when you go back by the list on the left or by Back, with FM's figures in them up to date. They go when the game moves on, when you change anything, and when a match or a save is loaded; FM makes them anew then. Off: they are made anew at every visit.", "pagekeep"),   // after 0.51.0
        new("MorePagesKept", "On trial, off unless you set it to true: News and Player Database stay loaded as Squad and Tactics do, and a page that is no longer up to date is cleared away while the mouse rests. Needs PagesKept.") { Starts = false },   // after 0.53.0
        new("PagesAhead", "On trial, off unless you set it to true: Squad and Tactics are made ready out of sight while you read, so that they are there at once the first time after a Continue or a change too. Also the first time after a save is loaded, where your club has a tactic. Only while the mouse rests, and no longer once neither was opened for ten days on the game. Needs PagesKept.") { Starts = false },   // after 0.55.0
        new("AsksReused", "What Outlier hands FM with each figure it asks for is used again for later figures, so that FM has less to go through at every Continue. Off: one for each figure, as in 0.57.0, and Continue gets slower the longer FM has been running. Read as FM starts."),   // after 0.57.0
        new("ListPress", "A page opens as the mouse goes down on its row in the page list on the left, not as it comes up again. Off: FM's way.", "listpress"),   // after 0.38.1
        new("FullHeight", "Pages of tiles fill the screen down to its foot: each row of tiles is a little higher than FM's. Off: FM's rows, with the same empty strip above and below them. On screens as wide as 21:9 only."),   // 0.12
        new("GraphOrder", "Team and Player Analytics keep the graphs you select in one order: overview pizzas, general, goalkeeping, defence, possession, creating, scoring; together they fill the page, however many are selected, and Deselect all leaves none. Off: FM's order and size, and FM's own Choose Visuals button."),   // 0.16
        new("KeepTabs", "The Data Hub's tabs, and those of Tactics in a match, stay loaded when you go from one to another, so that they come back as you left them. Off: FM makes each again every time."),   // 0.19
        new("GapScroll", "The mouse wheel scrolls a page of tiles in the gaps between its tiles too, not only over them. Off: over the tiles only, as FM has it."),   // 0.13
        new("HandCursor", "The hand over everything a click does something on: the pictures, words and boxes lying on a button too, where FM shows the arrow. Off: FM's own.", "hand"),   // 0.13
        new("ShotSpots", "Shows each shot of a match on the exact spot it was taken from, read from FM's match engine and checked against FM's own count by area. Off: the maps of shots show the area only."),
        new("MouseSideButtons", "The mouse's forward side button presses Continue (as Space); back is FM's own and goes back. For this session only; FM's key settings are not changed. Off: forward goes forward a screen, as FM has it."),
    };

    private static readonly Dictionary<string, View> ByKey = new();
    private static readonly HashSet<string> OffParts = new();
    public static bool RunOnUnknownFm;
    public static string Path_ = "";
    public static bool Loaded;

    // Pages this version leaves to FM whatever outlier.cfg says, because they don't work yet; the cfg keeps what it says. 0.21.1 in a match (24 Dec
    // 2026): Tactics lay over FM's pitch, so an injured player's marker couldn't be reached and the match not go on; Penalties showed no
    // figures; a list on Opposition Instructions opened the player's card behind it. A page that is mended comes off this list.
    // TacticsPage again in 0.21.7 (in 0.21.6 a swap on it opened FM's own list of players instead of being made), and back in 0.22
    internal static readonly string[] Held = Array.Empty<string>();

    public static void Load()
    {
        foreach (var v in Views) ByKey[v.Key] = v;
        Path_ = Path.Combine(Paths.ConfigPath, "outlier.cfg");
        var cfg = _cfg = new ConfigFile(Path_, true);
        var held = new List<string>();
        foreach (var v in Views)
        {
            var entry = cfg.Bind("Views", v.Key, v.Starts, v.Desc);
            v.On = v.Was = entry.Value; v.Reads = () => PrefHold.Switch(v.Key) ?? entry.Value; v.Saved = () => entry.Value; v.Writes = on => PrefHold.Write(v.Key, on, () => { if (entry.Value != on) entry.Value = on; });
            if (!v.On) foreach (var p in v.Parts) OffParts.Add(p);
            else if (Array.IndexOf(Held, v.Key) >= 0) { v.On = false; foreach (var p in v.Parts) OffParts.Add(p); held.Add(v.Key); }
        }
        Launch.Skip = cfg.Bind("Launch", "SkipIntroVideos", true,
            "Move FM's start-up videos on by themselves, as a mouse click does: only the ones FM lets you skip (the licences video plays in full), " +
            "and only once they have been seen through on this PC. FM starts loading its menu after them, so the menu is up sooner. " +
            "Off: FM plays them all. Each launch is timed either way, in outlier-probe\\launch.tsv.").Value;
        BootScreen.On = cfg.Bind("Launch", "OutlierStartScreen", true,
            "Outlier's loading screen over FM's last start-up film, while FM loads its menu. Off: FM's film.").Value;
        RunOnUnknownFm = cfg.Bind("Safety", "RunOnUnknownFmVersion", false,
            "Run the plugin on an FM version it wasn't made for (" + string.Join(", ", KnownFm) + "). Off by default: after an FM update " +
            "the plugin stays off and FM shows its own views until an Outlier release for that version.").Value;
        Out.Names = cfg.Bind("Privacy", "NamesInLogs", false,
            "Let player, staff and club names into Outlier's logs and screen dumps (for fixing Outlier). Off by default: names " +
            "Outlier has read are replaced by [name] in the logs, and screen dumps and the league sample file are not written.").Value;
        // 0.10.3: the two scales, as chosen in the Data Hub's colour panel (0.10.0 had one, "Scale": no longer read)
        string looks = string.Join(", ", System.Linq.Enumerable.Select(Scale.Presets, p => p.Key));
        var attr = Colours(cfg, "Attributes", Scale.Attributes, $"The colours of attributes and of FM's own ratings and words. Changed in the game: Data Hub, the Colours button at the end of the tabs. A look ({looks}), then any step of its own as <lowest attribute value>=<swatch 1-{Scale.Swatches.Length}>, as in: clear, 20=8, 1=2");
        var pct = Colours(cfg, "Percentiles", Scale.Percentiles, $"The colours of percentiles and scores, in the Data Hub and wherever a player's statistics are compared. Changed in the same place, written the same way with the lowest percentile of a step, as in: gradient, 90=8, 0=2");
        // after 0.30: the attributes' limits, changed in Preferences > Outlier
        var limits = cfg.Bind("Colours", "AttributeLimits", Scale.Attributes.SaveLimits(), "The lowest attribute of each step of the attributes' colours, from the second step to the eighth, each higher than the one before. Changed in the game: Preferences, the Outlier tab.");
        if (!Scale.Attributes.LoadLimits(limits.Value)) Out.Line($"settings: [Colours] AttributeLimits '{limits.Value}' not understood: {Scale.Attributes.SaveLimits()}");
        // after 0.53.0: training's ratings, coloured by themselves. "-": a file from before that, which has the percentiles' set for them too
        var train = cfg.Bind("Colours", "TrainingRatings", "-", "The colours of training ratings. Changed in the game: Preferences, the Outlier tab, Rating colours. Written as the ones above, with where a step begins in hundredths, as in: gradient, 880=8");
        var trainFrom = cfg.Bind("Colours", "TrainingLimits", Scale.Training.SaveLimits(), "The lowest training rating of each step, in hundredths (800 is 8.00), from the second step to the eighth, each higher than the one before. Changed in the same place.");
        if (!Scale.Training.LoadLimits(trainFrom.Value)) Out.Line($"settings: [Colours] TrainingLimits '{trainFrom.Value}' not understood: {Scale.Training.SaveLimits()}");
        // after 0.32: the last colours of the player's own, kept while a ready-made set is in use. "-": a file from before that, read once
        var mineA = cfg.Bind("Colours", "AttributesOwn", "-", "Your own colours for attributes as last made, for \"My own\" in Preferences > Outlier. Written by Outlier.");
        var mineP = cfg.Bind("Colours", "PercentilesOwn", "-", "The same for percentiles. Written by Outlier.");
        if (mineA.Value == "-" && Scale.Join()) { pct.Value = Scale.Percentiles.Save(); Out.Line($"settings: [Colours] Percentiles now {pct.Value} too, as Attributes: a set is for both"); }
        var mineT = cfg.Bind("Colours", "TrainingOwn", "", "The same for training ratings. Written by Outlier.");
        if (train.Value == "-") { Scale.Training.Choose(Scale.Percentiles.Base.Key); train.Value = Scale.Training.Save(); }
        else if (!Scale.Training.Load(train.Value)) Out.Line($"settings: [Colours] TrainingRatings '{train.Value}' only partly understood: read as '{Scale.Training.Save()}'");
        foreach (var (r, own) in new[] { (Scale.Attributes, mineA), (Scale.Percentiles, mineP), (Scale.Training, mineT) }) { r.KeepAs(own.Value); if (r.Mine == "") r.Keep(); own.Value = r.Mine; }
        ScaleUi.Store = r => PrefHold.Write("scale " + Array.IndexOf(Scale.All, r), () =>
        {
            var (now, own, from) = r == Scale.Attributes ? (attr, mineA, limits) : r == Scale.Percentiles ? (pct, mineP, null) : (train, mineT, trainFrom);
            now.Value = r.Save(); own.Value = r.Mine; if (from != null) from.Value = r.SaveLimits();
        });
        LoadTheme(cfg);
        LoadDisplay(cfg);
        // For 0.18: which of their layouts Home and the Continue pop-up have, as last picked in Preferences > Outlier > Layouts
        ConfigEntry<string> Layout(LayoutRule.Choice c) => cfg.Bind("Layouts", c.Key, c.Words[0], c.About + " Changed in the game: Preferences, the Outlier tab, Layouts.");
        var home = Layout(LayoutRule.Home); var proceed = Layout(LayoutRule.Continue);
        Layouts.Home = LayoutRule.Home.Read(home.Value); Layouts.Continue = LayoutRule.Continue.Read(proceed.Value);
        Layouts.Store = (c, word) => PrefHold.Write("layout " + c.Key, () => (c == LayoutRule.Home ? home : proceed).Value = word);
        // 0.10.1: which Recruitment > Contracts opens on, as last chosen with its chips
        var opens = cfg.Bind("Contracts", "Opens", "timeline",
            "What Recruitment > Contracts opens on: timeline (Outlier's wage timeline) or table (FM's own). Changed in the game with the chips above the table.");
        Contracts.Timeline = !string.Equals(opens.Value?.Trim(), "table", StringComparison.OrdinalIgnoreCase);
        Contracts.Store = t => opens.Value = t ? "timeline" : "table";
        // after 0.52: this match or the season, as last chosen on a player's card in a match
        var card = cfg.Bind("Match", "PlayerCard", "match", "What a player's card shows in a match: match (this match) or season. Changed in the game with the switch on the card.");
        StageCard.OnSeason = string.Equals(card.Value?.Trim(), "season", StringComparison.OrdinalIgnoreCase); StageCard.Store = s => card.Value = s ? "season" : "match";
        // 0.49: what a player's Overview shows with that switch, and for which version of FM what is read was found right
        var part = cfg.Bind("PlayerPage", "Shows", "start", "What a player's Overview shows where the switch to the hidden attributes is: start (pros and cons; at 16:9 the profile chart), pros or hidden. Changed in the game with the switch.");
        HiddenView.Chosen = HiddenRule.Read(part.Value); HiddenView.Store = p => part.Value = HiddenRule.Word(p);
        var read = cfg.Bind("PlayerPage", "ReadRightFor", "", "Written by Outlier: the version of FM in which the hidden attributes it reads were found to be right.");
        HiddenView.Checked = KnownVersion(read.Value?.Trim()); HiddenView.StoreChecked = ok => read.Value = ok ? KnownFm[^1] : "";
        // 0.10.15: FM's page or the data list on Recruitment > Player Database, as last chosen with the switch
        var list = cfg.Bind("Recruitment", "Opens", "database", "What Recruitment > Player Database opens on: database (FM's own) or data (Outlier's data list). Changed in the game with the switch above it.");
        RecruitData.Open = string.Equals(list.Value?.Trim(), "data", StringComparison.OrdinalIgnoreCase);
        RecruitData.Store = d => { if (list.Value != d) list.Value = d; };
        // 0.12: which leagues the data list has, as last ticked in its Leagues menu
        var leagues = cfg.Bind("Recruitment", "Leagues", "", "The leagues the data list on Recruitment > Player Database shows, as last ticked in its Leagues menu: their names with ; between them. Empty: your own league.");
        RecruitStore.Choice = leagues.Value ?? "";
        RecruitStore.Keep = s => { if (leagues.Value != s) leagues.Value = s; };
        // after 0.55: what Find Players looks for, as last chosen on the page
        var find = cfg.Bind("Recruitment", "Find", "", "What Recruitment > Scouting was last set to look for: the purpose (want), how much each kind of evidence counts (w), where players come from, who is left out and buy or loan. Written by the page; empty: as it comes.");
        RecruitPages.Kept(find.Value); RecruitPages.Store = s => { if (find.Value != s) find.Value = s; };
        if (string.Equals(list.Value?.Trim(), RecruitData.Trying, StringComparison.OrdinalIgnoreCase))
        {
            list.Value = "database";
            Out.Line("recruitdata: FM closed the last time the data list was opened, before it had stood for a moment: the page opens on FM's own list");
        }
        Loaded = true;
        var off = new List<string>(); var trial = new List<string>(); int all = Views.Length - held.Count;
        foreach (var v in Views) if (!v.Starts) { all--; if (v.On) trial.Add(v.Key); } else if (!v.On && !held.Contains(v.Key)) off.Add(v.Key);
        Out.Line((off.Count == 0
            ? $"settings: all {all} views on (outlier.cfg)"
            : $"settings: off in outlier.cfg: {string.Join(", ", off)} (FM's own shows there); {all - off.Count} other views on")
            + (trial.Count > 0 ? "; switched on for a trial: " + string.Join(", ", trial) : "")
            + (held.Count > 0 ? "; held back in this version, FM's own shows there: " + string.Join(", ", held) : "")
            + (Out.Names ? "; names in logs" : "; names kept out of the logs, no screen dumps"));
    }

    // after 0.30: the colour theme and what goes with it, as last picked in Preferences > Outlier
    private static void LoadTheme(ConfigFile cfg)
    {
        const string where = " Changed in the game: Preferences, the Outlier tab.";
        string keys = string.Join(", ", System.Linq.Enumerable.Select(Theme.All, s => s.Key));
        var name = cfg.Bind("Theme", "Theme", Theme.Own.Key, $"The colours of panels, buttons and menus: {keys} (club: made from your club's colour)." + where);
        var bar = cfg.Bind("Theme", "TopBar", "theme", "The colour of the bar at the top of every screen: theme or club." + where);
        var tint = cfg.Bind("Theme", "ClubTint", false, "A little club colour on the page behind the panels." + where);
        var from = cfg.Bind("Theme", "TintFrom", "yours", "The club the tint is taken from: yours, or screen (the club on screen)." + where);
        var high = cfg.Bind("Theme", "Highlight", "theme", $"The colour of headings, buttons and picked rows: theme (the theme's own), {string.Join(", ", System.Linq.Enumerable.Select(Theme.Accents, a => a.Key))}, or one of 24 hues, hue-00 (red) to hue-23." + where);
        var pitch = cfg.Bind("Theme", "Pitch", "green", $"The colour of the pitch on Tactics, roles and line-ups: {string.Join(", ", System.Linq.Enumerable.Select(Theme.Pitches, p => p.Key))}." + where);
        var club = cfg.Bind("Theme", "ClubColour", "", "Your club's colour as last read from FM, so that the start menu has it before a save is loaded. Written by Outlier.");
        bool Is(ConfigEntry<string> e, string v) => string.Equals(e.Value?.Trim(), v, StringComparison.OrdinalIgnoreCase);
        Theme.LearnOwn();
        if (uint.TryParse(club.Value, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out uint rgb) && rgb <= 0xFFFFFF) ThemeUi.Was(rgb);
        if (!Theme.Choose(name.Value)) Out.Line($"settings: [Theme] Theme '{name.Value}' is none of {keys}: Outlier's own");
        if (!Is(high, "theme") && !Theme.Highlight(high.Value)) Out.Line($"settings: [Theme] Highlight '{high.Value}' not understood: the theme's");
        if (!Theme.Ground(pitch.Value?.Trim().ToLowerInvariant())) Out.Line($"settings: [Theme] Pitch '{pitch.Value}' not understood: green");
        ThemeUi.BarClub = Is(bar, "club"); ThemeUi.Tint = tint.Value; ThemeUi.Screen = Is(from, "screen");
        ThemeUi.Store = () => PrefHold.Write("theme", () => { name.Value = Theme.Choice; bar.Value = ThemeUi.BarClub ? "club" : "theme"; tint.Value = ThemeUi.Tint; from.Value = ThemeUi.Screen ? "screen" : "yours"; high.Value = Theme.Accent?.Key ?? "theme"; pitch.Value = Theme.Pitch; });
        ThemeUi.Keep = c => club.Value = c.ToString("X6");
    }

    // after 0.32: the second page of Preferences > Outlier
    private static void LoadDisplay(ConfigFile cfg)
    {
        const string where = " Changed in the game: Preferences, the Outlier tab, Display.";
        ConfigEntry<string> One(Display.Setting s, string about) => cfg.Bind("Display", s.Key, s.First, $"{about} ({string.Join(", ", System.Linq.Enumerable.Select(s.Of, o => o.Key))})." + where);
        var all = new[]
        {
            One(Display.Numbers, "How an attribute is shown in lists and on the player page"),
            One(Display.Rows, "The height of the rows in FM's tables"),
            One(Display.Behind, "The page behind the panels; fade: a light in your club's colour"),
            One(Display.Motion, "Fades and small animations between screens; [Views] Transitions = false switches them off as well"),
            One(Display.MenuRate, "Frames a second in FM's menus, in place of FM's own Frame Rate setting; never more than the monitor shows. [Views] FrameRate = false: FM's own"),
            One(Display.MatchRate, "The same during a match"),
            One(Display.Graphics, "How finely a match is drawn; lighter: half of FM's anti-aliasing and soft shadows worked out at half the size"),
            One(Display.Side, "The main pages at the left: the whole list, or a strip of icons that opens while the mouse is on it; auto: whole at 21:9, a strip at 16:9"),
            One(Display.Dugout, "The dugout's advice popping up over the play during a match; off: it is read in the Dugout panel"),
            One(Display.Frame, "The frame of a player's picture on the Tactics pitch; rectangle: upright with rounded corners, for pictures that are cut that way themselves"),
        };
        for (int i = 0; i < all.Length; i++) if (!Display.All[i].Choose(all[i].Value)) Out.Line($"settings: [Display] {Display.All[i].Key} '{all[i].Value}' not understood: {Display.All[i].First}");
        var looks = new ConfigEntry<string>[Display.Slots];
        for (int i = 0; i < looks.Length; i++) { looks[i] = cfg.Bind("Display", "Look" + (i + 1), "", "A look saved in Preferences > Outlier: theme, highlight, top bar, tint, pitch, background and rating colours. Empty: none."); Display.Looks[i] = looks[i].Value ?? ""; }
        PrefPage.Store = () => PrefHold.Write("display", () =>
        {
            for (int i = 0; i < all.Length; i++) if (all[i].Value != Display.All[i].Now) all[i].Value = Display.All[i].Now;
            for (int i = 0; i < looks.Length; i++) if (looks[i].Value != Display.Looks[i]) looks[i].Value = Display.Looks[i];
        });
    }

    // Preferences > Outlier > Outlier screens: what outlier.cfg says of a view, and saying it. FM reads it when it starts.
    public static bool Reads(string key) => ByKey.TryGetValue(key, out var v) && (v.Reads?.Invoke() ?? v.On);
    public static bool Saved(string key) => ByKey.TryGetValue(key, out var v) && (v.Saved?.Invoke() ?? v.On);
    public static void Writes(string key, bool on) { if (ByKey.TryGetValue(key, out var v)) v.Writes?.Invoke(on); }
    // one or more are not as this session of FM started with
    public static bool Waiting() { foreach (var (_, of) in Display.Screens) foreach (var (key, _) in of) if (ByKey.TryGetValue(key, out var v) && v.Reads != null && v.Reads() != v.Was) return true; return false; }

    // several settings, and the file written once
    private static ConfigFile _cfg;
    public static void Once(Action write)
    {
        bool was = _cfg.SaveOnConfigSet; _cfg.SaveOnConfigSet = false;
        try { write(); } finally { _cfg.SaveOnConfigSet = was; _cfg.Save(); }
    }

    private static ConfigEntry<string> Colours(ConfigFile cfg, string key, Scale.Ramp ramp, string about)
    {
        var e = cfg.Bind("Colours", key, ramp.Default.Key, about);
        if (!ramp.Load(e.Value)) Out.Line($"settings: [Colours] {key} '{e.Value}' only partly understood: read as '{ramp.Save()}'");
        return e;
    }

    // IL2CPP exception messages carry the whole stack: the first line only
    public static string FirstLine(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        int i = s.IndexOf('\n');
        return (i < 0 ? s : s.Substring(0, i)).TrimEnd('\r');
    }

    // Unknown keys count as on (a part that isn't a view, or Load not run).
    public static bool On(string key) => !ByKey.TryGetValue(key, out var v) || v.On;

    public static bool KnownVersion(string v) => Array.IndexOf(KnownFm, v) >= 0;

    // Probe asks before each part runs.
    public static bool PartOff(string part) => OffParts.Count > 0 && OffParts.Contains(part);

    // A part that is left out for this session: the game went down in it last time (BlackBox), or it keeps failing. The views it
    // draws are off with it, as if outlier.cfg said so (which keeps what it says): their hooks take FM's page away for a part
    // that then never draws (0.10.23: an empty page). Before the hooks are set up, where it is known by then.
    public static void LeaveToFm(string part)
    {
        if (part != Closer) OffParts.Add(part);
        foreach (var v in Views) if (v.Also == part || Array.IndexOf(v.Parts, part) >= 0) v.On = false;
    }
    // With its view off, all this part does is close the place the skin's files keep for it in FM's page
    private const string Closer = "negotiation";

    // ---- a part that keeps failing ----
    public const int FailLimit = 20;
    public const float FailWindow = 30f;
    private static readonly Dictionary<string, Guards.FailCount> Fails = new();

    // A part threw. True when it has now failed FailLimit times within FailWindow seconds: it is switched off.
    public static bool Failed(string part, float now)
    {
        if (CrashRule.Core.Contains(part)) return false;   // the parts the rest stand on: only logged
        if (!Fails.TryGetValue(part, out var f)) Fails[part] = f = new Guards.FailCount(FailLimit, FailWindow);
        if (!f.Add(now)) return false;
        LeaveToFm(part);
        Fails.Remove(part);
        return true;
    }
}
