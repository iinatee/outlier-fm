"""The instructions screens of Tactics (thread "Make tactics and instructions screens intuitive"; the owner chose version A of the drawing on
23 Dec 2026: "a picture for each instruction", then "this should be a positional selection ... lay it out like a pitch" for GK
Distribution and "make sure role pills are all the same size"). Imported at the end of patches.py; styles in styles/tactics.uss.

Team Instructions was a page of tiles that show one value each and open a pop-up to change it. It is now the pitch, how it is working
(plugin: TeamFigures.cs) and every instruction with its choices in view, each as large as it needs: one click sets one. In and Out of
Possession stay two sides of one page. The lines of engagement and defence lie over the page's own pitch.
Player instructions and roles are one card each with both sides of the game on it. A side has its colour everywhere: teal with the ball
(olr-in), orange-brown without it (olr-out); where there is one side, blue (theme.uss --olr-side). The owner on 0.12.0: "needs to be a clearer contrast
between in and out of possession"; he chose drawing v8 "as drawn", then "slightly less harsh on the colours".
 * An instruction = a module: its name (opens FM's own pop-up, with the descriptions), FM's picture of the choice that is set, and
   FM's own list of choices (SIRadioGroup, bound as in FM's pop-up), so the names, their order and what is allowed stay FM's.
 * Progress Through, Overlap, Underlap and GK Distribution are places on a pitch, as FM's pop-ups for them have it: made of FM's
   own buttons for them (TacticTeamInstructionMultipleChoiceOptionButton), which also grey out what can't go together.

The modules are templates. FM can't be given new ones (its catalogue lists them), so they are written into templates that a PC
never shows (FM's for phones) and into the list item only this page used. What an instance is for is one value it overrides, as FM
does with the buttons above: the instruction's number (FM.UI.TacticTeamInstructions)."""
import copy
import functools

from engine import GAMEWORLD, GLOBAL, STR_T, TABLE_VIEWS, TL_T, Unused, arg, patch, path_vf_arg, subtree, text_args, vs
from negotiation import _copy, _kind, _parent
from pitch import FACE, Inline
from popup import Unexpected, _data, _only, _open
from rework import _move

# FM's templates that hold ours, with the number FM's catalogue knows them by
IN = ('TacticsInPossessionTile_Phone_4x4', 'ace69e59062e5684cabbb3dffd7ef6fc')
OUT = ('TacticsOutOfPossessionTile_Phone_4x4', '8fef667b5781b2c48819491d27fa45c6')
HALF_ROW = ('TacticsTeamShapeCard_Phone', 'ee6ae0e42ee0b164886258f8e2b2cfee')
PRESS_ROW = ('TacticsOutOfPossessionCard_Phone', '4134a22432641e548852b0a3603f358e')
WIDE_ROW = ('OnThePitchSetPieceRoutineBar-phone', 'afe9dd55d15f33c49af6360b8e87b002')
THIRD_ROW = ('TacticsTeamShapeTile_Phone', '608f855d89ae2954f85b11b0cad58143')
LINE_ROW = ('TacticalPlannerCollapsablePitchesPhoneLandscape', '77c23f46d6a151744a1d4bcb8f148525')
OPTION_ROW = ('TacticsInPossessionCard_Phone', 'f3b6f446da74adc41b2374454ab48621')
PLAYER = ('TacticalPlanner_Phone', '47d11f56b0bec074bad754f0204b4fd3')
TARGET = ('TacticalPlannerBlock-Phone', '59042595d5e118e4582bdb9a428eb2a0')
PLAIN = ('PhoneShoutResultPlayerBlock', 'a1fd37b18694e974b82926c4dc39dba2')
TEAM_ROW = ('SetPiecesPlayerTemplate-phone', '2f72ffb035b634c49a163f5c402d3e8c')
STEP_ROW = ('TacticsFormationPhoneDropdown', '36b4df77e29446e479f4920437f69b9a')
WHO = ('SetPiecesWidget-phone', '6df776ee7516f9141b018bbe11fc69ae')
PITCH = ('TacticalPlannerTeamInstructionsPitchBlock', '40ee2527178f425d956e5d2e8f8f89cb')
PANEL = ('TacticalPlannerTeamInstructionsBlock', '3e81629a31b7412e8b758f6e38bfb3b2')
CHOICE = ('TacticTeamInstructionMultipleChoiceOptionButton', '68c363e446064c04a981d2bb6804d8fd')

# FM's numbers of the instructions (each is in FM's own tile for it, e.g. TempoTile_2x2)
PATIENCE, SHOTS, CROSSING, DRIBBLING, THROUGH, OVERLAP, UNDERLAP, RECEPTION = 18, 27, 26, 19, 30, 31, 28, 20
BUILD_UP, GOAL_KICKS, GK_SPEED, GK_TARGET = 24, 29, 17, 16
DIRECTNESS, TEMPO, WIDTH, ATTACK_CHANGE, FREEDOM, TIME, SET_PIECES = 1, 21, 4, 3, 5, 7, 6
ENGAGEMENT, LINE, PRESS, TRAP, PREVENT, DEFEND_CHANGE = 8, 9, 10, 25, 23, 11
BEHAVIOUR, TACKLING, CROSS = 15, 12, 22

# FM's numbers of a player's instructions (each is in FM's own tile for it, e.g. PlayerInstructionGroupForwardRunsTile_2x2)
P_WIDTH, P_DRIBBLE_WAY, P_DRIBBLE, P_RUNS, P_FREEDOM, P_HOLD_UP, P_SHOOT, P_PASS, P_RISK, P_CROSS, P_CROSS_FROM = range(11)
P_PRESS, P_MARK, P_TACKLE, P_TARGET, P_BOX_SIDE, P_BOX_DEPTH = range(11, 17)

CHALK, SHADE = (0.62, 0.75, 0.68, 0.45), (0.055, 0.082, 0.114, 0.72)
CARD, EDGE = (0.090, 0.118, 0.157, 1.0), (0.204, 0.251, 0.314, 1.0)
EDGES, CORNERS = ('top', 'right', 'bottom', 'left'), ('top_left', 'top_right', 'bottom_left', 'bottom_right')
# FM's own title font: 20 for a panel and the name on a card, 16 for a group in it
HEAD, GROUP, NAME = ['tile-title-color', 'fm-universe-20px'], ['tile-title-color', 'fm-universe-small-16px-no-wrap'], ['body-md-strong', 'global-text-primary']
BIG = ['global-text-primary', 'fm-universe-20px']
EVEN = dict(flex_grow=1, flex_shrink=1, flex_basis=0.0)
TEAM_ID = 1347310435           # FM's type number of a team instruction


def around(width, colour, radius=None):
    out = {'border_%s_width' % e: width for e in EDGES}; out.update({'border_%s_color' % e: colour for e in EDGES})
    if radius is not None: out.update({'border_%s_radius' % c: radius for c in CORNERS})
    return out


def inset(v, h=None): h = v if h is None else h; return dict(padding_top=v, padding_bottom=v, padding_left=h, padding_right=h)


OVER = dict(left=0.0, right=0.0, top=0.0, bottom=0.0)
PLATED = (0.047, 0.106, 0.098, 0.78)               # behind a name on a pitch


def line_round(radius):
    """room for the line that lights under the mouse (olr-press); its colour is the class's, which a value here would beat"""
    return {**{'border_%s_width' % e: 1.3128 for e in EDGES}, **{'border_%s_radius' % c: radius for c in CORNERS}}


def outset(**kw): return {**dict(margin_top=0.0, margin_right=0.0, margin_bottom=0.0, margin_left=0.0), **kw}


# Screens to leave as FM's own, by the start of their patches' names: 'Team instructions', 'Player instructions', 'Tactics' (the header),
# 'Tactics markers' (the pencil on a face),
# 'Roles', 'Set Pieces', 'Penalties', 'Opposition'. None of them needs another.
AS_FM = ()


# What is as at 21:9 on a screen of 1,680 units too, by the start of its patches' names (owner, 27 Dec 2026, "Build all as drawn": the bar over Team Shape and
# the players on its pitch). The other pages and the player's card (PLAYER_WIDE is 1,690) are laid out for more and stay FM's there. The buttons of the
# instructions in a match are at 16:9 too: the lists the plugin reads (matchset.py) are filled with them, and FM's templates there would close the game
FIT_169 = 'Tactics: ', 'Tactics markers: ', 'Roles: ', 'Instructions in a match: one of '


def wide(name, bundle=GAMEWORLD):
    """a patch for 21:9: at 16:9 the page is 1,680 units wide and keeps FM's tiles, but for what fits there (FIT_169)"""
    def why(ctx): return '21:9 only so far' if ctx.aspect != '21:9' and not name.startswith(FIT_169) else "left as FM's" if name.startswith(tuple(a + ':' for a in AS_FM)) else None
    def reg(fn): patch(bundle, name)(functools.wraps(fn)(lambda ctx: Unused(why(ctx)) if why(ctx) else fn(ctx))); return fn
    return reg


class Parts:
    """One of FM's templates, emptied or not, and copies of FM's own elements to fill it with. Each call puts an element at the
    end of `parent` and returns it; values are written into the template (pitch.Inline), so they cost the skin's sheets nothing."""
    FROM = {}

    def __init__(self, ctx, name, empty=False, start=1791000000):
        self.ctx, self.t, self.uid, self.src = ctx, _open(ctx, name) if isinstance(name, str) else name, start, {}      # or the template itself: FM has some names twice
        self.root = _only((r for r in self.t.refs if _kind(self.t, r) == 'UXML'), 'root')
        self.style = Inline(ctx, self.t)
        if empty: self.empty(self.root); self.t.tt['m_Usings'] = []

    def empty(self, rid, only=None):
        """take everything out of an element, or only these children"""
        t = self.t; keep = set()

        def held(r):
            d = t.refs[r].get('data') or {}; out = {r}
            if d.get('m_SerializedData', {}).get('rid', -1) >= 0: out.add(d['m_SerializedData']['rid'])
            out |= {o['m_SerializedData']['rid'] for o in d.get('m_SerializedDataOverride') or []}
            if _kind(t, r) == 'ComponentElement' or 'm_SerializedData' not in d:
                out |= {x['rid'] for x in t.R if (x.get('data') or {}).get('uxmlAssetId') == d.get('m_Id')}
            for k in d.get('m_Children') or []: out |= held(k['rid'])
            return out
        gone = set()
        for k in t.children(rid): gone |= held(k) if only is None or k in only else set()
        if rid == self.root:                                   # a whole template: the root's records are all that stay
            keep = {rid, t.refs[rid]['data'].get('m_SerializedData', {}).get('rid')}
            gone = {r for r in t.refs if r >= 0} - keep
        t.refs[rid]['data']['m_Children'] = [k for k in t.refs[rid]['data']['m_Children'] if only is not None and k['rid'] not in only]
        t.R[:] = [r for r in t.R if r['rid'] not in gone]
        for g in gone: t.refs.pop(g, None)

    def tree(self, name):
        if name not in self.src: self.src[name] = _open(self.ctx, name)
        return self.src[name]

    def add(self, parent, kind, name, src, rid, classes=(), style=None, props=None):
        """a childless copy of element rid of FM's template src"""
        s = self.tree(src); d = s.refs[rid]['data']
        if kind and _kind(s, rid) != kind: raise Unexpected(f'{src} {rid} is a {_kind(s, rid)}, not a {kind}')
        kids, d['m_Children'] = d['m_Children'], []
        self.uid += 7
        try: new = self.t.clone(s, rid, parent, self.uid, classes=list(classes))
        finally: d['m_Children'] = kids
        e = _data(self.t, new); e['name'] = name; e['name_UxmlAttributeFlags'] = int(bool(name))
        for k, v in (props or {}).items():
            if k not in e: raise Unexpected(f'{kind} has no {k}')
            e[k] = copy.deepcopy(v); e[k + '_UxmlAttributeFlags'] = 1
        self.t.refs[parent]['data']['m_Children'].append({'rid': new})
        if style: self.style.put(new, **style)
        return new

    def find(self, src, kind, test=lambda d, e: True):
        s = self.tree(src)
        return next((r for r in s.refs if _kind(s, r) == kind and test(s.refs[r]['data'], _data(s, r))), None)

    # ---- FM's elements
    def box(self, parent, name='', classes=(), **style):
        return self.add(parent, 'VisualElement', name, 'TeamInstructionExtraOption', self.find('TeamInstructionExtraOption', 'VisualElement'), classes, style, {'pickingMode': 0})

    def setter(self, parent, name='OlrInstruction', classes=(), **ids):
        """names with a fixed number each, for what is in it. An instance of the template can give others (instance(id=...))"""
        src = 'TacticTeamInstructionMultipleChoiceOptionButton'
        return self.add(parent, 'BindingSetter', name, src, self.find(src, 'BindingSetter'), classes, None,
                        {'ValueVariables': self.numbers(ids), 'BindFunction': []})

    @staticmethod
    def numbers(ids): return [{'m_name': k, 'm_scopeValue': {'m_serializedData': 'Int|%d|' % v}} for k, v in ids.items()]

    def sides(self, parent, inside, **style):
        """what is in it is about the one side of the game: in possession or out of it"""
        new = self.setter(parent, 'OlrSide'); _data(self.t, new)['ValueVariables'] = [
            {'m_name': 'inpossession', 'm_scopeValue': {'m_serializedData': 'Bool|%d|' % inside}}]
        if style: self.style.put(new, **style)
        return new

    def whole(self, parent, src, rid, classes=None, **style):
        """a copy of an element of FM's with all that is in it"""
        self.uid += 5000; new = _copy(self.t, self.tree(src), rid, parent, self.uid, classes); self.uid += 5000
        if any(_kind(self.t, r) == 'ComponentElement' for r in subtree(self.t, new)): raise Unexpected('its components would not come along')
        if style: self.style.put(new, **style)
        return new

    def names(self, parent, *pairs, name='', classes=()):
        """BindingRemapper: (name, path[, type number]) ..."""
        s = 'PlayerInstructionExtraOptions_8x3'; r = self.find(s, 'BindingRemapper'); one = _data(self.tree(s), r)['Mappings'][0]; out = []
        for p in pairs:
            m = copy.deepcopy(one); m['from'], m['to'], m['type'] = p[0], {'m_path': p[1]}, {'id': p[2] if len(p) > 2 else 0}; out.append(m)
        return self.add(parent, 'BindingRemapper', name, s, r, classes, None, {'Mappings': out})

    def text(self, parent, path, classes, name='', **style):
        src = 'TeamInstructionExtraOption'; r = self.find(src, 'SIText'); new = self.add(parent, 'SIText', name, src, r, classes, style)
        d = _data(self.t, new); d['TextBinding']['m_direct']['Path']['m_path'] = path; d['DebugDisplay'] = path.split('.')[-1]
        return new

    def words(self, parent, words, classes, **style):
        """fixed words (FM's text format function without values)"""
        src = 'NewsItemBubbleSpeechWidget'
        r = self.find(src, 'SIText', lambda d, e: 'aeb3536b' in str(e.get('TextBinding')))
        new = self.add(parent, 'SIText', '', src, r, classes, style); d = _data(self.t, new)
        d['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(b'\x02' + arg(STR_T, b'\x01' + vs(words.encode())) + arg(TL_T, b'\x00'))
        d['DebugDisplay'] = words; return new

    def copy_text(self, parent, src, words, classes, **style):
        """one of FM's own texts, in the player's language"""
        return self.add(parent, 'SIText', '', src, self.find(src, 'SIText', lambda d, e: e['DebugDisplay'] == words), classes, style)

    def picture(self, parent, path, **style):
        src = 'InstructionTileBaseTemplate'; r = self.find(src, 'SIImage')
        new = self.add(parent, 'SIImage', 'OlrPicture', src, r, (), style, {'ImageKind': 1}); d = _data(self.t, new)
        d['Binding']['m_kind'] = 1; d['Binding']['m_direct']['Path']['m_path'] = path; d['Binding_UxmlAttributeFlags'] = 1
        d['PlaceholderImagePath'] = ''; return new

    def button(self, parent, name, events, classes=(), **style):
        src = 'TacticTeamInstructionMultipleChoiceOptionButton'
        new = self.add(parent, 'SIButton', name, src, self.find(src, 'SIButton'), classes, style); d = _data(self.t, new)
        d['Events'] = {'m_bytes': list(events)}; d['Events_UxmlAttributeFlags'] = 1; return new

    def choices(self, parent, classes, item_class, across=False, row=None, **style):
        """FM's list of an instruction's choices, light rows: the one FM's pop-up has under "extra options".
        across: next to each other. That is a property of FM's list (ButtonsLayoutMode: 1 next to each other, 2 with more than one row).
        FM's class for it alone does nothing in game (0.11.0: the steps lay on top of each other)"""
        src = 'TeamInstructionExtraOptions_8x3'
        return self.add(parent, 'SIRadioGroup', 'OlrChoices', src, self.find(src, 'SIRadioGroup'), classes, {**inset(0.0), **outset(), **style},
                        {'RadioButtonStyle': item_class, 'DefaultIndex': -1, 'ButtonsLayout': int(across),
                         'ItemTemplate': reference(self, src, (row or (STEP_ROW if item_class == 'olr-ti-step' else TEAM_ROW))[1])})

    def state(self, parent, which, style=None):
        """FM's mark of a tactical tweak on an instruction: pending or active"""
        src = 'TeamInstructionTileTemplate_2x2'; s = self.tree(src)
        return self.add(parent, 'SIStyleSetter', which, src, _only(s.named(which), which), (), style)

    def instance(self, parent, template, name='', classes=(), swap=None, like=None, **style):
        """an instance of one of FM's templates; swap: (element number in it, FM's override record to start from, its values)"""
        alias, guid = template; t = self.t
        src, rid = like or ('TeamInstructionTileTemplate_2x2', None); s = self.tree(src)
        if rid is None: rid = next(r for r in s.refs if (s.refs[r].get('data') or {}).get('m_TemplateAlias'))
        if all(u['alias'] != alias for u in t.tt['m_Usings']):
            t.tt['m_Usings'].append({'alias': alias, 'path': guid, 'asset': {'m_FileID': 0, 'm_PathID': 0}})
            t.tt['m_Usings'].sort(key=lambda u: u['alias'])
        new = self.add(parent, None, name or alias, src, rid, classes, None, {'templateId': alias})
        d = t.refs[new]['data']; d.update({'m_TemplateAlias': alias, 'm_AttributeOverrides': [], 'm_SerializedDataOverride': []})
        if swap:
            inner, record = swap; r = copy.deepcopy(record); r['rid'] = t.rid(); r['data']['uxmlAssetId'] = inner
            t.R.append(r); t.refs[r['rid']] = r
            d['m_SerializedDataOverride'] = [{'m_ElementId': inner, 'm_ElementIdsPath': [inner], 'm_SerializedData': {'rid': r['rid']}}]
        if style: self.style.put(new, **style)
        return new

    def module(self, parent, template, number, key='ID', **style):
        """an instance of one of the modules, for the instruction with this number"""
        inner, _ = SETTER[template[0]]
        src = 'TacticGKDistroTypeOptionListBlock_4x7'; s = self.tree(src)
        r = next(x for x in s.refs if (s.refs[x].get('data') or {}).get('m_SerializedDataOverride'))
        record = copy.deepcopy(s.refs[s.refs[r]['data']['m_SerializedDataOverride'][0]['m_SerializedData']['rid']])
        record['data']['ValueVariables'] = self.numbers({key: number}); record['data']['BindFunction'] = []
        record['data']['BindFunction_UxmlAttributeFlags'] = 0
        return self.instance(parent, template, 'OlrModule', swap=(inner, record), **style)

    def choice(self, parent, src, words, which=0, icon=None, size=None, **style):
        """one of FM's buttons for a place on the pitch: which of the buttons with these words in FM's pop-up. icon: FM's picture over them"""
        s = self.tree(src)

        def says(r): return [k for k in subtree(s, r) if _kind(s, k) == 'SIText' and _data(s, k).get('DebugDisplay') == words]
        at = [r for r in s.refs if (s.refs[r].get('data') or {}).get('m_TemplateAlias') == CHOICE[0] and says(r)]
        if len(at) <= which: raise Unexpected(f'{src} has no button {words} {which}')
        own = s.refs[at[which]]['data']['m_SerializedDataOverride']        # none: the button as it is stands for this choice
        new = self.instance(parent, CHOICE, 'OlrPlace', ['olr-ti-place'], like=(src, at[which]),
                            swap=(own[0]['m_ElementId'], s.refs[own[0]['m_SerializedData']['rid']]) if own else None, **style)
        inside = new
        if icon:
            inside = self.box(new, 'OlrLane', align_items='center', flex_grow=1); _data(self.t, inside)['pickingMode'] = 1
            _data(self.t, inside)['pickingMode_UxmlAttributeFlags'] = 1
            self.box(inside, 'OlrLanePicture', [icon], width=size[0], height=size[1])
        text = self.add(inside, 'SIText', '', src, says(at[which])[0], ['body-md', 'global-text-primary', 'text-middle-center'],
                        dict(white_space='normal', margin_left=0.0, margin_right=0.0, **({} if icon else dict(flex_shrink=1, flex_grow=1))))
        return new, text

    def number_of(self, rid): return self.t.refs[rid]['data']['m_Id']

    def save(self): self.style.save(); self.t.save()


SETTER = {}          # template -> (the number of its setter, itself): filled as the modules are written, before what uses them


def opens(p):
    """what a click on FM's tile does: FM's own pop-up for the instruction, with a description of each choice"""
    s = p.tree('TeamInstructionTileTemplate_2x2')
    for r in s.R:
        d = r.get('data') or {}
        if d.get('uxmlAssetId') == 130628061 and 'Events' in d: return d['Events']['m_bytes']
    raise Unexpected('no click on the tile')


def scope(p, number=PATIENCE, **style):
    """what every module starts with: the instruction, by its number (FM's own way, from TacticSupportingRunsOptionListBlock_4x7)"""
    first = p.setter(p.root, ID=number)
    SETTER[p.t.tt['m_Name']] = (p.number_of(first), first)
    if style: p.style.put(first, **style)
    return in_scope(p, first, **style)


def in_scope(p, first, **style):
    names = p.names(first, ('TacticTeamInstruction', 'data.TacticTeamInstruction', TEAM_ID), ('teaminstructionid', 'TacticTeamInstruction.UniqueId'),
                    ('instructiontypeid', 'TacticTeamInstruction.UniqueId'))
    if style: p.style.put(names, **style)
    return names


def title(p, parent, wrap=False, **style):
    """the instruction's name, a button; FM's mark of a tactical tweak beside it. wrap: a long name takes a second line"""
    row = p.box(parent, 'OlrHead', ['row-direction-normal'], align_items='center', flex_shrink=0, **style)
    b = p.button(row, 'OlrOpen', opens(p), ['no-styling'], flex_shrink=1)
    p.text(b, 'TacticTeamInstruction.Name', NAME + ['sitext-hover-cursor'], margin_left=0.0, margin_right=0.0, white_space='normal' if wrap else 'nowrap')
    tweaked = p.state(row, 'tile-tweaked-state', dict(flex_shrink=0, margin_left=4.0))
    p.box(tweaked, 'tweak-corner-icon', ['game-concepts-tactical-tweak', 'team-instruction-tile__tweak-icon'])
    pending = p.state(row, 'tile-pending-state', dict(flex_shrink=0, margin_left=4.0))
    p.box(pending, 'tweak-pending-corner-icon', ['game-concepts-tactical-tweak-pending', 'team-instruction-tile__tweak-icon-pending'])
    return row


def chosen(p, parent, **style):
    """what is in it knows the choice that is set, as `id`"""
    r = p.names(parent, ('id', 'tactic.SelectedTeamInstructionOption'), name='OlrSet')
    if style: p.style.put(r, **style)
    return r


OPTION = 'data.TacticTeamInstructionOption.'
# A list of choices, each in its own box (styles/tactics.uss). ACROSS: next to each other
LISTED, ACROSS = ['olr-ti', 'olr-lit'], ['olr-ti-across']
ROW_HIGH = 27.0                              # a choice (tactics.uss)
SIDE_HEAD, SIDE_GROUP = ['fm-universe-20px', 'olr-side-word'], ['fm-universe-small-16px-no-wrap', 'olr-side-word']      # headings in the colour of their side of the game
THIRD, HALF, STEP = 117.0, 185.0, 57.0       # what is in one of three choices next to each other, of two, of five steps (OVERVIEW less edges, padding, gaps)


def row_of(ctx, template, start, src, path, look='body-md'):
    """one choice in a list: its name in the colour of its button (path None: nothing, a step)"""
    p = Parts(ctx, template[0], empty=True, start=start)
    root = p.add(p.root, 'BindingRoot', 'OlrChoice', src, p.find(src, 'BindingRoot'))
    return p, root, path and (lambda parent, **style: p.text(parent, path, [look, 'global-text-secondary'], **{**dict(margin_left=0.0, margin_right=0.0, white_space='nowrap'), **style}))


@wide('Team instructions: a choice in a list')
def team_row(ctx):
    p, root, name = row_of(ctx, TEAM_ROW, 1791020000, 'TeamInstructionExtraOption', OPTION + 'Name')
    name(root); p.save(); return 'its name alone'


def share_row(ctx, template, start, width):
    """a choice next to others, all as wide. Not bold when it is the one that is set: bold is an eighth wider, and there is no room"""
    p, root, name = row_of(ctx, template, start, 'TeamInstructionExtraOption', OPTION + 'Name')
    p.style.put(root, width=width); name(root, text_align='middle-center', font_style='normal'); p.save(); return f'{width:.0f} wide'


@wide('Team instructions: one of three choices next to each other')
def third_row(ctx): return share_row(ctx, THIRD_ROW, 1791004000, THIRD)


@wide('Team instructions: one of two choices next to each other')
def half_row(ctx): return share_row(ctx, HALF_ROW, 1791010000, HALF)


@wide('Team instructions: a step')
def step_row(ctx):
    p, root, _ = row_of(ctx, STEP_ROW, 1791021000, 'TeamInstructionExtraOption', None)
    p.style.put(root, width=STEP, height=16.0); p.save(); return 'no words'


# FM's pitch in the page: its frame is at most 720 high (FM's), and in that the lines lie this far from its left, right, top and bottom
# (measured in the screenshots of 0.12.0). Heights on it are shares of the pitch
CHALK_AT, FRAME = (24.2, 8.4, 55.3, 13.5), 720.0
PITCH_HIGH = FRAME - CHALK_AT[2] - CHALK_AT[3]
MEET = 0.54                                  # between the lowest press and the highest defence
ZONES = {'press': (0.20, 0.15, 3), 'defence': (0.57, 0.06, 5)}      # the first choice from the top, from one to the next, how many
PRESS_LINE, DEFENCE_LINE = (0.812, 0.604, 0.369, 1.0), (0.498, 0.663, 0.839, 1.0)
DOT = 14.0
LINE_SEEN = 0.6                              # it lies over the players: a name under it can still be read


def line_row(ctx, template, start, zone, colour):
    """a choice for one of the two lines on the pitch: nothing but the line, seen while it is the one that is set (olr-ti-line), with a
    dot at both ends, and the light between the lines: each lights its own part of it, down or up to where the two parts meet"""
    p, root, _ = row_of(ctx, template, start, 'TeamInstructionExtraOption', None)
    high = ZONES[zone][1] * PITCH_HIGH; p.style.put(root, height=high)

    def part(parent, **b):
        b = p.box(parent, 'OlrMark', position='absolute', **b); d = _data(p.t, b); d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1
        return b
    line = part(root, left=DOT / 2, right=DOT / 2, top=high / 2, height=0.0, visibility='visible')
    p.t.refs[line]['data']['m_Classes'] = ['olr-ti-line']
    part(line, left=0.0, right=0.0, height=900.0, background_color=(*PRESS_LINE[:3], 0.10), **({'top': 0.0} if zone == 'press' else {'bottom': 0.0}))
    part(line, left=0.0, right=0.0, top=-1.0, height=2.0, background_color=(*colour[:3], LINE_SEEN))
    for end in ('left', 'right'):
        part(line, top=-DOT / 2, width=DOT, height=DOT, background_color=colour, **{end: -DOT / 2}, **around(2.0, (0.059, 0.086, 0.118, 1.0), DOT / 2))
    p.save(); return 'a line, seen while it is set'


@wide('Team instructions: where the press begins, a line on the pitch')
def press_row(ctx): return line_row(ctx, PRESS_ROW, 1791011000, 'press', PRESS_LINE)


@wide('Team instructions: where the defence stands, a line on the pitch')
def defence_row(ctx): return line_row(ctx, LINE_ROW, 1791005000, 'defence', DEFENCE_LINE)


def unpicked(p, r):
    """the mouse goes through it"""
    d = _data(p.t, r); d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1; return r


def lines(p, parent):
    """over FM's pitch, out of possession: FM's lists for Line of Engagement and Defensive Line a second time, unseen and out of the mouse's
    way (visibility), for the line of the choice that is set. So the lines move with the choices, and nothing has to look"""
    left, right, top, bottom = CHALK_AT
    over = unpicked(p, p.box(parent, 'OlrLines', position='absolute', left=left - DOT / 2, right=right - DOT / 2, top=0.0, bottom=0.0, max_height=FRAME, visibility='hidden'))
    for number, zone, row in ((ENGAGEMENT, 'press', PRESS_ROW), (LINE, 'defence', LINE_ROW)):
        first, step, count = ZONES[zone]; mine = 0.0 if zone == 'press' else MEET
        part = unpicked(p, p.box(over, 'OlrHalf', position='absolute', left=0.0, right=0.0, overflow='hidden', top=top + mine * PITCH_HIGH,
                                 height=(MEET if zone == 'press' else 1.0 - MEET) * PITCH_HIGH))
        s = in_scope(p, unpicked(p, p.setter(part, 'OlrLine', ID=number))); unpicked(p, s)
        p.choices(s, ['olr-ti', 'olr-ti-zones'], 'olr-ti-unseen', row=row, position='absolute', left=0.0, right=0.0,
                  top=(first - step / 2 - mine) * PITCH_HIGH, height=count * step * PITCH_HIGH)


# ---------------------------------------------------------------- the modules
def set_picture(p, parent, size, **style):
    """FM's picture of the choice that is set, in the middle of its room"""
    return p.picture(chosen(p, parent, **{**dict(flex_shrink=0, align_items='center', justify_content='center'), **style}), OPTION + 'OptionImage',
                     width=size[0], height=size[1])


def named(p, s, picture=(58.0, 44.0), space=8.0, key=None, **style):
    """the top of an instruction: its picture, its name beside that; key: the colour of its line on the pitch"""
    head = p.box(s, 'OlrTop', ['row-direction-normal'], align_items='center', height=picture[1] + 4.0, flex_shrink=0, margin_bottom=5.0, **style)
    set_picture(p, head, picture, width=picture[0], margin_right=space)
    if key: p.box(head, 'OlrKey', width=18.0, height=4.0, flex_shrink=0, margin_right=8.0, background_color=key, **{'border_%s_radius' % c: 2.0 for c in CORNERS})
    room = p.box(head, 'OlrNamed', **EVEN); title(p, room, wrap=True); return head


WORDS_SIDE = 9.0                              # beside the words of a choice as wide as its words, with the 3 of tactics.uss


@wide('Team instructions: a choice next to others, as wide as its words')
def wide_row(ctx):
    p, root, name = row_of(ctx, WIDE_ROW, 1791023000, 'TeamInstructionExtraOption', OPTION + 'Name')
    p.style.put(root, padding_left=WORDS_SIDE - 3.0, padding_right=WORDS_SIDE - 3.0)
    name(root, text_align='middle-center', font_style='normal'); p.save(); return f'{WORDS_SIDE:.0f} beside its words'


def set_here(p, parent, number, name='OlrPart'):
    """an instruction written where it stands"""
    first = p.setter(parent, name, ID=number); p.style.put(first, flex_shrink=0); return in_scope(p, first)


# What makes the tactic more or less intense by FM's own words (press, tempo, tackling): the plugin finds these by name and marks
# each choice of theirs with an arrow (IntensityMarks.cs), and counts them beside the side's name over the pitch (OlrIntensity)
LOADS = {TEMPO: 'OlrTempo', PRESS: 'OlrTriggerPress', DEFEND_CHANGE: 'OlrDefensiveTransition', TACKLING: 'OlrTackling'}


def listed(p, parent, number):
    s = set_here(p, parent, number); named(p, s); p.choices(s, LISTED, 'olr-ti-o')


def large(p, parent, number, key=None, down=False):
    """down: FM's list goes from low to high; the highest first, as on the pitch"""
    s = set_here(p, parent, number, LOADS.get(number, 'OlrPart')); named(p, s, (90.0, 56.0), 14.0, key); p.choices(s, [*LISTED, 'olr-ti-large', *(['olr-ti-zones'] if down else [])], 'olr-ti-o')


def words(p, parent, number, row=None):
    """its choices next to each other"""
    s = set_here(p, parent, number); named(p, s); p.choices(s, [*LISTED, *ACROSS], 'olr-ti-o', across=True, row=row or THIRD_ROW)


def steps(p, parent, number):
    s = set_here(p, parent, number, LOADS.get(number, 'OlrPart')); row = p.box(s, 'OlrSteps', ['row-direction-normal'], align_items='center')
    set_picture(p, row, (58.0, 44.0), width=58.0, margin_right=8.0)
    right = p.box(row, 'OlrBeside', **EVEN); head = p.box(right, 'OlrStepsHead', ['row-direction-normal'], align_items='center', justify_content='space-between')
    title(p, head)
    p.text(chosen(p, head, flex_shrink=0), OPTION + 'Name', ['body-md-strong', 'olr-side-word'], margin_left=8.0, margin_right=0.0, white_space='nowrap')
    p.choices(right, [*LISTED, *ACROSS], 'olr-ti-step', across=True, margin_top=7.0)


# ---------------------------------------------------------------- places on a pitch
ICONS = 'tactic_icons-team-instructions-in-possession-progression-'
RUNS = ICONS + 'supporting-runs-var-'
THROUGH_LIST, RUNS_LIST = 'TacticProgressThroughOptionListBlock_4x7', 'TacticSupportingRunsOptionListBlock_4x7'
GAP = 4.0


def lanes(p, parent, src, number, sides, both, which, name=None):
    """an instruction for a side of the pitch: the sides next to each other, then both, then none (Balanced). name: ours, where FM has
    the same for two of them (Overlap and Underlap are both "Supporting Runs")"""
    s = set_here(p, parent, number)
    if name: p.words(p.button(s, 'OlrOpen', opens(p), ['no-styling'], align_items='flex-start'), name, NAME + ['sitext-hover-cursor'], margin_left=0.0, margin_right=0.0)
    else: title(p, s)
    row = p.box(s, 'OlrSides', ['row-direction-normal'], margin_top=5.0, height=58.0, flex_shrink=0)
    for n, (words_, icon) in enumerate(sides):
        p.choice(row, src, words_, which, icon, (46.0, 27.0), flex_grow=1, flex_shrink=1, flex_basis=0.0, margin_right=GAP if n < len(sides) - 1 else 0.0)
    p.choice(s, src, both, 0, height=ROW_HIGH, margin_top=GAP, flex_shrink=0)
    p.choice(s, src, 'Balanced', which, height=ROW_HIGH, margin_top=GAP, flex_shrink=0)


def through(p, parent): lanes(p, parent, THROUGH_LIST, THROUGH, [('Left', ICONS + 'progress-through-left-flank'), ('Middle', ICONS + 'progress-through-central'),
                                                                  ('Right', ICONS + 'progress-through-right-flank')], 'Both Flanks', 0)
def overlaps(p, parent): lanes(p, parent, RUNS_LIST, OVERLAP, [('Left', RUNS + 'overlap-left'), ('Right', RUNS + 'overlap-right')], 'Overlap Both Flanks', 0, 'Overlaps')
def underlaps(p, parent): lanes(p, parent, RUNS_LIST, UNDERLAP, [('Left', RUNS + 'underlap-left'), ('Right', RUNS + 'underlap-right')], 'Underlap Both Flanks', 1, 'Underlaps')


KEEPER_HIGH = 184.0
# FM's words, which of its two buttons with them; the middle of it across the pitch (a share), its top, its width
TARGETS = [('Over Opposition Defence', 0, .5, 7, 190), ('Target Forward', 0, .5, 37, 124), ('Flanks', 0, .14, 67, 58), ('Flanks', 1, .86, 67, 58), ('Playmaker', 0, .5, 67, 92),
           ('Full-Backs', 0, .2, 101, 86), ('Full-Backs', 1, .8, 101, 86), ('Centre-Backs', 0, .5, 132, 112)]


def keeper(p, parent):
    """GK Distribution on a pitch: the keeper at the foot, the goal played at on top; Balanced (nowhere in particular) beside the name"""
    src = 'TacticGKDistroTypeOptionListBlock_4x7'
    s = set_here(p, parent, GK_TARGET)
    head = p.box(s, 'OlrKeeperHead', ['row-direction-normal'], align_items='center', justify_content='space-between', height=26.0, flex_shrink=0)
    title(p, head); p.choice(head, src, 'Balanced', width=84.0, height=26.0, flex_shrink=0)
    pitch = p.box(s, 'OlrKeeperPitch', ['olr-turf'], margin_top=5.0, width=COLUMN - 30.0, height=KEEPER_HIGH, align_self='center', flex_shrink=0, overflow='hidden', **around(1.5, CHALK, 4.0))
    wide_ = COLUMN - 2 * 14.0 - 2.0 - 3.0                      # within the lines
    line = lambda x, y, w, h, **b: p.box(pitch, 'OlrChalk', position='absolute', left=x, top=y, width=w, height=h, **b)
    line(0.0, KEEPER_HIGH / 2 - 2.0, wide_, 1.5, background_color=CHALK)
    for y in (-2.0, KEEPER_HIGH - 41.0): line(wide_ * .28, y, wide_ * .44, 40.0, **around(1.5, CHALK))
    line(wide_ / 2 - 5.0, 165.0, 10.0, 10.0, background_color=(0.94, 0.96, 0.98, 1.0), **around(0.0, CHALK, 5.0))
    for words_, which, x, y, w in TARGETS:
        new, text = p.choice(pitch, src, words_, which, position='absolute', left=min(max(x * wide_ - w / 2, 3.0), wide_ - w - 3.0), top=float(y), width=float(w), height=27.0)
        p.style.put(text, white_space='nowrap')


# ---------------------------------------------------------------- the two sides of the page
CARD_CLASS = ['layout-block-base-container-compact']
HOW, COLUMN, OVERVIEW, BETWEEN = 304.0, 257.0, 426.0, 12.0       # the team's figures; three columns; the fourth; the room between them
COLUMNS = 1549.0                                                # beside the pitch, with his list of pages at the left


def card(p, parent, words_, row=True, head=SIDE_HEAD, **style):
    """a panel with its heading; returns where its instructions go"""
    c = p.box(parent, 'OlrCard', CARD_CLASS, align_items='stretch', align_self='auto', **{**inset(10.0, 14.0), **style})
    p.words(c, words_, head, margin_left=0.0, flex_shrink=0)
    return p.box(c, 'OlrCardBody', ['row-direction-normal'] if row else [], flex_grow=1, flex_shrink=1, flex_basis=0.0, margin_top=4.0)


def column(p, page, heading, width, gap, parts, last=False):
    """instructions under each other, each as high as it is; on a lower screen the room between them goes first"""
    c = card(p, page, heading, row=False, flex_grow=1, flex_shrink=1, flex_basis=width, min_width=0.0, margin_right=0.0 if last else BETWEEN)
    for n, part in enumerate(parts):
        if n: p.box(c, 'OlrGap', height=gap, flex_shrink=1)
        part(p, c)


def these(do, *numbers, **more): return [lambda p, c, n=n: do(p, c, n, **more) for n in numbers]


def side_page(p, name):
    """the first place in it is for the team's figures (TeamFigures.cs makes it as wide as HOW); without them the columns take the room"""
    page = p.box(p.root, name, ['row-direction-normal'], flex_grow=1); p.box(page, 'OlrTeamFigures', width=0.0, flex_shrink=0); return page


@wide('Team instructions: In Possession')
def in_panel(ctx):
    p = Parts(ctx, IN[0], empty=True, start=1791006000); page = side_page(p, 'OlrInPossession')
    column(p, page, 'Final Third', COLUMN, 18.0, these(listed, PATIENCE, SHOTS, CROSSING, DRIBBLING))
    column(p, page, 'Progression', COLUMN, 18.0, [through, overlaps, underlaps, *these(listed, RECEPTION)])
    column(p, page, 'Buildup', COLUMN, 16.0, [*these(listed, BUILD_UP, GOAL_KICKS, GK_SPEED), keeper])
    column(p, page, 'Overview', OVERVIEW, 30.0, [*these(steps, DIRECTNESS, TEMPO, WIDTH), *these(words, ATTACK_CHANGE), *these(words, FREEDOM, row=WIDE_ROW), *these(words, TIME), *these(words, SET_PIECES, row=HALF_ROW)], last=True)
    p.save(); return '18 instructions'


@wide('Team instructions: Out of Possession')
def out_panel(ctx):
    p = Parts(ctx, OUT[0], empty=True, start=1791007000); page = side_page(p, 'OlrOutOfPossession')
    third = (COLUMNS - HOW - 3 * BETWEEN) / 3
    column(p, page, 'Where You Defend', third, 24.0, [*these(large, ENGAGEMENT, key=PRESS_LINE, down=True), *these(large, LINE, key=DEFENCE_LINE, down=True), *these(large, BEHAVIOUR)])
    column(p, page, 'Pressing', third, 24.0, [*these(large, PRESS, down=True), *these(large, TRAP, DEFEND_CHANGE)])
    column(p, page, 'Defending', third, 24.0, these(large, TACKLING, CROSS, PREVENT), last=True)
    p.save(); return '9 instructions'


@wide('Team instructions: the page')
def team_page(ctx):
    """FM's grid of two tiles gives way to the two themselves, side by side; and in the second FM's scrolling list of tiles to our
    two sides. FM makes a side when it is first asked for. The list's own heading (the side, and which third to show first) goes:
    the first is on the button over the pitch, and the second is the cards' order now."""
    p = Parts(ctx, 'TacticalPlannerTeamInstructions', start=1791008000)
    t = p.t; grid = _only(t.named('TeamInstructionsTabGrid'), 'grid'); at = t.refs[grid]['data']['m_Parent']['rid']
    p.empty(at)
    page = p.names(at, ('isonmainscreen', 'const.False'), name='OlrTeamInstructions', classes=['flex-grow-class', 'row-direction-normal'])
    s = 'TacticalPlannerPitchHeaderSimplified'             # it has a switch on `inpossession`: first what it shows when that is false
    sides = lambda q, parent, name, classes=(): q.add(parent, 'BindableSwitchElement', name, s, _only(q.tree(s).named('PossessionText'), 'switch'), classes)
    left = p.box(page, 'OlrPitchSide', width=476.0, flex_shrink=0, margin_right=12.0)
    p.instance(left, PITCH, 'OlrPitch', flex_grow=1)
    over = unpicked(p, sides(p, left, 'OlrLinesSwitch')); p.style.put(over, position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0, visibility='hidden')
    lines(p, unpicked(p, p.box(over, 'OlrLinesOut', flex_grow=1))); unpicked(p, p.box(over, 'OlrLinesIn'))
    p.instance(page, PANEL, 'OlrPanel', **EVEN)
    q = Parts(ctx, PANEL[0], start=1791009000); t = q.t
    head = _only(t.named('team-instruction-header'), 'heading'); body = _only(t.named('Body'), 'list'); hold = t.refs[body]['data']['m_Parent']['rid']
    if t.refs[head]['data']['m_Parent']['rid'] != hold: raise Unexpected('heading elsewhere')
    q.empty(hold)
    both = sides(q, hold, 'OlrSides', ['flex-grow-class'])
    q.instance(both, OUT, 'OlrOut', ['flex-grow-class', 'olr-out']); q.instance(both, IN, 'OlrIn', ['flex-grow-class', 'olr-in'])
    p.save(); q.save()
    r = Parts(ctx, 'TacticalPlannerTeamInstructionsPitchHeader', start=1791009500)
    for k, c in (('IP', 'olr-in'), ('OOP', 'olr-out')): r.t.refs[_only(r.t.named(k), 'button')]['data']['m_Classes'].append(c)
    r.box(_only(r.t.named('RHS'), 'the room beside them'), 'OlrIntensity', ['row-direction-normal'], align_items='center', flex_shrink=0)
    r.save(); return 'pitch and instructions side by side'



# ---------------------------------------------------------------- a player's instructions
P = 'PlayerInstruction'
P_OPTION = 'data.TacticPlayerInstructionOption.'
CARD_NO_GRID = ('FigmaBaseCardNoGridTemplate', '01b67499cbc04af7a009b2d9d78f0c8c')
WHO_WIDE, THEME, BESIDE = 326.0, 212.0, 16.0      # the player; a column of instructions, the room between two
OUT_WIDE, PLAYER_HIGH = 378.0, 698.0              # the instructions out of possession (its name and FM's two buttons in one row); what is in the card under its title bar
PICTURE = 26.0                                   # an instruction's picture, before its name
SIDES = {True: ('In Possession', 'game-concepts-in-possession_small', (0.090, 0.176, 0.184, 1.0), (0.133, 0.384, 0.373, 1.0)),
         False: ('Out of Possession', 'game-concepts-out-of-possession_small', (0.169, 0.141, 0.122, 1.0), (0.467, 0.325, 0.227, 1.0))}      # its name, FM's sign, the colour of its band and of the line under it
SLOT, SLOT_GAP = 108.0, 9.0                      # an instruction of three choices, and the room under it
BAND = 52.0                                      # the band with a side's name and "Apply to"
PHASE_HIGH = 84.0                                # the name's row in it, and the role's under the band


def option_row(ctx, template, start):
    """FM's own row for a choice has its description, pros and cons and a badge with it; those stay in FM's pop-up"""
    p, root, _ = row_of(ctx, template, start, 'PlayerInstructionExtraOption', P_OPTION + 'Name')
    t = p.tree('PlayerInstructionOption')
    one = next(e for e in (r.get('data') or {} for r in t.R) if 'Parameters' in e and e['Parameters'][0]['name'] == 'option')
    _data(p.t, root)['Parameters'] = copy.deepcopy(one['Parameters'])
    p.text(p.names(root, ('playerinstructionoptionid', 'option.PropertyValue')), P_OPTION + 'Name', ['body-md', 'global-text-secondary', 'olr-pi-word'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
    p.save(); return 'its name alone'


@wide('Player instructions: one choice')
def single_row(ctx): return option_row(ctx, OPTION_ROW, 1791012000)


def player_module(ctx, template, start, target=False, picture=True):
    p = Parts(ctx, template[0], empty=True, start=start)
    first = p.setter(p.root, playerinstructiongroupid=P_RUNS); SETTER[template[0]] = (p.number_of(first), first)
    row = p.box(first, 'OlrHead', ['row-direction-normal'], align_items='center', height=24.0, flex_shrink=0)
    # What the role or the place in the formation settles has a padlock where the others have their picture, so that a look down the
    # left edge tells which are open (owner, 23 Dec: "it should be clearer which instructions can't be selected")
    src = P + 'ExtraOptions_8x3'; locked = _only(p.tree(src).named('locked-info-visible'), 'lock'); first_ = dict(width=PICTURE, height=24.0, margin_right=4.0, flex_shrink=0, align_items='center', justify_content='center')
    p.box(p.add(row, 'SIVisible', 'OlrLocked', src, locked, (), first_), 'OlrPadlock', ['ui-concepts-padlock-closed_small'])
    if picture:
        open_ = p.add(row, 'SIVisible', 'OlrUnlocked', src, locked, (), first_, {'InvertDirectBinding': 1})
        p.picture(p.names(open_, ('playerinstructionoptionid', 'Tactic.SelectedPlayerInstruction'), name='OlrSet'), P_OPTION + 'OptionImage', width=PICTURE, height=24.0)
    tile = P + 'GroupTileBase_2x2'; s = p.tree(tile)
    click = next(d['Events']['m_bytes'] for d in (r.get('data') or {} for r in s.R) if d.get('uxmlAssetId') == 130628061 and 'Events' in d)
    p.text(p.button(row, 'OlrOpen', click, ['no-styling']), 'data.TacticPlayerInstructionGroup.Name', NAME + ['sitext-hover-cursor'],
           margin_left=0.0, margin_right=0.0, white_space='nowrap')
    for name, icon in (('tile-tweaked-state', 'game-concepts-tactical-tweak'), ('tile-pending-state', 'game-concepts-tactical-tweak-pending')):
        mark = p.add(row, 'SIStyleSetter', name, tile, _only(s.named(name), name), (), dict(flex_shrink=0, margin_left=4.0))
        p.box(mark, 'tweak-corner-icon' if 'tweaked' in name else 'tweak-pending-corner-icon', [icon, 'player-instruction-tile__tweak-icon'])
    # and its choices have no box: what is in a box can be pressed (tactics.uss, :disabled)
    body = p.add(first, 'SIEnabled', 'OlrFree', P + 'ExtraOptions_8x3', p.find(P + 'ExtraOptions_8x3', 'SIEnabled'), ['row-direction-normal'], dict(align_items='flex-start', margin_top=3.0))
    free = p.box(body, 'OlrPlayerBody', **EVEN)
    block = P + 'OptionsBlock_4x7'
    # KeepSelectionOnRefresh: the card changes its player in place, and FM's list, when it gets other choices before it hears what is
    # set, looks up what was set last and WRITES that into the tactic: the last player's choice into this one's. With this on it
    # finds the same place in the list first, and then there is nothing to write (SIRadioGroup.OnItemsChanged and SelectValue).
    p.add(free, 'SIRadioGroup', 'OlrChoices', block, p.find(block, 'SIRadioGroup'), [*LISTED, 'olr-ti-small'], {**inset(0.0), **outset()},
          {'RadioButtonStyle': 'olr-ti-o', 'DisabledRadioButtonCheckmarkStyle': '', 'KeepSelectionOnRefresh': 1, 'ItemTemplate': reference(p, src, OPTION_ROW[1])})
    if target:
        extra = p.whole(free, block, _only(p.tree(block).named('extra-data'), 'who'), margin_top=4.0)
        p.style.put(p.t.children(extra)[0], width=TARGET_WIDE)
    p.save(); return 'with who it is' if target else 'one template'


def reference(p, src, guid):
    r = copy.deepcopy(_data(p.tree(src), p.find(src, 'SIRadioGroup'))['ItemTemplate']); r['m_AssetGUID'] = guid; return r


@wide('Player instructions: an instruction with its picture and its choices')
def player_one(ctx): return player_module(ctx, PLAYER, 1791013000)


@wide('Player instructions: an instruction FM has no picture for')
def player_plain(ctx): return player_module(ctx, PLAIN, 1791022000, picture=False)


@wide('Player instructions: Marking Target')
def player_target(ctx): return player_module(ctx, TARGET, 1791014000, target=True)


TYPES = dict(position=910512747, person=1145176065, team=1145176088)             # FM's numbers of the kinds of thing


def player_scope(p, parent, **style):
    """who plays where, as FM's block for the player has it"""
    r = p.names(parent, ('position', 'tactic.PositionFromTeamSelectionIndex', TYPES['position']), ('person', 'position.Player', TYPES['person']),
                ('team', 'tactic.team', TYPES['team']), ('player', 'person'), ('rolemask', 'Position.PositionRole'))
    if style: p.style.put(r, **style)
    return r


BLOCK = P + 'SelectedPlayerBlock_4x6'


def either(p, parent, name='OlrHasPlayer', **style):
    """two things: the first where nobody plays there, the second with the player"""
    return p.add(parent, 'BindableSwitchElement', name, BLOCK, _only(p.tree(BLOCK).named('HasPlayerSwitch'), 'switch'), (), style)


def in_block(p, words):
    """the element of FM's block that shows these words"""
    s = p.tree(BLOCK); return next(r for r in s.refs if _kind(s, r) == 'SIText' and _data(s, r).get('DebugDisplay') == words)


@wide('Player instructions: who')
def who(ctx):
    p = Parts(ctx, WHO[0], empty=True, start=1791016000); s = p.tree(BLOCK)
    top = player_scope(p, p.sides(p.root, True, flex_grow=1), flex_grow=1)
    p.whole(top, BLOCK, next(r for r in s.children(s.children(next(r for r in s.refs if _kind(s, r) == 'UXML'))[0]) if s.refs[r]['data'].get('m_TemplateAlias')))      # which position
    two = either(p, top, 'OlrWhoSwitch', margin_top=12.0, margin_bottom=12.0, min_height=58.0, flex_shrink=0)
    p.copy_text(two, BLOCK, 'No Player Selected', ['body-sm-strong', 'global-text-primary'], margin_top=18.0, margin_left=0.0)
    row = p.box(two, 'OlrWho', ['row-direction-normal'], align_items='center', min_height=58.0)
    p.whole(row, BLOCK, _only(s.named('thumbnails-alt-person-picture'), 'face'), flex_shrink=0)
    p.whole(row, BLOCK, _only(s.named('ShowPCReportTooltip'), 'hover icon'), flex_shrink=0)
    beside = p.box(row, 'OlrNamed', margin_left=4.0, justify_content='center', **EVEN)            # the name, and under it how well the role suits
    name = p.whole(beside, BLOCK, next(r for r in s.refs if _kind(s, r) == 'PluginContextMenuBindings'))
    p.style.put(name, width=NAME_WIDE, flex_shrink=0)
    for r in subtree(p.t, name):
        if _kind(p.t, r) == 'SIButton': p.t.refs[r]['data']['m_Classes'] = ['no-styling']; p.style.put(r, width=NAME_WIDE, align_items='flex-start')
        if _kind(p.t, r) == 'SIText':
            p.t.refs[r]['data']['m_Classes'] = [*BIG, 'sitext-hover-cursor']
            p.style.put(r, width=NAME_WIDE, white_space='normal', margin_left=0.0, margin_right=0.0)
    stars = p.names(beside, ('rolemask', 'position.PositionRole'), ('positionmask', 'position.Position'), ('starrating', 'tactic.PlayerContextRoleAbility'), name='OlrStars')
    t_ = p.t.refs[stars]['data']['m_Classes']; t_.append('row-direction-normal'); p.style.put(stars, align_items='center')
    p.whole(stars, BLOCK, next(r for r in s.refs if (s.refs[r].get('data') or {}).get('m_TemplateAlias') == 'stats-star-ratings'))
    p.whole(stars, BLOCK, in_block(p, 'Role Ability'), margin_right=0.0)
    p.box(top, 'OlrPlayerData', border_top_width=1.0, border_top_color=EDGE, padding_top=8.0, **EVEN)
    p.save(); return 'position, player, data'


NAME_WIDE = 216.0
PHASE = (BLOCK, 'ceb0bc895bda62a4195caaf3ea756548')
THEMES = [('Movement', [P_RUNS, P_FREEDOM, P_WIDTH]), ('In the Box', [P_BOX_SIDE, P_BOX_DEPTH, P_SHOOT]), ('On the Ball', [P_DRIBBLE_WAY, P_DRIBBLE, P_HOLD_UP]),
          ('Passing and Crossing', [P_RISK, P_PASS, P_CROSS_FROM, P_CROSS])]
WITHOUT = [('Defending', [P_PRESS, P_TACKLE, P_MARK, P_TARGET])]
SPECIAL = {P_TARGET: TARGET, P_BOX_SIDE: PLAIN, P_BOX_DEPTH: PLAIN, P_CROSS: PLAIN}
IN_WIDE = 4 * THEME + 3 * BESIDE + 2 * 16.0 + 2.0
PLAYER_WIDE = 2 * 16.0 + WHO_WIDE + IN_WIDE + OUT_WIDE + 2 * 12.0
TARGET_WIDE = OUT_WIDE - 34.0                 # the list of who to mark


def side_class(inside): return 'olr-in' if inside else 'olr-out'


def side_card(p, parent, inside, under=0.0, **style):
    """a card for one side of the game: the band at its top in the side's colour, with FM's sign for it and its name; returns the card and
    the room under the band, which begins `under` further down"""
    words_, sign, colour, line = SIDES[inside]
    side = p.sides(parent, inside, **style); p.t.refs[side]['data']['m_Classes'] = [side_class(inside)]
    c = p.box(side, 'OlrCard', CARD_CLASS, align_items='stretch', align_self='auto', flex_grow=1, **inset(0.0))
    band = p.box(c, 'OlrBand', height=BAND, flex_shrink=0, background_color=colour, border_bottom_width=2.0, border_bottom_color=line, **inset(10.0, 16.0),
                 **{'border_%s_radius' % k: 5.0 for k in CORNERS[:2]})
    row = p.box(band, 'OlrBandName', ['row-direction-normal'], align_items='center', height=30.0, flex_shrink=0)
    p.box(row, 'OlrSign', [sign], width=22.0, height=22.0, flex_shrink=0, margin_right=8.0); p.words(row, words_, BIG, margin_left=0.0, margin_right=0.0, white_space='nowrap')
    return c, p.box(c, 'OlrCardBody', ['row-direction-normal'], **{**inset(12.0, 16.0), 'padding_top': 12.0 + under}, **EVEN)


def theme(p, row, heading, numbers, last):
    """instructions of one kind under each other. Each has the height of three choices, so that the rows of all columns are in line; what
    is higher comes last in its column"""
    c = p.box(row, 'OlrTheme', width=THEME if heading != 'Defending' else OUT_WIDE - 34.0, flex_shrink=0, margin_right=0.0 if last else BESIDE)
    p.words(c, heading, SIDE_GROUP, margin_left=0.0, margin_right=0.0, flex_shrink=0)
    p.box(c, 'OlrRule', height=1.0, flex_shrink=0, margin_top=2.0, margin_bottom=8.0, background_color=EDGE)
    for n in numbers:
        if n != numbers[0]: p.box(c, 'OlrGap', height=SLOT_GAP, flex_shrink=0)
        p.module(c, SPECIAL.get(n, PLAYER), n, 'playerinstructiongroupid', flex_shrink=0, min_height=SLOT)


def in_card(p, card_, wide_, high, nobody, somebody):
    """what is in a player's card, `wide_` by `high`, and the row in the card's own title bar, which says whose card it is"""
    page = player_scope(p, p.sides(card_, True, width=wide_, height=high, flex_grow=0, flex_shrink=0), **EVEN)
    head = p.box(page, 'OlrPlayerHead', ['row-direction-normal'], align_items='center', height=HEAD_HIGH, margin_top=-HEAD_UP, margin_left=16.0, margin_right=16.0, flex_shrink=0)
    _data(p.t, head)['pickingMode'] = 1; _data(p.t, head)['pickingMode_UxmlAttributeFlags'] = 1
    two = either(p, head)
    p.words(two, nobody, BIG, margin_left=0.0)
    named = p.box(two, 'OlrFor', ['row-direction-normal'], align_items='center')
    p.words(named, somebody, BIG, margin_left=0.0, margin_right=0.0, white_space='nowrap')
    p.text(named, 'person.name', BIG, margin_left=5.0, margin_right=0.0, white_space='nowrap')
    return page, head


CLOSE = bytes((1, 1, 1, 1, 1, 5, 0, 0, 0, 170, 9, 149, 9, 1))       # the message of the cross in every card (buttons-controls-close-default)


def ways_out(p, head):
    """Two buttons at the right of the bar, and no cross (owner, 23 Dec: a cross and Done did the same, and he presses the screen behind).
    Done keeps what was chosen, as the screen behind does: FM's own message for "close this card". Cancel puts everything back first:
    CardCancel.cs does that, and shows the button, so that without the plugin there is no button that does nothing."""
    size = dict(width=96.0, height=30.0, flex_shrink=0, align_items='center', justify_content='center')
    for name, words_, message, look in (('OlrCancel', 'Cancel', b'', []), ('OlrDone', 'Done', CLOSE, ['olr-yes'])):
        b = p.button(head, name, message, ['buttons-controls-pc-default--active-true', *look], **size, **outset(margin_left=10.0), **inset(0.0), **(dict(visibility='hidden') if not message else {}))
        p.words(b, words_, ['body-md-strong', 'global-text-primary', 'sitext-hover-cursor'], margin_left=0.0, margin_right=0.0, white_space='nowrap')


@wide('Player instructions: both sides of the game on one card')
def player_card(ctx):
    """FM's card had a tab for each side, and a tile for each instruction that showed its value and opened a pop-up to change it. The
    card stays FM's (what opens and closes it, its bar and its cross); in it are the player at the left and every instruction with
    its choices in view, one click each. An instruction's name still opens FM's pop-up."""
    p = Parts(ctx, P + 'sCard', start=1791018000); t = p.t
    switch = _only([r for r in t.refs if _kind(t, r) == 'BindableSwitchElement'], 'switch'); phone = t.children(switch)[1]
    old = t.children(switch)[0]; at = t.refs[switch]['data']['m_Children']
    p.empty(switch, [old])
    first = _data(t, _only(t.named('OptionalsDefaulter'), 'values'))['ValueVariables']
    first.append({'m_name': 'isfullscreencard', 'm_scopeValue': {'m_serializedData': 'Bool|0|'}})
    # The card itself takes the whole screen (its shade is as large as it is) and shrinks its frame to what is in it, so the size is on
    # what is in it. With the size on the card (0.11.0), all of it lay on top of itself in a frame as high as the title bar.
    new = p.instance(switch, CARD_NO_GRID, 'OlrPlayerCard', ['base-template-grow'])
    kids = t.refs[switch]['data']['m_Children']; kids.insert(0, kids.pop())
    page, head = in_card(p, new, PLAYER_WIDE, PLAYER_HIGH, 'Player Instructions', 'Instructions for')
    p.instance(head, UNDO, 'OlrUndo', flex_grow=1); ways_out(p, head)
    body = p.box(page, 'OlrPlayer', ['row-direction-normal'], margin_left=16.0, margin_right=16.0, margin_bottom=16.0, margin_top=4.0, **EVEN)
    p.instance(p.box(body, 'OlrCard', CARD_CLASS, align_items='stretch', align_self='auto', width=WHO_WIDE, flex_shrink=0, margin_right=12.0, **inset(12.0, 14.0)),
               WHO, 'OlrWho', flex_grow=1)
    for inside, themes in ((True, THEMES), (False, WITHOUT)):
        c, row = side_card(p, body, inside, 10.0 + PHASE_HIGH - BAND, **(dict(width=IN_WIDE, flex_shrink=0, margin_right=12.0) if inside else dict(width=OUT_WIDE, flex_shrink=0)))
        for heading, numbers in themes: theme(p, row, heading, numbers, heading == themes[-1][0])
        p.instance(c, PHASE, 'OlrRole', position='absolute', left=16.0, right=16.0, top=10.0, height=PHASE_HIGH)     # last, so that it lies over the room under the band
    p.save(); return '17 instructions on one card'


HEAD_HIGH, HEAD_UP = 36.0, 28.0          # 0.12.0 in game: FM's bar is 32 high over the card's content; 36 up, the title lay on the card's edge
UNDO = ('TacticsPlayerInstructionsExtraButtons', 'e79cbb7d3e802674ca5fb72628f289cb')


# ---------------------------------------------------------------- the bar over Team Shape and Team Instructions
@wide('Tactics: what the tactic asks of the team in words, beside the tabs')
def header(ctx):
    """FM shows how intense, complex and well known the tactic is as rings and bars alone. Intensity and Tactical Understanding get
    FM's word for them, Complexity its figure (FM has no word for it). They move to the row of the tabs, and what you do (Advice,
    Undo, Quick Pick) up beside the tactic, its style and its mentality."""
    p = Parts(ctx, 'TacticalPlannerHeader', start=1791024000); t = p.t
    of = lambda r: t.refs[r]['data']['m_Parent']['rid']

    def up(r, kind):
        while _kind(t, r) != kind: r = of(r)
        return r
    gauge = lambda alias, path: next(r for r in t.refs if (t.refs[r].get('data') or {}).get('m_TemplateAlias') == alias
                                     and path in str(_data(t, up(r, 'BindingRemapper'))['Mappings']))
    ring = next(r for r in t.refs if _kind(t, r) == 'SIRadialGauge')
    said = dict(margin_left=6.0, margin_right=0.0, white_space='nowrap')
    p.add(of(ring), 'SIText', '', 'TacticsIntensityTooltip', p.find('TacticsIntensityTooltip', 'SIText', lambda d, e: e.get('DebugDisplay') == 'Very High'),
          ['body-md-strong', 'global-text-primary', 'sitext-hover-cursor'], said)
    path = 'tactic.TacticalEffectiveness.TacticalUnderstanding.TacticalComplexity.OverallEffectiveness'
    hard = gauge('TacticalEffectivenessPercentageGauge', path)
    text = p.words(of(hard), '-', ['body-md-strong', 'global-text-primary', 'sitext-hover-cursor'], **said)
    _data(t, text)['TextBinding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = \
        list(text_args('[%number#1]%', [path + '.MaxValue']))
    known = _data(t, up(gauge('TacticalEffectivenessGauge', 'TacticalUnderstanding'), 'BindingRemapper'))['Mappings']
    word = copy.deepcopy(next(m for m in known if m['from'] == 'IsLargeVersion')); word['from'] = 'ShowDescriptorText'; known.append(word)
    bars = up(ring, 'SIVisible'); bars = of(bars); does = of(_only(t.named('HideDuringMatch'), 'actions')); a, b = of(bars), of(does)
    for r, old, new in ((bars, a, b), (does, b, a)):
        kids = t.refs[old]['data']['m_Children']; kids[:] = [k for k in kids if k['rid'] != r]
        t.refs[new]['data']['m_Children'].append({'rid': r}); t.refs[r]['data']['m_Parent'] = {'rid': new}
    p.style.put(does, flex_shrink=0); p.style.put(bars, margin_right=12.0)
    p.save(); return 'words for intensity and understanding, the two rows sorted'


BOXED = 'te-gauge-32'                    # FM's own box for a figure in a bar: 32 high, the edge and corners of its buttons, by theme, no answer to the mouse


STAYS_LIT = 'olr-stays-lit'              # tactics.uss: FM's button with no ground of its own stays light for as long as the mouse is on it


@wide('Tactics: Set For and the next match stand in boxes like Advice, Undo and Quick Pick')
def header_boxes(ctx):
    """The owner on 0.38: "Cleanly box these off." Set For with its two choices is one box, the next match another. The match's box is
    in the cell itself, inside what hides it when there is no match, so no empty box is left. The buttons keep FM's own."""
    p = Parts(ctx, 'TacticalPlannerHeader', start=1791026000); t = p.t; put = p.style.put
    row = _only(t.named('buttons-segmented-button-row-regular-default'), 'choices')
    t.refs[row]['data']['m_Classes'] = [BOXED, STAYS_LIT]; put(row, padding_left=10.0, padding_right=3.0, padding_top=0.0, padding_bottom=0.0)
    put(_only([r for r in t.children(row) if _kind(t, r) == 'SIText'], 'Set For'), margin_right=6.0, white_space='nowrap')
    for r in t.children(row):
        if _kind(t, r) == 'SIStyleSetter': put(r, height=24.0)          # a choice is as high as FM's, 3 clear of the box all round
    p.save()
    p = Parts(ctx, 'NextFixtureCell'); t = p.t
    cell = _only(t.with_class('regular-horizontal-container-center-all'), 'match')
    t.refs[cell]['data']['m_Classes'] = [BOXED]; p.style.put(cell, padding_left=6.0, padding_right=6.0, padding_top=0.0, padding_bottom=0.0)
    p.save(); return 'two boxes'


# ---------------------------------------------------------------- Set Pieces
NO_EDGE = around(0.0, (0.0, 0.0, 0.0, 0.0), 0.0)
BADGE, SPOT_SIZE = 26.0, 28.0            # a letter in the lists; on the pitch (FM's)
BAR_CLASS = 'border-color-layout-modules-block-border-colour'
SP_PITCH = 600.0                         # the pitch's box
SP_FIELD = 968.0, 552.0                  # the whole pitch, 62% of its length to be seen at a time. As high as there is room for in a match
# FM puts the players, the ball's way and the part that is seen by these numbers, not by how large the pitch is: 583 x 475 unless told (read in its code,
# 27.2.1). With a larger pitch and FM's numbers a corner was taken from beside the centre circle (0.11 to 0.21.7)
SP_SCALE = dict(FieldWidth=SP_FIELD[0], FieldHeight=SP_FIELD[1], DefenceZoneWidth=83.0, DefenceZoneHeight=SP_FIELD[1], DeliveryZoneSize=72.0)


def without(p, rid, *start):
    """take classes that begin like this off an element"""
    d = p.t.refs[rid]['data']; d['m_Classes'] = [c for c in d.get('m_Classes') or [] if not c.startswith(start)]
    return rid


def plain(p, rid):
    """an element of FM's that had a box of its own: the bar around it is the box now"""
    return p.style.put(without(p, rid, BAR_CLASS, 'olr-sp', 'no-padding'), height=None, margin_bottom=0.0, **inset(0.0), **NO_EDGE)


def ignored(p, rid):
    """the mouse goes through it, and through what is in it"""
    for r in subtree(p.t, rid):
        if p.t.sd(p.t.refs[r]): d = _data(p.t, r); d['pickingMode'] = 1; d['pickingMode_UxmlAttributeFlags'] = 1


@wide('Set Pieces: the delivery, the taker and the aim lie in the one bar', GLOBAL)
def set_piece_delivery(ctx):
    p = Parts(ctx, 'OnthePitchSetPieceRoutineDeliveryBar'); bars = p.t.with_class(BAR_CLASS)
    if len(bars) != 4: raise Unexpected(f'{len(bars)} bars')
    for r in bars: plain(p, r)
    p.save(); return '4 bars without boxes of their own'


@wide('Set Pieces: the heading of a list at its left', GLOBAL)
def set_piece_list(ctx):
    p = Parts(ctx, 'SetPieceRoutineInstructionsWidget'); t = p.t
    plain(p, _only(t.with_class(BAR_CLASS), 'box'))
    p.style.put(without(p, _only(t.named('ContainerHorizontal'), 'heading'), 'olr-sp'), align_self='flex-start', flex_grow=0, align_items='center', margin_bottom=2.0)
    title = _only([r for r in t.named('text') if _kind(t, r) == 'SIText'], 'title')
    t.refs[title]['data']['m_Classes'] = HEAD[:]; p.style.put(title, margin_left=0.0)
    p.save(); return 'In The Box, Out The Box'


@wide('Set Pieces: type, scenario and routine')
def set_piece_select(ctx):
    """In the bar: nothing around them. FM's tile with the size of the squad (it opens the first team's page) is not in it any more.
    The number of the routine that is chosen was hidden behind the list that opens over it; it lies on top of it now."""
    p = Parts(ctx, 'OnThePitchSetPieceRoutineSelectBar'); t = p.t
    box = plain(p, _only(t.with_class(BAR_CLASS), 'box')); p.style.put(box, flex_grow=0, align_items='flex-start')
    p.empty(box, [r for r in t.children(box) if _kind(t, r) == 'SIGradient'])
    club = _only(t.named('club-tile-visible'), 'tile'); row = t.refs[club]['data']['m_Parent']['rid']; p.empty(row, [club])
    p.style.put(row, align_items='flex-start', flex_grow=0)
    p.style.put(t.children(p.root)[0], flex_grow=0)
    p.save()
    p = Parts(ctx, 'SetPieceRoutinePicker'); t = p.t
    menu = _only(t.named('tactics-picker-focusser'), 'list'); active = t.refs[menu]['data']['m_Parent']['rid']
    for r in t.children(active):
        if r != menu and not t.refs[r]['data'].get('m_TemplateAlias'): ignored(p, r)
    _move(t, menu, active, 0)
    p.save(); return 'in the bar; the chosen routine shows its number'


@wide('Set Pieces: the page')
def set_piece_page(ctx):
    """One bar of controls over the page; two lists, In The Box and Out The Box; the pitch at the right, wide enough for all of the
    half FM shows (its own width cut the left of it off)."""
    p = Parts(ctx, 'OnThePitchSetPieceRoutineBlock', start=1791026000); t = p.t
    content, pitch = _only(t.named('Content'), 'page'), _only(t.named('Pitch'), 'pitch')
    bar = p.box(content, 'OlrBar', ['row-direction-normal'], align_items='flex-start', flex_shrink=0, margin_bottom=12.0, background_color=CARD,
                **inset(12.0, 14.0), **around(1.0, EDGE, 4.0))
    _move(t, bar, content, t.children(content).index(_only(t.named('SelectBar'), 'select')))
    select, delivery = _only(t.named('SelectBar'), 'select'), _only(t.named('strategycontainerbvisible'), 'delivery')
    _move(t, select, bar); p.style.put(select, margin_bottom=0.0)
    _move(t, delivery, bar); p.style.put(delivery, border_left_width=1.0, border_left_color=EDGE, padding_left=20.0)
    p.style.put(without(p, pitch, 'olr-sp', 'margin-left'), width=SP_PITCH, align_items='stretch', flex_shrink=0, margin_left=12.0, **around(1.0, EDGE, 4.0))
    scroll = _only([r for r in t.refs if _kind(t, r) == 'SIScrollView'], 'scroll view')
    p.style.put(without(p, t.refs[scroll]['data']['m_Parent']['rid'], 'olr-sp', BAR_CLASS, 'padding'), **inset(0.0), **NO_EDGE)
    for i, name in enumerate(('intheboxmapper', 'outheboxmapper')):
        r = _only(t.named(name), name)
        p.style.put(r, background_color=CARD, width=None, flex_basis=0.0, flex_shrink=1, margin_left=12.0 * i, **inset(12.0, 14.0), **around(1.0, EDGE, 4.0))
        for k in subtree(t, r): without(p, k, 'olr-sp', 'padding-right')
    p.style.put(_only(t.named('instructionlayout'), 'lists'), align_items='stretch', flex_grow=1, margin_right=2.0)
    # Down to the foot of the page: FM's box for throw-ins is 553 high whatever room there is, and what is in a scroll view is as high as
    # its content unless its container grows (olr-tall, tactics.uss)
    p.style.put(_only(t.named('throwinlayout'), 'throw-ins'), height=None)
    for name in ('layoutswitch', 'throwinswtich'): p.style.put(_only(t.named(name), name), flex_grow=1)
    t.refs[scroll]['data']['m_Classes'].append('olr-tall')
    line = _only(t.named('layout-divider-solid-vertical-1'), 'line'); p.empty(t.refs[line]['data']['m_Parent']['rid'], [line])
    # FM's line about dragging, at the right of the first list's heading
    hint = _only(t.named('TakerPreviewVisible'), 'hint'); lists = t.refs[hint]['data']['m_Parent']['rid']; frame = _only(t.named('Instructions-Frame'), 'frame')
    p.empty(frame, [r for r in t.children(frame) if (t.sd(t.refs[r]) or {'data': {}})['data'].get('DebugDisplay') == 'Instructions'])
    _move(t, hint, lists); ignored(p, hint)
    p.style.put(hint, position='absolute', left=LIST_WIDE - 14.0 - HINT_WIDE, top=14.0, width=HINT_WIDE)
    p.style.put(frame, margin_bottom=0.0, align_self='stretch', align_items='flex-end')
    p.save(); return 'one bar, two lists, the pitch'


LIST_WIDE, HINT_WIDE = 704.0, 420.0


@wide('Set Pieces: a kind of instruction in a list')
def set_piece_kind(ctx):
    """its name (opens FM's own card for it) at the left, what FM says about it at the right, a line under them"""
    p = Parts(ctx, 'SetPieceInstructionCategoryBlock'); t = p.t
    content, head = without(p, _only(t.named('Content'), 'kind'), 'olr-sp', 'margin'), without(p, _only(t.named('Header'), 'heading'), 'olr-sp', 'margin')
    p.style.put(content, margin_top=8.0)
    t.refs[head]['data']['m_Classes'].append('row-direction-normal')
    p.style.put(head, justify_content='space-between', align_items='center', padding_bottom=4.0, border_bottom_width=1.0, border_bottom_color=EDGE)
    note = [r for r in t.children(head) if _kind(t, r) == 'VisualElement'][-1]
    p.style.put(next(r for r in t.children(head) if t.refs[r]['data'].get('m_TemplateAlias')), flex_shrink=0, margin_right=16.0)
    p.style.put(note, flex_shrink=1, padding_right=0.0)
    p.style.put(t.children(note)[-1], white_space='normal', margin_right=0.0, text_align='middle-right')
    p.save(); return 'one line'


@wide('Set Pieces: an instruction, and the player who has it')
def set_piece_row(ctx):
    """FM showed the letter and the instruction; who has it was only in its preview. The player (row.Player, as in FM's preview) stands
    beside it: picture, hover icon, the whole name (a very long one takes two lines)."""
    p = Parts(ctx, 'SetPieceInstructionRow', start=1791027000); t = p.t
    root = t.children(p.root)[0]
    p.style.put(root, margin_bottom=0.0, border_bottom_width=1.0, border_bottom_color=EDGE, padding_top=4.0, padding_bottom=4.0)
    menu = _only(t.with_class('set-piece-instruction-row-dropdown'), 'choices'); without(p, menu, 'set-piece')
    badge = next(r for r in t.children(menu) if _kind(t, r) == 'SIStyleSetter'); box = _only(t.named('dropdown-container'), 'choices')
    row = t.refs[box]['data']['m_Parent']['rid']
    _move(t, badge, row, t.children(row).index(box))
    p.style.put(badge, position='relative', top=0.0, left=0.0, bottom=0.0, height=BADGE, width=BADGE, align_self='center', margin_right=8.0, flex_shrink=0)
    letter = _only(t.named('tk-box'), 'letter')
    p.style.put(letter, width=BADGE, height=BADGE, justify_content='center', align_items='center', align_self='center', **inset(0.0), **{'border_%s_radius' % c: BADGE / 2 for c in CORNERS})
    p.style.put(_only(t.named('tk-txt'), 'letters'), margin_left=0.0, margin_right=0.0)
    _taker(p, row, 'row.Player'); p.save(); return 'letter, instruction, player'


TAKER_WIDE = 262.0


def _taker(p, parent, path):
    """a player: picture, hover icon, name. Nobody: nothing, and the room stays"""
    s = p.tree(BLOCK)
    who_ = p.names(parent, ('person', path, TYPES['person']), ('player', path, TYPES['person']), name='OlrTaker')
    p.style.put(who_, width=TAKER_WIDE, flex_shrink=0, margin_left=10.0)
    two = either(p, who_, 'OlrTakerSwitch', min_height=32.0)
    p.box(two, 'OlrNobody')
    row = p.box(two, 'OlrTakerRow', ['row-direction-normal'], align_items='center', min_height=32.0)
    face = p.whole(row, BLOCK, _only(s.named('thumbnails-alt-person-picture'), 'face'), width=30.0, height=30.0, flex_shrink=0)
    p.whole(row, BLOCK, _only(s.named('ShowPCReportTooltip'), 'hover icon'), flex_shrink=0)
    p.text(row, 'person.name', ['body-md', 'global-text-primary'], margin_left=2.0, margin_right=0.0, width=NAME_WIDE, white_space='normal', flex_shrink=0)
    return face


@wide('Set Pieces: the pitch')
def set_piece_pitch(ctx):
    p = Parts(ctx, 'SetPiecesWidget'); t = p.t
    p.style.put(t.children(p.root)[0], height=None, flex_grow=1)
    base = without(p, _only(t.named('BaseStyle'), 'pitch'), 'olr-sp'); p.style.put(base, width=None, height=None, flex_grow=1, align_items='stretch', justify_content='flex-start')
    room = without(p, _only(t.named('BasePos'), 'room'), 'margin'); p.style.put(room, margin_top=SPOT_SIZE / 2 + 6.0, margin_bottom=SPOT_SIZE + 4.0)
    p.style.put(room, height=SP_FIELD[1], flex_grow=0, flex_shrink=0)
    field = t.children(room)[0]; p.style.put(field, width=SP_FIELD[0], flex_shrink=0); d = _data(t, field)
    for k, v in SP_SCALE.items():
        if k not in d or k + '_UxmlAttributeFlags' not in d: raise Unexpected('the pitch has no ' + k)
        d[k] = v; d[k + '_UxmlAttributeFlags'] = 1
    p.save(); return 'all of the half FM shows'


@wide('Set Pieces: a player on the pitch, with the name')
def set_piece_spot(ctx):
    """FM's letter with the player's name under it. Players stand close together in the box: the plugin (SetPieceNames) moves a name to
    another side of its letter where two would lie over each other"""
    p = Parts(ctx, 'SetPiecesPlayerTemplate', start=1791028000); t = p.t
    spot = _only(t.named('SetPiecesPlayer'), 'letter')
    who_ = p.names(spot, ('person', 'Player.Player', TYPES['person']), name='OlrSpot')
    p.style.put(who_, position='absolute', left=(SPOT_SIZE - SPOT_NAME) / 2 - 1.0, top=SPOT_SIZE - 1.0, width=SPOT_NAME)
    two = either(p, who_, 'OlrSpotSwitch'); p.box(two, 'OlrNobody')
    p.text(p.box(two, 'OlrSpotRoom', align_items='center'), 'person.ShirtName', ['global-text-primary', 'condensed-md-regular'], name='OlrSpotName',
           margin_left=0.0, margin_right=0.0, padding_left=4.0, padding_right=4.0, white_space='nowrap', background_color=SHADE, **{'border_%s_radius' % c: 3.0 for c in CORNERS})
    ignored(p, who_); p.save(); return 'the name under the letter'


SPOT_NAME = 160.0


# ---------------------------------------------------------------- Penalties
BOX = dict(background_color=CARD, **inset(12.0, 14.0), **around(1.0, EDGE, 4.0))


@wide('Penalties: the players and the takers in two boxes')
def penalties(ctx):
    """FM's page: the table to pick from and the list of takers. Now two boxes, a line in the list's heading on how it works, and the
    three rules under one heading with their switches beside the words (they were a hand's width away)."""
    p = Parts(ctx, 'OnThePitchPenaltiesBlock', start=1791029000); t = p.t
    page = without(p, _only(t.named('Content'), 'page'), 'siblock')
    left, right = _only(t.named('LHSPanel'), 'players'), _only(t.named('RHSPanel'), 'takers')
    p.style.put(left, width=TABLE_WIDE, flex_shrink=0, **BOX); p.style.put(right, margin_left=12.0, flex_shrink=1, flex_basis=0.0, **BOX)
    p.empty(page, [r for r in t.children(page) if t.refs[r]['data'].get('m_TemplateAlias') == 'layout-divider-solid-vertical'])
    p.style.put(without(p, _only(t.with_class('penaltied-block-bg'), 'list'), 'penaltied'), **inset(0.0))
    head = _only(t.named('PenaltyTakersHeader'), 'heading'); p.style.put(head, align_items='center')
    p.empty(head, t.named('game-concepts-shortlist_small'))
    p.words(head, 'Taken by the first player listed who is on the pitch. Drag a row or use the arrows to reorder.', ['body-sm', 'global-text-secondary'], margin_left=12.0)
    table = without(p, _only(t.named('SetPiecePenaltyTakersTable'), 'list'), 'streamed-table__header-hide')       # it has figures now: say which
    first = _only(t.named('VisualElement1'), 'rule'); rules = t.refs[first]['data']['m_Parent']['rid']
    p.words(rules, 'Change of taker', GROUP, margin_left=0.0, margin_bottom=8.0); _move(t, t.children(rules)[-1], rules, 0)
    for n in ('VisualElement1', 'VisualElement2', 'VisualElement3'): p.style.put(without(p, _only(t.named(n), n), 'align-self'), width=RULE_WIDE, align_self='flex-start')
    p.save(); return 'two boxes' if table else None


TABLE_WIDE, RULE_WIDE = 1000.0, 470.0
POSITION_WIDE = 120.0            # "WB (L)" with its shirt and arrow; FM's 96 showed "WB ..."


@wide('Penalties: whole positions in the table; Penalty Taking and Composure in the list of takers', TABLE_VIEWS)
def penalty_tables(ctx):
    """The list of takers gets two of the columns FM's own small lists of penalty takers have (SetPiecePenaltyCandidatesTable8x4)"""
    done = []
    for name, o in sorted(ctx.objs.items()):
        if not name.startswith('OnThePitchPenalties') or not name.endswith('TableView'): continue
        tt = o.read_typetree()
        for c in tt['m_tableView']['m_tableConfig']:
            if c['m_columnID'] == 'position-dropdown': c['m_columnMetadata'].update(m_widthOverride=POSITION_WIDE)
        o.save_typetree(tt); done.append(name)
    small, o = ctx.objs['SetPiecePenaltyCandidatesTable8x4'].read_typetree(), ctx.objs['SetPiecePenaltyCandidatesTable']; tt = o.read_typetree()
    columns = tt['m_tableView']['m_tableConfig']; figures = []
    for cid in ('attribute-penalty-taking', 'attribute-composure'):
        c = copy.deepcopy(next(c for c in small['m_tableView']['m_tableConfig'] if c['m_columnID'] == cid))
        c['m_columnMetadata'].update(m_widthOverride=FIGURE_WIDE, m_minWidthOverride=44.0, m_applicableBreakpoints=-1, m_growWeight=0.0); figures.append(c)
    last = next(i for i, c in enumerate(columns) if c['m_columnID'] == 'remove-column'); columns[last:last] = figures
    for c in columns:
        m = c['m_columnMetadata']
        if c['m_columnID'] == 'drag-column': m.update(m_widthOverride=ORDER_WIDE, m_minWidthOverride=44.0, m_growWeight=0.0)
        if c['m_columnID'] == 'portrait-name': m.update(m_growWeight=1.0)
    o.save_typetree(tt); return f'{len(done)} views, 2 columns'


FIGURE_WIDE, ORDER_WIDE = 110.0, 110.0


# ---------------------------------------------------------------- Opposition
OI = 'OppositionInstructions'
OP_SIDE, OP_MARK, OP_BAR = 559.0, 100.0, 20.0      # the pitch's box; a marker (five in a row are 106 apart), the bar with the name
OP_ROW = 40.0
OP_KINDS = {'Marking': 'Marking', 'TriggerPress': 'PressingTrigger', 'Tackling': 'Tackling', 'ShowOnWeakFoot': 'ShowOnToFoot'}      # template: value
EQUAL, MORE = 2, 4                                 # FM's SI.VisualScripting.ComparisonOperator
SET, LINE_ = (0.247, 0.396, 0.580, 1.0), dict(border_top_width=1.0, border_top_color=EDGE)


def when(p, parent, path, how, name, **style):
    """FM's SIVisible: what is in it shows while the number at this path is nought (EQUAL) or more (MORE)"""
    src = 'CompetitionStatesLeagueTableStagesTreeTeams'; was = path_vf_arg('row.ScoreType'); how_was = b'ComparisonOperator]\x02\x00\x00\x00'

    def given(e): return bytes(((e.get('Binding') or {}).get('m_visualFunction') or {'m_inputs': {'m_variable': {'m_argumentBytes': b''}}})['m_inputs']['m_variable']['m_argumentBytes'])
    r = p.find(src, 'SIVisible', lambda d, e: given(e).endswith(was) and how_was in given(e) and b'Int32VisualArg\x00\x00\x00\x00' in given(e))
    if r is None: raise Unexpected('no comparison with nought')
    new = p.add(parent, 'SIVisible', name, src, r, (), style, {'InvertDirectBinding': 0}); e = _data(p.t, new)
    e['Binding']['m_visualFunction']['m_inputs']['m_variable']['m_argumentBytes'] = list(
        given(e).replace(was, path_vf_arg(path)).replace(how_was, how_was[:-4] + bytes([how, 0, 0, 0])))
    return new


@wide('Opposition: the page')
def opposition(ctx):
    """The opponent's team in a box at the left, with both tabs; the tabs, the advice and the table in the other. "Clear Instructions" and
    how to change several players are beside the tabs (they were under the table, and only under the first)."""
    p = Parts(ctx, OI + 'Block', start=1791030000); t = p.t
    page, tabs = without(p, _only(t.named('content'), 'page'), 'siblock'), _only(t.named('tab-buttons'), 'tabs')
    turner = next(r for r in t.children(page) if _kind(t, r) == 'BindableSwitchElement')
    side, right = _only(t.named('pitch-block-visible'), 'pitch'), p.box(page, 'OlrRight', flex_grow=1, flex_basis=0.0, flex_shrink=1, margin_left=12.0, **BOX)
    p.style.put(page, flex_direction='row', align_items='stretch')
    _move(t, side, page, 0); p.style.put(side, width=OP_SIDE, max_width=OP_SIDE, flex_shrink=0, **BOX)
    p.empty(side, [r for r in t.children(side) if t.refs[r]['data'].get('m_TemplateAlias') == 'layout-divider-solid-vertical'])
    _move(t, tabs, right); _move(t, turner, right)
    p.style.put(tabs, margin_bottom=8.0, flex_shrink=0)
    p.words(tabs, 'Select several players to edit them together', ['body-sm', 'global-text-secondary'], margin_left=None, margin_right=12.0)
    p.instance(tabs, (OI + 'HeaderBlock', '0809b69a2d52b7a4baedc9ca7f66c875'))
    # the advice: one bar
    bar = _only(t.named('AdviceGiver'), 'advice')
    p.style.put(without(p, bar, 'sitiles'), background_color=(0.129, 0.165, 0.216, 1.0), **inset(6.0, 10.0), **{'border_%s_radius' % c: 4.0 for c in CORNERS})
    said = _only(t.named('AdviceTextContainer'), 'what is said'); p.style.put(without(p, said, 'siblock', 'padding'), **inset(0.0), **NO_EDGE)
    for r in subtree(t, said):
        if _kind(t, r) == 'SIText': p.style.put(r, white_space='normal')
    for n in ('AdvisorName', 'AdvisorRole'): without(p, _only(t.named(n), n), 'content-ellipsis')
    table = _only(t.named('table-block'), 'table'); lines = [r for r in t.children(table) if t.refs[r]['data'].get('m_TemplateAlias') == 'layout-divider-solid-horizontal']
    p.empty(table, lines[:1]); p.style.put(lines[1], margin_top=10.0, margin_bottom=10.0)
    p.style.put(without(p, _only(t.named('positions'), 'all positions'), 'siblock'), **inset(0.0))
    p.save(); return 'two boxes'


@wide("Opposition: the opponent's team")
def opposition_pitch(ctx):
    """its whole name (FM showed "FCG"), form and place in one line; the pitch as large as the box"""
    p = Parts(ctx, OI + 'PitchVisualisation', start=1791031000); t = p.t
    root = t.children(p.root)[0]; p.style.put(root, flex_grow=1)
    head = without(p, _only(t.named('header'), 'heading'), 'heat-map', 'padding', 'margin'); p.style.put(head, margin_bottom=8.0, background_color=(0.0, 0.0, 0.0, 0.0), **inset(0.0))
    team = _only(t.named('team-container'), 'team'); p.empty(team, t.named('team-label')); p.style.put(team, flex_shrink=0)
    for r in subtree(t, team):
        for m in (_data(t, r).get('Mappings') or []) if t.sd(t.refs[r]) else []:
            if m['to']['m_path'] == 'team.AbbreviatedName': m['to']['m_path'] = 'team.Name'
    p.empty(head, [r for r in t.children(head) if t.refs[r]['data'].get('m_TemplateAlias')])
    p.style.put(_only(t.named('form-position-block'), 'figures'), flex_shrink=0)
    for n in ('form-content', 'current-position-content'):
        r = _only(t.named(n), n); p.style.put(r, flex_direction='row', align_items='center', **(dict(margin_right=20.0) if n[0] == 'f' else {}))
        p.style.put(without(p, t.children(r)[0], 'margin'), margin_right=8.0)
    p.style.put(_only(t.named('bottom-bar'), 'button'), margin_top=10.0)
    p.style.put(_only(t.named('FMTacticsPanel'), 'grass'), max_height=2000.0)                  # FM: 578
    p.save(); return 'one line, the pitch'


@wide("Opposition: a player on the opponent's pitch")
def opposition_marker(ctx):
    """FM's marker, wider: hover icon and the whole name (letters of a very long one get smaller: the plugin's PitchNames knows it by
    OlrName). Under it, on blue, FM's signs of the instructions that are set for him, as FM's own summary for phones has them."""
    p = Parts(ctx, 'TacticsPositionOppositionInstructions', start=1791032000); t = p.t
    root = t.children(p.root)[0]; p.style.put(root, align_items='center', width=OP_MARK)
    bars = [r for r in t.refs if 'tactics-simplified-position-indicator-wide' in ((t.refs[r].get('data') or {}).get('m_Classes') or [])]
    if len(bars) != 2: raise Unexpected(f'{len(bars)} bars')
    for r in bars: p.style.put(r, width=OP_MARK)
    bar = _only([r for r in bars if 'tactics-simplified-position-indicator-bottom' in t.refs[r]['data']['m_Classes']], 'name'); p.empty(bar)
    p.style.put(bar, height=OP_BAR, align_items='stretch', padding_left=0.0, padding_right=0.0)
    s = p.tree(BLOCK); person = TYPES['person']
    who_ = p.names(bar, ('person', 'Position.Player', person), ('player', 'Position.Player', person), name='OlrPerson')
    two = either(p, who_, 'OlrName'); p.box(two, 'OlrNobody')
    row = p.box(two, 'OlrNameRow', ['row-direction-normal'], align_items='center', width=OP_MARK - 2.0)
    p.whole(row, BLOCK, _only(s.named('ShowPCReportTooltip'), 'hover icon'), flex_shrink=0)
    p.text(row, 'person.ShirtName', ['condensed-md-regular', 'global-text-primary'], name='PlayerNameText', flex_grow=1000, flex_shrink=1, text_align='middle-center',
           white_space='nowrap', margin_left=0.0, margin_right=2.0)
    p.box(row, 'OlrNameRoom', width=14.0, flex_grow=1, flex_shrink=1000)
    has = p.names(root, ('teamselectionindex', 'position.teamselectionindex'), ('positionmask', 'Position.Position'), name='OlrSet', classes=['row-direction-normal'])
    p.style.put(has, position='absolute', top=36.0 - 4.0 + 14.0 + OP_BAR, left=0.0, width=OP_MARK, justify_content='center')
    for kind, value in OP_KINDS.items():
        src = OI + kind + 'LargeToggleCell'; one = when(p, has, 'Tactic.OppositionPlayer' + value, MORE, 'OlrIsSet', background_color=SET, **inset(1.0, 4.0))
        pic = p.add(one, 'SIImage', 'OlrSign', src, p.find(src, 'SIImage'), (), dict(margin_right=0.0, flex_shrink=0)); v = _data(t, pic)['Binding']['m_visualFunction']['m_inputs']['m_variable']
        b = bytes(v['m_argumentBytes']); was = path_vf_arg('binding.OppositionPlayer' + value)
        if b.count(was) != 1: raise Unexpected(f'{src} has another picture')
        v['m_argumentBytes'] = list(b.replace(was, path_vf_arg('Tactic.OppositionPlayer' + value)))
    ignored(p, has); p.save(); return 'hover icon, name, what is set'


@wide('Opposition: the table')
def opposition_table(ctx):
    p = Parts(ctx, OI + 'Table', start=1791033000); t = p.t
    root = t.children(p.root)[0]; p.empty(root, t.named('BottomBar'))                 # beside the tabs now
    for r in t.refs:
        d = (t.sd(t.refs[r]) or {'data': {}})['data'] if _kind(t, r) == 'StreamedTable' else {}
        if d.get('FixedElementSize') == 28.0: d['FixedElementSize'] = OP_ROW; p.style.put(r, margin_bottom=0.0); p.save(); return 'higher rows'
    raise Unexpected('no table')


@wide('Opposition: best performers')
def opposition_best(ctx):
    """red cards last; no box of its own"""
    p = Parts(ctx, OI + 'BestPerformers', start=1791033500); t = p.t
    root = plain(p, t.children(p.root)[0]); red, most = _only(t.named('most-red-cards'), 'cards'), _only(t.named('most-dribbles-per-match'), 'dribbles')
    at = t.children(root).index(red); _move(t, most, root, at); _move(t, red, root, len(t.children(root)) - 1)
    p.style.put(root, flex_grow=0)
    p.save(); return 'red cards last'


@wide('Opposition: "Position" and "Player" in words')
def opposition_scope(ctx):
    p = Parts(ctx, OI + 'PersonalisedInstructionsToggleCell', start=1791034000); t = p.t
    for name, words, wide_ in (('PositionInstructionsButton', 'Position', 68.0), ('PersonalisedInstructionsButton', 'Player', 60.0)):
        b = without(p, _only(t.named(name), name), 'margin'); p.empty(b)
        p.style.put(b, width=wide_, height=24.0, align_items='center', justify_content='center', margin_left=0.0, margin_right=0.0, **inset(0.0))
        p.words(b, words, ['body-sm', 'global-text-primary'], margin_left=0.0, margin_right=0.0, white_space='nowrap', flex_shrink=0)
    p.save(); return 'words'


def opposition_cell(kind, value, size):
    def patch_(ctx):
        """FM's list: what is set lies on blue, what isn't says so (FM: "-")"""
        name = OI + kind + size + 'ToggleCell'; p = Parts(ctx, name, start=1791035000); t = p.t
        menu = _only([r for r in t.refs if _kind(t, r) == 'SIDropdown'], 'list'); path = 'binding.OppositionPlayer' + value
        text = _only([r for r in subtree(t, menu) if _kind(t, r) == 'SIText'], 'text'); pic = _only([r for r in subtree(t, menu) if _kind(t, r) == 'SIImage'], 'sign')
        row = t.refs[pic]['data']['m_Parent']['rid']; p.style.put(menu, max_width=1000.0, height=26.0, align_items='flex-start', justify_content='center'); p.style.put(row, align_items='center')
        blue = when(p, menu, path, MORE, 'OlrIsSet', position='absolute', left=0.0, right=0.0, top=0.0, bottom=0.0, background_color=SET, **{'border_%s_radius' % c: 3.0 for c in CORNERS})
        _move(t, blue, menu, 0)
        on = when(p, row, path, MORE, 'OlrSetTo', flex_shrink=1); _move(t, text, on)
        t.refs[text]['data']['m_Classes'] = ['body-sm', 'global-text-primary']; p.style.put(text, white_space='nowrap', margin_left=0.0)
        p.words(when(p, row, path, EQUAL, 'OlrNotSet'), 'Not set', ['body-sm', 'global-text-secondary'], margin_left=0.0)
        p.empty(row, [r for r in t.children(row) if r != pic and not _data(t, r)['name'].startswith('Olr')])       # what held the text at some widths only
        for r in (blue, *t.children(row)): ignored(p, r)
        p.save(); return 'set on blue'
    return patch_


for _kind_, _value in OP_KINDS.items():
    for _size in ('', 'Large'): wide(f'Opposition: {_kind_}{_size and ", all positions"}')(opposition_cell(_kind_, _value, _size))


@wide('Opposition: the widths of the columns, two headings in full', TABLE_VIEWS)
def opposition_columns(ctx):
    o = ctx.objs[OI + 'TableViewSettings']; tt = o.read_typetree(); done = 0
    for c in tt['m_tableView']['m_tableConfig']:
        m = c['m_columnMetadata']; new = OP_COLUMNS.get(c['m_columnID'])
        if new is None: continue
        m.update(m_widthOverride=new[0], m_growWeight=new[1]); done += 1
        if len(new) > 2: m['m_titleTranslationIdOverride']['GameID'] = new[2]            # FM's own words for them
    if done != len(OP_COLUMNS): raise Unexpected(f'{done} of the columns')
    o.save_typetree(tt); return f'{done} columns'


OP_COLUMNS = {'name': (210.0, 2.0), 'condition-icon': (84.0, 0.0, 44161), 'match-sharpness': (84.0, 0.0, 44166), 'personalised-instructions': (146.0, 0.0),
              'marking': (150.0, 1.0), 'pressing': (150.0, 1.0), 'tackling': (150.0, 1.0), 'showonfoot': (150.0, 1.0)}


# ---------------------------------------------------------------- the roles of a player
ROLES, ROLE = (P + 'RoleOptionsBlock', 'd192deae76252654ab8e5b2ac87ab2f2'), (P + 'RoleDetailsBlock', 'aa4a6a6c4b3771b4f840007b917ceb7a')
# One side: the roles, about the one chosen (drawing v11, 23 Dec 18:34; narrower since 25 Dec 14:19). The list is as wide as "Screening
# Defensive Midfielder" beside its stars; the four longer names take a second line, as two of them did before
ROLE_LIST, ROLE_TEXT, ROLE_GAP, ROLE_PAD = 340.0, 284.0, 14.0, 12.0
MAP_WIDE, MAP_HIGH = 138.0, 212.6                          # what the role does, on a pitch of FM's proportions (296 by 456: RoleMap.cs draws it)
ROLE_SIDE = ROLE_LIST + ROLE_TEXT + ROLE_GAP
APPLY_UP = 3.0                                             # "Apply to" over the list's top, to stand in the middle of the band
ROLES_WIDE, ROLES_HIGH = 2 * (ROLE_SIDE + 2 * ROLE_PAD + 2.0) + 12.0 + 2 * 16.0, 620.0                  # what is in the card under its title bar
BARE_BOX = dict(background_color=(0.0, 0.0, 0.0, 0.0), **inset(0.0), **outset(), **NO_EDGE)


@wide('Roles: both sides of the game on one card')
def role_card(ctx):
    """FM's card had one side of the game. Its two blocks (the roles; about the one chosen) are here once for each"""
    p = Parts(ctx, P + 'RoleEditCard', start=1791040000); t = p.t
    root = _only([r for r in t.refs if _kind(t, r) == 'BindingRoot'], 'root'); p.empty(root, t.children(root)); t.tt['m_Usings'] = []
    d = _data(t, root); d['ValueProperties'].append({'m_name': 'isfullscreencard', 'm_scopeValue': {'m_serializedData': 'Bool|0|'}})
    page, head = in_card(p, p.instance(root, CARD_NO_GRID, 'OlrRolesCard', ['base-template-grow']), ROLES_WIDE, ROLES_HIGH, 'Roles', 'Roles for')
    s = p.tree(ROLES[0])                                    # FM's list of the places in the formation: another player's roles in one click
    p.whole(head, ROLES[0], next(r for r in s.refs if (s.refs[r].get('data') or {}).get('m_TemplateAlias') == 'dropdown-base-regular-trailing-icon-label'), margin_left=14.0, flex_shrink=0)
    p.box(head, 'OlrRest', flex_grow=1); ways_out(p, head)
    body = p.box(page, 'OlrRoles', ['row-direction-normal'], margin_left=16.0, margin_right=16.0, margin_bottom=16.0, margin_top=4.0, **EVEN)
    for inside in (True, False):
        _, row = side_card(p, body, inside, margin_left=0.0 if inside else 12.0, **EVEN)
        p.style.put(row, padding_left=ROLE_PAD, padding_right=ROLE_PAD)
        p.instance(row, ROLES, 'OlrRoleList', width=ROLE_LIST, flex_shrink=0, margin_right=ROLE_GAP)
        p.instance(row, ROLE, 'OlrRoleShown', width=ROLE_TEXT, flex_shrink=0)
    p.save(); return 'two sides, one place in the formation'


SAID = 13.0                # the description's letters: FM's longest take seven lines at this width, and there is room for them


@wide('Roles: the roles to choose from')
def role_list(ctx):
    p = Parts(ctx, ROLES[0], start=1791041000); t = p.t; of = lambda r: t.refs[r]['data']['m_Parent']['rid']
    root = t.children(p.root)[0]; p.style.put(root, **BARE_BOX)
    # the side's name is in the card's band, the place in the card's bar; "Apply to" goes to the band's right end, over this list's top
    top = _only(t.named('IPRoleBlock'), 'top'); apply_ = _only(t.named('ApplyToVisible'), 'apply')
    p.empty(top, [r for r in t.children(top) if apply_ not in subtree(t, r)]); p.style.put(top, height=0.0, min_height=0.0, **inset(0.0), **outset())
    p.empty(apply_, [r for r in t.children(apply_) if t.refs[r]['data'].get('m_TemplateAlias')])        # its line
    p.style.put(apply_, position='absolute', top=-BAND - APPLY_UP, left=ROLE_SIDE - 300.0, width=300.0)
    # its words stand next to its buttons (0.17: at the other end of the row, like a heading of nothing)
    words_ = _only([r for r in t.children(_only(t.named('TabButtons'), 'buttons')) if _kind(t, r) == 'VisualElement'], 'words')
    p.style.put(words_, justify_content='flex-end', align_items='center')
    for r in t.children(words_): t.refs[r]['data']['m_Classes'] = ['body-sm', 'global-text-secondary', 'margin-right-global-gap-small', 'flex-no-shrink-class']
    p.style.put(_only(t.named('TabsContent'), 'its explanation'), position='absolute', width=0.0, height=0.0, overflow='hidden')
    group = _only([r for r in t.refs if _kind(t, r) == 'SIRadioGroup'], 'roles')
    hold = of(_only(t.named('options'), 'scroll view'))
    p.empty(hold, [r for r in t.children(hold) if t.refs[r]['data'].get('m_TemplateAlias')]); p.style.put(hold, margin_top=0.0, **EVEN)
    t.refs[group]['data']['m_Classes'] = [*LISTED, 'olr-ti-roles']; p.style.put(group, **inset(0.0), **outset(margin_right=4.0))
    _data(t, group)['RadioButtonStyle'] = 'olr-ti-o'
    p.save(); return 'boxes; "Apply to" in the band of the side'


@wide('Roles: a role in the list')
def role_row(ctx):
    p = Parts(ctx, 'PositionRoleOption', start=1791042000); t = p.t
    box = _only(t.named('Container'), 'row'); p.empty(box, [r for r in t.children(box) if t.refs[r]['data'].get('m_TemplateAlias')])      # the line after the round button
    p.style.put(_only(t.named('title-and-suitability'), 'first line'), align_items='center')
    name = _only(t.named('TacticalRole'), 'name'); t.refs[name]['data']['m_Classes'] = list(NAME)
    stars = _only([r for r in t.children(t.refs[name]['data']['m_Parent']['rid']) if _kind(t, r) == 'BindingRemapper'], 'stars'); p.style.put(stars, min_width=STARS_WIDE, flex_shrink=0)
    # nearly every name FM has fits on one line beside its stars at this size; one that doesn't takes a second, never dots
    p.style.put(name, white_space='normal', font_size=ROLE_NAME, margin_left=0.0, margin_right=2.0, padding_right=0.0, flex_grow=1, flex_shrink=1, flex_basis=0.0)
    tags = _only(t.named('RoleLabelsList'), 'tags'); t.refs[tags]['data']['m_Classes'] = ['row-direction-normal']
    p.save(); return 'name and stars on one line, what it does under them'


STARS_WIDE = 70.0                            # FM's five stars; it kept 74 for them
ROLE_NAME = 13.0                             # a role's name in the list
KEY_ROW, KEY_ROWS = 24.0, 8                  # FM's list of key attributes: the height of a row, and the eight it asks for


@wide('Roles: about the role chosen')
def role_details(ctx):
    """The name first. Under it what the role does: the map at the left (FM's moving pitch at half its size, which RoleMap.cs draws over),
    and beside it the key attributes, as high as the map. Then the description, whole, and the instructions the role sets. How well the
    player does it, and FM's words for what it does, are in the list beside this, at every role: not twice (owner, 23 Dec 18:34,
    drawing v11). FM had all that in boxes in boxes, beside a pitch of 306 by 474."""
    p = Parts(ctx, ROLE[0], start=1791043000); t = p.t; one = lambda n: _only(t.named(n), n); of = lambda r: t.refs[r]['data']['m_Parent']['rid']
    p.style.put(one('details_container'), min_width=0.0, **BARE_BOX)
    left, right = one('feedback-and-instructions'), one('title-and-pitch')
    p.style.put(left, width=ROLE_TEXT, max_width=ROLE_TEXT, margin_right=0.0, flex_shrink=0)
    p.style.put(one('description-and-feedback'), **BARE_BOX)
    name = one('selected-tactic-name'); said = one('role-description')
    p.style.put(name, white_space='normal', margin_left=0.0, margin_right=0.0, margin_top=0.0, margin_bottom=6.0, text_align='middle-left', flex_shrink=0)
    t.refs[name]['data']['m_Classes'] = [*BIG, 'olr-side-word']; _move(t, name, said, 0)
    top = p.box(said, 'OlrRoleTop', ['row-direction-normal'], min_height=MAP_HIGH, align_items='flex-start', flex_shrink=0, margin_bottom=12.0); _move(t, top, said, 1)
    hold = p.box(top, 'OlrRoleMap', width=MAP_WIDE, height=MAP_HIGH, flex_shrink=0, overflow='hidden', margin_right=10.0)
    about = p.box(top, 'OlrRoleAbout', **EVEN)
    widget = one('widget'); _move(t, widget, hold); p.style.put(widget, **inset(0.0), **outset())
    _data(t, widget)['ForcedScale'] = MAP_WIDE / 296.0; _data(t, widget)['ForcedScale_UxmlAttributeFlags'] = 1
    p.empty(said, [one('RoleAbilityVisible'), one('RoleLabelsVisible')])
    keys, title, attributes = one('KeyAttributes'), one('KeyAttributesTitle'), one('KeyAttributesList')
    _move(t, keys, about); p.style.put(keys, margin_top=0.0); t.refs[title]['data']['m_Classes'] = list(SIDE_GROUP); p.style.put(title, margin_left=0.0, margin_right=0.0, margin_top=0.0, margin_bottom=6.0, white_space='nowrap')
    _data(t, attributes)['FixedElementSize'] = KEY_ROW; p.style.put(attributes, height=KEY_ROW * KEY_ROWS, flex_grow=0)
    sets = next(r for r in t.named('player-instructions') if _kind(t, r) == 'VisualElement')
    p.style.put(sets, **{**BARE_BOX, 'margin_top': 12.0})
    ball = one('ball-icon'); p.empty(of(ball), [ball])          # FM's sign for "in possession", on both sides
    word = next(r for r in t.named('player-instructions') if _kind(t, r) == 'SIText'); t.refs[word]['data']['m_Classes'] = [*SIDE_GROUP, 'sitext-hover-cursor']
    p.style.put(word, margin_left=0.0, margin_right=0.0, white_space='nowrap'); p.style.put(one('OpenPlayerInstructionsButton'), justify_content='flex-start')
    _data(t, one('EnforcedPlayerInstructions'))['FixedElementSize'] = 20.0
    # a role that sets none says so: FM's own check for a list, turned round
    list_ = one('PlayerInstructionsListVisible'); none = p.add(of(list_), 'SIVisible', 'OlrSetsNone', ROLE[0], p.find(ROLE[0], 'SIVisible', lambda d, e: e['name'] == 'PlayerInstructionsListVisible'), ['margin-top-global-gap-small'])
    asks = _data(t, none)['Binding']['m_visualFunction']['m_inputs']['m_variable']; given = bytes(asks['m_argumentBytes']); is_ = given.index(b'BooleanVisualArg') + 16
    if given[is_] != 0: raise Unexpected('the check for a list')
    asks['m_argumentBytes'] = list(given[:is_] + b'\x01' + given[is_ + 1:])
    p.words(none, 'None', ['body-md', 'global-text-secondary'], margin_left=0.0, margin_right=0.0, white_space='nowrap')
    p.empty(of(right), [right])
    line = [r for r in t.children(said) if t.refs[r]['data'].get('m_TemplateAlias') == 'layout-divider-solid-horizontal']; p.empty(said, line)
    said_ = _only([r for r in t.children(said) if _kind(t, r) == 'SIScrollView'], 'description')
    # whole, not in a window that scrolls (0.17: a last line cut in half)
    text = one('selected-tactic-desc'); _move(t, text, said); p.empty(said, [said_]); p.style.put(text, font_size=SAID, margin_left=0.0, margin_right=0.0, flex_shrink=0)
    for r in (said, one('description-and-feedback')): p.style.put(r, flex_grow=0, flex_shrink=0)       # what is under it moves down, never over it
    both = one('description-and-feedback'); p.empty(both, [r for r in t.children(both) if t.refs[r]['data'].get('m_TemplateAlias') == 'layout-divider-solid-horizontal'])
    p.save(); return 'the name, the map and the key attributes, the description, the instructions it sets'


# ---------------------------------------------------------------- a player on the pitches (pitch.py has made its face, name and feet)
MARKER, MARKER_ONE = 'TacticsPositionCombined', 'TacticsPositionDetailed'
TWO_DOTS = 1.3128                              # units, two of the screen's dots at 3440 x 1440: a line of 1 comes out as one dot or two
PLATE, PENCIL = 14.0, 10.0


def face_button(ctx, name, start):
    """the picture opens the player's instructions: a small pencil on its edge and FM's hint say so, and a ring lights under the mouse"""
    p = Parts(ctx, name, start=start); t = p.t; made = 0
    for r in list(t.named('shirt-player-instruction-button')):
        holder = up = _parent(t, r)
        # with one phase on show FM has the button in a part of its own within the face (square until 0.55)
        while up in t.refs and _data(t, up)['name'] not in ('OlrFace', 'OlrNoFace'): up = _parent(t, up)
        full = _data(t, up)['name'] == 'OlrFace'
        t.refs[r]['data']['m_Classes'].append('olr-press'); p.style.put(r, **line_round(FACE / 2 if full else 4.0))
        # beside the button, not in it: FM's buttons cut off what they hold at their round edge (half a pencil, 0.14)
        plate = unpicked(p, p.box(holder, 'OlrPencil', position='absolute', right=-4.0 if full else -6.0, bottom=5.5 if full else 3.0, width=PLATE, height=PLATE, align_items='center', justify_content='center',
                                  background_color=(0.059, 0.086, 0.118, 1.0), **{'border_%s_radius' % c: PLATE / 2 for c in CORNERS}))
        # its picture in a slightly larger element, so that it stays where it is when FM lays the marker out again (pitch.py)
        unpicked(p, p.box(plate, 'OlrPencilIcon', ['ui-concepts-edit_small'], width=PENCIL + 1.0, height=PENCIL + 1.0, background_size=[PENCIL, PENCIL],
                          background_position_x=['left', 0.5], background_position_y=['top', 0.5]))
        tip = p.add(r, 'Tooltip', 'OlrFaceTip', MARKER, p.tree(MARKER).named('RoleNameTooltip')[0])
        p.words(tip, 'Player instructions', ['body-sm', 'global-text-primary'], white_space='nowrap'); made += 1
    if made != 2: raise Unexpected('%d buttons' % made)
    p.save(); return 'pencil, ring and hint'


@wide('Tactics markers: where to press for instructions, Combined')
def face_combined(ctx): return face_button(ctx, MARKER, 1791043000)


@wide('Tactics markers: where to press for instructions, one phase')
def face_one(ctx): return face_button(ctx, MARKER_ONE, 1791045000)


# after the two above, which copy FM's hint from the marker
@wide('Roles: both roles of a player on the pitch as one thing to press')
def both_roles(ctx):
    """In and out of possession have a role each in the marker, with a line between them that belonged to neither. FM's two buttons open
    the same pop-up, which has both sides (role_card). One button over all three; FM's stay under it for their words and colours"""
    p = Parts(ctx, MARKER, start=1791041000); t = p.t; row = _only(t.named('Roles'), 'roles')
    first, line, second = t.children(row)
    if [_data(t, r)['name'] for r in (first, second)] != ['IP', 'OOP']: raise Unexpected('roles in another order')
    p.style.put(line, width=TWO_DOTS, min_width=TWO_DOTS, max_width=TWO_DOTS, flex_shrink=0, background_color=(0.059, 0.086, 0.118, 1.0))
    p.empty(line); t.refs[line]['data']['m_Classes'] = []
    named = p.names(row, ('inpossession', 'const.True'), name='OlrBothRoles'); p.style.put(named, position='absolute', **OVER)
    # by FM's own name: its pitch goes by it for what isn't a press on the player (FMTacticsPanel.RoleButtonElementName)
    b = p.add(named, 'SIButton', 'RoleButton', MARKER, p.tree(MARKER).named('RoleButton')[0], ['olr-press', 'flex-grow-class'],
              dict(**outset(), **inset(0.0), **line_round(3.0)))
    tip = p.add(b, 'Tooltip', 'OlrRolesTip', MARKER, p.tree(MARKER).named('RoleNameTooltip')[0])
    rows = p.box(tip, 'OlrRolesNamed', **inset(2.0, 4.0))
    for inside, side in ((True, 'IP'), (False, 'OOP')):
        one = p.box(rows, 'OlrRoleNamed', ['row-direction-normal'] + [side_class(inside)], align_items='center')
        p.words(one, 'In' if inside else 'Out', ['body-sm', 'olr-side-word'], width=28.0, flex_shrink=0, margin_left=0.0, margin_right=4.0, white_space='nowrap')
        p.add(p.add(one, 'BindingVariables', 'OlrRole', MARKER, _only(p.tree(MARKER).named(side), side)), 'SIText', '', MARKER,
              p.tree(MARKER).named('RoleNameTooltipText')[0], ['body-sm', 'global-text-primary'], dict(white_space='nowrap', margin_left=0.0, margin_right=0.0))
    # FM's hints under the button can't be reached any more. There are eleven markers on a pitch: what isn't seen goes
    for r in t.named('RoleNameTooltip'): p.empty(t.refs[r]['data']['m_Parent']['rid'], [r])
    p.save(); return 'one button, a line of two dots'


@wide('Team instructions: names on the pitch', GLOBAL)
def small_marker(ctx):
    """the pitch's lines ran through the names under the roles: a dark plate behind each"""
    p = Parts(ctx, 'tactics-visualiser-player-indicator-simple', start=1791047000); t = p.t
    name = next(r for r in t.refs if _kind(t, r) == 'SIText' and 'pitch-name-text-shadow' in t.refs[r]['data']['m_Classes'])
    p.style.put(name, align_self='center', flex_grow=0, background_color=PLATED, padding_left=3.0, padding_right=3.0, margin_left=-3.0, margin_right=-3.0, padding_top=0.0, padding_bottom=0.0,
                **{'border_%s_radius' % c: 3.0 for c in CORNERS})
    p.save(); return 'a plate behind the name'


@wide('Team instructions: no "Select a phase" over the pitch', GLOBAL)
def no_phase_hint(ctx):
    """FM's hint for its pitch, where a press on a third scrolled its list of tiles. Our cards show all three; it stayed in the corner"""
    p = Parts(ctx, 'InteractivePitchTooltip', start=1791048000); p.style.put(_only(p.t.named('SelectAPhase'), 'hint'), opacity=0); p.save()
    return 'unseen'


# ---------------------------------------------------------------- last: it takes FM's block apart that the patches above copy from
@wide('Player instructions: the role and who the instructions are for, one side of the game')
def phase(ctx):
    """FM's block for the player chosen: only the role and "Apply to" stay in it. Both are kept per side of the game, so it is shown twice"""
    p = Parts(ctx, 'PlayerInstructionSelectedPlayerBlock_4x6', start=1791015000); t = p.t
    root = t.children(p.root)[0]; kids = t.children(root)
    apply_ = _only(t.named('ApplyToVisible'), 'apply'); role = next(k for k in kids if any((t.sd(t.refs[x]) or {'data': {}})['data'].get('DebugDisplay') == 'Active Role' for x in subtree(t, k)))
    parts = [k for k in kids if t.sd(t.refs[k]) is None]                         # its parameters and names
    p.empty(root, [k for k in kids if k not in (apply_, role, *parts)])
    t.refs[root]['data']['m_Children'] = [{'rid': k} for k in (*parts, role, apply_)]; t.refs[root]['data']['m_Classes'] = []
    p.empty(apply_, [k for k in t.children(apply_) if t.refs[k]['data'].get('m_TemplateAlias')])        # FM's line under it
    t.refs[root]['data']['m_RuleIndex'] = -1; p.style.put(root, padding_left=0.0, height=PHASE_HIGH)
    # the role along the foot, "Apply to" at the right above it, in line with the side's name (tactics.side_card)
    p.empty(role, t.children(role)[:1]); p.style.put(role, position='absolute', left=0.0, right=0.0, bottom=0.0, max_width=ROLE_WIDE); p.style.put(t.children(role)[0], width=None, flex_grow=1)
    p.style.put(apply_, position='absolute', right=0.0, top=-1.0, margin_top=0.0)
    row = _only(t.named('ApplyToButtons'), 'buttons'); p.style.put(row, align_items='center')
    p.style.put(_only(t.named('ApplyToText'), 'words'), position='relative', top=0.0, margin_right=8.0, margin_left=0.0)
    t.refs[_only(t.named('ApplyToText'), 'words')]['data']['m_Classes'].append('olr-apply')      # no room for the words beside "Out of Possession"
    p.style.put(_only(t.named('TabButtons'), 'tabs'), min_height=30.0)
    # FM turns its explanation as the tab changes, so it stays, and takes no room
    p.style.put(_only(t.named('TabsContent'), 'its explanation'), position='absolute', width=0.0, height=0.0, overflow='hidden')
    for r in list(t.refs):
        if r in t.refs and _kind(t, r) == 'SIStyleSetter' and (_data(t, r) or {}).get('name') == 'leading-icon': p.empty(t.refs[r]['data']['m_Parent']['rid'], [r])
    p.save(); return 'role and "Apply to"'


ROLE_WIDE = 320.0             # FM's list of the roles
