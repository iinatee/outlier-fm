"""Templates of FM's that Outlier writes over, and whether FM still uses them.

FM finds a template by a number in its catalog, so a new one can't be added: ours are written over some that FM has and doesn't use. "Doesn't use" was
only looked up in the ten bundles Outlier changes. Match > Tactics took CompWithStageCell that way, which the Fixture Schedule's table asks for from
ui-calendar: its Competition column stood empty from 0.18 to 0.47.2, at both shapes.

outside.txt holds the numbers FM's other bundles ask for (27.2.1; numbers only). A template written over must be asked for by nobody: not by them,
and not by a page, tile or table in our ten that is left as FM's, unless it is named in KNOWN with the reason.

    python builder/taken.py ORIG_DIR PATCHED_DIR             # lists what is written over and in use; exit code 1 where one isn't known
    python builder/taken.py --outside FM_BUNDLE...           # writes outside.txt anew, after an update of FM's"""
import glob
import os
import re
import sys

LIST = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'outside.txt')
NUMBER = re.compile(rb'[0-9a-f]{32}')

# name: why it may be written over although something in FM asks for it
PHONE = "FM draws it on telephones only"
KNOWN = {n: PHONE for n in ('CompetitionPlayerStatsPhoneBlock', 'CompetitionTeamStatsPhoneBlock', 'LoansBlockOutOnLoan_Phone', 'LoansBlockSuggestions_Phone',
                            'TacticsFormationPhoneDropdown', 'TacticsTeamShapeTile_Phone', 'TacticsInPossessionTile_Phone_4x4', 'TacticsOutOfPossessionTile_Phone_4x4',
                            'TacticalPlannerBlock-Phone', 'TacticalPlannerCollapsablePitchesPhoneLandscape', 'OnThePitchSetPieceRoutineBar-phone', 'SetPiecesWidget-phone',
                            'PhoneShoutResultPlayerBlock', 'BestXIPositionPhone', 'PassMaps_BlockPhone', 'PassMaps_ComparisonBlockPhone', 'HallOfFameBlock-Phone',
                            'RecruitmentFocusToolTableBlockPhoneLayout', 'PlayerSearchConditionFilterItemPhone', 'PlayerSearchConditionFiltersPhoneBlock')}
KNOWN.update({
    'StartDatePhoneLayoutRow': 'only ManagerClubAndStartDateSummaryBlock asks for it, and nothing asks for that',
    'CreateNewTacticNavBarTile': "the foot of FM's older pages for a new tactic, which nothing opens; their own cards are written over too",
    'TacticalStylesEditCardSimplifiedDetailsBlock': 'telephones, and a size (8 x 4) no page has',
    'PlayerNameDescriptionLoanCell': "a column of PlayerTableFactory only the view PlayerLoansTable has, and only a telephone's page of loans has that view",
    'ManagerCreationTitle': "the heading of the new-manager pages itself, redrawn (startmenus.py)",
})


def outside():
    with open(LIST, encoding='ascii') as f: return {x.strip() for x in f if x.strip() and not x.startswith('#')}


def _ids(tt):
    """the elements of a template, but its root"""
    return {r['data']['m_Id'] for r in tt['references']['RefIds'] if (r.get('data') or {}).get('m_Id') and r['data'].get('m_FullTypeName') != 'UnityEngine.UIElements.UXML'}


def asked(path):
    """{number: names of the objects in this bundle that ask for it}, {name: number}"""
    import UnityPy
    env = UnityPy.load(path); out, held, at = {}, {}, {}
    for o in env.objects:
        if o.type.name == 'AssetBundle':
            for k, v in o.read_typetree()['m_Container']: at[v['asset']['m_PathID']] = k
            continue
        name = o.peek_name() if o.type.name == 'MonoBehaviour' else o.type.name
        for g in NUMBER.findall(o.get_raw_data()): out.setdefault(g.decode(), set()).add(name or '?')
    for o in env.objects:
        if o.type.name == 'MonoBehaviour' and o.path_id in at: held[o.peek_name()] = at[o.path_id]
    return out, held


def written_over(orig, new):
    """names of the templates in this bundle of which nothing of FM's is left"""
    import UnityPy
    trees = lambda p: {o.peek_name(): o for o in UnityPy.load(p).objects if o.type.name == 'MonoBehaviour'}
    a, b = trees(orig), trees(new); out = []
    for n, o in a.items():
        if n not in b or o.get_raw_data() == b[n].get_raw_data(): continue
        was, now = o.read_typetree(), b[n].read_typetree()
        if 'references' not in was or 'm_VisualElementAssets' not in was and 'inlineSheet' not in was: continue
        if _ids(was) and not _ids(was) & _ids(now): out.append(n)
    return out


def check(orig, new):
    """[(template, who asks for it)] of what is written over and still in use"""
    ask, number, over = {}, {}, []
    for f in sorted(glob.glob(os.path.join(orig, '*.bundle'))):
        mine = os.path.join(new, os.path.basename(f)); a, held = asked(f)
        for g, who in a.items(): ask.setdefault(g, set()).update(who)
        if 'visualtreeassets' in f and os.path.exists(mine): number.update(held); over += written_over(f, mine)
    away = outside(); out = []
    for n in over:
        g = number.get(n); who = sorted(ask.get(g, set()) - set(over) - {n}) + (['another bundle of FM\'s'] if g in away else [])
        out.append((n, who))
    return out


def main(argv):
    if argv[:1] == ['--outside']:
        found = set()
        for f in argv[1:]: found |= set(asked(f)[0])
        with open(LIST, 'w', encoding='ascii', newline='\n') as f: f.write("# numbers FM's bundles outside our ten ask for (builder/taken.py)\n" + ''.join(g + '\n' for g in sorted(found)))
        print(len(found), 'numbers'); return 0
    bad = 0
    for n, who in check(*argv):
        if who: known = n in KNOWN; bad += not known; print(('known   ' if known else 'IN USE  ') + n + ': ' + ', '.join(who[:6]) + (f' ({KNOWN[n]})' if known else ''))
        else: print('free    ' + n)
    return int(bad > 0)


if __name__ == '__main__': sys.exit(main(sys.argv[1:]))
