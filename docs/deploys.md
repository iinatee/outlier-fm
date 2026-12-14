# Deploy ledger

One line per deployed batch, newest first. Gate only. Details are in the batch record
(`Fm Skin/workflow/batches/B<n>.md` in the project files).

| Batch | Deployed (UTC) | Integration commit | Plugin | Read-back | Verdicts |
|---|---|---|---|---|---|
| B8 | 14 Dec 02:19 | `a3d9308` (Screens a3d9308, Data 96305ea) | 0.7.37 (`0bcbfc5b…`) | 4 files identical | S03 D07 PASS |
| B9 | 03:15 | 72207f4 | 0.7.37 | 4 files identical; S03 last three PASS (S03 closed); processing card seen |
| B10 | 03:30 | 8c9daca+facd446 | 0.7.38 (`fab608ae…`) | 5 files identical; L10 S06 PASS, S07 D08 FAIL, D09 half |
| B11 | 03:40 | 4862ce9+e9fb3a6 | 0.7.39 (`e24f0b07…`) | 5 files identical; L10/L11 S07-names D08 PASS, D09 chip FAIL 2 |
| B12 | 03:53 | ad4cac8 | 0.7.40 (`0b715f28…`) | 4 files identical; S08 ties PASS, D09 chip FAIL 3 -> Reviewer |
| B13 | 04:12 | 1e15359 | 0.7.41 (`3bffa0ba…`) | 6 files identical; S07 subs + S09 PASS, S08 ties v2/CL FAIL, D09 FAIL 4 (fallback 156 > 146 px) |
| B14 | 04:15 | 6c0fe68 | 0.7.42 (`64d7b57f…`) | plugin only, identical; D09 chip PASS |
| B15 | 04:22 | 02b0eb5 | 0.7.42 | 4 files identical; S08 CL PASS, S10 partial (Summervil... cut) |
| B16 | 04:29 | aaa46d9 | 0.7.42 | 3 files identical; S10 PASS, S08 ties FAIL 3 -> Reviewer |
| B17 | 04:41 | 118ec71 | 0.7.42 | 3 files identical; S08 ties a4 FAIL (2 names ~6 px short) |
| B18 | 04:50 | 81d25ce | 0.7.42 | 2 files identical; S08 ties PASS (closed); A3 audit filed |
| B19 | 05:0x | eaf1792 | 0.7.42 | menus.uss identical; L12 Video Guides PASS |
| B20 | 05:12 | 3b993c2 | 0.7.42 | 8 files identical; S11 caption + S14 half row PASS, S13 FAIL |
| B21 | 05:2x | 7829932 | 0.7.43 (`87ee8aa5…`) | plugin only, identical; S14 projection colour PASS |
| B22 | 05:31 | 9228d93 (Screens 29620a2) | 0.7.43 | tableviews `35f6c421…`, gameworld `fb18156b…`, global `49624722…`, rework.uss `1fbd1143…`, state `7d7ae2fc…`, identical; S15 S16 PASS, S12 2/3, S13 + L12b FAIL; match-day audit -> S17, L13 |
| B23 | 06:01 | 9b07cae (Screens 93ac6f4 + Look 1167046) | 0.7.43 | gameworld `270cfa03…`, chrome `85eb285f…`, menus `64e5f5fc…`, rework `25d487b7…`, state `d72ef675…`, identical; L13 PASS, S12 + L12b FAIL 2, S13 parked (Nathan), S17 dumps |
| B24 | 06:35 | 9a400f3 merge | 0.7.43 | gameworld `4272beb8…`, global `330d4647…`, matchday `a1cfbb29…`, rework `3be36ad0…`, state `64f4512a…`, identical; S12 FAIL 3, S17 form/meta/texts PASS |
| B25 | 06:53 | 59da0e6 merge | 0.7.43 | gameworld `21faec0a…`, rework `d58f9d1c…`, state `64f498fd…`, identical; S12 PASS (closed), Breaking News table PASS |
| B26 | 07:16 | a9bf19c (Look d49bf5d + Screens 665fa39) | 0.7.43 | fm-tokens `7d47d484…`, sweep `6c529e68…`, gameworld `79dd6429…`, rework `3748f457…`, state `7cfcff89…`, identical; L14 PASS, S24 footnote PASS. Workflow paused after this batch. |
| B51 | 19:22 | 93161b7 (Screens, Reviewer rev 3) | 0.7.54 | tileslayouts 5c91a994, gameworld 53754d69, state acc5eaf1, identical; Stages league page PASS (closed) |
| B50 | 19:12 | c2baad4 (Screens, Reviewer rev 2) | 0.7.54 | tileslayouts 5cb26c25, state f77c388d, identical; league page FAIL 4 (2 cuts) |
| B49 | 19:02 | 15cb658 (Screens) | 0.7.54 | tileslayouts 74496cba, gameworld 46f9900f, rework 26203d65, state a66bb3c7, identical; Dynamics opens (E9 closed on FM layout) |
| B47/B48 | 18:50 | fc9a829, 0c9330c (Screens) | 0.7.54 | tileslayouts 1853f8f3, gameworld 62e62749; CRASH on Squad > Dynamics, rolled back to B45 bundles; preview header PASS; league table FAIL 3 |
| B45 | 18:39 | c69cb97 (Screens) | 0.7.54 | matchday 629560ff, identical; stadium line PASS |
| B44 | 18:29 | f2e188f (Look), 9c5c0d9 (Screens) | 0.7.54 | tableviews a38ebb35, tileslayouts 76aae0dd, gameworld 21587288, matchday a837989e, profile e7b3b5ff, chrome 21b5b82f, state 9809a6cc, identical; L18, L19, pizza load PASS; league table FAIL 2 |
| B43 | 18:08 | Screens league table/Dynamics/half rows | 0.7.53 | tableviews 2d4a72d0, tileslayouts 9378a329, gameworld d6ce81ae, state e21904c0, identical; half rows PASS; E9 FAIL 2 (Reviewer) |
| B42 | 18:05 | Look L18 att 1 | 0.7.53 | chrome 5fa01b79, plugin 8ce83b13, identical; pizza colours PASS; L18 FAIL 1 |
| B41 | 17:55 | Screens | 0.7.51 | tileslayouts 84836793, profile b8edb158, plugin 786236ca, identical; D14b, Club History, F8 PASS; E9 FAIL 1 |
| B40 | 17:47 | Screens S31 Reviewer | 0.7.50 | rework 80c399a2, identical; S31 PASS; D14b FAIL 1 |
| B39 | 16:22 | 7c08d90 (Screens, Reviewer plan) | 0.7.49 | gameworld 3bd5d668…, state d72b11a7…, identical; BUG2 PASS (closed) |
| B38 | 16:05 | b88cb85 (Screens) | 0.7.49 | gameworld 679187f3…, rework acfcf860…, state 04790c0a…, identical; BUG2 FAIL 2 -> Reviewer |
| B37 | 15:58 | 05e372a (Screens) | 0.7.49 | gameworld 2669e56c…, rework a0f1139e…, state ca614a25…, identical; BUG1 Set Pieces PASS, BUG2 tactics feedback FAIL 1 |
| B36 | 15:49 | c0e1345 (Screens) + c65c3e4 (Data) | 0.7.49 (20404721…) | matchday ebf68105…, state 22c1c18a…, plugin identical; F6 PASS (closed), D14 PASS on fixture lists |
| B35 | 15:38 | 5e05733 (Screens) | 0.7.48 | tableviews a38ebb35…, matchday e75129c8…, state 9311d58f…, identical; S29 PASS, F6 fail 3 (Reviewer) |
| B34 | 15:32 | 6e71978 (Screens) | 0.7.48 | gameworld 679187f3…, tableviews 1be2689d…, state 94dfeebb…, identical; S28 PASS |
| B33 | 15:26 | 309646f (Screens) + 5175754 (Data) | 0.7.48 (023e7920…) | gameworld 752bc2a8…, tableviews 20553f65…, matchday 0355a021…, state 0277bb45…, identical; D13 S29 PASS, F6 fail 2 |
| B32 | 15:21 | 651188f (Screens) + 49e3019 (Data) | 0.7.47 (bc501bb2…) | gameworld eec15276…, tileslayouts 65efd736…, tableviews 98caff0e…, global 769fbc46…, rework dae5cdbe…, state b3626bff…, identical; S30 S27 D11 D12 PASS, S28 S31 fail 1 |
| B31 | 15:12 | d20b115 (Screens) + 1d827ad (Data) | 0.7.46 (e44f535e…) | gameworld 889e3e6c…, tileslayouts a0129a52…, matchday fb4c988d…, rework 5aedfdcd…, state e7f5cabf…, identical; F1 F4 F5 D10 PASS, F6 D11 D12 fail 1, S29/F7 partial |
| B30 | 14:29 | 7bfb5c2 (Data) | 0.7.45 (be2f8efa…) | plugin only, identical; L17 PASS (closed) |
| B29 | 14:20 | af9e8d8 (Screens) | 0.7.44 | screens `c54beb19…`, state `e3d673d9…`, identical; S23 PASS (closed) |
| B28 | 14:11 | 11de115 (Screens) | 0.7.44 | gameworld `7d8cb4b9…`, rework `8bac9129…`, screens `b9243ca8…`, state `2e40f01b…`, identical; S26 PASS, S23 part 1 PASS (rest dumped) |
| B27 | 08:39 (toured 14:0x) | f1c3262 + f3a2181 + 00df994 merged | 0.7.44 (`c260d576…`) | gameworld `f66c954a…`, global `112fd399…`, rework `9fbcc18c…`, state `64425c69…`, plugin, identical; S25 L15 PASS, L16 timing taken, S23 dumps |
| B7 | 14 Dec 02:09 | `6a1b26e` (Look abdd5b9, Screens 545a729, Data 446ed85) | 0.7.36 (`3f4b00c5…`) | 5 files identical | L09 PASS; S03 FAIL (2, Reviewer); D07 FAIL; D02 parked |
| B6 | 14 Dec 01:58 | `366c29f` (Look b7aa510, Screens ca724f7, Data 7fad3ed) | 0.7.35 (`6c8cfa66…`) | 5 files identical | S04 S05 L08 PASS; D02 FAIL (4); L09 superseded |
| B5 | 14 Dec 01:49 | `9ef9039` (Look 618a793, Screens d4313d8, Data 9ef9039) | 0.7.34 (`6a10f5fe…`) | 7 files identical | L01 D03 PASS; D02 parked; S05 FAIL (2, Reviewer); S03 FAIL |
| B4 | 14 Dec 01:37 | `0190d7e` (Look 6fd321b, Screens f32e1b4, Data fb117a8) | 0.7.32 (`bfa75993…`) | 8 files identical | D01 D06 L07 PASS; D03 L01 FAIL (2, Reviewer); S05 part, S04 FAIL |
| B3 | 14 Dec 01:31 | `5ce11b9` (Look 9ff90c6, Screens 3a13b27, Data 6b00aa7) | 0.7.30 (`6d412b31…`) | 12 files identical | L04 L05 L06 S02 G01 D04 D05 PASS; S04 D03 FAIL (1), D01 D02 FAIL (2, Reviewer) |
| B2 | 14 Dec 01:16 | `0c4976d` (Look 987d371, Screens 8691a73, Data 62efa02) | 0.7.29 (`6a3f8ab5…`) | 6 files identical | L02 PASS, L03 PASS, L01 FAIL (scrollbar) |
| B1 | (review only) | on PC: yme5e1 `0935035` | 0.7.28 (`6b297f01…`) | PC = `deploy/history/B0-pre-gate` | KF icon, expanded table, report colours PASS; form dates, picker, world captions, Eredivisie overview FAIL |
| B0 | 14 Dec 00:49 (by the 13 Dec skin thread) | `87be5ca` = yme5e1 0935035 + v0lwia a3b3e61 + obgpka; main `1398c39` | 0.7.28 (`6b297f01…`) | n/a | baseline |

Backups: `Fm Skin/deploy/history/<batch>/` (B0-pre-gate holds the PC state before Gate's first deploy). Git tags can't be
pushed from the cloud sessions, so batch points are the commits in this table.
