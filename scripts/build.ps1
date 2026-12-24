#Requires -Version 7.0
<#
.SYNOPSIS
构建 MinesweeperTweaks 插件。
.DESCRIPTION
调用 dotnet build 编译 MinesweeperTweaks.csproj。默认使用 GamePaths.props 或环境变量中的游戏路径，
也可以通过 -GameDir / -SteamLibraryDir 指定。传入 -Deploy 时同时部署到游戏目录。
#>
[CmdletBinding()]
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$GameDir,
    [string]$SteamLibraryDir,
    [switch]$Deploy
)

$ErrorActionPreference = 'Stop'
$project = Join-Path (Split-Path $PSScriptRoot -Parent) 'MinesweeperTweaks.csproj'
$dotnetArgs = @('build', $project, '-c', $Configuration)
if ($GameDir) {
    $dotnetArgs += "-p:GameDir=$GameDir"
}
if ($SteamLibraryDir) {
    $dotnetArgs += "-p:SteamLibraryDir=$SteamLibraryDir"
}
if ($Deploy) {
    $dotnetArgs += '-p:DeployToGame=true'
}

& dotnet @dotnetArgs
exit $LASTEXITCODE
