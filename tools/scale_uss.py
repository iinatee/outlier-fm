"""Writes the skin's two red-to-green scales (styles/scale.uss, scale-sets.uss, scale-swatches.uss, scale-bands.uss) from
plugin/Outlier/Scale.cs, so the skin and the plugin can never disagree on a colour. Run after changing a colour there:

    python tools/scale_uss.py            # writes the sheets
    python tools/scale_uss.py --check    # exits 1 when they are out of date (tests/test_scale.py)

scale.uss: the eight steps of the attributes as variables, each with the washes FM's fills need; FM's own red-to-green
variables pointed at them; the classes FM colours with fixed values or a palette colour; and one class per preset.
scale-swatches.uss: one class per step and swatch, put on the game's root element by the plugin when a step is given its own
colour. scale-bands.uss: the same for the four verdicts, whose colours come from the scale of the percentiles."""
import os, re, sys

HERE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SOURCE = os.path.join(HERE, 'plugin', 'Outlier', 'Scale.cs')
STYLES = os.path.join(HERE, 'skin', 'outlier', 'styles')
sys.path.insert(0, os.path.join(HERE, 'tools'))
import specificity
WASHES = (16, 26, 40)                       # the alpha of a step's fills, in percent
BANDS = ('low', 'middle', 'good', 'top')


def read(path=SOURCE):
    cs = open(path, encoding='utf-8').read()
    froms = [int(x) for x in re.search(r'int\[\] AttrFrom = \{([^}]*)\}', cs).group(1).split(',')]
    looks = re.search(r'AttrLook = "(\w+)", PctLook = "(\w+)"', cs).groups()
    rag = [int(x) for x in re.search(r'RagBands = \{([^}]*)\}', cs).group(1).split(',')]
    presets = []
    for key, name, bands, cols in re.findall(r'new\("(\w+)", "([^"]+)", (RagBands|new\[\] \{[^}]*\}), ((?:0x[0-9A-F]{6}(?:, )?){8})\)', cs):
        presets.append((key, name, rag if bands == 'RagBands' else [int(x) for x in re.findall(r'\d+', bands)], re.findall(r'0x([0-9A-F]{6})', cols)))
    swatches = re.findall(r'0x([0-9A-F]{6})', re.search(r'uint\[\] Swatches =\s*\{(.*?)\};', cs, re.S).group(1))
    assert len(froms) == 8 and len(presets) == cs.count('new("') and len(swatches) == 24, 'Scale.cs not read as expected'
    return froms, presets, swatches, looks


def wash(hexa, pct):
    r, g, b = (int(hexa[i:i + 2], 16) for i in (0, 2, 4))
    return f'rgba({r}, {g}, {b}, {pct / 100:.2f})'


def step_vars(frm, hexa):
    return [f'--olr-attr-{frm}: #{hexa};'] + [f'--olr-attr-{frm}-a{w}: {wash(hexa, w)};' for w in WASHES]


def band_vars(name, hexa):
    return [f'--olr-band-{name}: #{hexa};'] + [f'--olr-band-{name}-a{w}: {wash(hexa, w)};' for w in WASHES]


def bands_of(preset):
    return [l for name, step in zip(BANDS, preset[2]) for l in band_vars(name, preset[3][step])]


# FM's ten-step scale (1 worst) on ours, by the first attribute value of the step
TEN = (1, 5, 8, 10, 10, 12, 12, 14, 16, 20)


def fm_vars():
    v = lambda n, a=None: f'var(--olr-attr-{n}{"-a%d" % a if a else ""})'
    out = []
    add = lambda name, value: out.append(f'{name}: {value};')
    for i, n in enumerate(TEN, 1):
        add(f'--colours-linear-scale-strong-{i}', v(n))
        add(f'--colours-linear-scale-strong-{i}-alpha-16', v(n, 16))
        add(f'--colours-linear-scale-soft-{i}', v(n, 26))
        add(f'--colours-data-linear-scale-strong-ondark-{i}', v(n))
        add(f'--colours-data-linear-scale-soft-ondark-{i}', v(n, 26))
    for i in (1, 2, 4, 7, 8, 10):
        add(f'--colours-linear-scale-strong-{i}-alpha-26', v(TEN[i - 1], 26))
    add('--colours-linear-scale-strong-5-alpha-35', v(20, 40))      # FM's own value for these two is its best green
    add('--colours-linear-scale-strong-5-alpha-80', v(20))
    for i in (1, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 15, 16, 17, 19, 20):   # the older scale of twenty
        add(f'--colours-linear-scale-{i}', v(TEN[(i - 1) // 2]))
    for i in (1, 3, 6, 10, 12, 13, 16, 20):
        add(f'--colours-linear-scale-{i}-alpha-16', v(TEN[(i - 1) // 2], 16))
    add('--communication-feedback-positive', v(16))
    add('--communication-status-positive', v(16))
    add('--communication-feedback-negative', v(1))
    for word, n in (('unsuited', 1), ('reasonable', 5), ('competent', 8), ('average', 10), ('good', 12), ('very-good', 14), ('outstanding', 16), ('elite', 20)):
        for fam in ('status', 'communication'):
            add(f'--{fam}-coaching-adjective-ratings-{word}-text', v(n))
            add(f'--{fam}-coaching-adjective-ratings-{word}-surface', v(n, 16))
    for colour, n in (('red', 1), ('orange', 8), ('yellow', 10), ('lime', 14), ('green', 16)):
        add(f'--theme-color-{colour}-soft-soft', v(n))
        add(f'--theme-color-{colour}-soft-surface', v(n, 26))
    # FM's own five bands, seen where the plugin doesn't colour a rating (during a match, in training) and before it does. A
    # rating's colour is a percentile's, so these are the Data Hub's verdicts; as the form bars below (0.10.14)
    for rng, name in (('0-6', 'low'), ('6-7', 'middle'), ('7-8', 'good'), ('8-9', 'top'), ('9-10', 'top')):
        add(f'--data-average-rating-surface-{rng}', f'var(--olr-band-{name}-a40)')
    for word, name in (('bad', 'low'), ('good', 'good'), ('excellent', 'top')):
        add(f'--colours-data-ratings-average-rating-{word}', f'var(--olr-band-{name})')
    for rng, n in (('1-5', 1), ('6-10', 8), ('11-15', 12), ('16-20', 16), ('1', 1), ('2', 8), ('3', 12), ('4', 16)):
        add(f'--data-player-stats-{rng}', v(n))
    # heat maps: the more, the greener
    for name, value in (('1-low', v(1, 16)), ('2', v(1, 40)), ('3', v(8)), ('4', v(10)), ('5', v(14)), ('6-high', v(20))):
        add(f'--colours-heat-maps-arrow-{name}', value)
    return out


# FM's classes with a fixed or palette colour that judge something, by step. Category colours that happen to be red, green
# or yellow (cards, bibs, sponsors, pie slices, training units, competitions, league places) are not here on purpose.
TEXT, FILL, TINT, EDGE = 'color', 'background-color', '-unity-background-image-tint-color', 'border-color'
RULES = [
    (TEXT, 20, '', 'very-positive-text-colour coaching-rating-elite-text-colour coaching-rating-elite happiness-delighted-text-colour relationship-with-you-text-colour-very-close general-performance-much-better job-security-secure-text training-improvement-very-good-color training-improvement-superb-color'),
    (TEXT, 16, '', 'coaching-rating-outstanding-text-colour coaching-rating-outstanding player-interest-green squad-dynamics-pro-con-positive-text club-vision-text-colour-positive fitness-test-result-text-colour-pass transfer-overview-open-text transfer-status-category-available finances-projection-text-color-positive injury-risk-text-colour-none work-permit-accept-colour scouting-pros-text team-report-form-win thematic-accent-green'),
    (TEXT, 14, '', 'positive-text-colour coaching-rating-very-good-text-colour coaching-rating-very-good relationship-with-you-text-colour-acquaintance relationship-with-you-text-colour-close general-performance-better job-security-stable-text player-interest-lime club-vision-text-colour-slightly-positive thematic-accent-lime happiness-very-happy-text-colour'),
    (TEXT, 12, '', 'happiness-happy-text-colour coaching-rating-good-text-colour coaching-rating-good training-improvement-good-color'),
    (TEXT, 10, '', 'happiness-content-text-colour coaching-rating-average-text-colour coaching-rating-average relationship-with-you-text-colour-distant general-performance-average job-security-insecure-text player-interest-yellow club-vision-text-colour-neutral fitness-test-result-text-colour-partial-pass squad-dynamics-pro-con-neutral-text transfer-overview-restrict-text team-report-form-draw thematic-accent-yellow'),
    (TEXT, 8, '', 'negative-text-colour coaching-rating-competent-text-colour coaching-rating-competent training-improvement-poor-color happiness-unhappy-text-colour relationship-with-you-text-colour-adversary general-performance-worse job-security-very-insecure-text player-interest-orange club-vision-text-colour-slightly-negative thematic-accent-orange'),
    (TEXT, 5, '', 'coaching-rating-reasonable-text-colour coaching-rating-reasonable training-improvement-very-poor-color'),
    (TEXT, 1, '', 'happiness-very-unhappy-text-colour very-negative-text-colour coaching-rating-unsuited-text-colour coaching-rating-unsuited general-performance-much-worse player-interest-red squad-dynamics-pro-con-negative-text fitness-test-result-text-colour-fail injury-severity-text-colour-major transfer-overview-closed-text transfer-status-category-unavailable finances-projection-text-color-negative team-report-form-defeat training-improvement-terrible-color work-permit-decline-colour emoticon-text-colour-negative scouting-cons-text thematic-accent-red'),
    (TINT, 20, '', 'very-positive-background-image-tint-colour relationship-with-you-icon-colour-very-close general-performance-icon-much-better opinion-of-you-icon-colour-very-close team-comparison-rating-best-thumb-colour position-attribute-rating-label-natural'),
    (TINT, 16, '', 'thumbs-up-background-image-tint-colour pro-item finance_arrow_up fitness-test-result-image-colour-pass work-permit-accept-colour thematic-accent-green'),
    (TINT, 14, '', 'relationship-with-you-icon-colour-acquaintance relationship-with-you-icon-colour-close general-performance-icon-better thematic-accent-lime'),
    (TINT, 10, '', 'relationship-with-you-icon-colour-distant general-performance-icon-average fitness-test-result-image-colour-partial-pass squad-dynamics-pro-con-neutral thematic-accent-yellow'),
    (TINT, 8, '', 'relationship-with-you-icon-colour-adversary general-performance-icon-worse injury-availability-image-colour-light-training thematic-accent-orange'),
    (TINT, 1, '', 'very-negative-background-image-tint-colour thumbs-down-background-image-tint-colour con-item finance_arrow_down relationship-with-you-icon-colour-rival general-performance-icon-much-worse fitness-test-result-image-colour-fail squad-dynamics-pro-con-negative injury-severity-image-colour-major injury-availability-image-colour-out work-permit-decline-colour thematic-accent-red'),
    (TEXT, 20, '', 'position-attribute-rating-label-natural tactical-effectiveness-text-10'),
    (TEXT, 16, '', 'tactical-effectiveness-text-9'), (TEXT, 14, '', 'tactical-effectiveness-text-8'), (TEXT, 12, '', 'tactical-effectiveness-text-7'),
    (TEXT, 10, '', 'tactical-effectiveness-text-5 tactical-effectiveness-text-6'), (TEXT, 8, '', 'tactical-effectiveness-text-4'),
    (TEXT, 5, '', 'tactical-effectiveness-text-3'), (TEXT, 1, '', 'tactical-effectiveness-text-1 tactical-effectiveness-text-2'),
    (FILL, 20, 'a40', 'happiness-delighted-colour'), (FILL, 14, 'a40', 'happiness-very-happy-colour'), (FILL, 12, 'a40', 'happiness-happy-colour'),
    (FILL, 10, 'a40', 'happiness-content-colour'), (FILL, 8, 'a40', 'happiness-unhappy-colour'), (FILL, 1, 'a40', 'happiness-very-unhappy-colour'),
    (FILL, 16, 'a16', 'injury-risk-background-colour-none club-vision-background-colour-positive fitness-test-result-background-colour-pass recruitment-player-scouted-grade-header--has-report atmosphere-background-color-6 atmosphere-background-color-7 tactical-effectiveness-breakdown-advice-colour-positive'),
    (FILL, 14, 'a16', 'injury-risk-background-colour-low club-vision-background-colour-slightly-positive atmosphere-background-color-4 atmosphere-background-color-5'),
    (FILL, 10, 'a16', 'club-vision-background-colour-neutral position-depth-and-quality-colour-average'),
    (FILL, 8, 'a16', 'club-vision-background-colour-slightly-negative atmosphere-background-color-2 atmosphere-background-color-3'),
    (FILL, 1, 'a16', 'club-vision-background-colour-negative fitness-test-result-background-colour-fail atmosphere-background-color-0 atmosphere-background-color-1 emoticon-background-colour-negative grades-background-colour-very-disappointed position-depth-and-quality-colour-bad tactical-effectiveness-breakdown-advice-colour-negative'),
    (TINT, 16, 'a16', 'position-depth-image-color--good'), (TINT, 10, 'a16', 'position-depth-image-color--average'), (TINT, 1, 'a16', 'position-depth-image-color--bad'),
    (FILL, 10, 'a40', 'match-outcome-chip-draw'),
    (FILL, 16, '', 'team-report-goal-analysis-goal-times-scoring'), (FILL, 1, '', 'team-report-goal-analysis-goal-times-conceding'),
    (EDGE, 1, '', 'border-red border-light-red'), (EDGE, 5, '', 'border-red-orange'), (EDGE, 8, '', 'border-orange'), (EDGE, 12, '', 'border-yellow'),
    (EDGE, 14, '', 'border-yellow-green'), (EDGE, 16, '', 'border-green'), (EDGE, 20, '', 'border-dark-green'),
]
# 0.10.7: the classes FM names after a colour and gives a value by code (words such as "Excellent" on Dynamics, whose deep
# green could hardly be read; progress bars; intensity)
WORDS = (('red', 1), ('orange', 8), ('orange_yellow', 10), ('yellow', 12), ('light_green', 14), ('green', 16), ('dark_green', 20))
RULES += [(TEXT, n, '', w) for w, n in WORDS] + [(FILL, n, '', f'siprogress-{w} tactical-intensity-{w}') for w, n in WORDS]
GAUGE = (('red', 1), ('red_orange', 5), ('orange', 8), ('yellow_orange', 10), ('yellow', 12), ('yellow_green', 14), ('green', 16), ('dark_green', 20))
PROMISE = (('red', 1), ('orange', 8), ('orange_yellow', 10), ('yellow', 12), ('light_green', 14), ('dark_green', 20))
# rules with more than a class: (selector, property, attribute value or the Data Hub's verdict, wash)
MORE = [
    ('.injury-risk-siradialgauge-colour-none', '--current-colour', 16, ''),
    ('.injury-risk-siradialgauge-colour-low', '--current-colour', 14, ''),
    ('.squad-dynamics-pro-con-positive .unity-image', TINT, 16, ''),
    ('.tactical-effectiveness-breakdown-advice-colour-positive .sitext', TEXT, 16, ''), ('.tactical-effectiveness-breakdown-advice-colour-negative .sitext', TEXT, 1, ''),
    ('.staff-limit-increased .sitext', TEXT, 16, ''), ('.staff-limit-decreased .sitext', TEXT, 1, ''),
    ('.nation-site-team-rankings-positive-gradient', '--start-colour', 16, 'a26'), ('.nation-site-team-rankings-negative-gradient', '--start-colour', 1, 'a26'),
    ('.speech-bubble-positive-gradient', '--start-colour', 16, 'a40'), ('.speech-bubble-positive-gradient', '--end-colour', 16, 'a16'),
    ('.speech-bubble-minor-warning-gradient', '--start-colour', 14, 'a40'), ('.speech-bubble-minor-warning-gradient', '--end-colour', 14, 'a16'),
    ('.speech-bubble-major-warning-gradient', '--start-colour', 8, 'a40'), ('.speech-bubble-major-warning-gradient', '--end-colour', 8, 'a16'),
    ('.speech-bubble-negative-gradient', '--start-colour', 1, 'a40'), ('.speech-bubble-negative-gradient', '--end-colour', 1, 'a16'),
] + [('.data_display-graphs-bar_chart-bar.form_bar_range_' + r, FILL, n, '') for r, n in (('0_to_59', 'low'), ('60_to_70', 'middle'), ('70_to_80', 'good'), ('80_to_90', 'top'), ('90_to_100', 'top'))] \
  + [(f'.siradialgauge-siradialgauge-{w}', '--current-colour', n, '') for w, n in GAUGE] \
  + [(f'.promise-progress-{w}{kind}', prop, n, '') for w, n in PROMISE for kind, prop in (('.sitext', TEXT), ('.unity-image', TINT))]

# 0.10.7: the morale faces (tools/faces.py draws them): (face, step, the size-less name of FM's older class). FM's are
# pictures in fixed colours, "Satisfied" a violet one
FACES = (('1', 1, 'very-unhappy'), ('2', 8, 'unhappy'), ('neutral', 10, 'unknown'), ('3', 12, 'dissatisfied'), ('4', 14, 'satisfied'), ('5', 20, 'delighted'))


def faces():
    out = []
    for f, n, word in FACES:
        big = [f'.scaling-icons-morale-happiness-{f}-size-{s}-filled-false' for s in ('medium-24px', 'large-32px')] + [f'.scaling-icons-morale-morale-{word}']
        small = [f'.scaling-icons-morale-happiness-{f}-size-small-16px-filled-false']
        for sels, px in ((small, 32), (big, 64)):
            out.append(',\n'.join(boosted(s) for s in sels) + f' {{ background-image: url("assets/olr-face-{f[0]}-{px}.png"); {TINT}: var(--olr-attr-{n}); }}')
    return out


# Condition (a heart, fuller the fitter) and match sharpness (a square with a sign): FM's are pictures in green, yellow and red of their own.
# Drawn white by tools/signs.py. FM's level or stage -> the picture, the step it is coloured by.
HEARTS = ((1, 1, 1), (2, 2, 8), (3, 3, 10), (4, 4, 14), (5, 5, 20))
SHARP = ((1, 'down2', 1), (2, 'down2', 5), (3, 'down', 8), (4, 'down', 10), (5, 'up', 12), (6, 'up2', 16), (7, 'tick', 20))


def signs():
    out = []
    for frm, pic, rows in (('scaling-icons-condition-level-', 'olr-heart-', HEARTS), ('scaling-icons-sharpness-sharpness-', 'olr-sharp-', SHARP)):
        for level, shape, n in rows:
            for sizes, px in ((('small-16px',), 32), (('medium-24px', 'large-32px'), 64)):
                out.append(',\n'.join(boosted(f'.{frm}{level}-size-{s}') for s in sizes) + f' {{ background-image: url("assets/{pic}{shape}-{px}.png"); {TINT}: var(--olr-attr-{n}); }}')
    return out


# the dot of a position by how well the player plays there
PLACES = (('natural', 20), ('accomplished', 16), ('competent', 12), ('unconvincing', 8), ('awkward', 5))


def boosted(sel):
    """FM's rule of the same specificity wins over the skin's, so a class is repeated: once is enough over a rule of one
    class, which all of RULES are; selectors of more parts go through specificity.py like the other sheets"""
    return sel + sel if re.fullmatch(r'\.[\w-]+', sel) else specificity.boost(sel)


def sheets():
    froms, presets, swatches, (attr, pct) = read()
    by_key = {p[0]: p for p in presets}
    head = '/* Written by tools/scale_uss.py from plugin/Outlier/Scale.cs: change the colours there, not here.\n'
    a = [head + '   The red-to-green scale of attributes and FM\'s own words (owner 21 Dec 2026), as eight steps by the lowest\n'
         '   attribute value of each, with washes at 16, 26 and 40%. The Data Hub\'s verdicts, and ratings, are in scale-bands.uss. */']
    block = lambda sel, lines: sel + ' {\n' + '\n'.join('  ' + l for l in lines) + '\n}'
    steps = lambda preset: [l for f, c in zip(froms, preset[3]) for l in step_vars(f, c)]
    a.append(block(':root', steps(by_key[attr])))
    a.append("/* FM's own red-to-green variables */\n" + block(':root', fm_vars()))
    by = {}
    for prop, n, w, names in RULES:
        by.setdefault((prop, n, w), []).extend('.' + c for c in names.split())
    a.append('/* FM\'s classes that judge something in a fixed colour */')
    both = {}            # a class for words and pictures alike is one rule, not two
    for (prop, n, w), sels in by.items():
        if prop == TEXT: both[n, w] = [s for s in sels if s in by.get((TINT, n, w), ())]
    for (n, w), sels in both.items():
        for prop in (TEXT, TINT): by[prop, n, w] = [s for s in by.get((prop, n, w), ()) if s not in sels]
        if sels: a.append(',\n'.join(boosted(s) for s in sels) + ' { ' + ' '.join(f'{prop}: var(--olr-attr-{n}{"-" + w if w else ""});' for prop in (TEXT, TINT)) + ' }')
    for (prop, n, w), sels in by.items():
        if sels: a.append(',\n'.join(boosted(s) for s in sels) + ' { ' + f'{prop}: var(--olr-attr-{n}{"-" + w if w else ""}); ' + '}')
    more = {}
    for sel, prop, n, w in MORE: more.setdefault(sel, []).append(f'{prop}: var(--olr-{"attr" if isinstance(n, int) else "band"}-{n}{"-" + w if w else ""});')
    for sel, d in more.items(): a.append(boosted(sel) + ' { ' + ' '.join(d) + ' }')
    a.append('/* the morale faces, white pictures in the colour of their step */')
    a += faces()
    more = ['/* condition and match sharpness, white pictures as the morale faces (tools/signs.py); the dot of a position */'] + signs()
    more += [boosted(f'.position-attribute-indicator.position-attribute-rating-{word}') + f' {{ {FILL}: var(--olr-attr-{n}); }}' for word, n in PLACES]
    sets = [head + "   The other presets: the plugin puts the chosen one's class on the game's root element (ScaleUi.cs) */"]
    for p in presets:
        if p[0] != attr: sets.append(f'/* {p[1]} */\n' + block(f'.olr-scale-{p[0]}', steps(p)))
    s = [head + '   One step in one swatch: .olr-a<lowest value of the step>-c<swatch>. Only on the root element, only when chosen in game. */']
    for f in froms:
        for i, c in enumerate(swatches):
            s.append(f'.olr-a{f}-c{i:02d} {{ ' + ' '.join(step_vars(f, c)) + ' }')
    b = [head + '   The Data Hub\'s verdicts (much worse, about average, better, much better) from the scale of the percentiles, which has\n'
         '   a look of its own: .olr-data-<preset> and, for a step in one swatch, .olr-b<verdict>-c<swatch>, on the root element. */']
    b.append(block(':root', bands_of(by_key[pct])))
    for p in presets:
        if p[0] != pct: b.append(f'/* {p[1]} */\n' + block(f'.olr-data-{p[0]}', bands_of(p)))
    for k, name in enumerate(BANDS):
        for i, c in enumerate(swatches): b.append(f'.olr-b{k}-c{i:02d} {{ ' + ' '.join(band_vars(name, c)) + ' }')
    b += more
    return {n: '\n'.join(x) + '\n' for n, x in (('scale.uss', a), ("scale-sets.uss", sets), ('scale-swatches.uss', s), ('scale-bands.uss', b))}


if __name__ == '__main__':
    stale = []
    for name, css in sheets().items():
        p = os.path.join(STYLES, name)
        old = open(p, encoding='utf-8').read() if os.path.exists(p) else None
        if old == css: continue
        stale.append(name)
        if '--check' not in sys.argv:
            with open(p, 'w', encoding='utf-8', newline='\n') as f: f.write(css)
    print('out of date: ' if '--check' in sys.argv and stale else 'written: ' if stale else 'up to date', ', '.join(stale))
    sys.exit(1 if '--check' in sys.argv and stale else 0)
