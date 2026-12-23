"""evdev keyboard interceptor implementing all MagicKeyboard + ppy layers on Linux."""

from __future__ import annotations

import os
import select
import threading
import time
from typing import Callable, Optional

from linux_input import (
    BTN_MIDDLE,
    EV_KEY,
    KEY_0,
    KEY_1,
    KEY_2,
    KEY_3,
    KEY_4,
    KEY_5,
    KEY_6,
    KEY_7,
    KEY_8,
    KEY_9,
    KEY_A,
    KEY_APOSTROPHE,
    KEY_B,
    KEY_BACKSLASH,
    KEY_BACKSPACE,
    KEY_C,
    KEY_CAPSLOCK,
    KEY_COMMA,
    KEY_D,
    KEY_DELETE,
    KEY_DOT,
    KEY_DOWN,
    KEY_E,
    KEY_END,
    KEY_ENTER,
    KEY_EQUAL,
    KEY_ESC,
    KEY_F,
    KEY_F1,
    KEY_F2,
    KEY_F3,
    KEY_F4,
    KEY_F5,
    KEY_F6,
    KEY_F7,
    KEY_F8,
    KEY_F9,
    KEY_F10,
    KEY_F11,
    KEY_F12,
    KEY_G,
    KEY_GRAVE,
    KEY_H,
    KEY_HIRAGANA,
    KEY_HOME,
    KEY_I,
    KEY_J,
    KEY_K,
    KEY_KATAKANA,
    KEY_KP0,
    KEY_KP1,
    KEY_KP2,
    KEY_KP3,
    KEY_KP4,
    KEY_KP5,
    KEY_KP6,
    KEY_KP7,
    KEY_KP8,
    KEY_KP9,
    KEY_KPASTERISK,
    KEY_KPDOT,
    KEY_KPENTER,
    KEY_KPMINUS,
    KEY_KPPLUS,
    KEY_KPSLASH,
    KEY_L,
    KEY_LEFT,
    KEY_LEFTALT,
    KEY_LEFTBRACE,
    KEY_LEFTCTRL,
    KEY_LEFTMETA,
    KEY_LEFTSHIFT,
    KEY_M,
    KEY_MINUS,
    KEY_MUTE,
    KEY_N,
    KEY_NEXTSONG,
    KEY_O,
    KEY_P,
    KEY_PAGEDOWN,
    KEY_PAGEUP,
    KEY_PLAYPAUSE,
    KEY_PREVIOUSSONG,
    KEY_Q,
    KEY_R,
    KEY_RIGHT,
    KEY_RIGHTALT,
    KEY_RIGHTBRACE,
    KEY_RIGHTCTRL,
    KEY_RIGHTMETA,
    KEY_RIGHTSHIFT,
    KEY_S,
    KEY_SEMICOLON,
    KEY_SLASH,
    KEY_SPACE,
    KEY_SYSRQ,
    KEY_T,
    KEY_TAB,
    KEY_U,
    KEY_UP,
    KEY_V,
    KEY_VOLUMEDOWN,
    KEY_VOLUMEUP,
    KEY_W,
    KEY_X,
    KEY_Y,
    KEY_Z,
    AbsolutePointerDevice,
    UInputDevice,
    get_active_monitors,
    grab_device,
    read_events,
    ungrab_device,
)
from mouse_engine import MouseAction, MouseEngine
from notifier import Notifier
from ppy_extras import DynamicMacroRecorder, GraveSurroundTracker, ShiftedUnderscoringTracker

NAV_FUNCTION_KEY_MAP: dict[int, int] = {
    KEY_1: KEY_F1,
    KEY_2: KEY_F2,
    KEY_3: KEY_F3,
    KEY_4: KEY_F4,
    KEY_5: KEY_F5,
    KEY_6: KEY_F6,
    KEY_7: KEY_F7,
    KEY_8: KEY_F8,
    KEY_9: KEY_F9,
    KEY_0: KEY_F10,
    KEY_MINUS: KEY_F11,
    KEY_EQUAL: KEY_F12,
}

LOWER_SYMBOL_MAP: dict[int, str] = {
    KEY_TAB: "`",
    KEY_CAPSLOCK: "~",
    KEY_A: "(",
    KEY_S: ")",
    KEY_D: "+",
    KEY_F: "=",
    KEY_G: "<",
    KEY_H: ">",
    KEY_J: "-",
    KEY_K: "[",
    KEY_L: "]",
    KEY_Z: "!",
    KEY_X: "@",
    KEY_C: "#",
    KEY_V: "$",
    KEY_B: "%",
    KEY_N: "^",
    KEY_M: "&",
    KEY_COMMA: "*",
    KEY_DOT: "{",
    KEY_SLASH: "}",
    KEY_RIGHTSHIFT: "\\",
    KEY_MINUS: "_",
    KEY_APOSTROPHE: "_",
}

LOWER_KEY_MAP: dict[int, int] = {
    KEY_Q: KEY_1,
    KEY_W: KEY_2,
    KEY_E: KEY_3,
    KEY_R: KEY_4,
    KEY_T: KEY_5,
    KEY_Y: KEY_6,
    KEY_U: KEY_7,
    KEY_I: KEY_8,
    KEY_O: KEY_9,
    KEY_P: KEY_0,
    KEY_SEMICOLON: KEY_SEMICOLON,
}

_NUMBER_KEYS = frozenset({
    KEY_1, KEY_2, KEY_3, KEY_4, KEY_5,
    KEY_6, KEY_7, KEY_8, KEY_9, KEY_0,
})

_NUMPAD_KEYS = frozenset({
    KEY_KP0, KEY_KP1, KEY_KP2, KEY_KP3, KEY_KP4,
    KEY_KP5, KEY_KP6, KEY_KP7, KEY_KP8, KEY_KP9,
    KEY_KPDOT, KEY_KPMINUS, KEY_KPPLUS, KEY_KPASTERISK,
    KEY_KPSLASH, KEY_KPENTER,
})

_MODIFIER_KEYS = frozenset({
    KEY_LEFTSHIFT, KEY_RIGHTSHIFT,
    KEY_LEFTCTRL, KEY_RIGHTCTRL,
    KEY_LEFTALT, KEY_RIGHTALT,
    KEY_LEFTMETA, KEY_RIGHTMETA,
})

_MOUSE_LAYER_KEYS = frozenset({
    KEY_I, KEY_J, KEY_K, KEY_L,
    KEY_P, KEY_SEMICOLON,
    KEY_U, KEY_O,
    KEY_Z, KEY_X,
    KEY_N, KEY_M, KEY_SLASH, KEY_COMMA, KEY_DOT,
    KEY_7, KEY_8, KEY_9, KEY_0, KEY_MINUS, KEY_EQUAL,
    KEY_D, KEY_F,
    KEY_Q, KEY_W, KEY_E,
    KEY_C, KEY_V, KEY_SPACE,
    KEY_G, KEY_A, KEY_T, KEY_Y, KEY_B, KEY_BACKSLASH,
    KEY_TAB, KEY_R,
    KEY_H, KEY_BACKSPACE,
})

_MOUSE_REPEATABLE_KEYS = frozenset({
    KEY_H, KEY_BACKSPACE, KEY_MINUS, KEY_EQUAL,
})

_NAV_LAYER_KEYS = frozenset({
    KEY_I, KEY_J, KEY_K, KEY_L,
    KEY_U, KEY_O,
    KEY_Y, KEY_H,
    KEY_A, KEY_S, KEY_D, KEY_F, KEY_G, KEY_N,
    KEY_Q, KEY_E, KEY_W, KEY_B,
    KEY_C, KEY_M, KEY_X,
    KEY_COMMA, KEY_DOT,
    KEY_TAB,
    KEY_BACKSPACE,
}) | frozenset(NAV_FUNCTION_KEY_MAP.keys())

_F_KEYS = frozenset({
    KEY_F1, KEY_F2, KEY_F3, KEY_F4, KEY_F5, KEY_F6,
    KEY_F7, KEY_F8, KEY_F9, KEY_F10, KEY_F11, KEY_F12,
})

CLOSE_CONFIRM_WINDOW_MS = 800.0


def _now_ms() -> float:
    return time.monotonic_ns() * 1e-6


class _NavModifierState:
    def __init__(self) -> None:
        self.swallowed_physical = False
        self.logical_active = False

    def on_key(self, is_down: bool, nav_active: bool) -> None:
        if is_down:
            if not self.swallowed_physical and nav_active:
                self.swallowed_physical = True
                self.logical_active = True
            return
        self.swallowed_physical = False
        self.logical_active = False


class KeyboardHook:
    """Grabs physical keyboard evdev nodes and routes events through virtual uinput."""

    def __init__(
        self,
        uinput: UInputDevice,
        engine: MouseEngine,
        on_reload_requested: Callable[[], None],
        notifier: Optional[Notifier] = None,
        abs_pointer: Optional[AbsolutePointerDevice] = None,
    ) -> None:
        self._uinput = uinput
        self._abs_pointer = abs_pointer
        self._engine = engine
        self._on_reload = on_reload_requested
        self._notifier = notifier
        self._current_monitor_idx: Optional[int] = None

        self._macro = DynamicMacroRecorder(uinput)
        self._underscore = ShiftedUnderscoringTracker(uinput)
        self._grave = GraveSurroundTracker(uinput)

        self._fds: list[int] = []
        self._running = False
        self._pressed_physical: set[int] = set()

        self._swallowed_mouse: set[int] = set()
        self._swallowed_nav: set[int] = set()
        self._swallowed_lower: set[int] = set()
        self._swallowed_practice: set[int] = set()

        self._held_mouse_out: dict[int, int] = {}
        self._held_nav_out: dict[int, int] = {}
        self._held_lower_out: dict[int, int] = {}

        self._practice_mode = engine.config.PracticeMode
        self._capslock_toggle_state = False
        self._mozc_katakana = False

        # Layer 1: CapsLock (Mouse/Window/Macros)
        self._caps_down = False
        self._caps_used_as_layer = False
        self._caps_down_ms = 0.0
        self._last_close_space_ms = 0.0

        # Layer 2: Right Alt (Nav)
        self._nav_down = False
        self._nav_alt_tab_active = False
        self._nav_caps_ctrl = _NavModifierState()
        self._nav_scln_ctrl = _NavModifierState()
        self._nav_space_shift = _NavModifierState()
        self._nav_ctrl_out_held = False
        self._nav_shift_out_held = False

        # Layer 3: Right Ctrl (Lower)
        self._lower_down = False
        self._lower_used_as_layer = False
        self._lower_space_shift_held = False
        self._lower_down_ms = 0.0
        self._last_was_number = False

    def sync_config_flags(self) -> None:
        self._set_practice_mode(self._engine.config.PracticeMode, show_toast=False)

    def _set_practice_mode(self, enable: bool, show_toast: bool = True) -> None:
        if self._practice_mode == enable:
            return
        self._practice_mode = enable
        self._swallowed_practice.clear()
        if show_toast and self._notifier:
            self._notifier.show_toast(
                "PRACTICE MODE ON (CapsLock+G untuk keluar)" if enable else "PRACTICE MODE OFF",
                force=True,
            )

    def run(self, device_paths: list[str]) -> None:
        if not device_paths:
            raise RuntimeError("Tidak ada perangkat keyboard fisik yang ditemukan.")

        self._fds = []
        try:
            for path in device_paths:
                fd = os.open(path, os.O_RDONLY | os.O_NONBLOCK)
                grab_device(fd)
                self._fds.append(fd)

            self._running = True
            while self._running:
                try:
                    readable, _, _ = select.select(self._fds, [], [], 0.2)
                except InterruptedError:
                    continue
                except OSError:
                    break

                for fd in readable:
                    try:
                        events = read_events(fd)
                    except OSError:
                        # Keyboard disconnected
                        try:
                            self._fds.remove(fd)
                        except ValueError:
                            pass
                        ungrab_device(fd)
                        try:
                            os.close(fd)
                        except OSError:
                            pass
                        continue

                    for ev_type, code, value in events:
                        if ev_type == EV_KEY:
                            self._handle_key_event(code, value)
        finally:
            self.stop()
            self._release_devices()

    def stop(self) -> None:
        self._running = False
        self._reset_all_layers()

    def _release_devices(self) -> None:
        for fd in self._fds:
            ungrab_device(fd)
            try:
                os.close(fd)
            except OSError:
                pass
        self._fds.clear()

    def _handle_key_event(self, code: int, value: int) -> None:
        # value: 0 = up, 1 = down, 2 = autorepeat
        is_up = value == 0
        is_down = value in (1, 2)
        is_repeat = value == 2

        if value == 1:
            self._pressed_physical.add(code)
        elif value == 0:
            self._pressed_physical.discard(code)

        # Ignore mouse button events if a hybrid device sends them
        if code >= 0x100:
            self._uinput.send_key(code, value)
            return

        # 0. Practice Mode: block dedicated physical keys
        if is_up and code in self._swallowed_practice:
            self._swallowed_practice.discard(code)
            return
        if self._practice_mode:
            hint = self._get_practice_hint(code, include_number_row=False)
            if hint is not None:
                if is_down and not is_repeat:
                    self._swallowed_practice.add(code)
                    if self._notifier:
                        self._notifier.show_toast(hint)
                return

        # 1. Right Ctrl: Tap = Backspace, Hold = _LOWER (Numbers & Symbols)
        if code == KEY_RIGHTCTRL and not self._caps_down and not self._nav_down:
            if not is_repeat:
                self._handle_lower_layer(is_down)
            return

        if is_up and code in self._swallowed_lower:
            self._swallowed_lower.discard(code)
            if code == KEY_SPACE:
                self._release_lower_space_shift()
            else:
                self._release_held_key(self._held_lower_out, code)
            return

        if self._lower_down:
            self._lower_used_as_layer = True
            if is_down and self._is_mapped_lower_key(code):
                first_press = (not is_repeat) and (code not in self._swallowed_lower)
                self._swallowed_lower.add(code)
                self._apply_lower_key_down(code, first_press)
                return
            if is_down:
                self._last_was_number = False
            self._uinput.send_key(code, value)
            return

        # 2. Right Alt: Hold = _NAV (higher priority than CapsLock Mouse)
        if code == KEY_RIGHTALT:
            if not is_repeat:
                self._handle_nav_layer(is_down)
            return

        if is_up and code in self._swallowed_nav:
            self._swallowed_nav.discard(code)
            self._release_held_key(self._held_nav_out, code)
            return

        if code == KEY_CAPSLOCK and not self._caps_down and (self._nav_caps_ctrl.swallowed_physical or self._nav_down):
            if not is_repeat:
                self._nav_caps_ctrl.on_key(is_down, self._nav_down)
                self._sync_nav_virtual_modifiers()
            return

        if code == KEY_SEMICOLON and (self._nav_scln_ctrl.swallowed_physical or self._nav_down):
            if not is_repeat:
                self._nav_scln_ctrl.on_key(is_down, self._nav_down)
                self._sync_nav_virtual_modifiers()
            return

        if code == KEY_SPACE and (self._nav_space_shift.swallowed_physical or (self._nav_down and not self._nav_scln_ctrl.logical_active)):
            if not is_repeat:
                self._nav_space_shift.on_key(is_down, self._nav_down)
                self._sync_nav_virtual_modifiers()
            return

        if self._nav_down:
            if not self._nav_scln_ctrl.logical_active and is_down and code in _NAV_LAYER_KEYS:
                first_press = (not is_repeat) and (code not in self._swallowed_nav)
                self._swallowed_nav.add(code)
                self._apply_nav_key_down(code, first_press)
                return
            self._uinput.send_key(code, value)
            return

        # 3. CapsLock: Tap = Esc, Hold = Mouse/Window/Macros Layer
        if code == KEY_CAPSLOCK:
            if not is_repeat:
                self._handle_capslock(is_down)
            return

        if is_up and code in self._swallowed_mouse:
            self._swallowed_mouse.discard(code)
            self._apply_mouse_layer_key(code, is_down=False)
            return

        if self._caps_down:
            self._caps_used_as_layer = True
            if code in _MODIFIER_KEYS:
                self._uinput.send_key(code, value)
                return
            if is_down:
                first_press = (not is_repeat) and (code not in self._swallowed_mouse)
                self._swallowed_mouse.add(code)
                if code in _MOUSE_LAYER_KEYS and (first_press or code in _MOUSE_REPEATABLE_KEYS):
                    self._apply_mouse_layer_key(code, is_down=True)
            return

        # 4. Practice Mode (optional): block physical number row & brackets
        if self._practice_mode and self._engine.config.PracticeBlockNumberRow:
            num_hint = self._get_practice_hint(code, include_number_row=True)
            if num_hint is not None:
                mod_held = bool(self._pressed_physical & {
                    KEY_LEFTCTRL, KEY_LEFTALT, KEY_LEFTMETA, KEY_RIGHTMETA,
                })
                if not mod_held:
                    if is_down and not is_repeat:
                        self._swallowed_practice.add(code)
                        if self._notifier:
                            self._notifier.show_toast(num_hint)
                    return

        # 5. Dynamic Macro recording
        if self._macro.is_recording:
            self._macro.record(code, value)

        # 6. ppy fast-typing features: Grave Surround & Shifted Underscoring
        cfg = self._engine.config
        if code in (KEY_LEFTSHIFT, KEY_RIGHTSHIFT):
            if cfg.EnableGraveSurround and not is_repeat:
                l_held = KEY_LEFTSHIFT in self._pressed_physical
                r_held = KEY_RIGHTSHIFT in self._pressed_physical
                if self._grave.try_trigger_on_shift(code, is_down, l_held, r_held):
                    self._underscore.reset()
                    self._uinput.send_key(code, value)
                    return
            if cfg.EnableShiftedUnderscore and code == KEY_LEFTSHIFT and not is_repeat:
                if self._underscore.on_left_shift_key(is_down, cfg.TapTimeoutMs, cfg.ShiftTapTimeoutMs):
                    self._uinput.send_key(code, value)
                    return
        elif is_down:
            self._underscore.mark_other_key_used()
            if cfg.EnableGraveSurround and self._grave.handle_key_down(code):
                return
            if cfg.EnableShiftedUnderscore and self._underscore.handle_key_down(code):
                return

        if is_down and code not in _MODIFIER_KEYS:
            self._last_was_number = code in _NUMBER_KEYS

        # Forward normal key event through virtual device
        self._uinput.send_key(code, value)

    # --- Layer Handlers ---

    def _handle_lower_layer(self, is_down: bool) -> None:
        if is_down:
            if not self._lower_down:
                self._lower_down = True
                self._lower_used_as_layer = False
                self._lower_down_ms = _now_ms()
            return

        if self._lower_down:
            self._lower_down = False
            self._release_lower_space_shift()
            self._release_all_held(self._held_lower_out)
            elapsed = _now_ms() - self._lower_down_ms
            if not self._lower_used_as_layer and elapsed <= self._engine.config.TapTimeoutMs:
                self._uinput.tap_key(KEY_BACKSPACE)

    def _release_lower_space_shift(self) -> None:
        if self._lower_space_shift_held:
            self._lower_space_shift_held = False
            self._uinput.send_key_up(KEY_LEFTSHIFT)

    def _handle_nav_layer(self, is_down: bool) -> None:
        if is_down:
            if not self._nav_down:
                self._nav_down = True
                if self._caps_down:
                    self._caps_down = False
                    self._caps_used_as_layer = True
                    self._engine.release_all_layer_keys()
                    self._release_all_held(self._held_mouse_out)
                    self._nav_caps_ctrl.swallowed_physical = True
                    self._nav_caps_ctrl.logical_active = True
                    self._sync_nav_virtual_modifiers()
            return

        if self._nav_down:
            self._nav_down = False
            self._release_nav_alt_tab()
            caps_still_held = self._nav_caps_ctrl.swallowed_physical
            self._nav_caps_ctrl.swallowed_physical = False
            self._nav_caps_ctrl.logical_active = False
            self._nav_scln_ctrl.logical_active = False
            self._nav_space_shift.logical_active = False
            self._sync_nav_virtual_modifiers()
            self._release_all_held(self._held_nav_out)

            if caps_still_held:
                self._caps_down = True
                self._caps_used_as_layer = True
                self._last_close_space_ms = 0.0
                self._caps_down_ms = _now_ms()

    def _release_nav_alt_tab(self) -> None:
        if self._nav_alt_tab_active:
            self._nav_alt_tab_active = False
            self._uinput.send_key_up(KEY_LEFTALT)

    def _sync_nav_virtual_modifiers(self) -> None:
        want_ctrl = self._nav_caps_ctrl.logical_active or self._nav_scln_ctrl.logical_active
        if want_ctrl != self._nav_ctrl_out_held:
            self._nav_ctrl_out_held = want_ctrl
            if want_ctrl:
                self._uinput.send_key_down(KEY_LEFTCTRL)
            else:
                self._uinput.send_key_up(KEY_LEFTCTRL)

        want_shift = self._nav_space_shift.logical_active
        if want_shift != self._nav_shift_out_held:
            self._nav_shift_out_held = want_shift
            if want_shift:
                self._uinput.send_key_down(KEY_LEFTSHIFT)
            else:
                self._uinput.send_key_up(KEY_LEFTSHIFT)

    def _handle_capslock(self, is_down: bool) -> None:
        if is_down:
            if not self._caps_down:
                self._caps_down = True
                self._caps_used_as_layer = False
                self._last_close_space_ms = 0.0
                self._caps_down_ms = _now_ms()
            return

        if self._caps_down:
            self._caps_down = False
            self._last_close_space_ms = 0.0
            self._engine.release_all_layer_keys()
            self._release_all_held(self._held_mouse_out)

            elapsed = _now_ms() - self._caps_down_ms
            if not self._caps_used_as_layer and elapsed <= self._engine.config.TapTimeoutMs:
                self._uinput.tap_key(KEY_ESC)

    # --- Layer Key Mappings ---

    @staticmethod
    def _is_mapped_lower_key(code: int) -> bool:
        return (
            code in (KEY_BACKSPACE, KEY_SPACE, KEY_1, KEY_2)
            or code in LOWER_SYMBOL_MAP
            or code in LOWER_KEY_MAP
        )

    def _apply_lower_key_down(self, code: int, first_press: bool) -> None:
        if code == KEY_SPACE:
            if first_press and not self._lower_space_shift_held:
                self._lower_space_shift_held = True
                self._uinput.send_key_down(KEY_LEFTSHIFT)
            return

        if code == KEY_1:
            if first_press:
                # Match GNOME switch-input-source shortcut on this device: ['<Control>grave']
                self._uinput.send_chord(KEY_GRAVE, KEY_LEFTCTRL)
            self._last_was_number = False
            return

        if code == KEY_2:
            if first_press:
                # Toggle between Hiragana and Katakana for Mozc (Linux)
                self._mozc_katakana = not self._mozc_katakana
                self._uinput.tap_key(KEY_KATAKANA if self._mozc_katakana else KEY_HIRAGANA)
                if self._notifier:
                    self._notifier.show_toast("MOZC: カタカナ" if self._mozc_katakana else "MOZC: ひらがな", force=True)
            self._last_was_number = False
            return

        if code == KEY_BACKSPACE:
            self._uinput.send_chord(KEY_BACKSPACE, KEY_LEFTCTRL)
            self._last_was_number = False
            return

        # Auto-decimal: '.' right after typing a number outputs '.' instead of '{'
        if code == KEY_DOT and self._last_was_number:
            self._uinput.send_char(".")
            self._last_was_number = True
            return

        if code in LOWER_SYMBOL_MAP:
            self._uinput.send_char(LOWER_SYMBOL_MAP[code])
            self._last_was_number = False
            return

        if code in LOWER_KEY_MAP:
            target = LOWER_KEY_MAP[code]
            self._send_held_key(self._held_lower_out, code, target)
            self._last_was_number = target in _NUMBER_KEYS

    def _apply_mouse_layer_key(self, code: int, is_down: bool) -> None:
        if code in (KEY_H, KEY_BACKSPACE):
            if is_down:
                self._send_held_key(self._held_mouse_out, code, KEY_DELETE)
            else:
                self._release_held_key(self._held_mouse_out, code)
            return

        direction_map = {
            KEY_I: MouseAction.MOVE_UP,
            KEY_K: MouseAction.MOVE_DOWN,
            KEY_J: MouseAction.MOVE_LEFT,
            KEY_L: MouseAction.MOVE_RIGHT,
            KEY_P: MouseAction.SCROLL_UP,
            KEY_SEMICOLON: MouseAction.SCROLL_DOWN,
            KEY_U: MouseAction.SCROLL_LEFT,
            KEY_O: MouseAction.SCROLL_RIGHT,
            KEY_Z: MouseAction.ZOOM_OUT,
            KEY_X: MouseAction.ZOOM_IN,
            KEY_D: MouseAction.SLOW_MODE,
            KEY_F: MouseAction.FAST_MODE,
        }
        if code in direction_map:
            self._engine.set_direction_key(direction_map[code], is_down)
            return

        if code == KEY_N:
            self._engine.set_left_button(is_down)
            return
        if code == KEY_M:
            self._engine.set_right_button(is_down)
            return
        if code == KEY_SLASH:
            self._engine.set_middle_button(is_down)
            return

        if not is_down:
            return

        # Monitor / Cursor warp shortcuts (mirrors Windows CapsLock+Q/W/E)
        if code == KEY_Q:
            self._warp_cursor_adjacent_monitor(-1)
        elif code == KEY_W:
            self._warp_cursor_screen_fraction(0.50)
        elif code == KEY_E:
            self._warp_cursor_adjacent_monitor(1)
        elif code == KEY_C:
            # Minimize window on GNOME
            self._uinput.send_chord(KEY_H, KEY_LEFTMETA)
        elif code == KEY_V:
            # Toggle maximize on GNOME
            self._uinput.send_chord(KEY_F10, KEY_LEFTALT)
        elif code == KEY_SPACE:
            self._handle_close_window_confirm()
        elif code == KEY_7:
            self._uinput.tap_key(KEY_PREVIOUSSONG)
        elif code == KEY_8:
            self._uinput.tap_key(KEY_PLAYPAUSE)
        elif code == KEY_9:
            self._uinput.tap_key(KEY_NEXTSONG)
        elif code == KEY_0:
            self._uinput.tap_key(KEY_MUTE)
        elif code == KEY_MINUS:
            self._uinput.tap_key(KEY_VOLUMEDOWN)
        elif code == KEY_EQUAL:
            self._uinput.tap_key(KEY_VOLUMEUP)
        elif code == KEY_COMMA:
            self._execute_touchpad_tap_action(self._engine.config.ThreeFingerAction)
        elif code == KEY_DOT:
            self._execute_touchpad_tap_action(self._engine.config.FourFingerAction)
        elif code == KEY_TAB:
            self._capslock_toggle_state = not self._capslock_toggle_state
            self._uinput.tap_key(KEY_CAPSLOCK)
            if self._notifier:
                self._notifier.show_capslock_toast(self._capslock_toggle_state)
        elif code == KEY_R:
            threading.Thread(target=self._on_reload, daemon=True).start()
        elif code == KEY_G:
            self._set_practice_mode(not self._practice_mode)
        elif code == KEY_A:
            # GNOME screenshot UI (PrintScreen)
            self._uinput.tap_key(KEY_SYSRQ)
        elif code == KEY_T:
            rec = self._macro.toggle_recording()
            if self._notifier:
                self._notifier.show_toast(
                    "REC MACRO..." if rec else f"MACRO SAVED ({self._macro.recorded_count})",
                    force=True,
                )
        elif code == KEY_Y:
            self._macro.play_async()
        elif code == KEY_B:
            self._uinput.send_chord(KEY_L, KEY_LEFTCTRL)
            self._uinput.send_chord(KEY_C, KEY_LEFTCTRL)
            self._uinput.tap_key(KEY_ESC)
        elif code == KEY_BACKSLASH:
            # Lock screen on GNOME (Super+L)
            self._uinput.send_chord(KEY_L, KEY_LEFTMETA)

    def _warp_cursor_adjacent_monitor(self, direction: int) -> None:
        if self._abs_pointer is None:
            self._uinput.send_chord(KEY_LEFT if direction < 0 else KEY_RIGHT, KEY_LEFTMETA, KEY_LEFTSHIFT)
            return

        monitors = get_active_monitors()
        if len(monitors) <= 1:
            self._current_monitor_idx = 0
            self._warp_normalized_on_monitor(monitors, 0, 0.25 if direction < 0 else 0.75, 0.50)
            return

        if self._current_monitor_idx is None or not (0 <= self._current_monitor_idx < len(monitors)):
            primary_idx = next((i for i, m in enumerate(monitors) if m[4]), 0)
            self._current_monitor_idx = primary_idx

        target_idx = max(0, min(len(monitors) - 1, self._current_monitor_idx + direction))
        self._current_monitor_idx = target_idx
        self._warp_normalized_on_monitor(monitors, target_idx, 0.50, 0.50)

    def _warp_cursor_screen_fraction(self, horizontal_fraction: float) -> None:
        if self._abs_pointer is None:
            self._uinput.send_chord(KEY_F10, KEY_LEFTALT)
            return

        monitors = get_active_monitors()
        if self._current_monitor_idx is None or not (0 <= self._current_monitor_idx < len(monitors)):
            primary_idx = next((i for i, m in enumerate(monitors) if m[4]), 0)
            self._current_monitor_idx = primary_idx

        self._warp_normalized_on_monitor(monitors, self._current_monitor_idx, horizontal_fraction, 0.50)

    def _warp_normalized_on_monitor(
        self,
        monitors: list[tuple[int, int, int, int, bool]],
        idx: int,
        frac_x: float,
        frac_y: float,
    ) -> None:
        if self._abs_pointer is None or not monitors:
            return
        min_x = min(m[0] for m in monitors)
        min_y = min(m[1] for m in monitors)
        max_x = max(m[0] + m[2] for m in monitors)
        max_y = max(m[1] + m[3] for m in monitors)
        total_w = max(1, max_x - min_x)
        total_h = max(1, max_y - min_y)

        mx, my, mw, mh, _ = monitors[idx]
        target_x = mx + mw * frac_x
        target_y = my + mh * frac_y
        self._abs_pointer.warp_normalized((target_x - min_x) / total_w, (target_y - min_y) / total_h)

    def _handle_close_window_confirm(self) -> None:
        now = _now_ms()
        if self._last_close_space_ms != 0.0 and (now - self._last_close_space_ms) <= CLOSE_CONFIRM_WINDOW_MS:
            self._last_close_space_ms = 0.0
            self._uinput.send_chord(KEY_F4, KEY_LEFTALT)
            return
        self._last_close_space_ms = now
        if self._notifier:
            self._notifier.show_toast("SPACE 1x LAGI UNTUK CLOSE", force=True)

    def _apply_nav_key_down(self, code: int, first_press: bool) -> None:
        if code in NAV_FUNCTION_KEY_MAP:
            self._send_held_key(self._held_nav_out, code, NAV_FUNCTION_KEY_MAP[code])
            return

        if code == KEY_I:
            self._send_held_key(self._held_nav_out, code, KEY_UP)
        elif code == KEY_J:
            self._send_held_key(self._held_nav_out, code, KEY_LEFT)
        elif code == KEY_K:
            self._send_held_key(self._held_nav_out, code, KEY_DOWN)
        elif code == KEY_L:
            self._send_held_key(self._held_nav_out, code, KEY_RIGHT)
        elif code == KEY_A:
            if first_press:
                self._uinput.send_chord(KEY_SPACE, KEY_LEFTCTRL)
        elif code == KEY_G:
            if first_press:
                self._uinput.send_chord(KEY_DOT, KEY_LEFTCTRL)
        elif code == KEY_S:
            self._uinput.send_chord(KEY_BACKSPACE, KEY_LEFTCTRL)
        elif code in (KEY_N, KEY_BACKSPACE):
            self._send_held_key(self._held_nav_out, code, KEY_DELETE)
        elif code == KEY_D:
            self._send_held_key(self._held_nav_out, code, KEY_BACKSPACE)
        elif code == KEY_F:
            self._send_held_key(self._held_nav_out, code, KEY_ENTER)
        elif code == KEY_U:
            self._send_held_key(self._held_nav_out, code, KEY_HOME)
        elif code == KEY_O:
            self._send_held_key(self._held_nav_out, code, KEY_END)
        elif code == KEY_Y:
            self._send_held_key(self._held_nav_out, code, KEY_PAGEUP)
        elif code == KEY_H:
            self._send_held_key(self._held_nav_out, code, KEY_PAGEDOWN)
        elif code == KEY_W:
            self._uinput.send_chord(KEY_RIGHT, KEY_LEFTCTRL)
        elif code == KEY_B:
            self._uinput.send_chord(KEY_LEFT, KEY_LEFTCTRL)
        elif code == KEY_Q:
            if first_press:
                self._uinput.send_chord(KEY_LEFT, KEY_LEFTMETA)
        elif code == KEY_E:
            if first_press:
                self._uinput.send_chord(KEY_RIGHT, KEY_LEFTMETA)
        elif code == KEY_COMMA:
            # Switch workspace left (GNOME default: Ctrl+Alt+Left)
            if first_press:
                self._uinput.send_chord(KEY_LEFT, KEY_LEFTCTRL, KEY_LEFTALT)
        elif code == KEY_DOT:
            # Switch workspace right (GNOME default: Ctrl+Alt+Right)
            if first_press:
                self._uinput.send_chord(KEY_RIGHT, KEY_LEFTCTRL, KEY_LEFTALT)
        elif code == KEY_TAB:
            if not self._nav_alt_tab_active:
                self._nav_alt_tab_active = True
                self._uinput.send_key_down(KEY_LEFTALT)
            self._uinput.tap_key(KEY_TAB)
        elif code == KEY_C:
            if first_press:
                self._uinput.send_chord(KEY_TAB, KEY_LEFTCTRL, KEY_LEFTSHIFT)
        elif code == KEY_M:
            if first_press:
                self._uinput.send_chord(KEY_TAB, KEY_LEFTCTRL)
        elif code == KEY_X:
            if first_press:
                self._uinput.send_chord(KEY_W, KEY_LEFTCTRL)

    def _execute_touchpad_tap_action(self, action: str) -> None:
        act = action.strip().lower()
        if act == "notification":
            # GNOME notification center: Super+V
            self._uinput.send_chord(KEY_V, KEY_LEFTMETA)
        elif act == "search":
            # GNOME Activities / Search: Super
            self._uinput.tap_key(KEY_LEFTMETA)
        elif act == "quicksettings":
            # GNOME Quick Settings: Super+S
            self._uinput.send_chord(KEY_S, KEY_LEFTMETA)
        elif act == "taskview":
            # GNOME Activities overview: Super
            self._uinput.tap_key(KEY_LEFTMETA)
        elif act == "middleclick":
            self._uinput.send_button(BTN_MIDDLE, True)
            self._uinput.send_button(BTN_MIDDLE, False)

    @staticmethod
    def _get_practice_hint(code: int, include_number_row: bool) -> Optional[str]:
        if not include_number_row:
            if code == KEY_BACKSPACE:
                return "PRACTICE: Pakai Tap RCtrl / RAlt+D!"
            if code == KEY_DELETE:
                return "PRACTICE: Pakai RAlt+N / Caps+H!"
            if code == KEY_ESC:
                return "PRACTICE: Pakai Tap CapsLock!"
            if code in (KEY_LEFT, KEY_RIGHT, KEY_UP, KEY_DOWN):
                return "PRACTICE: Pakai RAlt + I/J/K/L!"
            if code in (KEY_HOME, KEY_END):
                return "PRACTICE: Pakai RAlt + U / O!"
            if code in (KEY_PAGEUP, KEY_PAGEDOWN):
                return "PRACTICE: Pakai RAlt + Y / H!"
            if code in _F_KEYS:
                return "PRACTICE: Pakai RAlt + 1..=!"
            return None

        if code in _NUMBER_KEYS or code in (KEY_MINUS, KEY_EQUAL) or code in _NUMPAD_KEYS:
            return "PRACTICE: Pakai RCtrl + Q..P / A..;!"
        if code == KEY_GRAVE:
            return "PRACTICE: Pakai RCtrl + Tab (`) / Caps (~)!"
        if code in (KEY_LEFTBRACE, KEY_RIGHTBRACE):
            return "PRACTICE: Pakai RCtrl + K / L ([ ]) atau . / / ({ })!"
        return None

    def _send_held_key(self, tracker: dict[int, int], source_code: int, target_code: int) -> None:
        tracker[source_code] = target_code
        self._uinput.send_key_down(target_code)

    def _release_held_key(self, tracker: dict[int, int], source_code: int) -> None:
        target = tracker.pop(source_code, None)
        if target is not None:
            self._uinput.send_key_up(target)

    def _release_all_held(self, tracker: dict[int, int]) -> None:
        for target in tracker.values():
            self._uinput.send_key_up(target)
        tracker.clear()

    def _reset_all_layers(self) -> None:
        self._caps_down = False
        self._engine.release_all_layer_keys()
        self._release_all_held(self._held_mouse_out)

        self._nav_down = False
        self._release_nav_alt_tab()
        self._nav_caps_ctrl.logical_active = False
        self._nav_scln_ctrl.logical_active = False
        self._nav_space_shift.logical_active = False
        self._sync_nav_virtual_modifiers()
        self._release_all_held(self._held_nav_out)

        self._lower_down = False
        self._release_lower_space_shift()
        self._release_all_held(self._held_lower_out)

        self._underscore.reset()
        self._grave.reset()
