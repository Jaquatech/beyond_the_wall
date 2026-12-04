<#
.SYNOPSIS
Developer CLI helper for Beyond the Wall (Godot 4.7.2 .NET + Material Maker 1.8).

.EXAMPLE
.\scripts\dev.ps1 build
.\scripts\dev.ps1 test
.\scripts\dev.ps1 smoke-gpu
.\scripts\dev.ps1 play
.\scripts\dev.ps1 editor
.\scripts\dev.ps1 material-maker
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet("build", "test", "smoke-gpu", "play", "editor", "material-maker")]
    [string]$Command = "play"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RepoRoot "src"
$GodotConsole = Join-Path $RepoRoot "research\toolchain\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64_console.exe"
$GodotGui = Join-Path $RepoRoot "research\toolchain\godot\Godot_v4.7.2-stable_mono_win64\Godot_v4.7.2-stable_mono_win64.exe"
$MaterialMaker = Join-Path $RepoRoot "research\toolchain\material_maker\material_maker_1_8_windows\material_maker.exe"
$ExtensionList = Join-Path $SrcDir ".godot\extension_list.cfg"

function Ensure-GodotImported {
    if (-not (Test-Path $ExtensionList)) {
        Write-Host "First-time project setup: importing Godot 4.7.2 assets & GDExtensions..."
        & $GodotConsole --headless --import --path $SrcDir
    }
}

switch ($Command) {
    "build" {
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
        } finally {
            Pop-Location
        }
    }
    "test" {
        Ensure-GodotImported
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $GodotConsole --headless --path $SrcDir -- --self-test
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "smoke-gpu" {
        Ensure-GodotImported
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $GodotConsole --path $SrcDir -- --smoke-gpu
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "play" {
        Ensure-GodotImported
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $GodotConsole --path $SrcDir
            Write-Host "[dev.ps1] Beyond the Wall exited cleanly." -ForegroundColor Green
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "editor" {
        Ensure-GodotImported
        Start-Process -FilePath $GodotGui -ArgumentList @("--editor", "--path", "`"$SrcDir`"")
        Write-Host "Launched Godot 4.7.2 .NET Editor on $SrcDir"
    }
    "material-maker" {
        Start-Process -FilePath $MaterialMaker
        Write-Host "Launched Material Maker 1.8"
    }
}
