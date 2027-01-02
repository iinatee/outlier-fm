using System;
using System.Collections.Generic;
using System.Linq;
using FM.UI;
using SI.Bindable;
using SI.Core;

namespace Outlier;

internal static class Program
{
    private static int _n, _bad; private static uint _opened = 100; private static float _now = 10f;
    private static void Is(bool ok, string what) { _n++; if (ok) return; _bad++; if (_bad <= 25) Console.WriteLine("FAILED: " + what); }
    private static PanelManager Pages => ManualSingleton<PanelManager>.Instance;
    private static readonly PanelHistoryManager History = new();

    private static readonly TypedValue OurClub = new(new ClubReference(700)), OurTeam = new(new TeamReference(1700)), Me = new(new PersonReference(1)), Next = new(new TeamReference(1701));

    // what FM puts under a name when it opens a page about somebody else
    private static object Of(string name) => name.ToLowerInvariant() switch
    {
        "club" or "teamcontainer" or "buyingclub" => new ClubReference(407), "team" => new TeamReference(1407), "ntcontainer" or "nationalteam" => new NationalTeamContainerReference(9), "comp" => new CompReference(12),
        "player" or "person" or "human" or "manager" or "selectedplayer" or "selected-player" => new PersonReference(5150), "nation" => new NationReference(31), "continent" => new ContinentReference(2),
        "tactic" or "fixture" or "award" or "newsitem" or "previewnews" or "focusitem" or "recruitmentfocus" or "selectedfocus" or "transferroom" or "selectedmentoringgroup" or "personsearch" or "filter" or "highlightedday" or "speakto" or "dynamiccardreference"
            or "playerawayfromclub" or "selectedyear_dvp" => new Il2CppSystem.Object(),                                          // only there while the game runs
        "name" => "Attack", "isclub" or "isplayerrecruitment" or "isonmainscreen" or "ismessage" or "openedfromnewsitem" => true, _ => 3,
    };

    // As FM opens a page and notes it in its history: by value, or as an alias of a value elsewhere ("ours")
    private static PanelHistoryNode Open(uint uid, IEnumerable<(string Name, object V)> with, string label = "AFC Ajax: Overview", Bindings.Key? under = null)
    {
        var key = BindingUtils.CreateUniqueChild(Fm.B, under ?? Bindings.RootKey, "page", Bindings.NodeFlags.None);
        var node = new PanelHistoryNode { PanelID = uid, Identifier = ++_opened, Label = label };
        foreach (var (n, v) in with)
        {
            Bindings.Child(key, n, v is Bindings.Key ? v : new TypedValue(v));
            node.Arguments.Add(v is Bindings.Key k ? new() { Name = n, AbsoluteAlias = k } : new() { Name = n, Value = new TypedValue(v) });
        }
        Pages.Open.Add(new Panel { Number = uid, Identifier = node.Identifier, Key = key });
        History.m_history.Add(node);
        return node;
    }
    private static MarkPages.Found Now() => MarkPages.Now(History, History.m_history.Count - 1, "Club");
    private static void Clean() { Pages.Open.Clear(); Pages.Built.Clear(); History.m_history.Clear(); Out.Lines.Clear(); typeof(MarkPages).GetField("_notes", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).SetValue(null, 0); }

    // kept, written to the file, read again, opened; what FM is given: name -> value
    private static Dictionary<string, object> Again(MarkBook.Page p, PageTable.Need[] needs, out string said)
    {
        var b = new MarkBook(); b.Keep(p, -1); var f = new MarkPages.Found { Page = p };
        b = MarkBook.Read(b.Write(), out int bad); Is(bad == 0 && b.Pages.Count == 1, "the file is read back"); b.Check(_ => needs);
        string how = null; Pages.Built.Clear();
        MarkPages.Open(b.Pages["p1"], s => how = s, _now); for (int i = 0; i < 200 && how == null; i++) MarkPages.Tick(_now += 0.016f);
        said = how;
        return Pages.Built.Count == 0 ? null : Pages.Built[^1].Key.N.Kids.ToDictionary(k => k.Key, k => ((TypedValue)k.Value.V).V, StringComparer.OrdinalIgnoreCase);
    }
    private static bool Equal(object a, object b) => a is DatabaseRecordReference x && b is DatabaseRecordReference y ? x.Type == y.Type && x.Index == y.Index : Equals(a, b);

    private static int Main()
    {
        Fm.Game["game.GameCurrentManager"] = Me; Fm.Game["game.GameCurrentManager.Team"] = OurTeam; Fm.Game["game.GameCurrentManager.Club"] = OurClub; Fm.Game["game.GameCurrentManager.Team.TeamContainer"] = OurClub;
        Fm.Game["game.GameCurrentManager.Team.NextMatchOpponent"] = Next; Fm.Game["game.DateCreated"] = new("01/07/2026");
Fm.Game["game.GameStartDate"] = new("Netherlands - 06/07/2026");
        void Load(float s, params ClubAsk.Job[] jobs) { ClubAsk.Jobs.Clear(); ClubAsk.Jobs.AddRange(jobs); MarkPages.NewSave(); for (float t = 0; t < s; t += 0.1f) MarkPages.Tick(_now += 0.1f); }
        var roda = new ClubAsk.Job { Club = "Roda JC", Team = new TeamReference(7), From = "06/07/2026" }; var leeds = new ClubAsk.Job { Club = "Leeds", Team = new TeamReference(40), From = "01/06/2028" };
        Load(0.5f, leeds, roda); Is(MarkPages.Career == "01/07/2026|06-07-2026|Roda JC|24:7", "the career is known by who had its manager first: " + MarkPages.Career);
        Load(0.5f); Is(MarkPages.Career == "", "no job said yet: waited for"); ClubAsk.Jobs.Add(roda); for (int i = 0; i < 12; i++) MarkPages.Tick(_now += 0.1f); Is(MarkPages.Career.EndsWith("|24:7"), "and asked again: " + MarkPages.Career);
        Load(6f); Is(MarkPages.Career == "01/07/2026", "none at all: the day alone"); ClubAsk.Silent = true; int asked = ClubAsk.Made; Load(6f, roda); Is(MarkPages.Career == "01/07/2026" && ClubAsk.Made == asked + 1, "FM says nothing: the day alone, asked once"); ClubAsk.Silent = false;
        Load(0.5f, roda); MarkPages.Refresh(_now += 2f);
        var table = PageTable.Read(new System.IO.StreamReader(typeof(Program).Assembly.GetManifestResourceStream("Outlier.data.pages.txt")));

        // The owner's: another club's page (0.12 kept it without the club)
        Clean(); Open(3146487296, new[] { ("club", (object)new ClubReference(407)) }, "Zenit: Club Site");
        var f = Now(); Is(f?.Page != null, "another club's page can be kept: " + f?.Why);
        if (f?.Page is { } zenit)
        {
            Is(zenit.Args.Count == 1 && zenit.Args[0] == new MarkBook.Arg("club", 'r', "3:407:") && zenit.OfOne && zenit.Title == "Zenit: Club Site", "with its club: " + string.Join(",", zenit.Args) + " " + zenit.Title);
            MarkPages.Number(f); Is(MarkPages.Numbered() && zenit.Args[0].Value == "3:407:u3-407", "and its unique number");
            var got = Again(zenit, table[3146487296].Needs, out string how); Is(how == "" && got != null && got.Count == 1 && Equal(got["club"], new ClubReference(407)), "opens on that club: " + how); Is(Pages.Built.Count > 0 && Pages.Built[^1].Guid == "0138dc731d8bd504d972f7a3168ce643", "the right page");
            Fm.Unique = r => "someone else"; Again(zenit, table[3146487296].Needs, out how); Is(how == "No longer in this game" && Pages.Built.Count == 0, "another club has that number now: " + how); Fm.Unique = r => $"u{r.Type}-{r.Index}";
        }

        // every page: about somebody else, about us, and with one thing missing at a time
        int kept = 0; var no = new Dictionary<string, int>();
        foreach (var (uid, row) in table)
        {
            Clean(); var with = row.Needs.Select(n => (n.Name, Of(n.Name))).ToList(); Open(uid, with); f = Now();
            bool live = row.Needs.Any(n => n.Must && Of(n.Name).GetType() == typeof(Il2CppSystem.Object));
            Is((f.Page == null) == live && (f.Why != "") == live, $"{uid} ({string.Join(",", row.Needs)}): {f.Why} {f.Said}");
            if (f.Page == null) { no[f.Why] = no.GetValueOrDefault(f.Why) + 1; continue; }
            kept++;
            MarkPages.Number(f); MarkPages.Numbered();
            var got = Again(f.Page, row.Needs, out string how);
            Is(how == "" && got != null, $"{uid} opens: {how}");
            foreach (var (n, v) in with) Is(got != null && (v.GetType() == typeof(Il2CppSystem.Object) ? !got.ContainsKey(n) : got.TryGetValue(n, out var g) && Equal(g, v)), $"{uid} opens with its {n}");
            Is(Now().Page is { } again && again.Same(f.Page), $"{uid}: known again as the page that is kept");

            foreach (var gone in row.Needs)       // not on the page at all, or there with nothing in it
                for (int k = 0; k < 2; k++)
                {
                    Clean(); Open(uid, with.Where(w => k == 1 || w.Name != gone.Name).Select(w => (w.Name, w.Name == gone.Name ? null : w.Item2))); var g = Now();
                    Is(gone.Must ? g.Page == null && g.Why.StartsWith("Couldn't read") : g.Page != null && g.Page.Args.All(a => a.Name != gone.Name), $"{uid} without its {gone.Name}: {g.Why} {g.Said}");
                }
        }
        Console.WriteLine($"{kept} of {table.Count} pages can be kept; the rest: {string.Join(", ", no.Select(x => $"{x.Value} \"{x.Key}\""))}");

        // ours, as the tabs open them: by alias, so it is always the club he has by then
        Clean(); var game = Bindings.Child(Bindings.RootKey, "game"); var club = Bindings.Child(game, "Club", OurClub);
        Open(3146487296, new[] { ("club", (object)club) }, "Roda JC: Club Site"); f = Now(); Is(f.Page?.Args.Count == 1 && f.Page.Args[0] == new MarkBook.Arg("club", 'm', "club") && !f.Page.OfOne, "our own club by name: " + f.Said);
        // the page is no longer open, or open again as another one: what FM noted is enough
        Pages.Open.Clear(); f = Now(); Is(f.Page?.Args[0].Kind == 'm', "from the history's alias: " + f.Said + f.Why);
        Clean(); Open(3146487296, new[] { ("club", (object)new ClubReference(407)) }); Pages.Open[0].Identifier = 5; f = Now(); Is(f.Page?.Args[0].Value == "3:407:" && Out.Lines.Any(l => l.Contains("in the history as")), "from the history's value: " + f.Why);
        // the club stands on what the page hangs under, not on the page
        Clean(); var above = Bindings.Child(Bindings.RootKey, "above"); Bindings.Child(above, "club", new TypedValue(new ClubReference(88))); Open(3146487296, Array.Empty<(string, object)>(), under: above); f = Now(); Is(f.Page?.Args[0].Value == "3:88:", "from further up, where FM's page finds it: " + f.Why + f.Said);
        // asked, not answered yet
        Clean(); Open(3146487296, new[] { ("club", (object)Bindings.Child(game, "Slow")) }); f = Now(); Is(f.Page == null && f.Why == "Couldn't read which club", "nothing there yet: not kept: " + f.Why);
        // the tab he is on goes with it, a list's filter doesn't
        Clean(); Open(420575744, new[] { ("comp", (object)new CompReference(12)), ("SelectedSiteTab", 2), ("sortedby", 4) }); f = Now(); Is(string.Join(",", f.Page.Args.Select(a => a.Name)) == "comp,SelectedSiteTab", "the tab too: " + string.Join(",", f.Page.Args.Select(a => a.Name)));
        // the next opponent, whoever that is by then
        Clean(); Open(242408448, new[] { ("team", (object)new TeamReference(1701)) }, "PSV: Team Report"); f = Now(); Is(f.Next?.Args[0] == new MarkBook.Arg("team", 'm', "opponent") && f.Next.Title == "Next opponent: Team Report", "next opponent: " + f.Next?.Title);
        Next.V = new TeamReference(1800); var then = Again(f.Next, table[242408448].Needs, out _); Is(then != null && Equal(then["team"], new TeamReference(1800)), "another one a week later");
        // a pop-up over the page; no page at all; one that can't be a bookmark
        Clean(); Open(3146487296, new[] { ("club", (object)new ClubReference(407)) }); History.m_history.Add(new PanelHistoryNode { PanelID = 1, Layer = new() { Name = "PopupCard" } }); Is(Now()?.Page?.Uid == 3146487296, "the page under a pop-up");
        Clean(); Is(Now() == null, "no page"); Open(12345, Array.Empty<(string, object)>()); Is(Now().Why == "This page can't be a bookmark", "not in the table");

        Console.WriteLine($"{_n - _bad} of {_n} as they should be"); return _bad == 0 ? 0 : 1;
    }
}
