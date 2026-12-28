using System;

namespace Outlier;

// When a player's picture is taken over from FM, given up and asked for again, and how many are fetched ahead of their rows
// (Faces). Pure, so it is tested without the game.
//
// 0.10.21 (Nathan 22 Dec 22:18, on 0.10.20: "player faces take a little long to load"). His log: a picture took 284 ms, of
// which 250 were Outlier's own wait for FM's image to have been made to its new size, and that image is not used: FM is
// asked for a copy at each of the rows' sizes from the full picture, which is there as soon as the image is.
internal static class FacePace
{
    public const float Look = 0.03f, LookBadge = 0.02f;   // how often a picture on its way is looked at

    // How long the same picture must have been there. FM names a player's own after the player: once that name is there it is the
    // right one, and two looks are enough. Another image (none of the player's own, or one that can't be asked for a copy) must
    // have settled.
    public const float Same = 0.05f, Settle = 0.25f;
    public static bool Own(string name) => name != null && (name.StartsWith("person_", StringComparison.Ordinal) || name.StartsWith("newgen_", StringComparison.Ordinal));
    public static float Settled(string name, bool fmCopies) => fmCopies && Own(name) ? Same : Settle;

    // FM looks for some names round a picture (whose game it is, their team, a competition), and says nothing at all where one is
    // missing or empty. The first try goes by the page's own; pictures come in 0.3 to 0.6 s, so without one it is soon asked for
    // again, at once, with yours (byPage: the page had names of its own, so that makes a difference).
    public const int Tries = 3;
    public static float GiveUp(int tries, bool byPage) => byPage && tries == 1 ? 1.5f : 6f;
    public static float Again(int tries, bool byPage) => byPage && tries == 1 ? 0f : 5f;

    // Rows on screen: this many started, and copied, a frame. 0.4 and 0.3 ms each in his log.
    public const int AFrame = 2;
    // Fetched ahead at once: your own squad's, which the contract, transfer and club pages all show; anyone else's.
    public static int Ahead(bool squad) => squad ? 3 : 2;
    // How long a row waits for your names to be known where its page has none of its own
    public const float Hold = 3f;
}
