using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// 0.10.23: what the next start makes of a session that ended without FM closing (BlackBox). Free of Unity and FM types, so
// Outlier.Tests checks it without the game.
internal static class CrashRule
{
    // The parts that put a page of Outlier's in the place of FM's. Only these can be left to FM after a crash.
    public static readonly HashSet<string> Pages = new()
    {
        "recruit", "recruitdata", "clubpage", "clubhistory", "managerpage", "opppage", "oppshape", "transferhistory", "financewages",
        "contracts", "negotiation", "comppage",
    };

    // A page that made something this long ago or less was still being filled by FM.
    public const double Fresh = 2.0;
    // A page's own work in one frame from here on means it was making the page, not only looking whether it is needed.
    public const double MakingMs = 1.0;      // pages are made in pieces of about 1.5 ms a frame

    // Which page the session most likely ended in: the one whose code was running, else the one just made. Null: neither.
    public static string Suspect(bool closed, string inside, string made, double sinceMade)
    {
        if (closed) return null;
        if (inside != null && Pages.Contains(inside)) return inside;
        return made != null && Pages.Contains(made) && sinceMade >= 0 && sinceMade <= Fresh ? made : null;
    }

    // One line per crash, "version<tab>part". FM's own page is shown in the session right after a crash; from the second crash in
    // the same page on, for as long as this version of Outlier is installed.
    public static HashSet<string> Off(IEnumerable<string> lines, string version, string now)
    {
        var off = new HashSet<string>();
        if (now != null) off.Add(now);
        foreach (var g in lines.Select(l => l.Split('\t')).Where(p => p.Length >= 2 && p[0] == version && Pages.Contains(p[1])).GroupBy(p => p[1]))
            if (g.Count() >= 2) off.Add(g.Key);
        return off;
    }
}
