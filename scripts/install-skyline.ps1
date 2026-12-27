# Invoked by the optional NSIS component. Exit 0 installed, 2 existing, 3 incomplete,
# 4 network, 5 elevation declined, 6 integrity, 7 install error.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$programs = if ($env:ProgramW6432) { $env:ProgramW6432 } else { $env:ProgramFiles }
$folder = Join-Path $programs 'Skyline CLI'
$exe = Join-Path $folder 'skyline.exe'
$core = Join-Path $folder 'core\skyline-core.exe'
if (Test-Path -LiteralPath $exe) {
    if (Test-Path -LiteralPath $core) { exit 2 }
    exit 3
}
if (Get-Command skyline.exe -CommandType Application -ErrorAction SilentlyContinue) { exit 2 }
if ((Get-Service -Name SkylineCli -ErrorAction SilentlyContinue) -or
    ((Test-Path -LiteralPath $folder) -and (Get-ChildItem -LiteralPath $folder -Force))) { exit 3 }
$work = Join-Path ([IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
$zip = Join-Path $work 'skyline.zip'
$url = 'https://github.com/skyline-projext/skylinevpn-cli/releases/download/v3.1.5/skyline-windows-cli-amd64-release-20261214-050254.zip'
$expected = 'b6ce7a84aa7789b55f23cdf642855835258af4e1169fb0454e0085c05a27c565'
$failure = 4
try {
    $null = New-Item -ItemType Directory -Path $work
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip -TimeoutSec 120
    $failure = 6
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected) { exit 6 }
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $work 'official')
    $installer = Join-Path $work 'official\install.ps1'
    if (-not (Test-Path -LiteralPath $installer)) { exit 6 }
    $hostPath = (Get-Process -Id $PID).Path
    if (-not [Environment]::Is64BitProcess) {
        $hostPath = Join-Path $env:SystemRoot 'Sysnative\WindowsPowerShell\v1.0\powershell.exe'
    }
    $failure = 5
    $proc = Start-Process -FilePath $hostPath -WindowStyle Hidden -Verb RunAs -Wait -PassThru -ArgumentList @(
        '-NoProfile','-NonInteractive','-WindowStyle','Hidden','-ExecutionPolicy','Bypass',
        '-File',('"{0}"' -f $installer),'-Lang','zh','-NoNotice')
    $failure = 7
    if ($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath $exe) -or !(Test-Path -LiteralPath $core)) { exit 7 }
    exit 0
} catch { exit $failure }
finally { Remove-Item -LiteralPath $work -Force -Recurse -ErrorAction SilentlyContinue }
