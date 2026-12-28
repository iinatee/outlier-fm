"""Double-ownership check (docs/archive/workflow.md section 7, gate G3).

Lists the target of every selector (its last #id or class, plus the pseudo-state) in each owner's stylesheets and
fails if two owners style the same target. Owners and their sheets come from docs/archive/ownership.md (kept here as a table).
Targets that only the owner's own olr- classes reach are fine by construction (different names per owner), but they
are checked too. Usage: python tools_ownership.py [--list]. Exit code 1 on a clash.

Shared targets that are allowed (e.g. FM's root token holders) go in ALLOWED with the reason."""
import glob, os, re, sys

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'skin', 'outlier')
OWNERS = {
    'Look': ['theme', 'fm-tokens', 'chrome', 'cards', 'sweep', 'character', 'menus'],
    'Screens': ['screens', 'rework', 'profile', 'ultrawide', 'matchday'],
    'Data': ['datahub-look', 'datahub-graphs'],
}
ALLOWED = {':root'}   # token declarations, not element styling
# Clashes found on day 0 (14 Dec 2026) that predate the workflow; each has an ask to remove one side. Reported, but
# they don't fail G3 until the ask's batch. Never add a new clash here: send it back to its author.
KNOWN = {}

def targets(css):
    css = re.sub(r'/\*.*?\*/', '', css, flags=re.S)
    for m in re.finditer(r'([^{}]+)\{', css):
        for sel in m.group(1).split(','):
            sel = sel.strip()
            if not sel or sel.startswith('@'):
                continue
            last = re.split(r'\s+|>', sel)[-1]           # the element the rule lands on
            state = ':'.join(last.split(':')[1:])
            names = re.findall(r'[#.][A-Za-z_][\w-]*', last.split(':')[0]) or [last.split(':')[0]]
            key = names[-1] if names[-1].startswith('#') else names[-1]
            if key.startswith('#') is False:
                ids = [n for n in names if n.startswith('#')]
                key = ids[-1] if ids else key
            yield (key + (':' + state if state else ''), sel)

def _scan(root):
    """(every target with its owners and selectors, the targets two owners style) in the skin folder root"""
    seen = {}
    for owner, sheets in OWNERS.items():
        for name in sheets:
            path = os.path.join(root, 'styles', name + '.uss')
            if not os.path.exists(path):
                continue
            for key, sel in targets(open(path, encoding='utf-8').read()):
                if key in ALLOWED:
                    continue
                seen.setdefault(key, {}).setdefault(owner, set()).add(f'{name}.uss: {sel}')
    def clash(owners):
        # A selector scoped under an owner's own olr- class only reaches that owner's context. Two owners clash when
        # they write the same selector, or when one styles the target everywhere (no ancestor) and the other styles it
        # anywhere outside its own olr- context.
        live = {o: {x.split(': ', 1)[1] for x in sels if '.olr-' not in x.split(': ', 1)[1].rsplit(' ', 1)[0]}
                for o, sels in owners.items()}
        live = {o: v for o, v in live.items() if v}
        if len(live) < 2:
            return False
        allsel = [x for v in live.values() for x in v]
        if len(allsel) != len(set(allsel)):
            return True
        unscoped = {o for o, v in live.items() if any(len(re.split(r'\s+|>', x.strip())) == 1 for x in v)}
        return bool(unscoped)
    return seen, {k: v for k, v in seen.items() if len(v) > 1 and clash(v)}


def new_clashes(root=ROOT):
    """the targets two owners style that aren't KNOWN (gate G3 fails on any), sorted; root is a skin folder (the 16:9
    release's is built by variants.skin)"""
    return sorted(k for k in _scan(root)[1] if k not in KNOWN)


def main():
    seen, clashes = _scan(ROOT)
    if '--list' in sys.argv:
        for k in sorted(seen):
            print(k, '->', ', '.join(sorted(seen[k])))
    for k in sorted(clashes):
        print('CLASH' if k not in KNOWN else 'KNOWN ' + KNOWN[k], k)
        for owner, sels in sorted(clashes[k].items()):
            for s in sorted(sels):
                print('   ', owner, '|', s)
    new = [k for k in clashes if k not in KNOWN]
    print(f'{len(seen)} targets, {len(clashes)} styled by two owners'
          f' ({len(clashes) - len(new)} known with asks, {len(new)} new)')
    return 1 if new else 0

if __name__ == '__main__':
    sys.exit(main())
