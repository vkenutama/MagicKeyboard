# MagicKeyboard

Engine kontrol mouse, scroll, navigasi, dan layer keyboard **1000Hz** untuk **Windows** dan **Linux**, terinspirasi dari keymap QMK `planck/keymaps/ppy`.

Menjadikan keyboard biasa bekerja seperti keyboard ergonomis terprogram — gerakkan kursor, scroll halus, zoom, kelola jendela, navigasi teks, dan ketik angka/simbol tanpa perlu memindahkan tangan dari *home row*.

---

## Fitur Utama

- **Engine Mouse & Scroll 1000Hz** — *smoothstep acceleration*, normalisasi diagonal, *exponential vector steering*, *release damping*, dan *sub-pixel accumulator*.
- **Dukungan Lintas Platform**
  - **Windows (`MagicKeyboard/`)** — C# (.NET 8) dengan low-level keyboard hook, HUD overlay, System Tray, *Hint Mode* (UI Automation), dan *Multi-Touch Pinch Zoom* (`uiAccess`).
  - **Linux (`MagicKeyboard.Linux/`)** — Python 3 stdlib murni berbasis `evdev` + `uinput` (*zero external dependencies*), kompatibel penuh dengan **Wayland maupun X11**, dan mendukung *high-res scroll wheel*.
  - **Kanata (`kanata.kbd`)** — konfigurasi minimal untuk pengujian cepat dengan [Kanata](https://github.com/jtroo/kanata).
- **Konfigurasi Terpadu (`mouse_config.json`)** — skema konfigurasi sama di Windows dan Linux, lengkap dengan *live reload* (`CapsLock + R`).
- **Fitur Ketik Cepat (`ppy`)** — *Dynamic Macro*, *Shifted Underscoring* (`_`, `-`, ```` ```csharp ````), *Grave Surround* (```` `` ````), dan *Auto-decimal*.
- **Practice Mode** — membantu membiasakan penggunaan layer navigasi & simbol (dapat di-toggle kapan saja dengan `CapsLock + G`).

---

## Struktur Repositori

```text
MagicKeyboard/
├── MagicKeyboard/          # Aplikasi Windows (C# / .NET 8 / WPF + WinForms)
│   ├── Program.cs          # Entry point & System Tray / HUD lifecycle
│   ├── KeyboardHook.cs     # Handler layer keyboard Windows
│   ├── MouseEngine.cs      # Engine fisika mouse, scroll & zoom 1000Hz
│   ├── HintModeController.cs # Hint Mode berbasis UI Automation
│   ├── TouchPinchController.cs # Multi-touch pinch zoom (memerlukan uiAccess)
│   ├── ModeHudOverlay.cs   # HUD overlay & toast notifikasi
│   ├── PpyExtras.cs        # Dynamic macro, shifted underscore & grave surround
│   ├── install_uiaccess.ps1 # Script build, sign & install uiAccess di Windows
│   └── mouse_config.json   # Konfigurasi default Windows
├── MagicKeyboard.Linux/    # Aplikasi Linux (Python 3 stdlib, evdev + uinput)
│   ├── main.py             # Entry point CLI
│   ├── linux_input.py      # Binding evdev & uinput
│   ├── keyboard_hook.py    # Handler layer keyboard Linux
│   ├── mouse_engine.py     # Engine fisika mouse, scroll hi-res & zoom 1000Hz
│   ├── notifier.py         # Notifikasi toast (libnotify / notify-send)
│   ├── setup.sh            # Setup izin /dev/uinput & grup input
│   ├── magickeyboard.service # Unit systemd user service
│   ├── mouse_config.json   # Konfigurasi default Linux
│   └── README.md           # Dokumentasi lengkap versi Linux
├── dist/                   # Binary hasil build Windows (MagicKeyboard.exe)
└── kanata.kbd              # Konfigurasi minimal Kanata
```

---

## Cara Penggunaan

### Windows

Anda dapat langsung menjalankan `dist/MagicKeyboard.exe`, atau build dari source:

```powershell
# Menjalankan dari source
dotnet run --project MagicKeyboard/MagicKeyboard.csproj
```

> **Opsional (Touch Pinch 2 jari di Windows 11):** Agar `InjectSyntheticPointerInput` diizinkan oleh OS, jalankan script berikut sebagai Administrator:
> ```powershell
> .\MagicKeyboard\install_uiaccess.ps1
> ```
> Script akan melakukan *publish* dengan `uiAccess="true"`, membuat & mempercayai sertifikat *self-signed* lokal, menandatangani binary, lalu menyalinnya ke `C:\Program Files\MagicKeyboard`.

### Linux (Wayland & X11)

Hanya membutuhkan **Python 3** bawaan sistem (tanpa `pip install`).

```bash
# 1. Setup izin /dev/uinput & grup input (cukup sekali)
chmod +x MagicKeyboard.Linux/setup.sh MagicKeyboard.Linux/main.py
sudo ./MagicKeyboard.Linux/setup.sh

# 2. Logout dan login ulang agar grup input aktif

# 3. Jalankan (auto-detect semua keyboard fisik)
python3 MagicKeyboard.Linux/main.py
```

Opsi CLI yang tersedia:

```bash
python3 MagicKeyboard.Linux/main.py --list-devices
python3 MagicKeyboard.Linux/main.py --device /dev/input/event3
python3 MagicKeyboard.Linux/main.py --no-notify
```

Lihat [MagicKeyboard.Linux/README.md](MagicKeyboard.Linux/README.md) untuk detail lengkap versi Linux dan setup systemd service.

### Kanata

Jika ingin mencoba versi minimal dengan Kanata:

```bash
kanata -c kanata.kbd
```

---

## Ringkasan Kontrol Utama

### 1. Layer Mouse, Window & Macros (`CapsLock`)

| Kombinasi | Fungsi |
| :--- | :--- |
| Tap `CapsLock` | `Esc` |
| `CapsLock` + `I / J / K / L` | Gerak kursor 1000Hz |
| `CapsLock` + `P / ;` | Scroll vertikal halus |
| `CapsLock` + `U / O` | Scroll horizontal halus |
| `CapsLock` + `Z / X` | Zoom out / Zoom in |
| `CapsLock` + `N / M` | Klik kiri / Klik kanan *(+ `/` klik tengah di Linux)* |
| `CapsLock` + `D / F` | Mode presisi (pelan) / Mode cepat |
| `CapsLock` + `Q / W / E` | Pindah kursor ke monitor kiri / tengah / kanan |
| `CapsLock` + `C / V / 2×Space` | Minimize / Maximize / Close window |
| `CapsLock` + `, / .` | Search / Notifikasi |
| `CapsLock` + `H / Backspace` | `Delete` |
| `CapsLock` + `Tab` | Toggle CapsLock asli |
| `CapsLock` + `A / B / \` | Screenshot / Copy URL / Lock screen |
| `CapsLock` + `T / Y` | Rekam dynamic macro / Putar macro |
| `CapsLock` + `G` | Toggle Practice Mode |
| `CapsLock` + `R` | Live reload `mouse_config.json` |

### 2. Layer Navigasi `_NAV` (`Right Alt`)

| Kombinasi | Fungsi |
| :--- | :--- |
| `RAlt` + `I / J / K / L` | Panah Atas / Kiri / Bawah / Kanan |
| `RAlt` + `1..0, -, =` | `F1` – `F12` |
| `RAlt` + `CapsLock` / `;` | `Ctrl` di dalam Nav / Mode `Ctrl` RAW |
| `RAlt` + `Space` | `Shift` di dalam Nav |
| `RAlt` + `S / D / F / N` | Hapus kata / Backspace / Enter / Delete |
| `RAlt` + `U / O / Y / H` | `Home` / `End` / `PgUp` / `PgDn` |
| `RAlt` + `B / W` | Lompat kata kiri / kanan |
| `RAlt` + `Q / E` | Snap split-screen kiri / kanan |
| `RAlt` + `, / .` | Pindah workspace / virtual desktop kiri / kanan |
| `RAlt` + `Tab` | `Alt + Tab` interaktif |
| `RAlt` + `C / M / X` | Tab kiri / Tab kanan / Tutup tab |

### 3. Layer Angka & Simbol `_LOWER` (`Right Ctrl`)

| Kombinasi | Fungsi |
| :--- | :--- |
| Tap `Right Ctrl` | `Backspace` |
| `RCtrl` + `Q..P` | `1..0` |
| `RCtrl` + `A..;` | `()+=<>-[];` |
| `RCtrl` + `Z../` | `!@#$%^&*{}` |
| `RCtrl` + `Space` | `Shift` di dalam Lower |

### 4. Fitur Ketik Cepat (`ppy`)

- **Tap `Left Shift` 1× / 2× / 3×** → `Space` menghasilkan `_` / `-` / blok ```` ```csharp ````
- **`Left Shift` + `Right Shift`** → menyisipkan ```` `` ```` dan menempatkan kursor di tengah

---

## Konfigurasi (`mouse_config.json`)

Semua parameter kecepatan, akselerasi, scroll, zoom, dan fitur tambahan dapat diatur langsung melalui file `mouse_config.json` di folder masing-masing platform (`MagicKeyboard/` atau `MagicKeyboard.Linux/`).

Setelah mengubah nilai, tekan **`CapsLock + R`** untuk menerapkan perubahan secara langsung tanpa perlu restart.

---

## Catatan Perbedaan Platform

| Fitur | Windows | Linux (Wayland / X11) |
| :--- | :---: | :---: |
| Engine mouse & scroll 1000Hz | ✅ | ✅ (hi-res wheel) |
| Layer `CapsLock`, `RAlt`, `RCtrl` | ✅ | ✅ |
| Fitur ketik cepat (`ppy`) | ✅ | ✅ |
| HUD Overlay & System Tray | ✅ | Toast via `libnotify` |
| Zoom | Multi-touch pinch (`uiAccess`) | `Ctrl` + Smooth Wheel |
| Cursor Warp (`CapsLock + Q/W/E`) | ✅ | ✅ (virtual pointer absolut) |
| Hint Mode (UI Automation) | ✅ | Belum tersedia di Wayland |
