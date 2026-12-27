# Ouzen Desktop · Pure Rust + Java 21 Edition

**Version 4.0.0 | Windows 10/11 (64-bit) · Pure Rust + Java 21**

Clean, native, and self-contained. Rebuilt with **Rust** for the core engine, Windows integration, SFX installer (`ouzen-setup`), and build orchestrator (`ouzen-builder`), plus **Java 21 (Swing + Java2D via JNI + `jlink`)** for the desktop UI — with **all HTML, CSS, JS, Python, PowerShell, and NSIS files removed** from the repository and shipped bundle. Unified under a glowing **Tubelight Navbar** with 4 sections: **Widgets**, **Smooth**, **PecoFence**, and **Settings**.

[Windows release v4.0.0](https://github.com/osama2005/Ouzen-Desktop/releases/tag/v4.0.0) · [العربية](README.ar.md)

![Ouzen Desktop v4.0.0](docs/screens/v4.0.0/Widgets-Dark-EN.png)

## What's new in 4.0.0

- **Pure Rust + Java 21 Stack Only**: Removed WebView (`tao`/`wry`/HTML/CSS/JS), Python, PowerShell, and NSIS entirely. Powered by zero-dependency `ouzen-core`, native `ouzen-app` (Win32 + JNI), pure-Rust `ouzen-setup` (`OUZSET40` SFX installer/uninstaller), pure-Rust `ouzen-builder`, and a `jlink`-bundled **Java 21** UI (`JavaRuntime/` + `OuzenUI.jar`).
- **GitHub Auto-Update Detection & Verified Upgrades**: Checks `osama2005/Ouzen-Desktop` latest releases via `java.net.http.HttpClient`, displays a header badge, dismissible banner, and highlighted Settings card with release notes, downloads the installer, verifies its **SHA-256** checksum (rejecting tampered payloads), and launches the silent upgrader.
- **Restyled PecoFence Embedded Settings**: Updated `ThirdParty/PecoFence/embedded.patch` (SHA-256: `E5C6A99CA2BACA897297B8007AD20F99F46A488E29EEEDAAEBD874BF23005530`) to replace legacy `#E8FF39` lime monitor SVGs and flat styling with a cohesive **Brex Obsidian + Neon + Liquid Glass** theme and hexagonal prism emblem. Verified live on `Windows Server 2025`: engine `READY` in `818ms`, inline attach in `259ms`, bundled Harmattan fonts (`400`/`600`) loaded, and restyled HTML drawn (`#000710` / `#FF5900` / RTL).
- **Integrated Smooth Settings Inside Ouzen (No External Window)**: Removes external Smooth window launchers in favor of a master ON/OFF switch, Safe (`--try`) toggle, startup toggle, live miniature bar preview, and a full 4-category native editor for `%LOCALAPPDATA%\Smooth\config.toml` that forces `general.welcomed = true` and reloads Smooth silently on save.
- **Bilingual RTL/LTR & Light/Dark Polish**: Clamps window bounds to the desktop work area (`1008×704` on `1024×768`), replaces `BoxLayout` with width-tracking `ScrollablePanel` + `GridBagLayout` for full-width RTL/LTR cards and inspector rows, fixes `JComboBox` rendering with vector chevron arrows, removes `bidi` tofu boxes in Windows `Consolas`, prevents `DestroyJavaVM` exit hangs, and matches title-bar icons to Light mode.

## Sections

| Section | What you can do |
|---|---|
| Widgets | Browse 12 live widgets or arrange them on the snap-grid canvas (`0`/`8`/`16`/`24`) with a full inspector and Undo/Redo. |
| Smooth | Manage `fursonek/smooth v0.6.0` (`GPL-3.0`) silently via master/safe toggles and edit `config.toml` inside Ouzen without opening its external window. |
| PecoFence | Enable embedded PecoFence to organize desktop icons and view its restyled Brex Obsidian settings inline. |
| Settings | Theme/accent/neon/motion controls, language/tray/startup/grid behavior, GitHub Auto-Updates (SHA-256), engine diagnostics, and backups. |

## Actual screenshots

[Full Arabic and English gallery — 15 actual captures from 4.0.0](docs/screens/v4.0.0/README.md).

| Widgets Gallery (Dark) | Live Restyled PecoFence Inline Settings (AR) |
|---|---|
| ![Widgets Dark](docs/screens/v4.0.0/Widgets-Dark-EN.png) | ![PecoFence Active](docs/screens/v4.0.0/PecoFence-Active-AR.png) |
| **Integrated Smooth Settings** | **GitHub Auto-Updates & Diagnostics** |
| ![Smooth Dark](docs/screens/v4.0.0/Smooth-Dark-EN.png) | ![Settings Updates](docs/screens/v4.0.0/Settings-Updates-Dark-EN.png) |

## Installation

- [EXE installer](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.0.0/OuzenDesktop-4.0.0-x64-Setup.exe)
- [Portable ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.0.0/OuzenDesktop-4.0.0-x64-Portable.zip)
- [Source ZIP](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.0.0/OuzenDesktop-4.0.0-Source.zip)
- [SHA256SUMS.txt](https://github.com/osama2005/Ouzen-Desktop/releases/download/v4.0.0/SHA256SUMS.txt)

If upgrading from `v3.0.0`, exit the previous version from the system tray first; `state.json` migrates cleanly to `v4`.

## Building from source (Rust + Java 21 only)

```text
# Requirements: Windows x64, Rust (MSVC), JDK 21 (with jlink)
cargo run --release -p ouzen-builder
```

## Verification

Version `4.0.0` was built on hosted `Windows Server 2025` via GitHub Actions (run `52119977771`, Build 26100), passing:
- **25 unit tests** in `ouzen-core` (state `v2/v3 -> v4` migration, Smooth `config.toml` + `welcomed = true`, backups, diagnostics, GitHub update semver & SHA-256 parsing, astronomical Prayer Times, Brex theme payloads) + **1 test** in `ouzen-setup`.
- **3 Java 21 test groups** in `OuzenUiTests` (Arabic `MiniJson`, `UpdateService` against a local `HttpServer` verifying valid SHA-256 and rejecting tampered bytes, and headless Java2D rendering of all views in AR/EN).
- Pinned **PecoFence** build & workspace tests with the restyled Brex patch (`1,182` passed, `0` failed, `2` ignored, `embedded.patch` SHA-256 `E5C6A99CA2BACA897297B8007AD20F99F46A488E29EEEDAAEBD874BF23005530`).
- Unmodified pinned **`fursonek/smooth v0.6.0`** (`GPL-3.0`) staged as `SmoothEngine\smooth.exe` with verified x64 PE.
- Strict zero-forbidden-extension audit (`.html`/`.css`/`.js`/`.py`/`.ps1`/`.nsi`/`.bat`/`.sh`) on both repository and staged bundle.
- Silent installer & uninstaller smoke test (`INSTALL_UNINSTALL_SMOKE_OK`).
- Live `OUZEN_CHECK_UI=1` bilingual checks: Rust diagnostics (`javaBundled=true`, `jarPresent=true`), backups, Smooth config save (`welcomed=true`), mock `v4.1.0` update detection, live `pecofence.exe` smoke (`READY` in `818ms`, `inlineAttached=true` in `259ms`, restyled browser skin drawn `#000710` / `#FF5900` / `Harmattan` / RTL in `6517ms`), and **15 actual screenshots** (`1008×704`).

Not tested on the hosted VM: interactive upgrade from `v3.0.0`, Smooth replacing a physical user's Explorer taskbar, multi-monitor hardware, and hardware FPS/power benchmarks.

- `OuzenDesktop-4.0.0-x64-Setup.exe` SHA-256: `FEB5A6C12C6B41D988A59D1DD68C5122AE2E9FF3D7A246B682C625DD3936CA89`
- `OuzenDesktop-4.0.0-x64-Portable.zip` SHA-256: `66B625812CEC1A9490AA730C5F4702895B60A0FD22113CD31338ED16F5C73B4E`

Project by Osama Mohammad Al-Haj.
