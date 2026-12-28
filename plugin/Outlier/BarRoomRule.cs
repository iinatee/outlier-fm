using System.Collections.Generic;

namespace Outlier;

// 16:9: how much of the top bar gives way on a page whose tabs don't all fit (RailFold.cs, Bar). Each step takes a little more: the club's name
// goes, the tabs stand closer, a person's or club's name has a smaller panel, the tabs' letters
// are smaller. A page keeps its step, so that its bar doesn't move when it is opened again. No game types, so the tests can run it.
internal sealed class BarRoomRule
{
    internal const int Most = 4;
    // FM lays the bar out anew as a page comes up, and after each step: tabs that are still too wide after this long don't fit
    internal const float Wait = 0.12f;

    private readonly Dictionary<string, int> _steps = new();
    private string _page = "";
    private float _since = -1f;

    internal int Step(string page) => _steps.TryGetValue(page, out int s) ? s : 0;

    // over: a tab is cut, runs under Search, or was put under "More". True when the page has just gone a step further
    internal bool Look(string page, bool over, float now)
    {
        if (page != _page) { _page = page; _since = -1f; }
        if (page == "" || !over || Step(page) >= Most) { _since = -1f; return false; }
        if (_since < 0f) { _since = now; return false; }
        if (now - _since < Wait) return false;
        _since = -1f; _steps[page] = Step(page) + 1; return true;
    }

    // FM's list of tabs makes only those that are in sight, and it doesn't always look again (or say "More") when the bar changes: the page has more tabs
    // than the list shows, and the last one ends where another has no room. With more room than any tab takes, one that is absent is so for a reason of FM's
    internal const float Tab = 150f;
    internal static bool Lacks(int due, int shown, float last, float room) => shown > 0 && due > shown && last + Tab > room;

    internal void Forget() { _steps.Clear(); _page = ""; _since = -1f; }
}
