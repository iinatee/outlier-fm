using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace Outlier;

// 0.10.9 (Nathan 21 Dec 23:09: "Part of the WTS skin speeds up the game launch - can you open a thread to investigate and
// implement that"): FM's start-up clips moved on by themselves, and every launch timed.
//
// What FM 27.2.1 does (its BootToInit and SplashScreenController): it plays four clips in a row (Start 18.9 s, Licences
// 9.9 s, Loading 9.9 s, Loading_Wait up to 50.9 s) and only begins loading its first scene once the LAST one starts. So
// 38.8 s of every launch go by with nothing of that scene loading. A mouse click moves a clip on, for the clips FM marks
// as skippable (all but Licences), once they have all been seen through on this PC. This does that click's work, under
// the same conditions, through FM's own MoveToNextVideo:
//   * the Licences clip plays in full (FM does not let it be skipped);
//   * on a PC that has never seen the clips through, nothing is touched;
//   * the photosensitivity warning after them is not one of the clips and stays as FM shows it.
// FM's files are not changed. [Launch] SkipIntroVideos = false leaves the clips alone; the launch is timed either way:
// one line in probe.log and one row in outlier-probe\launch.tsv, which is kept from one launch to the next.
internal static class Launch
{
    public static bool Skip = true;   // [Launch] SkipIntroVideos
    private const float GiveUp = 300f;   // seconds after FM's engine started: whatever happened, stop looking

    private static bool _clipsOver, _done, _mayMove, _seen;
    private static int _clip = -1, _movedOn;
    private static double _plugin = -1, _videos = -1, _videosEnd = -1;
    private static DateTime _start;
    private static readonly List<(int Clip, double At)> Clips = new();

    // as the plugin loads
    public static void Begin()
    {
        try { using var p = Process.GetCurrentProcess(); _start = p.StartTime; }
        catch { _start = DateTime.Now; Out.Line("launch: FM's start time not known, times count from the plugin's start"); }
        _plugin = Since();
    }

    private static double Since() => (DateTime.Now - _start).TotalSeconds;

    public static void Tick(float t)
    {
        if (_clipsOver) return;
        if (_done || t > GiveUp) { _clipsOver = true; BootScreen.Hide("the start menu is up"); return; }
        var c = SplashScreenController.s_instance;
        if (c == null)
        {
            // FM clears it as the clips' scene goes
            if (_seen) { _videosEnd = Since(); _clipsOver = true; BootScreen.Hide("the films are over"); }
            return;
        }
        _seen = true;
        int clip = c.m_currentVideoIndex;
        if (clip < 0) return;   // the clips are still loading
        if (clip != _clip)
        {
            _clip = clip;
            double at = Since();
            if (_videos < 0) _videos = at;
            Clips.Add((clip, at));
            if (c.m_videoList is { } films && LaunchRule.Last(clip, films.Cast<Il2CppSystem.Collections.Generic.ICollection<UnityEngine.Video.VideoClip>>().Count)) BootScreen.Show();   // 0.10.18
            _mayMove = Skip && LaunchRule.MayMoveOn(clip, Skippable(c), c.m_canSkipVideos);
            if (Skip && Clips.Count == 1 && !c.m_canSkipVideos)
                Out.Line("launch: FM has not shown its start-up clips through on this PC yet, so they play in full this time");
        }
        if (!_mayMove) return;
        // FM's own last question: the next clip is there and ready. (The last clip has no next: it stays until FM is done.)
        var next = c.m_bufferingVideoPlayer;
        if (next == null || next.clip == null || !next.isPrepared) return;
        _mayMove = false;
        _movedOn++;
        c.MoveToNextVideo();
    }

    private static List<bool> Skippable(SplashScreenController c)
    {
        var r = new List<bool>();
        var l = c.m_videoListSkippable;
        for (int i = 0; l != null && i < l.Count; i++) r.Add(l[i]);
        return r;
    }

    // FM closes its first loading screen: the start menu is up (MatchLoadFade.ClosePrefix, every loading screen)
    public static void LoadingClosed()
    {
        if (_done || _plugin < 0) return;
        _done = true;
        double menu = Since();
        Out.Line($"launch: start menu {LaunchRule.S(menu)} s after FM started (plugin {LaunchRule.S(_plugin)}, clips from {LaunchRule.S(_videos)} to {LaunchRule.S(_videosEnd)}; seconds each clip was up: {LaunchRule.Clips(Clips, _videosEnd)}); " +
            (Skip ? $"Outlier moved {_movedOn} on" : "SkipIntroVideos is off in outlier.cfg"));
        string row = LaunchRule.Row(_start.ToString("yyyy-MM-dd HH:mm:ss"), Plugin.Version, Skip, _movedOn, _plugin, _videos, _videosEnd, menu, Clips);
        bool head = !File.Exists(Path.Combine(Out.Dir, "launch.tsv"));
        Out.Append("launch.tsv", (head ? LaunchRule.Header + "\n" : "") + row + "\n");
    }
}
