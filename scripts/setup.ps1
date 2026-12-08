<#
.SYNOPSIS
    Checks and installs prerequisites for ZeroPsp.Sdk on Windows.

.DESCRIPTION
    Verifies that .NET 11 SDK, LLVM (clang + ld.lld), and optionally PPSSPP are installed,
    installs any missing components using winget (with dotnet-install.ps1 / scoop / choco fallbacks),
    and optionally installs the 'dotnet new zeropsp' project template from this repository.

.PARAMETER CheckOnly
    Reports what is installed or missing without installing anything.

.PARAMETER SkipPpsspp
    Skips checking and installing PPSSPP.

.PARAMETER SkipTemplate
    Skips installing the local 'zeropsp' dotnet new template.

.EXAMPLE
    .\scripts\setup.ps1

.EXAMPLE
    .\scripts\setup.ps1 -CheckOnly
#>
[CmdletBinding()]
param(
    [switch]$CheckOnly,
    [switch]$SkipPpsspp,
    [switch]$SkipTemplate
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Write-Step {
    param([string]$Message)
    Write-Host "`n==> $Message" -ForegroundColor Cyan
}

function Write-Ok {
    param([string]$Message)
    Write-Host "  [OK]      $Message" -ForegroundColor Green
}

function Write-Missing {
    param([string]$Message)
    Write-Host "  [MISSING] $Message" -ForegroundColor Yellow
}

function Write-Warn {
    param([string]$Message)
    Write-Host "  [WARN]    $Message" -ForegroundColor DarkYellow
}

function Test-CommandExists {
    param([string]$Name)
    return $null -ne (Get-Command $Name -ErrorAction SilentlyContinue)
}

function Test-DotNet11Installed {
    if (-not (Test-CommandExists 'dotnet')) {
        return $false
    }

    $sdks = & dotnet --list-sdks 2>$null
    foreach ($line in $sdks) {
        if ($line -match '^11\.') {
            return $true
        }
    }

    return $false
}

function Find-LlvmBinDir {
    $candidates = @(
        (Join-Path $env:ProgramFiles 'LLVM\bin'),
        (Join-Path ${env:ProgramFiles(x86)} 'LLVM\bin')
    )

    foreach ($dir in $candidates) {
        if ($dir -and (Test-Path (Join-Path $dir 'clang.exe')) -and (Test-Path (Join-Path $dir 'ld.lld.exe'))) {
            return $dir
        }
    }

    return $null
}

function Test-LlvmInstalled {
    if ((Test-CommandExists 'clang') -and (Test-CommandExists 'ld.lld')) {
        return $true
    }

    $llvmBin = Find-LlvmBinDir
    if ($null -ne $llvmBin) {
        $env:PATH = "$llvmBin;$env:PATH"
        return $true
    }

    return $false
}

function Test-PpssppInstalled {
    foreach ($name in @('PPSSPPHeadless', 'PPSSPPWindows64', 'PPSSPPWindows')) {
        if (Test-CommandExists $name) {
            return $true
        }
    }

    $commonPaths = @(
        (Join-Path $env:ProgramFiles 'PPSSPP\PPSSPPWindows64.exe'),
        (Join-Path $env:LOCALAPPDATA 'Programs\PPSSPP\PPSSPPWindows64.exe')
    )

    foreach ($path in $commonPaths) {
        if ($path -and (Test-Path $path)) {
            return $true
        }
    }

    return $false
}

function Install-DotNet11 {
    if (Test-CommandExists 'winget') {
        Write-Host '  Installing .NET 11 SDK via winget...'
        & winget install --id Microsoft.DotNet.SDK.11 --exact --accept-source-agreements --accept-package-agreements
        if ($LASTEXITCODE -eq 0) {
            return
        }

        Write-Warn 'winget did not install .NET 11 SDK; falling back to dotnet-install.ps1.'
    }

    $installerPath = Join-Path $env:TEMP 'dotnet-install.ps1'
    Write-Host '  Downloading dotnet-install.ps1 (channel 11.0)...'
    Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile $installerPath
    try {
        & $installerPath -Channel 11.0
    }
    finally {
        Remove-Item -Path $installerPath -ErrorAction SilentlyContinue
    }
}

function Install-Llvm {
    if (Test-CommandExists 'winget') {
        Write-Host '  Installing LLVM (clang + ld.lld) via winget...'
        & winget install --id LLVM.LLVM --exact --accept-source-agreements --accept-package-agreements
        if ($LASTEXITCODE -eq 0) {
            $llvmBin = Find-LlvmBinDir
            if ($null -ne $llvmBin) {
                $env:PATH = "$llvmBin;$env:PATH"
            }
            return
        }
    }

    if (Test-CommandExists 'scoop') {
        Write-Host '  Installing LLVM via scoop...'
        & scoop install llvm
        return
    }

    if (Test-CommandExists 'choco') {
        Write-Host '  Installing LLVM via Chocolatey...'
        & choco install llvm -y
        return
    }

    throw 'No supported package manager (winget, scoop, choco) found to install LLVM. Download LLVM from https://releases.llvm.org/ and add its bin directory to PATH.'
}

function Install-Ppsspp {
    if (Test-CommandExists 'winget') {
        Write-Host '  Installing PPSSPP via winget...'
        & winget install --id PPSSPPTeam.PPSSPP --exact --accept-source-agreements --accept-package-agreements
        if ($LASTEXITCODE -eq 0) {
            return
        }
    }

    if (Test-CommandExists 'scoop') {
        Write-Host '  Installing PPSSPP via scoop...'
        & scoop bucket add games 2>$null
        & scoop install ppsspp
        return
    }

    if (Test-CommandExists 'choco') {
        Write-Host '  Installing PPSSPP via Chocolatey...'
        & choco install ppsspp -y
        return
    }

    Write-Warn 'Could not install PPSSPP automatically. Download it from https://www.ppsspp.org/download/.'
}

Write-Host 'ZeroPsp.Sdk Environment Setup (Windows)' -ForegroundColor White

$missing = [System.Collections.Generic.List[string]]::new()

Write-Step 'Checking .NET 11 SDK'
if (Test-DotNet11Installed) {
    $dotnetVersion = (& dotnet --version).Trim()
    Write-Ok ".NET SDK $dotnetVersion"
}
else {
    Write-Missing '.NET 11 SDK'
    $missing.Add('.NET 11 SDK')
    if (-not $CheckOnly) {
        Install-DotNet11
    }
}

Write-Step 'Checking LLVM (clang & ld.lld)'
$needsZig = $true
if (Test-LlvmInstalled) {
    $clangPath = (Get-Command clang).Source
    $lldPath = (Get-Command ld.lld).Source
    Write-Ok "clang  => $clangPath"
    Write-Ok "ld.lld => $lldPath"

    $clangTargets = & $clangPath --print-targets 2>$null | Out-String
    if ($clangTargets -match '\bmipsel\b') {
        $needsZig = $false
    }
    else {
        Write-Warn 'Installed Windows LLVM clang was built without the mipsel target; checking Zig (provides mipsel LLVM frontend)...'
    }
}
else {
    Write-Missing 'LLVM (clang and ld.lld)'
    $missing.Add('LLVM (clang + ld.lld)')
    if (-not $CheckOnly) {
        Install-Llvm
    }
    Write-Warn 'Windows LLVM packages are built without the mipsel target; checking Zig (provides mipsel LLVM frontend)...'
}

# The Zig check must also run when LLVM was missing: a freshly installed Windows LLVM still cannot target mipsel.
if ($needsZig) {
    $zigCmd = Get-Command zig -ErrorAction SilentlyContinue
    $zigLink = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Links\zig.exe'
    if ($null -ne $zigCmd -or (Test-Path $zigLink)) {
        $zigResolved = if ($null -ne $zigCmd) { $zigCmd.Source } else { $zigLink }
        Write-Ok "zig    => $zigResolved"
    }
    else {
        Write-Missing 'Zig (mipsel LLVM assembler/compiler)'
        $missing.Add('Zig (mipsel LLVM frontend)')
        if (-not $CheckOnly) {
            if (Test-CommandExists 'winget') {
                Write-Host '  Installing Zig via winget...'
                & winget install --id zig.zig --exact --accept-source-agreements --accept-package-agreements
            }
            else {
                Write-Warn 'Install Zig from https://ziglang.org/download/ for mipsel support on Windows.'
            }
        }
    }
}

$ilcVersion = '10.0.0-rc.1.26357.1'
$ilcDir = Join-Path $env:LOCALAPPDATA "Programs\ZeroPsp\ilc-$ilcVersion"
$ilcExe = Join-Path $ilcDir 'tools\ilc.exe'

Write-Step 'Checking NativeAOT-LLVM (ilc.exe for C# -> LLVM bitcode)'
if (Test-Path $ilcExe) {
    Write-Ok "ilc    => $ilcExe"
}
else {
    Write-Missing "NativeAOT-LLVM ilc ($ilcVersion)"
    $missing.Add("NativeAOT-LLVM ilc ($ilcVersion)")
    if (-not $CheckOnly) {
        New-Item -ItemType Directory -Force -Path $ilcDir | Out-Null
        $pkgId = 'runtime.win-x64.microsoft.dotnet.ilcompiler.llvm'
        $zipPath = Join-Path $env:TEMP "$pkgId.$ilcVersion.zip"
        $url = "https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/flat2/$pkgId/$ilcVersion/$pkgId.$ilcVersion.nupkg"
        Write-Host "  Downloading NativeAOT-LLVM $ilcVersion..."
        Invoke-WebRequest -Uri $url -OutFile $zipPath
        Expand-Archive -Path $zipPath -DestinationPath $ilcDir -Force
        Remove-Item -Force $zipPath -ErrorAction SilentlyContinue
        if (Test-Path $ilcExe) {
            Write-Ok "ilc    => $ilcExe"
        }
        else {
            Write-Warn "Extracted NativeAOT-LLVM package did not contain expected '$ilcExe'."
        }
    }
}

$compilerRtPath = Join-Path $env:LOCALAPPDATA 'Programs\ZeroPsp\lib\mipsel\libcompiler_rt.a'
# The stamp records how the archive was built; change the recipe text whenever the build steps change so that
# re-running setup replaces archives built by an older recipe.
$compilerRtStampPath = "$compilerRtPath.recipe"
$compilerRtRecipe = 'zig-bitcode+cc -mno-check-zero-division v2'
Write-Step 'Checking mipsel libcompiler_rt.a (64-bit / soft-float runtime)'
$compilerRtStamp = if (Test-Path $compilerRtStampPath) { (Get-Content -Raw $compilerRtStampPath).Trim() } else { '' }
if ((Test-Path $compilerRtPath) -and $compilerRtStamp -eq $compilerRtRecipe) {
    Write-Ok "compiler_rt => $compilerRtPath"
}
else {
    if (Test-Path $compilerRtPath) {
        Write-Missing 'up-to-date mipsel libcompiler_rt.a (the existing archive was built by an older recipe that emits MIPS trap instructions the Allegrex cannot execute)'
        $missing.Add('up-to-date mipsel libcompiler_rt.a')
    }
    else {
        Write-Missing 'mipsel libcompiler_rt.a'
        $missing.Add('mipsel libcompiler_rt.a')
    }
    if (-not $CheckOnly) {
        $zigCmd = Get-Command zig -ErrorAction SilentlyContinue
        $zigLink = Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Links\zig.exe'
        $zigExe = if ($null -ne $zigCmd) { $zigCmd.Source } elseif (Test-Path $zigLink) { $zigLink } else { $null }
        if ($null -eq $zigExe) {
            Write-Warn 'Zig was not found, so libcompiler_rt.a was not built. Open a new shell after installing Zig and re-run this script; apps using 64-bit division or floating point will not link without it.'
        }
        else {
            # 'zig env' prints ZON (.lib_dir = "...") on current releases and JSON ("lib_dir": "...") on older ones.
            $envOut = & $zigExe env | Out-String
            $rtZig = $null
            if ($envOut -match '"?\.?lib_dir"?\s*[=:]\s*"([^"]+)"') {
                $zigLibDir = $Matches[1] -replace '\\\\', '\'
                $rtZig = Join-Path $zigLibDir 'compiler_rt.zig'
            }
            if ($null -eq $rtZig -or -not (Test-Path $rtZig)) {
                Write-Warn "Could not locate compiler_rt.zig from 'zig env'; libcompiler_rt.a was not built."
            }
            else {
                New-Item -ItemType Directory -Force -Path (Split-Path -Parent $compilerRtPath) | Out-Null
                Write-Host '  Building mipsel libcompiler_rt.a via zig...'
                # 'zig build-lib' cannot pass LLVM backend options, and the MIPS backend follows every div/divu with a
                # 'teq' divide-by-zero trap by default. The Allegrex has no trap instructions, so compiler_rt is emitted
                # as optimized bitcode and lowered by 'zig cc -mno-check-zero-division' with the same flags as app code.
                # Per-function sections let 'ld.lld --gc-sections' drop the helpers an app does not call.
                $rtWork = Join-Path ([System.IO.Path]::GetTempPath()) ("zeropsp-compiler-rt-" + [guid]::NewGuid().ToString('N'))
                New-Item -ItemType Directory -Force -Path $rtWork | Out-Null
                $rtBuilt = $false
                try {
                    $rtBitcode = Join-Path $rtWork 'compiler_rt.bc'
                    $rtObject = Join-Path $rtWork 'compiler_rt.o'
                    Push-Location $rtWork
                    try {
                        & $zigExe build-lib $rtZig -target mipsel-freestanding-eabi -mcpu=mips2 -OReleaseSmall -fno-emit-bin "-femit-llvm-bc=$rtBitcode"
                    }
                    finally {
                        Pop-Location
                    }
                    if ($LASTEXITCODE -eq 0 -and (Test-Path $rtBitcode)) {
                        & $zigExe cc -target mipsel-freestanding-eabi -mabi=32 -mcpu=mips2 -msingle-float -fno-pic -mno-abicalls -G0 -mno-gpopt -mno-check-zero-division -Os -ffunction-sections -fdata-sections -Wno-override-module -c $rtBitcode -o $rtObject
                    }
                    if ($LASTEXITCODE -eq 0 -and (Test-Path $rtObject)) {
                        # 'ar rcs' adds to an existing archive, so remove the old one first.
                        Remove-Item -Force -ErrorAction SilentlyContinue $compilerRtPath, $compilerRtStampPath
                        & $zigExe ar rcs $compilerRtPath $rtObject
                        $rtBuilt = $LASTEXITCODE -eq 0 -and (Test-Path $compilerRtPath)
                    }
                }
                finally {
                    Remove-Item -Recurse -Force -ErrorAction SilentlyContinue $rtWork
                }
                if ($rtBuilt) {
                    Set-Content -Path $compilerRtStampPath -Value $compilerRtRecipe -NoNewline
                    Write-Ok "compiler_rt => $compilerRtPath"
                }
                else {
                    Write-Warn "zig did not produce '$compilerRtPath'; see the zig output above."
                }
            }
        }
    }
}

if (-not $SkipPpsspp) {
    Write-Step 'Checking PPSSPP (optional emulator)'
    if (Test-PpssppInstalled) {
        Write-Ok 'PPSSPP found'
    }
    else {
        Write-Missing 'PPSSPP / PPSSPPHeadless'
        $missing.Add('PPSSPP')
        if (-not $CheckOnly) {
            Install-Ppsspp
        }
    }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
$templateDir = Join-Path $repoRoot 'templates\zeropsp'

if (-not $SkipTemplate -and (Test-Path $templateDir)) {
    Write-Step 'Checking dotnet new zeropsp template'
    if (Test-DotNet11Installed) {
        $installedTemplates = & dotnet new list zeropsp 2>$null | Out-String
        if ($installedTemplates -match 'zeropsp') {
            Write-Ok "Template 'zeropsp' is already installed"
        }
        else {
            Write-Missing "Template 'zeropsp'"
            $missing.Add("Template 'zeropsp'")
            if (-not $CheckOnly) {
                & dotnet new install $templateDir
            }
        }
    }
    else {
        Write-Warn 'Skipping template check until .NET 11 SDK is available.'
    }
}

Write-Host ''
if ($CheckOnly) {
    if ($missing.Count -eq 0) {
        Write-Host 'All checked ZeroPsp.Sdk prerequisites are installed.' -ForegroundColor Green
        exit 0
    }

    Write-Host "Missing prerequisites: $($missing -join ', ')" -ForegroundColor Yellow
    Write-Host 'Run .\scripts\setup.ps1 without -CheckOnly to install them.' -ForegroundColor Yellow
    exit 1
}

Write-Host 'Setup complete. Restart your terminal if newly installed tools are not yet on PATH.' -ForegroundColor Green
