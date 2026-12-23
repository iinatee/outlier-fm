#!/usr/bin/env python3
"""FM's full pages for "Bookmark this page" (plugin, MarkPages.cs): each page's number and where FM keeps it.

    python3 make.py path/to/ui-panelids_assets_all.bundle        (run on a copy, again after an FM update)

FM knows an open page by its number, but opens one by the GUID of its file, and an open page doesn't tell that. So the table is
made here and goes into the plugin (data/pages.txt). Only full pages: pop-up cards and dialogues can't be a bookmark, and neither
can the pages in LEFT_OUT, which only make sense in the middle of something. Needs UnityPy 1.25.4."""
import os, sys
import UnityPy

FULL = {'ReportBody', 'MenuBody', 'Report'}
# a match, a deal on the table, the in-game editor, online and new-game set-up, the main menu, the settings, the shop, a phone's page
LEFT_OUT = ('Match', 'OnThePitch', 'IGE', 'Online', 'Store', 'TouchStore', 'PressConference', 'FMMenu', 'FullScreenTeamSelection', 'SelectPenaltyTakers',
            'ContractNegotiation', 'TransferOffer', 'TradeOffer', 'WhatsNew', 'CreateEdit', 'Preferences', 'GameCreation', 'ShuffleDraft', 'TacticalPlanner_Phone')


def pages(bundle):
    env = UnityPy.load(bundle); where = {}
    for o in env.objects:
        if o.type.name == 'AssetBundle':
            for path, info in o.read_typetree()['m_Container']: where[info['asset']['m_PathID']] = path
    out = []
    for o in env.objects:
        if o.type.name != 'MonoBehaviour' or o.path_id not in where: continue
        t = o.read_typetree(); d = t.get('m_panelDescription')
        if not d or d['layer']['Name'] not in FULL or t['m_Name'].startswith(LEFT_OUT): continue
        guid = where[o.path_id]
        if len(guid) != 32: raise SystemExit(f"{t['m_Name']} is kept under {guid!r}, not under a GUID")
        out.append((t['m_id'], guid))
    return sorted(out)


if __name__ == '__main__':
    if len(sys.argv) != 2: raise SystemExit(__doc__)
    found = pages(sys.argv[1])
    if len({u for u, _ in found}) != len(found): raise SystemExit('two pages have one number')
    to = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'plugin', 'Outlier', 'data', 'pages.txt')
    with open(to, 'w', newline='\n') as f: f.writelines(f'{u} {g}\n' for u, g in found)
    print(len(found), 'pages')
