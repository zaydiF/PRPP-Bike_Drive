$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
$wpf = Join-Path $framework 'WPF'
$release = Join-Path $PSScriptRoot 'Release'
$app = Join-Path $PSScriptRoot 'App'

if (-not (Test-Path -LiteralPath $csc)) {
    throw 'The .NET Framework 4.8 x64 compiler is required.'
}

$null = New-Item -ItemType Directory -Force -Path $release
$exe = Join-Path $release 'Comfort.exe'
$icon = Join-Path $PSScriptRoot 'Assets\comfort.ico'
$sources = @(Get-ChildItem -LiteralPath $app -Filter '*.cs' | ForEach-Object FullName)
$sources += Join-Path $PSScriptRoot 'Calculator\MaterialCalculator.cs'
$references = @('WindowsBase.dll', 'PresentationCore.dll', 'PresentationFramework.dll', 'UIAutomationTypes.dll') |
    ForEach-Object { '/reference:' + (Join-Path $wpf $_) }

& $csc /nologo /codepage:65001 /langversion:5 /warn:4 /warnaserror+ /target:winexe /platform:x64 `
    /optimize+ /reference:System.Numerics.dll /reference:System.Xaml.dll `
    "/win32icon:$icon" "/out:$exe" @references @sources
if ($LASTEXITCODE -ne 0) {
    throw "Could not build Comfort (compiler exit code $LASTEXITCODE)."
}

foreach ($name in @('Assets', 'Database')) {
    $destination = Join-Path $release $name
    $null = New-Item -ItemType Directory -Force -Path $destination
    Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot $name) -File | Copy-Item -Destination $destination
}
Copy-Item -LiteralPath (Join-Path $app 'Comfort.exe.config') -Destination $release
Write-Output 'Built Release\Comfort.exe.'
