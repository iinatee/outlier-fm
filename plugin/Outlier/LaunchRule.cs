using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Outlier;

// 0.10.9: when a start-up clip may be moved on, and what a launch's line says. No Unity or FM types here (tested in
// Outlier.Tests).
internal static class LaunchRule
{
    // The same questions FM asks when the mouse is clicked over a start-up clip (SplashScreenController.TrySkipVideo in
    // 27.2.1): a clip is playing, FM marks that clip as one that may be skipped, and this PC has seen them all through
    // once (FM's own CanSkipSplashVideos setting). FM's fourth, that the next clip is ready, is asked frame by frame.
    internal static bool MayMoveOn(int clip, IReadOnlyList<bool> skippable, bool seenOnce) =>
        seenOnce && clip >= 0 && clip < skippable.Count && skippable[clip];

    // The film that stays up until FM has loaded: the last of the list (0.10.18, BootScreen)
    internal static bool Last(int clip, int count) => count > 1 && clip == count - 1;

    internal const string Header = "started\tversion\tskip_on\tmoved_on\tplugin_s\tvideos_s\tvideos_end_s\tmenu_s\tclips";

    // One launch as a row of launch.tsv. Every time is in seconds since FM's process started; -1: not seen.
    internal static string Row(string started, string version, bool skipOn, int movedOn, double plugin, double videos,
        double videosEnd, double menu, IReadOnlyList<(int Clip, double At)> clips)
    {
        var sb = new StringBuilder();
        sb.Append(started).Append('\t').Append(version).Append('\t').Append(skipOn ? "yes" : "no").Append('\t').Append(movedOn);
        foreach (double d in new[] { plugin, videos, videosEnd, menu }) sb.Append('\t').Append(S(d));
        return sb.Append('\t').Append(Clips(clips, videosEnd)).ToString();
    }

    // "1: 0.4, 2: 9.9": how long each clip was up (the last until FM took the clips away)
    internal static string Clips(IReadOnlyList<(int Clip, double At)> clips, double end)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < clips.Count; i++)
        {
            double to = i + 1 < clips.Count ? clips[i + 1].At : end;
            if (sb.Length > 0) sb.Append(", ");
            sb.Append(clips[i].Clip + 1).Append(": ").Append(to < clips[i].At ? "?" : S(to - clips[i].At));
        }
        return sb.ToString();
    }

    internal static string S(double d) => d < 0 ? "-" : d.ToString("0.0", CultureInfo.InvariantCulture);
}
