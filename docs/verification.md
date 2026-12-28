# Verification log

## 12 Dec 2026: Phase 2 skeleton

FM27 after its 9 Dec 2026 update, files untouched (Steam "Verify integrity of game files" run by the owner the same day).

**In-game:** the `outlier` skin folder loads from Preferences and FM shows its default look (home overview checked at 3440 × 1440).

**Patcher, on copies of the untouched files:**
- `python patches.py check`: all four interface bundles read, re-save and read back with the same objects.

  | Bundle | Objects | Size before → after |
  |---|---|---|
  | `ui-tableviews_assets_all` | 915 | 369,013 → 373,393 |
  | `ui-tileslayouts_assets_all` | 4,209 | 936,758 → 944,116 |
  | `ui-visualtreeassets_assets_gameworldvisualtreeassetpreload` | 5,139 | 9,373,377 → 9,452,502 |
  | `ui-visualtreeassets_assets_globalvisualtreeassetpreload` | 2,008 | 3,763,849 → 3,802,360 |

- Installer end to end, on a copied game folder with two throwaway test patches (not in the repo): it backed up and patched
  only the two bundles with patches, the added class was there after reloading, `catalog.bin` changed in exactly 8 bytes
  (two CRCs set to 0, the other bundles kept theirs), and uninstall restored every file to its original hash.
- The CRC finder locates all four bundles in the real `catalog.bin`.

**Not yet checked:** FM loading a patched bundle (comes with the first real patch).

### Hashes of the untouched files (SHA-256)

| File | SHA-256 |
|---|---|
| `catalog.bin` | `218333d9920b4c417d418bcc37f718886d8cec6a78ec6053012af0c81aeb8d22` |
| `ui-tableviews_assets_all.bundle` | `290428a9dc143016a4c49d148641440c2845af351b52a337c0f8ad0e7f0bfbfe` |
| `ui-tileslayouts_assets_all.bundle` | `77a875e1029eb7d399d31f1eb36b2f4d5e54a3faf01cb38b1a7f27a4c0df4531` |
| `ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle` | `0c6e0b252f2084f8f9ac38d69d3269335b38a9becadcded5ad8f28d9898fe092` |
| `ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle` | `654171076b549f0df65eba272e5f2a4904662771c785644ed2a10229d1d742fa` |

## 12 Dec 2026: Phase 3, first colour pass

**In-game** (the owner's screenshots, 3440 × 1440, Portal overview and Squad with the First Team menu open): the sheets load and
every value lands as written, sampled from the screenshot: background `#0F151D`, tiles `#161E28`, header `#1D2632` with
Roda's title-bar yellow as a 3px stripe under it, Continue slate-blue, dropdown menu on the raised panel. No broken text
colours in the header with a light club colour.

**Tile patches, on a copy of the untouched `ui-tileslayouts_assets_all.bundle`** (hash as above): 66 layouts / 270 tiles
and 27 bottom rows changed; the written bundle reads back (4,216 objects). Not yet deployed.

## Phase 3 polish batch (12 Dec 2026, 22:0x)
Selectors checked against FM's templates and stylesheets (gameworld + global visual trees, all FM style rules); every FM variable used is defined by FM.
Player.log from the previous run: no USS or bundle errors (only Unity's standard PanelSettings warnings).
Deployed and re-read from the PC, all hashes equal the build: catalog ef366b985c06, datacollections dcb64ffd9c81, tableviews dcb7d5442f20, tiles cbb7590665c7, gameworld 212e064284cc, global 78f12a40788b. Original datacollections 28e13a210fa0 (post Steam Verify) backed up.
