"""Writes docs/site/index.html, the page at https://iinatee.github.io/outlier-fm/.

    python tools/build_site.py

The pictures are in docs/site/img, one full size and one 1200 wide (name-1200.webp) each; those for 16:9 end in -16x9.
A picture that isn't there is left out. .github/workflows/pages.yml puts the folder online when it changes on main.
"""
from pathlib import Path
import struct

SITE = Path(__file__).resolve().parent.parent / 'docs' / 'site'
URL = 'https://iinatee.github.io/outlier-fm/'
REPO = 'https://github.com/iinatee/outlier-fm'
DOWNLOAD = REPO + '/releases/latest/download/Outlier.exe'
VERSION = '0.54.0'      # the newest public release: put the page on main only once that is out
RELEASED = True        # True once a release with Outlier.exe is public: shows the download button
WIDE_ONLY = False       # True while the download is for 21:9 alone
TRIED_169 = '0.49.0'    # the newest release played in FM at 16:9: if it isn't VERSION, the page says so
VERY_NEW = True         # True while most of what is new in VERSION hasn't been seen in FM: the page says so
TAKEN = {'21x9': ('3440 × 1440', '0.46.1 to 0.49.0'), '16x9': ('1920 × 1080', '0.47.0 to 0.49.0')}

TITLE = 'Outlier for Football Manager 27'
ABOUT = 'My dark, data-first skin for Football Manager 27.'
PICTURES = [        # the first one is shown large
    ('match', 'Match page'), ('home', 'Home'), ('home-numbers', 'Home, Numbers layout'), ('home-pine', 'Home, Pine theme'),
    ('key-findings', 'Data Hub, Key Findings'), ('team-analytics', 'Data Hub, Team Analytics'),
    ('player-analytics', 'Data Hub, Player Analytics'), ('large-graph', 'Data Hub, Tackling graph'),
    ('last-match', 'Data Hub, Last Match'), ('squad-card', 'Player card'), ('loan', 'Player on loan'), ('player', 'Player page'),
    ('tactics', 'Tactics'), ('pick-player', 'Picking a player'), ('training', 'Training'), ('squad-planner', 'Squad Planner'),
    ('transfers', 'Transfers'), ('edit-search', 'Player search'), ('agent', 'Agent window'), ('staff-offers', 'Staff offers'),
    ('team-meeting', 'Team meeting'), ('press-conference', 'Press conference'), ('editor', 'In-game editor'),
    ('team-news', 'Team News'), ('match-player', 'During play'), ('half-time', 'Half time'),
    ('breaking-news', 'Breaking News'), ('club', 'Club'), ('competition', 'Competition'), ('themes', 'Colour themes')]


def size(path):
    """Width and height of a lossy WebP file without extra chunks."""
    head = path.read_bytes()[:30]
    if head[12:16] != b'VP8 ':
        raise ValueError(f'{path.name}: save it as a plain lossy WebP, without metadata')
    width, height = struct.unpack('<HH', head[26:30])
    return width & 0x3fff, height & 0x3fff


def figure(name, title, large):
    full = SITE / 'img' / f'{name}.webp'
    width, height = size(full)
    sizes = '(max-width: 1360px) 92vw, 1264px' if large else '(max-width: 760px) 92vw, (max-width: 1360px) 46vw, 620px'
    return (f'<figure><a class="shot" href="img/{name}.webp"><img src="img/{name}-1200.webp" '
            f'srcset="img/{name}-1200.webp 1200w, img/{name}.webp {width}w" sizes="{sizes}" alt="{title}" '
            f'width="{width}" height="{height}" loading="lazy"></a><figcaption>{title}</figcaption></figure>')


def gallery(shape):
    end = '-16x9' if shape == '16x9' else ''
    found = [(name + end, title) for name, title in PICTURES if (SITE / 'img' / f'{name}{end}.webp').exists()]
    first, *rest = found
    return figure(*first, True) + '\n<div class="grid">\n' + '\n'.join(figure(*p, False) for p in rest) + '\n</div>'


def taken(shape):
    screen, version = TAKEN[shape]
    return f'Pictures taken in game at {screen} with Outlier {version}.'


def download():
    if not RELEASED:
        return '<p class="soon">The first download is coming soon.</p>'
    screens = '21:9 screens only for now' if WIDE_ONLY else '21:9 and 16:9 screens. The app picks the right one for your screen'
    older = '' if WIDE_ONLY or TRIED_169 == VERSION else (
        f'<p>On a 16:9 screen: the last version I tried in game is '
        f'<a href="{REPO}/releases/tag/v{TRIED_169}">{TRIED_169}</a>.</p>\n')
    if VERY_NEW:
        older = (f'<p>{VERSION} is very new, and I haven\'t checked most of its changes in game yet. '
                 f'<a href="{REPO}/releases/tag/v{VERSION}">What\'s new</a></p>\n') + older
    return f'''<p><a class="btn main" href="{DOWNLOAD}">Download Outlier</a></p>
<p>Version {VERSION}, for Football Manager 27.2.1 on Windows, {screens}. About 5 MB. Installing and the first start need the internet.</p>
{older}<ol>
<li>Close FM, open <b>Outlier.exe</b> and press <b>Install</b>. Windows may warn about an unknown publisher, because I haven't signed the app: <b>More info</b>, then <b>Run anyway</b>.</li>
<li>Start FM and choose <b>Outlier</b> in Preferences. The first start can take a few minutes with nothing on the screen.</li>
</ol>
<p>The same app updates and uninstalls Outlier. <a href="{REPO}/blob/main/docs/installer.md">How it works</a></p>'''


STYLE = '''
@font-face{font-family:Archivo;font-weight:400;font-display:swap;src:url(font/archivo-latin-400-normal.woff2) format("woff2")}
@font-face{font-family:Archivo;font-weight:600;font-display:swap;src:url(font/archivo-latin-600-normal.woff2) format("woff2")}
:root{color-scheme:dark;--bg:#0F1418;--line:#28333C;--ink:#E3E8ED;--soft:#A3AFBA;--focus:#9DBDE0}
*{box-sizing:border-box;min-width:0}
html,body{background:var(--bg)}
body{margin:0;color:var(--ink);font:400 16px/1.6 Archivo,system-ui,sans-serif}
.wrap{max-width:1360px;margin:0 auto;padding:clamp(28px,4vw,56px) clamp(16px,4vw,48px)}
h1{margin:0;font-size:28px;font-weight:600;line-height:1.2}
h2{margin:0;font-size:18px;font-weight:600;line-height:1.3}
p,ol{margin:0;color:var(--soft);max-width:65ch}
b{font-weight:600;color:var(--ink)}
a{color:var(--ink);text-underline-offset:3px}
h1+p,h2+p{margin-top:8px}
.get{margin-top:24px}
.get>*+*{margin-top:12px}
.get ol{padding-left:20px}
.get li+li{margin-top:4px}
.soon{color:var(--ink)}
.btn{display:inline-flex;align-items:center;min-height:44px;padding:0 16px;border:1px solid var(--line);border-radius:4px;background:var(--line);text-decoration:none}
.btn.main{min-height:48px;padding:0 24px;border-color:var(--focus);background:var(--focus);color:var(--bg);font-weight:600}
.head{display:flex;flex-wrap:wrap;align-items:center;justify-content:space-between;gap:12px 24px;margin:48px 0 16px}
.shape{display:flex;border:1px solid var(--line);border-radius:4px}
.shape button{min-width:64px;height:44px;border:0;border-radius:3px;background:none;color:var(--soft);font:400 15px Archivo,system-ui,sans-serif;cursor:pointer}
.shape button[aria-pressed=true]{background:var(--line);color:var(--ink)}
.note{margin-bottom:16px}
.grid{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:32px 24px;margin-top:32px}
figure{margin:0}
figcaption{margin-top:8px;font-size:15px;color:var(--soft)}
.shot{display:block;border:1px solid var(--line);border-radius:4px;overflow:hidden;cursor:zoom-in}
.shot img{display:block;width:100%;height:auto}
:focus-visible{outline:2px solid var(--focus);outline-offset:3px}
.bug,footer{margin-top:48px;padding-top:24px;border-top:1px solid var(--line)}
.go{display:flex;flex-wrap:wrap;align-items:center;gap:8px 24px;margin-top:16px}
.go a{display:inline-flex;align-items:center;min-height:44px}
footer{font-size:15px}
footer *+p{margin-top:8px}
[hidden]{display:none}
dialog{border:0;padding:0;margin:0;width:100vw;height:100dvh;max-width:none;max-height:none;background:#090C0F;color:var(--ink)}
dialog[open]{display:grid;grid-template-rows:auto minmax(0,1fr)}
.bar{display:flex;align-items:center;gap:8px;padding:8px 12px}
.bar span{flex:1;font-size:15px;overflow:hidden;text-overflow:ellipsis;white-space:nowrap}
.bar button{min-width:44px;height:44px;border:1px solid var(--line);border-radius:4px;background:none;color:var(--ink);font:400 15px Archivo,system-ui,sans-serif;cursor:pointer;padding:0 12px}
.view{overflow:auto;display:grid}
.view img{margin:auto;max-width:100%;max-height:100%;display:block;cursor:zoom-in}
.view.full img{max-width:none;max-height:none;cursor:zoom-out}
@media(max-width:760px){.grid{grid-template-columns:minmax(0,1fr);gap:24px;margin-top:24px}.head{margin-top:40px}}
'''

SCRIPT = '''
{
const $=i=>document.getElementById(i),lb=$("lb"),view=$("view"),big=$("big");let shots=[],cur=0;
const show=n=>{cur=(n+shots.length)%shots.length;big.src=shots[cur].getAttribute("href");big.alt=$("cap").textContent=shots[cur].firstElementChild.alt;view.classList.remove("full");$("zoom").textContent="Full size"};
const zoom=()=>{$("zoom").textContent=view.classList.toggle("full")?"Fit":"Full size"};
document.addEventListener("click",e=>{const a=e.target.closest(".shot");if(!a||e.ctrlKey||e.metaKey||e.shiftKey)return;e.preventDefault();show(shots.indexOf(a));lb.showModal()});
$("prev").onclick=()=>show(cur-1);$("next").onclick=()=>show(cur+1);$("close").onclick=()=>lb.close();$("zoom").onclick=zoom;big.onclick=zoom;
lb.onkeydown=e=>{if(view.classList.contains("full"))return;if(e.key==="ArrowRight")show(cur+1);if(e.key==="ArrowLeft")show(cur-1)};
const shape=s=>{document.querySelectorAll("[data-set]").forEach(e=>e.hidden=e.dataset.set!==s);document.querySelectorAll("[data-shape]").forEach(b=>b.setAttribute("aria-pressed",b.dataset.shape===s));shots=[...document.querySelectorAll("main [data-set]:not([hidden]) .shot")]};
document.querySelectorAll("[data-shape]").forEach(b=>b.onclick=()=>{shape(b.dataset.shape);history.replaceState(null,"","#"+b.dataset.shape)});
const fromLink=()=>shape(location.hash==="#16x9"?"16x9":"21x9");addEventListener("hashchange",fromLink);fromLink();
}
'''


def page():
    note = '<p class="note">16:9 isn\'t in the download yet. It follows once its faults are fixed.</p>\n' if WIDE_ONLY else ''
    return f'''<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{TITLE}</title>
<meta name="description" content="{ABOUT}">
<link rel="canonical" href="{URL}">
<link rel="icon" href="favicon.ico">
<meta name="theme-color" content="#0F1418">
<meta property="og:type" content="website">
<meta property="og:url" content="{URL}">
<meta property="og:title" content="{TITLE}">
<meta property="og:description" content="{ABOUT}">
<meta property="og:image" content="{URL}img/share.jpg">
<meta property="og:image:width" content="1200">
<meta property="og:image:height" content="630">
<meta property="og:image:alt" content="Outlier's match page in Football Manager 27">
<meta name="twitter:card" content="summary_large_image">
<style>{STYLE}</style>
</head>
<body>
<div class="wrap">
<header>
<h1>Outlier</h1>
<p>{ABOUT}</p>
<div class="get">
{download()}
</div>
</header>
<main>
<div class="head"><h2>Pictures</h2><div class="shape" role="group" aria-label="Screen shape"><button data-shape="21x9" aria-pressed="true">21:9</button><button data-shape="16x9" aria-pressed="false">16:9</button></div></div>
<div data-set="21x9">
{gallery('21x9')}
</div>
<div data-set="16x9" hidden>
{note}{gallery('16x9')}
</div>
</main>
<section class="bug" aria-labelledby="bug">
<h2 id="bug">Report a bug</h2>
<p>Found something wrong in Outlier? Tell me which screen and what happened. Reports are public, and you need a free GitHub account.</p>
<p class="go"><a class="btn" href="{REPO}/issues/new?template=bug.yml">Report a bug</a><a href="{REPO}/issues?q=is%3Aissue+label%3Abug">See reports so far</a></p>
</section>
<footer>
<p><a href="{REPO}">The code is on GitHub</a></p>
<p data-set="21x9">{taken('21x9')}</p>
<p data-set="16x9" hidden>{taken('16x9')}</p>
<p>Unofficial. Not made or endorsed by Sports Interactive or SEGA. The game, club badges and player pictures belong to their owners.</p>
</footer>
</div>
<dialog id="lb" aria-label="Picture viewer"><div class="bar"><span id="cap"></span><button id="zoom">Full size</button><button id="prev" aria-label="Previous picture">←</button><button id="next" aria-label="Next picture">→</button><button id="close">Close</button></div><div class="view" id="view"><img id="big" alt=""></div></dialog>
<script>{SCRIPT}</script>
</body>
</html>
'''


if __name__ == '__main__':
    (SITE / 'index.html').write_text(page(), encoding='utf-8', newline='\n')
    print('docs/site/index.html written,', 'with' if RELEASED else 'without', 'the download button')
