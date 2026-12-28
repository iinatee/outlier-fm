"""The instructions the plugin's match pages read (matchset.py) are those it draws (SetRule.All in MatchGridSet.cs), one for one."""
import os, re, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import patches  # noqa: F401  (registers every patch in its order)
import matchset as M
import tactics as T

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
NAMES = {T.DIRECTNESS: 'Passing Directness', T.TEMPO: 'Tempo', T.WIDTH: 'Attacking Width', T.ATTACK_CHANGE: 'Attacking Transition', T.FREEDOM: 'Creative Freedom', T.TIME: 'Time Wasting',
         T.SET_PIECES: 'Play for Set Pieces', T.BUILD_UP: 'Build-Up Strategy', T.GOAL_KICKS: 'Goal Kicks', T.GK_TARGET: 'GK Distribution', T.GK_SPEED: 'GK Speed', T.THROUGH: 'Progress Through',
         T.OVERLAP: 'Overlaps', T.UNDERLAP: 'Underlaps', T.RECEPTION: 'Pass Reception', T.PATIENCE: 'Patience', T.SHOTS: 'Shots from Distance', T.CROSSING: 'Crossing Style', T.DRIBBLING: 'Dribbling',
         T.ENGAGEMENT: 'Line of Engagement', T.LINE: 'Defensive Line', T.BEHAVIOUR: 'Line Behaviour', T.PRESS: 'Trigger Press', T.TRAP: 'Pressing Trap', T.DEFEND_CHANGE: 'Defensive Transition',
         T.TACKLING: 'Tackling', T.CROSS: 'Cross Engagement', T.PREVENT: 'Short GK Distribution'}


def _drawn():
    s = open(os.path.join(ROOT, 'plugin/Outlier/MatchGridSet.cs'), encoding='utf-8').read(); s = s[s.index('Ins[] All = {'):]
    return re.findall(r'new\("([^"]+)", "[^"]+", (true|false), (\w+)\)', s[:s.index('};')])


def test_same_order_and_side():
    drawn = _drawn(); assert len(drawn) == len(M.ALL) == 28
    for i, ((number, how), (name, inside, steps)) in enumerate(zip(M.ALL, drawn)):
        assert NAMES[number] == name; assert (i < M.WITH_BALL) == (inside == 'true'), name; assert (how == M.STEPS) == (steps != 'null'), name


def test_the_plugin_turns_every_group():
    s = open(os.path.join(ROOT, 'plugin/Outlier/MatchSet.cs'), encoding='utf-8').read()
    assert int(re.search(r'Groups = (\d+)', s)[1]) == -(-len(M.ALL) // M.GROUP)
