"""Data Hub > Last Match (lastmatch.py): the page's plan, without FM's files."""
import os, re, sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import lastmatch as L                                                          # noqa: E402


def test_two_wide_graphs_over_four_fill_the_twenty_columns():
    for y in (0, 4):
        row = sorted((x, w) for x, top, w in L.PLACES.values() if top == y)
        at = 0
        for x, w in row: assert x == at; at += w
        assert at == 20
    assert [sum(y == top for _, y, _ in L.PLACES.values()) for top in (0, 4)] == [2, 4]


def test_the_lower_graphs_get_the_ninth_row_and_a_pitch_fills_their_width():
    row = 84                                                                   # nine rows in the 742 the page has under its head
    wide, high = 6 * 82 - 16 - 24, L.LOW * row - 16 - 37 - L.FOOT - L.LINES['21:9'] - L.KEY - 8        # 37, 24: a tile's title and edges
    assert L.TOP + L.LOW == 9 and wide * 68 / 105 - 8 <= high <= wide * 68 / 105 + 20      # 8 low = 12 narrower than the tile


def test_a_pitch_fits_its_narrower_tile_at_16_9():
    wide, high = 5 * 82 - 16 - 24, L.LOW * 84 - 16 - 37 - L.FOOT - L.LINES['16:9'] - L.KEY - 8
    assert wide * 68 / 105 <= high                                             # as wide as the tile, with three lines of words under it
    assert L.POP[0] * 82 + 2 * 24 <= 1680


def test_the_pass_maps_pop_up_has_room_for_its_three_columns():
    wide = L.POP[0] * 82 - 16 - 2 * L.HOLD
    pitch = wide - L.TEXT - 2 * L.GAP - 1 - 20 - L.LIST
    high = L.POP[1] * 82 - 16 - L.HOLD - 4 - 28
    assert pitch >= 640 and 1.35 <= pitch / high <= 1.6                        # drawn 640 x 415
    assert 26 + 11 * 35 + 28 <= L.POP[1] * 82 - 16 - L.HOLD - 4               # the heading, eleven players, the two buttons


def test_the_plugin_knows_the_names_the_templates_give():
    py = open(os.path.join(ROOT, 'builder', 'lastmatch.py'), encoding='utf-8').read() + open(os.path.join(ROOT, 'builder', 'setpieces.py'), encoding='utf-8').read()
    cs = ''.join(open(os.path.join(ROOT, 'plugin/Outlier', n), encoding='utf-8').read() for n in ('LastMatch.cs', 'SetPiecePage.cs', 'ZoneMaps.cs'))
    given = set(re.findall(r"'(olr-(?:lm|sp)-[a-z]+)'", py)) - {'olr-lm-names', 'olr-lm-rule', 'olr-sp-rule'}
    for name in given: assert name in cs or f'"{name[7:]}"' in cs or f'Prefix + "{name[7:]}"' in cs, name


def test_the_two_buttons_do_not_cut_their_letters():
    """the run of 0.46.1: the foot of the y in Key Findings and Player Statistics was gone"""
    py = open(os.path.join(ROOT, 'builder', 'lastmatch.py'), encoding='utf-8').read()
    assert "t.named('TabButtons')" in py and "css.put(k, overflow='visible', flex_shrink=0)" in py


class _Factory:
    def __init__(self, **row): self.tree = {'m_rowData': [dict(m_id='player', m_defaultWidth=200.0), dict(m_id='condition', m_defaultWidth=45.0, m_minimumWidth=45.0, m_allowWidthAutoResizing=0, **row)]}
    def read_typetree(self): return self.tree
    def save_typetree(self, tree): self.tree = tree


def test_the_condition_column_has_room_for_its_heading():
    """the run of 0.46.2: "Condit..." over the players' table"""
    f = _Factory(); ctx = type('Ctx', (), {'objs': {'PlayerStatsExtendedFactory': f}})()
    assert L.condition(ctx) == '72 wide'
    player, row = f.tree['m_rowData']
    assert row['m_defaultWidth'] == row['m_minimumWidth'] == L.CONDITION and player['m_defaultWidth'] == 200.0
    try: L.condition(ctx)
    except L.Unexpected: return
    raise AssertionError('another width than FM\'s was taken')


def test_the_players_tab_is_named_for_the_plugins_page():
    """the owner, 1 Jan 2027: FM's table of the players is a "Wildly unhelpful screen"; LastMatchMen.cs puts a page in its tab"""
    read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
    assert "name='olr-lm-men'" in read('builder', 'lastmatch.py') and 'MenTab = Prefix + "men"' in read('plugin', 'Outlier', 'LastMatch.cs')
    men = read('plugin', 'Outlier', 'LastMatchMen.cs')
    assert 'Settings.On("LastMatchPlayers")' in men and 'new("LastMatchPlayers"' in read('plugin', 'Outlier', 'Settings.cs')
    # 0.56.0: outside the grid of Key Findings FM has the match under this name only, and the tab isn't there before it is opened
    assert '"selectedfixture"' in men and 'TeamHeat.Find' not in men and 'ClubStage.Into(_page, _host)' in men
    assert 'LastMatchMen.Tick' in read('plugin', 'Outlier', 'Probe.cs') and 'LastMatchMen.NewSave' in read('plugin', 'Outlier', 'SaveLoad.cs')
