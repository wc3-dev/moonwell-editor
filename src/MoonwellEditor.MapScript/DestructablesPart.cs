using System.Globalization;
using MoonwellEditor.Files;
using War3Net.Build.Info;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.MapScript;

/// <summary>
/// The destructables the script makes (<see cref="ScriptMade"/>): their item tables, a variable for each that a trigger
/// names, and <c>CreateAllDestructables</c>.
/// </summary>
internal sealed class DestructablesPart : PlacedPart
{
    /// <summary>How the names of placed destructables start.</summary>
    public const string DestructableKind = "gg_dest_";

    public override string Title => Texts.Get("script.part.destructables");

    public override IReadOnlyList<string> Files => [MapDoodads.FileName, MapInfo.FileName, .. PlacedScript.ObjectFiles];

    protected override IReadOnlyList<Section> Sections => [Section.DestructableItemTables, Section.Destructables];

    protected override IReadOnlyList<string> Calls => ["CreateAllDestructables"];

    protected override string Kind => DestructableKind;

    public override bool Makes(string name) => name.StartsWith(Kind, StringComparison.Ordinal);

    public override Content Write(PlacedFiles files, IReadOnlySet<string> names)
    {
        var marked = (files.Doodads?.Doodads ?? []).Select((each, place) => (Each: each, Place: place)).Where(pair => ScriptMade.Is(pair.Each)).ToList();
        var made = marked.FindAll(pair => ItemDrops.Any(pair.Each) || names.Contains(ScriptMade.NameOf(pair.Each)));
        var dropping = marked.FindAll(pair => ItemDrops.HasOwn(pair.Each));
        var content = new Content
        {
            // In a damaged map several can have one number, and share the variable.
            Variables = ScriptLines.Variables(
                files, "destructable", made.Select(pair => ScriptMade.NameOf(pair.Each)).Where(names.Contains).Distinct(StringComparer.Ordinal)),
            Calls = made.Count > 0 ? Calls : [],
        };
        if (dropping.Count > 0)
        {
            content.With(Section.DestructableItemTables, ItemDrops.Functions(files, dropping));
        }

        if (made.Count > 0)
        {
            content.With(Section.Destructables, ScriptLines.Functions(files, writer =>
            {
                CreateAll(writer, files, names, made);
                writer.WriteLine();
            }));
        }

        return content;
    }

    // Without the variables that nothing sets, and each once.
    public override Content Cut(Script script)
    {
        var content = base.Cut(script);
        var set = script.SetThings();
        content.Variables = [.. content.Variables.Where(line => set.Contains(Script.NameIn(line))).DistinctBy(Script.NameIn, StringComparer.Ordinal)];
        return content;
    }

    private static void CreateAll(
        IndentedTextWriter writer, PlacedFiles files, IReadOnlySet<string> names, List<(DoodadData Each, int Place)> made)
    {
        writer.WriteFunction("CreateAllDestructables");
        writer.WriteLocal("destructable", "d");
        writer.WriteLocal("trigger", "t");
        writer.WriteLocal(JassKeyword.Real, "life");
        if (files.Lua)
        {
            writer.WriteLine();
        }

        // By type, in the order of World Editor's sort.
        var sorted = made.ToArray();
        CrtSort.Sort(sorted, (a, b) => string.CompareOrdinal(a.Each.TypeId.ToRawcode(), b.Each.TypeId.ToRawcode()));
        foreach (var (each, place) in sorted)
        {
            var name = ScriptMade.NameOf(each);
            One(writer, files, each, place, names.Contains(name) ? name : "d");
        }

        writer.EndFunction();
    }

    // Name is the variable the destructable is made into.
    private static void One(IndentedTextWriter writer, PlacedFiles files, DoodadData each, int place, string name)
    {
        writer.WriteSet(name, Creation(files, each));
        if (HasColor(files))
        {
            string Tint(string field) => int.TryParse(files.Field(each.TypeId.ToRawcode(), field), CultureInfo.InvariantCulture, out var value)
                ? JassLiteral.Int(value)
                : "255";
            writer.WriteCall("SetDestructableVertexColor", name, Tint("bvcr"), Tint("bvcg"), Tint("bvcb"), "255");
        }

        if (each.Life is not (0 or 100))
        {
            writer.WriteSet("life", JassExpression.InvokeSpaced("GetDestructableLife", name));
            writer.WriteCall("SetDestructableLife", name, JassExpression.Multiply(JassLiteral.Real(each.Life * 0.01f, 2), "life"));
        }

        if (ItemDrops.Any(each))
        {
            writer.WriteSet("t", JassExpression.InvokeSpaced("CreateTrigger"));
            writer.WriteCall("TriggerRegisterDeathEvent", "t", name);
            writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef("SaveDyingWidget"));
            writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef(ItemDrops.Of(each, place)));
        }
    }

    // World Editor gives a destructable its pitch and roll too since the file has them, and its colour since 3.0.
    private static bool IsTurned(PlacedFiles files) => files.Doodads!.FormatVersion >= MapWidgetsFormatVersion.v12;

    private static bool HasColor(PlacedFiles files) => IsTurned(files) && files.Editor3;

    // The call that makes a destructable: each more it is made with has a native of its own.
    private static string Creation(PlacedFiles files, DoodadData each)
    {
        var turned = IsTurned(files);
        var colored = HasColor(files);
        var raised = each.State.HasFlag(DoodadState.WithZ);
        var skin = each.SkinId == 0 ? each.TypeId : each.SkinId;
        var skinned = turned || files.Skins || skin != each.TypeId;
        var native = (skinned ? "BlzCreate" : "Create") + (each.Life == 0 ? "Dead" : "") + "Destructable" + (raised ? "Z" : "")
            + (skinned ? "WithSkin" : "") + (turned ? "PitchRoll" : "") + (colored ? "Color" : "");

        List<string> args = [JassLiteral.FourCC(each.TypeId), JassLiteral.Real(each.Position.X), JassLiteral.Real(each.Position.Y)];
        if (raised)
        {
            args.Add(JassLiteral.Real(each.Position.Z));
        }

        args.Add(PlacedUnitWriter.Degrees(each.Rotation));
        if (turned)
        {
            args.Add(PlacedUnitWriter.Degrees(each.Pitch));
            args.Add(PlacedUnitWriter.Degrees(each.Roll));
        }

        args.Add(JassLiteral.Real(each.Scale.X, 3));
        args.Add(JassLiteral.Int(each.Variation));
        if (skinned)
        {
            args.Add(JassLiteral.FourCC(skin));
        }

        if (colored)
        {
            args.Add(JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(24)));
        }

        return JassExpression.InvokeSpaced(native, [.. args]);
    }
}
