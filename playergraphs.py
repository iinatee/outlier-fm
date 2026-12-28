"""A player's own page > Performance > Player Analytics, with the graphs chosen as on the Data Hub (Nathan 26 Dec 2026, on 0.40.0: "I want
a similar visual selection screen as in the data hub under team and player analytics."). FM's page has its title, a button for a pop-up
and rows of four graphs. Here it gets a line between title and button and a place for the list under them, both without any height until
the plugin fills them (Picker.cs), and its graphs are tagged for TileRows.cs, which lays them out to fill the page. Without the plugin
the page is FM's. Imported in patches.py."""
from engine import GAMEWORLD, patch
from negotiation import _box, _kind, _parent
from pitch import Inline
from popup import Unexpected, _only, _open, _set

PAGES = ('PlayerPerformanceDataBlock_8x8', 'PlayerPerformanceDataBlock_12x8', 'PlayerPerformanceDataBlock_16x8')
LINE, LIST = 'OlrGraphLine', 'OlrGraphList'                                     # Picker.LineName, Picker.Slot
SHEET = 'olr-sheet'                                                             # graphs on the page itself, without boxes (character.uss)
HUB, PARTS = 'Data Hub', 'DataHubTabsContent'                                   # the Data Hub and what holds its parts
TAGS = ('olr-dh-rows', 'olr-man-graphs', SHEET)                                 # as the Data Hub's grids (ultrawide_port.py); ManPage.Class
TILE = 378.0                                                                    # the Data Hub's: FM's own way to fill a row, until the plugin does


@patch(GAMEWORLD, "Player's page, Player Analytics: a place for the Data Hub's list of graphs")
def graphs(ctx):
    for name in PAGES:
        t = _open(ctx, name); css = Inline(ctx, t); uid = 1710410001
        top = _only(t.named('TopFrame'), 'the title line'); frame = _parent(t, top)
        scroll = _only((r for r in t.children(frame) if _kind(t, r) == 'SIScrollView'), "the graphs' scroll view")
        grid = _only((r for r in t.refs if _kind(t, r) == 'GridSelector'), 'the graphs')
        kids = t.children(top)
        if len(kids) != 2 or [_kind(t, k) for k in kids] != ['SIText', 'SIVisible']: raise Unexpected(f'{name}: the title line holds {[_kind(t, k) for k in kids]}')
        line = _box(t, top, ['row-direction-normal', 'align-items-center'], LINE, uid, at=1)
        css.put(top, min_height=34.0, align_items='center')                      # the colour key's height: the same before and after FM's button gives way
        css.put(line, flex_grow=1, flex_shrink=1, margin_left=28.0)
        room = _box(t, frame, ['align-self-stretch-class'], LIST, uid + 1, at=t.children(frame).index(scroll))
        css.put(room, flex_shrink=0)
        for c in TAGS: t.add_class(grid, c)
        _set(t, grid, DynamicColumnsNumber=1, FixedElementSize=TILE, StretchElements=1)
        t.add_class(_only(t.named('HasScoutedInfoSwitch'), 'the page'), 'flex-grow-class')
        css.save(); t.save()
    return f'{len(PAGES)} sizes of the page'


@patch(GAMEWORLD, "Data Hub: its graphs stand on the page, as a player's own do")
def sheet(ctx):
    t = _open(ctx, HUB)
    t.add_class(_only(t.named(PARTS), "the Data Hub's parts"), SHEET)
    t.save()
    return PARTS
