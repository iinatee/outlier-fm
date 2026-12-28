namespace Outlier;

// When a press conference or a talk is let onto the screen (MatchDayOpen.cs). No Unity or FM types: Outlier.Tests checks it
internal static class OpeningRule
{
    public const float Rest = 0.3f;        // what is waited for its pictures and for FM's own movement once all is said
    public const float Cap = 0.9f;         // and never longer than this in all, whatever is missing
    public const float FadeIn = 0.16f;
    public const float Stay = 0.3f;        // how long a window stays for the one FM opens in its place
    public const float Answer = 1.5f;      // after a press FM may open its window anew

    // gone: it was closed or left to FM meanwhile, whose own page is not to wait. said: all that is said is made; bar: so is the club's name in FM's bar;
    // pictures: every face has its picture; still: FM's window has stopped moving
    public static bool Ready(bool gone, bool said, bool bar, bool pictures, bool still, float since) => gone || said && (since >= Rest || bar && pictures && still);

    // A window FM takes away: does it stay on the screen for the one that follows? asked: seconds since the last press in it
    public static bool Stays(bool window, bool shown, bool shut, bool done, float asked) => window && shown && !shut && !done && asked < Answer;
    // and may it go now? next: the one in its place is on the screen
    public static bool Goes(bool next, bool coming, float since) => next || since >= (coming ? Cap + 0.1f : Stay);
}
