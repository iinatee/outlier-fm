# Start and set-up menus Implementation Plan

> **For agentic workers:** carried out in one session (superpowers:executing-plans); the owner's choice on the drawing is the approval.

**Goal:** the six drawn screens, in FM's own templates.
**Architecture:** `startmenus.py` (patches, after every other module) and `skin/outlier/styles/startmenus.uss`; the main menu's old
parts leave `menus.py` / `menus.uss`.
**Tech Stack:** Python, UnityPy, USS.
**Spec:** `docs/superpowers/specs/2026-12-22-start-setup-menus-design.md`

## Global Constraints
Panel 2257.5 x 945 at 3440 x 1440; drawing sizes x 0.965. Grid cell pitch 82.03. At most 40 more elements a template; no new sheet
beyond the one; no animated transitions; only small images.

## Review Focus
No saved career; no connection (other tiles); an unemployed or national manager; club and manager names that fill the line; a
template changed by an FM update (must stay FM's).

## Tasks (each: patch, layout picture, test, commit)
- [x] 1 Start menu: `menu_plan(tiles)` places the tiles; rows, career band, links. Test: no overlap, no empty row, unknown tile = None.
- [x] 2 Start your journey and Choose your team
- [x] 3 Game Setup and Advanced Setup
- [x] 4 Create your manager
- [ ] 5 Budgets, whole test suite, 16:9, `docs/CHANGES.md`, hand-over
