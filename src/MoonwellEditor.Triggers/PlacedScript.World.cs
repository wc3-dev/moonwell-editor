using System.Globalization;
using War3Net.Build;
using War3Net.Build.Common;
using War3Net.Build.Environment;
using War3Net.Build.Providers;
using War3Net.Build.Extensions;
using War3Net.Build.Widget;
using War3Net.CodeAnalysis;
using War3Net.CodeAnalysis.Jass;
using War3Net.CodeAnalysis.Jass.Extensions;
using War3Net.Common.Extensions;

namespace MoonwellEditor.Triggers;

// What each part is written as. The regions, cameras, random groups and item tables are War3Net's MapScriptBuilder's
// (MIT), with what World Editor does differently, checked against every map of the install.
public sealed partial class PlacedScript
{
    // The part's content for the files; empty when they make nothing.
    private Content Generate(PartLayout layout, HashSet<string> names, bool lua)
    {
        _lua = lua;
        var info = _info.Value ?? throw new InvalidDataException("The map has no war3map.w3i.");
        _map = new Map { Info = info };
        SetDefaultOptionsForMap(_map);
        TriggerVariableReferences.Clear();
        foreach (var name in names)
        {
            TriggerVariableReferences[name] = true;
        }

        var content = new Content();
        switch (layout.Part)
        {
            case PlacedPart.RandomGroups:
                if (ShouldGenerateInitRandomGroups(_map))
                {
                    content.Set("Random Groups", Functions(writer => GenerateInitRandomGroups(_map, writer), blank: true));
                    // World Editor does not align these, which War3Net's writer does.
                    content.Set(GlobalsPiece, info.RandomUnitTables!.Select((_, at) =>
                        lua ? $"gg_rg_{at:D3} = {TriggerLua.NewArray("integer")}" : $"    integer array gg_rg_{at:D3}"));
                    content.Set(CallsPiece, layout.Calls);
                }

                break;

            case PlacedPart.ItemTables:
                if (ShouldGenerateMapItemTables(_map))
                {
                    content.Set("Map Item Tables", Functions(writer =>
                    {
                        foreach (var table in info.RandomItemTables!)
                        {
                            // War3Net's writer of a map table drops a class of random items; a unit's does not.
                            writer.WriteFunction(table.GetDropItemsFunctionName());
                            WriteItemTableDropItemsStatements(_map, table.ItemSets, true, writer);
                            writer.EndFunction();
                            writer.WriteLine();
                        }
                    }, blank: true));
                }

                break;

            case PlacedPart.Units:
                if (_units.Value is { } units)
                {
                    _map.Units = units;
                    _map.Regions = _regions.Value;
                    Units(content);
                }

                break;

            case PlacedPart.Destructables:
                _map.Doodads = _doodads.Value;
                if (_map.Doodads != null)
                {
                    Destructables(content, layout);
                }

                break;

            case PlacedPart.Regions:
                _map.Regions = _regions.Value;
                if (_map.Regions is { Regions.Count: > 0 })
                {
                    content.Set("Regions", Functions(writer => GenerateCreateRegions(_map, writer), blank: true));
                    content.Set(GlobalsPiece, Variables(writer => GenerateRegionVariables(_map, writer), name => name + " = nil"));
                    content.Set(CallsPiece, layout.Calls);
                }

                break;

            case PlacedPart.Cameras:
                _map.Cameras = _cameras.Value;
                if (_map.Cameras is { Cameras.Count: > 0 })
                {
                    var cameras = Functions(writer => GenerateCreateCameras(_map, writer), blank: true);
                    // World Editor's Lua has no blank lines in CreateCameras.
                    if (lua)
                    {
                        var end = cameras.LastIndexOf("end");
                        cameras = [.. cameras.Take(end).Where(line => line.Trim().Length > 0), .. cameras.Skip(end)];
                    }

                    content.Set("Cameras", cameras);
                    content.Set(GlobalsPiece, Variables(writer => GenerateCameraVariables(_map, writer), name => name + " = nil"));
                    content.Set(CallsPiece, layout.Calls);
                }

                break;

            case PlacedPart.CameraBounds:
                content.Set(LinesPiece, [CameraBounds()]);
                break;

            case PlacedPart.Surroundings:
                content.Set(LinesPiece, Surroundings());
                break;

            case PlacedPart.StartLocations:
                content.Set(LinesPiece, StartLocations());
                break;
        }

        return content;
    }

    // A part's functions, each followed by a blank line, in the map's language.
    private List<string> Functions(Action<IndentedTextWriter> write, bool blank = false)
    {
        var lines = Text(writer =>
        {
            write(writer);
            if (blank)
            {
                writer.WriteLine();
            }
        });
        return _lua ? LuaBlanks(new TriggerLua(ScriptTypes.Read()).Lines(lines)) : lines;
    }

    // The globals' lines, in JASS as War3Net aligns them.
    private List<string> Variables(Action<IndentedTextWriter> write, Func<string, string> lua)
    {
        var lines = Text(writer =>
        {
            writer.Indent();
            write(writer);
        });
        return _lua
            ? lines.Select(line => lua(line.Split(' ', StringSplitOptions.RemoveEmptyEntries).First(word => word.StartsWith("gg_", StringComparison.Ordinal)))).ToList()
            : lines;
    }

    // The game does not make from war3map.doo a destructable marked as neither visible nor solid there: World Editor
    // marks so each one its script makes, one a trigger names or that drops items.
    private static bool MadeByScript(DoodadData destructable) =>
        (destructable.State & (DoodadState.NonSolidVisible | DoodadState.Normal)) == 0;

    /// <inheritdoc />
    protected override bool ShouldGenerateDestructableVariable(DoodadData doodadData) =>
        MadeByScript(doodadData) && base.ShouldGenerateDestructableVariable(doodadData);

    /// <inheritdoc />
    protected override bool ShouldGenerateDestructableItemTablesForDoodad(Map map, DoodadData doodadData) =>
        MadeByScript(doodadData) && doodadData.HasItemTableSets();

    private void Destructables(Content content, PartLayout layout)
    {
        if (ShouldGenerateDestructableItemTables(_map))
        {
            content.Set("Destructable Item Tables", Functions(writer =>
            {
                var doodads = _map.Doodads!.Doodads;
                for (var i = 0; i < doodads.Count; i++)
                {
                    if (ShouldGenerateDestructableItemTablesForDoodad(_map, doodads[i]))
                    {
                        GenerateItemTableDropItems(_map, doodads[i], i, writer);
                    }
                }
            }, blank: true));
        }

        if (_map.Doodads!.Doodads.Any(ShouldGenerateDestructableVariable))
        {
            content.Set("Destructable Objects", Functions(writer => GenerateCreateAllDestructables(_map, writer), blank: true));
            content.Set(GlobalsPiece, Variables(writer => GenerateDestructableVariables(_map, writer), name => name + " = nil"));
            content.Set(CallsPiece, layout.Calls);
        }
    }

    /// <inheritdoc />
    // World Editor numbers a group by its place in the map's list, spaces the comparisons, and writes each group's array
    // by that place; War3Net's writer takes the group's own number.
    protected override void GenerateInitRandomGroups(Map map, IndentedTextWriter writer)
    {
        writer.WriteFunction("InitRandomGroups");
        writer.WriteLocal(JassKeyword.Integer, "curset");
        writer.WriteLine();

        var tables = map.Info!.RandomUnitTables!;
        for (var at = 0; at < tables.Count; at++)
        {
            var table = tables[at];
            var array = $"gg_rg_{at:D3}";
            writer.WriteComment($"Group {at} - {table.Name}");
            writer.WriteCall("RandomDistReset");
            for (var i = 0; i < table.UnitSets.Count; i++)
            {
                writer.WriteCall("RandomDistAddItem", JassLiteral.Int(i), JassLiteral.Int(table.UnitSets[i].Chance));
            }

            writer.WriteSet("curset", JassExpression.InvokeSpaced("RandomDistChoose"));
            writer.WriteLine();

            for (var set = 0; set < table.UnitSets.Count; set++)
            {
                var condition = $"(curset == {set})";
                if (set == 0)
                {
                    writer.WriteIf(condition);
                }
                else
                {
                    writer.WriteElseIf(condition);
                }

                for (var position = 0; position < table.Types.Count; position++)
                {
                    var id = table.UnitSets[set].UnitIds[position];
                    var unit = RandomUnitProvider.IsRandomUnit(id, out var level)
                        ? JassExpression.InvokeSpaced("ChooseRandomCreep", JassLiteral.Int(level))
                        : id == 0 ? "-1" : JassLiteral.FourCC(id);
                    writer.WriteSet($"{array}[{position}]", unit);
                }
            }

            writer.WriteElse();
            for (var position = 0; position < table.Types.Count; position++)
            {
                writer.WriteSet($"{array}[{position}]", "-1");
            }

            writer.WriteEndIf();
            writer.WriteLine();
        }

        writer.EndFunction();
    }

    /// <inheritdoc />
    // An ambient sound is set at the terrain's height at the region's centre, which War3Net's writer leaves at 0.
    protected override void GenerateCreateRegions(Map map, IndentedTextWriter writer)
    {
        writer.WriteFunction("CreateRegions");
        writer.WriteLocal("weathereffect", "we");
        writer.WriteLine();

        foreach (var region in map.Regions!.Regions)
        {
            var name = region.GetVariableName();
            writer.WriteSet(name, JassExpression.InvokeSpaced(
                "Rect",
                JassLiteral.Real(region.Left),
                JassLiteral.Real(region.Bottom),
                JassLiteral.Real(region.Right),
                JassLiteral.Real(region.Top)));
            if (region.WeatherType != WeatherType.None)
            {
                writer.WriteSet("we", JassExpression.InvokeSpaced("AddWeatherEffect", name, JassLiteral.FourCC((int)region.WeatherType)));
                writer.WriteCall("EnableWeatherEffect", "we", JassKeyword.True);
            }

            if (!string.IsNullOrEmpty(region.AmbientSound))
            {
                var terrain = _terrain.Value ?? throw new InvalidDataException("The map has no war3map.w3e.");
                writer.WriteCall(
                    "SetSoundPosition",
                    region.AmbientSound,
                    JassLiteral.Real(region.CenterX),
                    JassLiteral.Real(region.CenterY),
                    JassLiteral.Real(GroundAt(terrain, region.CenterX, region.CenterY)));
                writer.WriteCall(
                    "RegisterStackedSound",
                    region.AmbientSound,
                    JassKeyword.True,
                    JassLiteral.Real(region.Width),
                    JassLiteral.Real(region.Height));
            }
        }

        writer.EndFunction();
    }

    /// <inheritdoc />
    // War3Net's lacks World Editor 3.0's pitch, roll and colour, and numbers an item table by another count than the
    // table's function.
    protected override void GenerateCreateAllDestructables(Map map, IndentedTextWriter writer)
    {
        writer.WriteFunction("CreateAllDestructables");
        writer.WriteLocal("destructable", "d");
        writer.WriteLocal("trigger", "t");
        writer.WriteLocal(JassKeyword.Real, "life");
        if (_lua)
        {
            writer.WriteLine();
        }

        var turned = map.Doodads!.FormatVersion >= MapWidgetsFormatVersion.v12;
        // By type, in the order of the C runtime's qsort, as World Editor lists the items.
        var made = map.Doodads.Doodads.Select((Each, Id) => (Each, Id)).Where(pair => ShouldGenerateDestructableVariable(pair.Each)).ToArray();
        CrtSort(made, (a, b) => string.CompareOrdinal(a.Each.TypeId.ToRawcode(), b.Each.TypeId.ToRawcode()));
        foreach (var (each, id) in made)
        {
            var name = each.GetVariableName();
            var dead = each.Life == 0;
            var raised = each.State.HasFlag(DoodadState.WithZ);
            var skin = each.SkinId == 0 ? each.TypeId : each.SkinId;
            var skinned = turned || ForceGenerateDestructableWithSkin || skin != each.TypeId;
            var native = (skinned ? "BlzCreate" : "Create") + (dead ? "Dead" : "") + "Destructable" + (raised ? "Z" : "")
                + (turned ? "WithSkinPitchRollColor" : skinned ? "WithSkin" : "");

            var args = new List<string>
            {
                JassLiteral.FourCC(each.TypeId),
                JassLiteral.Real(each.Position.X),
                JassLiteral.Real(each.Position.Y),
            };
            if (raised)
            {
                args.Add(JassLiteral.Real(each.Position.Z));
            }

            args.Add(Facing(each.Rotation));
            if (turned)
            {
                args.Add(Facing(each.Pitch));
                args.Add(Facing(each.Roll));
            }

            args.Add(JassLiteral.Real(each.Scale.X, 3));
            args.Add(JassLiteral.Int(each.Variation));
            if (skinned)
            {
                args.Add(JassLiteral.FourCC(skin));
            }

            if (turned)
            {
                args.Add(JassExpression.Invoke("ConvertPlayerColor", JassLiteral.Int(24)));
            }

            writer.WriteSet(name, JassExpression.InvokeSpaced(native, [.. args]));
            if (turned)
            {
                var type = each.TypeId.ToRawcode();
                string Tint(string field) => int.TryParse(_field(type, field), CultureInfo.InvariantCulture, out var value)
                    ? JassLiteral.Int(value)
                    : "255";
                writer.WriteCall("SetDestructableVertexColor", name, Tint("bvcr"), Tint("bvcg"), Tint("bvcb"), "255");
            }

            if (!dead && each.Life != 100)
            {
                writer.WriteSet("life", JassExpression.InvokeSpaced("GetDestructableLife", name));
                writer.WriteCall("SetDestructableLife", name, JassExpression.Multiply(JassLiteral.Real(each.Life * 0.01f, 2), "life"));
            }

            if (each.HasItemTable())
            {
                writer.WriteSet("t", JassExpression.InvokeSpaced("CreateTrigger"));
                writer.WriteCall("TriggerRegisterDeathEvent", "t", name);
                writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef("SaveDyingWidget"));
                writer.WriteCall("TriggerAddAction", "t", JassExpression.FunctionRef(each.GetDropItemsFunctionName(id)));
            }
        }

        writer.EndFunction();
    }

    // main's SetCameraBounds: the map's bounds by the terrain and the margins in war3map.w3i, else its four corners.
    private string CameraBounds()
    {
        var info = _map.Info!;
        string[] args;
        if (info.CameraBoundsComplements is not { } margin)
        {
            var bounds = info.CameraBounds;
            args = new[] { bounds.BottomLeft, bounds.TopRight, bounds.TopLeft, bounds.BottomRight }
                .SelectMany(corner => new[] { JassLiteral.Real(corner.X), JassLiteral.Real(corner.Y) })
                .ToArray();
        }
        else
        {
            var terrain = _terrain.Value ?? throw new InvalidDataException("The map has no war3map.w3e.");
            string From(float edge, string side) => $"{JassLiteral.Real(edge)} + GetCameraMargin(CAMERA_MARGIN_{side})";
            string To(float edge, string side) => $"{JassLiteral.Real(edge)} - GetCameraMargin(CAMERA_MARGIN_{side})";
            var left = From(terrain.Left + (128 * margin.Left), "LEFT");
            var bottom = From(terrain.Bottom + (128 * margin.Bottom), "BOTTOM");
            var right = To(terrain.Right - (128 * margin.Right), "RIGHT");
            var top = To(terrain.Top - (128 * margin.Top), "TOP");
            args = [left, bottom, right, top, left, top, right, bottom];
        }

        var call = $"SetCameraBounds({(_lua ? "" : " ")}{string.Join(", ", args)}{(_lua ? "" : " ")})";
        return _lua ? call : "    call " + call;
    }

    // main's light and ambient sounds: the light is the map's own when it has one, else its tileset's, as the sounds are.
    private IEnumerable<string> Surroundings()
    {
        var info = _map.Info!;
        var light = info.LightEnvironment == 0 ? info.Tileset : info.LightEnvironment;
        (string Native, string[] Args)[] calls =
        [
            ("SetDayNightModels", [LightEnvironmentProvider.GetTerrainLightEnvironmentModel(light), LightEnvironmentProvider.GetUnitLightEnvironmentModel(light)]),
            ("SetAmbientDaySound", [SoundEnvironmentProvider.GetAmbientDaySound(info.Tileset)]),
            ("SetAmbientNightSound", [SoundEnvironmentProvider.GetAmbientNightSound(info.Tileset)]),
        ];
        return calls.Select(call =>
        {
            var args = string.Join(", ", call.Args.Select(JassLiteral.String));
            return _lua ? $"{call.Native}({args})" : $"    call {call.Native}( {args} )";
        });
    }

    // config's start locations: each player's start location unit, which World Editor keeps war3map.w3i's place with,
    // else that place.
    private IEnumerable<string> StartLocations()
    {
        var players = _map.Info!.Players;
        for (var i = 0; i < players.Count; i++)
        {
            var unit = _units.Value?.Units.FirstOrDefault(each => each.OwnerId == players[i].Id && each.IsPlayerStartLocation());
            var (x, y) = unit != null ? (unit.Position.X, unit.Position.Y) : (players[i].StartPosition.X, players[i].StartPosition.Y);
            var args = $"{JassLiteral.Int(i)}, {JassLiteral.Real(x)}, {JassLiteral.Real(y)}";
            yield return _lua ? $"DefineStartLocation({args})" : $"    call DefineStartLocation( {args} )";
        }
    }
}
