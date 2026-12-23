using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Which of FM's tabs is open (Nathan 23 Dec 04:45, on 0.12.0: "Good but really jittery loading between each for the first 5-10
// times"). No Unity or FM types here (tests: FeedbackTests).
//
// FM shows the part of the tab it goes to beside the part it leaves until the new one is ready, longest the first time. 0.12.0
// asked each frame which of the two was "another than before", and so went back and forth between the tabs, a frame each, for as
// long as both were there. Now only a part that has just come, or the one that stays when the other goes, says something; and a
// button known from before is believed at once, whatever FM still shows.
internal sealed class FeedbackTurn
{
    private readonly Dictionary<int, string> _by = new();      // FM's button, and the part that came with it
    private List<string> _was = new();
    private int _button = -1;

    public string On { get; private set; } = "";
    public bool ByButton { get; private set; }

    // A new page of FM's: what its buttons stand for is kept
    public void Leave() { On = ""; _was = new(); _button = -1; ByButton = false; }
    public void Forget() { Leave(); _by.Clear(); }

    // Once a frame. shown: FM's parts on show, in its order; button: the one chosen, -1 not known. True: another tab is open.
    public bool Look(List<string> shown, int button)
    {
        string to = null; bool by = false;
        if (!shown.SequenceEqual(_was))
        {
            to = shown.LastOrDefault(n => !_was.Contains(n)) ?? (shown.Count == 1 ? shown[0] : null);
            _was = new List<string>(shown);
            if (to != null && button >= 0) _by[button] = to;
        }
        else if (button >= 0 && button != _button && _by.TryGetValue(button, out var known)) { to = known; by = true; }
        _button = button;
        if (to == null || to == On) return false;
        On = to; ByButton = by;
        return true;
    }
}
