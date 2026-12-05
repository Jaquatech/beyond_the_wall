<#
.SYNOPSIS
Developer & Playtester CLI helper for Beyond the Wall (Godot 4.7.2 .NET, Windows x64).

.EXAMPLE
.\scripts\dev.ps1 setup       # First-time setup: checks .NET 8 + Git LFS, auto-downloads Godot 4.7.2 .NET, imports & runs self-test
.\scripts\dev.ps1 play        # Builds C# and launches Beyond the Wall (default when called with no arguments)
.\scripts\dev.ps1 update      # Pulls latest code + Git LFS assets from GitHub and launches the game
.\scripts\dev.ps1 build       # Compiles C# solution only
.\scripts\dev.ps1 test        # Runs automated headless --self-test suite
.\scripts\dev.ps1 smoke-gpu   # Runs 20-frame Vulkan Forward+ GPU smoke verification
.\scripts\dev.ps1 editor      # Opens the project in the Godot 4.7.2 .NET Editor
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet("setup", "update", "build", "test", "smoke-gpu", "play", "editor", "material-maker")]
    [string]$Command = "play"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RepoRoot "src"

$DefaultToolchainDir = Join-Path $RepoRoot "research\toolchain\godot"
$DefaultGodotFolder = Join-Path $DefaultToolchainDir "Godot_v4.7.2-stable_mono_win64"
$GodotReleaseZipUrl = "https://github.com/godotengine/godot/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_win64.zip"

$MaterialMaker = Join-Path $RepoRoot "research\toolchain\material_maker\material_maker_1_8_windows\material_maker.exe"
$ExtensionList = Join-Path $SrcDir ".godot\extension_list.cfg"

function Assert-DotNetSdk {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
        Write-Error ".NET 8 SDK ('dotnet') was not found on PATH. Install it via: winget install Microsoft.DotNet.SDK.8"
        exit 1
    }
}

function Ensure-GitLfsAssets {
    $sampleJpg = Join-Path $SrcDir "Assets\UI\title_keyart_beyond_the_wall.jpg"
    if (Test-Path $sampleJpg) {
        $len = (Get-Item $sampleJpg).Length
        if ($len -lt 1024) {
            Write-Host "[setup] Detected Git LFS pointer files — pulling full binary art, GDExtension & audio assets..." -ForegroundColor Cyan
            Push-Location $RepoRoot
            try {
                git lfs install
                git lfs pull
            } finally {
                Pop-Location
            }
        }
    }
}

function Resolve-GodotExecutables {
    # 1. Explicit environment override ($env:GODOT_MONO_EXE)
    if ($env:GODOT_MONO_EXE -and (Test-Path $env:GODOT_MONO_EXE)) {
        $dir = Split-Path -Parent $env:GODOT_MONO_EXE
        $consoleCandidate = Join-Path $dir "Godot_v4.7.2-stable_mono_win64_console.exe"
        $consoleExe = if (Test-Path $consoleCandidate) { $consoleCandidate } else { $env:GODOT_MONO_EXE }
        return @{ Console = $consoleExe; Gui = $env:GODOT_MONO_EXE }
    }

    # 2. Local portable toolchain inside research\toolchain\godot (default)
    $localConsole = Join-Path $DefaultGodotFolder "Godot_v4.7.2-stable_mono_win64_console.exe"
    $localGui = Join-Path $DefaultGodotFolder "Godot_v4.7.2-stable_mono_win64.exe"
    if (Test-Path $localConsole) {
        return @{ Console = $localConsole; Gui = $localGui }
    }

    # 3. Auto-download official Godot v4.7.2-stable .NET (win64) portable release!
    Write-Host "[setup] Godot 4.7.2 .NET not found locally — downloading official portable Godot v4.7.2-stable_mono_win64..." -ForegroundColor Yellow
    $downloadsDir = Join-Path $RepoRoot "research\toolchain\downloads"
    New-Item -ItemType Directory -Force -Path $downloadsDir | Out-Null
    New-Item -ItemType Directory -Force -Path $DefaultToolchainDir | Out-Null

    $zipPath = Join-Path $downloadsDir "Godot_v4.7.2-stable_mono_win64.zip"
    if (-not (Test-Path $zipPath)) {
        [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
        Invoke-WebRequest -Uri $GodotReleaseZipUrl -OutFile $zipPath -UseBasicParsing
    }

    Write-Host "[setup] Extracting Godot 4.7.2 .NET into $DefaultToolchainDir ..." -ForegroundColor Cyan
    Expand-Archive -Path $zipPath -DestinationPath $DefaultToolchainDir -Force

    if (-not (Test-Path $localConsole)) {
        Write-Error "Failed to locate $localConsole after extracting Godot 4.7.2 .NET."
        exit 1
    }

    Write-Host "[setup] Godot 4.7.2 .NET ready!" -ForegroundColor Green
    return @{ Console = $localConsole; Gui = $localGui }
}

function Ensure-GodotImported([string]$GodotConsoleExe) {
    Ensure-GitLfsAssets
    if (-not (Test-Path $ExtensionList)) {
        Write-Host "[setup] First-time project import: registering Godot 4.7.2 assets & native GDExtensions..." -ForegroundColor Cyan
        & $GodotConsoleExe --headless --import --path $SrcDir
    }
}

Assert-DotNetSdk

switch ($Command) {
    "setup" {
        Ensure-GitLfsAssets
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --headless --path $SrcDir -- --self-test
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            Write-Host ""
            Write-Host "[SETUP COMPLETE] Everything is installed and verified! Run '.\scripts\dev.ps1' anytime to play." -ForegroundColor Green
        } finally {
            Pop-Location
        }
    }
    "update" {
        Push-Location $RepoRoot
        try {
            Write-Host "[update] Pulling latest commits & Git LFS assets from origin/main..." -ForegroundColor Cyan
            git pull origin main
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            git lfs pull
        } finally {
            Pop-Location
        }
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --path $SrcDir
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "build" {
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
        } finally {
            Pop-Location
        }
    }
    "test" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --headless --path $SrcDir -- --self-test
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "smoke-gpu" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --path $SrcDir -- --smoke-gpu
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "play" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --path $SrcDir
            Write-Host "[dev.ps1] Beyond the Wall exited cleanly." -ForegroundColor Green
            exit $LASTEXITCODE
        } finally {
            Pop-Location
        }
    }
    "editor" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Start-Process -FilePath $godot.Gui -ArgumentList @("--editor", "--path", "`"$SrcDir`"")
        Write-Host "Launched Godot 4.7.2 .NET Editor on $SrcDir"
    }
    "material-maker" {
        Start-Process -FilePath $MaterialMaker
        Write-Host "Launched Material Maker 1.8"
    }
}
