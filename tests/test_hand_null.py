"""UnityEngine.UIElements.Cursor has an == of its own, and the interop's throws when a side is null: from 0.13 to 0.16 the
hand cursor failed on every clickable element that way. In Hand.cs a Cursor is only asked "is null"."""
import os, re

HAND = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'plugin', 'Outlier', 'Hand.cs')


def test_a_cursor_is_never_compared_with_null_by_its_own_operator():
    code = re.sub(r'//[^\n]*', '', open(HAND, encoding='utf-8').read())
    assert not re.search(r'(?<![\w.])(_hand|c)\s*[!=]=\s*null', code)
