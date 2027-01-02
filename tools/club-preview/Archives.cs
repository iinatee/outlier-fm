using System;
using System.Collections.Generic;
using System.Linq;
using Outlier;

// The archive of messages, with made-up ones
internal static class Archives
{
    private static string L(string s) => "\x01\x05\x02" + s + "\x01";
    private static ArchiveFacts Facts(bool wide, string menu = "", bool mine = false, int kind = -1, string find = "", int sel = 0, bool sure = false, bool? inFm = true, int many = 1)
    {
        var b = MessageBook.Read(new[] { MessageBook.Begin("made up") });
        var all = new (string From, string Title, int Tag, int Day, string Time, bool Mine)[]
        {
            ("Markus Krösche", "Domínguez to join Liverpool as assistant manager", 15, 20270331, "10:53", true), ("Bernardo Cueva", "Development Advice", 27, 20270331, "9:00", false), ("Nico Armstrong", "NXGN 2027: The 50 best wonderkids in football", 2, 20270331, "9:00", true),
            ("Markus Krösche", "Scouting Finished", 13, 20270322, "8:30", false), ("Jordi Melero", "Key Findings after the match", 9, 20270314, "20:10", false), ("Jordi Melero", "Monthly Performance Analyst Report", 3, 20270228, "8:46", false), ("Íñigo Domínguez", "Training Review", 14, 20270222, "8:00", false),
            ("Markus Krösche", "International Round-Up", 3, 20270209, "8:00", false), ("Darren Powell", "Available first team players for Under 21s match", 28, 20260830, "8:38", false), ("Crystal Palace", "Welcome to the club", 23, 20260701, "8:00", false),
        };
        for (int k = 0; k < many; k++) foreach (var a in all)
        {
            var m = new KeptMessage { Uid = k * 100 + a.Tag, Day = a.Day, Time = a.Time, From = a.From, FromRaw = a.From, Title = a.Title, Tags = new() { a.Tag }, Key = $"{k}:{a.Title}" };
            m.Body = $"Crystal Palace's {L("Íñigo Domínguez")} has agreed a deal with {L("Liverpool")}.\n\n{L("Domínguez")} rejected the offer of new contract from {L("Crystal Palace")}.\n\nWe've been informed that {L("Domínguez")} put plenty of thought into accepting {L("Liverpool")}'s offer over ours, with it being a close call for him to make. He had three weeks to think it over, spoke with the board twice in that time and asked for more say in who is signed.\n\nThe deal is worth £2.5M.\n\n{L("Domínguez")} has put pen to paper on a four year deal worth £18.5K p/w.";
            b.Keep(m); if (a.Mine) b.Archive(m.Key, "x.png", 640);
        }
        var f = new ArchiveFacts { Book = b, Mine = mine, Kind = kind, Season = "2026/27", Find = find, Menu = menu, Sure = sure, InFm = inFm, List = wide ? (14, 14, 474, 863) : (10, 10, 430, 800), Card = wide ? (505, 14, 1540, 863) : (452, 10, 1010, 800) };
        f.Show = MessageRule.Show(b, mine, kind, "2026/27", find); if (sel < 0 || f.Show.Count <= sel) return f;
        f.Sel = f.Show[sel]; f.From = new Named(f.Sel.From) { Ref = "player" }; f.Parts = MessageRule.Parts(f.Sel.Body).ConvertAll(p => new Named { Raw = p, Name = ManagerPlan.Prose(p), Many = true });
        if (f.Sel.Mine) { var d = f.Pic = new Dots { W = 960, H = 220, Key = "cards", Rgba = new byte[960 * 220 * 4] }; for (int y = 0; y < 220; y++) for (int x = 0; x < 960; x++) { int at = (y * 960 + x) * 4; bool card = x % 490 < 464 && y > 4; d.Rgba[at] = (byte)(card ? 0x24 : 0x16); d.Rgba[at + 1] = (byte)(card ? 0x2e : 0x1e); d.Rgba[at + 2] = (byte)(card ? (y > 180 ? 0x50 : 0x3c) : 0x28); d.Rgba[at + 3] = 255; } }
        return f;
    }
    internal static IEnumerable<(string, Bx)> Pages()
    {
        yield return ("archive-219", ArchivePlan.Build(Facts(true, many: 12), 2060, 890)); yield return ("archive-169", ArchivePlan.Build(Facts(false, kind: 28, sel: 0, inFm: false, sure: true), 1472, 820));
        yield return ("archive-menu", ArchivePlan.Build(Facts(false, menu: "kind", sel: 1), 1472, 820)); yield return ("archive-none", ArchivePlan.Build(Facts(false, find: "zzz", sel: -1), 1472, 820));
        var live = Facts(true, many: 12, sel: 2); live.Live = true; live.List = live.Card = (0, 0, 474, 863); yield return ("archive-live", ArchivePlan.Build(live, 474, 863));
        var old = Facts(true, many: 12, sel: 1, inFm: false); old.People = new[] { ("Íñigo Domínguez", false), ("Adam Wharton", true), ("Eberechi Eze", true), ("Marc Guéhi", true) }.Select(p => (new Named(p.Item1) { Ref = "player" }, p.Item2)).ToList(); yield return ("archive-old", ArchivePlan.Build(old, 2060, 890));
        yield return ("archive-switch", ArchivePlan.Switch(false)); foreach (var a in new[] { ArchiveAt.Can, ArchiveAt.Must, ArchiveAt.Working, ArchiveAt.Done, ArchiveAt.Failed }) yield return ("archive-button-" + a.ToString().ToLowerInvariant(), ArchivePlan.Button(a));
    }
}
