using UnityEngine;

namespace Outlier;

// Which frames Outlier works in (FrameRule.Pace). Count stands where Time.frameCount stood: "in a later frame" and "after three frames" are
// counted in beats. FM's calls into Outlier ask for it too, before or after Outlier's own turn in the frame: so what a frame is, is
// settled by whoever asks first in it.
internal static class Beat
{
    internal static bool On;                  // from the first time Outlier sets a rate. Until then every frame is a beat
    private static readonly FrameRule.Pace _pace = new();
    private static readonly FrameRule.Clock _clock = new();
    private static int _seen = -1, _count;
    private static bool _is, _wake;
    private static float _delta;

    internal static int Count { get { Look(); return _count; } }
    internal static bool Now { get { Look(); return _is; } }
    // How long since the beat before, where Time.unscaledDeltaTime would be the last frame only. (A frame that was a long one is always
    // followed by a beat, so asking whether FM is busy goes by Time.unscaledDeltaTime as before.)
    internal static float Delta { get { Look(); return _delta; } }

    // For what moves, in every frame: a clock without jumps, and how far it went in this frame. Only for movement: it falls behind the time of day with
    // every long frame, so a moment noted from one is never compared with the other.
    internal static double Clock { get { Look(); return _clock.At; } }
    internal static float Step { get { Look(); return _clock.Step; } }

    // FM has opened something: the next frame is a beat, however short ago the last one was, so that nothing is seen as FM first drew it for longer
    // than before
    internal static void Wake() => _wake = true;

    private static void Look()
    {
        int f = Time.frameCount;
        if (f == _seen) return;
        _seen = f;
        float dt = Time.unscaledDeltaTime; _clock.Frame(dt);
        if (On) { _is = _pace.Frame(dt, _wake); if (_is) _delta = _pace.Took; } else { _is = true; _delta = dt; }
        if (!_is) return;
        _wake = false; _count++;
    }
}
