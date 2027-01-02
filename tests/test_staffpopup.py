"""The staff pop-up (staffpopup.py): its measures add up, the longest names have room, every list has a height, and its captions are plain. That it
fits FM's own templates shows in the patch run: a template it wasn't written for is a SKIP and stays FM's."""
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
import engine
import patches  # noqa: F401  (registers them)
import staffpopup as S
import taken

with open(S.__file__, encoding='utf-8') as f: SOURCE = f.read()


def test_the_columns_fill_the_panel(): assert S.LEFT - 4 <= sum(S.COLUMNS) <= S.LEFT - 2      # its edges are 1 each


def test_the_card_fits_both_screens(): assert S.PAD * 2 + S.LEFT + S.GAP + S.SIDE < 1300 and S.PAD * 2 + S.BANNER + S.GAP + S.MAIN < 600


def test_every_attribute_has_its_row():
    below = lambda *paths: S.HEAD + sum(S.ROWS[p] for p in paths) * S.ROW
    assert sum(S.ROWS.values()) == 24 and S.MAIN - 20 >= below(S.COACHING)
    assert S.MAIN - 20 >= below(S.MENTAL) + S.GAP + below(S.SCOUTING, S.MEDICAL)
    assert S.MAIN - 20 >= below(S.KNOWLEDGE) + S.GAP + S.HEAD + 5 * 24                       # and five tendencies


def test_the_longest_names_are_whole():
    """widths measured for the owner's PC (tools/fm-textwidth); a row has 8 at each side, a lit edge of 2 and the figure's 28"""
    for column, name in zip(S.COLUMNS, (177, 148, 172)): assert column - 20 - 16 - 2 - 28 >= name
    assert S.COLUMNS[3] - 20 >= 168 and S.SIDE - 2 - 24 >= 198 and S.SIDE - 4 - 16 - 15 - 4 >= 169      # a qualification, a club, a job


def test_a_director_has_no_attributes_and_no_jobs():
    assert SOURCE.count('= _no_attributes(b, ') + SOURCE.count('(_no_attributes(b, ') + SOURCE.count(', _no_attributes(b, ') == 2 and "'person.DeterminationAttribute.PropertyValue', 2, 0" in SOURCE


def test_the_career_and_the_jobs_have_room_beside_the_attributes():
    whole = S.BANNER + S.GAP + S.MAIN; jobs = 8 + S.TITLE + S.TAB + S.UNDER + S.JOB_ROWS * S.ROW + 6
    assert whole - jobs - S.GAP >= 8 + S.HEAD + S.SPELLS * S.SPELL_ROW and S.BANNER + S.GAP + S.INFO >= 8 + S.HEAD + 3 * S.SPELL_ROW


def test_every_patch_is_registered_before_the_hand_cursor():
    at = [i for i, p in enumerate(engine.PATCHES) if p[2].__module__ == 'staffpopup']; hands = [i for i, p in enumerate(engine.PATCHES) if p[2].__module__ == 'hands']
    assert len(at) == 5 and max(at) < min(hands)


def test_the_row_written_over_is_not_one_fm_asks_for(): assert S.HISTORY[1] not in taken.outside() and S.JOBS[1] not in taken.outside()


def test_the_attributes_go_by_the_job_pressed_or_else_by_their_own():
    """the side FM shows while nothing was pressed comes first. FM's own first choice, the job that suits best, isn't theirs"""
    assert "zip(self.when(parent, PICKED, 'flex-no-shrink-class', inner=()), (HIS, PICKED + '.JobType'))" in SOURCE and S.HIS == 'person.ContextJob.JobType'
    assert SOURCE.count('b.holds(root, PICKED, ROLE') == 1 and "sets['ReferenceVariables'], sets['BindFunction'], maps['Mappings'] = [], keep, []" in SOURCE


def test_the_four_kinds_have_room():
    """at 11 units on the owner's PC: 65, 55, 50 and 46. 2 Jan 2027, of four boxes with nothing round their words: "Can these headers also be cleaner." """
    words = (65, 55, 50, 46); between = (S.SIDE - 2 - 2 * 12 - sum(words)) / 3
    assert S.WORD == 11 and between >= 12 and between >= 2 * S.BESIDE      # a tab can be pressed up to the next


def test_the_open_kind_is_told_by_its_number_on_the_pop_up_and_on_the_page():
    """FM's own comparison said no until one of the four had been pressed. Both templates get the same tab, without a box"""
    assert SOURCE.count("_tab(t, ink, ") == 3 and "int_class_args('selectedtab', 2, k, OPEN, SHUT)" in SOURCE and S.OPEN.endswith('active-true') and S.SHUT.endswith('active-false')
    assert all(S.NO_BOX[f'border_{e}_width'] == 0 for e in ('top', 'right', 'bottom', 'left')) and S.NO_BOX['background_color'][3] == 0 and S.KINDS == ('managerial', 'coaching', 'scouting', 'medical')


def test_captions_are_plain_nouns():
    words = set(re.findall(r"(?:heading|fact)\([^,]+(?:\([^)]*\))?, '([^']+)'", SOURCE)); assert {'Coaching', 'Preferred jobs', 'Career', 'Style'} <= words
    assert not [w for w in words - {'Role:'} if re.search(r'[.!?:,]', w)]
