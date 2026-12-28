"""A graph is drawn once, on one scale, and that is Outlier's own (owner 25 Dec 2026: "Why do these graphs change?",
"We should be using our own scale throughout. It's cleaner.")."""
import re
from pathlib import Path

CODE = Path(__file__).resolve().parents[1] / "plugin" / "Outlier"


def read(name):
    return (CODE / name).read_text(encoding="utf-8")


def test_clubs_figures_read_later_never_redraw_a_pizza():
    for name in ("KeyFindings.cs", "Projection.cs", "Expand.cs"):
        assert "LeagueFigures.Version" not in read(name), name


def test_only_the_whole_graph_is_put_on_the_leagues_scale():
    # a scatter's own dots (Expand's tables) aside, the scale is set in one place, for all of a graph's figures at once
    for path in CODE.glob("*.cs"):
        for line in path.read_text(encoding="utf-8").splitlines():
            if re.search(r"\.League = true|League\) = \(.*true\)", line):
                assert path.name == "ClubScale.cs", (path.name, line)
            if "LeagueFigures.TryGet" in line:
                assert "PlaceOf(Stat s)" in line, line


def test_every_team_graph_asks_for_the_scale_and_waits_for_it():
    for name in ("KeyFindings.cs", "Projection.cs", "HomeSite.cs", "OppReport.cs", "TeamFigures.cs", "FeedbackRead.cs"):
        text = read(name)
        assert "ClubScale.Put(" in text and "ClubScale.Hold(" in text, name
    assert "ClubScale.Put(" in read("Expand.cs")
    # both are asked in the same look: neither waits for the other to be done
    assert "ClubScale.Hold(null, now) | FindingMen.Hold(now)" in read("KeyFindings.cs")


def test_every_graph_has_the_median_and_says_the_mean_beside_it():
    """The owner 27 Dec 2026, on 0.43.0: "Switch everything from mean to median. Show the 50% as a dotted line and then include 25% and 75% when
    enlarged.", "You can include both mean and median when the statistic is hovered, I think."; on 0.42.0: "keying it as 'average' is confusing\""""
    for path in CODE.glob("*.cs"):
        for line in path.read_text(encoding="utf-8").splitlines():
            for said in re.findall(r'"(?:[^"\\\\]|\\\\.)*"', line.split(" // ")[0]):
                assert not re.search(r"league average|FM's average|\bmiddle one\b", said, re.I) or line.lstrip().startswith("//"), (path.name, said)
    hover = read("Hover.cs")
    assert hover.count('.Row("Median"') == hover.count('.Row("Mean"') > 0
    for name in ("KeyFindings.cs", "Expand.cs", "InsightScene.cs", "Insight.cs", "TeamFigures.cs", "PerfTable.cs", "ClubScaleRule.cs", "PeerScaleRule.cs"):
        assert not re.search(r'"(?:- - )?average\b(?! rating)[^"]{0,2}"', read(name), re.I), name
    assert "quarters: true" in read("Expand.cs") and "Opened = true" in read("Expand.cs")
    for name in ("Projection.cs", "LastMatch.cs"):
        assert "quarters: true" not in read(name) and "Opened = true" not in read(name), name       # only an enlarged graph
    for name in ("Hover.cs", "PickData.cs", "InstructionData.cs", "Compare.cs", "RecruitData.cs"):
        assert "MedianAt(" in read(name), name


def test_the_page_before_keeps_its_graphs():
    """0.42.0: they were marked again for the next player, who isn't in them"""
    text = read("Projection.cs")
    assert "if (p.Man && ManPage.Here(p.Chart)) { p.Dirty = true;" in text and "ManPage.Here(ch) && ManPage.Rank(" in text
    assert "ManPage.On(s.G)" in read("TileRows.cs")

