namespace Outlier;

// How the names beside one of FM's pizzas stand: beside their figure, or under it. The owner 26 Dec 2026, on 0.39.1, with one pizza in both forms: "This bug is
// back?" (25 Dec: "Why do these graphs change?"). FM puts every label back in a row whenever it draws the pizza, and Outlier put the long ones under their
// figure up to half a second later, each by itself. So one form for the whole pizza, known from its room before anything is measured, and given in the same call
// in which FM places the labels (Charts.Hold). It only changes when the pizza's own size does.
internal sealed class LabelForm
{
    // the least room at a side in which any name of FM's fits beside its figure ("0.3 np-xG/90" takes about 150)
    internal const float Row = 190f;
    private const float Same = 1f;

    internal bool Under { get; private set; }
    internal bool Fresh { get; private set; }      // For was asked for another size than before
    private float _room = -1f;
    private bool _long;                 // a label was measured that didn't fit in a row, in this room

    // room: the least that a label at either side has, from its place to the pizza's edge
    internal bool For(float room)
    {
        Fresh = false;
        if (float.IsNaN(room) || room <= 0f) return Under;
        if (System.Math.Abs(room - _room) > Same) { Fresh = true; _room = room; _long = false; }
        return Under = _long || room < Row;
    }

    // One doesn't fit in a row after all. True: the form changes
    internal bool Long()
    {
        if (_long) return false;
        _long = true; bool was = Under; Under = true;
        return !was;
    }
}
