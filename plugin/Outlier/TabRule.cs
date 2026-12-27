namespace Outlier;

// 0.21.3: when the top bar still has the tabs of the page before (TabLists.cs). No FM types here.
internal static class TabRule
{
    internal enum Do { Nothing, Hide, AskAgain, Show }

    // After 0.46.1: a window over the page that is open, which FM files under a page of its own. The page's name, its tabs and the list stay as they are while it is up
    internal static bool Window(string panel) => panel == "GoOnHolidayCard";

    private static readonly float[] Wait = { 0.6f, 2f, 5f };

    // ready: FM has every answer for the open page's tabs; shown: they are the ones in the bar; waited: seconds since the page's list
    // came up; asked: how often its list was filled again; put: how often it was put in the bar; ours: the list is one of navigation.py's
    internal static Do Next(bool ready, bool shown, float waited, int asked, int put, bool ours)
    {
        // FM puts it there itself in the frame it is ready; twice at most, or a bar told apart wrongly would be filled for ever
        if (ready) return shown || put >= 2 || waited < 0.3f + put ? Do.Nothing : Do.Show;
        // a page whose own tabs stand there, being filled anew: FM changes them in place
        if (ours && asked < Wait.Length && waited >= Wait[asked]) return Do.AskAgain;
        return shown ? Do.Nothing : Do.Hide;
    }
}
