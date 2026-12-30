using War3Net.Build.Environment;

namespace MoonwellEditor.TerrainRules;

/// <summary>
/// Lays blight on the ground, as World Editor's brush does and the undead buildings that it places (tried in 3.0.1, 2026-12-30): only
/// where it can lie (<see cref="Pathing.TakesBlight"/>), with another tile under it, and that tile on some of the corners around it too.
/// They keep their variations.
/// </summary>
/// <param name="terrain">The terrain.</param>
/// <param name="ground">What works out where it can lie.</param>
/// <param name="tile">The tile it lays: its number in the map's list; -1 for none.</param>
public sealed class Blight(MapEnvironment terrain, Pathing ground, int tile)
{
    // Each corner that gets blight lays the tile by chance on one in so many of those two columns or rows from it. World Editor's did so on
    // 387 of the 820 corners that one to seven of them reached, for which one in six is the likeliest.
    private const int Chance = 6;
    private const int Reach = 2;

    /// <summary>Lays it on some corners, as many of them as it can lie on.</summary>
    /// <param name="corners">Their numbers, each once.</param>
    /// <param name="change">Gives each corner to change, as in <see cref="GroundTools.Use"/>.</param>
    public void Lay(IEnumerable<int> corners, Func<int, TerrainTile> change)
    {
        var (columns, tiles) = ((int)terrain.Width + 1, terrain.TerrainTiles);
        var laid = corners.Where(index => !tiles[index].IsBlighted && ground.TakesBlight(index % columns, index / columns)).ToList();
        foreach (var corner in laid.Select(change))
        {
            corner.IsBlighted = true;
            corner.Texture = tile >= 0 ? tile : corner.Texture;
        }

        foreach (var index in tile >= 0 ? laid : [])
        {
            var (middle, level) = (index % columns, index / columns);
            foreach (var (column, row) in GroundTools.Within(terrain, middle, level, Reach))
            {
                var around = (row * columns) + column;
                if (Math.Max(Math.Abs(column - middle), Math.Abs(row - level)) == Reach && !tiles[around].IsBlighted
                    && tiles[around].Texture != tile && Random.Shared.Next(Chance) == 0 && ground.TakesBlight(column, row))
                {
                    change(around).Texture = tile;
                }
            }
        }
    }
}
