using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The settings behind the cog during a match (Nathan 26 Dec 2026, on 0.37: "They also don't let you change all of the mid-match settings, which they
// should. It also brings back the background darkening?", "The FPS setting is another one"). matchprefs.py sets FM's window out: the groups of Preferences
// in four columns, and no shade over the match. Here is what only the plugin can do:
//   - Outlier's own frame rate for matches in the row after Graphics Quality, in place of FM's, which has no effect while ours is on (FrameRate.cs);
//   - over the graphics settings that FM opens only with Graphics Quality on Custom, a line that says so (on 0.38: "You can't change these mid-match");
//   - FM's words about the setting under the mouse in one place, as in Preferences (PrefHelp.cs);
//   - a look at what came of it, for the log: whether the shade is gone, and how much of each column's room is used.
// Not as expected: FM's own row stays, and its explanations are in the rows. Log: "matchprefs:".
internal static class MatchPrefs
{
    private const string Panel = "MatchPreferencesCard", Own = "olr-own-rate", After = "GraphicsQuality", Name = "olr-pref-name", About = "olr-pref-about", Row = "olr-pref-row", Part = "matchprefs", Act = "matchrate";
    private const float GiveUp = 4;
    private static readonly string[] Shades = { "sicard-container-large", "sicard-container-standard-small" };

    internal const string Custom = "Only with Graphics Quality on Custom:";

    private static VisualElement _panel, _row, _note;                  // FM's window; our row in it, and our line over the settings after it
    private static ClubView _view;
    private static string _do;
    private static float _from, _next;
    private static int _drawn = -1, _notes, _faults;
    private static bool _off, _seen, _rate, _plain;                    // _rate: our row is wanted in this window; _plain: it has no place for the line

    private static void Note(string s) { if (_notes++ < 30) Out.Line("matchprefs: " + s); }

    // Fade's hook for every panel FM opens
    internal static void Opened(VisualElement panel)
    {
        if (panel?.name != Panel) return;
        PrefHelp.Opened(panel);
        Close();
        _panel = panel; _from = Time.realtimeSinceStartup; _next = 0; _seen = false; _plain = _off || Settings.PartOff(Part);
        // at once, so that FM's row isn't seen first
        _rate = !_off && Settings.On("FrameRate") && !Settings.PartOff(Part); panel.EnableInClassList(Own, _rate);
    }

    internal static void Tick(float now)
    {
        if (_panel == null) return;
        try { Live(now); }
        catch (Exception e) { _off = ++_faults >= 3; Note($"{(_off ? "off for this session" : "fault")}: {Settings.FirstLine(e.Message)}"); Leave(); _plain = true; }
    }

    private static void Live(float now)
    {
        if (_panel.panel == null) { if (now - _from > 0.6f) Close(); return; }
        if (_do is { } what)
        {
            _do = null; Display.MatchRate.Choose(what.Substring(Act.Length + 1));
            try { PrefPage.Store?.Invoke(); } catch (Exception e) { Note("not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
            Note("match frame rate " + Display.MatchRate.Now);
        }
        if (_view != null) { if (_drawn != Drawn) Draw(); if (_view.Busy) _view.Pump(Idle.ForPage()); }
        if (now < _next) return;
        _next = now + (_seen && (_row != null || !_rate) ? 0.5f : 0.05f);
        if (_note?.panel == null && !_plain) Say(now);
        if (_rate && _row?.panel == null && !Put() && now - _from > GiveUp) { Note("no Graphics Quality to stand after: FM's own Frame Rate stays"); Leave(); }
        if (!_seen && now - _from > 0.5f && _panel.worldBound.width > 0) { _seen = true; Look(); }
    }

    private static int Drawn => Theme.Version * 1000 + Display.Version;
    private static void Draw() { _drawn = Drawn; _view.Show(PrefPlan.Choices(Display.MatchRate, Act)); }

    // ---- the frame rate --------------------------------------------------------------------------------------------------------------

    // FM's row for Graphics Quality once it is laid out, and its name
    private static bool Found(out VisualElement by, out VisualElement like, out TextElement fm)
    {
        by = _panel.Q(After, (string)null); like = by?.Q((string)null, Row); fm = by?.Q((string)null, Name)?.TryCast<TextElement>();
        return like != null && fm != null && like.worldBound.width > 100;
    }

    private static void Behind(VisualElement by, VisualElement e) { var p = by.hierarchy.parent; p.hierarchy.Insert(p.hierarchy.IndexOf(by) + 1, e); }

    // Always true, so it stays when Custom is chosen, and nothing moves under the mouse
    private static void Say(float now)
    {
        if (!Found(out var by, out var like, out var fm)) { _plain = now - _from > GiveUp; return; }
        var r = like.resolvedStyle; _note = Small(Custom, fm); var s = _note.style;
        s.flexShrink = 0; s.marginLeft = r.marginLeft; s.marginRight = r.marginRight; s.paddingLeft = r.paddingLeft + r.borderLeftWidth; s.paddingTop = 8; s.paddingBottom = 4; s.borderTopWidth = r.borderTopWidth; s.borderTopColor = r.borderTopColor;
        Behind(_row?.panel != null ? _row : by, _note);
    }

    private static Label Small(string text, TextElement fm)
    {
        var t = new Label(text) { pickingMode = PickingMode.Ignore }; t.AddToClassList("body-sm"); t.AddToClassList("global-text-secondary"); t.style.whiteSpace = WhiteSpace.Normal; Tip.Font(fm, t); ClubStage.Dress(t); return t;
    }

    private static bool Put()
    {
        if (!Found(out var by, out var like, out var fm)) return false;
        Drop();
        // a row as preferences.py makes FM's: the name, what is said about it, the choice at the right. PrefHelp lights it and reads both texts
        var row = new VisualElement { name = "olr-match-rate" }; row.AddToClassList(Row);
        var (s, r) = (row.style, like.resolvedStyle);
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.SpaceBetween; s.flexShrink = 0; s.alignSelf = Align.Stretch; s.minHeight = 38;
        s.marginLeft = r.marginLeft; s.marginRight = r.marginRight; s.paddingLeft = r.paddingLeft; s.paddingRight = r.paddingRight; s.paddingTop = r.paddingTop; s.paddingBottom = r.paddingBottom;
        s.borderTopWidth = r.borderTopWidth; s.borderTopColor = r.borderTopColor; s.borderLeftWidth = r.borderLeftWidth; s.borderLeftColor = new Color(0, 0, 0, 0);
        var says = new VisualElement(); says.style.flexGrow = 1; says.style.flexShrink = 1; says.style.flexBasis = 0; says.style.marginRight = 16; says.style.justifyContent = Justify.Center;
        says.Add(PrefPage.Words(fm, PrefPlan.MatchRate));
        var about = Small(PrefPlan.MatchRateHelp, fm); about.AddToClassList(About); says.Add(about); row.Add(says);
        var page = PrefPlan.Choices(Display.MatchRate, Act);
        var host = new VisualElement(); host.style.width = page.W; host.style.height = page.H; host.style.flexShrink = 0;
        BlackBox.Made(Part);
        _view = new ClubView("olr-match-rate-view", Part, w => _do = w); host.Add(_view.Root); Tip.Font(fm, host); row.Add(host); ClubStage.Dress(row);
        Behind(by, row);
        _row = row; Draw(); while (_view.Busy) _view.Pump(4);
        Note($"frame rate put after Graphics Quality, {(Time.realtimeSinceStartup - _from) * 1000:0} ms after the window opened; now {Display.MatchRate.Now}");
        return true;
    }

    // ---- what came of the window ------------------------------------------------------------------------------------------------------

    private static void Look()
    {
        foreach (string c in Shades)
        {
            var l = _panel.Query<VisualElement>((string)null, c).ToList();
            for (int i = 0; i < l.Count; i++)
            {
                float a = l[i].resolvedStyle.backgroundColor.a;
                if (a > 0.02f) l[i].style.backgroundColor = new Color(0, 0, 0, 0);     // the sheet didn't take it off (matchday.uss)
                Note($"the shade over the match was {a:0.00}");
            }
        }
        var used = new List<string>(); var cols = _panel.Query<VisualElement>(PrefHelp.Column, (string)null).ToList();
        for (int i = 0; i < cols.Count; i++)
        {
            VisualElement view = cols[i]; int up = 0;
            while (view != null && up++ < 5 && view.TryCast<ScrollView>() == null) view = view.hierarchy.parent;
            used.Add($"{cols[i].worldBound.width:0} x {cols[i].worldBound.height:0} of {view?.worldBound.height ?? 0:0}");
        }
        Note($"columns: {string.Join(", ", used)}");
    }

    // ---- away -------------------------------------------------------------------------------------------------------------------------

    private static void Drop() { try { _view?.Dispose(); _row?.RemoveFromHierarchy(); } catch { } _view = null; _row = null; _do = null; }
    // FM's own row again
    private static void Leave() { Drop(); _rate = false; try { _panel?.RemoveFromClassList(Own); } catch { } }
    private static void Close() { Drop(); try { _note?.RemoveFromHierarchy(); } catch { } _note = null; _panel = null; }
}
