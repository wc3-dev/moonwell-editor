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
    }
}
