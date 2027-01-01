param([Parameter(Mandatory)][string]$Package)
# What the native files of a Windows package ask for must be in the package or in every Windows 10 and 11: a library that only some PCs have (the runtime of Visual C++ most of all) is missed by nobody who builds it.
# Another name of Windows' own is added here once it is known that every Windows has it.
$ErrorActionPreference='Stop'
# Windows N has no media files: nothing may need them at its start. The runtime lies in a folder of its own, where only OpenAL Soft finds it (EnbOpenAlLibrary).
$late='mf.dll','mfplat.dll','mfreadwrite.dll';$runtime='vcruntime140.dll','vcruntime140_1.dll','msvcp140.dll';$finds=$runtime+'soft_oal.dll'
$windows=@'
  advapi32 bcrypt bcryptprimitives bthprops.cpl cfgmgr32 comctl32 comdlg32 credui crypt32 cryptui d3d11 d3d12 d3d9 dbghelp
  dcomp dhcpcsvc dsound dwmapi dwrite dxgi esent fontsub gdi32 hid imm32 iphlpapi kernel32
  mmdevapi ncrypt ndfapi netapi32 ntdll ole32 oleacc oleaut32 pdh propsys rpcrt4 secur32
  setupapi shell32 shlwapi sspicli tbs uiautomationcore urlmon user32 userenv uxtheme version wevtapi winhttp wininet
  winmm winspool.drv wintrust winusb ws2_32 wtsapi32
'@ -split '\s+'|Where-Object {$_}|ForEach-Object {if($_.Contains('.')){$_}else{"$_.dll"}}
function Get-Imports([byte[]]$b){
  if($b.Length-lt 256-or $b[0]-ne 0x4d-or $b[1]-ne 0x5a){return}
  $pe=[BitConverter]::ToInt32($b,0x3c);$sections=[BitConverter]::ToUInt16($b,$pe+6);$optional=$pe+24
  $directories=$optional+$(if([BitConverter]::ToUInt16($b,$optional)-eq 0x20b){112}else{96});$first=$optional+[BitConverter]::ToUInt16($b,$pe+20)
  $place={param([long]$rva)for($i=0;$i-lt $sections;$i++){$s=$first+40*$i;$va=[BitConverter]::ToUInt32($b,$s+12);if($rva-ge $va-and $rva-lt $va+[BitConverter]::ToUInt32($b,$s+16)){return [int]($rva-$va+[BitConverter]::ToUInt32($b,$s+20))}};throw 'an import outside of the file'}
  # The imports of the start, and those that are loaded at the first call: the size of an entry and where its name stands.
  foreach($table in @(8,20,12),@(104,32,4)){
    $rva=[BitConverter]::ToUInt32($b,$directories+$table[0]);if($rva-eq 0){continue}
    for($at=& $place $rva;($name=[BitConverter]::ToUInt32($b,$at+$table[2]))-ne 0;$at+=$table[1]){$from=& $place $name;[Text.Encoding]::ASCII.GetString($b,$from,[Array]::IndexOf($b,[byte]0,$from)-$from).ToLowerInvariant()+$(if($table[0]-eq 104){'*'})}
  }
}
$files=@(Get-ChildItem -LiteralPath $Package -Recurse -File|Where-Object Extension -in '.dll','.exe')
$own=[Collections.Generic.HashSet[string]]::new([string[]]@($files|ForEach-Object {$_.Name.ToLowerInvariant()}))
$missing=@(foreach($file in $files){foreach($import in Get-Imports ([IO.File]::ReadAllBytes($file.FullName))){
  $name=$import.TrimEnd('*')
  $there=if($name-in $runtime){$own.Contains($name)-and $file.Name-in $finds}else{$own.Contains($name)-or $windows-contains $name-or $name-match '^api-ms-win-'-or $name-eq 'mscoree.dll'-or($name-in $late-and $import.EndsWith('*'))}
  if(!$there){"$($file.Name) needs $name, which it does not find in the package, and not every Windows has it."}}})
if($files.Count-eq 0){throw "There is no library in $Package."}
if($missing){$missing;exit 1}
"Native imports: $($files.Count) files, nothing is missing."
