using System;
using UnityEngine.UIElements;

namespace Outlier;

// Squad Planner, Position view (0.7.85, from the 0.7.82 run): under the position table the skin puts the First XI check
// and the squad's position issues side by side (ultrawide_port.py: #CtrlPlannerPlan, #CtrlPlannerIssues, 280 units
// wide). With no issues the column held FM's heading and one line over about 314 empty units. Now, while FM shows its
// no-issues line (and not its list), the column steps aside: the First XI table takes the whole width and its title
// carries FM's heading ("First XI: Role Fit and Form · No position issues"). When FM lists issues, the column is back.
// Code review: looked at every frame for a second after the screen opens (the column showed for up to 0.3 s first), and
// a column stepped aside is put back before its elements are let go (FM may show them again).
internal static class Planner
{
    private static VisualElement _box, _has, _none, _plan;
    private static TextElement _title, _heading;
    private static string _base;
    private static bool _collapsed;
    private static int _noneLooks;
    private static float _next, _fastUntil;
    private static int _notes;

    private static void Note(string s) { if (_notes++ < 20) Out.Line("planner: " + s); }

    public static void Slot(VisualElement box)
    {
        if (box == null || (_box != null && _box.Pointer == box.Pointer)) return;
        Forget();
        _box = box;
        _has = box.Q("SIVisible-HasPositionIssues", (string)null);
        _none = box.Q("SIVisible-NoPositionIssues", (string)null);
        _heading = box.Q(null, "olr-planner-issues__title")?.TryCast<TextElement>();
        _plan = box.hierarchy.parent?.Q("CtrlPlannerPlan", (string)null);
        _title = _plan?.Q(null, "olr-planner-plan__title")?.TryCast<TextElement>();
        _base = _title?.text;
        _next = 0;
        _fastUntil = UnityEngine.Time.realtimeSinceStartup + 1f;
        if (_none == null || _title == null || string.IsNullOrEmpty(_base)) Note($"issues column found without its parts (no-issues line {_none != null}, title {_title != null})");
    }

    private static void Forget()
    {
        if (_collapsed) { try { Back(); } catch { } }
        _box = _has = _none = _plan = null;
        _title = _heading = null;
        _base = null; _collapsed = false; _noneLooks = 0;
    }

    public static void Tick(float now)
    {
        if (_box == null || now < _next) return;
        _next = now < _fastUntil ? 0f : now + 0.3f;
        if (_box.panel == null) { Forget(); return; }
        if (_none == null || _title == null || string.IsNullOrEmpty(_base)) return;
        bool none = _none.resolvedStyle.display == DisplayStyle.Flex && (_has == null || _has.resolvedStyle.display == DisplayStyle.None);
        // stepped aside once the no-issues line has shown in two looks running (FM binds its two lines one at a time)
        _noneLooks = none ? _noneLooks + 1 : 0;
        if (none && !_collapsed && _noneLooks < 2) return;
        if (none == _collapsed) return;
        _collapsed = none;
        if (none)
        {
            string head = _heading?.text?.Trim();
            _box.style.display = DisplayStyle.None;
            if (_plan != null) _plan.style.marginRight = 0;
            _title.text = _base + "  ·  " + (string.IsNullOrEmpty(head) ? "No position issues" : head);
            Note($"no position issues: the column steps aside, title '{_title.text}'");
        }
        else
        {
            Back();
            Note("position issues listed: the column is back");
        }
    }

    private static void Back()
    {
        _box.style.display = StyleKeyword.Null;
        if (_plan != null) _plan.style.marginRight = StyleKeyword.Null;
        if (_title != null && _base != null) _title.text = _base;
    }
}
