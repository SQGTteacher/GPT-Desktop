$ErrorActionPreference='Stop'
& "$PSScriptRoot/build.ps1"
Push-Location (Split-Path $PSScriptRoot)
try {
    foreach ($mode in @('true','false')) {
        $name=if ($mode -eq 'true') {'GPTDesktop-Windows-x64'} else {'GPTDesktop-Windows-x64-Framework'}
        $dir="artifacts/$name"
        if (Test-Path $dir) {throw "Move existing $dir before publishing."}
        dotnet publish src/App/GPTDesktop.App.csproj -c Release -r win-x64 --self-contained $mode -p:DebugType=None -o $dir
        if ($LASTEXITCODE) {throw 'Publish failed'}
        Copy-Item README.md,docs/TestReport.md,scripts/check-ui.ps1 $dir
        Compress-Archive -Path "$dir/*" -DestinationPath "artifacts/$name.zip" -Force
    }
} finally {Pop-Location}
