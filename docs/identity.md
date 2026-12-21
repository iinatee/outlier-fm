# Outlier identity

Decided: name **Outlier**, class prefix `.olr-`, variable prefix `--olr-`.
Decided: the attribute colours and the percentile bands, red to green since 21 Dec 2026 (0.10.0). Proposed, awaiting sign-off: everything else below.

## Colour roles

Three roles get colour, and they never overlap:

- **Club colour**: interface chrome only (header stripe, active tab, selection outline, crest areas). Never marks data.
- **Pop**: reserved for data that needs attention (the selected player in a scatter, the compared stat, an outlier). Nothing else uses it.
- **Band colours**: judgements of data only (percentiles, attributes, positive and negative).

## Surfaces and text (cool slate)

| Variable | Value | Use |
|---|---|---|
| `--olr-deep` | `#0F151D` | App background |
| `--olr-base` | `#161E28` | Tiles, panels |
| `--olr-raised` | `#1D2632` | Headers, cards, inputs |
| `--olr-raised-2` | `#25303E` | Selected rows, popovers |
| `--olr-hover` | `#2D3A4A` | Hover, pressed |
| `--olr-text` | `#E3E8EE` | Main text (13.6:1 on base) |
| `--olr-soft` | `#A9B3C0` | Secondary text (7.9:1 on base) |
| `--olr-muted` | `#8A95A5` | Labels on base and raised only (about 3.8:1 on hover) |
| `--olr-pop` | `#FF5FAE` | Data highlight only (6.0:1 on base). Magenta: the one hue the attribute scale leaves free. Since 0.9.4 what is ours on the Data Hub's graphs takes the club's own colour; this is the fallback |

## The scale: attributes, percentiles, ratings, verdicts (Nathan, 21 Dec 2026)

"Can attribute and statistic colours be reworked throughout the game such that they follow a fairly standard RAG gradient, pleasing on the eye and on theme with the rest of the skin." This replaces the 12 Dec scale (gold, mint, sky, indigo), kept as the preset "Original Outlier". Classic is the default (Nathan's pick).

| Range | Variable | Classic | On base | On raised 2 |
|---|---|---|---|---|
| 1–4 | `--olr-attr-1` | `#EE5958` | 5.0:1 | 3.9:1 |
| 5–7 | `--olr-attr-5` | `#F5774F` | 6.1:1 | 4.9:1 |
| 8–9 | `--olr-attr-8` | `#FA9749` | 7.7:1 | 6.1:1 |
| 10–11 | `--olr-attr-10` | `#FABB41` | 9.8:1 | 7.8:1 |
| 12–13 | `--olr-attr-12` | `#E2D552` | 11.1:1 | 8.8:1 |
| 14–15 | `--olr-attr-14` | `#B8D85C` | 10.4:1 | 8.3:1 |
| 16–19 | `--olr-attr-16` | `#77D163` | 8.9:1 | 7.1:1 |
| 20 | `--olr-attr-20` | `#66F0A6` | 11.7:1 | 9.3:1 |

Each step also has washes at 16, 26 and 40% (`-a16`, `-a26`, `-a40`) for fills. Percentile bands are steps of the same scale, thresholds unchanged: under 35 = the 1–4 step, 35–64 = 10–11, 65–89 = 16–19, 90+ = 20 (`--olr-band-low`, `-middle`, `-good`, `-top`). Badge text is `--olr-band-ink` on all of them. Every figure is printed, so colour is never the only signal, and one preset is made for colour-blind players (orange to blue).

- **One source:** `plugin/Outlier/Scale.cs`. `python tools/scale_uss.py` writes `styles/scale.uss` and `styles/scale-swatches.uss` from it; never edit those by hand.
- **FM's own colours follow:** its red-to-green variables and the classes that judge something in a fixed colour are pointed at the scale. Colours that only name a category stay: cards, competitions, league places, positions, bibs, sponsors, pie slices, set-piece routines, club colours.
- **In game:** the colour key in the header opens a panel with five presets and 24 swatches for any one step. Saved in `outlier.cfg`, `[Colours] Scale`.

## Club colours

Verified in FM27's style bundles (12 Dec 2026):
- FM has no club-colour USS variables. Its purple brand accent (`--brand-theme-ui-base`, `--brand-theme-primary`) drives buttons and active states, and a skin can repoint it.
- FM's sheets define marker classes `.fm-club-primary-color` and `.fm-club-secondary-color` whose only rule is a flag (`--color-primary: true`). Inferred, untested: FM's code paints the club's colour on elements with those classes.

Plan:
1. Start with a club preset sheet that sets `--olr-club`, `--olr-club-2` and `--olr-club-ink` (text that reads on the club colour). Ship a Roda JC preset and a neutral one.
2. Test FM's marker classes on the header stripe and tab underline through layout patches.
3. Later, the plugin can write the preset variables for the managed club.

A preset always names a readable accent, because some clubs' main colour is black or navy. Roda's yellow is close to the elite gold; the club colour stays on chrome, never on numbers.

## Typography

Use FM's built-in font assets (no custom TTF; one caused main-thread stutter before):
- `--typography-family-primary`: ABC Social Regular. Body, headings, values.
- `--typography-family-condensed`: ABC Social Condensed. Table headers, stat labels.
- `--typography-family-international`: Noto Sans. Left as FM sets it.

Unverified: whether ABC Social's figures are tabular. Check in-game.

13 Dec 2026: Nathan asked for 14–15 to be a clearer green and 12–13 to stay mint, so 14–15 moved from #6EEDB0 to #4ED67E.
