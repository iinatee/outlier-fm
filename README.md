# Outlier

My dark, data-first skin for Football Manager 27.

[![Tests](https://github.com/iinatee/outlier-fm/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/iinatee/outlier-fm/actions/workflows/tests.yml)
[![Licence: MIT](https://img.shields.io/badge/licence-MIT-blue.svg)](LICENSE)

![Home](docs/images/home.jpg)

I'm making Outlier for my own game. It restyles FM's screens, rearranges their layouts and adds data views
of its own. I want the interface to stay quiet, with colour kept for the data that stands out.

**[More pictures on the website](https://iinatee.github.io/outlier-fm/)**, at 21:9 and 16:9.

## Download

1. **[Download Outlier](https://github.com/iinatee/outlier-fm/releases/latest/download/Outlier.exe)** (`Outlier.exe`, about 5 MB).
2. Close FM, open `Outlier.exe` and press **Install**. It picks 21:9 or 16:9 from your screen, and you can choose the other
   one. Windows may warn about an unknown publisher, because I haven't signed the app: **More info**, then **Run anyway**.
3. Start FM and choose **Outlier** in Preferences (the skin list is at the bottom). The first start can take a few minutes with
   nothing on the screen, and needs the internet.

The same app updates and uninstalls Outlier, and it can always put FM's own files back: see [how it works](docs/installer.md).

| | |
|---|---|
| Game version | Football Manager 27.2.1, on Windows |
| 21:9 screens | What I play on. Tested in game at 3440 × 1440 |
| 16:9 screens | Tested in game at 1920 × 1080. A few labels are still cut short |
| Other shapes | Not supported |

## What it changes

- **Home:** the next match, recent results, messages, news, the league table and your players on one page.
- **Data Hub:** team and player graphs compared with the league median, Key Findings and a Last Match page.
- **Players:** a player card with attributes, form and percentiles, and a reworked player page.
- **Tactics:** the pitch and the squad table side by side, and a reworked window for picking a player.
- **Match day:** live statistics, formations, passes, shots, heat maps and the league table on the match page.
- **Colours:** a choice of colour themes in FM's Preferences.

| Data Hub | Player card |
|---|---|
| ![Data Hub, Team Analytics](docs/images/data-hub.jpg) | ![Player card](docs/images/player-card.jpg) |

| Tactics | Match page |
|---|---|
| ![Tactics](docs/images/tactics.jpg) | ![Match page](docs/images/match.jpg) |

## Report a bug

If something looks wrong, please tell me with the [bug report form](https://github.com/iinatee/outlier-fm/issues/new?template=bug.yml).
It asks which screen and what happened. Reports are public. Claude, an AI assistant, sorts them and answers for me, and I
decide on anything major: see [how I handle reports](docs/bug-reports.md).

## How it is made

Outlier has four parts:

| Part | Where | What it does |
|---|---|---|
| Skin | [`skin/`](skin) | Style sheets and pictures: colours, frames, menus |
| Layout patches | [`builder/`](builder) | Change the layout of FM's screens |
| App | [`app/`](app) | Puts everything in the game, and takes it out again |
| Plugin | [`plugin/`](plugin) | The data views, written in C# for BepInEx 6 |

[`tests/`](tests) holds the tests and [`tools/`](tools) the scripts I use while making Outlier.

- [Documentation](docs/README.md): the app, the plugin's settings, the design and every change
- [Contributing](docs/CONTRIBUTING.md): how to build and test it

## Licence

[MIT](LICENSE). I keep Football Manager's files and other skins' code out of this repository. The layout patching comes from
my own [ctrl27-ultrawide](https://github.com/iinatee/ctrl27-ultrawide). The pictures show Football Manager 27 with Outlier; the game,
club badges and player pictures in them belong to their owners.

Outlier is unofficial. It is not made or endorsed by Sports Interactive or SEGA.
