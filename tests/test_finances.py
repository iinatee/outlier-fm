"""The tables on Finances (finances.py): they fit the room beside the pie, and the plugin has their headings."""
import finances
import playerviews


def test_the_columns_fit_beside_the_pie():
    assert sum(w for w, _, _ in finances.COLUMNS.values()) <= finances.ROOM
    assert all(least <= w for w, least, _ in finances.COLUMNS.values())
    assert [c for c, (_, _, grow) in finances.COLUMNS.items() if grow > 0] == ['item']


def test_the_plugin_writes_the_short_headings():
    said = playerviews.data().splitlines()
    assert all(f'head|*|{c}|{h}' in said for c, h in finances.HEADS.items()) and set(finances.HEADS) < set(finances.COLUMNS)


def test_every_column_is_drawn_narrower_rather_than_cut():
    assert len(set(finances.CELLS)) == len(finances.COLUMNS)
