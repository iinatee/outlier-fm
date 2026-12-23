using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// What was changed on the Instructions pop-up of a match, in words (MatchChanges.cs), without FM or Unity.
internal static class ChangesRule
{
    // Name: the instruction. Was, Now: FM's words for the choice before and now
    internal readonly record struct Change(string Name, string Was, string Now);

    internal const int Room = 150;            // letters beside the count, with the two buttons at the right of it

    internal static string Count(int n) => n == 1 ? "1 change" : $"{n} changes";

    // "Tempo to Much Higher, Goal Kicks to Short". What has no room is counted, never cut off in the middle
    internal static string List(IReadOnlyList<Change> all, int room = Room)
    {
        string s = "";
        for (int i = 0; i < all.Count; i++)
        {
            string one = all[i].Now == "" ? all[i].Name : $"{all[i].Name} to {all[i].Now}", more = s == "" ? one : s + ", " + one;
            int left = all.Count - i - 1;
            if (s != "" && more.Length + (left > 0 ? 12 : 0) > room) return s + $" and {all.Count - i} more";
            s = more;
        }
        return s;
    }

    internal static string Was(string was) => string.IsNullOrWhiteSpace(was) ? "" : "Was " + was;
}
