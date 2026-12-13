param([string]$Output='build\dev')
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$destination=Join-Path $root $Output
New-Item -ItemType Directory -Force $destination | Out-Null
$compiler='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$rhino='C:\Program Files\Rhino 8'
$runtime=Get-ChildItem 'C:\Program Files\dotnet\shared\Microsoft.NETCore.App' -Directory | Where-Object Name -Like '8.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$desktop=Get-ChildItem 'C:\Program Files\dotnet\shared\Microsoft.WindowsDesktop.App' -Directory | Where-Object Name -Like '8.*' | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$refs=@(Get-ChildItem $runtime.FullName -Filter '*.dll' | ForEach-Object {try{[System.Reflection.AssemblyName]::GetAssemblyName($_.FullName) | Out-Null; $_.FullName}catch{}})
$refs+=@("$rhino\System\netcore\RhinoCommon.dll","$rhino\System\Eto.dll","$rhino\Plug-ins\Grasshopper\Grasshopper.dll","$rhino\Plug-ins\Grasshopper\GH_IO.dll","$($desktop.FullName)\System.Drawing.Common.dll","$($desktop.FullName)\System.Windows.Forms.dll","$($desktop.FullName)\System.Windows.Forms.Primitives.dll")
function Compile-Sundew([string]$Name,[string]$Folder,[string[]]$Additional){
 $args=@('/nologo','/nostdlib','/target:library','/optimize+','/debug:pdbonly','/platform:anycpu',('/out:"'+(Join-Path $destination $Name)+'"'))
 $args+=($refs+$Additional | ForEach-Object {'/reference:"'+$_+'"'})
 $args+=(Get-ChildItem (Join-Path $root "src\$Folder") -Filter '*.cs' | ForEach-Object {'"'+$_.FullName+'"'})
 if($Folder -eq 'Display'){
  foreach($theme in @('light','dark')){
   $artworkFiles=Get-ChildItem (Join-Path $root "artwork\identity-review\$theme") -Filter '*.png' | Where-Object {$_.Name -match '-24\.png$|-32\.png$|^sundew-wordmark\.png$'} | Sort-Object Name
   foreach($artworkFile in $artworkFiles){$args+=('/resource:"'+$artworkFile.FullName+'",Sundew.Artwork.'+$theme+'.'+$artworkFile.Name)}
  }
 }
 $response=Join-Path $destination ($Name+'.rsp');$args | Set-Content -Encoding UTF8 $response
 & $compiler /noconfig (('@'+$response))
 if($LASTEXITCODE -ne 0){throw "Build failed: $Name"}
}
Compile-Sundew 'Sundew.Core.dll' 'Core' @()
if(Test-Path "$root\src\Display\Scene.cs"){Compile-Sundew 'Sundew.Display.dll' 'Display' @("$destination\Sundew.Core.dll")}
if(Test-Path "$root\src\Grasshopper\Components.cs"){Compile-Sundew 'Sundew.gha' 'Grasshopper' @("$destination\Sundew.Core.dll","$destination\Sundew.Display.dll")}
if(Test-Path "$root\src\Rhino\Panels.cs"){Compile-Sundew 'Sundew.Rhino.rhp' 'Rhino' @("$destination\Sundew.Core.dll","$destination\Sundew.Display.dll")}



