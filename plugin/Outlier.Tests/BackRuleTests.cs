using Outlier;
using Xunit;

// 0.10.4: Back after leaving an opened Data Hub tile (run 0.10.0, checks 2 to 4).
public class BackRuleTests
{
    private static int At(bool tile, int current, params string[] layers) => BackRule.CardAt(layers, tile, current);

    [Fact] public void The_card_between_the_data_hub_and_the_new_page_goes() => Assert.Equal(2, At(true, 3, "Screen", "Screen", "Card", "Screen"));
    [Fact] public void Nothing_goes_without_an_opened_tile() => Assert.Equal(-1, At(false, 3, "Screen", "Screen", "Card", "Screen"));
    [Fact] public void A_card_opened_over_the_tile_leaves_the_history_alone() => Assert.Equal(-1, At(true, 3, "Screen", "Screen", "Card", "Card"));
    [Fact] public void Two_cards_deep_is_left_alone() => Assert.Equal(-1, At(true, 4, "Screen", "Screen", "Card", "Card", "Screen"));
    [Fact] public void Pages_only_are_left_alone() => Assert.Equal(-1, At(true, 2, "Screen", "Screen", "Screen"));
    [Fact] public void Not_at_the_end_is_left_alone() => Assert.Equal(-1, At(true, 1, "Screen", "Card", "Screen"));
    [Fact] public void Too_short_is_left_alone() => Assert.Equal(-1, At(true, 1, "Card", "Screen"));

    [Fact] public void Back_returns_to_the_tab_that_was_left() => Assert.Equal(3, BackRule.TabFor(3, 10f, 11f));
    [Fact] public void Opening_the_data_hub_anew_starts_on_key_findings() => Assert.Equal(-1, BackRule.TabFor(3, -1f, 11f));
    [Fact] public void An_old_back_does_not_count() => Assert.Equal(-1, BackRule.TabFor(3, 10f, 30f));
    [Fact] public void Key_findings_needs_no_tab() => Assert.Equal(-1, BackRule.TabFor(0, 10f, 11f));
}
