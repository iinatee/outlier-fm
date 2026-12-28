# Recruitment overhaul: design

The owner, 22 Dec 2026 22:28: "Start a thread working on a complete recruitment overhaul." 22:44, on the drawing: "Build it as
drawn" (Targets, Scouting, Squad Planner and Deals together, in the next full build). 22:51: "I'll wait until everything is
in. Then you'll report a list of screens to return, with paths where necessary for the new navigation."

Drawing (approved): project files, `screens/recruitment-overhaul/v1/` (five pictures and the page they come from).

## Why

FM spreads one job, finding and buying a player, over eleven pages that don't know of each other. Outlier's section follows
the order of the job: where do we need someone, who is there, is he better than ours, what does the deal do.

## The four pages

All share a strip on top: transfer budget, wages left, scouting left, transfer window, deals in progress, Adjust Budgets.

1. **Targets** (the section's first page, on FM's Recruitment overview). Left: the positions of our tactic, most urgent first,
   each with its stars, a reason, how many we have and how many targets. Middle: everyone found for that position by the
   scouts, a focus, the shortlist or the data, in one list with our own players on top; under it quality against price.
   Right: "Is It Worth It?" for the chosen player against ours, with the pizza over one of ours. Make Offer, Scout, Add to
   Plan, More.
2. **Scouting** (on Scout Reports). Reports per position against need; focuses; new reports; our scouts and the budget.
3. **Squad Planner** (on Squad Planner; FM's view behind "Position View"). Every player's contract over five seasons, by
   position, with loans and planned signings; what to sort out; the contracts that end first.
4. **Deals** (on Transfer Activity). Players in, players out, clubs looking for players like ours, our players others want,
   and what all of it does to both budgets and the squad.

The Player Database (approved Data list), the talks pages and Transfer History stay as they are.

## Rules

- Never "none" for "not answered": a part FM has not answered says so or is left out, and FM's own page stays one click away.
- Every figure is FM's own or follows from them; a judgement uses DealRule, the talks pages' own rules, so both agree.
- Read ahead in quiet moments; a page opens with everything on it. No page waits longer than 1.8 s.
- Actions are FM's own buttons (`FMActionButton`), so FM decides what is allowed and what happens.
- Magenta is for the chosen player and planned signings only. No new style rules (the style budget is nearly full).
- Layouts work with an empty shortlist, no scouts, no tactic, one player.
- 21:9 only at first, as the side list; narrower pages keep FM's.

## Approaches weighed

New FM pages (not possible: FM's list of pages is fixed), changing FM's tiles in the bundles (one figure at a time, no list
over all sources), or Outlier's own page over FM's, as the club pages do. The last: tested in the game since 0.10.20, instant
once read, and FM's page remains behind it.
