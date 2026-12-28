# FM27 facts that bite

Short, checked facts any role needs. One line each, with the date learned. Add to it when you learn one; correct it when
one turns out wrong.

## Scale and measuring
- At 3440 × 1440 FM draws at about 1.525 screen px per USS px (layout width about 2,255 USS px). (13 Dec)
- Large grid compositions are 20 columns; at 3440 about 37 match-screen columns fit, about 27 on the competition overview. FM centres an over-wide grid and cuts both edges. (13 Dec)
- FM does not stretch grid rows: about 37 frame px per row at 3440. (13 Dec)

## Why a rule doesn't apply
- FM's own rules beat skin rules of equal specificity. Run `tools/specificity.py` (repeats the last FM class). `:root` variable overrides work. (13 Dec)
- Inline styles beat USS. Decode `inlineSheet` on every ancestor before a layout fix (prop ids 0x2000c flex-grow, 0x20021 width, 0x20012 margin-bottom; type 7 enum, 3 dimension, 2 float). Use `min-width` against an inline width. (13 Dec)
- Growing slices only work if the grid's parent is stretched (`align-self-centre` on a container makes it content-sized). (13 Dec)
- FM pins some element sizes in code (nav dropdown ComponentElement 32 px in a 30 px row). Measure before fighting a size. (14 Dec)
- `.layout-tile-base-container` is an element name, not a class. (13 Dec)

## What overrides the bundles
- Saved custom layouts in `LocalLow\…\FM27\CustomGridCompositions\` and saved table views in `*ViewCollection\` override bundle layouts. They are the player's own: never edit without asking. (13 Dec)

## Bindings
- A direct TextBinding to a row path needs `m_kind 1` (0 shows blank). (13 Dec)
- Binding paths live in function argument bytes: search bytes, not `str(record)`. (13 Dec)
- `KitForMatch` is empty for past fixtures; use `Club.PrimaryColor`. (14 Dec)

## Deploying
- FM running check: stage `<FM>\backup\BepInEx\LogOutput.log`; "open in another app" or a fresh mtime means running. `Player.log` can sit unchanged for minutes while FM runs. (13 Dec)
- `device_commit_files` straight after writing to the project files can send a stale copy: wait about 10 s and re-read first. (12 Dec)
- The project-files mount adds a metadata chunk to PNGs: compare device PNGs with the deploy copy, not the repo. (13 Dec)
- `builder/installer.py --help` is not a help flag: it starts an interactive prompt and hangs. (13 Dec)
- A module imported by `patches.py` must never `from patches import …` (every patch registers twice). (13 Dec)

## Plugin
- A check that walks the tree to a fixed depth can report a false negative (hover-card boxes were deeper than depth 5). (14 Dec)
- Never let a repeating log line spend a shared log budget. (13 Dec)
- `game.ActiveDomesticLeagues` and similar never answer; reach leagues through continents and nations. (14 Dec)
