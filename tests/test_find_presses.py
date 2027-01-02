"""Find Players and Scout Reports: what is pressed on them reaches FindPress and ReportPress.

RecruitPages.Clicked looks at the verb first, for all of its pages. A word it takes for itself is one Find Players must not use, or
the press does nothing and no other test sees it (found before it went out: "show", the lists' own and the Transfer Activity's).
"""
import re
from pathlib import Path

PLUGIN = Path(__file__).resolve().parents[1] / "plugin" / "Outlier"


def verbs(text):
    return set(re.findall(r'case "(\w+)":', text))


def test_no_press_of_find_players_is_taken_by_the_page():
    pages = (PLUGIN / "RecruitPages.cs").read_text(encoding="utf-8")
    clicked = pages[pages.index("static void Clicked("):]
    clicked = clicked[:clicked.index("default:")]
    taken = verbs(clicked)
    own = verbs((PLUGIN / "FindPress.cs").read_text(encoding="utf-8"))
    assert {"cols", "fm"} <= taken and {"pos", "sel", "show", "most", "no"} <= own
    assert not taken & own
    reports = verbs((PLUGIN / "ReportRule.cs").read_text(encoding="utf-8"))
    assert {"rule", "undo", "tick", "list", "order", "step", "row"} <= reports and not taken & reports


def test_every_choice_of_find_players_is_one_of_its_presses():
    own = verbs((PLUGIN / "FindPress.cs").read_text(encoding="utf-8"))
    used = set()
    for f in PLUGIN.glob("Find*.cs"):
        if f.name not in ("FindRead.cs", "FindPress.cs", "FindRule.cs", "FindFacts.cs", "FindTable.cs"):
            used |= set(re.findall(r'"(tab|pos|sel|open|want|show|most|fresh|age|src|cut|role|with|mine|hide|cmp|no|league|quick|sort)(?::|")', f.read_text(encoding="utf-8")))
    assert {"pos", "sel", "show", "open"} <= used <= own


def test_every_choice_of_scout_reports_is_one_of_its_presses():
    """FindTable.cs is the table of both pages: what it presses, both know"""
    own = verbs((PLUGIN / "ReportRule.cs").read_text(encoding="utf-8"))
    words = r'"(list|open|pos|focus|order|all|sel|row|step|sort|tick|tickall|untick|rule|undo)(?::|")'
    used = set()
    for name in ("ReportPage.cs", "FindTable.cs"):
        used |= set(re.findall(words, (PLUGIN / name).read_text(encoding="utf-8")))
    assert {"list", "pos", "focus", "order", "step", "row", "tickall", "untick"} <= used <= own


def test_a_second_press_of_a_double_click_is_no_second_decision():
    """A decision brings the next report under the same button: the page's own presses ask FmButton.TooSoon as FM's do"""
    pages = (PLUGIN / "RecruitReports.cs").read_text(encoding="utf-8")
    press = pages[pages.index("FindPress.Did Press("):]
    assert press.index("FmButton.TooSoon(now)") < press.index("ReportPress.Do(")
    button = (PLUGIN / "FmButton.cs").read_text(encoding="utf-8")
    then = button[button.index("private void Then()"):]
    assert "TooSoon(now)" in then[:then.index("_held = now")]


def test_escape_is_heard_in_every_frame_and_every_menu_can_be_put_away():
    """Unity says a key in one frame only, and the beat isn't every frame (run of 0.58.2). A menu is a tile of its own that says what closes it"""
    probe = (PLUGIN / "Probe.cs").read_text(encoding="utf-8")
    between = probe[probe.index("public static void Between()"):]
    between = between[:between.index("\n    }\n")]
    assert between.count("EscapeKey.Hears();") == 1 and probe.count("EscapeKey.Hears();") == 2
    for f in PLUGIN.glob("*.cs"):
        for line in f.read_text(encoding="utf-8").splitlines():
            if re.search(r'new Bx \{ Key = "menu"|new\(\) \{ Key = "menu"', line):
                assert re.search(r'Key = "menu", W = [\w.]+, H = [\w.]+, Do = "', line), f"{f.name}: {line.strip()[:120]}"
