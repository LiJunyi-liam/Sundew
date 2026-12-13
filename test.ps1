param([switch]$CompileOnly)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
& "$root\build.ps1"
$dest=Join-Path $root 'build\dev'
$lines=Get-Content "$dest\Sundew.Core.dll.rsp" | Where-Object {$_ -notmatch '^/out:|^/target:|\\src\\Core\\'}
$lines+=@('/target:exe',('/out:"'+$dest+'\Sundew.Tests.dll"'),('/reference:"'+$dest+'\Sundew.Core.dll"'))
$lines+=@('/reference:"'+$dest+'\Sundew.Display.dll"','/reference:"'+$dest+'\Sundew.gha"','/reference:"'+$dest+'\Sundew.Rhino.rhp"')
$lines+=Get-ChildItem "$root\tests\*.cs" | ForEach-Object {'"'+$_.FullName+'"'}
$lines | Set-Content "$dest\tests.rsp"
& 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe' /noconfig "@$dest\tests.rsp"
if($LASTEXITCODE -ne 0){throw 'Test compilation failed'}
'{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.WindowsDesktop.App","version":"8.0.22"},"configProperties":{"System.Runtime.Serialization.EnableUnsafeBinaryFormatterSerialization":true}}}' | Set-Content "$dest\Sundew.Tests.runtimeconfig.json"
if($CompileOnly){return}
dotnet "$dest\Sundew.Tests.dll" | Tee-Object "$root\tests\latest.txt"

if($LASTEXITCODE -ne 0){throw 'Sundew test execution failed; see tests/latest.txt'}
