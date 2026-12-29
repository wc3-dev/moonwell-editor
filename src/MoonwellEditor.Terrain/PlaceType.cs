using System.Globalization;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;

namespace MoonwellEditor.Terrain;

/// <summary>A type to place.</summary>
/// <param name="Mode">The graphics mode chosen.</param>
/// <param name="Kind">What it is.</param>
/// <param name="TypeId">Its id.</param>
/// <param name="Owner">The player whose colour a unit has.</param>
public sealed record PlaceTypeArgs(GraphicsMode Mode, ThingKind Kind, string TypeId, int Owner);

/// <summary>What the page needs to show a type before it is placed, and to place it as World Editor would.</summary>
/// <param name="Name">Its name.</param>
/// <param name="LeastScale">The least scale it gets by chance.</param>
/// <param name="MostScale">The most scale it gets by chance.</param>
/// <param name="FixedFacing">The facing it always has, in degrees; -1 for none.</param>
/// <param name="CellsX">Its pathing texture's cells along x, for which it keeps to a grid; 0 when it stands anywhere.</param>
/// <param name="CellsY">The same along y.</param>
/// <param name="Samples">One of each of its variations as the view draws it, at 0, 0 on a ground of height 0.</param>
public sealed record PlaceType(
    string Name, float LeastScale, float MostScale, float FixedFacing, int CellsX, int CellsY, IReadOnlyList<PlacedThing> Samples)
{
    /// <summary>What a map knows of a type.</summary>
    internal static PlaceType Of(TerrainState state, GraphicsMode mode, PlaceTypeArgs args)
    {
        var types = state.Placing;
        types.Need(args.Kind, args.TypeId);
        var looks = state.LooksIn(mode);
        var drawn = new PlacedThings(looks, null, null);
        var samples = Enumerable.Range(0, types.VariationsOf(args.Kind, args.TypeId)).Select(variation =>
        {
            var thing = ThingEdits.New(args.Kind, args.TypeId, args.Owner, new PlaceSpot(0, 0, Variation: variation), types);
            return drawn.Of(0, thing) with { X = 0, Y = 0 };
        }).ToList();
        var look = args.Kind is ThingKind.Doodad or ThingKind.Destructable ? looks.Find(args.Kind.ObjectKind(), args.TypeId) : null;
        var letter = args.Kind == ThingKind.Doodad ? "d" : "b";
        float Field(string field, float fallback) => look?.Number(letter + field, fallback) ?? fallback;
        var least = Field("mis", 1f);

        // An item and a start location face as World Editor has them, whatever the user set for others. A facing of the type's own counts
        // for nothing where its things turn all the same.
        var facing = args.Kind is ThingKind.Item or ThingKind.StartLocation ? new PlaceSpot(0, 0).Facing
            : samples[0].Limits?.Turns == Turning.Never ? Field("fxr", -1f) : -1f;
        var (across, up) = types.CellsOf(args.Kind, args.TypeId);
        return new PlaceType(samples[0].Name, least, Math.Max(least, Field("mas", 1f)), facing, across, up, samples);
    }
}

/// <summary>A player a placed unit can belong to.</summary>
/// <param name="Number">Its number, from 0 for player 1; <c>PlayerRules</c> has the neutral ones.</param>
/// <param name="Name">Its name: the map's, or the neutral player's.</param>
public sealed record PlacePlayer(int Number, string Name)
{
    /// <summary>The map's players, then the neutral ones.</summary>
    /// <param name="state">The map's terrain.</param>
    /// <param name="shown">Gives a text of the map's files as it shows, which may be in its strings.</param>
    internal static IReadOnlyList<PlacePlayer> Of(TerrainState state, Func<string, string> shown) =>
    [
        .. (state.Info?.Players ?? []).OrderBy(player => player.Id).Select(player => new PlacePlayer(
            player.Id,
            string.IsNullOrWhiteSpace(player.Name)
                ? Texts.Get("terrain.player", ("number", (player.Id + 1).ToString(CultureInfo.InvariantCulture)))
                : shown(player.Name))),
        new PlacePlayer(PlayerRules.NeutralHostile, Texts.Get("folder.hostile")),
        new PlacePlayer(PlayerRules.NeutralPassive, Texts.Get("folder.passive")),
    ];
}
