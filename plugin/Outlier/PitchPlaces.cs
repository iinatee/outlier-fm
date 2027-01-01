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
// the formation, the size of the pitch and dragging stay FM's, and nothing is worked out in the frames between. When a role
// changes, that marker and any that make room for it glide to their new places: a transform, no layout.
internal static class PitchPlaces
{
    // FM's names for what a place knows, as its code has them
    private const uint Position = 0x506F7369, Role = 0x65426F78, RoleWith = 0x6D725820, RoleWithout = 0x636F4947;
    private const int Most = 40, Lines = 12;

    private sealed class One
    {
        public FMPitchIndicator Slot; public int Index; public IntPtr Steps; public int Was;
        public (float Side, float Up) Want; public float BaseX, BaseY;
    }
    private sealed class Seen { public (float Side, float Up) Want; public float X, Y, Dx, Dy, Gone; }     // Gone: since when the place has nobody
    private sealed class Move { public FMPitchIndicator Slot; public float X, Y, OffX, OffY, VX, VY, Way, Took, Slow, Step; public int Frames; }     // X, Y: FM's own; from Way on for the log

    private static readonly List<One> Now = new();
    private static readonly PlaceRule.Mark[] Marks = new PlaceRule.Mark[Most];
    private static readonly Dictionary<IntPtr, Seen> Known = new();
    private static readonly List<Move> Moves = new();
    private static readonly Dictionary<IntPtr, (float W, float H, float Tall)> Sizes = new();     // of a pitch, and of its markers
    private static readonly float[] High = new float[Most];
    private static int _errors, _said, _changes, _ends, _offset = -1, _size;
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

    public static void NewSave() { Now.Clear(); Known.Clear(); Moves.Clear(); Sizes.Clear(); }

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
            bool with = __instance.m_inPossession; float now = Time.realtimeSinceStartup;
            for (int i = 0, n = all.Length; i < n && Now.Count < Most; i++)
            {
                var p = all[i]; var slot = p?._PitchIndicatorSlot_k__BackingField; if (slot == null) continue;
                Known.TryGetValue(slot.Pointer, out var k);
                var data = p._Data_k__BackingField;
                if (data == null) { if (k is { Gone: 0f }) k.Gone = now; continue; }
                // between two of FM's answers a place can have its player but not his roles yet: he stays where he is
                if (!Read(data, with, out var want)) { if (k is not { Gone: 0f }) continue; want = k.Want; }
                var at = Steps(all.Pointer, i, (int)p._VerticalPositionAdjustment_k__BackingField);
                if (at != IntPtr.Zero) Now.Add(new One { Slot = slot, Index = i, Steps = at, Was = Int(at), Want = want });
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
            for (int i = 0; i < n; i++) High[i] = __instance.GetCardSize(Now[i].Index, new Rect(0f, 0f, column, row)).y * PlaceRule.Tight;
            Sizes.TryGetValue(__instance.Pointer, out var was); if (Sizes.Count > 60) Sizes.Clear();
            float wide = column * 0.975f, tall = PlaceRule.Steady(was.Tall, High, n);      // 88 of 90 on Tactics
            bool other = false; foreach (var o in Now) other |= Known.TryGetValue(o.Slot.Pointer, out var k) && k.Gone <= 0f && k.Want != o.Want;
            bool may = PlaceRule.Glides(was, (pitch.width, pitch.height, tall), other); Sizes[__instance.Pointer] = (pitch.width, pitch.height, tall);
            for (int i = 0; i < n; i++)
            {
                var o = Now[i]; var s = o.Slot.style;
                float w = Len(s.width, o.Slot.layout.width, column), h = Len(s.height, o.Slot.layout.height, row);
                o.BaseX = s.left.value.value; o.BaseY = s.top.value.value;
                float x = o.BaseX + w / 2f, y = o.BaseY + h / 2f;
                float dx = o.Want.Side * step * PlaceRule.Half(x, pitch.x + pitch.width / 2f, column), dy = -o.Want.Up * step;
                Marks[i] = new PlaceRule.Mark
                {
                    X = x, Y = y, W = wide, H = tall, Dx = PlaceRule.Within(x, wide / 2f, dx, pitch.x, pitch.xMax, 0f),
                    Dy = PlaceRule.Within(y, tall / 2f, dy, pitch.y, pitch.yMax, Math.Abs(dy) / PlaceRule.Up),
                };
            }
            PlaceRule.Settle(Marks, n);
            float now = Time.realtimeSinceStartup; int glides = 0; float far = 0f;
            for (int i = 0; i < n; i++)
            {
                var o = Now[i]; var m = Marks[i];
                if (!float.IsFinite(m.Dx) || !float.IsFinite(m.Dy)) continue;
                if (m.Dx != 0f) o.Slot.style.left = o.BaseX + m.Dx;
                if (m.Dy != 0f) o.Slot.style.top = o.BaseY + m.Dy;
                float went = Remember(o, m, now, may); if (went > 0f) { glides++; far = Math.Max(far, went); }
            }
            if (glides > 0 && _changes++ < 20) Out.Line($"pitchplaces: a change: {glides} markers glide, the longest way {far:0}; the frame before took {Time.unscaledDeltaTime * 1000f:0} ms");
            if (_said < Lines) { _said++; Say(n, pitch, step, t0); }
        }
        catch (Exception e) { Fault(e); }
        finally { Now.Clear(); }
    }

    private static bool Read(DynamicReference data, bool with, out (float, float) want)
    {
        want = default;
        var of = FMPositionHelper.PosMaskToPosID((PlayingDataFlags.PositionMask)(Value(data, Position) ?? 0));
        if (Value(data, Role) is { } one) { want = Steps(with, one, of); return true; }
        if (Value(data, RoleWith) is not { } a || Value(data, RoleWithout) is not { } b) return false;
        want = PlaceRule.Both(Steps(true, a, of), Steps(false, b, of)); return true;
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

    // Another way to go from the same place of the formation: glide there, and say how far. Everything else (a page opened, a formation
    // changed, a player put on an empty place) is at its place at once
    private static float Remember(One o, PlaceRule.Mark m, float now, bool may)
    {
        IntPtr id = o.Slot.Pointer; float way = 0f;
        bool here = Known.TryGetValue(id, out var k) && !(k.Gone > 0f && now - k.Gone > 0.5f) && Math.Abs(k.X - o.BaseX) < 1f && Math.Abs(k.Y - o.BaseY) < 1f;
        if (k == null) { if (Known.Count > 200) Known.Clear(); Known[id] = k = new Seen(); }
        float dx = k.Dx - m.Dx, dy = k.Dy - m.Dy; var under = Moves.Find(v => v.Slot.Pointer == id);
        if (_glide && may && here && Math.Abs(dx) + Math.Abs(dy) > 0.3f && o.Slot.panel != null)
        {
            way = Math.Abs(dx) + Math.Abs(dy);
            if (under == null)
            {
                var own = o.Slot.resolvedStyle.translate;       // none, unless FM's style has one
                Moves.Add(under = new Move { Slot = o.Slot, X = own.x, Y = own.y });
            }
            under.OffX += dx; under.OffY += dy; under.Way = Math.Max(under.Way, way);        // on from where it is seen, at the speed it has
            Set(under);
        }
        else if (!here && under != null) under.OffX = under.OffY = under.VX = under.VY = 0f;       // another formation: the glide under way ends
        k.Want = o.Want; k.X = o.BaseX; k.Y = o.BaseY; k.Dx = m.Dx; k.Dy = m.Dy; k.Gone = 0f;
        return way;
    }

    internal static bool Moving => Moves.Count > 0;
    // In every frame, also between two beats. By the frame's own length: the clock at the moment this runs comes a little earlier or later in
    // each frame, which at 180 a second made the steps uneven
    public static void Tick(float now)
    {
        if (Moves.Count == 0) return;
        float real = Time.unscaledDeltaTime, frame = Beat.Step / Display.Pace;
        for (int i = Moves.Count - 1; i >= 0; i--)
        {
            var m = Moves[i];
            try
            {
                float x = m.OffX, y = m.OffY;
                PlaceRule.Glide(ref m.OffX, ref m.VX, frame); PlaceRule.Glide(ref m.OffY, ref m.VY, frame);
                // the first frame is the one in which FM changed the role: its length is no part of what is seen moving
                if (m.Frames++ > 0) { m.Took += real; m.Slow = Math.Max(m.Slow, real); }
                m.Step = Math.Max(m.Step, Math.Abs(m.OffX - x) + Math.Abs(m.OffY - y));
                if (m.Slot.panel != null && !(PlaceRule.There(m.OffX, m.VX) && PlaceRule.There(m.OffY, m.VY))) { Set(m); continue; }
                m.Slot.style.translate = StyleKeyword.Null; Moves.RemoveAt(i);
                if (m.Frames > 1 && _ends++ < 20) Out.Line($"pitchplaces: a glide of {m.Way:0} ended: {m.Frames} frames in {m.Took * 1000f:0} ms, the slowest {m.Slow * 1000f:0} ms, the longest step {m.Step:0.0}");
            }
            catch (Exception e) { Moves.RemoveAt(i); Fault(e); }
        }
    }

    private static void Set(Move m) => m.Slot.style.translate = new StyleTranslate(new Translate(new Length(m.X + m.OffX), new Length(m.Y + m.OffY)));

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
