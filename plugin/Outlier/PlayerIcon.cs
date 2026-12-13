using System;
using System.Collections.Generic;
using SI.Bindable;
using SI.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// FM's own player hover icon (the person icon beside names in the Tactics and Squad tables) for names in
// Outlier's tables (Nathan 13 Dec 22:13: "I want a player hover pop up in the data hub key findings. The
// same icon found on the tactics and squad page").
//
// The icon is FM's template PlayerReportPreviewTooltip (BindingExpect, parameter "binding" = the
// player), cloned from FM's asset by its GUID and bound through a small binding root of ours whose
// "binding" node holds the player. Hovering it opens FM's player card exactly as on FM's screens (and the
// card gets Outlier's data strip from Hover.cs as usual). One icon per player, reused across rebuilds.
// If the template can't be loaded or doesn't bind, no icon is shown (checked a second after building).
internal static class PlayerIcon
{
    private const string Guid = "227dd12a280d2244c9ec015a4064c3a1";   // PlayerReportPreviewTooltip
    private static VisualTreeAsset _vta;
    private static bool _failed, _checked;
    private static float _checkAt;
    private static int _seq, _notes;
    private static readonly List<object> Keep = new();
    private static readonly Dictionary<IntPtr, BindingRoot> Icons = new();

    public static VisualElement For(VisualElement parent, Il2CppSystem.Object player)
    {
        if (_failed || player == null || parent == null) return null;
        try
        {
            if (Icons.TryGetValue(player.Pointer, out var have) && have != null)
            {
                have.RemoveFromHierarchy();
                parent.Add(have);
                return have;
            }
            if (_vta == null)
            {
                // By reflection: the extension class's other overloads name Addressables types, which this
                // build doesn't reference (the game has them at run time).
                System.Reflection.MethodInfo load = null;
                foreach (var m in typeof(SI.Core.VisualTreeAssetExtensions).GetMethods())
                {
                    if (m.Name != "LoadVisualTreeAsset") continue;
                    var ps = m.GetParameters();
                    if (ps.Length == 2 && ps[0].ParameterType == typeof(string)) { load = m; break; }
                }
                if (load == null) { _failed = true; Out.Line("playericon: no LoadVisualTreeAsset(string, out handle)"); return null; }
                var args = new object[] { Guid, null };
                _vta = load.Invoke(null, args) as VisualTreeAsset;
                Keep.Add(args[1]);
                if (_vta == null) { _failed = true; Out.Line("playericon: FM's icon template did not load"); return null; }
                Out.Line("playericon: FM's player icon template loaded");
            }
            var root = new BindingRoot { name = "olr-player-icon" };
            var s = root.style;
            s.width = 22; s.height = 22; s.flexShrink = 0; s.marginRight = 8;
            s.alignItems = Align.Center; s.justifyContent = Justify.Center;
            var span = Fm.Span("olrplayericon" + (++_seq));
            var key = Fm.B.Create(ref span);
            var bspan = Fm.Span("binding");
            Fm.B.Set(ref key, ref bspan, Fm.AsTyped(player));
            root.Bind(ref key);
            _vta.CloneTree(root);
            parent.Add(root);
            Icons[player.Pointer] = root;
            Keep.Add(player);
            if (!_checked) _checkAt = Time.realtimeSinceStartup + 1.5f;
            return root;
        }
        catch (Exception e)
        {
            _failed = true;
            Out.Line("playericon: " + e.GetType().Name + ": " + e.Message);
            return null;
        }
    }

    // Once, a moment after the first icons are on screen: does FM's tooltip in them see the player?
    public static void Tick(float now)
    {
        if (_checked || _checkAt <= 0 || now < _checkAt || Icons.Count == 0) return;
        int shown = 0, bound = 0;
        string sample = null;
        foreach (var root in Icons.Values)
        {
            if (root?.panel == null) continue;
            shown++;
            Tooltip tip = null;
            foreach (var e in Walk(root)) { tip = e.TryCast<Tooltip>(); if (tip != null) break; }
            if (tip == null) continue;
            try
            {
                var k = tip.Key;
                if (!k.IsValid()) continue;
                var span = Fm.Span("binding");
                var nk = Fm.B.FindNodeWithName(ref k, ref span);
                if (!nk.IsValid()) continue;
                var v = Fm.B.Get(ref nk);
                if (v == null || v.Get() == null) continue;
                bound++;
                sample ??= Fm.Cls(v.Get());
            }
            catch { }
        }
        if (shown == 0) return;   // not on screen yet: look again when it is
        _checked = true;
        var r0 = default(Rect);
        foreach (var root in Icons.Values) if (root?.panel != null) { r0 = root.worldBound; break; }
        Out.Line($"playericon: {bound} of {shown} icons bound to their player ({sample}); icon {r0.width:0}x{r0.height:0}");
        if (bound == 0)
        {
            _failed = true;
            foreach (var root in Icons.Values) try { root.style.display = DisplayStyle.None; } catch { }
            Out.Line("playericon: no icon bound, so none are shown");
        }
    }

    private static IEnumerable<VisualElement> Walk(VisualElement e, int depth = 0)
    {
        if (e == null || depth > 12) yield break;
        yield return e;
        for (int i = 0; i < e.hierarchy.childCount; i++)
            foreach (var c in Walk(e.hierarchy[i], depth + 1)) yield return c;
    }
}
