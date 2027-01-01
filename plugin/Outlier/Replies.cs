using System;

namespace Outlier;

// One ask for a figure of FM's, and whose FM's answer is, now that what FM calls is used for one ask after another (Spares says why).
// F: what FM is handed, V: what it answers with. No Unity: tested with an FM that answers late.
//
// When a piece is free. FM keeps an ask of one answer in the figure's own list and takes it out of there before it calls (Node.NotifyDataChanged, 27.2.1: RemoveCallbackSwapBack,
// then the call). That list is the only place it has it in, so once it was called FM holds nothing of it. It then rests for five seconds more. An ask let go of without an answer
// is NOT free: FM may still be at it, so its piece goes to nobody until FM has called it.
//
// Should that be wrong somewhere, an answer could come to a piece that is with another ask by then. FM says with each answer which figure it is of (the figure's own number, which
// nothing else has), and the ask knows the number it waits for:
//  * its own: taken, and the piece is free;
//  * that of the ask the piece was with before: late. It goes to nobody, the ask goes on waiting for its own, the log says so, and from then on each ask has a piece of its own;
//  * neither: taken, as it always was, but the piece stays with this ask, so if its own comes as well it is taken too.
internal class Ask<F, V> where F : class
{
    public string Path = "";
    public Action<V> Sink;
    public ulong Figure;            // the number FM answers under. 0: not known yet, FM is only being asked
    public bool Stands;             // the piece is this ask's for good: FM says the figure again and again, or none is used twice
    internal Replies<F, V>.Piece On;
    protected internal virtual void Came() { }      // FM has answered
    protected internal virtual void Over() { }      // and that was all it had to say
}

internal sealed class Replies<F, V> where F : class
{
    internal sealed class Piece
    {
        public readonly F Fms;
        internal Ask<F, V> For;
        internal ulong Before; internal string Was = "";      // the figure it was called for last
        internal Piece(Replies<F, V> home) => Fms = home._make((figure, value) => home.Hears(this, figure, value));
    }

    private readonly Func<Action<ulong, V>, F> _make;
    private readonly Func<double> _clock;
    private readonly Action<string> _say;
    private readonly bool _again;
    private readonly Spares<Piece> _spares = new();
    private int _apart;

    // again: [Views] AsksReused. Off, every ask has a piece of its own, which stays with it, as in 0.57.0
    public Replies(Func<Action<ulong, V>, F> make, Func<double> clock, Action<string> say, bool again) { _make = make; _clock = clock; _say = say; _again = again; }

    public bool Again => _again && !_spares.Off;
    public string Count => $"{_spares.Asked} asks so far with {_spares.Made} pieces{(_apart > 0 ? $" ({_apart} kept apart)" : "")}{(Again ? "" : ", none used again")}";
    public int Asked => _spares.Asked;
    public int Made => _spares.Made;

    public void Give(Ask<F, V> ask)
    {
        if (!Again) ask.Stands = true;
        ask.On = _spares.Take(_clock(), () => new Piece(this)); ask.On.For = ask;
    }

    private void Hears(Piece on, ulong figure, V value)
    {
        var ask = on.For;
        if (ask == null) { Wrong($"FM answered {on.Was} a second time, while its piece was with nobody"); return; }
        bool over = false;
        if (!ask.Stands)
        {
            over = ask.Figure == 0 || figure == ask.Figure;
            if (!over && figure == on.Before) { Wrong($"FM answered {on.Was} a second time, while its piece was with {ask.Path}: that one got nothing of it and waits on"); return; }
            if (!over) { ask.Stands = true; if (_apart++ < 6) _say($"asks: FM answered {ask.Path} under another number than asked ({figure:x} for {ask.Figure:x}): taken, and its piece stays with it"); }
        }
        ask.Came();
        if (over) { on.For = null; on.Before = figure; on.Was = ask.Path; ask.Over(); _spares.Back(on, _clock()); }
        try { ask.Sink?.Invoke(value); } catch (Exception e) { _say($"ask {ask.Path}: sink error {e.Message}"); }
        if (over) ask.Sink = null;
    }

    private void Wrong(string what) { if (_spares.Stray()) _say($"asks: {what}, after {_spares.Asked} asks. From now on each has a piece of its own, as in 0.57.0"); }
}
