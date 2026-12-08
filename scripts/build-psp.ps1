<#
.SYNOPSIS
    Builds (and optionally runs) a ZeroPsp.Sdk C# project into a PSP EBOOT.PBP.

.DESCRIPTION
    Resolves LLVM (clang and ld.lld), validates inputs fail-first, and invokes
    'dotnet build -c <Configuration> -p:ZeroTarget=psp' with all required MSBuild
    properties to produce EBOOT.PBP. Optionally launches PPSSPP with -Run.

.PARAMETER Project
    Path to the PSP .csproj file. Defaults to 'samples/HelloPsp/HelloPsp.csproj'.

.PARAMETER Configuration
    Build configuration ('Release' or 'Debug'). Defaults to 'Release'.

.PARAMETER Bitcode
    Optional path to the LLVM bitcode (.bc) emitted by Zero C# / NativeAOT-LLVM.

.PARAMETER CompilerRt
    Optional path to a mipsel libcompiler_rt.a archive.

.PARAMETER VfpuLib
    Optional path to a pre-assembled libvfpu.a archive.

.PARAMETER EnableVfpu
    Enables assembling vfpu_math.s directly with clang (requires a VFPU-capable assembler).

.PARAMETER Title
    Optional PARAM.SFO title override (defaults to AssemblyName).

.PARAMETER DiscId
    Optional PARAM.SFO DISC_ID override (defaults to UCJS10041).

.PARAMETER Icon0
    Optional path to ICON0.PNG (144x80) to pack into EBOOT.PBP.

.PARAMETER Pic1
    Optional path to PIC1.PNG (480x272) to pack into EBOOT.PBP.

.PARAMETER ClangPath
    Optional explicit path to clang. Auto-detects PATH and standard LLVM install directories.

.PARAMETER LldPath
    Optional explicit path to ld.lld. Auto-detects PATH and standard LLVM install directories.

.PARAMETER PpssppPath
    Optional explicit path to PPSSPP / PPSSPPHeadless used with -Run.

.PARAMETER Run
    Launches the built EBOOT.PBP in PPSSPP after building.

.PARAMETER DryRun
    Prints the exact dotnet command without executing it.

.EXAMPLE
    .\scripts\build-psp.ps1

.EXAMPLE
    .\scripts\build-psp.ps1 -Project .\samples\HelloPsp\HelloPsp.csproj -Bitcode .\HelloPsp.bc -Run

.EXAMPLE
    .\scripts\build-psp.ps1 -DryRun
#>
[CmdletBinding()]
param(
    [string]$Project = '',
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',
    [string]$Bitcode = '',
    [string]$NativeSource = '',
    [string]$IlcPath = '',
    [switch]$AllowEmptyApp,
    [string]$CompilerRt = '',
    [string]$VfpuLib = '',
    [switch]$EnableVfpu,
    [string]$Title = '',
    [string]$DiscId = '',
    [string]$Icon0 = '',
    [string]$Pic1 = '',
    [string]$ClangPath = '',
    [string]$LldPath = '',
    [string]$PpssppPath = '',
    [switch]$Run,
    [switch]$DryRun
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

function Resolve-ToolPath {
    param(
        [string]$ExplicitPath,
        [string]$ToolName,
        [string[]]$FallbackDirs
    )

    if (-not [string]::IsNullOrWhiteSpace($ExplicitPath)) {
        return $ExplicitPath
    }

    $cmd = Get-Command $ToolName -ErrorAction SilentlyContinue
    if ($null -ne $cmd) {
        return $cmd.Source
    }

    foreach ($dir in $FallbackDirs) {
        if (-not [string]::IsNullOrWhiteSpace($dir)) {
            $candidate = Join-Path $dir "$ToolName.exe"
            if (Test-Path $candidate) {
                return $candidate
            }
        }
    }

    return ''
}

function Assert-OptionalFileExists {
    param(
        [string]$FilePath,
        [string]$ParameterName
    )

    if (-not [string]::IsNullOrWhiteSpace($FilePath) -and -not (Test-Path $FilePath)) {
        throw "File specified for -$ParameterName was not found: '$FilePath'."
    }
}

$repoRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($Project)) {
    $Project = Join-Path $repoRoot 'samples\HelloPsp\HelloPsp.csproj'
}

if (-not (Test-Path $Project)) {
    throw "Project file was not found: '$Project'."
}

Assert-OptionalFileExists -FilePath $Bitcode -ParameterName 'Bitcode'
Assert-OptionalFileExists -FilePath $NativeSource -ParameterName 'NativeSource'
Assert-OptionalFileExists -FilePath $IlcPath -ParameterName 'IlcPath'
Assert-OptionalFileExists -FilePath $CompilerRt -ParameterName 'CompilerRt'
Assert-OptionalFileExists -FilePath $VfpuLib -ParameterName 'VfpuLib'
Assert-OptionalFileExists -FilePath $Icon0 -ParameterName 'Icon0'
Assert-OptionalFileExists -FilePath $Pic1 -ParameterName 'Pic1'

$llvmDirs = @(
    (Join-Path $env:ProgramFiles 'LLVM\bin'),
    (Join-Path ${env:ProgramFiles(x86)} 'LLVM\bin')
)
$zigDirs = @(
    (Join-Path $env:LOCALAPPDATA 'Microsoft\WinGet\Links')
)

$resolvedClang = Resolve-ToolPath -ExplicitPath $ClangPath -ToolName 'clang' -FallbackDirs $llvmDirs
$resolvedClangSubcommand = ''
$resolvedTargetTriple = ''
$resolvedLld = Resolve-ToolPath -ExplicitPath $LldPath -ToolName 'ld.lld' -FallbackDirs $llvmDirs

function Test-ClangSupportsMipsel {
    param([string]$ClangExe)
    if ([string]::IsNullOrWhiteSpace($ClangExe) -or -not (Test-Path $ClangExe)) {
        return $false
    }
    $targets = & $ClangExe --print-targets 2>$null | Out-String
    return $targets -match '\bmipsel\b'
}

if ([string]::IsNullOrWhiteSpace($ClangPath) -and -not (Test-ClangSupportsMipsel -ClangExe $resolvedClang)) {
    $resolvedZig = Resolve-ToolPath -ExplicitPath '' -ToolName 'zig' -FallbackDirs $zigDirs
    if (-not [string]::IsNullOrWhiteSpace($resolvedZig)) {
        $resolvedClang = $resolvedZig
        $resolvedClangSubcommand = 'cc'
        $resolvedTargetTriple = 'mipsel-freestanding-eabi'
    }
}

if (-not $DryRun) {
    if ([string]::IsNullOrWhiteSpace($resolvedClang) -or [string]::IsNullOrWhiteSpace($resolvedLld)) {
        throw 'MIPS32 LLVM compiler (clang with mipsel target or zig) and ld.lld were not found. Run .\scripts\setup.ps1 or pass -ClangPath and -LldPath.'
    }
    if ([string]::IsNullOrWhiteSpace($resolvedClangSubcommand) -and -not (Test-ClangSupportsMipsel -ClangExe $resolvedClang)) {
        throw "Found clang at '$resolvedClang', but it was built without the 'mipsel' LLVM target. Install Zig (.\scripts\setup.ps1) or pass a mipsel-enabled clang via -ClangPath."
    }
}

$verb = if ($Run) { 'run' } else { 'build' }
$dotnetArgs = [System.Collections.Generic.List[string]]::new()
$dotnetArgs.Add($verb)
if ($Run) {
    $dotnetArgs.Add('--project')
}
$dotnetArgs.Add($Project)
$dotnetArgs.Add('-c')
$dotnetArgs.Add($Configuration)
$dotnetArgs.Add('-p:ZeroTarget=psp')

if (-not [string]::IsNullOrWhiteSpace($resolvedClang)) {
    $dotnetArgs.Add("-p:ZeroPspClangPath=$resolvedClang")
}
if (-not [string]::IsNullOrWhiteSpace($resolvedClangSubcommand)) {
    $dotnetArgs.Add("-p:ZeroPspClangSubcommand=$resolvedClangSubcommand")
}
if (-not [string]::IsNullOrWhiteSpace($resolvedTargetTriple)) {
    $dotnetArgs.Add("-p:ZeroPspTargetTriple=$resolvedTargetTriple")
}
if (-not [string]::IsNullOrWhiteSpace($resolvedLld)) {
    $dotnetArgs.Add("-p:ZeroPspLldPath=$resolvedLld")
}
if (-not [string]::IsNullOrWhiteSpace($Bitcode)) {
    $dotnetArgs.Add("-p:ZeroPspLlvmBitcode=$Bitcode")
}
if (-not [string]::IsNullOrWhiteSpace($NativeSource)) {
    $dotnetArgs.Add("-p:ZeroPspNativeSource=$NativeSource")
}
$resolvedIlc = $IlcPath
if ([string]::IsNullOrWhiteSpace($resolvedIlc) -and [string]::IsNullOrWhiteSpace($Bitcode) -and [string]::IsNullOrWhiteSpace($NativeSource)) {
    $defaultIlc = Join-Path $env:LOCALAPPDATA 'Programs\ZeroPsp\ilc-10.0.0-rc.1.26357.1\tools\ilc.exe'
    if (Test-Path $defaultIlc) {
        $resolvedIlc = $defaultIlc
    }
}
if (-not [string]::IsNullOrWhiteSpace($resolvedIlc)) {
    $dotnetArgs.Add("-p:ZeroPspIlcPath=$resolvedIlc")
}
if ($AllowEmptyApp) {
    $dotnetArgs.Add('-p:ZeroPspAllowEmptyApp=true')
}
$resolvedCompilerRt = $CompilerRt
if ([string]::IsNullOrWhiteSpace($resolvedCompilerRt)) {
    $defaultCompilerRt = Join-Path $env:LOCALAPPDATA 'Programs\ZeroPsp\lib\mipsel\libcompiler_rt.a'
    if (Test-Path $defaultCompilerRt) {
        $resolvedCompilerRt = $defaultCompilerRt
    }
    else {
        Write-Warning "mipsel libcompiler_rt.a was not found at '$defaultCompilerRt'. Apps that use floating point or 64-bit division will fail to link with undefined symbols such as __addsf3 or __udivdi3. Run .\scripts\setup.ps1 to build it, or pass -CompilerRt."
    }
}
if (-not [string]::IsNullOrWhiteSpace($resolvedCompilerRt)) {
    $dotnetArgs.Add("-p:ZeroPspCompilerRtPath=$resolvedCompilerRt")
}
if (-not [string]::IsNullOrWhiteSpace($VfpuLib)) {
    $dotnetArgs.Add("-p:ZeroPspVfpuLibPath=$VfpuLib")
}
if ($EnableVfpu) {
    $dotnetArgs.Add('-p:ZeroPspEnableVfpu=true')
}
if (-not [string]::IsNullOrWhiteSpace($Title)) {
    $dotnetArgs.Add("-p:ZeroPspTitle=$Title")
}
if (-not [string]::IsNullOrWhiteSpace($DiscId)) {
    $dotnetArgs.Add("-p:ZeroPspDiscId=$DiscId")
}
if (-not [string]::IsNullOrWhiteSpace($Icon0)) {
    $dotnetArgs.Add("-p:ZeroPspIcon0Path=$Icon0")
}
if (-not [string]::IsNullOrWhiteSpace($Pic1)) {
    $dotnetArgs.Add("-p:ZeroPspPic1Path=$Pic1")
}
$resolvedPpsspp = $PpssppPath
if ($Run -and [string]::IsNullOrWhiteSpace($resolvedPpsspp)) {
    $ppssppDirs = @(
        (Join-Path $env:LOCALAPPDATA 'Programs\PPSSPP'),
        (Join-Path $env:ProgramFiles 'PPSSPP')
    )
    foreach ($tool in @('PPSSPPHeadless', 'PPSSPPWindows64', 'PPSSPPWindows')) {
        $candidate = Resolve-ToolPath -ExplicitPath '' -ToolName $tool -FallbackDirs $ppssppDirs
        if (-not [string]::IsNullOrWhiteSpace($candidate)) {
            $resolvedPpsspp = $candidate
            break
        }
    }
}
if (-not [string]::IsNullOrWhiteSpace($resolvedPpsspp)) {
    $dotnetArgs.Add("-p:ZeroPspPpssppPath=$resolvedPpsspp")
}

$formattedCommand = 'dotnet ' + (($dotnetArgs | ForEach-Object { if ($_ -match '\s') { "`"$_`"" } else { $_ } }) -join ' ')
Write-Host "==> $formattedCommand" -ForegroundColor Cyan

if ($DryRun) {
    exit 0
}

& dotnet @dotnetArgs
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$projectDir = Split-Path -Parent (Resolve-Path $Project)
$ebootPath = Join-Path $projectDir "bin\$Configuration\net11.0\psp\EBOOT.PBP"
if (Test-Path $ebootPath) {
    Write-Host "Built PSP package: $ebootPath" -ForegroundColor Green
}
