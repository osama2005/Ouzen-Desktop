# Smooth Integration Notice (`fursonek/smooth`)

Ouzen Desktop v3.0.0 bundles **Smooth** as a separate, unmodified executable under `SmoothEngine\smooth.exe` and communicates with it strictly via documented CLI flags and its user configuration file (`%LOCALAPPDATA%\Smooth\config.toml`).

- **Upstream Repository**: https://github.com/fursonek/smooth
- **Pinned Version**: `v0.6.0`
- **Pinned Commit**: `f8599a83c7216d11eca02cb884f4af203839281f`
- **License**: GNU General Public License v3.0 (`SmoothEngine\LICENSE`)
- **Platform**: Windows 11 x64 (Build 22000+)

## Process & Integration Boundary

- `SmoothEngine\smooth.exe` is built from unmodified pinned source commit `f8599a83c7216d11eca02cb884f4af203839281f` via `build/Build-Smooth.ps1`.
- Ouzen Desktop launches Smooth only when requested by the user (or if the user explicitly enables Smooth auto-start in the Smooth section).
- Supported CLI commands invoked by Ouzen Desktop:
  - `--try`: Safe side-by-side trial mode without replacing Explorer's taskbar.
  - `(none)`: Start Smooth in normal mode or open Smooth's own settings window.
  - `--quit`: Request Smooth to exit cleanly.
  - `--restore`: Restore the native Windows Explorer taskbar.
- Single-instance detection mirrors Smooth's FNV-1a 64-bit mutex name (`Local\SmoothShell-{id:016x}`) computed from the lowercase `%LOCALAPPDATA%\Smooth` path.
- Configuration editing in Ouzen's Smooth tab is performed by Ouzen's Python 3.12 worker (`python/ouzen_py/smooth_config.py`), preserving unknown TOML sections and keys.
- Corresponding source for Smooth is available at the pinned upstream commit above.
