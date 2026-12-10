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
.\scripts\dev.ps1 bench-gpu   # Runs 4-camera uncapped GPU & CPU frame benchmark
.\scripts\dev.ps1 editor      # Opens the project in the Godot 4.7.2 .NET Editor
.\scripts\dev.ps1 export-win  # Exports portable unsigned Windows x64 build into releases\win64\
.\scripts\dev.ps1 installer-win # Exports Windows x64 build and compiles installer\out\BeyondTheWall_Setup.exe
#>
param(
    [Parameter(Position = 0)]
    [ValidateSet("setup", "update", "build", "test", "smoke-gpu", "bench-gpu", "play", "editor", "material-maker", "export-win", "export-mac", "installer-win")]
    [string]$Command = "play"
)

$ErrorActionPreference = "Stop"
$RepoRoot = Split-Path -Parent $PSScriptRoot
$SrcDir = Join-Path $RepoRoot "src"

$DefaultToolchainDir = Join-Path $RepoRoot "research\toolchain\godot"
$DefaultGodotFolder = Join-Path $DefaultToolchainDir "Godot_v4.7.2-stable_mono_win64"
$GodotReleaseZipUrl = "https://github.com/godotengine/godot/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_win64.zip"
$GodotTemplatesUrl = "https://github.com/godotengine/godot/releases/download/4.7.2-stable/Godot_v4.7.2-stable_mono_export_templates.tpz"
$GodotTemplatesDir = Join-Path $env:APPDATA "Godot\export_templates\4.7.2.stable.mono"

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

function Ensure-GodotExportTemplates {
    $winReleaseTemplate = Join-Path $GodotTemplatesDir "windows_release_x86_64.exe"
    if (Test-Path $winReleaseTemplate) {
        return
    }

    Write-Host "[export] Downloading Godot 4.7.2 .NET export templates (~1.1 GB)..." -ForegroundColor Yellow
    $downloadsDir = Join-Path $RepoRoot "research\toolchain\downloads"
    New-Item -ItemType Directory -Force -Path $downloadsDir | Out-Null
    New-Item -ItemType Directory -Force -Path $GodotTemplatesDir | Out-Null

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $tpzPath = Join-Path $downloadsDir "Godot_v4.7.2-stable_mono_export_templates.tpz"
    if (Test-Path $tpzPath) {
        try {
            $zf = [System.IO.Compression.ZipFile]::OpenRead($tpzPath)
            $zf.Dispose()
        } catch {
            Write-Host "[export] Removing incomplete/corrupt export template archive..." -ForegroundColor Yellow
            Remove-Item -Force $tpzPath
        }
    }
    if (-not (Test-Path $tpzPath)) {
        $tpzPart = "$tpzPath.part"
        if (Test-Path $tpzPart) {
            Remove-Item -Force $tpzPart
        }
        if (Get-Command curl.exe -ErrorAction SilentlyContinue) {
            curl.exe -fL --retry 3 -o $tpzPart $GodotTemplatesUrl
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        } else {
            $prevProg = $ProgressPreference
            $ProgressPreference = "SilentlyContinue"
            try {
                [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
                Invoke-WebRequest -Uri $GodotTemplatesUrl -OutFile $tpzPart -UseBasicParsing
            } finally {
                $ProgressPreference = $prevProg
            }
        }
        Move-Item -Force $tpzPart $tpzPath
    }

    $extractDir = Join-Path $downloadsDir "templates_extract_472"
    if (Test-Path $extractDir) {
        Remove-Item -Recurse -Force $extractDir
    }
    Write-Host "[export] Extracting export templates into $GodotTemplatesDir ..." -ForegroundColor Cyan
    [System.IO.Compression.ZipFile]::ExtractToDirectory($tpzPath, $extractDir)

    $nestedDir = Join-Path $extractDir "templates"
    $sourceDir = if (Test-Path $nestedDir) { $nestedDir } else { $extractDir }
    Get-ChildItem -Path $sourceDir -Force | Copy-Item -Destination $GodotTemplatesDir -Recurse -Force
    Remove-Item -Recurse -Force $extractDir

    if (-not (Test-Path $winReleaseTemplate)) {
        Write-Error "Failed to locate $winReleaseTemplate after extracting Godot 4.7.2 .NET export templates."
        exit 1
    }
    Write-Host "[export] Godot 4.7.2 .NET export templates ready!" -ForegroundColor Green
}

function Ensure-WindowsExportPreset {
    $presetPath = Join-Path $SrcDir "export_presets.cfg"
    if (Test-Path $presetPath) {
        return
    }

    $presetContent = @"
[preset.0]

name="Windows Desktop"
platform="Windows Desktop"
runnable=true
advanced_options=false
dedicated_server=false
custom_features=""
export_filter="all_resources"
include_filter="*.glb,*.mp3,*.ogv,*.jpg,*.png,*.wav"
exclude_filter="Assets/Cinematics/raw/*,tests/*"
export_path="../releases/win64/BeyondTheWall.exe"
patches=PackedStringArray()
encryption_include_filters=""
encryption_exclude_filters=""
seed=0
encrypt_pck=false
encrypt_directory=false
script_export_mode=2

[preset.0.options]

custom_template/debug=""
custom_template/release=""
debug/export_console_wrapper=1
binary_format/embed_pck=false
texture_format/s3tc_bptc=true
texture_format/etc2_astc=false
shader_baker/enabled=false
binary_format/architecture="x86_64"
codesign/enable=false
codesign/timestamp_server_url=""
codesign/digest_algorithm=1
codesign/description=""
codesign/custom_options=PackedStringArray()
application/modify_resources=true
application/icon=""
application/console_wrapper_icon=""
application/icon_interpolation=4
application/file_version=""
application/product_version=""
application/company_name="Jaquatech"
application/product_name="Beyond the Wall"
application/file_description="Beyond the Wall - Dark-Fantasy Lapland Action RPG"
application/copyright=""
application/trademarks=""
application/export_angle=0
application/export_d3d12=0
application/d3d12_agility_sdk_multiarch=true
dotnet/include_scripts_content=false
dotnet/include_debug_symbols=false
dotnet/embed_build_outputs=false
"@
    [System.IO.File]::WriteAllText($presetPath, $presetContent, (New-Object System.Text.UTF8Encoding($false)))
    Write-Host "[export] Created Windows Desktop export preset at $presetPath" -ForegroundColor Cyan
}

function Resolve-InnoSetupCompiler {
    $candidates = @(
        (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
        "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
        "C:\Program Files\Inno Setup 6\ISCC.exe"
    )
    foreach ($c in $candidates) {
        if (Test-Path $c) {
            return $c
        }
    }
    $cmd = Get-Command iscc -ErrorAction SilentlyContinue
    if ($cmd) {
        return $cmd.Source
    }

    Write-Host "[installer] Inno Setup 6 not found — installing via winget (JRSoftware.InnoSetup)..." -ForegroundColor Yellow
    winget install --id JRSoftware.InnoSetup -e --silent --accept-package-agreements --accept-source-agreements
    foreach ($c in $candidates) {
        if (Test-Path $c) {
            return $c
        }
    }
    Write-Error "Inno Setup 6 (ISCC.exe) was not found. Install it from https://jrsoftware.org/isinfo.php"
    exit 1
}

function Get-ReleaseVersion {
    $verPath = Join-Path $RepoRoot "VERSION"
    if (Test-Path $verPath) {
        $v = (Get-Content -Path $verPath -Raw -ErrorAction SilentlyContinue).Trim()
        if (-not [string]::IsNullOrWhiteSpace($v)) { return $v }
    }
    return "1.0"
}

function Invoke-MacReleaseExport([string]$GodotConsoleExe) {
    Ensure-GodotExportTemplates
    $macTemplate = Join-Path $GodotTemplatesDir "macos.zip"
    if (-not (Test-Path $macTemplate)) {
        Write-Error "macOS export template not found at $macTemplate."
        exit 1
    }

    $releaseDir = Join-Path $RepoRoot "releases\macos"
    if (Test-Path $releaseDir) {
        Get-ChildItem -Path $releaseDir -Force | Remove-Item -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

    $ver = Get-ReleaseVersion
    $zipOut = Join-Path $releaseDir "BeyondTheWall_macOS_v$ver.zip"
    $logDir = Join-Path $RepoRoot "research\toolchain\downloads"
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $exportOutLog = Join-Path $logDir "godot_export_mac_stdout.log"
    $exportErrLog = Join-Path $logDir "godot_export_mac_stderr.log"
    Remove-Item -Force -ErrorAction SilentlyContinue $exportOutLog, $exportErrLog

    Push-Location $SrcDir
    try {
        dotnet build BeyondTheWall.sln -c Release | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Write-Host "[export] Exporting macOS Universal (.app) Release build to $zipOut ..." -ForegroundColor Cyan

        $argStr = "--headless --quit --path `"$SrcDir`" --export-release `"macOS`" `"$zipOut`""
        $proc = Start-Process -FilePath $GodotConsoleExe -ArgumentList $argStr -WorkingDirectory $SrcDir `
            -RedirectStandardOutput $exportOutLog -RedirectStandardError $exportErrLog -NoNewWindow -PassThru

        $deadline = (Get-Date).AddSeconds(600)
        $stableSince = $null
        $lastLen = -1L
        $hungAfterDone = $false

        while (-not $proc.HasExited) {
            if ((Get-Date) -gt $deadline) {
                $proc.Kill()
                Write-Error "Timed out waiting for Godot macOS export."
                exit 1
            }

            if ((Test-Path $exportOutLog) -and (Test-Path $zipOut)) {
                $combinedText = (Get-Content -Path $exportOutLog -Raw -ErrorAction SilentlyContinue) + "`n" + (Get-Content -Path $exportErrLog -Raw -ErrorAction SilentlyContinue)
                $zipLen = (Get-Item $zipOut -ErrorAction SilentlyContinue).Length
                if (($combinedText -match "DONE.*savepack|Exporting for macOS") -and $zipLen -gt 100MB) {
                    if ($zipLen -eq $lastLen) {
                        if ($null -eq $stableSince) {
                            $stableSince = Get-Date
                        } elseif (((Get-Date) - $stableSince).TotalSeconds -ge 6) {
                            Write-Host "[export] macOS archive stabilized; stopping lingering Godot headless process..." -ForegroundColor Yellow
                            $proc.Kill()
                            $proc.WaitForExit(5000) | Out-Null
                            $hungAfterDone = $true
                            break
                        }
                    } else {
                        $lastLen = $zipLen
                        $stableSince = $null
                    }
                }
            }
            Start-Sleep -Milliseconds 1000
        }

        if (-not $hungAfterDone) {
            $proc.WaitForExit()
            if ($null -ne $proc.ExitCode -and $proc.ExitCode -ne 0) {
                if (Test-Path $exportOutLog) { Get-Content $exportOutLog | Out-Host }
                if (Test-Path $exportErrLog) { Get-Content $exportErrLog | Out-Host }
                Write-Error "Godot macOS export failed with exit code $($proc.ExitCode)."
                exit $proc.ExitCode
            }
        }
    } finally {
        Pop-Location
    }

    if (-not (Test-Path $zipOut)) {
        Write-Error "Expected macOS export archive not found at $zipOut"
        exit 1
    }
    $mb = [Math]::Round((Get-Item $zipOut).Length / 1MB, 1)
    Write-Host "[EXPORT MAC PASS] macOS Universal .app archive: $mb MB -> $zipOut" -ForegroundColor Green
}

function Invoke-WindowsReleaseExport([string]$GodotConsoleExe) {
    Ensure-GodotExportTemplates
    Ensure-WindowsExportPreset

    $releaseDir = Join-Path $RepoRoot "releases\win64"
    if (Test-Path $releaseDir) {
        Get-ChildItem -Path $releaseDir -Force | Remove-Item -Recurse -Force
    }
    New-Item -ItemType Directory -Force -Path $releaseDir | Out-Null

    $exeOut = Join-Path $releaseDir "BeyondTheWall.exe"
    $pckOut = Join-Path $releaseDir "BeyondTheWall.pck"
    $dataOut = Join-Path $releaseDir "data_BeyondTheWall_windows_x86_64"
    $logDir = Join-Path $RepoRoot "research\toolchain\downloads"
    New-Item -ItemType Directory -Force -Path $logDir | Out-Null
    $exportOutLog = Join-Path $logDir "godot_export_stdout.log"
    $exportErrLog = Join-Path $logDir "godot_export_stderr.log"
    Remove-Item -Force -ErrorAction SilentlyContinue $exportOutLog, $exportErrLog

    Push-Location $SrcDir
    try {
        dotnet build BeyondTheWall.sln -c Release | Out-Host
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
        Write-Host "[export] Exporting Windows x64 Release build to $exeOut ..." -ForegroundColor Cyan

        $argStr = "--headless --quit --path `"$SrcDir`" --export-release `"Windows Desktop`" `"$exeOut`""
        $proc = Start-Process -FilePath $GodotConsoleExe -ArgumentList $argStr -WorkingDirectory $SrcDir `
            -RedirectStandardOutput $exportOutLog -RedirectStandardError $exportErrLog -NoNewWindow -PassThru

        $deadline = (Get-Date).AddSeconds(600)
        $stableSince = $null
        $lastSizes = ""
        $hungAfterSavepack = $false

        while (-not $proc.HasExited) {
            if ((Get-Date) -gt $deadline) {
                $proc.Kill()
                Write-Error "Timed out waiting for Godot Windows export."
                exit 1
            }

            if ((Test-Path $exportOutLog) -and (Test-Path $exeOut) -and (Test-Path $pckOut) -and (Test-Path $dataOut)) {
                $combinedText = (Get-Content -Path $exportOutLog -Raw -ErrorAction SilentlyContinue) + "`n" + (Get-Content -Path $exportErrLog -Raw -ErrorAction SilentlyContinue)
                $exeLen = (Get-Item $exeOut -ErrorAction SilentlyContinue).Length
                $pckLen = (Get-Item $pckOut -ErrorAction SilentlyContinue).Length
                if (($combinedText -match "DONE.*savepack") -and $exeLen -gt 10MB -and $pckLen -gt 50MB) {
                    $curSizes = "$exeLen-$pckLen"
                    if ($curSizes -eq $lastSizes) {
                        if ($null -eq $stableSince) {
                            $stableSince = Get-Date
                        } elseif (((Get-Date) - $stableSince).TotalSeconds -ge 4) {
                            Write-Host "[export] savepack completed and outputs stabilized; stopping lingering Godot headless process..." -ForegroundColor Yellow
                            $proc.Kill()
                            $proc.WaitForExit(5000) | Out-Null
                            $hungAfterSavepack = $true
                            break
                        }
                    } else {
                        $lastSizes = $curSizes
                        $stableSince = $null
                    }
                }
            }
            Start-Sleep -Milliseconds 1000
        }

        if (-not $hungAfterSavepack) {
            $proc.WaitForExit()
            if ($null -ne $proc.ExitCode -and $proc.ExitCode -ne 0) {
                if (Test-Path $exportOutLog) { Get-Content $exportOutLog | Out-Host }
                if (Test-Path $exportErrLog) { Get-Content $exportErrLog | Out-Host }
                Write-Error "Godot export failed with exit code $($proc.ExitCode)."
                exit $proc.ExitCode
            }
        }
        $combinedFinal = (Get-Content -Path $exportOutLog -Raw -ErrorAction SilentlyContinue) + "`n" + (Get-Content -Path $exportErrLog -Raw -ErrorAction SilentlyContinue)
        $hasOutputs = (Test-Path $exeOut) -and (Test-Path $pckOut) -and (Test-Path $dataOut) -and ((Get-Item $pckOut).Length -gt 50MB)
        if (-not ($combinedFinal -match "DONE.*savepack") -and -not $hasOutputs) {
            if (Test-Path $exportOutLog) { Get-Content $exportOutLog | Out-Host }
            if (Test-Path $exportErrLog) { Get-Content $exportErrLog | Out-Host }
            Write-Error "Godot export finished without '[ DONE ] savepack'."
            exit 1
        }
    } finally {
        Remove-Item -Force -ErrorAction SilentlyContinue $exportOutLog, $exportErrLog
        Pop-Location
    }

    if (-not (Test-Path $exeOut) -or -not (Test-Path $pckOut) -or -not (Test-Path $dataOut)) {
        Write-Error "Export incomplete in $releaseDir (missing exe, pck, or data folder)."
        exit 1
    }

    $totalBytes = (Get-ChildItem -Path $releaseDir -Recurse -File | Measure-Object -Property Length -Sum).Sum
    $totalMb = [Math]::Round($totalBytes / 1MB, 1)
    Write-Host "[EXPORT WIN PASS] Portable Windows x64 build ready at $releaseDir ($totalMb MB)" -ForegroundColor Green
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
    "bench-gpu" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Push-Location $SrcDir
        try {
            dotnet build BeyondTheWall.sln
            if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
            & $godot.Console --path $SrcDir -- --bench-gpu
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
    "export-win" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Invoke-WindowsReleaseExport $godot.Console
    }
    "export-mac" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Invoke-MacReleaseExport $godot.Console
    }
    "installer-win" {
        $godot = Resolve-GodotExecutables
        Ensure-GodotImported $godot.Console
        Invoke-WindowsReleaseExport $godot.Console
        $releaseDir = Join-Path $RepoRoot "releases\win64"
        $ver = Get-ReleaseVersion
        $iscc = Resolve-InnoSetupCompiler
        $issPath = Join-Path $RepoRoot "installer\BeyondTheWall.iss"
        Write-Host "[installer] Compiling Setup v$ver via Inno Setup ($iscc)..." -ForegroundColor Cyan
        & $iscc "/DMyAppVersion=$ver" $issPath
        if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

        $setupExe = Join-Path $RepoRoot "installer\out\BeyondTheWall_Setup_v$ver.exe"
        if (-not (Test-Path $setupExe)) {
            Write-Error "Expected installer not found at $setupExe"
            exit 1
        }
        $portableMb = [Math]::Round(((Get-ChildItem -Path $releaseDir -Recurse -File | Measure-Object -Property Length -Sum).Sum) / 1MB, 1)
        $setupMb = [Math]::Round((Get-Item $setupExe).Length / 1MB, 1)
        Write-Host "[INSTALLER WIN PASS] Portable folder: $portableMb MB | Installer Setup.exe: $setupMb MB -> $setupExe" -ForegroundColor Green
    }
}
