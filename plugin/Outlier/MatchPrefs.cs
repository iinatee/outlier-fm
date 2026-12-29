using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The settings behind the cog during a match (owner 26 Dec 2026, on 0.37: "They also don't let you change all of the mid-match settings, which they
// should. It also brings back the background darkening?", "The FPS setting is another one"). matchprefs.py sets FM's window out: the groups of Preferences
// in four columns, and no shade over the match. Here is what only the plugin can do:
//   - Outlier's own frame rate for matches in the row after Graphics Quality, in place of FM's, which has no effect while ours is on (FrameRate.cs),
//     and under it how finely a match is drawn (MatchGraphics.cs) and whether the dugout's advice pops up over it (MatchNow.Quieted);
//   - FM's words about the setting under the mouse in one place, as in Preferences (PrefHelp.cs);
//   - a look at what came of it, for the log: whether the shade is gone, and how much of each column's room is used.
// Not as expected: FM's own row stays, and its explanations are in the rows. Log: "matchprefs:".
internal static class MatchPrefs
{
    private const string Panel = "MatchPreferencesCard", Own = "olr-own-rate", After = "GraphicsQuality", Name = "olr-pref-name", About = "olr-pref-about", Row = "olr-pref-row", Part = "matchprefs", Act = "matchrate", Draws = "graphics", Says = "dugout";
    private const float GiveUp = 4;
    private static readonly string[] Shades = { "sicard-container-large", "sicard-container-standard-small" };

    private static VisualElement _panel, _row;                         // FM's window; our rows in it
    private static ClubView _view, _draws, _says;                      // the choices in them: the frame rate, how finely a match is drawn, and what the dugout says over it
    private static string _do;
    private static float _from, _next;
    private static int _drawn = -1, _notes, _faults;
    private static bool _off, _seen, _rate;                    // _rate: our row is wanted in this window

    private static void Note(string s) { if (_notes++ < 30) Out.Line("matchprefs: " + s); }

    // Fade's hook for every panel FM opens
    internal static void Opened(VisualElement panel)
    {
        if (panel?.name != Panel) return;
        PrefHelp.Opened(panel);
        Close();
        _panel = panel; _from = Time.realtimeSinceStartup; _next = 0; _seen = false;
        // at once, so that FM's row isn't seen first
        _rate = !_off && Settings.On("FrameRate") && !Settings.PartOff(Part); panel.EnableInClassList(Own, _rate);
    }

    internal static void Tick(float now)
    {
        if (_panel == null) return;
        try { Live(now); }
        catch (Exception e) { _off = ++_faults >= 3; Note($"{(_off ? "off for this session" : "fault")}: {Settings.FirstLine(e.Message)}"); Leave(); }
    }

    private static void Live(float now)
    {
        if (_panel.panel == null) { if (now - _from > 0.6f) Close(); return; }
        if (_do is { } what)
        {
            _do = null; var (set, name) = what.StartsWith(Act) ? (Display.MatchRate, "match frame rate ") : what.StartsWith(Says) ? (Display.Dugout, "dugout pop-ups ") : (Display.Graphics, "match graphics "); set.Choose(what[(what.IndexOf(':') + 1)..]);
            try { PrefPage.Store?.Invoke(); } catch (Exception e) { Note("not saved to outlier.cfg: " + Settings.FirstLine(e.Message)); }
            Note(name + set.Now);
        }
        if (_view != null) { if (_drawn != Drawn) Draw(); if (_view.Busy) _view.Pump(Idle.ForPage()); if (_draws?.Busy == true) _draws.Pump(Idle.ForPage()); if (_says?.Busy == true) _says.Pump(Idle.ForPage()); }
        if (now < _next) return;
        _next = now + (_seen && (_row != null || !_rate) ? 0.5f : 0.05f);
        if (_rate && _row?.panel == null && !Put() && now - _from > GiveUp) { Note("no Graphics Quality to stand after: FM's own Frame Rate stays"); Leave(); }
        if (!_seen && now - _from > 0.5f && _panel.worldBound.width > 0) { _seen = true; Look(); }
    }

    private static int Drawn => Theme.Version * 1000 + Display.Version;
    private static void Draw() { _drawn = Drawn; _view.Show(PrefPlan.Choices(Display.MatchRate, Act)); _draws?.Show(PrefPlan.Choices(Display.Graphics, Draws)); _says?.Show(PrefPlan.Choices(Display.Dugout, Says)); }

    // ---- the frame rate --------------------------------------------------------------------------------------------------------------

    // FM's row for Graphics Quality once it is laid out, and its name
    private static bool Found(out VisualElement by, out VisualElement like, out TextElement fm)
    {
        by = _panel.Q(After, (string)null); like = by?.Q((string)null, Row); fm = by?.Q((string)null, Name)?.TryCast<TextElement>();
        return like != null && fm != null && like.worldBound.width > 100;
    }

    private static void Behind(VisualElement by, VisualElement e) { var p = by.hierarchy.parent; p.hierarchy.Insert(p.hierarchy.IndexOf(by) + 1, e); }

    private static Label Small(string text, TextElement fm)
    {
        var t = new Label(text) { pickingMode = PickingMode.Ignore }; t.AddToClassList("body-sm"); t.AddToClassList("global-text-secondary"); t.style.whiteSpace = WhiteSpace.Normal; Tip.Font(fm, t); ClubStage.Dress(t); return t;
    }

    private static bool Put()
    {
        if (!Found(out var by, out var like, out var fm)) return false;
        Drop();
        var rows = new VisualElement { name = "olr-match-rows" }; rows.style.flexShrink = 0; rows.style.alignSelf = Align.Stretch;
        BlackBox.Made(Part);
        rows.Add(One("olr-match-rate", PrefPlan.MatchRate, PrefPlan.MatchRateHelp, Display.MatchRate, Act, like, fm, out _view));
        if (Settings.On("MatchGraphics")) rows.Add(One("olr-match-graphics", PrefPlan.Graphics, PrefPlan.GraphicsHelp, Display.Graphics, Draws, like, fm, out _draws));
        rows.Add(One("olr-match-dugout", PrefPlan.Dugout, PrefPlan.DugoutHelp, Display.Dugout, Says, like, fm, out _says));
        Behind(by, rows);
        _row = rows; Draw(); while (_view.Busy) _view.Pump(4); while (_draws?.Busy == true) _draws.Pump(4); while (_says.Busy) _says.Pump(4);
        Note($"frame rate put after Graphics Quality, {(Time.realtimeSinceStartup - _from) * 1000:0} ms after the window opened; now {Display.MatchRate.Now}, graphics {Display.Graphics.Now}, dugout pop-ups {Display.Dugout.Now}");
        return true;
    }

    private static VisualElement One(string id, string name, string help, Display.Setting set, string act, VisualElement like, TextElement fm, out ClubView view)
    {
        // a row as preferences.py makes FM's: the name, what is said about it, the choice at the right. PrefHelp lights it and reads both texts
        var row = new VisualElement { name = id }; row.AddToClassList(Row);
        var (s, r) = (row.style, like.resolvedStyle);
        s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.justifyContent = Justify.SpaceBetween; s.flexShrink = 0; s.alignSelf = Align.Stretch; s.minHeight = 38;
        s.marginLeft = r.marginLeft; s.marginRight = r.marginRight; s.paddingLeft = r.paddingLeft; s.paddingRight = r.paddingRight; s.paddingTop = r.paddingTop; s.paddingBottom = r.paddingBottom;
        s.borderTopWidth = r.borderTopWidth; s.borderTopColor = r.borderTopColor; s.borderLeftWidth = r.borderLeftWidth; s.borderLeftColor = new Color(0, 0, 0, 0);
        var says = new VisualElement(); says.style.flexGrow = 1; says.style.flexShrink = 1; says.style.flexBasis = 0; says.style.marginRight = 16; says.style.justifyContent = Justify.Center;
        says.Add(PrefPage.Words(fm, name));
        var about = Small(help, fm); about.AddToClassList(About); says.Add(about); row.Add(says);
        var page = PrefPlan.Choices(set, act);
        var host = new VisualElement(); host.style.width = page.W; host.style.height = page.H; host.style.flexShrink = 0;
        view = new ClubView(id + "-view", Part, w => _do = w); host.Add(view.Root); Tip.Font(fm, host); row.Add(host); ClubStage.Dress(row);
        return row;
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

    private static void Drop() { try { _view?.Dispose(); _draws?.Dispose(); _says?.Dispose(); _row?.RemoveFromHierarchy(); } catch { } _view = _draws = _says = null; _row = null; _do = null; }
    // FM's own row again
    private static void Leave() { Drop(); _rate = false; try { _panel?.RemoveFromClassList(Own); } catch { } }
    private static void Close() { Drop(); _panel = null; }
}
