[CmdletBinding()]
param([switch]$Test)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new()
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) { throw '.NET Framework compiler is unavailable.' }
$outputDir = Join-Path $PSScriptRoot 'candidate'
$null = New-Item -ItemType Directory -Path $outputDir -Force
$sourceFiles = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' | ForEach-Object FullName)
$outputFile = Join-Path $outputDir 'ScreenshotBasket.exe'
$iconFile = Join-Path $PSScriptRoot 'release\screenshot-basket-v2.ico'
if (-not (Test-Path -LiteralPath $iconFile)) { $iconFile = Join-Path $PSScriptRoot 'release\screenshot-basket.ico' }
$compilerArgs = @('/nologo', '/target:winexe', '/platform:x64', '/optimize+', '/utf8output', '/codepage:65001', "/out:$outputFile", '/win32manifest:src\app.manifest')
if (Test-Path -LiteralPath $iconFile) { $compilerArgs += "/win32icon:$iconFile" }
$compilerArgs += @('/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Core.dll')
& $compiler @compilerArgs $sourceFiles
if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
if ($Test) {
    $testFile = Join-Path $outputDir 'BasketTests.exe'
    & $compiler /nologo /target:exe /platform:x64 /utf8output /codepage:65001 "/out:$testFile" /main:ScreenshotBasket.Tests /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll $sourceFiles 'tests\Tests.cs'
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    & $testFile
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed.' }
}
Write-Output "Built: $outputFile"
