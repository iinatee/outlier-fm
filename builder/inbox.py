"""The messages FM sends, tidied by what is the same in all of them (the owner, 2 Jan 2027, of a training report: "Can these messages be tidied ...
working on as many as possible through the code without actually seeing them; there's too many variations for me to reasonably check", and 21 more
pictures of poor ones). FM builds each of its 79 kinds from a grid of blocks of its own, each with headings, edges and heights of its own.

One left edge for the text and what is under it, lines of text no longer than can be read, one kind of heading, boxes as high as what is in them, no
line over "Related Information", a thin line over the bottom bar. Nothing here takes away or renames one of FM's elements that the plugin looks
for, and no value is asked for that FM's page didn't ask for. Imported by patches.py; every patch stands alone and is left out, with a SKIP, where FM's
template isn't the one it was written for. The whole of it is left out with OUTLIER_INBOX=0 when building."""
import os

from engine import GAMEWORLD, GLOBAL, TABLE_VIEWS, TILE_LAYOUTS, Unused, patch as _patch, string_list_arg
from loans import narrower
from negotiation import _kind, _parent, _texts
from overview import WHOLE, Build
from pitch import Inline, PROPS
from popup import HEADING, Unexpected, _cut, _data, _dress, _instances, _only, _open, _set, _shown

ON = os.environ.get('OUTLIER_INBOX', '1') != '0'
ROOM = dict(flex_shrink=1, min_width=0.0)        # gives way beside something that doesn't
RULE = 'layout-divider-solid-horizontal'
ROUND = {f'border_{a}_{s}_radius': 8.0 for a in ('top', 'bottom') for s in ('left', 'right')}


def patch(bundle, name): return _patch(bundle, 'Messages, ' + name) if ON else (lambda fn: fn)


# ---------------------------------------------------------------- what every message shares
@patch(GAMEWORLD, 'the page: one frame, a flat header, the text and all under it at one left edge')
def page(ctx):
    """The drawing overhaul-v2 (2 Jan 2027, "Build as drawn"): a header 76 high with the subject over the sender, no club's picture behind it, the club's
    colour as a line under it; text of 18, no wider than can be read, 28 from the left, and FM's grid under it at the same edge. Colours: messages.uss.
    FM puts its text 25 from the panel's edge and the grid, where nothing is taken off, at 12 (measured in the owner's pictures). The room measured in 0.60.1 (census) is 1518
    and the grid is 18 columns = 1461 wide: 16 and 32 leave 1470, and 1134 beside the plugin's column of 336, where 14 columns need 1133. At 16:9 the
    grid's columns haven't been measured: its room stays as it is"""
    t = _open(ctx, 'PortalMessageView'); ink = Inline(ctx, t)
    head = _only(t.named('SenderArea'), 'header'); ink.put(head, min_height=76.0, padding_top=0.0, padding_bottom=0.0, padding_left=28.0, padding_right=24.0, border_bottom_width=0.0)
    t.refs[head]['data']['m_Classes'].remove('entity-background-header'); t.add_class(head, 'olr-msg-head')
    for n in ('Club', 'Nation', 'GradientsAdditional'):
        for r in [r for r in t.children(head) if r in t.named(n)]: ink.put(r, display='none')
    title, sender = _only(t.named('MessageTitle'), 'subject'), _only(t.named('SenderName'), 'sender'); words = _parent(t, title)
    if words != _parent(t, sender): raise Unexpected('subject and sender apart')
    kids = t.refs[words]['data']['m_Children']; kids.remove({'rid': sender}); kids.insert(kids.index({'rid': title}) + 1, {'rid': sender})
    row = _parent(t, words); ink.put(row, padding_bottom=0.0, align_items='center'); ink.put(words, **ROOM); ink.put(title, margin_bottom=2.0)
    t.add_class(title, 'olr-msg-title'); t.add_class(sender, 'olr-msg-from')
    # the plugin's Archive button stands at the left of the time (ArchivePage.cs): a long subject ends before it
    time = _only(t.with_class('messages-header-time-stamp'), 'time'); ink.put(time, flex_shrink=0, margin_left=208.0, background_color=(0.0, 0.0, 0.0, 0.0)); t.add_class(time, 'olr-msg-from')
    text = _only(t.named('MessageBodyText'), 'text'); ink.put(text, max_width=860.0, margin_left=16.0, margin_top=20.0, margin_bottom=24.0); t.add_class(text, 'olr-msg-text')
    if ctx.aspect == '21:9': ink.put(_only(t.named('MessagesDynamicRemapper'), 'grid'), margin_left=16.0, margin_right=32.0)
    for r in t.with_class('opacity-075'): t.refs[r]['data']['m_Classes'].remove('opacity-075')
    ink.save(); t.save(); return 'one frame'


@patch(GAMEWORLD, 'the foot: 72 high, what is asked at the left, the buttons at the right')
def bar(ctx):
    """FM has four units of blue or red across the page, and a heading larger than the message's own"""
    t = _open(ctx, 'PortalMessagesToolActionBar'); ink = Inline(ctx, t); foot = _only(t.named('ActionBar'), 'bar')
    ink.put(foot, border_top_width=1.0, min_height=72.0, padding_left=28.0, padding_right=24.0, padding_top=8.0, padding_bottom=8.0); t.add_class(foot, 'olr-msg-foot')
    head = _only((r for r in t.refs if 'action-header' in ((t.refs[r].get('data') or {}).get('m_Classes') or [])), 'heading')
    _dress(t, head, ['margin-right-global-gap-small', 'action-header', HEADING[1], 'flex-no-shrink-class']); _set(t, head, TextCase=1)      # its colour says what FM wants: action-header's
    ink.save(); t.save()
    for n in ('MessagesActionButton', 'NewsStoryBlockRelatedLinkButton'):
        b = _open(ctx, n); k = Inline(ctx, b); mine = [r for r in b.refs if _kind(b, r) in ('SIButton', 'SIDropdown')]
        if not mine: raise Unexpected(f'no button in {n}')
        for r in mine: k.put(r, height=40.0, max_height=40.0, padding_left=18.0, padding_right=18.0); b.add_class(r, 'olr-msg-button')
        k.save(); b.save()
    return '72 high'


# FM's blocks that have their edge written into them, where messages.uss can't take it away: (template, element)
BOXES = (('AwardNewsStoryBlock', 'Border'), ('SquadFirstTeamHomeGrownStatusBlock', 'Content'),
         ('SeasonPreview_TeamOverviewNewsBlock', 'Border'), ('VacantJobsBlock', 'job-advert-container'))
BOXES_SHARED = (('ContractAddOnActivatedNewsTableBlock', 'TableBlock'), ('CustomPortalMinimumFeeReleaseClauseRoundupTableBlock', 'FrameCustomPortalMinimumFeeReleaseClauseRoundupTableBlock'),)
LINE = (227 / 255, 232 / 255, 238 / 255, 0.10)        # --olr-line


def _boxes(ctx, names):
    for template, name in names:
        t = _open(ctx, template); ink = Inline(ctx, t)
        mine = t.named(name); edge = lambda r: any(p['m_Id'] == PROPS['border-left-color'] for p in ink.st['m_Rules'][t.refs[r]['data'].get('m_RuleIndex', -1)]['m_Properties'])
        box = _only(mine if len(mine) == 1 else filter(edge, mine), f"{template}'s box")
        ink.put(box, border_left_width=0.0, border_right_width=0.0, border_bottom_width=0.0, border_top_width=1.0, border_top_color=LINE,
                **{k: 0.0 for k in ROUND}); ink.save(); t.save()
    return f'{len(names)} blocks'


@patch(GAMEWORLD, 'no boxes: blocks with an edge of their own')
def boxes(ctx): return _boxes(ctx, BOXES)
@patch(GLOBAL, 'no boxes: shared blocks with an edge of their own')
def boxes_shared(ctx): return _boxes(ctx, BOXES_SHARED)


# what the plugin's column at the right says too: gone while the column is there (messages.uss), and how the plugin knows a message about a match
MATCH_HEADER, PLAYER_HEADER = ('CustomPortalPostMatchFindingsBlock_MatchResultHeader', 'olr-msg-match'), ('PortalPlayerHeader', 'olr-msg-who')
MATCHES = ('CustomPortalPostMatchFindingsBlock', 'CustomPortalPreMatchAnalysisBlock', 'CustomPortalUpcomingMatchExpectationsBlock')
PLAYERS = ('CustomPortalPlayerTransferOfferInfoBlock', 'CustomPortalPlayerTransferContractOfferInfoBlock', 'CustomPortalPlayerInterestExpectationsInfoBlock', 'CustomPortalPlayerInterestTransferExpectationsInfoBlock')


def _told(ctx, blocks, header):
    of, name = header
    for n in blocks: t = _open(ctx, n); t.add_class(_only(_instances(t, of), n), name); t.save()
    return f'{len(blocks)} blocks'


@patch(GAMEWORLD, 'who it is about: the header the column at the right takes over, of a match')
def about_match(ctx): return _told(ctx, MATCHES, MATCH_HEADER)
@patch(GLOBAL, 'who it is about: the header the column at the right takes over, of a player')
def about_player(ctx): return _told(ctx, PLAYERS, PLAYER_HEADER)


@patch(GAMEWORLD, "key findings: what the plugin's graphs are read from, out of sight")
def findings_read(ctx):
    """MatchNowPast.cs reads a finished match off FM's own elements, as in its report (matchdata.past): FM calls the match `fixture` here too"""
    from matchdata import Page, _gap, _read; t = 'CustomPortalPostMatchFindingsBlock'; p = Page(ctx, t, start=1795100000); s = 'xGStoryTile_4x4'
    at = _parent(p.t, _only(p.t.named('DataPointsList'), 'list')); read = _read(p, p.box(at, 'OlrPast', position='absolute', left=0.0, top=0.0, width=1.0, height=1.0, overflow='hidden'), 'fixture', False)
    names = p.under(read, 'OlrNowXgAsk', xgStoryReference='fixture.AnalysisData.XgStoryVisual', team='fixture.HomeTeam', TeamRequestingReport='fixture.HomeTeam'); p.put(names, position='absolute', left=0.0, top=560.0, width=525.0, height=160.0, **_gap())
    p.bare(names, s, p.find(s, 'FMXGMatchStoryChart'), 'OlrNowXg', ['graph_datavis_accent_background'], flex_grow=1); p.save(); return 'four elements to be read'


@patch(GAMEWORLD, '"Related Information": a heading close to its cards, no line')
def related(ctx):
    t = _open(ctx, 'MessagesRelatedItemsTitleBlock'); ink = Inline(ctx, t); words = _only(_shown(t, 'Related Information'), 'heading')
    _cut(t, _only(_instances(t, RULE), 'line')); row = _parent(t, words); whole = _parent(t, _parent(t, row))
    _heading(t, words); ink.put(words, margin_top=0.0, margin_bottom=0.0); ink.put(row, margin_top=0.0)
    ink.put(whole, justify_content='flex-end', margin_top=0.0, margin_bottom=-6.0)
    ink.save(); t.save(); return 'at the bottom of its row'


# ---------------------------------------------------------------- headings
KEEP = ('margin-', 'flex-', 'align-', 'content-', 'sitext-hover-cursor', 'width-')
TONES = ('tifo-text-communication-feedback-positive', 'tifo-text-communication-feedback-negative', 'tifo-text-communication-status-positive',
         'tifo-text-communication-status-negative', 'positive-string-colour', 'negative-string-colour')
BOARD = ('Overall Feedback', 'Breakdown')
HEADINGS = {                                    # the headings FM writes in these blocks, in four fonts and five sizes between them; not names, figures or labels
    'AgentFeedbackCardBody': ('Agent Feedback',), 'AgentReportOpinionsBlock': ('Positive Opinion', 'Negative Opinion'), 'SocialReactionsBlock': ('Top Reactions',),
    'BackroomStaffGroupChatAlertBlock': ('Players in Disagreement (0)', 'Players in Agreement (0)'), 'BackroomStaffGroupChatIssueBlock': ('Issue',),
    **{f'CoachReportBlock_{n}': ('Pros (-)', 'Cons (-)', 'Squad Comparison - -(-)', 'Recommendation') for n in ('12x7', '16x7', '8x10')},
    'CoachReportBlock_20x9': ('[Squad Comparison - (Pos)]', '[Pros (-)]', '[Cons (-)]', '[Recommendation]'),
    'CollectiveWinBonusBlock_8x6': ('Set the squads collective win bonuses',), 'CommercialSummaryBlock_8x6': ('New Sponsorship Deals', 'Annual Revenue Totals'),
    'CodeOfConductBlock': ('Code of Conduct', 'Recent Offenders'), 'ContractExpiresNewsBlock': ('1 Player (6 months)',), 'CustomPortalLoanNotableEvents': ('Players on Loan',),
    'CustomPortalMinimumFeeReleaseClauseRoundupTableBlock': ('Domestic Club Minimum Fee',), 'CustomPortalNegotiatePayoffBlock': ('Compensation',),
    'CustomPortalPerformanceAnalystBlock': ('Summary', 'Key Findings'), 'PersonContractBlockNew': ('Parent Club', 'Loan Club'), 'AgentFeedbackBlock': ('Agent Feedback (Contract Demands)',),
    'PlayerInfoInterestExpectations': ('Player Interest', 'Other Transfer Interest (5 Clubs)', 'Expectations'),
    'PlayerInfoContractOffer': ('Offered Contract', 'Initial Agreed Playing Time', 'Clauses', 'Bonuses'), 'PlayerInfoOfferMade': ('Offer made',), 'PlayerAdditionalDetails': ('Offer Details',),
    'CustomPortalPostMatchFindingsBlock': ('Key Findings',), 'CustomPortalPreMatchAnalysisBlock': ('Key Findings',), 'CustomPortalScoutingFocusSuggestionBlock': ('Suggestion',),
    'CustomPortalTransferBlockedDueToStaffLimitsTableBlock': ('Replace existing staff member?',), 'CustomPortalTransferCompletedCardBody': ('Assistant Report', 'Board Reaction', "Supporters' Reaction"),
    'CustomPortalUpcomingMatchExpectationsBlock': ('Voice of the Board', 'Voice of the Supporters', 'Board Expectations', 'Supporter Expectations'),
    'FeedbackPerformanceClubBoardBlock': BOARD, 'FeedbackPerformanceClubSupportersBlock': BOARD, 'FeedbackPerformanceNationBoardBlock': BOARD, 'FeedbackPerformanceHighlightsCriticismsBlock': ('Notable Highlights & Criticisms',),
    'JobAdvertResponseBlock': ('Applicants',), 'LoanReportBlock': ('Loan Options', 'Loan Clauses', 'Loan Report', 'Form', 'Loan Contract'), 'MLSCombinePerformanceResultsBlock': ('Speed Test', 'Agility Test', 'Jumping Test'),
    'MatchFocusBlock': ('Match Preparation Sessions (3)',), 'OnThePitchSpiderGraphBlock': ('Summary',), 'PortalDomesticRoundupBlock': ('Domestic Match Reports (10)', 'Notable Performance'),
    'PortalResponsibilitiesRoundupBlock': ('Scouting Round-Up', 'Transfers & Contracts Round-Up', 'Training Round-Up', 'Media Round-Up'), 'ReserveTeamPlayerWarningNewsBlock': ('Next match in X days', 'Rules'),
    'ScoutedProsAndCons': ('Pros', 'Cons'), 'ScoutedTacticalEffectiveness': ('Tactical Effectiveness',),
    'ScoutingReportBlock_Large': ('Analyst Recommendation', 'Player Analysis', 'Pros', 'Cons', 'Current Ability', 'Potential Ability'), 'ScoutingReportBlock_Small': ('Analyst Recommendation', 'Player Analysis', 'Pros', 'Cons', 'Current Ability', 'Potential Ability'),
    'SeasonPreview_TeamOverviewNewsBlock': ('Transfers',), 'SquadFirstTeamHomeGrownStatusBlock': ('First Team',), 'SquadSelectionRulesBlock': ('Players change in registration status',), 'SquadSelectionWarningNewsBlock': ('First Team Squad',),
    'StaffMeetingTopicWidget': ('Topic title',), 'SuggestedLineupPitchBlock': ('IP', 'OOP'), 'TargetsPromisesBlock': ('Player Targets',), 'TeamReport_StrengthAndWeaknessesBlock': ('Strengths', 'Weaknesses'),
    'TeamReportMainBlock_Large': ('Players', 'Team Information', 'Manager Information'), 'UpcomingStatusChangesBlock': ('Upcoming Status Changes',), 'VacantJobsBlock': ('Recommended Available Jobs (0)',),
    'TrainingReviewBlock': ('Training Performances', 'Last 4 Weeks', 'Performance', 'Best Performers', 'Worst Performers', 'Training Week In Review', 'Sessions', 'Tactical Understanding', 'Tactical Effectiveness'),
    'WorkPermitBlock': ('Current Application', 'Future Recommendation', 'Active Work Permit'), 'WorkPermitStatusNewsBlock': ('[English Qualified Players]', '(N)')}


def _heading(t, rid):
    """the skin's heading (docs/identity.md): its place in the row stays, and green or red where FM says good or bad with it"""
    have = t.refs[rid]['data'].get('m_Classes') or []; tone = [c for c in have if c in TONES]
    _dress(t, rid, (tone or HEADING[:1]) + HEADING[1:] + [c for c in have if c.startswith(KEEP)]); _set(t, rid, TextCase=1)


SHARED = ('PlayerAdditionalDetails', 'BackroomStaffGroupChatIssueBlock', 'CustomPortalLoanNotableEvents', 'CustomPortalMinimumFeeReleaseClauseRoundupTableBlock', 'CustomPortalNegotiatePayoffBlock', 'PlayerInfoInterestExpectations',
          'PlayerInfoContractOffer', 'PlayerInfoOfferMade', 'CustomPortalScoutingFocusSuggestionBlock', 'CustomPortalTransferBlockedDueToStaffLimitsTableBlock', 'ScoutedProsAndCons', 'ScoutedTacticalEffectiveness')      # in FM's other bundle


def _headings(ctx, names):
    done, none = 0, []
    for name in names:
        words = HEADINGS[name]
        t = ctx.tree(name); hit = [(w, _shown(t, w)) for w in words] if t else []
        none += [f'{name}: {w}' for w, r in hit if not r] or ([] if t else [name])
        for _, rids in hit:
            for r in rids: _heading(t, r); done += 1
        if any(r for _, r in hit): t.save()
    if none: print('SKIP: no', '; '.join(none))
    return f'{done} headings in {len(names)} blocks' if done else None


@patch(GAMEWORLD, 'headings: one kind in every block')
def headings(ctx): return _headings(ctx, [n for n in HEADINGS if n not in SHARED])
@patch(GLOBAL, 'headings: one kind in the blocks other pages share')
def headings_shared(ctx): return _headings(ctx, SHARED)


# ---------------------------------------------------------------- heights
# a tile's least height in rows, where FM's leaves a hollow box under a few lines: the block takes what it needs from there (FM's own m_expandToContent,
# which 50 of its message tiles have already). Blocks with a pitch or a graph keep theirs: those are as large as the room they get.
LEAST = {'AgentReportTile': 3, 'Code Of Conduct': 5, 'CustomPortalPerformanceAnalystBlock': 4, 'CustomPortalScoutingCompetitionCalendarNews': 3, 'CustomPortalUpcomingMatchExpectationsBlock': 4,
         'Nation Players Released News Block': 4, 'ReserveTeamPlayerWarningNews': 4, 'Suggested International Squad Block': 4, 'CustomPortalNegotiatePayoff': 4, 'CollectiveWinBonusBlocks': 4, 'ScoutReportSingleMatch': 4,
         'CustomPortalPlayerInterestExpectations': 3, 'Training Review': 5, 'WorkPermitStatusNews': 3}
HERE = ('AgentReportOpinionsCard', 'CustomPortal', 'NationPlayersReleasedExternalNews', 'ReserveTeamPlayerWarningNewsCard', 'SuggestedInternationalSquadNewsCard', 'WorkPermitStatusNews',
        'CollectiveWinBonusCard', 'TrainingReview')
TITLE = 'RelatedInfoTitle'


@patch(TILE_LAYOUTS, 'boxes as high as what is in them')
def heights(ctx):
    low = titles = 0
    for name, o in ctx.objs.items():
        if 'GridComposition' not in name and 'CardComposition' not in name: continue
        if 'Phone' in name: continue
        tt = o.read_typetree(); gcs = tt.get('m_gridComponents') or []; hit = 0
        for g in gcs:
            if g['m_elementID'] == TITLE and g['m_expandToContent']: g['m_expandToContent'] = 0; titles += 1; hit = 1      # it stands at the bottom of its row
            h = LEAST.get(g['m_elementID'])
            if h and name.startswith(HERE) and (g['m_minSize']['y'] > h or not g['m_expandToContent']):
                g['m_minSize']['y'] = min(h, g['m_minSize']['y']); g['m_expandToContent'] = 1; g['m_maxSize']['y'] = max(g['m_maxSize']['y'], 100); g['m_maxSize']['x'] = max(g['m_maxSize']['x'], 1); low += 1; hit = 1
        if hit: o.save_typetree(tt)
    return f'{low} boxes, {titles} titles' if low else None


# ---------------------------------------------------------------- one kind at a time
@patch(GAMEWORLD, 'advice: name and age clear of each other, buttons of one width, the thumb in words')
def advice(ctx):
    """Coaching, development, staffing and recruitment advice. The cell with a player's name and "27 year-old winger" under it was held to 44 units: the
    lines touched and lost the feet of their letters. Buttons were as wide as their words, and the thumb beside each didn't say what it does (FM's own
    button for all of them, at the top, does: "Acknowledge All Advice")"""
    t = _open(ctx, 'PersonImageDescriptionCell'); ink = Inline(ctx, t)
    cell = _only((r for r in t.named('data_display-cell-combo_cell-default-type-player-icon-size-large-orientation-horizontal-combo-2-cell')), 'cell')
    ink.put(cell, height=None, min_height=56.0); frame = _only(t.named('frame'), 'words')
    for k in t.children(frame): ink.put(k, flex_shrink=0)
    face = _only(t.named('thumbnails-alt-person-picture'), 'face'); ink.put(face, width=56.0, height=56.0, min_width=56.0, min_height=56.0, max_width=56.0, max_height=56.0, margin_right=16.0)
    ink.put(t.children(frame)[1], margin_top=2.0); ink.save()
    c = _open(ctx, 'StaffMeetingActionCell'); b = Build(ctx, c); ik = Inline(ctx, c); wide = ctx.aspect == '21:9'
    for n in ('SuggestionActionButtonServerProcess', 'SuggestionActionButtonNewCard'):
        ik.put(_only(c.named(n), n), justify_content='center', **(dict(min_width=180.0) if wide else {}))
    thumb = _only(c.named('AcknowledgeSuggestionButton'), 'thumb'); c.add_class(thumb, 'olr-msg-quiet')
    if wide:
        ik.put(thumb, flex_shrink=0, width=132.0, justify_content='center')
        ink_word = b.words(thumb, 'Acknowledge', 'label-md', 'global-text-primary', 'sitext-hover-cursor', 'content-no-wrap'); ik.put(ink_word, flex_shrink=0)
    ik.save(); t.save(); c.save(); return 'name cell, buttons'


@patch(GAMEWORLD, 'advice: each topic under its heading, its rows a line apart')
def topics(ctx):
    """the columns' names (subject, reason, action) go: the rows say it themselves. Rows and lines: messages.uss"""
    t = _open(ctx, 'StaffMeetingTopicWidget'); ink = Inline(ctx, t); ink.put(_only(_shown(t, 'Topic title'), 'topic'), margin_top=20.0, margin_bottom=8.0)
    t.add_class(_only((r for r in t.refs if _kind(t, r) == 'StreamedTable'), 'rows'), 'olr-msg-rows')
    ink.save(); t.save(); return 'a line apart'


@patch(GAMEWORLD, 'key findings: the open buttons under each other')
def findings(ctx):
    """one of the buttons' fifteen places, for the match's momentum, grows whether it is used or not: in a message about a match every other button got
    half the row. It lies under the others now"""
    t = _open(ctx, 'KeyFindingsRow'); ink = Inline(ctx, t); spare = _only(t.named('MOMENTUM_RefVisible'), 'momentum'); home = _parent(t, spare)
    if home != _only(t.named('DataPointButtonRemapper'), 'places'): raise Unexpected('momentum elsewhere')
    kids = t.refs[home]['data']['m_Children']; kids.remove({'rid': spare}); kids.insert(0, {'rid': spare})
    ink.put(spare, position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0)
    ink.save(); t.save(); return 'momentum out of the way'


@patch(GAMEWORLD, "promises: a gap between a promise's box and its days")
def promises(ctx):
    t = _open(ctx, 'PlayerPromiseTextButtonCell'); ink = Inline(ctx, t); ink.put(_parent(t, _only((r for r in t.refs if _kind(t, r) == 'SIButton'), 'button')), padding_right=16.0)
    ink.save(); t.save(); return '16 units'


@patch(GAMEWORLD, 'scout report: the recommendation once, its words clear of Knowledge')
def scouted(ctx):
    """the green line under the tabs said again what the green box over them says"""
    t = _open(ctx, 'ScoutingReportBlock_Large'); _cut(t, _only(t.named('ScoutRecommendationBlock'), 'second recommendation'))
    o = _open(ctx, 'ScoutingReportPlayerOverallRecommendationBlock_Nx1'); ink = Inline(ctx, o); ink.put(_only(o.named('DividerAndCell'), 'knowledge'), margin_left=20.0)
    ink.save(); o.save(); t.save(); return 'one recommendation'


@patch(GAMEWORLD, "match preparation: four sessions to a row, a session's name inside its button")
def preparation(ctx):
    """at 21:9 a fifth column stood empty beside four, and the longest choices ran under their arrow"""
    t = _open(ctx, 'MatchPreparationWidget'); ink = Inline(ctx, t); names = 0
    for r, d in list(_texts(t)):
        if d.get('DebugDisplay') != 'Name': continue
        ink.put(r, **ROOM)
        for c in (WHOLE, 'content-ellipsis'):
            if c not in (t.refs[r]['data'].get('m_Classes') or []): t.add_class(r, c)
        for k in t.children(_parent(t, r)):
            if k != r: ink.put(k, flex_shrink=0)
        names += 1
    if names != 4: raise Unexpected(f'{names} names of sessions')
    if ctx.aspect == '21:9': ink.put(_only(t.with_class('match-prep-session-container'), 'box'), width=345.0)
    ink.save(); t.save(); return 'one line each'


@patch(GAMEWORLD, 'staff report card: "Age 48", so the job has room')
def staff_card(ctx):
    """"48 years old, Assistant Ma...\""""
    t = _open(ctx, 'NonPlayerReportTile_4x2'); b = Build(ctx, t); ink = Inline(ctx, t); old, job = (_only(t.named(n), n) for n in ('AgeLabel', 'JobLabel')); row = _parent(t, old)
    at = t.children(row).index(old); _cut(t, old); age = b.words(row, 'Age [%number#1]', 'body-md', 'sitext-hover-cursor', 'content-no-wrap', values=['Person.Age'])
    kids = t.refs[row]['data']['m_Children']; kids.remove({'rid': age}); kids.insert(at, {'rid': age}); ink.put(age, flex_shrink=0)
    ink.put(job, **ROOM); t.add_class(job, WHOLE); _set(t, job, SquashToFit=1)
    words = _parent(t, row); ink.put(words, **ROOM); ink.save(); t.save(); return 'one line'


@patch(GAMEWORLD, "mentoring card: two players of a group whole")
def mentoring(ctx):
    """the second player's row was cut in half under the group's name and 28 units a row"""
    t = _open(ctx, 'MentoringGroupPlayersCompactRow'); ink = Inline(ctx, t); ink.put(_only(t.named('GroupName'), 'name'), margin_bottom=0.0)
    _set(t, _only(t.named('PlayersTable'), 'players'), FixedElementSize=24.0); ink.save(); t.save(); return '24 a row'


@patch(GLOBAL, 'loan round-up: the box as high as what is in it')
def loan_events(ctx):
    t = _open(ctx, 'CustomPortalLoanNotableEvents'); ink = Inline(ctx, t); head = _only(t.named('TextPlayersOnLoan'), 'heading'); ink.put(head, margin_bottom=8.0)
    ink.put(_parent(t, _parent(t, head)), margin_bottom=0.0, height=None, **ROUND); ink.save(); t.save(); return 'its own height'


@patch(GAMEWORLD, "loans card: the players' names whole")
def loans_card(ctx):
    """it had the other club twice: after the name (loans.py) and in a column of its own, which left the names a third of their width"""
    t = _open(ctx, 'LoansTile_4x2'); table = _only((r for r in t.refs if _kind(t, r) == 'StreamedTable'), 'table'); v = _data(t, table)['InitFunction']['m_inputs']['m_variable']
    if bytes(v['m_argumentBytes']) != string_list_arg(['portrait-name', 'club-icon-name-small', 'average-rating']): raise Unexpected('other columns')
    v['m_argumentBytes'] = list(string_list_arg(['portrait-name', 'average-rating'])); t.save(); return 'the club once'


@patch(GAMEWORLD, 'news article: its text at its headline\'s edge')
def article(ctx):
    """12 more on the left than the headline over it, and lines across the whole box"""
    t = _open(ctx, 'NewsStoryBodyText'); ink = Inline(ctx, t); text = _only(t.named('BodyText'), 'text')
    ink.put(text, margin_left=0.0, max_width=1000.0); ink.save(); t.save()
    return 'one edge'


@patch(GAMEWORLD, 'training report: whole without scrolling')
def training(ctx):
    """the graph and the longest list (14 attributes) need 560 of the 639 units FM holds the box to; the rest was empty, and cost a scroll bar"""
    t = _open(ctx, 'PortalPlayerReportDevelopmentProgressReportBlock'); ink = Inline(ctx, t)
    ink.put(_only(t.named('PlayerReportDevExpect'), 'box'), min_height=560.0); ink.put(_only(t.named('AbilityGraphTemplate'), 'graph'), height=130.0)
    ink.save(); t.save(); return '560 high'


@patch(GAMEWORLD, 'round-up of matches: corners like every other box')
def roundup(ctx):
    t = _open(ctx, 'PortalDomesticRoundupBlock'); ink = Inline(ctx, t); top = _only(t.named('NotablePerformance'), 'top')
    for box, sides in ((_parent(t, _parent(t, top)), ('top', 'bottom')), (top, ('top',))): ink.put(box, **{f'border_{a}_{s}_radius': 8.0 for a in sides for s in ('left', 'right')})
    ink.save(); t.save(); return 'two corners'


@patch(GLOBAL, 'offers: a figure in reach of its name')
def offers(ctx):
    """a bid's terms and the clubs interested in a player: names at the left edge, figures 1400 units further on"""
    for n in ('PlayerInfoTransferOffer', 'PlayerInfoInterestExpectations'):
        t = _open(ctx, n); ink = Inline(ctx, t); ink.put(_only((r for r in t.refs if _kind(t, r) == 'SIScrollView'), 'page'), max_width=760.0); ink.save(); t.save()
    return '760 wide'


@patch(GAMEWORLD, 'GOAL50: a long name whole in its card')
def goal50(ctx):
    """"Hjalte Boe Rasmusse", "TSG 1899 Hoffenhein". The plugin's NXGN page takes the place of these cards in its own message"""
    t = _open(ctx, 'TopPlayerRow'); ink = Inline(ctx, t); name = _only(_shown(t, '[Player Name]'), 'name')
    ink.put(name, **ROOM, text_align='middle-center'); t.add_class(name, WHOLE); _set(t, name, SquashToFit=1)
    club = _only(_instances(t, 'ClubCell'), 'club'); narrower(ctx, t, club, 'ClubCell', 'club-cell-medium'); ink.put(club, max_width=144.0); ink.save(); t.save(); return 'drawn narrower'


@patch(TABLE_VIEWS, 'focus update: dates and clubs whole')
def focus_columns(ctx):
    """in a message the table is 300 units narrower than on the Recruitment pages: "30/6/20..." and "Eintracht Frankfur". Age, position and ability gave
    more than they needed"""
    o = ctx.objs.get('RecruitmentFocusPlayerPoolTableOverview'); tt = o and o.read_typetree(); want = FOCUS if ctx.aspect == '21:9' else None
    if not want: return Unused('21:9 only: 16:9 has its own widths (aspect169.py)')
    done = 0
    for c in tt['m_tableView']['m_tableConfig'] if tt else []:
        w = want.get(c['m_columnID'])
        if w: m = c['m_columnMetadata']; m['m_widthOverride'] = float(w); m['m_minWidthOverride'] = float(w if c['m_columnID'] == 'contract-expiry-date' else min(w, m['m_minWidthOverride'])); done += 1
    if done != len(want): raise Unexpected(f'{done} of {len(want)} columns')
    o.save_typetree(tt); return f'{done} columns'


FOCUS = {'inf': 46, 'name': 180, 'nation-small': 72, 'age': 44, 'scouted-best-position-and-role': 160, 'scout-opinion-current-ability': 92, 'scout-opinion-potential-ability': 92, 'tactical-effectiveness-gauge': 84,
         'club-and-division': 172, 'wage': 96, 'contract-expiry-date': 124, 'transfer-value': 150, 'recommendation-short-text': 126}
