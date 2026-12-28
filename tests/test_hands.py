"""No hand cursor over headings that can't be clicked (hands.py), on a small stand-in with the shape of FM's templates."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine
import patches  # noqa: F401  (first: every patch registered, in the order of a real run)
import hands as H

X, B, V = 'SI.Bindable.SIText', 'SI.Bindable.SIButton', 'UnityEngine.UIElements.VisualElement'


class FakeObject:
    def __init__(self, tt): self.tt, self.saves = tt, 0
    def read_typetree(self): return self.tt
    def save_typetree(self, tt): self.saves += 1


class Ctx:
    def __init__(self, objs): self.objs = objs
    def tree(self, name): return engine.Tree(self.objs[name]) if name in self.objs else None


def _panel():
    """a panel with a heading and a name of its own, and a button with a text in it; the top's parent is an empty record"""
    refs, n = [{'rid': -2, 'type': {'class': '', 'ns': '', 'asm': ''}}], [0]

    def el(kind, classes, kids=(), words=None):
        n[0] += 2; rid, sid = n[0], n[0] + 1
        refs.append({'rid': rid, 'data': {'m_Id': rid, 'm_FullTypeName': kind, 'm_Classes': list(classes), 'm_Parent': {'rid': -2}, 'm_RuleIndex': -1,
                                          'm_Children': [{'rid': k} for k in kids], 'm_SerializedData': {'rid': sid}, 'm_SerializedDataOverride': []}})
        refs.append({'rid': sid, 'data': {'name': '', **({'DebugDisplay': words} if words else {})}})
        for r in refs:
            if r['rid'] in kids: r['data']['m_Parent'] = {'rid': rid}
        return rid
    heading = el(X, ['thematic-md', H.HAND], words='Happiness'); name = el(X, ['body-md', H.HAND], words='Bundesliga')
    button = el(B, ['sibutton'], [el(V, [], [el(X, ['body-md', H.HAND], words='Go')])])
    el('UnityEngine.UIElements.UXML', [], [el(V, [], [heading, name, button])])
    return FakeObject({'references': {'RefIds': refs}})


def _hands(o): return {d['DebugDisplay'] for t in [engine.Tree(o)] for r, d in H._texts(t) if H.HAND in t.refs[r]['data']['m_Classes']}


def test_only_the_named_heading_loses_the_hand():
    o = _panel(); assert H._hand_off(Ctx({'Panel': o}), 'Panel', ('Happiness',)) == 1
    assert _hands(o) == {'Bundesliga', 'Go'} and o.saves == 1


def test_a_text_in_a_button_keeps_the_hand():
    o = _panel(); assert H._hand_off(Ctx({'Panel': o}), 'Panel') == 2
    assert _hands(o) == {'Go'}
    assert H._hand_off(Ctx({'Panel': o}), 'Panel') == 0 and o.saves == 1      # nothing left: the template isn't written again
    assert H._hand_off(Ctx({}), 'Panel') is None


def test_after_the_patches_that_lay_the_popup_out():
    where = {fn.__module__: i for i, (_, _, fn) in enumerate(engine.PATCHES)}
    assert where['hands'] > where['popup'] and where['hands'] > where['negotiation']
