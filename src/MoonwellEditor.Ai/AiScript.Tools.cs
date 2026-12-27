namespace MoonwellEditor.Ai;

/// <summary>The functions that the others use.</summary>
internal sealed partial class AiScript
{
    // Those that are the same in every script.
    private const string FixedTools = $"""
        {AiLines.Rule}
        function CheckLastCommand takes boolean pop returns integer
            local integer cmd = GetLastCommand()
            if (pop) then
                call PopLastCommand(  )
            endif
            return cmd
        endfunction

        {AiLines.Rule}
        function CheckLastCommandData takes boolean pop returns integer
            local integer data = GetLastData()
            if (pop) then
                call PopLastCommand(  )
            endif
            return data
        endfunction

        {AiLines.Rule}
        function TotalFoodProduced takes nothing returns integer
            return GetPlayerState(ai_player,PLAYER_STATE_RESOURCE_FOOD_CAP)
        endfunction

        {AiLines.Rule}
        function ExpansionNeeded takes nothing returns boolean
            return take_exp
        endfunction

        {AiLines.Rule}
        function BuildExpansion takes integer hallID, integer mineID returns nothing
            if (HallsCompleted(hallID)) then
                call SetBuildExpa( TownCount(hallID) + 1, mineID )
            endif
        endfunction

        {AiLines.Rule}
        function CurrentAttackWave takes nothing returns integer
            return attackWave
        endfunction

        {AiLines.Rule}
        function ResetAttackUnits takes nothing returns nothing
            set awGold = 0
            set awWood = 0
            call InitAssaultGroup(  )
        endfunction

        """;

    private void AddAttackUnit()
    {
        Function("AddAttackUnit takes integer minQty, integer maxQty, integer unitID returns nothing");
        CountWorkers("gold", _ai.GoldWorker, "awGold");
        CountWorkers("wood", _ai.LumberWorker, "awWood");
        _lines.Add("    call SetAssaultGroup( minQty, maxQty, unitID )");
        EndFunction();
    }

    private void CountWorkers(string what, string worker, string count)
    {
        if (worker.Length > 0)
        {
            _lines.Add($"""
                    // Track attacking {what} workers
                    if (unitID == {TypeOf(worker)}) then
                        set {count} = {count} + minQty
                    endif

                """);
        }
    }
}
