# Recruitment overhaul: plan

**Goal:** the four recruitment pages as drawn, reached from the side list, read ahead, FM's own pages a click away.

**Architecture:** facts (`RecruitFacts`) -> rules (`RecruitRule`) -> boxes (one plan file a page, drawn with `Sheet`/`Bx`) ->
elements (`ClubView` in a `ClubStage`). `RecruitRead` fills the facts through `ClubAsk`; `RecruitPages` puts the pages up and
takes the clicks. Everything up to the boxes is free of Unity and tested.

**Tech stack:** C# (net6.0, BepInEx IL2CPP), xUnit; Python (UnityPy) for `navigation.py`.

**Spec:** docs/superpowers/specs/2026-12-22-recruitment-overhaul-design.md

## Global constraints

- No new USS. `Plugin.cs`'s version stays 0.10.22. `patches.py` is never imported by a patch module.
- Sizes from the drawing: 2061 x 889 beside the side list, margins 14/12, gap 12, strip 58; columns stretch, never shrink
  under their text. Below 1980 x 820: FM's page.
- Own code on background threads: none. FM is asked within `Idle`/`Calm`.

## Review focus

1. A club without a tactic, or FM not answering the planner: positions come from our own players' best positions.
2. No target at a position: the list says so and what would improve us; the right side has no empty player.
3. A target found by two sources, or already ours: one row, both named; ours never among the targets.
4. A contract that ended, or no end date: a bar of its own, not five full seasons.
5. Another save loaded, or a new job: nothing of the last club is shown.

## Tasks

- [ ] **1. Facts and rules** `RecruitFacts.cs`, `RecruitRule.cs`, tests `RecruitRuleTests.cs`: `Posn` (mask from FM's words,
  slot names, nearest slot), needs (order, reason), `Join` (one row a player over all sources), `Among`, `Worth` (DealRule
  lines), seasons (`Bars`), what to sort out, budgets after the deals, `PlanBook` (planned signings, one line each, kept in
  a file per career).
- [ ] **2. Shared drawing** `RecruitDraw.cs`: money strip, position pill, stars, chips, strips, pizza, buttons;
  `Bx.Act` (FM's action button), `Bx.Stars`, `Bx.Pick` (lit without making the tile again) in `ClubView`.
- [ ] **3. Targets** `TargetsPlan.cs`. **4. Scouting** `ScoutingPlan.cs`. **5. Squad Planner** `SeasonsPlan.cs`.
  **6. Deals** `DealsPlan.cs`. Each with `RecruitPagesTests.cs`: no box outside its parent, no two texts over each other, no
  text wider than its box, for a full, a sparse and an empty club, at 2061 x 889 and 2400 x 1000; pictures from
  `tools/club-preview`.
- [ ] **7. Reading** `RecruitRead.cs`: our squad, planner, finds, focuses, shortlist, scouts, deals, TransferRoom, window,
  budgets; one log line with counts and what FM did not answer.
- [ ] **8. Pages** `RecruitPages.cs`: hosts by panel name, stages, clicks, read again after an action; hooks in `Fade`,
  `Census`, `Probe`, `Settings`, `MatchLoadFade`, `ProcTime`.
- [ ] **9. Side list** `navigation.py` TRANSFERS, `Rail.cs` figures, `tests/test_navigation.py`.
- [ ] **10. Checks** build, all tests, `patches.py` on the originals compared object by object, budgets, layout with FM's
  engine, docs/CHANGES.md, docs/ownership.md, hand-over.
