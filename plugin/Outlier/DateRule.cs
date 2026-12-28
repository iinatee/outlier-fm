namespace Outlier;

// Is what was read still of the day the game stands on? Free of Unity and FM types so Outlier.Tests checks it.
//
// The runner on 0.46.1, 27 Dec 2026, after a holiday of seven days to Friday 20 November: Home stood on "Today" on Tuesday 17 and "In 4 days"
// until it was left and opened again. The game's going on was told once, as FM's card came up, and Home doesn't wait longer than 20 s for the
// card to go: it was read on the Tuesday and never again. A day's Continue is over long before that, a holiday is not. Now the game's own date is
// kept in sight, and a page read on another one is read again once the game stands still.
internal sealed class DateRule
{
    public const float Still = 1f, StillUnder = 5f;   // so long without a move, and with FM's card still said to be up
    public const float Slack = 1.5f;                  // a move told of this soon after the card belongs to it

    private float _movedAt = -1000f, _wentAt = -1000f, _cardAt = -1000f;
    private string _day = "";
    private bool _loose;

    public string Date { get; private set; } = "";     // FM's own words, to the quarter of an hour

    public void Forget() { Date = _day = ""; _loose = false; _movedAt = _wentAt = _cardAt = -1000f; }

    // date: as FM says it. day: its day alone
    public void Heard(float now, string date, string day, bool card)
    {
        if (card) _cardAt = now;
        if (string.IsNullOrEmpty(date) || date == Date) return;
        bool first = Date == "", other = day != _day;
        Date = date; _day = day; _movedAt = now;
        if (!first && other && now - _cardAt > Slack) _loose = true;
    }

    public void Card(float now) => _cardAt = now;

    // Everything was told that the game goes on
    public void Went(float now) { _wentAt = now; _loose = false; }

    public bool Stands(float now, bool card) => now - _movedAt >= (card ? StillUnder : Still);

    // Days went by without a card of FM's, when anything may have been read: everything is to be told once more
    public bool Behind(float now, bool card)
    {
        if (!_loose || !Stands(now, card)) return false;
        Went(now);
        return true;
    }

    // read: the date a page was read on, "" while FM hasn't said
    public bool Old(string read, float now, bool card) => !string.IsNullOrEmpty(read) && Date != "" && read != Date && Stands(now, card);
}
