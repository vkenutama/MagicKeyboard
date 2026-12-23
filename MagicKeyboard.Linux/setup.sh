#!/usr/bin/env bash
set -euo pipefail

if [[ "${EUID}" -ne 0 ]]; then
  echo "Jalankan script ini dengan sudo:"
  echo "  sudo $0"
  exit 1
fi

TARGET_USER="${SUDO_USER:-$USER}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

echo "[1/4] Memuat kernel module uinput..."
modprobe uinput
echo "uinput" > /etc/modules-load.d/magickeyboard-uinput.conf

echo "[2/4] Membuat udev rule /etc/udev/rules.d/99-magickeyboard.rules..."
cat > /etc/udev/rules.d/99-magickeyboard.rules <<'EOF'
KERNEL=="uinput", MODE="0660", GROUP="input", OPTIONS+="static_node=uinput"
EOF

echo "[3/4] Menambahkan user '${TARGET_USER}' ke grup 'input'..."
usermod -aG input "${TARGET_USER}"

echo "[4/4] Reload udev rules..."
udevadm control --reload-rules
udevadm trigger

# Beri izin langsung agar bisa langsung dicoba bila perlu setelah re-login
if [[ -e /dev/uinput ]]; then
  chgrp input /dev/uinput || true
  chmod 0660 /dev/uinput || true
fi

echo
echo "Selesai! Silakan LOGOUT lalu LOGIN ulang agar keanggotaan grup 'input' aktif."
echo "Setelah itu jalankan:"
echo "  python3 ${SCRIPT_DIR}/main.py --list-devices"
echo "  python3 ${SCRIPT_DIR}/main.py"
