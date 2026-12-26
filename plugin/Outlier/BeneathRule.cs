namespace Outlier;

// 0.14: when the main screen under a page is out of sight (Beneath). Free of Unity and FM types, so Outlier.Tests checks it
internal sealed class BeneathRule
{
    public const string There = "the page is there";
    public const float Recent = 0.4f;      // FM may take the page before off while it makes the next:
    public const int Frames = 3;          // a few frames before, however long they were
    public const float OnIts = 0.4f;       // a page may be announced a moment before it is on
    public const float Longest = 2.5f;     // over the longest hold there is (1.8 s)

    private float _seen = float.NegativeInfinity, _at;
    private int _since = int.MaxValue;     // frames since then
    private bool _on;                      // the page has been on the screen since the cover
    public bool Covered { get; private set; }

    // once a frame: does a page lie over the main screen?
    public void Frame(bool over, float now)
    {
        if (over) { _seen = now; _since = 0; }
        else if (_since < int.MaxValue) _since++;
    }

    // Is the main screen to be covered for a page that opens now? other: it isn't the one that lay there
    public bool Opened(bool other, float now) => other && !Covered && (_since <= Frames || now - _seen <= Recent);

    // The main screen is what is looked at from here on: the page over it is on its way out (HomeTurn)
    public void Bare() { _seen = float.NegativeInfinity; _since = int.MaxValue; }

    public void Cover(float now) { Covered = true; _at = now; _on = false; }
    public void Uncover() => Covered = false;

    // on: the page is on the screen; held: it is still out of sight or fading in. Why the main screen comes back; null: not yet
    public string Done(bool on, bool held, float now)
    {
        if (!Covered) return null;
        if (now - _at >= Longest) return "after its longest time";
        if (on) _on = true;
        else return _on || now - _at >= OnIts ? "the page has gone" : null;
        return held ? null : There;
    }
}
