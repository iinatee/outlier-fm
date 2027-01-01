using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;
using static Outlier.KeyFindings;

namespace Outlier;

// A player's Overview: the switch between the pros and cons and the player's hidden attributes (the owner 28 Dec 2026, "Build it as
// drawn"). At 21:9 it stands over the last column, at 16:9 in place of the heading over the profile chart, with the chart as its
// first part. Its places are playerpage.state's, empty and not shown: without the numbers the page is as it was.
// The numbers are FM's own answers, which it gives where the in-game editor may be used, and otherwise what PlayerMemory reads, once
// that has been found right: the attributes in sight are compared with FM's answers for the same player, every session anew, and one
// that differs ends it. The part last chosen is kept in outlier.cfg. [Views] HiddenAttributes.
internal static class HiddenView
{
    private const string BarName = "OlrHiddenBar", ListName = "OlrHidden", Icons = "OlrProsCons", Head = "OlrProfileHead", Under = "OlrProfileLine", Chart = "olr-pf-radar";
    // The switch isn't shown until there are numbers, and what isn't shown is never walked through: found by what stands beside it and is,
    // the icons at 21:9 and the heading over the chart at 16:9
    public static bool Wants(string nm) => nm is Icons or Head;

    internal static HiddenRule.Part Chosen;
    internal static Action<HiddenRule.Part> Store;
    internal static bool Checked;                      // what is read was right for this version of FM before now (outlier.cfg)
    internal static Action<bool> StoreChecked;

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string name);
    [DllImport("kernel32.dll")] private static extern bool ReadProcessMemory(IntPtr process, IntPtr at, byte[] into, IntPtr size, out IntPtr read);
    // Windows reads for us: an address with nothing at it is an answer, not a crash
    private static bool Look(long at, byte[] into) => ReadProcessMemory(new IntPtr(-1), new IntPtr(at), into, new IntPtr(into.Length), out var n) && n.ToInt64() == into.Length;

    private static VisualElement _bar, _list, _icons, _head, _under, _chart;
    private static bool _wide, _broken, _stood;
    private static TypedValue _player;
    private static ClubAsk _ask;
    private static int[] _fm, _values;
    private static PlayerMemory _read;
    private static int[] _least, _most;
    private static float _since, _next, _askedAt;
    private static bool _open;                         // answers are still waited for
    private static bool _picked;                       // a part was pressed: shown at the next tick, not from inside the button that goes with it
    private static int _drawnTheme, _drawnScale, _notes, _silent;
    private static string _drawnAs;
    private static bool _right, _wrong;                // what is read, this session
    private static readonly List<object> Keep = new();

    private static void Note(string s) { if (_notes++ < 16) Out.Line("hidden: " + s); }
    private static void Fault(Exception e)
    {
        _broken = true; Out.Line("hidden: off for this session: " + Hover.FirstLine(e.Message));
        try { Away(); } catch { }
        Drop();
    }

    // another save: another person has the same number, and the editor may be allowed there
    internal static void NewSave() { _silent = 0; if (_bar != null) { try { Away(); } catch { } _player = null; _next = 0f; } }

    public static void Notice(VisualElement e)
    {
        if (_broken) return;
        try
        {
            var col = e.hierarchy.parent; if (col == null) return;
            VisualElement Of(string name, string cls = null)
            {
                for (int i = 0; i < col.hierarchy.childCount; i++) { var c = col.hierarchy[i]; if (cls == null ? c.name == name : c.ClassListContains(cls)) return c; }
                return null;
            }
            // the other shape's column has the heading or the icons too, but no switch
            var bar = Of(BarName); if (bar == null || _bar != null && _bar.Pointer == bar.Pointer) return;
            Drop(); _list = Of(ListName); _icons = Of(Icons); _head = Of(Head); _under = Of(Under); _chart = Of(null, Chart);
            if (_list == null || _icons == null) { Note("its places aren't there"); return; }
            _wide = _chart == null; _bar = bar; _since = Time.realtimeSinceStartup; _next = 0f; _stood = false;
        }
        catch (Exception x) { Fault(x); }
    }

    private static void Drop() { _ask?.End(); _ask = null; _bar = _list = _icons = _head = _under = _chart = null; _player = null; _values = _fm = null; _read = null; _open = false; _drawnAs = null; Keep.Clear(); }

    public static void Tick(float now)
    {
        if (_bar == null || now < _next && !_open && !_picked) return;
        try
        {
            if (_bar.panel == null) { Drop(); return; }
            if (_picked) { _picked = false; if (_stood) { Bar(); Place(); } }
            if (now >= _next)
            {
                var p = Fm.Context(_bar, "player", out _) ?? Fm.Context(_bar, "person", out _);
                // the header's arrows lead to another player on the same page; until FM has put the first one there, every frame
                _next = p == null && now - _since < 1.5f ? now : now + 0.25f;
                if (p != null && (_player == null || !Same(p, _player))) { _player = p; Begin(now); }
            }
            if (_open) { _ask.Pump(Idle.ForPage()); Decide(now); }
            if (_values != null && _stood && (_drawnTheme != Theme.Version || _drawnScale != Scale.Version || _drawnAs != Display.Numbers.Now)) Draw();
        }
        catch (Exception e) { Fault(e); }
    }

    private static bool Same(TypedValue a, TypedValue b) { try { return a.Pointer == b.Pointer || a.Equals(b); } catch { return false; } }

    // ---- the numbers

    private static void Begin(float now)
    {
        _ask?.End(); _ask = new ClubAsk("hidden"); _values = null; _askedAt = now; _open = true;
        if (_stood) _list.style.visibility = Visibility.Hidden;       // the last player's
        _fm = new int[HiddenRule.Items.Length]; _least = new int[PlayerMemory.InSight.Length]; _most = new int[PlayerMemory.InSight.Length]; _read = null;
        if (!_wrong)
        {
            var (kind, no) = ClubAsk.Record(_player);
            if (kind != 1) (kind, no) = ClubAsk.Record(Fm.Context(_bar, "person", out _));
            string why = "not a person";
            if (kind == 1) _read = PlayerMemory.Of(Look, GetModuleHandleW("game_plugin.dll").ToInt64(), no, out why);
            if (_read == null) Note("nothing read: " + why);
        }
        // FM's answers: the numbers themselves, unless it had none for three players (no editor, or not in this save), and those to
        // compare with until they have been found right
        if (_silent < 3) for (int i = 0; i < _fm.Length; i++) { int k = i; _ask.Num(_player, HiddenRule.Items[k].Ask + ".AttributeMinValue", v => _fm[k] = HiddenRule.Value(v)); }
        if (_read != null && !_right)
            for (int i = 0; i < _least.Length; i++)
            {
                int k = i; string at = PlayerMemory.InSight[k].Ask;
                _ask.Num(_player, at + ".AttributeMinValue", v => _least[k] = HiddenRule.Value(v)); _ask.Num(_player, at + ".AttributeMaxValue", v => _most[k] = HiddenRule.Value(v));
            }
    }

    private static void Decide(float now)
    {
        // found right before, on this version of FM: at once. FM's answers are still compared
        if (_values == null && (_right || Checked) && _read != null) { _values = _read.Hidden; Stand(); }
        bool done = _ask.Settled(now, _ask.AllIn, 1.5f) || now - _askedAt > 2.5f;
        if (!done) return;
        _open = false;
        int said = _fm.Count(v => v > 0);
        if (said > 0) _silent = 0; else _silent++;
        if (_read != null)
        {
            var proof = HiddenRule.Prove(_least.Select((l, i) => (l, _most[i], _read.Seen[i])));
            // where FM says the hidden ones too, they are the best proof there is
            int same = 0; for (int i = 0; i < _fm.Length; i++) if (_fm[i] > 0) { if (_fm[i] == _read.Hidden[i]) same++; else proof = HiddenRule.Proof.Wrong; }
            if (said >= 5 && same == said) proof = HiddenRule.Proof.Right;
            string others = string.Join(", ", _least.Select((l, i) => l > 0 && l == _most[i] && l != _read.Seen[i] ? $"{PlayerMemory.InSight[i].Ask.Substring(9)} {_read.Seen[i]} for {l}" : null).Where(s => s != null));
            if (!_right || said > 0) Note($"read {_read.Hidden.Length}, FM says {said} of them, {same} the same; {_least.Where((l, i) => l > 0 && l == _most[i] && l == _read.Seen[i]).Count()} of {_least.Where((l, i) => l > 0 && l == _most[i]).Count()} in sight the same{(others == "" ? "" : ", not the same: " + others)}: {proof}");
            if (proof == HiddenRule.Proof.Wrong) { _wrong = true; _right = false; _read = null; _values = null; Set(false); Note("what is read isn't what FM says: not used"); }
            else if (proof == HiddenRule.Proof.Right && !_right) { _right = true; Set(true); }
        }
        var all = HiddenRule.Both(_fm, _read != null && (_right || Checked) ? _read.Hidden : null);
        _ask.End();
        if (!HiddenRule.Whole(all)) { _values = null; Away(); return; }
        if (_stood && _values != null && all.SequenceEqual(_values)) return;
        _values = all; Stand();
    }

    private static void Set(bool ok) { if (Checked == ok) return; Checked = ok; StoreChecked?.Invoke(ok); }

    // ---- the page

    private static void Show(VisualElement e, bool on) { if (e != null) e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

    // no numbers: as the page is without us
    private static void Away()
    {
        _stood = false; if (_bar == null) return;
        Show(_bar, false); Show(_list, false); Show(_icons, _wide); Show(_head, true); Show(_under, true); Show(_chart, true);
    }

    private static void Stand()
    {
        Draw(); _list.style.visibility = Visibility.Visible; Show(_bar, true); Show(_head, false); Show(_under, false); Place();
        if (!_stood) { _stood = true; Note($"{(_wide ? "beside" : "over")} the profile, on {HiddenRule.Word(Chosen)}"); }
    }

    private static void Place()
    {
        var on = HiddenRule.On(Chosen, _wide);
        Show(_list, on == HiddenRule.Part.Hidden); Show(_icons, on == HiddenRule.Part.Pros || _wide && on == HiddenRule.Part.Start); Show(_chart, on == HiddenRule.Part.Start);
    }

    private static void Pick(HiddenRule.Part p)
    {
        if (_bar == null || HiddenRule.On(Chosen, _wide) == p) return;
        try { Chosen = p; _picked = true; Store?.Invoke(p); } catch (Exception e) { Fault(e); }
    }

    private static void Draw() { _drawnTheme = Theme.Version; _drawnScale = Scale.Version; _drawnAs = Display.Numbers.Now; Bar(); List(); }

    private static void Bar()
    {
        _bar.Clear(); Lent.Over(Keep);
        var parts = HiddenRule.Parts(_wide); var on = HiddenRule.On(Chosen, _wide);
        for (int i = 0; i < parts.Length; i++)
        {
            var (name, of) = parts[i]; bool lit = of == on;
            var b = ChipButton(_bar, name, lit, () => Pick(of), Keep); var s = b.style;
            s.height = 27; s.fontSize = 13; s.marginLeft = i == 0 ? 0 : -1; s.flexGrow = 1; s.flexShrink = 1; s.paddingLeft = s.paddingRight = 4; s.minWidth = 0; s.whiteSpace = WhiteSpace.NoWrap;
            s.borderTopLeftRadius = s.borderBottomLeftRadius = i == 0 ? 4 : 0; s.borderTopRightRadius = s.borderBottomRightRadius = i == parts.Length - 1 ? 4 : 0;
        }
    }

    private static void List()
    {
        _list.Clear();
        bool box = Display.Numbers.Is("box"); float size = _wide ? 14f : 13f;
        // at 16:9 "Important matches" needs more than half of the 326
        var left = Half(0f, _wide ? 1f : 146f); var right = Half(_wide ? 16f : 12f, _wide ? 1f : 168f);
        VisualElement Half(float gap, float share)
        {
            var h = new VisualElement { pickingMode = PickingMode.Ignore }; var s = h.style;
            s.flexGrow = share; s.flexShrink = 1; s.flexBasis = 0; s.minWidth = 0; s.marginLeft = gap; _list.Add(h); return h;
        }
        for (int i = 0; i < HiddenRule.Items.Length; i++)
        {
            var item = HiddenRule.Items[i]; int v = _values[i]; bool first = i < HiddenRule.Person; var ink = Hex(Scale.Attr(HiddenRule.Shade(item, v)));
            var row = new VisualElement(); var s = row.style;
            s.flexDirection = FlexDirection.Row; s.alignItems = Align.Center; s.height = HiddenRule.RowH; s.flexShrink = 0; s.paddingLeft = 6; s.paddingRight = 4;
            if ((first ? i : i - HiddenRule.Person) % 2 == 1) { s.backgroundColor = Hex(Olr.Bar); Radius(row, 3); }
            var name = Lbl(row, item.Name, size, Text); name.style.flexGrow = 1; name.style.flexShrink = 1; name.style.minWidth = 0; name.style.whiteSpace = WhiteSpace.NoWrap;
            var n = Lbl(row, v.ToString(Sheet.Inv), size + 1f, box ? Hex(Olr.OnFill) : ink, true); n.style.width = 24; n.style.flexShrink = 0; n.style.unityTextAlign = box ? TextAnchor.MiddleCenter : TextAnchor.MiddleRight;
            if (box) { n.style.height = HiddenRule.RowH - 2f; n.style.backgroundColor = ink; Radius(n, 3); }
            (first ? left : right).Add(row);
            int k = i; Tip.Add(row, (_, _) => new Tip.Info { Rest = item.Name, Title = item.Name, Note = item.Means, Accent = ink, Below = row.worldBound });
        }
        var note = new VisualElement { pickingMode = PickingMode.Ignore }; var ns = note.style;
        ns.flexDirection = FlexDirection.Row; ns.alignItems = Align.FlexStart; ns.marginTop = _wide ? 8 : 5; ns.paddingLeft = 4; ns.flexShrink = 0; right.Add(note);
        var mark = new VisualElement { pickingMode = PickingMode.Ignore }; var ms = mark.style;
        ms.width = ms.height = 15; ms.flexShrink = 0; ms.marginRight = _wide ? 7 : 5; ms.marginTop = 1; ms.alignItems = Align.Center; ms.justifyContent = Justify.Center; Border(mark, 1, Hex(Olr.Amber)); Radius(mark, 7.5f); note.Add(mark);
        var letter = Lbl(mark, "i", 11, Hex(Olr.Amber), true); letter.style.unityTextAlign = TextAnchor.MiddleCenter;
        var says = Lbl(note, HiddenRule.Note, 12, Hex(Olr.Amber)); says.style.whiteSpace = WhiteSpace.Normal; says.style.flexShrink = 1; says.style.flexGrow = 1; says.style.minWidth = 0;
    }
}
