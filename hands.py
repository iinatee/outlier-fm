"""No hand over words that can't be clicked. The owner, 22 Dec 2026, on the player pop-up: "unclickable headers shouldn't show the mouse
hover if you can't click them though".

FM's hand cursor over a text comes from the class sitext-hover-cursor, which its templates put on thousands of texts whether or not
anything happens on a click. The class sets nothing but the cursor. A text inside a button has the hand from FM's own rule for
those (.sibutton .sitext), and a link in a text gets it while the mouse is on it (.embeddablehover), so neither needs the class: taken
off here, only the words that do nothing change.

Where: every text on the pop-up's panels that open nothing, and the headings of FM's panels elsewhere. A heading is listed only
if in FM's 27.2.1 files nothing above it can be pressed, in its own template and in every one that uses it, up to the page's grid.
Not here: names and figures (a name can be a link), table headings (they sort), and FM's tiles that open nothing (Top Fixtures and
some fifty more): those are one button from edge to edge, so the hand is on all of it. Imported last by patches.py, after the
patches that lay the pop-up out."""
from engine import GAMEWORLD, GLOBAL, patch
from negotiation import _kind, _parent, _texts

HAND = 'sitext-hover-cursor'
PRESSED = {'SIButton', 'Button', 'ButtonGroup', 'SIDropdown', 'SICheckBox', 'SIRadioButton', 'SIRadioGroup', 'NavigatableVisualElement',
           'PluginContextMenuBindings', 'EventTrigger', 'FMDraggableObject'}

# the pop-up: every text of these. The two contents are shared with FM's own tiles, whose button gives their texts the hand.
POPUP = ['CoachScoutReportTooltipBlock', 'PlayerAttributesTooltipBlock', 'PlayerPositionalAbilityTooltipBlock', 'PlayerPositionalAbilityTile_4x2_Content',
         'PlayerRoleCurrentAbilityRow', 'PlayerHappinessTooltipBlock', 'PlayerHappinessTile_2x2_Content', 'PlayerTraitsTooltipBlock']
POPUP_GLOBAL = ['report-player-banner-tooltip']

# FM's panels: heading (the words in its template) by template
_NEWS, _TABLE = ('Trending News', 'Other News'), ('Club', 'Player', 'Name', 'Reason')
HEADINGS = {
    **{f'News{k}Block_{s}': _NEWS for k in ('Continent', 'Nation') for s in ('Small', 'Mid', 'Large')},
    **{f'NewsNationalTeamBlock_{s}': ('Other News',) for s in ('Small', 'Mid', 'Large')},
    **{f'NewsForYouBlock_{s}': ('For You',) for s in ('Small', 'Mid', 'Large')},
    **{f'NewsAroundTheWorldBlock_{s}': ('Around The World',) for s in ('Small', 'Mid', 'Large')},
    **{f'NewsTransfersHubBlock_{s}': ('Transfer News',) for s in ('Small', 'Large')},
    **{f'NewsClubBlock_{s}': ('Trending News', 'More Stories') for s in ('Small', 'Mid')},
    'NewsClubBlock_Large': ('Trending News', 'More Stories', 'Comp League Table'),
    'NewsCompetitionBlock_Large': ('Comp League Stages', 'Past Winners'),
    'NonPlayerReportPersonalBlock': _TABLE, 'PersonPersonalBlock': _TABLE,
    'FinancesProjectionsBalanceBlock_4x4': ('Balance',), 'FinancesProjectionsExpenditureBlock_4x4': ('Expenditure',),
    'FinancesProjectionsProfitLossBlock_4x4': ('Profit/(Loss)',), 'FinancesProjectionsTransferBudgetBlock_4x4': ('Transfer Budget',),
    'LoansPlayersBlock': ('5 Players',), 'LoansPlayersMessageTableBlock': ('5 Players',), 'LoansSuggestionsBlock': ('Loan Suggestion ',),
    'CompetitionBlockPlayerStatsBlock_1column': ('Top Performers',), 'CompetitionBlockPlayerStatsBlock_2column': ('Player Stats',),
    'LatestScoresCardBodyLiveTable': ('Stages',), 'NationProfileBlockContent_8x4': ('Main stadium',), 'ClubHistoryBestXICardBody': ('All Time',),
}
HEADINGS_GLOBAL = {
    'ContractBreakdownKeyInformationBlock': ('Key Information', 'Contractual Terms'),
    'ContractBreakdownKeyInformationNonPlayerBlock': ('Key Information', 'Club Information', 'Clauses, Bonuses & Fees'),
    'ContractBreakdownFinancialBreakdownBlock': ('Players with similar Playing Time',),
    'WageAndTransferBudgetImpactBlock': ('Wage Budget Impact', 'Transfer Budget Impact'),
    'RecruitmentAgreementsBlock': ('Actionable Objectives', 'Informational Objectives', '5-Year Plan', 'Transfer Budget', 'Wage Budget'),
    'MatchViewer_12x6': ('Pitch',), 'PassMapMatch_Block': ('[team] Pass Map',),
}


def _pressed(t, rid):
    """whether anything above the text, in its own template, can be pressed"""
    rid = _parent(t, rid)
    while (t.refs.get(rid) or {}).get('data'):          # the top's parent is Unity's empty record
        if _kind(t, rid) in PRESSED: return True
        rid = _parent(t, rid)
    return False


def _hand_off(ctx, name, words=None):
    """takes the hand off the template's texts, or off those with these words. Returns how many, None without the template"""
    t = ctx.tree(name)
    if t is None: return None
    n = 0
    for rid, d in _texts(t):
        classes = t.refs[rid]['data'].get('m_Classes') or []
        if HAND not in classes or words is not None and d.get('DebugDisplay') not in words or _pressed(t, rid): continue
        t.refs[rid]['data']['m_Classes'] = [c for c in classes if c != HAND]; n += 1
    if n: t.save()
    return n


def _run(ctx, popup, headings):
    done = {name: _hand_off(ctx, name) for name in popup}
    done.update({name: _hand_off(ctx, name, words) for name, words in headings.items()})
    n = sum(v or 0 for v in done.values()); none = [name for name, v in done.items() if not v]
    return n and f'{n} texts in {len(done) - len(none)} templates' + (f'; nothing to take off in {", ".join(none)}' if none else '')


@patch(GAMEWORLD, 'No hand cursor over headings that can\'t be clicked')
def gameworld_hands(ctx):
    """The pop-up's Coach Report, Attributes, Positional Ability and Happiness, and the headings of FM's panels in this bundle."""
    return _run(ctx, POPUP, HEADINGS)


@patch(GLOBAL, 'No hand cursor over headings that can\'t be clicked (shared templates)')
def global_hands(ctx):
    """The pop-up's banner, and the headings of the contract, budget and match panels."""
    return _run(ctx, POPUP_GLOBAL, HEADINGS_GLOBAL)
