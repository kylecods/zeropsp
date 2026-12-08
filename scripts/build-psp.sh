#!/usr/bin/env bash
set -euo pipefail

# Builds (and optionally runs) a ZeroPsp.Sdk C# project into a PSP EBOOT.PBP.

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"

PROJECT="${REPO_ROOT}/samples/HelloPsp/HelloPsp.csproj"
CONFIGURATION="Release"
BITCODE=""
NATIVE_SOURCE=""
ILC_PATH=""
ALLOW_EMPTY_APP=0
COMPILER_RT=""
VFPU_LIB=""
ENABLE_VFPU=0
TITLE=""
DISC_ID=""
ICON0=""
PIC1=""
CLANG_PATH=""
LLD_PATH=""
PPSSPP_PATH=""
RUN_AFTER_BUILD=0
DRY_RUN=0

usage() {
    cat <<'EOF'
Usage: ./scripts/build-psp.sh [options]

Options:
  -p, --project <path>        Path to .csproj (default: samples/HelloPsp/HelloPsp.csproj)
  -c, --configuration <cfg>   Release or Debug (default: Release)
      --bitcode <path>        Path to LLVM bitcode (.bc) emitted by Zero C# / NativeAOT-LLVM
      --native-source <path>  Path to a native C/LLVM-IR/MIPS source file defining Program_Main
      --ilc <path>            Path to NativeAOT-LLVM ilc binary for automatic C# -> .bc compilation
      --allow-empty-app       Allow building a crt0-only stub without application bitcode/source
      --compiler-rt <path>    Path to mipsel libcompiler_rt.a
      --vfpu-lib <path>       Path to pre-assembled libvfpu.a
      --enable-vfpu           Assemble vfpu_math.s directly (requires VFPU-capable assembler)
      --title <text>          PARAM.SFO title override
      --disc-id <id>          PARAM.SFO DISC_ID override (default: UCJS10041)
      --icon0 <path>          Path to ICON0.PNG (144x80)
      --pic1 <path>           Path to PIC1.PNG (480x272)
      --clang <path>          Explicit path to clang
      --lld <path>            Explicit path to ld.lld
      --ppsspp <path>         Explicit path to PPSSPP / PPSSPPHeadless (used with --run)
      --run                   Launch the built EBOOT.PBP in PPSSPP after building
      --dry-run               Print the exact dotnet command without executing it
  -h, --help                  Show this help message
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        -p|--project) PROJECT="$2"; shift 2 ;;
        -c|--configuration) CONFIGURATION="$2"; shift 2 ;;
        --bitcode) BITCODE="$2"; shift 2 ;;
        --native-source) NATIVE_SOURCE="$2"; shift 2 ;;
        --ilc) ILC_PATH="$2"; shift 2 ;;
        --allow-empty-app) ALLOW_EMPTY_APP=1; shift ;;
        --compiler-rt) COMPILER_RT="$2"; shift 2 ;;
        --vfpu-lib) VFPU_LIB="$2"; shift 2 ;;
        --enable-vfpu) ENABLE_VFPU=1; shift ;;
        --title) TITLE="$2"; shift 2 ;;
        --disc-id) DISC_ID="$2"; shift 2 ;;
        --icon0) ICON0="$2"; shift 2 ;;
        --pic1) PIC1="$2"; shift 2 ;;
        --clang) CLANG_PATH="$2"; shift 2 ;;
        --lld) LLD_PATH="$2"; shift 2 ;;
        --ppsspp) PPSSPP_PATH="$2"; shift 2 ;;
        --run) RUN_AFTER_BUILD=1; shift ;;
        --dry-run) DRY_RUN=1; shift ;;
        -h|--help) usage; exit 0 ;;
        *) echo "Error: Unknown option '$1'" >&2; usage >&2; exit 1 ;;
    esac
done

if [[ "${CONFIGURATION}" != "Release" && "${CONFIGURATION}" != "Debug" ]]; then
    echo "Error: --configuration must be 'Release' or 'Debug' (got '${CONFIGURATION}')." >&2
    exit 1
fi

if [[ ! -f "${PROJECT}" ]]; then
    echo "Error: Project file was not found: '${PROJECT}'." >&2
    exit 1
fi

check_optional_file() {
    local path="$1"
    local name="$2"
    if [[ -n "${path}" && ! -f "${path}" ]]; then
        echo "Error: File specified for ${name} was not found: '${path}'." >&2
        exit 1
    fi
}

check_optional_file "${BITCODE}" "--bitcode"
check_optional_file "${NATIVE_SOURCE}" "--native-source"
check_optional_file "${ILC_PATH}" "--ilc"
check_optional_file "${COMPILER_RT}" "--compiler-rt"
check_optional_file "${VFPU_LIB}" "--vfpu-lib"
check_optional_file "${ICON0}" "--icon0"
check_optional_file "${PIC1}" "--pic1"

OS_NAME="$(uname -s)"
CLANG_SUBCOMMAND=""
TARGET_TRIPLE=""
CLANG_EXPLICIT=0
if [[ -n "${CLANG_PATH}" ]]; then
    CLANG_EXPLICIT=1
fi

if [[ "${OS_NAME}" == "Darwin" ]]; then
    # Apple clang has no MIPS backend, and Homebrew ships ld.lld in its own 'lld' formula,
    # so clang and ld.lld are located independently of each other.
    for prefix in /opt/homebrew/opt /usr/local/opt; do
        if [[ -z "${CLANG_PATH}" && -x "${prefix}/llvm/bin/clang" ]]; then
            CLANG_PATH="${prefix}/llvm/bin/clang"
        fi
        for lld_dir in "${prefix}/lld/bin" "${prefix}/llvm/bin"; do
            if [[ -z "${LLD_PATH}" && -x "${lld_dir}/ld.lld" ]]; then
                LLD_PATH="${lld_dir}/ld.lld"
            fi
        done
    done
fi

if [[ -z "${CLANG_PATH}" ]] && command -v clang >/dev/null 2>&1; then
    CLANG_PATH="$(command -v clang)"
fi
if [[ -z "${LLD_PATH}" ]] && command -v ld.lld >/dev/null 2>&1; then
    LLD_PATH="$(command -v ld.lld)"
fi

clang_supports_mipsel() {
    local clang_exe="$1"
    local targets=""
    if [[ -z "${clang_exe}" ]]; then
        return 1
    fi
    targets="$("${clang_exe}" --print-targets 2>/dev/null || true)"
    grep -qw 'mipsel' <<<"${targets}"
}

# A clang without the mipsel target (Apple clang, some distro builds) cannot compile for the PSP;
# fall back to Zig, whose bundled clang frontend supports every LLVM target.
if [[ ${CLANG_EXPLICIT} -eq 0 ]] && ! clang_supports_mipsel "${CLANG_PATH}"; then
    if command -v zig >/dev/null 2>&1; then
        CLANG_PATH="$(command -v zig)"
        CLANG_SUBCOMMAND="cc"
        TARGET_TRIPLE="mipsel-freestanding-eabi"
    fi
fi

if [[ ${DRY_RUN} -eq 0 ]]; then
    if [[ -z "${CLANG_PATH}" || -z "${LLD_PATH}" ]]; then
        echo "Error: MIPS32 LLVM compiler (clang with the mipsel target, or zig) and ld.lld were not found. Run ./scripts/setup.sh or pass --clang and --lld." >&2
        exit 1
    fi
    if [[ -z "${CLANG_SUBCOMMAND}" ]] && ! clang_supports_mipsel "${CLANG_PATH}"; then
        echo "Error: Found clang at '${CLANG_PATH}', but it was built without the 'mipsel' LLVM target. Install Zig (./scripts/setup.sh) or pass a mipsel-enabled clang via --clang." >&2
        exit 1
    fi
fi

# The default libcompiler_rt.a is built by setup.sh with Zig's soft-float mipsel ABI, so it is only
# picked up automatically when Zig is also the compiler; other compilers need an explicit --compiler-rt.
if [[ -z "${COMPILER_RT}" && -n "${CLANG_SUBCOMMAND}" ]]; then
    DEFAULT_COMPILER_RT="${HOME}/.local/share/zeropsp/lib/mipsel/libcompiler_rt.a"
    if [[ -f "${DEFAULT_COMPILER_RT}" ]]; then
        COMPILER_RT="${DEFAULT_COMPILER_RT}"
    else
        echo "Warning: mipsel libcompiler_rt.a was not found at '${DEFAULT_COMPILER_RT}'. Apps that use floating point or 64-bit division will fail to link with undefined symbols such as __addsf3 or __udivdi3. Run ./scripts/setup.sh to build it, or pass --compiler-rt." >&2
    fi
fi

if [[ ${RUN_AFTER_BUILD} -eq 1 && -z "${PPSSPP_PATH}" ]]; then
    for ppsspp_bin in PPSSPPHeadless PPSSPPSDL ppsspp; do
        if command -v "${ppsspp_bin}" >/dev/null 2>&1; then
            PPSSPP_PATH="$(command -v "${ppsspp_bin}")"
            break
        fi
    done

    if [[ -z "${PPSSPP_PATH}" && "${OS_NAME}" == "Darwin" ]]; then
        for app_dir in /Applications/PPSSPP*.app; do
            for candidate in "${app_dir}/Contents/MacOS/"*; do
                if [[ -f "${candidate}" && -x "${candidate}" ]]; then
                    PPSSPP_PATH="${candidate}"
                    break 2
                fi
            done
        done
    fi
fi

DOTNET_ARGS=()
if [[ ${RUN_AFTER_BUILD} -eq 1 ]]; then
    DOTNET_ARGS+=(run --project "${PROJECT}")
else
    DOTNET_ARGS+=(build "${PROJECT}")
fi

DOTNET_ARGS+=(-c "${CONFIGURATION}" -p:ZeroTarget=psp)

[[ -n "${CLANG_PATH}" ]] && DOTNET_ARGS+=("-p:ZeroPspClangPath=${CLANG_PATH}")
[[ -n "${CLANG_SUBCOMMAND}" ]] && DOTNET_ARGS+=("-p:ZeroPspClangSubcommand=${CLANG_SUBCOMMAND}")
[[ -n "${TARGET_TRIPLE}" ]] && DOTNET_ARGS+=("-p:ZeroPspTargetTriple=${TARGET_TRIPLE}")
[[ -n "${LLD_PATH}" ]] && DOTNET_ARGS+=("-p:ZeroPspLldPath=${LLD_PATH}")
if [[ -z "${ILC_PATH}" && -z "${BITCODE}" && -z "${NATIVE_SOURCE}" ]]; then
    DEFAULT_ILC="${HOME}/.local/share/zeropsp/ilc-10.0.0-rc.1.26357.1/tools/ilc"
    if [[ -x "${DEFAULT_ILC}" ]]; then
        ILC_PATH="${DEFAULT_ILC}"
    fi
fi

[[ -n "${BITCODE}" ]] && DOTNET_ARGS+=("-p:ZeroPspLlvmBitcode=${BITCODE}")
[[ -n "${NATIVE_SOURCE}" ]] && DOTNET_ARGS+=("-p:ZeroPspNativeSource=${NATIVE_SOURCE}")
[[ -n "${ILC_PATH}" ]] && DOTNET_ARGS+=("-p:ZeroPspIlcPath=${ILC_PATH}")
[[ ${ALLOW_EMPTY_APP} -eq 1 ]] && DOTNET_ARGS+=("-p:ZeroPspAllowEmptyApp=true")
[[ -n "${COMPILER_RT}" ]] && DOTNET_ARGS+=("-p:ZeroPspCompilerRtPath=${COMPILER_RT}")
[[ -n "${VFPU_LIB}" ]] && DOTNET_ARGS+=("-p:ZeroPspVfpuLibPath=${VFPU_LIB}")
[[ ${ENABLE_VFPU} -eq 1 ]] && DOTNET_ARGS+=("-p:ZeroPspEnableVfpu=true")
[[ -n "${TITLE}" ]] && DOTNET_ARGS+=("-p:ZeroPspTitle=${TITLE}")
[[ -n "${DISC_ID}" ]] && DOTNET_ARGS+=("-p:ZeroPspDiscId=${DISC_ID}")
[[ -n "${ICON0}" ]] && DOTNET_ARGS+=("-p:ZeroPspIcon0Path=${ICON0}")
[[ -n "${PIC1}" ]] && DOTNET_ARGS+=("-p:ZeroPspPic1Path=${PIC1}")
[[ -n "${PPSSPP_PATH}" ]] && DOTNET_ARGS+=("-p:ZeroPspPpssppPath=${PPSSPP_PATH}")

printf '==> dotnet'
for arg in "${DOTNET_ARGS[@]}"; do
    printf ' %q' "${arg}"
done
printf '\n'

if [[ ${DRY_RUN} -eq 1 ]]; then
    exit 0
fi

dotnet "${DOTNET_ARGS[@]}"

PROJECT_DIR="$(cd "$(dirname "${PROJECT}")" && pwd)"
EBOOT_PATH="${PROJECT_DIR}/bin/${CONFIGURATION}/net11.0/psp/EBOOT.PBP"
if [[ -f "${EBOOT_PATH}" ]]; then
    echo "Built PSP package: ${EBOOT_PATH}"
fi
