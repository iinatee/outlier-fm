using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// What is kept of FM's messages (MessageBook), how it is found again, and which rows FM's own list shows
public class MessageBookTests
{
    private const string Name = "\x01\x03\x07\n\td\ud83d\x02\u00cd\u00f1igo Dom\u00ednguez\x01";
    private static KeptMessage M(int uid, int day = 20270331, string title = "Scouting Finished", string time = "10:53", string from = "Markus Kr\u00f6sche", string body = "Body", params int[] tags) =>
        new() { Key = MessageRule.Key(uid, day, title), Uid = uid, Day = day, Time = time, From = from, FromRaw = from, Title = title, Body = body, Tags = tags.ToList() };
    private static (MessageBook, List<string>) New(params KeptMessage[] l)
    {
        var lines = new List<string> { MessageBook.Begin("29/10/2026|17-8-2026|Arsenal|24:12") }; var b = MessageBook.Read(lines); foreach (var m in l) lines.Add(b.Keep(m)); return (b, lines);
    }

    [Fact]
    public void What_is_written_comes_back_whole_with_fms_links_in_it()
    {
        var m = M(7, body: $"Crystal Palace's {Name} has gone.\n\nC:\\x\u2028 \\0041 \ud83d\ude00", tags: new[] { 15, 27 }); var (_, lines) = New(m); Assert.All(lines, l => Assert.DoesNotContain('\n', l));
        var utf = lines.Select(l => System.Text.Encoding.UTF8.GetString(System.Text.Encoding.UTF8.GetBytes(l))); var b = MessageBook.Read(utf); var r = Assert.Single(b.All);
        Assert.Equal((m.Key, 7, 20270331, "10:53", m.From, m.Title, m.Body), (r.Key, r.Uid, r.Day, r.Time, r.From, r.Title, r.Body)); Assert.Equal(new[] { 15, 27 }, r.Tags); Assert.Equal("29/10/2026|17-8-2026|Arsenal|24:12", b.Career); Assert.Equal(0, b.Odd);
    }

    [Fact]
    public void A_line_cut_short_costs_that_line_alone()
    {
        var (_, lines) = New(M(1), M(2)); lines[2] = lines[2][..20]; lines.Add(New(M(3)).Item2[1]);
        var b = MessageBook.Read(lines); Assert.Equal(new[] { 1, 3 }, b.All.Select(m => m.Uid)); Assert.Equal(1, b.Odd);
        Assert.Throws<FormatException>(() => MessageBook.Read(new[] { "something else" })); Assert.Throws<FormatException>(() => MessageBook.Read(Array.Empty<string>()));
    }

    // What FM calls a thing, as its logs of Edit Search have it: kinds of number and numbers, the kind of thing among them. 0.60.1 read a field that FM never fills: all 75 had no number
    [Theory]
    [InlineData("825307168:70,1852404845:4711", 4711)]
    [InlineData("825307168:70,1852404845:-3", -3)]
    [InlineData("1752393074:4711,825307168:70", 4711)]
    [InlineData("825307168:70,1:5,1852404845:4711", 4711)]
    [InlineData("825307168:70", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void A_message_is_told_by_the_number_fm_gives_it(string called, int no) => Assert.Equal(no, MessageRule.Number(called));

    [Fact]
    public void Several_numbers_or_a_nought_make_one_that_stays_the_same()
    {
        int a = MessageRule.Number("825307168:70,1:5,2:6"), b = MessageRule.Number("825307168:70,1:5,2:7"), none = MessageRule.Number("825307168:70,1852404845:0"); Assert.NotEqual(0, a); Assert.NotEqual(a, b); Assert.NotEqual(0, none); Assert.Equal(a, MessageRule.Number("1:5,2:6"));
    }

    [Fact]
    public void A_message_under_a_new_number_isnt_kept_twice()
    {
        var (b, _) = New(M(1, body: "one"), M(2, body: "two")); var again = b.All.First(); var m = new KeptMessage { Key = "9:x", Uid = 9, Day = again.Day, Time = again.Time, Title = again.Title, Body = again.Body };
        Assert.Same(again, b.Twin(m, Array.Empty<string>())); Assert.Null(b.Twin(m, new[] { again.Key })); m.Body = "another"; Assert.Null(b.Twin(m, Array.Empty<string>())); m.Body = ""; Assert.Null(b.Twin(m, Array.Empty<string>()));
    }

    [Fact]
    public void Archived_put_back_and_deleted_are_remembered()
    {
        var a = M(1); var c = M(2); var d = M(3); var (b, lines) = New(a, c, d);
        lines.Add(b.Archive(a.Key, "x.png", 1480.5f)); lines.Add(b.Archive(c.Key, "", 0)); lines.Add(b.Back(c.Key)); lines.Add(b.Archive(d.Key, "", 0)); lines.Add(b.Delete(d.Key)); Assert.Equal((2, 1), (b.Count, b.Mine));
        b = MessageBook.Read(lines); Assert.Equal((2, 1), (b.Count, b.Mine)); var r = b.Of(a.Key); Assert.True(r.Mine); Assert.Equal(("x.png", 1480.5f), (r.Pic, r.PicW)); Assert.False(b.Of(c.Key).Mine);
        Assert.True(b.Gone(d.Key)); Assert.False(b.Gone(a.Key)); Assert.Null(b.Of(d.Key));
    }

    [Fact]
    public void A_message_read_again_keeps_its_place_in_the_archive()
    {
        var a = M(1, body: "first"); var (b, _) = New(a, M(2)); b.Archive(a.Key, "p.png", 10); b.Keep(M(1, body: "second")); Assert.Equal(2, b.Count); Assert.True(b.Of(a.Key).Mine); Assert.Equal("second", b.Of(a.Key).Body); Assert.Equal(1, b.Mine);
    }

    [Fact]
    public void The_file_is_the_careers_own()
    {
        const string one = "29/10/2026|17-8-2026|Arsenal|24:12", two = "29/10/2026|17-8-2026|Liverpool|24:13", day = "29/10/2026";
        Assert.Equal("b", MessageRule.Whose(new[] { ("a", two), ("b", one) }, one)); Assert.Null(MessageRule.Whose(new[] { ("a", two) }, one)); Assert.Equal("a", MessageRule.Whose(new[] { ("a", day) }, one));
        Assert.Null(MessageRule.Whose(new[] { ("a", two), ("b", one) }, day)); Assert.NotEqual(MessageRule.FileOf(one), MessageRule.FileOf(two));
    }

    [Fact]
    public void The_list_is_newest_first_and_narrowed_by_all_that_is_chosen()
    {
        var (b, _) = New(M(1, 20270222, "Training Review", tags: 14), M(2, tags: 13), M(3, time: "9:05", tags: 2), M(4, 20260801, "Welcome", body: $"Meet {Name}."), M(5, time: "10:53"));
        List<int> Show(bool mine = false, int kind = -1, string season = "", string find = "") => MessageRule.Show(b, mine, kind, season, find).ConvertAll(m => m.Uid);
        Assert.Equal(new[] { 5, 2, 3, 1, 4 }, Show()); Assert.Equal(new[] { 1 }, Show(kind: 14)); Assert.Empty(Show(mine: true)); Assert.Equal(new[] { 4 }, Show(find: "inigo DOMINGUEZ")); Assert.Equal(new[] { 1 }, Show(find: "krosche review"));
        b.Archive(M(2).Key, "", 0); Assert.Equal(new[] { 2 }, Show(mine: true)); Assert.Equal(5, Show(season: "2026/27").Count); Assert.Empty(Show(season: "2025/26"));
        Assert.Equal(new[] { ("2026/27", 5) }, MessageRule.Seasons(b)); Assert.Equal(new[] { 2, 13, 14 }, MessageRule.KindsOf(b).Select(k => k.Tag));
    }

    [Theory]
    [InlineData(20270630, "2026/27")] [InlineData(20270701, "2027/28")] [InlineData(20991231, "2099/00")] [InlineData(0, "")]
    public void A_season_goes_from_july_to_june(int day, string season) => Assert.Equal(season, MessageRule.Season(day));

    [Fact]
    public void Paragraphs_keep_their_links_and_a_link_that_leads_elsewhere_becomes_words()
    {
        string raw = $"One {Name} and {Name}.\r\n\n  \n<b>Two</b><br>Three"; var p = MessageRule.Parts(raw); Assert.Equal(3, p.Count); Assert.Equal("One \u00cd\u00f1igo Dom\u00ednguez and \u00cd\u00f1igo Dom\u00ednguez.\nTwo\nThree", MessageRule.Plain(raw));
        Assert.Equal(new[] { "\u00cd\u00f1igo Dom\u00ednguez", "\u00cd\u00f1igo Dom\u00ednguez" }, MessageRule.Links(p[0])); string one = MessageRule.Only(p[0], i => i == 1); Assert.Equal($"One \u00cd\u00f1igo Dom\u00ednguez and {Name}.", one);
        Assert.Equal(p[0], MessageRule.Only(p[0], _ => true)); Assert.Equal("data without words", MessageRule.Plain("\u0001data without words")); Assert.Empty(MessageRule.Parts(null));
    }

    [Theory]
    [InlineData("Dom\u00ednguez", "\u00cd\u00f1igo Dom\u00ednguez", true)] [InlineData("I. Dominguez", "\u00cd\u00f1igo Dom\u00ednguez", true)] [InlineData("Dom\u00ednguez", "Bukayo Saka", false)] [InlineData("Palace", "Crystal Palace", true)] [InlineData("Saka", "", false)] [InlineData("", "Saka", false)]
    public void A_link_is_followed_only_to_who_it_names(string words, string name, bool same) => Assert.Equal(same, MessageRule.Names(words, name));

    [Fact]
    public void Fms_list_is_left_alone_unless_something_in_it_is_archived()
    {
        var l = new[] { 5, 6, 7, 8 }; Assert.Null(InboxRule.Left(l, _ => false)); Assert.Equal(new[] { 0, 2 }, InboxRule.Left(l, u => u % 2 == 0)); Assert.Empty(InboxRule.Left(l, _ => true));
        var left = new List<int> { 0, 2, 3 }; Assert.Equal(new[] { -1, 0, 1, 1, 2, 2 }, new[] { -1, 0, 1, 2, 3, 9 }.Select(i => InboxRule.Place(left, i))); Assert.Equal(-1, InboxRule.Place(new List<int>(), 3)); Assert.Equal(3, InboxRule.Place(null, 3));
    }

    [Theory]
    [InlineData(200, 300, 700, 0)] [InlineData(200, 900, 700, 400)] [InlineData(1200, 2500, 700, 3000)] [InlineData(50, 60, 700, 0)]
    public void The_cards_are_taken_whole_slice_after_slice(float top, float high, float view, float end)
    {
        var s = SliceRule.Of(top, high, view, end); Assert.NotEmpty(s); float at = 0;
        foreach (var (scroll, from, to) in s) { Assert.Equal(at, from, 0.01f); Assert.InRange(scroll, 0, end); Assert.True(top + from >= scroll - 0.01f && top + to <= scroll + view + 0.01f); at = to; }
        Assert.Equal(high, at, 0.01f);
    }

    [Fact]
    public void Every_kind_has_a_name_and_an_unknown_one_none() { Assert.Equal(32, MessageRule.Kinds.Length); Assert.Equal(("Transfers", "Staff Advice", "", ""), (MessageRule.Kind(15), MessageRule.Kind(27), MessageRule.Kind(-1), MessageRule.Kind(99))); }

    // A file as 0.60.2 wrote it, letter for letter (made-up words): the number FM's name for it gave then, one archived with its picture, one put back, one deleted
    [Fact]
    public void A_file_of_0_60_2_still_opens()
    {
        string file = "olr-messages 1\t3.7.2026|24\n"
            + "m\t-1290488713:20270101:a1b2c3d4\t-1290488713\t20270101\t8:05\tNico Armstrong\t\\0001\\0005\\0002Nico Armstrong\\0001\t2\tNXGN 2027\tThe list with \\0001\\0006\\0002Somebody\\0001.\\000a\\000aMore.\n"
            + "m\t77:20261230:0011aabb\t77\t20261230\t9:00\tThe club\t\t23,27\tWelcome\tHello.\nm\t78:20261231:ffee0011\t78\t20261231\t9:10\tThe club\t\t\tGone\tBye.\n"
            + "a\t-1290488713:20270101:a1b2c3d4\t-1290488713-20270101-a1b2c3d4.png\t1564\na\t77:20261230:0011aabb\t\t0\ni\t77:20261230:0011aabb\nx\t78:20261231:ffee0011\n";
        var b = MessageBook.Read(file.Split('\n')); Assert.Equal((2, 1, 0), (b.Count, b.Mine, b.Odd)); var m = b.Of("-1290488713:20270101:a1b2c3d4"); Assert.True(m.Mine); Assert.Equal(1564, m.PicW); Assert.Equal("8:05", m.Time);
        Assert.Equal("Somebody", Assert.Single(MessageRule.Links(m.Body))); Assert.Equal(2, MessageRule.Parts(m.Body).Count); Assert.True(b.Gone("78:20261231:ffee0011")); Assert.Equal(new[] { 23, 27 }, b.Of("77:20261230:0011aabb").Tags);
        // FM's own number is read first since: the same message under the new number is found as the one there is, with its picture
        var again = new KeptMessage { Key = "4711:20270101:a1b2c3d4", Uid = 4711, Day = m.Day, Time = m.Time, Title = m.Title, Body = m.Body }; Assert.Same(m, b.Twin(again, new List<string>()));
    }
}

// The page of the archive (ArchivePlan), and the picture of a message's cards (SliceRule)
public class ArchivePlanTests
{
    private static ArchiveFacts Facts(int n = 6, string menu = "", float list = 474, float card = 1540)
    {
        var b = MessageBook.Read(new[] { MessageBook.Begin("c") });
        for (int i = 0; i < n; i++) { var m = new KeptMessage { Uid = i + 1, Day = i < n / 2 ? 20270228 : 20270331, Time = $"{8 + i % 10}:00", From = "Markus Kr\u00f6sche", Title = $"Title {i} that is long enough to need all the room there is in a row", Body = $"One \x01\x05\x02Saka\x01 two.\n\nThree.", Tags = new() { i % 32 }, Key = $"k{i}" }; b.Keep(m); if (i % 2 == 0) b.Archive(m.Key, "p.png", 600); }
        var f = new ArchiveFacts { Book = b, Show = MessageRule.Show(b, false, -1, "", ""), Menu = menu, InFm = true, List = (14, 14, list, 863), Card = (list + 31, 14, card, 863) };
        f.Sel = f.Show[0]; f.Parts = MessageRule.Parts(f.Sel.Body).ConvertAll(p => new Named { Raw = p, Name = ManagerPlan.Prose(p), Many = true }); return f;
    }
    private static IEnumerable<Bx> All(Bx b) { yield return b; foreach (var k in b.Every()) foreach (var q in All(k)) yield return q; }
    private static List<string> Acts(Bx b) => All(b).Where(k => k.Do != null).Select(k => k.Do).Distinct().ToList();

    private static void In(Bx p) { if (p.Kids == null) return; foreach (var k in p.Kids) { Assert.True(k.W > 0 && k.H > 0, $"{k.Text} {k.W}x{k.H}"); Assert.True(k.X >= -0.1f && k.X + k.W <= p.W + 0.6f && (p.Scrolls || k.Y >= -0.1f && k.Y + k.H <= p.H + 0.6f), $"{k.Key} '{k.Text}' {k.X},{k.Y} {k.W}x{k.H} in {p.Key} {p.W}x{p.H}"); In(k); } }

    // While FM has a message its own stands on the right: nothing of ours lies there, and what can be done with it stands under the list
    [Fact]
    public void Beside_fms_own_message_only_the_list_is_ours()
    {
        var f = Facts(); f.Live = true; f.Card = (0, 0, 474, 863); f.List = (0, 0, 474, 863); f.Sel = f.Show[0]; var page = ArchivePlan.Build(f, 474, 863); In(page);
        Assert.DoesNotContain(page.Kids, k => k.Key is "card" or "text" or "under"); var a = Acts(page); Assert.Contains("delete", a); Assert.DoesNotContain("open", a); f.Sure = true; Assert.Contains("gone", Acts(ArchivePlan.Build(f, 474, 863)));
        var rows = page.Kids.Find(k => k.Key == "rows"); var live = page.Kids.Find(k => k.Key == "live"); Assert.True(rows.Y + rows.H <= live.Y);
        f.Sure = false; f.Opening = true; Assert.DoesNotContain("delete", Acts(ArchivePlan.Build(f, 474, 863))); f.Sel = null; Assert.DoesNotContain(ArchivePlan.Build(f, 474, 863).Kids, k => k.Key == "live");
    }

    // Who a kept text names stands under it, each to be pressed; FM's card hangs on a player's icon alone
    [Fact]
    public void Who_a_kept_text_names_can_be_pressed_under_it()
    {
        foreach (float card in new[] { 640f, 1540f })
        {
            var f = Facts(card: card); f.Sel = f.Show[0]; for (int i = 0; i < 24; i++) f.People.Add((new Named("Somebody With A Name " + i) { Ref = "x" }, i % 2 == 0));
            var page = ArchivePlan.Build(f, f.Card.X + card + 14, 891); In(page); var text = page.Kids.Find(k => k.Key == "text").Kids[0]; var chips = text.Kids.Where(k => k.Do?.StartsWith("who:") == true).ToList();
            Assert.Equal(Enumerable.Range(0, 24).Select(i => "who:" + i), chips.Select(c => c.Do)); Assert.All(chips, c => Assert.True(c.X + c.W <= text.W - 12)); Assert.Equal(12, chips.Count(c => c.Kids.Exists(k => k.Icon != null)));
            for (int i = 1; i < 24; i++) Assert.True(chips[i].Y > chips[i - 1].Y || chips[i].X >= chips[i - 1].X + chips[i - 1].W);
        }
        var g = Facts(); g.Sel = g.Show[0]; g.InFm = false; Assert.Contains("FM no longer has it", ArchivePlan.Can(g)); g.Said = "FM didn't open that name."; Assert.Equal(g.Said, ArchivePlan.Can(g));
    }

    [Fact]
    public void One_link_of_a_text_is_taken_out_by_itself()
    {
        string raw = "a \u0001\u0005\u0002Rice\u0001 and \u0001\u0006\u0002Ben White\u0001."; Assert.Equal("\u0001\u0005\u0002Rice\u0001", MessageRule.One(raw, 0)); Assert.Equal("\u0001\u0006\u0002Ben White\u0001", MessageRule.One(raw, 1)); Assert.Equal("", MessageRule.One(raw, 2)); Assert.Equal("", MessageRule.One(null, 0));
    }

    [Theory]
    [InlineData(474, 1540)] [InlineData(430, 1010)] [InlineData(300, 380)]
    public void Nothing_stands_outside_what_it_is_in(float list, float card)
    {
        foreach (string menu in new[] { "", "kind", "season" })
        {
            var f = Facts(menu: menu, list: list, card: card); var page = ArchivePlan.Build(f, f.Card.X + card + 14, 891); Assert.DoesNotContain(page.Kids, k => k.Key == null);
            In(page); var rows = page.Kids.Find(k => k.Key == "rows").Kids[0]; for (int i = 0; i < rows.Rows; i++) { var r = rows.Row(i); Assert.True(r.X + r.W <= rows.W); Assert.Equal(i * ArchivePlan.Unit, r.Y); foreach (var k in r.Kids ?? new()) Assert.True(k.X >= 0 && k.X + k.W <= r.W + 0.6f, k.Text); }
        }
    }

    // FM's list as in the picture of 2 Jan 2027: 476 wide, its title and its number end at 95; the small one has tabs and buttons alone
    [Fact]
    public void The_switch_stands_where_fms_list_has_room()
    {
        float w = ArchivePlan.SwitchW; var p = ArchivePlan.SwitchAt((208, 476), (303, 88), 383, (425, 120)); Assert.NotNull(p); Assert.Equal(88, p.Value.Y); Assert.True(p.Value.X >= 307 && p.Value.X + w <= 208 + 476 - 10);
        Assert.Null(ArchivePlan.SwitchAt((208, 476), (670, 88), 383, (425, 120))); Assert.Null(ArchivePlan.SwitchAt((208, 200), (250, 88), null, null)); Assert.Null(ArchivePlan.SwitchAt((208, 476), null, null, null));
        var small = ArchivePlan.SwitchAt((0, 400), null, 120, (340, 40)); Assert.NotNull(small); Assert.True(small.Value.X >= 128 && small.Value.X + w <= 332); Assert.Null(ArchivePlan.SwitchAt((0, 400), null, 200, (290, 40)));
    }

    [Fact]
    public void A_month_takes_one_row_and_a_message_three()
    {
        var f = Facts(); var u = ArchivePlan.Units(f.Show); Assert.Equal(2 + 6 * 3, u.Count); Assert.Equal(("March 2027", "February 2027"), (u[0].Month, u[10].Month)); Assert.Same(f.Show[3], u[11].M);
        Assert.Equal(0, ArchivePlan.At(f.Show, f.Show[0], 200)); Assert.InRange(ArchivePlan.At(f.Show, f.Show[3], 200), 11 * ArchivePlan.Unit + ArchivePlan.Row - 200, 11 * ArchivePlan.Unit);
    }

    [Fact]
    public void What_can_still_be_done_is_said_plainly()
    {
        var f = Facts(); f.Sel = f.Show.First(m => m.Mine); f.Pic = new Dots { W = 4, H = 4, Rgba = new byte[64] }; Assert.Equal("Archived by you. The cards are a picture from that day. Names in the text still open.", ArchivePlan.Can(f)); Assert.Contains("open", Acts(ArchivePlan.Build(f, 2059, 891)));
        f.Pic = null; f.Sel = f.Show.First(m => !m.Mine); f.Parts = f.Parts.ConvertAll(p => new Named(p.Name)); Assert.Equal("Kept as text by itself.", ArchivePlan.Can(f)); f.InFm = false; var page = ArchivePlan.Build(f, 2059, 891); Assert.DoesNotContain("open", Acts(page)); Assert.Contains(All(page), b => b.TipTitle?.StartsWith("FM no longer has this message") == true);
    }

    [Fact]
    public void Deleting_asks_a_second_press()
    {
        var f = Facts(); Assert.Contains("delete", Acts(ArchivePlan.Build(f, 2059, 891))); f.Sure = true; var a = Acts(ArchivePlan.Build(f, 2059, 891)); Assert.Contains("gone", a); Assert.DoesNotContain("delete", a);
    }

    [Fact]
    public void A_message_that_waits_for_an_answer_cant_be_archived()
    {
        string Do(ArchiveAt at) => ArchivePlan.Button(at).Kids?.Select(k => k.Do).FirstOrDefault(d => d != null);
        Assert.Equal(new[] { null, "press", null, null, "press", "press" }, Enum.GetValues<ArchiveAt>().Select(Do)); Assert.Equal("Back to inbox", ArchivePlan.Says(ArchiveAt.Done).Words);
    }

    [Fact]
    public void The_picture_is_put_together_and_loses_its_empty_ground()
    {
        // two parts of 10 dots across: 3 rows with a card of 4 dots at the left in the upper one, and 5 empty rows
        byte[] Part(int h, Func<int, int, bool> card) { var o = new byte[10 * h * 4]; for (int y = 0; y < h; y++) for (int x = 0; x < 10; x++) for (int k = 0; k < 4; k++) o[((h - 1 - y) * 10 + x) * 4 + k] = (byte)(k == 3 ? 255 : card(x, y) ? 200 : 20); return o; }
        var all = SliceRule.Join(new() { (Part(3, (x, _) => x < 4), 3), (Part(9, (x, y) => x < 4 && y < 1), 9) }, 10, out int h); Assert.Equal(12, h); Assert.Equal(200, all[(11 * 10) * 4]); Assert.Equal(200, all[(8 * 10) * 4]); Assert.Equal(20, all[(7 * 10) * 4]);
        var (cut, w, high) = SliceRule.Crop(all, 10, 12); Assert.Equal((8, 8), (w, high)); Assert.Equal(w * high * 4, cut.Length); Assert.Equal(200, cut[(high - 1) * w * 4]); Assert.Equal(20, cut[4 * 4 + (high - 1) * w * 4]);
        var none = Part(4, (_, _) => false); Assert.Equal((10, 4), (SliceRule.Crop(none, 10, 4).W, SliceRule.Crop(none, 10, 4).H));
    }
}
