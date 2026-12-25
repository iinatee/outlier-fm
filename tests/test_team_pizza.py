"""A team pizza keeps the scale it was first drawn with (Nathan 25 Dec 2026: "Why do these graphs change?")."""
import re
from pathlib import Path

CODE = Path(__file__).resolve().parents[1] / "plugin" / "Outlier"


def test_clubs_figures_read_later_never_redraw_a_pizza():
    for name in ("KeyFindings.cs", "Projection.cs", "Expand.cs"):
        assert "LeagueFigures.Version" not in (CODE / name).read_text(encoding="utf-8"), name


def test_a_pizzas_range_is_never_taken_from_the_clubs():
    for name in ("KeyFindings.cs", "Projection.cs", "Expand.cs"):
        text = (CODE / name).read_text(encoding="utf-8")
        assert not re.search(r"\.League = true", text), name
        for line in text.splitlines():
            if "LeagueFigures.TryGet" in line:
                assert "PlaceOf(Stat s)" in line, line
