# Plugin

The plugin (`plugin/Outlier`, C# for BepInEx 6) draws Outlier's data views: Key Findings, the Data Hub graphs, the player
card, squad data, the match page's statistics and more. It is made for BepInEx 6.0.0-be.791 (Unity IL2CPP, win-x64) on
FM 27.2.1. The installer puts it in the game.

## Settings

The settings are in `BepInEx\config\outlier.cfg`, which is written the first time FM starts with the plugin. Every setting
has a line in the file that says what it does. Colours, layouts and themes can also be changed in the game, under
Preferences, in the Outlier tab. A change made in the file takes effect the next time FM starts.

| Setting | What it does |
|---|---|
| `[Views]` | One switch for each data view. `false` means FM shows its own screen there |
| `[Safety] RunOnUnknownFmVersion` | `false` by default: on an FM build the plugin wasn't made for it stays off, and the log says why |
| `[Privacy] NamesInLogs` | `false` by default: names of players and clubs are replaced by `[name]` in the logs, and screen dumps are not written |

A view whose code fails 20 times within 30 seconds stops until the game is restarted, with one line in the log.

To build the plugin, see [Contributing](../CONTRIBUTING.md#the-plugin).
