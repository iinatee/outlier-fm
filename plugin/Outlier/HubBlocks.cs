using UnityEngine.UIElements;

namespace Outlier;

// 0.9.9 (Nathan 21 Dec 21:09, "I don't like how 'tile-y' the UI is"): the Data Hub's big blocks (Goal Analysis, Set Piece
// Analysis' Data Insights, Last Match's result). FM's templates give each a 1 px outline with 12 px corners in their inline
// style, which beats any style sheet: 0.9.8's rule took only their fill. The skin (character.uss) makes the sides clear, so
// no box is ever seen; here the sides and corners go too, which leaves the line above straight, as over the graphs beside them.
// Told of by Census: its walk after a click also meets the Goals, Assists and Positions pages, which FM puts in the tree only
// once their button is pressed.
internal static class HubBlocks
{
    private const string Hub = "DataHubTabsContent", Block = "border-color-layout-modules-block-border-colour";
    private static int _notes;

    // FM's names for them (Fixture and NoData: Last Match); every other element costs these comparisons only
    public static bool Wants(string name) => name is "Frame" or "AssistScoringFrame" or "Fixture" or "NoData";

    public static void Notice(VisualElement e)
    {
        if (!e.ClassListContains(Block)) return;
        var now = e.resolvedStyle;
        if (now.borderTopLeftRadius <= 0f && now.borderBottomWidth <= 0f && now.borderLeftWidth <= 0f) return;   // done before
        var a = e.hierarchy.parent;
        while (a != null && a.name != Hub) a = a.hierarchy.parent;
        if (a == null) return;   // the same block on another screen keeps its box
        e.style.borderLeftWidth = 0f; e.style.borderRightWidth = 0f; e.style.borderBottomWidth = 0f;
        KeyFindings.Radius(e, 0f);
        if (_notes++ < 8) Out.Line($"hubblocks: #{e.name} {now.width:0}x{now.height:0} left with its top line only");
    }
}
