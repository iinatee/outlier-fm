using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime;
using UnityEngine.UIElements;

namespace Outlier;

// Functions of ours lent to FM's elements for as long as these stand: what hears a press, what draws. What FM is handed can never be given back (Spares),
// and it held on to all its function knew: the tile, its elements, and through them the whole page they had stood on, for every page and every row made since FM was
// started. FM goes through that at each Continue (0.54.0, 29 Dec 2026, three hours: 183 ms at the first, 508 at the last). So FM is handed a small thing that
// only points to ours, and whoever made the elements says when they are gone (Over): the small thing stays, what it knew doesn't.
// keep: the list that held both before; Over clears it. Only where the elements are taken away as well: nothing of theirs hears or draws afterwards.
internal static class Lent
{
    private abstract class One { internal abstract void Off(); }

    private sealed class Heard<T> : One where T : EventBase<T>, new()
    {
        private Action<T> _does;
        internal Heard(Action<T> does) => _does = does;
        internal void Hears(T e) => _does?.Invoke(e);
        internal override void Off() => _does = null;
    }

    private sealed class Drawn : One
    {
        private Action<MeshGenerationContext> _does;
        internal Drawn(Action<MeshGenerationContext> does) => _does = does;
        internal void Draws(MeshGenerationContext c) => _does?.Invoke(c);
        internal override void Off() => _does = null;
    }

    private sealed class Pressed : One
    {
        private Action _does;
        internal Pressed(Action does) => _does = does;
        internal void Does() => _does?.Invoke();
        internal override void Off() => _does = null;
    }

    internal static EventCallback<T> Ear<T>(Action<T> does, List<object> keep) where T : EventBase<T>, new()
    {
        var one = new Heard<T>(does); Action<T> hears = one.Hears; var fms = DelegateSupport.ConvertDelegate<EventCallback<T>>(hears);
        keep.Add(one); keep.Add(fms); return fms;
    }

    internal static Il2CppSystem.Action<MeshGenerationContext> Brush(Action<MeshGenerationContext> does, List<object> keep)
    {
        var one = new Drawn(does); Action<MeshGenerationContext> draws = one.Draws; var fms = DelegateSupport.ConvertDelegate<Il2CppSystem.Action<MeshGenerationContext>>(draws);
        keep.Add(one); keep.Add(fms); return fms;
    }

    // For a button of Unity's own
    internal static Il2CppSystem.Action Press(Action does, List<object> keep)
    {
        var one = new Pressed(does); Action press = one.Does; var fms = DelegateSupport.ConvertDelegate<Il2CppSystem.Action>(press);
        keep.Add(one); keep.Add(fms); return fms;
    }

    // What these were for has been taken away. first: only so many of them, the oldest: what came after them stands
    internal static void Over(List<object> keep) => Over(keep, keep.Count);
    internal static void Over(List<object> keep, int first)
    {
        first = Math.Min(first, keep.Count); for (int i = 0; i < first; i++) (keep[i] as One)?.Off();
        keep.RemoveRange(0, first);
    }
}
