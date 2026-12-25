$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    dotnet restore
    if ($LASTEXITCODE) {throw 'Restore failed'}
    dotnet build -c Release --no-restore
    if ($LASTEXITCODE) {throw 'Build failed'}
    dotnet test -c Release --no-build
    if ($LASTEXITCODE) {throw 'Tests failed'}
} finally {Pop-Location}
