#!/usr/bin/env python3
"""MagicKeyboard for Linux (evdev + uinput, zero external dependencies)."""

from __future__ import annotations

import argparse
import fcntl
import os
import signal
import sys
import time

# Allow running directly as `python3 MagicKeyboard.Linux/main.py`
SCRIPT_DIR = os.path.dirname(os.path.abspath(__file__))
if SCRIPT_DIR not in sys.path:
    sys.path.insert(0, SCRIPT_DIR)

from config import MouseConfig
from keyboard_hook import KeyboardHook
from linux_input import AbsolutePointerDevice, UInputDevice, find_keyboard_devices, list_input_devices
from mouse_engine import MouseEngine
from notifier import Notifier

LOCK_PATH = "/tmp/magickeyboard-linux.lock"


def _resolve_config_path(explicit: str | None) -> str:
    if explicit:
        return os.path.abspath(explicit)
    candidates = [
        os.path.join(os.getcwd(), "mouse_config.json"),
        os.path.join(SCRIPT_DIR, "mouse_config.json"),
    ]
    for path in candidates:
        if os.path.exists(path):
            return path
    return candidates[-1]


def _print_banner(config_path: str, devices: list[tuple[str, str]]) -> None:
    print("==================================================")
    print(" MagicKeyboard 1000Hz Custom Mouse Engine (Linux)")
    print("==================================================")
    print(f"Config  : {config_path}")
    print("Device  :")
    for path, name in devices:
        print(f"  - {path} ({name})")
    print("Kontrol Utama:")
    print("  Tap CapsLock             -> Esc")
    print("  Hold CapsLock + I/J/K/L  -> Gerak kursor (1000Hz + Vector Steering)")
    print("  Hold CapsLock + P/; U/O  -> Scroll Vertikal / Scroll Horizontal (Hi-Res)")
    print("  Hold CapsLock + Z / X    -> Zoom Out / Zoom In (Ctrl + Smooth Wheel)")
    print("  Hold CapsLock + N / M / /-> Klik Kiri / Kanan / Tengah")
    print("  Hold CapsLock + , / .    -> Search (Super) / Notifikasi (Super+V)")
    print("  Hold CapsLock + D / F    -> Mode Presisi / Mode Cepat")
    print("  Hold CapsLock + Q/W/E    -> Warp Kursor Kiri/Tengah/Kanan (atau Monitor)")
    print("  Hold CapsLock + C/V/2xSpc-> Minimize / Maximize / Close Window")
    print("  Hold CapsLock + H/Bspc   -> Delete | Tab -> CapsLock")
    print("  Hold CapsLock + A / B    -> Screenshot / Copy URL")
    print("  Hold CapsLock + T/Y/\\    -> Record Macro / Play Macro / Lock Screen")
    print("  Hold CapsLock + G / R    -> Toggle Practice Mode / Live Reload Config")
    print("  Hold RightAlt + I/J/K/L  -> Arrow Up/Left/Down/Right | 1..= -> F1..F12")
    print("  Hold RightAlt + CapsLock -> Ctrl di dalam Nav | ; -> Mode Ctrl RAW")
    print("  Hold RightAlt + Space    -> Shift di dalam Nav")
    print("  Hold RightAlt + S/D/F/N  -> Hapus Kata / Backspace / Enter / Delete")
    print("  Hold RightAlt + U/O Y/H  -> Home / End / PgUp / PgDn")
    print("  Hold RightAlt + B / W    -> Lompat Kata Kiri / Kanan")
    print("  Hold RightAlt + Q / E    -> Snap Split-Screen Kiri / Kanan")
    print("  Hold RightAlt + , / .    -> Pindah Workspace Kiri / Kanan")
    print("  Hold RightAlt + Tab      -> Alt+Tab Interaktif")
    print("  Hold RightAlt + C/M/X    -> Tab Kiri / Tab Kanan / Tutup Tab")
    print("  Tap / Hold RightCtrl     -> Tap = Backspace | Hold = Layer _LOWER (123 & Simbol)")
    print("  Tap LShift 1x/2x/3x      -> Space jadi '_' / '-' / blok ```csharp")
    print("  LShift + RShift          -> Grave surround `` (Space/Esc melompat keluar)")
    print("Tekan Ctrl+C untuk keluar.")
    print()


def _acquire_single_instance_lock():
    try:
        raw_fd = os.open(LOCK_PATH, os.O_WRONLY | os.O_CREAT | os.O_EXCL, 0o666)
    except FileExistsError:
        try:
            raw_fd = os.open(LOCK_PATH, os.O_WRONLY)
        except PermissionError:
            fallback = f"/tmp/magickeyboard-linux-{os.getuid()}.lock"
            raw_fd = os.open(fallback, os.O_WRONLY | os.O_CREAT, 0o666)
    except PermissionError:
        fallback = f"/tmp/magickeyboard-linux-{os.getuid()}.lock"
        raw_fd = os.open(fallback, os.O_WRONLY | os.O_CREAT, 0o666)

    fd = os.fdopen(raw_fd, "w", encoding="utf-8")
    try:
        fcntl.flock(fd, fcntl.LOCK_EX | fcntl.LOCK_NB)
    except BlockingIOError:
        print("MagicKeyboard Linux sudah berjalan.", file=sys.stderr)
        fd.close()
        return None
    fd.truncate(0)
    fd.write(str(os.getpid()))
    fd.flush()
    return fd


def main() -> int:
    parser = argparse.ArgumentParser(description="MagicKeyboard 1000Hz Mouse & Layer Engine for Linux")
    parser.add_argument("--list-devices", action="store_true", help="Tampilkan daftar /dev/input/event* yang terbaca")
    parser.add_argument("--device", action="append", default=[], help="Path keyboard fisik spesifik (bisa diulang)")
    parser.add_argument("--config", default=None, help="Path ke mouse_config.json")
    parser.add_argument("--no-notify", action="store_true", help="Nonaktifkan notifikasi toast desktop")
    args = parser.parse_args()

    if args.list_devices:
        devs = list_input_devices()
        if not devs:
            print("Tidak ada /dev/input/event* yang bisa diakses. Jalankan ./setup.sh atau pakai sudo.")
            return 1
        for path, name, is_kb in devs:
            tag = "[KEYBOARD]" if is_kb else "[other]   "
            print(f"{tag} {path} -> {name}")
        return 0

    lock_fd = _acquire_single_instance_lock()
    if lock_fd is None:
        return 1

    config_path = _resolve_config_path(args.config)
    initial_config = MouseConfig.load_or_default(config_path)

    if args.device:
        selected = [(p, "manual") for p in args.device]
    else:
        selected = find_keyboard_devices()

    if not selected:
        print(
            "[ERROR] Tidak menemukan perangkat keyboard di /dev/input/event*.\n"
            "Pastikan user sudah masuk grup 'input' dan /dev/uinput dapat diakses.\n"
            "Jalankan: sudo ./MagicKeyboard.Linux/setup.sh  (lalu logout/login ulang).",
            file=sys.stderr,
        )
        return 1

    if not os.access("/dev/uinput", os.W_OK):
        print(
            "[ERROR] Tidak punya akses tulis ke /dev/uinput.\n"
            "Jalankan: sudo ./MagicKeyboard.Linux/setup.sh  (lalu logout/login ulang),\n"
            "atau uji sementara dengan: sudo python3 MagicKeyboard.Linux/main.py",
            file=sys.stderr,
        )
        return 1

    notifier = Notifier(enabled=not args.no_notify and initial_config.ShowHudOverlay)
    uinput = UInputDevice()
    abs_pointer: AbsolutePointerDevice | None = None
    try:
        abs_pointer = AbsolutePointerDevice()
    except OSError as exc:
        print(f"[WARN] Gagal membuat virtual absolute pointer: {exc}. Fallback ke shortcut monitor.", file=sys.stderr)
    engine = MouseEngine(uinput, initial_config)
    hook: KeyboardHook | None = None

    def reload_config() -> None:
        updated = MouseConfig.load_or_default(config_path)
        engine.update_config(updated)
        if hook is not None:
            hook.sync_config_flags()
        ts = time.strftime("%H:%M:%S")
        msg = (
            f"[{ts}] Config reloaded dari {os.path.basename(config_path)} "
            f"(Init={updated.InitialSpeed}, Max={updated.MaxSpeed}, Steer={updated.SteeringResponsiveness})"
        )
        print(msg, flush=True)
        notifier.show_toast("CONFIG RELOADED", force=True)

    hook = KeyboardHook(uinput, engine, reload_config, notifier, abs_pointer=abs_pointer)

    def _on_signal(signum, _frame) -> None:
        print("\nMenghentikan MagicKeyboard...", flush=True)
        hook.stop()

    signal.signal(signal.SIGINT, _on_signal)
    signal.signal(signal.SIGTERM, _on_signal)

    _print_banner(config_path, selected)
    engine.start()
    notifier.show_toast("MAGICKEYBOARD ACTIVE", force=True)

    try:
        hook.run([p for p, _ in selected])
    finally:
        hook.stop()
        engine.stop()
        if abs_pointer is not None:
            abs_pointer.close()
        uinput.close()
        notifier.close()
        try:
            lock_fd.close()
        except OSError:
            pass
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
