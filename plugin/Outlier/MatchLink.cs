using System;
using SI.Bindable;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The press on a result that opens its match, for every page that shows one by MatchLinkRule. Seen working in FM on Breaking News (28 Dec 2026, "match 3 opened by its
// link"): the score is FM's own link. A press beside the figures is made on the same link by its number.
internal static class MatchLink
{
    private static readonly MatchPress Press = new();
    private static VisualElement _own, _host;
    private static int _notes;
    private static void Note(string s) { if (_notes++ < 20) Out.Line("matchlink: " + s); }

    // True: it was a press on a result
    internal static bool Clicked(string what, VisualElement host)
    {
        if (!what.StartsWith(MatchLinkRule.Do, StringComparison.Ordinal)) return false;
        if (Press.Down(what.Substring(MatchLinkRule.Do.Length), Time.realtimeSinceStartup)) _host = host;
        return true;
    }

    // FM has opened a page (Fade)
    internal static void Came()
    {
        float now = Time.realtimeSinceStartup, at = Press.At; bool ours = Press.Ours;
        if (Press.Opened(now)) Note($"a page opened by {(ours ? "the link's number" : "the link")}, {(now - at) * 1000:0} ms after the press");
        End();
    }

    // Once a frame while a page with results is up
    internal static void Look(float now)
    {
        if (!Press.On) return;
        try
        {
            if (_host?.panel == null) { Press.Off(); End(); return; }
            string raw = Press.Raw;
            switch (Press.Look(now, UnityEngine.InputSystem.Mouse.current?.leftButton.isPressed == true))
            {
                case MatchPress.Turn.Press:
                    _own = KeyFindings.NameLink(_host, raw, "", 10, Color.clear);
                    _own.style.position = Position.Absolute; _own.style.opacity = 0; _own.pickingMode = PickingMode.Ignore;
                    int n = _own.TryCast<SIText>() is { } t ? t.EmbeddedLinkCount : 0;
                    if (n > 0) _own.TryCast<SIText>().InvokeLink(0); else Note("no link in FM's words for the score");
                    break;
                case MatchPress.Turn.Over: Note("FM opened nothing for the score"); End(); break;
            }
        }
        catch (Exception e) { Press.Off(); End(); Note(Hover.FirstLine(e.Message)); }
    }

    private static void End() { try { _own?.RemoveFromHierarchy(); } catch { } _own = _host = null; }
}
