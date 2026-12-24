#Requires -Version 7.0
<#
.SYNOPSIS
构建 MinesweeperTweaks 插件并生成带目录结构的发布 zip。
.DESCRIPTION
zip 内 BepInEx/plugins/MinesweeperTweaks/ 包含 MinesweeperTweaks.dll、README 和 LICENSE，
解压到游戏根目录即可。输出到 dist/MinesweeperTweaks-v<Version>.zip。
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$GameDir,
    [string]$SteamLibraryDir,
    [string]$OutputDir
)

$ErrorActionPreference = 'Stop'
$repoRoot = Split-Path $PSScriptRoot -Parent
$csproj = Join-Path $repoRoot 'MinesweeperTweaks.csproj'
if (-not $OutputDir) {
    $OutputDir = Join-Path $repoRoot 'dist'
}

$buildParams = @{ Configuration = $Configuration }
if ($GameDir) {
    $buildParams.GameDir = $GameDir
}
if ($SteamLibraryDir) {
    $buildParams.SteamLibraryDir = $SteamLibraryDir
}
& (Join-Path $PSScriptRoot 'build.ps1') @buildParams
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

[xml]$project = Get-Content -Raw $csproj
$version = ($project.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1)
if (-not $version) {
    throw 'Version not found in MinesweeperTweaks.csproj'
}

$dll = Join-Path $repoRoot "bin/$Configuration/MinesweeperTweaks.dll"
if (-not (Test-Path $dll)) {
    throw "Build output not found: $dll"
}

$stage = Join-Path $OutputDir 'stage'
if (Test-Path $stage) {
    Remove-Item $stage -Recurse -Force
}
$pluginDir = Join-Path $stage 'BepInEx/plugins/MinesweeperTweaks'
New-Item -ItemType Directory -Force -Path $pluginDir | Out-Null
Copy-Item $dll $pluginDir
foreach ($file in @('README.md', 'README.zh-CN.md', 'LICENSE')) {
    $source = Join-Path $repoRoot $file
    if (Test-Path $source) {
        Copy-Item $source $pluginDir
    }
}

New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null
$zip = Join-Path $OutputDir "MinesweeperTweaks-v$version.zip"
if (Test-Path $zip) {
    Remove-Item $zip -Force
}
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Remove-Item $stage -Recurse -Force
Write-Host "Created: $zip"
