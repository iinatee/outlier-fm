using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace Outlier;

// The injured on FM's own pitch of Tactics in a match (owner 29 Dec 2026: "It's really unclear when a player is injured - Inacio in this situation"; "Build both as drawn"). FM has a small
// flag there, to the right of the face, which is where our mark out of ten stands (matchtactics.py): it lay under it. Ours stands to the left of the face, with a ring round it, and the
// name of one who has to come off stands on red. Who is whose marker is known from the places (Standing), how badly he is hurt from FM's squad (MatchNow.Mate).
internal static partial class MatchShape
{
    private sealed class HurtMark { public VisualElement Of, Cross, Ring, Bar; public int Level; public bool Card; }
    private static readonly List<HurtMark> _hurt = new(); private static int _hurtFaults;

    private static void Hurts(State s)
    {
        if (_hurtFaults > 2) return;
        try
        {
            var marks = s.Field?.Marks; if (marks == null) { Healed(); return; }
            for (int i = _hurt.Count - 1; i >= 0; i--) { var h = _hurt[i]; if (h.Of.panel == null || !marks.Exists(e => e.Pointer == h.Of.Pointer)) { Heal(h); _hurt.RemoveAt(i); } }
            for (int i = 0; i < marks.Count; i++)
            {
                int no = s.Field.No[i]; var m = no > 0 ? s.F.Of(no)?.M : null; int level = m is { Hurt: true, Red: false } ? m.Knock ? 1 : 2 : 0; bool card = m is { Yellow: true };
                var h = _hurt.Find(q => q.Of.Pointer == marks[i].Pointer); if (h == null && level == 0) continue; if (h != null && h.Level == level && h.Card == card) continue;
                if (h != null) { Heal(h); _hurt.Remove(h); } if (level == 0) continue;
                var face = marks[i].Q("OlrFace", (string)null); var row = face?.hierarchy.parent; if (row == null) continue;
                h = new HurtMark { Of = marks[i], Level = level, Card = card, Cross = Cross(level == 1, card), Ring = face.Q("PersonPicture", (string)null), Bar = level == 2 ? marks[i].Q(null, "tactics-visualiser-player-bottom") : null };
                row.hierarchy.Add(h.Cross); var hue = KeyFindings.Plain(MatchGrid.HarmLine(level == 1));
                if (h.Ring != null) { var r = h.Ring.style; r.borderTopColor = hue; r.borderRightColor = hue; r.borderBottomColor = hue; r.borderLeftColor = hue; } if (h.Bar != null) h.Bar.style.backgroundColor = hue;
                _hurt.Add(h); Note($"on the pitch: number {no} {(level == 1 ? "has a knock" : "is injured")}{(h.Ring == null ? ", no picture found" : "")}{(level == 2 && h.Bar == null ? ", no name bar found" : "")}");
            }
        }
        catch (Exception e) { _hurtFaults++; Note($"the injured on the pitch: {Hover.FirstLine(e.Message)} {ClubPage.Where(e)}"); }
    }

    // As FM's squad mark is a filled square: a cross on red, or an orange one within a line
    private static VisualElement Cross(bool knock, bool card)
    {
        const float d = 20, arm = 12, thick = 4; float beside = card ? 34 / 2f + 21 : 34 / 2f + 5;      // the face is 34 wide (pitch.py); a yellow card stands close to it
        var ink = KeyFindings.Plain(knock ? Olr.Still : Olr.White); var c = new VisualElement { name = "OlrHurt", pickingMode = PickingMode.Ignore }; var s = c.style;
        s.position = Position.Absolute; s.right = new Length(50, LengthUnit.Percent); s.marginRight = beside; s.top = 11; s.width = d; s.height = d; s.backgroundColor = KeyFindings.Plain(knock ? Olr.Knock : Olr.Harm);
        s.borderTopLeftRadius = 4; s.borderTopRightRadius = 4; s.borderBottomLeftRadius = 4; s.borderBottomRightRadius = 4; float line = knock ? 1.5f : 0;
        if (knock) { s.borderTopWidth = line; s.borderRightWidth = line; s.borderBottomWidth = line; s.borderLeftWidth = line; s.borderTopColor = ink; s.borderRightColor = ink; s.borderBottomColor = ink; s.borderLeftColor = ink; }
        foreach (var (w, h) in new[] { (arm, thick), (thick, arm) })
        {
            var b = new VisualElement { pickingMode = PickingMode.Ignore }; b.style.position = Position.Absolute; b.style.width = w; b.style.height = h; b.style.left = (d - w) / 2 - line; b.style.top = (d - h) / 2 - line; b.style.backgroundColor = ink; c.hierarchy.Add(b);
        }
        return c;
    }

    // FM keeps its markers and uses them again, outside a match too: nothing of ours stays on one
    private static void Healed() { foreach (var h in _hurt) Heal(h); _hurt.Clear(); }
    private static void Heal(HurtMark h)
    {
        try { h.Cross?.RemoveFromHierarchy(); } catch { }
        try { if (h.Ring != null) { var r = h.Ring.style; r.borderTopColor = StyleKeyword.Null; r.borderRightColor = StyleKeyword.Null; r.borderBottomColor = StyleKeyword.Null; r.borderLeftColor = StyleKeyword.Null; } } catch { }
        try { if (h.Bar != null) h.Bar.style.backgroundColor = StyleKeyword.Null; } catch { }
    }
}
