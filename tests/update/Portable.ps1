$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
$cc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
foreach($v in 'OLD','NEW','BROKEN'){
 & $cc /nologo /codepage:65001 /target:exe "/define:PORTABLE_TEST;$v" "/out:$PSScriptRoot\$v.exe" /reference:System.Windows.Forms.dll /reference:System.Core.dll "$PSScriptRoot\..\..\src\PortableUpdate.cs" "$PSScriptRoot\Check.cs"
 if($LASTEXITCODE){ throw 'build failed' }
}
$root=New-Item -ItemType Directory -Path ("..\..\build\test-"+[guid]::NewGuid().ToString("N"))
foreach($case in 'success','rollback','tamper','equal','downgrade'){
 $dir=New-Item -ItemType Directory -Path (Join-Path $root.FullName ($case+' test 测试'))
 $app=Join-Path $dir.FullName '奶蛙 持久.exe'
 $to=if($case -eq 'rollback'){'BROKEN'}elseif($case -in @('equal','downgrade')){'OLD'}else{'NEW'}
 $old=if($case -eq 'downgrade'){'NEW'}else{'OLD'}
 Copy-Item -LiteralPath "$PSScriptRoot\$old.exe" -Destination $app
 Copy-Item -LiteralPath "$PSScriptRoot\$to.exe" -Destination (Join-Path $dir.FullName 'download.bin')
 $arg=if($case -eq 'tamper'){'download.bin 00'}else{'download.bin'}
 $proc=Start-Process -FilePath $app -WorkingDirectory $dir.FullName -WindowStyle Hidden -PassThru -ArgumentList $arg
 if(!$proc.WaitForExit(15000)){throw 'helper timed out'}
 $expected=if($case -eq 'success'){$to}else{$old}
 $trace=Join-Path $dir.FullName 'trace.txt'
 $valid=$case -in @('success','rollback')
 if($valid){
    for($i=0;$i -lt 150;$i++){
      if((Get-Content $trace -Raw) -match 'started' -and !(Get-ChildItem $dir.FullName -Filter 'NaiwaUpdate.*')){break}
      Start-Sleep -Milliseconds 100
    }
 }
 $log=Get-Content $trace -Raw
 $log.Split([char]10)[0]
 "$case exit $($proc.ExitCode) expected $expected"
 if($valid -and $log -notmatch 'started'){throw 'no restart'}
 if($case -eq 'rollback' -and $log -notmatch 'crash'){throw 'no crash'}
 if(!$valid -and ($proc.ExitCode -ne 2 -or $log -notmatch 'blocked')){throw 'no rejection'}
 if((Get-FileHash $app).Hash -ne (Get-FileHash "$PSScriptRoot\$expected.exe").Hash){throw 'hash mismatch'}
 if(Get-ChildItem $dir.FullName -Filter 'NaiwaUpdate.*'){throw 'residual files'}
}
'All tests passed'
}finally{Pop-Location}