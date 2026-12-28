"""Footedness out of 20 (feet.py): the colour table's rows, on a stand-in for FM's (no game files in the repo). That the templates
fit shows in the patch run."""
import os, sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
import pytest
import patches
import feet
from popup import Unexpected
from test_popup import FakeObject


def _table(keys):
    cols = {'Key': list(keys), 'StyleClass': ['s%d' % k for k in keys], 'XXLLeftImage': ['l%d' % k for k in keys]}
    return FakeObject({'references': {'RefIds': [{'rid': i, 'data': {'m_name': n, 'm_rows': r}} for i, (n, r) in enumerate(cols.items())]}})


def _bands(o):
    feet.bands(type('C', (), {'objs': {'FootednessDataCollection': o}}))
    return {r['data']['m_name']: r['data']['m_rows'] for r in o.saved['references']['RefIds']}


def test_every_value_keeps_fms_picture_and_takes_the_attribute_bands_fill():
    c = _bands(_table(feet.FM_STEPS))
    def row(v): return next(i for i, k in enumerate(c['Key']) if v <= k)
    for v in range(1, 21):
        assert c['XXLLeftImage'][row(v)] == 'l%d' % next(k for k in feet.FM_STEPS if v <= k)
        assert c['StyleClass'][row(v)] == next(f for k, f in feet.BANDS if v <= k)


def test_the_bands_are_the_attribute_scales():
    # 16 to 19 and 20 share a fill
    assert [k for k, _ in feet.BANDS] == [k for k, _ in patches.OLR_ATTR_BANDS if k not in (19, 999)] + [20]


def test_another_table_is_left_alone():
    o = _table([1, 2, 3])
    with pytest.raises(Unexpected): _bands(o)
