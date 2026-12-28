"""Footedness as a number out of 20. The owner, 22 Dec 2026: "fix the display of footedness to more accurately represent the quality. It's
hard to comprehend what 2/6 is when it's out of 20."

FM hands its screens each foot as a number up to 20 (Footedness.LeftFootedness and RightFootedness) and FootednessDataCollection
squeezes it into six steps (up to 4, 8, 11, 14, 17, 20), drawn as six bars. Here the bars make way for the number itself, coloured as an
attribute of that value is. FM's word for the foot stays where FM has one, bold and in the number's colour (owner, 22 Dec 22:13: "Colour
the word as well as attribute and embolden it").
- FootednessStepperWithBorderCell: the profile's attribute page, the info and compact blocks, the comparison, the Tactics pitch's tooltip
- PlayerAttributesTooltipBlock: the player pop-up
- FootednessTile_4x2: the Footedness tile
FM's pictures of feet (weak, strong) on the tiles keep FM's own steps."""
import copy

from engine import BOOL_T, DATA_COLLECTIONS, GAMEWORLD, KEY_T, STR_T, arg, asset_arg, patch, path_vf_arg, vs
from negotiation import _bare, _kind, _parent
from popup import Unexpected, _cut, _data, _only, _open, _set, _swap
from rework import _move

ATTRIBUTES = '6ca49d57d37736844bf51500ea465cca'    # FM's NonPlayerAttributeDataCollection: the colour class of an attribute's value
FM_STEPS = [4, 8, 11, 14, 17, 20]
FILL = 'data_display-graphs-stepper-step_indicator-type-checked-size-small-'
# the fill of a foot of that value or less, in the attribute scale's bands. FM has a fill for 1, 5, 10, 12, 14 and 20 of the scale among
# its steps; 8's is on another of its classes (whoever uses it sets the size and the edges), and 16 to 19 take 20's.
BANDS = ((4, FILL + 'very-high'), (7, FILL + 'high'), (9, 'contract-negotiations-tab-value-changed-icon-medium-circle'),
         (11, FILL + 'above-average'), (13, FILL + 'below-average'), (15, FILL + 'low'), (20, FILL + 'very-low'))
UID = 1791001000
PLAIN = ('global-text-primary',)                    # a colour of the word's own would hide the number's


def _number(t, src, text, parent, uid, path, classes=()):
    """the foot's number, dressed as FM's attribute badge is, last in parent. src: a tree with FM's class-by-value element;
    text: (tree, rid) of a text bound to a path"""
    box = _bare(t, src, _only(src.named('unavilablePlayerStyle'), 'class by value'), parent, uid, [*classes, 'olr-foot-number'], 'OlrFootNumber')      # the class: NumLook.cs finds it by it
    _data(t, box)['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(
        b'\x06' + arg(KEY_T, b'\x00') + asset_arg(ATTRIBUTES) + arg(STR_T, b'\x01' + vs(b'ColourColumn')) + arg(BOOL_T, b'\x01')
        + path_vf_arg(path) + arg(BOOL_T, b'\x00'))
    _set(t, box, pickingMode=1)
    n = _bare(t, *text, box, uid + 1, ['content-no-wrap', 'body-md-strong'], 'OlrFootNumberText')
    _data(t, n)['TextBinding']['m_direct']['Path']['m_path'] = path
    return box


def _word(t, word, box, old, new):
    """FM's word for the foot in front of the number, in its colour"""
    _swap(t, word, [*PLAIN, *old], new); _move(t, word, box, 0)


def _steppers(t, n):
    found = [r for r in t.refs if _kind(t, r) == 'SIStepper']
    if len(found) != n: raise Unexpected(f'{len(found)} steppers')
    return found


def _text_at(t, path):
    return _only((r for r in t.refs if _kind(t, r) == 'SIText' and _data(t, r)['TextBinding']['m_direct']['Path']['m_path'] == path), path)


@patch(GAMEWORLD, 'Footedness: a number out of 20 for the six bars')
def cell(ctx):
    src, t = _open(ctx, 'TacticsPositionCombined'), _open(ctx, 'FootednessStepperWithBorderCell')
    bars, = _steppers(t, 1); word = _text_at(t, 'footednessString')
    box = _number(t, src, (t, word), _parent(t, word), UID, 'footednessValue', ['row-direction-normal', 'flex-no-shrink-class'])
    _word(t, word, box, ['body-md'], ['body-md-strong', 'margin-right-8'])
    _cut(t, bars); t.save()
    return 'word and number, one colour'


@patch(GAMEWORLD, 'Player pop-up: each foot as a number out of 20')
def card(ctx):
    src, t = _open(ctx, 'TacticsPositionCombined'), _open(ctx, 'PlayerAttributesTooltipBlock')
    like = _open(ctx, 'FootednessStepperWithBorderCell'); like = like, _text_at(like, 'footednessString')
    _steppers(t, 2)
    for n, side in enumerate(('Left', 'Right')):
        bars = _only(t.named('SIStepper-%sFoot' % side), side); column = _parent(t, bars); label, _ = t.children(column)
        _swap(t, label, [], ['justify-content-space-between', 'align-items-center'])
        _number(t, src, like, label, UID + 100 + 10 * n, 'player.Footedness.%sFootedness' % side, ['margin-right-4'])
        if side == 'Left': _swap(t, column, ['margin-bottom-12'], ['margin-bottom-4'])
        _cut(t, bars)
    t.save()
    return 'both feet'


@patch(GAMEWORLD, 'Footedness tile: each foot as a number out of 20')
def tile(ctx):
    src, t = _open(ctx, 'TacticsPositionCombined'), _open(ctx, 'FootednessTile_4x2')
    bars = _steppers(t, 2)
    for n, side in enumerate(('Left', 'Right')):
        word = _text_at(t, 'Player.Footedness.%sFootednessString' % side)
        classes = [c for c in t.refs[_parent(t, word)]['data']['m_Classes'] if c.startswith('states-foot')]      # which side it aligns to
        box = _number(t, src, (t, word), _parent(t, word), UID + 200 + 10 * n, 'Player.Footedness.%sFootedness' % side, classes)
        _word(t, word, box, [], [])
    for r in bars: _cut(t, r)
    t.save()
    return 'both feet'


@patch(DATA_COLLECTIONS, "Footedness: colours in the attribute scale's bands")
def bands(ctx):
    """a row at every break of either scale: FM's row for its pictures of feet, the attribute band's fill for its colour"""
    o = ctx.objs['FootednessDataCollection']; tt = o.read_typetree()
    cols = {r['data']['m_name']: r['data'] for r in tt['references']['RefIds']}
    if cols['Key']['m_rows'] != FM_STEPS: raise Unexpected(cols['Key']['m_rows'])
    keys = sorted(set(FM_STEPS) | {k for k, _ in BANDS})
    rows = [next(i for i, k in enumerate(FM_STEPS) if v <= k) for v in keys]
    for d in cols.values(): d['m_rows'] = [copy.deepcopy(d['m_rows'][i]) for i in rows]
    cols['Key']['m_rows'] = keys
    cols['StyleClass']['m_rows'] = [next(c for k, c in BANDS if v <= k) for v in keys]
    o.save_typetree(tt)
    return f'{len(keys)} rows'
