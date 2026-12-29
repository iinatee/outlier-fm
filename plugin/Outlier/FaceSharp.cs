using System;

namespace Outlier;

// Which pictures PitchFaces sharpens, and how much. No game types: tested in Outlier.Tests.
internal static class FaceSharp
{
    internal const float Amount = 0.4f;          // the most FM gives a picture of its own: 32 dots wide and under. At 47 it gives 0.31
    internal const string Mark = " (Outlier)";   // after the name of a copy that has been through it
    private const string Copy = "UI: ";
    internal const int Largest = 128;            // FM makes no copy larger than this

    // one of FM's copies made to size, not sharpened yet. The picture it was made from is never touched
    internal static bool Ours(string name, int wide, int high)
        => name != null && name.StartsWith(Copy, StringComparison.Ordinal) && name.EndsWith($" {wide}x{high}", StringComparison.Ordinal)
        && wide >= 8 && high >= 8 && Math.Max(wide, high) <= Largest;
}
