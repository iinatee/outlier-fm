using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// A1214-S14 (Screens via Gate): Club > Finances "Projections" (#ProjectionsValue) has a fixed colour class and no
// sign binding, so USS can't tell a loss. Each census pass: a negative figure ("(£30.35M)" or "-£...") takes
// the scale's low (0.10.0; the data look's loss/worse colour); otherwise the inline colour is cleared
// and FM's/the skin's colour shows. Logged once per change as "sign:".
internal static class SignColour
{
    private static string _last;
    private static int _notes;

    public static bool Wants(VisualElement e) => e.name == "ProjectionsValue";
    public static bool Wants(string name) => name == "ProjectionsValue";   // 0.7.78: the census's one read of the name

    public static void Notice(VisualElement e)
    {
        var te = e.TryCast<TextElement>();
        if (te == null) return;
        string t = Dump.Plain(te.text);
        if (t.Length == 0) return;
        bool neg = t.StartsWith("(") || t.StartsWith("-") || t.StartsWith("−");
        if (neg) te.style.color = Charts.BandLow; else te.style.color = StyleKeyword.Null;
        string key = t + (neg ? " loss" : " ok");
        if (key != _last && _notes++ < 6) Out.Line($"sign: projections '{t}' -> {(neg ? "loss colour" : "FM colour")}");
        _last = key;
    }
}
