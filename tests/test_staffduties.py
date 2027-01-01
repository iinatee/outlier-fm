"""staffduties.py: what can be checked without FM's files"""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine  # noqa: E402
import patches  # noqa: E402,F401
import staffduties as sd  # noqa: E402

read = lambda *p: open(os.path.join(ROOT, *p), encoding='utf-8').read()
CODE, SHARP = read('builder', 'staffduties.py'), read('plugin', 'Outlier', 'StaffDuties.cs')
MINE = [p for p in engine.PATCHES if p[1].startswith('Responsibilities:')]


def test_at_16_9_fms_page_stays():
    class Ctx: aspect = '16:9'; env = None
    assert len(MINE) == 8 and all(isinstance(fn(Ctx()), engine.Unused) for _, _, fn in MINE)


def test_the_plugin_looks_for_names_that_are_there():
    wanted = set(re.findall(r'"(OlrDuty\w+)"', SHARP)); given = set(re.findall(r"'(OlrDuty\w+)'", CODE))
    assert len(wanted) >= 8 and wanted <= given   # its list at the left is found by FM's own name (ListName)


def test_every_class_has_a_rule_and_every_rule_is_used():
    rules = re.sub(r'/\*.*?\*/', '', read('skin', 'outlier', 'styles', 'tactics.uss'), flags=re.S)
    assert set(re.findall(r"'(olr-duty[a-z-]*)'", CODE)) == set(re.findall(r'\.(olr-duty[a-z-]*)', rules))


def test_a_row_has_room_for_its_words():
    # half of the page on the owner's screen (2,027), less the areas, FM's scroll bar, the gap, the outline
    half = (2027 - sd.AREAS - sd.GAP - 14 - sd.GAP) / 2 - 2
    assert half - 3 * sd.SIDE - sd.ENDS >= 400
    assert 2 * 14 * 1.51 + 2 * 12 * 1.51 + 1 + 4 <= sd.ROW          # two lines each: "Decide which <club> Under 19s staff should undertake coaching courses"


def test_each_new_part_has_numbers_of_its_own():
    starts = sorted(int(x) for x in re.findall(r'1793\d{6}', CODE)); assert len(starts) == 8 and all(b - a >= 10000 for a, b in zip(starts, starts[1:]))


def test_the_plugin_part_can_be_switched_off():
    assert 'new("StaffDuties"' in read('plugin', 'Outlier', 'Settings.cs') and 'Settings.On("StaffDuties")' in SHARP
    for f, call in (('Fade.cs', 'StaffDuties.Turned('), ('Probe.cs', 'StaffDuties.Tick('), ('SaveLoad.cs', 'StaffDuties.NewSave(')): assert call in read('plugin', 'Outlier', f)


def test_a_person_has_room_in_the_box():
    # The owner 25 Dec 22:25, on 0.35: "the outline is too tight": a name and a job under each other, FM's own outline in the box gone
    assert sd.CONTROL >= 14 * 1.51 + 12 * 1.51 + 4 and sd.CONTROL + 2 * 12 <= sd.ROW
    assert re.search(r'\.olr-duty-list \.si-dropdown__selection-field[^{]*\{\s*border-width: 0;', read('skin', 'outlier', 'styles', 'tactics.uss')) and "'olr-duty-list'" in CODE


def test_a_change_that_finds_no_row_never_brings_fms_page():
    choosing = SHARP[SHARP.index('private static void Choosing('):SHARP.index('private static VisualElement Row(')]
    assert 'Lost.Add(' in choosing and 'Fms(' not in choosing and 'a.Words(v, "ResponsibilityName"' in SHARP and 'Text(v, "ResponsibilityName"' not in SHARP


def test_both_tabs_have_one_width_at_the_left_and_one_foot():
    # The owner 26 Dec, on 0.36: "jumpy between windows"
    plan = read('plugin', 'Outlier', 'StaffDutiesPlan.cs'); left, foot = re.search(r'Left = (\d+), Foot = (\d+)', plan).groups()
    assert float(left) == sd.AREAS and float(foot) == sd.FOOT and 'Foot.style.display' not in SHARP


def test_who_has_it_is_asked_again_after_a_click_and_the_old_answers_let_go_first():
    # on 0.36: "Changes don't take immediate affect"; FM works nothing out anew for an ask that is still open
    read_ = SHARP[SHARP.index('private static bool Read('):SHARP.index('private static void Take(')]
    assert 0 < read_.index('_b.End(); _letGo = true;') < read_.index('_n = Asked(at, now)') and 'wasReleasedThisFrame' in SHARP and 'Refresh(' in SHARP[SHARP.index('private static void Closed('):][:200]


def test_the_tabs_are_given_back_as_soon_as_the_page_is_gone():
    tick = SHARP[SHARP.index('internal static void Tick('):SHARP.index('private static void Look(')]
    assert tick.index('Free();') < tick.index('now < _tick')


def test_a_click_is_heard_in_every_frame():
    # above 60 fps two of three frames are no beat, and Unity tells of a button that comes up in one frame only
    probe = read('plugin', 'Outlier', 'Probe.cs'); between = probe[probe.index('public static void Between()'):].split('\n    }')[0]
    assert 'if (StaffDuties.Listens) Run("staffduties", BDuties, t);' in between and 'BDuties = _ => StaffDuties.Listen()' in probe
    tick = SHARP[SHARP.index('internal static void Tick('):SHARP.index('private static void Look(')]; assert 'Listen(); if (_released)' in tick


def test_the_room_above_is_inside_the_pages_own_ground():
    # The owner 26 Dec, on 0.37: "what's with the black line?": the page itself had been moved down, and the ground under it showed
    assert 'margin_top=ABOVE' not in CODE and re.search(r'a\.name == "Card-frame".*"Header"\) a\.hierarchy\[i\]\.style\.marginTop = Above', SHARP)


def test_a_card_that_fails_costs_only_that_card():
    # 0.39.1: the staff's card had no name, failed in every frame, and with it every tip of Outlier's was stopped for the session
    tip = read('plugin', 'Outlier', 'Tip.cs'); shown = tip[tip.index('private static void ShowDrawn('):tip.index('private static string Where(')]
    assert 'try { Drawn(info, owner); }' in shown and 'info.Failed = true' in shown and shown.index('if (info.Failed)') < shown.index('try {')
    drawn = tip[tip.index('private static void Drawn('):tip.index('private static void HideDrawn(')]
    assert drawn.index('card.Key ??=') < drawn.index('_drawn.Show(') < drawn.index('_shownKey = key;')


def test_confirm_on_overview_is_the_one_for_responsibilities():
    # until 0.57 Overview had the plain template, whose Confirm is for advice and reports; FM sets another in it on its own page (Delegation)
    over = CODE[CODE.index('def overview('):CODE.index("def mine(")]
    assert 'p.whole(ends, DELEGATION, theirs' in over and 'p.instance(ends, SESSION' not in over and 'if CONFIRM not in confirms(t, ours): raise' in over and sd.CONFIRM == 0x67575a79
    class T: refs = {1: {'data': {'m_SerializedDataOverride': [{'m_SerializedData': {'rid': 2}}, {'m_SerializedData': {'rid': 3}}]}}, 2: {'data': {'Events': {'m_bytes': [1] * 40 + list(sd.CONFIRM.to_bytes(4, 'little'))}}}, 3: {'data': {}}}
    assert sd.confirms(T, 1) == [sd.CONFIRM]
