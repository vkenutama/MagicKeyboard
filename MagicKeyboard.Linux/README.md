# MagicKeyboard for Linux

Versi Linux dari **MagicKeyboard** (dibuat terpisah di folder `MagicKeyboard.Linux/` tanpa menyentuh file Windows lama).

Bekerja langsung di level kernel Linux menggunakan **`evdev` + `uinput`**, sehingga:
- **Kompatibel penuh dengan Wayland maupun X11** (Ubuntu/GNOME, Sway, Hyprland, KDE, dll.)
- **Zero external dependencies** — hanya butuh Python 3 bawaan sistem (tanpa `pip install`, tanpa `dotnet`, tanpa `gcc`)
- **Engine mouse & scroll 1000Hz** dengan rumus fisika yang sama: *smoothstep acceleration*, normalisasi diagonal, *exponential vector steering*, *release damping*, *sub-pixel accumulator*, dan **high-res scroll wheel** (`REL_WHEEL_HI_RES` / `REL_HWHEEL_HI_RES`).
- **Skema `mouse_config.json` sama** dengan versi Windows.

## Struktur File

- `main.py` — entry point CLI (`--list-devices`, `--device`, `--config`, `--no-notify`)
- `linux_input.py` — binding `evdev` & `uinput` murni Python stdlib
- `mouse_engine.py` — loop fisika mouse, scroll, & zoom 1000Hz
- `keyboard_hook.py` — handler semua layer (`CapsLock`, `RightAlt`, `RightCtrl`, `Practice Mode`)
- `ppy_extras.py` — *Dynamic Macro*, *Shifted Underscoring* (`_`, `-`, ```` ```csharp ````), *Grave Surround* (```` `` ````)
- `notifier.py` — notifikasi toast ringan (`libnotify` / `notify-send`)
- `config.py` — loader `mouse_config.json`
- `mouse_config.json` — konfigurasi default Linux
- `setup.sh` — setup izin `/dev/uinput` & grup `input`

## Setup Pertama Kali

Agar bisa dijalankan tanpa `sudo`, jalankan sekali:

```bash
chmod +x MagicKeyboard.Linux/setup.sh MagicKeyboard.Linux/main.py
sudo ./MagicKeyboard.Linux/setup.sh
```

Lalu **logout dan login ulang** agar grup `input` aktif.

## Cara Menjalankan

```bash
# Cek daftar keyboard yang terdeteksi
python3 MagicKeyboard.Linux/main.py --list-devices

# Jalankan (auto-detect semua keyboard fisik)
python3 MagicKeyboard.Linux/main.py

# Atau pilih keyboard tertentu saja
python3 MagicKeyboard.Linux/main.py --device /dev/input/event3
```

Untuk uji cepat sebelum logout/login ulang:

```bash
sudo python3 MagicKeyboard.Linux/main.py
```

Tekan `Ctrl+C` di terminal untuk berhenti (semua keyboard fisik otomatis di-*ungrab* dengan aman).

## Kontrol Utama

### Layer Mouse / Window / Macros (`CapsLock`)
- **Tap `CapsLock`** → `Esc`
- **`CapsLock` + `I / J / K / L`** → gerak kursor 1000Hz
- **`CapsLock` + `P / ;`** → scroll vertikal halus (hi-res)
- **`CapsLock` + `U / O`** → scroll horizontal halus (hi-res)
- **`CapsLock` + `Z / X`** → zoom out / zoom in (`Ctrl + Smooth Wheel`)
- **`CapsLock` + `N / M / /`** → klik kiri / klik kanan / klik tengah
- **`CapsLock` + `D / F`** → mode presisi (pelan) / mode cepat
- **`CapsLock` + `H / Backspace`** → `Delete`
- **`CapsLock` + `Tab`** → toggle CapsLock asli (dengan toast)
- **`CapsLock` + `C / V / 2×Space`** → minimize (`Super+H`) / maximize (`Alt+F10`) / close (`Alt+F4`)
- **`CapsLock` + `Q / W / E`** → warp kursor ke monitor kiri / tengah / kanan (saat 1 monitor aktif: posisi 25% / 50% / 75% layar)
- **`CapsLock` + `, / .`** → Search (`Super`) / Notifikasi (`Super+V`)
- **`CapsLock` + `A / B / \`** → screenshot (`PrintScreen`) / copy URL / lock screen (`Super+L`)
- **`CapsLock` + `T / Y`** → rekam dynamic macro / putar macro
- **`CapsLock` + `G / R`** → toggle Practice Mode / live reload `mouse_config.json`
- **`CapsLock` + `7 / 8 / 9 / 0 / - / =`** → Prev / Play-Pause / Next / Mute / Vol- / Vol+

### Layer Navigasi `_NAV` (`Right Alt`)
- **`RAlt` + `I / J / K / L`** → Arrow Up / Left / Down / Right
- **`RAlt` + `1..0, -, =`** → `F1..F12`
- **`RAlt` + `CapsLock`** → `Ctrl` di dalam Nav | **`;`** → mode `Ctrl` RAW
- **`RAlt` + `Space`** → `Shift` di dalam Nav
- **`RAlt` + `S / D / F / N`** → hapus kata (`Ctrl+Bksp`) / Backspace / Enter / Delete
- **`RAlt` + `U / O / Y / H`** → Home / End / PageUp / PageDown
- **`RAlt` + `B / W`** → lompat kata kiri / kanan
- **`RAlt` + `Q / E`** → snap split-screen kiri / kanan (`Super+Left/Right`)
- **`RAlt` + `, / .`** → pindah workspace kiri / kanan (`Ctrl+Alt+Left/Right`)
- **`RAlt` + `Tab`** → `Alt+Tab` interaktif
- **`RAlt` + `C / M / X`** → tab kiri / tab kanan / tutup tab
- **`RAlt` + `A / G`** → autocomplete (`Ctrl+Space`) / quick fix (`Ctrl+.`)

### Layer Angka & Simbol `_LOWER` (`Right Ctrl`)
- **Tap `Right Ctrl`** → `Backspace`
- **`RCtrl` + `Q..P`** → `1..0`
- **`RCtrl` + `A..;`** → `()+=<>-[];`
- **`RCtrl` + `Z../`** → `!@#$%^&*{}`
- **`RCtrl` + `Tab / Caps / RShift / ' / -`** → `` ` `` / `~` / `\` / `_` / `_`
- **`RCtrl` + `Space`** → `Shift` di dalam Lower
- **Auto-decimal:** tekan `.` tepat setelah angka menghasilkan `.` (bukan `{`)

### Fitur Ketik Cepat (`ppy`)
- **Tap `Left Shift` 1× / 2× / 3×** → `Space` menjadi `_` / `-` / blok ```` ```csharp ````
- **`Left Shift` + `Right Shift`** → menyisipkan ```` `` ```` dan meletakkan kursor di tengah

## Catatan Wayland / Linux
- **Hint Mode (UI Automation):** belum di-porting di versi awal ini karena Linux Wayland tidak menyediakan API global tunggal setara Windows UI Automation untuk semua aplikasi.
- **Touch Pinch 2 jari:** di Linux menggunakan `Ctrl + Smooth Wheel` (`REL_WHEEL_HI_RES`), bekerja lancar di browser, editor, PDF viewer, dan app foto.
- **Cursor Warp (`CapsLock+Q/W/E`):** menggunakan device virtual pointer absolut terpisah (`EV_ABS`: `ABS_X`/`ABS_Y`) di `/dev/uinput` dan membaca monitor aktif via `org.gnome.Mutter.DisplayConfig.GetCurrentState`. Saat 1 monitor aktif, kursor melompat ke 25% / 50% / 75% lebar layar (vertikal 50%). Saat >1 monitor aktif, kursor melompat ke tengah monitor kiri/kanan.
- **Practice Mode:** default `false` di `mouse_config.json` Linux agar langsung nyaman dipakai; bisa di-toggle kapan saja dengan **`CapsLock + G`**.

