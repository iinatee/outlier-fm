"""Where a player's ability in the tactic stands (tactic_ability.py): the names the plugin looks for, and how the asking element is found.
That the patches fit FM's own templates shows in the patch run."""
import os, re, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import engine
import patches  # noqa: F401  (registers the patches in their order)
import tactic_ability as T

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def test_the_plugin_looks_for_the_same_names():
    cs = open(os.path.join(HERE, 'plugin', 'Outlier', 'TacticStars.cs'), encoding='utf-8').read()
    names = dict(re.findall(r'\b(Root|Switch|None) = "(\w+)"', cs))
    assert names == {'Root': T.ROOT, 'Switch': T.SWITCH, 'None': T.NONE}


def test_words_are_found_in_paths_and_in_packed_arguments():
    path = 'Tactic.PlayerContextTacticAbility'
    assert list(T._says({'a': [{'m_path': path}, 3], 'b': None})) == [path]
    assert any(T.FIGURE in w.lower() for w in T._says({'m_argumentBytes': list(b'\x02!' + path.encode() + b'`\x00')}))


def test_both_are_in_the_build_after_the_markers_own_patches():
    order = [(f.__module__, b) for b, _, f in engine.PATCHES]
    assert [b for m, b in order if m == 'tactic_ability'] == [engine.GAMEWORLD, engine.GLOBAL]
    assert order.index(('tactic_ability', engine.GAMEWORLD)) > max(i for i, (m, _) in enumerate(order) if m == 'pitch')
