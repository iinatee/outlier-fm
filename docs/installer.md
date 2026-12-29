# The Outlier app

`Outlier.exe` installs, updates, repairs and uninstalls Outlier. It is one small file and needs nothing else installed.

**What it does to FM's files**
- It knows the SHA-256 of FM's own copy of every file it changes, and of Outlier's. Anything else is refused before a single
  file is written: another FM version, or a file changed by another add-on (Steam's file check puts those right).
- It keeps FM's own copies in `Documents\Sports Interactive\Football Manager 27\skins\outlier-backup\originals`, and checks
  each one before it relies on it.
- All changes happen, or none. If one fails, or the PC goes off halfway, everything is put back, at once or when the app is
  next opened.
- FM's files are not in the app, only what Outlier changes in them. The app makes the result from your own copy.

**Screen shape.** The app holds Outlier for 21:9 and for 16:9. It picks one from your main screen; the two buttons at the foot of
its window choose the other, now or later. If you play FM in a window, choose the shape of that window.

**The plugin** runs in BepInEx 6.0.0-be.791. When FM doesn't have it, the app downloads it from BepInEx's own site
(builds.bepinex.dev) and checks its SHA-256. BepInEx that is there already is used where it is; an older Outlier plugin is
replaced. Uninstall takes BepInEx out too, unless another plugin uses it. Settings and bookmarks always stay. The app starts with one setting off, "Squad and Tactics stay loaded once you leave them" (`PagesKept`), because it slows 0.52 more than it helps. A choice of your own stays.

**After an FM update**, wait for the Outlier release for that version. The app checks this and changes nothing if it doesn't
match. Uninstall always works.

**When it says that something else changed FM's files**, let Steam put them right: right-click the game, then
**Properties > Installed Files > Verify integrity of game files**. Then open the app again.
