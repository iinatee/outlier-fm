"""The way round the game: FM's pages regrouped by how much they matter, and the main ones listed down the left.

Nathan, 22 Dec 2026: "It's so unintuitive to have different levels of headers each with incomparable levels of importance.
The set pieces and penalties don't belong in the same place as player database, for example." He chose the drawing with 19
main pages on one level, down the left; every other page is a tab of the main page it belongs to.

FM keeps its page groups in one small bundle (ui-globalnavigation): a map of main tabs, each with a list of pages. Any page
that opens, from a menu, a link, a bookmark or Back, is looked up in that map to light the right main tab and show its tabs
(GameWorldTabsAndBookmarksModule.UpdateTabSelections). So the club manager's map is written anew here, from FM's own page
entries, and FM does the rest itself: opening pages, conditions, lit tabs, names in the player's language. The national
team's and the unemployed manager's maps, which share FM's lists, are left as they are.
"""
import copy

from engine import GAMEWORLD, GLOBAL_NAV, arg, load, objects_by_name, patch

CLUB_MAP = 'ClubManagerGlobalNavigationMap'

P, S, T, R, G, C = 'PortalSubtabs', 'SquadSubtabs', 'TacticsSubtabs', 'RecruitmentSubtabs', 'TrainingSubtabs', 'ClubSubtabs'

# FM's own words, by their number in its language files, so that they follow the game's language
HOME, MORE, BUDGETS, FIXTURES = 14167, 23937, 4467, 45713


def menu(label, *pages):
    """a tab that opens a short menu of these pages"""
    return ('menu', label, pages)


def flat(where, name):
    """each page in FM's drop-down, as a tab of its own"""
    return ('flat', where, name)


# (key, FM's word for it, FM's picture for it, its pages). A page is (FM's list, its name there, the name in its drop-down).
# The first page is the one the main page opens on. A page FM lists with pages under it keeps them, as a menu.
SEASON = (
    ('Home', HOME, (P, 'Overview')),
    ('Messages', None, (P, 'Messages')),
    ('Fixtures', FIXTURES, (P, 'Calendar', 'Fixture Schedule (Tab)'), (P, 'Calendar', 'General (Tab)'), (P, 'Calendar', 'Go On Holiday')),
    ('Competitions', None, flat(P, 'Competitions')),
    ('News', None, flat(P, 'News')),
)
TEAM = (
    ('Squad', 39998, (S, 'First Team', 'First Team'), (S, 'Overview (Club)'), (S, 'Youth Team 1'), (S, 'Youth Team 2'), (S, 'Youth Team 3'),
     (S, 'Loans'), (S, 'Dynamics'), (S, 'Dynamic FMC'), (G, 'Medical Centre'),
     menu(MORE, (S, 'First Team', 'Squad Registration'), (S, 'First Team', 'Captains'), (S, 'First Team', 'Squad Numbers'),
          (S, 'First Team', 'Discipline'), (S, 'First Team', 'Internationals'))),
    ('Tactics', 40000, (T, 'Overview'), (T, 'Set Pieces'), (T, 'Penalities'), (T, 'Opposition Instructions'), (T, 'Tactics Feedback')),
    ('Training', 40024, (G, 'Overview'), (P, 'Calendar', 'Training (Tab)'), (G, 'Training Schedule'), (G, 'Next Match Preparation'), (G, 'Individual'), (G, 'Mentoring'),
     (G, 'Intensity'), (G, 'Tactical Effectiveness'), (G, 'Coach Assignments')),
    ('DataHub', None, (T, 'Data Hub')),
    ('Youth', None, (S, 'Youth Setup', 'Overview'), (S, 'Youth Setup', 'Youth Candidates')),
)
TRANSFERS = (
    ('Players', None, (R, 'Player Database')),
    ('Shortlists', None, (R, 'Club Shortlist')),
    ('Scouting', None, (R, 'Scouting ', 'Scout Reports'), (R, 'Overview (Club)'), (R, 'Scouting ', 'Recruitment Focus (Club)'),
     (R, 'Scouting ', 'Assignments'), (R, 'Scouting ', 'Scouting Range'), (R, 'Scouting ', 'Scouting Priorities'), (R, 'Scouting ', 'Not Interested List')),
    ('Planner', 35777, (R, 'Planner (Club)', 'Squad Planner'), (R, 'Planner (Club)', 'Current Best XI'), (R, 'Planner (Club)', 'Contracts'), (R, 'Planner FMC (Club)', 'Squad Depth FMC')),
    ('Transfers', 39979, (R, 'Transfers', 'Transfer Activity'), (R, 'Transfers', 'Transfer History'), (R, 'Transfers', 'Transfer Window'), (R, 'Transfer Room'),
     menu(MORE, (R, 'Transfers', 'Recruitment Objectives'), (R, 'Transfers', 'Clauses'), (R, 'Transfers', 'Recruitment Feedback'),
          (R, 'Transfers', 'Draft Allocations'), (R, 'Transfers', 'Trade Value'), (R, 'Transfers', 'Waiver List'), (R, 'Transfers', 'Draft History'))),
)
CLUB = (
    ('Club', 40001, (C, 'Overview'), (C, 'Club Profile'), (C, 'Club History'), (C, 'Club Vision'), (C, 'Supporters')),
    ('Finances', None, (C, 'Finances', 'Overview'), (C, 'Finances', 'Wages'), (C, 'Finances', 'Income'), (C, 'Finances', 'Expenditure'),
     (C, 'Finances', 'Sponsorship'), (C, 'Finances', 'Debts and Loans'),
     menu(BUDGETS, (C, 'Finances', 'Transfer Budgets'), (C, 'Finances', 'Wage Budgets'), (C, 'Finances', 'Scouting Budgets')),
     menu(MORE, (C, 'Finances', 'Summary'), (C, 'Finances', 'Projections'), (C, 'Finances', 'FFP'), (C, 'Finances', 'League Specific'), (C, 'Finances', 'Clauses'))),
    ('Staff', None, (C, 'Staff'), (C, 'Staff FMC'), (C, 'Responsbilities'), (R, 'Staff Recruitment')),
    ('Career', None, flat(P, 'Career')),
)
SECTIONS = (('Season', SEASON), ('Team', TEAM), ('Transfers', TRANSFERS), ('Club', CLUB))
MAIN = [m for _, pages in SECTIONS for m in pages]

# FM's pages left out of the club manager's map on purpose: the same page under another name, or one for another job.
LEFT_OUT = {
    (P, 'Calendar (Unemployed)'), (P, 'Player Database'), (P, 'Shortlists'), (P, 'Staff Recruitment'),    # unemployed
    (S, 'Overview (International)'), (S, 'Youth Setup (Int)'), (R, 'Overview (Int)'), (R, 'Scout Reports (Int)'), (R, 'Scouting Focuses (Int)'),
    (R, 'Planner (Nation)'), (R, 'International Squad Reg'), (R, 'International Finals Squad Reg'), (R, 'National Shortlist'),    # national team
    (P, 'News', 'Competitions Hub (Unemployed)'), (R, 'Scouting ', 'Recruitment Focus (Nation)'),
    (S, 'First Team', 'Tactics'), (S, 'First Team', 'Medical Centre'), (S, 'First Team', 'Fixture Schedule (Tab)'),   # links to pages kept elsewhere
    (S, 'Youth Setup', 'Youth Team 1'),
    (R, 'Scouting FMC'), (R, 'Transfers FMC'), (R, 'Planner FMC (Club)', 'Contracts'),    # FM's lighter edition: the same pages in another order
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

    def ref_type(self):
        """how FM records a page that sits in a drop-down"""
        return next(r['type'] for _, refs in self.t.values() for r in refs.values() if r.get('data') and 'PropertyValue' in r['data'])


def plan(lists):
    """[(key, name's number, [(page, [pages in its menu])])] for every main page, all of FM's entries found"""
    def node(p):
        if p[0] == 'menu':
            kids = [lists.find(*k) for k in p[2]]
            head = copy.deepcopy(kids[0]); head['ChildList'] = []; head['name'] = head['debug_name'] = 'More' if p[1] == MORE else 'Menu'
            v = head['PropertyValue']; v['m_displayValue'] = {'GameID': p[1]}; v['m_isHyperlink'] = 1; v['m_isPossiblePrimaryOverride'] = 0
            v['m_conditionGates'] = []; v['m_conditionArgs'] = []
            return [(head, kids)]
        if p[0] == 'flat': return [(k, []) for k in lists.kids(p[1], lists.find(p[1], p[2]))]
        e = lists.find(*p)
        return [(e, lists.kids(p[0], e) if len(p) == 2 else [])]
    out = []
    for key, label, *pages in MAIN:
        nodes = [n for p in pages for n in node(p) if (p[0] == 'menu' or (n[0]['name'] and not _skip(p, n[0])))]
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
# (MenuBody: SquadScreen and RecruitmentScreen among them), so those two stand here although First Team and Scout Reports
# come first in their rows; the plugin opens those first pages (Navigation.cs), as FM's own start-page setting would.
KNOWN_BY = {'Squad': (S, 'Overview (Club)'), 'Scouting': (R, 'Overview (Club)')}
RENAME = {('Fixtures', 'General (Tab)'): 35679, ('Training', 'Training (Tab)'): 42632, ('Scouting', 'Overview (Club)'): 40004}   # Calendar, Training Schedule, Recruitment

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
        out.append((key, label, guid, nodes))
    if len({g for _, _, g, _ in out}) != len(out): raise LookupError('two main pages share a page')
    return out, lists


@patch(GLOBAL_NAV, 'Navigation: 19 main pages on one level, the others as their tabs (club managers)')
def page_groups(ctx):
    objs = ctx.objs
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
