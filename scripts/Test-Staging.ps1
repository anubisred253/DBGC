#requires -Version 7.0
param(
    [string]$Emulator = 'D:\soft\DOSBox-Staging\dosbox.exe',
    [switch]$Koukai2
)
$ErrorActionPreference = 'Stop'
$exe = (Get-Item -LiteralPath $Emulator).FullName
$root = Join-Path ([IO.Path]::GetTempPath()) "DBGC-00-$([guid]::NewGuid().ToString('N'))"
if ($root -match '[%&|<>^"]') { throw 'Use a simple TEMP path for this DOS fixture.' }
$work = New-Item -ItemType Directory -Path "$root\work"
$sample = New-Item -ItemType Directory -Path "$root\sample"
Write-Output "Evidence: $root"
Get-Content "$PSScriptRoot\..\tests\fixtures\dos\PROBE.BAT" |
    Set-Content "$sample\PROBE.BAT" -Encoding ascii

function Invoke-StagingTest([string]$Name, [string[]]$Options, [int]$Timeout) {
    $start = [Diagnostics.ProcessStartInfo]::new($exe)
    $start.WorkingDirectory = $work.FullName
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($option in $Options) { $start.ArgumentList.Add($option) }
    $process = [Diagnostics.Process]::Start($start)
    $stdout = $process.StandardOutput.ReadToEndAsync()
    $stderr = $process.StandardError.ReadToEndAsync()
    $timedOut = $false
    if (-not $process.WaitForExit($Timeout)) {
        $process.Kill()
        $process.WaitForExit()
        $timedOut = $true
    }
    $stdout.Result | Set-Content "$root\$Name.stdout.log"
    $stderr.Result | Set-Content "$root\$Name.stderr.log"
    $code = $process.ExitCode
    $process.Dispose()
    if ($timedOut -or $code -ne 0) { throw "$Name failed, exit=$code, timeout=$timedOut" }
    Write-Output "$Name exit=$code"
}

@"
[autoexec]
mount c "$sample"
c:
echo LOCAL_CONF>LOCAL.TXT
exit
"@ | Set-Content "$work\dosbox.conf" -Encoding utf8NoBOM
@"
[autoexec]
mount c "$sample"
c:
call PROBE.BAT
exit
"@ | Set-Content "$root\probe.conf" -Encoding utf8NoBOM

# Run isolated first so the positive control cannot leave a stale marker.
$isolated = @('--noprimaryconf', '--nolocalconf', '--conf')
Invoke-StagingTest probe ($isolated + "$root\probe.conf") 30000
if ((Get-Content "$sample\RESULT.TXT" -Raw).Trim() -cne 'DBGC_STAGE00_OK' -or
    (Test-Path "$sample\LOCAL.TXT")) { throw 'Isolation failed' }
Write-Output 'PASS: RESULT.TXT=DBGC_STAGE00_OK, LOCAL.TXT absent'
Invoke-StagingTest control @('--noprimaryconf') 30000
if ((Get-Content "$sample\LOCAL.TXT" -Raw).Trim() -cne 'LOCAL_CONF') { throw 'Control failed' }
Move-Item -LiteralPath "$sample\LOCAL.TXT" -Destination "$root\control.txt"
Write-Output 'PASS: local configuration produced LOCAL_CONF'

if ($Koukai2) {
    $source = Get-Item -LiteralPath "$PSScriptRoot\..\game-KOUKAI2"
    $game = New-Item -ItemType Directory -Path "$root\game"
    Get-ChildItem -LiteralPath $source.FullName -File -Attributes !ReparsePoint |
        Copy-Item -Destination $game.FullName
    if (-not (Test-Path "$game\KOUKAI2.COM" -PathType Leaf)) { throw 'Missing KOUKAI2.COM' }
    @"
[autoexec]
mount c "$game"
c:
KOUKAI2.COM
exit
"@ | Set-Content "$root\game.conf" -Encoding utf8NoBOM
    Write-Output 'Inspect the game window, then exit the game to finish logging.'
    Invoke-StagingTest game ($isolated + "$root\game.conf") -1
}
