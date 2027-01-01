using System;

namespace Outlier;

// After 0.57.0 (owner, of All Staff: "Could be cleaner I think", with a row cut at the top and at the foot of the list): a list whose height is so many whole rows comes to rest at a row (Bx.Whole).
// While somebody scrolls it is left alone; once it has stood for a moment it goes on to the next row the way it was going, never back. Free of Unity and FM types, so Outlier.Tests checks it.
internal sealed class RowRest
{
    internal const float Still = 0.09f, Pace = 0.045f; private const float Near = 0.6f;
    private float _at = float.NaN, _since; private bool _down = true;

    // Where the list is to stand now; null: as it does. held: a mouse button is down, on the bar perhaps, or somebody else is putting the list where it was left
    internal float? Look(float now, float step, float at, float row, float end, bool held)
    {
        if (float.IsNaN(_at) || Math.Abs(at - _at) > Near) { if (!float.IsNaN(_at)) _down = at > _at; _at = at; _since = now; return null; }
        if (held) { _since = now; return null; }
        if (row < 1 || end <= 0 || now - _since < Still) return null;
        float to = To(at, row, end, _down), left = to - at; if (Math.Abs(left) < 0.01f) return null;
        return _at = Math.Abs(left) <= Near ? to : at + left * (1 - (float)Math.Exp(-Math.Clamp(step, 0.001f, 0.1f) / Pace));
    }
    internal static float To(float at, float row, float end, bool down)
    {
        float n = at / row; if (Math.Abs(n - Math.Round(n)) * row <= Near) return Math.Clamp((float)Math.Round(n) * row, 0, end);
        return Math.Clamp((float)(down ? Math.Ceiling(n) : Math.Floor(n)) * row, 0, end);
    }

    // So many rows of about this height fill the room, and how high each is then
    internal static float High(float room, float about) => room / Math.Max(1, (float)Math.Floor(room / about + 0.01f));
}
