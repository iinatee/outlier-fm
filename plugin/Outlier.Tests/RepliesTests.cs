using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Outlier.Tests;

// Whose an answer of FM's is, with the pieces FM calls used again (Replies). The one thing that must never be: a figure of one ask on the page of another.
public class RepliesTests
{
    // FM as far as it matters here: it has an ask in the figure's list, takes it out and then calls. And one that doesn't keep to that
    private sealed class Fm
    {
        private readonly List<(ulong Figure, Action<ulong, int> Piece)> _open = new();
        public void Has(ulong figure, Action<ulong, int> piece) => _open.Add((figure, piece));
        public void Says(ulong figure, int value) { foreach (var o in _open.Where(o => o.Figure == figure).ToList()) { _open.Remove(o); o.Piece(figure, value); } }
    }

    private sealed class One : Ask<Action<ulong, int>, int> { public int Cames, Overs; protected internal override void Came() => Cames++; protected internal override void Over() => Overs++; }

    private double _now;
    private readonly List<string> _log = new();
    private readonly Fm _fm = new();
    private Replies<Action<ulong, int>, int> _a;
    public RepliesTests() => _a = new(f => f, () => _now, _log.Add, true);

    private (One Ask, List<int> Got) Ask(string path, ulong figure, bool stands = false)
    {
        var got = new List<int>(); var ask = new One { Path = path, Sink = got.Add, Stands = stands };
        _a.Give(ask); _fm.Has(figure, ask.On.Fms); ask.Figure = figure;
        return (ask, got);
    }

    [Fact]
    public void A_late_answer_is_not_the_next_asks()
    {
        var a = Ask("Saka.Goals", 1); var piece = a.Ask.On; _fm.Says(1, 20);
        _now = 6; var b = Ask("Rice.Assists", 2); Assert.Same(piece, b.Ask.On);      // the piece has gone on to another ask

        piece.Fms(1, 21);                                                             // and FM calls it for the first one again
        Assert.Empty(b.Got); Assert.Equal(new[] { 20 }, a.Got); Assert.Equal(0, b.Ask.Cames);
        Assert.Contains("FM answered Saka.Goals a second time, while its piece was with Rice.Assists", Assert.Single(_log));

        _fm.Says(2, 7); Assert.Equal(new[] { 7 }, b.Got);                             // its own comes all the same
        _now = 100; var c = Ask("Odegaard.Goals", 3); Assert.NotSame(piece, c.Ask.On); Assert.False(_a.Again);
        _fm.Says(3, 1); _now = 200; Assert.NotSame(c.Ask.On, Ask("Odegaard.Assists", 4).Ask.On);      // none is used twice from then on
        Assert.Single(_log);
    }

    [Fact]
    public void A_late_answer_while_the_piece_rests_goes_to_nobody()
    {
        var a = Ask("Saka.Goals", 1); var piece = a.Ask.On; _fm.Says(1, 20); piece.Fms(1, 21);
        Assert.Equal(new[] { 20 }, a.Got); Assert.Contains("while its piece was with nobody", Assert.Single(_log)); Assert.False(_a.Again);
    }

    [Fact]
    public void An_ask_let_go_of_without_an_answer_keeps_its_piece_until_FM_has_called_it()
    {
        var a = Ask("Saka.Goals", 1); var piece = a.Ask.On; a.Ask.Sink = null;        // its page is gone
        _now = 1000; Assert.NotSame(piece, Ask("Rice.Assists", 2).Ask.On);
        _fm.Says(1, 20); Assert.Empty(a.Got); Assert.Equal(1, a.Ask.Overs); Assert.Empty(_log);
        _now = 1006; Assert.Same(piece, Ask("Rice.Goals", 3).Ask.On);
    }

    [Fact]
    public void An_answer_under_a_number_nobody_knows_is_taken_and_the_own_one_after_it_too()
    {
        var a = Ask("Saka.Club.Name", 1); var piece = a.Ask.On;
        piece.Fms(9, 5); _fm.Says(1, 6);
        Assert.Equal(new[] { 5, 6 }, a.Got); Assert.Contains("(9 for 1)", Assert.Single(_log)); Assert.Contains("1 kept apart", _a.Count);
        _now = 100; Assert.NotSame(piece, Ask("Rice.Goals", 2).Ask.On); Assert.True(_a.Again);      // only this piece is out of use
    }

    [Fact]
    public void The_same_figure_asked_for_twice_is_answered_twice()
    {
        var a = Ask("Saka.Goals", 1); _fm.Says(1, 20); _now = 6; var b = Ask("Saka.Goals", 1);
        Assert.Same(a.Ask.On, b.Ask.On); _fm.Says(1, 21); Assert.Equal(new[] { 21 }, b.Got); Assert.Empty(_log);
    }

    [Fact]
    public void What_FM_says_again_and_again_keeps_its_piece()
    {
        var a = Ask("game.ActiveRuleGroups", 1, stands: true); a.Ask.On.Fms(1, 1); a.Ask.On.Fms(1, 2);
        Assert.Equal(new[] { 1, 2 }, a.Got); Assert.Equal(0, a.Ask.Overs); _now = 100; Assert.NotSame(a.Ask.On, Ask("Saka.Goals", 2).Ask.On); Assert.Empty(_log);
    }

    [Fact]
    public void Somebody_who_asks_on_from_within_an_answer_gets_another_piece()
    {
        var a = Ask("Saka.Club", 1); (One Ask, List<int> Got) b = default; a.Ask.Sink = _ => b = Ask("Arsenal.Name", 2);
        var piece = a.Ask.On; _fm.Says(1, 20); Assert.NotSame(piece, b.Ask.On); _fm.Says(2, 3); Assert.Equal(new[] { 3 }, b.Got);
    }

    [Fact]
    public void Switched_off_every_ask_has_a_piece_of_its_own_and_hears_all_FM_says()
    {
        _a = new(f => f, () => _now, _log.Add, false);
        var all = Enumerable.Range(1, 50).Select(i => { _now = i * 10; var x = Ask("f" + i, (ulong)i); _fm.Says((ulong)i, i); return x; }).ToList();
        Assert.Equal(50, all.Select(x => x.Ask.On).Distinct().Count()); Assert.Equal(50, _a.Made);
        all[0].Ask.On.Fms(1, 77); Assert.Equal(new[] { 1, 77 }, all[0].Got); Assert.Empty(_log); Assert.Contains("none used again", _a.Count);
    }

    [Fact]
    public void A_fault_in_a_page_leaves_the_piece_free()
    {
        var a = Ask("Saka.Goals", 1); a.Ask.Sink = _ => throw new InvalidOperationException("no page"); _fm.Says(1, 20);
        Assert.Equal("ask Saka.Goals: sink error no page", Assert.Single(_log)); _now = 6; Assert.Same(a.Ask.On, Ask("Rice.Goals", 2).Ask.On);
    }

    [Fact]
    public void An_evening_of_asks_each_gets_its_own_figure()
    {
        var order = new Random(4); var open = new List<(ulong Figure, List<int> Got)>(); ulong next = 1; int wrong = 0, right = 0;
        for (_now = 0; _now < 600; _now += 0.02)
        {
            for (int i = 0; i < 12; i++) { var x = Ask("f", next); open.Add((next++, x.Got)); }
            while (open.Count > 40) { int at = order.Next(open.Count); var o = open[at]; open.RemoveAt(at); _fm.Says(o.Figure, (int)o.Figure); if (o.Got.Count == 1 && o.Got[0] == (int)o.Figure) right++; else wrong++; }
        }
        Assert.Equal(0, wrong); Assert.True(right > 350_000); Assert.InRange(_a.Made, 1, 4000); Assert.Empty(_log);
    }
}
