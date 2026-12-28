using System.Text.Json;

namespace MoonwellEditor.Bridge;

/// <summary>
/// Runs the page's messages. A request is <c>{"id","command","args"}</c>, its command named by its subject
/// (<c>objects.tree</c>); the reply is <c>{"id","ok":true,"result"}</c> or
/// <c>{"id","ok":false,"error":{"code","message"}}</c>. What the core tells the page on its own is
/// <c>{"event","payload"}</c>. It knows nothing of how the texts travel.
/// <para>
/// It keeps the order itself: the messages that touch the map run one at a time as they arrive, and each other subject's in
/// a line of its own (see <see cref="Subject.TouchesMap"/>). Only a command that is made to run beside them is in none (see
/// <see cref="Command.Beside{TAnswer}"/>).
/// </para>
/// </summary>
public sealed class MessageRunner : IDisposable
{
    private readonly Dictionary<string, (Command Command, OrderedLine Line)> _commands = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FileAddress> _files = new(StringComparer.Ordinal);
    private readonly List<OrderedLine> _lines = [];
    private readonly OrderedLine _map;

    /// <summary>Makes a runner for the subjects' messages.</summary>
    /// <exception cref="ArgumentException">Two commands have the same name.</exception>
    public MessageRunner(IReadOnlyList<Subject> subjects)
    {
        _map = NewLine();
        foreach (var subject in subjects)
        {
            var line = subject.TouchesMap ? _map : NewLine();
            foreach (var command in subject.Commands)
            {
                _commands.Add($"{subject.Name}.{command.Name}", (command, line));
            }

            foreach (var file in subject.Files)
            {
                _files.Add($"/{subject.Name}/{file.Name}", file);
            }

            foreach (var each in subject.Events)
            {
                var name = $"{subject.Name}.{each.Name}";
                each.Sent = payload => Told?.Invoke(Write(new { @event = name, payload }));
            }
        }
    }

    /// <summary>
    /// Raised with each text the core tells the page on its own, on the thread it happened on. The texts of one line come
    /// in order, an event before the reply to the command that caused it.
    /// </summary>
    public event Action<string>? Told;

    /// <summary>
    /// Raised with what threw that should not have, for a log: the message or the file's address, and what was thrown. A refused command is
    /// none, unless it was only told: its page never hears of it. It can come on any thread.
    /// </summary>
    public event Action<string, Exception>? Broke;

    /// <summary>
    /// Takes a message and returns at once. Every failure becomes an error reply.
    /// </summary>
    /// <param name="message">The request, as the page sent it.</param>
    /// <param name="reply">Takes the reply, on another thread. A told command has none.</param>
    public void Receive(string message, Action<string> reply)
    {
        JsonElement request;
        try
        {
            using var document = JsonDocument.Parse(message);
            request = document.RootElement.Clone();
        }
        catch (JsonException exception)
        {
            reply(Failed(null, MessageError.BadRequest, exception.Message));
            return;
        }

        var id = Get(request, "id");
        if (Get(request, "command") is not { ValueKind: JsonValueKind.String } name)
        {
            reply(Failed(id, MessageError.BadRequest, "A message is an object with its command's name."));
            return;
        }

        if (!_commands.TryGetValue(name.GetString()!, out var found))
        {
            reply(Failed(id, MessageError.UnknownMessage, $"The core has no message {name}."));
            return;
        }

        void Answer()
        {
            var answer = Run(name.GetString()!, found.Command, id, Get(request, "args") ?? default);
            if (!found.Command.Told)
            {
                reply(answer);
            }
        }

        if (found.Command.RunsBeside)
        {
            _ = Task.Run(Answer);
            return;
        }

        var taken = found.Line.Add(Answer);
        if (!taken && !found.Command.Told)
        {
            reply(Failed(id, MessageError.Failed, "The core takes no more messages."));
        }
    }

    /// <summary>The file at an address of the page's (<c>/assets/icon?path=...</c>); null when there is none.</summary>
    /// <param name="path">The address's path.</param>
    /// <param name="query">What follows it, with or without its <c>?</c>.</param>
    public async Task<PageFile?> File(string path, string query)
    {
        try
        {
            return _files.TryGetValue(path, out var file) ? await file.Find(query) : null;
        }
        catch (Exception exception) when (exception is not RefusedException)
        {
            Broke?.Invoke($"file {path}", exception);
            throw;
        }
    }

    /// <summary>
    /// Does something to the map that no page asked for, behind all messages received so far that touch it. It fails as
    /// <paramref name="work"/> does, or with an <see cref="ObjectDisposedException"/> once no more is taken.
    /// </summary>
    public Task Do(Action work)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var taken = _map.Add(() =>
        {
            try
            {
                work();
                done.SetResult();
            }
            catch (Exception exception)
            {
                done.SetException(exception);
            }
        });
        return taken ? done.Task : Task.FromException(new ObjectDisposedException(nameof(MessageRunner)));
    }

    /// <summary>Ends once everything received so far has run, but for what runs beside the lines.</summary>
    public Task Idle() => Task.WhenAll(_lines.Select(line =>
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        return line.Add(done.SetResult) ? done.Task : line.Ended;
    }));

    /// <summary>Takes no more messages.</summary>
    public void Dispose()
    {
        foreach (var line in _lines)
        {
            line.Dispose();
        }
    }

    private OrderedLine NewLine()
    {
        var line = new OrderedLine();
        _lines.Add(line);

        // It should never: nothing that comes after is done.
        line.Ended.ContinueWith(
            ended => Broke?.Invoke("a line of messages", ended.Exception!),
            CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        return line;
    }

    private string Run(string name, Command command, JsonElement? id, JsonElement args)
    {
        var ran = false;
        try
        {
            var result = command.Run(args);
            ran = true;
            return Write(new { id, ok = true, result });
        }
        catch (RefusedException exception)
        {
            if (command.Told)
            {
                Broke?.Invoke($"message {name}", exception);
            }

            return Failed(id, exception.Code, exception.Message);
        }
        catch (JsonException exception) when (!ran)
        {
            // Not for an answer that cannot be written: that is no mistake of the message.
            Broke?.Invoke($"message {name}", exception);
            return Failed(id, MessageError.BadRequest, exception.Message);
        }
        catch (Exception exception)
        {
            Broke?.Invoke($"message {name}", exception);
            return Failed(id, MessageError.Failed, exception.Message);
        }
    }

    // A property of a message; null when it has none, or is no object.
    private static JsonElement? Get(JsonElement message, string name) =>
        message.ValueKind == JsonValueKind.Object && message.TryGetProperty(name, out var value) ? value : null;

    private static string Failed(JsonElement? id, Enum code, string message) =>
        Write(new { id, ok = false, error = new { code = CamelCaseEnums.NameOf(code), message } });

    private static string Write(object text) => JsonSerializer.Serialize(text, BridgeJson.Answers);
}
