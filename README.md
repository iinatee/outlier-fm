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
| `loader.py` | The installer's part for the plugin and BepInEx |
| `tools/pack_release.py` | Makes the zip people download: installer, plugin, BepInEx, licences |
| `installer.py` | The Windows installer: install or update, uninstall, `--selftest`, `--aspect 21:9` or `16:9` |
| `plugin/` | The Outlier plugin (C#, BepInEx 6 IL2CPP) and its unit tests |
| `tests/` | Installer tests on a fake FM folder, layout and skin lints for both screen shapes, byte checks for the argument builders |
| `docs/identity.md` | Name, palette, attribute scale, percentile bands, typography |
| `docs/CHANGES.md` | Every change the skin makes, by screen and file |
| `docs/verification.md` | What has been checked in-game and on FM's files, with hashes of the untouched files |

The patching machinery comes from Nathan's own [ctrl27-ultrawide](https://github.com/iinatee/ctrl27-ultrawide) (MIT).

## Install

1. Close Football Manager 27. If you have used another skin or add-on that changes FM's files, put FM's own files back
   first: in Steam, right-click the game, then **Properties > Installed Files > Verify integrity of game files**.
2. Download the zip from the [Releases page](https://github.com/iinatee/outlier-fm/releases) and extract all of it into a
   folder. It is built for 21:9 screens (made and checked on 3440 × 1440).
3. Run `outlier-installer.exe` from that folder and choose **Install or update**. Windows may warn about an unknown
   publisher, because the installer isn't signed.
4. Start FM and choose **Outlier** in Preferences (the skin list is at the bottom). The first start takes a few minutes and
   needs the internet: BepInEx, the loader the plugin runs in, prepares itself for the game, once.

**16:9 screens** (2560 × 1440 or 1920 × 1080: FM keeps the same layout at both): a separate build, released
once it has been checked in game. Changing screens later? Run the other shape's installer:
it asks, then replaces the skin and the patched files with that shape's. Other shapes (16:10, 32:9) aren't built for.

The installer:
- copies the skin folder to `Documents\Sports Interactive\Football Manager 27\skins\outlier\`
- backs up each interface file it patches, patches it for your screen's shape and puts the result in the game
- turns off the load-time CRC check in `catalog.bin` for the files it replaced, and only those, so FM starts at full speed
- puts the Outlier plugin into the game, with BepInEx 6.0.0-be.791 when the game doesn't have it yet. BepInEx that is
  there already is used as it is; another version of it, or another add-on in its place, stops the install before anything
  is written

Backups and a record of every file it wrote, with SHA-256 hashes, go to `skins\outlier-backup\`.

**Your FM version.** Each release is made for the FM 27 builds listed in `fmversions.py` (now 27.2.1.2536568). Before
writing anything, the installer reads the game's version and checks that every file it replaces is FM's own copy for that
version (or Outlier's earlier patch of it). If not, it says which file differs and stops, with nothing changed.

**After a game update** or Steam's "Verify integrity of game files", FM's files are no longer the ones this release was
made for: wait for the Outlier release for the new FM build and run that (Uninstall always works).

**Uninstall:** run the installer and choose **Uninstall**. It puts back each original file it replaced, if the game hasn't
replaced it since, and removes the skin's files (any file you added to the skin folder stays) and the plugin. BepInEx goes
too if Outlier brought it and no other plugin uses it (if it was there before, the installer asks); your Outlier settings and bookmarks stay in `BepInEx\config`.

Outlier patches **FM's untouched files**. If another add-on's patches are in the game, the installer says so and asks first.

## The plugin (data views)

The Outlier plugin (`plugin/Outlier`, C# for BepInEx 6) draws the data views: Key Findings, the Data Hub pizzas and
scatters, hover cards, squad data, the Fixture Schedule match-up and more (the Plugin table in
[docs/CHANGES.md](docs/CHANGES.md)). It is built and checked against BepInEx 6.0.0-be.791 (Unity IL2CPP, win-x64) on
FM 27.2.1. The installer puts it in.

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
The download also holds BepInEx (LGPL-2.1), unchanged: see [licences](licences/README.txt).
