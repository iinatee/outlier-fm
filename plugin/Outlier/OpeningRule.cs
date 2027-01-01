namespace Outlier;

// When a press conference or a talk is let onto the screen (MatchDayOpen.cs). No Unity or FM types: Outlier.Tests checks it
internal static class OpeningRule
{
    public const float Rest = 0.2f;        // what is waited for its pictures and for FM's own movement once all is said
    public const float Cap = 0.9f;         // and never longer than this in all, whatever is missing
    public const float FadeIn = 0.16f;
    public const float Comes = 0.1f, Faced = 0.06f;       // a window's own way in; what it waits for a face that isn't there yet
    public static bool May(bool pictures, float since) => pictures || since >= Faced;
    public const float Stay = 0.15f;       // how long a window stays for the one FM opens in its place (within 50 ms in his log of 0.50)
    public const float Answer = 1.5f;      // after a press FM may open its window anew

    // gone: it was closed or left to FM meanwhile, whose own page is not to wait. said: all that is said is made; bar: so is the club's name in FM's bar;
    // pictures: every face has its picture; still: FM's window has stopped moving
    public static bool Ready(bool gone, bool said, bool bar, bool pictures, bool still, float since) => gone || said && (since >= Rest || bar && pictures && still);

    // A press conference or a meeting comes, and a picture of what was on the screen lies over it (PagePicture.Enters): may that go? has: ours, or left to FM; there: it is on the
    // screen, all of it; met: it was before, and is gone again; since: how long the picture has been up. FM has opened the panel 20 to 150 ms after it began on it
    public const float Begun = 1f;
    public static bool Clear(bool has, bool there, bool met, float since) => has ? there : met || since >= Begun;

    // A window FM takes away: does it stay on the screen for the one that follows? asked: seconds since the last press in it
    public static bool Stays(bool window, bool shown, bool shut, bool done, float asked) => window && shown && !shut && !done && asked < Answer;
    // and may it go now? next: the one in its place is on the screen
    public static bool Goes(bool next, bool coming, float since) => next || since >= (coming ? Cap + 0.1f : Stay);
}

// Answers given one after the other without a pause (owner 28 Dec 2026, 23:34, on 0.50: "Interactions are better but need to be so much smoother when clicking through quickly, as I
// commonly do."). His own log of 0.50: a press every 0.4 to 0.6 s; the next question 185 to 200 ms after it, of which FM took 20; then fades of 240 ms.
internal static class QuickRule
{
    // Is what was read after a press in, so that it can be shown? all: every ask has an answer; other: it is another question with other answers, all of them with their words,
    // so nothing of what stood before is taken for new; soon: it was read in the very frame in which FM's page changed, which may be too early for some of it
    public static bool In(bool all, bool other, bool soon, float since, float most) => since >= most || all && (other ? since > 0 : since > (soon ? 0.15f : 0.05f));
    public static bool Other(string was, string now, System.Collections.Generic.IReadOnlyList<string> had, System.Collections.Generic.IReadOnlyList<string> has, bool done)
    {
        if (done) return true; if (now == "" || now == was || has.Count == 0) return false; bool same = had.Count == has.Count;
        for (int i = 0; i < has.Count; i++) { if (string.IsNullOrEmpty(has[i])) return false; same &= i < had.Count && had[i] == has[i]; } return !same;
    }
    // He goes on quickly: what comes on does so in a moment
    public static bool Brisk(float since) => since < 2.5f;
    // Just pressed: the answers not taken stay as they are for a moment, or they would flash when the next ones follow at once
    public static bool Fresh(float since) => since < 0.2f;
    // An agent's new terms: a press in the moment they come was meant for what stood there before
    public static bool Meant(float stand) => stand >= 0.15f;
}
