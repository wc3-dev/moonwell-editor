using System.Collections.Immutable;
using System.Text;
using MoonwellEditor.Files;
using MoonwellEditor.Triggers;
using War3Net.Build.Script;

namespace MoonwellEditor.Ai;

/// <summary>
/// A <c>.wai</c> file, which World Editor's AI Editor keeps an AI in: numbers of four bytes, texts that end with a zero, and
/// types as their four letters, zeros for none. Nothing about it was known: it was worked out from 34 files, and World Editor
/// 3.0.1 was asked what its values mean.
/// </summary>
public static class AiFile
{
    /// <summary>What such a file ends with.</summary>
    public const string Extension = ".wai";

    // The version of the file in every one seen, and of the conditions in it, which are written as war3map.wtg 7 has them.
    private const int Version = 2;
    private const int ConditionsVersion = 7;

    // What the lists' entries begin with.
    private const int BuildEntry = 0;
    private const int HarvestEntry = 1;
    private const int TargetEntry = 2;

    private const int TestVersion = 1;
    private const int RoleCount = 4;
    private const string NoCode = "\0\0\0\0";

    // A text that is no UTF-8 would not come back as it was.
    private static readonly Encoding Text = new UTF8Encoding(false, throwOnInvalidBytes: true);

    /// <summary>Reads one.</summary>
    /// <param name="bytes">The file.</param>
    /// <param name="catalog">The functions an AI's conditions can have (<see cref="TriggerCatalog.ForAi"/>).</param>
    /// <exception cref="InvalidDataException">It is none, or one that would not be written back to the same bytes.</exception>
    public static AiData Read(byte[] bytes, TriggerCatalog catalog)
    {
        AiData ai;
        try
        {
            using var reader = new BinaryReader(new MemoryStream(bytes));
            ai = new Reader(reader, catalog).Read();
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            // A broken file can hold anything, and War3Net throws whatever it runs into in a condition.
            throw new InvalidDataException(Texts.Get("ai.unreadable", ("reason", exception.Message)), exception);
        }

        return Write(ai).AsSpan().SequenceEqual(bytes) ? ai : throw new InvalidDataException(Texts.Get("ai.notExact"));
    }

    /// <summary>Writes one.</summary>
    public static byte[] Write(AiData ai)
    {
        using var file = new MemoryStream();
        using (var writer = new BinaryWriter(file, Text, leaveOpen: true))
        {
            new Writer(writer).Write(ai);
        }

        return file.ToArray();
    }

    private sealed class Reader(BinaryReader reader, TriggerCatalog catalog)
    {
        public AiData Read()
        {
            Expect(Version);
            var ai = new AiData { Name = String(), Race = Named<AiRace>(), Options = (AiOptions)Int() };
            Expect(RoleCount);
            ai = ai with { GoldWorker = Code(), LumberWorker = Code(), Hall = Code(), Mine = Code() };

            var conditions = Count();
            Expect(ConditionsVersion);
            return ai with
            {
                Conditions = List(conditions, () => new AiCondition(Int(), String(), Function())),
                Heroes = List(AiData.HeroCount, Code),
                Chances = List(AiData.OrderCount, Int),
                Skills = List(AiData.HeroCount * AiData.HeroCount, () => List(AiData.SkillCount, Code)),
                Builds = List(Count(), () => Entry(BuildEntry, () => new AiBuild(Named<AiBuildKind>(), Code(), Int(), When()))),
                Harvests = List(Count(), () => Entry(HarvestEntry, () => new AiHarvest(Named<AiResource>(), Int(), Int(), When()))),
                Targets = List(Count(), () => Entry(TargetEntry, Target)),
                RepeatedWaves = Int(),
                MinimumForces = Int(),
                InitialDelay = Int(),
                Groups = List(Count(), () => new AiGroup(
                    Int(), String(), List(Count(), () => new AiGroupUnit(Code(), Int(), Int(), When())))),
                Waves = List(Count(), () => new AiWave(Int(), Int())),
                Test = Test(),
                Objects = Flag() ? new AiObjects(String(), String(), [.. Rest()]) : null,
            };
        }

        private AiTarget Target()
        {
            var kind = Named<AiTargetKind>();
            var (from, to, flyers) = kind == AiTargetKind.CreepCamp ? (Int(), Int(), Flag()) : default;
            return new AiTarget(kind, When(), from, to, flyers);
        }

        private AiTest Test()
        {
            Expect(TestVersion);
            return new AiTest
            {
                Options = (AiTestOptions)Int(),
                Speed = Int(),
                Map = String(),
                Slots = List(Count(), () => new AiSlot(Int(), Int(), Int(), Int(), Int(), Int(), Int(), String())),
            };
        }

        private AiWhen When()
        {
            var (condition, name, function) = (Int(), String(), Function());
            return new AiWhen(condition, function, name);
        }

        private TriggerFunction? Function() => LoneCondition.Read(reader, catalog);

        private T Entry<T>(int kind, Func<T> read)
        {
            Expect(kind);
            return read();
        }

        private int Int() => reader.ReadInt32();

        // The page gets it by its name, so one without would keep all from being shown.
        private T Named<T>()
            where T : struct, Enum =>
            Int() is var number && Enum.IsDefined(typeof(T), number) ? (T)(object)number : throw Unexpected(number);

        private bool Flag() => Int() switch
        {
            0 => false,
            1 => true,
            var other => throw Unexpected(other),
        };

        // Each thing counted has some bytes of its own: a damaged number must not take all memory.
        private int Count()
        {
            var count = Int();
            var left = reader.BaseStream.Length - reader.BaseStream.Position;
            return count >= 0 && count <= left ? count : throw Unexpected(count);
        }

        private void Expect(int expected)
        {
            if (Int() is var number && number != expected)
            {
                throw Unexpected(number);
            }
        }

        private InvalidDataException Unexpected(int number) =>
            new(Texts.Get("ai.unexpected", ("number", number), ("at", reader.BaseStream.Position - sizeof(int))));

        private string Code() => Encoding.Latin1.GetString(reader.ReadBytes(sizeof(int))) is var code && code != NoCode ? code : "";

        private string String()
        {
            var bytes = new List<byte>();
            while (reader.ReadByte() is var each and not 0)
            {
                bytes.Add(each);
            }

            return Text.GetString([.. bytes]);
        }

        private byte[] Rest() => reader.ReadBytes((int)(reader.BaseStream.Length - reader.BaseStream.Position));

        // The reads go in the order they are asked for, so nothing here may be put off.
        private static ImmutableList<T> List<T>(int count, Func<T> read)
        {
            var list = ImmutableList.CreateBuilder<T>();
            for (var i = 0; i < count; i++)
            {
                list.Add(read());
            }

            return list.ToImmutable();
        }
    }

    private sealed class Writer(BinaryWriter writer)
    {
        public void Write(AiData ai)
        {
            Int(Version);
            String(ai.Name);
            Int((int)ai.Race);
            Int((int)ai.Options);
            Int(RoleCount);
            Codes([ai.GoldWorker, ai.LumberWorker, ai.Hall, ai.Mine]);

            Int(ai.Conditions.Count);
            Int(ConditionsVersion);
            foreach (var condition in ai.Conditions)
            {
                Int(condition.Id);
                String(condition.Name);
                Function(condition.Function);
            }

            Codes(ai.Heroes);
            ai.Chances.ForEach(Int);
            ai.Skills.ForEach(Codes);

            List(ai.Builds, build =>
            {
                Int(BuildEntry);
                Int((int)build.Kind);
                Code(build.Code);
                Int(build.Town);
                When(build.When);
            });
            List(ai.Harvests, harvest =>
            {
                Int(HarvestEntry);
                Int((int)harvest.Resource);
                Int(harvest.Town);
                Int(harvest.Workers);
                When(harvest.When);
            });
            List(ai.Targets, target =>
            {
                Int(TargetEntry);
                Int((int)target.Kind);
                if (target.Kind == AiTargetKind.CreepCamp)
                {
                    Int(target.From);
                    Int(target.To);
                    Flag(target.Flyers);
                }

                When(target.When);
            });

            Int(ai.RepeatedWaves);
            Int(ai.MinimumForces);
            Int(ai.InitialDelay);
            List(ai.Groups, group =>
            {
                Int(group.Id);
                String(group.Name);
                List(group.Units, unit =>
                {
                    Code(unit.Code);
                    Int(unit.Min);
                    Int(unit.Max);
                    When(unit.When);
                });
            });
            List(ai.Waves, wave =>
            {
                Int(wave.Group);
                Int(wave.Delay);
            });

            Test(ai.Test);
            Flag(ai.Objects != null);
            if (ai.Objects is { } objects)
            {
                String(objects.Path);
                String(objects.Time);
                writer.Write(objects.Data.AsSpan());
            }
        }

        private void Test(AiTest test)
        {
            Int(TestVersion);
            Int((int)test.Options);
            Int(test.Speed);
            String(test.Map);
            List(test.Slots, slot =>
            {
                Int(slot.Slot);
                Int(slot.Team);
                Int(slot.Race);
                Int(slot.Color);
                Int(slot.Handicap);
                Int(slot.Flags);
                Int(slot.Difficulty);
                String(slot.Script);
            });
        }

        private void When(AiWhen when)
        {
            Int(when.Condition);
            String(when.Name);
            Function(when.Function);
        }

        private void Function(TriggerFunction? function) => LoneCondition.Write(writer, function);

        private void List<T>(ImmutableList<T> list, Action<T> write)
        {
            Int(list.Count);
            list.ForEach(write);
        }

        private void Codes(ImmutableList<string> codes) => codes.ForEach(Code);

        private void Code(string code) => writer.Write(Encoding.Latin1.GetBytes(code.Length == 0 ? NoCode : code));

        private void String(string text)
        {
            writer.Write(Text.GetBytes(text));
            writer.Write((byte)0);
        }

        private void Flag(bool flag) => Int(flag ? 1 : 0);

        private void Int(int number) => writer.Write(number);
    }
}
