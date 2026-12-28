# Installer

There is no public download yet. This page describes the installer I'm preparing for the first release.

## Install

1. Close Football Manager 27.
2. Extract the whole zip into a folder. The first release is for 21:9 screens (I made and tested it at 3440 × 1440).
3. Run `outlier-installer.exe` from that folder and choose **Install or update**. Windows may warn about an unknown
   publisher, because I haven't signed the installer.
4. Start FM and choose **Outlier** in Preferences (the skin list is at the bottom). The first start takes a few minutes and
   needs the internet: BepInEx, the loader the plugin runs in, prepares itself for the game, once.

**16:9 screens** (2560 × 1440 or 1920 × 1080) get a separate version once I've had its faults fixed. If you change screens later,
run the other version's installer: it asks, then replaces the skin and the patched files. Other shapes (16:10, 32:9) aren't
supported.

## What it changes

The installer:

- copies the skin to `Documents\Sports Interactive\Football Manager 27\skins\outlier\`
- backs up each interface file it changes, changes it for your screen's shape and puts the result in the game
- turns off the load-time CRC check in `catalog.bin` for the files it replaced, and only those, so FM starts at full speed
- puts the plugin in the game, with BepInEx 6.0.0-be.791 if the game doesn't have it yet. A BepInEx of that version is used
  as it is; another version, or another add-on in its place, stops the install before anything is written

Backups and a record of every file it wrote, with SHA-256 hashes, go to `skins\outlier-backup\`.

Outlier changes FM's untouched files. If another add-on has changed them, the installer says so and asks first.

## Game versions

I make each release for the FM builds listed in [`fmversions.py`](../builder/fmversions.py), now 27.2.1.2536568. Before it writes
anything, the installer checks the game's version and that every file it replaces is FM's own for that version, or Outlier's
earlier change of it. If not, it names the file and stops, with nothing changed.

After a game update, or Steam's "Verify integrity of game files", wait for the Outlier release for the new FM build and run
that. Uninstall always works.

## Uninstall

Run the installer and choose **Uninstall**. It puts back each original file it replaced, unless the game has replaced it
since, and removes the plugin and the skin's files. Files you added to the skin folder stay. BepInEx goes too if Outlier
brought it and no other plugin uses it. Your Outlier settings and bookmarks stay in `BepInEx\config`.
