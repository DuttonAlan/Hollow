mod downloads;
mod secrets;
mod tray;

use tauri::{WebviewWindowBuilder, WindowEvent};
use tauri_plugin_deep_link::DeepLinkExt;

/// Given to the app when the system starts it, so it starts in the tray instead of opening its window.
const AUTOSTART_ARG: &str = "--autostart";

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let app = tauri::Builder::default()
        // First, as the docs ask: a second start (e.g. from an invite link on Windows) hands its arguments to the
        // running Hollow and quits. With the deep-link feature, the link reaches the deep-link plugin below.
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            tray::show_window(app);
        }))
        .plugin(tauri_plugin_deep_link::init())
        .plugin(tauri_plugin_opener::init())
        .plugin(tauri_plugin_notification::init())
        .plugin(tauri_plugin_updater::Builder::new().build())
        .plugin(tauri_plugin_process::init())
        .plugin(
            tauri_plugin_autostart::Builder::new()
                .args([AUTOSTART_ARG])
                .build(),
        )
        .setup(|app| {
            let autostarted = std::env::args().any(|arg| arg == AUTOSTART_ARG);
            // The window is described in tauri.conf.json, but created here: only the builder takes a download handler.
            WebviewWindowBuilder::from_config(app.handle(), &app.config().app.windows[0])?
                .visible(!autostarted)
                .on_download(|webview, event| downloads::handle(&webview, &event))
                .build()?;
            tray::create(app.handle())?;
            // Installers register hollow:// (tauri.conf.json). A development build registers itself, on Windows only:
            // macOS only reads URL schemes from a bundled app.
            #[cfg(all(debug_assertions, windows))]
            app.deep_link().register_all()?;
            // Invite links: the webview reads the link itself, this only brings the window forward.
            let handle = app.handle().clone();
            app.deep_link().on_open_url(move |_| tray::show_window(&handle));
            Ok(())
        })
        // Closing the window hides it; Hollow keeps running until it is quit from the tray or the app menu.
        .on_window_event(|window, event| {
            if let WindowEvent::CloseRequested { api, .. } = event {
                api.prevent_close();
                if let Err(e) = window.hide() {
                    eprintln!("could not hide the window: {e}");
                }
            }
        })
        .invoke_handler(tauri::generate_handler![
            secrets::secret_get,
            secrets::secret_set,
            secrets::secret_delete
        ])
        .build(tauri::generate_context!())
        .expect("error while building tauri application");

    app.run(|app, event| {
        // A click on the Dock icon while the window is hidden.
        #[cfg(target_os = "macos")]
        if let tauri::RunEvent::Reopen { .. } = event {
            tray::show_window(app);
        }
        #[cfg(not(target_os = "macos"))]
        let _ = (app, event);
    });
}
