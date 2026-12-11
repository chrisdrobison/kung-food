#!/usr/bin/env pwsh
# Runs a target of the Cake build in build/build.cs. CI calls this too.
#   ./build.ps1                       Build, the tiers without Docker, the web checks
#   ./build.ps1 Test-Specs            one target
#   ./build.ps1 Build --configuration Release
#   ./build.ps1 --description         list the targets
$ErrorActionPreference = 'Stop'
$rest = @($args)
if ($rest.Count -gt 0 -and -not $rest[0].StartsWith('-')) {
    $rest = @('--target', $rest[0]) + @($rest | Select-Object -Skip 1)
}
Push-Location $PSScriptRoot
try {
    dotnet build/build.cs -- @rest
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
