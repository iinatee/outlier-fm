using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Outlier;

// The words at the right of drop-down menu rows (Menus.cs puts them there). No game types here (tests).
// Nathan 21 Dec 23:02 "They often lack detail/where to click"; 23:07 "New style with details".
// Every fact is a figure FM gave; a row whose figure is not known shows nothing. Rows are known by FM's English names, so
// in another language the menus keep the new look without the facts.
internal static class MenuFacts
{
    internal enum Fact { None, Players, OnLoan, Injured, NextMatch, TransferBudget, ScoutingBudget, Ending, Unread }

    // What our club's figures are now ("" or -1: not known).
    internal sealed class Club
    {
        public int Players = -1, OnLoan = -1, Injured = -1, Ending = -1, Unread = -1;
        public string Opponent = "", When = "", Symbol = "";
        public double Transfer = double.NaN, Scouting = double.NaN;
    }

    // 0.19: a figure asked for again stands as it was until FM gives the new one, so none blinks and none waits for another. One that FM
    // answers with nothing goes after a second (its value may follow the empty answer), one it doesn't answer after eight.
    internal sealed class Standing
    {
        internal const float Empty = 1f, Silent = 8f;
        private readonly Dictionary<string, (float By, Action Clear)> _open = new();

        public void Asked(string what, float now, Action clear) => _open[what] = (now + Silent, clear);
        public void Said(string what) => _open.Remove(what);
        public void Nothing(string what, float now, Action clear) { if (!_open.TryGetValue(what, out var o) || o.By > now + Empty) _open[what] = (now + Empty, clear); }
        public void Clear() => _open.Clear();

        // Each frame. True: a figure went
        public bool Look(float now)
        {
            if (_open.Count == 0) return false;
            List<string> gone = null;
            foreach (var e in _open) if (now >= e.Value.By) (gone ??= new()).Add(e.Key);
            if (gone == null) return false;
            foreach (var what in gone) { _open[what].Clear(); _open.Remove(what); }
            return true;
        }
    }

    // When our club's figures are read again. Figures: the dozen for the menus, two tabs and the list's tooltips. All: with the club itself, which may be another, and
    // the players' contracts, two asks for each player.
    internal enum Reading { None, Figures, All }
    internal sealed class Readings
    {
        internal const float Again = 4f, Turned = 0.4f, Old = 120f, Try = 5f, Long = 20f;
        private const int Most = 60;
        private bool _day, _full, _turned;
        private float _at = -100f, _allAt = -100f, _turnAt = -100f;
        private int _tries;

        public void Day() { _day = true; _tries = 0; }                       // a Continue
        public bool AfterDay => _day;
        public void Turn(float now) { _turned = true; _turnAt = now; }       // another page

        // known: there are figures. card: the Continue card is up, days may still be going by. quiet: FM isn't filling a screen
        public Reading Due(float now, bool known, bool card, Func<bool> quiet)
        {
            if (!known) return !card && now - _allAt >= Try && _tries <= Most && quiet() ? Reading.All : Reading.None;
            if (card) return now - _at >= Long ? Reading.Figures : Reading.None;
            if (_day) return Reading.Figures;
            if (_full && quiet()) return Reading.All;
            if (!_turned || now - _turnAt < Turned) return Reading.None;
            if (now - _allAt >= Old && quiet()) return Reading.All;
            return now - _at >= Again ? Reading.Figures : Reading.None;
        }

        public void Begun(Reading what, float now, bool known, bool card)
        {
            if (what == Reading.None) return;
            _at = now; _turned = false;
            if (what == Reading.All) { _allAt = now; _full = _day = false; _tries = known ? 0 : _tries + 1; }
            else if (_day && !card) { _day = false; _full = true; }           // the rest once it is quiet
        }
    }

    // 0.19.1: when the unread messages are asked for again (Mail.cs). FM reads a message at a press, a key or Continue, and brings new ones
    // with the days: for a while after any of those, and with the messages open, it is asked many times a second.
    internal sealed class MailPace
    {
        internal const float Quick = 0.05f, Open = 0.1f, Else = 0.5f, Card = 1f, Linger = 1.5f;
        private float _at = -100f, _quickTo = -100f;

        public void Stir(float now) => _quickTo = now + Linger;
        public bool Due(float now, bool open, bool card) => now - _at >= (card ? Card : now < _quickTo ? Quick : open ? Open : Else) - 0.001f;
        public void Asked(float now) => _at = now;
    }

    // The fact a row of the main menu bar shows. parent: the row the side menu opened from ("" for a menu under the bar);
    // rows: the menu's row names. "Overview" and "First Team" are in several menus, so what is beside them decides.
    internal static Fact Of(string parent, ICollection<string> rows, string row)
    {
        bool top = string.IsNullOrEmpty(parent);
        switch (row)
        {
            case "First Team": return top && rows.Contains("Loans") ? Fact.Players : Fact.None;
            case "Loans": return top && rows.Contains("First Team") ? Fact.OnLoan : Fact.None;
            case "Medical Centre": return parent == "First Team" ? Fact.Injured : Fact.None;
            case "Fixture Schedule": return parent == "First Team" ? Fact.NextMatch : Fact.None;
            case "Overview": return top && rows.Contains("Player Database") ? Fact.TransferBudget : Fact.None;
            case "Scouting": return top && rows.Contains("Player Database") ? Fact.ScoutingBudget : Fact.None;
            // the pages of the Finances "Budgets" tab (navigation.py)
            case "Transfer Budget": case "Transfer Budgets": return top ? Fact.TransferBudget : Fact.None;
            case "Scouting Budget": case "Scouting Budgets": return top ? Fact.ScoutingBudget : Fact.None;
            case "Contracts": return parent == "Planner" ? Fact.Ending : Fact.None;
            default: return Fact.None;
        }
    }

    // FM's figures for cash are in pounds; in another currency they would need FM's rate, so they are left out.
    private static string Cash(double v, string symbol) => double.IsNaN(v) || symbol != "\u00a3" ? "" : ContractPlan.Money(v, symbol);

    internal static string Words(Fact f, Club c)
    {
        switch (f)
        {
            case Fact.Players: return c.Players < 0 ? "" : c.Players == 1 ? "1 player" : c.Players.ToString(CultureInfo.InvariantCulture) + " players";
            case Fact.OnLoan: return c.OnLoan < 0 ? "" : c.OnLoan == 0 ? "none out" : c.OnLoan.ToString(CultureInfo.InvariantCulture) + " out";
            case Fact.Injured: return c.Injured < 0 ? "" : c.Injured == 0 ? "none injured" : c.Injured.ToString(CultureInfo.InvariantCulture) + " injured";
            case Fact.NextMatch: return c.Opponent == "" || c.When == "" ? "" : c.Opponent + " " + char.ToLowerInvariant(c.When[0]) + c.When.Substring(1);
            case Fact.TransferBudget: return Cash(c.Transfer, c.Symbol) is { Length: > 0 } t ? t + " to spend" : "";
            case Fact.ScoutingBudget: return Cash(c.Scouting, c.Symbol) is { Length: > 0 } b ? b + " left" : "";
            case Fact.Ending: return c.Ending < 0 ? "" : c.Ending == 0 ? "none end this season" : c.Ending == 1 ? "1 ends this season" : c.Ending.ToString(CultureInfo.InvariantCulture) + " end this season";
            case Fact.Unread: return c.Unread < 0 ? "" : c.Unread == 0 ? "none unread" : c.Unread.ToString(CultureInfo.InvariantCulture) + " unread";
            default: return "";
        }
    }

    // The same figures in a word or two: the unread messages in the list down the left and the figures of two tabs (Rail.cs), and the log
    internal static string Short(Fact f, Club c)
    {
        switch (f)
        {
            case Fact.NextMatch: return c.Opponent == "" || c.When == "" ? "" : c.When.StartsWith("In ", StringComparison.Ordinal) ? c.When.Substring(3) : char.ToLowerInvariant(c.When[0]) + c.When.Substring(1);
            case Fact.TransferBudget: return Brief(c.Transfer, c.Symbol);
            case Fact.ScoutingBudget: return Brief(c.Scouting, c.Symbol);
            case Fact.Players: return Count(c.Players);
            case Fact.Ending: return Count(c.Ending);
            case Fact.Unread: return Count(c.Unread);
            case Fact.Injured: return Count(c.Injured);
            case Fact.OnLoan: return Count(c.OnLoan);
            default: return Words(f, c);
        }
    }

    // £9.17M as £9.2M, as Outlier's own pages have it
    private static string Brief(double v, string symbol) => !(v >= 1e6 && v < 9.95e6) ? Cash(v, symbol)
        : Cash(v, symbol) == "" ? "" : symbol + (Math.Round(v / 1e5, MidpointRounding.AwayFromZero) / 10).ToString("0.#", CultureInfo.InvariantCulture) + "M";

    // More room between a tab's name and its end, for the figure there (11 high, so 6.2 for each numeral, 1 from the end, 5 from the name): the
    // tab's own edge (13, navigation.uss) has room for one numeral
    internal static float TabGap(string figure) => Math.Max(0f, 6.2f * figure.Length + 6f - 13f);

    // beside a tab: only what there is to see there
    private static string Count(int n) => n <= 0 ? "" : n.ToString(CultureInfo.InvariantCulture);

    // How many contracts end in the season of the game's date. -1 when the date or any player's end date is not known: a
    // count that leaves someone out would be wrong.
    internal static int EndingThisSeason(IReadOnlyCollection<string> ends, (int Year, int Month, int Day) today)
    {
        if (today.Year == 0 || ends.Count == 0) return -1;
        int season = ContractPlan.SeasonEnd(today.Year, today.Month), n = 0;
        foreach (var e in ends)
        {
            var (y, m) = ContractPlan.ParseDate(e);
            if (y == 0 || m == 0) return -1;
            if (ContractPlan.SeasonEnd(y, m) == season) n++;
        }
        return n;
    }

    // Our players' contract ends, counted once every one is known; players on loan to us are left out. FM may say nothing about a
    // player's loan: no answer Wait seconds after the last player was asked is a no. The wait starts from the asking, not from the
    // reading's start, because FM can list the players many seconds later.
    internal sealed class Contracts
    {
        internal const float Wait = 4f;
        public int Players = -1;                        // -1 = not listed yet
        public (int Year, int Month, int Day) Today;
        public readonly Dictionary<int, string> Ends = new();
        private readonly Dictionary<int, bool> _loan = new();
        private readonly HashSet<int> _asked = new();
        private float _last;
        private int _nothing, _silent = -1;             // -1 = the wait is not over

        public void Asked(int player, float now) { _asked.Add(player); _last = now; }

        public void OnLoan(int player, string answer)
        {
            if (string.IsNullOrEmpty(answer)) { _nothing++; _loan.TryAdd(player, false); }
            else _loan[player] = answer.Equals("true", StringComparison.OrdinalIgnoreCase) || answer == "1";
        }

        public bool Due(float now) => _silent < 0 && Players > 0 && _asked.Count >= Players && _loan.Count < Players && now - _last > Wait;

        // Counted, or given up: FM needn't be asked any more
        public bool Over(float now) => Players > 0 && _asked.Count >= Players && now - _last > Wait && (Ending() >= 0 || now - _last > Long);
        private const float Long = 30f;

        public void Settle()
        {
            _silent = 0;
            for (int k = 0; k < Players; k++) if (_loan.TryAdd(k, false)) _silent++;
        }

        private List<int> Ours => _loan.Where(e => !e.Value).Select(e => e.Key).ToList();

        // -1 while a player or the date is missing
        public int Ending()
        {
            var ours = Ours;
            if (Players <= 0 || _loan.Count < Players || ours.Any(k => !Ends.ContainsKey(k))) return -1;
            return EndingThisSeason(ours.Select(k => Ends[k]).ToList(), Today);
        }

        // for the log: which step is missing
        public string Story
        {
            get
            {
                var known = Ours.Where(Ends.ContainsKey).Select(k => Ends[k]).ToList();
                return $"{Players} players, {_asked.Count} asked, {_loan.Count} known about a loan ({_nothing} empty, {(_silent < 0 ? "wait not over" : _silent + " silent")}), {Ours.Count} ours, {Ends.Count} with a date, {known.Count(e => ContractPlan.ParseDate(e) is { Item1: > 0, Item2: > 0 })} of ours read, today {(Today.Year == 0 ? "not known" : "known")}";
            }
        }
    }

    // ---- lists of money (a wage, a fee) ----

    // Whether a menu is a list of amounts: three rows or more, each one money and nothing else.
    internal static bool IsMoney(IReadOnlyList<string> rows) =>
        rows.Count >= 3 && rows.All(r => { var m = ContractPlan.ParseMoney(r); return m.Sym is { Length: 1 } && !double.IsNaN(m.Value) && (m.Unit == "" || ContractPlan.PerYear(m.Unit) > 0); });

    // The row holding exactly this amount, -1 when none does.
    internal static int Same(IReadOnlyList<string> rows, string amount)
    {
        double v = ContractPlan.ParseMoney(amount).Value;
        if (double.IsNaN(v)) return -1;
        for (int i = 0; i < rows.Count; i++) if (Math.Abs(ContractPlan.ParseMoney(rows[i]).Value - v) < 0.5) return i;
        return -1;
    }

    // The row nearest an amount paid by the same period (a wage a week against a list of weekly wages), -1 when the periods
    // differ, or when the amount lies outside the rows by more than the last step (the list may be scrolled).
    internal static int Nearest(IReadOnlyList<string> rows, string amount)
    {
        var now = ContractPlan.ParseMoney(amount);
        if (double.IsNaN(now.Value) || rows.Count < 2) return -1;
        double per = ContractPlan.PerYear(now.Unit);
        var v = rows.Select(r => ContractPlan.ParseMoney(r)).ToList();
        if (per <= 0 || v.Any(x => ContractPlan.PerYear(x.Unit) != per)) return -1;
        double lo = v.Min(x => x.Value), hi = v.Max(x => x.Value);
        if (now.Value < lo || now.Value > hi) return -1;
        int best = 0;
        for (int i = 1; i < v.Count; i++) if (Math.Abs(v[i].Value - now.Value) < Math.Abs(v[best].Value - now.Value)) best = i;
        return best;
    }

    // "£45.5K p/w" -> "£45.5K"
    internal static string Bare(string amount)
    {
        string u = ContractPlan.ParseMoney(amount).Unit;
        amount = (amount ?? "").Trim();
        return u != "" && amount.EndsWith(u, StringComparison.Ordinal) ? amount.Substring(0, amount.Length - u.Length).TrimEnd() : amount;
    }

    // ---- why a row is greyed out ----

    // FM's own reason, short enough for a menu; "" when it is not one.
    internal static string Reason(string s)
    {
        s = (s ?? "").Trim().TrimEnd('.');
        if (s.Length < 3 || s.Length > 60 || s.StartsWith("FM.") || s.StartsWith("SI.") || s.Contains('{') || !s.Any(char.IsLetter)) return "";
        return s;
    }

    // ---- the name at the top of a right-click menu ----

    // The clicked words as a heading (upper case, as every pop-up's), only when they are a name: FM made them a link, or the
    // menu's own rows use them ("Ajax" and "Ajax Overview"). A figure or a word such as "Good" in a player's row is not one.
    // 0.34: nor when a row of FM's says who it is already (Nathan 25 Dec 2026 18:41: "The name doesn't need to be repeated twice").
    internal static string Heading(string clicked, bool link, IReadOnlyCollection<string> rows)
    {
        clicked = (clicked ?? "").Trim();
        if (clicked.Length < 2 || clicked.Length > 48 || clicked.Count(char.IsLetter) < 2) return "";
        if (rows.Any(r => Same(clicked, r))) return "";
        if (!link && !rows.Any(r => Holds(r, clicked))) return "";
        return clicked.ToUpper(CultureInfo.InvariantCulture);
    }

    // One name written two ways: "L. Vušković", "Vušković, Luka" and "Luka Vušković"
    internal static bool Same(string a, string b)
    {
        static string Straight(string s)
        {
            s = (s ?? "").Trim();
            int i = s.IndexOf(", ", StringComparison.Ordinal);
            return i > 0 ? s.Substring(i + 2) + " " + s.Substring(0, i) : s;
        }
        static bool Initial(string s, string whole)
        {
            int i = s.IndexOf(". ", StringComparison.Ordinal);
            if (i is < 1 or > 4) return false;
            return whole.Length > s.Length - i && whole.StartsWith(s.Substring(0, 1), StringComparison.OrdinalIgnoreCase) && whole.EndsWith(s.Substring(i + 1), StringComparison.OrdinalIgnoreCase);
        }
        a = Straight(a); b = Straight(b);
        return a.Length > 1 && (string.Equals(a, b, StringComparison.OrdinalIgnoreCase) || Initial(a, b) || Initial(b, a));
    }

    // ---- a side menu that says the same in every row ----

    // "Available For U21 Squad", "Available For U21 Squad Until Match Fit", "Available For U21 Squad For Next Match": the first
    // row stays, the others say what they add. Only in a menu of three or more where every row begins with the whole of the first.
    // null: nothing to shorten.
    internal static string[] Shorter(IReadOnlyList<string> rows)
    {
        if (rows.Count < 3 || string.IsNullOrWhiteSpace(rows[0]) || !rows[0].Trim().Contains(' ')) return null;
        string first = rows[0].Trim();
        var to = new string[rows.Count];
        to[0] = first;
        for (int i = 1; i < rows.Count; i++)
        {
            string s = (rows[i] ?? "").Trim();
            if (s.Length < first.Length + 4 || !s.StartsWith(first + " ", StringComparison.Ordinal)) return null;
            s = s.Substring(first.Length).TrimStart();
            to[i] = char.ToUpper(s[0], CultureInfo.InvariantCulture) + s.Substring(1);
        }
        return to;
    }

    // ---- a side menu beside its menu ----

    // FM leaves 2 to 3 units between the two, and the page behind shows in it. How the side menu stands to its menu: on which side
    // of it, how far off, and whether its upper and lower corner there are beside the menu (then they are square).
    internal readonly record struct Joint(bool Right, float Gap, bool AtTop, bool AtEnd)
    {
        // the same but for a frame's rounding
        internal bool Like(Joint o) => Right == o.Right && AtTop == o.AtTop && AtEnd == o.AtEnd && Math.Abs(Gap - o.Gap) < 0.75f;
    }
    private const float MostGap = 12f, Beside = 14f;

    // both on the panel: x, y, width, height. null: they don't stand side by side
    internal static Joint? Join((float X, float Y, float W, float H) menu, (float X, float Y, float W, float H) side)
    {
        if (!(side.W > Beside) || !(side.H > Beside)) return null;
        float after = side.X - (menu.X + menu.W), before = menu.X - (side.X + side.W);
        bool right = Math.Abs(after) <= MostGap;
        float gap = right ? after : before;
        if (!(gap >= -1.5f && gap <= MostGap)) return null;   // elsewhere, or one lies over the other
        float end = side.Y + side.H, menuEnd = menu.Y + menu.H;
        if (Math.Min(end, menuEnd) - Math.Max(side.Y, menu.Y) < Beside) return null;
        return new Joint(right, gap, side.Y >= menu.Y - 0.6f, end <= menuEnd + 0.6f);
    }

    // ---- the lines between a right-click menu's groups ----

    // FM draws a line above nearly every row of the lower half ("Training", "Report", "Interaction" each stand alone), so the
    // groups look uneven. Neighbours are put together until each group has two rows, or three in a menu of nine or more; the
    // name on its own at the top keeps its line. above: whether FM has a line over each row; the answer never adds one.
    internal static bool[] Lines(IReadOnlyList<bool> above)
    {
        int n = above.Count, least = n >= 9 ? 3 : 2;
        var keep = new bool[n];
        if (n < 2) return keep;
        int start = 0, last = -1;                 // where the group being filled starts; the last line kept
        for (int i = 1; i < n; i++)
        {
            if (!above[i] || i - start < least && !(i == 1)) continue;
            keep[i] = true; last = i; start = i;
        }
        if (last > 1 && n - last < least) keep[last] = false;   // a short last group joins the one before
        return keep;
    }

    // "Available For B Team..." on a row with an arrow: the arrow says that more follows, and the dots read as a cut-off name.
    // null: nothing to take off.
    internal static string NoDots(string s)
    {
        if (s == null) return null;
        string t = s.TrimEnd();
        string cut = t.EndsWith("...", StringComparison.Ordinal) ? t.Substring(0, t.Length - 3) : t.EndsWith("\u2026", StringComparison.Ordinal) ? t.Substring(0, t.Length - 1) : null;
        cut = cut?.TrimEnd(' ', '.');
        return string.IsNullOrEmpty(cut) ? null : cut;
    }

    // The words stand in the row as whole words.
    private static bool Holds(string row, string words)
    {
        int i = (row ?? "").IndexOf(words, StringComparison.Ordinal);
        if (i < 0 || row.Length == words.Length) return false;
        int j = i + words.Length;
        return (i == 0 || !char.IsLetterOrDigit(row[i - 1])) && (j == row.Length || !char.IsLetterOrDigit(row[j]));
    }

    // "Distance/90 Minutes" -> "Distance/90": the stat picker's names on one line. Null when there is nothing to shorten.
    internal static string Per90(string s)
    {
        const string tail = "/90 Minutes";
        return s != null && s.Length > tail.Length && s.EndsWith(tail, StringComparison.Ordinal) ? s.Substring(0, s.Length - 8) : null;
    }
}
