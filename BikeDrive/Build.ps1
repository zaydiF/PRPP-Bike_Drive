[CmdletBinding()]
param([switch]$Check, [switch]$Capture)

$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$release = Join-Path $PSScriptRoot 'Release'
$scratch = Join-Path $PSScriptRoot '.scratch'
$assets = Join-Path $PSScriptRoot 'Assets'
$data = Join-Path $PSScriptRoot 'Data'
$source = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Source') -Filter '*.cs' |
    Sort-Object Name | ForEach-Object FullName)
$references = @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll', 'System.Xaml.dll') |
    ForEach-Object {
        $file = Join-Path $wpf $_
        if (!(Test-Path -LiteralPath $file)) { $file = Join-Path $framework $_ }
        "/r:$file"
    }
$options = @('/nologo', '/codepage:65001', '/platform:x64', '/optimize+', '/warnaserror+')

if (!(Test-Path -LiteralPath $compiler)) { throw '64-bit .NET Framework 4.8 compiler not found.' }
New-Item -ItemType Directory -Force -Path $release | Out-Null
foreach ($directory in @($assets, $data)) {
    $target = Join-Path $release (Split-Path -Leaf $directory)
    New-Item -ItemType Directory -Force -Path $target | Out-Null
    Get-ChildItem -LiteralPath $directory -File | Copy-Item -Destination $target -Force
}
$output = Join-Path $release 'BikeDrive.exe'
$icon = Join-Path $assets 'icon.ico'
& $compiler @options @references '/target:winexe' '/main:BikeDrive.Program' "/win32icon:$icon" "/out:$output" @source
if ($LASTEXITCODE -ne 0) { throw "Release compiler failed: $LASTEXITCODE" }
Write-Host "Built $output"

if ($Check -or $Capture) {
    New-Item -ItemType Directory -Force -Path $scratch | Out-Null
    $testSources = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Tests') -Filter '*.cs' |
        Sort-Object Name | ForEach-Object FullName)
    $runner = Join-Path $scratch 'BikeDrive.Smoke.exe'
    & $compiler @options @references '/target:exe' '/main:BikeDrive.Smoke' "/out:$runner" @source @testSources
    if ($LASTEXITCODE -ne 0) { throw "Smoke compiler failed: $LASTEXITCODE" }
    $testData = Join-Path $scratch ([guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $testData | Out-Null
    $captures = if ($Capture) { Join-Path $PSScriptRoot 'Docs\Screenshots' } else { $null }
    try {
        if ($Capture) { & $runner $release $testData $captures } else { & $runner $release $testData }
        if ($LASTEXITCODE -ne 0) { throw "Smoke checks failed: $LASTEXITCODE" }
    }
    finally {
        Remove-Item -LiteralPath $testData -Recurse -Force
    }
}
