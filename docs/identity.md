# Outlier identity

Decided: name **Outlier**, class prefix `.olr-`, variable prefix `--olr-`.
Proposed, awaiting sign-off: everything below.

## Colour roles

Three roles get colour, and they never overlap:

- **Club colour**: interface chrome only (header stripe, active tab, selection outline, crest areas). Never marks data.
- **Pop**: reserved for data that needs attention (the selected player in a scatter, the compared stat, an outlier). Nothing else uses it.
- **Band colours**: judgements of data only (percentiles, attributes, positive and negative).

## Surfaces and text

| Variable | Value | Use |
|---|---|---|
| `--olr-deep` | `#0D0F13` | App background |
| `--olr-base` | `#13161C` | Tiles, panels |
| `--olr-raised` | `#1A1E26` | Headers, cards, inputs |
| `--olr-raised-2` | `#222733` | Selected rows, popovers |
| `--olr-hover` | `#2A3040` | Hover, pressed |
| `--olr-text` | `#E4E7EC` | Main text (14.6:1 on base) |
| `--olr-soft` | `#A8AFBB` | Secondary text (8.2:1 on base) |
| `--olr-muted` | `#8790A0` | Labels on base and raised only (about 4.1:1 on hover) |
| `--olr-pop` | `#FF5FAE` | Data highlight only (6.5:1 on base) |

## Percentile bands

| Band | Range | Value | On base |
|---|---|---|---|
| Blue | 90+ | `#5AA9FF` | 7.4:1 |
| Green | 65–89 | `#45C486` | 8.2:1 |
| Amber | 35–64 | `#F0973A` | about 8:1 |
| Red | under 35 | `#EF5F57` | 5.6:1 |

Badges use `--olr-deep` text on the band colour. Amber leans orange so it isn't confused with a yellow club colour. Every badge prints its number, so colour is never the only signal (green, amber and red are hard to separate with red-green colour blindness).

## Attribute scale (1–20)

1–6 red, 7–10 amber, 11–14 main text (no colour), 15–17 green, 18–20 blue. One scale for players and staff.

## Club colours

Verified in FM27's style bundles (12 Dec 2026):
- FM has no club-colour USS variables. Its purple brand accent (`--brand-theme-ui-base`, `--brand-theme-primary`) drives buttons and active states, and a skin can repoint it.
- FM's sheets define marker classes `.fm-club-primary-color` and `.fm-club-secondary-color` whose only rule is a flag (`--color-primary: true`). Inferred, untested: FM's code paints the club's colour on elements with those classes.

Plan:
1. Start with a club preset sheet that sets `--olr-club`, `--olr-club-2` and `--olr-club-ink` (text that reads on the club colour). Ship a Roda JC preset and a neutral one.
2. Test FM's marker classes on the header stripe and tab underline through layout patches.
3. Later, the plugin can write the preset variables for the managed club.

A preset always names a readable accent, because some clubs' main colour is black or navy.

## Typography

Use FM's built-in font assets (no custom TTF; one caused main-thread stutter before):
- `--typography-family-primary`: ABC Social Regular. Body, headings, values.
- `--typography-family-condensed`: ABC Social Condensed. Table headers, stat labels.
- `--typography-family-international`: Noto Sans. Left as FM sets it.

Unverified: whether ABC Social's figures are tabular. Check in-game.
