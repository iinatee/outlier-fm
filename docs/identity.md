# Outlier identity

Decided: name **Outlier**, class prefix `.olr-`, variable prefix `--olr-`.
Decided: the attribute colours (Nathan's own scale) and the percentile bands. Proposed, awaiting sign-off: everything else below.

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

## Attribute scale (1–20), decided by Nathan 12 Dec 2026

Nathan's colours, sampled from the attribute numbers in a screenshot Nathan sent. Text colour only, no border or background colours.

| Tier | Range | Variable | Value | On base | On raised 2 |
|---|---|---|---|---|---|
| Elite | 20 | `--olr-attr-20` | `#FFD60A` | 11.9:1 | 9.5:1 |
| Outstanding | 16–19 | `--olr-attr-16` | `#F2D878` | 11.9:1 | 9.5:1 |
| Very good | 14–15 | `--olr-attr-14` | `#4ED67E` | 9.0:1 | 7.2:1 |
| Good | 12–13 | `--olr-attr-12` | `#7AEECA` | 11.9:1 | 9.5:1 |
| Average | 10–11 | `--olr-attr-10` | `#3CC4F5` | 8.3:1 | 6.6:1 |
| Competent | 8–9 | `--olr-attr-8` | `#288CFF` | 5.0:1 | 4.0:1 |
| Reasonable | 5–7 | `--olr-attr-5` | `#8478E0` | 4.6:1 | 3.7:1 |
| Unsuited | 1–4 | `--olr-attr-1` | `#7A85A3` | 4.6:1 | 3.6:1 |

Reasonable and unsuited are lightened from the sampled `#695DC9` and `#525C7A` (3.2:1 and 2.5:1 on base), keeping the hue. Nathan chose this on 12 Dec 2026.

Very good is shifted slightly greener (hue 161° to 151°) than the sampled `#7CF0CC`, so it separates from good. Nathan's call, 12 Dec 2026.

## Percentile bands, decided by Nathan 12 Dec 2026

The brief's 4 thresholds, one attribute colour each, so a colour means the same in both places:

| Band | Range | Value | Badge text |
|---|---|---|---|
| Top | 90+ | `#FFD60A` (elite) | `--olr-deep` |
| Good | 65–89 | `#4ED67E` (very good) | `--olr-deep` |
| Middle | 35–64 | `#3CC4F5` (average) | `--olr-deep` |
| Low | under 35 | `#8478E0` (reasonable) | `--olr-deep` (5.0:1) |

Every badge prints its number, so colour is never the only signal.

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
