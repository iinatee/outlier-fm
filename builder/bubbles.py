"""FM's rating and injury risk bubbles, one size each (owner 22 Dec 2026 20:35, on 0.10.16: "I want average rating bubbles/cells
to all be the same size, regardless of the size of the rating text"; 20:36 "Same for risk, saying that."). Imported at the end
of patches.py, after the patches that copy a bubble into another template.

FM lets a rating bubble run from 42 to 50 units with its digits, and gives a risk bubble its word and 8 units either side. Both
get a class of Outlier's here, and their size in sweep.uss, in the units FM lays its screens out in:

 * RATING (.olr-avr): 44 wide. "10.00", the widest, takes 36.7 at the Larger text size and has 38. No wider than FM's own were,
   so no table or tile needs more room for it. The "-" bubble, single match ratings and training ratings are FM's same bubble.
 * RISK (.olr-risk): 76, the word in the middle. "Increased", the longest of FM's six in English, takes 59.5 and 16 of padding.
   The class goes on the word, 60 wide at least, and not on the bubble: a least width on the bubble with its content in the
   middle comes out up to 8 wider in FM's layout engine, for the long words only. A longer word in another language still makes
   its bubble wider.

FM draws the rating bubble in one shared template and again by hand in some thirty places, listed below. Not in the list,
because the class is there for something else: the pitch chips that share their width with the condition (#RatingBG), the best
positions on the player's report card (words), the phone's match bar. The other word bubbles in FM's tables (training
intensity, recommended intensity) share the risk bubble's look and keep FM's size.
"""
from engine import BOOL_T, GAMEWORLD, GLOBAL, Tree, patch

RATING, RISK = 'olr-avr', 'olr-risk'
# on FM's setter of a training rating: the plugin gives those a scale of their own (RatingInk.cs, owner 29 Dec 2026)
TRAINED = 'olr-training-rating'
TRAININGS = ('PlayerTrainingRatingCell', 'PlayerTrainingRatingRow', 'YouthSetupTrainingRatingRow', 'TrainingOverviewTile_2x2', 'TrainingOverviewTile_4x2',
             'TrainingOverviewTile_4x4', 'TrainingOverviewTile_8x4')
FM_RATING = 'data_display-average_rating-default-default-rating-'      # FM's classes: null, less-than-6, 6, 7, 8, 9
FM_WORD = 'data_display-cell-standard-small-active-type-standard'
AVERAGE, TRAINING, INJURY = (b'811fb08fa30b5a94d9649e9000dbb878', b'7b4b2c7b31a7a4d4298f7d11fe0f9822',      # the tables FM
                             b'19f88d07672dce249820bddf6ab8e840')                                             # takes classes from
TEXT_MARGIN = 'margin-horizontal-global-gap-regular'

# template: how many rating bubbles it holds (FM 27.2.1)
RATINGS = {
    GLOBAL: {'data_display-average_rating-default-default': 2, 'PlayerMatchRatingCell': 1, 'CalendarFixtureRatingRow': 1,
             'RefereeInfo': 1, 'TopPerformers_4x2': 4, 'MatchDugoutEvent_Substitution_4x4': 2,
             'MatchDugoutEvent_Substitution_4x8': 2},
    GAMEWORLD: {'PlayerLoanReportTile_2x2': 1, 'PlayerLoanReportTile_4x2': 1,
                'SquadOverviewPlayerBlock': 1, 'SquadOverviewPlayerBlockSmall': 1, 'SquadOverviewPlayerBlock-Compact': 1,
                'NationAwardWinnersRowSmall': 1, 'NationAwardWinnersRowMedium': 1, 'NationAwardWinnersRowLarge': 1,
                'CompetitionSiteAboutAwardWinnersTile_2x2': 1, 'CompetitionSiteAboutAwardWinnersTile_4x2': 1,
                'CompetitionSiteAboutAwardWinnersTile_4x4': 1, 'CompetitionSiteAboutAwardWinnersTile_8x4': 1,
                'CompetitionSiteAboutAwardWinnersBlockBestPlayerListRow': 1,
                'CompetitionSiteAboutAwardWinnersBlockBestPlayerListCompactRow': 1,
                'PlayerTrainingRatingCell': 1, 'PlayerTrainingRatingRow': 1, 'YouthSetupTrainingRatingRow': 1,
                'TrainingOverviewTile_2x2': 1, 'TrainingOverviewTile_4x2': 1, 'TrainingOverviewTile_4x4': 1,
                'TrainingOverviewTile_8x4': 1},
}
# FM has two templates called PlayerInjuryRiskCell (one that hides itself without a player): both are used
RISKS = {'PlayerInjuryRiskCell': 2, 'PlayerInjuryRiskReasonCell': 1, 'PlayerInjuryRiskReasonCellSmall': 1}


def _kind(t, rid): return (t.refs[rid].get('data') or {}).get('m_FullTypeName', '').split('.')[-1]
def _classes(t, rid): return (t.refs[rid].get('data') or {}).get('m_Classes') or []


def _asked(t, rid):
    """what a style setter asks FM for its class with, as FM's bytes (empty for any other element)"""
    d = (t.sd(t.refs[rid]) or {}).get('data', {}) if t.refs[rid].get('data') else {}
    f = d.get('BindFunction') if _kind(t, rid) == 'SIStyleSetter' else None
    try: return bytes(f['m_inputs']['m_variable']['m_argumentBytes'])
    except (TypeError, KeyError): return b''


def _setters(t, table, rids=None):
    """[(the element that gets the class, the setter)] for the setters that take their class from table: the setter itself, or
    its first child when FM's switch says so"""
    out = []
    for rid in (list(t.refs) if rids is None else rids):
        a = _asked(t, rid)
        if table not in a: continue
        i = a.find(BOOL_T)
        child = i >= 0 and a[i + len(BOOL_T):i + len(BOOL_T) + 1] == b'\x01'
        out.append((t.children(rid)[0] if child else rid, rid))
    return out


def rating_bubbles(t):
    """the elements FM draws as a rating bubble: by data, or by a class that stands in the template"""
    found = [e for table in (AVERAGE, TRAINING) for e, _ in _setters(t, table)]
    found += [rid for rid, r in t.refs.items() if any(c.startswith(FM_RATING) for c in _classes(t, rid))
              and not (r.get('data') or {}).get('m_TemplateAlias')]
    return sorted(set(found))


def risk_bubbles(t):
    """the word bubbles whose colour is the injury risk's"""
    return [e for e in t.with_class(FM_WORD) if any(e in t.children(s) for _, s in _setters(t, INJURY))]


def _under(t, rid):
    out = []
    for k in t.children(rid): out += [k] + _under(t, k)
    return out


def _all(ctx, name):
    """every template of this name: FM uses one name twice (ctx.tree gives the last of them)"""
    out = []
    for o in ctx.env.objects:
        if o.type.name != 'MonoBehaviour': continue
        try: mine = o.peek_name() == name
        except Exception: continue
        if mine: out.append(Tree(o))
    return out


def _one_size(ctx, bundle):
    n = 0
    for name, count in RATINGS[bundle].items():
        t = ctx.tree(name); found = rating_bubbles(t) if t else []
        if len(found) != count: print(f'SKIP: {name}: {len(found)} rating bubbles, not {count}'); continue
        for rid in found:
            t.add_class(rid, RATING)
            # the award lists keep 8 units either side of the digits as well, which left them 16 of the bubble's 50
            for k in _under(t, rid):
                if TEXT_MARGIN in _classes(t, k): _classes(t, k).remove(TEXT_MARGIN)
        if name in TRAININGS:
            for table in (AVERAGE, TRAINING):
                for _, setter in _setters(t, table): t.add_class(setter, TRAINED)
        t.save(); n += count
    return f'{n} bubbles' if n else None


@patch(GLOBAL, 'Rating bubbles: one size')
def ratings_shared(ctx): return _one_size(ctx, GLOBAL)


@patch(GAMEWORLD, "Rating bubbles: one size in FM's hand-drawn copies")
def ratings_copies(ctx): return _one_size(ctx, GAMEWORLD)


@patch(GLOBAL, 'Form with its rating: the bubble stands clear of the bars')
def form_gap(ctx):
    """The five bars' panel ends where the bubble starts. Bars 4 + 48, a gap of 4 and the bubble's 44 are the 100 units FM gives
    this column, in saved table views too."""
    t = ctx.tree('PlayerLastFiveMatchesChartFormWithValueSmallCell')
    box = t.named('RatingValue') if t else []
    if len(box) != 1: print('SKIP: form with its rating: no bubble found'); return None
    if not t.add_class(box[0], 'margin-left-4'): return None
    t.save(); return '4 units between them'


@patch(GAMEWORLD, 'Injury risk bubbles: one size')
def risks(ctx):
    n = 0
    for name, count in RISKS.items():
        ts = _all(ctx, name); found = [(t, r) for t in ts for r in risk_bubbles(t)]
        if len(found) != count: print(f'SKIP: {name}: {len(found)} risk bubbles, not {count}'); continue
        for t, rid in found:
            word, = t.children(rid); t.add_class(word, RISK); t.add_class(word, 'content-center-align')
        for t in ts: t.save()
        n += count
    return f'{n} bubbles' if n else None
