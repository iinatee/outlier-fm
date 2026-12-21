"""Contract and transfer talks as one sheet (thread "Rework the negotiation screens", 21 Dec 2026). Imported at the end of
patches.py; styles in skin/outlier/styles/negotiation.uss (classes olr-neg-*), figures drawn by the plugin's Negotiation.cs.

How FM picks a layout: each composition set lists two layouts per screen size, the "-FMC" one first. The -FMC ones carry a
validator that fails on PC, so FM falls through to the older one (seen in game, dumps of 21 Dec). Outlier's layout is
written into the -FMC object with the validator taken off: it then comes first, and FM's own layout stays whole behind it
for the pages that share it (staff contracts use the player page's older layout too).

Every tile is pinned (min = max = slot): the header spans the columns of the tiles under it, and two growing tiles over
the same columns crash FM (B47).
"""
from engine import GLOBAL, GAMEWORLD, TILE_LAYOUTS, Tree, Unused, patch
import copy

# The page beside the talks panel is 23 columns by 10 rows at 3440 x 1440 (pitch 82.03 UI units, gap 15.75).
COLS_21_9, ROWS = 23, 10
HEADER, TERMS, DATA = 'ContractNegotiationPlayerHeaderWithPatience', 'Contract Negotiation Contents Block', 'Contract Negotiation Other Info Block'
CONTRACT_PLAN = {HEADER: (0, 0, 23, 2), TERMS: (0, 2, 10, 8), DATA: (10, 2, 13, 8)}
PROMISES = 'Contract Negotiation Promises Block'
PROMISES_PLAN = {HEADER: (0, 0, 23, 2), PROMISES: (0, 2, 23, 8)}


def _pin(component, slot):
    x, y, w, h = slot
    component['m_location'] = {'x': x, 'y': y, 'width': w, 'height': h}
    component['m_minSize'] = {'x': w, 'y': h}; component['m_maxSize'] = {'x': w, 'y': h}
    component['m_isOptional'] = 0


def _one_sheet(ctx, first, older, plan):
    """write plan into the layout FM tries first, from the tiles of that layout and of the older one behind it"""
    a, b = ctx.objs.get(first), ctx.objs.get(older)
    if not a or not b: print('SKIP: no', first if not a else older); return False
    ta, tb = a.read_typetree(), b.read_typetree()
    if ta['m_gridElementSet'] != tb['m_gridElementSet'] or not ta['m_validator']['m_PathID'] or tb['m_validator']['m_PathID']:
        print(f'SKIP: {first} is not the layout this was written for'); return False
    have = {}
    for g in tb['m_gridComponents'] + ta['m_gridComponents']: have.setdefault(g['m_elementID'], g)
    missing = [e for e in plan if e not in have]
    if missing: print(f'SKIP: {first} has no tile {missing}'); return False
    out = []
    for element, slot in plan.items():
        g = copy.deepcopy(have[element]); _pin(g, slot); out.append(g)
    ta['m_gridComponents'] = out
    ta['m_layoutPreset'] = copy.deepcopy(tb['m_layoutPreset'])
    ta['m_validator'] = {'m_FileID': 0, 'm_PathID': 0}
    ta['m_placementBindings'] = []
    a.save_typetree(ta)
    return True


@patch(TILE_LAYOUTS, 'Contract talks: one sheet (header, terms, data)')
def contract_layouts(ctx):
    if ctx.aspect != '21:9': return Unused('21:9 only so far')
    done = [n for n, args in {
        'terms': ('ContractNegotiationGridComposition_Large-FMC', 'ContractNegotiationGridComposition_Large', CONTRACT_PLAN),
        'promises': ('ContractNegotiationPromisesGridComposition_Large-FMC', 'ContractNegotiationPromisesGridComposition_Large', PROMISES_PLAN),
    }.items() if _one_sheet(ctx, *args)]
    return ', '.join(done) or None


# ---------------------------------------------------------------- the header
def _use(t, src, alias):
    """let tree t place instances of the template tree src knows as alias"""
    if any(u['alias'] == alias for u in t.tt['m_Usings']): return
    t.tt['m_Usings'].append(copy.deepcopy(next(u for u in src.tt['m_Usings'] if u['alias'] == alias)))
    t.tt['m_Usings'].sort(key=lambda u: u['alias'])


def _copy(t, src, rid, parent, uid, classes=None):
    """clone an element and place it last under parent, with the overrides of template instances and their templates"""
    new = t.clone(src, rid, parent, uid, classes=classes)
    t.refs[parent]['data']['m_Children'].append({'rid': new})
    pairs = [(rid, new)]
    while pairs:
        a, b = pairs.pop()
        d = t.refs[b]['data']
        if d.get('m_TemplateAlias'):
            _use(t, src, d['m_TemplateAlias'])
            for o in d.get('m_SerializedDataOverride') or []:
                r = copy.deepcopy(src.refs[o['m_SerializedData']['rid']]); r['rid'] = t.rid()
                t.R.append(r); t.refs[r['rid']] = r; o['m_SerializedData'] = {'rid': r['rid']}
        pairs += list(zip(src.children(a), t.children(b)))
    return new


def _box(t, parent, classes, name, uid):
    rid, _ = t.add_ve(parent, classes, name, uid)
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _text_of(t, path):
    """the first text bound straight to path"""
    for rid, r in t.refs.items():
        if (r.get('data') or {}).get('m_FullTypeName') != 'SI.Bindable.SIText': continue
        b = t.sd(r)['data'].get('TextBinding') or {}
        if b.get('m_kind') == 1 and b['m_direct']['Path']['m_path'].lower() == path.lower(): return rid
    return None


def _label_of(t, shown):
    for rid, r in t.refs.items():
        if (r.get('data') or {}).get('m_FullTypeName') == 'SI.Bindable.SIText' and t.sd(r)['data'].get('DebugDisplay') == shown: return rid
    return None


UID = 1770000000
FACTS = (('Transfer Value', 'binding.TransferValueRangeString'), ('Wage', 'Person.FullContract.Wage.DisplayValue'),
         ('Contract Expires', 'Person.FullContract.EndDateShortText'))


@patch(GLOBAL, 'Contract talks: header with the player\'s picture and key facts')
def contract_header(ctx):
    """FM's -FMC contract header (never shown on PC) becomes Outlier's: the player's picture on the club's colour as on
    the transfer page, name, position and age, then value, wage and contract end. Everything is FM's own binding; the
    parts are copied from the transfer status block, the recruitment header and the player report tile."""
    t = ctx.tree('ContractNegotiationPlayerHeaderWithPatienceBlock')
    status, rec = ctx.tree('TransferOfferStatusBlock'), ctx.tree('RecruitmentPlayerHeader')
    info, gw = ctx.tree('ContractNegotiationOtherInfoBlock_4x2'), ctx.other(GAMEWORLD)
    if not all((t, status, rec, info)) or 'PlayerReportTile_4x4' not in gw: print('SKIP: contract header parts not found'); return None
    tile = Tree(gw['PlayerReportTile_4x4'])
    root, band = t.named('binding_expect'), status.named('Header')
    pic = [r for r, x in tile.refs.items() if (x.get('data') or {}).get('m_TemplateAlias') == 'thumbnails-alt-person-picture']
    remap = info.named('block-remapper')
    name, pos = _text_of(rec, 'player.name'), _text_of(tile, 'Person.PositionCombinedString')
    age = _label_of(tile, '99 Years old ')
    if not (len(root) == len(band) == len(pic) == len(remap) == 1 and name and pos and age):
        print('SKIP: contract header is not the layout this was written for'); return None
    root = root[0]; t.refs[root]['data']['m_Children'] = []
    t.add_class(root, 'olr-neg-head-root')
    # names every part below reads: person, club, negotiation, binding (the value range)
    r = t.clone(info, remap[0], root, UID, classes=['olr-neg-scope'])
    t.refs[root]['data']['m_Children'].append({'rid': r}); t.refs[r]['data']['m_Children'] = []
    m = t.sd(t.refs[r])['data']['Mappings'][0]
    def to(name_, path, kind): x = copy.deepcopy(m); x['from'] = name_; x['to'] = {'m_path': path}; x['type'] = {'id': kind}; return x
    t.sd(t.refs[r])['data'].update({'name': 'olr-neg-scope', 'Mappings': [m, to('person', 'player', 1145176065), to('club', 'player.club', 1145176067),
                                                                        to('binding', 'Person.TransferValueRange', 1833455689)]})   # FM's own type ids
    b = t.clone(status, band[0], r, UID + 10, classes=['olr-neg-head']); t.refs[r]['data']['m_Children'].append({'rid': b})
    t.refs[b]['data']['m_Children'] = []; t.sd(t.refs[b])['data']['name'] = 'olr-neg-head'
    _copy(t, tile, pic[0], b, UID + 20, classes=['olr-neg-pic'])
    who = _box(t, b, ['olr-neg-who'], 'olr-neg-who', UID + 30)
    _copy(t, rec, name, who, UID + 40, classes=['olr-neg-name'])
    line = _box(t, who, ['olr-neg-line'], 'olr-neg-line', UID + 50)
    _copy(t, tile, pos, line, UID + 60, classes=['olr-neg-sub'])
    _copy(t, tile, age, line, UID + 70, classes=['olr-neg-sub'])
    facts = _box(t, b, ['olr-neg-facts'], 'olr-neg-facts', UID + 80)
    n = 0
    for i, (label, path) in enumerate(FACTS):
        lab = _label_of(status, label) or _label_of(tile, label)
        val = _text_of(rec, path) or _text_of(tile, path)
        if not lab or not val: print(f'SKIP: contract header: no {label}'); continue
        src_l = status if _label_of(status, label) else tile; src_v = rec if _text_of(rec, path) else tile
        cell = _box(t, facts, ['olr-neg-fact'], '', UID + 100 + 20 * i)
        _copy(t, src_l, lab, cell, UID + 105 + 20 * i, classes=['olr-neg-label'])
        _copy(t, src_v, val, cell, UID + 110 + 20 * i, classes=['olr-neg-value']); n += 1
    # FM's warnings (promises made, contract length rules, wage rules...), each shown by FM only when it applies
    box = info.named('contents')
    frame = info.children(box[0])[0] if len(box) == 1 and info.children(box[0]) else None
    warn = _box(t, b, ['olr-neg-warnings'], 'olr-neg-warnings', UID + 300); w = 0
    for i, k in enumerate(info.children(frame) if frame else []):
        _copy(t, info, k, warn, UID + 310 + 30 * i, classes=['olr-neg-warning']); w += 1
    t.save()
    return f'picture, name, {n} facts, {w} warnings'
