# Ouzen Desktop · Pure Rust + Java 21 Edition

**Version 4.1.0 | Windows 10/11 (64-bit) · Pure Rust + Java 21**

Clean, native, and self-contained. Built with **Rust** for the core engine, Windows integration, SFX installer (`ouzen-setup`), and build orchestrator (`ouzen-builder`), plus **Java 21 (Swing + Java2D via JNI + `jlink`)** for the desktop UI — with **zero HTML, CSS, JS, Python, PowerShell, or NSIS files** in the repository or shipped bundle. Unified under a glowing **Tubelight Navbar** with 4 sections: **Widgets**, **Smooth**, **PecoFence**, and **Settings**.

[Windows release v4.1.0](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.1.0) · [العربية](README.ar.md)

![Ouzen Desktop v4.1.0](docs/screens/v4.1.0/Widgets-Dark-EN.png)

## What's new in 4.1.0

- **Root-cause fixes for immediate launch-and-exit on Windows PCs**:
  - **UCRT `_putenv_s` Java env-var sanitization**: Rust's `std::env::remove_var` only clears the Win32 PEB, leaving UCRT's cached `_environ` table intact. Global `_JAVA_OPTIONS`, `JAVA_TOOL_OPTIONS`, `JDK_JAVA_OPTIONS`, `CLASSPATH`, and `JAVA_HOME` values caused OpenJDK `jvm.dll` to fail `JNI_CreateJavaVM` with `JNI_EINVAL (-6)`. Both layers are now cleared in `crates/ouzen-app/src/jni_host.rs`.
  - **Non-ASCII / Arabic path support**: Added `<activeCodePage>UTF-8</activeCodePage>` to `desktop.manifest` and switched to pure-ASCII relative `-Djava.class.path=OuzenUI.jar` after `set_current_dir(app_dir)` with a `GetShortPathNameW` 8.3 fallback.
  - **Bundled DLL / CRT search precedence**: Prepends `JavaRuntime\bin` and `JavaRuntime\bin\server` to `PATH`, calls `SetDllDirectoryW`, preloads `vcruntime140.dll`, `vcruntime140_1.dll`, `msvcp140.dll`, and `jli.dll`, and loads `jvm.dll` with `LOAD_WITH_ALTERED_SEARCH_PATH`.
  - **Actionable diagnostics instead of silent exits**: Added a Hotspot `vfprintf` hook (`__stdio_common_vsprintf`), JNI exception `toString()` extraction, `Throwable` catching in `OuzenApp`, a rotating 256 KB `%LOCALAPPDATA%\OuzenDesktop\launcher.log`, panic hook, and bilingual `MessageBoxW` dialogs.
  - **Single-instance wake event (`Local\OuzenDesktop.Rust.4.Wake`)**: Re-launching while hidden in the tray wakes the running instance reliably without racing Swing; plus `catch_unwind`/GDI null guards in desktop widgets, file-lock retries (15 × 250ms), and `--dir=` propagation in `ouzen-setup`.
- **Proactive GitHub update check & interactive `UpdatePromptDialog` modal**:
  - Bundles **`jdk.crypto.mscapi`** in `JavaRuntime/` for live HTTPS/TLS verification straight from `jlink`, plus a **`403`/`429` → `302`** GitHub web redirect fallback when the REST API is rate-limited.
  - Checks on startup and every **6 hours**, proactively presenting a **Brex Obsidian + Subtle Neon + Liquid Glass** `UpdatePromptDialog` modal whenever the installed version is outdated — with version/size badges, vector-painted directional arrow (`versionArrow`, zero tofu glyphs in AR/EN), scrollable release notes, live SHA-256 download progress, and one-click silent in-place upgrade.
  - Defers popup display until restore (`pendingPromptOnShow`) when hidden in the system tray.

## Sections

| Section | What you can do |
|---|---|
| Widgets | Browse 12 live widgets or arrange them on the snap-grid canvas (`0`/`8`/`16`/`24`) with a full inspector and Undo/Redo. |
| Smooth | Manage `fursonek/smooth v0.6.0` (`GPL-3.0`) silently via master/safe toggles and edit `config.toml` inside Ouzen without opening its external window. |
| PecoFence | Enable embedded PecoFence to organize desktop icons and view its restyled Brex Obsidian settings inline. |
| Settings | Theme/accent/neon/motion controls, language/tray/startup/grid behavior, GitHub Auto-Updates (SHA-256), engine diagnostics, and backups. |

## Actual screenshots

[Full Arabic and English gallery — 17 actual captures from 4.1.0](docs/screens/v4.1.0/README.md).

| Proactive Update Prompt Modal (EN) | Widgets Gallery (Dark) |
|---|---|
| ![Update Prompt Modal](docs/screens/v4.1.0/Update-Prompt-Dark-EN.png) | ![Widgets Dark](docs/screens/v4.1.0/Widgets-Dark-EN.png) |
| **Live Restyled PecoFence Inline Settings (AR)** | **Integrated Smooth Settings** |
| ![PecoFence Active](docs/screens/v4.1.0/PecoFence-Active-AR.png) | ![Smooth Dark](docs/screens/v4.1.0/Smooth-Dark-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/OuzenDesktop-4.1.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.1.0/SHA256SUMS.txt)

When upgrading from `v4.0.0`, exit the previous version from the tray or run the `v4.1.0` installer directly; `state.json` settings are preserved.

## Building from source (Rust + Java 21 only)

```text
# Requirements: Windows x64, Rust (MSVC), JDK 21 (with jlink)
cargo run --release -p ouzen-builder
```

## Verification

Version `4.1.0` was built on hosted `Windows Server 2025 Datacenter` via GitHub Actions (run `52494702178`, Build `26100.34034`), passing:
- **25 unit tests** in `ouzen-core` + **2 tests** in `ouzen-setup` (including quoted `--dir=` parsing).
- **3 Java 21 test groups** in `OuzenUiTests` (Arabic `MiniJson`, `UpdateService` with `403 -> 302` fallback + SHA-256 verification & tamper rejection, and headless Java2D rendering of all views + `UpdatePromptDialog` in AR/EN).
- Pinned **PecoFence** build & workspace tests (`1,182` passed, `0` failed, `2` ignored, untouched `embedded.patch` SHA-256 `E5C6A99CA2BACA897297B8007AD20F99F46A488E29EEEDAAEBD874BF23005530`).
- Unmodified pinned **`fursonek/smooth v0.6.0`** (`GPL-3.0`) staged as `SmoothEngine\smooth.exe`.
- Strict zero-forbidden-extension audit (`.html`/`.css`/`.js`/`.py`/`.ps1`/`.nsi`/`.bat`/`.cmd`/`.sh`).
- Live HTTPS/TLS check via bundled `jlink` `JavaRuntime` (`HTTPS_STATUS=200`, `HTTPS_TAG=v4.0.0`, `HTTPS_TLS_OK`).
- Real non-`OUZEN_CHECK_UI` smoke test (`REAL_LAUNCH_AND_WAKE_SMOKE_OK`): silent install into Arabic path (`smoke-أوزن-410`), launch from `C:\Windows\System32` with hostile `_JAVA_OPTIONS`/`JAVA_TOOL_OPTIONS`/`JDK_JAVA_OPTIONS`, stay-alive visible window (`pid=7204`), tray hide, second-instance exit 0 waking first instance via named event, clean `launcher.log`, and silent uninstall.
- Live `OUZEN_CHECK_UI=1` bilingual checks: `PecoFence READY` in `766ms`, `inlineAttached=true` in `252ms`, restyled browser skin drawn (`#000710` / `#FF5900` / `Harmattan` / RTL) in `7544ms`, mock `v4.2.0` update detection, and **17 actual screenshots** (`1008×704`).

Not tested on the hosted VM: interactive upgrade from `v4.0.0` on a physical PC, Smooth replacing a real user's Explorer taskbar, multi-monitor hardware, GPU driver variations, and hardware FPS/power benchmarks.

- `OuzenDesktop-4.1.0-x64-Setup.exe` (`45,981,372` bytes) SHA-256: `B995F70DD6AB2E88D62A8D531C9D5DEB8C1F325AA755ACD59C2826CE892DC549`
- `OuzenDesktop-4.1.0-x64-Portable.zip` (`45,425,324` bytes) SHA-256: `E66199F88892664010149D9637FE8EC4D96255E4B0EC6EF1857742D6335E9089`

Project by Osama Mohammad Al-Haj.
