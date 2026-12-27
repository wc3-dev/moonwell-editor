using MoonwellEditor.Bridge;
using MoonwellEditor.Files;
using MoonwellEditor.Files.Game;
using MoonwellEditor.TerrainRules;
using War3Net.Build.Common;
using War3Net.Build.Environment;

namespace MoonwellEditor.Terrain;

/// <summary>A rectangle of corners, both ends in it.</summary>
/// <param name="Left">The first corner's column.</param>
/// <param name="Bottom">The first corner's row.</param>
/// <param name="Right">The last corner's column.</param>
/// <param name="Top">The last corner's row.</param>
public sealed record CornerArea(int Left, int Bottom, int Right, int Top)
{
    /// <summary>As much of an area as is on a ground; all of it for null.</summary>
    internal static TileRect On(Ground ground, CornerArea? area) => area == null
        ? new TileRect(0, 0, ground.Columns - 1, ground.Rows - 1)
        : new TileRect(area.Left, area.Bottom, area.Right, area.Top).On(ground.Columns, ground.Rows) ?? new TileRect(0, 0, -1, -1);
}

/// <summary>A tile or cliff type the map lists.</summary>
/// <param name="Id">Its id.</param>
/// <param name="Corners">How many of the map's corners have it.</param>
public sealed record TypeUse(string Id, int Corners);

/// <summary>What a map's tileset is made of, and everything it can be made of.</summary>
/// <param name="Tileset">The letter of the map's tileset.</param>
/// <param name="Tiles">The tiles the map lists, in its order.</param>
/// <param name="Cliffs">The cliff types the map lists, in its order.</param>
/// <param name="Tilesets">The game's tilesets.</param>
/// <param name="AllTiles">Every tile of the game.</param>
/// <param name="AllCliffs">Every cliff type of the game.</param>
public sealed record TilesetView(
    string Tileset,
    IReadOnlyList<TypeUse> Tiles,
    IReadOnlyList<TypeUse> Cliffs,
    IReadOnlyList<TilesetKind> Tilesets,
    IReadOnlyList<GroundTile> AllTiles,
    IReadOnlyList<CliffKind> AllCliffs);

/// <summary>A tileset for the map.</summary>
/// <param name="Tileset">Its letter, which gives the map its water, light and blight.</param>
/// <param name="Tiles">The ids of its tiles, in order.</param>
/// <param name="Cliffs">The ids of its cliff types, in order.</param>
/// <param name="ReplaceTiles">What the corners with a tile get in its place, by its id; one not named here is kept.</param>
/// <param name="ReplaceCliffs">The same for cliff types.</param>
public sealed record TilesetPlan(
    string Tileset,
    IReadOnlyList<string> Tiles,
    IReadOnlyList<string> Cliffs,
    IReadOnlyDictionary<string, string> ReplaceTiles,
    IReadOnlyDictionary<string, string> ReplaceCliffs);

/// <summary>A tileset.</summary>
/// <param name="Tileset">Its letter.</param>
public sealed record TilesetArgs(string Tileset);

/// <summary>A tile or cliff type to put in the place of another.</summary>
/// <param name="From">The one there is, by its id.</param>
/// <param name="To">The one to have, by its id. A tile the map does not list joins its list; a cliff type is one it lists.</param>
/// <param name="Cliffs">Whether they are cliff types, else tiles.</param>
/// <param name="Swap">Whether the corners with the new one get the old one.</param>
/// <param name="Area">Where; null for the whole map.</param>
public sealed record ReplaceTilesArgs(string From, string To, bool Cliffs, bool Swap, CornerArea? Area = null);

/// <summary>How far to move all cliff levels.</summary>
/// <param name="By">How many levels up; down when negative.</param>
public sealed record MoveCliffsArgs(int By);

/// <summary>Heights to give the ground.</summary>
/// <param name="Height">How high above its cliff level, in game units.</param>
/// <param name="Noise">How far each corner is moved up or down by chance, at most.</param>
/// <param name="Area">Where; null for the whole map.</param>
public sealed record ResetHeightsArgs(float Height, float Noise, CornerArea? Area = null);

/// <summary>Some of the map's corners, or all.</summary>
/// <param name="Area">Which; null for the whole map.</param>
public sealed record AreaArgs(CornerArea? Area = null);

/// <summary>What World Editor's menu for the whole terrain does: its tileset, its tiles, its cliff levels, its heights.</summary>
internal static class WholeGround
{
    // Water keeps its depth when the cliff levels move, as far as a corner can hold it.
    private const float LevelHeight = 1f;

    /// <summary>What the map's tileset is made of, and what it can be made of.</summary>
    public static TilesetView TilesetOf(TerrainState state, GraphicsMode mode)
    {
        var terrain = state.NeedGround().Terrain;
        var tiles = terrain.TerrainTiles.CountBy(corner => corner.Texture).ToDictionary();
        var cliffs = terrain.TerrainTiles.CountBy(corner => corner.CliffTexture).ToDictionary();
        return new TilesetView(
            ((char)terrain.Tileset).ToString(),
            [.. terrain.TerrainTypes.Select((type, at) => new TypeUse(GameTypes.IdOf(type), tiles.GetValueOrDefault(at)))],
            [.. terrain.CliffTypes.Select((type, at) => new TypeUse(GameTypes.IdOf(type), cliffs.GetValueOrDefault(at)))],
            Tilesets.All(state.Types.ModesOf),
            state.Types.Tiles(terrain, mode),
            state.Types.Cliffs());
    }

    /// <summary>
    /// The plan that makes the map a tileset's with that one's own tiles and cliff types: each of the map's tiles becomes the one
    /// that <c>Terrain.slk</c>'s <c>convertTo</c> names there, and each cliff type the one of its class.
    /// </summary>
    public static TilesetPlan Converted(TerrainState state, string letter)
    {
        var tileset = TilesetOf(letter);
        var (tiles, cliffs) = (Tilesets.Tiles(tileset).ToList(), Tilesets.Cliffs(tileset).ToList());
        var terrain = state.NeedGround().Terrain;
        return new TilesetPlan(
            letter,
            tiles,
            cliffs,
            terrain.TerrainTypes.Select(GameTypes.IdOf).Distinct().ToDictionary(id => id, Tile),
            terrain.CliffTypes.Select(GameTypes.IdOf).Distinct().ToDictionary(id => id, Cliff));

        string Tile(string id) => tiles.Contains(id)
            ? id
            : state.Types.OfTile(id, "convertTo").Split(',', StringSplitOptions.TrimEntries).FirstOrDefault(tiles.Contains) ?? tiles[0];
        string Cliff(string id) => cliffs.Contains(id)
            ? id
            : cliffs.FirstOrDefault(each => state.Types.OfCliff(each, "cliffClass") == state.Types.OfCliff(id, "cliffClass")) ?? cliffs[0];
    }

    /// <summary>
    /// Gives the map another tileset, list of tiles or list of cliff types. The tile the ground beside a cliff type shows joins the
    /// list when it is not in it.
    /// </summary>
    public static void SetTileset(TerrainEdit edit, TilesetPlan plan)
    {
        var types = edit.State.Types;
        var ground = edit.State.NeedGround();
        var old = ground.Terrain;
        var cliffs = plan.Cliffs.Distinct().Select(types.Cliff).ToList();
        var tiles = plan.Tiles.Concat(plan.Cliffs.Select(id => types.OfCliff(id, "groundTile"))).Distinct().Select(types.Tile).ToList();
        if (tiles.Count > ToolRules.MostTiles)
        {
            throw new RefusedException(TerrainError.TileCount, Texts.Get("terrain.tooManyTiles", ("most", ToolRules.MostTiles)));
        }

        if (plan.Tiles.Count == 0 || cliffs.Count == 0 || cliffs.Count > ToolRules.MostCliffTypes)
        {
            throw new RefusedException(TerrainError.TileCount, Texts.Get("terrain.cliffCount", ("most", ToolRules.MostCliffTypes)));
        }

        // The place in the new list of what holds each place in the old one.
        string Tile(string id) => plan.ReplaceTiles.GetValueOrDefault(id, id);
        string Cliff(string id) => plan.ReplaceCliffs.GetValueOrDefault(id, id);
        var newTiles = old.TerrainTypes
            .Select(type => Math.Max(tiles.IndexOf(types.Tile(Tile(GameTypes.IdOf(type)))), 0)).ToList();
        var newCliffs = old.CliffTypes
            .Select(type => Math.Max(cliffs.IndexOf(types.Cliff(Cliff(GameTypes.IdOf(type)))), 0)).ToList();

        var terrain = Copies.Of(old);
        terrain.Tileset = TilesetOf(plan.Tileset);
        terrain.TerrainTypes.Clear();
        terrain.TerrainTypes.AddRange(tiles);
        terrain.CliffTypes.Clear();
        terrain.CliffTypes.AddRange(cliffs);
        terrain.IsCustomTileset = !terrain.IsDefaultTileset();
        TerrainEdit.Listed(terrain);
        edit.SetGround(ground with { Terrain = terrain });
        for (var index = 0; index < terrain.TerrainTiles.Count; index++)
        {
            var was = terrain.TerrainTiles[index];
            var tile = was.Texture < newTiles.Count ? newTiles[was.Texture] : 0;
            var cliff = was.CliffTexture < newCliffs.Count ? newCliffs[was.CliffTexture] : was.CliffTexture;
            if (tile != was.Texture || cliff != was.CliffTexture)
            {
                var corner = edit.Corner(index);
                (corner.Texture, corner.CliffTexture) = (tile, cliff);
            }
        }

        // The map's info names the tileset too.
        if (edit.State.Info is { } info && info.Tileset != terrain.Tileset)
        {
            edit.SetInfo(changed => changed.Tileset = terrain.Tileset);
        }
    }

    /// <summary>Puts a tile or cliff type in the place of another, and gives how many corners changed.</summary>
    public static int Replace(TerrainEdit edit, ReplaceTilesArgs args)
    {
        var types = edit.State.Types;
        var terrain = edit.State.NeedGround().Terrain;
        var from = Places(args.From);
        if (from.Count == 0 || args.From == args.To)
        {
            return 0;
        }

        var to = args.Cliffs ? terrain.CliffTypes.IndexOf(types.Cliff(args.To)) : edit.TileOf(args.To);
        var others = args.Swap ? Places(args.To) : [];
        return to < 0 ? 0 : Each(
            edit,
            args.Area,
            corner => from.Contains(Of(corner)) || others.Contains(Of(corner)),
            corner =>
            {
                var type = from.Contains(Of(corner)) ? to : from[0];
                if (args.Cliffs)
                {
                    corner.CliffTexture = type;
                }
                else
                {
                    corner.Texture = type;
                }
            });

        int Of(TerrainTile corner) => args.Cliffs ? corner.CliffTexture : corner.Texture;

        // Where the map lists a type, which another program can have made it do twice.
        List<int> Places(string id) => args.Cliffs
            ? PlacesOf(terrain.CliffTypes, types.Cliff(id))
            : PlacesOf(edit.State.NeedGround().Terrain.TerrainTypes, types.Tile(id));
        static List<int> PlacesOf<T>(IReadOnlyList<T> all, T type) => [.. all.Index().Where(each => Equals(each.Item, type)).Select(each => each.Index)];
    }

    /// <summary>
    /// Moves every cliff level, and the water with it, as far as all corners stay within the levels a map holds. Gives how many
    /// levels that was.
    /// </summary>
    public static int MoveCliffs(TerrainEdit edit, MoveCliffsArgs args)
    {
        var ground = edit.State.NeedGround();
        var corners = ground.Terrain.TerrainTiles;
        var by = Math.Clamp(
            args.By, -corners.Min(corner => corner.CliffLevel), GroundTools.HighestLevel - corners.Max(corner => corner.CliffLevel));
        if (by != 0)
        {
            // Every slope and every depth stays, and the pathing with them, but where the water cannot go as far as the ground.
            edit.KeepsPathing = true;
            var held = Enumerable.Range(0, corners.Count).Where(index =>
                corners[index].IsWater && Moved(corners[index]) != corners[index].WaterHeight + (by * LevelHeight));
            edit.Repath(
                from index in held
                let corner = (Column: index % ground.Columns, Row: index / ground.Columns)
                from row in new[] { corner.Row - 1, corner.Row }
                from column in new[] { corner.Column - 1, corner.Column }
                select (column, row));
            Each(edit, null, _ => true, corner => (corner.CliffLevel, corner.WaterHeight) = (corner.CliffLevel + by, Moved(corner)));
        }

        return by;

        float Moved(TerrainTile corner) => GroundTools.Bounded(corner.WaterHeight + (by * LevelHeight));
    }

    /// <summary>Gives the ground a height above its cliff levels, and gives how many corners changed.</summary>
    public static int ResetHeights(TerrainEdit edit, ResetHeightsArgs args)
    {
        return Each(edit, args.Area, corner => args.Noise != 0 || corner.Height != Height(0), corner => corner.Height =
            Height(((Random.Shared.NextSingle() * 2f) - 1f) * args.Noise));

        float Height(float by) => GroundTools.Bounded((args.Height + by) / GroundRules.TileSize);
    }

    /// <summary>Gives every corner a variation of its tile by chance, as often as World Editor gives each.</summary>
    public static int ResetVariations(TerrainEdit edit, AreaArgs args) =>
        Each(edit, args.Area, _ => true, corner => GroundTools.Vary(corner, GroundTools.AnyVariation()));

    // Changes the corners of an area that are to be, and gives how many.
    private static int Each(TerrainEdit edit, CornerArea? area, Func<TerrainTile, bool> which, Action<TerrainTile> change)
    {
        var ground = edit.State.NeedGround();
        var (left, bottom, right, top) = CornerArea.On(ground, area);
        var changed = 0;
        for (var row = bottom; row <= top; row++)
        {
            for (var column = left; column <= right; column++)
            {
                var index = (row * ground.Columns) + column;
                if (which(ground.Terrain.TerrainTiles[index]))
                {
                    change(edit.Corner(index));
                    changed++;
                }
            }
        }

        return changed;
    }

    /// <summary>The tileset with a letter.</summary>
    /// <exception cref="RefusedException"><see cref="TerrainError.NoType"/>: there is none.</exception>
    public static Tileset TilesetOf(string letter) =>
        letter.Length == 1 && Enum.IsDefined((Tileset)letter[0]) && letter[0] != (char)Tileset.Unspecified
            ? (Tileset)letter[0]
            : throw new RefusedException(TerrainError.NoType, Texts.Get("terrain.noTileset", ("letter", letter)));
}
