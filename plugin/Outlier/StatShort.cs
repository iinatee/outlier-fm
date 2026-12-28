using System;

namespace Outlier;

// 0.10.13 (owner 21 Dec 23:56 on 0.10.12, the next opposition's Overview: FM's General Performance pizza in its 292-unit
// chart had "...ts On Target Ratio (%)" cut at the tile's edge and "Expected Goals Against per Game" running into
// "Non Penalty Expected Goals per 90" and the bottom label's figure; 0.10.12's fitting had scaled them to 11 px and they
// were still 4-5 px too wide, so their centred names spilled out of their room on both sides). Where a pizza label's
// name does not fit its room even stacked, Charts.FitLabels puts this shorter form of FM's words before it scales the
// font: the terms FM's own short labels use (xG, xGA, NPxG, xA, "%" for "Ratio (%)", "/90", "/Game"). A name with none
// of these phrases is kept as it is. No game types here (tests).
// 0.10.14 (the next opposition's Overview as drawn, the owner's pick 22 Dec 01:36 "Build it as drawn"): once one label of a
// pizza takes the short form, every label of that pizza does (Charts.FitLabels), so the chart reads in one set of terms;
// the three ratios FM spells out in full get the drawing's shorter names (Pass %, On Target %, Tackles Won %).
internal static class StatShort
{
    private static readonly (string Long, string Short)[] Rules =
    {
        ("Non Penalty Expected Goals", "NPxG"),
        ("Non-Penalty Expected Goals", "NPxG"),
        ("Expected Goals Against", "xGA"),
        ("Expected Goals", "xG"),
        ("Expected Assists", "xA"),
        ("Pass Completion Ratio (%)", "Pass %"),
        ("Shots On Target Ratio (%)", "On Target %"),
        ("Shots on Target Ratio (%)", "On Target %"),
        (" Ratio (%)", " %"),
        (" (%)", " %"),
        (" per 90 Minutes", "/90"),
        (" per 90", "/90"),
        (" Per 90", "/90"),
        (" per Game", "/Game"),
        (" Per Game", "/Game"),
        (" per Match", "/Match"),
    };

    public static string Short(string name)
    {
        if (string.IsNullOrEmpty(name)) return name ?? "";
        string s = name;
        foreach (var (l, sh) in Rules)
        {
            int i = s.IndexOf(l, StringComparison.Ordinal);
            if (i >= 0) s = s.Substring(0, i) + sh + s.Substring(i + l.Length);
        }
        return s.Trim();
    }
}
