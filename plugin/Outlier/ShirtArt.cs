using System;

namespace Outlier;

// The shirt of art/shirt.raw in a kit's two colours, px by px points, RGBA, the lowest row first as Unity has it. Pure, so it is
// tested without the game.
internal static class ShirtArt
{
    // mask: n by n points, the top row first; three bytes each: the shirt's share of the point, and of that the second colour's
    // and the outline's.
    internal static byte[] Colour(byte[] mask, int n, uint back, uint fore, int px)
    {
        var o = new byte[px * px * 4];
        float step = n / (float)px;
        for (int y = 0; y < px; y++)
        for (int x = 0; x < px; x++)
        {
            // every point of the mask under this one, by how much of it is
            float a = 0, t = 0, l = 0, all = 0, y0 = y * step, y1 = y0 + step, x0 = x * step, x1 = x0 + step;
            for (int j = (int)y0; j < n && j < y1; j++)
            {
                float wy = Math.Min(j + 1, y1) - Math.Max(j, y0);
                for (int i = (int)x0; i < n && i < x1; i++)
                {
                    float w = wy * (Math.Min(i + 1, x1) - Math.Max(i, x0));
                    int k = (j * n + i) * 3;
                    float s = w * mask[k];
                    all += w; a += s; t += s * mask[k + 1]; l += s * mask[k + 2];
                }
            }
            int at = ((px - 1 - y) * px + x) * 4;
            t = a > 0 ? t / a / 255f : 0; l = a > 0 ? l / a / 255f : 0;
            uint c = Sheet.Mix(Sheet.Mix(back, fore, t), 0x0A0E13, l);
            o[at] = (byte)(c >> 16); o[at + 1] = (byte)(c >> 8); o[at + 2] = (byte)c; o[at + 3] = (byte)Math.Round(a / all);
        }
        return o;
    }
}
