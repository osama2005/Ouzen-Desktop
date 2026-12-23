# Native widget reference review
Base: v1.3.0, source tree 85892455343e17503f6cc8b3bd8affd8efe58f36.
The eight new, distinct selectable live faces are additive. No existing widget ID, profile schema or legacy settings are replaced.

| Owner image (filename) | Rendered family | Actual behavior and limits |
|---|---|---|
| 1000015788.jpg | Instrument gauge | Round ticked meter, click to cycle Windows CPU, RAM and GPU. No vehicle, route, radio, exercise or AQI readings. |
| 1000015787.jpg | Instrument gauge / Bento | High-contrast ring and sectional shapes. Metrics are local; no compass, navigation or system toggles implied. |
| 1000015786.jpg | Metro time | Large local numbers, clock hands and date; click 12/24 hours. No weather, watch or phone sensors. |
| 1000015783.jpg | Metro time / Bento | Separate tinted blocks for time/date/power; no pretend cities, steps or weather. |
| 1000015784.jpg | Bento dashboard | Monochrome capsule/card composition with red accent, actual time/date and battery; no photos or earbud telemetry. |
| 1000015785.jpg | Bento / Zen audio | Radio-like split controls and dark round analog face; media controls use Windows media keys. |
| 1000015780.jpg | Prism progress | Color/segment progress card, toggles real day progress vs. battery. No heart rate, calories or health tracking. |
| 1000015781.jpg | Glass focus / Prism progress | Translucent tiles, paired real timer buttons and segmented display. No reproduced icon pack or third-party app controls. |
| 1000015782.jpg | Dot matrix clock | Actual local dot-matrix time and localized date, 12/24-hour toggle; not a mobile launcher or screen time monitor. |
| 1000015779.jpg | Zen audio / Glass focus | Purple media controls and local focus timer. No Spotify branding/metadata, calendar integration or OS quiet-mode change. |
| 1000015778.jpg | Terminal telemetry | Amber grid/sparkline of measured CPU/RAM, toggled on click; no unrelated dashboard sensors, reconstructed artwork or synthetic history. |

Device readings may be unavailable (dash), including battery on mains-only hardware. Each family respects the existing panel light/dark option and Arabic strings (numeral controls retain native numeric order). Motion and audio collection use the existing visibility, battery and busy-system gates, while new non-audio cards use the existing 1s/4s heartbeat (paint on changed data where applicable); resource history stays capped at 42. Fixed-size live gallery previews are not interactive. Installed widgets are interactive at runtime.

Linux portable helper test: `c++ -std=c++20 -Wall -Wextra -Wpedantic -Werror Ouzen.Desktop.Tests/ReferenceFacesTests.cpp -o /tmp/reference-faces-test && /tmp/reference-faces-test`. Windows QA still required: build full core and WinUI, launch all eight cards in both modes and languages; click controls, confirm unknown power on desktop/no audio, test actual audio session and verify saved legacy profile contents; test English/Arabic date text at 100% and 150% DPI, and confirm no audio/animation when hidden, fullscreen, locked or minimized.
