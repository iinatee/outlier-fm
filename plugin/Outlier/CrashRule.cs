using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.10.23: what the next start makes of a session that ended without FM closing (BlackBox). Free of Unity and FM types, so
// Outlier.Tests checks it without the game.
internal static class CrashRule
{
    // The parts that put a page of Outlier's in the place of FM's. These are left to FM after one crash.
    public static readonly HashSet<string> Pages = new()
    {
        "recruit", "recruitdata", "clubpage", "clubhistory", "managerpage", "compsite", "comptable", "oppreport", "opppage", "oppshape", "transferhistory", "financewages",
        "contracts", "negotiation", "comppage", "instructiondata", "teamfigures", "feedback", "compstats", "continue", "home", "staffduties", "staffoffers", "nxgn", "messageframe", "archive", "pagepicture",
    };

    // The parts the rest stand on (match state, paced collections, compile-ahead, fades already running, binding releases, the
    // screen timer, dumps): never switched off, neither by failures nor by crashes.
    public static readonly HashSet<string> Core = new() { "match", "gc", "warm", "fade", "release", "screenfill", "dump" };

    // A page that made something this long ago or less was still being filled by FM.
    public const double Fresh = 2.0;

    // How a session ended, as its box says: 0 the game was gone, 1 FM closed in the ordinary way, 2 FM met an error of its own,
    // showed "Application Error" and closed (which is an ordinary close to Unity: 0.10.23, at every player's profile).
    public const int Gone = 0, Closed = 1, Error = 2;

    // What FM writes down that can close it: any exception nothing in it caught, and the plain error by which SI.Core's
    // NativeExceptionHandler reports a fault in FM's own C++ part. FM writes other plain errors in sound sessions.
    public static bool CanClose(bool exception, bool error, string where) => exception || error && where != null && where.Contains("NativeExceptionHandler");

    // The part the session most likely ended in: the one whose code was running, else the page just made. Null: neither.
    public static string Suspect(int end, string inside, string made, double sinceMade)
    {
        if (end == Closed) return null;
        if (inside != null && !Core.Contains(inside)) return inside;
        return made != null && Pages.Contains(made) && sinceMade >= 0 && sinceMade <= Fresh ? made : null;
    }

    // One line per crash, "version<tab>part". A page is FM's own in the session right after a crash in it; and any part from the
    // second crash in it on, for as long as this version of Outlier is installed.
    public static HashSet<string> Off(IEnumerable<string> lines, string version, string now)
    {
        var off = new HashSet<string>();
        if (now != null && Pages.Contains(now)) off.Add(now);
        foreach (var g in lines.Select(l => l.Split('\t')).Where(p => p.Length >= 2 && p[0] == version && p[1] != "" && !Core.Contains(p[1])).GroupBy(p => p[1]))
            if (g.Count() >= 2) off.Add(g.Key);
        return off;
    }
}
