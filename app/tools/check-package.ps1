#Requires -Version 7
<#
Looks at the zip that pack.ps1 made as somebody has it who downloads it: unpacks it, looks whether all is in it and has one version, starts the
program, waits until its page is there and the core has answered it, and closes it with the page's own button. It needs no game.
#>
param([Parameter(Mandatory)] [string] $Zip, [int] $Seconds = 90)

$ErrorActionPreference = 'Stop'
$Zip = Resolve-Path $Zip
$wrong = [Collections.Generic.List[string]]::new()
if ((Get-Content "$Zip.sha256" -Raw).Split(' ')[0] -ne (Get-FileHash $Zip -Algorithm SHA256).Hash) { $wrong.Add('The .sha256 file is of another zip.') }

$try = (New-Item (Join-Path ([IO.Path]::GetTempPath()) "MoonwellEditor.Package.$([guid]::NewGuid().ToString('N'))") -ItemType Directory).FullName
[IO.Compression.ZipFile]::ExtractToDirectory($Zip, $try)
$program = Join-Path $try 'MoonwellEditor'

# The page as it was built, the licences, and nothing of an older page.
$dist = (Resolve-Path (Join-Path $PSScriptRoot '../../web/dist')).Path
$page = @(Get-ChildItem $dist -Recurse -File | ForEach-Object { 'wwwroot/' + [IO.Path]::GetRelativePath($dist, $_.FullName).Replace('\', '/') })
$there = @(Get-ChildItem $program -Recurse -File | ForEach-Object { [IO.Path]::GetRelativePath($program, $_.FullName).Replace('\', '/') })
$needed = @('MoonwellEditor.exe', 'LICENSE.txt', 'THIRD-PARTY-NOTICES.txt', 'wwwroot/index.html', 'wwwroot/THIRD-PARTY-NOTICES.txt') + $page
$needed | Sort-Object -Unique | Where-Object { $_ -notin $there } | ForEach-Object { $wrong.Add("$_ is not in it.") }
$there | Where-Object { $_ -like '*.pdb' -or ($_ -like 'wwwroot/*' -and $_ -notin $page) } | ForEach-Object { $wrong.Add("$_ should not be in it.") }

$versions = @(Get-ChildItem $program -Filter 'MoonwellEditor*.dll' | Group-Object { $_.VersionInfo.FileVersion -replace '\.0$' })
if ($versions.Count -ne 1) { $wrong.Add("Its parts have several versions: $(($versions | ForEach-Object { "$($_.Name) ($($_.Group[0].Name))" }) -join ', ').") }
if ((Split-Path $Zip -Leaf) -notlike "*-$($versions[0].Name)-win-x64.zip") { $wrong.Add("It is called $(Split-Path $Zip -Leaf), and its parts are $($versions.Name).") }

# Port 0 has the browser choose a free one and write it down. The page draws the window's buttons once the core has answered.
$script = Join-Path $try 'ask.mjs'
Set-Content $script @'
const [, , port, expression] = process.argv;
const pages = await (await fetch(`http://127.0.0.1:${port}/json/list`)).json();
const page = pages.find(({ type, url }) => type === "page" && url.startsWith("https://app.moonwelleditor.localhost/"));
if (!page) process.exit(1);
const socket = new WebSocket(page.webSocketDebuggerUrl);
await new Promise((resolve, reject) => Object.assign(socket, { onopen: resolve, onerror: reject }));
const answer = new Promise((resolve) => { socket.onmessage = ({ data }) => resolve(JSON.parse(data)); });
socket.send(JSON.stringify({ id: 1, method: "Runtime.evaluate", params: { expression } }));
const { value } = (await answer).result.result;
if (value) console.log(value);
process.exit(value ? 0 : 1);
'@
$data = Join-Path $try 'browser'
$start = [Diagnostics.ProcessStartInfo]::new((Join-Path $program 'MoonwellEditor.exe'))
$start.Environment['MOONWELL_EDITOR_HOME'] = Join-Path $try 'home'
$start.Environment['WEBVIEW2_USER_DATA_FOLDER'] = $data
$start.Environment['WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS'] = '--remote-debugging-port=0'
$running = [Diagnostics.Process]::Start($start)
$port = $shown = $null
$until = [DateTime]::UtcNow.AddSeconds($Seconds)
while (-not $shown -and -not $running.HasExited -and [DateTime]::UtcNow -lt $until) {
    Start-Sleep -Milliseconds 500
    $port = Get-ChildItem $data -Recurse -Filter DevToolsActivePort -ErrorAction Ignore | Select-Object -First 1 | Get-Content -TotalCount 1
    if ($port) { $shown = node $script $port "document.querySelector('[data-window-buttons]') && document.body.innerText.replace(/\s+/g, ' ').slice(0, 200)" 2>$null }
}
if ($running.HasExited) { $wrong.Add("It ended by itself, with exit code $($running.ExitCode).") }
elseif (-not $shown) { $wrong.Add("It showed no page within $Seconds seconds.") }
else {
    "It shows: $shown"
    $null = node $script $port "document.querySelector('[data-window-buttons] button:last-child').click()" 2>$null
    if (-not $running.WaitForExit(30000)) { $wrong.Add('It did not close within 30 seconds.') }
    elseif ($running.ExitCode -ne 0) { $wrong.Add("It closed with exit code $($running.ExitCode).") }
}
if (-not $running.HasExited) { $running.Kill($true); $running.WaitForExit() }

# The log is with the settings, so no other editor writes into it.
$log = Join-Path $try 'home/log/errors.log'
if (Test-Path $log) { $wrong.Add("It wrote down errors:`n$(Get-Content $log -Raw)") }

# The browser lets go of its files a moment after the program.
for ($again = 0; $again -lt 20 -and (Test-Path $try); $again++) {
    Remove-Item $try -Recurse -Force -ErrorAction Ignore
    Start-Sleep -Milliseconds 250
}
if ($wrong.Count) { throw ($wrong -join "`n") }
"$(Split-Path $Zip -Leaf) is whole: $($there.Count) files."
