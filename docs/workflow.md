# How Outlier is maintained

A standing set of threads keeps Outlier (skin, layout patches and plugin) improving **without the owner's input**. They
find their own work, build it, deploy it, test it in game on test saves, judge it and merge it. The owner hears about
results; the owner is asked only about things that can't be undone or that touch the owner's career.

This page is the rulebook. Who owns what is in [`ownership.md`](ownership.md). Each role's paste-in brief is in
[`roles/`](roles/).

Status: **ready, not running.** The coordinator launches it (section 13).

## 1. The roles

Four standing threads, one on-call reviewer, and the coordinator.

| Role | Owns | Never does |
|---|---|---|
| **Coordinator** (project chat) | Intake of anything the owner sends, the batch list, starting the reviewer, batch reports to the owner | Edits files, deploys |
| **Gate** | Integration branch, checks, builds, deploys, **in-game testing with computer control**, verdicts, audits, merges to `main`, the ledger, the ownership map | Writes UI rules, fixes another owner's bug |
| **Look** | The frame around every screen: tokens, chrome, nav, backdrop, dropdowns, hover card, menus/loading/processing | Touches screen content or the plugin |
| **Screens** | The content of each game screen, including the profile and match day, and the boxes for Data's slots | Draws data views |
| **Data** | The plugin, every data view and chart, data colours, layout dumps | Boxes, pads or sizes FM elements or other owners' slots |
| **Reviewer** (on call) | A fresh read of an ask that failed twice: diagnosis and a fix plan | Edits files; it is started new for each case so it isn't anchored on earlier attempts |

Gate is separate from the authors: on 13 Dec the thread that wrote fixes also judged them, and three times reported
success from its own logs while screenshots showed the fault. Gate did not write the change, so it judges only the
evidence.

If Screens' queue stays above about ten open asks for a day, the coordinator may split match day off into a fifth
thread, using the Screens brief scoped to `matchday.py` and `matchday.uss`.

## 2. Binding rules (every role)

1. **Never save over the owner's career.** In-game testing uses only the test saves (`Outlier TEST - do not use`,
   `Outlier TEST - pre-match Groningen`), loaded **by name** through Load Game. New saves only under clearly different
   names (`Outlier TEST - …`, Save As before Continue). On quit, answer **No** to saving.
2. **No CTRL 27 code.** The owner's own code only.
3. **Back up originals** before replacing any game file, with hashes (`outlier-backup/originals`, `state.json`).
4. **Deploy only with FM closed**, by file copy, with read-back verification (section 5).
5. **No computer control while the owner is at the PC** (section 6). Only Gate drives, only on the FM screen; the owner's other
   monitor stays untouched.
6. **One FM restart per batch.**
7. **Measure from screenshots before any layout change.** At 3440 × 1440 one USS px ≈ 1.525 screen px.
8. **Stay inside the budgets** in `performance.md` (150 KB of stylesheets). Budgets are not raised; trim instead.
9. **One owner per UI element** (`ownership.md`).
10. **Design rules:** padding inside every border (text and icons never touch an outline); sub-items inside a larger
    tile are boxed; no truncated names where there is room; club colours as accents only; no competition colouring;
    one Outlier backdrop everywhere; work within `identity.md` (no new palette).
11. **Verify before claiming.** "Deployed" is not "fixed". A log never overrides a screenshot. The owner: "Stop making
    mistakes."
12. Don't change the owner's game preferences, the owner's saved table views (`*ViewCollection`) or the owner's `CustomGridCompositions`. No
    In-Game Editor. In game, avoid clicks that change settings; screenshot before every confirm click.

## 3. Where work comes from

The backlog is the folder `Fm Skin/workflow/asks/`, one file per owner-sized change (template in section 10), each
with **one owner** from `ownership.md`. Sources, in priority order:

1. **`fail`**: an ask Gate judged FAIL in game.
2. **`nathan`**: anything the owner says or posts. The coordinator writes the ask file with the owner's exact words and the
   screenshot path. The owner is not expected to send anything; when the owner does, it goes first.
3. **`audit`**: Gate's design-rule audit of every screen in the tour after each batch (section 7). Each finding is an
   ask to the owner, with the screenshot, the measurement and the rule it breaks.
4. **`self`**: the owner's own improvement inside its area and the design rules (denser use of 21:9 space, screens not
   yet reworked, perf trims, log noise).

If an ask spans owners (a slot's box and its contents), it is split into one ask per owner with one **lead** who
sequences the work. If the owner is unclear, Gate rules from the map and adds the line to `ownership.md`.

Ambiguous wording: the owner starts on the most likely reading and writes that reading in the ask file.

## 4. Working an ask (owners)

1. **Measure first.** Before changing a layout, write in the ask file what was measured on the screenshot (screen px
   and USS px), what the tree says (template, element, classes) and the inline properties of **every ancestor** of the
   target (decode `inlineSheet` with `tools/fmui.py`). Inline styles beat USS; FM's own rules beat skin rules of equal
   specificity (run `tools_specificity.py`).
2. **Change only your own files.** Merge Gate's latest integration commit into your branch before handing off.
3. **Self-check:** tests pass; selectors exist in FM's templates; your sheets inside your allowance; no universal
   selectors or transitions; for the plugin, the build's version string and SHA-256.
4. **Hand off** to Gate with a handoff note (template in section 10). Set the ask to `handed-off`.

**Misses.**
- **First FAIL:** the next attempt must start from evidence: a layout dump from Data (resolved styles, inline flags and
  world bounds per element, unlimited depth) or a full inline decode, saved in `workflow/dumps/` and linked in the ask.
- **Second FAIL:** the owner stops. Gate asks the coordinator to start a **Reviewer** with the ask file, both attempts,
  the dumps and the screenshots, but not the owner's theory. The reviewer returns a diagnosis and a fix plan; the
  owner implements it as attempt 3.
- **Third FAIL:** the ask is `parked` with everything known, and named in the next batch report. Work moves on.

On 13 Dec blind fixes were repeated 3 to 6 times on bookmarks, fixtures, the hover card and dropdowns.

## 5. Batches and deploy gates

A batch is everything that goes on the PC for one FM restart. Gate runs it end to end and keeps
`Fm Skin/workflow/batches/B<n>.md`.

**Closing a batch:** Gate closes it when every `fail` and `nathan` ask that was handed off is in, and either 12 asks
are in or 3 hours have passed since the last batch, whichever comes first. Small batches keep a regression easy to
trace to its change.

| Gate | Check |
|---|---|
| G1 Freeze | Gate announces "B<n> frozen" to every role. Later handoffs go to B<n+1>. **No restaging after freeze:** a plugin version or commit not in a handoff note is refused |
| G2 Merge | Merge handed-off SHAs in order: Look, Screens, Data (section 9). A conflict goes back to its author |
| G3 Checks | `pytest`, `installer.py --selftest`, `perf_budget.py` (sheets and bundles), `tools_specificity.py` clean, each change has a `CHANGES.md` line, no element styled by two owners |
| G4 Build | Bundles built by the installer in the cloud from the **untouched originals**, never from the last patched copy. Plugin from `plugin-deploy/releases/<version>/`, SHA-256 matched to the handoff |
| G5 Presence and FM closed | Section 6. If the owner is present or FM is running and Gate didn't start it, wait and check again later |
| G6 Copy | `device_commit_files` from `Fm Skin/deploy/` (wait about 10 s after writing the staging copy, re-read it first), with `state.json` updated |
| G7 Read-back | Re-stage every deployed file and compare SHA-256 with the build. One mismatch = not deployed |
| G8 Test | Launch FM, load a test save by name, run the screen tour, quit without saving (sections 6 and 7) |
| G9 Verdicts | Every ask in the batch gets PASS, FAIL or UNSEEN from Gate's screenshots |
| G10 Merge to main | If no ask regressed and every check passed, Gate merges integration into `main` (by PR, which it merges itself), tags `B<n>` and writes the ledger line in `docs/deploys.md` |

If auto mode or an access prompt blocks a device copy or computer control, Gate does not route around it: it waits
and retries at the next window, and the coordinator names the block in the next batch report.

**Rollback.** Gate keeps the built files of the last two deployed batches in `Fm Skin/deploy/history/B<n>/`. If a batch
breaks a screen (worse than before, or FM errors), Gate restores the previous batch's files (G5 to G7), sends the
breaking change back to its owner as a `fail` ask, and does not merge to `main`.

## 6. Computer control and the owner's presence

Gate is the only role that drives the PC, and only when the owner is away. Before every session of control, and again
before each launch, Gate checks **all** of these; any one failing means the owner may be at the PC, so Gate stops and checks
again in 30 minutes:

1. The owner has not written in the project in the last 30 minutes (ask the coordinator, or read the project chat).
2. FM is not running, unless Gate launched it this session: stage `<FM>\backup\BepInEx\LogOutput.log`; "open in
   another app" or a fresh mtime means running. FM running that Gate didn't start = the owner is playing the owner's career.
3. The pointer hasn't moved: read the cursor position, wait 2 minutes, read it again. Any movement = present.
4. The screen isn't locked. If it is, nothing can be tested: verdicts stay UNSEEN; retry later.

During control: the FM screen only; if a click fails with "pointer moved" or the owner uses the emergency stop, stop at
once, release control, and don't resume until checks 1 to 3 pass again 30 minutes later. If the owner took over mid-test,
leave FM as it is (don't quit the owner's game).

How to drive FM (access names, launch through Steam, load by name, quit flow, match flow, coordinates): memory
`gate.md` (from `polish-loop.md`). Key safety points: never click the pencil (In-Game Editor); screenshot that a dialog
is up before clicking Confirm (a blind click once changed the owner's highlight settings); on "Save Before You Quit" choose No;
"Load Most Recent" may point at a test save, so always load by name.

## 7. Verification, QA and audits

**Evidence, strongest first:** Gate's in-game screenshot on a test save (or the owner's, when the owner sends one) → a layout
dump → plugin or Player logs. A log never overrides a screenshot. On 13 Dec a plugin check reported the hover card
unboxed while it was boxed (its walk stopped too shallow).

**Screen tour** (after every deploy, saved to `Fm Skin/screens/B<n>/`): Portal, Squad, hover card, player profile
(Overview and Data Hub), Tactics, team Data Hub, Fixtures & Results, Fixture Schedule, competition overview, Finances,
Staff, Loans, main menu, loading, processing card (Continue only on a test save); plus Team News, Team Talk, in-match,
HT and FT on `Outlier TEST - pre-match Groningen` when match day changed, and the screens each handoff names.

**Verdicts** per ask: `PASS` (seen right and measured), `FAIL` (seen wrong; the ask gets the screenshot and the
measurement), `UNSEEN` (not reachable in the tour yet; logs alone keep it here), `parked` (section 4).

**Audit** of every tour screenshot, filed as `audit` asks:
- Nothing touches a border; sub-items boxed; no truncation where there is room.
- Club colour only as accents; no yellow or competition-coloured backgrounds; one backdrop everywhere.
- Text readable on its surface; attribute and position colours as `identity.md`.
- Fixed things don't move between screens (bookmarks, nav tiles).
- The screen uses the 21:9 width; nothing centred in a narrow column with empty sides.
- Regressions: compare with the previous batch's screenshots of the same screen.
- Logs: no new Player.log lines from Outlier; BepInEx log under 50 KB; loaded plugin version equals the ledger;
  `perf.tsv` inside the plugin budgets.

**Double-ownership check (G3):** Gate lists every selector's last class or `#id` per owner's sheets and every element
the plugin styles (`style.` writes in `plugin/`), and fails the batch if two owners style the same element. A small
script for this is Gate's first backlog item.

## 8. Idle polish

When an owner has no `fail`, `nathan` or `audit` asks, it works its own `self` asks: inside its files, the design
rules and `identity.md`. No more than five `self` asks per owner per batch. Ideas to start from: Fixtures & Results day
view, Club Profile, multi-row report layouts, meetings at fixed widths, denser Expand views, the KF player icon,
dropdown scaling, freeing stylesheet bytes.

Usage limits: before pausing, an owner writes its state into its ask files and memory doc, and resumes when the limit
resets. The coordinator's check-ins every 90 minutes nudge idle threads.

## 9. Branches, hand-offs and merge order

- Each thread pushes only to its own `claude/project-thread-…` branch. Gate's branch is the **integration branch**.
- Authors branch from the integration tip and merge it back into their branch before every handoff.
- Gate merges handed-off commits (by SHA) in the order **Look → Screens → Data**: tokens and chrome first, slots before
  their contents.
- After a batch passes (G10), Gate merges integration into `main` and tags it `B<n>`. `main` is always the last batch
  that passed in game.
- Plugin releases are immutable: Data writes `Fm Skin/plugin-deploy/releases/<version>/Outlier.dll` plus `SHA256` and
  never overwrites a released version. (On 13 Dec the plugin was restaged seconds before a deploy twice.)

## 10. Templates

**Ask file** (`workflow/asks/A1214-03-bookmark-height.md`):

```
# A1214-03 Bookmark tiles height
owner: Look        lead: -        type: change | bug | question
source: fail | nathan | audit | self      batch: B12
status: open | working | handed-off | PASS | FAIL | UNSEEN | parked
Origin: <the owner's exact words, or the audit rule broken>
Screenshot: screens/B11/<file> or uploads/hearth/<id>
Reading: <how the owner reads an ambiguous ask>
Measured: <screen px / USS px, element, inline props on ancestors>
Attempts: 1) <commit> <what>  -> verdict
Dumps / review: <links>
Verdict notes (Gate): <screenshot, measurement>
```

**Handoff note** (owner to Gate, by thread message):

```
Handoff for B12 from Look
Asks: A1214-03, A1214-05
Commit: <sha> on <branch>, merged integration <sha>: yes
Files: styles/chrome.uss (+0.4 KB, Look total 68.1/68.4 KB); bundles: gameworld (patch nav_tiles)
Plugin (Data only): <version>, releases/<version>/Outlier.dll, SHA-256 <hash>
Measured basis: <one line per ask>
Self-check: tests, selectors in templates, specificity, inline props, budget
Where to look: <screen and what changed, one line per ask; which test save>
Log lines to read after launch: <prefix: expected>
```

**Batch record** (`workflow/batches/B<n>.md`, Gate only): asks; handoff SHAs merged; integration SHA; check results;
built file SHA-256s; presence and FM-closed evidence; copy time; read-back; tour screenshots; verdicts; merge to `main`.

## 11. What comes to the owner

**Asked (and waited for):**
- Anything that touches the owner's career save, or would delete or overwrite the owner's own files (saves, preferences, saved views,
  saved layouts).
- Anything that can't be undone outside the repo and the deployed skin files (everything deployed can be restored from
  backups and the ledger).
- A block only the owner can lift (an access prompt or auto mode refusing a step).

**Told, after the fact:** the coordinator posts a short report after each batch: what passed, what changed on screen
(with a few tour screenshots), what failed or was parked, and anything blocked. No reply needed.

**Never asked:** fixes and polish inside the rules, what to work on next, merges into integration or `main`, deploys
with FM closed, in-game testing on test saves while the owner is away, reviewers, memory and ledger upkeep.

## 12. Memory hygiene

- **One memory doc per role**, under 4 KB: `gate.md`, `look.md`, `screens.md`, `data.md`. Current truths only, and
  **rewritten**, not appended, at the end of each batch.
- **History does not go in memory.** Deploy history: batch records and `deploys.md`. Ask history: ask files. Code: git.
- **FM facts** any role needs go in `docs/fm-facts.md`, one line each, by the role that learned them.
- **The owner's decisions** go in `MEMORY.md` the turn they are made (coordinator), dated, one line. `MEMORY.md` stays an
  index: pointers and decisions only.

## 13. Launch (not started)

The coordinator:

1. Starts **Gate** with `roles/gate.md`. Gate's day-0 jobs:
   - Build the integration branch from `claude/project-thread-yme5e1` (`0935035` or later), merging
     `claude/project-thread-v0lwia` (plugin source, unreleased Kits/FixtureStats work) and `claude/project-thread-obgpka`
     (PR 2, `perf_budget.py`). Merge it into `main` once checks pass (B0, no deploy).
   - Create `Fm Skin/workflow/{asks,batches,dumps}/`, `Fm Skin/deploy/history/`, `Fm Skin/plugin-deploy/releases/`;
     release the plugin now on the PC as `releases/<version>/`.
   - Move the driving know-how from `polish-loop.md` (23 KB) into `gate.md` and the look facts into `look.md`, FM facts
     into `docs/fm-facts.md`; trim the others into `screens.md` and `data.md`.
   - Fill in the branch names in `ownership.md`.
   - Run a first tour (presence permitting) and file the first `audit` asks: that seeds the backlog.
2. Starts **Look**, **Screens** and **Data** with their briefs once integration exists.
3. Turns the owner's open asks (`MEMORY.md`, 13 Dec 23:25 list, and anything since) into `nathan` ask files after asking
   each owner for its current state.
4. Tells the threads that ran on 13 Dec (`yme5e1`, `p2jayo`, `v0lwia`, `6j05uw`, `dwnzs1`, `obgpka`) to stop once
   their work is in integration.
