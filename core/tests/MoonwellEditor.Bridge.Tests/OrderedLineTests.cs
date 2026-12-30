namespace MoonwellEditor.Bridge.Tests;

public sealed class OrderedLineTests
{
    [Fact]
    public async Task What_is_added_runs_in_the_order_it_came()
    {
        using var line = new OrderedLine();
        var ran = new List<int>();
        var done = new TaskCompletionSource();

        foreach (var each in Enumerable.Range(0, 2000))
        {
            line.Add(() => ran.Add(each));
        }

        line.Add(done.SetResult);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(Enumerable.Range(0, 2000), ran);
    }

    [Fact]
    public async Task One_runs_at_a_time()
    {
        using var line = new OrderedLine();
        var running = 0;
        var most = 0;
        var done = new TaskCompletionSource();

        for (var each = 0; each < 20; each++)
        {
            line.Add(() =>
            {
                most = Math.Max(most, Interlocked.Increment(ref running));
                Thread.Sleep(1);
                Interlocked.Decrement(ref running);
            });
        }

        line.Add(done.SetResult);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(20));

        Assert.Equal(1, most);
    }

    [Fact]
    public async Task What_is_in_a_disposed_line_still_runs_and_no_more_is_taken()
    {
        var line = new OrderedLine();
        var ran = 0;
        var done = new TaskCompletionSource();
        line.Add(() => Thread.Sleep(20));
        line.Add(() =>
        {
            ran++;
            done.SetResult();
        });

        line.Dispose();
        line.Add(() => ran++);
        await done.Task.WaitAsync(TimeSpan.FromSeconds(20));
        await Task.Delay(20);

        Assert.Equal(1, ran);
    }
}
