//! Lapin desktop shell.
//!
//! The window shows the TypeScript interface; all modelling happens in the C#
//! Lapin engine (`lapin-host`), a local process this shell starts next to itself
//! and stops when the window closes. The interface asks for the engine's
//! address with `engine_url` and talks to it over a local WebSocket.
//!
//! A product package ships the engine with only its product's modules
//! (`resources/product.json`, `resources/modules/<id>/`).
//!
//! In development `pnpm dev:desktop` runs the engine itself and passes its
//! address in `LAPIN_ENGINE_URL`; then nothing is started here.
//!
//! The engine is watched for as long as the app runs: when it stops on its own
//! it is started again (a few times, waiting longer each time), the new port
//! is what `engine_url` answers from then on, and the window hears of it
//! (`engine-restarted` with the new address, or `engine-failed` with why).
//!
//! Updates (the updater plugin) are checked and installed by the interface; it
//! stops the engine with `stop_engine` once the update is downloaded, so the
//! installer never meets a running engine, then restarts the app.
//!
//! The main window opens maximised the first time, and after that as it was
//! closed: size, position, maximised (tauri-plugin-window-state; forum topic 257).

mod native_menu;

use std::io::{BufRead, BufReader};
use std::ffi::OsString;
use std::path::PathBuf;
use std::process::{Child, Command, Stdio};
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::{Arc, Condvar, Mutex};
use std::time::{Duration, Instant};

use tauri::{AppHandle, Emitter, Manager, PhysicalPosition, PhysicalSize, RunEvent, State, WebviewWindow, WindowEvent};
use tauri_plugin_window_state::StateFlags;

/// How many times in a row a stopped engine is started again before giving up.
const RESTARTS: u32 = 3;
/// An engine that ran at least this long before stopping starts the count afresh.
const STABLE_RUN: Duration = Duration::from_secs(60);

#[derive(Default)]
struct Engine {
    url: Mutex<Option<Result<String, String>>>,
    ready: Condvar,
    child: Mutex<Option<Child>>,
    /// Set when the app exits: the engine stopping then is expected.
    stopping: AtomicBool,
}

impl Engine {
    fn settle(&self, r: Result<String, String>) {
        *self.url.lock().unwrap() = Some(r);
        self.ready.notify_all();
    }

    /// The port of the engine's address, while it has one.
    fn port(&self) -> Option<u16> {
        let url = self.url.lock().unwrap().clone()?.ok()?;
        url.rsplit_once(':')?.1.split('/').next()?.parse().ok()
    }

    /// The engine is gone: `engine_url` waits for the next one.
    fn unsettle(&self) {
        *self.url.lock().unwrap() = None;
    }

    /// Stop the engine for good (the app is exiting).
    fn stop(&self) {
        self.stopping.store(true, Ordering::SeqCst);
        if let Some(mut child) = self.child.lock().unwrap().take() {
            let _ = child.kill();
            let _ = child.wait();
        }
    }

    /// Wait for the running engine to exit, without holding the lock while it
    /// runs, so that `stop` can always kill it.
    fn wait_exit(&self) -> Option<std::process::ExitStatus> {
        loop {
            {
                let mut guard = self.child.lock().unwrap();
                let child = guard.as_mut()?; // taken by `stop`
                match child.try_wait() {
                    Ok(Some(status)) => {
                        guard.take();
                        return Some(status);
                    }
                    Ok(None) => {}
                    Err(_) => {
                        guard.take();
                        return None;
                    }
                }
            }
            std::thread::sleep(Duration::from_millis(100));
        }
    }
}

/// Where the MCP bridge script (scripts/lapin-mcp.mjs, copied into the resources by the product build) is in this installed
/// app, for Help → Connect an AI agent. Err when it is not there (a development run has no resources folder: it gets the script of its source folder).
#[tauri::command]
fn mcp_script_path(app: AppHandle) -> Result<String, String> {
    let p = app.path().resource_dir().map_err(|e| e.to_string())?.join("resources").join("lapin-mcp.mjs");
    if !p.is_file() {
        // A development run (pnpm dev:desktop) has no resources folder: the same script from the source folder this was built in.
        #[cfg(debug_assertions)]
        {
            let src = std::path::Path::new(env!("CARGO_MANIFEST_DIR")).join("..").join("..").join("scripts").join("lapin-mcp.mjs");
            if let Ok(src) = src.canonicalize() {
                if src.is_file() { return Ok(src.to_string_lossy().into_owned()); }
            }
        }
        return Err(format!("The bridge script is not bundled in this run ({}).", p.display()));
    }
    Ok(p.to_string_lossy().into_owned())
}

/// The output of `node --version` ("v22.3.1"), for the Node check in Connect an AI agent (the bridge needs Node 22+). A
/// fixed command with no arguments from the UI. A macOS or Linux app starts with a short PATH (no Homebrew, no nvm), so when
/// `node` is not found the user's login shell is asked once. Err when Node cannot be found.
#[tauri::command]
async fn node_version() -> Result<String, String> {
    tauri::async_runtime::spawn_blocking(|| {
        fn run(mut cmd: Command) -> Option<String> {
            #[cfg(windows)]
            {
                use std::os::windows::process::CommandExt;
                cmd.creation_flags(0x0800_0000);
            }
            let out = cmd.stdin(Stdio::null()).stderr(Stdio::null()).output().ok()?;
            if !out.status.success() { return None; }
            let text = String::from_utf8_lossy(&out.stdout).trim().to_string();
            if text.is_empty() { None } else { Some(text) }
        }
        let mut direct = Command::new("node");
        direct.arg("--version");
        if let Some(v) = run(direct) { return Ok(v); }
        #[cfg(unix)]
        {
            let shell = std::env::var("SHELL").unwrap_or_else(|_| "/bin/sh".to_string());
            let mut login = Command::new(shell);
            login.args(["-lc", "node --version"]);
            if let Some(v) = run(login) { return Ok(v.lines().last().unwrap_or("").to_string()); }
        }
        Err("Node was not found.".to_string())
    })
    .await
    .map_err(|e| e.to_string())?
}

/// The engine's WebSocket address, once it has said it is listening.
#[tauri::command]
async fn engine_url(engine: State<'_, Arc<Engine>>) -> Result<String, String> {
    let engine = engine.inner().clone();
    tauri::async_runtime::spawn_blocking(move || {
        let deadline = Instant::now() + Duration::from_secs(60);
        let mut url = engine.url.lock().unwrap();
        while url.is_none() {
            let left = deadline.saturating_duration_since(Instant::now());
            if left.is_zero() {
                return Err("The engine did not start within 60 s.".to_string());
            }
            url = engine.ready.wait_timeout(url, left).unwrap().0;
        }
        url.clone().unwrap()
    })
    .await
    .map_err(|e| e.to_string())?
}

/// The kinds of file another instance opens on its own (`open_separately`, LAPIN_OPEN): a Lapin
/// project, an IFC, a DXF or a DWG, as the interface's startup file takes them.
const PROJECT_FILES: &[&str] = &["lapin", "ifc", "ifczip", "ifcxml", "dxf", "dwg"];

/// The kinds of file an instance may be started for, or handed by the system while it runs (a double click, Open With): the
/// projects above and a Lapin part (`.lapinpart`, which opens in the Parts editor window with no project: docs/plan-parts-editor-window.md, P6).
const STARTUP_FILES: &[&str] = &["lapin", "ifc", "ifczip", "ifcxml", "dxf", "dwg", "lapinpart"];

/// The files the system asked this instance to open (macOS hands them as an event, `RunEvent::Opened`, not as arguments), not yet
/// taken by the interface: `startup_file` takes the first at start, `opened_files` the rest; one opened while the app runs goes to the
/// main window as the `open-files` event too.
#[derive(Default)]
struct OpenedFiles(Mutex<Vec<String>>);

/// The documents the system may open with their own program (`open_path`): drawings, models,
/// sheets, tables, pictures, text and archives; never a program, a script or an app bundle.
const DOCUMENT_FILES: &[&str] = &[
    "pdf", "lapin", "ifc", "ifczip", "ifcxml", "bcf", "bcfzip", "dxf", "dwg", "frag", "glb", "gltf", "fbx", "godot", "obj", "stl", "step", "stp",
    "e57", "las", "laz", "xlsx", "xls", "ods", "csv", "tsv", "docx", "doc", "odt", "pptx", "rtf", "png", "jpg", "jpeg", "gif",
    "webp", "tif", "tiff", "bmp", "svg", "txt", "md", "json", "xml", "html", "htm", "zip", "mp4", "mov", "webm",
];

/// Folders that are programs or installers on some system (a macOS .app is a folder that `open` runs).
const BUNDLE_FOLDERS: &[&str] = &[
    "app", "bundle", "framework", "plugin", "kext", "pkg", "mpkg", "prefpane", "workflow", "action", "service", "xpc", "saver",
    "appex", "qlgenerator", "mdimporter", "osax", "scptd",
];

fn extension_of(p: &std::path::Path) -> String {
    p.extension().and_then(|e| e.to_str()).unwrap_or("").to_ascii_lowercase()
}

/// A file of one of the kinds given, by its name and by what it points to (a link named .pdf to a program is refused).
fn file_of_kind(path: &str, kinds: &[&str], what: &str) -> Result<PathBuf, String> {
    let p = PathBuf::from(path);
    let real = std::fs::canonicalize(&p).map_err(|_| format!("There is nothing at {path}."))?;
    if !real.is_file() {
        return Err(format!("{path} is not a file."));
    }
    for q in [&p, &real] {
        if !kinds.contains(&extension_of(q).as_str()) {
            return Err(format!("Lapin only opens {what} this way, not {path}."));
        }
    }
    Ok(real)
}

/// What `open_path` may hand to the system: a folder that is not a program, or a known document.
fn openable(path: &str) -> Result<PathBuf, String> {
    let p = PathBuf::from(path);
    let real = std::fs::canonicalize(&p).map_err(|_| format!("There is nothing at {path}."))?;
    if real.is_dir() {
        if [&p, &real].iter().any(|q| BUNDLE_FOLDERS.contains(&extension_of(q).as_str())) {
            return Err(format!("Lapin does not open programs: {path}."));
        }
        return Ok(real);
    }
    file_of_kind(path, DOCUMENT_FILES, "documents")
}

/// Another instance of the app, for a linked file opened on its own (Manage → Links): the new
/// instance reads LAPIN_OPEN at start and imports that file into a new project, editable there.
/// Only a project, an IFC or a DXF that exists.
#[tauri::command]
fn open_separately(path: String) -> Result<(), String> {
    file_of_kind(&path, PROJECT_FILES, "projects, IFC and DXF files")?;
    let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    Command::new(exe).env("LAPIN_OPEN", &path).spawn().map_err(|e| e.to_string())?;
    Ok(())
}

// ------------------------------------------------------------ the user's settings

/// Writes of the settings file one at a time (the main window and its view windows all write it).
#[derive(Default)]
struct SettingsFile(Mutex<()>);

/// The user's settings: the interface's `lapin.*` keys (Preferences, panels, shortcuts, the language, the libraries
/// kept on this computer), copied into the app's data folder, the user's folder the engine also keeps its recovery
/// journals and project templates in. The webview's own storage is not enough on Linux (WebKitGTK writes it late and
/// loses what was not yet written when the app quits: issue #20); this file is put back into it at every start.
fn settings_path(app: &AppHandle) -> Result<PathBuf, String> {
    Ok(app.path().app_data_dir().map_err(|e| e.to_string())?.join("settings.json"))
}

/// The settings kept; none when there is no file. A file that cannot be read is set aside (settings.json.bad), never lost.
fn read_settings(path: &std::path::Path) -> std::collections::BTreeMap<String, String> {
    let Ok(text) = std::fs::read_to_string(path) else { return Default::default() };
    match serde_json::from_str(&text) {
        Ok(map) => map,
        Err(_) => {
            let _ = std::fs::rename(path, path.with_extension("json.bad"));
            Default::default()
        }
    }
}

/// The settings with the keys set and removed: only the interface's own (`lapin.`).
fn merged_settings(
    mut current: std::collections::BTreeMap<String, String>,
    set: std::collections::BTreeMap<String, String>,
    remove: Vec<String>,
) -> std::collections::BTreeMap<String, String> {
    for key in remove {
        current.remove(&key);
    }
    for (key, value) in set {
        if key.starts_with("lapin.") {
            current.insert(key, value);
        }
    }
    current
}

/// A file written beside, then moved over the old one: never half written, whatever stops the app.
fn write_atomic(path: &std::path::Path, bytes: &[u8]) -> std::io::Result<()> {
    if let Some(dir) = path.parent() {
        std::fs::create_dir_all(dir)?;
    }
    let part = path.with_extension("json.part");
    {
        use std::io::Write;
        let mut f = std::fs::File::create(&part)?;
        f.write_all(bytes)?;
        f.sync_all()?;
    }
    std::fs::rename(&part, path)
}

/// Safe mode (report 172, decision 1273): no extension modules in the engine (`--safe`) and the interface's default workspace
/// (ui/src/app/safeMode.ts), for this run. Asked by LAPIN_SAFE=1, by `--safe`, by Help → Restart in safe mode (`lapin.safeNext`
/// in the settings, read again by the interface, which takes it off) or by two starts in a row that did not finish
/// (`lapin.starting`, counted by the interface). Decided once per process.
static SAFE_MODE: std::sync::OnceLock<bool> = std::sync::OnceLock::new();

/// Whether the settings, the arguments and LAPIN_SAFE ask for safe mode.
fn safe_requested(settings: &std::collections::BTreeMap<String, String>, args: &[String], env: Option<&str>) -> bool {
    env == Some("1")
        || args.iter().any(|a| a == "--safe")
        || settings.get("lapin.safeNext").is_some_and(|v| v == "1")
        || settings.get("lapin.starting").and_then(|v| v.trim().parse::<u32>().ok()).is_some_and(|n| n >= 2)
}

fn safe_mode_on(app: &AppHandle) -> bool {
    *SAFE_MODE.get_or_init(|| {
        let settings = settings_path(app).map(|p| read_settings(&p)).unwrap_or_default();
        let on = safe_requested(&settings, &std::env::args().collect::<Vec<_>>(), std::env::var("LAPIN_SAFE").ok().as_deref());
        if on { engine_log("safe mode: no extension modules, the default workspace"); }
        on
    })
}

/// Whether this run is in safe mode (the interface asks before it loads its modules).
#[tauri::command]
fn safe_mode(app: AppHandle) -> bool {
    safe_mode_on(&app)
}

/// The settings kept in the user's folder, for the interface to put back before it reads its own.
#[tauri::command]
fn user_settings_read(app: AppHandle) -> Result<std::collections::BTreeMap<String, String>, String> {
    Ok(read_settings(&settings_path(&app)?))
}

/// Keys the interface changed (set) or removed, written into the user's folder at once.
#[tauri::command]
fn user_settings_write(
    app: AppHandle,
    file: State<'_, Arc<SettingsFile>>,
    set: std::collections::BTreeMap<String, String>,
    remove: Vec<String>,
) -> Result<(), String> {
    let path = settings_path(&app)?;
    let _one = file.0.lock().unwrap();
    let next = merged_settings(read_settings(&path), set, remove);
    let text = serde_json::to_vec_pretty(&next).map_err(|e| e.to_string())?;
    write_atomic(&path, &text).map_err(|e| e.to_string())
}

/// The remotes' sign-ins (docs/remote.md): a server's refresh token, kept by the shell, never by the engine and never in a
/// project. Not the system's keychain yet (S1): a file of its own in the user's app folder, readable by its owner only (0600
/// on macOS and Linux), beside settings.json but apart from it, so the settings never carry a token. The keyring crate
/// (Keychain, Credential Manager, Secret Service) takes its place in S2 (docs/plan-atrium-cde.md §7).
#[derive(Default)]
struct SecretsFile(Mutex<()>);

fn secrets_path(app: &AppHandle) -> Result<PathBuf, String> {
    Ok(app.path().app_data_dir().map_err(|e| e.to_string())?.join("remote-secrets.json"))
}

fn read_secrets(path: &std::path::Path) -> std::collections::BTreeMap<String, String> {
    std::fs::read_to_string(path).ok().and_then(|t| serde_json::from_str(&t).ok()).unwrap_or_default()
}

fn write_secrets(path: &std::path::Path, map: &std::collections::BTreeMap<String, String>) -> Result<(), String> {
    let text = serde_json::to_vec_pretty(map).map_err(|e| e.to_string())?;
    write_atomic(path, &text).map_err(|e| e.to_string())?;
    #[cfg(unix)]
    {
        use std::os::unix::fs::PermissionsExt;
        std::fs::set_permissions(path, std::fs::Permissions::from_mode(0o600)).map_err(|e| e.to_string())?;
    }
    Ok(())
}

/// A remote's refresh token, by its key (the server's address and the account); none when not signed in.
#[tauri::command]
fn remote_secret_get(app: AppHandle, file: State<'_, Arc<SecretsFile>>, key: String) -> Result<Option<String>, String> {
    let _one = file.0.lock().unwrap();
    Ok(read_secrets(&secrets_path(&app)?).get(&key).cloned())
}

/// A remote's refresh token kept (a sign-in, or a refresh that replaced it: it is single-use), or forgotten (`value` none: signed out).
#[tauri::command]
fn remote_secret_set(app: AppHandle, file: State<'_, Arc<SecretsFile>>, key: String, value: Option<String>) -> Result<(), String> {
    let path = secrets_path(&app)?;
    let _one = file.0.lock().unwrap();
    let mut map = read_secrets(&path);
    match value {
        Some(v) => { map.insert(key, v); }
        None => { map.remove(&key); }
    }
    write_secrets(&path, &map)
}

/// The file this instance was started for (LAPIN_OPEN, else the first argument: a file opened from the file manager
/// through the Linux desktop entry's `Exec=… %f` or Windows' file association), else the first the system handed it (macOS),
/// if any: a project, an IFC, a DXF or a Lapin part that exists.
#[tauri::command]
fn startup_file(opened: State<'_, Arc<OpenedFiles>>) -> Option<String> {
    std::env::var("LAPIN_OPEN").ok().filter(|p| !p.is_empty())
        .or_else(|| std::env::args().nth(1))
        .filter(|p| file_of_kind(p, STARTUP_FILES, "projects").is_ok())
        .or_else(|| {
            let mut q = opened.0.lock().unwrap();
            if q.is_empty() { None } else { Some(q.remove(0)) }
        })
}

/// The files the system handed this instance since it started that the interface has not taken yet (macOS: a double click on a
/// `.lapinpart` while Lapin starts): each once.
#[tauri::command]
fn opened_files(opened: State<'_, Arc<OpenedFiles>>) -> Vec<String> {
    std::mem::take(&mut *opened.0.lock().unwrap())
}

/// The paths of the URLs the system opened the app with that are files Lapin takes (`STARTUP_FILES`).
#[allow(dead_code)]
fn opened_paths(urls: &[tauri::Url]) -> Vec<String> {
    urls.iter()
        .filter_map(|u| u.to_file_path().ok())
        .filter_map(|p| p.to_str().map(str::to_string))
        .filter(|p| file_of_kind(p, STARTUP_FILES, "projects").is_ok())
        .collect()
}

/// A folder shown in the system's file manager (the project folder an issue went into: Manage → Project folder), or a
/// document opened with its program (an issued file). Only a folder or a known document that exists on disk is handed
/// to the system: never a URL, a command, a program, a script or an app bundle.
#[tauri::command]
fn open_path(path: String) -> Result<(), String> {
    let p = openable(&path)?;
    #[cfg(target_os = "macos")]
    let mut cmd = { let mut c = Command::new("open"); c.arg(&p); c };
    #[cfg(target_os = "windows")]
    let mut cmd = { let mut c = Command::new("explorer"); c.arg(&p); c };
    #[cfg(all(unix, not(target_os = "macos")))]
    let mut cmd = { let mut c = Command::new("xdg-open"); c.arg(&p); c };
    cmd.spawn().map_err(|e| e.to_string())?;
    Ok(())
}

/// What renders Lapin, as only the shell knows it (Help → About and in-app reports; issue #183, a slow view in a Wayland
/// session): the system, the webview engine and its version, and on Linux the distribution, the session (Wayland or X11),
/// the desktop and the WebKitGTK / Mesa switches set. Read from the environment and a small file: cheap.
#[derive(serde::Serialize, Debug, PartialEq, Default)]
#[serde(rename_all = "camelCase")]
struct SystemInfo {
    os: String,
    arch: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    distro: Option<String>,
    webview: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    webview_version: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    session_type: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    desktop: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    wayland_display: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    x11_display: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    webkit_disable_dmabuf_renderer: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    webkit_disable_compositing_mode: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    gdk_backend: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    libgl_always_software: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    nv_disable_explicit_sync: Option<String>,
    /// The switches Lapin set itself at start (nouveau, NVIDIA; `gpu_switches`), absent when none.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    set_by_lapin: Vec<String>,
    /// Linux: the display cards as the kernel lists them (`display_cards_in`). WebKitGTK hides the chip's name from WebGL
    /// (it answers "Apple GPU" / "Apple Inc." on every computer, in-app report #325), so this is the only true name there.
    #[serde(skip_serializing_if = "Vec::is_empty")]
    display_cards: Vec<DisplayCard>,
}

/// A display card as the kernel lists it (`/sys/class/drm/cardN/device`): its PCI ids, its kernel driver, whether the
/// firmware started the screen on it (`boot_vga`), and its names from the system's pci.ids when there is one.
#[derive(serde::Serialize, Debug, PartialEq, Default, Clone)]
#[serde(rename_all = "camelCase")]
struct DisplayCard {
    /// The PCI vendor and device ids, four hex digits each ("1002", "7590").
    vendor_id: String,
    device_id: String,
    #[serde(skip_serializing_if = "Option::is_none")]
    driver: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    boot_vga: Option<bool>,
    #[serde(skip_serializing_if = "Option::is_none")]
    vendor: Option<String>,
    #[serde(skip_serializing_if = "Option::is_none")]
    name: Option<String>,
}

/// The vendor's and the device's names in a pci.ids text (hwdata's format: a vendor line `1002  Name`, its devices below it
/// indented by one tab, `\t7590  Name`; subsystems by two).
#[cfg_attr(not(target_os = "linux"), allow(dead_code))]
fn pci_ids_names(text: &str, vendor_id: &str, device_id: &str) -> (Option<String>, Option<String>) {
    // `id  Name` → Name, when the id is the one asked (hex, any case).
    let named = |l: &str, id: &str| -> Option<String> {
        let b = l.as_bytes();
        (id.len() == 4 && b.len() > 5 && b[..4].eq_ignore_ascii_case(id.as_bytes()) && b[4] == b' ').then(|| l[4..].trim().to_string())
    };
    let mut vendor = None;
    for line in text.lines() {
        if line.starts_with('#') || line.is_empty() {
            continue;
        }
        if !line.starts_with('\t') {
            if vendor.is_some() {
                break; // past the vendor's devices
            }
            vendor = named(line, vendor_id);
        } else if vendor.is_some() && !line.starts_with("\t\t") {
            if let Some(d) = named(&line[1..], device_id) {
                return (vendor, Some(d));
            }
        }
    }
    (vendor, None)
}

/// The display cards under a `/sys/class/drm`-like folder (`cardN` only, not its connectors `cardN-DP-1`), by name, named
/// from a pci.ids text when given. Cheap: a few small files.
#[cfg_attr(not(target_os = "linux"), allow(dead_code))]
fn display_cards_in(drm: &std::path::Path, pci_ids: Option<&str>) -> Vec<DisplayCard> {
    let Ok(dir) = std::fs::read_dir(drm) else { return Vec::new() };
    let mut names: Vec<String> = dir
        .flatten()
        .map(|e| e.file_name().to_string_lossy().into_owned())
        .filter(|n| n.strip_prefix("card").is_some_and(|d| !d.is_empty() && d.bytes().all(|b| b.is_ascii_digit())))
        .collect();
    names.sort_by_key(|n| n[4..].parse::<u32>().unwrap_or(u32::MAX));
    let id = |p: std::path::PathBuf| std::fs::read_to_string(p).ok().map(|s| s.trim().trim_start_matches("0x").to_ascii_lowercase()).filter(|s| !s.is_empty());
    names
        .into_iter()
        .filter_map(|n| {
            let device = drm.join(&n).join("device");
            let vendor_id = id(device.join("vendor"))?;
            let device_id = id(device.join("device")).unwrap_or_default();
            let driver = std::fs::read_link(device.join("driver")).ok().and_then(|p| p.file_name().map(|f| f.to_string_lossy().into_owned()));
            let boot_vga = std::fs::read_to_string(device.join("boot_vga")).ok().map(|s| s.trim() == "1");
            let (vendor, name) = pci_ids.map_or((None, None), |t| pci_ids_names(t, &vendor_id, &device_id));
            Some(DisplayCard { vendor_id, device_id, driver, boot_vga, vendor, name })
        })
        .collect()
}

/// The system's pci.ids (hwdata's, or pciutils'), read only when About or a report asks.
#[cfg(target_os = "linux")]
fn read_pci_ids() -> Option<String> {
    ["/usr/share/hwdata/pci.ids", "/usr/share/misc/pci.ids", "/usr/share/pci.ids", "/usr/share/pciids/pci.ids"]
        .iter()
        .find_map(|p| std::fs::read_to_string(p).ok())
}

/// The WebKitGTK and NVIDIA switches the shell sets by itself on Linux before the webview starts, from the session, whether
/// NVIDIA's own driver is loaded and the kernel drivers of the display cards (`drm_drivers`):
/// - WebKitGTK's DMA-BUF renderer off (`WEBKIT_DISABLE_DMABUF_RENDERER=1`) where it is known to draw wrong: on the nouveau
///   driver in any session (issue #193: the window drawn as smeared horizontal stripes on a Quadro 600 under X11), and with
///   NVIDIA's own driver in any session (issue #183: the whole interface lagged under Wayland; under X11 the same renderer
///   leaves WebKitGTK's window blank or garbled on that driver);
/// - NVIDIA's explicit sync off (`__NV_DISABLE_EXPLICIT_SYNC=1`) with NVIDIA's own driver under Wayland (issue #183).
/// Both only change how frames reach the screen. A switch the user's environment already sets, to any value ("0" too), is
/// left as it is, and LAPIN_NO_GPU_SWITCHES=1 sets none. Not GDK_BACKEND=x11: XWayland blurs scaled screens and loses
/// Wayland's input. `env` gives a set variable (empty ones too).
#[cfg_attr(not(target_os = "linux"), allow(dead_code))]
fn gpu_switches(env: impl Fn(&str) -> Option<String>, nvidia: bool, drivers: &[String]) -> Vec<(&'static str, &'static str)> {
    let set = |k: &str| env(k).is_some_and(|v| !v.is_empty());
    if set("LAPIN_NO_GPU_SWITCHES") {
        return Vec::new();
    }
    let wayland = env("XDG_SESSION_TYPE").map_or_else(|| set("WAYLAND_DISPLAY"), |t| t.eq_ignore_ascii_case("wayland"));
    let nouveau = drivers.iter().any(|d| d == "nouveau");
    let mut o = Vec::new();
    if nouveau || nvidia {
        o.push(("WEBKIT_DISABLE_DMABUF_RENDERER", "1"));
    }
    if nvidia && wayland {
        o.push(("__NV_DISABLE_EXPLICIT_SYNC", "1"));
    }
    o.into_iter().filter(|(k, _)| env(k).is_none()).collect()
}

/// What `gpu_switches` set at start, for Help → About.
static SET_BY_LAPIN: std::sync::OnceLock<Vec<String>> = std::sync::OnceLock::new();

/// NVIDIA's own driver is loaded (not nouveau): its /proc entry or its kernel module.
#[cfg(target_os = "linux")]
fn nvidia_driver_loaded() -> bool {
    std::path::Path::new("/proc/driver/nvidia/version").exists() || std::path::Path::new("/sys/module/nvidia_drm").exists()
}

/// The webview engine the shell draws in on an OS (wry's).
fn webview_of(os: &str) -> &'static str {
    match os {
        "linux" => "WebKitGTK",
        "windows" => "WebView2",
        "macos" => "WKWebView",
        _ => "webview",
    }
}

/// A distribution's name from /etc/os-release: its PRETTY_NAME, else its NAME, unquoted.
fn os_release_name(text: &str) -> Option<String> {
    let field = |key: &str| text.lines().find_map(|l| l.strip_prefix(key).and_then(|v| v.strip_prefix('=')))
        .map(|v| v.trim().trim_matches(|c| c == '"' || c == '\'').to_string())
        .filter(|v| !v.is_empty());
    field("PRETTY_NAME").or_else(|| field("NAME"))
}

/// The system info for an OS, from its environment (`env` gives a set, non-empty variable), its os-release text and
/// the webview's version; the session, desktop and switches on Linux only.
fn system_info_from(os: &str, arch: &str, env: impl Fn(&str) -> Option<String>, os_release: Option<&str>, webview_version: Option<String>) -> SystemInfo {
    let mut info = SystemInfo { os: os.to_string(), arch: arch.to_string(), webview: webview_of(os).to_string(), webview_version, ..Default::default() };
    if os == "linux" {
        info.distro = os_release.and_then(os_release_name);
        info.wayland_display = Some(env("WAYLAND_DISPLAY").is_some());
        info.x11_display = Some(env("DISPLAY").is_some());
        // XDG_SESSION_TYPE is missing in some sessions (started by hand, some display managers): then the display set says.
        info.session_type = env("XDG_SESSION_TYPE").or_else(|| match (info.wayland_display, info.x11_display) {
            (Some(true), _) => Some("wayland".into()),
            (_, Some(true)) => Some("x11".into()),
            _ => None,
        });
        info.desktop = env("XDG_CURRENT_DESKTOP");
        info.webkit_disable_dmabuf_renderer = env("WEBKIT_DISABLE_DMABUF_RENDERER");
        info.webkit_disable_compositing_mode = env("WEBKIT_DISABLE_COMPOSITING_MODE");
        info.gdk_backend = env("GDK_BACKEND");
        info.libgl_always_software = env("LIBGL_ALWAYS_SOFTWARE");
        info.nv_disable_explicit_sync = env("__NV_DISABLE_EXPLICIT_SYNC");
        info.set_by_lapin = SET_BY_LAPIN.get().cloned().unwrap_or_default();
    }
    info
}

#[tauri::command]
fn system_info() -> SystemInfo {
    let os_release = if cfg!(target_os = "linux") {
        std::fs::read_to_string("/etc/os-release").or_else(|_| std::fs::read_to_string("/usr/lib/os-release")).ok()
    } else {
        None
    };
    #[allow(unused_mut)]
    let mut info = system_info_from(
        std::env::consts::OS,
        std::env::consts::ARCH,
        |k| std::env::var(k).ok().filter(|v| !v.is_empty()),
        os_release.as_deref(),
        tauri::webview_version().ok(),
    );
    #[cfg(target_os = "linux")]
    {
        info.display_cards = display_cards_in(std::path::Path::new("/sys/class/drm"), read_pci_ids().as_deref());
    }
    info
}

/// Stop the engine for good, before an update is installed (the app restarts after it).
#[tauri::command]
fn stop_engine(engine: State<'_, Arc<Engine>>) {
    engine.stop();
}

// ─── Secrets, in the system's secure store ───────────────────────────────────
//
// What the interface must remember but never write in a file (a Speckle personal access token,
// docs/plan-speckle.md): kept in macOS' Keychain, Windows' Credential Manager or the Secret Service on Linux
// (GNOME Keyring, KWallet), under the service "Lapin" and a key the interface names. Only keys of the kinds
// listed in SECRET_KINDS are taken. The value goes to the interface when asked, which hands it to the engine
// (in memory only, over the local socket); it never goes into settings.json, the project, a report or a log.

const SECRET_SERVICE: &str = "Lapin";
/// The kinds of secret kept: a key starts with one of these (`speckle:https://app.speckle.systems`).
const SECRET_KINDS: &[&str] = &["speckle:"];

/// An extension's secrets (`@lapin/sdk` 1.1, readSecret; decision 952): `ext:<module id>:<name>`, the module id in
/// lowercase letters, digits, dots and hyphens, so they never take the name of one of SECRET_KINDS.
const EXTENSION_SECRET: &str = "ext:";

fn extension_secret_key(key: &str) -> bool {
    let Some(rest) = key.strip_prefix(EXTENSION_SECRET) else { return false };
    let Some((module, name)) = rest.split_once(':') else { return false };
    let mut chars = module.chars();
    matches!(chars.next(), Some(c) if c.is_ascii_lowercase())
        && chars.all(|c| c.is_ascii_lowercase() || c.is_ascii_digit() || c == '.' || c == '-')
        && !name.is_empty()
}

/// Whether the interface may keep a secret under `key`: one of SECRET_KINDS or an extension's, short, printable.
fn secret_key_allowed(key: &str) -> bool {
    key.len() <= 300
        && (SECRET_KINDS.iter().any(|k| key.starts_with(k) && key.len() > k.len()) || extension_secret_key(key))
        && !key.chars().any(|c| c.is_control())
}

fn secret_entry(key: &str) -> Result<keyring::Entry, String> {
    if !secret_key_allowed(key) {
        return Err("That secret is not one Lapin keeps.".into());
    }
    keyring::Entry::new(SECRET_SERVICE, key).map_err(|e| e.to_string())
}

/// The store is the system's: its calls may wait on the user (a Keychain prompt) or on D-Bus, so never on the main thread.
async fn off_main<T: Send + 'static>(f: impl FnOnce() -> Result<T, String> + Send + 'static) -> Result<T, String> {
    tauri::async_runtime::spawn_blocking(f).await.map_err(|e| e.to_string())?
}

/// The secret kept under `key`; none when there is none.
#[tauri::command]
async fn secret_read(key: String) -> Result<Option<String>, String> {
    off_main(move || match secret_entry(&key)?.get_password() {
        Ok(v) => Ok(Some(v)),
        Err(keyring::Error::NoEntry) => Ok(None),
        Err(e) => Err(e.to_string()),
    })
    .await
}

/// Keeps `value` under `key`, over what was there.
#[tauri::command]
async fn secret_write(key: String, value: String) -> Result<(), String> {
    if value.is_empty() || value.len() > 4096 {
        return Err("A secret is 1 to 4096 characters.".into());
    }
    off_main(move || secret_entry(&key)?.set_password(&value).map_err(|e| e.to_string())).await
}

/// Forgets the secret under `key` (nothing to do when there is none).
#[tauri::command]
async fn secret_delete(key: String) -> Result<(), String> {
    off_main(move || match secret_entry(&key)?.delete_credential() {
        Ok(()) | Err(keyring::Error::NoEntry) => Ok(()),
        Err(e) => Err(e.to_string()),
    })
    .await
}

// ─── Ollama, for the model assistant (docs/plan-assistant.md) ───────────────
//
// The interface talks to Ollama with fetch where Ollama's default origins let
// it (tauri://localhost on macOS and Linux). Windows' webview is
// http://tauri.localhost, which Ollama refuses unless OLLAMA_ORIGINS says
// otherwise, so there the HTTP goes through here: only to this computer
// (127.0.0.1), only Ollama's /api/, each line of the answer sent as it comes.

/// The requests being read, by the interface's id: a cancelled one stops at its next line.
#[derive(Default)]
struct OllamaCalls(Mutex<std::collections::HashSet<u32>>);

/// Read an HTTP body (chunked or not) line by line; `each` returns false to stop.
fn read_lines<R: BufRead>(mut r: R, chunked: bool, mut each: impl FnMut(String) -> bool) -> std::io::Result<()> {
    let mut pending: Vec<u8> = Vec::new();
    let mut flush = |pending: &mut Vec<u8>, all: bool, each: &mut dyn FnMut(String) -> bool| -> bool {
        while let Some(i) = pending.iter().position(|&b| b == b'\n') {
            let line: Vec<u8> = pending.drain(..=i).collect();
            let text = String::from_utf8_lossy(&line).trim().to_string();
            if !text.is_empty() && !each(text) {
                return false;
            }
        }
        if all && !pending.is_empty() {
            let text = String::from_utf8_lossy(pending).trim().to_string();
            pending.clear();
            if !text.is_empty() && !each(text) {
                return false;
            }
        }
        true
    };
    if !chunked {
        let mut buf = [0u8; 8192];
        loop {
            let n = std::io::Read::read(&mut r, &mut buf)?;
            if n == 0 {
                break;
            }
            pending.extend_from_slice(&buf[..n]);
            if !flush(&mut pending, false, &mut each) {
                return Ok(());
            }
        }
        flush(&mut pending, true, &mut each);
        return Ok(());
    }
    loop {
        let mut size = String::new();
        if r.read_line(&mut size)? == 0 {
            break;
        }
        let size = usize::from_str_radix(size.trim().split(';').next().unwrap_or("0"), 16)
            .map_err(|e| std::io::Error::new(std::io::ErrorKind::InvalidData, e))?;
        if size == 0 {
            break;
        }
        let mut chunk = vec![0u8; size];
        std::io::Read::read_exact(&mut r, &mut chunk)?;
        let mut crlf = String::new();
        r.read_line(&mut crlf)?;
        pending.extend_from_slice(&chunk);
        if !flush(&mut pending, false, &mut each) {
            return Ok(());
        }
    }
    flush(&mut pending, true, &mut each);
    Ok(())
}

/// Ollama's own port.
const OLLAMA_PORT: u16 = 11434;

/// The port of the assistant's address the user set (the `lapin.assistant` setting, `{"url":"http://127.0.0.1:<port>"}`).
fn configured_ollama_port(settings: &std::collections::BTreeMap<String, String>) -> Option<u16> {
    let v: serde_json::Value = serde_json::from_str(settings.get("lapin.assistant")?).ok()?;
    let url = v.get("url")?.as_str()?;
    let rest = url.strip_prefix("http://")?;
    let host_port = rest.split('/').next()?;
    let (host, port) = host_port.rsplit_once(':')?;
    if !["127.0.0.1", "localhost", "[::1]"].contains(&host) {
        return None;
    }
    port.parse().ok()
}

/// Only Ollama is reached: its own port, or the one the user set for it; never the engine's.
fn ollama_port_allowed(port: u16, configured: Option<u16>, engine: Option<u16>) -> bool {
    if Some(port) == engine {
        return false;
    }
    port == OLLAMA_PORT || (port >= 1024 && Some(port) == configured)
}

/// One request to Ollama on this computer; the answer's lines go to `on_line`, then a NUL "end" line. Ok(the HTTP status).
#[tauri::command]
#[allow(clippy::too_many_arguments)]
async fn ollama_request(
    app: AppHandle,
    engine: State<'_, Arc<Engine>>,
    port: u16,
    method: String,
    path: String,
    body: Option<String>,
    id: u32,
    on_line: tauri::ipc::Channel<String>,
    calls: State<'_, Arc<OllamaCalls>>,
) -> Result<u16, String> {
    use std::io::Write;
    if !path.starts_with("/api/") || path.contains("..") || path.contains(char::is_whitespace) {
        return Err("Only Ollama's /api/ is reached.".to_string());
    }
    let configured = settings_path(&app).ok().and_then(|p| configured_ollama_port(&read_settings(&p)));
    if !ollama_port_allowed(port, configured, engine.port()) {
        return Err(format!("Only Ollama is reached: port {OLLAMA_PORT}, or the one set in the assistant's settings."));
    }
    let method = if method == "GET" { "GET" } else { "POST" };
    let calls = calls.inner().clone();
    // A Stop for an id that came after its request had ended stays in the set: it must not cut this new request short.
    calls.0.lock().unwrap().remove(&id);
    tauri::async_runtime::spawn_blocking(move || {
        let mut stream = std::net::TcpStream::connect(("127.0.0.1", port)).map_err(|e| e.to_string())?;
        let body = body.unwrap_or_default();
        let head = format!(
            "{method} {path} HTTP/1.1\r\nHost: 127.0.0.1:{port}\r\nContent-Type: application/json\r\nContent-Length: {}\r\nConnection: close\r\n\r\n",
            body.len()
        );
        stream.write_all(head.as_bytes()).and_then(|_| stream.write_all(body.as_bytes())).map_err(|e| e.to_string())?;
        let mut reader = BufReader::new(stream);
        let mut status_line = String::new();
        reader.read_line(&mut status_line).map_err(|e| e.to_string())?;
        let status: u16 = status_line.split_whitespace().nth(1).and_then(|s| s.parse().ok()).ok_or("Ollama answered something else.")?;
        let mut chunked = false;
        loop {
            let mut h = String::new();
            if reader.read_line(&mut h).map_err(|e| e.to_string())? == 0 || h.trim().is_empty() {
                break;
            }
            let lower = h.to_ascii_lowercase();
            if lower.starts_with("transfer-encoding:") && lower.contains("chunked") {
                chunked = true;
            }
        }
        let result = read_lines(reader, chunked, |line| {
            if calls.0.lock().unwrap().remove(&id) {
                return false;
            }
            on_line.send(line).is_ok()
        });
        calls.0.lock().unwrap().remove(&id);
        let _ = on_line.send("\u{0}end".to_string());
        result.map(|_| status).map_err(|e| e.to_string())
    })
    .await
    .map_err(|e| e.to_string())?
}

/// Stop reading a request (the Stop button).
#[tauri::command]
fn ollama_cancel(id: u32, calls: State<'_, Arc<OllamaCalls>>) {
    calls.0.lock().unwrap().insert(id);
}

/// The port from the engine's ready line: `LAPIN_HOST_READY {"port":12345,"window":"…"}`.
fn ready_port(line: &str) -> Option<u16> {
    ready_line(line).map(|(port, _)| port)
}

/// The port and the window token from the engine's ready line (decision 4800): the token, hex, only when it is one.
fn ready_line(line: &str) -> Option<(u16, Option<String>)> {
    let json = line.strip_prefix("LAPIN_HOST_READY ")?;
    let v: serde_json::Value = serde_json::from_str(json.trim()).ok()?;
    let port = v.get("port")?.as_u64().and_then(|p| u16::try_from(p).ok())?;
    let token = v.get("window").and_then(|t| t.as_str()).filter(|t| !t.is_empty() && t.chars().all(|c| c.is_ascii_hexdigit())).map(str::to_string);
    Some((port, token))
}

/// The engine's address for this app's windows: with the window token, so only they give consent (trust a script, install an
/// extension; decision 4800). Programs on this computer find the port, never the token.
fn window_url(port: u16, token: Option<&str>) -> String {
    match token {
        Some(t) => format!("ws://127.0.0.1:{port}/ws?window={t}"),
        None => format!("ws://127.0.0.1:{port}/ws"),
    }
}

/// A line of the engine's output as the log keeps it: the ready line without its window token (the log is a file any program reads).
fn log_safe(line: &str) -> String {
    match ready_line(line) {
        Some((port, Some(_))) => format!("LAPIN_HOST_READY {{\"port\":{port},\"window\":\"…\"}}"),
        _ => line.to_string(),
    }
}

fn host_binary() -> Result<PathBuf, String> {
    let exe = std::env::current_exe().map_err(|e| e.to_string())?;
    let dir = exe.parent().ok_or("no executable directory")?;
    let name = if cfg!(windows) { "lapin-host.exe" } else { "lapin-host" };
    Ok(dir.join(name))
}

/// The engine's own log (lapin-host.log in the app's log folder): its output and errors, kept because a Windows build has
/// no console to show them. Emptied at each start of the app, capped so it never grows without bound.
const ENGINE_LOG_CAP: u64 = 1_000_000;

struct EngineLog {
    file: std::fs::File,
    path: PathBuf,
    written: u64,
}

static ENGINE_LOG: std::sync::OnceLock<Mutex<Option<EngineLog>>> = std::sync::OnceLock::new();

/// The first of `dirs` where `name` can be created (emptied when it is there), and the file. Only the user's own folders
/// are tried (the app's log folder, its local data folder, the temporary folder), never the folder the app is installed
/// in: under Program Files that needs an administrator (forum topic 406).
fn first_writable(dirs: &[PathBuf], name: &str) -> Option<(PathBuf, std::fs::File)> {
    dirs.iter().find_map(|dir| {
        std::fs::create_dir_all(dir).ok()?;
        let path = dir.join(name);
        std::fs::File::create(&path).ok().map(|f| (path, f))
    })
}

/// The user's own folders a log may go to, in order: the app's log folder, its local data folder, the temporary folder.
fn log_dirs(app: &AppHandle) -> Vec<PathBuf> {
    let p = app.path();
    [p.app_log_dir().ok(), p.app_local_data_dir().ok(), Some(std::env::temp_dir().join("Lapin"))].into_iter().flatten().collect()
}

fn engine_log_start(app: &AppHandle) {
    let log = first_writable(&log_dirs(app), "lapin-host.log").map(|(path, file)| EngineLog { file, path, written: 0 });
    let _ = ENGINE_LOG.set(Mutex::new(log));
    if running_elevated() {
        engine_log("lapin: the app runs as administrator (elevated); it needs no such rights, its files are the user's own");
    }
}

/// Whether this process runs elevated (Windows: "Run as administrator"); said in the log, for a report (forum topic 406).
#[cfg(windows)]
fn running_elevated() -> bool {
    #[link(name = "shell32")]
    extern "system" {
        fn IsUserAnAdmin() -> i32;
    }
    // SAFETY: no arguments; true only for an elevated token.
    unsafe { IsUserAnAdmin() != 0 }
}

#[cfg(not(windows))]
fn running_elevated() -> bool {
    false
}

/// What a failed start of the engine means, from the system's error code, said plainly (forum topic 406): Windows' codes
/// for a program its policies blocked, or that asks for an administrator. None for the others (the system's text says).
fn spawn_hint(code: Option<i32>) -> Option<&'static str> {
    match code? {
        // ERROR_ELEVATION_REQUIRED
        740 => Some("Windows asks for administrator rights to start the engine. Lapin needs none: in the Properties of Lapin.exe and lapin-host.exe, Compatibility, turn off \"Run this program as an administrator\" (and in \"Change settings for all users\"), then reopen Lapin."),
        // ERROR_ACCESS_DENIED
        5 => Some("Windows refused to start the engine (access denied). An antivirus or a security policy is the usual cause: allow lapin-host.exe, or reinstall Lapin for the current user (the installer's default, in your own AppData folder)."),
        // ERROR_SYSTEM_INTEGRITY_POLICY_VIOLATION (Smart App Control, App Control for Business), ERROR_ACCESS_DISABLED_BY_POLICY (AppLocker, Software Restriction Policies)
        4551 | 1260 => Some("A Windows policy blocked the engine (lapin-host.exe): Smart App Control (Windows Security, App & browser control) or a company policy. Lapin's Windows builds are not signed yet, and Smart App Control refuses unsigned programs."),
        // ERROR_VIRUS_INFECTED, ERROR_VIRUS_DELETED
        225 | 226 => Some("The antivirus blocked the engine (lapin-host.exe). Restore it from quarantine and allow it, then reopen Lapin."),
        // ERROR_FILE_NOT_FOUND, ERROR_PATH_NOT_FOUND
        2 | 3 => Some("The engine (lapin-host.exe) is missing beside Lapin.exe: an antivirus may have removed it. Reinstall Lapin."),
        _ => None,
    }
}

/// The engine's garbage collector on the desktop (decision 3983): the workstation collector with a 64 MiB
/// first generation, instead of the server collector the engine's own runtimeconfig names (Lapin.Host.csproj). Measured on
/// an M1 Max, a fresh engine per run, interleaved: Bloc-P-4.ifc imported in 4.0 s instead of 4.2 s, the 28-storey stress tower
/// opened in 14.9 s instead of 13.8 s (+8 %), with 4–9 % less CPU, and the engine's footprint 388 MB instead of 753 MB after the
/// import, 776 MB instead of 1,278 MB after the open. The size of the first generation can only be given as a variable (the
/// runtimeconfig has no knob for it), and the plain workstation collector is slower (the open about 2.7× in wall time): so both are
/// set here, together, and an engine started without them (a CDE's headless jobs, tests) keeps the server collector. The
/// value is hexadecimal, as .NET reads every GC variable. scripts/engine-env.mjs sets the same for `pnpm dev` and the scale guard.
const ENGINE_GC_ENV: [(&str, &str); 2] = [("DOTNET_gcServer", "0"), ("DOTNET_GCgen0size", "4000000")];

/// The variables the engine is started with. On Windows the .NET runtime unpacks the engine's native libraries (a
/// single-file bundle) into a folder of the user's own, the app's local data folder, instead of the temporary folder,
/// which cleaners and antiviruses empty under a running program; everywhere, its garbage collector (ENGINE_GC_ENV),
/// unless the user chose one (either variable set: then neither is). A value the user set is kept.
fn engine_env(windows: bool, local_data: Option<&std::path::Path>, set: impl Fn(&str) -> bool) -> Vec<(&'static str, OsString)> {
    let mut v = Vec::new();
    if windows && !set("DOTNET_BUNDLE_EXTRACT_BASE_DIR") {
        if let Some(dir) = local_data {
            v.push(("DOTNET_BUNDLE_EXTRACT_BASE_DIR", dir.join("runtime").into_os_string()));
        }
    }
    if !ENGINE_GC_ENV.iter().any(|(k, _)| set(k)) {
        v.extend(ENGINE_GC_ENV.iter().map(|(k, val)| (*k, OsString::from(val))));
    }
    v
}

/// The desktop's own start log (lapin-desktop.log, beside lapin-host.log): what stopped the app before its window
/// opened, which a Windows build has no console to show. Found without the app's handle: Tauri's log folder on Windows and
/// Linux is <local data>/<identifier>/logs, on macOS ~/Library/Logs/<identifier>; else the temporary folder.
fn desktop_log_dirs(os: &str, env: impl Fn(&str) -> Option<String>, identifier: &str) -> Vec<PathBuf> {
    let mut v = Vec::new();
    match os {
        "windows" => {
            if let Some(local) = env("LOCALAPPDATA") {
                v.push(PathBuf::from(local).join(identifier).join("logs"));
            }
        }
        "macos" => {
            if let Some(home) = env("HOME") {
                v.push(PathBuf::from(home).join("Library/Logs").join(identifier));
            }
        }
        _ => {
            if let Some(d) = env("XDG_DATA_HOME").or_else(|| env("HOME").map(|h| format!("{h}/.local/share"))) {
                v.push(PathBuf::from(d).join(identifier).join("logs"));
            }
        }
    }
    v.push(std::env::temp_dir().join("Lapin"));
    v
}

static DESKTOP_IDENTIFIER: std::sync::OnceLock<String> = std::sync::OnceLock::new();

/// The app could not start: said in lapin-desktop.log and, on Windows, in a message box (a release build has no console,
/// so otherwise nothing at all would show: forum topic 406).
fn start_failed(what: &str) {
    use std::io::Write;
    let id = DESKTOP_IDENTIFIER.get().map(String::as_str).unwrap_or("ro.ciuntucbimstudio.lapin");
    let dirs = desktop_log_dirs(std::env::consts::OS, |k| std::env::var(k).ok().filter(|v| !v.is_empty()), id);
    let mut log = first_writable(&dirs, "lapin-desktop.log");
    if let Some((_, f)) = log.as_mut() {
        let _ = writeln!(f, "{what}");
    }
    eprintln!("lapin: {what}");
    #[cfg(windows)]
    {
        #[link(name = "user32")]
        extern "system" {
            fn MessageBoxW(hwnd: *mut std::ffi::c_void, text: *const u16, caption: *const u16, kind: u32) -> i32;
        }
        let where_ = log.map(|(p, _)| format!("\n\nThis is also written in {}.", p.display())).unwrap_or_default();
        let text: Vec<u16> = format!("Lapin could not start.\n\n{what}{where_}\n\nIf Windows Security or an antivirus blocked Lapin, allow it. Lapin needs no administrator rights: install it for the current user (the installer's default).")
            .encode_utf16().chain(std::iter::once(0)).collect();
        let caption: Vec<u16> = "Lapin".encode_utf16().chain(std::iter::once(0)).collect();
        // SAFETY: both strings are NUL-terminated UTF-16 and live across the call; no owner window. MB_OK | MB_ICONERROR.
        unsafe { MessageBoxW(std::ptr::null_mut(), text.as_ptr(), caption.as_ptr(), 0x10) };
    }
}

fn engine_log(line: &str) {
    use std::io::Write;
    if let Some(Ok(mut slot)) = ENGINE_LOG.get().map(|m| m.lock()) {
        if let Some(log) = slot.as_mut() {
            if log.written < ENGINE_LOG_CAP {
                log.written += line.len() as u64 + 1;
                let _ = writeln!(log.file, "{line}");
            }
        }
    }
}

fn engine_log_path() -> String {
    ENGINE_LOG.get().and_then(|m| m.lock().ok()).and_then(|g| g.as_ref().map(|l| l.path.display().to_string())).unwrap_or_default()
}

fn spawn_engine(app: &AppHandle) -> Result<Child, String> {
    let host = host_binary()?;
    let res = app.path().resource_dir().map_err(|e| e.to_string())?.join("resources");
    // The user's own data (the recovery journals) lives in the app's data folder.
    let user = app.path().app_data_dir().map_err(|e| e.to_string())?;
    let mut cmd = Command::new(&host);
    // Started from the user's folder, never from the folder the app was launched in: a dock or a menu launches it in the home
    // folder, which may hold slow network or FUSE mounts (in-app report #290). The engine watches no folder itself either.
    if std::fs::create_dir_all(&user).is_ok() {
        cmd.current_dir(&user);
    }
    cmd.arg("--product").arg(res.join("product.json"))
        .arg("--modules-dir").arg(res.join("modules"))
        .arg("--user-dir").arg(&user)
        // The automatic port: the first free of 14912, 14913, … so programs on this computer find it (docs/python.md).
        .args(["--port", "auto", "--parent-pid", &std::process::id().to_string()])
        .stdout(Stdio::piped())
        .stderr(Stdio::piped())
        // The engine makes its own window token (decision 4800): never one named from outside the app.
        .env_remove("LAPIN_WINDOW_TOKEN");
    if safe_mode_on(app) {
        cmd.arg("--safe");
    }
    let local = app.path().app_local_data_dir().ok();
    for (k, v) in engine_env(cfg!(windows), local.as_deref(), |k| std::env::var_os(k).is_some_and(|v| !v.is_empty())) {
        cmd.env(k, v);
    }
    // On Windows the engine is a console program: started without a console window of its own.
    #[cfg(windows)]
    {
        use std::os::windows::process::CommandExt;
        const CREATE_NO_WINDOW: u32 = 0x0800_0000;
        cmd.creation_flags(CREATE_NO_WINDOW);
    }
    engine_log(&format!("starting {}", host.display()));
    let mut child = cmd.spawn().map_err(|e| {
        let msg = format!("Cannot start the engine ({}): {e}", host.display());
        engine_log(&msg);
        let hint = spawn_hint(e.raw_os_error()).map(|h| format!(" {h}")).unwrap_or_default();
        format!("{msg}.{hint} Log: {}", engine_log_path())
    })?;
    *ENGINE_SAID.lock().unwrap() = None;
    if let Some(err) = child.stderr.take() {
        std::thread::spawn(move || {
            for line in BufReader::new(err).lines().map_while(Result::ok) {
                eprintln!("{line}");
                engine_log(&line);
                if line.starts_with(ENGINE_ERROR) {
                    *ENGINE_SAID.lock().unwrap() = Some(line);
                }
            }
        });
    }
    Ok(child)
}

/// How the engine starts the line that says why it could not start (Lapin.Host's Program.cs, `StartupFailure`).
const ENGINE_ERROR: &str = "lapin: error: ";

/// The engine's last such line: added to the error shown, so the window says why.
static ENGINE_SAID: Mutex<Option<String>> = Mutex::new(None);

/// One run of the engine: start it, settle its address from the ready line,
/// read its output to the end, and wait for it to exit. Ok(how long it ran)
/// when it stopped after saying it was ready; Err when it never got there.
fn run_engine(app: &AppHandle, engine: &Engine, restart: bool) -> Result<Duration, String> {
    let mut child = spawn_engine(app)?;
    let stdout = child.stdout.take().ok_or("The engine has no output.")?;
    {
        let mut slot = engine.child.lock().unwrap();
        if engine.stopping.load(Ordering::SeqCst) {
            let _ = child.kill();
            let _ = child.wait();
            return Ok(Duration::ZERO);
        }
        *slot = Some(child);
    }
    let started = Instant::now();
    let mut settled = false;
    for line in BufReader::new(stdout).lines().map_while(Result::ok) {
        engine_log(&log_safe(&line));
        if !settled {
            if let Some((port, token)) = ready_line(&line) {
                let url = window_url(port, token.as_deref());
                engine.settle(Ok(url.clone()));
                if restart {
                    let _ = app.emit("engine-restarted", url);
                }
                settled = true;
            }
        }
    }
    let status = engine.wait_exit();
    if engine.stopping.load(Ordering::SeqCst) {
        return Ok(started.elapsed());
    }
    let how = status.map(|s| s.to_string()).unwrap_or_else(|| "unknown status".to_string());
    eprintln!("lapin: the engine stopped ({how})");
    engine_log(&format!("the engine stopped ({how})"));
    engine.unsettle();
    if settled {
        return Ok(started.elapsed());
    }
    // The error stream's reader may still hold the last line: a moment for it.
    std::thread::sleep(Duration::from_millis(200));
    let said = ENGINE_SAID.lock().unwrap().clone().map(|l| format!(" It said: {}", l.trim_start_matches(ENGINE_ERROR))).unwrap_or_default();
    Err(format!("The engine stopped before it started ({how}).{said} Log: {}", engine_log_path()))
}

fn start_engine(app: &AppHandle, engine: Arc<Engine>) {
    if let Ok(url) = std::env::var("LAPIN_ENGINE_URL") {
        engine.settle(Ok(url));
        return;
    }
    engine_log_start(app);
    let app = app.clone();
    std::thread::spawn(move || {
        let mut failures = 0u32;
        let mut restart = false;
        loop {
            let outcome = run_engine(&app, &engine, restart);
            if engine.stopping.load(Ordering::SeqCst) {
                return;
            }
            let error = match outcome {
                Ok(ran) => {
                    if ran >= STABLE_RUN {
                        failures = 0;
                    }
                    "The engine stopped.".to_string()
                }
                Err(e) => e,
            };
            failures += 1;
            if failures > RESTARTS {
                let msg = format!("{error} It could not be restarted: quit and reopen Lapin.");
                engine.settle(Err(msg.clone()));
                let _ = app.emit("engine-failed", msg);
                return;
            }
            // 1 s, 2 s, 4 s…
            std::thread::sleep(Duration::from_secs(1 << (failures - 1)));
            restart = true;
        }
    });
}

/// The one window whose size, position and maximised state are kept between runs. The detached view windows
/// (`view-<time>-<n>`, ui/src/app/windows.ts) are left out: their labels are new each time, so a kept state would never
/// be found again and the state file would only grow; they open where windows.ts places them, as before.
const KEPT_WINDOW: &str = "main";

/// What is kept: not VISIBLE (a main window hidden at exit would start hidden), nor decorations or full screen.
fn kept_window_state() -> StateFlags {
    StateFlags::SIZE | StateFlags::POSITION | StateFlags::MAXIMIZED
}

/// Whether a previous run left the main window's state. Without it this is the first start, and the window is
/// maximised. tauri.conf.json's window is not `"maximized": true` for that: the plugin restores a size and a position
/// but never un-maximises, so a window created maximised would stay so even when it was closed smaller.
fn window_state_kept(app: &AppHandle) -> bool {
    let Ok(dir) = app.path().app_config_dir() else { return false };
    let Ok(text) = std::fs::read_to_string(dir.join(tauri_plugin_window_state::DEFAULT_FILENAME)) else { return false };
    serde_json::from_str::<serde_json::Value>(&text)
        .ok()
        .and_then(|states| states.get(KEPT_WINDOW)?.get("width")?.as_u64())
        .is_some_and(|width| width > 0)
}

/// A window restored where it can no longer be reached (its monitor gone, or a smaller one now) comes back centred on
/// the primary monitor, no larger than it. The plugin only places a window when one of its corners lands on a monitor,
/// so a window whose title bar is off the top or whose only visible corner is a few pixels wide stays unreachable
/// without this. On Wayland a window has no position of its own (the compositor places it) and nothing is done.
fn keep_on_screen(window: &WebviewWindow) -> tauri::Result<()> {
    if window.is_maximized()? {
        return Ok(());
    }
    let (pos, outer) = (window.outer_position()?, window.outer_size()?);
    let monitors = window.available_monitors()?;
    // The middle of the title bar: where the window is grabbed to move it.
    let (gx, gy) = (pos.x + outer.width as i32 / 2, pos.y + 16);
    let on = |m: &tauri::Monitor| {
        let (p, s) = (m.position(), m.size());
        gx >= p.x && gx < p.x + s.width as i32 && gy >= p.y && gy < p.y + s.height as i32
    };
    if monitors.is_empty() || monitors.iter().any(on) {
        return Ok(());
    }
    let Some(monitor) = window.primary_monitor()?.or_else(|| monitors.into_iter().next()) else { return Ok(()) };
    let (mp, ms) = (*monitor.position(), *monitor.size());
    let inner = window.inner_size()?;
    let (w, h) = (inner.width.min(ms.width * 9 / 10), inner.height.min(ms.height * 9 / 10));
    if (w, h) != (inner.width, inner.height) {
        window.set_size(PhysicalSize::new(w, h))?;
    }
    let outer = window.outer_size()?;
    window.set_position(PhysicalPosition::new(
        mp.x + (ms.width.saturating_sub(outer.width) / 2) as i32,
        mp.y + (ms.height.saturating_sub(outer.height) / 2) as i32,
    ))
}

/// The kernel drivers of the machine's display cards (`/sys/class/drm/card*/device/driver`), e.g. `nouveau`, `i915`.
#[cfg(target_os = "linux")]
fn drm_drivers() -> Vec<String> {
    let Ok(dir) = std::fs::read_dir("/sys/class/drm") else { return Vec::new() };
    dir.flatten()
        .filter(|e| e.file_name().to_string_lossy().starts_with("card"))
        .filter_map(|e| std::fs::read_link(e.path().join("device/driver")).ok())
        .filter_map(|p| p.file_name().map(|n| n.to_string_lossy().into_owned()))
        .collect()
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let context = tauri::generate_context!();
    // A start that fails before the window opens is said (lapin-desktop.log, and a message box on Windows), never a silent
    // exit (forum topic 406): a panic until the window is made, or the window or its WebView2 not created.
    let _ = DESKTOP_IDENTIFIER.set(context.config().identifier.clone());
    let default_hook = std::panic::take_hook();
    std::panic::set_hook(Box::new(move |info| {
        static ONCE: std::sync::Once = std::sync::Once::new();
        ONCE.call_once(|| start_failed(&format!("It stopped on an internal error: {info}")));
        default_hook(info);
    }));
    // Linux: GTK gives the window the program name as its Wayland app_id (and X11 WM_CLASS). GNOME, KDE and the other
    // docks find the app's .desktop entry, and so its icon, by that name: through the entry's StartupWMClass, or an
    // entry named <app_id>.desktop. Left alone, the name was not the entry's and Fedora's dock showed Wayland's generic
    // icon (forum topic 257). Tauri's bundler names the entry after the edition's productName
    // (/usr/share/applications/<productName>.desktop in the .deb and the .rpm; the AppImage's comes from the same data),
    // and linux/app.desktop.hbs writes StartupWMClass={{name}}, the same productName; the edition's build passes its
    // productName in tauri.product.json, so the context's product name is that edition's. Not the binary's name: every
    // edition's binary is lapin-desktop. Not tauri's enableGTKAppId: it would use the identifier, which names no
    // installed entry, and register the app on the session bus, so a second Lapin could not start.
    // It has to be set before the event loop initialises GTK.
    // Linux, nouveau or NVIDIA: the switches that keep WebKitGTK drawing right there (`gpu_switches`), set before GTK and the
    // webview start (and so inherited by WebKit's own processes); the user's own environment wins.
    #[cfg(target_os = "linux")]
    {
        let switches = gpu_switches(|k| std::env::var(k).ok(), nvidia_driver_loaded(), &drm_drivers());
        for (k, v) in &switches {
            std::env::set_var(k, v);
        }
        let _ = SET_BY_LAPIN.set(switches.iter().map(|(k, v)| format!("{k}={v}")).collect());
    }
    #[cfg(target_os = "linux")]
    {
        let name = context.config().product_name.clone().unwrap_or_else(|| "Lapin".into());
        glib::set_prgname(Some(name.as_str()));
        glib::set_application_name(&name);
    }
    let engine = Arc::new(Engine::default());
    let app = tauri::Builder::default()
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_updater::Builder::new().build())
        .plugin(tauri_plugin_process::init())
        .plugin(
            tauri_plugin_window_state::Builder::new()
                .with_state_flags(kept_window_state())
                .with_filter(|label| label == KEPT_WINDOW)
                .build(),
        )
        // The macOS menu bar's clicks go to the interface (native_menu.rs); only the macOS build ever has a menu of its own.
        // To the window that made the menu bar last (the project's, or a Parts editor window in front: native_menu::MenuOwner).
        .on_menu_event(|app, event| {
            let to = app.state::<Arc<native_menu::MenuOwner>>().label(KEPT_WINDOW);
            let to = if app.get_webview_window(&to).is_some() { to } else { KEPT_WINDOW.to_string() };
            let _ = app.emit_to(to.as_str(), "native-menu", event.id().as_ref().to_string());
        })
        .manage(Arc::new(native_menu::MenuOwner::default()))
        .manage(engine.clone())
        .manage(Arc::new(OllamaCalls::default()))
        .manage(Arc::new(SettingsFile::default()))
        .manage(Arc::new(SecretsFile::default()))
        .manage(Arc::new(OpenedFiles::default()))
        .invoke_handler(tauri::generate_handler![engine_url, safe_mode, mcp_script_path, node_version, open_separately, startup_file, opened_files, open_path, stop_engine, ollama_request, ollama_cancel, system_info, user_settings_read, user_settings_write, secret_read, secret_write, secret_delete, remote_secret_get, remote_secret_set, native_menu::set_native_menu])
        .setup({
            let engine = engine.clone();
            move |app| {
                // The plugin has restored the main window by now (config windows are made before this runs).
                if let Some(main) = app.get_webview_window(KEPT_WINDOW) {
                    // Never a white window while the page loads: the theme's background (tauri.conf.json's is paper, light);
                    // graphite when the system is dark. The page's own splash (ui/index.html) takes over from there.
                    if matches!(main.theme(), Ok(tauri::Theme::Dark)) {
                        let _ = main.set_background_color(Some(tauri::window::Color(0x16, 0x15, 0x13, 0xff)));
                    }
                    if !window_state_kept(app.handle()) {
                        let _ = main.maximize();
                    } else {
                        let _ = keep_on_screen(&main);
                    }
                }
                start_engine(app.handle(), engine);
                Ok(())
            }
        })
        .build(context);
    let app = match app {
        Ok(app) => app,
        Err(e) => {
            start_failed(&format!("Its window could not be created: {e}. On Windows the window is drawn by Microsoft Edge WebView2: if it is missing or damaged, repair it (Settings, Apps, Microsoft Edge WebView2 Runtime, Modify), and end any Lapin still running in the Task Manager (Lapin.exe, lapin-host.exe), then open Lapin again."));
            std::process::exit(1);
        }
    };
    // The window is made: from here a panic is the default's (the engine's own failures are said in the window).
    let _ = std::panic::take_hook();

    app.run(move |app, event| match event {
        RunEvent::Exit => engine.stop(),
        // A file the system hands the app (macOS: a double click on a .lapinpart, Open With, a file dropped on the Dock icon): kept for
        // the interface, which takes it at start (startup_file, opened_files), and told to the main window when it is already up.
        #[cfg(any(target_os = "macos", target_os = "ios"))]
        RunEvent::Opened { urls } => {
            let paths = opened_paths(&urls);
            if paths.is_empty() { return; }
            app.state::<Arc<OpenedFiles>>().0.lock().unwrap().extend(paths.iter().cloned());
            let _ = app.emit_to(KEPT_WINDOW, "open-files", paths);
        }
        // The main window gone: its detached view windows go with it.
        RunEvent::WindowEvent { label, event: WindowEvent::Destroyed, .. } if label == "main" => {
            for (_, w) in app.webview_windows() {
                let _ = w.close();
            }
        }
        _ => {}
    });
}

#[cfg(test)]
mod tests {
    use super::{
        gpu_switches, secret_key_allowed,
        configured_ollama_port, file_of_kind, merged_settings, ollama_port_allowed, openable, read_lines, read_settings, ready_line, ready_port, window_url, log_safe,
        os_release_name, safe_requested, system_info_from, write_atomic, Engine, PROJECT_FILES,
        desktop_log_dirs, engine_env, first_writable, spawn_hint, display_cards_in, pci_ids_names, DisplayCard,
    };
    use std::ffi::OsString;

    /// In-app report #325: WebKitGTK named an AMD Radeon RX 9060 XT "Apple GPU"; the kernel's list of display cards is read
    /// instead, named from pci.ids, the card that started the screen told apart.
    #[cfg(unix)]
    #[test]
    fn lists_the_display_cards_the_kernel_knows_named_from_pci_ids() {
        let ids = "# pci.ids\n1002  Advanced Micro Devices, Inc. [AMD/ATI]\n\t7480  Navi 33 [Radeon RX 7600]\n\t7590  Navi 44 [Radeon RX 9060 XT]\n\t\t1002 7590  Sub\n8086  Intel Corporation\n\t7590  Not this one\n\ta780  Raptor Lake-S GT1 [UHD Graphics 770]\n";
        assert_eq!(pci_ids_names(ids, "1002", "7590"), (Some("Advanced Micro Devices, Inc. [AMD/ATI]".into()), Some("Navi 44 [Radeon RX 9060 XT]".into())));
        assert_eq!(pci_ids_names(ids, "8086", "A780").1, Some("Raptor Lake-S GT1 [UHD Graphics 770]".into()));
        assert_eq!(pci_ids_names(ids, "8086", "0001"), (Some("Intel Corporation".into()), None));
        assert_eq!(pci_ids_names(ids, "10de", "2684"), (None, None));

        let root = std::env::temp_dir().join(format!("lapin-drm-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&root);
        let card = |n: &str, vendor: &str, device: &str, driver: &str, boot: &str| {
            let d = root.join(n).join("device");
            std::fs::create_dir_all(&d).unwrap();
            std::fs::write(d.join("vendor"), format!("{vendor}\n")).unwrap();
            std::fs::write(d.join("device"), format!("{device}\n")).unwrap();
            std::fs::write(d.join("boot_vga"), format!("{boot}\n")).unwrap();
            std::fs::create_dir_all(root.join("drivers").join(driver)).unwrap();
            std::os::unix::fs::symlink(root.join("drivers").join(driver), d.join("driver")).unwrap();
        };
        card("card1", "0x1002", "0x7590", "amdgpu", "1");
        card("card0", "0x8086", "0xA780", "i915", "0");
        std::fs::create_dir_all(root.join("card1-DP-1")).unwrap(); // a connector, not a card
        let cards = display_cards_in(&root, Some(ids));
        let _ = std::fs::remove_dir_all(&root);
        assert_eq!(cards, vec![
            DisplayCard { vendor_id: "8086".into(), device_id: "a780".into(), driver: Some("i915".into()), boot_vga: Some(false), vendor: Some("Intel Corporation".into()), name: Some("Raptor Lake-S GT1 [UHD Graphics 770]".into()) },
            DisplayCard { vendor_id: "1002".into(), device_id: "7590".into(), driver: Some("amdgpu".into()), boot_vga: Some(true), vendor: Some("Advanced Micro Devices, Inc. [AMD/ATI]".into()), name: Some("Navi 44 [Radeon RX 9060 XT]".into()) },
        ]);
        // No pci.ids (a minimal system): the ids alone.
        assert!(display_cards_in(std::path::Path::new("/nonexistent-drm"), None).is_empty());
    }

    #[test]
    fn sets_the_webkit_and_nvidia_switches_on_nouveau_and_nvidia_and_never_over_the_users() {
        let env = |pairs: &'static [(&'static str, &'static str)]| move |k: &str| pairs.iter().find(|(n, _)| *n == k).map(|(_, v)| v.to_string());
        let s = |v: &[&str]| v.iter().map(|d| d.to_string()).collect::<Vec<_>>();
        let dmabuf = vec![("WEBKIT_DISABLE_DMABUF_RENDERER", "1")];
        let both = vec![("WEBKIT_DISABLE_DMABUF_RENDERER", "1"), ("__NV_DISABLE_EXPLICIT_SYNC", "1")];
        // NVIDIA's own driver under Wayland: both (issue #183).
        assert_eq!(gpu_switches(env(&[("XDG_SESSION_TYPE", "wayland")]), true, &s(&["nvidia"])), both);
        // No XDG_SESSION_TYPE: the Wayland display says.
        assert_eq!(gpu_switches(env(&[("WAYLAND_DISPLAY", "wayland-1")]), true, &[]), both);
        // NVIDIA's own driver under X11: the renderer only; explicit sync is Wayland's.
        assert_eq!(gpu_switches(env(&[("XDG_SESSION_TYPE", "x11"), ("WAYLAND_DISPLAY", "wayland-1")]), true, &[]), dmabuf);
        // nouveau, X11 or Wayland, alone or beside another card: the renderer (issue #193).
        assert_eq!(gpu_switches(env(&[("XDG_SESSION_TYPE", "x11")]), false, &s(&["nouveau"])), dmabuf);
        assert_eq!(gpu_switches(env(&[("XDG_SESSION_TYPE", "wayland")]), false, &s(&["i915", "nouveau"])), dmabuf);
        // Other drivers keep the faster path.
        assert!(gpu_switches(env(&[("XDG_SESSION_TYPE", "wayland")]), false, &s(&["i915", "amdgpu"])).is_empty());
        assert!(gpu_switches(env(&[("XDG_SESSION_TYPE", "x11")]), false, &[]).is_empty());
        // The user's own value, "0" too, is kept; LAPIN_NO_GPU_SWITCHES=1 sets none, on nouveau too.
        assert_eq!(
            gpu_switches(env(&[("XDG_SESSION_TYPE", "wayland"), ("WEBKIT_DISABLE_DMABUF_RENDERER", "0")]), true, &[]),
            vec![("__NV_DISABLE_EXPLICIT_SYNC", "1")]
        );
        assert!(gpu_switches(env(&[("XDG_SESSION_TYPE", "x11"), ("WEBKIT_DISABLE_DMABUF_RENDERER", "0")]), false, &s(&["nouveau"])).is_empty());
        assert!(gpu_switches(env(&[("XDG_SESSION_TYPE", "wayland"), ("LAPIN_NO_GPU_SWITCHES", "1")]), true, &[]).is_empty());
        assert!(gpu_switches(env(&[("XDG_SESSION_TYPE", "x11"), ("LAPIN_NO_GPU_SWITCHES", "1")]), false, &s(&["nouveau"])).is_empty());
    }

    #[test]
    fn system_info_reads_the_linux_session_and_switches_and_nothing_of_them_elsewhere() {
        let env = |k: &str| match k {
            "WAYLAND_DISPLAY" => Some("wayland-1".to_string()),
            "XDG_CURRENT_DESKTOP" => Some("COSMIC".to_string()),
            "WEBKIT_DISABLE_DMABUF_RENDERER" => Some("1".to_string()),
            _ => None,
        };
        let release = "NAME=\"Pop!_OS\"\nPRETTY_NAME=\"Pop!_OS 24.04 LTS\"\n";
        let linux = system_info_from("linux", "x86_64", env, Some(release), Some("2.48.1".into()));
        assert_eq!(linux.webview, "WebKitGTK");
        assert_eq!(linux.webview_version.as_deref(), Some("2.48.1"));
        assert_eq!(linux.distro.as_deref(), Some("Pop!_OS 24.04 LTS"));
        // No XDG_SESSION_TYPE: the Wayland display set says it.
        assert_eq!(linux.session_type.as_deref(), Some("wayland"));
        assert_eq!(linux.desktop.as_deref(), Some("COSMIC"));
        assert_eq!((linux.wayland_display, linux.x11_display), (Some(true), Some(false)));
        assert_eq!(linux.webkit_disable_dmabuf_renderer.as_deref(), Some("1"));
        assert_eq!(linux.webkit_disable_compositing_mode, None);
        let json = serde_json::to_value(&linux).unwrap();
        assert_eq!(json["sessionType"], "wayland");
        assert!(json.get("webkitDisableCompositingMode").is_none());

        let x11 = system_info_from("linux", "x86_64", |k| (k == "XDG_SESSION_TYPE").then(|| "x11".to_string()), None, None);
        assert_eq!((x11.session_type.as_deref(), x11.distro), (Some("x11"), None));

        let mac = system_info_from("macos", "aarch64", env, None, Some("21621".into()));
        assert_eq!((mac.webview.as_str(), mac.session_type, mac.desktop, mac.wayland_display), ("WKWebView", None, None, None));
        assert_eq!(system_info_from("windows", "x86_64", |_| None, None, None).webview, "WebView2");
        assert_eq!(os_release_name("NAME=Ubuntu\n"), Some("Ubuntu".into()));
    }

    #[test]
    fn opens_folders_and_documents_only_never_programs() {
        let dir = std::env::temp_dir().join(format!("lapin-open-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&dir);
        std::fs::create_dir_all(dir.join("Project")).unwrap();
        std::fs::create_dir_all(dir.join("Evil.app/Contents")).unwrap();
        for name in ["sheet.pdf", "model.IFC", "run.sh", "tool.exe", "x.command", "noext"] {
            std::fs::write(dir.join(name), b"x").unwrap();
        }
        let at = |n: &str| dir.join(n).to_string_lossy().to_string();
        assert!(openable(&at("Project")).is_ok());
        assert!(openable(&at("sheet.pdf")).is_ok());
        assert!(openable(&at("model.IFC")).is_ok());
        for bad in ["Evil.app", "run.sh", "tool.exe", "x.command", "noext", "missing.pdf"] {
            assert!(openable(&at(bad)).is_err(), "{bad} should be refused");
        }
        #[cfg(unix)]
        {
            // A link named as a document that points to a program.
            std::os::unix::fs::symlink(dir.join("run.sh"), dir.join("fake.pdf")).unwrap();
            assert!(openable(&at("fake.pdf")).is_err());
        }
        // Another instance opens projects, IFC and DXF files only.
        assert!(file_of_kind(&at("model.IFC"), PROJECT_FILES, "projects").is_ok());
        assert!(file_of_kind(&at("sheet.pdf"), PROJECT_FILES, "projects").is_err());
        assert!(file_of_kind(&at("Project"), PROJECT_FILES, "projects").is_err());
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn reaches_only_ollamas_port_or_the_one_set_for_it() {
        let mut settings = std::collections::BTreeMap::new();
        assert_eq!(configured_ollama_port(&settings), None);
        settings.insert("lapin.assistant".to_string(), r#"{"url":"http://127.0.0.1:11500","model":null}"#.to_string());
        assert_eq!(configured_ollama_port(&settings), Some(11500));
        settings.insert("lapin.assistant".to_string(), r#"{"url":"http://example.com:80"}"#.to_string());
        assert_eq!(configured_ollama_port(&settings), None);
        assert!(ollama_port_allowed(11434, None, Some(14912)));
        assert!(ollama_port_allowed(11500, Some(11500), Some(14912)));
        assert!(!ollama_port_allowed(14912, Some(14912), Some(14912)));
        assert!(!ollama_port_allowed(22, Some(22), None));
        assert!(!ollama_port_allowed(5432, Some(11500), None));
        let engine = Engine::default();
        engine.settle(Ok("ws://127.0.0.1:14912/ws".to_string()));
        assert_eq!(engine.port(), Some(14912));
    }

    #[test]
    fn keeps_the_users_settings_in_a_file_that_survives_and_merges_each_change() {
        let dir = std::env::temp_dir().join(format!("lapin-settings-{}", std::process::id()));
        let path = dir.join("settings.json");
        let _ = std::fs::remove_dir_all(&dir);
        // No file yet: nothing kept.
        assert!(read_settings(&path).is_empty());
        let first = merged_settings(Default::default(), [("lapin.prefs".to_string(), "{\"theme\":\"graphite\"}".to_string()), ("other".to_string(), "x".to_string())].into(), vec![]);
        write_atomic(&path, &serde_json::to_vec(&first).unwrap()).unwrap();
        let read = read_settings(&path);
        // Only the interface's own keys, as written; nothing half written left beside.
        assert_eq!(read.get("lapin.prefs").map(String::as_str), Some("{\"theme\":\"graphite\"}"));
        assert!(!read.contains_key("other"));
        assert!(!path.with_extension("json.part").exists());
        let next = merged_settings(read, [("lapin.lang".to_string(), "ro".to_string())].into(), vec!["lapin.prefs".to_string()]);
        assert_eq!(next.keys().collect::<Vec<_>>(), vec!["lapin.lang"]);
        // A file that cannot be read is set aside, not lost.
        std::fs::write(&path, b"{not json").unwrap();
        assert!(read_settings(&path).is_empty());
        assert!(path.with_extension("json.bad").exists());
        let _ = std::fs::remove_dir_all(&dir);
    }

    #[test]
    fn reads_an_answer_line_by_line_chunked_or_not() {
        let mut lines = Vec::new();
        // Two chunks that split a line in the middle, then the last chunk.
        let body = b"6\r\n{\"a\":1\r\n7\r\n}\n{\"b\":\r\n3\r\n2}\n\r\n0\r\n\r\n";
        read_lines(&body[..], true, |l| { lines.push(l); true }).unwrap();
        assert_eq!(lines, vec!["{\"a\":1}", "{\"b\":2}"]);
        let mut plain = Vec::new();
        read_lines(&b"{\"x\":1}\n{\"y\":2}"[..], false, |l| { plain.push(l); true }).unwrap();
        assert_eq!(plain, vec!["{\"x\":1}", "{\"y\":2}"]);
        let mut first = Vec::new();
        read_lines(&b"1\n2\n3\n"[..], false, |l| { first.push(l); false }).unwrap();
        assert_eq!(first, vec!["1"]);
    }

    #[test]
    fn keeps_only_the_kinds_of_secret_it_knows() {
        assert!(secret_key_allowed("speckle:https://app.speckle.systems"));
        assert!(secret_key_allowed("speckle:http://127.0.0.1:8090"));
        assert!(!secret_key_allowed("speckle:"));
        assert!(!secret_key_allowed("github:token"));
        assert!(!secret_key_allowed(""));
        assert!(!secret_key_allowed("speckle:a\nb"));
        assert!(!secret_key_allowed(&format!("speckle:{}", "x".repeat(300))));
    }

    #[test]
    fn keeps_an_extensions_secrets_under_its_module_id() {
        assert!(secret_key_allowed("ext:convergeifc:https://cde.example.com"));
        assert!(secret_key_allowed("ext:planning-plus:token"));
        assert!(!secret_key_allowed("ext:convergeifc:"));
        assert!(!secret_key_allowed("ext:convergeifc"));
        assert!(!secret_key_allowed("ext::name"));
        assert!(!secret_key_allowed("ext:Converge:name"));
        assert!(!secret_key_allowed("ext:1abc:name"));
        assert!(!secret_key_allowed("ext:a b:name"));
        assert!(!secret_key_allowed("ext:x:a\nb"));
    }

    #[test]
    fn safe_mode_is_asked_by_the_flag_the_variable_the_ask_or_failed_starts() {
        let none = std::collections::BTreeMap::new();
        assert!(!safe_requested(&none, &["lapin".into()], None));
        assert!(safe_requested(&none, &["lapin".into(), "--safe".into()], None));
        assert!(safe_requested(&none, &[], Some("1")));
        let mut s = std::collections::BTreeMap::new();
        s.insert("lapin.safeNext".to_string(), "1".to_string());
        assert!(safe_requested(&s, &[], None));
        let mut s = std::collections::BTreeMap::new();
        s.insert("lapin.starting".to_string(), "1".to_string());
        assert!(!safe_requested(&s, &[], None));
        s.insert("lapin.starting".to_string(), "2".to_string());
        assert!(safe_requested(&s, &[], None));
    }

    #[test]
    fn reads_the_port_from_the_ready_line() {
        assert_eq!(ready_port("LAPIN_HOST_READY {\"port\":51234}"), Some(51234));
        assert_eq!(ready_port("LAPIN_HOST_READY {\"port\":0}"), Some(0));
        assert_eq!(ready_port("something else"), None);
        assert_eq!(ready_port("LAPIN_HOST_READY nonsense"), None);
    }

    /// Decision 4800: the window token goes into the windows' address and never into the log.
    #[test]
    fn the_window_token_goes_to_the_windows_and_not_the_log() {
        let line = "LAPIN_HOST_READY {\"port\":51234,\"window\":\"ab12\"}";
        assert_eq!(ready_port(line), Some(51234));
        assert_eq!(ready_line(line), Some((51234, Some("ab12".to_string()))));
        assert_eq!(window_url(51234, Some("ab12")), "ws://127.0.0.1:51234/ws?window=ab12");
        assert_eq!(window_url(51234, None), "ws://127.0.0.1:51234/ws");
        assert!(!log_safe(line).contains("ab12"));
        assert_eq!(ready_line("LAPIN_HOST_READY {\"port\":1,\"window\":\"a b\"}"), Some((1, None)));
        assert_eq!(log_safe("[engine] hello"), "[engine] hello");
    }

    /// Forum topic 406: the logs go to the first of the user's folders that takes them, never beside the program.
    #[test]
    fn writes_the_log_in_the_first_folder_that_takes_it() {
        let base = std::env::temp_dir().join(format!("lapin-log-test-{}", std::process::id()));
        let _ = std::fs::remove_dir_all(&base);
        std::fs::create_dir_all(&base).unwrap();
        // A file where a folder is expected: nothing can be created under it, as under a folder without rights.
        let blocked = base.join("blocked");
        std::fs::write(&blocked, b"x").unwrap();
        let fallback = base.join("user").join("logs");
        let (path, _) = first_writable(&[blocked.join("logs"), fallback.clone()], "lapin-host.log").unwrap();
        assert_eq!(path, fallback.join("lapin-host.log"));
        assert!(path.is_file());
        // The first folder that works wins; none: no log, and no error.
        let (first, _) = first_writable(&[base.join("a"), base.join("b")], "x.log").unwrap();
        assert_eq!(first, base.join("a").join("x.log"));
        assert!(first_writable(&[blocked.join("x")], "x.log").is_none());
        let _ = std::fs::remove_dir_all(&base);
    }

    #[test]
    fn finds_the_desktop_log_where_tauri_keeps_the_app_logs() {
        let env = |pairs: &'static [(&'static str, &'static str)]| move |k: &str| pairs.iter().find(|(n, _)| *n == k).map(|(_, v)| v.to_string());
        let id = "ro.ciuntucbimstudio.lapin";
        let tmp = std::env::temp_dir().join("Lapin");
        let win = desktop_log_dirs("windows", env(&[("LOCALAPPDATA", r"C:\Users\u\AppData\Local")]), id);
        assert_eq!(win, vec![std::path::PathBuf::from(r"C:\Users\u\AppData\Local").join(id).join("logs"), tmp.clone()]);
        let mac = desktop_log_dirs("macos", env(&[("HOME", "/Users/u")]), id);
        assert_eq!(mac[0], std::path::PathBuf::from("/Users/u/Library/Logs").join(id));
        let linux = desktop_log_dirs("linux", env(&[("HOME", "/home/u")]), id);
        assert_eq!(linux[0], std::path::PathBuf::from("/home/u/.local/share").join(id).join("logs"));
        // Nothing known: the temporary folder only.
        assert_eq!(desktop_log_dirs("windows", env(&[]), id), vec![tmp]);
    }

    #[test]
    fn unpacks_the_engines_runtime_in_the_users_folder_on_windows_only() {
        let local = std::path::Path::new("/data/ro.ciuntucbimstudio.lapin");
        let gc = [("DOTNET_gcServer", OsString::from("0")), ("DOTNET_GCgen0size", OsString::from("4000000"))];
        let names = |v: Vec<(&'static str, OsString)>| v.into_iter().map(|(k, _)| k).collect::<Vec<_>>();
        let mut windows = vec![("DOTNET_BUNDLE_EXTRACT_BASE_DIR", local.join("runtime").into_os_string())];
        windows.extend(gc.clone());
        assert_eq!(engine_env(true, Some(local), |_| false), windows);
        // The user's own value is kept; elsewhere, and without the folder, only the collector is set.
        assert_eq!(names(engine_env(true, Some(local), |k| k == "DOTNET_BUNDLE_EXTRACT_BASE_DIR")), vec!["DOTNET_gcServer", "DOTNET_GCgen0size"]);
        assert_eq!(engine_env(false, Some(local), |_| false), gc.to_vec());
        assert_eq!(engine_env(true, None, |_| false), gc.to_vec());
    }

    #[test]
    fn the_engines_collector_is_the_users_when_they_chose_one() {
        // Either variable set by the user: neither is set by the app (the user's collector, whole).
        assert!(engine_env(false, None, |k| k == "DOTNET_gcServer").is_empty());
        assert!(engine_env(false, None, |k| k == "DOTNET_GCgen0size").is_empty());
    }

    #[test]
    fn says_plainly_why_windows_refused_to_start_the_engine() {
        assert!(spawn_hint(Some(740)).unwrap().contains("administrator"));
        assert!(spawn_hint(Some(4551)).unwrap().contains("Smart App Control"));
        assert!(spawn_hint(Some(1260)).unwrap().contains("policy"));
        assert!(spawn_hint(Some(225)).unwrap().contains("antivirus"));
        assert!(spawn_hint(Some(5)).unwrap().contains("current user"));
        assert!(spawn_hint(Some(2)).unwrap().contains("missing"));
        assert_eq!(spawn_hint(Some(10048)), None);
        assert_eq!(spawn_hint(None), None);
    }
}
