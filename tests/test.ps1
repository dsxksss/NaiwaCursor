param([string]$Target, [string]$Artifacts)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (-not $Target) { $Target = Join-Path $root 'build/奶蛙指针.exe' }
if (-not $Artifacts) { $Artifacts = Join-Path $root 'build/tests' }
$app = (Resolve-Path -LiteralPath $Target).Path
$Artifacts = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Artifacts)
$null = New-Item -ItemType Directory -Force -Path $Artifacts
$runner = Join-Path $Artifacts 'Check.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
& $csc /nologo /platform:x64 /target:exe /optimize+ /codepage:65001 /reference:System.dll /reference:System.Core.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll "/out:$runner" (Join-Path $PSScriptRoot 'Check.cs')
if ($LASTEXITCODE) { throw 'Could not compile the test program.' }
Push-Location -LiteralPath $Artifacts
try {
    & $runner $app
    if ($LASTEXITCODE) { throw 'Offscreen tests failed.' }
    Get-Item -LiteralPath 'menus.png','store.png' | Select-Object FullName,Length
} finally {
    Pop-Location
}
