# Changes

Every change Outlier makes to Football Manager 27, by screen and file. Each entry says what changed and why.

## Skin folder (`skin/outlier/`)

| File | Change |
|---|---|
| `skin.json` | Names the skin Outlier and its entry sheet, `main.uss` |
| `main.uss` | Imports `styles/theme.uss` |
| `styles/theme.uss` | Defines Outlier's variables (surfaces, text, chrome, pop, attribute scale, percentile bands; see `identity.md`) |
| `styles/fm-tokens.uss` | Points FM's own design tokens at Outlier's: slate surfaces (FM's navy and black become deep, base, raised), solid tiles, blocks and cards with no borders, one faint divider colour, FM's purples and pinks become slate-blue chrome and steel accent text, Continue in Outlier's strongest blue with no gradient, quieter table striping, hover and selection, solid control surfaces without outlines, a steel focus outline |
| `styles/chrome.uss` | Every screen: FM's background picture hidden (plain deep slate). Header slate, with the managed club's title-bar colour kept as a 3px stripe along its bottom; FM's light-club header rules (dark text) pointed back at light text. The second bar's context tint at 22% and its hatched texture hidden. Tooltips appear in place instead of sliding in with a bounce (from ctrl27-ultrawide). Tooltips, dropdown lists and FM's navigation menus on a raised slate panel with a quiet hover |

## Layout patches (`patches.py`)

### `ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle` (screen layouts)

| Patch | Change |
|---|---|
| Header: every bookmark in the bar | `SecondaryNavigationBar`: the bookmarks list shows every bookmark instead of FM's limited number and "(+N)". Styled as text tabs in `chrome.uss`. From ctrl27-ultrawide |

### `ui-tileslayouts_assets_all.bundle` (tile layouts)

| Patch | Change |
|---|---|
| Tiles: rows beside a full-width block fill the width | Standard and Large layouts with a full-width block: a row of fixed-size tiles as wide as the layout may grow sideways, so it fills a 21:9 screen (66 layouts, 270 tiles on FM's 9 Dec files). From ctrl27-ultrawide |
| Tiles: bottom rows that stop part-way spread across | A bottom row of small tiles stopping 4 or more columns short is spread over the row in proportion and may grow (27 layouts, e.g. Club Vision, Staff search). From ctrl27-ultrawide |

A layout you have customised and saved in-game takes precedence.

## Game files the installer changes

| File | Change |
|---|---|
| `catalog.bin` | Only when a bundle is patched: that bundle's load-time CRC is set to 0. Not changed in this version |

## Phase 3, batch 3 (12 Dec 2026)

| Change | Where |
|---|---|
| Tables: column sets for Squad Planner, scout reports, training, loans, in-match tactics and save lists (12 views; the two collapsed in-match views FM removed are skipped) | patches.py `table_fixes` (ui-tableviews) |
| Tables: Tactics, Squad and Player Search views rebuilt for 21:9 (17 views) | patches.py `table_views_rebuilt` (ui-tableviews) |
| Attribute numbers coloured by the skin's scale; staff colour function on AttributeBadge and AttributeBadgeNonPlayer | patches.py `attribute_colours` (globalvisualtree) + screens.uss |
| Screen width fixes from ctrl27-ultrawide: Squad Planner pitch, Training Individual, Messages selection, Responsibilities, Facilities labels, conversations, fixture cards, finances, tactics feedback, contract clauses, loan status, personal text, Competitions Hub, position pickers, Squad Planner outlines | styles/screens.uss |

## Phase 3, polish batch (12 Dec 2026, after Nathan's screenshots)

| Change | Where |
|---|---|
| Attribute colours on Outlier's exact bands: NonPlayerAttributeDataCollection gets a row at every break of either scale; FM's words/tooltips unchanged per value, ColourColumn gives `olr-attr-N` | patches.py `attribute_bands` (ui-datacollections) + screens.uss |
| Header: section tabs never shrink; bookmarks fill the rest and clip, styled like the tabs | chrome.uss |
| Club picture on tool screens: background-image tint cleared too (unconfirmed in game) | chrome.uss |
| Tactics teal moved to slate, pitches muted green; tactical training and good depth keep FM's colour | fm-tokens.uss, screens.uss |
| Player Search Overview: best position on one line (was position + role over two) | patches.py `table_views_rebuilt` |
| Stronger tile borders (#3A4757 / #4A5A6E); quieter Key/Preferable attribute row fills | theme.uss, screens.uss |

## ctrl27-ultrawide carried in whole (13 Dec 2026)

`ultrawide_port.py` is Nathan's `patch_bundles.py` (ctrl- classes renamed olr-); `patches.py` runs its steps on the bundle it
has open. `tools_pizza_uss.py` writes `styles/datahub.uss`; `styles/ultrawide.uss` holds his rules for the patched screens.
Run on FM's untouched bundles, the result equals ultrawide's own output object for object (apart from the renamed class).

| Ported now | Where |
|---|---|
| Training > Individual: Praise / Criticise Training buttons | gameworld + ultrawide.uss |
| Player profile: Performance Data tile on the Overview, chart abbreviations in full | tiles + gameworld + ultrawide.uss |
| Data Hub: scatter axes and dot tooltips, radar labels, Key Findings radars and team profile, analytics rows fit, stat panels (pizzas and rows) | gameworld + tiles + datahub.uss |
| Squad Planner: resizable/movable columns, remembered view, first XI check and issues under the table, Full Squad cards | gameworld + global + ultrawide.uss |
| Staff search: attribute ranges line | global + ultrawide.uss |
| Tile hover card, Team News 5/10/5, Team Talk 12 columns | tiles |
| Conversation reply buttons, rating pill and form bar greens | ultrawide.uss |
| Tactics header and pitch panel slate (direct class rules) | screens.uss |

Not ported (written for CTRL 27's own templates; need rebuilding): hover card layout, Form dates and role table, profile
column layout, header status flags, footedness numbers, traits empty state, processing screen timing, Portal training week,
thematic font and headings fixes, table checkbox outlines.

## Match day (13 Dec 2026, `matchday.py`, `styles/matchday.uss`)

At 21:9 a Large tile grid has room for about 39 columns (a column is about 86 screen pixels on a 3440 screen); FM's
layouts are 20 wide. The in-match and half/full-time grids fill the rest with FM's optional side slices; the pre-match
screens didn't.

| Where | Change |
|---|---|
| Team News (`ui-tileslayouts`, `ui-visualtreeassets_assets_matchvisualtreeassetpreload`) | A 20-column core that fits 16:9 (opposition changes 5, team sheet 10 growing to 12, staff advice 5) plus side slices FM adds at 21:9: FM's match preview (prediction, form, referee) over previous meetings (head-to-head) on the left, the live table on the right. The three added tiles are FM's own, handed this match by the Team News grid. FM centred the Team News content (so the grid stayed at its core); Outlier stretches it so the slices have room. If FM shows no slices, the screen is the core alone, as ctrl27-ultrawide had it |
| Team Talk (`ui-tileslayouts`) | The player table 16 columns (ctrl27-ultrawide had 12), so Body Language reads in full; with the speak-to list it still fits 16:9. FM sizes the card to its content, so a growing table does not grow |
| Match preview tile 8x4 (`ui-visualtreeassets_assets_gameworldvisualtreeassetpreload`, `styles/matchday.uss`) | FM's fixture card keeps its title, but the competition picture behind it is hidden (tag .olr-mp-plain), so on Team News it matches the other tiles. FM's plain tile lost the title, so it isn't used. Applies wherever FM uses the 8x4 preview |
| Match Stats drop-down (in match; `ui-visualtreeassets_assets_globalvisualtreeassetpreload`, `styles/matchday.uss`) | FM's five-page carousel: the stats page uses FM's 14-stat version (was 5), with padding off its outline, and the drop-down is 460 x 700 and starts 60px lower so FM's replay controls don't cover its page dots The momentum and xG charts are 480 px tall (near square) instead of stretching down the page. |
| Live league tables (`ui-visualtreeassets_assets_globalvisualtreeassetpreload`, `styles/matchday.uss`) | In match and at half/full time the table gets played, won, drawn, lost and goal difference columns (FM's own row values) beside the points, and the club column grows so names read in full (tags .olr-lt-num, .olr-lt-team). The narrow stats drop-down keeps club + points A header row (P W D L GD Pts) sits over the list; points and played lose their per-row word ("20 Pts", "8 Pld") and every figure is right-aligned in a fixed-width column. |
| Match stats boxes (`styles/matchday.uss`) | Each stat (in-match tile, half/full-time team stats, the drop-down) sits in its own padded outline |
| Half/full-time frame, shot/pass map fixture line (`ui-visualtreeassets_assets_globalvisualtreeassetpreload`, `..._gameworld...`, `styles/matchday.uss`) | The report frame's first child (#Border) is painted solid, because FM's background picture (the stadium) draws over the frame's own colour; the empty report header band above the score goes. On the in-match, half-time and full-time grids the shot and pass maps drop the line repeating the match's title (tagged .olr-vis-fixture), so the maps get that row |
| Half-time, full-time and past-match reports (`matchday.uss`, `ui-visualtreeassets_assets_global`: score header layers tagged olr-mr-layer) | A solid deep-slate frame instead of the live stadium showing through, and the score header a raised slate band with an outline instead of the competition picture and gradient |
| Team News team sheet (`matchday.uss`) | FM's white broadcast card becomes a slate panel with light text and accent shirt numbers, the width of its tile; the kit-coloured bars between the line-ups stay |
| In-match panels, half-time, full-time, past match (`ui-tileslayouts`) | Outlier's own layouts, home left and away right, built the way FM fills wide screens: a 20-column core that fits 16:9 plus 8-column side slices FM adds when there is room (21:9), with the formation tiles growing over the slices' columns (12 wide, so Key Statistics shows). FM doesn't stretch these grids' rows, so they are as tall as the screen holds. In match (12 rows): formation + key stats (all eleven), match stats, events, dugout over momentum, formation; shot and pass maps in the slices, the live table 8 wide (club names whole) and the match viewer in the core; latest scores and xG story are in the stats drop-down. Cup ties show latest scores in place of the live table. Reports (15 rows): score header, formation + key stats either side of the team stats, then shot and pass maps in the slices and live table 8, momentum, events, xG story in the core (a past match shows match stats and action zones in place of the live table). Nathan's saved in-game layouts for these screens were removed 13 Dec (copies kept) Every row has one growing tile (formation tables up to 13, live table up to 9), so all rows reach both grid edges (at 3440 the grid has 37 columns, one more than 20 + 8 + 8; the outer shot maps, match viewer and xG story may grow too). The Key Statistics table beside each formation pitch (`ui-tableviews`): names 160 px and pass figures 108 px, the one-digit columns 40-46 px. |

## Look (from 14 Dec 2026, workflow role)

| Change | Files | Ask |
|---|---|---|
| Hover card polish: Coach/Scout Report, Positional Ability and Happiness titles in the tiles' accent colour (they were white beside accent tile titles); the injury name in the Fitness tile wraps at 15px instead of cutting to "A moderate ..."; no vertical scrollbar inside the card (Season Stats showed one beside its four rows). Comments in `cards.uss` shortened (-1.4 KB) and one older rule boosted by `tools_specificity.py` | `styles/cards.uss` | A1214-L01 |
| `tools_specificity.py` run on all Look sheets: the dropdown-row highlight rule and the injury-length pill text colours (`.olr-inj-*`) now carry the extra weight, so FM's rules can't win over them | `styles/chrome.uss`, `styles/menus.uss` | G3 |

## Screens (from 14 Dec 2026, `rework.py`, `matchday.py`, Screens' sheets)

- `rework.uss`: the six player-stats picker and profile scroll rules carry their extra weight on FM's class (`.x.x.x`)
  instead of on the Outlier ancestor, so `tools_specificity.py` leaves the sheet unchanged. Same specificity, same look.
  Four long comments shortened (Screens sheets 68.2 of 68.4 KB).
- A1214-G01: `.frame-tactics-nav-menu` rule and the HT/FT `#Card-frame` fill removed from Screens' sheets (Look carries
  them in sweep.uss / chrome.uss); `.tactics-pitch-block` stays in screens.uss and now also sets its border colour.
- A1214-S02 (`ui-tileslayouts`): competition overview side column = fixtures 4x3 (FM's 2-fixture template) over team
  stats 4x5, so the team stats lists (2 x 2 rows of 50 px plus headings) show whole.
- A1214-S04 (`ui-visualtreeassets_assets_global`, `rework.uss`): FixtureBackground's competition colour and art layers
  hidden; calendar fixture cards (General_*/Training_*Fixture*, in-match calendar card) are raised slate cards
  (.olr-fxbg). Competitions page and Competitions Hub headers lose the competition colour stripe.
- A1214-S03 (`ui-tableviews`): player Season Stats stat columns fixed (516 px) so the competition name takes the rest;
  Fixture Schedule list opposition fixed at 200 px and the long date 125 px so competition names show whole.
- A1214-S05 (`ui-visualtreeassets_assets_gameworld`, `rework.uss`): Staff overview role lists grow into the panel's
  spare height (FM's inline height 55% left them scrolling over ~90 px of empty space). Club Profile: Key People sits
  in the kits row beside the kits (the row had ~1,000 px empty); kits, Key People, League History, club facts and
  stadium are boxes; the dividers between them go. `matchday.uss` long comments cut to one line (rules unchanged).
- A1214-S05 attempt 2 (B4 dump): staff role names on one line (#JobName tagged .olr-stf-name in
  ClubStaffJobNameColoredCell, global; FM held it at 136 px inside a 388 px cell) and the role rows spread over the
  list (grow, max 56 px). A1214-S03: Club Profile left column 350 px so "Average season ticket price" shows whole.
- A1214-S04 attempt 2 (B5 dump): FM sets display inline on FixtureBackground's live branch (#Licensed) and its art
  layer, so hiding them in USS lost. The branch switch (no inline display) is hidden, and every layer is invisible.
- A1214-S05 attempt 3 (Reviewer): the staff role list's #View (.virtualised-list__view, inline grow 0) gets min-height
  100% so the rows (grow, max 64 px) spread down the list box.
- A1214-S03 attempt 2 (B6 dump): Club Profile's 13 fact rows carried INLINE width 280 px, so the wider column never
  reached the labels; the inline width is removed (rows stretch to the 350 px column).
- A1214-S03 attempt 3 (Reviewer): the season-ticket label text's own inline width 127 px and white-space are removed
  (one line, ellipsis only if ever needed); Club Profile left column 380 px.
- A1214-S03 last three (B9, from Gate's 02:28 dumps): Previous Meetings 8x4 stadium 158 -> 180, competition
  238 -> 216 (same 616); finance breakdown item 134 -> 174 (pie slot 340 -> 324, box sides 4, total 82; "Agent and
  Intermediary Fees" still needs ~205, no room); Squad tactics tile buttons (TacticsTile_4x4/8x4 `.olr-tac-btns`)
  sides 7.9 -> 4 and Pens gaps 7.9 -> 3, 33 px back on a row 25 px short.
- A1214-S06: profile Career Stats year column 80 px (PlayerHistorySummary outfield/goalkeeper views; FM default cut "30-33").
- A1214-S07 (names): Tactics selection views' name min 140 -> 170 (width 180); positions 110, risk 92, match load 64, PI 32
  give the width back (all widths 1,655, mins 1,624, table ~1,690).
- A1214-S07 attempt 2 (B10/06: risk 92 cut "Increased"; name had ~29 spare): risk back to 100/96, name 175/165, Av Rat 60.
- A1214-S08 (ties, dump B11-s08-tie-p): cup tie rows on Competitions cards lose FM's inline width 50% on #LeftSide/#RightSide,
  so each side sizes from its name ("Roda JC Kerkrade" ~163 beside "AZ"). Score no longer at the exact row centre.
- A1214-S08 ties v2 (B12: score boxes stepped 718-762 px, ragged): 50% halves kept (score centred), long names wrap to
  two lines (row padding 5 px); CL table (dump B12-s08-cl2) stat columns 32 -> 30 in CompetitionStagesTile_8xN, team 149 -> ~165.
- A1214-S09 (dump B12-s09-venue2): FixtureRow venue letter no-shrink + 8 px right margin, clear of the result dot.
- A1214-S07 subs (dump B12-s07-subs): .tactics-subs-block-single-pitch min-height 168 (4 rows of 32; was 136, 3.05 rows).
- A1214-S08 CL attempt 2 (B13 FAIL: 8xN at 30 had no effect, the block uses another view): CompetitionStagesTile 6xN/8xN/12xN
  stat columns 28, team ~181.
- A1214-S10 (dump B13-s10-pitch): TeamFormationAdaptiveBlock pitch switch loses inline width/max-width 270 and grows
  (min 270, max 520) in its 532 px tile.
- A1214-S10 attempt 2 (B15 "Summervil..." still cut): TacticsPastMatchPositionFilled marker loses inline width 72; USS 72
  everywhere, 96 inside the widened report pitch (.olr-fa-pitchw).
- A1214-S08 ties attempt 3 (dump B14-s08-tie-ws: ws Normal applied, but the shrunk text kept its one-line height): tie
  name text max-width 98 px so it is measured at that width and wraps.
- A1214-S08 ties attempt 4 (Reviewer, dumps B11/B14/B16): wrap dropped (fixed-height list rows; shrunk text never
  re-wraps). Halves kept; tie names 13 px, row padding sides 2, agg/result-type and icon gaps 2 (RightSide tagged
  olr-tie-away), so names fit whole on one line.
- A1214-S08 ties attempt 4b (B17: 13 px left IJsselmeervogels/Roda JC Kerkrade ~6 px short): Reviewer's fallback, 12 px.
- Screens sheets: every comment cut to one line (rules byte-identical with comments stripped): 68,371 -> 57,198 B.
- A1214-S11 (dump B19-s11-tac): TacticsTile_4x4 formation halves gap 3.9 -> 2 (.olr-tac-form); caption needed 0.6 px.
- A1214-S13 (dump B19-s13-club): Player Database Overview view: club 210/190, name 240/220, nation 72, stars 84, personality 130.
- A1214-S14 (dump B19-s14-table): breakdown list max-height 200 = 10 whole rows (was 211.3, half row).
- A1214-S13 attempt 2 (B20 FAIL: club no wider, personality cut): Overview club 220/210, name 250/240, personality back to 150/140 (transfer value 130, recommendation 160 to pay).
- A1214-L12b (dump B19-l12-load): Load/Save views last-saved 170 -> 130 (date text ~111), so save names get ~40 px more.
- A1214-S12 (dumps B20-s12-*): FixtureRow competition cell tagged olr-fx-comp, min-width 60 ('U...' for UCL); ClubStaffTileRow role text inline width 136 removed, 190 in USS (3-line 'Coaches (...)' row ran past the tile); training focus dropdown padding 4 + title 13 px.
- A1214-S16 (dumps B20-s16-*): News Home and For You Top Fixtures strip 164 -> 228 px like Around The World; NewsItemCategoryFooter wraps, divider gaps 4 px ('Competiti...').
- A1214-S15 (dump B20-s15-bio2): staff biography placeholder name (BiographyPortraitMedium/Small) 14 px, wraps in its box.
- A1214-S12 attempt 2 (B22: 60 px comp cell cut club names): comp floor 52 (flex-shrink math from B20 dump: club gets >= its pre-B21 97 px), venue right margin 8 -> 4, focus title 12 px ('Tactical Focus - In Possession').
- A1214-S13 parked: B22 dump shows the Player Database columns at the 12 Dec Outlier widths (nation 110, club 170, personality 150, x0.975) plus two extra columns = FM's persisted view state in Nathan's preferences; view defaults can't reach it (same as S11).
- A1214-S12 attempt 3 = Reviewer diff (reviews/A1214-S12-fixture-row.diff): FixtureRow date/club/result UXML-inline widths 100/170/60 removed (olr-fx-date/club/res); date min 58, comp auto min 52, result 44, club grows from 0 (~98.6 px vs Barcelona 89.2).
- A1214-S12 attempt 4 = Reviewer revision (B24 FAIL: club 0 wide, tile root shrank to 190): club keeps FM's inline 170 (tag only), no flex-basis 0; only the club shrinks (~98).
- A1214-S24 (dump A4-s22-squeeze): relationship tile opinion icon gap 4 -> 1 (olr-rel-icon) so 'Holds you in the highest regard as a manager' is whole.
- A1214-S25 (Nathan 08:20, competition colour back): fixture_no_comp_tint and calendar_fixture_cards_slate removed (FixtureBackground layers/art show again); FM's colour at full strength (agreed with Look L15, no veil); .olr-cmp-tint hide rule removed (Competitions page + Hub headers keep FM's 35% competition layer).
- A1214-S23 (dumps B27-s23-*): player combo cell (…combo-2-cell, shrink 0 from FM) now shrinks inside its table cell with #frame stretched, so names/roles ellipsize instead of running into Age; Squad Planner tactic picker max-width 150 -> 210.
- A1214-S26: Competitions card Objective/Status lines (CompetitionBoardExpectationsLine/ProgressLine) get a dark band (.olr-cmp-line) and bright labels, readable on KNVB's light-grey competition colour.
- A1214-S23 part 2 (dumps B28-s23-*): Mentoring action button sides 7.9 -> 6 (text was 0.05 px over); youth candidate advice (#AdviceSwitch #text, fixed 2-line rows) 12 px. 'Copy Current Season plan to...' is FM's literal label (text 208.7 = its basis), not a cut.
- A5 (Nathan 15:02 empty space, v1.0): F1 news footer labels max 112 -> 220; F4 top-fixtures cards 228 -> 215 (10 fit the strip); F5/F7 Fixture Schedule list 11 -> 13, card 8 -> 6; F6 match prediction bars max 60 so club names stay on one line.
- A1214-S29 Medical Centre Current Injuries: block 18x10 beside a column of risk 8x4, recently returned 8x4, injury + season summaries 4x2 (was 16x8 full width + 4x2 strip).
- A1214-S28 Recruitment Focus Overview view: Ability, Potential (scout opinion), Wage and Expiry columns added at natural widths; club 180 (columns had stretched 1.6x, ~190 px gap after Club).
- A1214-S30 Youth Setup overview: candidates table 12x7 with Facilities, Intake and Loans 4x3 under it; B team and U19 fixture lists 4x6 full height on the right.
- A1214-S27 ClubStaffTileRow rows padding 3 px (olr-stf-row): Recruitment Team list ends on 4 whole rows.
- A1214-S31 Stages rows 24 -> 30: removed after B32 (no effect in game; row height comes from code). S28 att 2: transfer value 160 (ranges), name 190, pos/role 180, club 170.
- A1214-S31 Stages Reviewer plan (rework.uss): league-table wrappers grow under .stages-card, #View min-height 100%, rows grow max 44 (18 teams ~38 px rows fill the panel).
- A5 polish: Club History (ClubHistoryCardGridComposition) block 8x10, Manager History 4x4, right column fills the 10-row grid; Dynamics cards 5/5/10 (Club Atmosphere wide); profile header status chip + Actions centred (profile.uss).
- Nathan 18:02 Stages league page: CompetitionLeagueTableViewSettings adds home and away W/D/L/F/A (from the combined view), stat columns 44 px, team 260 grow; CompetitionStagesCardStagesGridComposition-Large table 14 + right column 6 (Fixtures 4, Results 3, Season Preview 3 rows).
- E9 Dynamics att 2: card min widths lowered to the 5/5/10 plan (Cohesion's min 8 had kept it 8 wide). S27: PreviousMeetingsTile_8x4 rows 52 -> 48 (5 whole), PlayerFormTile_8x4 tables rows 33.5 with flag (4 whole).
- Nathan 18:18 Next Match Preview 'cluttered': prediction rows one width (316), rows tagged olr-mp-row, Draw label tagged olr-mp-team (140) so the three bars and percentages line up.
- Nathan 18:18 league table 'a long way off' (B43 FAIL 1): Stages table 8 of 20 columns (its columns need ~700 px; Team had stretched to ~1,400), right 12 = FM's own stage tiles at native sizes: Fixtures/Results/TeamStats 4x6, PlayerStats 4x4, SeasonPreview 4x2 + AboutRules 4x2, News 4x4. B42 home/away view columns removed (FM keeps opened views; they never showed).
- Nathan 18:18 Next Match Preview header (dumps s45-mp-head/-name): stadium and capacity on one line (#StadiumExists row; capacity sat 8 px indented under it); header club names 127 px at 12px (120/14px and 127/13px still wrapped 'Roda JC Kerkrade').
- A5 E9 Dynamics: Reviewer revert (reviews/A5-E9-dynamics.md): dynamics_cards_layout removed, FM's 4/8/8 back (FM grows tiles from m_minSize; the blank is vertical, set by Club Atmosphere's 6 bullets). Row-layout restyle of the short cards = post-v1.0 option B.
- A5 S31 page Reviewer (tpk13m ac8f4f5): Stages across 26 columns (square cells): table 10, Fixtures over Results 8x5 (6x6 template), Player/Team Stats 4x6, Season Preview + News 4x4.
- A5 S31 page Reviewer rev 2 (tpk13m d636d4d): FM picks a tile's template from the SLOT size, so every slot is now a template size: Fixtures + Results 6x6 side by side, News 8x4 + Ins and Outs 4x4 under, Player Stats 4x8 over About Rules 4x2 (Season Preview, Team Stats dropped).
- A5 S31 page Reviewer rev 3 (tpk13m 3eccb2a): Stages 6x6 fixtures rows use CompetitionSiteFixturesTile_Row (no position cells: club cells +32 px, 'Roda JC Kerkrade' whole); Ins and Outs 8x4, News 4x4.
- A5 E9 option B (REMOVED in B49: FM crashed opening Squad > Dynamics): Dynamics top band = Managerial Support 10x2 over Team Cohesion 10x2 (grow to 17 cols, 3+2 rows), Club Atmosphere 10x4 capped at 10; short cards laid out as rows (olr-dyn-short: header 440 left, bullets right). Stages wrapper grow list (7 selectors) -> olr-st-grow tag (1).
- A5 F6 Reviewer: prediction names (#MatchPrediction .olr-mp-team) fixed 140 px on one line ("Roda JC Kerkrade" is ~124 px).
- A1214-S29 Medical: Risk Assessment view SquadInjuryRiskLevelSeverityTable name 240 / reason 290 / level 70; SquadRecentlyReturnedTile_8x4 rows 32 -> 28.5 (6 whole rows).
- A5 BUG1 Set Pieces: .olr-sp-group loses flex-grow/basis 0 (it collapsed the In/Out The Box lists to 0 height); .olr-sp-pitch align-items stretch (pitch content was centred at 278 px and clipped).
- A5 BUG2 Club Vision tactics feedback: att 1 (FixedElementSize 40) had no effect (flag off, list still dynamic); att 2 bullet text max-width 360 + wrap so it measures two lines (rework.uss); att 3 (Reviewer) the 10 board bullet lists become fixed rows 38 (DynamicElements 0, FixedElementSize 38, both UXML attribute flags on), supporters list left dynamic.
- A1214-S17 (dumps B23-s17-*): MatchMomentumTile_4x6_4x8 chart inline height 223 removed -> 160 (olr-mm-graph); #text_summaryextended (match analysis tiles only) 12 px; MatchPreviewTileForm capped to its half (olr-pf-form), gaps 16 -> 6, form cell 36, .olr-mp-right padding-left 18 -> 8; NewsItemFooter tagged like the category footer (dividers 4).
- A1214-S17 not done: tunnel answers + Breaking News lead summary sit in fixed-height FM rows/tiles (no wrap room).
- A1214-S17 item 5 = Reviewer diff (reviews/A1214-S17-bn-table.diff): PostMatchNewsBlock_League StreamedTable FixedElementSize 20/24 -> 34, so the table fills its panel (20 clubs fit).

## Plugin (`plugin/`, Data)

| Version | Change |
|---|---|
| 0.7.29 | Layout dumps on request for any role (`Dump.cs`, how-to in `plugin/DUMPS.md`). Match report bars: away halves take the away club's secondary colour, or slate, when the two primaries clash (`Kits.cs`, ask A1214-S01). Hover card data strip lines up with the tiles' outer edges and sits one tile gutter below them (ask A1214-L03). Log trimmed: automatic menu and hover-card dumps retired (dumps are on request now), pizza and census lines capped; last session's log was 105 KB against a 50 KB budget |
| Form card dates really short: FM looks texts up by the translation id, not the string, so 96320ff's `short_no_year` string changed nothing. The card now uses FM's own `[%date#1-shortest_no_year]` with its id 43440 ("21/8"); `_date_format` writes the id too | `patches.py` (`form_card`, `_date_format`; global bundle) | A1214-L04 |
| News Home and the other news site headers (Club, For You, Around The World, Nation, Transfers Hub): slate gradient instead of the club-colour wash | `patches.py` (`report_headers_slate` list; gameworld bundle) | A1214-L05 |
| Nav and gear dropdowns: hovering a row lights its tile (action blue with an accent outline); the row behind stays the panel colour | `styles/chrome.uss` | A1214-L06 |
| Ownership: `.tactics-pitch-block` rule dropped (Screens'); Tactics header flat slate (`--start/--end-colour`, background) and the HT/FT `#Card-frame` near-opaque fill taken over from Screens | `styles/sweep.uss`, `styles/chrome.uss` | A1214-G01 |
| 0.7.30 | Visuals picker (A1214-D01): starts after FM's own filter row instead of over it; FM's switches get room to build (the copy had no height, so every category read 0/0), with a second try in place and invisible, and a dump if still empty; FM's Choose Visuals button made invisible every step (FM's own rule had shown it again), never hidden while the picker is empty. Compare against every league (A1214-D02): reads leagues from every playable nation (game.PlayableNations) and the world continent, and logs what each list answered. Pizza labels on FM's spider cards (A1214-D03): names wrap inside the label box, numbers keep a 4 px gap. Loans (A1214-D04): flag badges fit their text inside the loan check box; season figures keep their gaps and wrap. Expanded tile summary 540 wide with whole measure names (A1214-D05) |
| Competition headers slate: the competition overview page (`CompetitionSiteHeader`, `CompetitionNewsHeader`, global bundle, new patch `menus.competition_headers_slate`) and the competition news site / season preview headers (`report_headers_slate` list) lose the competition-colour wash; logos stay | `menus.py`, `patches.py` | A1214-L07 |
| Hover card: Season Stats' scrollbar is FM's SIScrollView scroller, which sets display inline from code; hidden in the card by opacity and zero width, thumb (`.siscrollview--dragger`) transparent (Reviewer plan, attempt 3) | `styles/cards.uss` | A1214-L01 |
| 0.7.31 | Pizza labels on FM's spider cards (A1214-D03, 2nd): names stay on one line at full width (the skin's 55-130 px cap lifted on those labels only), so number and name sit side by side; first label dumped to outlier-probe\dumps\spider-label.txt. Expanded tile (A1214-D06): rank column shows league ranks only (a dash where FM gives none); scatter names never cover another dot. Loans check: division name wraps instead of being cut |
| 0.7.32 | Visuals picker (A1214-D01, Reviewer's fix): each visual's name read from its row (FM's switch has no label of its own), so categories show real counts and FM's button is replaced; Team's Scoring and Possession visuals no longer dropped; a switch FM's click doesn't flip is set directly |
| 0.7.33 | Compare against every league (A1214-D02, Reviewer's plan): lists read by absolute path and from re-wrapped values (a value FM hands to a one-shot read can't be read from), other continents from game.HallOfFameContinents, each ranked league's lower tiers; league reputation = mean of its top 6 teams' reputation (division scope % as fallback); leagues without minutes dropped; 40 heaviest leagues + home kept; each player's bindings freed when his row is complete |
| 0.7.34 | Pizza labels on FM's spider cards (A1214-D03, Reviewer's fix): a label too wide for the room between its anchor and the chart edge stacks its number over its name, and a name still too wide is set smaller (11 px minimum); never cut, never past the tile |
| 0.7.35 | Compare against every league (A1214-D02, after the parked 3rd attempt): the read waits up to 90 s for FM's league lists instead of 6 s, logs its start, every answer and any late one (0.7.28-0.7.34 gave up after 6 s and dropped later answers silently). Pizza label self-check: only horizontal spill is logged |
| 0.7.36 | Data Hub picker (A1214-D07): opening the Data Hub straight onto Player Analytics now builds the picker; the page's analytics grid is found by its PlayerAnalytics/TeamAnalysis name instead of taking the first grid on the page, and a page without one is looked at again every 4 s. Compare against every league (A1214-D02, low priority after 4 fails): reads the player pool the way the Player Database / scouting search does (manager's HumanPersonSearch.PersonList), groups players by their club's league and weights by club reputation; falls back to the home league if the pool has under 2000 players |
| 0.7.37 | Data Hub picker (A1214-D07, attempt 2): the Data Hub was only recognised once a spider chart drew, so opening it straight onto Player Analytics (scatters only) started nothing: no section bar, no picker, no tile expansion. Scatter charts now find the Data Hub too |
| 0.7.38 | Match report kit clash (A1214-D08): the rule read the kit setter's own background, which stays clear (FM colours the bar child), so it quietly stopped every time; it now reads and recolours the coloured element and logs once per tile why it did not run. Profile Performance Data (A1214-D09): a template with 6 or fewer measures (GK) is one table across the width with taller rows and a percentile bar per row, instead of two half-empty columns. Skin datahub-look.uss: verdict chips grow to two lines instead of cutting ("Performing much bett...") |
| 0.7.39 | Kit clash (A1214-D08, attempt 2): the rule now starts from FM's #MatchReport block (no element named OlrKits was ever met in game), names the remappers it finds and dumps the block once (d08-matchreport). Verdict chip (A1214-D09 part 2, attempt 2): chip labels starting "Performing" are wrapped inline and the chip grows to fit; the first one is dumped (d09-chip) |
| 0.7.40 | Verdict chip (A1214-D09 part 2, attempt 3, from dump d09-chip): the wrapped label is given its laid-out width so it measures two lines, and the chip and its wrappers lose their fixed 25 px basis so the chip grows. Dump requests: the file is re-read by content (a request written a minute after another was missed), and text: selectors match link/rich-text names with tags stripped, case ignored, or text containing the words |
| 0.7.41 | Verdict chip (A1214-D09 part 2, attempt 4, Reviewer plan): the chip stays one line; where FM's "Performing much better than average" does not fit, it reads "Much better than average" (wide chips keep FM's text). The attempt 1-3 wrap/grow styles (plugin inline + datahub-look.uss #HasPerformanceValue rules) are removed |
| 0.7.42 | Verdict chip (A1214-D09 part 2, attempt 5): "Much better than average" measured 156 px in a 146 px chip, so the chip now steps down a ladder (FM's words without "Performing", then "Well above average" / "Above average" / "Below average" / "Average", then the "avg" forms) and uses the first that measures within the room |
| 0.7.43 | Finances projection (A1214-S14, routed from Screens): Club > Finances "Projections" shows a loss ("(£30.35M)") in Outlier's loss orange #E07B39; a positive figure keeps its colour |
| 0.7.44 | Continue/Processing card (A1214-L16, timing for Look): "proctime:" log lines per tile (exists / laid out / shows content, ms from first sight), card layout, close, and whether FM reuses the card between Continues. The card is no longer faded in by the plugin (shown at once) |
| 0.7.45 | Fade-in throughout (A1214-L17, Nathan 14:20): every FM floating element (tooltips, dropdown lists, cascading and context menus, small hover cards; FM shows them all through SI.UI.FloatingElement) eases in over 0.11 s on the hover card's curve, opacity only, from the first frame. Never on: re-shows within 0.3 s (moving across rows), one already showing, anything under 40 px, Processing/loading/match views, frames already over 50 ms, or anything with its own opacity; the player hover card keeps its own fade |
| 0.7.46 | v1.0 audit A5 (Data items): Key Findings Summary card fills the space under Defending with the team's three strongest and three weakest measures by score (A1214-D10). Youth Setup B Team "Average Age 0 years old" (FM's team.AverageAge is 0 there) shows the average of the team's players' ages (A1214-D11). A league position glued to a name ("Eredivisie(2nd)") gets its space (A1214-D12) |
| 0.7.47 | B Team average age (A1214-D11, attempt 2): the tile's team is read from its BindingRemapper (where FM keeps it), so the age is computed. League position (A1214-D12, attempt 2, from dump B31-d12-pos): "(2nd)" is its own text after the league link, so it gets a 5 px left margin |
| 0.7.48 | Individual Training (A5 E5 / S33): when the screen shows its empty "Select a player ..." pane (nothing selected), the first player is selected, once per pane; a user's own selection is never changed |
| 0.7.49 | Competition colour on fixture lists (A1214-D14, F3/S25): in tables with a Competition column built by FM in code (Portal Overview Fixture Schedule tile, Portal > Fixture Schedule), each competition cell gets a 3 px bar in that competition's own colour |
| 0.7.50 | Competition colour bars (A1214-D14 attempt 2): each row registers its competition's full name, short name ("ED", "UCL") and stage ("UEFA Champions League League Phase"), and cells also match on a known name's start, so European competitions, cups and the Portal tile's short names get their bars; the cell check runs every 0.3 s |
| 0.7.51 | Competition colour bars (A1214-D14 attempt 3): a competition cell whose name has no colour yet asks its own binding (the competition it links to) for the colour, so cup, European and short-name cells are covered without matching rows to cells. Lighter: only competition cells are checked, a cell is re-read only when its text changes, every 0.4 s |
| 0.7.52 | Attribute pizza numbers (Nathan 17:58 "Colours are wrong"): on the player profile attribute pizza each number now takes its wedge's colour on Outlier's attribute scale (16-19 #F2D878, 14-15 #4ED67E, 12-13 #7AEECA, 10-11 #3CC4F5 ...), the same as the attribute table; before, only Data Hub pizzas were recoloured and attribute numbers kept FM's grade colours. Label placement unchanged |
| 0.7.53 | Percentiles league-specific for v1.0 (Nathan 18:02): the all-league comparison (World.cs, D02) is switched off, so it never reads other leagues or changes scope; captions keep the home league name. Wider scope later |
| 0.7.54 | Pizza labels (Nathan 18:18): numbers coloured in the same call where FM creates/refills its labels (Harmony postfix CreateOrUpdateChartPointAndLabelVisualElements) plus a per-frame colour check, so FM grade colours never show on first load or player switch; Data Hub labels no longer re-stack on hover (FM name-tooltip holder left out of the width, stack/row choice kept across FM re-layouts, back to one row only with 10 px spare) |
| 0.7.55 | Competition bars (Nathan 19:31): FM PrimaryColor is #F8F8F8 for Eredivisie/UCL/Super Cup, so Primary/Secondary/Tertiary are read and the first that shows as a colour on dark rows is used (dark ones lifted); log lists all three. Hover card (Nathan 19:30 jump after fade): stays hidden until the data strip is aligned to the tiles (alignment changed the card height after showing); any move in the 1.5 s after showing is logged as "hover: JUMP" |
| 0.7.56 | Stutter (Nathan 19:34): no disk access on the game thread (log lines, dump files, perf.tsv written by a background writer; dump-requests.txt read on a background timer); pizza colour check every frame only for 1.5 s after FM refills labels; every part of the update timed: "perf: Outlier frame N ms: parts" when Outlier passes 4 ms, "perf: hitch N ms; Outlier previous frame ...; .NET GC ..., game GC ..." on any frame over 80 ms |
| 0.7.57 | Data Hub analytics scatters as Outlier plots (Nathan 19:30 "replace the graphs in team and player analytics with outlier projections"): every FM scatter under the Data Hub switch (not Key Findings, not FM cards) is drawn by Outlier inside the chart (same plot as Key Findings: dots, dashed averages, ours pink and named, hover tip per dot with both values and percentile among the dots; axis names from the tile). FM chart hidden, clicks still open the tile. Bar and pitch tiles unchanged. Log "projection:" |
| 0.7.58 | Team heat map probe (Nathan 19:38 whole-team heat maps): logs the first 4 times any FM heat map gets data ("heatprobe:": binding path, grid cells, the raw grid array header and values, binding contexts, ancestors) and dumps the first one. No drawing |
| 0.7.59 | Nathan 19:56 list. Efficiency (B54 spikes sections 29.9, expand 44, census 17.6, charttint 8.1, navgeo 7.2 ms): NavGeo diagnostic retired; Sections/Census/Expand re-scan only when the panel hierarchy changed (Unity hierarchyVersion) or after 3/8/10 s; Census walk time-capped 0.8 ms/frame, type check instead of reflection, slow checks logged; FM cards without a chart dropped after 1.5 s (were polled 15 s at 20 Hz) and the whole-screen tile search runs 3 times per card, not every 50 ms; Expand header cached; CompColour repaints only on panel changes; pizza label fitting round-robin (3 charts per pass). Data Hub pizzas drawn by Outlier (Projection: own labels placed by PizzaLabels, band-coloured values, hover tip per slice; FM chart hidden; tiles too small keep FM labels). Profile/compare/hover pizza labels placed by PizzaLabels (no overlaps, off the pizza, inside the canvas; checked offline). L22 Continue card eases in 0.12 s and tile content fades in 0.15 s when it arrives (1.2 s safety). L23 match loading box: FM PanelAnimator hide no longer scales it; it fades over 0.25 s, picking off (log "mload:") |
| 0.7.60 | Match layout guard (Nathan 14 Dec 20:26 "Yes"): at every FM start, before any grid is built, the saved copies of the match layouts Outlier replaces (MatchExperienceHuman[-NoLeague], HalfTime/FullTimeTeamReportHuman, PastMatchTeamReport[Human], any breakpoint) are MOVED from CustomGridCompositions into a new skins\outlier-backup\CustomGridCompositions-<date-time> folder with a note; nothing deleted or overwritten, other saved layouts left alone, each move logged with size and sha256 ("guard:"). Log-only hooks name FM's own saved-layouts folder when its GridLayoutManager starts and every custom layout FM saves. Tested offline on the real saved files (28 checks). HeatProbe no longer runs (team heat maps after v1.0, Nathan 20:26) |
| 0.7.61 | Nathan 20:59 on B58. Data Hub pizzas ("better but cluttered; don't show the attribute number outside the graph"): FM's own labels set their own visibility, so they showed through; every FM child of an Outlier-drawn chart is now taken out of the layout (display none, given back if Outlier stops drawing it, re-done when FM rebuilds its labels). Outlier's labels are the measure names only, 12 px (values stay in the hover tip), and the pizza takes the largest radius at which every name sits inside the chart (4 px in at the sides, 6 at top and bottom), at its anchored gap from the ring and 2 px clear of the others; a two-word side name goes on two lines (two labels) where that makes the pizza 1.5 px or more bigger (PizzaLabels.FitNames; checked offline on 11 real tile sizes x 7 name sets, all fit, none pushed towards the ring by more than 0.9 px). Profile Performance Data ("Poss. won and Pressures so close to the bottom"): the strip was 200 px in a box leaving ~177, so the bottom labels sat on the border; it is now measured once laid out and rebuilt at the box's height (shown only once it fits; below 176 the pizza's canvas keeps the hover card's 300 width); offline: bottom labels 20 px above the border, top labels 15 below the header (were 0.6 and 18). Match loading box ("Nope" on 0.7.60's 250 ms fade): it shrank because FM switches the panel to the match UI scale under it (2258 -> 3237 units wide) while Look's backdrop and the card are fixed sizes; the box is now held at its size (scale old/new, applied in Unity's panel scale update), FM's hide is always animated, 450 ms, opacity only, and paced by frames (each step of FM's animator 33 ms at most, so load hitches cannot skip it); "mload:" trace (box size and scale changes, one line of per-frame fade samples) and dumps mload-box / mload-hide. Log budget (the B58 session log was 47.7 KB of 50): each mload line kind has its own cap (the loading-screen open/close lines can no longer use up the match load's lines, as 0.7.60's play lines did); the match-box check is made afresh on every show and hide (FM may reuse a panel); pizza "too small" lines capped apart from "drawn"; tableheads "other table" 12 kinds (was 40); ltdiag 2 blocks (was 8) |
| 0.7.62 | B59 (Nathan 22:28 "Individual player graphs have broken"; 22:32 "It's the in-game performance. It's still jittery"). League read: the read ended 0.5 s in when FM had not yet answered the team list (FM busy on a heavy screen), published an empty read ("0 peers", "No score", every PCT "-") and waited 30 minutes. It now waits up to 20 s for the teams (then reads the players that came), drops answers to an older read, never publishes a read with fewer than 20 placed players (keeps the last good one; retries after 1, 2, 4 ... min), re-reads in 5 min after a partial read, and a match pause no longer counts against it; offline harness (fake FM with timed answers): the old code reproduces B59's "read 0 players (0/0 answers)", the new code reads 450 in all 7 timing cases (fast, list 0.8 s, busy, list never on read 1, late list, 2 teams silent, 2 min match pause). Match mode (MatchMode.cs): FM's MatchPlaybackController Start turns it on, OnDestroy/ExitMatchScene/LeaveMatch/Shutdown or a twice-a-second check turn it off; while on, Probe runs only hover, census (Key Statistics tables only, 0.25 ms a frame, every 10 s), tableheads, mload, fade, ltdiag, dump and binding release; "perf: match minute" lines and a whole-match summary; in-match hitch/spike lines on their own caps. Game world: projections redo a chart only when its data or size changed (FM refills labels often; B59 had 116 rebuilds), one chart a frame; tableheads remembers tables that are not Key Statistics (headers read again on a view or column change, after 20 s, or while unset). Log budget (B59 66 KB): census 12 screen lines of 360 chars and 6 slow lines, charts 1 pizza block, projection 4/4/2 lines, hover 24, proctime 24, compcolour 12, tableheads columns 6, ltdiag 1 block, perf game 20 hitch + 15 spike |
| 0.7.63 | B60 (Nathan 23:01 "Hovering over a player profile needs to load it quicker"; 23:03 "Smoothen continue transitioning properly too"; 23:05 "The team and player graphs still display the old fm graphs to begin with, then load the outlier ones. it's a weird flash"; Gate 23:07 tableheads frames). Hover card: B59/B60 held every new card invisible for 0.6 s (the strip waited for 4 of FM's tiles to be accepted, 7 of 10 only after a 0.6 s wait for the skin's styles), then lined the strip up one frame after showing (the 2 px JUMP 924 -> 922). Now the alignment (the same on every card) is measured once from the tiles' geometry and kept by card size; every later strip is created lined up; the card shows as soon as FM has placed it (one still frame, 60 ms at most) and fades in as before; a card never changes size once shown; the data strip is built in steps of at most 2.5 ms a frame out of sight under the placeholder line and faded in whole when done; one "hover: card #N: shown X ms after FM's show ..." line per card (12, then every 25th). Analytics graphs: FM's scatter or pizza in the Data Hub analytics is hidden from the first moment Outlier hears of it (FM binding the scatter, its data, its pizza labels, or at the latest FM's first draw, which is then skipped once) until Outlier's is drawn, then Outlier's fades in over 0.15 s; FM keeps drawing underneath out of sight (data and label updates as before); no data within 3 s gives FM's back (hidden again when data comes), too small keeps FM's; charts found elsewhere are given back the next frame, nothing is hidden in a match (and held ones are given back when a match starts); one "projection: N graphs drawn by Outlier ..." line per screen with how each was hidden and the frames an analytics graph showed FM's drawing before Outlier's (from what is on screen; should be 0). Continue card (A1214-L22 attempt 2, Look's spec): fades in 0 -> 1 over 0.18 s by the clock; tile content waits for half the card's fade, then 0.2 -> 1 over 0.15 s; when FM hides the card through its panel animator (the card itself or a panel within 2 levels of it) the hide is animated over at least 150 ms, opacity only, steps of at most 33 ms until 0.5 s; one "procfade:" line per Continue (in, tiles, out path, longest frame) and "procfade: FM plays ..." lines; FM's kept-hidden second ProcessingCard is named as not a Continue. Match tables (tableheads 5.1 ms then ~1.1 ms x 7): a table is set up a few columns a frame (0.6 ms at most), then only checked every 0.5 s (width, Outlier's titles). Smaller costs: competition colour cells found by a walk only when the table's elements change (at most once a second), text checks only on those cells; match report tile listing (19.5 ms census frame) removed; Key Findings built in steps (3.5 ms a frame first build, 2.5 rebuild) out of sight and faded in or swapped in whole; FM's opened tile card recognised from the click that opened it (no whole-screen searches; Data Hub fallback until a click is seen); formations figure probe (108 ms, found 0 figures) and automatic dumps (picker stash 55 ms, d08, spider, chip, heatmap) removed. perf.tsv: Outlier's own ms per frame (avg, p95, max, frames over 2 and 4 ms) and its top parts |
| Second bar's context tint 22% -> 10%: under Roda's yellow it read as an olive band across the whole bar; the cue stays, as an accent | `styles/chrome.uss` | A1214-L08 |
| Club-colour headers toned, not removed (Nathan 13 Dec 21:09: keep club accents, just not overwhelming): the hover card banner, player portal header and contract talks' club header keep FM's club gradient under a 60% slate veil (new GLOBAL patch `menus.club_headers_toned`, `.olr-hdr-tone` in chrome.uss) | `menus.py`, `styles/chrome.uss` | A1214-L09 |
| Sub-section nav tiles 8px padding, 1px margins (was 10/2): Recruitment's 8 tabs pushed the bookmark strip 36 USS px past the bar's edge; the gaps now match the bookmarks' | `styles/chrome.uss` | A1214-L10 |
| Sub-section nav labels 13px (was FM's 14px body-md): Training's 7 long tabs still pushed the bookmarks ~36 USS past the edge; saves ~60 USS there | `styles/chrome.uss` | A1214-L11 |
| Main menu Video Guides card: its heading is now the same title band as the other menu tiles (22px thematic font, accent, faint band and divider, 12px inset) instead of a 20px spaced bold label | `styles/menus.uss` (header comment shortened) | A1214-L12 |
| Pre-match Team Selection header: the club band at 40% over the dark bar (same mix as the L09 veil), so the light subtitle reads; club colour kept as a muted accent | `styles/chrome.uss` | A1214-L13 |
| Inbox story headers (NewsStoryHeaderDynamicBackground: club, competition, nation): FM's overlay-black-60 has no style, so the band showed at full strength; slate veil added under the content, colour kept muted | `menus.py` (story_headers_toned), `styles/chrome.uss` | A1214-L13 |
| Load Game dialog: list frame at least 496px (was 470.5) and the details pane may shrink, so whole save names fit beside the 130px Last saved column | `styles/menus.uss` | A1214-S-L12b |
| FM's purple accent badges (Job Centre 'Available' job-security pills, Set Piece wizard 'In Progress' badges, purple percentage labels) recoloured to Outlier action slate with steel-blue text | `styles/sweep.uss` | A1214-L14 |
| Competition headers keep FM's competition colour again (Nathan 14 Dec 08:20): `menus.competition_headers_slate` removed, competition news site + season preview headers out of `SLATE_HEADERS`, inbox story header veil only on club/nation colours | `menus.py`, `patches.py` | A1214-L15 |
| Processing card: 8-tile layout kept (Nathan 08:37 likes it); the 5-tile cut (e2e6f00) was undone. Speed handled by timing each tile first (Data) | `menus.py` | A1214-L16 |
| Club > Staff > Overview: Staff Transfer Activity 2x2 tile title whole and clear of its chevron (that tile's title 12px; 131 px at 14px was cut, then touched the chevron) | `styles/chrome.uss` | A1214-L18 |
| Header back/forward buttons 40px tall (FM 48) so they end clear of the club-colour stripe under the header | `styles/chrome.uss` | A1214-L19 |
