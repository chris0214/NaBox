param([Parameter(Mandatory=$true)][string]$Editor)
$ErrorActionPreference = 'Stop'
$base = Split-Path -Parent $PSScriptRoot
$target = Join-Path $base '.checks'
New-Item -ItemType Directory -Path $target -Force | Out-Null
$api = Join-Path $Editor 'Data\MonoBleedingEdge\lib\mono\4.7.1-api'
$files = Get-ChildItem -LiteralPath (Join-Path $base 'NaRoomLab\Assets\NaRoom\Core') -Filter '*.cs'
dotnet (Join-Path $Editor 'Data\DotNetSdkRoslyn\csc.dll') -nologo -noconfig -nostdlib -warnaserror -langversion:9 "-r:$api\mscorlib.dll" "-r:$api\System.dll" "-r:$api\System.Core.dll" "-out:$target\CoreCheck.exe" $files.FullName "$PSScriptRoot\CoreCheck.cs"
if ($LASTEXITCODE -ne 0) { throw 'Compile failed' }
& (Join-Path $Editor 'Data\MonoBleedingEdge\bin\mono.exe') "$target\CoreCheck.exe"
if ($LASTEXITCODE -ne 0) { throw 'Tests failed' }
