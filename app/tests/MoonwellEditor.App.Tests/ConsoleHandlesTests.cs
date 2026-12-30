using System.ComponentModel;
using System.Diagnostics;

namespace MoonwellEditor.App.Tests;

/// <summary>What a console that did not start leaves open. It counts the handles of the whole process, so it runs alone.</summary>
[Collection("Alone")]
public sealed class ConsoleHandlesTests
{
    [Fact]
    public void One_that_does_not_start_leaves_nothing_open()
    {
        static void Fail() => Assert.Throws<Win32Exception>(() => ConsoleProcess.Start("\"no such program.exe\"", Path.GetTempPath(), 80, 25));
        Fail();
        using var self = Process.GetCurrentProcess();
        var before = self.HandleCount;

        for (var time = 0; time < 100; time++)
        {
            Fail();
        }

        self.Refresh();
        Assert.True(self.HandleCount - before < 60, $"{self.HandleCount - before} handles are left.");
    }

    [CollectionDefinition("Alone", DisableParallelization = true)]
    public sealed class Alone;
}
