"""The plugin's parts on Outlier's two Tactics cards start when FM opens the panel of that name (Fade.cs, OwnCard). In 0.15.0 they hung
on a hook FM never calls, and neither Cancel nor the role's animation ever came."""
import os, re

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def read(*path):
    with open(os.path.join(HERE, *path), encoding='utf-8') as f: return f.read()


def test_the_plugin_knows_the_panels_by_the_names_of_the_templates():
    fade, tactics = read('plugin', 'Outlier', 'Fade.cs'), read('builder', 'tactics.py')
    own = fade[fade.index('private static void OwnCard'):]; own = own[:own.index('\n    }\n')]
    assert set(re.findall(r'"(PlayerInstruction\w+)"', own)) == {'PlayerInstructionRoleEditCard', 'PlayerInstructionsCard'}
    assert "P = 'PlayerInstruction'" in tactics and "Parts(ctx, P + 'sCard'" in tactics and "Parts(ctx, P + 'RoleEditCard'" in tactics
    opened = fade[fade.index('private static void PanelPostfix'):]; assert 'OwnCard(element);' in opened[:opened.index('\n    }\n')]


def test_both_parts_and_the_wait_start_there():
    fade = read('plugin', 'Outlier', 'Fade.cs')
    assert fade.count('RoleMap.Opened(') == 1 and fade.count('CardCancel.Opened(') == 2          # the second for a match's Instructions, a panel of its own too
    own = fade[fade.index('private static void OwnCard'):]; own = own[:own.index('\n    }\n')]
    for call in ('CardCancel.Opened(panel, roles)', 'RoleMap.Opened(panel)', 'Await(panel, roles ? RoleMap.Ready : InstructionData.Ready)', 'CardCancel.Opened(panel, false, true)'): assert call in own
