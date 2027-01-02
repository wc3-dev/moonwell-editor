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

# The window is read as a screen reader has it. The browser's debugging port would show more, but a program that an administrator starts, as all
# are on GitHub's computer, gets none: WebView2 takes no flags from the environment there.
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
function Get-PageParts([Diagnostics.Process] $Process) {
    $element = [Windows.Automation.AutomationElement]
    $ofProcess = [Windows.Automation.PropertyCondition]::new($element::ProcessIdProperty, $Process.Id)
    $ofPage = [Windows.Automation.PropertyCondition]::new($element::FrameworkIdProperty, 'Chrome')
    try {
        foreach ($window in $element::RootElement.FindAll('Children', $ofProcess)) {
            $window.FindAll('Descendants', $ofPage) | Where-Object { $_.Current.Name }
        }
    }
    # Parts come and go while the page is drawn.
    catch [Windows.Automation.ElementNotAvailableException], [Runtime.InteropServices.COMException] { }
}
# The page draws the window's buttons once the core has answered. A dialog may have a button of the same name, lower down.
function Find-Close($Parts) {
    $Parts | Where-Object { $_.Current.Name -eq 'Close' -and $_.Current.ControlType -eq [Windows.Automation.ControlType]::Button } |
        Sort-Object { $_.Current.BoundingRectangle.Top } | Select-Object -First 1
}

$start = [Diagnostics.ProcessStartInfo]::new((Join-Path $program 'MoonwellEditor.exe'))
$start.Environment['MOONWELL_EDITOR_HOME'] = Join-Path $try 'home'
$start.Environment['WEBVIEW2_USER_DATA_FOLDER'] = Join-Path $try 'browser'
$running = [Diagnostics.Process]::Start($start)
$parts = $close = $null
$until = [DateTime]::UtcNow.AddSeconds($Seconds)
while (-not $close -and -not $running.HasExited -and [DateTime]::UtcNow -lt $until) {
    Start-Sleep -Milliseconds 500
    $parts = @(Get-PageParts $running)
    if ($parts | Where-Object { $_.Current.Name -eq 'Minimize' }) { $close = Find-Close $parts }
}
if ($running.HasExited) { $wrong.Add("It ended by itself, with exit code $($running.ExitCode).") }
elseif (-not $close) {
    $wrong.Add("It showed no page within $Seconds seconds. There were $($parts.Count) parts of one: $(($parts | Select-Object -First 20 | ForEach-Object { $_.Current.Name }) -join ', ')")
}
else {
    "It shows: $(($parts | Select-Object -First 30 | ForEach-Object { $_.Current.Name }) -join ', ')"
    $close.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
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
