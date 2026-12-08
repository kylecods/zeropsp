#!/usr/bin/env bash
set -euo pipefail

# ZeroPsp.Sdk Environment Setup for Linux and macOS
# Checks and installs .NET 11 SDK, LLVM (clang + ld.lld), Zig when clang cannot target mipsel,
# NativeAOT-LLVM ilc (Linux), the mipsel libcompiler_rt.a, optional PPSSPP,
# and the local 'dotnet new zeropsp' project template.

CHECK_ONLY=0
SKIP_PPSSPP=0
SKIP_TEMPLATE=0

usage() {
    cat <<'EOF'
Usage: ./scripts/setup.sh [options]

Options:
  --check-only     Report installed/missing prerequisites without installing anything.
  --skip-ppsspp    Skip checking and installing PPSSPP.
  --skip-template  Skip installing the local 'zeropsp' dotnet new template.
  -h, --help       Show this help message.
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --check-only)
            CHECK_ONLY=1
            shift
            ;;
        --skip-ppsspp)
            SKIP_PPSSPP=1
            shift
            ;;
        --skip-template)
            SKIP_TEMPLATE=1
            shift
            ;;
        -h|--help)
            usage
            exit 0
            ;;
        *)
            echo "Error: Unknown option '$1'" >&2
            usage >&2
            exit 1
            ;;
    esac
done

OS_NAME="$(uname -s)"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "${SCRIPT_DIR}/.." && pwd)"
TEMPLATE_DIR="${REPO_ROOT}/templates/zeropsp"

MISSING=()

step() {
    printf '\n==> %s\n' "$1"
}

ok() {
    printf '  [OK]      %s\n' "$1"
}

missing_item() {
    printf '  [MISSING] %s\n' "$1"
    MISSING+=("$1")
}

warn() {
    printf '  [WARN]    %s\n' "$1"
}

has_cmd() {
    command -v "$1" >/dev/null 2>&1
}

has_dotnet11() {
    if ! has_cmd dotnet; then
        return 1
    fi
    dotnet --list-sdks 2>/dev/null | grep -qE '^11\.'
}

# Prints the Homebrew directory containing the given tool. Homebrew ships clang in the 'llvm'
# formula and ld.lld in the separate 'lld' formula, so each tool is located on its own.
find_macos_tool_dir() {
    local tool="$1"
    for dir in /opt/homebrew/opt/llvm/bin /opt/homebrew/opt/lld/bin /usr/local/opt/llvm/bin /usr/local/opt/lld/bin; do
        if [[ -x "${dir}/${tool}" ]]; then
            printf '%s\n' "${dir}"
            return 0
        fi
    done
    return 1
}

# Puts Homebrew's clang and ld.lld ahead of Apple clang, which has no ld.lld and no MIPS backend.
add_macos_llvm_to_path() {
    local tool_dir=""
    local found=1
    for tool in ld.lld clang; do
        if tool_dir="$(find_macos_tool_dir "${tool}")"; then
            export PATH="${tool_dir}:${PATH}"
        else
            found=0
        fi
    done
    [[ ${found} -eq 1 ]]
}

has_llvm() {
    if [[ "${OS_NAME}" == "Darwin" ]]; then
        if add_macos_llvm_to_path; then
            return 0
        fi
    fi

    has_cmd clang && has_cmd ld.lld
}

clang_supports_mipsel() {
    local targets=""
    if ! has_cmd clang; then
        return 1
    fi
    targets="$(clang --print-targets 2>/dev/null || true)"
    grep -qw 'mipsel' <<<"${targets}"
}

# Prints the NativeAOT-LLVM runtime identifier for this host; no package is published for macOS.
ilc_runtime_id() {
    if [[ "${OS_NAME}" != "Linux" ]]; then
        return 1
    fi

    case "$(uname -m)" in
        x86_64|amd64) printf 'linux-x64\n' ;;
        aarch64|arm64) printf 'linux-arm64\n' ;;
        *) return 1 ;;
    esac
}

has_ppsspp() {
    for bin in PPSSPPHeadless ppsspp PPSSPPSDL; do
        if has_cmd "${bin}"; then
            return 0
        fi
    done

    if [[ "${OS_NAME}" == "Darwin" && -d "/Applications/PPSSPP.app" ]]; then
        return 0
    fi

    return 1
}

install_dotnet11() {
    if [[ "${OS_NAME}" == "Darwin" ]] && has_cmd brew; then
        echo "  Installing .NET 11 SDK via dotnet-install.sh (channel 11.0)..."
    else
        echo "  Installing .NET 11 SDK via dotnet-install.sh (channel 11.0)..."
    fi

    local installer
    installer="$(mktemp)"
    trap 'rm -f "${installer}"' RETURN

    if has_cmd curl; then
        curl -fsSL https://dot.net/v1/dotnet-install.sh -o "${installer}"
    elif has_cmd wget; then
        wget -qO "${installer}" https://dot.net/v1/dotnet-install.sh
    else
        echo "Error: Neither curl nor wget is installed." >&2
        exit 1
    fi

    chmod +x "${installer}"
    "${installer}" --channel 11.0
    export PATH="${HOME}/.dotnet:${PATH}"
    warn "Ensure '${HOME}/.dotnet' is added to your shell PATH."
}

install_llvm() {
    if [[ "${OS_NAME}" == "Darwin" ]]; then
        if ! has_cmd brew; then
            echo "Error: Homebrew is required to install LLVM on macOS (https://brew.sh/)." >&2
            exit 1
        fi
        echo "  Installing llvm and lld via Homebrew..."
        brew install llvm lld
        if add_macos_llvm_to_path; then
            warn "Homebrew LLVM is not on your default PATH; build-psp.sh locates it automatically (or pass --clang / --lld)."
        fi
        return
    fi

    if has_cmd apt-get; then
        echo "  Installing clang and lld via apt-get..."
        sudo apt-get update
        sudo apt-get install -y clang lld
    elif has_cmd dnf; then
        echo "  Installing clang and lld via dnf..."
        sudo dnf install -y clang lld
    elif has_cmd pacman; then
        echo "  Installing clang and lld via pacman..."
        sudo pacman -Sy --noconfirm clang lld
    elif has_cmd zypper; then
        echo "  Installing clang and lld via zypper..."
        sudo zypper install -y clang lld
    else
        echo "Error: No supported package manager (apt-get, dnf, pacman, zypper) found. Install LLVM clang and lld manually." >&2
        exit 1
    fi
}

install_zig() {
    if [[ "${OS_NAME}" == "Darwin" ]] && has_cmd brew; then
        echo "  Installing zig via Homebrew..."
        brew install zig || warn "Homebrew install of zig failed; download Zig from https://ziglang.org/download/."
    elif has_cmd pacman; then
        echo "  Installing zig via pacman..."
        sudo pacman -Sy --noconfirm zig || warn "zig package unavailable; download Zig from https://ziglang.org/download/."
    elif has_cmd snap; then
        echo "  Installing zig via snap..."
        sudo snap install zig --classic --beta || warn "snap install of zig failed; download Zig from https://ziglang.org/download/."
    else
        warn "Could not install Zig automatically. Download it from https://ziglang.org/download/ and add it to PATH."
    fi
}

install_ilc() {
    local rid="$1"
    local pkg_id="runtime.${rid}.microsoft.dotnet.ilcompiler.llvm"
    local url="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/flat2/${pkg_id}/${ILC_VERSION}/${pkg_id}.${ILC_VERSION}.nupkg"
    local archive=""
    archive="$(mktemp)"

    echo "  Downloading NativeAOT-LLVM ${ILC_VERSION} (${rid})..."
    if has_cmd curl; then
        curl -fsSL "${url}" -o "${archive}"
    elif has_cmd wget; then
        wget -qO "${archive}" "${url}"
    else
        rm -f "${archive}"
        warn "Neither curl nor wget is installed; NativeAOT-LLVM ilc was not downloaded."
        return
    fi

    mkdir -p "${ILC_DIR}"
    if has_cmd unzip; then
        unzip -qo "${archive}" -d "${ILC_DIR}"
    elif has_cmd python3; then
        python3 -m zipfile -e "${archive}" "${ILC_DIR}"
    else
        rm -f "${archive}"
        warn "Neither unzip nor python3 is installed; NativeAOT-LLVM ilc was not extracted."
        return
    fi
    rm -f "${archive}"

    if [[ -f "${ILC_BIN}" ]]; then
        # The package stores the compiler without the executable bit.
        chmod +x "${ILC_BIN}"
        ok "ilc    => ${ILC_BIN}"
    else
        warn "Extracted NativeAOT-LLVM package did not contain expected '${ILC_BIN}'."
    fi
}

install_compiler_rt() {
    local zig_env=""
    local zig_lib_dir=""
    zig_env="$(zig env 2>/dev/null || true)"
    # 'zig env' prints ZON (.lib_dir = "...") on current releases and JSON ("lib_dir": "...") on older ones.
    zig_lib_dir="$(sed -n 's/.*lib_dir"\{0,1\}[[:space:]]*[=:][[:space:]]*"\([^"]*\)".*/\1/p' <<<"${zig_env}")"
    zig_lib_dir="${zig_lib_dir%%$'\n'*}"

    if [[ -z "${zig_lib_dir}" || ! -f "${zig_lib_dir}/compiler_rt.zig" ]]; then
        warn "Could not locate compiler_rt.zig from 'zig env'; libcompiler_rt.a was not built."
        return
    fi

    mkdir -p "$(dirname "${COMPILER_RT_PATH}")"
    echo "  Building mipsel libcompiler_rt.a via zig..."
    # 'zig build-lib' cannot pass LLVM backend options, and the MIPS backend follows every div/divu with a 'teq'
    # divide-by-zero trap by default. The Allegrex has no trap instructions, so compiler_rt is emitted as optimized
    # bitcode and lowered by 'zig cc -mno-check-zero-division' with the same flags as app code.
    # Per-function sections let 'ld.lld --gc-sections' drop the helpers an app does not call.
    local rt_work=""
    rt_work="$(mktemp -d)"
    if (cd "${rt_work}" \
            && zig build-lib "${zig_lib_dir}/compiler_rt.zig" -target mipsel-freestanding-eabi -mcpu=mips2 -OReleaseSmall -fno-emit-bin "-femit-llvm-bc=${rt_work}/compiler_rt.bc" \
            && zig cc -target mipsel-freestanding-eabi -mabi=32 -mcpu=mips2 -msingle-float -fno-pic -mno-abicalls -G0 -mno-gpopt -mno-check-zero-division -Os -ffunction-sections -fdata-sections -Wno-override-module -c "${rt_work}/compiler_rt.bc" -o "${rt_work}/compiler_rt.o" \
            && rm -f "${COMPILER_RT_PATH}" "${COMPILER_RT_STAMP_PATH}" \
            && zig ar rcs "${COMPILER_RT_PATH}" "${rt_work}/compiler_rt.o") && [[ -f "${COMPILER_RT_PATH}" ]]; then
        printf '%s' "${COMPILER_RT_RECIPE}" > "${COMPILER_RT_STAMP_PATH}"
        ok "compiler_rt => ${COMPILER_RT_PATH}"
    else
        warn "zig did not produce '${COMPILER_RT_PATH}'; see the zig output above."
    fi
    rm -rf "${rt_work}"
}

install_ppsspp() {
    if [[ "${OS_NAME}" == "Darwin" ]]; then
        if has_cmd brew; then
            echo "  Installing PPSSPP via Homebrew..."
            brew install --cask ppsspp || warn "Homebrew cask ppsspp failed; download PPSSPP from https://www.ppsspp.org/download/."
        else
            warn "Homebrew not found; download PPSSPP from https://www.ppsspp.org/download/."
        fi
        return
    fi

    if has_cmd apt-get; then
        echo "  Installing ppsspp via apt-get..."
        sudo apt-get install -y ppsspp || warn "ppsspp package unavailable; install via Flatpak or https://www.ppsspp.org/download/."
    elif has_cmd dnf; then
        echo "  Installing ppsspp via dnf..."
        sudo dnf install -y ppsspp || warn "ppsspp package unavailable; install via Flatpak or https://www.ppsspp.org/download/."
    elif has_cmd pacman; then
        echo "  Installing ppsspp via pacman..."
        sudo pacman -Sy --noconfirm ppsspp || warn "ppsspp package unavailable; install manually from https://www.ppsspp.org/download/."
    elif has_cmd flatpak; then
        echo "  Installing PPSSPP via flatpak..."
        flatpak install -y flathub org.ppsspp.PPSSPP || warn "Flatpak install failed; download from https://www.ppsspp.org/download/."
    else
        warn "Could not install PPSSPP automatically. Download it from https://www.ppsspp.org/download/."
    fi
}

echo "ZeroPsp.Sdk Environment Setup (${OS_NAME})"

step "Checking .NET 11 SDK"
if has_dotnet11; then
    ok ".NET SDK $(dotnet --version)"
else
    missing_item ".NET 11 SDK"
    if [[ ${CHECK_ONLY} -eq 0 ]]; then
        install_dotnet11
    fi
fi

step "Checking LLVM (clang & ld.lld)"
if has_llvm; then
    ok "clang  => $(command -v clang)"
    ok "ld.lld => $(command -v ld.lld)"
else
    missing_item "LLVM (clang + ld.lld)"
    if [[ ${CHECK_ONLY} -eq 0 ]]; then
        install_llvm
    fi
fi

# build-psp.sh compiles with Zig's bundled clang frontend whenever clang cannot target mipsel.
USES_ZIG=0
if ! clang_supports_mipsel; then
    USES_ZIG=1
    step "Checking Zig (mipsel LLVM frontend; the available clang cannot target mipsel)"
    if has_cmd zig; then
        ok "zig    => $(command -v zig)"
    else
        missing_item "Zig (mipsel LLVM frontend)"
        if [[ ${CHECK_ONLY} -eq 0 ]]; then
            install_zig
        fi
    fi
fi

ILC_VERSION="10.0.0-rc.1.26357.1"
ZEROPSP_DATA_DIR="${HOME}/.local/share/zeropsp"
ILC_DIR="${ZEROPSP_DATA_DIR}/ilc-${ILC_VERSION}"
ILC_BIN="${ILC_DIR}/tools/ilc"

step "Checking NativeAOT-LLVM (ilc for C# -> LLVM bitcode)"
if [[ -x "${ILC_BIN}" ]]; then
    ok "ilc    => ${ILC_BIN}"
elif ILC_RID="$(ilc_runtime_id)"; then
    missing_item "NativeAOT-LLVM ilc (${ILC_VERSION})"
    if [[ ${CHECK_ONLY} -eq 0 ]]; then
        install_ilc "${ILC_RID}"
    fi
else
    warn "No NativeAOT-LLVM ilc package is published for ${OS_NAME} $(uname -m); pass --ilc, --bitcode or --native-source to build-psp.sh."
fi

# The library is built for Zig's soft-float mipsel ABI, so it only matches objects compiled by Zig.
if [[ ${USES_ZIG} -eq 1 ]]; then
    COMPILER_RT_PATH="${ZEROPSP_DATA_DIR}/lib/mipsel/libcompiler_rt.a"
    # The stamp records how the archive was built; change the recipe text whenever the build steps change so that
    # re-running setup replaces archives built by an older recipe.
    COMPILER_RT_STAMP_PATH="${COMPILER_RT_PATH}.recipe"
    COMPILER_RT_RECIPE="zig-bitcode+cc -mno-check-zero-division v2"
    step "Checking mipsel libcompiler_rt.a (64-bit / soft-float runtime)"
    compiler_rt_stamp=""
    if [[ -f "${COMPILER_RT_STAMP_PATH}" ]]; then
        compiler_rt_stamp="$(<"${COMPILER_RT_STAMP_PATH}")"
    fi
    if [[ -f "${COMPILER_RT_PATH}" && "${compiler_rt_stamp}" == "${COMPILER_RT_RECIPE}" ]]; then
        ok "compiler_rt => ${COMPILER_RT_PATH}"
    else
        if [[ -f "${COMPILER_RT_PATH}" ]]; then
            missing_item "up-to-date mipsel libcompiler_rt.a (the existing archive was built by an older recipe that emits MIPS trap instructions the Allegrex cannot execute)"
        else
            missing_item "mipsel libcompiler_rt.a"
        fi
        if [[ ${CHECK_ONLY} -eq 0 ]]; then
            if has_cmd zig; then
                install_compiler_rt
            else
                warn "Zig was not found, so libcompiler_rt.a was not built. Re-run this script after installing Zig; apps using 64-bit division or floating point will not link without it."
            fi
        fi
    fi
fi

if [[ ${SKIP_PPSSPP} -eq 0 ]]; then
    step "Checking PPSSPP (optional emulator)"
    if has_ppsspp; then
        ok "PPSSPP found"
    else
        missing_item "PPSSPP / PPSSPPHeadless"
        if [[ ${CHECK_ONLY} -eq 0 ]]; then
            install_ppsspp
        fi
    fi
fi

if [[ ${SKIP_TEMPLATE} -eq 0 && -d "${TEMPLATE_DIR}" ]]; then
    step "Checking dotnet new zeropsp template"
    if has_dotnet11; then
        if dotnet new list zeropsp 2>/dev/null | grep -q 'zeropsp'; then
            ok "Template 'zeropsp' is already installed"
        else
            missing_item "Template 'zeropsp'"
            if [[ ${CHECK_ONLY} -eq 0 ]]; then
                dotnet new install "${TEMPLATE_DIR}"
            fi
        fi
    else
        warn "Skipping template check until .NET 11 SDK is available."
    fi
fi

echo ""
if [[ ${CHECK_ONLY} -eq 1 ]]; then
    if [[ ${#MISSING[@]} -eq 0 ]]; then
        echo "All checked ZeroPsp.Sdk prerequisites are installed."
        exit 0
    fi
    printf 'Missing prerequisites: %s\n' "${MISSING[*]}"
    echo "Run ./scripts/setup.sh without --check-only to install them."
    exit 1
fi

echo "Setup complete. Restart your shell if newly installed tools are not yet on PATH."
