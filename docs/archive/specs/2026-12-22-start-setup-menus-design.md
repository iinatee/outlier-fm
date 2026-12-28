# Start menu and new-game screens: design

**Why.** The owner, 22 Dec 18:58: "improving the start menu and game set up menus", clean, "without compromising performance". On
22 Dec 19:09 he chose the drawing with the Outlier background (`Fm Skin/screens/start-menus/v1`).

**What.** Six screens: start menu, Start your journey, Choose your team, Game Setup, Advanced Setup, Create your manager. Lists
in place of tiles; a row lights from the left with an accent edge and shows its description when the mouse is on it; one blue
button a screen, for the way on. Load Game is not part of it.

**Approaches.** (1) New screens of our own in the plugin: full freedom, but work at run time and our own click wiring. (2) FM's own
templates, moved, resized and restyled: FM's clicks, bindings and translations stay, nothing runs. (3) Styles alone: can't
change the grids. Chosen: 2.

**Rules.** No plugin code. No WTS code or art. FM's inline values beat every sheet: take them off the element or style the box
round it. A template that is not the one written for is a SKIP and stays FM's. Every screen is laid out with FM's layout engine
(full, sparse, long names, mouse on a row) before it is handed over. `perf_budget.py` stays within budget.
