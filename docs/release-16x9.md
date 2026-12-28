# Outlier for 16:9: what changes and why

The owner's remit (18 Dec 2026, 23:03): "create the model in a 21:9 aspect ratio first, and then analyse and optimise the
files for a separate 16:9 release." This is the analysis. The plan that carries it out is
[superpowers/plans/2026-12-19-16x9-release.md](superpowers/plans/2026-12-19-16x9-release.md).

## The two screens

FM keeps 945 UI units of height at every resolution, so the width in UI units depends only on the shape of the screen:

| Screen | UI width | Card grid (pitch 82.03, gap 15.75) | Match grid |
|---|---|---|---|
| 21:9, 3440 x 1440 | 2257.5 | 27 columns | 38 columns |
| 16:9, 2560 x 1440 or 1920 x 1080 | 1680 | 20 columns | about 28 columns |

FM's own Large layouts are drawn for 20 columns, so at 16:9 they fill the screen exactly. Everything Outlier sized for
the 577 extra units of a 21:9 screen has to fit in 20 columns again.

## What was checked (19 Dec, offline, on the built bundles of commit 4ecec9d and FM 27.2.1's originals)

### Card layouts (ui-tileslayouts)

Outlier changes 119 compositions. FM grows each tile from its minimum width (m_minSize) and gives spare columns out evenly, so a layout fits 20
columns when every row's minimum widths add up to 20 or less. 113 do. Six don't:

| Layout | Row minimum | Why | 16:9 decision |
|---|---|---|---|
| Fixture Schedule (CalendarToolFixturesGridComposition-Large) | 27 | list 13 + match card 6 + report column 8 | list 10, card 6, report 4x5 and previous meetings 4x4 on their 4x4 templates |
| Competition overview (CompetitionSiteLeagueComposition - Large) | 26 | block 22 + fixtures / stats column 4 | FM's layout: the block's largest template is 20x8 and fills the 20 columns alone |
| Competition Stages (CompetitionStagesCardStagesGridComposition-Large) | 26 | table 10 + fixtures 6 + results 6 + stats 4 | table 10x10, fixtures 6x6, results 6x4, player stats 4x8, rules 4x2 (news, ins and outs left out) |
| Medical Centre (MedicalCentreCurrentInjuriesReportGridComposition-Large) | 26 | injuries 18 + column 8 | injuries 12x10 (FM ships a 12x8 template for it) + the same column of 8 |
| Processing card (ProcessingCardGridComposition) | 24 | 24-column pop-up | the first 20 columns: messages, news and calendar, top and next fixtures, league table |
| Squad Atmosphere (SquadAtmosphereCardComposition-Large) | 24 | FM's own data puts Promises and Feedback in the same slot | no change: FM's original has the same overlap |

The match-day layouts (in match, half time, full time, past match, Team News) are already a 20-column core with optional
8-column slices that FM adds only when there is room, and formation tiles that may grow into spare columns
(matchday.py). At 16:9 the slices drop out by design. They still need a look in game.

### Table views (ui-tableviews)

Outlier changes 44 of FM's 843 table views. FM's own views rank their columns (m_priority 0 = always shown, higher
numbers are dropped first when the table runs out of width; FM's code has GetPriorityFilteredColumns). The views
Outlier rebuilt for 21:9 set every column to priority 0, so none can be dropped. Their minimum widths add up to more
than a 16:9 table has:

| Views | Minimum widths | 21:9 table | 16:9 table (estimate) |
|---|---|---|---|
| Squad, First Team (7 views) | 1,387 to 1,672 | about 2,170 | about 1,590 |
| Player Search results (7 views) | 300 to 1,926 | about 1,930 or more | about 1,350 |
| Tactics, team selection (4 views) | 1,100 to 1,495 | about 1,560 (both pitches about 1,200) | about 980 (both pitches about 620) |
| Recruitment focus, Squad Planner, Loans, Training (4 views) | 900 to 1,636 | full or half page | 577 less |

16:9 decision: the same column sets, but every column after each view's core gets a rank in order of importance, so
FM drops the least useful ones first at whatever width it has. The core (priority 0) is small enough for any width.
The small fixes (save list dates, fixture times, league table form, stage tables, finance breakdown, match-day tables)
fit as they are.

The table widths above were estimates. The squad table was measured on 20 Dec: 1,823 units at 21:9 and 1,248 at 16:9
(2,152 and 1,577 with the tile maximised); see "Tables by FM's own rules" below.

### Skin sheets and pictures

- Around The World: the four columns are fixed at 640 (feature) + 360 (More Stories, minimum) + 342 (transfers) + 760
  (competition hub), which can't fit 1,680. 16:9 decision: the hub keeps a minimum and shares the room with More Stories.
  Exact widths are set in game.
- Supporter Profile band (ultrawide.uss, 4ecec9d): written for the Large tile grown to 19 of 27 columns. At 16:9 the
  tile is 12 of 20 wide; the band rule is checked in game and left out if it crowds the numbers (it did: left out, see
  below).
- Backdrop pictures: the loading-screen art (olr-art-RC) and the in-game grid (olr-grid-RC) are drawn at 3440 x 1440
  and laid out as quarters and halves of the screen, so a 16:9 screen squeezes them to 74% of their width (round points
  become ovals). 16:9 decision: the same pictures drawn at 2560 x 1440 by tools_backdrop.py.
- Washes (olr-backdrop, olr-bd-wash) scale and crop: fine at any shape. The match-loading backdrop (.olr-mload-bg, 2,260
  wide, centred) is cropped at the sides at 16:9: fine.
- Other fixed widths in the sheets (Player Stats picker 560, Loans side panel 360, profile side 450, club info 380, set
  piece pitch 500, Squad Planner pitch 580, dialogs and drop-downs) sit beside growable content and fit 1,680; checked
  in game with the rest.

### Plugin

The plugin is the same file for both releases. Its views are flex layouts that take the width they are given; fixed
pieces are names (236 to 250), values and small boxes. Key Findings says it was sized for 2,260 x 700 and is checked at
16:9 in game. Anything that needs changing is changed in the plugin for both screens.

## How the 16:9 release is built

- One code base. engine.run takes the screen shape (aspect '21:9' or '16:9'); patches with a 16:9 plan read ctx.aspect.
- The skin folder for 16:9 is the 21:9 folder plus a declared list of differences (variants.py): replaced files (the
  2560 x 1440 pictures) and rule edits. At 21:9 the list is empty, so the 21:9 skin is byte-for-byte what it was.
- installer.py installs either shape (--aspect, default 21:9; a packaged variant.json sets the default) and asks before
  it switches an installed skin to the other shape. The release workflow builds outlier-installer.exe (21:9), and
  outlier-installer-16x9.exe once 16:9 is in variants.RELEASED (after its in-game check; until then it is built and
  tested, not shipped).
- Tests lint the 16:9 build as they lint the 21:9 one: every composition's rows fit 20 columns, the rebuilt table views
  rank their columns, the 16:9 skin passes the performance, ownership and specificity checks.

## What only the game can show

The 16:9 table widths, the Around The World widths, the Supporter band, the match-day screens at about 28 columns, the
processing card's fit on screen and the plugin's views all need FM running in a 16:9 window on the test save. That run
changes FM's display setting on the owner's PC and puts it back afterwards, so it is asked for first.

## In-game check 1 (20 Dec 2026) and what it changed

FM in a 1920 x 1080 window on the test save, 22 screens. Fitted well: Team and Player Analytics (four tiles a row),
Tactics, the processing card, News, Training, the Staff overview, the upcoming-fixture match-up, the squad General Info,
Selection, Transfer, Development and Tactical views (General Info drops its happiness column first, as ranked), the
player hover card.

Changed for 16:9 since (check 2 confirms them):

| Finding | 16:9 change |
|---|---|
| The bookmark bar listed every bookmark and ran past the window's edge, with no way to reach the rest | FM's own count of bookmarks, with its "(+N)" and menu (patches.all_bookmarks and the port leave FM's binding; chrome.uss's rule hiding "(+N)" is dropped) |
| Squad Planner, Full Squad View: the 330-unit position cards overlapped and the striker's card was cut | FM's own card width (the ultrawide.uss rule is dropped) |
| Club > Supporters: the one-band numbers broke across lines and "High" ran into "The Board" | FM's own layout of the five numbers (the three band rules are dropped) |
| Youth Setup: two columns of 450 units cut names and loan clubs | the plugin measures the texts and uses one column when two can't hold a whole row (0.7.87, both screens) |

Still to measure and fix (dumps in check 2): Key Findings' profile tables, chips, pizza labels and scatter axis title;
the Staff boxes (the medical box's width followed its content) and FM's staff list beside them; squad Contract and
Reports names, and the last column of Reports, Injuries and Risk Assessment; Portal Overview's Player Stats labels,
fixture names and league table; Around The World's Top Fixtures strip (seven cards and a sliver: the strip is about
1,668 units, not 1,576) and More Stories titles; the Fixture Schedule's past-fixture report (FM drew its own 4x4 match
header in the report's slot: FM picks a slot's template by size, not by the slot's asset), Previous Meetings and
prediction values; the Tactics selection list scrolling sideways; the Medical Centre's Returning column. Competition
overview names are cut in FM's own layout.

## In-game check 2 (20 Dec 2026, plugin 0.7.87 and the check 1 changes)

FM in a 1920 x 1080 window on the test save, then put back to 21:9 (FM's display and every replaced file, read back).

| Check 1 finding | Check 2 |
|---|---|
| Youth Setup: two columns cut names and loan clubs | Verified: one column of 13, every name and loan club whole ("names 158 and team cells 152 units wide") |
| Bookmark bar ran past the window's edge | Verified on the Portal and Squad: FM's four bookmarks, its "(+9)" and its menu, nothing cut. FM's own count leaves about 500 units of empty bar before "(+9)" on the Portal |
| Squad Planner, Full Squad View: cards overlapped, the striker's card was cut | Partly: no overlap and the striker's card is inside the pitch, but in FM's card width (about 208 units) Outlier's name cell (108.5) cuts longer names and "D (C)" wraps |
| Club > Supporters: numbers broke across lines, "High" ran into "The Board" | Verified: each number on one line, "High" clear |

Measured for the next fixes (layout dumps of each screen): Key Findings (summary chips over their text, profile table
labels, pizza labels, the squad data view's names and last column), the Staff boxes (the medical box still changed width
until it dropped its table) and FM's coaching list (names cut to one or two letters), squad Contract and Reports,
Portal Overview (Player Stats labels sit 32.4 units left of their row; fixture and league names), Around The World,
the Fixture Schedule's past fixture (FM's small match header with empty space under it, Previous Meetings, prediction
values), the Tactics selection list and the Medical Centre (Returning column; empty area under a short injury list).
Loans fitted but for one status ("Slightly Hap..."); the Recruitment overview's quick tiles along the top cut their
values (FM's tiles); Competitions cut names in FM's own layout, as at 21:9. Not yet seen at 16:9: Home-Grown, the
attribute views, the loading art, Team News and a match.

16:9 joins variants.RELEASED only after a check 3 passes with these fixed.

## Fixed for check 3 (20 Dec 2026, offline, from the check 2 dumps; checked in game at check 3)

| Check 2 finding | Change | Measured on |
|---|---|---|
| Key Findings: chips over their text, profile table labels and pizza labels cut, the squad data view's names about six letters and its last column cut | Plugin 0.7.88 lays the page out for the width it has: finding panels a row so each keeps 430 units (five at 21:9 as before, three and two at 16:9); the team profile takes the width its pizza and tables need; value columns narrowed; the summary at least 480; the squad data view gives up columns (template, apps, then narrower numbers and texts, then key measures) until the longest name is whole; row 1 at least 410 high; the extremes chips wrap beside their label | c2kf, c2kfp |
| Staff: the medical box went 445 / 481 units wide, then dropped its table; FM's coaching list cut names to one or two letters | At 1920 x 1080 FM uses its LoRes staff template, whose panel lines its children up at the start: the box now stretches to the panel itself (21:9 unchanged). The staff lists get widths from their texts (the team goes first at 16:9) | c2stm, c2staff, c2stfl |
| Squad: Contract names, "Natural Fitn..." in Reports | Widths from the texts and ranked columns (see "Tables by FM's own rules") | c2sqc, c2sqr |
| Portal Overview: Player Stats labels 32.4 units out on the left, fixture and league names cut | Player Stats keeps FM's two lines (label over the player); the league table's Pld, GD and Pts give 4-5 units each so the longest club name is whole; the fixture list's date, venue, result and competition are as wide as their contents and the club column has 130 (was 109) | c2pps, c2plt, c2pfx |
| Squad Planner, Full Squad View: names cut in FM's 208-unit cards ("Aleksandar Spaso..."), "D (C)" broke across two lines | Cards 240 wide: the pitch's six lines are 262 units apart, so about 23 stay between card columns and a name gets 140 (the save's longest measure 136.4). The position line stays on one line at both shapes (FM's .body-xs-strong lets it wrap) | c2spl |
| Around The World: seven cards and a third of an eighth in Today's Top Fixtures | This strip has no scroll buttons beside it, so it is 1,655.5 units (News Home's is 1,576): its cards are 237 wide there, seven whole cards (News Home and For You keep 226) | c2atw |
| Fixture Schedule, past fixture: FM's small match header with empty space under it | FM draws the template its tile description gives for the slot's size, not the slot's own: MatchReportTileDescription's 4x4 entry now points at Outlier's 8x4 stats template too. FM's own layouts use that tile only at 4x2 and 2x2, so no FM screen changes | c2fsr |
| Fixture Schedule, next fixture: prediction positions and percentages cut at both edges | FM lays each prediction row out at its content's width, about 355 units, and centres it in the 4x4 tile's 287.9, and UI Toolkit doesn't narrow a box sized by its content to its parent. The 4x4's bars are narrower instead, as the 8x4's are: 36 wide with 6 either side, so a row is about 279 (the percentage keeps FM's 35-unit box); the fill is a share of the bar, so it still reads true. Only the 4x4 names its prediction, so the Fixture Schedule at 21:9 (the 8x5 there) is unchanged; FM's FMC match preparation card, also a 4x4, gets the same bars | c2fsr, B31-s35-pred, B23-s17-tn-form |
| Medical Centre: "Returning" cut, a large empty area under four injuries | The injuries table at Large: name 245, injury 199, severity 99, treatment 85, target return 138, duration 124, so the return date is whole. Only the columns FM builds at Large change (the view lists some columns twice, for other breakpoints) | c2med |
| Bookmark bar: about 500 units empty before "(+9)" on the Portal, 188 on Squad Planner | FM fits its count to its own fixed width for the layout (it measures each label: UpdateMaxBookmarks), not to the bar. The section tabs now take the free width, as in FM's own bar, and the bookmarks sit beside their "(+N)" and the menu at the bar's right end | c2bkm |

Left as FM has them, with the reason: the Tactics selection list scrolls sideways because the dumped list is the test
save's own custom view (23 columns resized by hand, 1,682.6 units in a 1,109.5-unit viewport); Outlier's own views are
ranked at 16:9. More Stories headlines end in "..." where a headline is longer than FM's 312-unit news tile column (they
are sentences; the competition hub is already at its least, 330). The empty area under a short injury list and
Previous Meetings' partly shown last row are FM's lists: they fill and scroll with more rows.

## Tables by FM's own rules (20 Dec 2026, offline; checked in game at check 3)

How FM 27.2.1 lays out a table's columns was read from its code (the streamed table's column filter and width share,
and the grid breakpoint test) and written as `fmtable.py`. It gives FM's own widths to the unit in the 16:9 dumps of
the squad Reports and Contract views (c2sqr, c2sqc) and in FM's own staff lists at both shapes (n1stc at 21:9, c2stfl
at 16:9). In short: a tick column of 44 comes first; columns ranked 0 are always shown, then ranked columns are kept
in rank order while they fit; columns FM marks as fixed keep their width; if any column has a growth weight, the spare
width goes by weight; otherwise every column is scaled in proportion to its width, held at its minimum, and no minimum
counts above 44. A column whose breakpoints leave out FM's "Large" one (the owner's Information Display setting) is not
built.

Measured row widths: squad 1,823 at 21:9 and 1,248 at 16:9 (2,152 and 1,577 maximised); Club > Staff list 1,015 and 769.

**Squad (both shapes).** Every column has a width from its longest text on the owner's Larger text scaling (name 216 for
"Aleksandar Spasojević" with the picture, position 140, playing time 196 for "Domestic Cup Goalkeeper", happiness 130,
the risk pill 108, social group 212) and grows with the table in proportion, so spare width spreads over every column
instead of opening a gap after the name. Each view ranks its columns at both shapes. What each view leaves out
(`tests/test_squad_tables.py`, also checked on the built bundles):

| View | 16:9 | 16:9 maximised | 21:9 | 21:9 maximised |
|---|---|---|---|---|
| General Info | best role, playing time, happiness, wage, expiry, value | happiness, expiry, value | happiness | nothing |
| Selection Info | player of the match, minutes, playing time happiness, tactical fit | nothing | nothing | nothing |
| Contract | playing time, yearly rise, offered wage and expiry | offered wage and expiry | nothing | nothing |
| Development | additional focus, recent changes, training load | best role | nothing | nothing |
| Playing Time | future, minutes, promises, form, average rating | starts, minutes, promises | nothing | nothing |
| Dynamics | age, nation, promises, media handling, playing time happiness | media handling | nothing | nothing |
| Transfer | wage, expiry, transfer options, agent | transfer options | nothing | nothing |

No shown column is ever below its width and every name keeps 216 or more, at any table width from 1,240 to 2,300.
FM's own squad views keep FM's columns, order and ranks and get the position menu 110 and the name 216; Reports,
Injuries and Risk Assessment also get widths from their texts ("Natural Fitness" 117, "Recurring tight groin" 154),
and the mental attributes 58. FM's Hidden view (hidden attributes, likely only with the In-Game Editor) keeps FM's
widths: names 222 at 21:9 but 149 at 16:9 (all 23 columns at about 48): to look at in check 3 before changing.

**Club > Staff lists.** At 21:9 every club list keeps every name and job whole. At 16:9 Coaching drops the team and keeps
names up to 161 units of text (the longest coaching name in the test save is 133); Medical, Mental, Scouting and
Contract keep every name. The national-team views (seen only when managing a nation) still squeeze every column:
Contract (national) shows names 162 at 21:9 (FM's own 103).

Check 3 confirms these by dumping the squad table's header and rows at both shapes, normal and maximised.

## In-game check 3 (20 Dec 2026 17:37-17:44, plugin 0.7.88 and the check 2 changes)

FM in a 1920 x 1080 window on the test save, then put back to 21:9 (FM's display and all 24 replaced files, read back).
Log: Fm Skin/workflow/dumps/v1-169-b169c/. No screenshots kept.

| Check 2 finding | Check 3 |
|---|---|
| Key Findings | Verified: three and two panels, chips beside their text, pizza labels whole, the squad data view's names up to 169 units whole |
| Staff box | Verified: 450 x 528, one column (medical club by club: one column of 14 of 18) |
| Bookmark bar | Verified on the Portal and Squad Planner |
| Squad Contract and Reports | Verified: names whole ("Natural Fitness" whole). New: the Expires date cut ("30/6/20...") in General Info, Contract and Transfer |
| Full Squad View | Verified: cards, names and "D (C)" on one line |
| Around The World | Verified: seven whole cards |
| Fixture Schedule | Verified: the past fixture on the 8x4 stats template; the 4x4 prediction rows whole. New: Competition cut ("UEFA Champions Lea...") and the 4x4 preview's club names ("FC Groning...") |
| Portal Overview | Partly: Player Stats on two lines and league names whole; the fixture list cut "Bayern Münc..." and its dates ("23/10/...") |
| Medical Centre | Partly: Returning text whole, but the longest chip's right edge clipped; Injury Details and Target Match cut |

Also new at 16:9: Squad Planner names cut in both Position view tables ("Thabiso Bartl..."); the Club > Staff medical
list cut a name ("Geoffrey Van Overschel...") and the coaching list a job ("Head of Youth Developm..."); the medical
box's subtitle was cut ("...average of the figure..."). FM's own tiles, left as they are: Competitions hub tables, the Staff overview's
Coaches line under its icons, the Tactics tile's formation name.

## Fixed for check 4 (20 Dec 2026, offline; plugin 0.7.89)

| Finding (shape) | Change |
|---|---|
| Expires cut (both) | FM's expiry cell puts a 16-unit clock and a 4-unit gap before the date and 4 after it inside 8 of padding: a date needs its text plus 32 ("30/6/2034" 108, the widest 115). Every expiry column Outlier sizes is at least 116: 116 in the squad views, the Squad Planner, Recruitment focus, Player Search's scouting view and Loans (FM draws a loan's end date with the same cell; "28/12/2033" needed 112.5 of the 112 it had, and the name gives the 4 units), 120 in Player Search's other views |
| Contract headers "Wage Of Offered Co...", "Expiry Date Of Offe..." (21:9) | 127 and 152, from the header texts |
| Media Handling cut (21:9) | 270: "Outspoken, Volatile, Confrontational" needs 263 |
| Injuries' injury cut (21:9) | 270 with its icon: "A moderate ankle ligament sprain" needs 268. At 16:9 the view now leaves out fatigue too |
| Mins/Gm showed FM's raw number ("76.55555...") | the Playing Time view shows Mins (whole minutes) in its place |
| Squad Planner names (both) | The Planning view's name column 200 (FM's 138): the name plus 34 and the playing time under it plus 28 ("Aleksandar Spasojevic" 193, "Hot Prospect for the Future" 192); its Form and Reports views too. At 16:9 the Planning view leaves out wage, value, expiry and the effectiveness gauge (ranked); the first XI table keeps five columns (name, the two role ratings, the gauge, average rating), the name 225 at about 665 units; 21:9 keeps thirteen (player of the match awards left out so the longest name is whole) |
| Portal fixture dates (16:9) | date 72 (the widest short date needs 71.6), venue 38 ("H" needs 26), result 54; the club keeps 130 |
| Medical box subtitle (16:9) | the short form, "top 14 of 18 on each club's average" (at most 269 units with ", and ours", measured in FM's font; the long form was cut at "...of the figure") |

Measured at check 4 before changing (the evidence offline doesn't settle them): the Club > Staff medical and coaching
lists' widths at 16:9, the Medical Centre's Returning chip and its cut Injury Details and Target Match (the table's
six columns already add up to its 934.5 units, so one of them has to give), the Fixture Schedule's competition column
and the 4x4 match preview's club names.

Also at check 4, at 21:9: the squad table's own width. It comes from the tile grid (82.03 units a grid column, 0.7 off
the Squad Planner's 27-column tile) and the tile's edges measured at 16:9, not from a 21:9 dump, and General Info keeps
2.5 units to spare once Happiness is out, so its Expires is the next column to go (tests/test_squad_tables.py keeps the
same columns 2 units either side). Check that General Info shows Expires whole, Dynamics its Media Handling and Contract
both offered-contract columns, and dump the table to measure it. Watch the Playing Time column too: 196 holds "Domestic
Cup Goalkeeper" (193), the longest squad status in the test save, but "Hot Prospect for the Future" would need 200.
