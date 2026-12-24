#Requires -Version 7.0
<#
.SYNOPSIS
构建并部署 MinesweeperTweaks 插件到游戏目录。
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$GameDir,
    [string]$SteamLibraryDir
)

$ErrorActionPreference = 'Stop'
if (Get-Process -Name 'MessageFromAliens' -ErrorAction SilentlyContinue) {
    Write-Error 'MessageFromAliens is running. Close the game before deploying.'
}

& (Join-Path $PSScriptRoot 'build.ps1') @PSBoundParameters -Deploy
exit $LASTEXITCODE
