using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace Outlier;

// 0.13: FM's full pages (data/pages.txt, made by tools/page-table): the number FM knows an open page by, where FM keeps it, and what
// it has to be told to show it. 0.12 asked the open page for that last part, and FM's history had no answer: it knows a page of its
// own files by reference only, so its m_panelID is empty for every one of them.
// No game types, so the tests can run it.
internal static class PageTable
{
    internal readonly record struct Need(string Name, bool Must);        // Must: FM has nothing to show without it
    internal sealed record Row(string Guid, Need[] Needs);

    internal static Dictionary<uint, Row> Read(TextReader r)
    {
        var o = new Dictionary<uint, Row>();
        for (string line; (line = r.ReadLine()) != null;)
        {
            var f = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (f.Length is < 2 or > 3 || !uint.TryParse(f[0], NumberStyles.None, CultureInfo.InvariantCulture, out uint uid)) continue;
            var names = f.Length == 3 ? f[2].Split(',') : Array.Empty<string>();
            o[uid] = new Row(f[1], Array.ConvertAll(names, n => new Need(n.TrimEnd('?'), !n.EndsWith('?'))));
        }
        return o;
    }
}
