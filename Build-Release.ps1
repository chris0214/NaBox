param(
    [Parameter(Mandatory = $true)][string]$Unity
)
$ErrorActionPreference = 'Stop'
$Unity = (Resolve-Path -LiteralPath $Unity).Path
$source = Join-Path $PSScriptRoot 'NaRoomLab'
$release = Join-Path $PSScriptRoot 'dist'
$scratch = Join-Path $PSScriptRoot ('.checks\Export-' + [Guid]::NewGuid().ToString('N'))
$assets = Join-Path $scratch 'Assets'
$output = Join-Path $scratch 'NaRoom-0.1.0.unitypackage'
$log = Join-Path $scratch 'export.log'
$sampleList = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Build\Samples.txt') -Encoding UTF8
if ($sampleList.Count -ne 25) { throw 'Expected 25 sample names' }
New-Item -ItemType Directory -Path $assets -Force | Out-Null
foreach ($name in 'Packages','ProjectSettings','Assets\NaRoom','Assets\NaRoom.meta') {
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination (Join-Path $scratch $name) -Recurse
}
$samples = Join-Path $assets 'NaRoom\Samples'
New-Item -ItemType Directory -Path $samples | Out-Null
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Build\Samples.meta') -Destination ($samples + '.meta')
foreach ($name in $sampleList) {
    if ($name -notmatch '^NaRoom[A-Za-z0-9]+\.unity$') { throw "Invalid sample name $name" }
    foreach ($suffix in '','.meta') {
        Copy-Item -LiteralPath (Join-Path $source ('Assets\' + $name + $suffix)) -Destination $samples
    }
}
$arguments = @('-batchmode','-quit','-force-d3d11','-projectPath',('"' + $scratch + '"'),
               '-exportPackage','Assets/NaRoom',('"' + $output + '"'),'-logFile',('"' + $log + '"'))
$proc = Start-Process -FilePath $Unity -WindowStyle Hidden -ArgumentList $arguments -PassThru
$proc.WaitForExit()
if ($proc.ExitCode -ne 0 -or !(Test-Path -LiteralPath $output -PathType Leaf)) {
    throw "Unity export failed. Check $log"
}
New-Item -ItemType Directory -Force -Path $release | Out-Null
$target = Join-Path $release 'NaRoom-0.1.0.unitypackage'
if (Test-Path -LiteralPath $target) { throw "Output already exists. The new package is at $output" }
Copy-Item -LiteralPath $output -Destination $target
Get-FileHash -LiteralPath $target -Algorithm SHA256
