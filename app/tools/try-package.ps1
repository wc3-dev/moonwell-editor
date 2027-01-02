#Requires -Version 7
<#
Tries the zip of a release on this computer before it is published: unpacks it, opens a copy of a map in the program, waits until the map is
drawn, gives it another name, saves and closes it, and looks in the program again whether the map has the name. It needs the game, and runs on a
desktop of its own, where nothing of it is seen. The pictures it takes stay, to look at. check-package.ps1 looks at the rest, without the game.
#>
param([Parameter(Mandatory)] [string] $Zip, [Parameter(Mandatory)] [string] $Map, [int] $Port = 9337)

$ErrorActionPreference = 'Stop'
$try = (New-Item (Join-Path ([IO.Path]::GetTempPath()) "MoonwellEditor.Try.$([guid]::NewGuid().ToString('N'))") -ItemType Directory).FullName
$pictures = (New-Item (Join-Path ([IO.Path]::GetTempPath()) 'MoonwellEditor.Pictures') -ItemType Directory -Force).FullName
$copy = Join-Path $try "Tried$([IO.Path]::GetExtension($Map))"
[IO.Compression.ZipFile]::ExtractToDirectory((Resolve-Path $Zip), $try)
Copy-Item -LiteralPath $Map $copy

Add-Type @'
using System; using System.ComponentModel; using System.Runtime.InteropServices;
public static class HiddenDesktop {
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
  struct Startup { public int Size; public string Reserved, Desktop, Title; public int X, Y, Width, Height, Columns, Rows, Fill, Flags; public short Show, Reserved2; public IntPtr Reserved3, In, Out, Error; }
  [StructLayout(LayoutKind.Sequential)] struct Started { public IntPtr Process, Thread; public int Id, ThreadId; }
  [DllImport("user32", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateDesktop(string name, IntPtr a, IntPtr b, int flags, uint access, IntPtr security);
  [DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool CreateProcess(string program, string line, IntPtr a, IntPtr b, bool inherit, int flags, IntPtr environment, string folder, ref Startup startup, out Started started);
  public static int Start(string program, string file, string desktop) {
    if (CreateDesktop(desktop, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero) == IntPtr.Zero) throw new Win32Exception();
    var startup = new Startup { Desktop = desktop, Size = Marshal.SizeOf<Startup>() };
    if (!CreateProcess(program, $"\"{program}\" \"{file}\"", IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, null, ref startup, out var started)) throw new Win32Exception();
    return started.Id;
  }
}
'@

# Settings and a browser of its own, so that nothing of this computer's editor is used or changed.
$own = @{
    MOONWELL_EDITOR_HOME                  = Join-Path $try 'home'
    WEBVIEW2_USER_DATA_FOLDER             = Join-Path $try 'browser'
    WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS = "--remote-debugging-port=$Port --disable-features=CalculateNativeWinOcclusion"
}
$before = @{}
foreach ($name in $own.Keys) { $before[$name] = [Environment]::GetEnvironmentVariable($name); [Environment]::SetEnvironmentVariable($name, $own[$name]) }
New-Item $own.MOONWELL_EDITOR_HOME -ItemType Directory | Out-Null
'{ "editor.alphaNotice": false, "editor.checkForUpdates": false }' | Set-Content (Join-Path $own.MOONWELL_EDITOR_HOME 'settings.json')
try {
    foreach ($what in 'change', 'look') {
        $running = Get-Process -Id ([HiddenDesktop]::Start((Join-Path $try 'MoonwellEditor/MoonwellEditor.exe'), $copy, 'moonwell-try'))
        try {
            node (Join-Path $PSScriptRoot 'try-package.mjs') $Port $pictures $what
            if ($LASTEXITCODE) { throw "It failed at '$what'. The pictures are in $pictures." }
            if (-not $running.WaitForExit(15000)) { throw "It did not close after '$what'." }
        }
        finally { if (-not $running.HasExited) { $running.Kill($true); $running.WaitForExit() } }
    }
    $log = Join-Path $own.MOONWELL_EDITOR_HOME 'log/errors.log'
    if (Test-Path $log) { throw "It wrote down errors:`n$(Get-Content $log -Raw)" }
}
finally {
    foreach ($name in $own.Keys) { [Environment]::SetEnvironmentVariable($name, $before[$name]) }

    # The browser lets go of its files a moment after the program.
    for ($again = 0; $again -lt 20 -and (Test-Path $try); $again++) {
        Remove-Item $try -Recurse -Force -ErrorAction Ignore
        Start-Sleep -Milliseconds 250
    }
}
"$(Split-Path $Zip -Leaf) works. The pictures are in $pictures."
