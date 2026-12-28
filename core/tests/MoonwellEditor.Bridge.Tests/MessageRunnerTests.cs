using System.Collections.Concurrent;
using System.Text.Json;

namespace MoonwellEditor.Bridge.Tests;

public sealed class MessageRunnerTests
{
    private static readonly TimeSpan Soon = TimeSpan.FromSeconds(20);

    [Fact]
    public async Task A_message_runs_its_command_and_the_reply_has_its_id()
    {
        using var runner = new MessageRunner([new Sample()]);

        Assert.Equal("""{"id":7,"ok":true,"result":"hi Ann"}""", await Ask(runner, """{"id":7,"command":"sample.greet","args":{"name":"Ann"}}"""));
        Assert.Equal("""{"id":"abc","ok":true,"result":"hi Ann, twice"}""", await Ask(runner, """{"id":"abc","command":"sample.greet","args":{"name":"Ann","times":2}}"""));
        Assert.Equal("""{"id":8,"ok":true,"result":null}""", await Ask(runner, """{"id":8,"command":"sample.nothing"}"""));
        Assert.Equal("""{"id":9,"ok":true,"result":null}""", await Ask(runner, """{"id":9,"command":"sample.find","args":{"name":"nobody"}}"""));
    }

    [Theory]
    [InlineData("""{"id":1,"command":"sample.nope","args":{}}""", "1", "unknownMessage")]
    [InlineData("""{"id":1,"command":"greet","args":{"name":"Ann"}}""", "1", "unknownMessage")]
    [InlineData("""{"id":1,"args":{}}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":5}""", "1", "badRequest")]
    [InlineData("[1,2]", "null", "badRequest")]
    [InlineData("\"ping\"", "null", "badRequest")]
    [InlineData("not json", "null", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet"}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet","args":null}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet","args":{"name":null}}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet","args":{"Name":"Ann"}}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet","args":{"name":"Ann","times":"2"}}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.count","args":{"names":["Ann",null]}}""", "1", "badRequest")]
    [InlineData("""{"id":1,"command":"sample.greet","args":{"name":"nobody"}}""", "1", "notHome")]
    [InlineData("""{"id":1,"command":"sample.greet","args":{"name":"boom"}}""", "1", "failed")]
    public async Task A_message_that_cannot_run_is_answered_with_why(string message, string id, string code)
    {
        using var runner = new MessageRunner([new Sample()]);

        var reply = JsonDocument.Parse(await Ask(runner, message)).RootElement;

        Assert.Equal(id, reply.GetProperty("id").GetRawText());
        Assert.False(reply.GetProperty("ok").GetBoolean());
        Assert.Equal(code, reply.GetProperty("error").GetProperty("code").GetString());
        Assert.NotEqual("", reply.GetProperty("error").GetProperty("message").GetString());

        // The next one runs.
        Assert.Contains("hi Ann", await Ask(runner, """{"id":2,"command":"sample.greet","args":{"name":"Ann"}}"""));
    }

    [Fact]
    public async Task An_answer_too_deep_to_be_written_is_a_failure_and_no_bad_request()
    {
        using var runner = new MessageRunner([new Sample()]);

        Assert.Contains("\"ok\":true", await Ask(runner, """{"id":1,"command":"sample.nest","args":{"depth":900}}"""));
        Assert.Contains("\"code\":\"failed\"", await Ask(runner, """{"id":2,"command":"sample.nest","args":{"depth":1100}}"""));
    }

    [Fact]
    public async Task What_breaks_is_told_for_a_log_and_what_is_refused_only_when_its_page_never_hears_of_it()
    {
        using var runner = new MessageRunner([new Sample()]);
        var broke = new ConcurrentQueue<string>();
        runner.Broke += (where, exception) => broke.Enqueue($"{where}: {exception.GetType().Name}");

        await Ask(runner, """{"id":1,"command":"sample.greet","args":{"name":"nobody"}}""");
        Assert.Empty(broke);
        await Ask(runner, """{"id":2,"command":"sample.greet","args":{"name":"boom"}}""");
        await Ask(runner, """{"id":3,"command":"sample.greet"}""");
        runner.Receive("""{"command":"sample.type","args":{"name":"boom"}}""", _ => { });
        runner.Receive("""{"command":"sample.type","args":{"name":"nobody"}}""", _ => { });
        await runner.Idle();
        await Assert.ThrowsAsync<InvalidOperationException>(() => runner.File("/sample/portrait", "?name=boom"));
        await Assert.ThrowsAsync<RefusedException>(() => runner.File("/sample/portrait", "?name=away"));
        Assert.Equal(
            [
                "message sample.greet: InvalidOperationException", "message sample.greet: JsonException",
                "message sample.type: InvalidOperationException", "message sample.type: RefusedException",
                "file /sample/portrait: InvalidOperationException",
            ],
            broke);

        // A reply that cannot be sent ends its line, after which nothing in it is done.
        runner.Receive("""{"id":4,"command":"sample.nothing"}""", _ => throw new InvalidOperationException("No way back."));
        for (var wait = 0; broke.Count < 6 && wait < 500; wait++)
        {
            await Task.Delay(10);
        }

        Assert.Equal("a line of messages: AggregateException", broke.Last());
    }

    [Fact]
    public async Task An_event_comes_before_the_reply_to_what_caused_it()
    {
        using var runner = new MessageRunner([new Sample()]);
        var heard = new ConcurrentQueue<string>();
        runner.Told += heard.Enqueue;

        runner.Receive("""{"id":1,"command":"sample.shout","args":{"name":"Ann"}}""", heard.Enqueue);
        await runner.Idle().WaitAsync(Soon);

        Assert.Equal(["""{"event":"sample.shouted","payload":{"name":"Ann","times":1}}""", """{"id":1,"ok":true,"result":null}"""], heard);
    }

    [Fact]
    public async Task A_told_command_has_no_reply()
    {
        var sample = new Sample();
        using var runner = new MessageRunner([sample]);
        var replies = 0;

        runner.Receive("""{"command":"sample.type","args":{"name":"a"}}""", _ => replies++);
        runner.Receive("""{"command":"sample.type","args":{"name":"boom"}}""", _ => replies++);
        runner.Receive("""{"command":"sample.type","args":{"name":"b"}}""", _ => replies++);
        await runner.Idle().WaitAsync(Soon);

        Assert.Equal("ab", sample.Typed);
        Assert.Equal(0, replies);
    }

    [Fact]
    public async Task The_subjects_that_touch_the_map_share_one_line_and_another_never_waits_for_it()
    {
        using var held = new ManualResetEventSlim();
        var ran = new ConcurrentQueue<string>();
        using var runner = new MessageRunner(
        [
            new Holding("first", true, () =>
            {
                held.Wait(Soon);
                ran.Enqueue("first");
            }),
            new Holding("second", true, () => ran.Enqueue("second")),
            new Holding("apart", false, () => ran.Enqueue("apart")),
        ]);

        runner.Receive("""{"id":1,"command":"first.run"}""", _ => { });
        runner.Receive("""{"id":2,"command":"second.run"}""", _ => { });
        await Ask(runner, """{"id":3,"command":"apart.run"}""");
        Assert.Equal(["apart"], ran);
        held.Set();
        await runner.Idle().WaitAsync(Soon);

        Assert.Equal(["apart", "first", "second"], ran);
    }

    [Fact]
    public async Task Work_no_page_asked_for_runs_behind_the_messages_that_touch_the_map()
    {
        using var held = new ManualResetEventSlim();
        var ran = new ConcurrentQueue<string>();
        using var runner = new MessageRunner(
        [
            new Holding("first", true, () =>
            {
                held.Wait(Soon);
                ran.Enqueue("first");
            }),
        ]);

        runner.Receive("""{"id":1,"command":"first.run"}""", _ => { });
        var work = runner.Do(() => ran.Enqueue("work"));
        Assert.Empty(ran);
        held.Set();
        await work.WaitAsync(Soon);
        Assert.Equal(["first", "work"], ran);

        // It fails as the work does, and what comes after it still runs.
        await Assert.ThrowsAsync<IOException>(() => runner.Do(() => throw new IOException()).WaitAsync(Soon));
        await runner.Do(() => ran.Enqueue("next")).WaitAsync(Soon);
        Assert.Equal(["first", "work", "next"], ran);
    }

    [Fact]
    public async Task After_the_end_nothing_is_taken_and_nobody_waits_for_ever()
    {
        using var held = new ManualResetEventSlim();
        var ran = false;
        var runner = new MessageRunner([new Sample(), new Holding("last", true, () =>
        {
            held.Wait(Soon);
            ran = true;
        })]);
        runner.Receive("""{"id":1,"command":"last.run"}""", _ => { });

        runner.Dispose();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => runner.Do(() => { }).WaitAsync(Soon));
        Assert.Contains("\"id\":2,\"ok\":false", await Ask(runner, """{"id":2,"command":"sample.greet","args":{"name":"Ann"}}"""));

        // What had come before the end still runs.
        var idle = runner.Idle();
        Assert.False(idle.IsCompleted || ran);
        held.Set();
        await idle.WaitAsync(Soon);
        Assert.True(ran);
    }

    [Fact]
    public async Task A_file_is_found_by_its_address()
    {
        using var runner = new MessageRunner([new Sample()]);

        var file = await runner.File("/sample/portrait", "?name=Ann%20Lee&size=large");

        Assert.Equal("text/plain", file!.Type);
        Assert.Equal("Ann Lee, Large"u8.ToArray(), file.Bytes);
        Assert.Equal("Ann, Small"u8.ToArray(), (await runner.File("/sample/portrait", "name=Ann"))!.Bytes);
        Assert.Null(await runner.File("/sample/portrait", "?name=nobody"));
        Assert.Null(await runner.File("/sample/portrait", ""));
        Assert.Null(await runner.File("/sample/portrait", "?name=Ann&size=huge"));
        Assert.Equal("Ann, Small, 3"u8.ToArray(), (await runner.File("/sample/portrait", "?name=Ann&age=3"))!.Bytes);
        Assert.Null(await runner.File("/sample/portrait", "?name=Ann&age=old"));
        Assert.Null(await runner.File("/sample/other", "?name=Ann"));
        Assert.Null(await runner.File("/portrait", "?name=Ann"));
    }

    [Fact]
    public void Two_commands_of_one_name_are_refused() =>
        Assert.Throws<ArgumentException>(() => new MessageRunner([new Sample(), new Sample()]));

    private static Task<string> Ask(MessageRunner runner, string message)
    {
        var reply = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        runner.Receive(message, reply.SetResult);
        return reply.Task.WaitAsync(Soon);
    }

    private sealed class Holding(string name, bool touchesMap, Action run) : Subject(name)
    {
        public override bool TouchesMap => touchesMap;

        public override IReadOnlyList<Command> Commands => [Command.Do("run", run)];
    }

    private sealed class Sample() : Subject("sample")
    {
        private readonly Event<Greeting> _shouted = new("shouted");

        public string Typed { get; private set; } = "";

        public override IReadOnlyList<Command> Commands =>
        [
            Command.Of<Greeting, string>("greet", args => args.Name switch
            {
                "nobody" => throw new RefusedException(SampleError.NotHome, "Nobody is home."),
                "boom" => throw new InvalidOperationException("It broke."),
                _ => $"hi {args.Name}{(args.Times == 2 ? ", twice" : "")}",
            }),
            Command.OfNullable<Greeting, string>("find", args => args.Name == "nobody" ? null : args.Name),
            Command.Of<Names, int>("count", args => args.All.Count),
            Command.Of<Deep, Nest>("nest", args => Enumerable.Range(1, args.Depth).Aggregate(new Nest(), (inner, _) => new Nest { Inner = inner })),
            Command.Do("nothing", () => { }),
            Command.Do<Greeting>("shout", args => _shouted.Send(args)),
            Command.Tell<Greeting>("type", args =>
                Typed += args.Name switch
                {
                    "boom" => throw new InvalidOperationException("It broke."),
                    "nobody" => throw new RefusedException(SampleError.NotHome, "Nobody is home."),
                    _ => args.Name,
                }),
        ];

        public override IReadOnlyList<Event> Events => [_shouted];

        public override IReadOnlyList<FileAddress> Files =>
        [
            FileAddress.Of<Portrait>("portrait", args => Task.FromResult(args.Name switch
            {
                "nobody" => null,
                "boom" => throw new InvalidOperationException("It broke."),
                "away" => throw new RefusedException(SampleError.NotHome, "Nobody is home."),
                _ => new PageFile("text/plain", System.Text.Encoding.UTF8.GetBytes($"{args.Name}, {args.Size}{(args.Age is { } age ? $", {age}" : "")}")),
            })),
        ];
    }

    private sealed record Greeting(string Name, int Times = 1);

    private sealed record Names([property: System.Text.Json.Serialization.JsonPropertyName("names")] IReadOnlyList<string> All);

    private sealed record Deep(int Depth);

    private sealed record Nest
    {
        public Nest? Inner { get; init; }
    }

    private sealed record Portrait(string Name, Size Size = Size.Small, int? Age = null);

    private enum Size
    {
        Small,
        Large,
    }

    private enum SampleError
    {
        NotHome,
    }
}
