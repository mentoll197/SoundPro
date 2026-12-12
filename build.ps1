$ErrorActionPreference = "Stop"
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path

# Download official NAudio 1.10.0 (net35) if not present
$naudio = Join-Path $dir "NAudio.dll"
if (-not (Test-Path $naudio)) {
    Write-Host "Downloading NAudio 1.10.0..."
    $zipPath = Join-Path $dir "naudio.zip"
    Invoke-WebRequest -Uri "https://www.nuget.org/api/v2/package/NAudio/1.10.0" -OutFile $zipPath
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    $entry = $zip.Entries | Where-Object { $_.FullName -eq "lib/net35/NAudio.dll" } | Select-Object -First 1
    [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $naudio, $true)
    $zip.Dispose()
    Remove-Item $zipPath -Force
}

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$args = @(
    "/nologo",
    "/target:winexe",
    "/optimize+",
    "/win32icon:$dir\SoundPro.ico",
    "/out:$dir\SoundPro.exe",
    "/reference:$naudio",
    "/reference:System.Web.Extensions.dll",
    "/resource:$naudio,NAudio.dll"
)
if (Test-Path "$dir\SoundProLogo.png") {
    $args += "/resource:$dir\SoundProLogo.png,SoundProLogo.png"
}
$args += "$dir\src\*.cs"

& $csc @args
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Remove-Item $naudio -Force -ErrorAction SilentlyContinue
Write-Host "Built SoundPro.exe successfully!"
