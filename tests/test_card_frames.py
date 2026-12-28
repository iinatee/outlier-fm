"""No rule speaks of what is in one of FM's cards by way of the card's own frame.

Unity looks a rule's ancestors up along the parents an element was added to (VisualElement.parent), not along the tree that is
drawn. What a template's user puts in it is added to the template as a whole (VisualTreeAsset.CloneSetupRecursively, FM 27.2.1),
so to a rule the frame inside the template is a neighbour of the card's content, not something round it: in 0.11 the headings of
the talks' left panel were given their width by "#states-templates-tile-content .olr-np-head" and never got it (the owner's
screenshot, 23 Dec 2026), while a check that followed the drawn tree showed them right. The card itself (an id or a class on the
template's instance, or anything round it) works."""
import glob
import os
import re

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
FRAME = re.compile(r'[#.](states-templates-tile-content|layout-tile-interaction-button|layout-tile-base-container|TileVariables|'
                   r'BackgroundStyleSetter|TileTemplateBindingExpect)(?![\w-])')
# what the frames' own templates hold (tile-figma-base-template and its like)
OWN = re.compile(r'[#.](states-templates-tile-content|layout-tile-|surfaces-card-tile|tile-title|title-text|olr-go|OlrGo)')


def selectors(text):
    text = re.sub(r'/\*.*?\*/', '', text, flags=re.S)
    for head in re.findall(r'([^{}]+)\{[^{}]*\}', text):
        yield from (' '.join(s.split()) for s in head.split(',') if s.strip())


def through_a_frame(selector):
    parts = [p for p in re.split(r'\s*>\s*|\s+', selector) if p]
    return any(FRAME.search(p) for p in parts[:-1]) and not OWN.search(parts[-1])


def test_the_check_knows_the_rule_that_failed():
    assert through_a_frame('#states-templates-tile-content .olr-np-head.olr-np-head.olr-np-head')
    assert through_a_frame('.olr-x .layout-tile-interaction-button:hover > .olr-y')
    assert not through_a_frame('.olr-neg-one #states-templates-tile-content')
    assert not through_a_frame('.olr-tip .layout-tile-interaction-button:hover .olr-go')


def test_no_rule_goes_through_a_cards_frame():
    sheets = glob.glob(os.path.join(HERE, 'skin', 'outlier', 'styles', '*.uss'))
    assert len(sheets) > 15
    bad = [f'{os.path.basename(p)}: {s}' for p in sheets for s in selectors(open(p, encoding='utf-8').read()) if through_a_frame(s)]
    assert not bad, bad
