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
            used |= set(re.findall(r'"(tab|pos|sel|open|want|show|most|fresh|age|src|cut|role|with|mine|hide|cmp|no|off|league|quick|sort)(?::|")', f.read_text(encoding="utf-8")))
    assert {"pos", "sel", "show", "open", "off"} <= used <= own


def test_every_choice_of_scout_reports_is_one_of_its_presses():
    """FindTable.cs is the table of both pages: what it presses, both know"""
    own = verbs((PLUGIN / "ReportRule.cs").read_text(encoding="utf-8"))
    words = r'"(list|open|pos|focus|order|all|sel|mark|row|step|sort|tick|tickall|into|rule|undo|off)(?::|")'
    used = set()
    for name in ("ReportPage.cs", "FindTable.cs"):
        used |= set(re.findall(words, (PLUGIN / name).read_text(encoding="utf-8")))
    assert {"list", "pos", "focus", "order", "step", "row", "mark", "tickall", "into"} <= used <= own


def test_a_second_press_of_a_double_click_is_no_second_decision():
    """A decision brings the next report under the same button: the page's own presses ask FmButton.TooSoon as FM's do"""
    pages = (PLUGIN / "RecruitReports.cs").read_text(encoding="utf-8")
    press = pages[pages.index("FindPress.Did Press("):]
    soon = press.index("FmButton.TooSoon(now)")
    assert soon < press.index("ReportPress.Do(")
    assert re.search(r'verb is "rule" or "undo" or "off" or "no"', press[:soon])
    button = (PLUGIN / "FmButton.cs").read_text(encoding="utf-8")
    then = button[button.index("private void Then()"):]
    assert "TooSoon(now)" in then[:then.index("_held = now")]


def test_what_fm_asks_a_length_for_is_never_a_button_of_fms():
    """FM makes a drop-down of an action that has a list in it (Add To Shortlist, Add to Not Interested List), and a press on that
    only opens the list: in the run of 0.59.0 nobody ever got onto the shortlist. They are sent as FM's menu sends them (FmOrder.cs)"""
    used = {f.name for f in PLUGIN.glob("*.cs") if re.search(r"\bDo\.(Shortlist|OffShortlist|StopScout)\b", f.read_text(encoding="utf-8"))}
    assert used == {"RecruitReports.cs", "FmOrder.cs"}
    orders = (PLUGIN / "RecruitReports.cs").read_text(encoding="utf-8")
    assert "RecruitDraw.Do.Shortlist" in orders and "RecruitDraw.Do.OffShortlist" in orders and "RecruitDraw.Do.StopScout" in orders
    # FM's question before a scout is called off is answered from here, and FM is told of one thing at a time
    assert "i.Data as TypedValue, false)" in (PLUGIN / "FmOrder.cs").read_text(encoding="utf-8")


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


def test_a_row_is_pressed_as_in_fms_lists():
    """Ctrl and Shift are looked up at the press, and both pages know all four ways it can go; a double click is judged before the press reaches the page"""
    pages = (PLUGIN / "RecruitReports.cs").read_text(encoding="utf-8")
    press = pages[pages.index("FindPress.Did Press("):]
    assert press.index("ReportRule.Way(keys?.ctrlKey.isPressed == true, keys?.shiftKey.isPressed == true)") < press.index("ReportRule.Twice(") < press.index("ReportPress.Do(")
    for name in ("FindPress.cs", "ReportRule.cs"):
        assert 'case "mark": case "add": case "upto": case "addto":' in (PLUGIN / name).read_text(encoding="utf-8")


def test_a_chosen_shortlist_never_gets_another_lists_entry():
    """FmOrder takes the entry by OrderRule.Chosen alone where a shortlist was chosen, and opens the one from before again however it ends"""
    order = (PLUGIN / "FmOrder.cs").read_text(encoding="utf-8")
    chosen = order[order.index("private bool Chosen("):order.index("private void Ask(")]
    assert "OrderRule.Pick" not in chosen and "OrderRule.Named" not in chosen and chosen.count("OrderRule.Chosen(") == 2
    assert re.search(r"internal void End\(\) \{ Return\(\);", order) and "_over = true; Return();" in order


def test_undo_right_after_it_was_sent_still_goes_to_fm():
    """With a chosen shortlist an order isn't over when it is sent: FM opens the list from before again first. An Undo in that second must not count as 'FM never heard of it'"""
    pages = (PLUGIN / "RecruitReports.cs").read_text(encoding="utf-8")
    back = pages[pages.index("private static void TakeBack("):pages.index("private static void Decisions(")]
    assert "!c.Out && c.O?.Sent != true && c.Who.TrueForAll(ids.Contains)" in back
