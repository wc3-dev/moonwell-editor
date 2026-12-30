using MoonwellEditor.Files;

namespace MoonwellEditor.Terminal;

/// <summary>A shell on this computer.</summary>
/// <param name="Id">What the settings remember it by (<c>pwsh</c>).</param>
/// <param name="Name">Its name to show.</param>
/// <param name="CommandLine">Its program and what that starts with.</param>
internal sealed record Shell(string Id, string Name, string CommandLine);

/// <summary>
/// The shells on this computer (mdlsvensson, 2026-11-01), the one a new terminal runs by default first: PowerShell 7 if it is
/// installed, else Windows PowerShell, then Command Prompt and Git Bash. Windows' own <c>bash.exe</c> is WSL's, so Git Bash is
/// looked for where Git puts it.
/// </summary>
internal static class Shells
{
    /// <summary>The shells found, the default first.</summary>
    public static IReadOnlyList<Shell> Found() => Found(File.Exists, Environment.GetEnvironmentVariable);

    /// <summary>The same for any computer.</summary>
    /// <param name="exists">Whether a file is there.</param>
    /// <param name="variable">The value of an environment variable.</param>
    internal static IReadOnlyList<Shell> Found(Func<string, bool> exists, Func<string, string?> variable)
    {
        var path = (variable("PATH") ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        string? OnPath(string file) => path.Select(folder => Path.Combine(folder, file)).FirstOrDefault(exists);
        string? Under(string root, string file) => variable(root) is { Length: > 0 } folder ? Path.Combine(folder, file) : null;
        string? First(params string?[] files) => files.FirstOrDefault(file => file != null && exists(file));

        var git = Path.GetDirectoryName(Path.GetDirectoryName(OnPath("git.exe")));
        var pwsh = First(Under("ProgramFiles", @"PowerShell\7\pwsh.exe")) ?? OnPath("pwsh.exe");
        var powershell = First(Under("SystemRoot", @"System32\WindowsPowerShell\v1.0\powershell.exe"));
        var bash = First(
            Under("ProgramFiles", @"Git\bin\bash.exe"),
            Under("ProgramFiles(x86)", @"Git\bin\bash.exe"),
            Under("LOCALAPPDATA", @"Programs\Git\bin\bash.exe"),
            git == null ? null : Path.Combine(git, @"bin\bash.exe"));

        Shell? Of(string id, string name, string? program, string arguments) =>
            program == null ? null : new Shell(id, name, $"\"{program}\"{arguments}");
        Shell?[] shells =
        [
            Of("pwsh", Texts.Get("terminal.pwsh"), pwsh, " -NoLogo"),
            Of("powershell", Texts.Get("terminal.powershell"), powershell, " -NoLogo"),
            Of("cmd", Texts.Get("terminal.cmd"), First(variable("ComSpec")), ""),
            Of("bash", Texts.Get("terminal.bash"), bash, " --login -i"),
        ];
        return [.. shells.OfType<Shell>()];
    }
}
