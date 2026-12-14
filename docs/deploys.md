# Deploy ledger

One line per deployed batch, newest first. Gate only. Details are in the batch record
(`Fm Skin/workflow/batches/B<n>.md` in the project files).

| Batch | Deployed (UTC) | Integration commit | Plugin | Read-back | Verdicts |
|---|---|---|---|---|---|
| B2 | 14 Dec 01:16 | `0c4976d` (Look 987d371, Screens 8691a73, Data 62efa02) | 0.7.29 (`6a3f8ab5…`) | 6 files identical | L02 PASS, L03 PASS, L01 FAIL (scrollbar) |
| B1 | (review only) | on PC: yme5e1 `0935035` | 0.7.28 (`6b297f01…`) | PC = `deploy/history/B0-pre-gate` | KF icon, expanded table, report colours PASS; form dates, picker, world captions, Eredivisie overview FAIL |
| B0 | 14 Dec 00:49 (by the 13 Dec skin thread) | `87be5ca` = yme5e1 0935035 + v0lwia a3b3e61 + obgpka; main `1398c39` | 0.7.28 (`6b297f01…`) | n/a | baseline |

Backups: `Fm Skin/deploy/history/<batch>/` (B0-pre-gate holds the PC state before Gate's first deploy). Git tags can't be
pushed from the cloud sessions, so batch points are the commits in this table.
