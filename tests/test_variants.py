"""The skin folder per screen shape (variants.py): 21:9 is the skin folder exactly; 16:9 is it plus declared changes."""
import os, sys

import pytest

sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'builder'))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'tools'))
import variants as V

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SKIN = os.path.join(ROOT, 'skin', 'outlier')


def _files(root):
    out = {}
    for d, _, names in os.walk(root):
        for n in names:
            p = os.path.join(d, n)
            out[os.path.relpath(p, root).replace(os.sep, '/')] = open(p, 'rb').read()
    return out


def _skin(tmp_path, sheet):
    """a skin folder with one sheet and an empty 16:9 folder beside it; bytes, so the same on Windows (whose text mode
    would write \\r\\n and break the exact comparisons below)"""
    base = tmp_path / 'skin' / 'outlier'; (base / 'styles').mkdir(parents=True)
    (tmp_path / 'skin' / 'variants' / '16x9').mkdir(parents=True)
    (base / 'skin.json').write_bytes(b'{"Name": "Outlier"}')
    (base / 'styles' / 'a.uss').write_bytes(sheet.encode('utf-8'))
    return base


def test_21x9_skin_is_the_base_byte_for_byte():
    assert V.skin(SKIN, '21:9') == _files(SKIN)


def test_aspects_match_the_engine():
    import engine
    assert V.ASPECTS == engine.ASPECTS


def test_released_shapes():
    """21:9 ships; 16:9 ships only after its in-game check (plan task 7), when RELEASED gains it"""
    assert set(V.RELEASED) <= set(V.ASPECTS) and '21:9' in V.RELEASED


def test_what_a_shape_adds_to_a_sheet_comes_after_its_edits(tmp_path, monkeypatch):
    base = _skin(tmp_path, '.x { width: 1px; }\n'); over = tmp_path / 'skin' / 'variants' / '16x9'; (over / 'styles').mkdir()
    (over / 'styles' / 'a.add.uss').write_bytes(b'.x { height: 2px; }\n')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.x', {'width': '3px'})]})
    got = V.skin(str(base), '16:9')
    assert got['styles/a.uss'] == b'.x { width: 3px; }\n.x { height: 2px; }\n' and 'styles/a.add.uss' not in got
    (over / 'styles' / 'b.add.uss').write_bytes(b'')
    with pytest.raises(ValueError): V.skin(str(base), '16:9')


def test_twenty_columns_of_tiles_stand_beside_the_strip():
    """FM: columns = floor((page - 24 + 16) / 82.03); a page has 12 free at each side. The numbers of RailFoldRule.cs are the sheet's"""
    import re
    css = V.skin(SKIN, '16:9')['styles/navigation.uss'].decode(); num = lambda sel, prop: float(re.findall(re.escape(sel) + r' \{[^}]*?\b' + prop + r': (-?\d+)px', css)[-1])
    page = '.olr-railed.olr-railed-slim .main-menu-layer-body.main-menu-layer-body'; left, right = num(page, 'left'), num(page, 'right')
    columns = lambda wide: int((wide - 24 + 16) / 82.03)
    assert columns(1680 - left - right) == 20 and columns(2257.5 - left - right) == 27                             # and at 21:9 what there was before the list
    assert not re.search(r'(?<!olr-railed)\.olr-railed-slim ', css)                                                      # a match and team selection have no list: whole width
    strip = num('.olr-rail-slim', 'width'); assert left + 12 >= strip + 4 and right + 12 >= 4                      # free of the strip and of the edge
    rule = open(os.path.join(ROOT, 'plugin', 'Outlier', 'RailFoldRule.cs'), encoding='utf-8').read()
    assert f'Strip = {strip:g}f, List = {num(".olr-rail-open", "width"):g}f' in rule
    icon = num('.olr-rail-slim .olr-nav-main', 'padding-left') + 3
    assert abs(icon + 8 - (strip - 1) / 2) <= 1 and icon + 16 + num('.olr-rail-slim .olr-ico', 'margin-right') >= strip   # the icon in its middle, the name past its edge
    assert V.skin(SKIN, '21:9')['styles/navigation.uss'].decode().count('.olr-rail-slim {') == 1                   # either shape can have it (Preferences)


def test_unknown_aspect_raises():
    with pytest.raises(ValueError):
        V.skin(SKIN, '4:3')


def test_16x9_overlay_replaces_files(tmp_path, monkeypatch):
    base = _skin(tmp_path, '.x { width: 1px; }\n')
    over = tmp_path / 'skin' / 'variants' / '16x9'; (over / 'assets').mkdir(parents=True)
    (over / 'skin.json').write_bytes(b'{"Name": "Outlier", "x": 1}')
    (over / 'assets' / 'new.png').write_bytes(b'png')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': []})
    got = V.skin(str(base), '16:9')
    assert got['skin.json'] == b'{"Name": "Outlier", "x": 1}'
    assert got['assets/new.png'] == b'png'
    assert got['styles/a.uss'] == b'.x { width: 1px; }\n'


def test_edit_replaces_adds_and_removes_properties(tmp_path, monkeypatch):
    sheet = ('/* note */\n.a.a.a {\n    width: 760px;\n    min-width: 760px;\n    flex-grow: 0;\n}\n\n'
             '.b { color: red; }\n')
    base = _skin(tmp_path, sheet)
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [
        ('styles/a.uss', '.a.a.a', {'width': None, 'min-width': '380px', 'flex-grow': '1', 'flex-shrink': '1'})]})
    got = V.skin(str(base), '16:9')['styles/a.uss'].decode()
    assert got == ('/* note */\n.a.a.a {\n    min-width: 380px;\n    flex-grow: 1;\n    flex-shrink: 1;\n}\n\n'
                   '.b { color: red; }\n')


def test_edit_can_drop_a_whole_rule(tmp_path, monkeypatch):
    base = _skin(tmp_path, '.a { color: red; }\n\n.b, .c { color: blue; }\n')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.b, .c', None)]})
    assert V.skin(str(base), '16:9')['styles/a.uss'].decode() == '.a { color: red; }\n\n'


@pytest.mark.parametrize('sheet', ['.b { color: red; }\n', '.a { color: red; }\n.a { width: 2px; }\n'])
def test_edit_must_match_exactly_one_rule(tmp_path, monkeypatch, sheet):
    base = _skin(tmp_path, sheet)
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.a', {'width': '1px'})]})
    with pytest.raises(ValueError):
        V.skin(str(base), '16:9')


def test_a_missing_16x9_folder_raises(tmp_path, monkeypatch):
    """a 16:9 package without skin/variants would install the 21:9 pictures squeezed: refused, not silent (review)"""
    base = _skin(tmp_path, '.a { color: red; }\n')
    (tmp_path / 'skin' / 'variants' / '16x9').rmdir()
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': []})
    assert V.skin(str(base), '21:9')                      # 21:9 needs no folder of its own
    with pytest.raises(ValueError):
        V.skin(str(base), '16:9')


def test_a_property_declared_twice_in_the_rule_raises(tmp_path, monkeypatch):
    """the later of two declarations wins in USS, so setting only the first would change nothing: refused (review)"""
    base = _skin(tmp_path, '.a { width: 1px; width: 2px; }\n')
    monkeypatch.setattr(V, 'USS_EDITS', {'16:9': [('styles/a.uss', '.a', {'width': '3px'})]})
    with pytest.raises(ValueError):
        V.skin(str(base), '16:9')


def test_declared_16x9_edits_apply_to_the_real_skin():
    V.skin(SKIN, '16:9')          # raises if a declared selector is gone or doubled


# ---- the 16:9 skin itself (plan task 5): the same checks the 21:9 skin passes, and pictures drawn for the screen

def _materialise(tmp_path, aspect):
    root = tmp_path / 'outlier'
    for rel, data in V.skin(SKIN, aspect).items():
        p = root / rel
        p.parent.mkdir(parents=True, exist_ok=True)
        p.write_bytes(data)
    return root


def test_16x9_skin_within_budget(tmp_path):
    import perf_budget as pb
    _, fails = pb.check_skin(str(_materialise(tmp_path, '16:9')), pb.MORE_169)
    assert fails == []


def test_16x9_skin_single_owner(tmp_path):
    import ownership as TO
    assert TO.new_clashes(str(_materialise(tmp_path, '16:9'))) == []


def test_21x9_skin_single_owner():
    import ownership as TO
    assert TO.new_clashes(SKIN) == []


def test_16x9_skin_specificity_stable():
    import specificity as TS
    for rel, data in V.skin(SKIN, '16:9').items():
        if rel.endswith('.uss'):
            css = data.decode('utf-8')
            assert TS.rewrite(css) == css, rel


def _png_size(data):
    assert data[:8] == b'\x89PNG\r\n\x1a\n'
    return int.from_bytes(data[16:20], 'big'), int.from_bytes(data[20:24], 'big')


def test_16x9_pictures_are_screen_shaped():
    """the eight art and eight grid tiles are quarters and halves of a 2560 x 1440 screen, drawn for it (not the 21:9
    pictures squeezed to 74% of their width), and the 21:9 pictures stay 860 x 720"""
    over = os.path.join(ROOT, 'skin', 'variants', '16x9', 'assets')
    wide, narrow = V.skin(SKIN, '21:9'), V.skin(SKIN, '16:9')
    for kind in ('art', 'grid'):
        for r in range(2):
            for c in range(4):
                rel = f'assets/olr-{kind}-{r}{c}.png'
                assert os.path.isfile(os.path.join(over, f'olr-{kind}-{r}{c}.png')), rel
                assert _png_size(narrow[rel]) == (640, 720), rel
                assert _png_size(wide[rel]) == (860, 720), rel
    # the washes scale and crop at any shape: one file for both
    for rel in ('assets/olr-backdrop.png', 'assets/olr-bd-wash.png'):
        assert narrow[rel] == wide[rel]
        assert not os.path.exists(os.path.join(over, os.path.basename(rel)))


def _rule(css, selector):
    import re
    hits = [m.group(2) for m in re.finditer(r'([^{}]+)\{([^{}]*)\}', V._masked(css)) if V._norm(m.group(1)) == selector]
    assert len(hits) == 1, selector
    return {k.strip(): v.strip() for k, _, v in (d.partition(':') for d in hits[0].split(';')) if k.strip()}


def _px(v):
    assert v.endswith('px'), v
    return float(v[:-2])


ATW = '.olr-atw-{0}.olr-atw-{0}.olr-atw-{0}'
FEATURE_W = 2 * 312 + 16 + 2 * 14 + 2   # two of FM's large news tiles (.news-tile-size_large 312) and the 16 between, padding, border
PAGE_LOSS = 2061.5 - 1680               # 21:9's page beside the main page list (navigation.py); the page is this much narrower at 16:9 (FM keeps 945 units of height)


def _atw_least(css):
    """the least width Around The World's row of columns takes: each column's width or least width, the gaps between"""
    gap = _px(_rule(css, ATW.format('col'))['margin-right'])
    stories, transfers, hub = (_rule(css, ATW.format(k)) for k in ('stories', 'transfers', 'hub'))
    least = lambda r: _px(r.get('min-width') or r['width'])
    return FEATURE_W + least(stories) + least(transfers) + least(hub) + 3 * gap


def test_16x9_atw_columns_fit_the_narrower_page():
    """21:9's row fits its page in game (A5 audit: Around The World full, nothing cut), so a 16:9 row whose least width
    is at most 21:9's less the 381.5 units the page loses fits too; the hub keeps a least width and shares the rest"""
    wide = V.skin(SKIN, '21:9')['styles/rework.uss'].decode()
    narrow = V.skin(SKIN, '16:9')['styles/rework.uss'].decode()
    assert _atw_least(narrow) <= _atw_least(wide) - PAGE_LOSS
    hub = _rule(narrow, ATW.format('hub'))
    assert 'width' not in hub and _px(hub['min-width']) >= 4 * 82   # FM's 4xN league table: four card columns
    assert hub['flex-grow'] == '1' and hub['flex-shrink'] == '1'
    assert _rule(narrow, ATW.format('stories'))['flex-grow'] == '1'
    assert _rule(wide, ATW.format('hub'))['width'] == '700px'          # FM's two leagues side by side
    assert _atw_least(wide) <= 2061.5 - 2 * 14                         # .olr-atw's padding


def _has_rule(css, selector):
    import re
    return sum(1 for m in re.finditer(r'([^{}]+)\{([^{}]*)\}', V._masked(css)) if V._norm(m.group(1)) == selector)


def test_supporters_numbers_are_fms_own():
    """the Supporter Profile band was made for the 19 columns its tile had at 21:9 before the main page list took two"""
    for aspect in V.ASPECTS:
        assert 'numeric-values-container' not in V.skin(SKIN, aspect)['styles/ultrawide.uss'].decode()


CARD = '.olr-fullsquad-pitch .playerindicator_container.playerindicator_container.playerindicator_container'


def test_16x9_full_squad_cards_fit_the_pitch_and_the_names():
    """16:9 checks 1-2 (20 Dec, S7, dump c2spl): 21:9's 330-unit cards overlapped at 16:9 and FM's own (208.3) cut names
    at 108.5 units with 55 units between card columns. At 16:9 the pitch's six lines are 262.2 units apart (1,573.3 / 6;
    D (C) sits at 263.4), so a card leaves a gutter to the next column's and still gives the save's longest names room:
    the numbers column takes 20.1 and the stars 79.6 of the card (c2spl)"""
    wide = _rule(V.skin(SKIN, '21:9')['styles/ultrawide.uss'].decode(), CARD)
    narrow = _rule(V.skin(SKIN, '16:9')['styles/ultrawide.uss'].decode(), CARD)
    assert wide == {'max-width': '300px', 'width': '300px'}
    assert (2061.5 - 106.7) / 6 - 300 >= 20                               # beside the main page list, the same gutter
    assert narrow['width'] == narrow['max-width']
    card = _px(narrow['width'])
    assert 1573.3 / 6 - card >= 20                                        # a gutter between columns, as 21:9's ~30
    assert card - 20.1 - 79.6 >= 136.4 + 2                                # "Aleksandar Spasojević" at 12 px, whole


def test_full_squad_card_position_stays_on_one_line():
    """16:9 checks 1-2 (20 Dec, S7): FM's .body-xs-strong sets white-space normal and the card's position label is only
    as wide as its text, so "D (C)" broke across two lines with room to spare. Both shapes keep it on one line"""
    for aspect in V.ASPECTS:
        rule = _rule(V.skin(SKIN, aspect)['styles/ultrawide.uss'].decode(), '#player-indicator-top > .body-xs-strong')
        assert rule == {'flex-shrink': '0', 'white-space': 'nowrap'}, aspect


def test_16x9_shows_fms_count_of_the_bookmarks_left_to_the_menu():
    """16:9 check (20 Dec, S4): at 16:9 the bar keeps FM's own count of bookmarks (patches.all_bookmarks), so FM's "(+N)"
    beside the menu must show again; 21:9 lists every bookmark and hides it. The bookmarks' other rules stay"""
    wide = V.skin(SKIN, '21:9')['styles/chrome.uss'].decode()
    narrow = V.skin(SKIN, '16:9')['styles/chrome.uss'].decode()
    assert _has_rule(wide, '#BookmarksText') == 1
    assert _has_rule(narrow, '#BookmarksText') == 0
    for sel in ('#BookmarksList',
                '#BookmarksList .bookmarks-button.bookmarks-button.bookmarks-button, '
                '#BookmarksPopupWidget.bookmarks-button.bookmarks-button'):
        assert _has_rule(narrow, sel) == 1, sel


def test_16x9_bookmarks_sit_beside_their_count_at_the_bars_end():
    """16:9 check 2 (20 Dec, S4, dump c2bkm): FM fits its count of bookmarks to its own fixed width for the layout, not
    to the bar (GameWorldTabsAndBookmarksModule.UpdateMaxBookmarks measures each label against the breakpoint's width),
    so a list that took the bar's free width left 188 units on Squad Planner (list 599.4, its four bookmarks 411.2) and
    about 500 on the Portal empty between the last bookmark and its "(+9)". 21:9, which lists every bookmark, keeps the
    list filling the bar; at 16:9 the section tabs take the free width, as in FM's own bar (their .flex-grow-class),
    and the bookmarks' slot hugs the bookmarks, the "(+N)" and the menu button"""
    wide = V.skin(SKIN, '21:9')['styles/chrome.uss'].decode()
    narrow = V.skin(SKIN, '16:9')['styles/chrome.uss'].decode()
    assert _rule(wide, '#SecondaryNavigationBarTabs') == {'flex-grow': '0', 'flex-shrink': '0'}
    assert _rule(wide, '.olr-bookmarks-slot.olr-bookmarks-slot')['flex-grow'] == '1'
    assert _rule(narrow, '#SecondaryNavigationBarTabs') == {'flex-grow': '1', 'flex-shrink': '0'}   # never squeezed
    assert _has_rule(narrow, '.olr-bookmarks-slot.olr-bookmarks-slot') == 0
    # the bookmarks area still gives way rather than push the bar past the window's edge on a crowded screen
    area = _rule(narrow, '.tile-mockups-navigation-hi-res-bookmarks-secondary-nav'
                         '.tile-mockups-navigation-hi-res-bookmarks-secondary-nav'
                         '.tile-mockups-navigation-hi-res-bookmarks-secondary-nav')
    assert area['flex-shrink'] == '1' and area['min-width'] == '0' and area['overflow'] == 'hidden'



PREDICTION_BAR = '#MatchPreviewTileMatchPrediction .progress-bar-track.progress-bar-track'


def test_4x4_match_prediction_rows_fit_their_tile():
    """16:9 checks 1-2 (20 Dec, S10): FM's 4x4 match preview (the Fixture Schedule's 4-column slot; its main container is
    287.9 units, dump c2fsr) lays each prediction row out at its content's width and centres it, and UI Toolkit doesn't
    narrow a box sized by its content to its parent (dump B23-s17-tn-form: the Form block 301.1 in a 255.9-unit half),
    so a row of about 355 lost its position and percentage at both edges. Only the 4x4 names its prediction
    #MatchPreviewTileMatchPrediction; its bar is made narrower, as the 8x4's is, so the widest row fits: position 32.2
    and its gap 3.9, crest 15.8 and its gap 3.9 (dump B31-s35-pred), the name's fixed 140, the bar and its margins, and
    the percentage (FM's box is 35, inline; counted here as "100%" would need, 40.5 at 14 px plus the 1.9 the dump's
    "45%" carries over its text, so the bound holds either way). Both shapes: the tile is as wide."""
    for aspect in V.ASPECTS:
        css = V.skin(SKIN, aspect)['styles/matchday.uss'].decode()
        bar = _rule(css, PREDICTION_BAR)
        assert _rule(css, '#MatchPrediction .olr-mp-team.olr-mp-team.olr-mp-team')['width'] == '140px'
        row = 32.2 + 3.9 + 15.8 + 3.9 + 140 + _px(bar['margin-left']) + _px(bar['max-width']) + _px(bar['margin-right']) \
            + 40.5 + 1.9
        assert row <= 287.9, (aspect, row)
        assert _px(bar['max-width']) >= 30                                  # still a bar to read
        assert _has_rule(css, '#MatchPreviewTileMatchPrediction') == 0      # capping the template alone changed nothing
        assert _rule(css, '.olr-mp-left .progress-bar-track.progress-bar-track') == {'max-width': '60px'}   # 8x4 as before
