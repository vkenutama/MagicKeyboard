"""1000Hz mouse & scroll physics engine with smoothstep acceleration and vector steering."""

from __future__ import annotations

import math
import threading
import time
from enum import Enum, auto

from config import MouseConfig
from linux_input import BTN_LEFT, BTN_MIDDLE, BTN_RIGHT, KEY_LEFTCTRL, UInputDevice


class MouseAction(Enum):
    MOVE_UP = auto()
    MOVE_DOWN = auto()
    MOVE_LEFT = auto()
    MOVE_RIGHT = auto()
    SCROLL_UP = auto()
    SCROLL_DOWN = auto()
    SCROLL_LEFT = auto()
    SCROLL_RIGHT = auto()
    ZOOM_IN = auto()
    ZOOM_OUT = auto()
    SLOW_MODE = auto()
    FAST_MODE = auto()


def _compute_smoothstep_speed(
    hold_time: float,
    dt: float,
    initial_speed: float,
    max_speed: float,
    ramp_time_seconds: float,
    speed_mult: float,
) -> tuple[float, float]:
    ramp = max(0.01, ramp_time_seconds)
    hold_time = min(hold_time + dt, ramp)
    u = hold_time / ramp
    eased = u * u * (3.0 - 2.0 * u)
    speed = (initial_speed + (max_speed - initial_speed) * eased) * speed_mult
    return hold_time, speed


class _ScrollAxis:
    def __init__(self, horizontal: bool) -> None:
        self.horizontal = horizontal
        self.hold_time = 0.0
        self.speed = 0.0
        self.accum = 0.0

    def reset(self) -> None:
        self.hold_time = 0.0
        self.speed = 0.0
        self.accum = 0.0

    def update(self, uinput: UInputDevice, cfg: MouseConfig, dt: float, speed_mult: float, direction: int) -> None:
        if direction != 0:
            if self.speed != 0.0 and (1 if self.speed > 0 else -1) != direction:
                self.reset()

            self.hold_time, target_mag = _compute_smoothstep_speed(
                self.hold_time,
                dt,
                cfg.ScrollInitialSpeed,
                cfg.ScrollMaxSpeed,
                cfg.ScrollRampTimeSeconds,
                speed_mult,
            )
            target = direction * target_mag

            if self.speed == 0.0:
                self.speed = target
            else:
                alpha = 1.0 - math.exp(-20.0 * dt)
                self.speed += (target - self.speed) * alpha
        else:
            self.hold_time = 0.0
            if cfg.ScrollReleaseDamping <= 0.0:
                self.speed = 0.0
                self.accum = 0.0
            elif self.speed != 0.0:
                self.speed *= math.exp(-cfg.ScrollReleaseDamping * dt)
                if abs(self.speed) < 25.0:
                    self.speed = 0.0
                    self.accum = 0.0

        if self.speed != 0.0:
            self.accum += self.speed * dt
            min_step = max(1, cfg.ScrollQuantum)
            if abs(self.accum) >= min_step:
                delta = int(math.trunc(self.accum))
                self.accum -= delta
                # On Linux evdev: REL_WHEEL_HI_RES positive = scroll UP;
                # REL_HWHEEL_HI_RES positive = scroll RIGHT.
                uinput.send_wheel(delta, horizontal=self.horizontal)


class MouseEngine:
    """Background 1000Hz loop driving cursor movement, hi-res scroll, and Ctrl+Wheel zoom."""

    def __init__(self, uinput: UInputDevice, config: MouseConfig) -> None:
        self._uinput = uinput
        self._config = config
        self._running = False
        self._thread: threading.Thread | None = None
        self._lock = threading.Lock()

        self._up = False
        self._down = False
        self._left = False
        self._right = False
        self._scroll_up = False
        self._scroll_down = False
        self._scroll_left = False
        self._scroll_right = False
        self._zoom_in = False
        self._zoom_out = False
        self._slow = False
        self._fast = False

        self._left_btn = False
        self._right_btn = False
        self._middle_btn = False
        self._cancel_scroll = False

    @property
    def config(self) -> MouseConfig:
        return self._config

    def update_config(self, new_config: MouseConfig) -> None:
        self._config = new_config

    def set_direction_key(self, action: MouseAction, is_down: bool) -> None:
        if action == MouseAction.MOVE_UP:
            self._up = is_down
        elif action == MouseAction.MOVE_DOWN:
            self._down = is_down
        elif action == MouseAction.MOVE_LEFT:
            self._left = is_down
        elif action == MouseAction.MOVE_RIGHT:
            self._right = is_down
        elif action == MouseAction.SCROLL_UP:
            self._scroll_up = is_down
        elif action == MouseAction.SCROLL_DOWN:
            self._scroll_down = is_down
        elif action == MouseAction.SCROLL_LEFT:
            self._scroll_left = is_down
        elif action == MouseAction.SCROLL_RIGHT:
            self._scroll_right = is_down
        elif action == MouseAction.ZOOM_IN:
            self._zoom_in = is_down
        elif action == MouseAction.ZOOM_OUT:
            self._zoom_out = is_down
        elif action == MouseAction.SLOW_MODE:
            self._slow = is_down
        elif action == MouseAction.FAST_MODE:
            self._fast = is_down

    def set_left_button(self, is_down: bool) -> None:
        with self._lock:
            if self._left_btn != is_down:
                self._left_btn = is_down
                self._uinput.send_button(BTN_LEFT, is_down)

    def set_right_button(self, is_down: bool) -> None:
        with self._lock:
            if self._right_btn != is_down:
                self._right_btn = is_down
                self._uinput.send_button(BTN_RIGHT, is_down)

    def set_middle_button(self, is_down: bool) -> None:
        with self._lock:
            if self._middle_btn != is_down:
                self._middle_btn = is_down
                self._uinput.send_button(BTN_MIDDLE, is_down)

    def release_all_layer_keys(self) -> None:
        self._up = False
        self._down = False
        self._left = False
        self._right = False
        self._scroll_up = False
        self._scroll_down = False
        self._scroll_left = False
        self._scroll_right = False
        self._zoom_in = False
        self._zoom_out = False
        self._slow = False
        self._fast = False
        self._cancel_scroll = True

        self.set_left_button(False)
        self.set_right_button(False)
        self.set_middle_button(False)

    def start(self) -> None:
        if self._running:
            return
        self._running = True
        self._thread = threading.Thread(target=self._run_loop, name="MagicKeyboard-1000Hz", daemon=True)
        self._thread.start()

    def stop(self) -> None:
        self._running = False
        self.release_all_layer_keys()
        if self._thread is not None:
            self._thread.join(timeout=0.5)
            self._thread = None

    def _run_loop(self) -> None:
        vx = 0.0
        vy = 0.0
        accum_x = 0.0
        accum_y = 0.0
        hold_time = 0.0

        v_scroll = _ScrollAxis(horizontal=False)
        h_scroll = _ScrollAxis(horizontal=True)

        zoom_hold_time = 0.0
        zoom_accum = 0.0
        we_pressed_ctrl = False

        inv_sqrt2 = 0.7071067811865475
        prev_ns = time.monotonic_ns()
        target_interval = 0.001  # 1000 Hz

        try:
            while self._running:
                time.sleep(target_interval)
                now_ns = time.monotonic_ns()
                dt = (now_ns - prev_ns) * 1e-9
                prev_ns = now_ns

                if dt <= 0.0:
                    continue
                if dt > 0.05:
                    dt = 0.05

                cfg = self._config
                speed_mult = 1.0
                if self._slow:
                    speed_mult *= cfg.SlowMultiplier
                if self._fast:
                    speed_mult *= cfg.FastMultiplier

                # --- Cursor physics ---
                tx = float(int(self._right) - int(self._left))
                ty = float(int(self._down) - int(self._up))

                if tx != 0.0 or ty != 0.0:
                    if tx != 0.0 and ty != 0.0:
                        tx *= inv_sqrt2
                        ty *= inv_sqrt2

                    was_stopped = (vx == 0.0 and vy == 0.0)
                    hold_time, target_speed = _compute_smoothstep_speed(
                        hold_time, dt, cfg.InitialSpeed, cfg.MaxSpeed, cfg.RampTimeSeconds, speed_mult
                    )
                    target_vx = tx * target_speed
                    target_vy = ty * target_speed

                    if was_stopped:
                        vx = target_vx
                        vy = target_vy
                        accum_x += tx * 0.6
                        accum_y += ty * 0.6
                    else:
                        alpha = 1.0 - math.exp(-cfg.SteeringResponsiveness * dt)
                        vx += (target_vx - vx) * alpha
                        vy += (target_vy - vy) * alpha
                else:
                    hold_time = 0.0
                    if cfg.ReleaseDamping <= 0.0:
                        vx = 0.0
                        vy = 0.0
                        accum_x = 0.0
                        accum_y = 0.0
                    else:
                        decay = math.exp(-cfg.ReleaseDamping * dt)
                        vx *= decay
                        vy *= decay
                        if abs(vx) < 5.0 and abs(vy) < 5.0:
                            vx = 0.0
                            vy = 0.0
                            accum_x = 0.0
                            accum_y = 0.0

                if vx != 0.0 or vy != 0.0:
                    accum_x += vx * dt
                    accum_y += vy * dt
                    move_x = int(math.trunc(accum_x))
                    move_y = int(math.trunc(accum_y))
                    if move_x != 0 or move_y != 0:
                        accum_x -= move_x
                        accum_y -= move_y
                        self._uinput.send_rel(move_x, move_y)

                # --- Cancel scroll inertia when exiting layer ---
                if self._cancel_scroll:
                    self._cancel_scroll = False
                    v_scroll.reset()
                    h_scroll.reset()

                # --- Zoom (Ctrl + Smooth Wheel) ---
                zoom_dir = int(self._zoom_in) - int(self._zoom_out)
                if zoom_dir != 0:
                    v_scroll.reset()
                    h_scroll.reset()
                    if not we_pressed_ctrl:
                        self._uinput.send_key_down(KEY_LEFTCTRL)
                        we_pressed_ctrl = True
                    zoom_hold_time, zoom_speed = _compute_smoothstep_speed(
                        zoom_hold_time, dt, cfg.ZoomInitialSpeed, cfg.ZoomMaxSpeed, cfg.ZoomRampTimeSeconds, speed_mult
                    )
                    zoom_accum += (zoom_dir * zoom_speed) * dt
                    min_step = max(1, cfg.ZoomQuantum)
                    if abs(zoom_accum) >= min_step:
                        delta = int(math.trunc(zoom_accum))
                        zoom_accum -= delta
                        self._uinput.send_wheel(delta, horizontal=False)
                    continue
                else:
                    zoom_hold_time = 0.0
                    zoom_accum = 0.0
                    if we_pressed_ctrl:
                        self._uinput.send_key_up(KEY_LEFTCTRL)
                        we_pressed_ctrl = False

                # --- Scroll ---
                v_dir = int(self._scroll_up) - int(self._scroll_down)
                h_dir = int(self._scroll_right) - int(self._scroll_left)
                v_scroll.update(self._uinput, cfg, dt, speed_mult, v_dir)
                h_scroll.update(self._uinput, cfg, dt, speed_mult, h_dir)
        finally:
            if we_pressed_ctrl:
                self._uinput.send_key_up(KEY_LEFTCTRL)
