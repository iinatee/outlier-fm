# Changes

Every change Outlier makes to Football Manager 27, by screen and file. Each entry says what changed and why.

## Skin folder (`skin/outlier/`)

| File | Change |
|---|---|
| `skin.json` | Names the skin Outlier and its entry sheet, `main.uss` |
| `main.uss` | Imports `styles/theme.uss` |
| `styles/theme.uss` | Defines Outlier's variables (surfaces, text, pop, attribute scale, percentile bands; see `identity.md`). FM's own variables are not repointed yet, so FM keeps its default look |

## Layout patches (`patches.py`)

None yet.

## Game files the installer changes

| File | Change |
|---|---|
| `catalog.bin` | Only when a bundle is patched: that bundle's load-time CRC is set to 0. Not changed in this version |
