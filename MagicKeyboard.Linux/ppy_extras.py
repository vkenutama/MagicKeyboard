"""Extra ppy-style typing features: Dynamic Macro, Shifted Underscoring, Grave Surround."""

from __future__ import annotations

import threading
import time

from linux_input import (
    KEY_0,
    KEY_9,
    KEY_A,
    KEY_BACKSPACE,
    KEY_ENTER,
    KEY_ESC,
    KEY_LEFT,
    KEY_LEFTCTRL,
    KEY_LEFTSHIFT,
    KEY_RIGHT,
    KEY_RIGHTSHIFT,
    KEY_SPACE,
    KEY_Z,
    UInputDevice,
)

# Linux evdev alphanumeric ranges are NOT contiguous for letters!
_ALPHA_KEYS = frozenset({
    16, 17, 18, 19, 20, 21, 22, 23, 24, 25,  # Q..P
    30, 31, 32, 33, 34, 35, 36, 37, 38,      # A..L
    44, 45, 46, 47, 48, 49, 50,              # Z..M
})
_DIGIT_KEYS = frozenset(range(2, 12))  # 1..0


def _now_ms() -> float:
    return time.monotonic_ns() * 1e-6


class DynamicMacroRecorder:
    """On-the-fly keyboard macro recorder & player (max 256 events)."""

    MAX_EVENTS = 256

    def __init__(self, uinput: UInputDevice) -> None:
        self._uinput = uinput
        self._buffer: list[tuple[int, int]] = []  # (keycode, value)
        self.is_recording = False

    @property
    def recorded_count(self) -> int:
        return len(self._buffer)

    def toggle_recording(self) -> bool:
        if self.is_recording:
            self.is_recording = False
            return False
        self._buffer.clear()
        self.is_recording = True
        return True

    def record(self, keycode: int, value: int) -> None:
        if not self.is_recording or len(self._buffer) >= self.MAX_EVENTS:
            return
        self._buffer.append((keycode, value))

    def play_async(self) -> None:
        if self.is_recording or not self._buffer:
            return
        snapshot = list(self._buffer)

        def _worker() -> None:
            for kc, val in snapshot:
                self._uinput.send_key(kc, val)
                time.sleep(0.004)

        threading.Thread(target=_worker, daemon=True).start()


class ShiftedUnderscoringTracker:
    """Tap Left Shift 1x -> Space='_', 2x -> Space='-', 3x -> ```csharp block."""

    def __init__(self, uinput: UInputDevice) -> None:
        self._uinput = uinput
        self._last_tap_ms = 0.0
        self._lshift_down = False
        self._lshift_used_with_key = False
        self._lshift_down_ms = 0.0
        self.state = 0  # 0 = off, 1 = '_', 2 = '-'

    def mark_other_key_used(self) -> None:
        if self._lshift_down:
            self._lshift_used_with_key = True

    def reset(self) -> None:
        self.state = 0

    def on_left_shift_key(self, is_down: bool, tap_timeout_ms: int, chain_timeout_ms: int) -> bool:
        if is_down:
            if not self._lshift_down:
                self._lshift_down = True
                self._lshift_used_with_key = False
                self._lshift_down_ms = _now_ms()
            return False

        if not self._lshift_down:
            return False
        self._lshift_down = False

        now = _now_ms()
        held_ms = now - self._lshift_down_ms
        if self._lshift_used_with_key or held_ms > tap_timeout_ms:
            self.state = 0
            return False

        since_prev = float("inf") if self._last_tap_ms == 0.0 else (now - self._last_tap_ms)
        self._last_tap_ms = now

        if self.state == 0 or since_prev > chain_timeout_ms:
            self.state = 1
            return False

        self.state += 1
        if self.state >= 3:
            self.state = 0
            self._uinput.send_text("```csharp")
            self._uinput.tap_key(KEY_ENTER)
            self._uinput.tap_key(KEY_ENTER)
            self._uinput.send_text("```")
            for _ in range(4):
                self._uinput.tap_key(KEY_LEFT)
            return True

        return False

    def handle_key_down(self, keycode: int) -> bool:
        if self.state == 0:
            return False
        if keycode == KEY_SPACE:
            self._uinput.send_char("_" if self.state == 1 else "-")
            return True
        if keycode == KEY_BACKSPACE or keycode in _ALPHA_KEYS or keycode in _DIGIT_KEYS:
            return False
        self.state = 0
        return False


class GraveSurroundTracker:
    """Press LShift + RShift together to insert `` with cursor in between; Space/Esc jumps out."""

    def __init__(self, uinput: UInputDevice) -> None:
        self._uinput = uinput
        self._state = 0  # 0 = off, 1 = just opened ``, 2 = typed inside

    def reset(self) -> None:
        self._state = 0

    def try_trigger_on_shift(self, keycode: int, is_down: bool, lshift_held: bool, rshift_held: bool) -> bool:
        if not is_down or self._state != 0:
            return False

        triggered = (keycode == KEY_LEFTSHIFT and rshift_held) or (keycode == KEY_RIGHTSHIFT and lshift_held)
        if not triggered:
            return False

        if lshift_held:
            self._uinput.send_key_up(KEY_LEFTSHIFT)
        if rshift_held:
            self._uinput.send_key_up(KEY_RIGHTSHIFT)

        self._uinput.send_text("``")
        self._uinput.tap_key(KEY_LEFT)
        self._state = 1

        if lshift_held:
            self._uinput.send_key_down(KEY_LEFTSHIFT)
        if rshift_held:
            self._uinput.send_key_down(KEY_RIGHTSHIFT)
        return True

    def handle_key_down(self, keycode: int) -> bool:
        if self._state == 0:
            return False
        if keycode in (KEY_LEFTSHIFT, KEY_RIGHTSHIFT, KEY_LEFTCTRL):
            return False
        if keycode in (KEY_SPACE, KEY_ESC):
            self._commit()
            return False
        if keycode == KEY_BACKSPACE and self._state == 1:
            self._commit()
            return True
        self._state = 2
        return False

    def _commit(self) -> None:
        if self._state == 1:
            self._uinput.tap_key(KEY_RIGHT)
            self._uinput.tap_key(KEY_BACKSPACE)
            self._uinput.tap_key(KEY_BACKSPACE)
        elif self._state == 2:
            self._uinput.tap_key(KEY_RIGHT)
        self._state = 0
