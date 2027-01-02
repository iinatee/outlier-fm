"""Every function of FM's that the plugin's source hooks with Harmony, as (type, function)."""
import glob, os, re

PLUGIN = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'plugin', 'Outlier')
# Hooks whose function doesn't stand in the call: file -> (how many such calls, what they hook)
APART = {
    'BackTo.cs': (1, None),                     # filled in below: Patch("...", ...)
    'AttrInk.cs': (1, [('SIStyleSetterCore', 'SetClassStyle')]),
    'RatingInk.cs': (1, [('SIStyleSetterCore', 'SetClassStyle')]),
    'Closing.cs': (1, [('BindableSwitchElement', 'UnbindFromData'), ('BindableSwitchElement', 'ElementVisibilityChanged')]),
    'Expand.cs': (2, [('BaseCardTemplateImpl', 'OnContentCloned'), ('BaseCardTemplateImpl', 'BuildContent')]
                  + [(t, 'HandleClicked') for t in ('TeamReferenceDataHandler', 'ClubReferenceDataHandler', 'PersonReferenceClickedHandler', 'GenericClickedHandler', 'DataReferenceHandlerBase')]),
    'Fade.cs': (2, [('FloatingElement', 'Show'), ('FloatingElement', 'Hide')]),
    'Menus.cs': (2, [('FloatingElement', 'Show'), ('FloatingElement', 'Hide')]),
    'Hover.cs': (1, [('Visuals', 'Show')]),
    'LastMatch.cs': (1, [(t, 'BindToDataInternal') for t in ('FMPassMapPanel', 'FMHeatMap', 'FMActionZonesPanel', 'SITwoTeamMatchChart')] + [('PitchDrawing', 'OnCustomStyleApplied')]),
    'MatchCard.cs': (2, [('PersonReferenceClickedHandler', 'HandleClicked'), ('PersonReferenceClickedHandler', 'OpenPersonPanel')]),
    'MatchMode.cs': (1, [('MatchPlaybackController', n) for n in ('OnDestroy', 'ExitMatchScene', 'LeaveMatch', 'Shutdown')]),
    'PageKeep.cs': (1, [('GamePlugin', 'SendEvent')]),          # its base class isn't among the libraries
    'PickStays.cs': (1, [('GamePlugin', 'SendEvent')]),
    'PageWheel.cs': (2, [('GridLayoutElementBase', 'Rebuild'), ('GridLayoutElementBase', '<.ctor>b__264_0')]),
    'RowFill.cs': (2, [('GridLayoutElementBase', 'Rebuild'), ('GridLayoutElementBase', '<.ctor>b__264_0')]),
}
CALL = re.compile(r'\b[hH]\.Patch\(')
PLAIN = re.compile(r'\b[hH]\.Patch\(\s*(?:HarmonyLib\.)?AccessTools\.(Method|PropertySetter|PropertyGetter)\(\s*typeof\(([\w.]+)\),\s*(?:nameof\(([\w.]+)\)|"(\w+)")')


def of(name, text):
    """the functions one file hooks; an error where a hook can't be told"""
    text = re.sub(r'(?<!:)//[^\n]*', '', text)
    out = [(m[2].split('.')[-1], {'Method': '', 'PropertySetter': 'set_', 'PropertyGetter': 'get_'}[m[1]] + (m[3] or m[4]).split('.')[-1]) for m in PLAIN.finditer(text)]
    apart, those = len(CALL.findall(text)) - len(out), APART.get(name, (0, []))
    if apart != those[0]:
        raise ValueError(f'{name}: {apart} hooks whose function is not in the call, {those[0]} are known: add what they hook to APART in tools/hook-check/hooks.py')
    if name == 'BackTo.cs':
        those = (1, [('PanelHistoryManager', n) for n in re.findall(r'\bPatch\((?:nameof\([\w.]*?(?=\w+\)))?"?(\w+)', text) if n not in ('AccessTools', 'string')])
        if not those[1]: raise ValueError('BackTo.cs: no Patch("...") found')
    return out + those[1]


def source():
    found = {}
    for f in sorted(glob.glob(os.path.join(PLUGIN, '*.cs'))):
        for one in of(os.path.basename(f), open(f, encoding='utf-8').read()): found.setdefault(one, []).append(os.path.basename(f))
    return found
