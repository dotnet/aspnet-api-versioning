# natively compiles and runs the native AOT tests. this requires the platform tools for native AOT.
# REF: https://aka.ms/nativeaot-prerequisites
[CmdletBinding()]
param (
    [string] $Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$name = 'Asp.Versioning.OpenApi.NativeAot.Tests'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root "src/AspNetCore/WebApi/test/$name/$name.csproj"
$failed = $false

# native AOT resolves the calling assembly differently when stack traces are not supported
foreach ($stackTraceSupport in 'true', 'false') {
    $output = Join-Path $root "obj/native-aot/stack-trace-$stackTraceSupport"

    Write-Host "Publishing $name with StackTraceSupport=$stackTraceSupport"
    dotnet publish $project --configuration $Configuration --use-current-runtime --output $output -p:StackTraceSupport=$stackTraceSupport

    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    & (Join-Path $output ($IsWindows ? "$name.exe" : $name))

    if ($LASTEXITCODE -ne 0) {
        Write-Host "The native AOT tests failed with StackTraceSupport=$stackTraceSupport (exit code $LASTEXITCODE)"
        $failed = $true
    }
}

exit ($failed ? 1 : 0)