using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.0 (owner 21 Dec 21:48: "Can attribute and statistic colours be reworked throughout the game such that they follow a
// fairly standard RAG gradient ... I also want the ability to customise these in game"): the one place every judgement
// colour comes from. Two scales of eight steps, red to green: one for attributes (1-20) and FM's own words and ratings, one
// for percentiles, scores and the verdicts drawn from them.
//
// The skin holds the same colours as USS variables (styles/scale.uss, scale-swatches.uss and scale-bands.uss, written from
// this file by tools/scale_uss.py; tests/test_scale.py checks they match). ScaleUi puts classes on FM's panels that pick a
// preset or one step's swatch, so FM's own numbers and Outlier's change together.
//
// No Unity types here (tests, tools/insight-preview).
internal static class Scale
{
    internal const int Steps = 8;

    // Bands: the steps that stand for the four verdicts (much worse, about average, better, much better)
    internal sealed class Preset
    {
        public readonly string Key, Name; public readonly uint[] Rgb; public readonly int[] Bands;
        public Preset(string key, string name, int[] bands, params uint[] rgb) { Key = key; Name = name; Bands = bands; Rgb = rgb; }
    }

    private static readonly int[] RagBands = { 0, 3, 6, 7 };
    // read by tools/scale_uss.py: one preset a line
    // 0.10.3 (owner 21 Dec 22:19, on 0.10.0's Classic in the game: "the colours wash out"): its eight steps were nearly one
    // lightness and a little pale, so thin figures ran together where most attributes are (8 to 15), and its mint filled the
    // pizzas. Full gradient keeps eight, deeper and without the mint.
    // After 0.32 (owner 25 Dec 2026 15:50: "Can the difference between full gradient and clear be... clearer?"): Clear is Four colours, two steps
    // each, and three more sets (drawing screens/colour-themes/v2).
    internal static readonly Preset[] Presets =
    {
        new("clear", "Four colours", RagBands, 0xF04B54, 0xF04B54, 0xF4812F, 0xF4812F, 0xF5D13D, 0xF5D13D, 0x18B85C, 0x18B85C),
        new("gradient", "Full gradient", RagBands, 0xEC4650, 0xF0632F, 0xF58F2A, 0xF9B52B, 0xE8CF2E, 0x94C43A, 0x43B649, 0x14CC73),
        new("best", "Highlights", RagBands, 0xF0555D, 0xD98A84, 0x98A4A0, 0x98A4A0, 0x98A4A0, 0xB9DDBB, 0x5CCB7C, 0x14CC73),
        new("cb", "Colour-blind safe", RagBands, 0xD55B2D, 0xE37C3A, 0xE7A054, 0xE3BF73, 0xA9CDE6, 0x7ABBEA, 0x4FA3EE, 0x3C8CF0),
        new("one", "One colour", RagBands, 0x788A83, 0x82968F, 0x8AA59B, 0x97B9AD, 0xA2CDBE, 0xA9E0CC, 0xA5F0D6, 0x8CFFDF),
        new("medals", "Medals", RagBands, 0x7D8683, 0x7D8683, 0x929A97, 0xC58A5A, 0xC58A5A, 0xCBD5DC, 0xF2C230, 0xFFE27A),
        new("old", "Original Outlier", new[] { 1, 3, 5, 7 }, 0x7A85A3, 0x8478E0, 0x288CFF, 0x3CC4F5, 0x7AEECA, 0x4ED67E, 0xF2D878, 0xFFD60A),
    };

    // what a single step can be set to: two rows of twelve, strong and muted
    internal static readonly uint[] Swatches =
    {
        0xF0628A, 0xF04B54, 0xF0632F, 0xF4812F, 0xF9B52B, 0xE8CF2E, 0x8CC63A, 0x18B85C, 0x1CC9A5, 0x2FB9DA, 0x3F97F0, 0x9D7BEA,
        0xBC6A78, 0xBA645C, 0xC57E5E, 0xCC9967, 0xD1B46D, 0xC1C477, 0x9BBF76, 0x72B87C, 0x80C9AA, 0x6AB2BE, 0x5D8AB9, 0x8E7AB3,
    };

    // ---- the two scales --------------------------------------------------------------------------------------------
    // 0.10.3 (owner 21 Dec 22:28: the five colours for attributes, "option C for the data hub, and split the percentiles into
    // 8. This will be particularly useful for player comparisons"): attributes and percentiles are coloured, and changed in the
    // game, each on their own.
    // 0.10.7 (owner 21 Dec 22:59: "100th percentile should stand out from 90th percentile ... I want them pretty even: 0-14,
    // 15-29, 30-44, 45-59, 60-74, 75-89, 90-99, 100. With the same colours"): his limits; see Percentile for who is the 100th.

    // step -> the lowest value it colours; the scale's own look
    private static readonly int[] AttrFrom = { 1, 5, 8, 10, 12, 14, 16, 20 };
    private static readonly int[] PctFrom = { 0, 15, 30, 45, 60, 75, 90, 100 };
    private static readonly int[] PctFromOld = { 0, 10, 25, 40, 50, 60, 75, 90 };   // until 0.10.6, in a line saved then
    private const string AttrLook = "gradient", PctLook = "gradient";
    // After 0.53.0, a third for training's ratings (owner 29 Dec 2026 19:04: "Training ratings need more of a gradient. You'd usually praise someone with
    // 8.00+"; 19:12: "Make training rating colours adjustable"), in hundredths, three tenths apart: training has nothing to do with the league's averages.
    // After 0.55.0 (owner 1 Jan 2027: "Should be a clearer difference between 8.00 and 8.8+"): the last colour is kept for 8.80 and more, and the two at the top are far apart in every set.
    private static readonly int[] TrainFrom = { 0, 620, 650, 690, 730, 770, 800, 880 };
    private static readonly int[] TrainFromOld = { 0, 620, 650, 680, 710, 740, 770, 800 };   // until 0.55.0: a line saved then that was never changed is read as today's
    // training's own two colours at the top, by set: the sets' own are as good as alike there
    private static readonly Dictionary<string, (uint Good, uint Best)> TrainTop = new()
    {
        ["clear"] = (0x18A050, 0x3DFFA0), ["gradient"] = (0x35A04A, 0x3DFFA0), ["best"] = (0x4FA868, 0x3DFFA0), ["cb"] = (0x3C8CF0, 0x5CF4FF), ["one"] = (0x5FA890, 0xC8FFEF), ["medals"] = (0xD9A21E, 0xFFF0B0), ["old"] = (0xB98F1E, 0xFFE34D),
    };

    internal static readonly Ramp Attributes, Percentiles, Training;
    internal static readonly Ramp[] All;
    internal static int Version { get; private set; }
    internal static int LimitVersion { get; private set; }     // moves with a limit only

    internal sealed class Ramp
    {
        private readonly int _first;                 // this scale's first number in _stepOf
        private readonly int[] _was;                 // the limits a line in outlier.cfg may still name (null: never moved)
        private readonly int[] _key;                 // the skin's limits: the skin's classes and outlier.cfg name a step by them, wherever it begins now
        internal readonly int[] From;                // where each step begins now (Limit)
        internal readonly string[] Names;            // how the key names each step
        internal readonly Preset Default;
        internal Preset Base { get; private set; }
        private readonly int[] _own = { -1, -1, -1, -1, -1, -1, -1, -1 };   // step -> swatch, -1: the preset's
        private readonly uint[] _now = new uint[Steps];

        private readonly int _by, _top;              // how far one press moves a limit, and the highest the last step can begin at
        private readonly bool _apart;                // hundredths, and the last two steps have colours of their own (Of)

        internal Ramp(int first, int[] from, string[] names, string look, int[] was = null, int by = 1, int top = 0)
        {
            _first = first; _was = was; _key = (int[])from.Clone(); From = from; Names = names ?? new string[Steps]; _by = by; _top = top > 0 ? top : from[^1]; _apart = by > 1; Base = Default = Find(look);
            if (names == null) Name(); Apply();
        }

        internal int Own(int step) => _own[step];
        internal bool Edited => _own.Any(o => o >= 0);
        // A set of the player's own: the last one with a step in a swatch, kept while a ready-made one is in use
        internal string Mine { get; private set; } = "";
        internal void Keep() { if (Edited) Mine = Save(); }
        internal void Drop() { Array.Fill(_own, -1); Apply(); }      // each step the set's again
        internal void KeepAs(string line) { var own = new int[Steps]; Mine = Read(line, own, out var of) && own.Any(o => o >= 0) ? Line(of, own) : ""; }
        // (looked at while the page is drawn: nothing of the scale in use is touched)
        internal uint[] MineRgb() { if (Mine == "") return null; var own = new int[Steps]; Read(Mine, own, out var of); return own.Select((o, i) => o >= 0 ? Swatches[o] : Of(of, i)).ToArray(); }
        internal void Choose(string key) { Base = Find(key) ?? Default; Array.Fill(_own, -1); Apply(); }
        internal void Set(int step, int swatch)
        {
            if (step < 0 || step >= Steps) return;
            _own[step] = swatch >= 0 && swatch < Swatches.Length ? swatch : -1;
            Apply();
        }

        private void Apply()
        {
            for (int i = 0; i < Steps; i++) _now[i] = Issue(Plain(i), _first + i);
            Version++;
        }

        // step's colour as the skin has it, and as the plugin uses it (see Issue)
        internal uint Plain(int step) => _own[step] >= 0 ? Swatches[_own[step]] : Of(Base, step);
        // the two at the top of training's have colours of their own in every set
        internal uint Of(Preset p, int step) => _apart && step >= Steps - 2 && TrainTop.TryGetValue(p.Key, out var t) ? step == Steps - 1 ? t.Best : t.Good : p.Rgb[step];
        internal uint At(int step) => _now[Math.Clamp(step, 0, Steps - 1)];
        internal uint Verdict(int band) => At(Base.Bands[band]);

        internal int Step(int v)
        {
            int s = 0;
            while (s < Steps - 1 && v >= From[s + 1]) s++;
            return s;
        }
        // by the whole number it is shown as, so a figure and its colour always agree (as Mathf.RoundToInt)
        internal int Step(float v) => float.IsNaN(v) ? 0 : Step((int)MathF.Round(Math.Clamp(v, -1f, 1000f), MidpointRounding.ToEven));

        // ---- the limits (Preferences > Outlier: the attributes' can be moved) ----------------------------------------

        internal int Key(int step) => _key[step];
        // the step a number had by the skin's limits
        internal int KeyStep(int v) { int s = 0; while (s < Steps - 1 && v >= _key[s + 1]) s++; return s; }
        internal bool Moved => !From.AsSpan().SequenceEqual(_key);

        // How far step i's lowest value can go: every step keeps at least one value of its own, the last ends at the highest
        internal bool CanLimit(int step, int by) => step > 0 && step < Steps && by is 1 or -1
            && From[step] + by * _by > From[step - 1] && From[step] + by * _by < (step < Steps - 1 ? From[step + 1] : _top + 1);

        internal bool Limit(int step, int by) { if (!CanLimit(step, by)) return false; From[step] += by * _by; Named(); return true; }
        internal void Limits() { _key.CopyTo(From, 0); Named(); }

        private void Named() { Name(); LimitVersion++; Version++; }
        // where a step begins, as it is written on the screen
        internal string Start(int step) => _apart ? (From[step] / 100.0).ToString("0.00", CultureInfo.InvariantCulture) : From[step].ToString(CultureInfo.InvariantCulture);
        private void Name()
        {
            if (_apart) { for (int i = 0; i < Steps; i++) Names[i] = i == 0 ? "Under " + Start(1) : i == Steps - 1 ? Start(i) + " and higher" : Start(i) + "\u2013" + ((From[i + 1] - 1) / 100.0).ToString("0.00", CultureInfo.InvariantCulture); return; }
            for (int i = 0; i < Steps; i++) { int to = i < Steps - 1 ? From[i + 1] - 1 : _key[^1]; Names[i] = to > From[i] ? $"{From[i]}\u2013{to}" : $"{From[i]}"; }
        }

        // "5, 8, 10, 12, 14, 16, 20": where the second step and those after it begin; false (and the skin's) for anything else
        internal string SaveLimits() => string.Join(", ", From.Skip(1));
        internal bool LoadLimits(string text)
        {
            var n = (text ?? "").Split(',').Select(p => int.TryParse(p.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int v) ? v : -1).ToArray();
            bool ok = n.Length == Steps - 1; int last = _key[0];
            if (ok) foreach (int v in n) { ok &= v > last && v <= _top; last = v; }
            if (!ok) { if (Moved) Limits(); return string.IsNullOrWhiteSpace(text); }
            if (_apart && _was != null && n.AsSpan().SequenceEqual(_was.AsSpan(1))) { if (Moved) Limits(); return true; }
            if (n.AsSpan().SequenceEqual(From.AsSpan(1))) return true;
            n.CopyTo(From, 1); Named(); return true;
        }

        // ---- outlier.cfg ("clear" or "clear, 20=8, 1=2": swatches counted from 1) ----------------------------------

        internal string Save() => Line(Base, _own);
        private string Line(Preset of, int[] own) => of.Key + string.Concat(Enumerable.Range(0, Steps).Where(i => own[i] >= 0).Select(i => $", {_key[i]}={own[i] + 1}"));

        // Reads what Save wrote (or a hand-edited line): anything not understood is left at the preset's. False: something was.
        internal bool Load(string text) { bool ok = Read(text, _own, out var of); Base = of; Apply(); return ok; }
        private bool Read(string text, int[] own, out Preset of)
        {
            bool ok = true;
            var parts = (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
            Array.Fill(own, -1);
            of = Default;
            // one limit only the old scale had: the whole line was written by it
            bool old = _was != null && parts.Any(p => int.TryParse(p.Split('=')[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int f) && Array.IndexOf(_key, f) < 0 && Array.IndexOf(_was, f) >= 0);
            for (int k = 0; k < parts.Count; k++)
            {
                if (k == 0 && !parts[k].Contains('=')) { var b = Find(parts[k]); if (b != null) of = b; else ok = false; continue; }
                var kv = parts[k].Split('=');
                int step = kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int from) ? Array.IndexOf(old ? _was : _key, from) : -1;
                if (step >= 0 && int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sw) && sw >= 1 && sw <= Swatches.Length) own[step] = sw - 1;
                else ok = false;
            }
            return ok;
        }
    }

    private static Preset Find(string key) => Presets.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

    // ---- one step to a colour --------------------------------------------------------------------------------------
    // Each colour ever shown in this session belongs to one step of one scale only, so an element or a drawing coloured before
    // a change can be given that step's new colour (Live).
    private static readonly Dictionary<uint, int> _stepOf = new();

    // the plugin's fixed colours for things that are not judged (Finance's lines): never taken for a step's
    private static readonly uint[] Fixed = { 0x3CC4F5, 0x4ED67E, 0xFFD60A, 0x8478E0 };

    static Scale()
    {
        foreach (uint c in Fixed) _stepOf[c] = -1;
        Attributes = new Ramp(0, AttrFrom, new[] { "1\u20134", "5\u20137", "8\u20139", "10\u201311", "12\u201313", "14\u201315", "16\u201319", "20" }, AttrLook);
        Percentiles = new Ramp(Steps, PctFrom, new[] { "0\u201314", "15\u201329", "30\u201344", "45\u201359", "60\u201374", "75\u201389", "90\u201399", "100" }, PctLook, PctFromOld);
        Training = new Ramp(2 * Steps, TrainFrom, null, PctLook, TrainFromOld, by: 5, top: 1000);
        All = new[] { Attributes, Percentiles, Training };
    }

    // A ready-made set is for every scale (owner 25 Dec 2026 16:04, attributes blue and orange, ratings still red and green: "Shouldn't average
    // ratings also update?"). A single step's colour, and the limits, stay each scale's own.
    internal static void ChooseSet(string key) { foreach (var r in All) r.Choose(key); }
    // A line saved before that, with a set for the attributes alone: the ratings follow it
    internal static bool Join()
    {
        if (Percentiles.Base == Attributes.Base || Percentiles.Edited || Percentiles.Base != Percentiles.Default) return false;
        Percentiles.Choose(Attributes.Base.Key); return true;
    }

    // Good and bad where nothing is counted (pros and cons, a result, a lamp): Outlier's own green, red and amber (Olr) are steps of the
    // attributes' scale too, so that no set leaves them behind.
    internal static uint Judge(uint c) => c switch
    {
        Olr.Good => Attributes.At(6), Olr.GoodText => Attributes.At(6), Olr.Bad => Attributes.At(0), Olr.BadText => Attributes.At(0), Olr.Amber => Attributes.At(3), _ => c,
    };

    // The colour, moved by a hair's breadth (1 in 255 of one channel) while another step has it in this session.
    private static uint Issue(uint rgb, int step)
    {
        for (int k = 0; k < 400; k++)
        {
            uint c = Nudge(rgb, k);
            if (!_stepOf.TryGetValue(c, out int s)) { _stepOf[c] = step; return c; }
            if (s == step) return c;
        }
        return rgb;
    }

    private static uint Nudge(uint rgb, int k)
    {
        if (k == 0) return rgb;
        int d(int n) => n % 7 - 3;
        int b = Math.Clamp((int)(rgb & 255) + d(k), 0, 255), g = Math.Clamp((int)(rgb >> 8 & 255) + d(k / 7), 0, 255), r = Math.Clamp((int)(rgb >> 16 & 255) + d(k / 49), 0, 255);
        return (uint)(r << 16 | g << 8 | b);
    }

    // The attributes' step a colour was given for (-1: none)
    internal static int AttrOf(uint rgb) => _stepOf.TryGetValue(rgb, out int s) && s is >= 0 and < Steps ? s : -1;

    // A colour drawn earlier, as it is now.
    internal static uint Live(uint rgb) => !_stepOf.TryGetValue(rgb, out int s) || s < 0 ? rgb : All[s / Steps].At(s % Steps);

    // ---- which colour a figure has ---------------------------------------------------------------------------------

    internal static uint Attr(float v) => Attributes.At(Attributes.Step(v));
    // a percentile or a score out of 100; the same from 0 to 1
    internal static uint Band(int pct) => Percentiles.At(Percentiles.Step(pct));
    internal static uint Band(float t) => Percentiles.At(Percentiles.Step(t * 100f));
    // a verdict in words: worse, about average, better, much better; and the two between the first two and the next two
    internal static uint Low => Percentiles.Verdict(0);
    internal static uint Mid => Percentiles.Verdict(1);
    internal static uint Good => Percentiles.Verdict(2);
    internal static uint Top => Percentiles.Verdict(3);
    internal static uint SlightlyLow => Percentiles.At(2);
    internal static uint SlightlyGood => Percentiles.At(5);

    // ---- percentiles -----------------------------------------------------------------------------------------------
    // 0.10.7: the one way a percentile is worked out: how many of the OTHERS a figure beats, ties halved, so the best of a
    // group is the 100th and the worst the 0th whatever its size. Before, it was the share of the group below it, itself
    // counted half: the best of 27 strikers came out as the 98th and nobody could ever have the 100th's colour. 100 is kept
    // for the best alone: second of 400 is the 99th, not rounded up.
    // below, level: how many of the group's n figures are lower than this one, and equal to it (itself among them).
    // level 0: the figure is not one of the group's, and stands between the two it falls between.
    internal static int Percentile(int below, int level, int n, bool lowerIsBetter = false)
    {
        if (n <= 1) return 50;
        if (lowerIsBetter) below = n - below - level;
        double p = (level > 0 ? below + (level - 1) / 2.0 : below - 0.5) / (n - 1);
        return p >= 1 ? 100 : Math.Clamp((int)Math.Round(100 * p, MidpointRounding.ToEven), 0, 99);
    }

    // near: how far apart two figures may be and still be level
    internal static int Percentile(IEnumerable<float> all, float v, bool lowerIsBetter = false, float near = 0f)
    {
        int below = 0, level = 0, n = 0;
        foreach (float a in all) { n++; if (MathF.Abs(a - v) <= near) level++; else if (a < v) below++; }
        return Percentile(below, level, n, lowerIsBetter);
    }

    // FM's own grade of a stat, read from the colour FM gives its number. FM may take that colour from the skin's
    // variables, so the scales' colours are looked for first (-1: not one of them; the caller then goes by hue).
    internal static int GradeOf(byte r, byte g, byte b)
    {
        for (int i = 0; i < Steps; i++)
            if (Near(Attributes.Plain(i), r, g, b) || Near(Percentiles.Plain(i), r, g, b)) return i <= 1 ? 0 : i <= 4 ? 1 : 2;
        return -1;
    }
    private static bool Near(uint c, byte r, byte g, byte b) =>
        Math.Abs((int)(c >> 16 & 255) - r) <= 2 && Math.Abs((int)(c >> 8 & 255) - g) <= 2 && Math.Abs((int)(c & 255) - b) <= 2;

    // ---- the classes that make the skin follow ---------------------------------------------------------------------
    // The skin has every step of the attributes, and of the percentiles only the four verdicts (its rules colour words and
    // thumbs; figures with a percentile are all drawn by the plugin).

    internal static List<string> Classes()
    {
        var l = new List<string>();
        var a = Attributes; var p = Percentiles;
        if (a.Base != a.Default) l.Add("olr-scale-" + a.Base.Key);   // the default is the skin's own
        for (int i = 0; i < Steps; i++) if (a.Own(i) >= 0) l.Add("olr-a" + a.Key(i) + $"-c{a.Own(i):00}");
        if (p.Base != p.Default) l.Add("olr-data-" + p.Base.Key);
        for (int b = 0; b < 4; b++) { int o = p.Own(p.Base.Bands[b]); if (o >= 0) l.Add($"olr-b{b}-c{o:00}"); }
        return l;
    }
}
