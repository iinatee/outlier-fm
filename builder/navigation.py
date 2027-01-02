"""The way round the game: FM's pages regrouped by how much they matter, and the main ones listed down the left.

The owner, 22 Dec 2026: "It's so unintuitive to have different levels of headers each with incomparable levels of importance.
The set pieces and penalties don't belong in the same place as player database, for example." He chose the drawing with the
main pages (19 then, 18 since Targets and Scouting became one) on one level, down the left; every other page is a tab of the main page it belongs to.

FM keeps its page groups in one small bundle (ui-globalnavigation): a map of main tabs, each with a list of pages. Any page
that opens, from a menu, a link, a bookmark or Back, is looked up in that map to light the right main tab and show its tabs
(GameWorldTabsAndBookmarksModule.UpdateTabSelections). So the club manager's map is written anew here, from FM's own page
entries, and FM does the rest itself: opening pages, conditions, lit tabs, names in the player's language. The national
team's and the unemployed manager's maps, which share FM's lists, are left as they are.
"""
import copy
import json
import struct

from engine import ENUM_T, GAMEWORLD, GLOBAL, GLOBAL_NAV, INT_T, STR_T, TL_T, Tree, Unused, arg, drop_records, patch, path_vf_arg, subtree, vs

CLUB_MAP = 'ClubManagerGlobalNavigationMap'

P, S, T, R, G, C = 'PortalSubtabs', 'SquadSubtabs', 'TacticsSubtabs', 'RecruitmentSubtabs', 'TrainingSubtabs', 'ClubSubtabs'

# FM's own words, by their number in its language files, so that they follow the game's language
HOME, MORE, FIXTURES = 14167, 23937, 45713
# FM's own names for these two pages take the club or team as a value ("Youth Setup[club#1]"), which the list has no way to
# give: the raw value showed after the name (0.10.20). The same words without one: FM's preferences, the unemployed manager's tab.
YOUTH_SETUP, PLAYER_DATABASE = 43628, 26387
SCOUTING = 39960                     # what the row of Find Players and Scout Reports is called: FM's own word
TRANSFER_PAGE = 39978      # FM's own word for its Recruitment > Transfers tab. It was "Deals" (4831) until the owner, 24 Dec 18:46: "Rename deals to transfers"


def menu(label, *pages):
    """a tab that opens a short menu of these pages"""
    return ('menu', label, pages)


def flat(where, name):
    """each page in FM's drop-down, as a tab of its own"""
    return ('flat', where, name)


def alone(where, name):
    """a page FM lists with pages under it, without them"""
    return ('alone', where, name)


def made(where, like, name, label, guid, uid):
    """a page of FM's that none of its lists has: FM's entry for a page beside it that is asked for in the same way (by the team),
    with this page in it"""
    return ('made', where, like, name, label, guid, uid)


def made_of(e, name, label, guid, uid):
    e = copy.deepcopy(e); e['name'] = e['debug_name'] = name; e['ChildList'] = []; v = e['PropertyValue']
    v['m_displayValue'] = {'GameID': label}; v['m_panelUID'] = uid; v['m_isPossiblePrimaryOverride'] = 0
    v['m_panelIDRef']['m_AssetGUID'] = v['m_openEvent']['m_panelReference']['asset']['m_AssetGUID'] = guid
    return e


# FM's report on how the squad has come on (its panel TrainingDevelopmentReport), which FM opens from a message only. Outlier's
# Development stands in its place (plugin/Outlier/TrainingPages.cs; the owner, 28 Dec 2026 14:56: "a proper development section
# would be nice if not already available")
DEVELOPMENT = 5559, 'cf6b6b4a01459c24d8754eb422d9b676', 1969567609


def hidden(*pages):
    """pages that get no tab: the main page has a tile that opens each (owner, 23 Dec 13:14: "Take off all of them", for the tabs
    that only repeat the page). They stay in the map, where FM looks an open page up to light its row in the list"""
    return ('hidden', pages)


# The condition of a hidden page: a number of FM's own constants is -1. Each main page asks for a number of its own, one that FM
# asks for nowhere. FM fills all these lists again when the manager's job or team is read anew (UpdateSubtabsForHumanJobState), and
# each list then takes what it asked for out of FM's bindings, with everybody else's callbacks on it (PanelSubtabInfo.UnbindEntry,
# Bindings.Remove). Up to 0.21.2 all hidden pages asked for const.False: a list that was still waiting for its answer never got it,
# never counted as ready (AreAllSubtabsReady), and the bar kept the tabs of the page before. Seen in 0.21: Squad with none,
# Finances with Tactics' tabs. FM's own templates ask for const.False too, by the thousand.
NEVER = {'m_binding': {'m_path': 'const.'}, 'm_mode': 1, 'm_invert': 0, 'm_operator': 2, 'm_value': -1}      # 1: as a number, 2: equal
SPARE = {'News': 'Sixteen', 'Squad': 'Eighteen', 'Training': 'Nineteen', 'Youth': 'TwentyOne', 'Finances': 'TwentyTwo'}


def never(e, key):
    """FM's entry e, of the main page key, with a condition that never holds: FM leaves such a tab out of the bar, and still finds
    its page in the map (PanelSubtabsList.AppendToTypedValueList asks the conditions, ContainsPanelID does not)"""
    e = copy.deepcopy(e); v = e['PropertyValue']; e['ChildList'] = []; gate = copy.deepcopy(NEVER)
    gate['m_binding']['m_path'] += SPARE[key]
    v['m_conditionGates'] = [gate]; v['m_conditionArgs'] = []; v['m_isPossiblePrimaryOverride'] = 0
    return e


# (key, FM's word for it, FM's picture for it, its pages). A page is (FM's list, its name there, the name in its drop-down).
# The first page is the one the main page opens on. A page FM lists with pages under it keeps them, as a menu.
SEASON = (
    ('Home', HOME, (P, 'Overview')),
    ('Messages', None, (P, 'Messages')),
    ('Fixtures', FIXTURES, (P, 'Calendar', 'Fixture Schedule (Tab)'), (P, 'Calendar', 'General (Tab)')),
    ('Competitions', None, (P, 'Competitions', 'Overview')),        # one page: each competition opens from its card (rework.py competitions_open)
    ('News', None, (P, 'News', 'News Home'), hidden(*((P, 'News', n) for n in ('For You', 'Around The World', 'Competitions Hub', 'Transfer Hub')))),
)
TEAM = (
    ('Squad', 39998, (S, 'First Team', 'First Team'), (S, 'Overview (Club)'), (S, 'Youth Team 1'), (S, 'Youth Team 2'), (S, 'Youth Team 3'),
     (S, 'Loans'), (S, 'Dynamics'), (S, 'Dynamic FMC'), alone(G, 'Medical Centre'),
     hidden(*((G, 'Medical Centre', n) for n in ('Risk Assessment', 'Recently Returned', 'PlayerSummary', 'Season Summary'))),
     menu(MORE, (S, 'First Team', 'Squad Registration'), (S, 'First Team', 'Captains'), (S, 'First Team', 'Squad Numbers'),
          (S, 'First Team', 'Discipline'), (S, 'First Team', 'Internationals'))),
    ('Tactics', 40000, (T, 'Overview'), (T, 'Set Pieces'), (T, 'Penalities'), (T, 'Opposition Instructions')),
    ('Training', 40024, (G, 'Overview'), (G, 'Training Schedule'), (G, 'Next Match Preparation'), (G, 'Individual'), made(G, 'Mentoring', 'Development', *DEVELOPMENT), (G, 'Mentoring'),
     (G, 'Intensity'), (G, 'Coach Assignments'), hidden((P, 'Calendar', 'Training (Tab)'), (G, 'Tactical Effectiveness'))),
    ('DataHub', None, (T, 'Data Hub')),
    ('Youth', YOUTH_SETUP, (S, 'Youth Setup', 'Overview'), hidden((S, 'Youth Setup', 'Youth Candidates'))),
)
RECRUITMENT = (
    # The owner, 1 Jan 2027, of Targets and Scouting: "I can't understand why scouting and targets are two separate things". One row: Find
    # Players and Compare on its first page, and Scout Reports as the second since 2 Jan 2027 ("should be it's own screen"; both RecruitPages.cs);
    # FM's own pages for the scouts' work are its other tabs.
    ('Scouting', SCOUTING, (R, 'Overview (Club)'), (R, 'Scouting ', 'Scout Reports'), (R, 'Scouting ', 'Recruitment Focus (Club)'), (R, 'Scouting ', 'Assignments'),
     (R, 'Scouting ', 'Scouting Range'), (R, 'Club Shortlist'), (R, 'Scouting ', 'Not Interested List'),
     (R, 'Scouting ', 'Scouting Priorities')),
    ('Players', PLAYER_DATABASE, (R, 'Player Database')),
    ('Planner', 35777, (R, 'Planner (Club)', 'Squad Planner'), (R, 'Planner (Club)', 'Current Best XI'), (R, 'Planner (Club)', 'Contracts'), (R, 'Planner FMC (Club)', 'Squad Depth FMC')),
    ('Transfers', TRANSFER_PAGE, (R, 'Transfers', 'Transfer Activity'), (R, 'Transfers', 'Transfer History'), (R, 'Transfers', 'Transfer Window'), (R, 'Transfer Room'),
     menu(MORE, (R, 'Transfers', 'Recruitment Objectives'), (R, 'Transfers', 'Clauses'),
          (R, 'Transfers', 'Draft Allocations'), (R, 'Transfers', 'Trade Value'), (R, 'Transfers', 'Waiver List'), (R, 'Transfers', 'Draft History'))),
)
CLUB = (
    ('Club', 40001, (C, 'Overview'), (C, 'Club Profile'), (C, 'Club History'), (C, 'Club Vision'), (C, 'Supporters')),
    ('Finances', None, (C, 'Finances', 'Overview'), (C, 'Finances', 'Wages'), (C, 'Finances', 'Income'), (C, 'Finances', 'Expenditure'),
     (C, 'Finances', 'Sponsorship'), (C, 'Finances', 'Debts and Loans'),
     hidden(*((C, 'Finances', f'{n} Budgets') for n in ('Transfer', 'Wage', 'Scouting'))),
     menu(MORE, (C, 'Finances', 'Summary'), (C, 'Finances', 'Projections'), (C, 'Finances', 'FFP'), (C, 'Finances', 'League Specific'), (C, 'Finances', 'Clauses'))),
    ('Staff', None, (C, 'Staff'), (C, 'Staff FMC'), (C, 'Responsbilities'), (R, 'Staff Recruitment')),
    ('Career', None, flat(P, 'Career')),
)
SECTIONS = (('Season', SEASON), ('Team', TEAM), ('Recruitment', RECRUITMENT), ('Club and career', CLUB))
MAIN = [m for _, pages in SECTIONS for m in pages]

# FM's pages left out of the club manager's map on purpose: the same page under another name, or one for another job.
LEFT_OUT = {
    (P, 'Calendar (Unemployed)'), (P, 'Player Database'), (P, 'Shortlists'), (P, 'Staff Recruitment'),    # unemployed
    (S, 'Overview (International)'), (S, 'Youth Setup (Int)'), (R, 'Overview (Int)'), (R, 'Scout Reports (Int)'), (R, 'Scouting Focuses (Int)'),
    (R, 'Planner (Nation)'), (R, 'International Squad Reg'), (R, 'International Finals Squad Reg'), (R, 'National Shortlist'),    # national team
    (G, 'Medical Centre', 'Current Injuries'),    # Medical Centre itself
    (P, 'News', 'Competitions Hub (Unemployed)'), (R, 'Scouting ', 'Recruitment Focus (Nation)'),
    (S, 'First Team', 'Tactics'), (S, 'First Team', 'Medical Centre'), (S, 'First Team', 'Fixture Schedule (Tab)'),   # links to pages kept elsewhere
    (S, 'Youth Setup', 'Youth Team 1'),
    # FM's Performance Feedback page opened on one of its groups: from here the list jumped to Club, whose Club Vision has the
    # page too (owner, 23 Dec: 00:49 on the Tactics drawing, 00:51 "Move both" for the other two)
    (T, 'Tactics Feedback'), (S, 'Dynamics', 'Squad Feedback'), (R, 'Transfers', 'Recruitment Feedback'),
    (R, 'Scouting FMC'), (R, 'Transfers FMC'), (R, 'Planner FMC (Club)', 'Contracts'),    # FM's lighter edition: the same pages in another order
    # no page but a window over the one that is open. In this map it took the page's name, its tabs and the lit row to Fixtures from
    # wherever it was opened: Career > Actions > Go On Holiday (0.46.1). FM has the calendar and Career in one group, so it never
    # shows there. TabLists.cs has FM leave the bar alone while it is up; out of this map it can't take it anywhere without that either
    (P, 'Calendar', 'Go On Holiday'),
    # a tab for each competition, beside a page that shows a card for each (owner, 23 Dec 12:49: "The tabs themselves; I'd always
    # just click into the competition I want"). Both have room for eight. FM marks these tabs as links, so its competition pages
    # never counted as part of this group: they keep their own tabs.
    *((P, 'Competitions', f'Comp {n}') for n in range(1, 9)),
}


class Lists:
    """FM's page lists, looked up by name"""

    def __init__(self, objs):
        self.t = {}
        for n in (P, S, T, R, G, C):
            o = objs.get(n)
            if not o: raise LookupError(f'{n} not found')
            tt = o.read_typetree()
            self.t[n] = (tt, {r['rid']: r for r in tt['references']['RefIds']})

    def kids(self, where, e):
        return [self.t[where][1][k['rid']]['data'] for k in e['ChildList']]

    def find(self, where, name, sub=None):
        e = [x for x in self.t[where][0]['m_submenus'] if x['name'] == name]
        if len(e) != 1: raise LookupError(f'{where}: {name!r} found {len(e)} times')
        if sub is None: return e[0]
        k = [x for x in self.kids(where, e[0]) if x['name'] == sub]
        if len(k) != 1: raise LookupError(f'{where}: {name!r} > {sub!r} found {len(k)} times')
        return k[0]

    def with_values(self):
        """the names (by number) that FM fills in with a team, club or player"""
        out = set()
        for tt, refs in self.t.values():
            for e in list(tt['m_submenus']) + [r['data'] for r in refs.values() if r.get('data') and 'PropertyValue' in r['data']]:
                v = e['PropertyValue']
                if v.get('m_translationArgs'): out.add(v['m_displayValue']['GameID'])
        return out

    def ref_type(self):
        """how FM records a page that sits in a drop-down"""
        return next(r['type'] for _, refs in self.t.values() for r in refs.values() if r.get('data') and 'PropertyValue' in r['data'])


def plan(lists):
    """[(key, name's number, [(page, [pages in its menu])])] for every main page, all of FM's entries found"""
    def node(p, key):
        if p[0] == 'menu':
            kids = [lists.find(*k) for k in p[2]]
            head = copy.deepcopy(kids[0]); head['ChildList'] = []; head['name'] = head['debug_name'] = 'More' if p[1] == MORE else 'Menu'
            v = head['PropertyValue']; v['m_displayValue'] = {'GameID': p[1]}; v['m_isHyperlink'] = 1; v['m_isPossiblePrimaryOverride'] = 0
            v['m_conditionGates'] = []; v['m_conditionArgs'] = []
            return [(head, kids)]
        if p[0] == 'hidden': return [(never(lists.find(*k), key), []) for k in p[1]]
        if p[0] == 'alone': return [(lists.find(*p[1:]), [])]
        if p[0] == 'made': return [(made_of(lists.find(p[1], p[2]), *p[3:]), [])]
        if p[0] == 'flat': return [(k, []) for k in lists.kids(p[1], lists.find(p[1], p[2]))]
        e = lists.find(*p)
        return [(e, [k for k in lists.kids(p[0], e) if (*p, k['name']) not in LEFT_OUT] if len(p) == 2 else [])]
    out = []
    for key, label, *pages in MAIN:
        nodes = [n for p in pages for n in node(p, key) if (p[0] in ('menu', 'hidden', 'alone', 'made') or (n[0]['name'] and not _skip(p, n[0])))]
        parent = pages[0]
        if label is None: label = lists.find(parent[1], parent[2])['PropertyValue']['m_displayValue']['GameID'] if parent[0] == 'flat' else lists.find(*parent[:2])['PropertyValue']['m_displayValue']['GameID']
        out.append((key, label, nodes))
    return out


def _skip(p, e):
    return p[0] == 'flat' and (p[1], p[2], e['name']) in LEFT_OUT


def panel_of(e): return e['PropertyValue']['m_panelIDRef']['m_AssetGUID']


def _panel_objects(objs):
    """{panel guid: pointer} for the pages FM's own maps point at; used only where FM already has the pointer"""
    out = {}
    for n in (CLUB_MAP, 'NationalTeamManagerGlobalNavigationMap', 'UnemployedGlobalNavigationMap'):
        for m in objs[n].read_typetree()['m_map']: out[m['PanelRef']['m_AssetGUID']] = m['PanelID']
    return out


def _new_object(env, like, path_id):
    """another object of the same kind in the same file"""
    f = like.assets_file
    if path_id in f.objects: raise LookupError(f'object number {path_id} is taken')
    o = copy.copy(like); o.path_id = path_id; f.objects[path_id] = o
    f.objects = dict(sorted(f.objects.items()))       # Unity looks objects up in this order
    return o


# The main page FM knows each group by. FM lights a main tab by this page alone when it is one of its full screens
# (MenuBody: SquadScreen and RecruitmentScreen among them), so SquadScreen stands here although First Team comes first in its
# row; the plugin opens that first page (Rail.cs), as FM's own start-page setting would. RecruitmentScreen is Scouting's first page itself.
KNOWN_BY = {'Squad': (S, 'Overview (Club)')}
RENAME = {('Fixtures', 'General (Tab)'): 35679, ('Scouting', 'Overview (Club)'): SCOUTING,
          ('Transfers', 'Transfer Activity'): TRANSFER_PAGE}   # Calendar

# the same pages as objects in FM's ui-panelids bundle (27.2.1; the installer only runs on versions it knows)
PANELS = {
    '2d1049f4571df444eb050b39a5b8aaec': 8424907903812421875,   # PortalScreen
    'b557c0aee6f6fcb4eb20a1212a26b388': -5899229842762278478,   # PortalMessagesTool
    'cc93f9746a2f0204d8d5a7bcb3fb316f': 2214719293218255278,   # CalendarToolFixturesTab
    'ed5ea2b61dbc27843a5bdae84aefc91f': -5845366516570099506,   # CompetitionsOverviewTool
    '2d4ceb2449af95b49bfc0f89c6403627': -6489370719881851074,   # NewsHomeSite
    '17dc969bb3a64ee478862f101adb1a48': 3231362464821714919,   # SquadScreen
    'a69d2d19d0ea8054b82d191ecfea01be': 362042137091010162,   # TacticalPlannerTool
    'ceb0e5333c8c69c448f04279129fdb38': 6786967119806395417,   # TrainingScreen
    '18d422cf9dec91e4cbacb588c83d7a48': -5513888402845036223,   # Data Hub
    'fdc4ca40b0312734b9a99317f9d351d0': -3209244775066082308,   # SquadYouthSetupReport
    'bfe5117deac3c454f8970018733ac664': -4435344655401684825,   # PlayerSearchReport
    '6eb3e66627a5fe7469f9d179885acaa9': -4027024880548240506,   # RecruitmentShortlistTool
    'fba8a55c175acc34d9b0eb9ea1eb6671': -7957132069721683236,   # RecruitmentScreen
    '32b8aab26a73bd84c90f1a32d9dff682': 7982562286311228384,   # RecruitmentSquadPlannerReport
    'ab4d79ab8c8ef994d967c50b148bacb6': -5257558938837347107,   # RecruitmentTransferActivityTool
    '92399575743a8cb4885207bb0c24e75e': -8400298944281755695,   # ClubScreen
    'bfe8536ad46ef054cb5682ca44d91b0c': -7494103479587708603,   # ClubFinancesCard
    '9ba550b513bf5144da547e7d87df80da': 8684450911011406106,   # ClubAllStaffTool
    '91b6526ebabc40047adb3280a897e0a0': 4445986116933936070,   # MyCareerMyProfileCard
}
FIRST_ID = 0x4F4C524E41560000        # 'OLRNAV': our lists' object numbers, one after the other
ARROWS = ('Squad', 'Club')           # FM's previous and next club arrows beside the title
ARROW = 28.0, 24.0, 14.0             # one of the two arrows beside a name: wide, high, and what of it lies over the panel's padding
ARROW_FREE, ARROW_IN = 2.0, 5.0      # what stays free between it and the panel's line; how far its mark is moved towards the other's
PANEL_HIGH = 51.0                    # navigation.uss
PANEL_END = 'padding-left-global-padding-regular'


def full_plan(objs):
    """the plan with every name found, or a LookupError: both halves (the map here, the list in MenuBar) ask it first,
    so they are changed together or not at all"""
    lists = Lists(objs); out = []
    ptrs = _panel_objects(objs)
    for key, label, nodes in plan(lists):
        for head, _ in nodes:
            if (key, head['name']) in RENAME:
                i = nodes.index((head, _)); head = copy.deepcopy(head)
                head['PropertyValue']['m_displayValue'] = {'GameID': RENAME[key, head['name']]}; nodes[i] = (head, _)
        main = lists.find(*KNOWN_BY[key]) if key in KNOWN_BY else nodes[0][0]
        if key in KNOWN_BY: nodes[0] = (copy.deepcopy(nodes[0][0]), nodes[0][1]); nodes[0][0]['PropertyValue']['m_isPossiblePrimaryOverride'] = 1
        guid = panel_of(main)
        if guid not in PANELS: raise LookupError(f'{key}: page {guid} not known')
        if guid in ptrs and ptrs[guid]['m_PathID'] != PANELS[guid]: raise LookupError(f"{key}: FM's page object moved")
        if label in lists.with_values(): raise LookupError(f'{key}: its name {label} needs a value')
        out.append((key, label, guid, nodes))
    if len({g for _, _, g, _ in out}) != len(out): raise LookupError('two main pages share a page')
    both = shared(out)
    if both: raise LookupError(f'two main pages share a condition: {both}')
    return out, lists


def shared(pages):
    """conditions that entries of two main pages ask for: each page's list would take the other's answer away (NEVER above)"""
    at = {}
    for key, _, _, nodes in pages:
        for e in [x for head, kids in nodes for x in (head, *kids)]:
            for g in e['PropertyValue']['m_conditionGates']: at.setdefault(g['m_binding']['m_path'].lower(), set()).add(key)
    return sorted(p for p, keys in at.items() if len(keys) > 1)


@patch(GLOBAL_NAV, 'Navigation: 18 main pages on one level, the others as their tabs (club managers)')
def page_groups(ctx):
    objs = ctx.objs
    try: _bars(ctx.other(GAMEWORLD))
    except LookupError as e: print(f'SKIP: page groups: no list to show them in: {e}'); return None
    if CLUB_MAP not in objs: print(f'SKIP: {CLUB_MAP} not found'); return None
    pages, lists = full_plan(objs)
    omap = objs[CLUB_MAP]; tmap = omap.read_typetree(); like = objs[P]; base = like.read_typetree()
    kind = lists.ref_type(); null = next(r for r in base['references']['RefIds'] if r['rid'] == -2)
    panel_file = tmap['m_map'][0]['PanelID']['m_FileID']
    entries, added = [], []
    for i, (key, label, guid, nodes) in enumerate(pages):
        rid, refs, menus = 1, [null], []
        for head, kids in nodes:
            head = copy.deepcopy(head); head['ChildList'] = []
            for k in kids:
                k = copy.deepcopy(k); k['ChildList'] = []
                refs.append({'rid': rid, 'type': kind, 'data': k}); head['ChildList'].append({'rid': rid}); rid += 1
            menus.append(head)
        tt = copy.deepcopy({k: v for k, v in base.items() if k not in ('m_submenus', 'references')})
        tt = {k: ({'m_submenus': menus, 'references': dict(base['references'], RefIds=refs)}[k] if k in ('m_submenus', 'references') else tt[k]) for k in base}
        tt['m_Name'] = tt['m_keyName'] = f'Olr{key}Subtabs'; tt['m_contextMappings'] = []
        o = _new_object(ctx.env, like, FIRST_ID + i); o.save_typetree(tt); added.append(o.path_id)
        entries.append({'PanelRef': {'m_AssetGUID': guid, 'm_SubObjectName': '', 'm_SubObjectType': ''},
                        'PanelID': {'m_FileID': panel_file, 'm_PathID': PANELS[guid]}, 'PanelSubTabsList': {'m_FileID': 0, 'm_PathID': o.path_id},
                        'DisplayValue': {'GameID': label}, 'HideFromNavBar': 0, 'ShowAsPrimaryTab': 1, 'ShowHumanQuickFlicks': int(key in ARROWS)})
    if set(entries[0]) != set(tmap['m_map'][0]): print('SKIP: the map entries have other fields now'); return None
    tmap['m_map'] = entries + [m for m in tmap['m_map'] if m['HideFromNavBar']]       # team talks, press, board, pre-match
    omap.save_typetree(tmap)
    bundle = next(o for o in ctx.env.objects if o.type.name == 'AssetBundle'); ab = bundle.read_typetree()
    _preload(ab, omap.path_id, [{'m_FileID': 0, 'm_PathID': a} for a in added] + [e['PanelID'] for e in entries])
    bundle.save_typetree(ab)
    return f'{len(entries)} main pages, {sum(len(n) for *_, n in pages)} tabs, {sum(len(k) for *_, n in pages for _, k in n)} in menus'


def _preload(ab, path_id, more):
    """what Unity loads with the map: FM's list for it, plus ours, at the end of the table"""
    for _, c in ab['m_Container']:
        if c['asset']['m_PathID'] != path_id: continue
        t = ab['m_PreloadTable']; old = t[c['preloadIndex']:c['preloadIndex'] + c['preloadSize']]
        new = old + [m for m in more if m not in old]
        c['preloadIndex'], c['preloadSize'] = len(t), len(new); t.extend(new); return
    raise LookupError('the map is not in its bundle\'s contents')


# ---------------------------------------------------------------- the list down the left, one bar along the top
#
# FM's title bar (OverviewTitleBar) is two rows: PrimaryNavigationBar, which holds MenuBar (the main pages), and under it
# SecondaryNavigationBar (the page's name, its tabs, the bookmarks). The two inner bars change places: the page's name and
# tabs go in the top row where the main pages were, and MenuBar hangs from the title bar down the left edge (.olr-rail).
# FM's own ButtonGroup keeps opening the pages and lighting the open one; it now has 18 buttons instead of 6.
#
# FM counts a ButtonGroup's buttons by their place among its children (ButtonGroup.AddOption, IndexOf), and that number is
# the map's main page number. So a group's heading may not be a child of its own: it sits in one holder with the first button.

MB, PB, SB, OB = 'MenuBar', 'PrimaryNavigationBar', 'SecondaryNavigationBar', 'OverviewTitleBar'
TAB = 'navigation-tab-portal-default'                # what MenuBar calls its button
PAGE_BUTTON = 'navigation-tab-portal-clubcolour'     # the template it is
MARK_H = 20                          # a bookmark's row (FM's list places its rows by this, not by a stylesheet)
KEEPS = {'Home': 'PortalButton', 'Squad': 'SquadButton', 'Tactics': 'ClubTacticsButton', 'Training': 'TrainingButton',
         'Scouting': 'RecruitmentButton', 'Club': 'ClubButton'}      # FM's six, with their keyboard shortcuts


def _tab_button(t, src, parent, name, guid, index, text_id, text):
    """a copy of FM's main page button src, for another page; the keyboard shortcuts stay with FM's own six"""
    rid = t.clone(t, src, parent, 1763400001); el = t.refs[rid]['data']; el['m_SerializedDataOverride'] = []
    t.sd(t.refs[rid])['data']['name'] = name
    for o in t.refs[src]['data']['m_SerializedDataOverride']:
        rec = copy.deepcopy(t.refs[o['m_SerializedData']['rid']]); d = rec['data']; kind = rec['type']['class'].split('/')[0]
        if kind == 'SIImage' or (kind == 'SIButton' and name not in KEEPS.values()): continue       # the list has no pictures
        if kind == 'BindingVariables':
            v = {x['m_name']: x['m_scopeValue'] for x in d['ValueVariables']}
            ref = json.loads(v['tabpanel']['m_serializedData']); ref['m_value']['m_AssetGUID'] = guid
            v['tabpanel']['m_serializedData'] = json.dumps(ref, separators=(',', ':')); v['tabindex']['m_serializedData'] = f'Int|{index}|'
        if kind == 'SIText':
            f = d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']
            f['m_argumentBytes'] = list(b'\x01' + arg(b'SI.VisualScripting.GenericVisualArg`1[SI.Translation.TranslationID]', struct.pack('<i', text_id) + b'\x00'))
            d['DebugDisplay'] = text
        rec['rid'] = t.rid(); t.R.append(rec); t.refs[rec['rid']] = rec
        el['m_SerializedDataOverride'].append({'m_ElementId': o['m_ElementId'], 'm_ElementIdsPath': list(o['m_ElementIdsPath']), 'm_SerializedData': {'rid': rec['rid']}})
    return rid


def _swap(t, rid, old, new, guid):
    """the template instance rid shows another template"""
    el = t.refs[rid]['data']; own = [o['m_SerializedData']['rid'] for o in el['m_SerializedDataOverride']]
    el['m_TemplateAlias'] = new; el['m_SerializedDataOverride'] = []; el['m_AttributeOverrides'] = []
    d = t.sd(t.refs[rid])['data']; d['templateId'] = new; d['name'] = new
    t.R[:] = [r for r in t.R if r['rid'] not in own]
    for r in own: t.refs.pop(r)
    u = next(x for x in t.tt['m_Usings'] if x['alias'] == old); u['alias'], u['path'] = new, guid
    t.tt['m_Usings'].sort(key=lambda x: x['alias'])


def _one(t, rids, what):
    if len(rids) != 1: raise LookupError(f'{what} found {len(rids)} times')
    return rids[0]


def _bars(objs):
    """the four title bar templates and the elements in them that change; a LookupError when FM has changed them. Both halves
    ask it, like full_plan"""
    for n in (MB, PB, SB, OB):
        if n not in objs: raise LookupError(f'{n} not found')
    b = {n: Tree(objs[n]) for n in (MB, PB, SB, OB)}; m, p, s, o = (b[n] for n in (MB, PB, SB, OB))
    b['group'] = _one(m, m.named('ManagingClubButtons'), 'the club buttons')
    b['fm'] = {m.sd(m.refs[k])['data']['name']: k for k in m.children(b['group'])}
    if set(b['fm']) != set(KEEPS.values()): raise LookupError(f"the club buttons are now {sorted(b['fm'])}")
    b['inner'] = _one(p, p.named(MB), 'the main pages in the top row'); b['lower'] = _one(o, o.named(SB), 'the second row')
    b['guids'] = {u['alias']: u['path'] for t in (p, o) for u in t.tt['m_Usings']}
    b['name'] = next((r for r in s.named('ClubName') if s.sd(s.refs[r])['data'].get('TextBinding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'club.Name'), None); b['fixed'] = _one(s, s.named('BookmarksText'), 'the bookmark count text')
    if b['name'] is None: raise LookupError('the club name text not found')
    b['marks'] = _one(s, [r for r, x in s.refs.items() if (s.sd(x) or {}).get('data', {}).get('Binding', {}).get('m_direct', {}).get('Path', {}).get('m_path') == 'showbookmarks'], 'the bookmarks')
    b['marks list'] = _one(s, s.named('BookmarksList'), 'the list of bookmarks'); b['marks menu'] = _one(s, s.named('BookmarksPopupWidget'), 'the bookmarks menu')
    b['marks keys'] = _one(s, [r for r in subtree(s, b['marks']) if s.refs[r]['data']['m_FullTypeName'].endswith('.ContextShortcutsElement')], 'the bookmarks shortcut')
    b['marks root'] = _one(m, m.named('MenuBarBindingExpect'), 'the main pages\' holder')
    b['badge'] = _one(p, p.named('ClubBadgeStyleSetter'), 'the club badge')
    b['crest'] = _one(p, p.named('BindingSetter_NavHistoryIcon'), 'the badge box'); b['back'] = _one(p, p.named('BackForwardVisible'), 'the back button')
    row = p.children(p.refs[b['crest']]['data']['m_Parent']['rid'])
    if b['back'] not in row or row.index(b['crest']) != row.index(b['back']) + 1: raise LookupError('the badge does not follow the back button')
    # FM cuts the title bar off at its own height with an inline rule, which no stylesheet can undo; the list hangs below it
    b['bar'] = _one(o, o.named('TitleBarBindingRoot'), 'the title bar'); i = o.refs[b['bar']]['data']['m_RuleIndex']
    sheet = objs[OB].assets_file.objects[o.tt['inlineSheet']['m_PathID']].read_typetree()
    if i < 0 or len(sheet['m_Rules'][i]['m_Properties']) != 1: raise LookupError("the title bar's own style has changed")
    # FM gives half of the free room to search, date and Continue with an inline rule too (flex-grow); the tabs need it
    b['right'] = _one(p, p.named('RightAlignedContainer'), 'search, date and Continue'); i = p.refs[b['right']]['data']['m_RuleIndex']
    sheet = objs[PB].assets_file.objects[p.tt['inlineSheet']['m_PathID']].read_typetree()
    if i < 0 or [q['m_Id'] for q in sheet['m_Rules'][i]['m_Properties']] != [131084]: raise LookupError("the right end's own style has changed")
    return b


def _heading(m, s, like, holder, text):
    """a group's name: a copy of FM's bookmark count (its text format function), with fixed words"""
    rid = m.clone(s, like, holder, 1763400101, classes=['olr-rail-title']); d = m.sd(m.refs[rid])['data']
    d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(b'\x02' + arg(STR_T, b'\x01' + vs(text.upper().encode())) + arg(TL_T, b'\x00'))
    d['DebugDisplay'] = text; d['name'] = ''; d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1
    return rid


def _graft(t, src, rid, parent, uid_start, classes=None):
    """copy element rid of tree src, with all it holds (components too, which Tree.clone can't copy), to the end of parent"""
    recs = {}
    def take(r):
        if r in recs or r not in src.refs: return
        recs[r] = copy.deepcopy(src.refs[r]); d = recs[r].get('data') or {}
        for k in d.get('m_Children', []) + d.get('m_components', []) + ([d['m_SerializedData']] if 'm_SerializedData' in d else []): take(k['rid'])
    take(rid)
    rids = {r: t.rid() for r in recs}; uids = {x['data']['m_Id']: t.uid(uid_start) for x in recs.values() if 'm_Id' in (x.get('data') or {})}
    for r, x in recs.items():
        d = x['data']; x['rid'] = rids[r]
        for k in d.get('m_Children', []) + d.get('m_components', []): k['rid'] = rids[k['rid']]
        if d.get('m_SerializedData', {}).get('rid') in rids: d['m_SerializedData'] = {'rid': rids[d['m_SerializedData']['rid']]}
        if 'm_Parent' in d: d['m_Parent'] = {'rid': rids.get(d['m_Parent']['rid'], parent)}
        for k in ('m_Id', 'm_ParentId', 'uxmlAssetId'):
            if d.get(k) in uids: d[k] = uids[d[k]]
        if d.get('m_RuleIndex', -1) != -1: raise LookupError('the bookmarks have styles of their own')
        t.R.append(x); t.refs[x['rid']] = x
    new = rids[rid]
    if classes is not None: t.refs[new]['data']['m_Classes'] = classes
    t.refs[parent]['data'].setdefault('m_Children', []).append({'rid': new})
    return new


def _bookmarks(b):
    """FM's bookmarks, from the top bar to the end of the list (owner, 22 Dec 22:05: "Bookmarks can move from the top to the
    side similar to how they show in my FM 24 skin"): a heading with FM's own menu for choosing and ordering them, and one
    row each. The list, its rows, drag and drop and the keyboard shortcut stay FM's; the top bar's own copy goes."""
    m, s = b[MB], b[SB]; src = s.refs[b['marks']]['data']
    # the two values its rows need, with FM's defaults (without the second no bookmark can be dragged to another place)
    need = next(x['data']['Parameters'] for x in s.R if any(q.get('name') == 'bookmark-drag-key' for q in (x.get('data') or {}).get('Parameters', [])))
    m.sd(m.refs[b['marks root']])['data']['Parameters'] += [copy.deepcopy(q) for q in need if q['name'] in ('showbookmarks', 'bookmark-drag-key')]
    keep = src['m_Children']; src['m_Children'] = []                             # its holder without the row it held
    holder = _graft(m, s, b['marks'], b['marks root'], 1763400301, ['olr-rail-marks']); src['m_Children'] = keep
    head, _sd = m.add_ve(holder, ['olr-rail-marks-head'], '', 1763400301); m.refs[holder]['data']['m_Children'].append({'rid': head})
    m.refs[head]['data']['m_Children'] = [{'rid': _heading(m, s, b['fixed'], head, 'Bookmarks')}]
    menu_ = _graft(m, s, b['marks menu'], head, 1763400301)
    c = m.refs[menu_]['data']['m_Classes']; c[c.index('ui-concepts-chevron-down_small')] = 'ui-concepts-cog_small'
    m.sd(m.refs[menu_])['data']['Anchor'] = 0                                    # beside the button, up from its foot
    keys = _graft(m, s, b['marks keys'], holder, 1763400301, ['olr-rail-marks-list'])
    for r in subtree(m, keys):
        if m.refs[r]['data']['m_FullTypeName'].rsplit('.', 1)[-1] in ('NavigationFocusser', 'ComponentElement'): m.add_class(r, 'olr-rail-marks-list')
    lst = next(r for r in subtree(m, keys) if m.sd(m.refs[r]) and m.sd(m.refs[r])['data'].get('name') == 'BookmarksList')
    m.sd(m.refs[lst])['data'].update(Direction=0, ScrollViewMode=0, DynamicElements=0, FixedElementSize=float(MARK_H))
    v = m.sd(m.refs[lst])['data']['Binding']; v['m_kind'] = 1; v['m_direct']['Path']['m_path'] = 'gameworldsubtabsandbookmarks.CurrentSelectedBookmarksList'   # all of them
    # the setter that gives the row a least width per screen size goes
    wide = m.refs[lst]['data']['m_Parent']['rid']; up = m.refs[wide]['data']['m_Parent']['rid']; kids = m.refs[up]['data']['m_Children']
    if m.children(wide) != [lst]: raise LookupError('the list of bookmarks is not alone in its holder')
    kids[kids.index({'rid': wide})] = {'rid': lst}; m.refs[lst]['data']['m_Parent'] = {'rid': up}; m.refs[wide]['data']['m_Children'] = []
    old = s.refs[b['marks']]['data']['m_Parent']['rid']; s.refs[old]['data']['m_Children'].remove({'rid': b['marks']})
    gone = subtree(s, b['marks']); gone += [c['rid'] for r in gone for c in ((s.sd(s.refs[r]) or {}).get('data', {}).get('m_components') or [])]
    if not drop_records(m, [wide]) or not drop_records(s, gone): raise LookupError('the bookmarks are still in use in the top bar')


@patch(GAMEWORLD, "Navigation: the main pages in a list down the left, the page's name and tabs in one top bar")
def side_list(ctx):
    try: pages, _ = full_plan(ctx.other(GLOBAL_NAV)); b = _bars(ctx.objs)
    except LookupError as e: print(f'SKIP: side list: {e}'); return None
    m, p, s, o = (b[n] for n in (MB, PB, SB, OB)); group = b['group']

    # the 18 buttons
    first = {sec[0][0]: title for title, sec in SECTIONS}; kids, holder = [], None
    for i, (key, label, guid, _) in enumerate(pages):
        own, name = KEEPS.get(key), KEEPS.get(key) or f'Olr{key}Button'
        if key in first:
            holder, _sd = m.add_ve(group, ['olr-rail-group'] if kids else ['olr-rail-group', 'olr-rail-first'], '', 1763400001)
            h = _heading(m, s, b['fixed'], holder, first[key]); button = _tab_button(m, b['fm'][own or 'SquadButton'], holder, name, guid, i, label, key)
            m.refs[holder]['data']['m_Children'] = [{'rid': h}, {'rid': button}]; kids.append(holder)
        else: kids.append(_tab_button(m, b['fm'][own or 'SquadButton'], group, name, guid, i, label, key))
    old = m.children(group); m.refs[group]['data']['m_Children'] = [{'rid': k} for k in kids]
    gone = old + [x['m_SerializedData']['rid'] for k in old for x in m.refs[k]['data']['m_SerializedDataOverride']]
    if not drop_records(m, gone): print("SKIP: side list: FM's six buttons are still in use"); return None

    # As the game starts the list is whole at 21:9 and a strip of icons that opens over the page at 16:9 (olr-rail-slim); Preferences can have it the
    # other way in both (RailFold.cs). olr-rail-narrow tells the plugin which of the two shapes this is
    # the bars change places; the badge has the club's name beside it. Back and forward come first, then the badge, as in FM (owner,
    # 23 Dec 17:12, on 0.16.0: "Switch club and navigation icons"; the badge stood first until then)
    _swap(p, b['inner'], MB, SB, b['guids'][SB]); _swap(o, b['lower'], SB, MB, b['guids'][MB])
    o.refs[b['lower']]['data']['m_Classes'] = ['olr-rail'] if ctx.aspect == '21:9' else ['olr-rail', 'olr-rail-narrow', 'olr-rail-slim']; o.refs[b['bar']]['data']['m_RuleIndex'] = -1
    p.refs[b['right']]['data']['m_RuleIndex'] = -1
    p.add_class(b['crest'], 'olr-crest')
    club = p.refs[b['badge']]['data']['m_Parent']['rid']; p.add_class(club, 'olr-crest-club')
    label = p.clone(s, b['name'], club, 1763400201, classes=['olr-crest-name']); p.sd(p.refs[label])['data']['name'] = ''
    p.refs[club]['data']['m_Children'].append({'rid': label})
    for r in m.R:                                   # words as written, not in capitals (also for a nation and when out of work)
        if r['type']['class'] == 'SIText/UxmlSerializedData' and 'TextCase' in r['data']: r['data'].update(TextCase=0, TextCase_UxmlAttributeFlags=1)
    _bookmarks(b)
    for t in (m, p, s, o): t.save()
    return f'{len(pages)} main pages in {len(SECTIONS)} groups, the bookmarks under them'


@patch(GLOBAL, "Navigation: the open tab stands on the club's line")
def tab_line(ctx):
    """The owner, 23 Dec 12:48: "Slightly tidy the underline." The line was the foot of the tab's box, 13 wider than the words on both
    sides, and words in a tab with a menu stood a little higher than the others. The line is FM's own strip under the words now,
    which each kind of tab has (plain, with a menu, on a phone). A plain tab keeps the strip beside its row of words; it goes
    inside, as in the others, so that one rule places all three.
    23 Dec 18:32, "A: tabs stand on the club line": the tab is a field as high as the bar, the line lies on the club's strip"""
    t = ctx.tree('SecondaryTabButton')
    if not t: print('SKIP: SecondaryTabButton not found'); return None
    kind = lambda r: t.refs[r]['data'].get('m_FullTypeName', '').rsplit('.', 1)[-1]
    strips = [r for r in t.refs if (t.refs[r].get('data') or {}).get('m_FullTypeName') and kind(r) == 'SIStyleSetter' and [kind(k) for k in t.children(r)] == ['SIGradient']]
    if len(strips) != 3: print(f'SKIP: tab line: {len(strips)} strips, not 3'); return None
    for r in strips:
        up = t.refs[r]['data']['m_Parent']['rid']
        if kind(up) == 'SIButton':
            row = t.children(up)[0]
            if t.children(up) != [row, r] or kind(row) != 'VisualElement': print('SKIP: tab line: the plain tab has changed'); return None
            t.refs[up]['data']['m_Children'] = [{'rid': row}]; t.refs[row]['data']['m_Children'].append({'rid': r}); t.refs[r]['data']['m_Parent'] = {'rid': row}
        else: t.add_class(up, 'align-self-stretch')                     # as tall as the plain tab's row: words and line at one height
        t.add_class(r, 'olr-tab-line')
    # a tab is 24 high in the template, and the line of one with a menu 2, which no sheet can change: a tab is as high as the bar,
    # and its line covers the club's strip (navigation.uss)
    tabs = [r for r in t.refs if 'olr-nav-sub' in ((t.refs[r].get('data') or {}).get('m_Classes') or ())]
    if len(tabs) != 3: print(f'SKIP: tab line: {len(tabs)} tabs with the class, not 3'); return None
    for r in tabs + strips: t.refs[r]['data']['m_RuleIndex'] = -1
    t.save(); return '3 kinds of tab'


@patch(GLOBAL, "Navigation: a tab with one page under it opens it, without a menu")
def lone_choice(ctx):
    """The owner, 23 Dec 17:12, on 0.16.0, of a cup's Stages tab, whose menu held only "Stages": "Remove drop downs where there is only
    one option". FM draws a tab as a menu from one page up (row.ChildListCount > 0); from two up now. FM counts the pages that this
    competition, club or person has, so it is right for each. A tab without a menu opens the tab's own page, which is the one
    page in every list of FM's. The one exception is a staff member's Personal tab with the coaching course as its only entry: that
    stays in the menu of the Coaching Qualifications card, on the page the tab opens"""
    t = ctx.tree('SecondaryTabButton'); rid = t.named('ButtonOrDropdownSwitch') if t else []
    if len(rid) != 1: print(f'SKIP: lone choice: the switch between a tab and a menu found {len(rid)} times'); return None
    v = t.sd(t.refs[rid[0]])['data']['Binding']['m_visualFunction']['m_inputs']['m_variable']
    was, new = (b'\x03' + arg(ENUM_T, struct.pack('<i', 4)) + arg(INT_T, struct.pack('<i', n)) + path_vf_arg('row.ChildListCount') for n in (0, 1))
    if bytes(v['m_argumentBytes']) != was: print('SKIP: lone choice: FM decides on a menu in another way now'); return None
    v['m_argumentBytes'] = list(new); t.save(); return 'a menu from two pages up'


@patch(GAMEWORLD, "Navigation: the open page's name in the top bar is a heading")
def page_heading(ctx):
    """The owner, 23 Dec 14:19, on 0.14, of News: "Good, but make the 'news' heading more prevalent". The name of the open page was 13,
    smaller than the tabs beside it, and stands alone since the tabs that repeat a page are off. It has FM's own largest heading
    now, on every page of the list, with tabs or without, so that it doesn't change size from page to page. A player's, club's or
    competition's page keeps the small name: it has a header of its own with the name in it"""
    t = ctx.tree(SB)
    names = [r for r in (t.named('MainTabText') if t else []) if 'thematic-xs' in t.refs[r]['data']['m_Classes']]
    if not names: print("SKIP: page heading: the page's name was not found"); return None
    for r in names: t.refs[r]['data']['m_Classes'] = ['thematic-xl' if c == 'thematic-xs' else c for c in t.refs[r]['data']['m_Classes']]
    t.save(); return f'{len(names)} names'


@patch(GAMEWORLD, "Navigation: the name of a player, club or competition in the top bar has a panel of one width")
def one_name_panel(ctx):
    """The owner, 25 Dec 15:59, on 0.32: "Can this not have the arrows move each time. The panel should be the same size irrespective of
    length." The panel was as wide as the name, so FM's arrows (the next or previous player) and the tabs stood elsewhere after each
    press. The row has the width now (.olr-nav-who, navigation.uss), on every page with these arrows whose name they change; the name
    takes what its picture and the arrows leave of it (FM's own class), so the arrows are always at the panel's end"""
    t = ctx.tree(SB); switch = t.named('ViewedEntityTypeSwitch') if t else []
    if len(switch) != 1: print(f'SKIP: name panel: {len(switch)} of them'); return None
    called = lambda r: (t.sd(t.refs[r]) or {'data': {}})['data'].get('name') or ''
    found = []
    for row in t.children(switch[0]):
        kids = t.children(row); arrows = [k for r in kids for k in t.children(r) if called(k).endswith('QuickFlick')]
        name = [r for r in kids if 'thematic-xs' in t.refs[r]['data']['m_Classes']]
        if len(name) == len(arrows) == 1: found.append((row, name[0]))
    if len(found) != 6: print(f'SKIP: name panel: {len(found)} kinds of page, not 6'); return None
    for row, name in found: t.add_class(row, 'olr-nav-who'); t.add_class(name, 'base-template-grow')
    t.save(); return '6 kinds of page'


@patch(GAMEWORLD, "Navigation: the arrows beside a name fill the end of its panel")
def large_arrows(ctx):
    """The owner, 27 Dec 14:32, on 0.43, of the arrows beside a player's name: "Arrows could be larger/easier to select." FM's are 14 x 11
    with a mark of 8, in the middle of the panel's end. Now each is half the panel's height: 28 x 24, four times the room to press.
    They lie over the 14 that were empty behind them, so names keep their room and the tabs their places. The marks are at the size
    FM draws them for (16). Sizes are written into the templates, which costs the sheets nothing. Every arrow of the top bar: a
    player, a club ..., and Squad and Club at your own.
    27 Dec 15:55, on 0.44: "Tidier please." FM's lighter ground, on two halves of the panel, stood there as two boxes against the open
    tab, each with a small mark lost in it. There is no ground now, and the marks are a pair in the panel's middle, 15 from one to
    the other, whatever is pressed around them. Under the mouse a mark is lit, on a field of its own size (.olr-flick, navigation.uss)"""
    from pitch import Inline                                                     # here: patches run in the order their files are read
    bar, flick = ctx.tree(SB), ctx.tree('OverviewQuickFlick')
    if not bar or not flick: print('SKIP: large arrows: a template is missing'); return None
    alias = lambda r: (bar.refs[r].get('data') or {}).get('m_TemplateAlias') or ''
    here = [r for r in bar.refs if alias(r) == 'OverviewQuickFlick']
    ends = [r for r in bar.refs if alias(r) == 'layout-divider-solid-vertical' and PANEL_END in bar.refs[r]['data']['m_Classes']]
    up, down = flick.named('QuickFlickUp'), flick.named('QuickFlickDown')
    marks = [flick.children(b[0]) if len(b) == 1 else [] for b in (up, down)]
    if len(here) != 8 or len(ends) != 1 or [len(m) for m in marks] != [1, 1]:
        print(f'SKIP: large arrows: {len(here)} places, {len(ends)} ends, {[len(m) for m in marks]} marks'); return None
    wide, high, over = ARROW; ink = Inline(ctx, flick)
    for b, gap in ((up[0], 1.0), (down[0], 0.0)):
        ink.put(b, width=wide, height=high, margin_bottom=gap, opacity=1.0, background_color=(0.0, 0.0, 0.0, 0.0)); flick.add_class(b, 'olr-flick-key')
    for m, to in zip(marks, (ARROW_IN, -ARROW_IN)): ink.put(m[0], width=16.0, height=16.0, top=to); flick.add_class(m[0], 'olr-flick')
    ink.save(); flick.save()
    ink = Inline(ctx, bar)
    for r in here:
        ink.put(r, margin_left=4 - ARROW_FREE, margin_right=ARROW_FREE - over, flex_shrink=0)      # FM's 4 before them: names keep their room
        ink.put(bar.refs[r]['data']['m_Parent']['rid'], height=PANEL_HIGH, flex_shrink=0)      # FM holds the two in 30, and a long name pushed them aside
    ink.save()
    bar.refs[ends[0]]['data']['m_Classes'].remove(PANEL_END)                     # its 8 are the switch's now (navigation.uss): nothing of FM's lies over the arrows
    bar.save(); return f'8 places, {wide:g} x {high:g}'


@patch(GAMEWORLD, "News: one heading, the top bar's")
def news_home(ctx):
    """the page said "News Home" with a picture right under the top bar's "News". That line goes, and the header is as much lower
    (.olr-news-home, navigation.uss), so the stories and the league tables get its room. For You, Around The World and the hubs keep
    their own titles: there the top bar says "News" still"""
    head, page = ctx.tree('NewsHomeSiteHeader'), ctx.tree('NewsHomeSite')
    if not head or not page: print('SKIP: News Home not found'); return None
    row, root = head.named('Header'), page.named('BindingRoot')
    names = [(head.sd(head.refs[k]) or {}).get('data', {}).get('name') for r in row for k in head.children(r)]
    if len(row) != 1 or len(root) != 1 or names != ['Icon', 'Title']: print('SKIP: News Home has changed', len(row), len(root), names); return None
    head.add_class(row[0], 'olr-hide'); page.add_class(root[0], 'olr-news-home')
    head.save(); page.save(); return 'its own title hidden'


@patch(GAMEWORLD, "Set Piece Analysis: its four graphs fill the row")
def set_piece_row(ctx):
    """four tiles of 312 left the right third of the row empty (the owner's shots, 22 Dec 22:13). The row is 2,030 wide beside the
    page list. FM leaves 16 after each tile but the last and 16 under the row, inside its own fixed height: 4 x 496 + 3 x 16 =
    2,032. .olr-fullrow (ultrawide.uss) takes the 16 under the tiles for them and lets the row run 16 past its right end, so it never
    needs a scroll bar if FM counts the last margin too. 21:9 only: at 16:9 four of these would not fit"""
    if ctx.aspect != '21:9': return Unused("FM's tile width at 16:9")
    t = ctx.tree('TeamReportSetPiecesAnalyticsBlock_20x4')
    x = [r['data'] for r in t.R if (r.get('data') or {}).get('FixedElementSize') == 312.0] if t else []
    if len(x) != 1: print('SKIP: Set Piece Analysis row found', len(x)); return None
    x[0]['FixedElementSize'] = 496.0
    row = [k for k, r in t.refs.items() if 'data-hub-observations-containers' in ((r.get('data') or {}).get('m_Classes') or [])]
    if len(row) != 1: print('SKIP: Set Piece Analysis list found', len(row)); return None
    t.add_class(row[0], 'olr-fullrow'); t.save()
    return 'tiles of 496'


@patch(GLOBAL, "Club header: the line between Nickname and Reputation")
def club_header(ctx):
    """FM stacks the nickname and the line after it, so "Nickname" runs into "Reputation". The holder gets the row classes the
    header's other holders have"""
    t = ctx.tree('ClubSiteHeaderTemplate')
    nick = t.named('Nickname') if t else []
    if len(nick) != 1: print('SKIP: club header nickname found', len(nick)); return None
    up = t.refs[nick[0]]['data']['m_Parent']['rid']
    if t.refs[up]['data']['m_FullTypeName'].rsplit('.', 1)[-1] != 'SIVisible': print('SKIP: club header has changed'); return None
    for c in ('align-self-stretch', 'align-items-center', 'row-direction-normal'): t.add_class(up, c)
    t.save(); return 'in one row'


@patch(GLOBAL, 'Navigation: a place for an icon in each main page button')
def page_icons(ctx):
    """one element before the button's words; navigation.uss gives each page its picture (tools/nav-icons). The owner, 23 Dec 00:28,
    on the tidied list's drawing: "With icons". MenuBar calls its button navigation-tab-portal-default, but the GUID beside that
    name is this template's (only MenuBar uses it)"""
    t = ctx.tree(PAGE_BUTTON); frame = t.named('MainFrame') if t else []
    if len(frame) != 1: print('SKIP: page icons: the button has changed', len(frame)); return None
    icon, _sd = t.add_ve(frame[0], ['olr-ico'], '', 1763400401)
    t.refs[frame[0]]['data']['m_Children'].insert(0, {'rid': icon}); t.save()
    return 'one element'
