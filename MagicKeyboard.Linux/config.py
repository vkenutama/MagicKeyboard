"""Configuration model matching the Windows MagicKeyboard mouse_config.json schema."""

from __future__ import annotations

import json
import os
import re
from dataclasses import dataclass, fields


@dataclass
class MouseConfig:
    # Cursor speed (px/s) and acceleration ramp
    InitialSpeed: float = 450.0
    MaxSpeed: float = 1850.0
    RampTimeSeconds: float = 0.50

    # Steering responsiveness (smaller = smoother curve, larger = sharper turn)
    SteeringResponsiveness: float = 22.0

    # Release damping (0 = stop immediately, >0 = short brake)
    ReleaseDamping: float = 90.0

    # Speed multipliers while holding D (slow) or F (fast)
    SlowMultiplier: float = 0.35
    FastMultiplier: float = 2.00

    # Touchpad-like scroll (120 hi-res units = 1 standard wheel detent)
    ScrollInitialSpeed: float = 380.0
    ScrollMaxSpeed: float = 2400.0
    ScrollRampTimeSeconds: float = 0.65
    ScrollReleaseDamping: float = 14.0
    ScrollQuantum: int = 2

    # Pinch/Zoom (Linux uses Ctrl + Smooth Wheel via uinput)
    PinchMode: str = "CtrlWheel"
    PinchSpeedPxPerSec: float = 260.0
    PinchMinRadiusPx: int = 35
    PinchMaxRadiusPx: int = 220
    PinchFrameIntervalMs: int = 8

    ZoomInitialSpeed: float = 140.0
    ZoomMaxSpeed: float = 900.0
    ZoomRampTimeSeconds: float = 0.60
    ZoomQuantum: int = 4

    # Instant tap 3-finger (,) and 4-finger (.) actions
    ThreeFingerAction: str = "Search"
    FourFingerAction: str = "Notification"

    # UI / notification indicators
    ShowHudOverlay: bool = True
    ShowHotkeyHelp: bool = False
    ShowTrayIcon: bool = False
    HudPosition: str = "BottomCenter"

    # Extra typing features (ppy style)
    EnableShiftedUnderscore: bool = True
    EnableGraveSurround: bool = True
    ShiftTapTimeoutMs: int = 250

    # Tap timeout for CapsLock -> Esc, RightCtrl -> Backspace (ms)
    TapTimeoutMs: int = 220

    # Practice Mode: blocks physical keys already available in layers
    PracticeMode: bool = False
    PracticeBlockNumberRow: bool = True

    # Reserved for parity with Windows config
    EnableHintMode: bool = False
    HintDoubleTapTimeoutMs: int = 320
    HintCharacters: str = "ASDFJKLGHQWERTYUIOPZXCVBNM"

    @classmethod
    def load_or_default(cls, path: str) -> "MouseConfig":
        if not os.path.exists(path):
            return cls()
        try:
            with open(path, "r", encoding="utf-8") as f:
                raw = f.read()
            # Allow trailing commas and // comments like System.Text.Json
            cleaned = re.sub(r"//.*", "", raw)
            cleaned = re.sub(r",\s*([}\]])", r"\1", cleaned)
            data = json.loads(cleaned)
            valid_names = {field.name for field in fields(cls)}
            filtered = {k: v for k, v in data.items() if k in valid_names}
            return cls(**filtered)
        except Exception as exc:
            print(f"[WARN] Gagal membaca {os.path.basename(path)}: {exc}. Memakai nilai default.")
            return cls()
