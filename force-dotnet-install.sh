#!/usr/bin/env bash
set -euo pipefail

INSTALL_DIR="/usr/local/share/dotnet"
DOTNET_LINK="/usr/local/bin/dotnet"

SDK_VERSIONS=(
    "6.0.136"
    "8.0.129"
    "9.0.119"
    "10.0.110"
)

RUNTIME_VERSIONS=(
    "6.0.36"
    "8.0.29"
    "9.0.18"
    "10.0.10"
)

MACHINE_ARCH="$(uname -m)"
case "$MACHINE_ARCH" in
    x86_64|amd64)
        DOTNET_ARCH="x64"
        ;;
    aarch64|arm64)
        DOTNET_ARCH="arm64"
        ;;
    *)
        echo "ERROR: Unsupported architecture: $MACHINE_ARCH. Supported architectures: x64 and ARM64." >&2
        exit 1
        ;;
esac

echo "Current .NET installation:"
if command -v dotnet >/dev/null 2>&1; then
    dotnet --info || true
else
    echo "dotnet not currently found"
fi

echo
echo "Removing Ubuntu/Canonical .NET packages..."

sudo apt-get remove --purge -y \
    'dotnet*' \
    'aspnetcore*' \
    'aspnet*' \
    'netstandard*'

sudo apt-get autoremove -y

echo
echo "Removing old .NET installation directories and symlinks..."

sudo rm -rf /usr/lib/dotnet
sudo rm -rf /usr/share/dotnet
sudo rm -rf /usr/local/share/dotnet

sudo rm -f /usr/bin/dotnet
sudo rm -f /usr/local/bin/dotnet

echo
echo "Downloading Microsoft's dotnet-install.sh..."

TMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TMP_DIR"' EXIT

curl -fsSL \
    https://dot.net/v1/dotnet-install.sh \
    -o "$TMP_DIR/dotnet-install.sh"

chmod +x "$TMP_DIR/dotnet-install.sh"

sudo mkdir -p "$INSTALL_DIR"

echo
echo "Installing Microsoft SDKs..."

for VERSION in "${SDK_VERSIONS[@]}"; do
    echo
    echo "=== SDK $VERSION ==="

    sudo bash "$TMP_DIR/dotnet-install.sh" \
        --version "$VERSION" \
        --install-dir "$INSTALL_DIR" \
        --architecture "$DOTNET_ARCH" \
        --os linux \
        --no-path
done

echo
echo "Installing exact Microsoft .NET runtimes..."

for VERSION in "${RUNTIME_VERSIONS[@]}"; do
    echo
    echo "=== Microsoft.NETCore.App $VERSION ==="

    sudo bash "$TMP_DIR/dotnet-install.sh" \
        --version "$VERSION" \
        --runtime dotnet \
        --install-dir "$INSTALL_DIR" \
        --architecture "$DOTNET_ARCH" \
        --os linux \
        --no-path
done

echo
echo "Installing exact Microsoft ASP.NET Core runtimes..."

for VERSION in "${RUNTIME_VERSIONS[@]}"; do
    echo
    echo "=== Microsoft.AspNetCore.App $VERSION ==="

    sudo bash "$TMP_DIR/dotnet-install.sh" \
        --version "$VERSION" \
        --runtime aspnetcore \
        --install-dir "$INSTALL_DIR" \
        --architecture "$DOTNET_ARCH" \
        --os linux \
        --no-path
done

echo
echo "Creating system-wide dotnet command..."

sudo ln -s "$INSTALL_DIR/dotnet" "$DOTNET_LINK"

echo
echo "Creating DOTNET_ROOT environment configuration..."

sudo tee /etc/profile.d/dotnet.sh >/dev/null <<EOF
export DOTNET_ROOT="$INSTALL_DIR"
export PATH="/usr/local/bin:\$PATH"
EOF

sudo chmod 644 /etc/profile.d/dotnet.sh

export DOTNET_ROOT="$INSTALL_DIR"
export PATH="/usr/local/bin:$PATH"

echo
echo "============================================================"
echo "Microsoft .NET installation complete"
echo "============================================================"

echo
echo "dotnet location:"
command -v dotnet
readlink -f "$(command -v dotnet)"

echo
echo "SDKs:"
dotnet --list-sdks

echo
echo "Runtimes:"
dotnet --list-runtimes

echo
echo "Full info:"
dotnet --info

echo
echo "Checking ownership of installed CoreCLR files..."

find "$INSTALL_DIR/shared/Microsoft.NETCore.App" \
    -mindepth 2 -maxdepth 2 \
    -name libcoreclr.so \
    -print