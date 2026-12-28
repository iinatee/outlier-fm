namespace Outlier;

// When FM's message list on Home goes to its newest message (HomeMail). Free of Unity and FM types, so Outlier.Tests checks it
internal sealed class HomeMailRule
{
    public const float Stands = 1.5f;      // the newest has been in sight for so long: done
    public const float Slack = 2f;         // so far down still counts as the top
    public const int Most = 6;             // FM may put the list back where it was, but not for ever

    private bool _due, _own, _was;
    private float _top = -1f;
    private int _puts;

    public bool Due => _due;

    // More unread messages than before
    public void Came() { _due = true; _top = -1f; _puts = 0; }
    // The user has scrolled the list, or pressed in it: from now on it stays where they have it, until they leave Home or the game goes on
    public void Hand() => _own = true;
    public void Reset() { _due = _own = _was = false; _top = -1f; _puts = 0; }

    // seen: Home is what is on the screen; days: the game goes on; down: how far down the list stands, less than 0 where it isn't there. True: to the top with it
    public bool Look(bool seen, bool days, float down, float now)
    {
        if (days || seen && !_was) _own = false;
        _was = seen;
        if (!_due || down < 0f) return false;
        if (_own) { _due = false; return false; }
        if (down > Slack)
        {
            _top = -1f;
            if (_puts >= Most) { _due = false; return false; }
            _puts++;
            return true;
        }
        if (!seen || days) return false;             // not looked at yet
        if (_top < 0f) _top = now; else if (now - _top >= Stands) _due = false;
        return false;
    }
}
