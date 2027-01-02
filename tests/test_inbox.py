"""inbox.py: the messages' patches can be left out as a whole, and its lists don't contradict each other. No bundles."""
import os
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import inbox as I


def _mine(): return [(b, n) for b, n, f in engine.PATCHES if f.__module__ == 'inbox']


def test_every_patch_says_it_is_of_the_messages():
    names = [n for _, n in _mine()]; assert len(names) == len(set(names)) >= 20 and all(n.startswith('Messages, ') for n in names)


def test_the_switch_leaves_all_of_it_out():
    say = "import engine, inbox; print(sum(f.__module__ == 'inbox' for _, _, f in engine.PATCHES))"
    def count(v): return int(subprocess.run([sys.executable, '-c', say], cwd=os.path.join(ROOT, 'builder'), env={**os.environ, 'OUTLIER_INBOX': v}, capture_output=True, text=True, check=True).stdout)
    assert count('0') == 0 and count('1') == len(_mine())


def test_shared_headings_are_listed():
    assert set(I.SHARED) <= set(I.HEADINGS) and len(set(I.SHARED)) == len(I.SHARED)


def test_boxes_drawn_at_their_own_height_are_not_the_two_that_cannot():
    """FM's Agent Feedback and work permit fill the height they are given: without one they are drawn over each other"""
    assert I.LEAST and all(v >= 1 for v in I.LEAST.values()) and not [n for n in I.LEAST if 'AgentFeedback' in n or n.startswith('WorkPermit') and n != 'WorkPermitStatusNews']
