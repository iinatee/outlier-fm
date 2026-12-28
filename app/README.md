# The Outlier app

One small file, `Outlier.exe`, that installs, updates, repairs and uninstalls Outlier. It needs nothing installed: it runs
on the .NET Framework that is part of Windows 10 and 11.

**What it does to FM's files**
- It knows the SHA-256 of FM's own copy of every file it changes, and of Outlier's. Anything else is refused before a single
  file is written: another FM version, or a file changed by another add-on (Steam's file check puts those right).
- It keeps FM's own copies in `Documents\Sports Interactive\Football Manager 27\skins\outlier-backup\originals`, and checks
  each one before it relies on it.
- All changes happen, or none. If one fails, or the PC goes off halfway, everything is put back, at once or when the app is
  next opened.
- FM's files are not in the app, only what Outlier changes in them. The app makes the result from your own copy.

**The plugin** runs in BepInEx 6.0.0-be.791. When FM doesn't have it, the app downloads it from BepInEx's own site
(builds.bepinex.dev) and checks its SHA-256. BepInEx that is there already is used where it is; an older Outlier plugin is
replaced. Uninstall takes BepInEx out too, unless another plugin uses it. Settings and bookmarks always stay.

| Folder | What it is |
|---|---|
| `Outlier.App/` | The app: `Window.cs` what you see, `Engine.cs` what it does, `Changes.cs` all or nothing, `Bundle.cs`, `Lz4.cs` and `Delta.cs` FM's files |
| `Outlier.Pack/` | Makes what the app carries |
| `Outlier.App.Tests/` | The tests, on a stand-in FM folder, or on real files given as arguments |
| `build.sh` | Builds it all |
