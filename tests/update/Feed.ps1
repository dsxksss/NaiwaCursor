$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
  $csc=Join-Path $env:WINDIR "Microsoft.NET/Framework64/v4.0.30319/csc.exe"
  & $csc /nologo /codepage:65001 /platform:x64 /out:Dummy.exe Dummy.cs
  if($LASTEXITCODE){throw 'fixture failed'}
  & $csc /nologo /codepage:65001 /platform:x64 /out:TestFeed.exe /r:System.dll /r:System.Runtime.Serialization.dll /r:System.Xml.dll TestFeed.cs ..\..\src\UpdateFeed.cs
  if($LASTEXITCODE){throw 'compile failed'}
  & $csc /nologo /codepage:65001 /platform:x64 /out:Sample.exe Sample.cs
  if($LASTEXITCODE){throw "fixture failed"}
  & .\TestFeed.exe .\Sample.exe .\Dummy.exe
  if($LASTEXITCODE){throw 'tests failed'}
}finally{Pop-Location}
