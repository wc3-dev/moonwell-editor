using System.Globalization;
using MoonwellEditor.Files.Game;
using MoonwellEditor.Objects;
using MoonwellEditor.TerrainRules;

namespace MoonwellEditor.Terrain;

/// <summary>How a piece lies on its new map: mirrored east to west or not, then turned some quarters counter-clockwise.</summary>
internal readonly record struct PieceTurn(bool Mirrored, int Quarters)
{
    /// <summary>How a piece is asked for.</summary>
    public static PieceTurn Of(MapPiece piece) => new(piece.Mirrored, piece.Turns & 3);

    /// <summary>Which way something points afterwards, in whole degrees counter-clockwise from east.</summary>
    public int Of(int degrees) => Degrees((Mirrored ? 180 - degrees : degrees) + (Quarters * 90));

    /// <summary>An angle from 0 to 359.</summary>
    public static int Degrees(int angle) => ((angle % 360) + 360) % 360;
}

/// <summary>
/// What stands for a type that has a facing of its own once its map is turned or mirrored. The game and World Editor face such a thing by
/// its type, whatever the map's file says: 27 gates and a bridge of War Chasers stood across their openings (seen in 3.0.1, 2026-12-31).
/// <para>
/// Most gates, bridges and walls have a type for each way they can lie, such as Gate (Horizontal) and Gate (Vertical). These have one model
/// at two facings, or models with the way in their names, clockwise: CityBridgeLarge0 and CityBridgeLarge90. Which one lies as asked is
/// told by their pathing textures, which differ in a few cells where nobody would see it.
/// </para>
/// </summary>
/// <param name="looks">The types of the map that is turned.</param>
internal sealed class TurnedTypes(TypeLooks looks)
{
    // How much worse than the type itself, turned, a standard one may lie, as a part of the cells that the texture marks: of the game's own
    // a wrong one is off by 0.2 or more. The two ends of a bridge can differ by more than that, and one that lies across is off by 0.5.
    private const float Near = 0.1f;
    private const float NearBridge = 0.4f;

    private static readonly char[] Digits = [.. "0123456789"];

    private readonly Dictionary<(ObjectKind Kind, string Id, PieceTurn How), (string Id, int? Facing)> _found = [];
    private readonly Dictionary<ObjectKind, ILookup<string, string>> _families = [];

    /// <summary>
    /// The type that takes the place of one: itself where it needs no other, a standard one that lies the way it is to, or else itself with
    /// another facing, in degrees.
    /// </summary>
    public (string Id, int? Facing) Of(ObjectKind kind, string id, PieceTurn how)
    {
        if (!_found.TryGetValue((kind, id, how), out var found))
        {
            found = _found[(kind, id, how)] = how == default ? (id, null) : Find(kind, id, how);
        }

        return found;
    }

    /// <summary>The value of the field that keeps a type to a facing.</summary>
    public static NewValue Facing(ObjectKind kind, int degrees) =>
        new(PrefixOf(kind) + "fxr", 0, degrees.ToString(CultureInfo.InvariantCulture));

    private (string Id, int? Facing) Find(ObjectKind kind, string id, PieceTurn how)
    {
        // One that lies alike however it is turned, as a tree does, needs nothing.
        if (LieOf(kind, id) is not { Footprint.Even: false } own)
        {
            return (id, null);
        }

        var asked = Marks.Of(own, own.Facing).Arranged(how);
        var turned = Enumerable.Range(0, 4).Select(quarters => PieceTurn.Degrees(how.Of(own.Facing) + (quarters * 90)))
            .Select(facing => (Facing: facing, Off: asked.Off(Marks.Of(own, facing)))).MinBy(each => each.Off);

        // A map's own type, or one that it changes, is not what the standard one beside it is.
        var family = looks.Objects.ChangesOf(kind, id) == null ? FamilyOf(kind, own) : [own];
        var best = family.Select(type => (Type: type, Off: OffOf(type)))
            .Where(each => each.Off <= turned.Off + (own.Bridge ? NearBridge : Near))
            .OrderBy(each => each.Off).ThenBy(each => each.Type.Way == how.Of(own.Way) ? 0 : 1).ThenBy(each => each.Type.Id == id ? 0 : 1)

            // One of grass has one of grass beside those of earth.
            .ThenBy(each => Differences(kind, id, each.Type.Id)).FirstOrDefault().Type;
        return best == null ? (id, turned.Facing) : (best.Id, null);

        // The very model at the very facing is right whatever its texture, which is another type's for three ruined columns.
        float OffOf(Lie type) => !how.Mirrored && type.Facing == how.Of(own.Facing) && type.Model.Equals(own.Model, StringComparison.OrdinalIgnoreCase)
            ? 0f
            : asked.Off(Marks.Of(type, type.Facing));
    }

    // The standard types that the map leaves as they are whose models have the same name but for a number at the end.
    private IEnumerable<Lie> FamilyOf(ObjectKind kind, Lie of)
    {
        if (!_families.TryGetValue(kind, out var families))
        {
            families = _families[kind] = looks.Objects.Tree(kind).Where(entry => entry is { BaseId: null, Changed: false })
                .Select(entry => (entry.Id, Look: looks.Find(kind, entry.Id))).Where(entry => entry.Look != null)
                .ToLookup(entry => StemOf(ModelOf(kind, entry.Look!)), entry => entry.Id, StringComparer.OrdinalIgnoreCase);
        }

        return families[StemOf(of.Model)].Select(id => LieOf(kind, id)).OfType<Lie>();
    }

    // How a type with a facing of its own lies; null for one without. See TypeLooks.FixedFacingOf.
    private Lie? LieOf(ObjectKind kind, string id)
    {
        var prefix = PrefixOf(kind);
        return looks.Find(kind, id) is { } look && look.Number(prefix + "fxr", -1f) is >= 0f and var facing
            && looks.FootprintOf(look, prefix + "ptx") is { } footprint
            ? new Lie(id, ModelOf(kind, look), footprint, PieceTurn.Degrees((int)facing), look.Text("bwal") == "1")
            : null;
    }

    private int Differences(ObjectKind kind, string one, string other)
    {
        var fields = looks.Objects.Object(kind, one).Fields.ToDictionary(field => (field.Id, field.Level), field => field.Value);
        return looks.Objects.Object(kind, other).Fields.Count(field => fields.GetValueOrDefault((field.Id, field.Level)) != field.Value);
    }

    // The folder of a model often has the number too.
    private static string StemOf(string model) => string.Join('\\', model.Split('\\', '/').Select(name => name.TrimEnd(Digits)));

    private static string ModelOf(ObjectKind kind, TypeLook look) => Path.ChangeExtension(look.Text(PrefixOf(kind) + "fil") ?? "", null);

    private static string PrefixOf(ObjectKind kind) => kind == ObjectKind.Destructable ? "b" : "d";

    // A type as it lies: its model without extension, its pathing texture, its facing in degrees, and whether units walk on it.
    private sealed record Lie(string Id, string Model, Footprint Footprint, int Facing, bool Bridge)
    {
        // Which way it points, with the turn that its model's name tells of: in degrees, or as one of the four sides from the north on. The
        // number of a variation comes after a line.
        public int Way
        {
            get
            {
                var stem = Model.TrimEnd(Digits);
                var turn = !int.TryParse(Model.AsSpan(stem.Length), out var number) ? 0
                    : number % 45 == 0 ? number
                    : number < 4 && !stem.EndsWith('_') ? number * 90
                    : 0;
                return PieceTurn.Degrees(Facing - turn);
            }
        }
    }

    // What a pathing texture marks on the ground as it lies, row by row from the bottom left.
    private sealed record Marks(int Across, int Up, byte[] Cells)
    {
        public static Marks Of(Lie type, int facing)
        {
            var picture = type.Footprint.Picture;
            var lie = PictureLie.Of(picture.Width, picture.Height, 0f, 0f, facing * ThingEdits.Degree);
            return Each(lie.Across, lie.Up, (x, y) =>
            {
                var (column, row) = lie.PixelAt(lie.Left + x, lie.Bottom + y);
                var pixel = (((picture.Height - 1 - row) * picture.Width) + column) * 4;
                return (byte)Enumerable.Range(0, 3).Sum(colour => picture.Pixels[pixel + colour] > 127 ? 1 << colour : 0);
            });
        }

        public Marks Arranged(PieceTurn how)
        {
            var now = how.Mirrored ? Each(Across, Up, (x, y) => At(Across - 1 - x, y)) : this;
            for (var turn = 0; turn < how.Quarters; turn++)
            {
                var was = now;
                now = Each(was.Up, was.Across, (x, y) => was.At(y, was.Up - 1 - x));
            }

            return now;
        }

        // How many cells differ, as a part of those that are marked here.
        public float Off(Marks other) => (Across, Up) != (other.Across, other.Up) ? float.PositiveInfinity
            : Cells.Zip(other.Cells).Count(pair => pair.First != pair.Second) / (float)Math.Max(1, Cells.Count(cell => cell != 0));

        private byte At(int x, int y) => Cells[(y * Across) + x];

        private static Marks Each(int across, int up, Func<int, int, byte> cell) =>
            new(across, up, [.. from y in Enumerable.Range(0, up) from x in Enumerable.Range(0, across) select cell(x, y)]);
    }
}
