"""plugin/Outlier/boot/mark.png: OUTLIER with the skin's version under it, over FM's last start-up film (BootScreen.cs). To be run with each new version:

    python tools/bootmark.py            # needs Pillow and the font Inter, whose folder is INTER or /usr/share/fonts/opentype/inter

The word and its bar stay as they are; the line under them is written anew, in Inter 28 with 2 between the letters, as at first. The version is noted in
the picture too, for tests/test_skinversion.py."""
import os
import sys

from PIL import Image, ImageDraw, ImageFont, PngImagePlugin

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, 'builder'))
from skinversion import LINE, VERSION

PICTURE = os.path.join(ROOT, 'plugin', 'Outlier', 'boot', 'mark.png')
LEFT, TOP, INK, APART = 42, 110, (169, 179, 192), 2


def main():
    im = Image.open(PICTURE).convert('RGBA'); font = ImageFont.truetype(os.path.join(os.environ.get('INTER', '/usr/share/fonts/opentype/inter'), 'Inter-Regular.otf'), 28)
    im.paste((0, 0, 0, 0), (12, 95, im.width, im.height)); ink = Image.new('L', im.size, 0); d = ImageDraw.Draw(ink); x = LEFT - font.getbbox('F')[0]
    for ch in LINE: d.text((x, TOP + 9 - font.getbbox('F')[1]), ch, fill=255, font=font); x += font.getlength(ch) + APART
    if x > im.width: sys.exit('the line is too long for the picture')
    line = Image.new('RGBA', im.size, INK + (0,)); line.putalpha(ink); im.alpha_composite(line); note = PngImagePlugin.PngInfo(); note.add_text('version', VERSION); im.save(PICTURE, pnginfo=note, optimize=True); print(LINE)


if __name__ == '__main__': main()
