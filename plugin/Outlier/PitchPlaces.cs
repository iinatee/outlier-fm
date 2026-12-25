using System;
using System.Collections.Generic;
using FM.UI;
using HarmonyLib;
using Il2CppInterop.Runtime;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The places of the markers on the tactics pitches by what a role means (PlaceRule.cs says where and why).
//
// FM's pitch (FMTacticsPanel) keeps for every place how many steps up the role goes (VerticalPositionAdjustment) and works all places out
// in one go, SetPitchSlotsToPositions, when a player, a role or a marker's size changes. Before that runs, the steps are set to none
// here, so FM puts every marker on its place in the formation; after it, each is moved from there, and FM's own steps are put back. So
// the formation, the size of the pitch and dragging stay FM's, and nothing is worked out in the frames between. A marker whose role
// has just changed glides to its new place: a transform, no layout.
internal static class PitchPlaces
{
    // FM's names for what a place knows, as its code has them
    private const uint Position = 0x506F7369, Role = 0x65426F78, RoleWith = 0x6D725820, RoleWithout = 0x636F4947;
    private const int Most = 40, Lines = 12;

    private sealed class One
    {
        public FMPitchIndicator Slot; public int Index; public IntPtr Steps; public int Was;
        public (float Side, float Up) Want; public ulong Key; public float BaseX, BaseY;
    }
    private sealed class Seen { public ulong Key; public float X, Y, Dx, Dy; }
    private sealed class Move { public FMPitchIndicator Slot; public float X, Y, FromX, FromY, At; }

    private static readonly List<One> Now = new();
    private static readonly PlaceRule.Mark[] Marks = new PlaceRule.Mark[Most];
    private static readonly Dictionary<IntPtr, Seen> Known = new();
    private static readonly List<Move> Moves = new();
    private static int _errors, _said, _offset = -1, _size;
    private static bool _glide => Fade.Enabled;

    public static void Install(Harmony h)
    {
        IntPtr place = Il2CppClassPointerStore<FMTacticsPanel.PositionInfo>.NativeClassPtr;
        IntPtr field = IL2CPP.GetIl2CppField(place, "<VerticalPositionAdjustment>k__BackingField");
        uint align = 0;
        _size = place == IntPtr.Zero ? 0 : IL2CPP.il2cpp_class_value_size(place, ref align);
        if (field == IntPtr.Zero || _size <= 0) throw new Exception("FM's places are not as they were");
        _offset = (int)IL2CPP.il2cpp_field_get_offset(field) - 2 * IntPtr.Size;      // FM counts the head of an object, which an entry of a list hasn't got
        if (_offset < 0 || _offset + 4 > _size) throw new Exception("FM's places are not as they were");
        h.Patch(AccessTools.Method(typeof(FMTacticsPanel), nameof(FMTacticsPanel.SetPitchSlotsToPositions)),
            prefix: new HarmonyMethod(typeof(PitchPlaces), nameof(Before)), postfix: new HarmonyMethod(typeof(PitchPlaces), nameof(After)));
    }

    public static void NewSave() { Now.Clear(); Known.Clear(); Moves.Clear(); }

    private static void Before(FMTacticsPanel __instance)
    {
        Now.Clear();
        if (_errors > 5) return;
        try
        {
            // only the pitches where FM moves markers for their roles, seen from above and upright, as on Tactics
            if (!__instance.AllowRoleAdjustments || __instance.FlipPositions || __instance.IsDrawnInPerspective
                || __instance.Orientation != PitchDrawing.PitchOrientation.Vertical || __instance.LayoutMode != FMTacticsPanel.PitchLayoutMode.Positional) return;
            var all = __instance.m_positions; if (all == null) return;
            bool with = __instance.m_inPossession;
            for (int i = 0, n = all.Length; i < n && Now.Count < Most; i++)
            {
                var p = all[i]; var slot = p?._PitchIndicatorSlot_k__BackingField; var data = p?._Data_k__BackingField;
                if (slot == null || data == null) continue;
                if (Read(data, with, out var want, out ulong key) && Steps(all.Pointer, i, (int)p._VerticalPositionAdjustment_k__BackingField) is var at && at != IntPtr.Zero)
                    Now.Add(new One { Slot = slot, Index = i, Steps = at, Was = Int(at), Want = want, Key = key });
            }
            foreach (var o in Now) Put(o.Steps, 0);
        }
        catch (Exception e) { Back(); Now.Clear(); Fault(e); }
    }

    private static void After(FMTacticsPanel __instance)
    {
        if (Now.Count == 0) return;
        try
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Back();
            Rect pitch = __instance.GetOutlineForAbsoluteChildren();
            if (!(pitch.width > 0f) || !(pitch.height > 0f)) return;
            float step = pitch.height / 90f, column = pitch.width / 5f, row = pitch.height / 6f; int n = Now.Count;
            for (int i = 0; i < n; i++)
            {
                var o = Now[i]; var s = o.Slot.style;
                float w = Len(s.width, o.Slot.layout.width, column), h = Len(s.height, o.Slot.layout.height, row);
                o.BaseX = s.left.value.value; o.BaseY = s.top.value.value;
                Vector2 card = __instance.GetCardSize(o.Index, new Rect(o.BaseX, o.BaseY, w, h));
                float x = o.BaseX + w / 2f, y = o.BaseY + h / 2f, wide = PlaceRule.Wide(card.x, column), tall = card.y * PlaceRule.Tight;
                float dx = o.Want.Side * step * PlaceRule.Half(x, pitch.x + pitch.width / 2f, column), dy = -o.Want.Up * step;
                Marks[i] = new PlaceRule.Mark
                {
                    X = x, Y = y, W = wide, H = tall, Dx = PlaceRule.Within(x, wide / 2f, dx, pitch.x, pitch.xMax, 0f),
                    Dy = PlaceRule.Within(y, tall / 2f, dy, pitch.y, pitch.yMax, Math.Abs(dy) / PlaceRule.Up),
                };
            }
            PlaceRule.Settle(Marks, n);
            float now = Time.realtimeSinceStartup;
            for (int i = 0; i < n; i++)
            {
                var o = Now[i]; var m = Marks[i];
                if (!float.IsFinite(m.Dx) || !float.IsFinite(m.Dy)) continue;
                if (m.Dx != 0f) o.Slot.style.left = o.BaseX + m.Dx;
                if (m.Dy != 0f) o.Slot.style.top = o.BaseY + m.Dy;
                Remember(o, m, now);
            }
            if (_said < Lines) { _said++; Say(n, pitch, step, t0); }
        }
        catch (Exception e) { Fault(e); }
        finally { Now.Clear(); }
    }

    private static bool Read(DynamicReference data, bool with, out (float, float) want, out ulong key)
    {
        want = default; key = 0;
        var of = FMPositionHelper.PosMaskToPosID((PlayingDataFlags.PositionMask)(Value(data, Position) ?? 0));
        if (Value(data, Role) is { } one) { want = Steps(with, one, of); key = one; return true; }
        if (Value(data, RoleWith) is not { } a || Value(data, RoleWithout) is not { } b) return false;
        want = PlaceRule.Both(Steps(true, a, of), Steps(false, b, of)); key = a * 31 + b; return true;
    }

    private static (float Side, float Up) Steps(bool with, ulong role, FMPositionHelper.PositionID at) => PlaceRule.Of(with, role,
        with ? (int)FMPositionHelper.GetVerticalAdjustment((InPossessionRole)role, at) : (int)FMPositionHelper.GetVerticalAdjustment((OutOfPossessionRole)role));

    // a role is one bit, a position a few low ones: exact in a double
    private static ulong? Value(DynamicReference data, uint name)
        => data.ContainsKey(name) && Fm.Num(data[name]) is { } v && v >= 0 && v < 9e18 ? (ulong)v : null;

    private static float Len(StyleLength s, float laid, float else_) => s.keyword == StyleKeyword.Undefined && s.value.unit == LengthUnit.Pixel && s.value.value > 0f ? s.value.value : laid > 0f ? laid : else_;

    // FM's number in its own list of places: used only where it reads the same as the place FM hands out
    private static IntPtr Steps(IntPtr list, int i, int same)
    {
        IntPtr at = list + 4 * IntPtr.Size + i * _size + _offset;
        return Int(at) == same ? at : IntPtr.Zero;
    }
    private static unsafe int Int(IntPtr at) => *(int*)at;
    private static unsafe void Put(IntPtr at, int v) => *(int*)at = v;
    private static void Back() { foreach (var o in Now) Put(o.Steps, o.Was); }

    // Another role on the same place of the formation: glide there. Everything else (a page opened, a formation changed) is at its place at once
    private static void Remember(One o, PlaceRule.Mark m, float now)
    {
        IntPtr id = o.Slot.Pointer;
        if (!Known.TryGetValue(id, out var k)) { if (Known.Count > 200) Known.Clear(); Known[id] = k = new Seen(); }
        bool other = k.Key != 0 && k.Key != o.Key && Math.Abs(k.X - o.BaseX) < 1f && Math.Abs(k.Y - o.BaseY) < 1f;
        float dx = k.Dx - m.Dx, dy = k.Dy - m.Dy;
        if (_glide && other && Math.Abs(dx) + Math.Abs(dy) > 1f && o.Slot.panel != null)
        {
            var under = Moves.Find(v => v.Slot.Pointer == id); float x, y;
            if (under == null) { var own = o.Slot.resolvedStyle.translate; x = own.x; y = own.y; }       // none, unless FM's style has one
            else { x = under.X; y = under.Y; float left = PlaceRule.Left(now - under.At); dx += under.FromX * left; dy += under.FromY * left; Moves.Remove(under); }
            var move = new Move { Slot = o.Slot, X = x, Y = y, FromX = dx, FromY = dy, At = now };
            Moves.Add(move); Set(move, 1f);
        }
        k.Key = o.Key; k.X = o.BaseX; k.Y = o.BaseY; k.Dx = m.Dx; k.Dy = m.Dy;
    }

    internal static bool Moving => Moves.Count > 0;
    public static void Tick(float now)
    {
        for (int i = Moves.Count - 1; i >= 0; i--)
        {
            var m = Moves[i];
            try
            {
                float left = m.Slot.panel == null ? 0f : PlaceRule.Left(now - m.At);
                if (left > 0f) { Set(m, left); continue; }
                m.Slot.style.translate = StyleKeyword.Null; Moves.RemoveAt(i);
            }
            catch (Exception e) { Moves.RemoveAt(i); Fault(e); }
        }
    }

    private static void Set(Move m, float left) => m.Slot.style.translate = new StyleTranslate(new Translate(new Length(m.X + m.FromX * left), new Length(m.Y + m.FromY * left)));

    // The proof in the log: each marker's size, what its role asks for and what it got, in FM's units
    private static void Say(int n, Rect pitch, float step, long t0)
    {
        double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
        var s = new System.Text.StringBuilder($"pitchplaces: {n} markers on {pitch.width:0} x {pitch.height:0}, {ms:0.00} ms; steps wanted (side, up) and dots moved (right, down):");
        for (int i = 0; i < n; i++) s.Append($" [{Now[i].Want.Side:0.#}, {Now[i].Want.Up:0.#}: {Marks[i].Dx:0}, {Marks[i].Dy:0}]");
        if (n > 0) s.Append($"; a marker is {Marks[0].W:0.0} x {Marks[0].H:0.0}");
        Out.Line(s.ToString());
    }

    private static void Fault(Exception e) { if (_errors++ < 3) Out.Line("pitchplaces: " + Settings.FirstLine(e.Message)); }
}
