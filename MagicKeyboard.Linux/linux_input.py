"""Pure-stdlib Linux evdev + uinput bindings (no external pip packages needed)."""

from __future__ import annotations

import errno
import fcntl
import glob
import os
import re
import struct
import subprocess
import time
from typing import Optional

# --- ioctl helpers (Linux x86_64/arm64 generic) ---
_IOC_NRBITS = 8
_IOC_TYPEBITS = 8
_IOC_SIZEBITS = 14
_IOC_NRSHIFT = 0
_IOC_TYPESHIFT = _IOC_NRSHIFT + _IOC_NRBITS
_IOC_SIZESHIFT = _IOC_TYPESHIFT + _IOC_TYPEBITS
_IOC_DIRSHIFT = _IOC_SIZESHIFT + _IOC_SIZEBITS

_IOC_NONE = 0
_IOC_WRITE = 1
_IOC_READ = 2


def _IOC(direction: int, ioc_type: int, nr: int, size: int) -> int:
    return (
        (direction << _IOC_DIRSHIFT)
        | (ioc_type << _IOC_TYPESHIFT)
        | (nr << _IOC_NRSHIFT)
        | (size << _IOC_SIZESHIFT)
    )


def _IO(ioc_type: str, nr: int) -> int:
    return _IOC(_IOC_NONE, ord(ioc_type), nr, 0)


def _IOW(ioc_type: str, nr: int, size: int) -> int:
    return _IOC(_IOC_WRITE, ord(ioc_type), nr, size)


def _IOR(ioc_type: str, nr: int, size: int) -> int:
    return _IOC(_IOC_READ, ord(ioc_type), nr, size)


# evdev ioctls
EVIOCGRAB = _IOW("E", 0x90, 4)


def EVIOCGNAME(length: int) -> int:
    return _IOC(_IOC_READ, ord("E"), 0x06, length)


def EVIOCGBIT(ev: int, length: int) -> int:
    return _IOC(_IOC_READ, ord("E"), 0x20 + ev, length)


# uinput ioctls
UI_DEV_CREATE = _IO("U", 1)
UI_DEV_DESTROY = _IO("U", 2)
UI_DEV_SETUP = _IOW("U", 3, 92)  # struct uinput_setup = 8 + 80 + 4 = 92 bytes
UI_ABS_SETUP = _IOW("U", 4, 28)  # struct uinput_abs_setup = 2 + 2(pad) + 24 = 28 bytes
UI_SET_EVBIT = _IOW("U", 100, 4)
UI_SET_KEYBIT = _IOW("U", 101, 4)
UI_SET_RELBIT = _IOW("U", 102, 4)
UI_SET_ABSBIT = _IOW("U", 103, 4)

# struct input_event on 64-bit Linux: timeval(16) + type(2) + code(2) + value(4) = 24 bytes
EVENT_FORMAT = "=qqHHi"
EVENT_SIZE = struct.calcsize(EVENT_FORMAT)

# --- Event types ---
EV_SYN = 0x00
EV_KEY = 0x01
EV_REL = 0x02
EV_ABS = 0x03

SYN_REPORT = 0

# --- Relative axes ---
REL_X = 0x00
REL_Y = 0x01
REL_HWHEEL = 0x06
REL_WHEEL = 0x08
REL_WHEEL_HI_RES = 0x0B
REL_HWHEEL_HI_RES = 0x0C

# --- Absolute axes ---
ABS_X = 0x00
ABS_Y = 0x01
ABS_MAX = 65535

# --- Mouse buttons ---
BTN_LEFT = 0x110
BTN_RIGHT = 0x111
BTN_MIDDLE = 0x112

# --- Keyboard keycodes (from linux/input-event-codes.h) ---
KEY_RESERVED = 0
KEY_ESC = 1
KEY_1 = 2
KEY_2 = 3
KEY_3 = 4
KEY_4 = 5
KEY_5 = 6
KEY_6 = 7
KEY_7 = 8
KEY_8 = 9
KEY_9 = 10
KEY_0 = 11
KEY_MINUS = 12
KEY_EQUAL = 13
KEY_BACKSPACE = 14
KEY_TAB = 15
KEY_Q = 16
KEY_W = 17
KEY_E = 18
KEY_R = 19
KEY_T = 20
KEY_Y = 21
KEY_U = 22
KEY_I = 23
KEY_O = 24
KEY_P = 25
KEY_LEFTBRACE = 26
KEY_RIGHTBRACE = 27
KEY_ENTER = 28
KEY_LEFTCTRL = 29
KEY_A = 30
KEY_S = 31
KEY_D = 32
KEY_F = 33
KEY_G = 34
KEY_H = 35
KEY_J = 36
KEY_K = 37
KEY_L = 38
KEY_SEMICOLON = 39
KEY_APOSTROPHE = 40
KEY_GRAVE = 41
KEY_LEFTSHIFT = 42
KEY_BACKSLASH = 43
KEY_Z = 44
KEY_X = 45
KEY_C = 46
KEY_V = 47
KEY_B = 48
KEY_N = 49
KEY_M = 50
KEY_COMMA = 51
KEY_DOT = 52
KEY_SLASH = 53
KEY_RIGHTSHIFT = 54
KEY_KPASTERISK = 55
KEY_LEFTALT = 56
KEY_SPACE = 57
KEY_CAPSLOCK = 58
KEY_F1 = 59
KEY_F2 = 60
KEY_F3 = 61
KEY_F4 = 62
KEY_F5 = 63
KEY_F6 = 64
KEY_F7 = 65
KEY_F8 = 66
KEY_F9 = 67
KEY_F10 = 68
KEY_NUMLOCK = 69
KEY_SCROLLLOCK = 70
KEY_KP7 = 71
KEY_KP8 = 72
KEY_KP9 = 73
KEY_KPMINUS = 74
KEY_KP4 = 75
KEY_KP5 = 76
KEY_KP6 = 77
KEY_KPPLUS = 78
KEY_KP1 = 79
KEY_KP2 = 80
KEY_KP3 = 81
KEY_KP0 = 82
KEY_KPDOT = 83
KEY_F11 = 87
KEY_F12 = 88
KEY_KATAKANA = 90
KEY_HIRAGANA = 91
KEY_KATAKANAHIRAGANA = 93
KEY_KPENTER = 96
KEY_RIGHTCTRL = 97
KEY_KPSLASH = 98
KEY_SYSRQ = 99  # Print Screen
KEY_RIGHTALT = 100
KEY_HOME = 102
KEY_UP = 103
KEY_PAGEUP = 104
KEY_LEFT = 105
KEY_RIGHT = 106
KEY_END = 107
KEY_DOWN = 108
KEY_PAGEDOWN = 109
KEY_INSERT = 110
KEY_DELETE = 111
KEY_MUTE = 113
KEY_VOLUMEDOWN = 114
KEY_VOLUMEUP = 115
KEY_LEFTMETA = 125
KEY_RIGHTMETA = 126
KEY_NEXTSONG = 163
KEY_PLAYPAUSE = 164
KEY_PREVIOUSSONG = 165

VIRTUAL_DEVICE_NAME = "MagicKeyboard Virtual Device"
ABS_POINTER_DEVICE_NAME = "MagicKeyboard Absolute Pointer"

# US QWERTY mapping from ASCII character -> (keycode, need_shift)
CHAR_TO_KEY: dict[str, tuple[int, bool]] = {
    "`": (KEY_GRAVE, False),
    "~": (KEY_GRAVE, True),
    "!": (KEY_1, True),
    "@": (KEY_2, True),
    "#": (KEY_3, True),
    "$": (KEY_4, True),
    "%": (KEY_5, True),
    "^": (KEY_6, True),
    "&": (KEY_7, True),
    "*": (KEY_8, True),
    "(": (KEY_9, True),
    ")": (KEY_0, True),
    "-": (KEY_MINUS, False),
    "_": (KEY_MINUS, True),
    "=": (KEY_EQUAL, False),
    "+": (KEY_EQUAL, True),
    "[": (KEY_LEFTBRACE, False),
    "{": (KEY_LEFTBRACE, True),
    "]": (KEY_RIGHTBRACE, False),
    "}": (KEY_RIGHTBRACE, True),
    "\\": (KEY_BACKSLASH, False),
    "|": (KEY_BACKSLASH, True),
    ";": (KEY_SEMICOLON, False),
    ":": (KEY_SEMICOLON, True),
    "'": (KEY_APOSTROPHE, False),
    '"': (KEY_APOSTROPHE, True),
    ",": (KEY_COMMA, False),
    "<": (KEY_COMMA, True),
    ".": (KEY_DOT, False),
    ">": (KEY_DOT, True),
    "/": (KEY_SLASH, False),
    "?": (KEY_SLASH, True),
    " ": (KEY_SPACE, False),
    "\n": (KEY_ENTER, False),
    "\t": (KEY_TAB, False),
}

for _idx, _ch in enumerate("1234567890"):
    CHAR_TO_KEY[_ch] = (KEY_1 + _idx, False)

_LETTERS = {
    "a": KEY_A, "b": KEY_B, "c": KEY_C, "d": KEY_D, "e": KEY_E,
    "f": KEY_F, "g": KEY_G, "h": KEY_H, "i": KEY_I, "j": KEY_J,
    "k": KEY_K, "l": KEY_L, "m": KEY_M, "n": KEY_N, "o": KEY_O,
    "p": KEY_P, "q": KEY_Q, "r": KEY_R, "s": KEY_S, "t": KEY_T,
    "u": KEY_U, "v": KEY_V, "w": KEY_W, "x": KEY_X, "y": KEY_Y,
    "z": KEY_Z,
}
for _ch, _kc in _LETTERS.items():
    CHAR_TO_KEY[_ch] = (_kc, False)
    CHAR_TO_KEY[_ch.upper()] = (_kc, True)


def _test_bit(bit: int, bitmask: bytes) -> bool:
    byte_idx = bit // 8
    if byte_idx >= len(bitmask):
        return False
    return bool(bitmask[byte_idx] & (1 << (bit % 8)))


def get_device_name(fd: int) -> str:
    buf = bytearray(256)
    try:
        fcntl.ioctl(fd, EVIOCGNAME(len(buf)), buf)
        return buf.split(b"\x00", 1)[0].decode("utf-8", errors="replace").strip()
    except OSError:
        return "Unknown"


def is_keyboard_device(fd: int, name: str) -> bool:
    """Return True if fd looks like a physical keyboard (not our virtual device)."""
    if name in (VIRTUAL_DEVICE_NAME, ABS_POINTER_DEVICE_NAME):
        return False
    ev_bits = bytearray(4)
    try:
        fcntl.ioctl(fd, EVIOCGBIT(0, len(ev_bits)), ev_bits)
    except OSError:
        return False
    if not _test_bit(EV_KEY, ev_bits):
        return False

    key_bits = bytearray(96)  # enough for bits 0..767
    try:
        fcntl.ioctl(fd, EVIOCGBIT(EV_KEY, len(key_bits)), key_bits)
    except OSError:
        return False

    required = (KEY_A, KEY_Z, KEY_SPACE, KEY_ENTER, KEY_CAPSLOCK)
    return all(_test_bit(kc, key_bits) for kc in required)


def list_input_devices() -> list[tuple[str, str, bool]]:
    """Return list of (path, name, is_keyboard) for accessible /dev/input/event* devices."""
    results: list[tuple[str, str, bool]] = []
    for path in sorted(glob.glob("/dev/input/event*"), key=lambda p: int(p.replace("/dev/input/event", ""))):
        try:
            fd = os.open(path, os.O_RDONLY | os.O_NONBLOCK)
        except OSError:
            continue
        try:
            name = get_device_name(fd)
            is_kb = is_keyboard_device(fd, name)
            results.append((path, name, is_kb))
        finally:
            os.close(fd)
    return results


def find_keyboard_devices() -> list[tuple[str, str]]:
    """Auto-detect all physical keyboard devices."""
    return [(path, name) for path, name, is_kb in list_input_devices() if is_kb]


def grab_device(fd: int) -> None:
    fcntl.ioctl(fd, EVIOCGRAB, struct.pack("i", 1))


def ungrab_device(fd: int) -> None:
    try:
        fcntl.ioctl(fd, EVIOCGRAB, struct.pack("i", 0))
    except OSError:
        pass


def read_events(fd: int) -> list[tuple[int, int, int]]:
    """Read available (ev_type, code, value) tuples from non-blocking evdev fd."""
    events: list[tuple[int, int, int]] = []
    while True:
        try:
            data = os.read(fd, EVENT_SIZE * 64)
        except BlockingIOError:
            break
        except OSError as exc:
            if exc.errno in (errno.EAGAIN, errno.EWOULDBLOCK):
                break
            raise
        if not data:
            break
        for offset in range(0, len(data) - (len(data) % EVENT_SIZE), EVENT_SIZE):
            _sec, _usec, ev_type, code, value = struct.unpack_from(EVENT_FORMAT, data, offset)
            events.append((ev_type, code, value))
    return events


class UInputDevice:
    """Combined virtual keyboard + mouse device backed by /dev/uinput."""

    def __init__(self, name: str = VIRTUAL_DEVICE_NAME) -> None:
        self.name = name
        self.fd: Optional[int] = None
        self._open_and_setup()

    def _open_and_setup(self) -> None:
        self.fd = os.open("/dev/uinput", os.O_WRONLY | os.O_NONBLOCK)
        try:
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_SYN)
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_KEY)
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_REL)

            # Register standard keyboard keys (1..248)
            for kc in range(1, 249):
                fcntl.ioctl(self.fd, UI_SET_KEYBIT, kc)

            # Register mouse buttons
            for btn in (BTN_LEFT, BTN_RIGHT, BTN_MIDDLE):
                fcntl.ioctl(self.fd, UI_SET_KEYBIT, btn)

            # Register relative mouse & hi-res scroll axes
            for rel in (REL_X, REL_Y, REL_WHEEL, REL_HWHEEL, REL_WHEEL_HI_RES, REL_HWHEEL_HI_RES):
                fcntl.ioctl(self.fd, UI_SET_RELBIT, rel)

            # struct uinput_setup: bustype=0x03 (USB), vendor, product, version, name[80], ff_effects_max
            encoded_name = self.name.encode("utf-8")[:79]
            setup = struct.pack("=HHHH80sI", 0x03, 0x1D6B, 0x0002, 1, encoded_name, 0)
            fcntl.ioctl(self.fd, UI_DEV_SETUP, setup)
            fcntl.ioctl(self.fd, UI_DEV_CREATE)
            # Give compositor/libinput a brief moment to register the new virtual device
            time.sleep(0.15)
        except Exception:
            os.close(self.fd)
            self.fd = None
            raise

    def _write_events(self, events: list[tuple[int, int, int]]) -> None:
        if self.fd is None or not events:
            return
        chunks = [struct.pack(EVENT_FORMAT, 0, 0, t, c, v) for t, c, v in events]
        chunks.append(struct.pack(EVENT_FORMAT, 0, 0, EV_SYN, SYN_REPORT, 0))
        payload = b"".join(chunks)
        try:
            os.write(self.fd, payload)
        except OSError:
            pass

    def send_key(self, code: int, value: int) -> None:
        """value: 0 = release, 1 = press, 2 = repeat."""
        self._write_events([(EV_KEY, code, value)])

    def send_key_down(self, code: int) -> None:
        self.send_key(code, 1)

    def send_key_up(self, code: int) -> None:
        self.send_key(code, 0)

    def tap_key(self, code: int) -> None:
        self._write_events([
            (EV_KEY, code, 1),
            (EV_KEY, code, 0),
        ])

    def send_chord(self, key: int, *modifiers: int) -> None:
        evs: list[tuple[int, int, int]] = []
        for m in modifiers:
            evs.append((EV_KEY, m, 1))
        evs.append((EV_KEY, key, 1))
        evs.append((EV_KEY, key, 0))
        for m in reversed(modifiers):
            evs.append((EV_KEY, m, 0))
        self._write_events(evs)

    def send_char(self, ch: str) -> None:
        mapping = CHAR_TO_KEY.get(ch)
        if not mapping:
            return
        kc, need_shift = mapping
        if need_shift:
            self.send_chord(kc, KEY_LEFTSHIFT)
        else:
            self.tap_key(kc)

    def send_text(self, text: str) -> None:
        for ch in text:
            self.send_char(ch)
            time.sleep(0.002)

    def send_button(self, btn: int, is_down: bool) -> None:
        self._write_events([(EV_KEY, btn, 1 if is_down else 0)])

    def send_rel(self, dx: int, dy: int) -> None:
        evs: list[tuple[int, int, int]] = []
        if dx:
            evs.append((EV_REL, REL_X, dx))
        if dy:
            evs.append((EV_REL, REL_Y, dy))
        self._write_events(evs)

    def send_wheel(self, delta_hi_res: int, horizontal: bool = False) -> None:
        """Send high-resolution scroll wheel event (120 units = 1 notch).

        Also tracks whole-notch accumulation when callers need REL_WHEEL fallback.
        """
        if delta_hi_res == 0:
            return
        axis = REL_HWHEEL_HI_RES if horizontal else REL_WHEEL_HI_RES
        self._write_events([(EV_REL, axis, delta_hi_res)])

    def close(self) -> None:
        if self.fd is not None:
            try:
                fcntl.ioctl(self.fd, UI_DEV_DESTROY)
            except OSError:
                pass
            try:
                os.close(self.fd)
            except OSError:
                pass
            self.fd = None


class AbsolutePointerDevice:
    """Dedicated virtual EV_ABS pointer for absolute cursor warping on Wayland/X11."""

    def __init__(self, name: str = ABS_POINTER_DEVICE_NAME) -> None:
        self.name = name
        self.fd: Optional[int] = None
        self._open_and_setup()

    def _open_and_setup(self) -> None:
        self.fd = os.open("/dev/uinput", os.O_WRONLY | os.O_NONBLOCK)
        try:
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_SYN)
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_KEY)
            fcntl.ioctl(self.fd, UI_SET_EVBIT, EV_ABS)
            fcntl.ioctl(self.fd, UI_SET_KEYBIT, BTN_LEFT)

            for axis in (ABS_X, ABS_Y):
                fcntl.ioctl(self.fd, UI_SET_ABSBIT, axis)
                # struct uinput_abs_setup: code(H), pad(2x), value, minimum, maximum, fuzz, flat, resolution (6i)
                abs_setup = struct.pack("=Hxx6i", axis, 0, 0, ABS_MAX, 0, 0, 0)
                fcntl.ioctl(self.fd, UI_ABS_SETUP, abs_setup)

            encoded_name = self.name.encode("utf-8")[:79]
            setup = struct.pack("=HHHH80sI", 0x03, 0x1D6B, 0x0003, 1, encoded_name, 0)
            fcntl.ioctl(self.fd, UI_DEV_SETUP, setup)
            fcntl.ioctl(self.fd, UI_DEV_CREATE)
            time.sleep(0.10)
        except Exception:
            os.close(self.fd)
            self.fd = None
            raise

    def warp_normalized(self, norm_x: float, norm_y: float) -> None:
        """Warp cursor to normalized desktop coordinates in [0.0, 1.0]."""
        if self.fd is None:
            return
        ax = int(round(max(0.0, min(1.0, norm_x)) * ABS_MAX))
        ay = int(round(max(0.0, min(1.0, norm_y)) * ABS_MAX))
        payload = b"".join([
            struct.pack(EVENT_FORMAT, 0, 0, EV_ABS, ABS_X, ax),
            struct.pack(EVENT_FORMAT, 0, 0, EV_ABS, ABS_Y, ay),
            struct.pack(EVENT_FORMAT, 0, 0, EV_SYN, SYN_REPORT, 0),
        ])
        try:
            os.write(self.fd, payload)
        except OSError:
            pass

    def close(self) -> None:
        if self.fd is not None:
            try:
                fcntl.ioctl(self.fd, UI_DEV_DESTROY)
            except OSError:
                pass
            try:
                os.close(self.fd)
            except OSError:
                pass
            self.fd = None


def get_active_monitors() -> list[tuple[int, int, int, int, bool]]:
    """Return active logical monitors as (x, y, width, height, is_primary) sorted left-to-right."""
    env = dict(os.environ)
    env.setdefault("DBUS_SESSION_BUS_ADDRESS", f"unix:path=/run/user/{os.getuid()}/bus")
    try:
        out = subprocess.check_output(
            [
                "gdbus", "call", "--session",
                "--dest", "org.gnome.Mutter.DisplayConfig",
                "--object-path", "/org/gnome/Mutter/DisplayConfig",
                "--method", "org.gnome.Mutter.DisplayConfig.GetCurrentState",
            ],
            env=env,
            text=True,
            timeout=1.5,
            stderr=subprocess.DEVNULL,
        )
    except (OSError, subprocess.SubprocessError):
        return [(0, 0, 1, 1, True)]

    current_modes: dict[str, tuple[int, int]] = {}
    headers = list(re.finditer(r"\(\('([^']+)',\s*'[^']*',\s*'[^']*',\s*'[^']*'\),\s*\[", out))
    for i, hm in enumerate(headers):
        conn = hm.group(1)
        start = hm.end()
        end = headers[i + 1].start() if i + 1 < len(headers) else len(out)
        chunk = out[start:end]
        mm = re.search(
            r"\('[^']+',\s*(\d+),\s*(\d+),\s*[^,]+,\s*[^,]+,\s*\[[^\]]*\],\s*\{[^}]*'is-current':\s*<true>[^}]*\}\)",
            chunk,
        )
        if mm:
            current_modes[conn] = (int(mm.group(1)), int(mm.group(2)))

    lm_match = re.search(r"'layout-mode':\s*<uint32\s+(\d+)>", out)
    layout_mode = int(lm_match.group(1)) if lm_match else 1

    monitors: list[tuple[int, int, int, int, bool]] = []
    for m in re.finditer(
        r"\((-?\d+),\s*(-?\d+),\s*([0-9.]+),\s*uint32\s+(\d+),\s*(true|false),\s*\[\('([^']+)'",
        out,
    ):
        x, y = int(m.group(1)), int(m.group(2))
        scale = float(m.group(3))
        transform = int(m.group(4))
        primary = m.group(5) == "true"
        conn = m.group(6)
        w, h = current_modes.get(conn, (1920, 1080))
        if transform in (1, 3, 5, 7):
            w, h = h, w
        if layout_mode == 1 and scale > 0:
            w = int(round(w / scale))
            h = int(round(h / scale))
        monitors.append((x, y, max(1, w), max(1, h), primary))

    if not monitors:
        return [(0, 0, 1, 1, True)]

    monitors.sort(key=lambda item: (item[0], item[1]))
    return monitors
