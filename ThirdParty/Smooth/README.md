# Smooth Integration Notice (`fursonek/smooth`)

Ouzen Desktop v4.0.0 bundles **Smooth** as a separate, unmodified executable under `SmoothEngine\smooth.exe` and manages all Smooth configuration directly from inside Ouzen's native Java 21 UI (no external Smooth launcher or wizard popup).

- **Upstream Repository**: https://github.com/fursonek/smooth
- **Pinned Version**: `v0.6.0`
- **Pinned Commit**: `f8599a83c7216d11eca02cb884f4af203839281f`
- **License**: GNU General Public License v3.0 (`SmoothEngine\LICENSE`)
- **Platform**: Windows 11 x64 (Build 22000+)

## Process & Integration Boundary

- `SmoothEngine\smooth.exe` is built from unmodified pinned source commit `f8599a83c7216d11eca02cb884f4af203839281f` via the pure-Rust builder (`crates/ouzen-builder`).
- Ouzen Desktop launches Smooth only when enabled by the user (or if the user explicitly enables Smooth auto-start inside Ouzen).
- Supported CLI commands invoked by Ouzen Desktop:
  - `--try`: Safe side-by-side mode without replacing Explorer's taskbar.
  - `(none)`: Start Smooth with `general.welcomed = true` pre-persisted so Smooth's welcome popup never appears.
  - `--quit`: Request Smooth to exit cleanly.
  - `--restore`: Restore the native Windows Explorer taskbar.
- Single-instance detection mirrors Smooth's FNV-1a 64-bit mutex name (`Local\SmoothShell-{id:016x}`) computed from the lowercase `%LOCALAPPDATA%\Smooth` path.
- Configuration editing in Ouzen's Smooth tab is performed by pure-Rust `crates/ouzen-core/src/smooth_config.rs`, preserving unknown TOML sections and keys, forcing `general.welcomed = true`, and silently reloading Smooth when changes are saved.
- Corresponding source for Smooth is available at the pinned upstream commit above.
