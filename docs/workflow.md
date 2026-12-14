# How Outlier is maintained

A standing set of threads keeps Outlier (skin, layout patches and plugin) improving without Nathan having to run it.
This page is the rulebook. Who owns what is in [`ownership.md`](ownership.md). Each role's paste-in brief is in
[`roles/`](roles/).

Status: **ready, not running.** Nathan or the coordinator launches it (see Launch, at the end).

## 1. The roles

Four threads plus the coordinator. Fewer than the six that ran on 13 Dec: perf checks became a Gate step, and menus and
match day joined the roles that own the files they touch.

| Role | Owns | Never does |
|---|---|---|
| **Coordinator** (project chat) | Nathan's messages, intake and triage, the batch list, calling a batch closed, telling Nathan when to restart | Edits files, deploys |
| **Gate** | Integration branch, merge order, checks, builds, deploys, read-back, the ledger, verdicts against screenshots, the ownership map | Writes UI rules, fixes another owner's bug |
| **Look** | The frame around every screen: tokens, chrome, nav, backdrop, dropdowns, hover card, menus/loading/processing | Touches screen content or the plugin |
| **Screens** | The content of each game screen, including the profile and match day, and the boxes for Data's slots | Draws data views |
| **Data** | The plugin, every data view and chart, data colours, layout dumps | Boxes, pads or sizes FM elements or other owners' slots |

Why Gate is separate from the authors: on 13 Dec the thread that wrote the fixes also deployed and judged them, and
three times it reported success from its own logs while Nathan's screenshots showed the fault. Gate did not write the
change, so it has no reason to read the evidence kindly.

If Screens' queue stays above about ten open asks for a day, the coordinator may split match day off into a fifth
thread using the Screens brief scoped to `matchday.py` and `matchday.uss`.

## 2. Binding rules (every role)

From Nathan, and from the brief `FM27-Standalone-Skin-Project.md` section 2:

1. **Never save over his career.** Saves only under clearly different names (`Outlier TEST - …`). On exit, answer No.
2. **No CTRL 27 code.** Nathan's own code only; reading other mods to learn FM types is fine.
3. **Back up originals** before replacing any game file, with hashes (`outlier-backup/originals`, `state.json`).
4. **Deploy only with FM closed**, by file copy, with read-back verification (section 5).
5. **No computer control while Nathan drives the PC.** Only Gate may drive, only when Nathan has said so, only on the FM
   screen (his other monitor stays untouched).
6. **One restart per batch**, and only when every ask in the batch is on the PC.
7. **Measure from his screenshots before any layout change.** At 3440 × 1440 one USS px ≈ 1.525 screen px.
8. **Stay inside the 150 KB stylesheet budget** and the other budgets in `performance.md`.
9. **One owner per UI element** (`ownership.md`).
10. **Design rules:** padding inside every border (text and icons never touch an outline); sub-items inside a larger
    tile are boxed; no truncated names where there is room; club colours as accents only; no competition colouring.
11. **Verify before claiming.** Nathan: "Stop making mistakes." A claim names its evidence. "Deployed" is not "fixed".
12. Don't change his game preferences, his saved table views (`*ViewCollection`) or his `CustomGridCompositions`
    without asking. No In-Game Editor.

## 3. Intake: from Nathan's screenshot to an owner

Nathan posts in the project chat, usually a screenshot and a few words. The coordinator:

1. Writes one **ask file** per owner-sized change in `Fm Skin/workflow/asks/` (template in section 9), named
   `A<MMDD>-<nn>-<slug>.md`. It quotes Nathan's words exactly, links the screenshot (`uploads/hearth/<id>`), names the
   screen, and sets **one owner** from `ownership.md`.
2. If an ask spans owners (a slot's box and its contents), it splits it into one ask per owner and marks one **lead**,
   who sequences the work and tells the other when its part is ready.
3. If the owner is unclear, Gate rules from the map and adds the missing line to `ownership.md` in the next batch.
4. Sends each owner a short note naming its new ask files. Replies to Nathan in one line ("Got it, on it: 3 asks").
5. A question about how something looks now, with no change asked, goes to the owner as an ask with type `question`.

Ambiguous wording: the owner starts on the most likely reading and writes that reading in the ask file, so Nathan can
correct it at the next screenshot. (On 13 Dec "LESS information" was read as match day and stated.)

## 4. Working an ask (owners)

1. **Measure first.** Before changing a layout, write in the ask file what was measured on Nathan's screenshot (screen
   px and USS px), what the tree says (template, element, classes) and the inline properties of **every ancestor** of
   the target (decode `inlineSheet` with `tools/fmui.py`). Inline styles beat USS; FM's own rules beat skin rules of equal
   specificity (run `tools_specificity.py`).
2. **Change only your own files.** Merge Gate's latest integration commit into your branch before handing off, so Gate's
   merge is clean.
3. **Self-check:** tests pass; selectors exist in FM's templates; your sheets inside your allowance; no new universal
   selectors or transitions; for the plugin, the build's version string and SHA-256.
4. **Hand off** to Gate with a handoff note (template in section 9). Set the ask to `handed-off`.

**The one-miss rule.** If Gate marks an ask FAIL, the next attempt must start from evidence, not a guess: a layout
dump from Data (resolved styles, inline flags and world bounds per element) or a full inline-property decode, attached
to the ask under `workflow/dumps/`. A second FAIL on the same ask stops work: the owner writes what is known, and the
coordinator puts it to Nathan (with a decision card if there is a choice). On 13 Dec blind fixes were repeated 3 to 6
times on bookmarks, fixtures, the hover card and dropdowns.

## 5. Batches and deploy gates

A batch is everything that goes on the PC for one FM restart. The coordinator opens and closes batches; Gate runs the
gates. Gate keeps `Fm Skin/workflow/batches/B<n>.md` (template in section 9).

| Gate | Check | Who |
|---|---|---|
| G0 Scope | Every ask Nathan expects in this batch is `handed-off` or deferred with a reason he has been told | Coordinator closes the batch |
| G1 Freeze | Gate announces "B<n> frozen". Anything handed off later goes to B<n+1>. **No restaging after freeze:** a plugin version or commit not in a handoff note is refused | Gate |
| G2 Merge | Merge in order: Look, Screens, Data (section 7). A conflict goes back to its author, never resolved by Gate | Gate |
| G3 Checks | `pytest`, `installer.py --selftest`, `perf_budget.py` (sheets and bundles), `tools_specificity.py` clean, every handoff has a `CHANGES.md` line, no selector or element styled by two owners (section 6) | Gate |
| G4 Build | Bundles built by the installer in the cloud from the **untouched originals** (`outlier-backup/originals`), never from the last patched copy. Plugin taken from `plugin-deploy/releases/<version>/`, SHA-256 matched to the handoff | Gate |
| G5 FM closed | Stage `<FM>\backup\BepInEx\LogOutput.log`: if staging reports the file open in another app, or its mtime is fresh, FM is running. Wait; never deploy into a running game | Gate |
| G6 Copy | `device_commit_files` from `Fm Skin/deploy/` (wait ~10 s after writing the staging copy, re-read it first), with `state.json` updated | Gate |
| G7 Read-back | Re-stage every deployed file and compare SHA-256 with the build. One mismatch = the batch is not deployed | Gate |
| G8 Ledger | Batch record + one line in `docs/deploys.md`, commit and push, then report to the coordinator | Gate |

If auto mode blocks a device copy, Gate asks Nathan with a decision card naming the files. It never routes around a
block.

Then the coordinator tells Nathan **once** that B<n> is on the PC, with a short check list: per ask, the screen and what
to look at. Nathan restarts FM himself (or Gate does, when he has granted computer control).

**Rollback.** Gate keeps the built files of the last two deployed batches in `Fm Skin/deploy/history/B<n>/`. If a batch
breaks a screen badly, Gate restores the previous batch's files with the same G5 to G7 steps and says so.

## 6. Verification and QA

**Evidence, strongest first:** Nathan's words or screenshot → Gate's own screenshot (only with computer control) →
a layout dump → plugin or Player logs. A log never overrides a screenshot. On 13 Dec a plugin check reported the hover
card unboxed while it was boxed (its walk stopped too shallow), and other logs reported fixes his screenshots disproved.

After each restart, Gate reads the screenshots Nathan posts (the coordinator forwards them) and the logs, and sets each
ask in the batch to one verdict:

| Verdict | Meaning |
|---|---|
| `PASS` | Seen right in a screenshot, measured where it matters, or Nathan said it is right |
| `FAIL` | Seen wrong; the ask file gets the measurement and the screenshot. Owner follows the one-miss rule |
| `UNSEEN` | Deployed, not yet in any screenshot. Stays open. Logs alone keep it here |
| `ACCEPTED` | Nathan said good enough, even if not perfect |

**QA check list** Gate runs on every screenshot set (and files P-asks for what it finds, section 8):
- Nothing touches a border; boxed sub-items; no truncation where there is room.
- Club colour only as accents; no yellow or competition-coloured backgrounds; one backdrop everywhere.
- Text readable on its surface; attribute and position colours as `identity.md`.
- No element moved between screens that should be fixed (bookmarks, nav tiles).
- Screen uses the 21:9 width; nothing centred in a narrow column with empty sides.
- Player.log: no new lines caused by Outlier. BepInEx log under 50 KB; the loaded plugin version equals the ledger.
- `perf.tsv`: Outlier's frame work inside the plugin budgets.

**Double-ownership check (G3):** Gate lists every selector's last class or `#id` per owner's sheets, and every element
name the plugin styles (`style.` writes in `plugin/`), and fails the batch if two owners style the same element. A
small script for this is Gate's first backlog item.

**Screen tour.** When computer control is granted, Gate screenshots a fixed tour on the test save after each batch:
Portal, Squad, hover card, player profile (Overview and Data Hub), Tactics, team Data Hub, Fixtures & Results, Fixture
Schedule, competition overview, Finances, Staff, Loans, main menu, processing card; plus pre-match, in-match, HT and FT
on `Outlier TEST - pre-match Groningen` when match day changed. Saved to `Fm Skin/screens/B<n>/`.

## 7. Branches, hand-offs and merge order

- Each thread pushes only to its own `claude/project-thread-…` branch. Gate's branch is the **integration branch**.
- Authors branch from Gate's integration tip and merge it back into their branch before every handoff.
- Gate merges handed-off commits (by SHA, not branch tip) in this order: **Look → Screens → Data**. Look first because
  tokens and chrome change what screens look like; Data last because its slots depend on Screens' boxes.
- After a batch is verified, Gate opens a pull request from integration to `main` named after the batch. `main` is
  "the last batch Nathan has seen work". Merging it needs Nathan (or his standing OK, see section 10).
- Plugin releases are immutable: Data writes `Fm Skin/plugin-deploy/releases/<version>/Outlier.dll` plus `SHA256`
  and never overwrites a released version. A fix is a new version. (On 13 Dec the plugin was restaged seconds before
  a deploy twice; it happened to be safe both times.)

## 8. Backlog and autonomous polish

The backlog is the `Fm Skin/workflow/asks/` folder. An ask's `source` is `nathan`, `qa` (from Gate's check list) or
`self` (the owner's own idea).

Order of work for every owner: Nathan's FAILs → Nathan's open asks → `qa` asks → `self` polish.

When an owner has nothing from Nathan open, it polishes, within these limits:
- Inside its own files and the design rules; no new direction (layout paradigm, palette, new screen) without Nathan.
- At most three `self` asks per owner per batch, so a batch stays reviewable, each named in the batch's check list as
  "unrequested" so Nathan can veto it.
- Polish never delays a batch Nathan is waiting for.
- Good sources: Gate's QA findings; screens not yet reworked (Fixtures & Results day view, Club Profile, multi-row
  report layouts); perf trims to free stylesheet room; plugin log noise.

Usage limits: before pausing near a limit, an owner writes its state into its ask files and memory doc, and resumes
when the limit resets. The coordinator's periodic check-ins nudge idle threads.

## 9. Templates

**Ask file** (`workflow/asks/A1214-03-bookmark-height.md`):

```
# A1214-03 Bookmark tiles height
owner: Look        lead: -        type: change | question | bug
source: nathan     batch: B12     status: open | working | handed-off | PASS | FAIL | UNSEEN | ACCEPTED | deferred
Nathan (14 Dec 09:12): "<his words, exact>"
Screenshot: uploads/hearth/<id>
Reading: <how the owner reads an ambiguous ask>
Measured: <screen px / USS px, element, inline props on ancestors>
Attempts: 1) <commit> <what>  -> verdict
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
What Nathan should see: <screen: what changed>, one line per ask
Log lines to read after launch: <prefix: expected>
```

**Batch record** (`workflow/batches/B12.md`, Gate only): asks; handoffs and commit SHAs merged; integration SHA;
check results; built file SHA-256s; FM-closed evidence; copy time; read-back result; verdicts after launch.

## 10. What needs Nathan, and what doesn't

**Needs Nathan:**
- Restarting FM while he drives the PC (his restart, once per batch).
- Computer control: granting it, and Gate using it.
- New direction: palette, a new screen or paradigm, anything that changes what he asked for.
- His preferences, saved views, saved layouts, and deleting anything on his PC.
- A device copy that auto mode blocks (decision card).
- An ask that failed twice (decision card with what is known).
- Merging integration into `main`, unless he gives a standing OK for Gate to merge after a batch PASSes.
- Raising a budget.

**Doesn't need Nathan:** fixes and polish inside the design rules; branch merges into integration; building, checking
and copying files while FM is closed; plugin builds; test saves under clearly different names; memory and ledger
upkeep; splitting or reassigning asks.

## 11. Memory hygiene

- **One memory doc per role**, under 4 KB: `gate.md`, `look.md`, `screens.md`, `data.md`. It holds current truths
  (what is deployed, what is open, facts still in force) and is **rewritten**, not appended, at the end of each batch.
- **History does not go in memory.** Deploy history lives in batch records and `deploys.md`; ask history in ask files;
  code history in git.
- **FM facts** that any role needs (scale factor, inline-style precedence, specificity, running check, PNG hash quirk)
  go in `docs/fm-facts.md` in the repo, one line each, by the role that learned them.
- **Nathan's decisions and standing rules** go in `MEMORY.md` the turn they are made, by whoever heard them (usually
  the coordinator), dated, one line.
- The coordinator keeps `MEMORY.md` an index: pointers and decisions only.

## 12. Launch (not started)

When Nathan says go, the coordinator:

1. Starts **Gate** with `roles/gate.md`. Gate's day-0 jobs:
   - Create the integration branch from `claude/project-thread-yme5e1` (`0935035` or later), then merge
     `claude/project-thread-v0lwia` (plugin source and unreleased Kits/FixtureStats work) and PR 2's
     `claude/project-thread-obgpka` (`perf_budget.py`). Record the result as batch B0 (no deploy).
   - Create `Fm Skin/workflow/{asks,batches,dumps}/`, `Fm Skin/deploy/history/` and
     `Fm Skin/plugin-deploy/releases/`. Release the plugin version now on the PC as `releases/<version>/`.
   - Split `polish-loop.md` (23 KB) into `gate.md` and `look.md` plus `docs/fm-facts.md`; trim the others into
     `screens.md` and `data.md`. Old docs stay until the coordinator has checked nothing was lost.
   - Fill in the branch names in `ownership.md`.
2. Starts **Look**, **Screens** and **Data** with their briefs once Gate's integration branch exists.
3. Turns Nathan's open asks (`MEMORY.md`, 13 Dec 23:25 list, and anything since) into ask files after asking each owner
   for its current state.
4. Tells the threads that ran on 13 Dec (skin `yme5e1`, rework `p2jayo`, plugin `v0lwia`, menus `6j05uw`, match day
   `dwnzs1`, perf `obgpka`) to stop once their work is merged into integration.
