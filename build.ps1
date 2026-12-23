param([switch]$Screenshots)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
    $options = '/nologo', '/warnaserror+', '/codepage:65001', '/optimize+', '/platform:x64'
    $files = (Get-ChildItem -File .\src\*.cs).FullName
    New-Item -ItemType Directory -Force -Path build, dist | Out-Null
    & $csc @options /out:build\icon.exe tools\icon.cs src\Artwork.cs
    if ($LASTEXITCODE) { throw 'Icon compilation failed.' }
    & .\build\icon.exe build\app.ico
    if ($LASTEXITCODE) { throw 'Icon creation failed.' }
    & $csc @options /target:winexe /win32icon:build\app.ico /win32manifest:src\app.manifest /out:build\QCModeStudio.exe @files
    if ($LASTEXITCODE) { throw 'Application compilation failed.' }
    & $csc @options /main:StudioTests /out:build\tests.exe @files tests\StudioTests.cs
    if ($LASTEXITCODE) { throw 'Test compilation failed.' }
    & .\build\tests.exe
    if ($LASTEXITCODE) { throw 'Tests failed.' }
    if ($Screenshots) {
        New-Item -ItemType Directory -Force -Path docs | Out-Null
        & .\build\tests.exe --screenshots
        if ($LASTEXITCODE) { throw 'Screenshot rendering failed.' }
    }
    Copy-Item -LiteralPath .\build\QCModeStudio.exe -Destination .\dist\QCModeStudio.exe -Force
    $version = (Get-Item .\dist\QCModeStudio.exe).VersionInfo.ProductVersion
    $zip = "QCModeStudio-v$version-win-x64.zip"
    Compress-Archive -LiteralPath .\dist\QCModeStudio.exe, .\LICENSE, .\README.md, .\README.en.md, .\docs -DestinationPath ".\dist\$zip" -Force
    'QCModeStudio.exe', $zip | ForEach-Object {
        $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath ".\dist\$_").Hash.ToLowerInvariant()
        "$hash  $_"
    } | Set-Content -Encoding ascii -LiteralPath .\dist\SHA256SUMS.txt
    Get-Content .\dist\SHA256SUMS.txt
} finally {
    Pop-Location
}
