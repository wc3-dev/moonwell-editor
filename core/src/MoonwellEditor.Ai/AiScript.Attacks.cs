namespace MoonwellEditor.Ai;

/// <summary>The functions for the attacks: who goes, when and where to.</summary>
internal sealed partial class AiScript
{
    private const string AttackTarget = $"""
        {AiLines.Rule}
        // Basic attack functionality
        {AiLines.Rule}
        function AttackTarget takes unit target, boolean addAlliance returns nothing
            if (target == null) then
                return
            endif
            if (addAlliance) then
                call SetAllianceTarget( target )
            endif
            call FormGroup( 3, true )
            call AttackMoveKillA( target )
            if (not addAlliance) then
                call SetAllianceTarget( null )
            endif
        endfunction

        """;

    private void HaveMinimumAttackers()
    {
        Function("HaveMinimumAttackers takes nothing returns boolean", "Returns true if the minimum forces for an attack exist");
        _lines.Add($"""
                local integer count

                // Check for attack wave limit
                if (attackWave > {_ai.Waves.Count}) then
                    return false
                endif

            """);

        // A group that is not there is the first hero too.
        var group = _ai.Groups.FirstOrDefault(group => group.Id == _ai.MinimumForces);
        if (group == null)
        {
            _lines.Add("""
                    // First Hero Only
                    if (GetUnitCountDone(hero_id) < 1) then
                        return false
                    endif

                """);
        }
        else
        {
            _lines.Add($"    // Attack Group: {group.Name}");
        }

        if (group is { Units.Count: 0 })
        {
            _lines.Add("""
                    // - No units in this attack group.  Never attack
                    return false
                """);
        }
        else
        {
            if (group != null)
            {
                AskFor(group);
            }

            _lines.Add("    return true");
        }

        EndFunction();
    }

    // Asks for the least of each type; where the group names none, for one of any of them.
    private void AskFor(AiGroup group)
    {
        if (group.Units.All(unit => unit.Min <= 0))
        {
            AskForAnyOf(group);
            return;
        }

        var blocks = new AiBlocks(_lines, When);
        foreach (var unit in group.Units.Where(unit => unit.Min > 0))
        {
            blocks.Enter(unit.When);
            blocks.Add($"set count = GetUnitCountDone( {TypeOf(unit.Code)} )");
            blocks.Add($"if (count < {unit.Min}) then");
            blocks.Add("    return false");
            blocks.Add("endif");
        }

        blocks.Leave();
    }

    private void AskForAnyOf(AiGroup group)
    {
        _lines.Add("""
                // No specific minimums exist, checking for at least one unit
                set count = 0
            """);
        foreach (var unit in group.Units)
        {
            _lines.Add($"    set count = count + GetUnitCountDone({TypeOf(unit.Code)})");
        }

        _lines.Add("""
                if (count < 1) then
                    return false
                endif
            """);
    }

    private void PrepareAttackGroup()
    {
        Function("PrepareAttackGroup takes integer groupID returns nothing", "Assigns units to attack based on the given attack group");
        _lines.Add("""
                local integer all

            """);
        foreach (var (index, group) in _ai.Groups.Index())
        {
            _lines.Add($"    {(index == 0 ? "" : "    ")}// Attack Group #{index + 1}: {group.Name}");
            _lines.Add($"    {IfAt(index)} (groupID == {index + 1}) then");
            var blocks = new AiBlocks(_lines, When, 2);
            foreach (var unit in group.Units)
            {
                blocks.Enter(unit.When);
                Send(unit, blocks);
            }

            blocks.Leave();
            _lines.Add("");
        }

        if (_ai.Groups.Count > 0)
        {
            _lines.Add("    endif");
        }

        EndFunction();
    }

    private static void Send(AiGroupUnit unit, AiBlocks blocks)
    {
        var type = TypeOf(unit.Code);
        if (unit.Min >= 0 && unit.Max >= 0)
        {
            blocks.Add($"call AddAttackUnit( {unit.Min + ",",-4} {unit.Max + ",",-4} {type} )");
            return;
        }

        blocks.Add($"set all = GetUnitCountDone( {type} )");
        if (unit.Max >= 0)
        {
            blocks.Add($"set all = all - {unit.Max}");
            blocks.Add("if (all < 0) then");
            blocks.Add("    set all = 0");
            blocks.Add("endif");
        }

        blocks.Add($"call AddAttackUnit( {(unit.Min >= 0 ? "all, -1, " : "all, all,")} {type} )");
    }

    private void PrepareForces()
    {
        Function("PrepareForces takes nothing returns nothing", "Prepares an attack group based on the current attack wave");
        Choice([
            .. _ai.Waves.Select(wave => _ai.Groups.FindIndex(group => group.Id == wave.Group) + 1).Index()
                .Where(wave => wave.Item > 0)
                .Select(wave => ($"attackWave == {wave.Index + 1}", $"call PrepareAttackGroup( {wave.Item} )")),
        ]);
        EndFunction();
    }

    private void AttackWaveDelay()
    {
        Function("AttackWaveDelay takes integer inWave returns nothing", "Sleep delays for each attack wave");
        _lines.Add("""
                if (inWave < nextDelay) then
                    return
                endif

            """);
        List<(string, string)> delays =
        [
            .. _ai.Waves.Select(wave => wave.Delay).Prepend(_ai.InitialDelay).Index()
                .Where(delay => delay.Item > 0)
                .Select(delay => ($"inWave == {delay.Index}", $"call Sleep( {delay.Item} )")),
        ];
        Choice(delays);
        if (delays.Count > 0)
        {
            _lines.Add("");
        }

        _lines.Add("    set nextDelay = inWave + 1");
        EndFunction();
    }

    private void AttackWaveUpdate()
    {
        Function("AttackWaveUpdate takes nothing returns nothing", "Advances attack wave counter");
        _lines.Add("""
                call AttackWaveDelay( attackWave )
                set attackWave = attackWave + 1
            """);
        if (_ai.RepeatedWaves > 0)
        {
            _lines.Add($"""
                    if (attackWave > {_ai.Waves.Count}) then
                        set attackWave = {_ai.Waves.Count - _ai.RepeatedWaves + 1}
                        set nextDelay = attackWave + 1
                    endif
                """);
        }

        EndFunction();
    }

    private void LaunchAttack()
    {
        Function("LaunchAttack takes nothing returns nothing", "Initiates an attack based on target priorities");
        _lines.Add("""
                local unit target = null
                local boolean setAlly = true

                // Don't launch any attack while town is threatened
                if (TownThreatened()) then
                    call Sleep( 2 )
                    return
                endif

            """);
        var blocks = new AiBlocks(_lines, When);
        foreach (var (index, target) in _ai.Targets.Index())
        {
            // World Editor writes this before it ends the block of the target before.
            blocks.Add($"// Target Priority #{index + 1}");
            blocks.Enter(target.When);
            Find(target).ForEach(blocks.Add);
            _lines.Add("");
        }

        blocks.Leave();
        _lines.Add("""
                // Attack the target and increment attack wave
                if (target != null) then
                    call AttackTarget( target, setAlly )
                    call AttackWaveUpdate(  )
                else
                    // If no target was found, sleep a bit before trying again
                    call Sleep( 20 )
                endif
            """);
        EndFunction();
    }

    private static List<string> Find(AiTarget target)
    {
        List<string> find = target.Kind switch
        {
            AiTargetKind.Alliance =>
            [
                "set target = GetAllianceTarget()",
                "if (target != null) then",
                "    set setAlly = false",
                "endif",
            ],
            AiTargetKind.Expansion =>
            [
                "set target = GetExpansionFoe()",
                "if (target != null) then",
                "    set take_exp = false",
                "endif",
            ],
            AiTargetKind.MajorAssault => ["set target = GetMegaTarget()"],
            AiTargetKind.EnemyExpansion => ["set target = GetEnemyExpansion()"],
            AiTargetKind.AnyTown =>
            [
                "set target = GetEnemyExpansion()",
                "if (target == null) then",
                "    call StartGetEnemyBase(  )",
                "    loop",
                "        exitwhen (not WaitGetEnemyBase())",
                "        call SuicideSleep( 1 )",
                "    endloop",
                "    set target = GetEnemyBase()",
                "endif",
            ],
            AiTargetKind.CreepCamp =>
                [$"set target = GetCreepCamp( {target.From}, {target.To}, {(target.Flyers ? "true" : "false")} )"],
            _ => ["call PurchaseZeppelin(  )", "return"],
        };
        return ["if (target == null) then", .. find.Select(line => "    " + line), "endif"];
    }

    private void AttackAssignment()
    {
        Function("AttackAssignment takes nothing returns nothing", "Determines all attacking assignments");
        _lines.Add("""
                call StaggerSleep( 0, 2 )
                if (attackWave == 1) then
                    call AttackWaveDelay( 0 )
                endif
                loop
                    loop
                        call UpdateConditions(  )
                        exitwhen (HaveMinimumAttackers() and not CaptainRetreating())
                        call Sleep( 2 )
                    endloop
            """);
        if (_ai.Options.HasFlag(AiOptions.RemoveInjuries))
        {
            _lines.Add("        call RemoveInjuries(  )");
        }

        _lines.Add("""
                    call ResetAttackUnits(  )
                    call PrepareForces(  )
                    call LaunchAttack(  )
                endloop
            """);
        EndFunction();
    }
}
