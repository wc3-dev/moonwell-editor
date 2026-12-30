using MoonwellEditor.Bridge;

namespace MoonwellEditor.Contract.Tests;

/// <summary>An answer.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Title">Its title; null for none.</param>
public sealed record Answer(string Name, string? Title);

public sealed record Args(int Level, string? Parent, Mode Mode = Mode.HighDetail, string? Path = null);

/// <summary>Lists with and without gaps.</summary>
/// <param name="Full">One without.</param>
/// <param name="Gaps">One with.</param>
/// <param name="None">One that can be missing too.</param>
public sealed record Lists(IReadOnlyList<Mode> Full, IReadOnlyList<Recursive?> Gaps, IReadOnlyList<Recursive?>? None);

public sealed record Holder(
    IReadOnlyList<string> Names, IReadOnlyDictionary<string, int> ByName, IReadOnlyDictionary<Mode, double> ByMode, Mode? One);

public enum Mode
{
    Low,
    HighDetail,
}

public enum SampleError
{
    NotHome,
}

/// <summary>The <c>x</c> of <see cref="Answer"/>.</summary>
public sealed record Documented(string Value);

public sealed record Loose(object Payload);

public sealed record AnyJson(System.Text.Json.JsonElement Value);

public sealed record Recursive(string Path, Recursive? Child);

public sealed record Both(string Name = "");

public sealed record Clash(First.Thing A, Second.Thing B);

/// <summary>What both sides know.</summary>
public static class SampleRules
{
    /// <summary>The most.</summary>
    public static int Most => 12;

    public static IReadOnlyList<Mode> Modes { get; } = [Mode.HighDetail, Mode.Low];
}

public sealed class TypeScriptWriterTests
{
    private static readonly DocComments Docs = DocComments.Of(typeof(Answer).Assembly);

    [Fact]
    public void A_subject_has_its_messages_events_files_and_codes()
    {
        var text = Types(new Sample(
        [
            Command.Of("ping", () => "pong"),
            Command.OfNullable<Args, Answer>("find", _ => null),
            Command.Do("close", () => { }),
            Command.Tell<Args>("type", _ => { }),
        ]));

        Assert.Contains(
            """
            export type Bridge = {
              /** A subject of the tests. */
              sample: {
                commands: {
                  close: { args: Record<string, never>; answer: null };
                  find: { args: Args; answer: Answer | null };
                  ping: { args: Record<string, never>; answer: string };
                };
                tells: {
                  type: Args;
                };
                events: {
                  changed: Answer;
                  ended: Record<string, never>;
                };
                files: {
                  picture: Args;
                };
                errors: SampleError;
              };
            };
            """.ReplaceLineEndings("\n"),
            text);
        Assert.Contains("export type ErrorCode = MessageError | Bridge[keyof Bridge][\"errors\"];\n", text);
        Assert.Contains("export type SampleError = \"notHome\";\n", text);
        Assert.Contains("export type MessageError = \"unknownMessage\" | \"badRequest\" | \"failed\";\n", text);
    }

    [Fact]
    public void A_list_says_whether_it_can_have_null_in_it()
    {
        var text = Types(Answering<Lists>());
        Assert.Contains("  full: Mode[];\n", text);
        Assert.Contains("  gaps: (Recursive | null)[];\n", text);
        Assert.Contains("  none: (Recursive | null)[] | null;\n", text);
    }

    [Fact]
    public void A_record_says_what_can_be_null_and_what_may_be_left_out()
    {
        var text = Types(Answering<Answer>(), Taking<Args>());

        Assert.Contains("  name: string;\n", text);
        Assert.Contains("  title: string | null;\n", text);
        Assert.Contains("  level: number;\n", text);
        Assert.Contains("  parent: string | null;\n", text);
        Assert.Contains("  mode?: Mode;\n", text);
        Assert.Contains("  path?: string | null;\n", text);
    }

    [Fact]
    public void Lists_dictionaries_and_enums()
    {
        var text = Types(Answering<Holder>());

        Assert.Contains("  names: string[];\n", text);
        Assert.Contains("  byName: Record<string, number>;\n", text);
        Assert.Contains("  byMode: Partial<Record<Mode, number>>;\n", text);
        Assert.Contains("  one: Mode | null;\n", text);
        Assert.Contains("export type Mode = \"low\" | \"highDetail\";\n", text);
    }

    [Fact]
    public void Any_json_is_unknown_to_the_page()
    {
        Assert.Contains("export type AnyJson = {\n  value: unknown;\n};\n", Types(Taking<AnyJson>()));
    }

    [Fact]
    public void Docs_are_copied()
    {
        var text = Types(Answering<Documented>(), Answering<Answer>("other"));

        Assert.Contains("/** The `x` of Answer. */\nexport type Documented = {\n", text);
        Assert.Contains("/** An answer. */\nexport type Answer = {\n  /** Its name. */\n  name: string;\n", text);
    }

    [Fact]
    public void Rules_are_values_with_their_types()
    {
        var writer = new TypeScriptWriter([new Sample([]) { WithRules = true }], Docs);

        Assert.Contains(
            """
            /** What both sides know. */
            export declare const sampleRules: {
              /** The most. */
              readonly most: number;
              readonly modes: readonly Mode[];
            };
            """.ReplaceLineEndings("\n"),
            writer.Types());
        Assert.Contains(
            """
            export const sampleRules = Object.freeze({
              most: 12,
              modes: ["highDetail","low"],
            });
            """.ReplaceLineEndings("\n"),
            writer.Rules());
    }

    [Fact]
    public void What_the_page_has_no_words_for_fails_with_the_path()
    {
        Assert.Contains("Loose.payload", Assert.Throws<ContractException>(() => Types(Answering<Loose>())).Message);

        var clash = Assert.Throws<ContractException>(() => Types(Answering<Clash>())).Message;
        Assert.Contains("MoonwellEditor.Contract.Tests.First.Thing", clash);
        Assert.Contains("MoonwellEditor.Contract.Tests.Second.Thing", clash);

        Assert.Contains("Both", Assert.Throws<ContractException>(() => Types(Answering<Both>(), Taking<Both>())).Message);
    }

    [Fact]
    public void A_recursive_type_is_written_once()
    {
        var text = Types(Answering<Recursive>());

        Assert.Equal(2, text.Split("export type Recursive = {").Length);
        Assert.Contains("  child: Recursive | null;\n", text);
    }

    private static string Types(params Command[] commands) => Types(new Sample(commands));

    private static string Types(Subject subject) => new TypeScriptWriter([subject], Docs).Types();

    private static Command Answering<T>(string name = "get")
        where T : class =>
        Command.OfNullable<T>(name, () => null);

    private static Command Taking<T>()
        where T : notnull =>
        Command.Do<T>("set", _ => { });

    /// <summary>A subject of the tests.</summary>
    public sealed class Sample(IReadOnlyList<Command> commands) : Subject("sample")
    {
        public bool WithRules { get; init; }

        public override IReadOnlyList<Command> Commands => commands;

        public override IReadOnlyList<Event> Events { get; } = [new Event<Answer>("changed"), new Event<NoArgs>("ended")];

        public override IReadOnlyList<FileAddress> Files { get; } =
            [FileAddress.Of<Args>("picture", _ => Task.FromResult<PageFile?>(null))];

        public override IReadOnlyList<Type> Errors => [typeof(SampleError)];

        public override IReadOnlyList<Type> Rules => WithRules ? [typeof(SampleRules)] : [];
    }
}
