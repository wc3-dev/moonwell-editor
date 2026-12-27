using System.Globalization;

namespace MoonwellEditor.Ai;

/// <summary>The functions for what the workers do: build and harvest.</summary>
internal sealed partial class AiScript
{
    private const string WorkerAssignment = $"""
        {AiLines.Rule}
        // Determines all building and harvesting assignments for workers
        {AiLines.Rule}
        function WorkerAssignment takes nothing returns nothing
            loop
                call UpdateConditions(  )

                // Harvesting
                call ClearHarvestAI(  )
                call HarvestPriorities(  )

                // Building
                call InitBuildArray(  )
                call BuildPriorities(  )

                call Sleep( 2 )
            endloop
        endfunction

        """;

    private void BuildPriorities()
    {
        Function("BuildPriorities takes nothing returns nothing", "Specifies building priorities for workers");
        _lines.Add("    local integer mine = TownWithMine()");
        var blocks = new AiBlocks(_lines, When);
        foreach (var (build, count) in _ai.Builds.Zip(AiCounts.Of(_ai)))
        {
            blocks.Enter(build.When);
            var kind = build.Kind == AiBuildKind.Upgrade ? "BUILD_UPGRADE" : "BUILD_UNIT";
            blocks.Add(build.Kind == AiBuildKind.Expansion
                ? $"call BuildExpansion( {TypeOf(_ai.Hall)}, {TypeOf(_ai.Mine)} )"
                : $"call SetBuildAll( {kind}, {count}, {TypeOf(build.Code)}, {Town(build.Town)} )");
        }

        blocks.Leave();
        EndFunction();
    }

    private void HarvestPriorities()
    {
        Function("HarvestPriorities takes nothing returns nothing", "Specifies harvesting priorities for workers");
        _lines.Add($"""
                local integer mine = TownWithMine()
                local integer allGold = {CountOf(_ai.GoldWorker)}
                local integer allWood = {CountOf(_ai.LumberWorker)}
                local integer numWorkers
            """);
        var blocks = new AiBlocks(_lines, When);
        foreach (var harvest in _ai.Harvests)
        {
            blocks.Enter(harvest.When);
            Harvest(harvest, blocks);
        }

        blocks.Leave();
        EndFunction();
    }

    private static void Harvest(AiHarvest harvest, AiBlocks blocks)
    {
        var (function, all, attacking) = harvest.Resource == AiResource.Gold
            ? ("HarvestGold", "allGold", "awGold")
            : ("HarvestWood", "allWood", "awWood");
        var town = harvest.Town == AiTowns.Any ? "mine" : Town(harvest.Town);
        var call = $"call {function}( {town}, numWorkers )";
        if (harvest.Workers >= 0)
        {
            blocks.Add($"set numWorkers = {harvest.Workers}");
            blocks.Add(call);
            return;
        }

        blocks.Add($"set numWorkers = {(harvest.Workers == AiHarvest.All ? all : $"{all} - {attacking}")}");
        blocks.Add("if (numWorkers > 0) then");
        blocks.Add("    " + call);
        blocks.Add("endif");
    }

    private static string CountOf(string worker) => worker.Length == 0 ? "0" : $"GetUnitCountDone({TypeOf(worker)})";

    // A town of a mine in use goes by the one the first of them is at. The game knows one sign for a number below zero, whatever the
    // user's language has.
    private static string Town(int town) => town <= AiTowns.FirstMine ? $"mine + {AiTowns.FirstMine - town}" : town.ToString(CultureInfo.InvariantCulture);
}
