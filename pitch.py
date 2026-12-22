"""The players on the Tactics pitch (Nathan, 22 Dec 2026): "show the player's face instead of their shirt number, size and framed
correctly. I also want their name shifted to the left and a hoverable footedness icon to go next to it."

FM makes each marker from one of two templates: TacticsPositionCombined (the Combined pitch) and TacticsPositionDetailed with
PositionIndicatorDetails in it (In Possession, Out of Possession, Both, and FM's other large pitches). In both:
 * where a player is picked, FM's round player picture stands where the shirt was; an empty place keeps FM's shirt. The shirt's
   button (player instructions) and the mark of swapped wings come along, and a player who can't play is faded as the shirt was;
 * the injury / ban mark sits on the picture's upper right edge, off the face;
 * the name starts at the left, in bold: FM's regular strokes are little over a pixel wide at this size and look blurred
   (Nathan, 22 Dec 22:13: "Names look blurry"). After it two footprints, left and right, in the attribute scale's colour for each foot, as the
   bars on the player's profile are; under the mouse FM's own footedness lines (the word and the number out of 20).
The player's own hover card stays on the name. Everything is set in the templates: no style rule is added.
Not changed: the shirt FM draws under the mouse while a player is dragged, and the narrow pitch's unnamed shirts.

Imported at the end of patches.py."""
from engine import BOOL_T, GAMEWORLD, KEY_T, STR_T, arg, asset_arg, patch, path_vf_arg, vs
from negotiation import _bare, _box, _copy, _kind, _map, _parent, _text_of
from popup import Unexpected, _data, _only, _open, _set
from rework import _move

FACE, FACE_TOP = 34.0, 2.0        # the shirt was 34 with 3 above; the last 4 of it are behind the card, as the shirt's were
FEET = '106526b643a418c4c8e20bbdcd5ca56d'          # FM's FootednessDataCollection: a fill class by value, in the attribute scale's bands (feet.py)
PICTURE = ('PersonPicture', 'a3126e03e5bea6348ba86f23b5c5d7de')     # FM's person picture; its class below is FM's round frame
WORDS = ('PlayerReportFootednessBlock', '3f591a652b2cd804289c9f32994df90f')         # each foot in words, with its number
GROUND, RING = (0.137, 0.180, 0.235, 1.0), (0.788, 0.839, 0.894, 0.75)              # slate behind the picture; its edge
EDGES = ('top', 'right', 'bottom', 'left')
UID = 1790001000

# style properties by Unity's ids (tools: fmui.PROPERTY_NAMES)
PROPS = {'align-items': 131073, 'align-self': 131074, 'bottom': 131080, 'flex-basis': 131082, 'flex-direction': 131083, 'flex-grow': 131084,
         'flex-shrink': 131085, 'height': 131087, 'justify-content': 131088, 'left': 131089, 'margin-bottom': 131090,
         'margin-left': 131091, 'margin-right': 131092, 'margin-top': 131093, 'max-height': 131094, 'max-width': 131095,
         'min-height': 131096, 'min-width': 131097, 'position': 131102, 'right': 131103, 'top': 131104, 'width': 131105,
         'border-bottom-width': 131076, 'border-left-width': 131077, 'border-right-width': 131078, 'border-top-width': 131079,
         'border-bottom-color': 458758, 'border-left-color': 458761, 'border-right-color': 458762, 'border-top-color': 458763,
         'border-bottom-left-radius': 458759, 'border-bottom-right-radius': 458760, 'border-top-left-radius': 458764,
         'border-top-right-radius': 458765, 'padding-bottom': 131098, 'padding-left': 131099, 'padding-right': 131100, 'padding-top': 131101,
         '-unity-text-align': 65546, '-unity-font-style-and-weight': 65543, 'background-color': 458752, 'opacity': 458767}


class Inline:
    """values written into a template itself, as FM's own templates have them: they beat every class, and cost the skin's
    sheets nothing. A template's elements share its one inline sheet; save() after the last."""

    def __init__(self, ctx, t):
        self.t = t; pid = t.tt['inlineSheet']['m_PathID']
        self.o = next((x for x in ctx.env.objects if x.path_id == pid), None) if pid else None
        if self.o is None: raise Unexpected('no inline sheet')
        self.st = self.o.read_typetree()

    def _value(self, v):
        kind, into, val = ((7, 'strings', v) if isinstance(v, str) else (4, 'colors', dict(zip('rgba', v))) if isinstance(v, tuple)
                           else (2, 'floats', float(v)) if isinstance(v, int) else (3, 'dimensions', {'unit': 1, 'value': v}))
        self.st[into].append(val)
        return {'m_ValueType': kind, 'valueIndex': len(self.st[into]) - 1}

    def put(self, rid, **props):
        """names with _ for -. A float is in px, an int a plain number, text a keyword, a tuple a colour"""
        d = self.t.refs[rid]['data']; ri = d.get('m_RuleIndex', -1)
        users = sum((x.get('data') or {}).get('m_RuleIndex', -1) == ri for x in self.t.refs.values())
        if ri < 0 or users > 1:
            old = self.st['m_Rules'][ri]['m_Properties'] if ri >= 0 else []
            self.st['m_Rules'].append({'m_ComplexSelectors': [], 'm_Properties': [dict(p) for p in old], 'line': -1})
            ri = d['m_RuleIndex'] = len(self.st['m_Rules']) - 1
        rule = self.st['m_Rules'][ri]
        for k, v in props.items():
            pid = PROPS[{'text_align': '-unity-text-align', 'font_style': '-unity-font-style-and-weight'}.get(k, k.replace('_', '-'))]
            rule['m_Properties'] = [p for p in rule['m_Properties'] if p['m_Id'] != pid]
            rule['m_Properties'].append({'m_Id': pid, 'm_CustomName': '', 'm_Line': -1, 'm_Values': [self._value(v)]})
        return rid

    def save(self): self.o.save_typetree(self.st)


def _instance(t, parent, like, alias, guid, uid, classes=()):
    """an instance of one of FM's templates under parent; like: any instance in t, for the shape of the record"""
    if all(u['alias'] != alias for u in t.tt['m_Usings']):
        t.tt['m_Usings'].append({'alias': alias, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}})
        t.tt['m_Usings'].sort(key=lambda u: u['alias'])
    rid = t.clone(t, like, parent, uid, classes=list(classes)); d = t.refs[rid]['data']
    d.update({'m_TemplateAlias': alias, 'm_AttributeOverrides': [], 'm_SerializedDataOverride': []})
    s = _data(t, rid); s['templateId'] = alias; s['name'] = alias; s['name_UxmlAttributeFlags'] = 1
    t.refs[parent]['data']['m_Children'].append({'rid': rid})
    return rid


def _twin(t, rid, parent, uid):
    """a second one of an element of this template, with the values written into it (clone leaves those out)"""
    new = _copy(t, t, rid, parent, uid); pairs = [(rid, new)]
    while pairs:
        a, b = pairs.pop(); t.refs[b]['data']['m_RuleIndex'] = t.refs[a]['data'].get('m_RuleIndex', -1)
        pairs += zip(t.children(a), t.children(b))
    return new


def _vf(t, rid, b): _data(t, rid)['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(b)
def _path(t, rid): return ((_data(t, rid).get('Binding') or {}).get('m_direct') or {}).get('Path', {}).get('m_path')


def _when(t, src, parent, uid, name, no=False):
    """FM's SIVisible: what is in it is there only while the place has a player (no: has none)"""
    like = next(r for r in src.refs if _kind(src, r) == 'SIVisible' and _path(src, r) == 'has-player')
    rid = _bare(t, src, like, parent, uid, [], name); _data(t, rid)['name_UxmlAttributeFlags'] = 1
    if no: _set(t, rid, InvertDirectBinding=1)
    _set(t, rid, pickingMode=0)
    return rid


def _person(t, src, parent, uid, what):
    """what is in it finds the marker's player under the name `what`"""
    rid = _bare(t, src, _only(src.named('PlayerName'), 'player'), parent, uid, [], 'OlrPerson')
    _map(t, rid, what, 'position.Player'); _set(t, rid, focusable=0)
    return rid


# ---------------------------------------------------------------- the picture
def _face(ctx, t, src, fade):
    """src: a tree of TacticsPositionCombined and fade: one of TacticsPositionDetailed, to copy FM's elements from"""
    style = Inline(ctx, t)
    shirt = _only((r for r in t.refs if _kind(t, r) == 'FMTacticsShirt'), 'shirt'); row = _parent(t, shirt)
    if _data(t, row)['name'] != 'ShirtAndRoleMovements': raise Unexpected('shirt elsewhere')
    status = _only(t.named('statusIcon'), 'status mark')
    flag = _only(t.named('playerUnavailableFlag'), 'status flag')
    at = t.children(row).index(shirt); inside = t.children(shirt)
    if len(inside) != 2: raise Unexpected('shirt holds %d' % len(inside))
    # an empty place: FM's shirt
    empty = _when(t, src, row, UID, 'OlrNoFace', no=True); _move(t, empty, row, at)
    _move(t, shirt, empty)
    # a player
    box = _when(t, src, row, UID + 10, 'OlrFace'); _move(t, box, row, at + 1)
    style.put(box, width=FACE, height=FACE, top=FACE_TOP, align_self='flex-start', flex_shrink=0)
    faded = _bare(t, fade, _only(fade.named('IsSuggestedSubBorder'), 'class by flag'), box, UID + 20, [], 'OlrFaded')
    b = bytes(_data(t, faded)['BindFunction']['m_inputs']['m_variable']['m_argumentBytes'])
    was, new = ((path_vf_arg(p), arg(STR_T, b'\x01' + vs(c))) for p, c in
                (('position.IsSuggestedSub', b'suggested-lineup-selected-player-border'), ('shirtisunavailable', b'text-faded')))
    if b.count(was[0]) != 1 or b.count(was[1]) != 1: raise Unexpected('class by flag')
    _vf(t, faded, b.replace(was[0], new[0]).replace(was[1], new[1]))
    who = _person(t, src, faded, UID + 30, 'person')
    pic = _instance(t, who, flag, *PICTURE, UID + 40, ['thumbnails-alt-person-picture-property-1-32px'])
    style.put(pic, width=FACE, height=FACE, max_width=FACE, max_height=FACE, flex_shrink=0, background_color=GROUND,
              **{'border_%s_width' % e: 1.5 for e in EDGES}, **{'border_%s_color' % e: RING for e in EDGES},
              **{'border_%s_radius' % c: FACE / 2 for c in ('top_left', 'top_right', 'bottom_left', 'bottom_right')})
    for n, k in enumerate(inside): _twin(t, k, box, UID + 50 + 10 * n)
    # the injury / ban mark: off the face
    style.put(status, margin_left=5.0, top=-3.0)
    return style


# ---------------------------------------------------------------- the name and the feet
def _foot(t, src, style, parent, uid, side):
    """a footprint: a shoe's sole and heel, each FM's fill class for the foot's step on its scale"""
    box = _box(t, parent, [], 'Olr%sFoot' % side, uid)
    style.put(box, width=6.0, height=12.5, align_items='center', flex_shrink=0, margin_right=1.5 if side == 'Left' else 0.0)
    _set(t, box, pickingMode=1)
    big = 'right' if side == 'Left' else 'left'                          # the big toe's side
    ball = {'top_left': 3.0, 'top_right': 3.0, 'bottom_left': 1.5, 'bottom_right': 1.5}; ball['top_' + big] = 2.0; ball['bottom_' + big] = 0.8
    heel = {'top_left': 0.8, 'top_right': 0.8, 'bottom_left': 2.3, 'bottom_right': 2.3}
    for n, (w, h, r) in enumerate(((6.0, 7.5, ball), (4.6, 4.0, heel))):
        p = _bare(t, src, _only(src.named('unavilablePlayerStyle'), 'class by value'), box, uid + 1 + n, [], 'OlrPrint')
        path = 'position.Player.Footedness.%sFootedness' % side
        _vf(t, p, b'\x06' + arg(KEY_T, b'\x00') + asset_arg(FEET) + arg(STR_T, b'\x01' + vs(b'StyleClass')) + arg(BOOL_T, b'\x00')
            + path_vf_arg(path) + arg(BOOL_T, b'\x00'))
        _set(t, p, pickingMode=1)
        style.put(p, width=w, height=h, flex_shrink=0, margin_top=1.0 if n else 0.0, **{'border_%s_width' % e: 0.0 for e in EDGES},
                  **{'border_%s_radius' % c: v for c, v in r.items()})


def _name(ctx, t, src, style):
    text = _text_of(t, 'tactic.TacticIconName')
    if text is None: raise Unexpected('no name')
    switch = _parent(t, _parent(t, text)); row = _parent(t, switch)
    if _kind(t, switch) != 'BindableSwitchElement' or _data(t, row)['name'] != 'PlayerIndexRemapper': raise Unexpected('name elsewhere')
    like = next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias'))
    style.put(text, text_align='middle-left', font_style='bold'); style.put(switch, margin_right=0.0)
    seen = _when(t, src, row, UID + 100, 'OlrFeetShown')
    style.put(seen, justify_content='center', flex_shrink=0)
    feet = _box(t, seen, ['row-direction-normal'], 'OlrFeet', UID + 110)
    style.put(feet, align_items='center', height=18.0, padding_right=3.0, padding_left=0.0)
    for n, side in enumerate(('Left', 'Right')): _foot(t, src, style, feet, UID + 120 + 10 * n, side)
    tip = _bare(t, src, src.named('RoleNameTooltip')[0], feet, UID + 150, [], 'OlrFeetTip')
    who = _person(t, src, tip, UID + 160, 'Person'); style.put(who, width=264.0)
    _instance(t, who, like, *WORDS, UID + 170, ['align-self-stretch-class'])


def _marker(ctx, name, *parts):
    t = _open(ctx, name)
    # what FM's elements are copied from: fresh trees, never saved
    src, fade = _open(ctx, 'TacticsPositionCombined'), _open(ctx, 'TacticsPositionDetailed')
    style = _face(ctx, t, src, fade) if 'face' in parts else Inline(ctx, t)
    if 'name' in parts: _name(ctx, t, src, style)
    style.save(); t.save()
    return ' and '.join(parts)


@patch(GAMEWORLD, 'Tactics pitch, Combined: faces, names to the left, footedness')
def combined(ctx): return _marker(ctx, 'TacticsPositionCombined', 'face', 'name')


@patch(GAMEWORLD, 'Tactics pitch, one phase: faces')
def one_phase(ctx): return _marker(ctx, 'TacticsPositionDetailed', 'face')


@patch(GAMEWORLD, 'Tactics pitch, one phase: names to the left, footedness')
def one_phase_card(ctx): return _marker(ctx, 'PositionIndicatorDetails', 'name')
