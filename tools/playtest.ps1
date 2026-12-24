<#
Build the game, run the unit tests, then play every scenario. See docs/playtest.md.

  tools/playtest.ps1                         everything short, headless (fast, nothing on screen)
  tools/playtest.ps1 -Balance wards          whole runs by the few bots that can answer for that kind of change
  tools/playtest.ps1 -Scenario BotAllThree   a whole run played by one bot; these run only when asked for
  tools/playtest.ps1 -Scenario WaveArrives   one or more scenarios, comma separated
  tools/playtest.ps1 -Shots                  also render on a hidden desktop and save screenshots
  tools/playtest.ps1 -Watch -Scenario X      play X in a visible window at normal speed
  tools/playtest.ps1 -Scenario X -Seed 1-8   play X on eight different maps
  tools/playtest.ps1 -Record -Scenario X     film X, unseen, to recordings\X.mp4 (slower than real time)
  tools/playtest.ps1 -List                   list the scenarios

Exit code 0 only if everything passed. Logs and screenshots: .godot/playtest/<scenario>/
#>
param(
    [string[]]$Scenario = @(),
    [ValidateSet('', 'exploring', 'crystals', 'wards', 'economy', 'difficulty', 'round')]
    [string]$Balance = '',
    [switch]$Shots,
    [switch]$Watch,
    [switch]$Record,
    [switch]$List,
    [switch]$SkipUnit,
    [int]$Parallel = 4,
    [string[]]$Seed = @('1'),  # overworld terrain, one map each: 3 or 1,5 or 1-8
    [int]$TimeoutSeconds = 90
)

$ErrorActionPreference = 'Stop'

# A balance check never grows past this many games: more bots means fewer maps each.
$mostGames = 12

# One question each: the bot that should win, and the ones that show whether this change broke the point of it.
$bots = @{
    exploring  = 'BotAllThree', 'BotStaysHome'
    crystals   = 'BotAllThree', 'BotOneNote'
    wards      = 'BotAllThree', 'BotCloseWards', 'BotNoWards'
    economy    = 'BotAllThree', 'BotStaysHome', 'BotOneNote'
    difficulty = 'BotAllThree', 'BotNewcomerEasy', 'BotNewcomerMedium', 'BotNewcomerHard'
    round      = 'BotAllThree', 'BotStaysHome', 'BotOneNote', 'BotNoWards'
}
if ($Balance) {
    $Scenario = $bots[$Balance]
    $SkipUnit = $true
    if (-not $PSBoundParameters.ContainsKey('Seed')) { $Seed = "1-$([Math]::Min(4, [Math]::Floor($mostGames / $Scenario.Count)))" }
    if (-not $PSBoundParameters.ContainsKey('Parallel')) { $Parallel = 8 }
}

# The PC stays usable whatever is asked for: half the cores at most, and everything else goes first.
# Whatever is started from here inherits both. The last cores, so the first ones stay free.
if (-not $Watch) {
    $cores = [Environment]::ProcessorCount
    $mine = [Math]::Max(1, [Math]::Floor($cores / 2))
    $self = [Diagnostics.Process]::GetCurrentProcess()
    $self.PriorityClass = 'BelowNormal'
    if ($cores -le 62) { $self.ProcessorAffinity = [IntPtr]((([long]1 -shl $mine) - 1) -shl ($cores - $mine)) }
    $Parallel = [Math]::Min($Parallel, [Math]::Max(1, [Math]::Floor($mine * 2 / 3)))
}
$seeds = @($Seed | ForEach-Object { $_ -split ',' } | ForEach-Object {
    if ($_ -match '^(\d+)-(\d+)$') { [int]$Matches[1]..[int]$Matches[2] } else { [int]$_ }
})
if ($Balance -and $Scenario.Count * $seeds.Count -gt $mostGames) {
    Write-Output "-Balance $Balance on $($seeds.Count) maps is $($Scenario.Count * $seeds.Count) games; the most is $mostGames."
    exit 1
}
$root = Split-Path $PSScriptRoot -Parent
$out  = Join-Path $root '.godot\playtest'
New-Item -ItemType Directory -Force $out | Out-Null

# Godot: $env:GODOT, else the newest console build under C:\Godot.
$godot = $env:GODOT
if (-not $godot) {
    $godot = Get-ChildItem 'C:\Godot' -Recurse -Depth 1 -Filter '*mono*console.exe' -File |
        Sort-Object Name | Select-Object -Last 1 -ExpandProperty FullName
}
if (-not $godot) { throw 'Godot .NET not found. Set the GODOT environment variable to its console exe.' }

Add-Type -Path (Join-Path $PSScriptRoot 'HiddenProcess.cs')

# Godot runs on a desktop nobody sees, so it never pops up or takes focus. -Watch is the exception.
function Start-Godot([string]$arguments, [string]$log) {
    if ($Watch) { Start-Logged $godot $arguments $log }
    else { New-Object HiddenProcess $godot, $arguments, $root, "$log.log", "$log.err.log" }
}

function Start-Logged([string]$exe, [string]$arguments, [string]$log) {
    $p = Start-Process $exe $arguments -WorkingDirectory $root -NoNewWindow -PassThru `
        -RedirectStandardOutput "$log.log" -RedirectStandardError "$log.err.log"
    $null = $p.Handle   # without this, ExitCode is empty in Windows PowerShell
    $p
}

# -- Build and unit tests, side by side (separate projects, separate obj folders) --
$build = Start-Logged 'dotnet' 'build tower-defense-game.csproj --nologo -v q' "$out\build"
$unit = $null
if (-not $SkipUnit -and -not $List) {
    $unit = Start-Logged 'dotnet' 'test tests/CrystalCore.Tests --nologo -v q' "$out\unit"
}
$build.WaitForExit()
if ($build.ExitCode -ne 0) {
    if ($unit) { $unit.WaitForExit() }
    Write-Output 'BUILD FAILED'
    Select-String -Path "$out\build.log" -Pattern 'error' | ForEach-Object { $_.Line } | Sort-Object -Unique
    exit 1
}
Write-Output 'build   ok'
$failed = 0
if ($unit) {
    $unit.WaitForExit()
    if ($unit.ExitCode -eq 0) { Write-Output 'unit    ok' }
    else { $failed++; Write-Output 'unit    FAILED'; Get-Content "$out\unit.log" | Select-Object -Last 40 }
}

# -- Which scenarios --
$scene = 'res://scenes/playtest.tscn'
$p = Start-Godot "--headless --path . $scene -- --list" "$out\list"
$p.WaitForExit()
$all = @(Select-String -Path "$out\list.log" -Pattern '^\[playtest\] scenario (\S+)' | ForEach-Object { $_.Matches[0].Groups[1].Value })
$long = @(Select-String -Path "$out\list.log" -Pattern '^\[playtest\] scenario (\S+) long' | ForEach-Object { $_.Matches[0].Groups[1].Value })
if ($all.Count -eq 0) { Write-Output 'No scenarios found.'; Get-Content "$out\list.log", "$out\list.err.log"; exit 1 }
if ($List) { $all; exit 0 }

$names = @($Scenario | ForEach-Object { $_ -split ',' } | ForEach-Object { $_.Trim() } | Where-Object { $_ })
if ($names.Count -eq 0) { $names = @($all | Where-Object { $long -notcontains $_ }) }
if (@($names | Where-Object { $long -contains $_ }).Count -and -not $PSBoundParameters.ContainsKey('TimeoutSeconds')) { $TimeoutSeconds = 240 }
$unknown = @($names | Where-Object { $all -notcontains $_ })
if ($unknown.Count) { Write-Output "Unknown scenario: $($unknown -join ', '). Known: $($all -join ', ')"; exit 1 }

# -- Play them --
# --fixed-fps gives the game a steady 1/60s step and lets it run as fast as the machine can.
if ($Watch)     { $mode = '--windowed --resolution 1600x900'; $Parallel = 1; $TimeoutSeconds = 600 }
elseif ($Record) {
    $mode = '--windowed --resolution 1280x720 --fixed-fps 30 --disable-vsync --audio-driver Dummy'
    $Parallel = 2
    if (-not $PSBoundParameters.ContainsKey('TimeoutSeconds')) { $TimeoutSeconds = 1500 }
}
elseif ($Shots) { $mode = '--windowed --resolution 640x360 --fixed-fps 60 --disable-vsync --audio-driver Dummy' }
else            { $mode = '--headless --fixed-fps 60' }

function Show-Result($run) {
    $log = Get-Content "$($run.Dir)\run.log" -Encoding UTF8
    $err = @(Get-Content "$($run.Dir)\run.err.log" -Encoding UTF8)
    $result = $log | Where-Object { $_ -match '^\[playtest\] RESULT (PASS|FAIL)' } | Select-Object -Last 1
    # An engine error or a C# exception fails the run even when every check passed.
    $errors = @(($log + $err) | Where-Object { $_ -match '^\s*(SCRIPT |USER )?ERROR:|Unhandled exception' } | Select-Object -Unique)
    # Leaks at exit follow from an earlier error, so they are only worth showing on their own.
    $causes = @($errors | Where-Object { $_ -notmatch 'leaked at exit|still in use at exit' })
    if ($causes.Count) { $errors = $causes }
    $ok = $result -match 'RESULT PASS' -and $errors.Count -eq 0 -and -not $run.TimedOut
    $time = '{0:0.0}s' -f $run.Clock.Elapsed.TotalSeconds

    Write-Output ("{0,-7} {1}  ({2})" -f $(if ($ok) { 'PASS' } else { 'FAIL' }), $run.Name, $time)
    if ($run.TimedOut) { Write-Output "        stopped after $TimeoutSeconds s" }
    elseif (-not $result) { Write-Output "        ended without a result (exit code $($run.Process.ExitCode))" }
    $log | Where-Object { $_ -match '^\[playtest\].* (FAIL|note|shot) ' } | ForEach-Object { "        $($_ -replace '^\[playtest\]\s*', '')" }
    $errors | Select-Object -First 8 | ForEach-Object { "        $_" }
    if (-not $ok) { $script:failed++; Write-Output "        log: $($run.Dir)\run.log" }
}

function Save-Film($run) {
    $folder = Join-Path $root 'recordings'
    New-Item -ItemType Directory -Force $folder | Out-Null
    $mp4 = Join-Path $folder "$($run.Name).mp4"
    & (Join-Path $PSScriptRoot 'to-mp4.ps1') $run.Film $mp4
    if (Test-Path $mp4) { Remove-Item $run.Film; Write-Output "        film: $mp4" }
}

$plays = @(foreach ($name in $names) { foreach ($s in $seeds) {
    [pscustomobject]@{ Scenario = $name; Seed = $s; Label = $(if ($seeds.Count -gt 1 -or $PSBoundParameters.ContainsKey('Seed')) { "$name-seed$s" } else { $name }) }
} })
$waiting = New-Object System.Collections.Queue (, $plays)
$running = @()
$reported = 0
while ($waiting.Count -or $running.Count) {
    while ($waiting.Count -and $running.Count -lt $Parallel) {
        $play = $waiting.Dequeue()
        $dir = Join-Path $out $play.Label
        New-Item -ItemType Directory -Force $dir | Out-Null
        Get-ChildItem $dir -File | Where-Object { $_.Extension -in '.png', '.jsonl' } | Remove-Item   # last run's, written by this tool
        $watchFlag = if ($Watch) { '--watch' } elseif ($Record) { '--record' } else { '' }
        # Raw film is large, so it stays out of the project and goes once it is converted.
        $film = Join-Path $env:TEMP "playtest-$($play.Label).avi"
        $movie = if ($Record) { "--write-movie `"$film`"" } else { '' }
        $arguments = "$mode $movie --path . $scene -- $watchFlag --seed=$($play.Seed) --scenario=$($play.Scenario) `"--out=$($dir -replace '\\', '/')`""
        $running += [pscustomobject]@{
            Name = $play.Label; Dir = $dir; Film = $film; TimedOut = $false; Clock = [Diagnostics.Stopwatch]::StartNew()
            Process = Start-Godot $arguments "$dir\run"
        }
    }
    Start-Sleep -Milliseconds 100
    foreach ($run in $running) {
        if (-not $run.Process.HasExited -and $run.Clock.Elapsed.TotalSeconds -gt $TimeoutSeconds) {
            # Godot runs as a child of this process, so stop the whole tree. All of it is ours.
            taskkill /PID $run.Process.Id /T /F | Out-Null
            $run.TimedOut = $true
            $run.Process.WaitForExit()
        }
    }
    # Ask each process once: one that exits between two looks would drop out unreported.
    $still = @()
    foreach ($run in $running) {
        if ($run.Process.HasExited) { $run.Clock.Stop(); Show-Result $run; $reported++; if ($Record) { Save-Film $run } }
        else { $still += $run }
    }
    $running = $still
}

if ($reported -ne $plays.Count) { $failed++; Write-Output "only $reported of $($plays.Count) runs reported" }
if ($Balance) {
    foreach ($name in $names) {
        $ends = @($plays | Where-Object { $_.Scenario -eq $name } | ForEach-Object {
            Select-String -Path "$out\$($_.Label)\run.log" -Pattern '(Won|Lost) at wave (\d+)' | Select-Object -First 1 | ForEach-Object { $_.Matches[0].Groups }
        })
        $lost = @($ends | Where-Object { $_.Name -eq '1' -and $_.Value -eq 'Lost' }).Count
        $won = @($ends | Where-Object { $_.Name -eq '1' -and $_.Value -eq 'Won' }).Count
        $waves = @($ends | Where-Object { $_.Name -eq '2' } | ForEach-Object { [int]$_.Value } | Sort-Object) -join ' '
        Write-Output ("{0,-18} won {1} of {2}   ended on wave {3}" -f $name, $won, ($won + $lost), $waves)
    }
}
if ($failed) { Write-Output "$failed failed"; exit 1 }
Write-Output 'all passed'
exit 0
