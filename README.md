# Outlier

A dark, data-first skin for Football Manager 27, built for 21:9 (3440 × 1440) first and 16:9 second.

The idea is in the name: the interface stays quiet, and colour is kept for the data that stands out.

**Status:** working towards v1.0 (December 2026). The skin restyles FM's screens, the installer patches FM's screen
layouts, tile layouts and table views, and the Outlier plugin (`plugin/`, for BepInEx 6) adds the data views. Every
change is listed in [docs/CHANGES.md](docs/CHANGES.md). Built and checked in game on a 3440 × 1440 screen (FM 27.2.1); a
separate 16:9 build is being prepared ([docs/release-16x9.md](docs/release-16x9.md)) and is checked in game before it ships.

## What's here

| Path | What it is |
|---|---|
| `skin/outlier/` | The skin folder: `skin.json`, `main.uss` (imports the other sheets in order), `styles/` (theme, chrome, cards, screens, Data Hub, match day...), `assets/` |
| `skin/variants/16x9/` | Files the 16:9 build uses in place of the 21:9 ones (the backdrop pictures drawn for 2560 × 1440) |
| `variants.py` | The skin folder for each screen shape: 21:9 is `skin/outlier` exactly; 16:9 adds the files above and a few declared rule edits |
| `engine.py` | The bundle patching engine: UnityPy fixes for saving FM's bundles, the template `Tree` helper, visual-function argument builders, the patch registry and runner, and a read/save/read check |
| `patches.py`, `rework.py`, `menus.py`, `matchday.py`, `ultrawide_port.py`, `aspect169.py` | Outlier's layout patches (screens, card layouts, loading and processing screens, match day, the 16:9 table ranks) and the command line: `patch`, `check`, `list` |
| `app/` | The app people download: installs, updates and uninstalls Outlier |
| `installer.py` | The earlier installer, now for development: makes and installs the patched files with Python |
| `plugin/` | The Outlier plugin (C#, BepInEx 6 IL2CPP) and its unit tests |
| `tests/` | Installer tests on a fake FM folder, layout and skin lints for both screen shapes, byte checks for the argument builders |
| `docs/identity.md` | Name, palette, attribute scale, percentile bands, typography |
| `docs/CHANGES.md` | Every change the skin makes, by screen and file |
| `docs/verification.md` | What has been checked in-game and on FM's files, with hashes of the untouched files |

The patching machinery comes from Nathan's own [ctrl27-ultrawide](https://github.com/iinatee/ctrl27-ultrawide) (MIT).

## Install

1. Download `Outlier.exe` from the [Releases page](https://github.com/iinatee/outlier-fm/releases). It is made for FM 27.2.1
   and 21:9 screens; a 16:9 version comes later.
2. Close FM, open `Outlier.exe` and press **Install**. Windows may warn about an unknown publisher, because the app isn't
   signed: **More info**, then **Run anyway**.
3. Start FM and choose **Outlier** in Preferences (the skin list is at the bottom). The first start can take a few minutes
   and needs the internet.

The same app updates, repairs and uninstalls Outlier. FM's own files are kept and can always be put back:
[how it works](app/README.md). If it says that something else changed FM's files, let Steam put them right: right-click the
game, then **Properties > Installed Files > Verify integrity of game files**.

After an FM update, wait for the Outlier release for that version. Uninstall always works.

## The plugin (data views)

The Outlier plugin (`plugin/Outlier`, C# for BepInEx 6) draws the data views: Key Findings, the Data Hub pizzas and
scatters, hover cards, squad data, the Fixture Schedule match-up and more (the Plugin table in
[docs/CHANGES.md](docs/CHANGES.md)). It is built and checked against BepInEx 6.0.0-be.791 (Unity IL2CPP, win-x64) on
FM 27.2.1. The app puts it in.

To build it, copy `BepInEx\core\*.dll` and `BepInEx\interop\*.dll` from a game folder where BepInEx has run once into a
folder of your own (FM's files are never committed here), then run
`dotnet build plugin/Outlier -c Release -p:FmLibs=<that folder>` (.NET SDK 6 or later). Put the built `Outlier.dll` in
`BepInEx\plugins\` while FM is closed. `dotnet test plugin/Outlier.Tests` runs its unit tests without any game files.

**Settings** (from 0.8.0): `BepInEx\config\outlier.cfg`, written with every switch on the first time FM starts with the
plugin. Each view has a switch under `[Views]` (HoverCard, KeyFindings, CompetitionColours, ZoneMaps, FormationAnalysis,
MatchCard, FixtureStats, MatchUp, Loans, YouthSetup, SquadPlanner, Staff, Finances, ClubOverview, Comparison,
Transitions, RatingColours, PlayerPictures and others, each with a line in the file on what it does): `false` means FM shows its own screen there. Changes take effect the next time FM starts. The plugin runs
only on the FM builds it was made for (`Settings.KnownFm`, the same list as `fmversions.py`); on any other it stays off
and logs why, unless `[Safety] RunOnUnknownFmVersion = true`. A view whose code fails 20 times within 30 seconds stops
for the rest of the session (one `settings:` line in the log) instead of failing every frame. `[Privacy] NamesInLogs`
(from 0.8.1) is `false` by default: the player and club names Outlier has read are replaced by `[name]` in its logs, and
screen dumps and the league sample file are not written. Set it `true` only while fixing Outlier.

## Developing

Needs Python 3.10+ and `pip install -r requirements.txt pytest`.

- `python -m pytest -q tests` runs the tests.
- `python patches.py check <folder>` reads, re-saves and re-reads copies of FM's four interface bundles, to show the engine can write them.
- `python patches.py patch <bundles folder> <output folder> [--aspect 16:9]` runs the patches on copies (for 21:9 unless `--aspect` says 16:9).
- `python installer.py --skins-dir <...> --game-dir <...>` runs the installer against chosen folders.

Work on copies of FM's bundles, made while FM is closed. Never commit FM's files.

## Prefixes

| Kind | Prefix | Example |
|---|---|---|
| USS classes | `.olr-` | `.olr-tile` |
| USS variables | `--olr-` | `--olr-base` |

Checked on 12 Dec 2026 against FM27's style sheets and screen templates (after FM's 9 Dec update): no FM class or variable uses `olr`.

## Licence

MIT. This repository contains only original files. It contains no Football Manager game files and no code from other skins.
