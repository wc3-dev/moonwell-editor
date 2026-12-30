namespace MoonwellEditor.Objects.Tests;

/// <summary>The files of the models of a type with several variations.</summary>
public sealed class ModelVariationsTests
{
    [Theory]
    [InlineData(@"Doodads\Rock.mdl", 1, 0, @"Doodads\Rock.mdl")]
    [InlineData(@"Doodads\Rock.Mdx", 1, 0, @"Doodads\Rock.Mdx")]
    [InlineData(@"Doodads\Rock.mDl", 3, 2, @"Doodads\Rock2.mDl")]
    [InlineData(@"Doodads\Rock", 3, 2, @"Doodads\Rock2.mdl")]
    public void A_model_takes_its_variation_before_any_case_of_its_extension(string path, int count, int variation, string model) =>
        Assert.Equal(model, ModelVariations.PathOf(path, count, variation));

    [Theory]
    [InlineData(@"Trees\Oak12.mdx", 2, "Pine.mdl", @"Trees\Oak1.mdx")]
    [InlineData(@"Trees\Oak12.mdl", 12, "Pine", @"Trees\Oak")]
    [InlineData(@"Trees\Oak.mdl", 0, "Pine.mdl", null)]
    public void The_field_has_a_variations_path_without_its_number(string path, int variation, string like, string? field) =>
        Assert.Equal(field, ModelVariations.FieldOf(path, variation, like));
}
