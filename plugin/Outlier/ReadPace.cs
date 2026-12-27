using System;

namespace Outlier;

// How fast the players of your league are read, and your squad after them (League, Squad): how much of a frame they may take, and how soon after FM
// opened a screen. Every rating, percentile and data score waits for this. Pure, so it is tested without the game.
//
// After 0.46 (the test of 0.46.0, 27 Dec 2026: Club > Team Data without a score, Key Findings without its players, in "Outlier Showcase"). Both fill
// once the league is read, and that took 32.1 s after the load, where the first of the session took 3.7. Two causes, which give the times of three
// loads to within a second (tests/ReadPaceTests):
// - one step a frame. A step was everything one player is asked for, and the next was only begun if the last one's cost still fitted. FM takes longer
//   over an ask the later in a session it is; once a player's figures cost more than half the frame's share, each frame held one step, those of
//   four asks too: 1,196 steps, 20 s at 60 frames a second.
// - nothing for 2.5 s after each screen FM opens, so that whoever opened the page that waits for the read held it up.
// So the share is filled ask by ask, the first read waits less, and least of all while a page on screen shows that it waits (League.Wanted).
internal static class ReadPace
{
    // Milliseconds a frame: a page on screen waits; the first read after a load; the one every half hour, which nobody notices
    internal const double WantedMs = 4.0, FirstMs = 2.0, LaterMs = 1.0;

    // Seconds since FM opened the last screen. FM has filled one after 0.05 to 0.5 (its own log lines, "shown whole"), the start page after a load later:
    // the first read begins once it has had Portal, or had Begin seconds since the load and is not filling another screen
    internal const float Settle = 0.5f, Hold = 1f, Portal = 4f, Begin = 8f;

    // first: nothing is read of this save yet; begun: its players are being asked for; wanted: a page on screen waits for it; open: seconds since FM
    // opened a screen; waited: seconds since the read could have begun; card: the Continue card is up. calm: may a read in the background go (Calm.
    // MayRead, which also lets one through that has waited 45 s): asked only where that settles it. 0: not in this frame.
    internal static double Ms(bool first, bool begun, bool wanted, float open, float waited, bool card, Func<bool> calm)
    {
        bool going = begun || wanted || waited >= Begin;
        double ms = wanted ? WantedMs : first ? FirstMs : LaterMs;
        if (open < (wanted ? Settle : !first ? 0f : going ? Hold : Portal)) return going && calm() ? ms : 0;
        return (first || wanted) && !card || calm() ? ms : 0;
    }

    // Is a read over? Some asks FM never answers: nearly all of them for a figure it has of nobody (open: how many of those are out), so once only those
    // are missing a moment is enough. Else 1.5 s without an answer with 95% in, or 5.
    internal const float Moment = 0.4f;
    internal static bool Over(int issued, int answered, int open, float quiet) =>
        answered >= issued || quiet > (answered + open >= issued && answered >= issued * 0.8f ? Moment : answered >= issued * 0.95f ? 1.5f : 5f);
}
