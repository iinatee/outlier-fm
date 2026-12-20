using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace Outlier;

// 0.7.88: the methods a method calls, read from its IL (System.Reflection only: tested in Outlier.Tests). Warm uses it to
// find the interop methods (FM's and Unity's code as Il2CppInterop wraps it) that Outlier calls, so those are compiled
// ahead too.
internal static class IlCallees
{
    private static OpCode[] _one, _two;
    private static bool[] _oneKnown, _twoKnown;

    private static void Ops()
    {
        if (_one != null) return;
        var one = new OpCode[256]; var two = new OpCode[256];
        var oneKnown = new bool[256]; var twoKnown = new bool[256];
        foreach (var f in typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (f.GetValue(null) is not OpCode op) continue;
            ushort v = unchecked((ushort)op.Value);
            if (op.Size == 1) { one[v & 0xFF] = op; oneKnown[v & 0xFF] = true; }
            else if (op.Size == 2 && (v >> 8) == 0xFE) { two[v & 0xFF] = op; twoKnown[v & 0xFF] = true; }
        }
        _two = two; _oneKnown = oneKnown; _twoKnown = twoKnown;
        _one = one;   // last: Ops() is done once _one is set
    }

    // Each method m calls, creates (newobj) or takes the address of (ldftn, ldvirtftn), resolved in m's generic context,
    // that 'want' accepts, given once per call site to 'found'. Returns false if the IL could not be read to its end (an
    // unknown opcode or a cut operand): the calls read until then are given all the same.
    public static bool Read(MethodBase m, Func<MethodBase, bool> want, Action<MethodBase> found)
    {
        Ops();
        byte[] il;
        try { il = m.GetMethodBody()?.GetILAsByteArray(); }
        catch { return false; }
        if (il == null) return true;   // no body (abstract, extern): nothing called
        Type[] typeArgs = null, methodArgs = null;
        try
        {
            if (m.DeclaringType != null && m.DeclaringType.IsGenericType) typeArgs = m.DeclaringType.GetGenericArguments();
            if (m.IsGenericMethod) methodArgs = m.GetGenericArguments();
        }
        catch { }
        int i = 0;
        while (i < il.Length)
        {
            OpCode op;
            byte b = il[i++];
            if (b == 0xFE)
            {
                if (i >= il.Length || !_twoKnown[il[i]]) return false;
                op = _two[il[i++]];
            }
            else
            {
                if (!_oneKnown[b]) return false;
                op = _one[b];
            }
            int size;
            switch (op.OperandType)
            {
                case OperandType.InlineNone: size = 0; break;
                case OperandType.ShortInlineBrTarget: case OperandType.ShortInlineI: case OperandType.ShortInlineVar: size = 1; break;
                case OperandType.InlineVar: size = 2; break;
                case OperandType.InlineI8: case OperandType.InlineR: size = 8; break;
                case OperandType.InlineSwitch:
                    if (i + 4 > il.Length) return false;
                    int n = BitConverter.ToInt32(il, i);
                    if (n < 0 || n > (il.Length - i - 4) / 4) return false;
                    size = 4 + 4 * n;
                    break;
                default: size = 4; break;   // tokens, InlineI, InlineBrTarget, ShortInlineR
            }
            if (i + size > il.Length) return false;
            if (op.OperandType == OperandType.InlineMethod)
            {
                MethodBase c = null;
                try { c = m.Module.ResolveMethod(BitConverter.ToInt32(il, i), typeArgs, methodArgs); }
                catch { }
                if (c != null)
                {
                    bool yes = false;
                    try { yes = want(c); } catch { }
                    if (yes) found(c);
                }
            }
            i += size;
        }
        return true;
    }

    // True for an assembly Il2CppInterop made from the game's code (it references Il2CppInterop.Runtime), other than
    // Il2CppInterop's and BepInEx's own and 'self' (Outlier).
    public static bool InteropAssembly(Assembly a, Assembly self)
    {
        if (a == null || a == self) return false;
        string n;
        AssemblyName[] refs;
        try { n = a.GetName().Name ?? ""; refs = a.GetReferencedAssemblies(); } catch { return false; }
        return InteropAssembly(n, RefNames(refs));
    }

    // The simple names of an assembly's references ("Il2CppInterop.Runtime": Name, not FullName with its version and key)
    public static string[] RefNames(AssemblyName[] refs) => refs == null ? null : Array.ConvertAll(refs, r => r?.Name);

    // The same by name and references' names (0.7.88 reviews: tested both ways, with RefNames, so a change that made every
    // assembly answer no, which would quietly turn the interop warm-up off, fails a test): references
    // Il2CppInterop.Runtime and is not one of Il2CppInterop's or BepInEx's own
    public static bool InteropAssembly(string name, string[] refs)
    {
        if (string.IsNullOrEmpty(name) || refs == null) return false;
        if (name.StartsWith("Il2CppInterop", StringComparison.Ordinal) || name.StartsWith("BepInEx", StringComparison.Ordinal)) return false;
        return Array.IndexOf(refs, "Il2CppInterop.Runtime") >= 0;
    }

    // The type handles PrepareMethod needs for a method of a generic type (null for a plain type).
    public static RuntimeTypeHandle[] Instantiation(Type t)
    {
        if (t == null || !t.IsGenericType) return null;
        var args = t.GetGenericArguments();
        var h = new RuntimeTypeHandle[args.Length];
        for (int k = 0; k < args.Length; k++) h[k] = args[k].TypeHandle;
        return h;
    }
}
