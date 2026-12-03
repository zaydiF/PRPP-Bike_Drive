param([switch]$Launch)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sandbox = Join-Path $PSScriptRoot ('.smoke\' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $sandbox -Force
$testExe = Join-Path $sandbox 'Smoke.exe'
$inputs = @(
    'Tests\Smoke.cs'
    'App\ProductStore.cs'
    'App\SqliteDatabase.cs'
    'App\PriceInput.cs'
    'Calculator\MaterialCalculator.cs'
) | ForEach-Object { Join-Path $PSScriptRoot $_ }

try {
    & $csc /nologo /codepage:65001 /langversion:5 /warn:4 /warnaserror+ /target:exe /platform:x64 `
        /reference:System.Numerics.dll "/out:$testExe" @inputs
    if ($LASTEXITCODE -ne 0) {
        throw "Smoke compilation failed (exit code $LASTEXITCODE)."
    }
    & $testExe $sandbox (Join-Path $PSScriptRoot 'Database')
    if ($LASTEXITCODE -ne 0) {
        throw "Domain smoke failed (exit code $LASTEXITCODE)."
    }

    if ($Launch) {
        $release = Join-Path $PSScriptRoot 'Release'
        $launchDb = Join-Path $sandbox 'launch.sqlite3'
        $process = Start-Process -FilePath (Join-Path $release 'Comfort.exe') -WorkingDirectory $sandbox `
            -ArgumentList ('--database "' + $launchDb + '"') -PassThru
        try {
            $expectedTitle = -join @(0x41A, 0x430, 0x442, 0x430, 0x43B, 0x43E, 0x433 | ForEach-Object { [char]$_ })
            $deadline = [DateTime]::UtcNow.AddSeconds(12)
            do {
                Start-Sleep -Milliseconds 200
                $process.Refresh()
                if ($process.HasExited) { throw "Comfort exited with code $($process.ExitCode)." }
                if ($process.MainWindowTitle.StartsWith($expectedTitle)) { break }
            } while ([DateTime]::UtcNow -lt $deadline)

            if (-not ($process.MainWindowTitle.StartsWith($expectedTitle) -and (Test-Path -LiteralPath $launchDb))) {
                throw "The catalog window did not open with the test database. Window title: $($process.MainWindowTitle)"
            }
            if (-not $process.CloseMainWindow() -or -not $process.WaitForExit(5000) -or $process.ExitCode -ne 0) {
                throw 'The catalog window did not close cleanly.'
            }
            Write-Output 'PASS: release opened the catalog from a different working directory and closed cleanly'
        }
        finally {
            if (-not $process.HasExited) {
                $process.Kill()
                $null = $process.WaitForExit(5000)
            }
            $process.Dispose()
        }
    }
}
finally {
    Remove-Item -LiteralPath $sandbox -Recurse -Force
}
