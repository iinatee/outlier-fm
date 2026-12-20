"""How FM 27.2.1 lays out a table's columns (SI.Bindable.StreamedTable), so a view's widths can be worked out offline.

Read from the game's own code on 20 Dec 2026 (GameAssembly.dll of 27.2.1, methods GetPriorityFilteredColumns,
ResetRemainingAvailableWidth, UpdateTotalDefaultWidth, BuildColumnWidthDistribution, TryShareSpareWidthByWeight and
DistributeColumnWidths) and checked against two in-game layout dumps at 16:9: the Reports view (dump c2sqr, every column
width to the unit) and the Contract view (dump c2sqc: the columns left out and the name's width).

1. Which columns are built (the priority filter). Only when some column of the view has a priority other than 0. The room
   is the column area (the table's width less its padding, borders and vertical scroller) less 3, less 44 for the
   selection column. Columns at priority 0 (and any marked required) always stay and use up their width first; then the
   ranked columns are tried from priority 1 upwards, and each stays if the room left is at least its width. A wide column
   that does not fit can therefore be left out while a narrower, lower-ranked one after it still stays.
2. How the width is shared (only for columns whose factory row allows auto-resizing; the others keep their width). The
   budget is the column area less 44 for the selection column, less the fixed columns. Each column's width is its
   override, or the factory's default when the override is 0; its minimum is its minimum override (or the factory's),
   but never more than 44.
   - If any column has a grow weight of 0 or more and the budget is more than the widths add up to, the spare is shared:
     columns with grow -1 take their share in proportion to their widths, and the weighted columns as a group take the
     rest by weight (a column at weight 0 gets nothing). Each column's extra is rounded down.
   - Otherwise every column is scaled to the budget in proportion to its width (rounded down, in column order); a column
     that would fall below its minimum is held at it and the rest share what is left. So columns shrink when the widths
     add up to more than the budget, whatever their grow weights or minimum overrides say.

Widths are in UI Toolkit units (the dumps' world units)."""
import math
import struct
from dataclasses import dataclass

SELECTION = 44.0       # the selection column's width, taken off the room before anything else
MIN_CAP = 44.0         # a column's minimum never counts for more than this when the width is shared
FILTER_MARGIN = 3.0    # the priority filter keeps this much back


def f32(x):
    """x as a 32-bit float: FM works in single precision, and a rounded-down width can turn on the last bit"""
    return struct.unpack('<f', struct.pack('<f', x))[0]


@dataclass
class Column:
    id: str
    width: float           # its width: the view's override, or the factory's default
    min: float = 0.0       # its minimum: the view's override, or the factory's
    grow: float = -1.0     # the view's grow weight (-1: scale with the others)
    priority: int = 0      # 0: always shown; otherwise dropped from the highest number down when there is no room
    resizable: bool = True # the factory row's m_allowWidthAutoResizing; False: keeps its width, outside the share


LARGE = 4               # the flag of FM's "Large" grid breakpoint (Preferences > Information Display), at both aspects


def applies(mask, breakpoint=LARGE):
    """FM's VisualFunctionLibrary.BreakpointApplies: a column shows when its mask holds the active breakpoint's flag."""
    return (mask & breakpoint) == breakpoint


def columns(view_cols, factory, breakpoint=LARGE):
    """Columns as FM sees them, from a view's m_tableConfig entries and a factory {id: (default, min, auto-resize)}.
    Columns whose breakpoint mask leaves out the active breakpoint are not built."""
    out = []
    for c in view_cols:
        m = c['m_columnMetadata']
        if not applies(m['m_applicableBreakpoints'], breakpoint):
            continue
        d, mn, auto = factory.get(c['m_columnID'], (100.0, 100.0, True))
        out.append(Column(c['m_columnID'], m['m_widthOverride'] if m['m_widthOverride'] > 0 else d,
                          m['m_minWidthOverride'] if m['m_minWidthOverride'] > 0 else mn,
                          m['m_growWeight'], 0 if m.get('m_required') else m['m_priority'], auto))
    return out


def kept(cols, area, selection=True):
    """The columns FM builds at a column area: the priority filter (rule 1). Keeps the view's order."""
    if not any(c.priority for c in cols):
        return list(cols)
    ranked = [c.priority for c in cols if c.priority]
    if len(ranked) != len(set(ranked)):
        raise ValueError('two columns share a priority: FM sorts them in no fixed order')
    room = f32(f32(area - FILTER_MARGIN) - (SELECTION if selection else 0.0))
    keep = set()
    for c in sorted(cols, key=lambda c: c.priority):     # priority 0 first, then 1, 2, ...
        if c.priority == 0 or room >= c.width:
            keep.add(c.id)
            room = f32(room - c.width)
    return [c for c in cols if c.id in keep]


def share(cols, area, selection=True):
    """{id: width} for the columns given (already filtered), at a column area (rule 2)."""
    fixed = [c for c in cols if not c.resizable]
    live = [c for c in cols if c.resizable]
    budget = f32(area - (SELECTION if selection else 0.0))
    for c in fixed:
        budget = f32(budget - c.width)
    out = {c.id: float(c.width) for c in fixed}
    mins = {c.id: min(c.min, MIN_CAP) for c in live}
    base = {c.id: max(c.width, mins[c.id]) for c in live}
    weighted = [c for c in live if c.grow >= 0]
    total = 0.0
    for c in live:
        total = f32(total + base[c.id])
    spare = f32(budget - total)
    if weighted and spare > 0:
        w_base = w_sum = u_base = 0.0
        for c in live:
            if c.grow < 0:
                u_base = f32(u_base + base[c.id])
            else:
                w_base = f32(w_base + base[c.id])
                w_sum = f32(w_sum + c.grow)
        use_weights = w_sum > 0
        denom = f32(w_sum * total) if use_weights else u_base
        for c in live:
            if c.grow < 0:
                part = f32(base[c.id] * w_sum) if use_weights else base[c.id]
            else:
                part = f32(c.grow * w_base) if use_weights else 0.0
            add = 0.0
            if part > 0 and denom > 0:
                add = float(math.floor(f32(f32(part * spare) / denom)))
                spare = f32(spare - add)
                denom = f32(denom - part)
            out[c.id] = f32(base[c.id] + add)
        return out
    # scaled to the budget, with minimums held
    total_default = 0.0
    for c in live:
        total_default = f32(total_default + c.width)
    held = []
    while True:
        rem_budget, rem_default = budget, total_default
        for c in live:
            if c.id in held:
                rem_budget = f32(rem_budget - mins[c.id])
                rem_default = f32(rem_default - c.width)
        restart = False
        for c in live:
            if c.id in held:
                out[c.id] = mins[c.id]
                continue
            if rem_default <= 0:
                out[c.id] = c.width
                continue
            w = float(math.floor(f32(f32(c.width / rem_default) * rem_budget)))
            if mins[c.id] > w:
                held.append(c.id)
                restart = True
                break
            out[c.id] = w
            rem_budget = f32(rem_budget - w)
            rem_default = f32(rem_default - c.width)
        if not restart:
            return out


def layout(cols, area, selection=True):
    """{id: width} for the columns FM shows at a column area, in the view's order."""
    shown = kept(cols, area, selection)
    w = share(shown, area, selection)
    return {c.id: w[c.id] for c in shown}
