using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Outlier;
using Xunit;

public class IlCalleesTests
{
    // IL with operands of every size before and after the calls looked for: a switch, 8-byte constants, a branch, a field
    private static long _f;
    public static double Mixed(int k, double x)
    {
        long big = 1234567890123L;
        double r = 2.5;
        switch (k)
        {
            case 0: r += Math.Max(x, 1.0); break;
            case 1: r -= 3; break;
            case 2: r *= big; break;
            default: r = Math.Abs(x); break;
        }
        _f += big;
        if (r > 10) r = Math.Round(r);
        return r + string.Concat("a", k.ToString()).Length;
    }

    public static Func<int, int> WithLambda() => v => Math.Sign(v);

    public static List<string> Makes() => new List<string> { "x" };

    private class Gen<T>
    {
        public static int Run(List<T> l, T v) { l.Add(v); return l.Count; }
    }

    private static List<MethodBase> Calls(MethodBase m, Func<MethodBase, bool> want, out bool whole)
    {
        var got = new List<MethodBase>();
        whole = IlCallees.Read(m, want, got.Add);
        return got;
    }

    [Fact]
    public void FindsEveryCallPastOperandsOfEverySize()
    {
        var got = Calls(typeof(IlCalleesTests).GetMethod(nameof(Mixed)), c => c.DeclaringType == typeof(Math), out bool whole);
        Assert.True(whole);
        Assert.Equal(new[] { "Abs", "Max", "Round" }, got.Select(c => c.Name).Distinct().OrderBy(n => n).ToArray());
        Assert.All(got, c => Assert.Equal(typeof(Math), c.DeclaringType));
    }

    [Fact]
    public void FindsNothingWhenNothingIsWanted()
    {
        var got = Calls(typeof(IlCalleesTests).GetMethod(nameof(Mixed)), c => false, out bool whole);
        Assert.True(whole);
        Assert.Empty(got);
    }

    [Fact]
    public void FindsALambdaTakenByLdftn()
    {
        var got = Calls(typeof(IlCalleesTests).GetMethod(nameof(WithLambda)), c => c.Name.Contains("WithLambda") && c.DeclaringType != typeof(IlCalleesTests), out bool whole);
        Assert.True(whole);
        Assert.Single(got);
        // and the lambda's own body calls Math.Sign
        var inner = Calls(got[0], c => c.DeclaringType == typeof(Math), out bool w2);
        Assert.True(w2);
        Assert.Equal("Sign", Assert.Single(inner).Name);
    }

    [Fact]
    public void FindsAConstructorCalledByNewobj()
    {
        var got = Calls(typeof(IlCalleesTests).GetMethod(nameof(Makes)), c => c.DeclaringType == typeof(List<string>), out bool whole);
        Assert.True(whole);
        Assert.Contains(got, c => c is ConstructorInfo);
        Assert.Contains(got, c => c.Name == "Add");
    }

    [Fact]
    public void ResolvesCallsInTheGenericContextOfAClosedType()
    {
        var run = typeof(Gen<int>).GetMethod("Run");
        var got = Calls(run, c => c.DeclaringType != null && c.DeclaringType.IsGenericType && c.DeclaringType.GetGenericTypeDefinition() == typeof(List<>), out bool whole);
        Assert.True(whole);
        Assert.Contains(got, c => c.Name == "Add" && c.DeclaringType == typeof(List<int>));
        Assert.Contains(got, c => c.Name == "get_Count" && c.DeclaringType == typeof(List<int>));
        Assert.Equal(new[] { typeof(int).TypeHandle }, IlCallees.Instantiation(typeof(List<int>)));
        Assert.Null(IlCallees.Instantiation(typeof(Math)));
    }

    [Fact]
    public void ABodylessMethodReadsAsWholeWithNoCalls()
    {
        var abs = typeof(System.IO.Stream).GetMethod("Read", new[] { typeof(byte[]), typeof(int), typeof(int) });
        var got = Calls(abs, c => true, out bool whole);
        Assert.True(whole);
        Assert.Empty(got);
    }

    [Fact]
    public void OnlyIl2CppInteropMadeAssembliesCount()
    {
        Assert.False(IlCallees.InteropAssembly(typeof(Math).Assembly, typeof(IlCallees).Assembly));
        Assert.False(IlCallees.InteropAssembly(typeof(IlCallees).Assembly, typeof(IlCallees).Assembly));
        Assert.False(IlCallees.InteropAssembly(null, typeof(IlCallees).Assembly));
    }

    [Fact]
    public void AnAssemblyIl2CppInteropMadeCountsByItsReferences()
    {
        // FM's and Unity's code as Il2CppInterop wraps it (names and references as in fm-libs-2721)
        Assert.True(IlCallees.InteropAssembly("FM.UI", new[] { "Il2Cppmscorlib", "Il2CppInterop.Runtime", "UnityEngine.UIElementsModule" }));
        Assert.True(IlCallees.InteropAssembly("UnityEngine.UIElementsModule", new[] { "Il2CppInterop.Runtime" }));
        // Il2CppInterop's and BepInEx's own assemblies reference it too, and are not wrapped game code
        Assert.False(IlCallees.InteropAssembly("Il2CppInterop.HarmonySupport", new[] { "Il2CppInterop.Runtime" }));
        Assert.False(IlCallees.InteropAssembly("BepInEx.Unity.IL2CPP", new[] { "Il2CppInterop.Runtime" }));
        // plain .NET
        Assert.False(IlCallees.InteropAssembly("System.Private.CoreLib", new string[0]));
        Assert.False(IlCallees.InteropAssembly("", new[] { "Il2CppInterop.Runtime" }));
        Assert.False(IlCallees.InteropAssembly("FM.UI", null));
    }

    [Fact]
    public void ReferencesCountByTheirSimpleNames()
    {
        // GetReferencedAssemblies gives full names (version, culture, key): only the simple name is compared
        var refs = new[]
        {
            new AssemblyName("Il2Cppmscorlib, Version=0.0.0.0, Culture=neutral, PublicKeyToken=null"),
            new AssemblyName("Il2CppInterop.Runtime, Version=1.4.6.0, Culture=neutral, PublicKeyToken=null"),
        };
        Assert.Equal(new[] { "Il2Cppmscorlib", "Il2CppInterop.Runtime" }, IlCallees.RefNames(refs));
        Assert.True(IlCallees.InteropAssembly("FM.UI", IlCallees.RefNames(refs)));
        Assert.Null(IlCallees.RefNames(null));
        // and an assembly that doesn't reference it (this test's own) answers no through the Assembly overload
        Assert.False(IlCallees.InteropAssembly(typeof(IlCalleesTests).Assembly, null));
        Assert.False(IlCallees.InteropAssembly(typeof(IlCalleesTests).Assembly, typeof(IlCalleesTests).Assembly));
    }
}
