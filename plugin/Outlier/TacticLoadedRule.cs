using System.Collections.Generic;
using System.Linq;

namespace Outlier;

// Whether a tactic was loaded from the set-up page (TacticLoaded.cs): what FM says of the club's tactics as its window of saved tactics opens, against what
// it says once the window has gone. No Unity or FM types here, so the tests run it.
internal sealed class TacticLoadedRule
{
    // FM's answers. Null: not answered
    internal sealed class Facts
    {
        public int? Count, InUse, Step; public bool? Has, Making;
        public readonly bool?[] Taken = new bool?[3]; public readonly string[] Names = new string[3];       // its three places: the names are compared and never written to the log

        public Facts Copy()
        {
            var o = new Facts { Count = Count, InUse = InUse, Step = Step, Has = Has, Making = Making };
            for (int i = 0; i < 3; i++) { o.Taken[i] = Taken[i]; o.Names[i] = Names[i]; }
            return o;
        }
        public bool FirstStep => Making == true && Step == 0;
        public bool Any => Count > 0 || Has == true || Taken.Any(t => t == true);

        public string Said()
        {
            string Yes(bool? b) => b switch { true => "yes", false => "no", _ => "?" }; string No(int? n) => n?.ToString() ?? "?";
            return $"{No(Count)} tactics, places taken {string.Join(" ", Taken.Select(Yes))}, with a name {string.Join(" ", Names.Select(n => n == null ? "?" : n == "" ? "no" : "yes"))}, in use {No(InUse)}, any {Yes(Has)}, being made {Yes(Making)}, step {No(Step)}";
        }
    }

    // What says that there is a tactic now that wasn't there before: in words for the log. Empty: nothing. Only what was answered both times counts
    internal static List<string> New(Facts was, Facts now)
    {
        var o = new List<string>(); if (now.Count < was.Count) return o;
        if (now.Count > was.Count) o.Add($"{now.Count} tactics, {was.Count} before");
        for (int i = 0; i < 3; i++)
        {
            if (was.Taken[i] == false && now.Taken[i] == true) o.Add($"place {i + 1} is taken now");
            if (was.Names[i] != null && now.Names[i] is { Length: > 0 } && now.Names[i] != was.Names[i]) o.Add($"another name in place {i + 1}");
        }
        if (was.InUse != null && now.InUse >= 0 && now.InUse != was.InUse) o.Add($"place {now.InUse} is in use, {was.InUse} before");
        return o;
    }

    internal const float Press = 3f;        // a press on Load Tactic counts when the window closes within this of it
    internal const float Unsaid = 1.5f;     // FM's answers show nothing new, but that press was seen: the page is left after this
    internal const float Settle = 0.3f;     // from FM's first word of the new tactic to leaving the page
    internal const float Longest = 5f;      // then it is let be

    private Facts _was; private bool _open; private float _load = -1f, _gone = -1f, _new = -1f;

    internal bool Waits => _open;
    internal bool Gone => _gone >= 0f;
    internal float Since(float now) => _gone < 0f ? 0f : now - _gone;
    internal void Opened() { _open = true; _was = null; _load = _gone = _new = -1f; }
    internal bool Known => _was != null;
    // What FM said as the window came up: its first answers, for a load may already show in later ones
    internal void Before(Facts f) { if (_open && _was == null && !Gone) _was = f.Copy(); }
    internal void Pressed(bool load, float now) { if (_open && !Gone) _load = load ? now : -1f; }
    internal void Closed(float now) { if (_open && !Gone) _gone = now; }
    internal bool ByLoad => Gone && _load >= 0f && _gone - _load <= Press;
    internal List<string> New(Facts now) => _was == null ? new() : New(_was, now);

    // now: what FM said when asked after the window had gone (null: nothing yet). page: the first step is still open. True once for each load
    internal bool Loaded(Facts now, bool page, float at)
    {
        if (!_open || !Gone) return false;
        if (at - _gone > Longest) { _open = false; return false; }
        if (now == null || !page || !now.Any) return false;       // a page is never left for no tactic at all
        if (_new < 0f && New(now).Count > 0) _new = at;
        if (!(_new >= 0f && at - _new >= Settle) && !(ByLoad && at - _gone >= Unsaid)) return false;
        _open = false; return true;
    }
}
