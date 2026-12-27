//! Screenshot capture utility for hosted Windows CI verification (OUZEN_CHECK_UI=1).

#[cfg(windows)]
#[allow(dead_code)]
pub fn capture_window_png(hwnd: windows::Win32::Foundation::HWND, path: &std::path::Path) -> Result<(u32, u32, f64), String> {
    capture_window_png_mode(hwnd, path, false)
}

#[cfg(windows)]
pub fn capture_window_png_mode(
    hwnd: windows::Win32::Foundation::HWND,
    path: &std::path::Path,
    prefer_screen_bitblt: bool,
) -> Result<(u32, u32, f64), String> {
    use std::ffi::c_void;
    use std::fs::{self, File};
    use std::io::BufWriter;
    use windows::Win32::Foundation::{BOOL, HWND, RECT};
    use windows::Win32::Graphics::Gdi::{
        BitBlt, CreateCompatibleDC, CreateDIBSection, DeleteDC, DeleteObject, GetDC, ReleaseDC,
        SelectObject, BITMAPINFO, BITMAPINFOHEADER, BI_RGB, DIB_RGB_COLORS, HDC, HGDIOBJ, SRCCOPY,
    };
    use windows::Win32::UI::WindowsAndMessaging::GetWindowRect;

    #[link(name = "user32")]
    extern "system" {
        fn PrintWindow(hwnd: HWND, hdc_blt: HDC, n_flags: u32) -> BOOL;
    }

    let mut rect = RECT::default();
    unsafe {
        GetWindowRect(hwnd, &mut rect).map_err(|e| format!("GetWindowRect failed: {e}"))?;
    }
    let width = (rect.right - rect.left).max(1) as u32;
    let height = (rect.bottom - rect.top).max(1) as u32;

    unsafe {
        let screen_dc = GetDC(windows::Win32::Foundation::HWND::default());
        let mem_dc = CreateCompatibleDC(screen_dc);
        let bmi = BITMAPINFO {
            bmiHeader: BITMAPINFOHEADER {
                biSize: std::mem::size_of::<BITMAPINFOHEADER>() as u32,
                biWidth: width as i32,
                biHeight: -(height as i32), // top-down
                biPlanes: 1,
                biBitCount: 32,
                biCompression: BI_RGB.0,
                ..Default::default()
            },
            ..Default::default()
        };
        let mut bits: *mut c_void = std::ptr::null_mut();
        let hbmp = CreateDIBSection(screen_dc, &bmi, DIB_RGB_COLORS, &mut bits, None, 0)
            .map_err(|e| format!("CreateDIBSection failed: {e}"))?;
        let old = SelectObject(mem_dc, HGDIOBJ(hbmp.0));

        let pixel_count = (width * height) as usize;
        let bgra_slice = std::slice::from_raw_parts(bits as *const u8, pixel_count * 4);
        let mut stddev = 0.0f64;

        if prefer_screen_bitblt {
            let _ = BitBlt(
                mem_dc,
                0,
                0,
                width as i32,
                height as i32,
                screen_dc,
                rect.left,
                rect.top,
                SRCCOPY,
            );
            stddev = compute_luma_stddev(bgra_slice);
            if stddev < 3.0 {
                let _ = PrintWindow(hwnd, mem_dc, 2);
                stddev = compute_luma_stddev(bgra_slice);
            }
        } else {
            let printed = PrintWindow(hwnd, mem_dc, 2).as_bool();
            stddev = compute_luma_stddev(bgra_slice);
            if !printed || stddev < 3.0 {
                let _ = BitBlt(
                    mem_dc,
                    0,
                    0,
                    width as i32,
                    height as i32,
                    screen_dc,
                    rect.left,
                    rect.top,
                    SRCCOPY,
                );
                stddev = compute_luma_stddev(bgra_slice);
            }
        }

        let mut rgba = vec![0u8; pixel_count * 4];
        for i in 0..pixel_count {
            rgba[i * 4] = bgra_slice[i * 4 + 2];
            rgba[i * 4 + 1] = bgra_slice[i * 4 + 1];
            rgba[i * 4 + 2] = bgra_slice[i * 4];
            rgba[i * 4 + 3] = 255;
        }

        SelectObject(mem_dc, old);
        let _ = DeleteObject(HGDIOBJ(hbmp.0));
        let _ = DeleteDC(mem_dc);
        let _ = ReleaseDC(windows::Win32::Foundation::HWND::default(), screen_dc);

        if let Some(parent) = path.parent() {
            fs::create_dir_all(parent).map_err(|e| format!("create screenshot dir failed: {e}"))?;
        }
        let file = File::create(path).map_err(|e| format!("create png failed: {e}"))?;
        let mut encoder = png::Encoder::new(BufWriter::new(file), width, height);
        encoder.set_color(png::ColorType::Rgba);
        encoder.set_depth(png::BitDepth::Eight);
        let mut writer = encoder
            .write_header()
            .map_err(|e| format!("png header failed: {e}"))?;
        writer
            .write_image_data(&rgba)
            .map_err(|e| format!("png write failed: {e}"))?;

        Ok((width, height, stddev))
    }
}

#[cfg(windows)]
fn compute_luma_stddev(bgra: &[u8]) -> f64 {
    let step = (bgra.len() / 4 / 8000).max(1);
    let mut sum = 0.0f64;
    let mut sum_sq = 0.0f64;
    let mut n = 0.0f64;
    let total = bgra.len() / 4;
    let mut i = 0;
    while i < total {
        let b = bgra[i * 4] as f64;
        let g = bgra[i * 4 + 1] as f64;
        let r = bgra[i * 4 + 2] as f64;
        let y = 0.2126 * r + 0.7152 * g + 0.0722 * b;
        sum += y;
        sum_sq += y * y;
        n += 1.0;
        i += step;
    }
    if n < 2.0 {
        return 0.0;
    }
    let mean = sum / n;
    (sum_sq / n - mean * mean).max(0.0).sqrt()
}
