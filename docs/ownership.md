# Ownership map

Every file, patch and UI element has exactly **one** owner. Only the owner changes it. Anyone else who needs a change
files an ask to the owner (see `workflow.md`, Intake). Gate keeps this map; the coordinator settles disputes.

Why: on 13 Dec 2026 the player hover card was boxed by both the skin (`cards.uss`) and the plugin (`#olr-plate`). Each
side's fix undid or hid the other's, and the box failed six times before one owner was named.

## Roles

| Role | In one line | Branch (filled in at launch) |
|---|---|---|
| **Gate** | Integrates, builds, checks, deploys, tests in game, judges, audits, merges to `main`. Writes no UI. | `claude/project-thread-…` (integration branch) |
| **Look** | The frame around every screen: colours, chrome, navigation, backdrop, dropdowns, the player hover card, menus, loading and processing screens. | `claude/project-thread-…` |
| **Screens** | The content of each game screen: layouts, tables, tiles, the player profile, match day. | `claude/project-thread-…` |
| **Data** | The BepInEx plugin and every Outlier data view, chart and data colour it draws. | `claude/project-thread-…` |

The coordinator (the project chat) is not a branch owner: it owns intake of the owner's messages, starting Reviewers and
batch reports to the owner. A Reviewer (on call, `roles/reviewer.md`) owns nothing: it diagnoses an ask that failed twice.

## Files

| Path | Owner |
|---|---|
| `engine.py`, `installer.py`, `requirements.txt`, `tests/`, `.github/` | Gate |
| `perf_budget.py`, `docs/performance.md` (from PR 2) | Gate |
| `tools_specificity.py`, `tools_backdrop.py`, `tools_pizza_uss.py` | Gate runs them; the owner of the output file edits their inputs |
| `docs/workflow.md`, `docs/ownership.md`, `docs/verification.md`, `docs/deploys.md`, `docs/roles/` | Gate (coordinator approves changes to roles) |
| `docs/CHANGES.md` | Each owner edits its own section; Gate checks every handed-off change has a line |
| `docs/identity.md` | Look (changes to the palette need the owner) |
| `skin/outlier/main.uss`, `skin.json` | Look (import order) |
| `styles/theme.uss`, `fm-tokens.uss`, `chrome.uss`, `cards.uss`, `sweep.uss`, `character.uss`, `menus.uss` | Look |
| `skin/outlier/assets/` (backdrop, art, grid, veil PNGs) | Look |
| `styles/screens.uss`, `rework.uss`, `profile.uss`, `ultrawide.uss`, `matchday.uss` | Screens |
| `styles/datahub-look.uss`, `datahub-graphs.uss` | Data |
| `menus.py` | Look |
| `popup.py` (the player pop-up) | Look |
| `hands.py` (no hand cursor over headings that can't be clicked) | Look |
| `plugin/Outlier/Hand.cs`, `HandRule.cs` (the hand over everything clickable) | Look |
| `bubbles.py` (rating and injury risk bubbles in one size) | Look |
| `loading.py` (the passing move and Outlier's look on FM's loading screens) | Look |
| `rework.py`, `matchday.py`, `ultrawide_port.py` | Screens |
| `plugin/` (all of it), plugin releases in project files | Data |
| `patches.py` | Shared file, owned **per patch** (next table). Gate owns the module header and helpers. |

## `patches.py`, per patch

| Owner | Patches |
|---|---|
| Look | `all_bookmarks`, `nav_tiles`, `attribute_bands`, `attribute_colours`, `tactics_header_slate`, `report_headers_toned`, `frame_backdrop_gameworld`, `frame_backdrop_global`, `plain_backdrop_gameworld`, `plain_backdrop_global`, `hover_card_tag`, `player_card_layouts`, `player_card_bindings`, `form_card`, `form_tiles_cards` |
| Data | `datahub_verdicts`, `datahub_scatter_dots` |
| Screens | every other patch: `tile_rows_grow`, `player_search_bar_grow`, `club_site_transfer_halves`, `portal_fixture_time`, `tile_bottom_rows_spread`, `table_fixes`, `table_views_rebuilt`, `ultrawide_*`, `profile_*`, `portal_league_and_stats`, `fixtures_boxed`, `club_overview_cards` |

A new patch goes in the owner's own module (`menus.py` for Look, `rework.py` or `matchday.py` for Screens). Nobody adds
patches to `patches.py` any more. A module imported by `patches.py` must never `from patches import …` (it re-registers
every patch); copy helpers instead.

## UI areas

| Area | Owner | Notes |
|---|---|---|
| Colours, tokens, palette, attribute and position colours | Look | Palette changes need the owner |
| Header, nav tiles, bookmarks, tabs, dropdown and gear menus | Look | |
| Backdrop, `#Card-frame` wash, report headers | Look | Club colour as accent only |
| Player hover card (pop-up): layout, boxes, padding, borders | Look | The plugin inserts **nothing** visual in it, only its data panel under it (Data), in the tiles' own look |
| Tooltips' frame and fade | Look | Data's own tooltip content (`Tip.cs`) follows Look's tokens |
| Loading, main menu, processing card, photosensitivity warning | Look | |
| Portal, squad, club, staff, finances, loans, youth, competitions, fixtures, set pieces, Around The World screens | Screens | |
| Player profile layout (tiles, sizes, header facts) | Screens | The Performance Data view inside it is Data's |
| Match day: Team News, Team Talk, in-match, HT, FT, past match, meetings | Screens | |
| Table views (column sets, widths) | Screens | The owner's own saved views: never edit |
| Data Hub, Key Findings, pizzas, scatters, Expand views, picker | Data | |
| Every `#Olr*` slot's **contents** | Data | The slot's size, place and box belong to the owner who made it (below) |
| Plugin diagnostics (layout dumps, `navgeo`, `menudiag`, `ltdiag`) | Data | Anyone may ask for a dump through Gate |

## Slots: who makes the box, who fills it

| Slot | Box (size, place, border) | Contents |
|---|---|---|
| `#OlrFinIncomePie`, `#OlrFinExpPie` (finances) | Screens (`rework.py`/`rework.uss`) | Data (`Finance.cs`) |
| `.olr-stf-cmp` → `#olr-staff-chart` (staff) | Screens | Data (`Staff.cs`) |
| `#OlrFaIpChart`, `#OlrFaOopChart` (Formation Analysis) | Screens | Data (`Formations.cs`) |
| `#OlrLoanSummary`, `#OlrLoanChart` (loans) | Screens | Data (`Loans.cs`) |
| `#OlrKits` (fixture match report bars) | Screens | Data (`Kits.cs`, clash rule only) |
| `RecruitmentScreen`, `RecruitmentPlayerRecommendationsCard`, `RecruitmentTransferActivityTool` (Targets, Scouting, Transfers: the whole page inside `#Card-frame`) | FM's frame, untouched | Data (`RecruitPages.cs`, drawn by `ClubView.cs`) |
| Player profile Performance Data tile | Screens | Data (`ProfileFill.cs`, `PerfTable.cs`) |
| Data Hub strip above the tiles (picker) | Data | Data |

Rule for the plugin: it may fill a slot and style what it creates inside it. It never adds borders, plates, padding or
sizes to an FM element or to a slot it did not make. If it needs that, it files an ask to the slot's owner.

## Stylesheet allowance (150 KB budget)

Total measured 14 Dec 2026: 149.6 KB (budget 150 KB). Each owner keeps inside its allowance; to grow, trim first.

| Owner | Sheets | 14 Dec | Allowance |
|---|---|---|---|
| Look | theme, fm-tokens, chrome, cards, sweep, character, menus, main | 68.2 KB | 68.4 KB |
| Screens | screens, rework, profile, ultrawide, matchday | 68.3 KB | 68.4 KB |
| Data | datahub-look, datahub-graphs | 13.1 KB | 13.2 KB |
