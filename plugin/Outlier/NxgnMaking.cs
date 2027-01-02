using System;
using System.Collections.Generic;

namespace Outlier;

// What FM is asked and told for the shortlist (NxgnShortlist.cs). An answer is null until FM has given all of it
internal interface INxgnFm
{
    void AskLists(float now); List<Listing> Lists(float now);              // your players' shortlists
    void HoldLists(); bool? Held(); void LetLists();                       // your players' shortlists asked for and kept open. false: others are open beside them, and not as the players' ones
    void Make(string name);
    void AskEntries(float now); List<NxgnItem> Entries(float now);         // what FM offers for these players under "Add To Shortlist"
    void Press(NxgnItem item);
}

// "Create shortlist of 49" on the NXGN message, step by step: which shortlists there are, a new one where none has the name, FM's own entry for it, and whether they are on it. In 0.60.2 it sat on
// "Adding..." for good (owner, 2 Jan 2027), for two reasons: FM was asked again in every frame, before it could answer and before anybody looked at the clock; and FM makes a shortlist of STAFF unless
// the players' shortlists are open while it is told to (NxgnShortlist.HoldLists). So: one ask at a time, each step has an end, and all of them together have one. It ends in Done or Failed, always.
// No FM types: NxgnMakingTests has an FM that answers late, wrongly, or never.
internal sealed class NxgnMaking
{
    internal const float Patience = 4f, Proof = 8f, Limit = 18f;           // a step; until they are on it; all of it
    private const float Anew = 1.5f, Soon = 0.5f, Rest = 0.35f; private const int Frames = 12;      // when FM is asked again that hasn't answered (FmShortlists takes up to a second), and that has; how long the entries may still grow; one long frame isn't FM being late
    private enum Step { None, Look, Lists, Hold, Made, Entries, Sent }

    private readonly INxgnFm _fm; private readonly NxgnFacts _f; private readonly Action<string> _note;
    private Step _step; private float _from, _began, _asked, _now; private int _frames, _all, _want, _had, _seen; private bool _held, _offers, _only;

    internal NxgnMaking(INxgnFm fm, NxgnFacts f, Action<string> note) { _fm = fm; _f = f; _note = note; }
    internal bool Busy => _step != Step.None;
    internal void End() { Let(); _step = Step.None; }

    // It may have been made before: then the button says so
    internal void Look(float now) { if (_step != Step.None || _f.State != NxgnList.No) return; _began = now; _all = 0; _now = now; To(Step.Look); Try(() => Lists()); }

    internal void Begin(float now)
    {
        if (_f.State != NxgnList.No) return;
        _now = _began = now; _all = 0; _want = NxgnRule.ToList(_f).Count; _had = 0; _f.State = NxgnList.Working; _f.Why = "";
        _note($"{_want} players for '{_f.List}'"); To(Step.Lists); Try(Lists);
    }

    internal void Tick(float now)
    {
        if (_step == Step.None) return;
        _now = now; _frames++; _all++;
        if (now - _began > Limit && _all > Frames) { Fail($"not through after {now - _began:0.0} s, at {_step}", NoAnswer); return; }
        Try(Next);
    }
    private void Try(Action what) { try { what(); } catch (Exception e) { Fail("a fault at " + _step + ": " + e.Message.Split('\n')[0], NoAnswer); } }

    private void Next()
    {
        bool late = _now - _from > (_step == Step.Sent ? Proof : Patience) && _frames > Frames;
        switch (_step)
        {
            case Step.Look:
                if (_fm.Lists(_now) is { } were) { _step = Step.None; if (Mine(were) is { } done && NxgnRule.ToList(_f).Count is > 0 and var n && done.Count >= n) { _note($"'{_f.List}' is there already, with {done.Count}"); Done(done.Count); } }
                else if (late) _step = Step.None; else if (Due) Lists();
                return;

            case Step.Lists:
                if (_fm.Lists(_now) is not { } all) { if (late) Fail("FM doesn't say which shortlists there are", NoAnswer); else if (Due) Lists(); return; }
                if (Mine(all) is { } there) { _had = Math.Max(0, there.Count); _note($"'{_f.List}' is there already, with {there.Count}"); if (_had >= _want) Done(_had); else Offers(all); return; }
                _note($"none of the {all.Count} shortlists has the name: FM's list of them is held open"); To(Step.Hold); _held = true; _fm.HoldLists();
                return;

            case Step.Hold:
                var open = _fm.Held(); if (open != true) { if (late) Fail(open == null ? "FM doesn't say it has the list of shortlists open" : "other shortlists are open in FM: it might make one for staff", NotMade); return; }
                _fm.Make(_f.List); _note($"FM is told to make it, {(_now - _from) * 1000:0} ms later"); To(Step.Made); _asked = _now - Anew + 0.25f;
                return;

            case Step.Made:
                var now = _fm.Lists(_now);
                if (_offers && now != null && Mine(now) != null) { _note($"FM has made it, {(_now - _from) * 1000:0} ms; {now.Count} shortlists now"); Let(); Offers(now); return; }
                if (late) Fail("FM has no shortlist of that name", NotMade); else if (Due || _offers && now != null && _now - _asked > Soon) { Lists(); _offers = true; }      // (_offers: FM has been asked since it was told to)
                return;

            case Step.Entries:
                var l = _now - _asked < Rest ? null : _fm.Entries(_now); if (l != null && OrderRule.Comes(l)) l = null;
                if (l != null && OrderRule.Chosen(l, _f.List, _only) is { } its) { Press(its, l); return; }
                if (l != null && _had > 0 && OrderRule.Asks(l)) { _note($"FM offers {NxgnRule.Say(l)}: everybody it lets on '{_f.List}' is on it"); Done(_had); return; }
                if (late) { Fail("FM offers " + (l == null ? "nothing" : NxgnRule.Say(l)), NotAdded); return; }
                if (Due) { _asked = _now; _fm.AskEntries(_now); }
                return;

            case Step.Sent:
                // FM's own count of the shortlist. Where it grew and stays short of all, FM has left somebody out: that is twice the same count
                if (!_offers)
                {
                    if (_fm.Lists(_now) is { } then) { int has = Mine(then)?.Count ?? -1; if (has >= _want || has > _had && has == _seen) { Sure($"'{_f.List}' has {has}, {_had} before, {_want} asked for", has); return; } _seen = has; Again(true); }
                    else if (_now - _asked > Anew) Again(true);
                }
                // and the other proof: FM offers a shortlist only while one of them isn't on it
                else if (_fm.Entries(_now) is { } o && !OrderRule.Comes(o)) { if (_now - _asked < Rest) return; if (OrderRule.Asks(o) && OrderRule.Named(o, _f.List) == null) { Sure($"FM no longer offers '{_f.List}' for them", _seen > _had ? _seen : _want); return; } Again(false); }
                else if (_now - _asked > Anew) Again(false);
                if (late) Fail($"FM's count for it is {_seen}, {_had} before, {_want} asked for", NotAdded);
                return;
        }
    }

    internal const string NoAnswer = "FM didn't answer", NotMade = "FM made no shortlist", NotAdded = "FM didn't add them";
    private bool Due => _now - _asked > Anew;
    private void To(Step s) { _step = s; _from = _now; _frames = 0; _offers = false; }
    private void Lists() { _asked = _now; _fm.AskLists(_now); }
    private void Offers(List<Listing> all) { _only = all.Count == 1; To(Step.Entries); _asked = _now; _fm.AskEntries(_now); }
    private void Again(bool entries) { _offers = entries; _asked = _now; if (entries) _fm.AskEntries(_now); else _fm.AskLists(_now); }
    private Listing Mine(List<Listing> l) => l.Find(s => NxgnRule.Same(s.Name, _f.List));
    private void Press(NxgnItem i, List<NxgnItem> l) { _note($"FM offers {NxgnRule.Say(l)}"); _fm.Press(i); _note($"'{i.Text}' under '{_f.List}' is sent for {_want} players"); To(Step.Sent); _seen = -1; _asked = _now; _fm.AskLists(_now); }
    private void Sure(string how, int n) { _note($"{how}, {(_now - _from) * 1000:0} ms after it was sent; {_now - _began:0.0} s in all"); Done(n); }
    private void Done(int n) { Let(); _step = Step.None; _f.Added = n; _f.State = NxgnList.Done; }
    private void Let() { if (!_held) return; _held = false; try { _fm.LetLists(); } catch (Exception e) { _note("the list of shortlists isn't let go: " + e.Message.Split('\n')[0]); } }
    private void Fail(string why, string said) { bool mine = _f.State == NxgnList.Working; if (mine) _note($"given up: {why}"); Let(); _step = Step.None; if (mine) { _f.Why = said; _f.State = NxgnList.Failed; } }
}
