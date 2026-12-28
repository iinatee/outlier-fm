using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Outlier;

// After 0.30 (owner 25 Dec 2026 13:48, with a picture of another skin's colour themes: "Something like this would be really
// nice"; 13:57, on the drawings screens/colour-themes/v1: "Build it, dark themes first"): the colours of panels, lines, words
// and buttons as a set that can be changed in the game. Attribute, percentile, form and club colours are not in it; the positions' follow in part (Position).
//
// A theme is two rows: Neutral (page, panels, lines, words) and Accent (picked rows, buttons, headings), each from dark to
// light. Outlier's own colours lie on the same two rows, so every one of them has a place in every theme: between the two
// anchors it stands between (On). The plugin asks Map for each colour it puts on screen; the skin's variables come from the
// same rows (Sheet, kept in styles/themes.uss by tests), one class a theme on the game's root element (Classes).
//
// No Unity types here (tests, tools).
internal static class Theme
{
    internal sealed class Set
    {
        public readonly string Key, Name; public readonly uint[] Neutral, Accent;
        public Set(string key, string name, uint[] neutral, uint[] accent) { Key = key; Name = name; Neutral = neutral; Accent = accent; }
    }

    internal static readonly Set Own = new("outlier", "Outlier",
        new uint[] { 0x0B1016, 0x161E28, 0x1D2632, 0x25303E, 0x2D3A4A, 0x3A4757, 0x4A5A6E, 0x8A95A5, 0xA9B3C0, 0xE3E8EE, 0xFFFFFF },
        new uint[] { 0x1B2C40, 0x26374B, 0x33475E, 0x3F6690, 0x6F89A8, 0x9DB9DA, 0xDCE8F6 });

    internal const string ClubKey = "club";
    // in the order they are shown; "Your club" stands for the set made from the managed club's colour (ForClub)
    internal static readonly Set[] All =
    {
        Own,
        new("graphite", "Graphite", new uint[] { 0x0D0D0E, 0x191A1B, 0x212224, 0x2A2B2E, 0x343639, 0x43464A, 0x565A5F, 0x94979C, 0xB2B5B9, 0xE9EAEC, 0xFFFFFF },
            new uint[] { 0x2A2C2F, 0x35383C, 0x474B51, 0x666C75, 0x8E949D, 0xC6CBD2, 0xF0F2F4 }),
        new("black", "Black", new uint[] { 0x000001, 0x0B0D10, 0x121519, 0x1A1E24, 0x242931, 0x2E343D, 0x424A56, 0x848C98, 0xA6ADB7, 0xECEFF3, 0xFFFFFF },
            new uint[] { 0x0C2138, 0x13304F, 0x1B4574, 0x2468B4, 0x4A8AD6, 0x86B8F2, 0xDCEBFC }),
        new("harbour", "Harbour", new uint[] { 0x080F1B, 0x101B2E, 0x16243B, 0x1E2F4A, 0x27395A, 0x33486C, 0x465D84, 0x8798B8, 0xA9B8D2, 0xE4EBF7, 0xFFFFFF },
            new uint[] { 0x17365C, 0x1E4474, 0x285A98, 0x2F74C8, 0x5B9AE4, 0x93C4FA, 0xDFEEFE }),
        new("pine", "Pine", new uint[] { 0x08120E, 0x11201A, 0x172A22, 0x1F362C, 0x284337, 0x345446, 0x466A59, 0x87A092, 0xA9BDB1, 0xE5EEE8, 0xFFFFFF },
            new uint[] { 0x19392B, 0x214A38, 0x2D634B, 0x3A8262, 0x66AA8A, 0x9FD6BA, 0xE0F4E9 }),
        new("bordeaux", "Bordeaux", new uint[] { 0x14090C, 0x231217, 0x2E181E, 0x3B2027, 0x492932, 0x5B3540, 0x724653, 0xAA8E95, 0xC6AFB5, 0xF2E7E9, 0xFFFFFF },
            new uint[] { 0x421C27, 0x562532, 0x723243, 0x964259, 0xBC6B80, 0xE6A5B4, 0xFAE5EA }),
        new("umber", "Umber", new uint[] { 0x120D09, 0x201913, 0x2A211A, 0x372C22, 0x45382C, 0x57483A, 0x6E5C4B, 0xA5978A, 0xC1B6AB, 0xF1EBE4, 0xFFFFFF },
            new uint[] { 0x3E2A18, 0x52371F, 0x6E4A29, 0x935F30, 0xBC8650, 0xE8B884, 0xFAEBDB }),
        new("dusk", "Dusk", new uint[] { 0x0E0B18, 0x1A1629, 0x231E36, 0x2E2846, 0x3A3357, 0x4A426C, 0x5F5686, 0x9790AF, 0xB6B0C8, 0xEBE8F3, 0xFFFFFF },
            new uint[] { 0x2B2250, 0x392D69, 0x4C3D8A, 0x6350B4, 0x8D7CD6, 0xBDB0F4, 0xEBE6FD }),
        new(ClubKey, "Your club", null, null),
    };

    // ---- a club's own ------------------------------------------------------------------------------------------------
    // A style sheet cannot be given a colour while the game runs, so the club's is taken to the nearest of 24 hues, each with a
    // class of its own. How light each colour of the set is stands fixed, so every club's words are as readable as Graphite's.
    // Its light accent is a pale one: beside it, the club's own full colour still marks the club (its row, its bars, its key).
    // A club in black, white or grey has Graphite.

    internal const int Hues = 24;
    private const string ClubHue = "club-";
    private const double Half = 180.0 / Hues;         // 7.5, 22.5 ...: Roda's yellow and Groningen's green lie near the middle of theirs
    private static readonly double[] NeutralS = { .34, .32, .32, .31, .30, .28, .27, .15, .16, .24, 0 }, AccentS = { .58, .60, .62, .64, .50, .36, .50 };
    private static readonly Set[] _hues = new Set[Hues];

    // -1: no colour to speak of
    internal static int HueOf(uint rgb)
    {
        double r = (rgb >> 16 & 255) / 255.0, g = (rgb >> 8 & 255) / 255.0, b = (rgb & 255) / 255.0;
        double hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), c = hi - lo;
        if (hi < 0.12 || c < 0.10 || c / hi < 0.2) return -1;
        double h = hi == r ? (g - b) / c : hi == g ? 2 + (b - r) / c : 4 + (r - g) / c;
        return (int)Math.Floor((h * 60 + 360) % 360 / (360.0 / Hues)) % Hues;
    }

    internal static Set OfHue(int hue)
    {
        if (hue < 0 || hue >= Hues) return All[1];
        if (_hues[hue] != null) return _hues[hue];
        double h = hue * 360.0 / Hues + Half;
        uint[] Row(uint[] like, double[] s) => like.Select((c, i) => s[i] == 0 ? c : Shade(h, s[i], Light(c))).ToArray();
        return _hues[hue] = new Set(ClubHue + hue.ToString("00", CultureInfo.InvariantCulture), "Your club", Row(All[1].Neutral, NeutralS), Row(All[1].Accent, AccentS));
    }

    // the first of the club's colours that is one; a club without has Graphite
    internal static Set ForClub(params uint?[] colours)
    {
        foreach (var c in colours) if (c is { } rgb && HueOf(rgb) is >= 0 and var h) return OfHue(h);
        return OfHue(-1);
    }

    // relative luminance, as contrast is measured
    internal static double Light(uint c)
    {
        double L(uint v) { double x = v / 255.0; return x <= 0.04045 ? x / 12.92 : Math.Pow((x + 0.055) / 1.055, 2.4); }
        return 0.2126 * L(c >> 16 & 255) + 0.7152 * L(c >> 8 & 255) + 0.0722 * L(c & 255);
    }

    // the colour of this hue and saturation that is as light as asked
    private static uint Shade(double h, double s, double light)
    {
        double lo = 0, hi = 1;
        for (int i = 0; i < 24; i++) { double m = (lo + hi) / 2; if (Light(Hsl(h, s, m)) < light) lo = m; else hi = m; }
        return Hsl(h, s, (lo + hi) / 2);
    }

    private static uint Hsl(double h, double s, double l)
    {
        double a = s * Math.Min(l, 1 - l);
        uint F(double n) { double k = (n + h / 30) % 12; return (uint)Math.Round(255 * (l - a * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1)))); }
        return F(0) << 16 | F(8) << 8 | F(4);
    }

    // ---- a colour of Outlier's in a theme ----------------------------------------------------------------------------

    private static double Grey(uint c) => 0.2126 * (c >> 16 & 255) + 0.7152 * (c >> 8 & 255) + 0.0722 * (c & 255);
    private static double Chroma(uint c) { uint r = c >> 16 & 255, g = c >> 8 & 255, b = c & 255; return Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)); }

    // Accent: more colour in it than a neutral of the same lightness has
    internal static bool IsAccent(uint c) => Chroma(c) > Along(Own.Neutral, Grey(c), Chroma) + 8;

    private static double Along(uint[] row, double grey, Func<uint, double> of)
    {
        int i = 1;
        while (i < row.Length - 1 && Grey(row[i]) < grey) i++;
        double a = Grey(row[i - 1]), b = Grey(row[i]), t = Math.Clamp((grey - a) / (b - a), 0, 1);
        return of(row[i - 1]) * (1 - t) + of(row[i]) * t;
    }

    internal static uint On(Set to, uint c)
    {
        if (to == Own || to.Neutral == null) return c;
        bool accent = IsAccent(c);
        uint[] from = accent ? Own.Accent : Own.Neutral, row = accent ? to.Accent : to.Neutral;
        if (row == from) return c;                    // Outlier's own row, beside another theme's highlight colour
        double g = Grey(c);
        int i = 1;
        while (i < from.Length - 1 && Grey(from[i]) < g) i++;
        double a = Grey(from[i - 1]), t = Math.Clamp((g - a) / (Grey(from[i]) - a), 0, 1);
        uint Mix(int shift) => (uint)Math.Round((row[i - 1] >> shift & 255) * (1 - t) + (row[i] >> shift & 255) * t) << shift;
        return Mix(16) | Mix(8) | Mix(0);
    }

    // ---- the positions' colours ----------------------------------------------------------------------------------------
    // The owner 25 Dec 2026, on 0.34.0: "Can the role colours update to match the theme?" Five families (keeper, defence, midfield, attacking
    // midfield, strikers), as light as they were in every theme, so white words on them stay as readable; their hues come nearer to the theme's
    // own, all by the same share, so they keep their order and stay apart (tests). A theme without a hue takes some of their colour instead.
    private const double HueKept = 0.72, PaleKept = 0.72;
    internal static readonly uint[] Positions = { Olr.Keeper, Olr.Defence, Olr.Midfield, Olr.Attacking, Olr.Forward };

    internal static uint Position(Set to, uint c)
    {
        if (to == Own || to.Neutral == null) return c;
        var (l, a, b) = Lab(c); var (_, x, y) = Lab(to.Accent[3]); double chroma = Math.Sqrt(a * a + b * b), hue = Math.Atan2(b, a);
        if (Math.Sqrt(x * x + y * y) < 0.03) chroma *= PaleKept;
        else { double at = Math.Atan2(y, x); hue = at + Math.IEEERemainder(hue - at, 2 * Math.PI) * HueKept; }
        for (; chroma > 0; chroma -= 0.002)           // less of it where the screen has no such colour
            if (FromLab(l, chroma * Math.Cos(hue), chroma * Math.Sin(hue)) is { } o) return o;
        return c;
    }

    // Oklab: how light, and how much green to red and blue to yellow, in even steps to the eye
    internal static (double L, double A, double B) Lab(uint c)
    {
        double F(int shift) { double v = (c >> shift & 255) / 255.0; return v <= 0.04045 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4); }
        double r = F(16), g = F(8), b = F(0), l = Math.Cbrt(.4122214708 * r + .5363325363 * g + .0514459929 * b), m = Math.Cbrt(.2119034982 * r + .6806995451 * g + .1073969566 * b), s = Math.Cbrt(.0883024619 * r + .2817188376 * g + .6299787005 * b);
        return (.2104542553 * l + .7936177850 * m - .0040720468 * s, 1.9779984951 * l - 2.4285922050 * m + .4505937099 * s, .0259040371 * l + .7827717662 * m - .8086757660 * s);
    }
    private static uint? FromLab(double L, double a, double b)
    {
        double l = Math.Pow(L + .3963377774 * a + .2158037573 * b, 3), m = Math.Pow(L - .1055613458 * a - .0638541728 * b, 3), s = Math.Pow(L - .0894841775 * a - 1.2914855480 * b, 3); bool no = false;
        uint F(double v) { if (v < -1e-4 || v > 1.0001) no = true; v = Math.Clamp(v, 0, 1); return (uint)Math.Round(255 * (v <= .0031308 ? 12.92 * v : 1.055 * Math.Pow(v, 1 / 2.4) - .055)); }
        uint o = F(4.0767416621 * l - 3.3077115913 * m + .2309699292 * s) << 16 | F(-1.2684380046 * l + 2.6097574011 * m - .3413193965 * s) << 8 | F(-.0041960863 * l - .7034186147 * m + 1.7076147010 * s);
        return no ? null : o;
    }

    // ---- the theme in use --------------------------------------------------------------------------------------------

    internal static string Choice { get; private set; } = Own.Key;
    internal static Set Now { get; private set; } = Own;
    internal static int Version { get; private set; } = 1;
    private static Set _club = All[1];
    internal static Set ClubSet => _club;                 // "Your club" as it would be now

    // A colour to be shown as it is, whatever the theme (the pictures of the themes): next to it, where it is one of Outlier's
    internal static uint Raw(uint c) { while (_set.Contains(c) || Scale.Judge(c) != c) c = (c & 255) < 128 ? c + 1 : c - 1; return c; }

    // False: no such theme, Outlier's own stays.
    internal static bool Choose(string key)
    {
        var set = All.FirstOrDefault(s => string.Equals(s.Key, key?.Trim(), StringComparison.OrdinalIgnoreCase));
        Choice = (set ?? Own).Key;
        Use();
        return set != null;
    }

    // the managed club's colours, as FM gives them
    internal static void Club(params uint?[] colours) { _club = ForClub(colours); Use(); }

    private static void Use()
    {
        var based = Choice == ClubKey ? _club : All.First(s => s.Key == Choice);
        if (based == _based && Accent == _accent && Pitch == _pitch) return;
        _based = based; _accent = Accent; _pitch = Pitch;
        Now = Accent == null || Accent.Accent == based.Accent ? based : new Set(based.Key, based.Name, based.Neutral, Accent.Accent);
        _made.Clear(); Version++;
    }
    internal static Set Based => _based;
    private static Set _based = Own, _accent;                    // the theme without a highlight colour of its own
    private static string _pitch = "green";

    // ---- a highlight colour of its own (headings, buttons, picked rows), on any theme --------------------------------------
    internal static readonly Set[] Accents =
    {
        new("slate", "Slate", null, Own.Accent), new("blue", "Blue", null, All[2].Accent), new("teal", "Teal", null, OfHue(12).Accent), new("green", "Green", null, All[4].Accent),
        new("amber", "Amber", null, All[6].Accent), new("rose", "Rose", null, All[5].Accent), new("violet", "Violet", null, All[7].Accent), new("grey", "Grey", null, All[1].Accent),
    };
    internal static Set Accent { get; private set; }             // null: the theme's
    internal static bool Highlight(string key) { Accent = AccentOf(key); Use(); return Accent != null; }
    // After 0.36 (owner 26 Dec 2026: "Highlights are missing a 'custom' option"): any of the clubs' 24 hues, "hue-00" to "hue-23". A style sheet can't be
    // given a colour while the game runs, so there is a class for each (accents.uss); "Your club" takes its own from the same ones.
    private const string HueKey = "hue-";
    private static readonly Set[] _own = new Set[Hues];
    internal static Set Custom(int hue) => _own[hue] ??= new Set(HueKey + hue.ToString("00", CultureInfo.InvariantCulture), "Custom", null, OfHue(hue).Accent);
    internal static int CustomOf(Set accent) => accent != null && accent.Key.StartsWith(HueKey, StringComparison.Ordinal) ? Array.IndexOf(_own, accent) : -1;
    internal static Set AccentOf(string key)
    {
        key = key?.Trim().ToLowerInvariant() ?? "";
        if (key.StartsWith(HueKey, StringComparison.Ordinal)) return int.TryParse(key.AsSpan(HueKey.Length), NumberStyles.None, CultureInfo.InvariantCulture, out int n) && n < Hues ? Custom(n) : null;
        return Accents.FirstOrDefault(a => a.Key == key);
    }

    // ---- the pitch -----------------------------------------------------------------------------------------------------------
    internal static readonly (string Key, string Name)[] Pitches = { ("green", "Green"), ("theme", "Theme"), ("grass", "Grass") };
    internal const uint Lawn = 0x3F7A36, LawnMown = 0x397131;
    internal static string Pitch { get; private set; } = "green";
    internal static bool Ground(string key) { bool ok = Pitches.Any(p => p.Key == key); Pitch = ok ? key : "green"; Use(); return ok; }
    internal static uint PitchOf(string key, bool mown = false) => key switch { "grass" => mown ? LawnMown : Lawn, "theme" => Now.Neutral[mown ? 2 : 1], _ => mown ? Olr.PitchMown : Olr.Pitch };

    // Only Outlier's own set is changed: any other colour (a club's, a judgement's) comes back as it is. The set is Olr's
    // fields, handed over once (Learn).
    private static readonly HashSet<uint> _set = new();
    internal static void Learn(IEnumerable<uint> colours) { foreach (uint c in colours) { _set.Add(c); _from[c] = c; } }
    // What counts as Outlier's: the two rows, and every ground, line, word and button of Olr. Its judgements (good, bad, amber, gold) are
    // the same in every theme, and so are a red card, an injury and FM's places in a table (CompSitePlan.ZoneInk: relegation is a card's red).
    private static readonly string[] Kept = { "Good", "GoodText", "Bad", "BadText", "Amber", "Gold", "Card", "Still" };
    internal static void LearnOwn()
    {
        Learn(Own.Neutral); Learn(Own.Accent);
        foreach (var f in typeof(Olr).GetFields(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic))
            if (f.IsLiteral && f.FieldType == typeof(uint) && Array.IndexOf(Kept, f.Name) < 0) Learn(new[] { (uint)f.GetRawConstantValue() });
    }
    internal static bool Knows(uint c) => _set.Contains(c);

    private static readonly Dictionary<uint, uint> _made = new();     // Outlier's -> as shown now
    private static readonly Dictionary<uint, uint> _from = new();     // as shown in any theme of this session -> Outlier's

    internal static uint Map(uint c) => Map(c, 0);
    private static uint Map(uint c, int deep)
    {
        if (!_set.Contains(c)) return Scale.Judge(Again(c, deep));
        bool turf = c is Olr.Pitch or Olr.PitchMown;
        bool man = Array.IndexOf(Positions, c) >= 0;                 // (a highlight colour changes none of these)
        if (turf ? Pitch == "green" : man ? _based == Own : Now == Own) return c;
        if (_made.TryGetValue(c, out uint m)) return m;
        m = turf ? PitchOf(Pitch, c == Olr.PitchMown) : man ? Position(_based, c) : On(Now, c);
        // Two colours of Outlier's can meet in one: moved by a hair, so that each can be told again when the theme changes
        for (int k = 0; k < 200; k++)
        {
            uint n = Nudge(m, k);
            if (_from.TryGetValue(n, out uint was) && was != c) continue;
            _from[n] = c; return _made[c] = n;
        }
        return _made[c] = m;
    }

    // A colour put on screen earlier, in whatever theme, as it is now.
    internal static uint Live(uint shown) => _from.TryGetValue(shown, out uint c) ? Map(c) : Again(shown, 0);

    // Two colours mixed, t of the second. What is made of one of Outlier's is a colour no theme has: it is written down what of, and mixed
    // again when it is asked for in another theme. (Plans are made off the main thread too.)
    private static readonly Dictionary<uint, (uint A, uint B, double T, int Version)> _mixed = new();
    private const int MostMixed = 4096;
    private static int Stamp => Version * 8192 + Scale.Version;       // a judgement's colour is mixed anew with another set too
    internal static uint Mix(uint a, uint b, double t) => Mix(a, b, t, 0);
    private static uint Mix(uint a, uint b, double t, int deep)
    {
        uint x = Map(a, deep), y = Map(b, deep), c = Blend(x, y, t);
        if (c == x || c == y || c == a || c == b || _set.Contains(c)) return c;
        lock (_mixed)
            if (_set.Contains(a) || _set.Contains(b) || Scale.Judge(a) != a || Scale.Judge(b) != b || _mixed.ContainsKey(a) || _mixed.ContainsKey(b))
            {
                if (_mixed.Count >= MostMixed) _mixed.Clear();
                _mixed[c] = (a, b, t, Stamp);
            }
        return c;
    }
    internal static uint Blend(uint a, uint b, double t)
    {
        uint C(int sh) => (uint)Math.Clamp((int)Math.Round(((a >> sh) & 255) * (1 - t) + ((b >> sh) & 255) * t), 0, 255) << sh;
        return C(16) | C(8) | C(0);
    }
    private static uint Again(uint c, int deep)
    {
        if (deep > 4 || _mixed.Count == 0) return c;
        (uint A, uint B, double T, int Version) m;
        lock (_mixed) if (!_mixed.TryGetValue(c, out m) || m.Version == Stamp) return c;
        return Mix(m.A, m.B, m.T, deep + 1);
    }

    private static uint Nudge(uint rgb, int k)
    {
        if (k == 0) return rgb;
        int B(int shift, int d) => Math.Clamp((int)(rgb >> shift & 255) + d % 7 - 3, 0, 255);
        return (uint)(B(16, k / 49 + 3) << 16 | B(8, k / 7 + 3) << 8 | B(0, k + 3));
    }

    // The page behind the panels with a little of a club's colour in it
    internal static uint Tinted(uint club)
    {
        uint deep = Now.Neutral[0];
        // as much of it as leaves the page darker than the panels on it: a white or yellow club gives less than a red or blue one
        for (double share = 0.24; ; share -= 0.01)
        {
            uint P(int shift) => Math.Min(255, (uint)Math.Round((deep >> shift & 255) + (club >> shift & 255) * share)) << shift;
            uint c = P(16) | P(8) | P(0);
            if (share <= 0.03 || Light(c) <= Light(Now.Neutral[2]) * 0.95) return c;
        }
    }
    // the light over a tinted page: the theme's own would lay grey over the tint
    internal static uint Lit(uint club) => Blend(Tinted(club), On(Now, 0x1B2430), 0.25);
    // and the light over it (Club fade): the theme's own with much of the club's in it, never so light that words on the page
    // can't be read (more of it since 0.37; the owner 26 Dec 2026, on 0.36: "More fade, less pixels")
    internal static uint Faded(uint club)
    {
        uint glow = On(Now, 0x1B2430); double share = 0.75;
        while (share > 0.1 && Light(Blend(glow, club, share)) > 0.085) share -= 0.05;
        return Blend(glow, club, share);
    }

    // ---- the skin's side ---------------------------------------------------------------------------------------------

    internal static string Class => _based == Own ? null : "olr-theme-" + _based.Key;
    internal static string AccentClass => Accent != null ? "olr-accent-" + Accent.Key : _based.Key.StartsWith(ClubHue, StringComparison.Ordinal) ? "olr-accent-" + HueKey + _based.Key[ClubHue.Length..] : null;
    internal static string PitchClass => Pitch == "green" ? null : "olr-pitch-" + Pitch;

    internal static IEnumerable<Set> Sheets => All.Where(s => s != Own && s.Neutral != null).Concat(Enumerable.Range(0, Hues).Select(OfHue));

    // styles/themes.uss from theme.uss: every variable there with a colour of Outlier's written out, once for each theme.
    // Kept, as they are no colours of the interface: the pop colour, and what follows another variable.
    // accents: styles/accents.uss, only the variables a highlight colour changes, once for each of Accents and each hue; a club's theme has them from
    // there, and not a second time.
    internal static string Sheet(string themeUss, bool accents = false)
    {
        var vars = new List<(string Name, uint Rgb, string A)>();
        foreach (string raw in themeUss.Split('\n'))
        {
            string l = raw.Trim();
            if (!l.StartsWith("--olr-", StringComparison.Ordinal)) continue;
            int colon = l.IndexOf(':'), end = l.IndexOf(';');
            if (colon < 0 || end < colon) continue;
            string name = l[..colon].Trim(), v = l[(colon + 1)..end].Trim();
            if (name is "--olr-pop" or "--olr-pitch") continue;
            if (v.Length == 7 && v[0] == '#') vars.Add((name, uint.Parse(v.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture), null));
            else if (v.StartsWith("rgba(", StringComparison.Ordinal))
            {
                var p = v[5..^1].Split(',').Select(x => x.Trim()).ToArray();
                uint P(int i) => uint.Parse(p[i], CultureInfo.InvariantCulture);
                vars.Add((name, P(0) << 16 | P(1) << 8 | P(2), p[3]));
            }
        }
        var b = new StringBuilder("/* Written from Theme.cs and theme.uss by the plugin's tests (OLR_WRITE=1 dotnet test --filter ThemeTests): change the\n   colours there, not here. One class a theme, on the game's root element only. */\n");
        var all = accents ? Accents.Concat(Enumerable.Range(0, Hues).Select(Custom)).Select(s => new Set("accent-" + s.Key, s.Name, Own.Neutral, s.Accent)) : Sheets.Select(s => new Set("theme-" + s.Key, s.Name, s.Neutral, s.Accent));
        foreach (var s in all)
        {
            b.Append(".olr-").Append(s.Key).Append(" {");
            foreach (var (name, rgb, a) in vars)
            {
                bool man = name.StartsWith("--olr-pos-", StringComparison.Ordinal); if (accents ? man || !IsAccent(rgb) : !man && IsAccent(rgb) && s.Key.StartsWith("theme-" + ClubHue, StringComparison.Ordinal)) continue;
                uint c = man ? Position(s, rgb) : On(s, rgb);
                b.Append(name).Append(':');
                if (a == null) b.Append('#').Append(c.ToString("X6", CultureInfo.InvariantCulture));
                else b.Append("rgba(").Append(c >> 16 & 255).Append(',').Append(c >> 8 & 255).Append(',').Append(c & 255).Append(',').Append(a).Append(')');
                b.Append(';');
            }
            b.Append("}\n");
        }
        return b.ToString();
    }
}
