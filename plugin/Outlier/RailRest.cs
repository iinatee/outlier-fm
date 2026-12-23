namespace Outlier;

// When a tooltip of the page list may show: once the mouse has been on one row for Time (Nathan 23 Dec 2026 16:02, on 0.15.0: "Can
// sidebar tooltips only display when the icon is hovered for a second or so - whatever feels more natural."; 17:12, on 0.16.0 with
// 0.8 seconds: "Bit quicker to pop up please"). Every row starts anew, also right after another's tooltip, so going over the list
// shows none. The tips over small things close together wait in the same way, for a shorter time (Tip.Info.Rest). No game types, so
// the tests can run it.
internal sealed class RailRest
{
    // Lapse: longer than a mouse that lies still goes unasked (Tip.Tick looks twice a second then). Past it something lay over the
    // list, or a frame hung: that time is not the mouse's
    internal const float Time = 0.5f, Lapse = 0.75f;

    private readonly float _time;
    internal RailRest(float time = Time) => _time = time;

    private string _row = "";
    private float _since, _asked;
    private bool _due;

    // The row the mouse is on ("": none), told at every look. True: it has been there long enough
    internal bool On(string row, float now)
    {
        if (row != _row || now - _asked > Lapse) { _row = row; _since = now; _due = row != ""; }
        _asked = now;
        return row != "" && now - _since >= _time;
    }

    // Asked every frame: true once per rest, when its time is up, for a mouse that lies still brings no look by itself
    internal bool Due(float now)
    {
        if (!_due || now - _since < _time) return false;
        _due = false;
        return true;
    }
}
