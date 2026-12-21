using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// 0.10.0 (Nathan 21 Dec 21:48: "Can attribute and statistic colours be reworked throughout the game such that they follow a
// fairly standard RAG gradient ... I also want the ability to customise these in game"): the one place every judgement
// colour comes from. Eight steps, red to green, used for attributes (1-20), percentiles, ratings and verdicts alike.
//
// The skin holds the same colours as USS variables (styles/scale.uss and scale-swatches.uss, both written from this file by
// tools/scale_uss.py; tests/test_scale.py checks they match). ScaleUi puts classes on FM's panels that pick a preset or one
// step's swatch, so FM's own numbers and Outlier's change together.
//
// No Unity types here (tests, tools/insight-preview).
internal static class Scale
{
    internal const int Steps = 8;
    // step -> the lowest attribute value it colours, and how the key names it
    internal static readonly int[] From = { 1, 5, 8, 10, 12, 14, 16, 20 };
    internal static readonly string[] Names = { "1\u20134", "5\u20137", "8\u20139", "10\u201311", "12\u201313", "14\u201315", "16\u201319", "20" };

    // Bands: the steps of the four percentile bands (under 35, 35-64, 65-89, 90+)
    internal sealed class Preset
    {
        public readonly string Key, Name; public readonly uint[] Rgb; public readonly int[] Bands;
        public Preset(string key, string name, int[] bands, params uint[] rgb) { Key = key; Name = name; Bands = bands; Rgb = rgb; }
    }

    private static readonly int[] RagBands = { 0, 3, 6, 7 };
    // read by tools/scale_uss.py: one preset a line
    internal static readonly Preset[] Presets =
    {
        new("classic", "Classic", RagBands, 0xEE5958, 0xF5774F, 0xFA9749, 0xFABB41, 0xE2D552, 0xB8D85C, 0x77D163, 0x66F0A6),
        new("soft", "Soft", RagBands, 0xDB7775, 0xE38F74, 0xE8A776, 0xEBC57D, 0xDED88A, 0xBBD78A, 0x8BCE90, 0x87EEB0),
        new("vivid", "Vivid", RagBands, 0xFB3D42, 0xFD7234, 0xFF9D36, 0xFFC41A, 0xE7E232, 0xADE434, 0x5CDA51, 0x3FFF8E),
        new("cb", "Colour-blind safe", RagBands, 0xD55B2D, 0xE37C3A, 0xE7A054, 0xE6C686, 0xC3D7E6, 0x89C6EE, 0x55A8ED, 0x3C8CF0),
        new("old", "Original Outlier", new[] { 1, 3, 5, 7 }, 0x7A85A3, 0x8478E0, 0x288CFF, 0x3CC4F5, 0x7AEECA, 0x4ED67E, 0xF2D878, 0xFFD60A),
    };

    // what a single step can be set to: two rows of twelve, strong and muted
    internal static readonly uint[] Swatches =
    {
        0xF46A86, 0xF3625B, 0xFB864D, 0xFDA84D, 0xFBCA43, 0xDEE053, 0xA5E060, 0x5CDC78, 0x68EEBA, 0x47D2E8, 0x53A3F2, 0xAC89E8,
        0xBC6A78, 0xBA645C, 0xC57E5E, 0xCC9967, 0xD1B46D, 0xC1C477, 0x9BBF76, 0x72B87C, 0x80C9AA, 0x6AB2BE, 0x5D8AB9, 0x8E7AB3,
    };

    // ---- what is chosen --------------------------------------------------------------------------------------------

    internal static Preset Base { get; private set; } = Presets[0];
    private static readonly int[] _own = { -1, -1, -1, -1, -1, -1, -1, -1 };   // step -> swatch, -1: the preset's
    internal static int Own(int step) => _own[step];
    internal static bool Edited => _own.Any(o => o >= 0);
    internal static int Version { get; private set; }

    // The colours on show, as the plugin uses them. Each one ever shown in this session belongs to one step only (see
    // Issue), so an element or a drawing coloured before a change can be given that step's new colour (Live).
    private static readonly uint[] _now = new uint[Steps];
    private static readonly Dictionary<uint, int> _stepOf = new();

    // the plugin's fixed colours for things that are not judged (Finance's lines): never taken for a step's
    private static readonly uint[] Fixed = { 0x3CC4F5, 0x4ED67E, 0xFFD60A, 0x8478E0 };

    static Scale() { foreach (uint c in Fixed) _stepOf[c] = -1; Apply(); }

    internal static void Choose(string key) { Base = Find(key) ?? Presets[0]; Array.Fill(_own, -1); Apply(); }
    internal static void Set(int step, int swatch)
    {
        if (step < 0 || step >= Steps) return;
        _own[step] = swatch >= 0 && swatch < Swatches.Length ? swatch : -1;
        Apply();
    }

    private static Preset Find(string key) => Presets.FirstOrDefault(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase));

    private static void Apply()
    {
        for (int i = 0; i < Steps; i++) _now[i] = Issue(Plain(i), i);
        Version++;
    }

    // step's colour as the skin has it
    internal static uint Plain(int step) => _own[step] >= 0 ? Swatches[_own[step]] : Base.Rgb[step];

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

    // The step a colour the plugin used stands for (now or before a change), -1: not one of the scale's.
    internal static int StepShown(uint rgb) => _stepOf.TryGetValue(rgb & 0xFFFFFF, out int s) ? s : -1;

    // A colour drawn earlier, as it is now.
    internal static uint Live(uint rgb) => _stepOf.TryGetValue(rgb, out int s) && s >= 0 ? _now[s] : rgb;

    // ---- which step a figure has -----------------------------------------------------------------------------------

    internal static uint At(int step) => _now[Math.Clamp(step, 0, Steps - 1)];
    internal static int AttrStep(float v)
    {
        int r = (int)MathF.Round(v, MidpointRounding.ToEven), s = 0;   // as Mathf.RoundToInt
        while (s < Steps - 1 && r >= From[s + 1]) s++;
        return s;
    }
    internal static uint Attr(float v) => At(AttrStep(v));

    // percentile bands: under 35, 35-64, 65-89, 90 and over (unchanged thresholds)
    internal static readonly string[] BandNames = { "Under 35", "35\u201364", "65\u201389", "90+" };
    internal static int BandStep(int band) => Base.Bands[band];
    internal static int BandOf(int pct) => pct >= 90 ? 3 : pct >= 65 ? 2 : pct >= 35 ? 1 : 0;
    internal static int BandOf(float t) => t >= 0.9f ? 3 : t >= 0.65f ? 2 : t >= 0.35f ? 1 : 0;
    internal static uint Band(int pct) => At(BandStep(BandOf(pct)));
    internal static uint Band(float t) => At(BandStep(BandOf(t)));
    internal static uint Low => At(Base.Bands[0]);
    internal static uint Mid => At(Base.Bands[1]);
    internal static uint Good => At(Base.Bands[2]);
    internal static uint Top => At(Base.Bands[3]);

    // A match rating out of 10. 0: no colour (below 7.0 it stays text, as before).
    internal static uint Rating(float r) => r >= 7.5f ? Good : r >= 7.0f ? Mid : 0;

    // FM's own grade of a stat, read from the colour FM gives its number. FM may take that colour from the skin's
    // variables, so the scale's colours are looked for first (-1: not one of them; the caller then goes by hue).
    internal static int GradeOf(byte r, byte g, byte b)
    {
        for (int i = 0; i < Steps; i++)
        {
            uint c = Plain(i);
            if (Math.Abs((int)(c >> 16 & 255) - r) <= 2 && Math.Abs((int)(c >> 8 & 255) - g) <= 2 && Math.Abs((int)(c & 255) - b) <= 2)
                return i <= 1 ? 0 : i <= 4 ? 1 : 2;
        }
        return -1;
    }

    // ---- the classes that make the skin follow ---------------------------------------------------------------------

    internal static string PresetClass(string key) => "olr-scale-" + key;
    internal static string StepClass(int step, int swatch) => $"olr-a{From[step]}-c{swatch:00}";
    internal static List<string> Classes()
    {
        var l = new List<string>();
        if (Base != Presets[0]) l.Add(PresetClass(Base.Key));   // the first preset is the skin's own
        for (int i = 0; i < Steps; i++) if (_own[i] >= 0) l.Add(StepClass(i, _own[i]));
        return l;
    }

    // ---- outlier.cfg ("classic" or "classic, 20=8, 1=2": swatches counted from 1) ----------------------------------

    internal static string Save() => Base.Key + string.Concat(Enumerable.Range(0, Steps).Where(i => _own[i] >= 0).Select(i => $", {From[i]}={_own[i] + 1}"));

    // Reads what Save wrote (or a hand-edited line): anything not understood is left at the preset's. False: something was.
    internal static bool Load(string text)
    {
        bool ok = true;
        var parts = (text ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim()).Where(p => p.Length > 0).ToList();
        Array.Fill(_own, -1);
        Base = Presets[0];
        for (int k = 0; k < parts.Count; k++)
        {
            if (k == 0 && !parts[k].Contains('=')) { var b = Find(parts[k]); if (b != null) Base = b; else ok = false; continue; }
            var kv = parts[k].Split('=');
            int step = kv.Length == 2 && int.TryParse(kv[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int from) ? Array.IndexOf(From, from) : -1;
            if (step >= 0 && int.TryParse(kv[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int sw) && sw >= 1 && sw <= Swatches.Length) _own[step] = sw - 1;
            else ok = false;
        }
        Apply();
        return ok;
    }
}
