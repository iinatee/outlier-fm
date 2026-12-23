#!/usr/bin/env python3
"""FM's full pages for "Bookmark this page" (plugin, PageTable.cs): each page's number, where FM keeps it, and what FM has to be told
to show it.

    python3 make.py ui-panelids_assets_all.bundle ui-visualtreeassets*.bundle        (run on copies, again after an FM update)

FM knows an open page by its number, but opens one by the GUID of its file, and an open page doesn't tell that. So the table is
made here and goes into the plugin (data/pages.txt). Only full pages: pop-up cards and dialogues can't be a bookmark, and neither
can the pages in LEFT_OUT, which only make sense in the middle of something.

What a page needs ("club", "player,team?,comp?") is on FM's list for the page; "?" stands for what the page's own template marks as
optional. The open page's list isn't there to read in the game: FM's history knows a page by its reference only (0.12 looked for it
there, found nothing, and kept a club's page without its club). Needs UnityPy 1.25.4."""
import os, sys
import UnityPy

FULL = {'ReportBody', 'MenuBody', 'Report'}
# a match, a deal on the table, the in-game editor, online and new-game set-up, the main menu, the settings, the shop, a phone's page
LEFT_OUT = ('Match', 'OnThePitch', 'IGE', 'Online', 'Store', 'TouchStore', 'PressConference', 'FMMenu', 'FullScreenTeamSelection', 'SelectPenaltyTakers',
            'ContractNegotiation', 'TransferOffer', 'TradeOffer', 'WhatsNew', 'CreateEdit', 'Preferences', 'GameCreation', 'ShuffleDraft', 'TacticalPlanner_Phone')
# marked optional by FM, but it is what the page is about: the winners of one award
NEEDED = {'award'}


def named(env):
    """path id -> the names (GUIDs) FM finds it under"""
    where = {}
    for o in env.objects:
        if o.type.name == 'AssetBundle':
            for path, info in o.read_typetree()['m_Container']: where.setdefault(info['asset']['m_PathID'], path)
    return where


def templates(bundles, wanted):
    """a page's template -> what stands on it as needed: [(name, optional)]"""
    out = {}
    for b in bundles:
        env = UnityPy.load(b); where = named(env)
        for o in env.objects:
            if o.type.name != 'MonoBehaviour' or where.get(o.path_id) not in wanted: continue
            t = o.read_typetree()
            if 'm_VisualTree' not in t: continue        # its style sheet is kept under the same GUID
            roots = [r['data'] for r in t['references']['RefIds'] if r['type']['class'].split('/')[0] in ('BindingRoot', 'BindingRootComponent')]
            out[where[o.path_id]] = [(p['name'], bool(p['isOptional'])) for p in roots[0]['Parameters']] if roots else []
    return out


def pages(bundle, bundles):
    env = UnityPy.load(bundle); where = named(env); found = []
    for o in env.objects:
        if o.type.name != 'MonoBehaviour' or o.path_id not in where: continue
        t = o.read_typetree(); d = t.get('m_panelDescription')
        if not d or d['layer']['Name'] not in FULL or t['m_Name'].startswith(LEFT_OUT): continue
        guid = where[o.path_id]
        if len(guid) != 32: raise SystemExit(f"{t['m_Name']} is kept under {guid!r}, not under a GUID")
        found.append((t['m_id'], guid, t['m_Name'], d['uxml']['m_AssetGUID'], d['parameters']))
    of = templates(bundles, {f[3] for f in found}); out = []
    for uid, guid, name, uxml, needs in found:
        if uxml not in of: raise SystemExit(f'the template of {name} is in none of the bundles')
        marks = {n.lower(): opt for n, opt in of[uxml]}
        if set(marks) != {n.lower() for n in needs}: raise SystemExit(f'{name} needs {needs} on its own list, {sorted(marks)} on its template')
        if any(set(n) & set(' ,?') for n in needs): raise SystemExit(f'{name}: a name that would break the table: {needs}')
        out.append((uid, guid, ','.join(n + ('?' if marks[n.lower()] and n.lower() not in NEEDED else '') for n in needs)))
    return sorted(out)


if __name__ == '__main__':
    if len(sys.argv) < 3: raise SystemExit(__doc__)
    found = pages(sys.argv[1], sys.argv[2:])
    if len({f[0] for f in found}) != len(found): raise SystemExit('two pages have one number')
    to = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'plugin', 'Outlier', 'data', 'pages.txt')
    with open(to, 'w', newline='\n') as f: f.writelines(f'{u} {g} {n}'.rstrip() + '\n' for u, g, n in found)
    print(len(found), 'pages')
