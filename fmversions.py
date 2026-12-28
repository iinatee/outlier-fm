"""The Football Manager 27 builds this Outlier release was made and checked on (WTS idea 4, 21 Dec 2026).

For each build: FM's version as the game reports it (PlayerSettings.bundleVersion in fm_Data/globalgamemanagers, the
same string the plugin logs as "FM ...") and the SHA-256 of FM's own, untouched copy of every file the installer
replaces. The installer stops before writing anything when the game's version or any of those files is not one of
these (a Steam update, or a file another add-on changed), and says which file it is.

27.2.1.2536568 (Steam, 15 Dec 2026 16:47): hashes read from the owner's PC on 21 Dec 2026, from the installer's backups
of FM's originals (skins\\outlier-backup\\originals), each checked against the installer's own record (state.json).
27.2.1 changed only the gameworld bundle and catalog.bin from 27.2.0; Outlier's patches have been rebuilt on 27.2.1
since B64, so 27.2.0 is not listed.

The plugin keeps its own copy of the version list (plugin/Outlier/Settings.cs, KnownFm): tests/test_installer.py checks
that the two agree.
"""

KNOWN = {
    '27.2.1.2536568': {
        'ui-datacollections_assets_all.bundle': '28e13a210fa04b84b4d90ab4bff968dea8225834608aa19a8dd6fda54ffdac17',
        'ui-globalnavigation_assets_all.bundle': '44c44593a6b752517174ad6d5820fb0520174a67663ab7ced78b9f8e86e89317',
        'ui-tablefactories_assets_all.bundle': '633818c240cd3602f8e43efa7a8adf04d620530d800e2b3cafe9c96673c8f134',
        'ui-tableviews_assets_all.bundle': '290428a9dc143016a4c49d148641440c2845af351b52a337c0f8ad0e7f0bfbfe',
        'ui-tileslayouts_assets_all.bundle': '77a875e1029eb7d399d31f1eb36b2f4d5e54a3faf01cb38b1a7f27a4c0df4531',
        'ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle': '187fda11a002093ce19a6562cc79379d94c2add9a5407e4e107e9243b4ade9a8',
        'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle': '654171076b549f0df65eba272e5f2a4904662771c785644ed2a10229d1d742fa',
        'ui-visualtreeassets_assets_initvisualtreeassetpreload.bundle': 'babf274da61442bdb5259940b9a047d8a761b7142c7699842a69e785e734c6bb',
        'ui-visualtreeassets_assets_introvisualtreeassetpreload.bundle': 'b118be2ff9beefde6ee1c20626cb9d719e40e793fbd21834384f6af080d0055e',
        'ui-visualtreeassets_assets_matchvisualtreeassetpreload.bundle': 'f15c40af7f806eb8d6a186576b1534fc22a10b504b75a1b6925bc81562301fc3',
        'catalog.bin': 'b4ab08fdc9ef7185547ab8a37c2c7304f4ae243d667991b2840aaeb66459a8d8',
    },
}
