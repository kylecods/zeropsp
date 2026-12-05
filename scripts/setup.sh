#!/usr/bin/env bash
set -euo pipefail

# ZeroPsp.Sdk Environment Setup for Linux and macOS
# Checks and installs .NET 11 SDK, LLVM (clang + ld.lld), optional PPSSPP,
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

find_macos_llvm_bin() {
    for dir in /opt/homebrew/opt/llvm/bin /usr/local/opt/llvm/bin; do
        if [[ -x "${dir}/clang" && -x "${dir}/ld.lld" ]]; then
            printf '%s\n' "${dir}"
            return 0
        fi
    done
    return 1
}

has_llvm() {
    if [[ "${OS_NAME}" == "Darwin" ]]; then
        # Apple Clang does not ship ld.lld or mipsel cross-compilation; prefer Homebrew LLVM.
        local brew_llvm_bin=""
        if brew_llvm_bin="$(find_macos_llvm_bin)"; then
            export PATH="${brew_llvm_bin}:${PATH}"
            return 0
        fi
    fi

    has_cmd clang && has_cmd ld.lld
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
        local brew_llvm_bin=""
        if brew_llvm_bin="$(find_macos_llvm_bin)"; then
            export PATH="${brew_llvm_bin}:${PATH}"
            warn "Add '${brew_llvm_bin}' to your PATH (or pass -p:ZeroPspClangPath / -p:ZeroPspLldPath)."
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
