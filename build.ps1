param(
    [string]$Output = (Join-Path $PSScriptRoot 'build\ApexTiming.exe'),
    [switch]$Console
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path -LiteralPath $compiler)) {
    throw 'The Windows .NET Framework C# compiler was not found.'
}
$Output = [System.IO.Path]::GetFullPath($Output)
$outputDirectory = Split-Path -Parent $Output
if (-not (Test-Path -LiteralPath $outputDirectory)) {
    New-Item -ItemType Directory -Path $outputDirectory | Out-Null
}
$target = if ($Console) { 'exe' } else { 'winexe' }
$arguments = @('/nologo','/codepage:65001',("/target:$target"),("/out:$Output"),
    '/reference:System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll')
$icon = Join-Path $PSScriptRoot 'apex.ico'
if (Test-Path -LiteralPath $icon) { $arguments += ("/win32icon:" + $icon) }
$teams25 = @('mercedes','ferrari','redbullracing','williams','astonmartin','alpine','racingbulls','haas','mclaren','kicksauber')
$teams26 = @('mercedes','ferrari','redbullracing','williams','astonmartin','alpine','racingbulls','haas','mclaren','audi','cadillac')
foreach ($season in @(2025,2026)) {
    $teams = if ($season -eq 2025) { $teams25 } else { $teams26 }
    for ($i=0; $i -lt $teams.Count; $i++) {
        $asset = Join-Path $PSScriptRoot ("logos\$season-" + $teams[$i] + '.png')
        if (-not (Test-Path -LiteralPath $asset)) { throw "Missing team image: $asset" }
        $arguments += ("/resource:$asset,logo.$season.$i")
    }
}
foreach ($name in @('Telemetry.cs','Tower.cs','CompactTower.cs','LayerSurface.cs','Program.cs','SettingsForm.cs','Tests.cs')) {
    $arguments += (Join-Path $PSScriptRoot $name)
}
& $compiler @arguments
if ($LASTEXITCODE -ne 0) { throw "Build failed with exit code $LASTEXITCODE." }
Write-Output "Built $Output"
