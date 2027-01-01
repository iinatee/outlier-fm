namespace Outlier;

// How a talk, a meeting, a press conference or an interview leaves the screen (MatchDayAway.cs; owner 29 Dec 2026, 00:10, on 0.50: "Transitions when leaving interviews/interactions
// needs to bring you back to your same screen fluidly."). No Unity or FM types: Outlier.Tests checks it
internal static class AwayRule
{
    public const float Fade = 0.16f;       // ours away over the page that is there
    public const float Begins = 0.3f;      // FM opens Messages after a press conference: it has begun on that by then, or doesn't
    public const float Settles = 0.05f;    // after a meeting: nothing was seen to follow one
    public const float Gone = 0.6f;        // FM's own part of it moves off for up to 0.3 s and is out of sight meanwhile: not waited for longer than this
    public const float Next = 0.7f;        // an interview: for the page the match goes on with
    public const float Late = 1.5f;        // FM hasn't taken its panel off by then: it stays, and is seen again

    // The button that leaves is there in the moment it is over (owner 29 Dec 2026, 04:08, on 0.52: ""Leave talk" needs to pop up instantly"). He answers every 0.4 to 0.6 s, so one
    // more press may be on its way that was meant for an answer. under: the mouse stood where the button came, and hasn't left it since; stood: how long the button has been there;
    // asked: since his last answer. A mouse that goes to the button means it: only what is quicker than anybody sees and presses is dropped
    public static bool Meant(bool under, float stood, float asked) => stood >= Sees && (!under || asked >= Again);
    public const float Sees = 0.2f, Again = 0.7f;
    public const float Tries = 0.8f;       // FM hasn't gone after a press on it: its next way out

    // A window leaves at once, over the page that was under it all the time. An interview stays until the next page is no longer held back
    public static bool Goes(bool window, bool held, int frames, float since) => window || frames > 1 && (!held || since >= Next);

    // Whatever holds it up, by the time of day: ours is taken off then. Longer than the wait for the next page and the slowest fade
    public const float Limit = 2.5f;
    public static bool Over(float since) => !(since < Limit);

    // The page he comes back to after a press conference or a meeting. there: all of it, and no other on its way; came: FM has made it anew for this; news: it does that after
    // this one; off: FM's panel is gone; list: the list on the left stands beside the page again
    public static bool Whole(bool there, bool came, bool news, bool off, bool list, float since)
        => there && (came || since >= (news ? Begins : Settles)) && (off && list || since >= Gone);

    // How much of ours is still seen
    public static float Seen(double since, float pace) { if (pace <= 0) return 0; float t = System.Math.Clamp((float)(since / (Fade * pace)), 0, 1); return (1 - t) * (1 - t); }
}
