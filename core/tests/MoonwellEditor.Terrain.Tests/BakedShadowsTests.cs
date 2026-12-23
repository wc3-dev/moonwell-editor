using System.Numerics;
using War3Net.Build.Widget;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Terrain.Tests;

public sealed class BakedShadowsTests
{
    private const int Across = 8 * 4;

    // The picture of a crate's shadow is 9 by 9 quarters of a tile, its red one the crate's own.
    [InstallTheory]
    [InlineData(GraphicsMode.Sd, 100, true)]
    [InlineData(GraphicsMode.Sd, 0, false)]
    [InlineData(GraphicsMode.De, 100, false)]
    public void A_standing_destructable_casts_its_picture_in_Classic(GraphicsMode mode, int life, bool casts)
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(9, 9));
        made.Put(new DoodadData
        {
            TypeId = "LTcr".FromRawcode(),
            SkinId = "LTcr".FromRawcode(),
            Position = new Vector3(512, 512, 0),
            Scale = Vector3.One,
            State = DoodadState.Normal,
            Life = (byte)life,
        });

        var shadows = Shadows(made, mode);

        Assert.Equal(casts, shadows[(16 * Across) + 16] == 255);
        Assert.Equal(casts, shadows.Any(shadow => shadow != 0));
        Assert.Equal(0, shadows[0]);
    }

    [InstallFact]
    public void A_buildings_shadow_adds_to_the_maps_own_and_ends_at_its_edge()
    {
        using var made = new MadeMap();
        made.Put(Grids.Flat(9, 9));
        var baked = new byte[Across * Across];
        baked[^1] = 255;
        made.Put("war3map.shd", baked);
        made.Put(new UnitData
        {
            TypeId = "htow".FromRawcode(),
            SkinId = "htow".FromRawcode(),
            Position = new Vector3(0, 0, 0),
            Scale = Vector3.One,
            HeroLevel = 1,
        });

        var shadows = Shadows(made, GraphicsMode.Sd);

        Assert.Equal(255, shadows[0]);
        Assert.Equal(255, shadows[^1]);
        Assert.Equal(0, shadows[(12 * Across) + 20]);
    }

    private static byte[] Shadows(MadeMap made, GraphicsMode mode) =>
        made.Terrain.Scene(TestGame.Files, mode).Ground[^(Across * Across)..];
}
