param([Parameter(Mandatory)][string]$Output,[string]$Version='0.0.0-dev',[switch]$Trial)
# Builds the installer as the one file that players download, and checks the finished program: it is alone, it draws without .NET on the PC, and it loads nothing that lies beside it.
# -Trial: a build that can install an EnbNext from a file (--package) and says so in its window. It is not for players.
# It needs the C++ tools of Visual Studio. The window opens beyond every screen while it is checked.
$ErrorActionPreference='Stop'
$project=Join-Path $PSScriptRoot '../src/EnbNext.Setup.Window/EnbNext.Setup.Window.csproj'
if((Test-Path $Output)-and(Get-ChildItem -LiteralPath $Output -Force)){throw "$Output is not empty"}
& dotnet publish $project -c Release -r win-x64 -p:Version=$Version -p:Trial=$Trial -o $Output -nologo -v m;if($LASTEXITCODE){throw 'The installer was not built.'}
$files=@(Get-ChildItem -LiteralPath $Output -Recurse -File);if($files.Count-ne 1-or $files[0].Name-ne $(if($Trial){'EnbNextSetup-Trial.exe'}else{'EnbNextSetup.exe'})){throw "It is not one file: $($files.Name-join ', ')"}
# The program for players has no way to put in anything but the release. What a trial says without a package is in the trial alone.
$plain=[Text.Encoding]::GetEncoding(28591) # a letter for each byte
if($plain.GetString([IO.File]::ReadAllBytes($files[0].FullName)).Contains($plain.GetString([Text.Encoding]::Unicode.GetBytes('TRIAL: put')))-ne [bool]$Trial){throw 'Whether it takes a package is not as it should be.'}

$room=Join-Path ([IO.Path]::GetTempPath()) ('enb-setup-'+[guid]::NewGuid().ToString('N'));$alone=New-Item -ItemType Directory (Join-Path $room 'downloads')
$program=Join-Path $alone 'EnbNextSetup.exe';$libraries=Join-Path $room 'EnbNext-Setup-check'
function Measure-Setup([string]$name){
  $start=[Diagnostics.ProcessStartInfo]::new($program,'--measure');$start.UseShellExecute=$false;$start.RedirectStandardOutput=$true;$start.Environment['TMP']=$room;$start.Environment['TEMP']=$room;$start.WorkingDirectory=$alone
  # As on a PC without .NET, and with nothing but Windows in the path.
  $start.Environment['PATH']="$env:SystemRoot\System32";$start.Environment['DOTNET_ROOT']="$room\nothing";$start.Environment['DOTNET_MULTILEVEL_LOOKUP']='0'
  $run=[Diagnostics.Process]::Start($start);$answer=$run.StandardOutput.ReadToEndAsync();if(-not $run.WaitForExit(30000)){$run.Kill();throw "${name}: it does not end"}
  if($run.ExitCode-ne 0-or-not $answer.Result){throw "${name}: it ended with $($run.ExitCode)"}
  ,@($answer.Result-split '\r?\n'|Where-Object {$_})
}
try{
  Copy-Item -LiteralPath $files[0].FullName $program
  $first=Measure-Setup first;$loaded=@($first|Where-Object {$_-match '^[A-Z]:\\'})
  # A library of every name it has loaded, and of the two it brings along, is put beside it. It is a real one that loads anywhere, so what asks for it there gets it.
  $names=@($loaded|ForEach-Object {[IO.Path]::GetFileName($_)}|Where-Object {$_-match '\.(dll|drv)$'})+'libSkiaSharp.dll','libHarfBuzzSharp.dll','av_libglesv2.dll'|Sort-Object -Unique
  foreach($name in $names){Copy-Item -LiteralPath "$env:SystemRoot\System32\version.dll" (Join-Path $alone $name) -Force}
  $second=Measure-Setup second
  $wrong=@($first+$second|Where-Object {$_-match '^[A-Z]:\\'-and $_-ne $program-and-not $_.StartsWith("$env:SystemRoot\",'OrdinalIgnoreCase')-and-not $_.StartsWith("$libraries\",'OrdinalIgnoreCase')})
  if($wrong){throw "Loaded from elsewhere: $($wrong-join ', ')"}
  $own=@($second|Where-Object {$_.StartsWith("$libraries\",'OrdinalIgnoreCase')});if($own.Count-ne 2){throw "It loaded $($own.Count) libraries of its own, not 2"}
  "$([Math]::Round($files[0].Length/1MB,1)) MB; first start: $($first[0]), $($first[1]); again: $($second[0]); $($names.Count) planted libraries, none loaded; sum $((Get-FileHash $files[0].FullName -Algorithm SHA256).Hash.ToLowerInvariant())"
}finally{Remove-Item -LiteralPath $room -Recurse -Force -ErrorAction SilentlyContinue}
