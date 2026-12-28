using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Outlier;
using Xunit;

namespace Outlier.Tests;

public class HiddenRuleTests
{
    [Fact]
    public void ThirteenOfThemInTwoColumnsWithTheThreeThatAreGoodWhenLow()
    {
        Assert.Equal(13, HiddenRule.Items.Length); Assert.Equal("Temperament", HiddenRule.Items[HiddenRule.Person - 1].Name);
        Assert.Equal(new[] { "Controversy", "Dirtiness", "Injury proneness" }, HiddenRule.Items.Where(i => i.Low).Select(i => i.Name));
        Assert.All(HiddenRule.Items, i => Assert.Equal(i.Low, i.Means.EndsWith("Lower is better.")));
        Assert.Equal(20, HiddenRule.Shade(HiddenRule.Items[2], 1)); Assert.Equal(1, HiddenRule.Shade(HiddenRule.Items[0], 1));
    }

    [Theory]
    [InlineData(null, 0)] [InlineData(0d, 0)] [InlineData(-1d, 0)] [InlineData(21d, 0)] [InlineData(double.NaN, 0)] [InlineData(1d, 1)] [InlineData(20d, 20)]
    public void OnlyOneToTwentyIsAnAttribute(double? said, int v) => Assert.Equal(v, HiddenRule.Value(said));

    [Fact]
    public void WhatFmSaysWinsOverWhatIsRead()
    {
        Assert.Equal(new[] { 5, 7 }, HiddenRule.Both(new[] { 5, 0 }, new[] { 6, 7 })); Assert.Equal(new[] { 5, 0 }, HiddenRule.Both(new[] { 5, 0 }, null));
        Assert.False(HiddenRule.Whole(null)); Assert.False(HiddenRule.Whole(new int[13])); Assert.True(HiddenRule.Whole(Enumerable.Repeat(7, 13).ToArray()));
    }

    [Fact]
    public void TheChoiceIsRememberedAndStartsOnWhatWasThere()
    {
        foreach (HiddenRule.Part p in Enum.GetValues(typeof(HiddenRule.Part))) Assert.Equal(p, HiddenRule.Read(HiddenRule.Word(p)));
        Assert.Equal(HiddenRule.Part.Start, HiddenRule.Read(null)); Assert.Equal(HiddenRule.Part.Start, HiddenRule.Read("anything")); Assert.Equal(HiddenRule.Part.Hidden, HiddenRule.Read(" Hidden "));
        foreach (bool wide in new[] { true, false })
        {
            var parts = HiddenRule.Parts(wide).Select(p => p.Of).ToArray(); Assert.Equal(HiddenRule.Part.Start, parts[0]);
            foreach (HiddenRule.Part p in Enum.GetValues(typeof(HiddenRule.Part))) Assert.Contains(HiddenRule.On(p, wide), parts);
        }
    }

    // Rice in the run of 28 Dec 2026, FM's own numbers in its editor and what lay at each place. Whoever doesn't have the editor has only these for a proof: the
    // places used before gave one of nine, so the switch would never have come for them
    [Theory]
    [InlineData("Heading", 0x12)] [InlineData("Movement", 0x15)] [InlineData("Passing", 0x16)] [InlineData("PenaltyTaking", 0x17)] [InlineData("Corners", 0x2A)] [InlineData("Teamwork", 0x2B)] [InlineData("WorkRate", 0x2C)]
    public void TheAttributesInSightAreReadWhereFmKeepsThem(string name, int at)
    {
        Assert.Contains(("Attribute" + name, at), PlayerMemory.InSight); Assert.Equal(9, PlayerMemory.InSight.Select(s => s.At).Distinct().Count());
        Assert.All(PlayerMemory.InSight, s => Assert.DoesNotContain(s.At, PlayerMemory.Others));
    }

    [Fact]
    public void OnlyExactAttributesProveAnythingAndMostOfThemMustBeTheSame()
    {
        var five = Enumerable.Range(8, 5).Select(v => (v, v, v)).ToList();
        Assert.Equal(HiddenRule.Proof.Right, HiddenRule.Prove(five)); Assert.Equal(HiddenRule.Proof.None, HiddenRule.Prove(five.Take(4)));
        Assert.Equal(HiddenRule.Proof.None, HiddenRule.Prove(five.Select(f => (f.Item1 - 2, f.Item1 + 2, 1)))); Assert.Equal(HiddenRule.Proof.None, HiddenRule.Prove(five.Select(f => (0, 0, f.Item3))));
        // one or two of the nine that differ say nothing about the rest; more of them do
        Assert.Equal(HiddenRule.Proof.Right, HiddenRule.Prove(five.Append((9, 9, 10)))); Assert.Equal(HiddenRule.Proof.Right, HiddenRule.Prove(five.Append((9, 9, 10)).Append((9, 9, 10))));
        Assert.Equal(HiddenRule.Proof.Wrong, HiddenRule.Prove(five.Concat(Enumerable.Repeat((9, 9, 10), 3)))); Assert.Equal(HiddenRule.Proof.Wrong, HiddenRule.Prove(Enumerable.Repeat((9, 9, 10), 9)));
        Assert.Equal(HiddenRule.Proof.None, HiddenRule.Prove(five.Take(3).Append((9, 9, 10))));
    }

    [Fact]
    public void TheNamesFitTheirColumns()
    {
        // 21:9: half of 417 less the gap; 16:9: 146 and 168 (HiddenView). 10 at the sides, 24 for the number
        for (int i = 0; i < HiddenRule.Items.Length; i++)
        {
            Assert.True(ClubSceneWide(HiddenRule.Items[i].Name, 14) <= 200 - 34, HiddenRule.Items[i].Name);
            Assert.True(ClubSceneWide(HiddenRule.Items[i].Name, 13) <= (i < HiddenRule.Person ? 146 : 168) - 34, HiddenRule.Items[i].Name);
        }
        Assert.True(HiddenRule.Parts(false).Sum(p => ClubSceneWide(p.Name, 13, true) + 10) <= 326);
        // the note under the five at the right is no higher than the eight at the left and what the chart leaves (180)
        Assert.True(5 * HiddenRule.RowH + 5 + Math.Ceiling(ClubSceneWide(HiddenRule.Note, 12) / (168 - 24 - 12)) * 16 <= 185);
    }
    private static float ClubSceneWide(string s, float size, bool bold = false) => Sheet.Wide(s, size, bold);

    // ---- what is read: a memory made for the test, with one player at number 3 of the people

    private sealed class Memory
    {
        public const long Module = 0x7FF800000000, Table = 0x20000000, List = 0x21000000, Body = 0x22000000, Own = 0x23000000;
        private readonly SortedDictionary<long, byte> _at = new();
        public void Put(long at, long v) => Put(at, BitConverter.GetBytes(v));
        public void Put(long at, params byte[] b) { for (int i = 0; i < b.Length; i++) _at[at + i] = b[i]; }
        public bool Look(long at, byte[] into) { for (int i = 0; i < into.Length; i++) { if (!_at.TryGetValue(at + i, out into[i])) return false; } return true; }

        public Memory(bool playing = true, bool hundred = false)
        {
            Put(Module + PlayerMemory.People, Table); Put(Table, Module + PlayerMemory.PeopleIs); Put(Module + PlayerMemory.Playing, (byte)(playing ? 1 : 0));
            // in a game the list is one further on
            Put(Table + 0x80, Own); long list = playing ? Own : Table + 0x60; Put(list, List); Put(list + 8, List + 5 * 8);
            for (int i = 0; i < 5; i++) Put(List + i * 8, i == 3 ? Body + PlayerMemory.Record : 0);
            Put(Body, new byte[PlayerMemory.Size]);
            Put(Body, Module + PlayerMemory.PlayerIs); Put(Body + 8, Module + PlayerMemory.PartsAre); Put(Body + PlayerMemory.Record, Module + PlayerMemory.RecordIs); Put(Body + PlayerMemory.PersonAt, Module + PlayerMemory.PersonIs);
            Put(Body + PlayerMemory.Hundred, (byte)(hundred ? 0x80 : 0));
            for (int i = 0; i < 0x48; i++) Put(Body + PlayerMemory.Marks + i, (byte)((i % 20 + 1) * (hundred ? 5 : 1)));
            for (int i = 0; i < 8; i++) Put(Body + PlayerMemory.Self + i, (byte)(i + 11));
        }
    }
    private static PlayerMemory Read(Memory m, int index, out string why) => PlayerMemory.Of(m.Look, Memory.Module, index, out why);

    [Theory]
    [InlineData(true, false)] [InlineData(true, true)] [InlineData(false, false)]
    public void APlayersNumbersAreRead(bool playing, bool hundred)
    {
        var p = Read(new Memory(playing, hundred), 3, out string why); Assert.Null(why);
        // adaptability, ambition, controversy (kept last), loyalty, pressure, professionalism, sportsmanship, temperament
        Assert.Equal(new[] { 11, 12, 18, 13, 14, 15, 16, 17 }, p.Hidden.Take(8));
        Assert.Equal(new[] { 0x3B, 0x38, 0x3E, 0x3F, 0x40 }.Select(i => i % 20 + 1), p.Hidden.Skip(8));
        Assert.Equal(PlayerMemory.InSight.Select(s => s.At % 20 + 1), p.Seen);
    }

    [Theory]
    [InlineData(1, 1)] [InlineData(7, 1)] [InlineData(8, 2)] [InlineData(50, 10)] [InlineData(53, 11)] [InlineData(97, 19)] [InlineData(98, 20)] [InlineData(100, 20)]
    public void OutOfAHundredAsFmRoundsIt(int kept, int shown) => Assert.Equal(shown, PlayerMemory.Of20(kept));

    [Fact]
    public void WhateverIsntWhereItWasGivesNothing()
    {
        Assert.Null(Read(new Memory(), 2, out _)); Assert.Null(Read(new Memory(), 5, out _)); Assert.Null(Read(new Memory(), -1, out _)); Assert.Null(Read(new Memory(), int.MaxValue, out _));
        Assert.Null(PlayerMemory.Of(new Memory().Look, 0, 3, out _)); Assert.Null(PlayerMemory.Of((_, _) => false, Memory.Module, 3, out _));
        // each head in turn is another's: a coach, a player who also coaches, another version of FM
        foreach (long at in new[] { Memory.Table, Memory.Body, Memory.Body + 8, Memory.Body + PlayerMemory.Record, Memory.Body + PlayerMemory.PersonAt })
        {
            var m = new Memory(); m.Put(at, Memory.Module + 0x1234); Assert.Null(Read(m, 3, out string why)); Assert.NotNull(why);
        }
        foreach (byte v in new byte[] { 0, 21, 255 }) { var m = new Memory(); m.Put(Memory.Body + PlayerMemory.Self + 2, v); Assert.Null(Read(m, 3, out _)); }
    }

    // it reads and never writes, and leaves the in-game editor and FM's check on it alone
    [Fact]
    public void NothingIsWritten()
    {
        string dir = Path.Combine(Path.GetDirectoryName(Here())!, "..", "Outlier"), all = File.ReadAllText(Path.Combine(dir, "HiddenView.cs")) + File.ReadAllText(Path.Combine(dir, "PlayerMemory.cs"));
        foreach (string no in new[] { "WriteProcessMemory", "VirtualProtect", "Marshal.Write", "unsafe", "InGameEditor", "GetProcAddress" }) Assert.DoesNotContain(no, all);
    }
    private static string Here([System.Runtime.CompilerServices.CallerFilePath] string f = "") => f;
}
