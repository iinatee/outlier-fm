"""Can FM run what we put in its files? Every element, binding and template reference in the patched bundles is held against
the way FM itself uses it.

    python tools_bindings.py ORIG_DIR PATCHED_DIR             # faults: exit 1 if there are any
    python tools_bindings.py ORIG_DIR PATCHED_DIR --review    # also what FM never does itself in this way, to look at by hand:
                                                              # a value it never reads there, an element it never puts there,
                                                              # and its named elements that are gone (its code may look for them)

Why: a page can be laid out right and still close the game. 0.10.23 put FM's function "show by a number" (made for SIVisible)
on a switch. FM threw InvalidCastException while it built the page, said "Application Error" and closed, for every player's
profile and pop-up. No layout check sees that. FM's own files say which function goes with which element, with which arguments,
so whatever we write must be a combination FM already has:

- a function on this kind of element, in this field;
- a function with these kinds of arguments, in this order;
- a binding of this kind (FM's plain path, or a function) in this field, filled in the same way;
- an element whose properties are of its own kind;
- a template that exists (FM refers to it, or its bundle lists it), under an alias the file declares, aliases in FM's order;
- a tree in which every element stands once, under its own parent, with an id of its own;
- a rule number the file's inline sheet has;
- names set for what is inside (BindingRemapper) with the type FM gives that name.

patches.py runs it after every build and fails the build on a fault. It reads files only.
"""
import os, re, sys
from collections import Counter, defaultdict

GUID = re.compile(r'^[0-9a-f]{32}$')
LOOSE = 'stands nowhere in the template'       # FM builds a template from its root down, so it never meets this one: no fault


def split_args(b):
    """[(type name, payload)] of a visual function's argument bytes: a count, then for each its length, name and value"""
    b, out, i = bytes(b), [], 1
    for _ in range(b[0] if b else 0):
        size = int.from_bytes(b[i:i + 4], 'little'); body = b[i + 4:i + 4 + size]
        if len(body) != size: raise ValueError('cut short')
        n = body[0]; out.append((body[1:1 + n].decode(), body[1 + n:])); i += 4 + size
    if b and i != len(b): raise ValueError('bytes left over')
    return out


def bindings(d, path=()):
    """(field, binding) for every binding in a record: a dict with m_visualFunction, or a function standing alone"""
    if isinstance(d, dict):
        if isinstance(d.get('m_visualFunction'), dict): yield '.'.join(path), d, d['m_visualFunction']
        elif isinstance(d.get('m_target'), dict) and 'm_inputs' in d: yield '.'.join(path), None, d
        else:
            for k, v in d.items(): yield from bindings(v, path + (k,))
    elif isinstance(d, (list, tuple)):
        for v in d: yield from bindings(v, path + ('*',))


def strings(d):
    if isinstance(d, str): yield d
    elif isinstance(d, dict):
        for v in d.values(): yield from strings(v)
    elif isinstance(d, (list, tuple)):
        for v in d:
            if isinstance(v, int): return          # argument bytes
            yield from strings(v)


def what_is(d): return d.get('m_TemplateAlias') or (d.get('m_FullTypeName') or '').split('.')[-1]


def kind_of(r): return (r.get('type') or {}).get('class', '').replace('/UxmlSerializedData', '')


class Known:
    """what FM's own files do"""
    def __init__(self): self.on, self.args, self.shape, self.made, self.guids, self.maps, self.asked, self.direct, self.under, self.names = set(), defaultdict(set), set(), set(), set(), defaultdict(set), defaultdict(set), set(), set(), {}


def facts(tt):
    """(what, key, where) for everything in one object that must be a combination FM has"""
    refs = [r for r in (tt.get('references') or {}).get('RefIds', []) if r.get('data')]
    byid = {r['rid']: r for r in refs}
    whole = [('', {k: v for k, v in tt.items() if k != 'references'}, 0)] + [(kind_of(r), r['data'], r['rid']) for r in refs]
    for kind, d, rid in whole:
        for field, b, f in bindings(d):
            g = f['m_target'].get('m_guid', ''); raw = f['m_inputs']['m_variable'].get('m_argumentBytes') or []
            if b is not None:
                direct = (b.get('m_direct') or {}).get('Path') or {}
                by = b.get('m_kind') == 2                        # only the half that is in use counts: the other may be left over
                yield 'shape', (kind, field, b.get('m_kind'), bool(g) if by else None, None if by else bool(direct.get('m_path'))), rid
                if not by and direct.get('m_path'): yield 'direct', (kind, field, direct['m_path'].split('.')[-1].lower()), rid
            if not g or (b is not None and b.get('m_kind') != 2): continue
            yield 'on', (kind, field, g), rid
            try: args = split_args(raw)
            except Exception as e: yield 'broken', (kind, field, g, str(e)), rid; continue
            yield 'args', (g, tuple(t.replace('SI.VisualScripting.', '') for t, _ in args)), rid
            for i, (t, v) in enumerate(args):
                if 'BindingPath' in t and v[:1] == b'\x01':
                    yield 'asked', (g, i, v[2:].decode('utf-8', 'replace').split('.')[-1].lower()), rid
        for s in strings(d):
            if GUID.match(s): yield 'guid', s, rid
        if kind == 'BindingRemapper':
            for m in d.get('Mappings') or []: yield 'map', (str(m.get('from', '')).lower(), (m.get('type') or {}).get('id')), rid
    for r in refs:
        d = r['data']
        if 'm_FullTypeName' in d and 'm_SerializedData' in d:
            yield 'made', (kind_of(r), d['m_FullTypeName'], kind_of(byid.get(d['m_SerializedData'].get('rid'), {}))), r['rid']
            for c in d.get('m_Children') or []:
                inner = (byid.get(c['rid']) or {}).get('data')
                if inner: yield 'under', (what_is(inner), what_is(d)), c['rid']


def structure(tt, rules=None):
    """what is wrong with a template's tree, whatever FM's own files hold"""
    refs = {r['rid']: r for r in (tt.get('references') or {}).get('RefIds', []) if r.get('data')}
    if 'm_VisualTree' not in tt: return
    els = {k: r['data'] for k, r in refs.items() if 'm_Children' in r['data'] and 'm_Id' in r['data']}
    held, ids, props = defaultdict(list), defaultdict(list), defaultdict(list)
    for k, d in els.items():
        ids[d['m_Id']].append(k)
        for c in d['m_Children']:
            if c['rid'] not in els: yield k, f"child {c['rid']} isn't there"
            else:
                held[c['rid']].append(k)
                if els[c['rid']].get('m_Parent', {}).get('rid') != k: yield c['rid'], f'stands in {k}, names another as its parent'
        s = (d.get('m_SerializedData') or {}).get('rid', -2)
        if s in refs:
            props[s].append(k); u = refs[s]['data'].get('uxmlAssetId')
            if u is not None and u != d['m_Id']: yield k, f'its properties are those of element id {u}'
        if rules is not None and d.get('m_RuleIndex', -1) >= rules: yield k, f"inline rule {d['m_RuleIndex']} of {rules}"
    for k, by in held.items():
        if len(by) > 1: yield k, f'stands in {len(by)} places'
    for name, group in (('id', ids), ('properties', props)):
        for v, by in group.items():
            if len(by) > 1: yield by[1], f'shares its {name} with {by[0]}'
    root = (tt['m_VisualTree'] or {}).get('rid'); seen, todo = set(), [root]
    while todo:
        k = todo.pop()
        if k in seen or k not in els: continue
        seen.add(k); todo += [c['rid'] for c in els[k]['m_Children']]
    if root in els:
        for k in els:
            if k not in seen and kind_of(refs[k]) != 'UxmlObjectAsset': yield k, LOOSE
    have = [u['alias'] for u in tt.get('m_Usings') or []]
    for k, d in els.items():
        a = d.get('m_TemplateAlias')
        if a and a not in have: yield k, f'its template {a!r} is not declared'
    if have != sorted(have, key=lambda s: s.encode('utf-16-be')): yield 0, 'templates declared out of order'


def names(tt):
    """how often each name stands in the template: FM's code finds some of its elements by name"""
    refs = {r['rid']: r['data'] for r in (tt.get('references') or {}).get('RefIds', []) if r.get('data')}; out, seen, todo = Counter(), set(), [(tt.get('m_VisualTree') or {}).get('rid')]
    while todo:
        k = todo.pop(); d = refs.get(k)
        if k in seen or not d or 'm_Children' not in d: continue
        seen.add(k); todo += [c['rid'] for c in d['m_Children']]
        n = (refs.get((d.get('m_SerializedData') or {}).get('rid')) or {}).get('name')
        if n: out[n] += 1
    return out


def objects(folder):
    import engine
    for f in sorted(os.listdir(folder)):
        if not f.endswith('.bundle'): continue
        env = engine.load(folder, f); trees = {}
        for o in env.objects:
            if o.type.name == 'AssetBundle': yield f, '', {'numbers': {k for k, _ in o.read_typetree()['m_Container'] if GUID.match(k)}}, None
            if o.type.name != 'MonoBehaviour': continue
            try: trees[o.path_id] = o.read_typetree()
            except Exception: continue
        for tt in trees.values():
            sheet = trees.get((tt.get('inlineSheet') or {}).get('m_PathID'))
            yield f, tt.get('m_Name', ''), tt, (len(sheet['m_Rules']) if sheet and 'm_Rules' in sheet else None)


def learn(folder):
    """what FM does, and the faults of our kind FM's own files have (left alone)"""
    k = Known(); odd = set()
    for f, name, tt, rules in objects(folder):
        if 'numbers' in tt: k.guids |= tt['numbers']; continue          # what the file holds, by the number FM loads it with
        for what, key, _ in facts(tt):
            if what == 'args': k.args[key[0]].add(key[1])
            elif what == 'map': k.maps[key[0]].add(key[1])
            elif what == 'asked': k.asked[key[:2]].add(key[2])
            elif what == 'guid': k.guids.add(key)
            elif what != 'broken': getattr(k, what).add(key)
        odd |= {(f, name, why) for _, why in structure(tt, rules)}
        if 'm_VisualTree' in tt: k.names[f, name] = names(tt)
    return k, odd


def faults(known, odd, folder, asked=None):
    """[(bundle, object, record, what is wrong)]. asked: a list that gets what FM never does in this way, though it
    may well be able to: (what it is, bundle, object, record)"""
    out = []
    for f, name, tt, rules in objects(folder):
        if 'numbers' in tt: continue
        def bad(rid, why): out.append((f, name, rid, why))
        for what, key, rid in facts(tt):
            if what == 'broken': bad(rid, f'{key[0]}.{key[1]}: arguments of {key[2]} {key[3]}')
            elif what == 'on' and key not in known.on: bad(rid, f'{key[0]}.{key[1]}: FM never puts function {key[2]} there')
            elif what == 'args' and key[1] not in known.args[key[0]]: bad(rid, f'function {key[0]} with arguments {key[1]}: not FM\'s')
            elif what == 'shape' and key not in known.shape: bad(rid, f'{key[0]}.{key[1]}: a binding of kind {key[2]} filled in this way (function {key[3]}, path {key[4]}) is not in FM')
            elif what == 'made' and key not in known.made: bad(rid, f'{key[1] or key[0]} with the properties of {key[2] or "nothing"}')
            elif what == 'guid' and key not in known.guids: bad(rid, f'{key}: nothing of FM\'s has this number')
            elif what == 'map' and key[0] in known.maps and key[1] not in known.maps[key[0]] and key[1]: bad(rid, f'name {key[0]!r} given type {key[1]}')
            elif what == 'asked' and asked is not None and key[2] not in known.asked[key[:2]]: asked.append((f'function {key[0]} asks for {key[2]!r}', f, name, rid))
            elif what == 'direct' and asked is not None and key not in known.direct: asked.append((f'{key[0]}.{key[1]} reads {key[2]!r}', f, name, rid))
            elif what == 'under' and asked is not None and key not in known.under: asked.append((f'{key[0]} stands in {key[1]}', f, name, rid))
        if asked is not None and 'm_VisualTree' in tt:
            asked += [(f'FM\'s element {n!r} is gone', f, name, 0) for n in known.names.get((f, name), Counter()) - names(tt)]
        for rid, why in structure(tt, rules):
            if why != LOOSE and (f, name, why) not in odd: bad(rid, why)
    return out


def check(orig, patched, log=print):
    known, odd = learn(orig); found = faults(known, odd, patched)
    for f, name, rid, why in found: log(f'FAULT: {name} ({rid}): {why}')
    return found


def main(argv):
    review = '--review' in argv; argv = [a for a in argv if a != '--review']
    if len(argv) != 2: sys.exit(__doc__)
    known, odd = learn(argv[0]); asked = [] if review else None; found = faults(known, odd, argv[1], asked)
    for f, name, rid, why in found: print(f'FAULT: {name} ({rid}): {why}')
    seen = defaultdict(set)
    for why, f, name, rid in asked or (): seen[why].add(name)
    for why, names in sorted(seen.items()): print(f'review: {why}: {", ".join(sorted(names))}')
    print(f'{len(known.on)} uses of functions known from FM, {len(found)} faults')
    if found: sys.exit(1)


if __name__ == '__main__':
    main(sys.argv[1:])
