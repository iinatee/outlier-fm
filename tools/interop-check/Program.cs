// interop-check <Outlier.dll> <folder with FM's interop DLLs>
//
// Some of FM's value types hold a reference (BindingPath holds a string), and the interop wraps those as classes. Its GENERIC
// methods (List<T>.Add, set_Item, Insert, TypedValue.Create<T>, ...) then hand FM the wrapper's own pointer where FM expects the
// value: FM copies the wrapper's first bytes, a class pointer, and later reads them as a string. The game is gone at once, with no
// error, no log line and no try/catch that helps. 0.10.22's Targets and Player Database fell over exactly this.
// Setters and methods that aren't generic unbox the wrapper and are safe; so is reading.
//
// A setter for a FIELD of such a kind copies the value there without telling FM's collector (OLR003): what the value refers to can be cleared away while
// FM's object still points at it. 0.38.0 closed like that when Preferences was opened. Fm.SetValue is the way.
//
// Exit code 1 and one line for each place where the plugin gives such a value to a generic method or keeps it in an array, or calls what FM's copy lacks.
using Mono.Cecil;
using Mono.Cecil.Cil;

if (args.Length != 2) { Console.Error.WriteLine("interop-check <Outlier.dll> <fm libs>"); return 2; }
var found = new DefaultAssemblyResolver();
found.AddSearchDirectory(args[1]);
found.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location));
using var plugin = AssemblyDefinition.ReadAssembly(args[0], new ReaderParameters { AssemblyResolver = found });

bool Wrapped(TypeReference t)
{
    if (t is null or GenericParameter or ArrayType or ByReferenceType or PointerType) return false;
    TypeDefinition d;
    try { d = t.Resolve(); } catch (AssemblyResolutionException) { return false; }
    return d is { IsValueType: false } && d.BaseType?.FullName == "Il2CppSystem.ValueType";
}

// what T stands for in this call, where the method takes a T
TypeReference Meant(TypeReference p, MethodReference m)
{
    if (p is ByReferenceType r) p = r.ElementType;
    if (p is not GenericParameter g) return null;
    if (g.Type == GenericParameterType.Method) return m is GenericInstanceMethod gm ? gm.GenericArguments[g.Position] : null;
    return m.DeclaringType is GenericInstanceType gt ? gt.GenericArguments[g.Position] : null;
}

// A method of the interop can call one that isn't in FM's own copy of .NET (stripped): AssetBundle.Contains(string) wants ReadOnlySpan.GetPinnableReference.
// It throws "Method not found" at the first call, so what is built on it never works (0.36.0: Preferences over the open page).
bool Missing(MethodReference c)
{
    if (c.DeclaringType is ArrayType) return false;
    try { return c.DeclaringType.Resolve() is { } d && !d.Module.Name.StartsWith("System.") && c.Resolve() == null; } catch (AssemblyResolutionException) { return false; }
}
var looked = new Dictionary<MethodDefinition, string>();
string Lacks(MethodReference call)
{
    MethodDefinition d;
    try { d = call.Resolve(); } catch (AssemblyResolutionException) { return null; }
    if (d == null || !d.HasBody || d.Module == plugin.MainModule || d.Module.Name.StartsWith("System.")) return null;
    if (!looked.TryGetValue(d, out var lacks)) looked[d] = lacks = d.Body.Instructions.Select(i => i.Operand).OfType<MethodReference>().FirstOrDefault(Missing) is { } c ? $"{c.DeclaringType.Name}.{c.Name}" : null;
    return lacks;
}

var setters = new Dictionary<MethodDefinition, bool>();
bool Untold(MethodReference call)
{
    if (!call.Name.StartsWith("set_") || call.Parameters.Count != 1 || !Wrapped(call.Parameters[0].ParameterType)) return false;
    MethodDefinition d;
    try { d = call.Resolve(); } catch (AssemblyResolutionException) { return false; }
    if (d is not { HasBody: true } || d.Module == plugin.MainModule) return false;
    if (!setters.TryGetValue(d, out bool copies)) setters[d] = copies = d.Body.Instructions.Any(i => i.OpCode == OpCodes.Cpblk);
    return copies;
}

int bad = 0, read = 0;
foreach (var t in plugin.MainModule.GetTypes())
    foreach (var m in t.Methods.Where(m => m.HasBody))
        foreach (var i in m.Body.Instructions)
        {
            if (i.Operand is not MethodReference call) continue;
            read++;
            if (Lacks(call) is { } lacks)
            {
                bad++;
                Console.Error.WriteLine($"{t.FullName}.{m.Name}: error OLR002: {call.DeclaringType.Name}.{call.Name} calls {lacks}, which FM doesn't have: it throws \"Method not found\"");
            }
            if (Untold(call))
            {
                bad++;
                Console.Error.WriteLine($"{t.FullName}.{m.Name}: error OLR003: {call.DeclaringType.Name}.{call.Name} writes a {call.Parameters[0].ParameterType.Name} without telling FM's collector, which can clear away what is in it: use Fm.SetValue");
            }
            // the same for a place in one of FM's arrays, unless plain values are in it
            if (call.Name == "set_Item" && call.DeclaringType is GenericInstanceType { ElementType.Namespace: "Il2CppInterop.Runtime.InteropTypes.Arrays" } held && held.GenericArguments[0].Resolve() is not { IsValueType: true })
            {
                bad++;
                Console.Error.WriteLine($"{t.FullName}.{m.Name}: error OLR003: a {held.GenericArguments[0].Name} is put in FM's array without telling FM's collector, which can clear it away: use Fm.SetItem");
            }
            string from = call.DeclaringType.Namespace ?? "";
            // .NET's own collections hold the wrapper itself, and Fm.AddValue is what passes such a value right: fine
            if (from.StartsWith("System") || from == "Outlier") continue;
            var given = call.Parameters.Select(p => Meant(p.ParameterType, call)).FirstOrDefault(Wrapped);
            if (given == null && call.DeclaringType is GenericInstanceType a && a.ElementType.Name.StartsWith("Il2CppReferenceArray") && Wrapped(a.GenericArguments[0])) given = a.GenericArguments[0];
            if (given == null) continue;
            bad++;
            Console.Error.WriteLine($"{t.FullName}.{m.Name}: error OLR001: {call.DeclaringType.Name}.{call.Name} is given a {given.Name}, which the interop hands over wrong: FM crashes without a word");
        }
if (read == 0) { Console.Error.WriteLine("interop-check: no calls read, wrong file?"); return 2; }
Console.WriteLine($"interop-check: {read} calls read, {bad} that would crash FM or throw");
return bad == 0 ? 0 : 1;
