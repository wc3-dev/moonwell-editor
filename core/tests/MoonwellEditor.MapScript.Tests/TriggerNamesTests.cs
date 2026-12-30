namespace MoonwellEditor.MapScript.Tests;

public sealed class TriggerNamesTests
{
    [Fact]
    public void Names_become_identifiers()
    {
        Assert.Equal("gg_unit_hfoo_0001", TriggerNames.Unit("hfoo", 1));
        Assert.Equal("gg_item_ratf_0012", TriggerNames.Item("ratf", 12));
        Assert.Equal("gg_dest_LTlt_0004", TriggerNames.Destructable("LTlt", 4));
        Assert.Equal("gg_rct_Spawn_Point", TriggerNames.Region("Spawn Point"));
        Assert.Equal("gg_cam_Intro", TriggerNames.Camera("Intro"));
        Assert.Equal("gg_trg_Melee_Initialization", TriggerNames.Trigger("Melee Initialization"));
    }

    [Fact]
    public void The_name_of_a_placed_thing_has_an_underscore_for_each_sign_of_its_id()
    {
        Assert.Equal("gg_unit_h_00_0001", TriggerNames.Unit("h-00", 1));
        Assert.Equal("gg_item_I____0012", TriggerNames.Item("I'!_", 12));
        Assert.Equal("gg_dest_B__0_0004", TriggerNames.Destructable("B$ 0", 4));
    }

    [Fact]
    public void Placed_things_are_found_in_a_text_by_their_whole_names() => Assert.Equal(
        ["gg_unit_hfoo_0001", "gg_item_ratf_0012", "gg_dest_LTlt_10004"],
        TriggerNames.PlacedIn("KillUnit(gg_unit_hfoo_0001) \"gg_item_ratf_0012\" -- gg_dest_LTlt_10004, my_gg_unit_hfoo_0002 gg_unit_hfoo_0003b gg_rct_Region_000"));

    // World Editor counts the bytes of UTF-8, and drops spaces at the end. The editor before this one had another rule for
    // regions than for triggers, so a trigger used a region's name that the script did not have.
    [Theory]
    [InlineData("Dragon's Lair ", "Dragon_s_Lair")]
    [InlineData("Région", "R__gion")]
    [InlineData("  Lead", "__Lead")]
    [InlineData("100% -> go", "100_____go")]
    [InlineData("🐉x", "____x")]
    public void A_name_has_an_underscore_for_each_byte_of_what_a_script_cannot_have(string name, string expected) =>
        Assert.Equal(expected, TriggerNames.Identifier(name));

    // The game does not start a map whose JASS has a name that ends in an underscore.
    [Theory]
    [InlineData("Go!", "Go_u")]
    [InlineData("Go_", "Go_u")]
    [InlineData("-- Intro -- ", "___Intro___u")]
    [InlineData("Café", "Caf__u")]
    [InlineData("", "u")]
    public void A_name_that_would_end_in_an_underscore_has_a_u_behind_it(string name, string expected) =>
        Assert.Equal(expected, TriggerNames.Identifier(name));
}
