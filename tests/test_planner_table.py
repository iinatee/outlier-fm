"""Squad Planner tables (Recruitment > Squad Planner), laid out as FM lays them out (fmtable.py). No game files needed.

The 0.7.88 run (20 Dec 2026) found the Planning view's name column at FM's 138: 169 units at 21:9 ("Juan Fernando Tr...",
"Domestic Cup Goalkee...") and about 140 at 16:9 ("Thabiso Bartl..."). Its cell needs the name plus 34 and the agreed
playing time under it plus 28: "Aleksandar Spasojevic" 193, "Hot Prospect for the Future" 192 (patches.PLANNER_NAME).

Column areas: 21:9 from dump v1-0782/v1spl1 (the table 1,551.4 wide, its cells 1,542.9 with the 44-unit selection
column). 16:9 from the same layout: the planner tile is 1,624 wide at 16:9 (dump c2spl, Full Squad View) less its
padding 34.2, the position column on its left (612.9 at 21:9, FM's fixed width) and the scroller 8.4: 968.5. The run's
"Thabiso Bartl..." fits that (FM's 138 scaled to about 140 there)."""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
import aspect169 as A
import fmtable as T
import patches as P

AREA_219, AREA_169 = 1542.9, 968.5
FIXED = {'drag-column-icon-position', 'transfer-value'}   # FM's table factory doesn't let these grow or shrink

# (column, width, minimum): FM's own widths where patches.table_fixes copies the column from FM's view (frm=SP)
PLANNING = [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 75, 75),
            ('name-playingtime', P.PLANNER_NAME, 190), ('age', 60, 60),
            ('scouted-best-position-and-short-role-and-widget', 180, 160),
            ('ip-star-range-for-squad-planner-season', 91, 91), ('potential-ability-stars', 100, 100),
            ('contract-expiry-date', P.EXPIRES, 110), ('wage', 95, 90), ('transfer-value', 170, 160),
            ('tactical-effectiveness-gauge-for-position-and-tactic', 85, 80), ('remove-column', 55, 55)]
# FM's two other planner views, as FM 27.2.1's bundle holds them (width 0 = the factory's default), name as patched
FORM = [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 100, 100),
        ('name-playingtime', P.PLANNER_NAME, 190), ('scouted-best-position-and-short-role-and-widget', 100, 80),
        ('club-apps', 50, 44), ('club-assists', 50, 44), ('club-goals', 50, 44), ('average-club-rating', 60, 60),
        ('remove-column', 50, 50)]
REPORTS = [('drag-column-icon-position', 130, 130), ('inf-squad-planner', 100, 100),
           ('name-playingtime', P.PLANNER_NAME, 190), ('assistant-opinion-player-style', 100, 100),
           ('assistant-opinion-best-position', 60, 60), ('assistant-opinion-best-role', 70, 70),
           ('ip-star-range-for-squad-planner-season', 100, 100), ('remove-column', 50, 50)]


def cols(spec, ranked):
    pr = A.priorities(*A.RANKS['RecruitmentSquadPlannerTable']) if ranked else {}
    return [T.Column(c, float(w), float(mn), -1.0, pr.get(c, 0), c not in FIXED) for c, w, mn in spec]


def check(spec, ranked, area):
    got = T.layout(cols(spec, ranked), area)
    for c, w, _ in spec:
        if c in got:
            assert got[c] >= w, f'{c} squeezed to {got[c]} of {w} at {area}'
    assert got['name-playingtime'] >= P.PLANNER_NAME
    return got


def test_planner_name_holds_the_longest_names_and_playing_times():
    assert P.PLANNER_NAME >= 193.4      # "Aleksandar Spasojevic" 159.2 + 34.2; "Hot Prospect for the Future" 191.7


def test_planning_view_keeps_every_column_at_21x9():
    got = check(PLANNING, False, AREA_219)       # 21:9 doesn't rank this view (aspect169.BOTH_ASPECTS: squad only)
    assert set(got) == {c for c, *_ in PLANNING}


def test_planning_view_at_16x9_leaves_out_the_money_columns_not_the_names():
    got = check(PLANNING, True, AREA_169)
    assert {c for c, *_ in PLANNING} - set(got) == {'wage', 'transfer-value', 'contract-expiry-date',
                                                     'tactical-effectiveness-gauge-for-position-and-tactic'}
    for area in range(950, 1600, 3):              # a little narrower or wider: still nothing squeezed
        check(PLANNING, True, float(area))


def test_the_other_planner_views_keep_the_name_whole_at_both_aspects():
    for spec in (FORM, REPORTS):
        for area in (AREA_169, AREA_219):
            check(spec, False, area)


def test_planning_view_is_ranked_as_built():
    assert {c for c, *_ in PLANNING} == set(A.RANKS['RecruitmentSquadPlannerTable'][0]) | set(
        A.RANKS['RecruitmentSquadPlannerTable'][1])


# ---- Position view, the first XI table (ultrawide_port: InitFunction column list, FM's factory widths shared out in
# proportion). 21:9 1,239 units (dump v1spl1, fourteen columns then: the name 213.9); 16:9 the planner table's 976.9 less
# the issues column (280 and a 24 gap) and the scroller 7.7: 665.
XI_FACTORY = {'portrait-name': 200, 'assistant-opinion-current-ability-in-selected-ip-role': 125,
              'assistant-opinion-current-ability-in-selected-oop-role': 125, 'tactical-effectiveness-role-suitability': 50,
              'tactical-effectiveness-gauge': 50, 'form': 64, 'last-five-matches-rating': 90, 'average-rating': 90,
              'stats-overall-appearances': 60, 'goals': 60, 'expected-goals': 60, 'stats-overall-assists': 60,
              'expected-assists': 60}
XI_219, XI_169 = 1239.2, 665.0
XI_NAME = 55 + 159.2 + 1         # portrait and gaps, "Aleksandar Spasojevic" at 14 px


def xi_name(columns, area):
    return XI_FACTORY['portrait-name'] * area / sum(XI_FACTORY[c] for c in columns)


def test_first_xi_names_whole_at_both_aspects():
    import ultrawide_port as uw
    assert set(uw.PLANNER_XI_COLUMNS) == set(XI_FACTORY)
    # the dump's fourteen columns left the name 213.9 (its cells: 1,239.2), this model 214.8: a unit short
    assert round(XI_FACTORY['portrait-name'] * XI_219 / (sum(XI_FACTORY.values()) + 60), 1) == 214.8
    assert xi_name(uw.PLANNER_XI_COLUMNS, XI_219) >= XI_NAME
    assert xi_name(uw.PLANNER_XI_COLUMNS, XI_169) < 125                   # the 0.7.88 run: about eight letters
    assert set(uw.PLANNER_XI_COLUMNS_NARROW) < set(uw.PLANNER_XI_COLUMNS)
    assert xi_name(uw.PLANNER_XI_COLUMNS_NARROW, XI_169) >= XI_NAME


def test_the_16x9_build_takes_the_narrow_first_xi():
    import ultrawide_port as uw
    seen = {}

    class Ctx:
        src, env = None, None

    for aspect in ('16:9', '21:9'):
        ctx = Ctx(); ctx.aspect = aspect
        P._ultrawide(ctx, lambda: seen.__setitem__(aspect, uw.PLANNER_XI_NARROW))
    assert seen == {'16:9': True, '21:9': False}
