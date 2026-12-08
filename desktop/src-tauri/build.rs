fn main() {
    // Windows: the app's manifest (windows-app-manifest.xml): Common Controls v6 as Tauri's default, and the user's own
    // rights (asInvoker) said outright, so Windows never treats Lapin as a program from before UAC (forum topic 406).
    let windows = tauri_build::WindowsAttributes::new().app_manifest(include_str!("windows-app-manifest.xml"));
    tauri_build::try_build(tauri_build::Attributes::new().windows_attributes(windows)).expect("failed to run the Tauri build script");
}
