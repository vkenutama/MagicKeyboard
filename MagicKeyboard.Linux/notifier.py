"""Lightweight Linux desktop notification / toast helper."""

from __future__ import annotations

import shutil
import subprocess
import threading
import time
from typing import Optional


class Notifier:
    """Shows compact toast notifications via libnotify (gi) or notify-send, with fallback to stdout."""

    def __init__(self, enabled: bool = True) -> None:
        self.enabled = enabled
        self._last_toast_time = 0.0
        self._notify_obj = None
        self._use_gi = False
        self._notify_send_path = shutil.which("notify-send")

        if not enabled:
            return

        try:
            import gi

            gi.require_version("Notify", "0.7")
            from gi.repository import Notify

            Notify.init("MagicKeyboard")
            self._notify_obj = Notify.Notification.new("MagicKeyboard", "", "input-keyboard")
            self._notify_obj.set_timeout(1500)
            self._use_gi = True
        except Exception:
            self._use_gi = False

    def show_toast(self, message: str, force: bool = False) -> None:
        now = time.monotonic()
        if not force and (now - self._last_toast_time) < 0.25:
            return
        self._last_toast_time = now

        print(f"[HUD] {message}", flush=True)
        if not self.enabled:
            return

        def _send() -> None:
            if self._use_gi and self._notify_obj is not None:
                try:
                    self._notify_obj.update("MagicKeyboard", message, "input-keyboard")
                    self._notify_obj.show()
                    return
                except Exception:
                    pass
            if self._notify_send_path:
                try:
                    subprocess.run(
                        [
                            self._notify_send_path,
                            "-a",
                            "MagicKeyboard",
                            "-t",
                            "1500",
                            "-h",
                            "string:x-canonical-private-synchronous:magickeyboard",
                            "MagicKeyboard",
                            message,
                        ],
                        stdout=subprocess.DEVNULL,
                        stderr=subprocess.DEVNULL,
                        check=False,
                    )
                except Exception:
                    pass

        threading.Thread(target=_send, daemon=True).start()

    def show_capslock_toast(self, is_on: bool) -> None:
        self.show_toast("CAPSLOCK ON" if is_on else "CAPSLOCK OFF", force=True)

    def close(self) -> None:
        if self._use_gi:
            try:
                from gi.repository import Notify

                Notify.uninit()
            except Exception:
                pass
