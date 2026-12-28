"""Squad Planner: players on loan in their colours, and the position each of the first eleven is picked in (the owner, 28 Dec 2026, on 0.48.2:
"Player's in/out on loan should have their name's highlighted blue/red respectively in the squad planner. Can it show the position selected?",
and "It should show blue/red in both the position list, and the first XI list").

FM colours the names itself (blue on loan here, red on loan elsewhere, or what Preferences says), on every page that tells it whose squad it is:
Squad and Tactics do, the planner didn't. So the colours are the ones those pages have, now and after a change in Preferences.

The position is the box of Tactics' own table, to look at only. FM has it as a cell for rows of statistics; the planner's rows are the players
themselves, so ours is a copy that takes a player, in place of a cell only a telephone's page used. Imported by patches.py."""
import copy

from engine import GAMEWORLD, GLOBAL, TABLE_FACTORIES, Tree, patch, string_list_arg
from negotiation import _copy, _kind, _move
from popup import Unexpected, _data, _only, _open
from tacticcells import HIGH, INSET, corners, words
from tactics import TYPES, Parts
from ultrawide_port import PLANNER_XI_COLUMNS, PLANNER_XI_COLUMNS_NARROW

TABLE, FULL = 'RecruitmentSquadPlannerTableBlock', 'RecruitmentSquadPlannerFullSquadBlock'
TACTIC, IP, OOP = 2003981122, 'assistant-opinion-current-ability-in-selected-ip-role', 'assistant-opinion-current-ability-in-selected-oop-role'
CELL = ('PlayerNameDescriptionLoanCell', 'f809eeae9509922469cfb59052b2bf58')
LIKE, FACTORY, COLUMN = 'PlayerTeamSelectionPositionCell', 'PlayerTableFactory', 'olr-picked'
WIDE = 60.0             # of the column, at any width of the table: "WB (R)" whole, and the longest name beside it too
GAP = 3.0               # to the player's picture
STARS_169 = 112.0       # 16:9: FM's 125 for each of the two columns of stars left the names too little beside the new column
OOP_ROLE = 'oop-role'   # and the longer of their headings is Tactics' own "OOP Role" there


def columns(aspect): return [COLUMN, *(PLANNER_XI_COLUMNS_NARROW if aspect == '16:9' else PLANNER_XI_COLUMNS)]


def _part(t, rid, kind):
    """the component of this kind on an element"""
    return _only((t.refs[c['rid']]['data'] for c in _data(t, rid)['m_components'] if t.refs[c['rid']]['type']['class'].startswith(kind + '/')), kind)


def whose(t, team):
    """tell FM whose squad the names below are about, as TeamSquadBlock does"""
    root = _only((r for r in t.children(_only((r for r in t.refs if _kind(t, r) == 'UXML'), 'root')) if _kind(t, r) == 'ComponentElement'), 'block')
    maps = [t.refs[c['rid']]['data']['Mappings'] for c in _data(t, root)['m_components'] if t.refs[c['rid']]['type']['class'].startswith('BindingRemapperComponent/')]
    if not maps or any(m['from'].lower() == 'highlightflagsteam' for ms in maps for m in ms): raise Unexpected('names, or a squad told already')
    new = copy.deepcopy(maps[0][0]); new.update({'from': 'HighlightFlagsTeam', 'to': {'m_path': team}, 'type': {'id': TYPES['team']}}); maps[0].append(new)
    var = _part(t, root, 'BindingVariablesComponent')['ValueVariables']; have = {v['m_name'].lower() for v in var}
    for name, value in (('highlightsquadstatusflags', 'Int|0|'), ('highlighthumanplayers', 'Bool|0|')):
        if name not in have: var.append({'m_name': name, 'm_scopeValue': {'m_serializedData': value}})


@patch(GLOBAL, 'Squad Planner, Full Squad View: players on loan in their colours')
def full_squad(ctx):
    t = _open(ctx, FULL); whose(t, 'team'); t.save(); return 'as on Squad'


@patch(GLOBAL, 'Squad Planner: the box with the position a player is picked in')
def cell(ctx):
    t = _open(ctx, CELL[0]); s = Tree(ctx.other(GAMEWORLD)[LIKE]); p = Parts(ctx, t, start=1791250000); ink = p.style
    root = _only((r for r in t.children(p.root) if _kind(t, r) == 'ComponentElement'), 'cell'); like = _only((r for r in s.children(_only((r for r in s.refs if _kind(s, r) == 'UXML'), 'root'))), "FM's cell")
    kids = _only((r for r in t.children(root) if t.sd(t.refs[r])), 'what is in it'); p.empty(root, {kids}); t.refs[root]['data']['m_Classes'] = list(s.refs[like]['data']['m_Classes'])
    takes = _part(t, root, 'BindingExpectComponent'); theirs = {x['name']: x for x in _part(s, like, 'BindingExpectComponent')['Parameters']}
    takes['Parameters'] = [next(x for x in takes['Parameters'] if x['name'] == 'binding'), copy.deepcopy(theirs['tactic']), copy.deepcopy(theirs['inpossession'])]
    maps = copy.deepcopy(_part(s, like, 'BindingRemapperComponent')['Mappings'])
    _only((m for m in maps if m['from'] == 'person'), 'player')['to'] = {'m_path': 'binding'}; _part(t, root, 'BindingRemapperComponent')['Mappings'] = maps
    box = _copy(t, s, _only((r for r in s.children(like) if s.sd(s.refs[r])), 'box'), root, 1791260000)
    ink.put(root, align_items='center', flex_grow=1); ink.put(box, flex_grow=1, margin_right=GAP)
    pill = _only(t.with_class('buttons-button-tactics-picked-position'), 'box'); p.empty(box, {r for r in t.children(box) if r != pill})      # without the line FM has at the edge of Tactics' table
    ink.put(pill, height=HIGH - 4, **{f'margin_{x}': 0.0 for x in ('left', 'top', 'right', 'bottom')}, **corners())
    for n in ('StartingXI', 'Pick', 'Sub'): r = _only(t.named(n), n); words(ink, r); ink.put(r, padding_left=INSET)
    ink.save(); t.save(); return 'as on Tactics, to look at'


@patch(TABLE_FACTORIES, 'Squad Planner: the column with the position')
def column(ctx):
    o = ctx.objs[FACTORY]; tt = o.read_typetree(); rows = tt['m_rowData']; by = {r['m_id']: r for r in rows}
    if COLUMN in by: raise Unexpected('the column is there already')
    pkd = _only((r for r in ctx.objs['TacticTeamSelectionTableFactory'].read_typetree()['m_rowData'] if r['m_id'] == 'overview-position'), 'Pkd')
    r = copy.deepcopy(by['position-dropdown'])      # sorts by the position in the tactic
    r.update(m_id=COLUMN, m_uxmlRef=dict(r['m_uxmlRef'], m_AssetGUID=CELL[1]), m_defaultWidth=WIDE, m_minimumWidth=WIDE, m_allowWidthAutoResizing=0,
             **{k: copy.deepcopy(pkd[k]) for k in ('m_translationID', 'm_translationArgs', 'm_hintID', 'm_hintArgs')})
    for k in ('m_valueBindings', 'm_footerValueBindings'): r[k] = [b for b in r[k] if b['from'] != 'team']
    rows.append(r)
    if ctx.aspect == '16:9':
        role = _only((x for x in ctx.objs['TacticTeamSelectionTableFactory'].read_typetree()['m_rowData'] if x['m_id'] == OOP_ROLE), 'OOP Role')
        for c in (IP, OOP): by[c]['m_defaultWidth'] = by[c]['m_minimumWidth'] = STARS_169      # no other table has these two
        by[OOP].update({k: copy.deepcopy(role[k]) for k in ('m_translationID', 'm_translationArgs')})
    o.save_typetree(tt); return f'{WIDE:.0f} wide'


@patch(GAMEWORLD, 'Squad Planner: players on loan in their colours, and the position each of the first eleven is picked in')
def lists(ctx):
    p = Parts(ctx, TABLE, start=1791270000); t = p.t; whose(t, 'team')
    plan, table = _only(t.named('CtrlPlannerPlan'), 'first eleven'), _only(t.named('CtrlFirstXITable'), 'its table')
    # the tactic the eleven are from; only for this table, the one above it goes by the tactic chosen on the page
    names = p.names(plan, ('tactic', 'team.Tactic', TACTIC), ('inpossession', 'const.True'), name='OlrPlannerTactic'); p.style.put(names, flex_grow=1, flex_shrink=1, min_height=0.0)
    _move(t, table, names); d = _data(t, table)
    d['InitFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(string_list_arg(columns(ctx.aspect)))
    d.update(SortedColumn=COLUMN, SortedColumn_UxmlAttributeFlags=1)
    p.save(); return 'both lists'
