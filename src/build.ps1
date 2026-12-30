param([string]$Target)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$assets = Join-Path $root 'assets'
if (-not $Target) { $Target = Join-Path $root 'build/奶蛙指针.exe' }
$Target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Target)
$null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Target)

$csc = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$wpf = Join-Path (Split-Path -Parent $csc) 'WPF'
if (-not (Test-Path -LiteralPath $csc)) { throw 'Requires the 64-bit .NET Framework compiler on Windows.' }
$sources = foreach ($name in @(
    'Program','StartupShortcut','Focus','Native','Tile','ClickFeedback','PointerPalette',
    'Space','Follow','Pursuit','AimSpace','ReadingSpace','TextSelection','Gesture',
    'Naiwa','NaiwaRaster','NaiwaModel','Performance','Slap','PointerMode','DialMenu','DialStage','DialGlyph',
    'DialView','DialMotion','DialSwitch','SwitchTones','TrayDial','RoleStore','Cat',
    'Updates','UpdateTrust','UpdateFeed','PortableUpdate'
)) { Join-Path $PSScriptRoot ($name + '.cs') }

& $csc /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /unsafe+ /define:DISTRIBUTION `
    "/out:$Target" "/win32icon:$assets/naiwa.ico" "/win32manifest:$PSScriptRoot/app.manifest" `
    "/resource:$assets/NaiwaSad.mask,NaiwaSad.mask" `
    /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll `
    /reference:System.Runtime.Serialization.dll /reference:System.Xml.dll `
    "/reference:$wpf/UIAutomationClient.dll" "/reference:$wpf/UIAutomationTypes.dll" "/reference:$wpf/WindowsBase.dll" @sources
if ($LASTEXITCODE) { throw 'Naiwa Cursor compilation failed.' }
Get-Item -LiteralPath $Target | Select-Object FullName,Length
