# Contributing

Found something wrong? Tell me with the [bug report form](https://github.com/iinatee/outlier-fm/issues/new?template=bug.yml). For a
larger change to the code, please ask me in an issue first.

Please never commit Football Manager's files, or files made from them, such as BepInEx's `interop` folder.

## Skin, layouts and installer

You need Python 3.10 or later:

```
pip install -r builder/requirements.txt pytest
python -m pytest -q tests
```

| Command | What it does |
|---|---|
| `python builder/patches.py list` | Lists the layout patches |
| `python builder/patches.py check <folder>` | Reads, saves and reads again copies of FM's interface bundles |
| `python builder/patches.py patch <bundles> <output> [--aspect 16:9]` | Runs the patches on copies, for 21:9 unless told otherwise |
| `python builder/installer.py --selftest [--aspect 16:9]` | Checks that the installer has everything it needs |
| `python builder/installer.py --skins-dir <...> --game-dir <...>` | Runs the installer on folders of your choice |
| `python builder/perf_budget.py` | Checks the skin against the [performance limits](performance.md) |

Work on copies of FM's bundles, made while FM is closed.

| Path | What it is |
|---|---|
| `skin/outlier/` | The skin: `main.uss`, the style sheets in `styles/` and the pictures in `assets/` |
| `skin/variants/16x9/`, `builder/variants.py` | What 16:9 has in place of the 21:9 files |
| `builder/engine.py`, `builder/patches.py` | The patching engine, and the patches with their command line |
| `builder/installer.py` | Installs the skin and layouts with Python, for development |
| `builder/skinversion.py` | The version. A new one goes there and into `plugin/Outlier/Plugin.cs`; then run `python tools/bootmark.py` |
| Other files in `builder/` | The patches of one screen or area each, such as `tactics.py` |
| `app/` | The app people download: installs, updates and uninstalls Outlier ([how to build it](../app/README.md)) |

Outlier's own style classes start with `olr-` and its variables with `--olr-`.

## The plugin

The unit tests need the .NET SDK, version 8 or later, and no game files:

```
dotnet test plugin/Outlier.Tests
```

To build the plugin, copy `BepInEx\core\*.dll` and `BepInEx\interop\*.dll` from a game folder where BepInEx has run once
into a folder of your own, and run:

```
dotnet build plugin/Outlier -c Release -p:FmLibs=<that folder>
```

With FM closed, put the built `Outlier.dll` in `BepInEx\plugins\`.
