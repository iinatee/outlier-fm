# The Outlier app: source

What the app does and how it keeps FM's files safe: [docs/installer.md](../docs/installer.md). It runs on the .NET Framework
that is part of Windows 10 and 11.

| Folder | What it is |
|---|---|
| `Outlier.App/` | The app: `Window.cs` what you see, `Engine.cs` what it does, `Changes.cs` all or nothing, `Bundle.cs`, `Lz4.cs` and `Delta.cs` FM's files |
| `Outlier.Pack/` | Makes what the app carries |
| `Outlier.App.Tests/` | The tests, on a stand-in FM folder, or on real files given as arguments |
| `build.sh` | Builds it all |
