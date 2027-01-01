"""Find Players: what is pressed on it reaches FindPress.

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


def test_every_choice_of_find_players_is_one_of_its_presses():
    own = verbs((PLUGIN / "FindPress.cs").read_text(encoding="utf-8"))
    used = set()
    for f in PLUGIN.glob("Find*.cs"):
        if f.name not in ("FindRead.cs", "FindPress.cs", "FindRule.cs", "FindFacts.cs"):
            used |= set(re.findall(r'"(tab|pos|sel|open|want|show|most|fresh|age|src|cut|role|with|mine|settle|no|league|quick|sort)(?::|")', f.read_text(encoding="utf-8")))
    assert {"pos", "sel", "show", "open"} <= used <= own
