using System;
using System.Collections.Generic;
using static Outlier.Sheet;

namespace Outlier;

// How sharp a man is, wherever one chooses who comes on (owner 29 Dec 2026 12:15: "Can you make a slight adjustment to make a player's sharpness more apparent when mid-match
// making subs."): the sign the skin has for it on every other page (tools/signs.py), in the same colours, with the figure beside it where there is room
internal static partial class MatchGrid
{
    // as FM gives it, 0 to 100; should a page of its give it in hundredths of that, as it keeps it, brought back
    internal static double SharpOf(double v) => v is > 100 and <= 10000 ? v / 100 : v is > 0 and <= 100 ? v : double.NaN;
    // FM's own seven steps (its SharpnessDataCollection), from extremely lacking to the sharpest; 0: not known
    internal static int SharpStep(double v) => !(v > 0) ? 0 : v <= 14 ? 1 : v <= 29 ? 2 : v <= 44 ? 3 : v <= 60 ? 4 : v <= 72 ? 5 : v <= 84 ? 6 : 7;
    private static readonly int[] SharpAt = { 0, 1, 5, 8, 10, 12, 16, 20 };                       // as tools/scale_uss.py has them
    private static readonly string[] SharpWord = { "", "extremely lacking", "very lacking", "lacking", "losing", "gaining", "good", "fully sharp" };
    internal static uint SharpInk(double v) => Scale.Attr(SharpAt[SharpStep(v)]);
    internal static string SharpSaid(double v) => $"{Math.Min(100, v):0}%";
    internal static (string, string) SharpTold(NowMan m) => ("Match sharpness", $"{SharpSaid(m.Sharp)}, {SharpWord[SharpStep(m.Sharp)]}");
    // a square with a tick, or with arrows for gaining and losing it
    internal static Bx SharpSign(double v, float d)
    {
        int step = SharpStep(v); var b = new Bx { W = d, H = d, Fill = SharpInk(v), Round = R(d * 0.22f), Sig = "sharp" + step }; b.Draw = p =>
        {
            float w = d * 0.13f; void Line(params float[] at) { for (int i = 0; i < at.Length; i++) at[i] *= d; p.Path(at, Olr.Deep, 1, w); } if (step == 7) { Line(0.27f, 0.52f, 0.43f, 0.67f, 0.73f, 0.34f); return; }
            int up = step > 4 ? 1 : -1; foreach (float at in step is 3 or 4 or 5 ? new[] { 0f } : new[] { -0.13f, 0.13f }) Line(0.28f, 0.5f + at + up * 0.09f, 0.5f, 0.5f + at - up * 0.09f, 0.72f, 0.5f + at + up * 0.09f);
        }; return b;
    }
    // the sign and the figure, ending there; what they take
    internal static float SharpW(NowMan m, float size = 13) => SharpStep(m.Sharp) == 0 ? 0 : 14 + 4 + Room(SharpSaid(m.Sharp), size);
    internal static void Sharp(Bx t, float right, float mid, NowMan m, string live, float size = 13)
    {
        float w = SharpW(m, size); if (w == 0) return; var b = SharpSign(m.Sharp, 14); b.X = R(right - w); b.Y = R(mid - 7); t.Add(b); T(t, right - w + 18, mid - 9.5f, w - 18, SharpSaid(m.Sharp), size, SharpInk(m.Sharp), false, 1).Live = live;
    }
}
