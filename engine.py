"""Outlier's bundle patching engine.

Reads FM27's interface bundles with UnityPy, lets named patches change them, and writes the result. The machinery comes
from the owner's ctrl27-ultrawide patcher (the owner's own code, MIT): the two UnityPy fixes for saving these files, the element Tree
helper and the builders for visual-function arguments, byte-exact with FM's.

Patches themselves live in patches.py. Every patch finds its targets by name and prints SKIP when something it looks for
is missing, so a game update degrades the skin instead of breaking the game.

Needs Python 3.10+ and UnityPy 1.25.4.
"""
import copy, os, struct, tempfile

import UnityPy

# ---------------------------------------------------------------- UnityPy fixes (needed to save FM's bundles)
# 1. UnityPy 1.25.4 reads these files but fails writing them back ("'NoneType' object has no attribute 'm_MetaFlag'") on
#    references it has no type for. Skip those when writing, as it already does when reading.
from UnityPy.helpers import TypeTreeHelper as _tth
_write_value = _tth.write_value


def _write_value_safe(value, node, writer, config):
    if node is None: return
    if node.m_Type == 'ReferencedObject' and isinstance(value, dict):
        for c in node.m_Children:
            if c.m_Type == 'ReferencedObjectData': value.setdefault(c.m_Name, None)
    return _write_value(value, node, writer, config)


_tth.write_value = _write_value_safe

# 2. UnityPy reads an object from its original bytes even after save_typetree(), so a second patch that opens the same object
#    would start from the original and its save would throw away the first patch's changes. Every saved tree is kept and
#    handed back on the next read, so the patches' changes add up.
from UnityPy.files.ObjectReader import ObjectReader as _OR
_saved_trees = {}
_or_read, _or_save = _OR.read_typetree, _OR.save_typetree


def _read_kept(self, *a, **k):
    kept = _saved_trees.get(id(self))           # the object itself is kept too, so its id can't be reused meanwhile
    if not a and not k and kept and kept[0] is self: return kept[1]
    return _or_read(self, *a, **k)


def _save_kept(self, tree, *a, **k):
    _saved_trees[id(self)] = (self, tree)
    return _or_save(self, tree, *a, **k)


_OR.read_typetree, _OR.save_typetree = _read_kept, _save_kept

# ---------------------------------------------------------------- bundles
# The interface bundles in <FM27>\fm_Data\StreamingAssets\aa\StandaloneWindows64\ that patches may change.
TABLE_VIEWS = 'ui-tableviews_assets_all.bundle'
TILE_LAYOUTS = 'ui-tileslayouts_assets_all.bundle'
GAMEWORLD = 'ui-visualtreeassets_assets_gameworldvisualtreeassetpreload.bundle'
GLOBAL = 'ui-visualtreeassets_assets_globalvisualtreeassetpreload.bundle'
DATA_COLLECTIONS = 'ui-datacollections_assets_all.bundle'
INTRO = 'ui-visualtreeassets_assets_introvisualtreeassetpreload.bundle'   # main menu, new game (menus.py)
INIT = 'ui-visualtreeassets_assets_initvisualtreeassetpreload.bundle'     # start-up screens: photosensitivity warning (menus.py)
GLOBAL_NAV = 'ui-globalnavigation_assets_all.bundle'                     # FM's page groups (navigation.py)
TABLE_FACTORIES = 'ui-tablefactories_assets_all.bundle'                  # what each table column is (playerviews.py)
UI_BUNDLES = (TABLE_VIEWS, TILE_LAYOUTS, GAMEWORLD, GLOBAL, DATA_COLLECTIONS, INTRO, INIT, GLOBAL_NAV, TABLE_FACTORIES)


def load(folder, name):
    return UnityPy.load(os.path.join(folder, name))


def save(env, path):
    with open(path, 'wb') as f:
        f.write(env.file.save(packer='lz4'))       # uncompressed output is about 73 MB for the gameworld bundle


def objects_by_name(env):
    """{name: object} for every named MonoBehaviour (templates, table views, grid compositions)"""
    out = {}
    for o in env.objects:
        if o.type.name != 'MonoBehaviour': continue
        try: out[o.peek_name()] = o
        except Exception: pass
    return out


# ---------------------------------------------------------------- templates (VisualTreeAssets)
class Tree:
    """A UI Toolkit template opened for editing. Each element is a managed-reference record (references.RefIds) whose
    properties sit in a second record (its m_SerializedData). Call save() once when done with the template."""

    def __init__(self, o):
        self.o = o; self.tt = o.read_typetree(); self.R = self.tt['references']['RefIds']
        self.refs = {r['rid']: r for r in self.R}
        self.ids = {r['data'].get('m_Id') for r in self.R if r.get('data')}
        self.next = max(self.refs) + 1

    def sd(self, r):
        """an element record's properties record"""
        x = self.refs.get((r.get('data') or {}).get('m_SerializedData', {}).get('rid'))
        return x if x and x.get('data') else None

    def named(self, n):
        """rids of the elements named n"""
        return [rid for rid, r in self.refs.items() if self.sd(r) and self.sd(r)['data'].get('name') == n]

    def with_class(self, cls):
        """rids of the elements carrying class cls"""
        return [rid for rid, r in self.refs.items() if cls in ((r.get('data') or {}).get('m_Classes') or [])]

    def children(self, rid):
        return [k['rid'] for k in self.refs[rid]['data'].get('m_Children', [])]

    def rid(self):
        self.next += 1; return self.next - 1

    def uid(self, start):
        while start in self.ids: start += 1
        self.ids.add(start); return start

    def plain_ve(self):
        return next(r for r in self.R if (r.get('data') or {}).get('m_FullTypeName') == 'UnityEngine.UIElements.VisualElement' and self.sd(r))

    def add_ve(self, parent, classes, name, uid_start, type_name=None, sd_template=None):
        """a new element under parent (not yet placed among its children: insert {'rid': rid} where it belongs).
        A plain VisualElement unless type_name and sd_template (a properties record to copy) say otherwise."""
        src = self.plain_ve(); el = copy.deepcopy(src); sd = copy.deepcopy(sd_template or self.sd(src))
        erid, srid, uid = self.rid(), self.rid(), self.uid(uid_start)
        el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_Classes': classes,
                                             'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
        if type_name: el['data']['m_FullTypeName'] = type_name
        sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid; sd['data']['name'] = name; sd['data']['name_UxmlAttributeFlags'] = 1
        self.R.extend([el, sd]); self.refs[erid] = el; self.refs[srid] = sd
        return erid, sd

    def clone(self, src, src_rid, parent, uid_start, classes=None):
        """copy element src_rid (and its children) from tree src into this tree under parent; returns the new rid"""
        el = copy.deepcopy(src.refs[src_rid]); sd = copy.deepcopy(src.sd(src.refs[src_rid]))
        erid, srid, uid = self.rid(), self.rid(), self.uid(uid_start)
        kids = el['data'].get('m_Children', [])
        el['rid'] = erid; el['data'].update({'m_Id': uid, 'm_Parent': {'rid': parent}, 'm_Children': [], 'm_SerializedData': {'rid': srid}, 'm_RuleIndex': -1})
        if classes is not None: el['data']['m_Classes'] = classes
        sd['rid'] = srid; sd['data']['uxmlAssetId'] = uid
        self.R.extend([el, sd]); self.refs[erid] = el; self.refs[srid] = sd
        for k in kids: el['data']['m_Children'].append({'rid': self.clone(src, k['rid'], erid, uid_start)})
        return erid

    def add_class(self, rid, cls):
        classes = self.refs[rid]['data'].setdefault('m_Classes', [])
        if cls in classes: return False
        classes.append(cls); return True

    def save(self): self.o.save_typetree(self.tt)


# ---------------------------------------------------------------- visual-function arguments
# FM's encoding: a count byte, then per argument a u32 length, the type name (7-bit varint length) and the payload.
def v7(n):
    """a 7-bit varint, .NET BinaryWriter style"""
    out = bytearray()
    while True:
        c = n & 0x7f; n >>= 7; out.append(c | (0x80 if n else 0))
        if not n: return bytes(out)


def vs(b): return v7(len(b)) + b
def arg(tn, payload): body = vs(tn) + payload; return struct.pack('<I', len(body)) + body


STR_T = b'SI.VisualScripting.StringVisualArg'
STRLIST_T = b'SI.VisualScripting.StringListVisualArg'
TL_T = b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.TranslationArg]'
BOOL_T = b'SI.VisualScripting.BooleanVisualArg'
INT_T = b'SI.VisualScripting.Int32VisualArg'
PL_T = b'SI.VisualScripting.StructListVisualArg`1[SI.Bindable.BindingPath]'
ENUM_T = b'SI.VisualScripting.EnumVisualArg`1[SI.VisualScripting.GeneralVisualFunction+ComparisonOperator]'
KEY_T = b'SI.Bindable.BindingKeyVisualArg'
GP_T = b'SI.VisualScripting.GenericVisualArg`1[SI.Bindable.BindingPath]'
ASSET_T = b'SI.VisualScripting.AssetReferenceVisualArg'


def string_list_arg(items):
    """one StringListVisualArg (e.g. a table's column ids), with its count byte, as FM's TeamShapeSelectionTableBlock_6x8
    passes columns to its init function"""
    return b'\x01' + arg(STRLIST_T, v7(len(items)) + b''.join(b'\x01' + vs(i.encode()) for i in items))


def path_vf_arg(path):
    """a BindingPath argument (no count byte)"""
    return arg(GP_T, b'\x01' + vs(path.encode()))


def asset_arg(guid):
    """an asset reference argument (no count byte)"""
    return arg(ASSET_T, vs(guid.encode()) + b'\x01\x00\x01\x00')


def text_args(fmt, paths=()):
    """FM's text format function: a format string such as "[%fraction#1-1.1]" and the values it takes"""
    return b'\x02' + arg(STR_T, b'\x01' + vs(fmt.encode())) + arg(TL_T, b'\x01' + v7(len(paths)) + b''.join(vs(p.encode()) + b'\x01\x011\x01\x00\x00' for p in paths))


def range_bar_args(inverted, lo, hi, val):
    """BindAndMapRangesToProgressBar: inverted, then [min, max, value] paths"""
    return b'\x02' + arg(BOOL_T, b'\x01' if inverted else b'\x00') + arg(PL_T, v7(3) + b''.join(b'\x01' + vs(p.encode()) for p in (lo, hi, val)))


def compare_args(a, b, op=4):
    """BindFloatToFloatBindingVisible: visible when a <op> b (4 = greater than)"""
    return b'\x04' + arg(ENUM_T, struct.pack('<i', op)) + arg(KEY_T, b'\x00') + arg(GP_T, b'\x01' + vs(a.encode())) + arg(GP_T, b'\x01' + vs(b.encode()))


def int_class_args(path, op, k, cls_a, cls_b, b1=True, b2=False):
    """BindIntComparisonToAOrBUssClass: class A when <path> <op> k, else class B (op 2 = equal)"""
    return (b'\x07' + arg(GP_T, b'\x01' + vs(path.encode())) + arg(ENUM_T, struct.pack('<i', op)) + arg(INT_T, struct.pack('<i', k))
            + arg(STR_T, b'\x01' + vs(cls_a.encode())) + arg(STR_T, b'\x01' + vs(cls_b.encode()))
            + arg(BOOL_T, b'\x01' if b1 else b'\x00') + arg(BOOL_T, b'\x01' if b2 else b'\x00'))


def retarget(b, path):
    """visual-function arguments b with the last BindingPath argument changed to path (arguments after it are kept)"""
    tn = vs(GP_T)
    i = b.rindex(tn) - 4
    end = i + 4 + int.from_bytes(b[i:i + 4], 'little')
    return b[:i] + path_vf_arg(path) + b[end:]


# ---------------------------------------------------------------- patch registry and runner
PATCHES = []        # (bundle, name, function), in the order they run


def patch(bundle, name):
    """register a patch: @patch(GAMEWORLD, 'Player profile: ...'). The function gets a Ctx and returns a short description
    of what it changed, or None after printing SKIP lines for what it couldn't find."""
    def reg(fn):
        PATCHES.append((bundle, name, fn)); return fn
    return reg


def subtree(t, rid):
    """this element and all it holds"""
    out = [rid]
    for k in t.children(rid): out += subtree(t, k)
    return out


def drop_records(t, rids):
    """delete these elements (and their properties records) from the tree, after checking nothing still points at them"""
    import json
    gone = set()
    for rid in rids:
        gone.add(rid); s = (t.refs[rid].get('data') or {}).get('m_SerializedData', {}).get('rid')
        if s is not None: gone.add(s)
    keep = [r for r in t.R if r['rid'] not in gone]
    blob = json.dumps(keep)
    for g in gone:
        if '{"rid": %d}' % g in blob: return False
    t.R[:] = keep
    for g in gone: t.refs.pop(g, None)
    return True


# The screen shapes Outlier is built for (docs/release-16x9.md). FM keeps 945 UI units of height, so 21:9 (3440 x 1440)
# is 2257.5 units wide with 27-column card grids, and 16:9 is 1680 wide with FM's own 20. Patches read ctx.aspect.
ASPECTS = ('21:9', '16:9')


class Ctx:
    def __init__(self, env, src, aspect='21:9'):
        self.env, self.src, self.aspect = env, src, aspect
        self.objs = objects_by_name(env)

    def tree(self, name):
        """the template called name, opened for editing (None if missing)"""
        o = self.objs.get(name)
        return Tree(o) if o else None

    def other(self, bundle):
        """{name: object} of another bundle in the source folder, read-only (e.g. to copy an element from it)"""
        return objects_by_name(load(self.src, bundle))


def bundles(patches=None):
    """the bundles the registered patches change, in order"""
    out = []
    for b, _, _ in (PATCHES if patches is None else patches):
        if b not in out: out.append(b)
    return out


class Unused(str):
    """What a patch returns when it has nothing to do at this screen shape (e.g. 16:9's table ranks at 21:9). Logged as
    a plain line, not a SKIP: nothing is wrong, and the installer's user reads these lines."""


def run(src, out, log=print, aspect='21:9'):
    """read the bundles from folder src, run the patches for the screen shape aspect ('21:9' or '16:9'), write the
    changed bundles to folder out. Returns the names of the bundles written. A bundle none of whose patches changed
    anything isn't written."""
    if aspect not in ASPECTS: raise ValueError(f'unknown screen shape {aspect!r}: one of {", ".join(ASPECTS)}')
    os.makedirs(out, exist_ok=True)
    written = []
    for b in bundles():
        path = os.path.join(src, b)
        if not os.path.exists(path):
            log(f'SKIP: {b} not found'); continue
        env = load(src, b); ctx = Ctx(env, src, aspect); changed = 0
        for bb, name, fn in PATCHES:
            if bb != b: continue
            try:
                done = fn(ctx)
            except Exception as e:                 # one broken patch must not stop the others
                log(f'SKIP: {name}: {e!r}'); continue
            if isinstance(done, Unused): log(f'{name}: {done}')
            elif done: log(f'{name}: {done}'); changed += 1
            else: log(f'SKIP: {name}: nothing changed')
        if changed:
            save(env, os.path.join(out, b)); written.append(b); log(f'wrote {b}')
    return written


def roundtrip(src, names=UI_BUNDLES, log=print):
    """Check UnityPy can read every object in each bundle, save it and read the saved file back with the same objects.
    Returns {bundle: (ok, detail)}. Writes only to a temporary folder."""
    res = {}
    tmp = tempfile.mkdtemp(prefix='olr-roundtrip-')
    try:
        for b in names:
            p = os.path.join(src, b)
            if not os.path.exists(p): res[b] = (False, 'not found'); log(f'{b}: not found'); continue
            env = UnityPy.load(p); before = objects_by_name(env); bad = []
            for n, o in before.items():
                try: o.save_typetree(o.read_typetree())        # write each object back through UnityPy's writer
                except Exception as e: bad.append(f'{n}: {e!r}')
            outp = os.path.join(tmp, b); save(env, outp)
            after = objects_by_name(UnityPy.load(outp))
            same = sorted(before) == sorted(after)
            ok = same and not bad
            detail = f'{len(before)} objects, {os.path.getsize(p):,} -> {os.path.getsize(outp):,} bytes' + ('' if same else ', object names differ') + (f', {len(bad)} failed: {bad[:3]}' if bad else '')
            res[b] = (ok, detail); log(f'{b}: {"ok" if ok else "FAILED"} ({detail})')
            os.remove(outp)
    finally:
        import shutil; shutil.rmtree(tmp, ignore_errors=True)
    return res
