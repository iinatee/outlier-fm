"""The hosted page (docs/site) is what tools/build_site.py writes, and every file it points to is there."""
import importlib.util
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
spec = importlib.util.spec_from_file_location('build_site', ROOT / 'tools' / 'build_site.py')
build_site = importlib.util.module_from_spec(spec)
spec.loader.exec_module(build_site)
PAGE = (build_site.SITE / 'index.html').read_text(encoding='utf-8')


def test_page_is_up_to_date():
    assert PAGE == build_site.page(), 'run python tools/build_site.py'


def test_every_file_is_there():
    files = set(re.findall(r'(?:img|font)/[\w.-]+\.(?:webp|jpg|woff2)', PAGE)) | {'favicon.ico'}
    assert len(files) > 20
    assert not [name for name in files if not (build_site.SITE / name).exists()]


def test_download_button_only_after_release():
    assert (build_site.DOWNLOAD in PAGE) == build_site.RELEASED
