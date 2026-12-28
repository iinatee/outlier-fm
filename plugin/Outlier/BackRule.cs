using System.Collections.Generic;

namespace Outlier;

// 0.10.4: what FM's Back button returns to after the Data Hub. No Unity or FM types here (tested in Outlier.Tests).
internal static class BackRule
{
    // FM's page history, as each entry's screen layer, just after a new page was opened out of an opened Data Hub tile:
    // the Data Hub, FM's (hidden) card, the new page. The card's place in it, or -1 when the end of it looks otherwise
    // (then nothing is touched).
    internal static int CardAt(IReadOnlyList<string> layers, bool tileOpen, int current)
    {
        int n = layers.Count;
        if (!tileOpen || n < 3 || current != n - 1) return -1;
        string hub = layers[n - 3], card = layers[n - 2], page = layers[n - 1];
        if (string.IsNullOrEmpty(hub) || string.IsNullOrEmpty(card) || hub != page || card == page) return -1;
        return n - 2;
    }

    // The tab to select when the Data Hub comes on: the one it was left on, only if FM's Back or Forward brought it.
    internal const float Within = 6f;
    internal static int TabFor(int left, float returnedAt, float now) => left > 0 && returnedAt >= 0 && now - returnedAt <= Within ? left : -1;
}
