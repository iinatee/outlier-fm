// Finds the calls that hand FM a broken value (0.10.22: FM closed on Targets and on Player Database).
//
// A value type of FM's that holds a reference (SI.Bindable.BindingPath: one string) is a class in the interop DLLs. Where a method takes a T
// (List<T>.Add, TypedValue.Create<T>), the interop passes the box's own address instead of the value in it, and FM reads the
// box's type as the value. Nothing is thrown and nothing is logged: FM closes when it uses it. Fm.AddValue passes it right.
//
//   dotnet run --project tools/interop-check -- <Outlier.dll> <folder of FM's interop DLLs>        exit code 1 if there is one
using Mono.Cecil;
using Mono.Cecil.Cil;

var at = new DefaultAssemblyResolver();
at.AddSearchDirectory(args[1]);
at.AddSearchDirectory(Path.GetDirectoryName(typeof(object).Assembly.Location));
var dll = ModuleDefinition.ReadModule(args[0], new ReaderParameters { AssemblyResolver = at });

// one of the interop's classes that stand for a value type
bool Boxed(TypeReference t)
{
    if (t == null || t.IsGenericParameter || t.IsValueType || t.IsByReference) return false;
    for (var d = Try(t); d?.BaseType != null; d = Try(d.BaseType)) if (d.BaseType.FullName is "Il2CppSystem.ValueType" or "Il2CppSystem.Enum") return true;
    return false;
}
TypeDefinition Try(TypeReference t) { try { return t.Resolve(); } catch { return null; } }

int calls = 0, bad = 0;
IEnumerable<TypeDefinition> All(IEnumerable<TypeDefinition> ts) => ts.SelectMany(t => All(t.NestedTypes).Prepend(t));
foreach (var type in All(dll.Types))
    foreach (var m in type.Methods.Where(m => m.HasBody))
        foreach (var i in m.Body.Instructions)
        {
            if (i.OpCode.Code is not (Code.Call or Code.Callvirt or Code.Newobj or Code.Ldftn) || i.Operand is not MethodReference to) continue;
            string home = Try(to.DeclaringType)?.Module.Assembly.Name.Name ?? "";
            if (home is "" or "Outlier" || home.StartsWith("System") || home.StartsWith("Il2CppInterop")) continue;     // .NET's own collections hold the box as it is
            calls++;
            var own = (to.DeclaringType as GenericInstanceType)?.GenericArguments;
            var its = (to as GenericInstanceMethod)?.GenericArguments;
            foreach (var p in to.Parameters)
                if (p.ParameterType is GenericParameter g && Boxed(g.Type == GenericParameterType.Type ? own?[g.Position] : its?[g.Position]))
                {
                    bad++;
                    Console.WriteLine($"{type.FullName}.{m.Name}: {to.FullName}");
                    break;
                }
        }
Console.WriteLine($"{calls} calls into FM and Unity, {bad} hand over a boxed value as it is");
return bad == 0 ? 0 : 1;
