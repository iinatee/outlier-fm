using System;
using System.Collections.Generic;
using System.Linq;
using FM.Game;
using FM.GamePlugin;
using FM.UI;
using SI.Bindable;
using SI.Core;
using SI.Interop;
using UnityEngine;

namespace Outlier;

// The Traits tab of Individual Training: which traits FM lets the player start on or unlearn, and doing it. FM keeps them as the entries of one of its actions, PersonTrainingNewPreferredMove
// ("Start New Trait Training" and "Remove Trait" of its Actions menu). They are read as that menu reads them, and the one pressed is sent on as the menu sends it
internal static partial class TrainingRead
{
    private const uint TraitAct = TrainingPlan.Act.Trait; private static int _traits, _teach;
    private static bool Traits(Part p, string id)
    {
        if (ManOf(id) is not { Src: TypedValue src } || Fm.AsTyped(GameReference.GetInstance()) is not { } game) return false; var a = p.A; TypedValue action = null; var now = At(); var items = new List<NxgnItem>(); bool list = false; var could = new List<string>();
        void Ask(TypedValue who)
        {
            var at = a.At = At(("id", TypedValue.Create((int)TraitAct)), ("records", who)); action = null; items = new();
            a.Ask(game, "Action", v => { if (action != null || v.Get() == null) return; action = Fm.Rewrap(v); var into = items; Entries(action, "Items", into, 0, at); }, true, at);
        }
        void Entries(TypedValue of, string path, List<NxgnItem> into, int depth, ClubAsk.Place at) => a.List(of, path, rows =>
        {
            if (into.Count > 0) return;
            foreach (var r in rows)
            {
                var row = Fm.Rewrap(r) ?? r; var i = new NxgnItem(); into.Add(i); if (MenuRows.Fill(i, row)) continue; a.Text(row, "Text", s => i.Text = s, true, at); a.Ask(row, "Disabled", v => i.Off = ClubAsk.Yes(v), false, at);
                a.Num(row, "ID", n => i.Id = MenuRows.Whole(n), false, at); a.Num(row, "Event", n => i.Event = MenuRows.Whole(n), false, at); a.Ask(row, "ActionData", v => i.Data = Fm.Rewrap(v), false, at); if (depth < 3 && i.Under.Count == 0) Entries(row, "ChildList", i.Under, depth + 1, at);
            }
        }, depth == 0, at, 80);
        static bool Comes(NxgnItem i) => i.Text == "" || !i.Off && i.Event == 0 && i.Under.Count == 0 || i.Under.Exists(Comes);
        // one player as FM's button gives him; where FM has nothing for that, as a list of one, as its tables do
        p.More = () => { if (items.Count > 0 || list) return false; list = true; var one = new Il2CppSystem.Collections.Generic.List<TypedValue>(); one.Add(src); Ask(Fm.AsTyped(one)); return true; };
        p.Waits = () => items.Count == 0 || items.Exists(Comes); p.Live = false;
        p.Put = () =>
        {
            if (ManOf(id) is not { } m) return; var menu = TraitRule.Read(items, m.Traits); m.Offers = menu.Offers; m.Drops = menu.Drops; m.Stop = menu.Stop; m.TraitsAct = action; m.OffersIn = true;
            // while he is learning one FM's menu only stops it: those he could learn, to look at
            if (m.Offers.Count == 0) foreach (string s in could.Distinct()) m.Offers.Add(new TrainTrait { Name = s, Idle = true });
            TraitRule.Suggest(m.Offers, m);
            if (_traits++ < 4) Out.Line($"training: traits: FM offers {NxgnRule.Say(items)}{(list ? " (asked as a list)" : "")}"); if (_traits <= 8) Out.Line($"training: traits: {m.Offers.Count} to start on, {m.Offers.Count(o => o.Data is NxgnItem { Goes: true })} of them can be pressed, {m.Drops.Count} to unlearn, for '{m.Role}' suggested: {string.Join(", ", m.Offers.Where(o => o.Score > 0).OrderByDescending(o => o.Score).Select(o => o.Name))}");
        };
        a.List(src, "PlayerTraining.Traits.AddableTraits", rows => { could.Clear(); foreach (var r in rows) a.Text(r, "Text", s => { if (s != "") could.Add(s.Trim()); }, false, now); }, false, now, 80);
        Ask(src); return true;
    }

    // A trait is started on, unlearned or stopped. The page says so at once; what FM says counts again once it is something new, or four seconds later
    private static (string Id, string Was, string Want, float At) _taught;
    private static string Taught(string id, string says)
    {
        if (_taught.Id != id) return says; float since = Time.realtimeSinceStartup - _taught.At; if (says == _taught.Was && says != _taught.Want && since < 4f) return _taught.Want;
        if (_teach++ < 12) Out.Line($"training: traits: FM says '{says}' {since * 1000:0} ms after the press, asked for '{_taught.Want}'"); if (says != _taught.Want && since >= 4f) TrainingWrite.Tell("FM did not take the change"); _taught = default; return says;
    }
    internal static void Teach(TrainMan m, string verb, string name, float now)
    {
        if (m == null) return; var i = verb == "notrait" ? m.Stop : verb == "untrait" ? m.Drops.GetValueOrDefault(name) : m.Offers.Find(o => o.Name == name)?.Data as NxgnItem; if (i is not { Goes: true } || (m.TraitsAct as TypedValue)?.Get()?.TryCast<InteropReference>() is not { } action) { Note($"traits: '{name}' can't be pressed"); return; }
        PluginContextActionsModule.HandleActionEvent((ActionID)(i.Id != 0 ? i.Id : TraitAct), i.Event, action, i.Data as TypedValue); if (_teach++ < 12) Out.Line($"training: traits: '{i.Text}' is pressed");
        _taught = (m.Id, m.Trait, verb == "notrait" ? "" : name, now); m.Trait = _taught.Want; Version++; _later.RemoveAll(x => x.Id == m.Id); foreach (float by in new[] { 0.5f, 1.5f, 4.2f, 10f }) _later.Add((now + by, m.Id));
    }
}
