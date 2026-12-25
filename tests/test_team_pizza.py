"""A graph is drawn once, on one scale, and that is Outlier's own (Nathan 25 Dec 2026: "Why do these graphs change?",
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


def test_fms_average_is_never_called_the_leagues():
    for name in ("ReportPlan.cs", "TeamFigures.cs", "FeedbackTactics.cs"):
        for line in read(name).splitlines():
            if '"League average"' in line:
                assert "League ?" in line or ".League)" in line, (name, line)
