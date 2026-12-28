using System;
using System.Collections.Generic;
using System.Text;

namespace Outlier;

// 0.7.84 (0.7.83 run on the test save, 19 Dec): team tips called FM's pizza chart scale the league's best and worst and
// FM's comparison figure its average. Goals per game read "Roda 3.5, League best 2.5", shots "League best 15.9" with ours
// at 25.5. FM's pizza record holds our value, FM's comparison figure and FM's chart scale: a range around that figure
// (its top capped at 100 for a percentage) that FM's own labels clamp to (FM printed 15.9 for our 25.5 shots). Its
// comparison is not the clubs' average either (shots 11.2 against the clubs' 13.05).
//
// The clubs' own figures are in FM's Team Analytics scatters, one dot a club, ours marked. Each scatter axis is kept
// here, by the competition and period the tile shows (its line, e.g. "Eredivisie, This Season") and the measure's
// name, with our club's value on it, and a team pizza's measure takes the league's average, best, worst and our rank
// from it when the same competition, period and measure have OUR value equal to the pizza's (as printed). Any other
// value means the figures are older than the pizza or are another team's: not used. The rank is exact: 1 + the clubs
// strictly better than our value as the scatter has it (review of 0.7.84: the printing tolerance had made a club 0.03
// better count as level). No Unity or FM types here (unit tests: plugin/Outlier.Tests).
internal static class LeagueFigures
{
    internal readonly struct Figures
    {
        public readonly float Mean, Lo, Hi;
        public readonly int Rank, N;
        public Figures(float mean, float lo, float hi, int rank, int n) { Mean = mean; Lo = lo; Hi = hi; Rank = rank; N = n; }
    }

    private sealed class Entry
    {
        public float[] Values;   // every club's, lowest first
        public float Mean;
        public float Own;        // ours, one of Values
    }

    private static readonly Dictionary<string, Entry> ByKey = new();

    // Counts every change to what is kept (new figures, or all dropped): a pizza drawn from older figures is drawn again.
    internal static int Version { get; private set; }
    internal static int Count => ByKey.Count;

    // Letters, digits and % only, lower case: "Eredivisie, This Season" and "eredivisie · this season" are one scope
    // ("Pass %" stays apart from "Pass"). 0.7.85 (0.7.84 run): FM's text tags are left out, only the words FM draws
    // count: Key Findings' line reads '<color="#FFFFFF"><link="0"><style="Norml">Eredivisie</style></link></color>, This
    // Season' where Team Analytics' reads 'Eredivisie, This Season', and the tags' own letters had made them two scopes.
    // A '<' with no '>' after it is no tag (and, not being a letter, is dropped like any other sign).
    internal static string Norm(string s)
    {
        if (string.IsNullOrEmpty(s)) return "";
        var sb = new StringBuilder(s.Length);
        for (int i = 0; i < s.Length; i++)
        {
            char ch = s[i];
            if (ch == '<' && TagEnd(s, i) is int end) { i = end; continue; }
            if (char.IsLetterOrDigit(ch) || ch == '%') sb.Append(char.ToLowerInvariant(ch));
        }
        return sb.ToString();
    }

    // FM's text tags ("<color=#..>", "<link=..>", "</style>"): '<' then a letter, '/' or '#', up to the next '>' (code
    // review: "a < b > c" or "x<5" is text, not a tag). The '>' index, or null.
    private static int? TagEnd(string s, int i)
    {
        if (i + 1 >= s.Length) return null;
        char c = s[i + 1];
        if (!char.IsLetter(c) && c != '/' && c != '#') return null;
        int end = s.IndexOf('>', i + 2);
        return end > i ? end : null;
    }

    private static string KeyOf(string scope, string label)
    {
        string a = Norm(scope), b = Norm(label);
        return a.Length == 0 || b.Length == 0 ? null : a + "|" + b;
    }

    // One scatter axis: every club's value (four or more) and ours. True when it changed what is kept.
    internal static bool Feed(string scope, string label, IReadOnlyList<float> values, float own)
    {
        string k = KeyOf(scope, label);
        if (k == null || values == null || float.IsNaN(own) || float.IsInfinity(own)) return false;
        var v = new List<float>(values.Count);
        foreach (var x in values) if (!float.IsNaN(x) && !float.IsInfinity(x)) v.Add(x);
        if (v.Count < 4) return false;
        v.Sort();
        var arr = v.ToArray();
        if (Array.IndexOf(arr, own) < 0) return false;   // second review: ours must be one of the clubs given
        if (ByKey.TryGetValue(k, out var old) && old.Own == own && Equal(old.Values, arr)) return false;
        double sum = 0;
        foreach (var x in arr) sum += x;
        ByKey[k] = new Entry { Values = arr, Mean = (float)(sum / arr.Length), Own = own };
        Version++;
        return true;
    }

    private static bool Equal(float[] a, float[] b)
    {
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++) if (a[i] != b[i]) return false;
        return true;
    }

    // The league's figures for a measure whose value is v (ours on a pizza): false unless the scatter's value for us
    // prints as v. Rank: 1 + the clubs strictly better than ours (higher, or lower where lower is better), from the
    // scatter's exact values; clubs on exactly our value share our rank.
    internal static bool TryGet(string scope, string label, float v, bool lowerBetter, out Figures f)
    {
        f = default;
        string k = KeyOf(scope, label);
        if (k == null || float.IsNaN(v) || float.IsInfinity(v) || !ByKey.TryGetValue(k, out var e)) return false;
        if (Math.Abs(e.Own - v) > Tol(v)) return false;
        int better = 0;
        foreach (var x in e.Values) if (lowerBetter ? x < e.Own : x > e.Own) better++;
        f = new Figures(e.Mean, e.Values[0], e.Values[e.Values.Length - 1], 1 + better, e.Values.Length);
        return true;
    }

    // Figures are kept for this measure (whatever the value): a pizza's measure that matches none is worth a log line.
    internal static bool Knows(string scope, string label)
    {
        string k = KeyOf(scope, label);
        return k != null && ByKey.ContainsKey(k);
    }

    // Everything dropped: another save loaded, a match played, or the game moved on a day (Continue).
    internal static void Clear()
    {
        if (ByKey.Count == 0) return;
        ByKey.Clear();
        Version++;
    }

    // The pizza's value and the scatter's are ours when they print the same in Outlier's tips (KeyFindings.Num: no
    // decimals from 100, two under 1, one otherwise), i.e. within half of that last digit, so one side rounded for
    // display still finds the other. Used only to match ours, never to rank.
    internal static float Tol(float v)
    {
        float a = Math.Abs(v);
        return (a >= 100f ? 0.5f : a < 1f ? 0.005f : 0.05f) + 1e-5f;
    }
}
