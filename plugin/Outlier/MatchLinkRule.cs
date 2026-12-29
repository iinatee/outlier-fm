using static Outlier.CompSitePlan;

namespace Outlier;

// A result that opens its match (runner 29 Dec 2026 on 0.52.0: a click on one on the Premier League's overview did nothing; it had never been made to).
// FM gives the score of a match that is over as a link to it (ResultLinkable), as it gives a name. Ours is that link, with a place round it that takes a press
// beside the figures (MatchLink). No FM types here: tested.
internal static class MatchLinkRule
{
    internal const string Do = "match:";

    // FM's words for a score with the link in them, without what may stand before or after it; empty where FM gives none
    internal static Named Of(string raw)
    {
        int mid = raw?.IndexOf('\x02') ?? -1; if (mid < 1) return new Named();
        int from = raw.LastIndexOf('\x01', mid), to = raw.IndexOf('\x01', mid + 1);
        return from < 0 || to <= mid + 1 ? new Named() : new Named { Raw = raw.Substring(from, to - from + 1), Name = raw.Substring(mid + 1, to - mid - 1).Trim() };
    }

    // A score in its place, h high and w wide round mid. With a link it is lit under the mouse and opens the match; without one it is only read
    internal static void Score(Bx into, float x, float mid, float w, float h, string said, Named link, float size, uint ink, bool bold = true, sbyte align = 0)
    {
        if (!link.Is) { At(into, x, mid, w, said, size, ink, bold, align); return; }
        At(Opens(into.Add(new Bx { X = x, Y = mid - h / 2, W = w, H = h, Round = 4 }), link), 0, h / 2, w, said, size, ink, bold, align).Link = link;
    }

    internal static Bx Opens(Bx b, Named link) { if (link.Is) { b.Do = Do + link.Raw; b.Lit = true; } return b; }
}

// When a press on a result is made on the link by its number: FM opens the match itself where the mouse is on the figures, at the mouse's release. Only when
// nothing has opened a moment after that is it ours to do, so that no match is opened twice.
internal sealed class MatchPress
{
    internal const float Moment = 0.4f, After = 1.5f, Late = 0.3f;
    internal string Raw { get; private set; } = "";
    internal bool Ours { get; private set; }                 // pressed by its number
    internal float At { get; private set; }
    private float _next, _opened = -9f;
    internal bool On => Raw != "";

    internal bool Down(string raw, float now)
    {
        if (On || now - _opened < Late || string.IsNullOrEmpty(raw)) return false;
        Raw = raw; Ours = false; At = now; _next = now + Moment; return true;
    }
    // Something of FM's has opened. True: a press was waiting for it
    internal bool Opened(float now) { _opened = now; bool was = On; Raw = ""; return was; }
    internal enum Turn { Wait, Press, Over }
    internal Turn Look(float now, bool held)
    {
        if (!On) return Turn.Wait;
        if (held && !Ours) { _next = now + Moment; return Turn.Wait; }
        if (now < _next) return Turn.Wait;
        if (Ours) { Raw = ""; return Turn.Over; }
        Ours = true; _next = now + After; return Turn.Press;
    }
    internal void Off() => Raw = "";
}
