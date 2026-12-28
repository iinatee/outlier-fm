"""16:9 release: the table views Outlier rebuilt for 21:9 rank their columns, so a narrower table drops the least useful
first (docs/release-16x9.md, Table views; plan docs/superpowers/plans/2026-12-19-16x9-release.md, Task 4).

FM's own views rank their columns with m_priority: 0 is always shown, and when a table runs out of width FM leaves out
the columns with the highest numbers first (FM 27.2.1's own ranks put every name column at 0 and, on the Tactics screen,
role ability at 1 and "games missed in a row" at 22). The views Outlier rebuilt for 21:9 set every column to 0, so at
16:9 (1,680 units wide instead of 2,257.5) none can be dropped and every column is squeezed instead.

At 16:9 each of those views keeps a core at 0: who the player is and the figures the view is named for (FM's own core
where FM ranked the view). The other columns are ranked, least useful first: what FM's own view of the same name ranks
lowest; then what a sibling view of the same table shows as its subject; the view's own subject last. An added column
sits just before the FM column it belongs with (expected goals before goals). Columns FM shows at different breakpoints
in each other's place (club name or club badge, recommendation in words or as a grade) are ranked alike.

The squad screen's views (FirstTeamTable...) are ranked at 21:9 too: their table is about 1,823 units wide there (the
squad tile takes 23 of 27 grid columns) and General Info needs about 1,950 with every column whole, so at 21:9 it leaves
out happiness instead of squeezing every column (fmtable.py, tests/test_squad_tables.py). The other views keep FM's
order at 21:9.

patches.py registers rank_columns last (not at import), so it runs after every patch that builds these views."""
NAME = 'Tables: columns ranked so a narrower table drops the least useful first (squad at both aspects, the rest at 16:9)'

_SQUAD = ('position-dropdown', 'inf-team', 'portrait-name')
_TACTIC_DROP = ('match-load', 'overall-injury-risk', 'fatigue-icon', 'expected-assists', 'overall-assists',
                'expected-goals', 'overall-goals', 'stats-overall-appearances', 'stats-last-match-rating',
                'form-with-value', 'tactical-effectiveness-gauge', 'positions', 'morale-icon-only', 'sharpness')

# view: (core, drop). core never dropped; drop least useful first.
RANKS = {
    # ---- Squad, First Team (column area about 1,248 at 16:9, 1,577 with the tile maximised; 21:9 about 1,823 and 2,152)
    'FirstTeamTableGeneralInfo': (
        _SQUAD + ('position', 'age', 'scout-opinion-current-ability', 'scout-opinion-potential-ability',
                  'condition-icon', 'match-sharpness', 'morale-icon-only', 'average-rating', 'stats-overall-appearances',
                  'goals', 'stats-overall-assists'),
        ('hierarchy-overall-happiness', 'contract-expiry-date', 'transfer-value', 'wage', 'playing-time',
         'assistant-opinion-best-role', 'expected-assists', 'expected-goals')),
    'FirstTeamTableSelectionInfo': (
        _SQUAD + ('position', 'condition-icon', 'match-sharpness', 'morale-icon-only', 'overall-injury-risk', 'form',
                  'average-rating'),
        ('stats-player-of-the-match', 'stats-minutes', 'tactical-effectiveness-gauge', 'yellow-cards',
         'playing-time-happiness', 'stats-overall-assists', 'goals', 'stats-overall-appearances',
         'last-five-matches-rating')),
    'FirstTeamTableContract': (
        _SQUAD + ('age', 'position', 'contract-status', 'wage', 'contract-expiry-date'),
        ('contract-offered-expiry-date', 'contract-offered-wage', 'playing-time', 'yearly-wage-rise-clause',
         'min-fee-release-clause', 'transfer-value')),
    'FirstTeamTableDevelopment': (
        _SQUAD + ('age', 'position', 'personality', 'ability-progress-small', 'scout-opinion-current-ability',
                  'scout-opinion-potential-ability', 'training-rating'),
        ('assistant-opinion-best-role', 'training-load-small', 'recent-training-changes', 'training-additional-focus')),
    'FirstTeamTablePlayingTime': (
        _SQUAD + ('age', 'position', 'playing-time', 'actual-playing-time', 'playing-time-happiness',
                  'stats-overall-appearances'),
        ('promises-count', 'stats-minutes', 'stats-starting-appearances', 'form', 'average-rating',
         'future-playing-time')),
    'FirstTeamTableDynamics': (
        _SQUAD + ('personality', 'morale', 'hierarchy', 'social-group', 'hierarchy-overall-happiness'),
        ('media-handling', 'age', 'nation-small', 'promises-count', 'playing-time-happiness')),
    'FirstTeamTableTransfer': (
        _SQUAD + ('age', 'position', 'transfer-status', 'loan-status', 'asking-price', 'transfer-value'),
        ('contract-transfer-options', 'agent', 'contract-expiry-date', 'wage')),
    # ---- Player Search results (about 1,350 wide at 16:9; FM ranks none of these views)
    'SearchResultsTableOverview': (
        ('inf-recruitment', 'portrait-name', 'club-player-search', 'scouted-best-position-and-role', 'age',
         'current-ability-stars', 'potential-ability-stars', 'transfer-value', 'recommendation-short-text'),
        ('nation-small-player-search', 'personality', 'stats-overall-appearances', 'stats-overall-assists', 'goals',
         'average-rating', 'contract-expiry-date', 'context-contract-weekly-wage', 'tactical-effectiveness-gauge',
         'knowledge')),
    'SearchResultsTableGeneralInfo': (
        ('recommendation-grade-only', 'inf-recruitment', 'portrait-name', 'age', 'scouted-best-position',
         'club-player-search', 'nation-small-player-search', 'current-ability-stars', 'potential-ability-stars',
         'personality'),
        ('contract-expiry-date', 'context-contract-weekly-wage', 'transfer-value', 'world-reputation', 'height',
         'preferred-foot')),
    'SearchResultsTableScoutPosition': (
        ('inf-recruitment', 'portrait-name', 'age', 'position', 'scouted-best-position', 'scouted-best-role-ip',
         'scouted-best-role-oop', 'current-ability-stars', 'potential-ability-stars', 'tactical-effectiveness-gauge'),
        ('scouted-strongest-area-of-game', 'scouted-weakest-area-of-game', 'recommendation-short-text')),
    'SearchResultsTableContract': (
        ('inf-recruitment', 'portrait-name', 'age', 'club-player-search', 'contract-status',
         'context-contract-weekly-wage', 'contract-expiry-date', 'transfer-value'),
        ('recommendation-short-text', 'playing-time', 'min-fee-release-clause')),
    'SearchResultsTableTransfer': (
        ('inf-recruitment', 'portrait-name', 'age', 'scouted-best-position', 'club-player-search', 'transfer-status',
         'asking-price', 'transfer-value'),
        ('recommendation-short-text', 'context-contract-weekly-wage', 'contract-expiry-date', 'agent')),
    'SearchResultsTableSelectionInfo': (
        ('inf-recruitment', 'portrait-name', 'age', 'position', 'club-player-search', 'morale', 'condition-icon',
         'match-sharpness', 'last-five-matches-rating', 'average-rating'),
        ('recommendation-short-text', 'stats-overall-assists', 'goals', 'stats-overall-appearances')),
    'SearchResultsTableScoutTransfer': (
        ('inf-recruitment', 'portrait-name', 'age', 'scouted-best-position', 'club-player-search',
         'club-icon-only-small', 'transfer-value', 'scouted-min-wage', 'scouted-max-wage',
         'scout-opinion-current-ability', 'scout-opinion-potential-ability', 'recommendation-short-text',
         'recommendation-grade-only'),
        ('tactical-effectiveness-gauge', 'contract-expiry-date', 'days-since-last-scouted', 'scouting-costs')),
    # ---- Tactics, team selection (about 980 wide at 16:9, about 620 with both pitches): FM's own core and order
    'TacticTeamSelectionTableViewOverviewSelectionInfo': (
        ('overview-position', 'ip-role', 'oop-role', 'name', 'condition', 'average-rating'),
        _TACTIC_DROP + ('inf-team', 'player-instructions', 'tactic-ability')),
    'TacticTeamSelectionTableViewPossessionSelectionInfo': (
        ('picked-position', 'picked-role', 'name', 'inf-team', 'condition', 'average-rating'),
        _TACTIC_DROP + ('player-instructions', 'role-ability')),
    'TacticTeamSelectionTableViewBothSelectionInfo': (
        ('ip-position', 'oop-position', 'name', 'average-rating'),
        ('match-load', 'overall-injury-risk', 'fatigue-icon', 'stats-overall-appearances', 'stats-last-match-rating',
         'form-with-value', 'tactical-effectiveness-gauge', 'morale-icon-only', 'sharpness', 'condition', 'inf-team',
         'tactic-ability')),
    'TacticTeamSelectionTableViewOverviewFitness': (
        ('overview-position', 'ip-role', 'oop-role', 'name', 'condition', 'sharpness'),
        ('stats-games-misssed-in-a-row', 'injury-time-missed', 'recurring-injury', 'injury-susceptibility-small',
         'training-load-small', 'fatigue-icon', 'positions', 'overall-injury-risk', 'match-load', 'inf-team')),
    # ---- Recruitment focus, Squad Planner, Loans, Training (577 units narrower at 16:9)
    'RecruitmentFocusPlayerPoolTableOverview': (
        ('inf', 'name', 'nation-small', 'nation-flag-small', 'age', 'club-icon-only-small', 'club-and-division',
         'scouted-best-position-and-role', 'scout-opinion-current-ability', 'scout-opinion-potential-ability',
         'transfer-value', 'recommendation-short-text', 'recommendation-grade-only'),
        ('contract-expiry-date', 'wage', 'tactical-effectiveness-gauge')),
    'RecruitmentSquadPlannerTable': (
        ('drag-column-icon-position', 'inf-squad-planner', 'name-playingtime', 'age',
         'scouted-best-position-and-short-role-and-widget', 'ip-star-range-for-squad-planner-season',
         'potential-ability-stars', 'remove-column'),
        ('wage', 'transfer-value', 'contract-expiry-date', 'tactical-effectiveness-gauge-for-position-and-tactic')),
    'PlayerLoansCompactTable': (
        ('inf-team', 'portrait-name', 'position', 'age', 'club', 'ability-progress', 'loan-apps',
         'loan-average-rating'),
        ('wage', 'transfer-value', 'match-sharpness', 'club-division', 'loan-contract-expirydate', 'loan-assists',
         'loan-goals', 'form', 'loan-happiness')),
    'IndividualTrainingDetailedViewTable': (
        ('portrait-name-job', 'portrait-name-position', 'position', 'training-rating'),
        ('age', 'match-sharpness', 'condition-icon', 'training-happiness', 'training-workload')),
    # ---- Club > Staff lists (about 725 units wide at 16:9; widths from table_fixes): the person, the job and the figures
    #      the view is named for stay; the team ("Senior Squad" for nearly everyone) goes first. FM ranks none of these.
    'NonPlayerStaffListTableCoachingAttributes': (
        ('portrait-name', 'clubjob', 'attackingcoachingattribute', 'defendingcoachingattribute',
         'goalkeepingcoachingattribute', 'fitnesscoachingattribute', 'possessioncoachingattribute',
         'setpiecescoachingattribute', 'tacticalcoachingattribute', 'technicalcoachingattribute',
         'workingwithyoungstersattribute'),
        ('team',)),
    'NonPlayerStaffListTableMedicalAttributes': (
        ('portrait-name', 'clubjob', 'physiotherapyattribute', 'sportsscienceattribute', 'adaptabilityattribute',
         'motivatingattribute'),
        ('team',)),
    'NonPlayerStaffListTableMentalAttributes': (
        ('portrait-name', 'clubjob', 'adaptabilityattribute', 'authorityattribute', 'determinationattribute',
         'motivatingattribute', 'peoplemanagementattribute', 'tacticalknowledgeattribute', 'negotiatingattribute'),
        ('team',)),
    'NonPlayerStaffListTableScoutingAttributes': (
        ('portrait-name', 'clubjob', 'analysingdataattribute', 'judgingplayerabilityattribute',
         'judgingplayerpotentialattribute', 'judgingstaffabilityattribute'),
        ('team',)),
    'NonPlayerStaffListTableContract': (
        ('portrait-name', 'clubjob', 'context-contract-type', 'context-contract-wage-no-border',
         'context-contract-expiry-date-small'),
        ('team', 'nationality', 'fpt', 'age')),
}


def priorities(core, drop):
    """{column: m_priority}: the core 0; the drop order's first (least useful) len(drop), its last 1"""
    p = {c: 0 for c in core}
    for i, c in enumerate(drop):
        p[c] = len(drop) - i
    return p


BOTH_ASPECTS = tuple(v for v in RANKS if v.startswith('FirstTeamTable'))   # the squad screen's views


def rank_columns(ctx):
    """Each view in RANKS gets its columns ranked at 16:9, and the squad views (BOTH_ASPECTS) at 21:9 too (order, widths
    and everything else as built). A view whose columns aren't exactly its core and drop order (a column added, renamed
    or twice) is left as it is."""
    names = list(RANKS) if ctx.aspect == '16:9' else list(BOTH_ASPECTS)
    done = 0
    for v in names:
        core, drop = RANKS[v]
        o = ctx.objs.get(v)
        if not o:
            print('SKIP: view not found', v); continue
        tt = o.read_typetree()
        cols = tt['m_tableView']['m_tableConfig']
        ids = [c['m_columnID'] for c in cols]
        if len(ids) != len(set(ids)) or set(ids) != set(core) | set(drop):
            print(f'SKIP: {v!r} is not the column set its ranks were written for: {ids}'); continue
        pr = priorities(core, drop)
        for c in cols:
            c['m_columnMetadata']['m_priority'] = pr[c['m_columnID']]
        o.save_typetree(tt)
        done += 1
    return f'{done} views' if done else None


# ---- 16:9 only: column widths where FM's share at 16:9 cut a name beside columns wider than what they hold (16:9 check 2,
# Portal > Overview at 1,680 units: the league table's row is 329 units wide, the fixture list's 364.9). Neither table has
# a selection column, every column is ranked 0 or dropped at 16:9 either way, and the name column is the only one with a
# grow weight above 0, so it takes the spare (fmtable; tests/test_aspect169.py). {view: {column: (width, minimum)}}
# A view can list one column id twice for different Information Display sizes (breakpoint masks): only the entries FM
# builds at Large (the owner's setting, flag 4) are changed.
WIDTHS_NAME = ("16:9: the Portal's league table and fixture list give their names the room the figures don't use; the "
               "Medical Centre's injuries show when each player is back")
WIDTHS_169 = {
    # "Roda JC Kerkrade" needs 128.6 beside its badge's 20.1 and had 147.9 (dump c2plt): Pld, GD and Pts hold one to
    # three characters and give up 4 or 5 units each, so the name column has 158
    'PortalLeagueTableTableViewSettings': {'games-played': (36.0, 32.0), 'goal-difference': (40.0, 36.0),
                                           'points': (40.0, 36.0)},
    # club names cut at 90 units ("FC Groning...", "Bayern Mü..."; dump c2pfx) while Venue held "H" in 50 and Result
    # "2 - 0" in 68: each column as wide as its contents and header need (the check's screenshot: result 49,
    # competition 58 with "UCL", 69 with "KNVB"), the club column the rest: 130, names up to about 110 whole. The date
    # cell (ShortestDateNoBorderCell) is its text after a 4-unit margin: 66 cut "23/10/33" (66.4) in check 3, and the
    # widest ("09/09/40") needs 71.6. Venue's "H" needs 26 (8-unit margins), so it gives 4 and Result 2 to the date.
    'PortalFixtureScheduleTableViewSettings': {'date': (72.0, 72.0), 'club': (100.0, 85.0), 'venue': (38.0, 38.0),
                                               'result': (54.0, 54.0), 'comp': (70.0, 66.0)},
    # Medical Centre > Current Injuries (16:9 checks 1-2, S12, dump c2med): the table is 934.5 units with FM's selection
    # column, and FM's own widths (all grow -1, so scaled to the room: x 0.71) left Returning 106.5, cutting its
    # "11 days - 4 weeks" (102.6 at 12 px in a pill: 120 needed) while Player had 272 for names that start 78.7 in
    # (portrait) and need up to 159 ("Aleksandar Spasojevic" at 14 px). Player gives 27 to Returning and Target Match;
    # Injury Details, Severity and Treatment keep what they had. The widths sum to the room, so FM keeps them.
    'SquadCurrentInjuriesLargeTable': {'portrait-name-playingtime': (245.0, 245.0), 'injury-detailed': (199.0, 199.0),
                                       'injury-severity': (99.0, 99.0), 'Injury-treatment': (85.0, 85.0),
                                       'injury-target-return-fixture': (138.0, 138.0),
                                       'injury-duration': (124.0, 124.0)},
    # Player overview > Season Stats (0.47.0 in FM, 27 Dec 2026): "Champions ..." and "Premier Lea..." had 130 with the flag beside
    # eleven columns. With this least width FM leaves the last ranked columns out: shots on target, then penalties
    'PlayerSeasonStatsTileLargeOutfieldTableViewSettings': {'competition': (185.0, 185.0)},
    'PlayerSeasonStatsTileLargeGoalkeeperTableViewSettings': {'competition': (185.0, 185.0)},
    # Staff > Coaching Team, Recruitment Team, Medical Team, the Coaching view (0.48.2): "Pascal De Maessc..." and "Head of Youth Developm..." beside nine
    # figures of two digits. FM makes all of them the same part of these widths, about 0.95
    'NonPlayerStaffListTableCoachingAttributes': {'portrait-name': (240.0, 120.0), 'clubjob': (195.0, 100.0), **{c + 'attribute': (35.0, 33.0) for c in (
        'attackingcoaching', 'defendingcoaching', 'goalkeepingcoaching', 'fitnesscoaching', 'possessioncoaching', 'setpiecescoaching', 'tacticalcoaching',
        'technicalcoaching', 'workingwithyoungsters')}},
    # Tactics: "Effectivene..." at 71 (the same run); the cells' gauge is as wide as before
    # and the names: "Bruno Guimar..." at 196 beside shirt, hover icon and menu (0.47.2; the whole name needs about 208). The narrow columns hold a
    # sign or a number and give it their edges. The widths add up to 7 units less than the table has, and no column takes the rest (FIXED_169)
    'TacticTeamSelectionTableViewOverviewSelectionInfo': {
        'tactical-effectiveness-gauge': (84.0, 84.0), 'name': (214.0, 214.0), 'condition': (40.0, 40.0), 'sharpness': (40.0, 40.0), 'morale-icon-only': (40.0, 40.0),
        'tactic-ability': (80.0, 80.0), 'form-with-value': (100.0, 100.0), 'average-rating': (56.0, 56.0), 'overall-goals': (42.0, 42.0)},
    'TacticTeamSelectionTableViewPossessionSelectionInfo': {
        'tactical-effectiveness-gauge': (84.0, 84.0), 'name': (228.0, 228.0), 'condition': (40.0, 40.0), 'sharpness': (40.0, 40.0), 'morale-icon-only': (40.0, 40.0),
        'role-ability': (80.0, 80.0), 'form-with-value': (100.0, 100.0), 'average-rating': (56.0, 56.0)},
}
# Views whose name column doesn't grow at 16:9. FM hands it the room to the last whole unit, the table is then a fraction of a unit wider than what shows it, and
# the bar for scrolling sideways comes (0.47.1, 0.47.2; at 0.47.0, a unit narrower, it was not there)
FIXED_169 = ('TacticTeamSelectionTableViewOverviewSelectionInfo', 'TacticTeamSelectionTableViewPossessionSelectionInfo')


def widths_169(ctx):
    """At 16:9, each view in WIDTHS_169 gets the listed columns' width and minimum (everything else as built), on the
    entries FM builds at the Large breakpoint. A view missing one of its listed columns at Large is left as it is."""
    if ctx.aspect != '16:9':
        from engine import Unused
        return Unused('16:9 only (21:9 has the room)')
    from fmtable import applies
    done = 0
    for v, widths in WIDTHS_169.items():
        o = ctx.objs.get(v)
        if not o:
            print('SKIP: view not found', v); continue
        tt = o.read_typetree()
        cols = {}
        for c in tt['m_tableView']['m_tableConfig']:
            if applies(c['m_columnMetadata'].get('m_applicableBreakpoints', -1)):
                cols.setdefault(c['m_columnID'], []).append(c)
        if not set(widths) <= set(cols):
            print(f'SKIP: {v!r} has no {sorted(set(widths) - set(cols))}'); continue
        for cid, (w, mn) in widths.items():
            for c in cols[cid]:
                m = c['m_columnMetadata']
                m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(mn)
                if v in FIXED_169: m['m_growWeight'] = 0.0
        o.save_typetree(tt)
        done += 1
    return f'{done} views' if done else None
