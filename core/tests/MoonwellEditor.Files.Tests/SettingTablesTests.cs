using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Files.Tests;

/// <summary>The settings World Editor has a table for, with the values it shows for a map that changes none (3.0.1, 2026-12-31).</summary>
public sealed class SettingTablesTests
{
    private static SettingData Settings => TestGame.Install.Settings;

    [InstallFact]
    public void Every_constant_and_everything_of_the_interface_is_there_once()
    {
        Assert.Equal(233, Settings.Constants.DistinctBy(field => field.Id).Count());
        Assert.Equal(876, Settings.Interface.DistinctBy(field => field.Id).Count());
        Assert.All(Settings.Constants.Concat(Settings.Interface), field =>
        {
            Assert.NotEmpty(field.Label);
            Assert.NotEmpty(field.Category);
        });
    }

    [InstallTheory]
    [InlineData("MaxHeroLevel", "General", "Hero Maximum Level", "10")]
    [InlineData("DefenseArmor", "Combat", "Armor Damage Reduction Multiplier", "0.06")]
    [InlineData("FoodCeiling", "General", "Food Limit", "100")]
    [InlineData("TWN2.DependencyOr", "Techtree", "Dependency Equivalents - Tier 2 Hall", "hkee,ostr,etoa,unp1")]
    [InlineData("HERO.Name", "Techtree", "Dependency Equivalents Text - Hero", "A Hero")]
    public void A_constant_has_the_label_and_the_value_that_World_Editor_shows(string id, string category, string label, string value)
    {
        var field = Settings.Constants.Single(each => each.Id == id);

        Assert.Equal((category, label, value), (field.Category, field.Label, field.ValueIn("custom_v1")));
    }

    [InstallFact]
    public void A_balance_set_has_values_of_its_own()
    {
        var field = Settings.Constants.Single(each => each.Id == "HERO.DependencyOr");

        Assert.EndsWith(",Nfir,Npal", field.ValueIn("base"), StringComparison.Ordinal);
        Assert.EndsWith(",Nplh,Nbst", field.ValueIn("custom_v1"), StringComparison.Ordinal);
        Assert.Equal(field.ValueIn("base"), field.ValueIn(null));
    }

    [InstallTheory]
    [InlineData("IdlePeon", "Icon", "Idle Worker", AssetKind.Icon)]
    [InlineData("Cursor", "Model", "Cursor", AssetKind.Model)]
    [InlineData("JobDoneSound", "Sound", "Job Done", null)]
    [InlineData("Errors.Noair", "Message", "Unable to target air units.", null)]
    public void What_the_interface_has_is_listed_by_what_it_is(string id, string category, string label, AssetKind? asset)
    {
        var field = Settings.Interface.Single(each => each.Id == id);

        Assert.Equal((category, label, asset), (field.Category, field.Label, field.Asset));
        Assert.NotEmpty(field.Value);
    }

    [InstallTheory]
    [InlineData("globalWeather", 48, "RAhr", "Ashenvale Rain (Heavy)")]
    [InlineData("loadingScreen", 121, "5", "Human 03")]
    [InlineData("skyModel", 23, "4", "Generic Sky")]
    [InlineData("soundEnvironment", 4, "Default", "Mountains")]
    [InlineData("defenseTable", 8, "fort", "Fortified")]
    public void The_lists_are_World_Editors(string key, int count, string value, string label)
    {
        var list = TestGame.Install.Choices[key];

        Assert.Equal(count, list.Entries.Count);
        Assert.Contains(list.Entries, entry => (entry.Value, entry.Label) == (value, label));
    }

    [InstallFact]
    public void The_games_own_post_processing_is_known() => Assert.Equal("1.20000", Settings.PostProcessing["ASSAO.ShadowMultiplier"]);

    [Fact]
    public void A_small_export_has_the_settings_of_its_tables()
    {
        var settings = TestGame.Export.Settings;

        Assert.Contains(settings.Constants, field => field.Id == "MaxHeroLevel");
        Assert.Contains(settings.Interface, field => field.Id == "Errors.Noair");
        Assert.Contains("ASSAO.Radius", settings.PostProcessing);
    }

    [Theory]
    [InlineData("MaxHeroLevel")]
    [InlineData("maxherolevel")]
    public void A_setting_that_the_game_lists_twice_is_there_once(string again)
    {
        using var export = new ExportCopy();
        export.Change("units/miscmetadata.slk", text => text.Replace("K\"FoodCeiling\"", $"K\"{again}\"", StringComparison.Ordinal));
        export.Change("ui/skinmetadata.slk", text => text.Replace("K\"Cursor\"", "K\"IdlePeon\"", StringComparison.Ordinal));

        var settings = export.Data.Settings;

        var level = Assert.Single(settings.Constants, field => field.Key.Equals("MaxHeroLevel", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(("MaxHeroLevel", 10000.0), (level.Key, level.Max));
        Assert.Single(settings.Interface, field => field.Key == "IdlePeon");
    }
}
