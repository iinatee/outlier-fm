# Outlier

A dark, data-first skin for Football Manager 27, built for 21:9 (3440 × 1440) first and 16:9 second.

The idea is in the name: the interface stays quiet, and colour is kept for the data that stands out.

**Status:** Phase 2, the skeleton. The skin folder loads on its own (no other skin needed) and defines Outlier's palette,
but doesn't restyle anything yet, so FM looks like its default. The installer and the layout patcher work; there are no
layout patches yet. Checked in-game and on FM's untouched files on 12 Dec 2026: see [docs/verification.md](docs/verification.md).

## What's here

| Path | What it is |
|---|---|
| `skin/outlier/` | The skin folder: `skin.json`, `main.uss` (imports the other sheets in order), `styles/theme.uss` (Outlier's variables) |
| `engine.py` | The bundle patching engine: UnityPy fixes for saving FM's bundles, the template `Tree` helper, visual-function argument builders, the patch registry and runner, and a read/save/read check |
| `patches.py` | Outlier's layout patches (none yet) and the command line: `patch`, `check`, `list` |
| `installer.py` | The Windows installer: install or update, uninstall, `--selftest` |
| `tests/` | Installer tests on a fake FM folder, and byte checks for the argument builders |
| `docs/identity.md` | Name, palette, attribute scale, percentile bands, typography |
| `docs/CHANGES.md` | Every change the skin makes, by screen and file |
| `docs/verification.md` | What has been checked in-game and on FM's files, with hashes of the untouched files |

The patching machinery comes from Nathan's own [ctrl27-ultrawide](https://github.com/iinatee/ctrl27-ultrawide) (MIT).

## Install

1. Close Football Manager 27.
2. Run `outlier-installer.exe` (from the Releases page) and choose **Install or update**.
3. Start FM and choose **Outlier** in Preferences (the skin list is at the bottom).

The installer:
- copies the skin folder to `Documents\Sports Interactive\Football Manager 27\skins\outlier\`
- backs up each interface file it patches, patches it and puts the result in the game (none in this version)
- turns off the load-time CRC check in `catalog.bin` for the files it replaced, and only those, so FM starts at full speed

Backups and a record of every file it wrote, with SHA-256 hashes, go to `skins\outlier-backup\`.

**After a game update** or Steam's "Verify integrity of game files", run the installer again: it backs up FM's new files
and patches those.

**Uninstall:** run the installer and choose **Uninstall**. It puts back each original file it replaced, if the game hasn't
replaced it since, and removes the skin's files (any file you added to the skin folder stays).

Outlier patches **FM's untouched files**. If another add-on's patches are in the game, the installer says so and asks first.

## Developing

Needs Python 3.10+ and `pip install -r requirements.txt pytest`.

- `python -m pytest -q tests` runs the tests.
- `python patches.py check <folder>` reads, re-saves and re-reads copies of FM's four interface bundles, to show the engine can write them.
- `python patches.py patch <bundles folder> <output folder>` runs the patches on copies.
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
