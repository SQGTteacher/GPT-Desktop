param([string]$ExePath=(Join-Path $PSScriptRoot 'GPTDesktop.exe'),[ValidateRange(1,100)][int]$Count=20)
$ErrorActionPreference='Stop'
$exe=(Resolve-Path $ExePath).Path
$times=foreach($i in 1..$Count) {
    $watch=[Diagnostics.Stopwatch]::StartNew()
    $p=Start-Process -FilePath $exe -ArgumentList '--check-ui' -PassThru
    try {
        if(-not $p.WaitForExit(30000)){ throw "Window test timed out on run $i" }
        if($p.ExitCode -ne 0){ throw "Window test failed on run $i (exit $($p.ExitCode))" }
        $watch.ElapsedMilliseconds
    } finally { $p.Dispose() }
}
Write-Output 'UI-only lifecycle, including all settings tabs, themes and shutdown (ms)'
$times | Measure-Object -Minimum -Maximum -Average
