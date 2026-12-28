using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// 0.10.21: a log line for each opening of Tactics that says whether FM gave its players' ability on the pitch. The owner,
// 22 Dec 22:18, on 0.10.20: every marker read "Unknown" and the table's Tactic Ability was empty, after scouting and a
// save loaded again in the same session, with no error in the log. "Unknown" is FM's own text for a star rating it has no
// value for (tactic.PlayerContextTacticAbility). Where it shows, the same ask is made again four ways, so the log tells
// a value FM lost for the page from a tactic left over from before, and from FM having none at all. Reads only; nothing
// is asked while the abilities show.
internal static class TacticCheck
{
    private const string Ability = "PlayerContextTacticAbility", Page = "TacticalPlannerTool";
    private static readonly List<(Bindings.Key Key, Bindings.ValueChangedCallback Cb)> Handles = new();
    private static readonly List<string> Said = new();
    private static VisualElement _page;
    private static float _at = -1f, _endAt = -1f;
    private static int _lines, _opened, _saves;

    public static void NewSave() { _saves++; Drop(); _page = null; _at = -1f; }

    // from Fade's hook on FM opening a page
    public static void Opened(VisualElement e)
    {
        if (e == null || e.name != Page) return;
        _opened++;
        Drop();
        _page = e; _at = Time.realtimeSinceStartup + 2.5f;      // FM has the pitch filled well within that
    }

    public static void Tick(float now)
    {
        if (_endAt > 0f && now > _endAt) End();
        if (_at < 0f || now < _at) return;
        _at = -1f;
        var page = _page; _page = null;
        if (page?.panel == null || _lines >= 40) return;
        try { Look(page, now); } catch (Exception e) { Say("could not look: " + Settings.FirstLine(e.Message)); }
    }

    private static void Look(VisualElement page, float now)
    {
        int stars = 0, unknown = 0; VisualElement first = null;
        var all = page.Query<VisualElement>("Stars", (string)null).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            var s = all[i];
            if (s.worldBound.width < 1f || s.worldBound.height < 1f) continue;
            stars++;
            if (HasText(s, 0)) { unknown++; first ??= s; }
        }
        string head = $"opening {_opened}, {_saves} loading screens so far: {stars} markers, {unknown} without an ability";
        if (unknown == 0) { Say(head); return; }
        var at = Inner(first, 0) ?? first;
        var tactic = Fm.Context(at, "tactic", out var where, true);
        var scope = Fm.Scope(at, out var has, "tactic", "team", "human", "boolean", "position", "teamselectionindex", "person", "rolemask", "overviewmode");
        Say($"{head}; tactic from {where ?? "nowhere"}; the marker's place has: {has}");
        if (tactic == null) return;
        Said.Clear();
        Ask("the marker's tactic", tactic, Ability, scope);
        Ask("its rating in words", tactic, Ability + "RatingString", scope);
        Ask("its team", tactic, "Team.Name", scope);
        Fm.Once("game.GameCurrentManagerClubTeam", v =>
        {
            var team = v?.Get() == null ? null : Fm.Rewrap(v);
            if (team == null) { Said.Add("no team from FM"); return; }
            Ask("the team's tactic asked anew", team, "Tactic." + Ability, scope);
        });
        var man = Fm.Context(at, "person", out _, true);
        if (man != null) Ask("the player's own stars", man, "CurrentAbilityStarRange.MaxValue", scope);
        else Said.Add("no player at the marker");
        _endAt = now + 2f;
    }

    private static void Ask(string what, TypedValue from, string path, Bindings.Key scope)
    {
        int at = Said.Count; Said.Add(what + ": no answer");
        Handles.Add(Fm.Request(from, path, v =>
        {
            string s = null; try { s = v?.AsString(); } catch { }
            if (at < Said.Count) Said[at] = $"{what}: {(v == null ? "nothing" : Fm.Num(v)?.ToString() ?? (string.IsNullOrEmpty(s) ? Fm.Cls(v) + " without a value" : Fm.Text(s)))}";
        }, scope));
    }

    private static void End() { Say("asked again: " + string.Join("; ", Said)); Drop(); }
    private static void Drop() { _endAt = -1f; Fm.Release(Handles); Said.Clear(); }
    private static void Say(string s) { _lines++; Out.Line("tacticcheck: " + s); }

    // FM shows either stars or its word for none in a marker: a text drawn there is the word, in any language
    private static bool HasText(VisualElement e, int depth)
    {
        if (e.resolvedStyle.display == DisplayStyle.None || depth > 14) return false;
        var t = e.TryCast<TextElement>();
        if (t != null && t.worldBound.width > 1f && !string.IsNullOrWhiteSpace(t.text)) return true;
        for (int i = 0; i < e.hierarchy.childCount; i++) if (HasText(e.hierarchy[i], depth + 1)) return true;
        return false;
    }

    // the element whose place holds the marker's player and the star rating (FM's remapper under RatingVisible)
    private static VisualElement Inner(VisualElement e, int depth)
    {
        if (e.name == "highlight-swapping-player") return e;
        if (depth > 8) return null;
        for (int i = 0; i < e.hierarchy.childCount; i++) { var f = Inner(e.hierarchy[i], depth + 1); if (f != null) return f; }
        return null;
    }
}
