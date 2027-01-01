param([Parameter(Mandatory)][string]$OutputDirectory)
# The three files of the Visual C++ runtime that OpenAL Soft needs, from the folder that Visual Studio has for passing them on.
$ErrorActionPreference='Stop'
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio/Installer/vswhere.exe'
$installation=(& $vswhere -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath).Trim()
$files='vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll'
$source=Get-ChildItem (Join-Path $installation 'VC/Redist/MSVC/*/x64/Microsoft.VC*.CRT') -Directory|
  Where-Object {$folder=$_.FullName;!($files|Where-Object {!(Test-Path (Join-Path $folder $_))})}|
  Sort-Object {[version](Get-Item (Join-Path $_.FullName 'msvcp140.dll')).VersionInfo.FileVersionRaw} -Descending|Select-Object -First 1
if(!$source){throw 'The redistributable files of Visual C++ (x64) are required; they come with the C++ tools of Visual Studio.'}
$output=[IO.Path]::GetFullPath($OutputDirectory);[IO.Directory]::CreateDirectory($output)|Out-Null
foreach($file in $files){Copy-Item (Join-Path $source.FullName $file) $output -Force;(Get-Item (Join-Path $output $file)).LastWriteTimeUtc=[DateTime]::UtcNow}
