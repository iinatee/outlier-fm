using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using SI.Bindable.Reference.Core;

namespace Outlier.Probe;

// Dumps FM's binding vocabulary: every property name, every context, and
// which properties each data type (Player, Team, Competition...) offers.
internal static class Schema
{
    public static readonly List<string> PropertyNames = new();
    public static readonly Dictionary<string, HashSet<string>> TypeProps = new();

    public static void Dump()
    {
        var props = IdentifierSet<PropertyIdentifierSet, PropertyID, PropertyIDInfo>.Instance;
        var sb = new StringBuilder("id\tname\n");
        foreach (var kv in props.m_idToInfo)
        {
            string n = kv.Value?.Name;
            sb.Append(kv.Key).Append('\t').Append(n).Append('\n');
            if (n != null) PropertyNames.Add(n);
        }
        Out.File_("properties.tsv", sb.ToString());
        Out.Line($"schema: {PropertyNames.Count} property names");

        try
        {
            var ctx = IdentifierSet<ContextIdentifierSet, ContextID, ContextIDInfo>.Instance;
            var c = new StringBuilder();
            foreach (var kv in ctx.m_idToInfo) c.Append(kv.Key).Append('\t').Append(kv.Value?.Name).Append('\n');
            Out.File_("contexts.tsv", c.ToString());
            Out.Line($"schema: {ctx.m_idToInfo.Count} contexts");
        }
        catch (Exception e) { Out.Line("schema: contexts failed: " + e.Message); }

        try
        {
            var refs = IdentifierSet<ReferenceIdentifierSet, ReferenceID, ReferenceIDInfo>.Instance;
            var r = new StringBuilder("type\tproperty\tkind\n");
            int types = 0;
            foreach (var kv in refs.m_idToInfo)
            {
                var info = kv.Value;
                if (info == null) continue;
                types++;
                var list = new Il2CppSystem.Collections.Generic.List<PropertyID>();
                try { info.GetProperties(list); } catch { continue; }
                foreach (var p in list)
                {
                    string kind = "?";
                    try { kind = info.GetPropertyType(p).ToString(); } catch { }
                    string pn = Fm.PropName(p.id);
                    if (!TypeProps.TryGetValue(info.Name ?? "?", out var set)) TypeProps[info.Name ?? "?"] = set = new HashSet<string>();
                    set.Add(pn);
                    r.Append(info.Name).Append('\t').Append(pn).Append('\t').Append(kind).Append('\n');
                }
            }
            Out.File_("types.tsv", r.ToString());
            Out.Line($"schema: {types} data types written to types.tsv");
        }
        catch (Exception e) { Out.Line("schema: types failed: " + e.Message); }

        foreach (var key in new[] { "Per90", "Minutes", "Percentile", "Median", "Competition" })
            Out.Line($"schema: names containing '{key}': {PropertyNames.Count(n => n.Contains(key))}");
    }
}
