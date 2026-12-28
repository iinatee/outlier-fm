# Performance budget

The owner's rule for Outlier: it must never make FM cumbersome. No stutter, no slow screen loads, no log spam. This page
sets the ceilings, says how each is checked, and records the last measurement.

## Skin and layout patches (checked on every push)

`perf_budget.py` runs in CI through `tests/test_perf_budget.py`. Run it by hand with `python perf_budget.py`, and with
`--bundles ORIGINALS PATCHED` to compare patched bundles against FM's originals (needs UnityPy).

| What | Budget | 13 Dec 2026 | Why it costs FM time |
|---|---|---|---|
| Style sheets, total | 150 KB | 75 KB (9 sheets) | Parsed at start, matched on every restyle |
| Any one sheet | 40 KB | 15.5 KB | |
| Selectors | 800 | 352 | Each is tested against the elements FM restyles |
| Selectors ending in `*` | 0 | **1** (`.olr-sp-indicator-list > *`) | Tested against every element in the game |
| Selectors ending in a bare type (`TemplateContainer`, `Button`) | 20 | 17 | Tested against every element of that type |
| Selector depth | 5 parts | 5 | Longer ancestor walks |
| `:hover` selectors | 60 | 35 | Restyles on mouse movement |
| Animated transitions | none (only `0s`) | none | Repaints every frame while running |
| Images: each / total / longest side | 256 KB / 2 MB / 1024 px | none | Decoded and uploaded to the GPU |
| Patched bundle size growth | 3% | +0.6% to +1.4% | Load time |
| Elements a template gains | 40 each, 400 total | most +13, total +58 | Built, styled and laid out every time the screen opens |

A budget is a ceiling, not a target. Raising one is a deliberate change in the same commit as the work that needs it.

Triple-class selectors (`.x.x.x`, from `tools_specificity.py`) are not a cost worth worrying about: Unity buckets a
selector by its last class and the repeats are cheap string checks on an element that already matched.

## Plugin (measured in game)

The plugin writes `BepInEx\outlier-probe\perf.tsv`: one line a minute with FM's frame times and Outlier's own share
(chart draws, per-frame work). It warns in `probe.log` at most once per 10 minutes, only when Outlier's own work is over
budget.

| What | Budget |
|---|---|
| One pizza draw (prefix + postfix) | 2 ms max, 0.5 ms average |
| Outlier's per-frame work (`Runner.Update`) | 0.25 ms max |
| Plugin log, per session | 50 KB, every repeating line capped |
| League-wide reads (when turned on) | spread over frames, no frame more than 2 ms slower (4 ms while a page on screen waits for the first read after a load, ReadPace); cached, not re-read per screen |
| Charts | rebuilt only when their values change, not on every repaint |
| .NET collections (0.7.79) | paced: a small collection each MB allocated (at most every 0.1 s, non-blocking), so none carries several MB of wrappers |
| Garbage from the frame loop (0.7.79) | none: part calls are delegates made once |
| Screen census garbage (0.7.80) | the last walk's element wrappers held, so the next walk reuses them; display read as two flags; no walk by age while nothing changed (one 30-40 s after the last whatever) |

Every IL2CPP wrapper the plugin makes (an element, a value FM hands back, a callback) has a finalizer, so a .NET
collection has to carry every wrapper made since the last one. Left to the runtime, collections came every few MB and
took 7-24 ms in whichever frame tipped them (0.7.78, 19 Dec). `GcPace.cs` asks for a gen0 collection once 1 MB has
been allocated, so none carries several MB. The request is non-blocking: a blocking one would wait for a background
(gen2) collection that is already running, to its end. The runtime can still make a paced collection a gen1, as it does
its own. perf.tsv shows the minute's collections (`net_gc`, `net_gc1`, `net_gc2`), the paced ones (`net_gc_paced`,
`net_gc_paced_ms`, `net_gc_paced_ms_max`) and which parts allocated (`alloc_mb`, `alloc_top_kb`); a slow frame's log
line names the part a collection ran in.

## Logs

FM's `Player.log` should hold no line caused by Outlier. 13 Dec 2026 (03:35 session): none. The earlier ~40
`FormatTextWithArguments` errors from the ported Data Hub row text are gone since the Data Hub moved to the plugin.
BepInEx `LogOutput.log` was 17 KB for that session.
