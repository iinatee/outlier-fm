using System;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using HarmonyLib;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;

namespace Outlier;

// Outlier's plugin: things a skin can't do. Reads FM's data through FM's own
// binding system and draws with Unity's Painter2D. Never writes game data.
[BepInPlugin(Guid, "Outlier", Version)]
public class Plugin : BasePlugin
{
    public const string Guid = "fm.outlier";
    public const string Version = "0.61.0";

    internal static ManualLogSource L;

    public override void Load()
    {
        L = Log;
        L.LogInfo($"Outlier {Version} loaded (Unity {Application.unityVersion}, FM {Application.version})");
        Out.Start();
        try { Launch.Begin(); } catch (Exception e) { Out.Line("launch: " + e.Message); }
        try { InstallCheck.Start(Application.dataPath); }
        catch (Exception e) { Out.Line("install: check not started: " + e.Message); }
        // first, before FM builds any grid: saved match layouts would replace Outlier's (owner 14 Dec 20:26)
        try { LayoutGuardFm.AtStart(); }
        catch (Exception e) { Out.Line("guard: could not run, saved match layouts left in place: " + e); }
        // 0.8.0 (WTS ideas 3 and 4): outlier.cfg's switches, and only on an FM version this build was made for
        try { Settings.Load(); }
        catch (Exception e) { Out.Line("settings: outlier.cfg not read, every view on: " + Settings.FirstLine(e.Message)); }
        try { foreach (var part in BlackBox.Start(Out.Dir, Version)) Settings.LeaveToFm(part); }   // 0.10.23
        catch (Exception e) { Out.Line("blackbox: " + Settings.FirstLine(e.Message)); }
        string fm = Application.version;
        if (!Settings.KnownVersion(fm))
        {
            if (!Settings.RunOnUnknownFm)
            {
                string why = $"FM {fm} is not a version this Outlier build was made for ({string.Join(", ", Settings.KnownFm)}): the plugin stays off and FM shows its own views. To run it anyway, set RunOnUnknownFmVersion = true in {Settings.Path_}";
                Out.Line("version: " + why);
                L.LogWarning(why);
                return;
            }
            Out.Line($"version: FM {fm} is not a version this build was made for ({string.Join(", ", Settings.KnownFm)}); running anyway (RunOnUnknownFmVersion = true)");
        }
        Loader.On = Settings.On("LoadingAnimation");
        var h = new Harmony(Guid);
        try { LayoutGuardFm.Install(h); }
        catch (Exception e) { Out.Line("guard: could not install its log hooks: " + e); }
        try { Charts.Install(h); }
        catch (Exception e) { Out.Line("charts: could not install, FM's radars stay: " + e); }
        try { BackTo.Install(h); } catch (Exception e) { Out.Line("back: " + e.Message); }
        try { Expand.Install(h); }
        catch (Exception e) { Out.Line("expand: could not install: " + e); }
        try { MatchMode.Install(h); }
        catch (Exception e) { Out.Line("match install: " + e.Message); }
        try { MatchLoadFade.Install(h); }
        catch (Exception e) { Out.Line("mload: could not install: " + e); }
        // HeatProbe (0.7.58) did its job in B54; team heat maps wait until after v1.0 (owner 14 Dec 20:26), so it no
        // longer runs on the match screen.
        try { Projection.Install(h); }
        catch (Exception e) { Out.Line("projection: could not install: " + e); }
        if (Settings.On("ZoneMaps")) try { ZoneMaps.Install(h); }
        catch (Exception e) { Out.Line("zones: could not install, FM's zone maps stay: " + e.Message); }
        if (Settings.On("LastMatch")) try { LastMatch.Install(h); }
        catch (Exception e) { Out.Line("lastmatch: could not install, FM's graphs stay: " + e.Message); }
        if (Settings.On("HoverCard")) try { Hover.Install(h); }
        catch (Exception e) { Out.Line("hover: could not install: " + e); }
        if (Settings.On("MatchCard")) try { MatchCard.Install(h); }
        catch (Exception e) { Out.Line("matchcard: could not install; FM's in-match player panel stays: " + e.Message.Split('\n')[0]); }
        if (Settings.On("Finances")) try { Finance.Install(h); }
        catch (Exception e) { Out.Line("finance: could not install axis years: " + e); }
        if (Settings.On("MenuDetails")) try { Menus.Install(h); } catch (Exception e) { Out.Line("menus: " + e.Message); }
        if (Settings.On("TransferHistory")) try { TransferHistory.Install(h); }   // 0.10.14
        catch (Exception e) { Out.Line("transferhistory: another season is noticed a little later: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("ClubOverview") || Settings.On("ClubHistory") || Settings.On("ManagerProfile")) try { ClubArt.Start(); } catch (Exception e) { Out.Line("clubart: " + e.Message); }   // 0.10.15
        if (Settings.On("SmoothScreens")) Flow.Install(h);   // 0.10.17
        if (Settings.On("ContinuePanel")) ContinueCard.Install(h);
        Rail.Install(h);   // 0.10.17
        if (Settings.On("HomeStays")) try { HomeTurn.Install(h); }   // after 0.37
        catch (Exception e) { Out.Line("hometurn: could not install, Home is made anew each time: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("PreferencesTab")) try { PrefReturn.Install(h); }   // after 0.48.0
        catch (Exception e) { Out.Line("prefreturn: could not install, a changed setting may lead to Home: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("PageStays")) try { PageStay.Install(h); }   // after 0.38.1
        catch (Exception e) { Out.Line("pagestay: could not install, a page goes before the next one is there: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("FullHeight")) try { RowFill.Install(h); }   // 0.12
        catch (Exception e) { Out.Line("rowfill: could not install, pages of tiles keep FM's rows: " + Settings.FirstLine(e.Message)); }
        try
        {
            string kept = System.IO.Path.Combine(Out.Dir, "datahub-graphs.txt"), old = System.IO.Path.Combine(Out.Dir, "datahub-none.txt");
            if (System.IO.File.Exists(kept)) HubPicks.Load(System.IO.File.ReadAllLines(kept));
            HubPicks.Keep = l => System.IO.File.WriteAllLines(kept, l);
            if (System.IO.File.Exists(old)) System.IO.File.Delete(old);      // 0.17's and 0.18's
        }
        catch (Exception e) { Out.Line("hubpicks: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("GraphOrder")) try { TileRows.Install(h); }   // 0.16
        catch (Exception e) { Out.Line("tilerows: could not install, analytics graphs stay in FM's order: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("GapScroll")) try { PageWheel.Install(h); }   // 0.13
        catch (Exception e) { Out.Line("pagewheel: could not install, the gaps between tiles don't scroll: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("StillMarkers")) try { PitchStill.Install(h); }   // 0.15
        catch (Exception e) { Out.Line("pitchstill: could not install, markers may move a dot at the first hover: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("MessageArchive")) try { MessageKeep.Install(h); } catch (Exception e) { Out.Line("archive: FM's list could not be reached, archived messages stay in it: " + Hover.FirstLine(e.Message)); }   // after 0.60.1
        if (Settings.On("PickedRowsStay")) try { PickStays.Install(h); }   // after 0.59.2
        catch (Exception e) { Out.Line("pickstays: not installed, a row goes to its new place at once: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("RolePlaces")) try { PitchPlaces.Install(h); }   // 0.32
        catch (Exception e) { Out.Line("pitchplaces: could not install, markers stand where FM puts them: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("PhotoEdges")) try { PhotoEdge.Install(h); }   // after 0.25.0
        catch (Exception e) { Out.Line("photoedge: could not install, players' photos keep a faint line along the top: " + Settings.FirstLine(e.Message)); }
        if (Settings.On("KeepTabs")) try { TabKeep.Install(h); } catch (Exception e) { Out.Line("tabkeep: not installed: " + e.Message); }   // 0.22.1: Tactics in a match
        if (Settings.On("KeepTabs")) try { HubKeep.Install(h); }   // 0.19: before Fade, which asks it whether a part was kept
        catch (Exception e) { Out.Line("hubkeep: could not install, FM makes the Data Hub's parts anew at every change: " + Settings.FirstLine(e.Message)); }
        try { Closing.Install(h); }   // 0.21
        catch (Exception e) { Out.Line("closing: could not install, FM's log may show faults as it closes: " + Settings.FirstLine(e.Message)); }
        try { Fade.Install(h); }
        catch (Exception e) { Out.Line("fade: could not install, no transitions: " + e); }
        if (Settings.On("RowsInTurn")) try { RowPace.Install(h); } catch (Exception e) { Out.Line("rowpace: not installed: " + e.Message); }      // after 0.51.0
        if (Settings.On("PagesKept")) try { PageKeep.Install(h); } catch (Exception e) { Out.Line("pagekeep: not installed, every page is made anew each time: " + e.Message); }      // after 0.51.0
        try { ScreenTime.Install(h); }
        catch (Exception e) { Out.Line("screenfill: could not install: " + e); }
        if (Settings.On("CompetitionColours")) try { CompColour.Install(h); }
        catch (Exception e) { Out.Line("compcolour: could not install, tables found by the census only: " + e.Message); }
        // 0.10.13: the league's limits as last read, so that ratings have their colours before this session's league read
        try { var f = System.IO.Path.Combine(Out.Dir, Ratings.File); if (System.IO.File.Exists(f)) Ratings.Load(System.IO.File.ReadAllText(f)); }
        catch (Exception e) { Out.Line("ratings: the last session's limits not read: " + e.Message); }
        AttrInk.H = h;            // after 0.30: hooked only once a limit of the attributes was moved
        if (Settings.On("RatingColours")) try { RatingInk.Install(h); }   // 0.10.15: before CellColour, which rests while this works
        catch (Exception e) { Out.Line("ratingink: could not install, ratings are coloured after FM's, as before: " + e.Message); }
        if (Settings.On("RatingColours")) try { CellColour.Install(h); }   // 0.10.7
        catch (Exception e) { Out.Line("cellcolour: could not install, tables found by the census only: " + e.Message); }
        if (Settings.On("DatabaseViews")) try { OwnColumns.Install(h); }   // 0.19: names, headings and sums of the Player Database's views
        catch (Exception e) { Out.Line("ownviews: could not install, the Player Database's views keep FM's words and their sums stay empty: " + e.Message); }
        if (Settings.On("MatchTable")) try { MatchTable.Install(h); }   // after 0.18: Match view on Tactics during a match
        catch (Exception e) { Out.Line("matchtable: could not install, Tactics in a match keeps FM's words over its columns: " + e.Message); }
        try
        {
            ClassInjector.RegisterTypeInIl2Cpp<Runner>();
            AddComponent<Runner>();
        }
        catch (Exception e) { Out.Line("runner: could not attach: " + e); }
    }
}

public class Runner : MonoBehaviour
{
    public Runner(IntPtr ptr) : base(ptr) { }
    private static int _errors;

    private void OnApplicationQuit() => BlackBox.Closed();

    private void Update()
    {
        long t0 = Perf.Now();
        if (!Beat.Now)      // after 0.33: more than 60 frames a second
        {
            try { Probe.Between(); } catch (Exception e) { if (_errors++ < 5) Out.Line("tick error: " + e.Message); }
            Perf.Update(t0); Perf.Frame(false);
            return;
        }
        BlackBox.Frame(t0 / (double)System.Diagnostics.Stopwatch.Frequency);
        // 0.7.79: BeginFrame inside the try (an exception there reached Unity's Update every frame)
        try { Probe.BeginFrame(); Probe.Tick(); }
        catch (Exception e) { if (_errors++ < 5) Out.Line("tick error: " + e.Message); }
        Perf.Update(t0);
        try { Probe.EndFrame(); } catch { }
        Perf.Frame();
    }
}
