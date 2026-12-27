fn main() {
    println!("cargo:rerun-if-changed=../../Assets/Ouzen.ico");
    println!("cargo:rerun-if-changed=../ouzen-app/desktop.manifest");

    #[cfg(windows)]
    {
        let mut res = winres::WindowsResource::new();
        res.set_icon("../../Assets/Ouzen.ico");
        res.set_manifest_file("../ouzen-app/desktop.manifest");
        res.set("ProductName", "Ouzen Desktop Setup");
        res.set("FileDescription", "Ouzen Desktop v4.0.0 Pure-Rust Installer");
        res.set("ProductVersion", "4.0.0");
        res.set("FileVersion", "4.0.0.0");
        res.set("LegalCopyright", "Ouzen Desktop");
        res.set_version_info(winres::VersionInfo::PRODUCTVERSION, 0x0004_0000_0000_0000);
        res.set_version_info(winres::VersionInfo::FILEVERSION, 0x0004_0000_0000_0000);
        if let Err(e) = res.compile() {
            panic!("winres failed: {e}");
        }
    }
}
