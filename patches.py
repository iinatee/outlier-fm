"""Outlier's layout patches, and the command line for running them.

Usage:
  python patches.py patch <folder with FM's bundles> <output folder>
      Runs every patch below on copies read from the first folder; writes the changed bundles to the second.
  python patches.py check <folder with FM's bundles>
      Reads, re-saves and re-reads FM's four interface bundles (in a temporary folder) to show the engine can write them.
  python patches.py list
      Lists the patches.

Never point either folder at the game itself: copy the bundles out first, with FM closed. The installer does all of this.

Each patch is a function registered with @patch(bundle, name). It finds what it changes by name, prints SKIP for anything
missing, and returns a short description of what it changed. Patches run in the order they appear in this file.

Phase 2 has no patches yet: the skin runs on FM's own layouts. Example of the shape (not registered):

    @patch(GAMEWORLD, 'Player profile: mark the attributes panel')
    def profile_marker(ctx):
        t = ctx.tree('PlayerAttributesLargeBlock')
        if not t: print('SKIP: PlayerAttributesLargeBlock not found'); return None
        n = sum(t.add_class(rid, 'olr-profile-attributes') for rid in t.named('AttributesFrame'))
        if n: t.save()
        return f'{n} elements' if n else None
"""
import sys

from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, PATCHES, patch, run, roundtrip  # noqa: F401  (for patches)

# ---------------------------------------------------------------- patches
# (none yet)


# ---------------------------------------------------------------- command line
def main(argv):
    if len(argv) == 3 and argv[0] == 'patch':
        written = run(argv[1], argv[2])
        print(f'{len(written)} bundle(s) written')
    elif len(argv) == 2 and argv[0] == 'check':
        res = roundtrip(argv[1])
        if not all(ok for ok, _ in res.values()): sys.exit(1)
    elif argv == ['list']:
        for b, name, _ in PATCHES: print(f'{b}: {name}')
        if not PATCHES: print('no patches')
    else:
        sys.exit(__doc__)


if __name__ == '__main__':
    main(sys.argv[1:])
