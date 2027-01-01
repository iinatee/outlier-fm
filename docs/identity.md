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
| `--olr-deep` | `#0B1016` | App background |
| `--olr-base` | `#161E28` | Tiles, panels |
| `--olr-raised` | `#1D2632` | Headers, cards, inputs |
| `--olr-raised-2` | `#25303E` | Selected rows, popovers |
| `--olr-hover` | `#2D3A4A` | Hover, pressed |
| `--olr-text` | `#E3E8EE` | Main text (13.6:1 on base) |
| `--olr-soft` | `#A9B3C0` | Secondary text (7.9:1 on base) |
| `--olr-muted` | `#8A95A5` | Labels on base and raised only (about 3.8:1 on hover) |
| `--olr-pop` | `#FF5FAE` | Data highlight only (6.0:1 on base). Magenta: the one hue the attribute scale leaves free. Since 0.9.4 what is ours on the Data Hub's graphs takes the club's own colour; this is the fallback |

## One look for every screen (25 Dec 2026)

My words: "I just need EVERYTHING we've worked on to look more intentional. It comes off as slightly cobbled together." The screens had been made one at a time. The plugin's screens take these from `plugin/Outlier/Olr.cs` (tested by `LookTests.cs`), the sheets from `theme.uss`:

- **Greys and blues**: only the ones in `Olr.cs`. Exceptions (pictures, scales, series) are listed in the test.
- **A panel**: tile fill, one edge, corner 8. Its heading stands in a bar (`Sheet.Band`; 38 high, match pages 30): capitals, FM's condensed face, 16, accent. A heading inside a panel: the same at 14 (`KeyFindings.HeadLbl`).
- **A column's name**: sentence case, 11, muted (`KeyFindings.ColLbl`, `Olr.Words`).
- **Corners**: 2 a bar or mark, 4 a chip or button, 6 a box in a panel, 8 a panel.
- **Buttons**: bar fill with the action edge; the one main button of a place in the stronger blue. Not bold.
- **Won, drawn, lost**: one chip (`Sheet.Result`): green, grey, red, dark letter. **Scores**: "2 - 0". Nothing known: "-".
- **The manager's own club or player** in a list: a wash of the club's colour and the name bold in it (`Sheet.UsMark`, `UsInk`).
- **Letters**: whole sizes from 11 up.

## The two scales: attributes, and percentiles (21 Dec 2026)

My words: "Can attribute and statistic colours be reworked throughout the game such that they follow a fairly standard RAG gradient, pleasing on the eye and on theme with the rest of the skin." This replaces the 12 Dec scale (gold, mint, sky, indigo), kept as the look "Original Outlier". The first version, Classic, was rejected in the game ("the colours wash out"): eight pale steps of nearly one lightness. I then chose five strong colours for attributes and the full gradient for the Data Hub, with percentiles split into eight.

**After 0.32 (25 Dec 2026, when I asked for a "clearer" difference, "a few standard options") both scales start in "Full gradient", "Clear" became "Four colours", and one choice sets both.** The values are in `Scale.cs`; the tables below are those of 0.10 to 0.32. Anything that means good or bad takes its colour from the set: `Olr.Good`, `Olr.Bad`, `Olr.Amber` in the plugin, `--olr-attr-*` in the sheets.

**Attributes, FM's own ratings and words: "Clear".** Neighbouring colours are at least 9 apart (OKLab x 100; Classic had 5.5), none is pale.

| Range | Variable | Colour | On base | On raised 2 |
|---|---|---|---|---|
| 1–4 and 5–7 | `--olr-attr-1`, `-5` | `#F04B54` | 4.7:1 | 3.7:1 |
| 8–9 | `--olr-attr-8` | `#F4812F` | 6.4:1 | 5.1:1 |
| 10–11 and 12–13 | `--olr-attr-10`, `-12` | `#F9B52B` | 9.3:1 | 7.4:1 |
| 14–15 | `--olr-attr-14` | `#8CC63A` | 8.2:1 | 6.5:1 |
| 16–19 and 20 | `--olr-attr-16`, `-20` | `#18B85C` | 6.4:1 | 5.1:1 |

**Percentiles, scores and the verdicts drawn from them: "Full gradient".** My limits (21 Dec: "I want them pretty even"), so that the best stands alone.

| Range | Colour | On base |
|---|---|---|
| 0–14 | `#EC4650` | 4.4:1 |
| 15–29 | `#F0632F` | 5.2:1 |
| 30–44 | `#F58F2A` | 7.1:1 |
| 45–59 | `#F9B52B` | 9.3:1 |
| 60–74 | `#E8CF2E` | 10.7:1 |
| 75–89 | `#94C43A` | 8.2:1 |
| 90–99 | `#43B649` | 6.4:1 |
| 100 | `#14CC73` | 7.9:1 |

A verdict in words takes one of four of these: worse (as 0–14), about average (as 45–59), better (as 90–99), much better (as 100): `--olr-band-low`, `-middle`, `-good`, `-top`. Badge text is `--olr-band-ink` on all of them. Every variable has washes at 16, 26 and 40% (`-a16`, `-a26`, `-a40`). Every figure is printed, so colour is never the only signal, and one look is made for colour-blind players (orange to blue).

- **A percentile** is the share of the *other* players (or clubs) below, equals counting half (`Scale.Percentile`): 100 is the best alone, two level at the top are 99.
- **A rating**, an average or a single match's, has the colour of its percentile among the averages of the league's players with 300 minutes or more (90 early in a season; `Ratings.cs`, `KeyFindings.RatingCol`), FM's own rating pills too, from the frame they are first drawn in (`RatingInk.cs`). One figure has one colour everywhere: 7.10 is the same green for a match and for a season. It is never grey: until this session's league is read, the last one's limits stand (`outlier-probe/ratings.txt`). The small bars of a player's last five matches have theirs too. A new league read's limits start with the next page, never under ratings on screen. Only during a match, where the plugin rests, are FM's five bands seen, in the Data Hub's verdict colours. **A training rating** has fixed limits of its own on the same eight colours, whatever the league does: under 6.20, then from 6.20, 6.50, 6.90, 7.30, 7.70, 8.00 (the level to praise), and the last one from 8.80 (`Ratings.TrainingStep`). Every rating bubble is 44 units wide whatever its digits, and every injury risk bubble 76 (`bubbles.py`).
- **One source:** `plugin/Outlier/Scale.cs`. `python tools/scale_uss.py` writes `styles/scale.uss`, `scale-swatches.uss` and `scale-bands.uss` from it; never edit those by hand.
- **FM's own colours follow:** its red-to-green variables and the classes that judge something in a fixed colour are pointed at the scale. Colours that only name a category stay: cards, competitions, league places, positions, staff jobs, bibs, sponsors, pie slices, set-piece routines, club colours.
- **Not judged, so not on the scale:** attribute rows marked Key and Preferable, a neutral relationship and a zone's share of the pitch are slate or steel; the player's own dot on a strip is white.
- **The key** stands at the end of the Data Hub's tabs, on the pages that show scores, and nowhere else (my words: "I only wanted the key shown in data hub settings - where it's relevant"). Its Colours button opens the panel: Data Hub or Attributes, four looks, 24 swatches for any one step. Saved in `outlier.cfg`, `[Colours] Attributes` and `Percentiles`.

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

13 Dec 2026: I asked for 14–15 to be a clearer green and 12–13 to stay mint, so 14–15 moved from #6EEDB0 to #4ED67E.
