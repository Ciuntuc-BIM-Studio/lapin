//! The macOS menu bar (forum topic 573, decision 3945).
//!
//! The interface describes its menus (the same list the in-app menus are made of, ui/src/shell/nativeMenu.ts) and sends the
//! description with `set_native_menu`; it is made into the system's menu bar here: the application menu (About, Preferences,
//! Services, Hide, Quit), the interface's menus with their accelerators, enabled and ticked states, and the system's own
//! Cut, Copy and Paste in Edit (a web view has none without them) and Minimize and Zoom in Window. A click is sent back to the
//! interface as the event `native-menu` with the item's id; the interface runs what the id stands for. `None` puts Tauri's
//! default menu back (the user turned the choice off). Only macOS has a menu bar of the application's own: on Windows and
//! Linux the command does nothing and the interface never calls it.

use serde::Deserialize;

#[derive(Deserialize, Debug, Clone)]
#[serde(tag = "kind", rename_all = "camelCase")]
pub enum Entry {
    Sep,
    #[serde(rename_all = "camelCase")]
    Item { id: String, label: String, accel: Option<String>, enabled: bool, checked: Option<bool> },
    Sub { label: String, items: Vec<Entry> },
}

#[derive(Deserialize, Debug, Clone)]
#[serde(rename_all = "camelCase")]
pub struct AppLabels {
    pub about: String,
    pub preferences: String,
    pub preferences_accel: Option<String>,
    pub services: String,
    pub hide: String,
    pub hide_others: String,
    pub show_all: String,
    pub quit: String,
}

#[derive(Deserialize, Debug, Clone)]
pub struct Pair {
    pub first: String,
    pub second: String,
}

#[derive(Deserialize, Debug, Clone)]
#[serde(rename_all = "camelCase")]
pub struct TopMenu {
    /// `edit`, `window` or `help`: the menus the system treats as its own; null for the others.
    pub role: Option<String>,
    pub label: String,
    pub items: Vec<Entry>,
}

#[derive(Deserialize, Debug, Clone)]
#[serde(rename_all = "camelCase")]
pub struct NativeMenuSpec {
    pub app_name: String,
    pub app: AppLabels,
    pub menus: Vec<TopMenu>,
    pub minimize: String,
    pub zoom: String,
    pub cut: String,
    pub copy: String,
    pub paste: String,
}

#[cfg(target_os = "macos")]
mod mac {
    use super::*;
    use tauri::menu::{CheckMenuItemBuilder, IsMenuItem, Menu, MenuItemBuilder, PredefinedMenuItem, Submenu};
    use tauri::{AppHandle, Runtime};

    fn leaf<R: Runtime>(app: &AppHandle<R>, id: &str, label: &str, accel: Option<&str>, enabled: bool, checked: Option<bool>) -> tauri::Result<Box<dyn IsMenuItem<R>>> {
        // An accelerator the system's parser does not know leaves the item without one, never without the item.
        let tries: Vec<Option<&str>> = if accel.is_some() { vec![accel, None] } else { vec![None] };
        let mut last = None;
        for a in tries {
            let made: tauri::Result<Box<dyn IsMenuItem<R>>> = match checked {
                Some(on) => {
                    let mut b = CheckMenuItemBuilder::with_id(id, label).enabled(enabled).checked(on);
                    if let Some(a) = a { b = b.accelerator(a); }
                    b.build(app).map(|i| Box::new(i) as Box<dyn IsMenuItem<R>>)
                }
                None => {
                    let mut b = MenuItemBuilder::with_id(id, label).enabled(enabled);
                    if let Some(a) = a { b = b.accelerator(a); }
                    b.build(app).map(|i| Box::new(i) as Box<dyn IsMenuItem<R>>)
                }
            };
            match made {
                Ok(i) => return Ok(i),
                Err(e) => last = Some(e),
            }
        }
        Err(last.unwrap())
    }

    fn fill<R: Runtime>(app: &AppHandle<R>, menu: &Submenu<R>, entries: &[Entry]) -> tauri::Result<()> {
        for e in entries {
            match e {
                Entry::Sep => menu.append(&PredefinedMenuItem::separator(app)?)?,
                Entry::Item { id, label, accel, enabled, checked } => {
                    let i = leaf(app, id, label, accel.as_deref(), *enabled, *checked)?;
                    menu.append(i.as_ref())?;
                }
                Entry::Sub { label, items } => {
                    let sub = Submenu::new(app, label, true)?;
                    fill(app, &sub, items)?;
                    menu.append(&sub)?;
                }
            }
        }
        Ok(())
    }

    fn build<R: Runtime>(app: &AppHandle<R>, spec: &NativeMenuSpec) -> tauri::Result<Menu<R>> {
        let menu = Menu::new(app)?;
        // The application menu: About and Preferences are the interface's own (its dialogs); Quit asks the window to close, so
        // unsaved work is asked about; the rest are the system's.
        let appm = Submenu::new(app, &spec.app_name, true)?;
        appm.append(&MenuItemBuilder::with_id("app:about", &spec.app.about).build(app)?)?;
        appm.append(&PredefinedMenuItem::separator(app)?)?;
        let pref = leaf(app, "app:preferences", &spec.app.preferences, spec.app.preferences_accel.as_deref(), true, None)?;
        appm.append(pref.as_ref())?;
        appm.append(&PredefinedMenuItem::separator(app)?)?;
        appm.append(&PredefinedMenuItem::services(app, Some(&spec.app.services))?)?;
        appm.append(&PredefinedMenuItem::separator(app)?)?;
        appm.append(&PredefinedMenuItem::hide(app, Some(&spec.app.hide))?)?;
        appm.append(&PredefinedMenuItem::hide_others(app, Some(&spec.app.hide_others))?)?;
        appm.append(&PredefinedMenuItem::show_all(app, Some(&spec.app.show_all))?)?;
        appm.append(&PredefinedMenuItem::separator(app)?)?;
        let quit = leaf(app, "app:quit", &spec.app.quit, Some("CmdOrCtrl+Q"), true, None)?;
        appm.append(quit.as_ref())?;
        menu.append(&appm)?;
        for m in &spec.menus {
            let sub = Submenu::new(app, &m.label, true)?;
            fill(app, &sub, &m.items)?;
            match m.role.as_deref() {
                Some("edit") => {
                    if !m.items.is_empty() { sub.append(&PredefinedMenuItem::separator(app)?)?; }
                    sub.append(&PredefinedMenuItem::cut(app, Some(&spec.cut))?)?;
                    sub.append(&PredefinedMenuItem::copy(app, Some(&spec.copy))?)?;
                    sub.append(&PredefinedMenuItem::paste(app, Some(&spec.paste))?)?;
                }
                Some("window") => {
                    if !m.items.is_empty() { sub.append(&PredefinedMenuItem::separator(app)?)?; }
                    sub.append(&PredefinedMenuItem::minimize(app, Some(&spec.minimize))?)?;
                    sub.append(&PredefinedMenuItem::maximize(app, Some(&spec.zoom))?)?;
                }
                _ => {}
            }
            menu.append(&sub)?;
            match m.role.as_deref() {
                Some("window") => { let _ = sub.set_as_windows_menu_for_nsapp(); }
                Some("help") => { let _ = sub.set_as_help_menu_for_nsapp(); }
                _ => {}
            }
        }
        Ok(menu)
    }

    pub fn set<R: Runtime>(app: &AppHandle<R>, spec: Option<NativeMenuSpec>) -> Result<(), String> {
        let menu = match spec {
            Some(s) => build(app, &s).map_err(|e| e.to_string())?,
            None => Menu::default(app).map_err(|e| e.to_string())?,
        };
        app.set_menu(menu).map_err(|e| e.to_string())?;
        Ok(())
    }
}

/// The window whose interface made the menu bar last: its clicks go there. The project's window makes it, and so does a Parts
/// editor window (`part-*`, docs/plan-parts-editor-window.md §4.1) when it comes forward, so Cmd+Z in a part's window undoes the
/// part, never the project behind it.
#[derive(Default)]
pub struct MenuOwner(pub std::sync::Mutex<Option<String>>);

impl MenuOwner {
    /// The label of the window a click goes to: the last one to make the menu bar, else the main window.
    pub fn label(&self, fallback: &str) -> String {
        self.0.lock().ok().and_then(|o| o.clone()).unwrap_or_else(|| fallback.to_string())
    }
}

/// Makes the menu bar from the interface's description (null: Tauri's default menu again), for the window that sends it. Not macOS: nothing.
#[tauri::command]
pub fn set_native_menu(app: tauri::AppHandle, window: tauri::Window, owner: tauri::State<'_, std::sync::Arc<MenuOwner>>, spec: Option<NativeMenuSpec>) -> Result<(), String> {
    if let Ok(mut o) = owner.0.lock() { *o = Some(window.label().to_string()); }
    #[cfg(target_os = "macos")]
    return mac::set(&app, spec);
    #[cfg(not(target_os = "macos"))]
    {
        let _ = (app, spec);
        Ok(())
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn reads_the_description_the_interface_sends() {
        let json = r#"{"appName":"Lapin","app":{"about":"About Lapin","preferences":"Preferences…","preferencesAccel":"CmdOrCtrl+,","services":"Services","hide":"Hide Lapin","hideOthers":"Hide others","showAll":"Show all","quit":"Quit Lapin"},
          "menus":[{"role":"edit","label":"Edit","items":[{"kind":"item","id":"edit:0","label":"Undo","accel":"CmdOrCtrl+Shift+Z","enabled":false},{"kind":"sep"},{"kind":"sub","label":"More","items":[{"kind":"item","id":"edit:1","label":"Grid","enabled":true,"checked":true}]}]},{"role":null,"label":"File","items":[]}],
          "minimize":"Minimize","zoom":"Zoom","cut":"Cut","copy":"Copy","paste":"Paste"}"#;
        let spec: NativeMenuSpec = serde_json::from_str(json).unwrap();
        assert_eq!(spec.menus.len(), 2);
        assert_eq!(spec.menus[0].role.as_deref(), Some("edit"));
        match &spec.menus[0].items[0] {
            Entry::Item { id, accel, enabled, checked, .. } => {
                assert_eq!(id, "edit:0");
                assert_eq!(accel.as_deref(), Some("CmdOrCtrl+Shift+Z"));
                assert!(!enabled);
                assert!(checked.is_none());
            }
            _ => panic!("an item"),
        }
        assert!(matches!(spec.menus[0].items[1], Entry::Sep));
        assert!(matches!(&spec.menus[0].items[2], Entry::Sub { items, .. } if items.len() == 1));
    }
}
